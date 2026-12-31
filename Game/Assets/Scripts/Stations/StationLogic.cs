using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;

namespace TerribleTransit.Stations
{
    /// <summary>Shared numeric hygiene for all station logic: NaN/Inf-safe clamps.</summary>
    public static class Num
    {
        public static float Clamp(float v, float lo, float hi) => float.IsNaN(v) ? lo : (float.IsInfinity(v) ? (v > 0 ? hi : lo) : Math.Min(hi, Math.Max(lo, v)));
        public static float Clamp01(float v) => Clamp(v, 0f, 1f);
    }

    /// <summary>
    /// C06 balance hooks: every number a playtest (H-5) is likely to change, with its default. The defaults ARE today's behaviour (a test pins this).
    /// All values PROVISIONAL. See Documentation/STATIONS_TUNING.md. Pure C#.
    /// </summary>
    public static class StationDefaults
    {
        // navigator
        public const float ManualLookAheadM = 300f, AutoLookAheadM = 120f, DetourSecondsPerPoint = 120f;
        // conductor
        public const float DisputeTimeoutManned = 20f, DisputeTimeoutAuto = 8f;
        // door
        public const float DoorMoveSeconds = 1.5f, DoorMaxOpenSpeedMps = 1.0f, UnjamManned = 2f, UnjamAuto = 5f, DoorSafetyCloseSpeedMps = 5f;
        // mechanic
        public const float OverheatAt = 100f, TyreWearPerKm = 4f, HeatPerLoad = 2.5f, HeatPerMps = 0.02f, HeatPassiveCool = 1.2f, HeatMannedCool = 0.4f,
            FuelIdleBurnPerSec = 0.05f, FuelThrottleBurnPerSec = 0.15f, ServiceMaxSpeedMps = 0.5f, FuseBlowThrottle = 0.9f, FuseBlowHeatMargin = 10f,
            OverRevHeatPerSec = 1.5f, ClutchSlipHeatPerSec = 2f, FusePowerFactor = 0.5f, OverheatPowerFactor = 0.5f;
        // roof
        public const float SlideThresholdMps2 = 3.0f, StrappedThresholdMps2 = 9.0f, MannedForceFactor = 0.8f;
        // entertainer
        public const float PaAnnounceSec = 5f, PaCooldownSec = 15f, KaraokeNoise = 75f, RadioNoise = 45f, PaNoise = 60f, IdleNoise = 10f,
            RadioMatchMood = 0.04f, RadioMissMood = -0.01f, KaraokeMatchMood = 0.06f, KaraokeMissMood = -0.03f, PaMood = 0.02f, NoisePenaltyMood = -0.1f;
        // supervisor
        public const int StampsPerStop = 5; public const float RestCooldownSec = 60f, FatigueFullSec = 300f;
        // swap and Hot-Seat (C05)
        public const double SwapCooldownSeconds = 30.0, HotSeatWindowSeconds = 60.0; public const int StampsPerSeatChange = 2, StampsCompletionBonus = 5;
        // driver HUD
        public const float NearLimitFraction = 0.9f, OverLimitToleranceKph = 1f;
        // shift automation and feedback (DemoShift)
        public const float AutoStrapSec = 8f, ComplaintSec = 20f, UpheldCheer = 0.4f, WrongRulingUpset = 0.3f, AutoRepairSec = 10f, AutoDamageRepairSec = 20f, PaMoodBoost = 0.1f;
        // HUD text / Needs Board refresh period (DemoGame)
        public const float HudRefreshSeconds = 0.1f;
    }

