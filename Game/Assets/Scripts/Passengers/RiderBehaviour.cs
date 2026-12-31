using System;
using TerribleTransit.Contracts;

namespace TerribleTransit.Passengers
{
    /// <summary>A behaviour that takes longer or shorter than standard to get from the door to a place.</summary>
    public interface IBoardingPace { float BoardingPace { get; } }

    public enum JourneyReason : byte { Work, Home, School, University, Shopping, Leisure, Sightseeing, Medical, Travel, NightOut, Event, Errand }

    /// <summary>
    /// EX-P: one rider's behaviour: the segment (needs, place, patience) laid over the archetype (temperament, quirks).
    /// Immutable, one per rider. Pass it to the four-argument <see cref="PassengerAgent"/> constructor; the archetype id, and so the
    /// figure and everything on the wire, stays as it was. Deterministic: randomness only through the supplied generator.
    /// </summary>
    public sealed class RiderBehaviour : IPassengerBehaviour, IBoardingPace
    {
        readonly IPassengerBehaviour _person;
        public RiderProfile Profile { get; }
        public JourneyReason Reason { get; }
        /// <summary>Stop index of this rider's journey, -1 = the archetype's own.</summary>
        public int Destination { get; }

        public RiderBehaviour(RiderSegment segment, string lookId, int destination, JourneyReason reason)
        {
            Profile = RiderProfiles.For(segment); _person = PassengerBehaviours.For(lookId);
            Destination = destination; Reason = reason;
        }

        public string ArchetypeId => _person.ArchetypeId;
        public float BoardingPace => Profile.BoardFactor;

        public BoardingIntent GetBoardingIntent(in PassengerEnvironment env)
        {
            var own = _person.GetBoardingIntent(env);
            var seat = Profile.Seat;
            return new BoardingIntent
            {
                JumpPositions = Profile.QueueJump + 0.5f * own.JumpPositions,
                // only the segment decides who is stuck without the ramp; Assisted riders are judged by AccessRules
                NeedsRamp = Profile.StepFree == StepFreeNeed.Required,
                NeedsSeat = seat == SeatPreference.PrioritySeat || seat == SeatPreference.AccessibleBay || seat == SeatPreference.NeedsSeat,
                NeedsPrioritySeat = seat == SeatPreference.PrioritySeat || seat == SeatPreference.AccessibleBay,
            };
        }

        public SpotChoice ChooseSpot(in PassengerEnvironment env, DeterministicRng rng)
        {
            switch (Profile.Seat)
            {
                case SeatPreference.PrioritySeat:
                case SeatPreference.AccessibleBay: return SpotChoice.PrioritySeat;
                case SeatPreference.NeedsSeat: return SpotChoice.Seat;
                case SeatPreference.ByDoor:
                    // a short ride on your feet by the door, unless the bus is nearly empty
                    return env.SeatsFree > 0 && env.Occupancy < 0.3f && rng.NextFloat() < 0.5f ? SpotChoice.Seat : SpotChoice.StandNearDoor;
                case SeatPreference.Rear: return env.SeatsFree > 0 ? SpotChoice.Seat : SpotChoice.StandRear;
                default: return env.SeatsFree > 0 ? SpotChoice.Seat : SpotChoice.StandMid;
            }
        }

        public float DisruptionMoodRate(in PassengerEnvironment env)
        {
            float noise = env.Noise > Profile.NoiseThreshold ? (env.Noise - Profile.NoiseThreshold) * Profile.NoiseSensitivity : 0f;
            return _person.DisruptionMoodRate(env) * Profile.JoltSensitivity - noise;
        }

        public float CrowdMoodRate(in PassengerEnvironment env) => _person.CrowdMoodRate(env) - Profile.CrowdSensitivity * env.NearbyCount;

        public EscalationAction Escalate(float mood, float angrySeconds, in PassengerEnvironment env)
        {
            var act = _person.Escalate(mood, angrySeconds * Profile.Temper, env);
            if (act == EscalationAction.None && angrySeconds >= Profile.ComplainAfterSec) act = EscalationAction.Complain;
            // nobody who needs the ramp can storm off between stops
            if (act == EscalationAction.LeaveEarly && Profile.StepFree == StepFreeNeed.Required) act = EscalationAction.CallSupervisor;
            return act;
        }

        public int PreferredStop => Destination >= 0 ? Destination : _person.PreferredStop;

        public bool WantsToAlight(int stopIndex, in PassengerEnvironment env)
        {
            if (Destination < 0) return _person.WantsToAlight(stopIndex, env);
            // the character's quirks about their own stop (oversleeping) carry over to this journey
            return _person.PreferredStop >= 0 ? _person.WantsToAlight(stopIndex - Destination + _person.PreferredStop, env) : stopIndex == Destination;
        }

        /// <summary>The segment behind an agent; false for a passenger made the old way.</summary>
        public static bool TryProfile(PassengerAgent a, out RiderProfile profile)
        {
            profile = (a?.Behaviour as RiderBehaviour)?.Profile;
            return profile != null;
        }

        public static string JourneyKey(JourneyReason reason) => "passengers.journey." + reason.ToString().ToLowerInvariant();
        public static string SegmentKey(RiderSegment segment) => "passengers.segment." + segment.ToString().ToLowerInvariant();
    }
}
