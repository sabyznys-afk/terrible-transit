using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;

namespace TerribleTransit.Passengers
{
    // D04: pluggable per-archetype behaviour models (strategy objects, pure C#, no engine references).
    // EVERY numeric constant in this file and in ArchetypeBehaviours.cs is PROVISIONAL (invented tuning, not from the design bible,
    // which only names the 16 archetypes). Final tuning belongs to D04a-c / D05. Nothing here was playtested.

    public enum SpotChoice : byte { None = 0, Seat, PrioritySeat, StandNearDoor, StandMid, StandRear }
    public enum EscalationAction : byte { None = 0, Complain, BlockDoor, LeaveEarly, CallSupervisor }

    /// <summary>What a passenger wants at the door. JumpPositions: queue places gained (pushes ahead) when positive, lost (lets others go first) when negative.</summary>
    public struct BoardingIntent
    {
        public float JumpPositions;
        public bool NeedsRamp, NeedsSeat, NeedsPrioritySeat;
    }

    /// <summary>
    /// Read-only snapshot of the disruptions/crowd an archetype reacts to; built once per step (no allocation).
    /// LurchG is the horizontal (X,Z) magnitude of IBusState.LocalAcceleration in g (Y assumed up). Noise is 0..100 (world key bus.noise).
    /// </summary>
    public readonly struct PassengerEnvironment
    {
        public readonly float LurchG, Noise, Occupancy;
        public readonly bool DoorJammed, RampDeployed;
        public readonly int SeatsFree, PrioritySeatsFree, CurrentStop, NearbyCount;

        public PassengerEnvironment(float lurchG, float noise, float occupancy, bool doorJammed, bool rampDeployed, int seatsFree, int prioritySeatsFree, int currentStop)
        {
            LurchG = Clamp(Finite(lurchG), 0f, MaxLurchG); Noise = Clamp(Finite(noise), 0f, 100f); Occupancy = Clamp(Finite(occupancy), 0f, 1f);
            DoorJammed = doorJammed; RampDeployed = rampDeployed; SeatsFree = Math.Max(0, seatsFree); PrioritySeatsFree = Math.Max(0, prioritySeatsFree); CurrentStop = currentStop;
            NearbyCount = (int)(Occupancy * NeighboursAtFullCrowd + 0.5f);
        }

        public const float MaxLurchG = 5f, Gravity = 9.81f, NeighboursAtFullCrowd = 6f;       // PROVISIONAL

        public static PassengerEnvironment ForBoarding(bool rampDeployed, int seatsFree, int prioritySeatsFree) => new PassengerEnvironment(0f, 0f, 0f, false, rampDeployed, seatsFree, prioritySeatsFree, -1);
        public PassengerEnvironment WithSeats(int seatsFree, int prioritySeatsFree) => new PassengerEnvironment(LurchG, Noise, Occupancy, DoorJammed, RampDeployed, seatsFree, prioritySeatsFree, CurrentStop);

        /// <summary>Builds the snapshot from the shared world dictionary (bus.noise, bus.door_jammed, bus.ramp_deployed; missing = 0/false) and optional bus state. NaN/Infinity anywhere reads as 0.</summary>
        public static PassengerEnvironment Build(IReadOnlyDictionary<string, float> world, IBusState bus, float occupancy, int seatsFree, int prioritySeatsFree, int currentStop)
        {
            float lurch = 0f;
            if (bus != null)
            {
                var a = bus.LocalAcceleration; float x = Finite(a.X), z = Finite(a.Z);
                lurch = (float)Math.Sqrt(x * x + z * z) / Gravity;
            }
            return new PassengerEnvironment(lurch, Read(world, "bus.noise"), occupancy, Read(world, "bus.door_jammed") > 0.5f, Read(world, "bus.ramp_deployed") > 0.5f, seatsFree, prioritySeatsFree, currentStop);
        }

        static float Read(IReadOnlyDictionary<string, float> w, string k) => w != null && w.TryGetValue(k, out var v) ? Finite(v) : 0f;
        internal static float Finite(float v) => float.IsNaN(v) || float.IsInfinity(v) ? 0f : v;
        static float Clamp(float v, float lo, float hi) => v < lo ? lo : v > hi ? hi : v;
    }