    /// <summary>The live tuning table. Fields start at StationDefaults; set StationTuning.Active to a modified copy (Clone) to retune, Reset() to go back. Not thread safe, not networked: host and clients must run the same values.</summary>
    public sealed class StationTuning
    {
        public float ManualLookAheadM = StationDefaults.ManualLookAheadM, AutoLookAheadM = StationDefaults.AutoLookAheadM, DetourSecondsPerPoint = StationDefaults.DetourSecondsPerPoint;
        public float DisputeTimeoutManned = StationDefaults.DisputeTimeoutManned, DisputeTimeoutAuto = StationDefaults.DisputeTimeoutAuto;
        public float DoorMoveSeconds = StationDefaults.DoorMoveSeconds, DoorMaxOpenSpeedMps = StationDefaults.DoorMaxOpenSpeedMps, UnjamManned = StationDefaults.UnjamManned, UnjamAuto = StationDefaults.UnjamAuto, DoorSafetyCloseSpeedMps = StationDefaults.DoorSafetyCloseSpeedMps;
        public float OverheatAt = StationDefaults.OverheatAt, TyreWearPerKm = StationDefaults.TyreWearPerKm, HeatPerLoad = StationDefaults.HeatPerLoad, HeatPerMps = StationDefaults.HeatPerMps, HeatPassiveCool = StationDefaults.HeatPassiveCool, HeatMannedCool = StationDefaults.HeatMannedCool,
            FuelIdleBurnPerSec = StationDefaults.FuelIdleBurnPerSec, FuelThrottleBurnPerSec = StationDefaults.FuelThrottleBurnPerSec, ServiceMaxSpeedMps = StationDefaults.ServiceMaxSpeedMps, FuseBlowThrottle = StationDefaults.FuseBlowThrottle, FuseBlowHeatMargin = StationDefaults.FuseBlowHeatMargin,
            OverRevHeatPerSec = StationDefaults.OverRevHeatPerSec, ClutchSlipHeatPerSec = StationDefaults.ClutchSlipHeatPerSec, FusePowerFactor = StationDefaults.FusePowerFactor, OverheatPowerFactor = StationDefaults.OverheatPowerFactor;
        public float SlideThresholdMps2 = StationDefaults.SlideThresholdMps2, StrappedThresholdMps2 = StationDefaults.StrappedThresholdMps2, MannedForceFactor = StationDefaults.MannedForceFactor;
        public float PaAnnounceSec = StationDefaults.PaAnnounceSec, PaCooldownSec = StationDefaults.PaCooldownSec, KaraokeNoise = StationDefaults.KaraokeNoise, RadioNoise = StationDefaults.RadioNoise, PaNoise = StationDefaults.PaNoise, IdleNoise = StationDefaults.IdleNoise,
            RadioMatchMood = StationDefaults.RadioMatchMood, RadioMissMood = StationDefaults.RadioMissMood, KaraokeMatchMood = StationDefaults.KaraokeMatchMood, KaraokeMissMood = StationDefaults.KaraokeMissMood, PaMood = StationDefaults.PaMood, NoisePenaltyMood = StationDefaults.NoisePenaltyMood;
        public int StampsPerStop = StationDefaults.StampsPerStop; public float RestCooldownSec = StationDefaults.RestCooldownSec, FatigueFullSec = StationDefaults.FatigueFullSec;
        public double SwapCooldownSeconds = StationDefaults.SwapCooldownSeconds, HotSeatWindowSeconds = StationDefaults.HotSeatWindowSeconds; public int StampsPerSeatChange = StationDefaults.StampsPerSeatChange, StampsCompletionBonus = StationDefaults.StampsCompletionBonus;
        public float NearLimitFraction = StationDefaults.NearLimitFraction, OverLimitToleranceKph = StationDefaults.OverLimitToleranceKph;
        public float AutoStrapSec = StationDefaults.AutoStrapSec, ComplaintSec = StationDefaults.ComplaintSec, UpheldCheer = StationDefaults.UpheldCheer, WrongRulingUpset = StationDefaults.WrongRulingUpset, AutoRepairSec = StationDefaults.AutoRepairSec, AutoDamageRepairSec = StationDefaults.AutoDamageRepairSec, PaMoodBoost = StationDefaults.PaMoodBoost;
        public float HudRefreshSeconds = StationDefaults.HudRefreshSeconds;

        static StationTuning _active = new StationTuning();
        /// <summary>The table the logic reads. Never null: assigning null restores the defaults.</summary>
        public static StationTuning Active { get => _active; set => _active = value ?? new StationTuning(); }
        public static void Reset() => _active = new StationTuning();
        public StationTuning Clone() => (StationTuning)MemberwiseClone();
    }

