using System.Collections.Generic;
using TerribleTransit.Contracts;

namespace TerribleTransit.Passengers
{
    /// <summary>
    /// The 16 archetype strategies. Personalities are INVENTED from the names only (the design bible lists names, no traits) and every number is PROVISIONAL.
    /// Each class changes decision logic, not just a multiplier: who queue-jumps, who needs the ramp, where they stand, what they do when angry, when they get off.
    /// </summary>
    public static class ArchetypeBehaviours
    {
        public static IPassengerBehaviour[] CreateAll() => new IPassengerBehaviour[]
        {
            new Carl(), new Gertrude(), new Zed(), new Brad(), new Stan(), new Sally(), new Chad(), new Karen(),
            new RonAndRhonda(), new Tina(), new Ian(), new Sid(), new Rita(), new Pete(), new Frank(), new Cathy(),
        };

        // Habitual commuter: always stands by the door, thick-skinned about lurches, grumbles late, gets off at his stop.
        sealed class Carl : PassengerBehaviour
        {
            public override string ArchetypeId => "carl";
            public override SpotChoice ChooseSpot(in PassengerEnvironment env, DeterministicRng rng) => SpotChoice.StandNearDoor;
            public override float DisruptionMoodRate(in PassengerEnvironment env) => -0.05f * Over(env.LurchG, 0.4f);
            public override EscalationAction Escalate(float mood, float t, in PassengerEnvironment env) => t >= 8f ? EscalationAction.Complain : EscalationAction.None;
            public override int PreferredStop => 3;
        }

        // Elderly: needs the priority seat, terrified of hard braking, complains then calls the supervisor.
        sealed class Gertrude : PassengerBehaviour
        {
            public override string ArchetypeId => "gertrude";
            public override BoardingIntent GetBoardingIntent(in PassengerEnvironment env) => new BoardingIntent { NeedsSeat = true, NeedsPrioritySeat = true };
            public override SpotChoice ChooseSpot(in PassengerEnvironment env, DeterministicRng rng) => SpotChoice.PrioritySeat;
            public override float DisruptionMoodRate(in PassengerEnvironment env) => -0.5f * env.LurchG - 0.003f * Over(env.Noise, 60f);
            public override EscalationAction Escalate(float mood, float t, in PassengerEnvironment env) => t >= 15f ? EscalationAction.CallSupervisor : t >= 5f ? EscalationAction.Complain : EscalationAction.None;
            public override int PreferredStop => 5;
        }

        // Loner: retreats to the rear, restless (rng), hates neighbours, simply leaves when angry.
        sealed class Zed : PassengerBehaviour
        {
            public override string ArchetypeId => "zed";
            public override SpotChoice ChooseSpot(in PassengerEnvironment env, DeterministicRng rng) => rng.NextFloat() < 0.25f ? SpotChoice.StandMid : SpotChoice.StandRear;
            public override float CrowdMoodRate(in PassengerEnvironment env) => -0.04f * env.NearbyCount;
            public override EscalationAction Escalate(float mood, float t, in PassengerEnvironment env) => t >= 10f ? EscalationAction.LeaveEarly : EscalationAction.None;
        }

        // Rowdy: shoves ahead, enjoys lurches, thrives in a crowd, blocks the door when finally angry.
        sealed class Brad : PassengerBehaviour
        {
            public override string ArchetypeId => "brad";
            public override BoardingIntent GetBoardingIntent(in PassengerEnvironment env) => new BoardingIntent { JumpPositions = 4f };
            public override SpotChoice ChooseSpot(in PassengerEnvironment env, DeterministicRng rng) => rng.NextFloat() < 0.3f ? SpotChoice.StandNearDoor : (env.SeatsFree > 0 ? SpotChoice.Seat : SpotChoice.StandMid);
            public override float DisruptionMoodRate(in PassengerEnvironment env) => 0.1f * env.LurchG;
            public override float CrowdMoodRate(in PassengerEnvironment env) => 0.03f * env.NearbyCount;
            public override EscalationAction Escalate(float mood, float t, in PassengerEnvironment env) => t >= 12f ? EscalationAction.BlockDoor : EscalationAction.None;
            public override int PreferredStop => 2;
        }

