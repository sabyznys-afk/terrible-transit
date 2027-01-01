using System;

namespace TerribleTransit.Sim
{
    /// <summary>B06: named bus systems that collect wear.</summary>
    public enum BusSystem { Engine = 0, Tyres = 1, Brakes = 2, Door = 3, Lights = 4 }

    /// <summary>B06: handling modifiers produced by mechanical failures. Identity = healthy bus.</summary>
    public struct BusDamageModifiers
    {
        /// <summary>Multiply brake force by this (brake fade). 1 = healthy.</summary>
        public float BrakeFactor;
        /// <summary>Cap on engine power 0..1 (multiply drive torque). 1 = healthy.</summary>
        public float EnginePowerCap;
        /// <summary>Steering bias added to steer input (-1 left .. +1 right). 0 = healthy.</summary>
        public float SteeringBias;
        public bool DoorJammed, LightsOut;
        public static BusDamageModifiers Healthy => new BusDamageModifiers { BrakeFactor = 1f, EnginePowerCap = 1f };
    }

    /// <summary>
    /// B06 bus damage / mechanical failure model. Pure C#, deterministic (no clocks, no randomness).
    /// Damage events add wear (0..100) to named systems; when a system's wear reaches <see cref="FailAt"/> it FAILS
    /// (latched until repaired) and produces a handling modifier. Repair (bus stopped) resets wear and clears the failure.
    /// Numbers are first-pass tuning, delegated by the user, changeable, not approved by the design owner.
    /// </summary>
    public sealed class BusDamage
    {
        public const int SystemCount = 5;
        public const float WearMax = 100f, FailAt = 60f, RepairMaxSpeedMps = 0.5f;
        // effects
        public const float FadedBrakeFactor = 0.6f, FailedEnginePowerCap = 0.5f, FlatTyreSteerBias = 0.08f;
        // wear per unit severity (severity 0..1)
        public const float PotholeTyres = 8f, PotholeBrakes = 2f, PotholeLights = 3f;
        public const float CollisionTyres = 10f, CollisionBrakes = 5f, CollisionDoor = 15f, CollisionLights = 20f, CollisionEngine = 5f;
        // wear per second / per event
        public const float OverheatEnginePerSec = 1.5f, OverRevEnginePerSec = 2f, StallEngine = 3f;

        readonly float[] _wear = new float[SystemCount];
        readonly bool[] _failed = new bool[SystemCount];
        int _pullSide = 1;          // +1 right, -1 left: side of the last tyre damage
        int _lastStalls = -1;

        /// <summary>Raised once when a system crosses the failure threshold.</summary>
        public event Action<BusSystem> Failed;
        /// <summary>Raised when a system is repaired.</summary>
        public event Action<BusSystem> Repaired;

        public float Wear(BusSystem s) => _wear[(int)s];
        public bool IsFailed(BusSystem s) => _failed[(int)s];
        public int PullSide => _pullSide;
        /// <summary>The side a damaged tyre pulls to: below 0 left, otherwise right.</summary>
        public void PullTo(int side) => _pullSide = side < 0 ? -1 : 1;
        public bool AnyFailed { get { for (int i = 0; i < SystemCount; i++) if (_failed[i]) return true; return false; } }

        public BusDamageModifiers Modifiers => new BusDamageModifiers
        {
            BrakeFactor = _failed[(int)BusSystem.Brakes] ? FadedBrakeFactor : 1f,
            EnginePowerCap = _failed[(int)BusSystem.Engine] ? FailedEnginePowerCap : 1f,
            SteeringBias = _failed[(int)BusSystem.Tyres] ? FlatTyreSteerBias * _pullSide : 0f,
            DoorJammed = _failed[(int)BusSystem.Door],
            LightsOut = _failed[(int)BusSystem.Lights],
        };