    // ---------------------------------------------------------------- C10 Driver
    public struct DriverInput { public float Throttle, Brake, Steer; /** manual gearbox: one-tick shift pulses and clutch pedal 0..1 (ignored by automatic buses) */ public bool ShiftUp, ShiftDown; public float Clutch; }
    public struct DriverOutput { public float TargetSpeedMps, Steer; }

    /// <summary>Driver: manned = player input decides target speed (full authority, may exceed limit and be penalised); Clunky Auto = cruises at 60 percent of the limit with late braking.</summary>
    public sealed class DriverLogic
    {
        public const float MaxSpeedMps = 50f;
        float _speeding; public int SpeedingSeconds10 => (int)Math.Min(int.MaxValue / 2, Math.Round(_speeding * 10f));   // tenths of seconds above the limit while manned
        public DriverOutput Compute(DriverInput i, float speedLimitMps, float efficiency, float dt = 0f)
        {
            float lim = Num.Clamp(speedLimitMps, 0f, MaxSpeedMps), eff = Num.Clamp(efficiency, 0f, 1f);
            if (eff >= 0.999f)
            {
                float t = Num.Clamp01(i.Throttle) * MaxSpeedMps * (1f - Num.Clamp01(i.Brake));
                if (t > lim && dt > 0f) _speeding = Math.Min(1e8f, _speeding + dt);
                return new DriverOutput { TargetSpeedMps = Math.Min(MaxSpeedMps, t), Steer = float.IsNaN(i.Steer) ? 0f : Num.Clamp(i.Steer, -1f, 1f) };
            }
            return new DriverOutput { TargetSpeedMps = lim * eff, Steer = 0f };      // Clunky Auto: follows the route, no player steering
        }
    }

    // ---------------------------------------------------------------- C11 Navigator
    public struct DetourOption { public string Id; public float ExtraSeconds, Risk01, Reward01; }
    public struct CallOut { public string Key; public float DistanceMeters; }

    /// <summary>Navigator: call-outs for upcoming events within a look-ahead, and detour choice (manned picks best by score, auto always takes the default option 0).</summary>
    public sealed class NavigatorLogic
    {
        public const float ManualLookAheadM = StationDefaults.ManualLookAheadM, AutoLookAheadM = StationDefaults.AutoLookAheadM;
        readonly List<CallOut> _events = new List<CallOut>();
        public void SetEvents(IEnumerable<CallOut> events) { _events.Clear(); if (events != null) foreach (var e in events) if (e.Key != null && !float.IsNaN(e.DistanceMeters)) _events.Add(e); _events.Sort((a, b) => a.DistanceMeters.CompareTo(b.DistanceMeters)); }
        public List<CallOut> ActiveCallOuts(float busDistanceM, float efficiency)
        {
            var tn = StationTuning.Active; float look = efficiency >= 0.999f ? tn.ManualLookAheadM : tn.AutoLookAheadM; var r = new List<CallOut>();
            foreach (var e in _events) { float d = e.DistanceMeters - busDistanceM; if (d >= 0f && d <= look) r.Add(new CallOut { Key = e.Key, DistanceMeters = d }); }
            return r;
        }
        public static float Score(DetourOption o) => o.Reward01 - o.Risk01 - o.ExtraSeconds / StationTuning.Active.DetourSecondsPerPoint;
        public Result<int> Choose(IReadOnlyList<DetourOption> options, float efficiency)
        {
            if (options == null || options.Count == 0) return Result<int>.Fail(ErrorCode.InvalidArgument, "no options");
            if (efficiency < 0.999f) return Result<int>.Ok(0);
            int best = 0; for (int i = 1; i < options.Count; i++) if (Score(options[i]) > Score(options[best])) best = i; return Result<int>.Ok(best);
        }
    }

    // ---------------------------------------------------------------- C12 Conductor
    public enum DisputeState { None, Open, Resolved, Escalated }
    public sealed class FareTicket { public int PassengerId; public int Fare; public bool HasPass; public bool Disputes; public DisputeState Dispute; public float DisputeAge; }