        // Stickler: must sit, furious at a jammed door, calls the supervisor fast.
        sealed class Stan : PassengerBehaviour
        {
            public override string ArchetypeId => "stan";
            public override BoardingIntent GetBoardingIntent(in PassengerEnvironment env) => new BoardingIntent { NeedsSeat = true };
            public override float DisruptionMoodRate(in PassengerEnvironment env) => (env.DoorJammed ? -0.15f : 0f) - 0.1f * env.LurchG;
            public override EscalationAction Escalate(float mood, float t, in PassengerEnvironment env) => t >= 6f ? EscalationAction.CallSupervisor : EscalationAction.None;
            public override int PreferredStop => 4;
        }

        // Exhausted night-shifter: needs a seat, noise-sensitive, oversleeps her stop when it is quiet.
        sealed class Sally : PassengerBehaviour
        {
            public override string ArchetypeId => "sally";
            public override BoardingIntent GetBoardingIntent(in PassengerEnvironment env) => new BoardingIntent { NeedsSeat = true };
            public override float DisruptionMoodRate(in PassengerEnvironment env) => -0.004f * Over(env.Noise, 30f) - 0.15f * env.LurchG;
            public override EscalationAction Escalate(float mood, float t, in PassengerEnvironment env) => t >= 20f ? EscalationAction.Complain : EscalationAction.None;
            public override int PreferredStop => 6;
            public override bool WantsToAlight(int stop, in PassengerEnvironment env) => stop == 6 ? env.Noise >= 20f : stop == 7;
        }

        // Entitled: barges to the front, grabs the priority seat, blocks the door quickly.
        sealed class Chad : PassengerBehaviour
        {
            public override string ArchetypeId => "chad";
            public override BoardingIntent GetBoardingIntent(in PassengerEnvironment env) => new BoardingIntent { JumpPositions = 6f };
            public override SpotChoice ChooseSpot(in PassengerEnvironment env, DeterministicRng rng) => SpotChoice.PrioritySeat;
            public override float DisruptionMoodRate(in PassengerEnvironment env) => -0.05f * env.LurchG;
            public override EscalationAction Escalate(float mood, float t, in PassengerEnvironment env) => t >= 4f ? EscalationAction.BlockDoor : EscalationAction.None;
            public override int PreferredStop => 1;
        }

        // Demanding: nudges ahead, demands a seat, complains almost at once then escalates.
        sealed class Karen : PassengerBehaviour
        {
            public override string ArchetypeId => "karen";
            public override BoardingIntent GetBoardingIntent(in PassengerEnvironment env) => new BoardingIntent { JumpPositions = 2f, NeedsSeat = true };
            public override float DisruptionMoodRate(in PassengerEnvironment env) => -0.1f * env.LurchG - (env.DoorJammed ? 0.12f : 0f) - 0.003f * Over(env.Noise, 40f);
            public override EscalationAction Escalate(float mood, float t, in PassengerEnvironment env) => t >= 5f ? EscalationAction.CallSupervisor : t >= 2f ? EscalationAction.Complain : EscalationAction.None;
            public override int PreferredStop => 10;
        }

        // Inseparable pair: want two seats together or stand together, clutch each other in lurches, need elbow room in a crush.
        sealed class RonAndRhonda : PassengerBehaviour
        {
            public override string ArchetypeId => "ron_and_rhonda";
            public override SpotChoice ChooseSpot(in PassengerEnvironment env, DeterministicRng rng) => env.SeatsFree >= 2 ? SpotChoice.Seat : SpotChoice.StandMid;
            public override float DisruptionMoodRate(in PassengerEnvironment env) => -0.2f * env.LurchG;
            public override float CrowdMoodRate(in PassengerEnvironment env) => env.NearbyCount > 3 ? -0.05f * env.NearbyCount : 0f;
            public override EscalationAction Escalate(float mood, float t, in PassengerEnvironment env) => t >= 9f ? EscalationAction.Complain : EscalationAction.None;
            public override int PreferredStop => 8;
        }

        // Claustrophobic tourist: panics at a jammed door and bolts.
        sealed class Tina : PassengerBehaviour
        {
            public override string ArchetypeId => "tina";
            public override SpotChoice ChooseSpot(in PassengerEnvironment env, DeterministicRng rng) => env.SeatsFree > 0 ? SpotChoice.Seat : SpotChoice.StandNearDoor;
            public override float DisruptionMoodRate(in PassengerEnvironment env) => env.DoorJammed ? -0.3f : 0f;
            public override EscalationAction Escalate(float mood, float t, in PassengerEnvironment env) => env.DoorJammed && t >= 3f ? EscalationAction.LeaveEarly : t >= 15f ? EscalationAction.Complain : EscalationAction.None;
            public override int PreferredStop => 7;
        }

