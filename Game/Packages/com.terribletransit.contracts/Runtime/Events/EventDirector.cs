using System;
using System.Collections.Generic;

namespace TerribleTransit.Contracts
{
    public enum RecoveryKind { TowAndFine, WalkOfShameScooter, RestStop, NightQuietMode }

    /// <summary>
    /// ChaosDial and FriendlyForce ranges are ASSUMED 0..1 until E03 reads the original GDD (owner decision OD-04 in the register).
    /// </summary>
    public struct ShiftParams
    {
        public int ShiftSeed; public float ChaosDial; public float FriendlyForce; public int PlayerCount; public int Stage; public int PassengerCount; public float ShiftSeconds;
    }

    /// <summary>Data-only event definition (authored as ScriptableObject, converted to this DTO). 36 at 1.0 (F-071..F-074).</summary>
    public sealed class EventDefinition
    {
        public string Id;
        public int Weight = 1;
        public float CooldownSeconds;
        public int MinPlayers = 2, MaxPlayers = 8, MinStage = 1;
        public float MinChaos, DurationMin = 10f, DurationMax = 30f;
        public float BudgetCost = 1f;            // pacing budget units consumed
        public bool CanOverlap;
        public string TellVfxId;
        public string[] RequiredStations = Array.Empty<string>();
    }

    public readonly struct EventInstance
    {
        public readonly int InstanceId; public readonly string DefinitionId; public readonly uint StartTick; public readonly float Duration;
        public EventInstance(int id, string def, uint start, float dur) { InstanceId = id; DefinitionId = def; StartTick = start; Duration = dur; }
    }

    /// <summary>
    /// Event Director. HOST ONLY runs it; clients receive EventStarted/EventEnded messages.
    /// DETERMINISM (F-070): for identical (definitions, ShiftParams, tick sequence of Tick(dt) calls) the emitted stream and StreamHash are identical.
    /// No wall clock, no UnityEngine.Random, no iteration over unordered collections. Uses DeterministicRng.FromShiftSeed(seed,"events").
    /// RECOVERY (E09): ForceRecovery always succeeds when a shift is active (no-softlock guarantee); it preempts pacing and cancels
    /// events whose RequiredStations cannot be served.
    /// </summary>
    public interface IEventDirector
    {
        bool ShiftActive { get; }
        float PacingBudget { get; }
        IReadOnlyList<EventInstance> ActiveEvents { get; }
        IReadOnlyList<string> UpcomingEventIds { get; }       // ADVISORY preview (ignores budget/cooldown); never advances the real stream
        ulong StreamHash { get; }                             // rolling FNV-1a over (definitionId, startTick) of every emitted event

        Result RegisterDefinitions(IReadOnlyList<EventDefinition> defs);     // before BeginShift; duplicate ids => Duplicate
        Result BeginShift(ShiftParams p);                                    // InvalidState if already active
        void Tick(float dt);                                                 // fixed step recommended (1/30 s)
        void EndShift();                                                     // idempotent
        Result ForceRecovery(RecoveryKind kind, string reason);

        event Action<EventInstance> EventStarted;
        event Action<EventInstance, bool> EventEnded;                        // (instance, completedNormally)
        event Action<RecoveryKind, string> RecoveryForced;
    }
}