    /// <summary>Conductor: fare collection with boarding order (pass holders first, then by arrival) and fare disputes that escalate (mood penalty) if not resolved in time.</summary>
    public sealed class ConductorLogic
    {
        public const float DisputeTimeoutManned = StationDefaults.DisputeTimeoutManned, DisputeTimeoutAuto = StationDefaults.DisputeTimeoutAuto;
        readonly List<FareTicket> _queue = new List<FareTicket>(); public int Collected { get; private set; } public int Escalations { get; private set; }
        public IReadOnlyList<FareTicket> Queue => _queue;
        public Result Enqueue(FareTicket t) { if (t == null || t.Fare < 0) return Result.Fail(ErrorCode.InvalidArgument, "ticket"); foreach (var x in _queue) if (x.PassengerId == t.PassengerId) return Result.Fail(ErrorCode.Duplicate, "passenger"); _queue.Add(t); return Result.Ok; }
        /// <summary>Next to serve: pass holders first, then FIFO. Passengers in an open dispute are skipped.</summary>
        public FareTicket Next() { FareTicket best = null; foreach (var t in _queue) { if (t.Dispute == DisputeState.Open) continue; if (best == null || (t.HasPass && !best.HasPass)) best = t; } return best; }
        public Result<int> ServeNext()
        {
            var t = Next(); if (t == null) return Result<int>.Fail(ErrorCode.InvalidState, "nobody to serve");
            if (t.Disputes && t.Dispute == DisputeState.None) { t.Dispute = DisputeState.Open; return Result<int>.Fail(ErrorCode.Denied, "dispute"); }
            _queue.Remove(t); int f = t.HasPass ? 0 : t.Fare; Collected += f; return Result<int>.Ok(f);
        }
        public Result Resolve(int passengerId, bool collectFare)
        {
            foreach (var t in _queue) if (t.PassengerId == passengerId && t.Dispute == DisputeState.Open) { t.Dispute = DisputeState.Resolved; _queue.Remove(t); if (collectFare) Collected += t.Fare; return Result.Ok; }
            return Result.Fail(ErrorCode.NotFound, "no open dispute");
        }
        public void Update(float dt, float efficiency, Action<int> onEscalate = null)
        {
            if (!(dt > 0f)) return; var tn = StationTuning.Active; float limit = efficiency >= 0.999f ? tn.DisputeTimeoutManned : tn.DisputeTimeoutAuto;
            for (int i = _queue.Count - 1; i >= 0; i--) { var t = _queue[i]; if (t.Dispute != DisputeState.Open) continue; t.DisputeAge += dt; if (t.DisputeAge >= limit) { t.Dispute = DisputeState.Escalated; Escalations++; _queue.RemoveAt(i); onEscalate?.Invoke(t.PassengerId); } }
        }
    }

    // ---------------------------------------------------------------- C13 Door operator
    public enum DoorState { Closed, Opening, Open, Closing, Jammed }