        /// <summary>Wheel hits a pothole. side: &lt;0 left wheel, &gt;=0 right wheel.</summary>
        public void Pothole(float severity01, int side)
        {
            float s = Sev(severity01); if (s <= 0f) return;
            _pullSide = side < 0 ? -1 : 1;
            Add(BusSystem.Tyres, PotholeTyres * s); Add(BusSystem.Brakes, PotholeBrakes * s); Add(BusSystem.Lights, PotholeLights * s);
        }

        /// <summary>Collision / road-furniture hit. side: &lt;0 left, &gt;=0 right.</summary>
        public void Collision(float severity01, int side)
        {
            float s = Sev(severity01); if (s <= 0f) return;
            _pullSide = side < 0 ? -1 : 1;
            Add(BusSystem.Tyres, CollisionTyres * s); Add(BusSystem.Brakes, CollisionBrakes * s); Add(BusSystem.Door, CollisionDoor * s);
            Add(BusSystem.Lights, CollisionLights * s); Add(BusSystem.Engine, CollisionEngine * s);
        }

        /// <summary>Continuous engine abuse: overheating (e.g. MechanicLogic.Overheating) and over-rev (DriveTrain.OverRev).</summary>
        public void EngineStress(float dt, bool overheating, bool overRev)
        {
            if (!(dt > 0f) || float.IsInfinity(dt)) return;
            float d = Math.Min(dt, 1f);
            if (overheating) Add(BusSystem.Engine, OverheatEnginePerSec * d);
            if (overRev) Add(BusSystem.Engine, OverRevEnginePerSec * d);
        }

        public void Stall() => Add(BusSystem.Engine, StallEngine);

        /// <summary>Wear from anything else (hard braking, door cycles, a scheduled breakdown). NaN or not positive is ignored.</summary>
        public void Strain(BusSystem s, float amount) { if (amount > 0f && !float.IsInfinity(amount)) Add(s, amount); }

        /// <summary>Convenience: feed from a DriveTrain each step (over-rev time + new stalls since last call).</summary>
        public void Observe(float dt, DriveTrain drive, bool overheating)
        {
            if (drive == null) return;
            EngineStress(dt, overheating, drive.OverRev);
            if (_lastStalls < 0) _lastStalls = drive.Stalls;
            for (; _lastStalls < drive.Stalls; _lastStalls++) Stall();
            if (_lastStalls > drive.Stalls) _lastStalls = drive.Stalls;   // drivetrain replaced/reset
        }

        /// <summary>Mechanic repair of one system. Denied while moving. Returns false if denied or nothing to repair.</summary>
        public bool Repair(BusSystem s, float busSpeedMps)
        {
            if (!(Math.Abs(busSpeedMps) <= RepairMaxSpeedMps)) return false;
            int i = (int)s; if (_wear[i] <= 0f && !_failed[i]) return false;
            bool was = _failed[i]; _wear[i] = 0f; _failed[i] = false;
            if (was) Repaired?.Invoke(s);
            return true;
        }

        /// <summary>Takes wear off a system that still works (a top-up, an adjustment); one brought to zero is repaired outright.</summary>
        public void Mend(BusSystem s, float amount)
        {
            if (!(amount > 0f)) return;
            int i = (int)s;
            if (amount >= _wear[i]) { Repair(s, 0f); return; }
            if (!_failed[i]) _wear[i] -= amount;
        }

        public int RepairAll(float busSpeedMps)
        {
            int n = 0; for (int i = 0; i < SystemCount; i++) if (Repair((BusSystem)i, busSpeedMps)) n++; return n;
        }

        void Add(BusSystem s, float amount)
        {
            int i = (int)s; _wear[i] = Math.Min(WearMax, _wear[i] + amount);
            if (!_failed[i] && _wear[i] >= FailAt) { _failed[i] = true; Failed?.Invoke(s); }
        }

        static float Sev(float v) => float.IsNaN(v) ? 0f : Math.Min(1f, Math.Max(0f, v));
    }
}
