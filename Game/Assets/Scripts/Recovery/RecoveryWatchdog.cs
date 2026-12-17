using System;
using TerribleTransit.Contracts;

namespace TerribleTransit.Recovery
{
    public enum RecoveryStep { None, WalkOfShame, RestStop, TowAndFine, TowToDepot, NightQuiet }
    public enum RecoveryReason { NoDriver, Stalled, Fatigue, NightPressure }

    /// <summary>What the watchdog looks at each step. Plain numbers, so it needs neither the engine nor the game.</summary>
    public struct RecoveryInput
    {
        public float Dt, BusDistanceM;
        /// <summary>First stop neither served nor passed, -1 when none is left.</summary>
        public int NextStop;
        /// <summary>Everyone who has ever boarded (aboard + delivered + left). Never goes down.</summary>
        public int Boarded;
        /// <summary>The shift (or the leg) is over: nothing left to recover.</summary>
        public bool Finished;
        public bool Parked, DriverManned, Docked, Night;
        public int ActiveEvents;
        /// <summary>Mean mood of those aboard, 0..1; pass 1 when nobody is aboard.</summary>
        public float AverageMood;
        /// <summary>Highest fatigue 0..1 among the manned stations.</summary>
        public float MaxFatigue;
    }

    public struct RecoveryOrder
    {
        public RecoveryStep Step; public RecoveryReason Reason;
        /// <summary>Cash the company pays; the caller never takes more than it has.</summary>
        public int Fine;
        /// <summary>For IEventDirector.ForceRecovery.</summary>
        public RecoveryKind Kind =>
            Step == RecoveryStep.WalkOfShame ? RecoveryKind.WalkOfShameScooter : Step == RecoveryStep.RestStop ? RecoveryKind.RestStop
            : Step == RecoveryStep.NightQuiet ? RecoveryKind.NightQuietMode : RecoveryKind.TowAndFine;
    }

    /// <summary>All numbers are PROVISIONAL (invented, not tuned by play).</summary>
    public sealed class RecoveryTuning
    {
        /// <summary>Driving this far counts as progress.</summary>
        public float ProgressM = 10f;
        /// <summary>Seconds without progress before each rung of the ladder.</summary>
        public float RestStopAfterSec = 45f, TowAfterSec = 90f, DepotAfterSec = 135f;
        /// <summary>Seconds a parked bus waits for a driver before Clunky Auto takes it.</summary>
        public float ScooterAfterSec = 30f;
        public int TowFine = 50, DepotFine = 100;
        public float TiredAt = 0.9f, RestCooldownSec = 120f;
        /// <summary>Night quiet: this many events at once, or any event while the mood is below NightMood.</summary>
        public int NightEvents = 2;
        public float NightMood = 0.35f, NightCooldownSec = 300f;
    }

    /// <summary>
    /// E09 no-softlock layer. One per shift (or level leg). Progress is driving on, a stop served or passed, or somebody boarding;
    /// all three are bounded in a shift, so a shift that stops making them reaches the last rung (tow to the depot, which ends it)
    /// after <see cref="RecoveryTuning.DepotAfterSec"/>. Every shift therefore ends whatever broke. Deterministic: no clock, no randomness.
    /// Rungs: rest stop (Clunky Auto takes over the blocking stations), Tow and Fine (repairs everything), tow to the depot.
    /// </summary>
    public sealed class RecoveryWatchdog
    {
        readonly RecoveryTuning _k;
        float _stalled, _noDriver, _restCooldown, _nightCooldown, _anchorM;
        int _nextStop, _boarded, _rung;
        bool _started;

        public RecoveryWatchdog(RecoveryTuning tuning = null) { _k = tuning ?? new RecoveryTuning(); }

        public float StalledSec => _stalled;
        /// <summary>The bus was towed to the depot: the shift is over and the watchdog gives no more orders.</summary>
        public bool TowedToDepot { get; private set; }

        /// <summary>At most one order per step; false when there is nothing to do.</summary>
        public bool Tick(in RecoveryInput i, out RecoveryOrder order)
        {
            order = default;
            float dt = i.Dt > 0f && !float.IsInfinity(i.Dt) ? i.Dt : 0f;
            if (dt <= 0f || i.Finished || TowedToDepot) return false;
            _restCooldown = Math.Max(0f, _restCooldown - dt); _nightCooldown = Math.Max(0f, _nightCooldown - dt);

            if (!_started) { _started = true; _anchorM = float.IsNaN(i.BusDistanceM) ? 0f : i.BusDistanceM; _nextStop = i.NextStop; _boarded = i.Boarded; }
            bool progress = false;
            if (i.BusDistanceM - _anchorM >= _k.ProgressM) { _anchorM = i.BusDistanceM; progress = true; }
            if (i.NextStop != _nextStop) { _nextStop = i.NextStop; progress = true; }
            if (i.Boarded > _boarded) { _boarded = i.Boarded; progress = true; }
            if (progress) { _stalled = 0f; _rung = 0; } else _stalled += dt;

            _noDriver = i.Parked && !i.DriverManned ? _noDriver + dt : 0f;

            if (_rung < 3 && _stalled >= _k.DepotAfterSec) { _rung = 3; TowedToDepot = true; return Give(out order, RecoveryStep.TowToDepot, RecoveryReason.Stalled, _k.DepotFine); }
            if (_rung < 2 && _stalled >= _k.TowAfterSec) { _rung = 2; return Give(out order, RecoveryStep.TowAndFine, RecoveryReason.Stalled, _k.TowFine); }
            if (_noDriver >= _k.ScooterAfterSec) { _noDriver = 0f; return Give(out order, RecoveryStep.WalkOfShame, RecoveryReason.NoDriver, 0); }
            if (_rung < 1 && _stalled >= _k.RestStopAfterSec) { _rung = 1; return Give(out order, RecoveryStep.RestStop, RecoveryReason.Stalled, 0); }
            if (i.Docked && i.MaxFatigue >= _k.TiredAt && _restCooldown <= 0f) { _restCooldown = _k.RestCooldownSec; return Give(out order, RecoveryStep.RestStop, RecoveryReason.Fatigue, 0); }
            if (i.Night && _nightCooldown <= 0f && (i.ActiveEvents >= _k.NightEvents || (i.ActiveEvents > 0 && i.AverageMood < _k.NightMood)))
            { _nightCooldown = _k.NightCooldownSec; return Give(out order, RecoveryStep.NightQuiet, RecoveryReason.NightPressure, 0); }
            return false;
        }

        static bool Give(out RecoveryOrder order, RecoveryStep step, RecoveryReason reason, int fine)
        {
            order = new RecoveryOrder { Step = step, Reason = reason, Fine = fine };
            return true;
        }
    }
}