    /// <summary>Door operator: doors cannot open while moving, closing on an obstruction jams the door, unjamming is faster when manned, ramp needs an open door and a stopped bus.</summary>
    public sealed class DoorLogic
    {
        public const float MoveSeconds = StationDefaults.DoorMoveSeconds, MaxOpenSpeedMps = StationDefaults.DoorMaxOpenSpeedMps, UnjamManned = StationDefaults.UnjamManned, UnjamAuto = StationDefaults.UnjamAuto;
        public DoorState State { get; private set; } = DoorState.Closed; public bool RampDeployed { get; private set; } public float JamTimer { get; private set; }
        float _t; public int JamCount { get; private set; }
        /// <summary>The mechanism is broken (bus damage): it neither opens nor closes until it is cleared.</summary>
        public bool Stuck { get; set; }
        public Result Open(float busSpeedMps) { if (Stuck) return Result.Fail(ErrorCode.InvalidState, "stuck"); if (State == DoorState.Jammed) return Result.Fail(ErrorCode.InvalidState, "jammed"); if (!(busSpeedMps <= StationTuning.Active.DoorMaxOpenSpeedMps)) return Result.Fail(ErrorCode.Denied, "bus moving"); if (State == DoorState.Open || State == DoorState.Opening) return Result.Ok; State = DoorState.Opening; _t = 0; return Result.Ok; }
        public Result Close() { if (Stuck) return Result.Fail(ErrorCode.InvalidState, "stuck"); if (State == DoorState.Jammed) return Result.Fail(ErrorCode.InvalidState, "jammed"); if (RampDeployed) return Result.Fail(ErrorCode.Denied, "ramp out"); if (State == DoorState.Closed || State == DoorState.Closing) return Result.Ok; State = DoorState.Closing; _t = 0; return Result.Ok; }
        public Result SetRamp(bool deploy, float busSpeedMps) { if (deploy) { if (State != DoorState.Open) return Result.Fail(ErrorCode.InvalidState, "door not open"); if (!(busSpeedMps <= StationTuning.Active.DoorMaxOpenSpeedMps)) return Result.Fail(ErrorCode.Denied, "bus moving"); } RampDeployed = deploy; return Result.Ok; }
        /// <summary>Below 1: an upgraded door moves faster (DR-0017).</summary>
        public float MoveFactor = 1f;
        /// <summary>Above 1: a bent or struck door moves slower (crash damage).</summary>
        public float DamageFactor = 1f;
        public void Update(float dt, bool obstruction, float efficiency)
        {
            if (!(dt > 0f) || Stuck) return; var tn = StationTuning.Active;
            switch (State)
            {
                case DoorState.Opening: _t += dt; if (_t >= tn.DoorMoveSeconds * MoveFactor * DamageFactor) State = DoorState.Open; break;
                case DoorState.Closing: if (obstruction) { State = DoorState.Jammed; JamTimer = efficiency >= 0.999f ? tn.UnjamManned : tn.UnjamAuto; JamCount++; break; } _t += dt; if (_t >= tn.DoorMoveSeconds * MoveFactor * DamageFactor) State = DoorState.Closed; break;
                case DoorState.Jammed: JamTimer -= dt; if (JamTimer <= 0f) { JamTimer = 0f; State = DoorState.Open; } break;
            }
        }
        /// <summary>Force-close when bus starts moving fast (safety): returns true if state changed.</summary>
        public bool SafetyClose(float busSpeedMps) { if (!Stuck && busSpeedMps > StationTuning.Active.DoorSafetyCloseSpeedMps && (State == DoorState.Open || State == DoorState.Opening)) { RampDeployed = false; State = DoorState.Closing; _t = 0; return true; } return false; }
    }