    /// <summary>Strategy for one archetype. Implementations must be stateless (shared singletons) and deterministic: randomness only via the supplied DeterministicRng.</summary>
    public interface IPassengerBehaviour
    {
        string ArchetypeId { get; }
        /// <summary>Queue behaviour: pushes ahead, waits for the ramp, needs a (priority) seat.</summary>
        BoardingIntent GetBoardingIntent(in PassengerEnvironment env);
        /// <summary>Seat or standing choice once aboard.</summary>
        SpotChoice ChooseSpot(in PassengerEnvironment env, DeterministicRng rng);
        /// <summary>Mood change per second from lurch / noise / door jam (added on top of the rule card).</summary>
        float DisruptionMoodRate(in PassengerEnvironment env);
        /// <summary>Mood change per second from neighbours / personal space.</summary>
        float CrowdMoodRate(in PassengerEnvironment env);
        /// <summary>What an AGITATED passenger does after angrySeconds of being agitated (complain, block door, leave early, call supervisor).</summary>
        EscalationAction Escalate(float mood, float angrySeconds, in PassengerEnvironment env);
        /// <summary>Stop index this passenger prefers to get off at, or -1 for none. At night, somebody who boards at or past it rides that many stops instead
        /// (see <see cref="PassengerBehaviours.DestinationFor"/>).</summary>
        int PreferredStop { get; }
        /// <summary>stopIndex is judged against <see cref="PreferredStop"/>: for a rider with a destination of their own the simulation shifts it, so that PreferredStop stands for that destination.</summary>
        bool WantsToAlight(int stopIndex, in PassengerEnvironment env);
    }

    /// <summary>Neutral baseline: no needs, no reactions. Also the base class of every archetype. Equivalent to the pre-D04 passenger.</summary>
    public class PassengerBehaviour : IPassengerBehaviour
    {
        public virtual string ArchetypeId => "neutral";
        public virtual BoardingIntent GetBoardingIntent(in PassengerEnvironment env) => default(BoardingIntent);
        public virtual SpotChoice ChooseSpot(in PassengerEnvironment env, DeterministicRng rng) => env.SeatsFree > 0 ? SpotChoice.Seat : SpotChoice.StandMid;
        public virtual float DisruptionMoodRate(in PassengerEnvironment env) => 0f;
        public virtual float CrowdMoodRate(in PassengerEnvironment env) => 0f;
        public virtual EscalationAction Escalate(float mood, float angrySeconds, in PassengerEnvironment env) => EscalationAction.None;
        public virtual int PreferredStop => -1;
        public virtual bool WantsToAlight(int stopIndex, in PassengerEnvironment env) => PreferredStop >= 0 && stopIndex == PreferredStop;

        protected static float Over(float v, float threshold) => v > threshold ? v - threshold : 0f;
    }

    /// <summary>Registry of shared behaviour singletons keyed by archetype id (case-sensitive, matches Rule Card archetype ids).</summary>
    public static class PassengerBehaviours
    {
        public static readonly IPassengerBehaviour Neutral = new PassengerBehaviour();
        static readonly Dictionary<string, IPassengerBehaviour> Map = Build();

        public static IReadOnlyCollection<string> ArchetypeIds => Map.Keys;
        public static IPassengerBehaviour For(string archetypeId) => archetypeId != null && Map.TryGetValue(archetypeId, out var b) ? b : Neutral;
        public static bool IsKnown(string archetypeId) => archetypeId != null && Map.ContainsKey(archetypeId);

        /// <summary>
        /// Where somebody boarding at <paramref name="boardStop"/> of a line of <paramref name="stopCount"/> stops gets off: always a later stop.
        /// A preferred stop still ahead is kept (one beyond the line means its end). At or past it, the preferred index is the length of the
        /// trip instead, counted round the stops still ahead. -1 = no stop of their own, or nothing ahead. No random numbers.
        /// </summary>
        public static int DestinationFor(int preferredStop, int boardStop, int stopCount)
        {
            int last = stopCount - 1, ahead = last - boardStop;
            if (preferredStop < 0 || boardStop < 0 || ahead <= 0) return -1;
            if (preferredStop > boardStop) return Math.Min(preferredStop, last);
            return boardStop + 1 + Math.Max(0, preferredStop - 1) % ahead;
        }

        static Dictionary<string, IPassengerBehaviour> Build()
        {
            var m = new Dictionary<string, IPassengerBehaviour>();
            foreach (var b in ArchetypeBehaviours.CreateAll()) m[b.ArchetypeId] = b;
            return m;
        }

        /// <summary>Applies a spot choice against live seat counters. Seat falls back to standing when full; PrioritySeat falls back to a normal seat, then standing.</summary>
        internal static SpotChoice Resolve(SpotChoice want, ref int normalFree, ref int priorityFree, out bool holdsSeat, out bool holdsPriority)
        {
            holdsSeat = false; holdsPriority = false;
            if (want == SpotChoice.PrioritySeat && priorityFree > 0) { priorityFree--; holdsSeat = holdsPriority = true; return SpotChoice.PrioritySeat; }
            if ((want == SpotChoice.Seat || want == SpotChoice.PrioritySeat) && normalFree > 0) { normalFree--; holdsSeat = true; return SpotChoice.Seat; }
            if (want == SpotChoice.StandNearDoor || want == SpotChoice.StandRear || want == SpotChoice.StandMid) return want;
            return SpotChoice.StandMid;
        }
    }
}