        // Introvert: rear corner, strongly crowd averse, bails out of a packed bus.
        sealed class Ian : PassengerBehaviour
        {
            public override string ArchetypeId => "ian";
            public override SpotChoice ChooseSpot(in PassengerEnvironment env, DeterministicRng rng) => SpotChoice.StandRear;
            public override float CrowdMoodRate(in PassengerEnvironment env) => -0.08f * env.NearbyCount;
            public override EscalationAction Escalate(float mood, float t, in PassengerEnvironment env) => env.Occupancy > 0.7f && t >= 2f ? EscalationAction.LeaveEarly : t >= 12f ? EscalationAction.Complain : EscalationAction.None;
            public override int PreferredStop => 9;
        }

        // Shady: lets everyone else board first, lurks mid-aisle, blocks the door, never calls the supervisor.
        sealed class Sid : PassengerBehaviour
        {
            public override string ArchetypeId => "sid";
            public override BoardingIntent GetBoardingIntent(in PassengerEnvironment env) => new BoardingIntent { JumpPositions = -3f };
            public override SpotChoice ChooseSpot(in PassengerEnvironment env, DeterministicRng rng) => SpotChoice.StandMid;
            public override float DisruptionMoodRate(in PassengerEnvironment env) => -0.1f * env.LurchG;
            public override float CrowdMoodRate(in PassengerEnvironment env) => -0.02f * env.NearbyCount;
            public override EscalationAction Escalate(float mood, float t, in PassengerEnvironment env) => t >= 7f ? EscalationAction.BlockDoor : EscalationAction.None;
            public override int PreferredStop => 11;
        }

        // Wheelchair user: cannot board without the ramp, uses the priority bay, very lurch-sensitive.
        sealed class Rita : PassengerBehaviour
        {
            public override string ArchetypeId => "rita";
            public override BoardingIntent GetBoardingIntent(in PassengerEnvironment env) => new BoardingIntent { NeedsRamp = true, NeedsSeat = true, NeedsPrioritySeat = true };
            public override SpotChoice ChooseSpot(in PassengerEnvironment env, DeterministicRng rng) => SpotChoice.PrioritySeat;
            public override float DisruptionMoodRate(in PassengerEnvironment env) => -0.35f * env.LurchG;
            public override EscalationAction Escalate(float mood, float t, in PassengerEnvironment env) => t >= 10f ? EscalationAction.CallSupervisor : t >= 4f ? EscalationAction.Complain : EscalationAction.None;
            public override int PreferredStop => 12;
        }

        // Parent with a pram: needs the ramp, stays mid-aisle with the pram, noise louder than the radio (45) wakes the baby, gives up and leaves.
        sealed class Pete : PassengerBehaviour
        {
            public override string ArchetypeId => "pete";
            public override BoardingIntent GetBoardingIntent(in PassengerEnvironment env) => new BoardingIntent { NeedsRamp = true };
            public override SpotChoice ChooseSpot(in PassengerEnvironment env, DeterministicRng rng) => SpotChoice.StandMid;
            public override float DisruptionMoodRate(in PassengerEnvironment env) => -0.006f * Over(env.Noise, 45f) - 0.25f * env.LurchG;
            public override EscalationAction Escalate(float mood, float t, in PassengerEnvironment env) => t >= 16f ? EscalationAction.LeaveEarly : t >= 8f ? EscalationAction.Complain : EscalationAction.None;
            public override int PreferredStop => 13;
        }

        // Retired driver: back-seat driver. Judges lurches sharply (only past a small threshold), only ever complains.
        sealed class Frank : PassengerBehaviour
        {
            public override string ArchetypeId => "frank";
            public override float DisruptionMoodRate(in PassengerEnvironment env) => -0.2f * Over(env.LurchG, 0.25f) - (env.DoorJammed ? 0.05f : 0f);
            public override EscalationAction Escalate(float mood, float t, in PassengerEnvironment env) => t >= 3f ? EscalationAction.Complain : EscalationAction.None;
        }

        // Chatterbox: loves company, shrugs off noise, never escalates, rides to the end of the line.
        sealed class Cathy : PassengerBehaviour
        {
            public override string ArchetypeId => "cathy";
            public override float DisruptionMoodRate(in PassengerEnvironment env) => -0.02f * env.LurchG;
            public override float CrowdMoodRate(in PassengerEnvironment env) => 0.05f * env.NearbyCount;
            public override int PreferredStop => 14;
        }
    }
}