    // ---------------------------------------------------------------- C14 Mechanic
    /// <summary>Mechanic: heat, fuel, tyres, fuse. Faults derate power; repair actions require the right condition.</summary>
    public sealed class MechanicLogic
    {
        public const float HeatMax = 120f, OverheatAt = StationDefaults.OverheatAt, FuelTank = 100f, TyreWearPerKm = StationDefaults.TyreWearPerKm;
        /// <summary>What the bus's upgrades take off burning, heating and tyre wear; 1 is the bus as delivered (DR-0017).</summary>
        public float FuelFactor = 1f, HeatFactor = 1f, WearFactor = 1f;
        /// <summary>Extra heat per second from a holed cooling system (crash damage).</summary>
        public float LeakHeatPerSec;
        public float Heat { get; private set; } = 60f; public float Fuel { get; private set; } = FuelTank; public float TyreHealth { get; private set; } = 100f; public bool FuseBlown { get; private set; }
        public bool Overheating => Heat >= StationTuning.Active.OverheatAt; public bool OutOfFuel => Fuel <= 0f; public bool TyreFlat => TyreHealth <= 0f;
        /// <summary>The played game buys its fuel (DR-0033): the host works out what is burned (<see cref="FuelTable"/>), <see cref="Update(float,float,float,float)"/>
        /// burns none itself and nothing refills the tank for free. Below <see cref="LowFuelAt"/> percent the engine starves.</summary>
        public bool MeteredFuel; public float LowFuelAt;
        float Starved => !MeteredFuel || Fuel >= LowFuelAt ? 1f : 0.6f + 0.4f * Fuel / LowFuelAt;
        /// <summary>Metered fuel only: take this much of the tank (percent), before the upgrades' saving.</summary>
        public void Burn(float percent) { if (MeteredFuel && percent > 0f) Fuel = Math.Max(0f, Fuel - percent * FuelFactor); }
        /// <summary>The tank as the company's books have it.</summary>
        public void SetFuel(float percent) => Fuel = Num.Clamp(percent, 0f, FuelTank);
        /// <summary>Power factor 0..1 applied to bus acceleration.</summary>
        public float PowerFactor => OutOfFuel || TyreFlat ? 0f : (FuseBlown ? StationTuning.Active.FusePowerFactor : 1f) * (Overheating ? StationTuning.Active.OverheatPowerFactor : 1f) * Starved;
        public void Update(float dt, float speedMps, float throttle01, float efficiency) => UpdateCore(dt, speedMps, throttle01, throttle01, efficiency, 0f);
        /// <summary>Drivetrain-aware heat (manual gearbox): heat follows the engine load (lugging in a high gear is hotter than the right gear), plus over-rev and clutch-slip penalties. Fuel and fuse still follow the throttle.</summary>
        public void Update(float dt, float speedMps, float throttle01, float efficiency, float engineLoad01, bool overRev, float clutchSlip01)
            => UpdateCore(dt, speedMps, throttle01, engineLoad01, efficiency, (overRev ? StationTuning.Active.OverRevHeatPerSec : 0f) + Num.Clamp01(clutchSlip01) * StationTuning.Active.ClutchSlipHeatPerSec);
        void UpdateCore(float dt, float speedMps, float throttle01, float heatLoad01, float efficiency, float extraHeatPerSec)
        {
            if (!(dt > 0f)) return; var tn = StationTuning.Active; float sp = Num.Clamp(speedMps, 0f, 50f), th = Num.Clamp01(throttle01), hl = Num.Clamp01(heatLoad01);
            Heat = Num.Clamp(Heat + dt * ((hl * tn.HeatPerLoad + sp * tn.HeatPerMps) * HeatFactor - tn.HeatPassiveCool - (efficiency >= 0.999f ? tn.HeatMannedCool : 0f) + extraHeatPerSec + LeakHeatPerSec), 20f, HeatMax);
            if (!MeteredFuel) Fuel = Math.Max(0f, Fuel - dt * (tn.FuelIdleBurnPerSec + th * tn.FuelThrottleBurnPerSec) * FuelFactor); TyreHealth = sp > 0f ? Math.Max(0f, TyreHealth - dt * sp / 1000f * tn.TyreWearPerKm * WearFactor) : TyreHealth;
            if (th > tn.FuseBlowThrottle && Heat > tn.OverheatAt + tn.FuseBlowHeatMargin) FuseBlown = true;
        }
        public Result Cool(float amount) { if (!(amount > 0f)) return Result.Fail(ErrorCode.InvalidArgument, "amount"); Heat = Math.Max(20f, Heat - amount); return Result.Ok; }
        public Result Refuel(float amount, float busSpeedMps) { if (!(Math.Abs(busSpeedMps) <= StationTuning.Active.ServiceMaxSpeedMps)) return Result.Fail(ErrorCode.Denied, "bus moving"); if (!(amount > 0f)) return Result.Fail(ErrorCode.InvalidArgument, "amount"); Fuel = Math.Min(FuelTank, Fuel + amount); return Result.Ok; }
        public Result ReplaceTyre(float busSpeedMps) { if (!(Math.Abs(busSpeedMps) <= StationTuning.Active.ServiceMaxSpeedMps)) return Result.Fail(ErrorCode.Denied, "bus moving"); TyreHealth = 100f; return Result.Ok; }
        /// <summary>A breakdown that happens TO the bus (a route event), not caused by driving.</summary>
        public void Fault(MechanicFault kind) { if (kind == MechanicFault.Fuse) FuseBlown = true; else if (kind == MechanicFault.Tyre) TyreHealth = 0f; else Heat = HeatMax; }
        public Result ReplaceFuse() { if (!FuseBlown) return Result.Fail(ErrorCode.InvalidState, "fuse ok"); FuseBlown = false; return Result.Ok; }
        /// <summary>A08: put the bus's condition back as a checkpoint had it.</summary>
        public void Restore(float heat, float fuel, float tyreHealth, bool fuseBlown) { Heat = Num.Clamp(heat, 20f, HeatMax); Fuel = Num.Clamp(fuel, 0f, FuelTank); TyreHealth = Num.Clamp(tyreHealth, 0f, 100f); FuseBlown = fuseBlown; }
    }

    // ---------------------------------------------------------------- C15 Roof operator
    public struct Luggage { public int Id; public float MassKg, HeightM; public bool Strapped; }

    /// <summary>Roof operator: luggage rack capacity and strapping; lurch can throw unstrapped luggage off; overhead hazards clip luggage taller than the clearance.</summary>
    public sealed class RoofLogic
    {
        public const int RackSlots = 8; public const float MaxRackMassKg = 200f, SlideThresholdMps2 = StationDefaults.SlideThresholdMps2, StrappedThresholdMps2 = StationDefaults.StrappedThresholdMps2;
        readonly List<Luggage> _items = new List<Luggage>(); public IReadOnlyList<Luggage> Items => _items; public int Lost { get; private set; }
        public float TotalMass { get { float m = 0; foreach (var l in _items) m += l.MassKg; return m; } }
        public Result Load(Luggage l) { if (!(l.MassKg > 0f) || !(l.HeightM > 0f)) return Result.Fail(ErrorCode.InvalidArgument, "luggage"); foreach (var x in _items) if (x.Id == l.Id) return Result.Fail(ErrorCode.Duplicate, "id"); if (_items.Count >= RackSlots) return Result.Fail(ErrorCode.QuotaExceeded, "rack full"); if (TotalMass + l.MassKg > MaxRackMassKg) return Result.Fail(ErrorCode.Denied, "too heavy"); _items.Add(l); return Result.Ok; }
        /// <summary>Takes a piece off the rack (its owner got off). False if it is not there.</summary>
        public bool Unload(int id) { for (int i = 0; i < _items.Count; i++) if (_items[i].Id == id) { _items.RemoveAt(i); return true; } return false; }
        public Result Strap(int id) { for (int i = 0; i < _items.Count; i++) if (_items[i].Id == id) { var l = _items[i]; l.Strapped = true; _items[i] = l; return Result.Ok; } return Result.Fail(ErrorCode.NotFound, "luggage"); }
        /// <summary>Apply lateral/longitudinal acceleration magnitude; returns ids lost this call. Manned (efficiency 1) halves the effective force via tension checks.</summary>
        public List<int> ApplyAcceleration(float accelMps2, float efficiency)
        {
            var lost = new List<int>(); float a = float.IsNaN(accelMps2) ? 0f : Math.Abs(Num.Clamp(accelMps2, -100f, 100f)) * (efficiency >= 0.999f ? StationTuning.Active.MannedForceFactor : 1f);
            for (int i = _items.Count - 1; i >= 0; i--) { var l = _items[i]; if (a > (l.Strapped ? StationTuning.Active.StrappedThresholdMps2 : StationTuning.Active.SlideThresholdMps2)) { lost.Add(l.Id); _items.RemoveAt(i); Lost++; } }
            return lost;
        }
        public List<int> ApplyHazard(float clearanceM) { var hit = new List<int>(); for (int i = _items.Count - 1; i >= 0; i--) if (_items[i].HeightM > clearanceM) { hit.Add(_items[i].Id); _items.RemoveAt(i); Lost++; } return hit; }
    }

    // ---------------------------------------------------------------- C16 Entertainer
    public enum EntertainerMode { Off, Radio, Karaoke, PA }
    /// <summary>Something that breaks on its own (route events).</summary>
    public enum MechanicFault { Fuse, Tyre, Overheat }

    /// <summary>Entertainer: radio, karaoke and PA change passenger mood by genre match. Karaoke raises noise; PA has a cooldown.</summary>
    public sealed class EntertainerLogic
    {
        public const float PaAnnounceSec = StationDefaults.PaAnnounceSec, PaCooldownSec = StationDefaults.PaCooldownSec, KaraokeNoise = StationDefaults.KaraokeNoise, RadioNoise = StationDefaults.RadioNoise;
        public EntertainerMode Mode { get; private set; } public int Genre { get; private set; } public float PaCooldown { get; private set; }
        public Result SetMode(EntertainerMode m, int genre = 0) { if (genre < 0 || genre > 4) return Result.Fail(ErrorCode.InvalidArgument, "genre"); if (m == EntertainerMode.PA && PaCooldown > 0f) return Result.Fail(ErrorCode.Denied, "pa cooldown"); Mode = m; Genre = genre; if (m == EntertainerMode.PA) PaCooldown = StationTuning.Active.PaCooldownSec; return Result.Ok; }
        public float NoiseLevel { get { var tn = StationTuning.Active; return Mode == EntertainerMode.Karaoke ? tn.KaraokeNoise : Mode == EntertainerMode.Radio ? tn.RadioNoise : Mode == EntertainerMode.PA ? tn.PaNoise : tn.IdleNoise; } }
        /// <summary>Mood delta per second for a passenger who likes preferredGenre (0..4) and tolerates noise up to noiseTolerance.</summary>
        public float MoodPerSecond(int preferredGenre, float noiseTolerance, float efficiency)
        {
            if (Mode == EntertainerMode.Off) return 0f; var tn = StationTuning.Active; float eff = Num.Clamp(efficiency, 0f, 1f); float baseGain = Mode == EntertainerMode.Radio ? (preferredGenre == Genre ? tn.RadioMatchMood : tn.RadioMissMood) : Mode == EntertainerMode.Karaoke ? (preferredGenre == Genre ? tn.KaraokeMatchMood : tn.KaraokeMissMood) : tn.PaMood;
            float noisePenalty = NoiseLevel > noiseTolerance ? tn.NoisePenaltyMood : 0f; return baseGain * eff + noisePenalty;
        }
        public void Update(float dt) { if (dt > 0f && PaCooldown > 0f) { PaCooldown = Math.Max(0f, PaCooldown - dt); var tn = StationTuning.Active; if (Mode == EntertainerMode.PA && PaCooldown < tn.PaCooldownSec - tn.PaAnnounceSec) Mode = EntertainerMode.Off; } }
    }

    // ---------------------------------------------------------------- C17 Supervisor
    public struct Violation { public int PassengerId; public string CardId; public bool Genuine; }

    /// <summary>Supervisor: rules on Rule Card disputes (stamp = uphold / deny), limited stamps per stop, and rest calls that reset operator fatigue.</summary>
    public sealed class SupervisorLogic
    {
        public const int StampsPerStop = StationDefaults.StampsPerStop; public const float RestCooldownSec = StationDefaults.RestCooldownSec;
        public int StampsLeft { get; private set; } = StationTuning.Active.StampsPerStop; public int Upheld { get; private set; } public int Overruled { get; private set; } public float RestCooldown { get; private set; }
        readonly Dictionary<ulong, float> _fatigue = new Dictionary<ulong, float>();
        public void NewStop() { StampsLeft = StationTuning.Active.StampsPerStop; }
        public Result Rule(Violation v, bool uphold)
        {
            if (v.CardId == null) return Result.Fail(ErrorCode.InvalidArgument, "card"); if (StampsLeft <= 0) return Result.Fail(ErrorCode.QuotaExceeded, "no stamps"); StampsLeft--;
            if (uphold == v.Genuine) Upheld++; else Overruled++; return Result.Ok;
        }
        public float Accuracy => Upheld + Overruled == 0 ? 1f : (float)Upheld / (Upheld + Overruled);
        public void TickFatigue(PlayerId p, float dt) { if (p.IsNone || !(dt > 0f)) return; _fatigue.TryGetValue(p.Value, out var f); _fatigue[p.Value] = Math.Min(1f, f + dt / Math.Max(1e-3f, StationTuning.Active.FatigueFullSec)); }
        public float Fatigue(PlayerId p) { _fatigue.TryGetValue(p.Value, out var f); return f; }
        public Result CallRest(PlayerId p) { if (p.IsNone) return Result.Fail(ErrorCode.InvalidArgument, "player"); if (RestCooldown > 0f) return Result.Fail(ErrorCode.Denied, "cooldown"); _fatigue[p.Value] = 0f; RestCooldown = StationTuning.Active.RestCooldownSec; return Result.Ok; }
        public void Update(float dt) { if (dt > 0f) RestCooldown = Math.Max(0f, RestCooldown - dt); }
    }
}