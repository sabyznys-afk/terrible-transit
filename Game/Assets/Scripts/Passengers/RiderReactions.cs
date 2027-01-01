using System;
using System.Collections.Generic;

namespace TerribleTransit.Passengers
{
    // EX-P: what riders make of the service (delays, crowding, no seat), how long they wait at a stop, and in what order they get off.
    // Every number is PROVISIONAL and ASSUMED.

    public enum ComplaintReason : byte { Late, Crowded, NoSeat, RoughRide, LeftBehind, NoBikeSpace, NotAccessible, SeatRefused }

    public readonly struct RiderComplaint
    {
        public readonly int PassengerId; public readonly RiderSegment Segment; public readonly ComplaintReason Reason;
        public RiderComplaint(int passengerId, RiderSegment segment, ComplaintReason reason) { PassengerId = passengerId; Segment = segment; Reason = reason; }
        public string LineKey => "passengers.complaint." + Reason.ToString().ToLowerInvariant();
    }

    /// <summary>
    /// Call <see cref="Step"/> beside the passenger simulation's own Step. Only riders with a segment react; each says each thing once.
    /// Deterministic, no random numbers.
    /// </summary>
    public sealed class RiderReactions
    {
        public const float ComplainBelowMood = 0.6f, MaxLateFactor = 3f, RoughLurchMps2 = 3.5f;
        public const float LateMoodFloor = 0.5f;     // late enough to complain, not to leave
        readonly HashSet<long> _said = new HashSet<long>();
        readonly Dictionary<int, float> _ceiling = new Dictionary<int, float>();
        public event Action<RiderComplaint> Complained;
        public int ComplaintCount => _said.Count;

        /// <param name="latenessSec">How far behind the timetable the bus is now.</param>
        /// <param name="lurchMps2">Horizontal acceleration of the bus now.</param>
        public void Step(float dt, PassengerSimulation sim, float latenessSec, float occupancy, float lurchMps2 = 0f)
        {
            if (sim == null || !(dt > 0f) || float.IsInfinity(dt)) return;
            var agents = sim.Agents;
            for (int i = 0; i < agents.Count; i++)
            {
                var a = agents[i];
                if (a.State == PassengerState.Alighted || a.State == PassengerState.Boarding || !RiderBehaviour.TryProfile(a, out var p)) continue;
                if (latenessSec > p.LateGraceSec)
                {
                    // grows with the delay, up to a cap
                    float factor = Math.Min(MaxLateFactor, 1f + (latenessSec - p.LateGraceSec) / 300f);
                    // a content rider cheers up far faster than lateness wears them down, so lateness also caps how cheerful they get
                    float ceiling = _ceiling.TryGetValue(a.Id, out var held) ? held : 1f;
                    _ceiling[a.Id] = ceiling = Math.Max(LateMoodFloor, ceiling - p.LateMoodPerMin / 60f * factor * dt);
                    if (a.Mood > ceiling) sim.AdjustMood(a.Id, ceiling - a.Mood);
                    if (a.Mood < ComplainBelowMood) Raise(a.Id, p.Segment, ComplaintReason.Late);
                }
                else _ceiling.Remove(a.Id);
                if (occupancy > p.BoardsUpToOccupancy - 0.1f && p.CrowdSensitivity >= 0.005f && a.Mood < ComplainBelowMood) Raise(a.Id, p.Segment, ComplaintReason.Crowded);
                if (a.SeatDenied) Raise(a.Id, p.Segment, ComplaintReason.NoSeat);
                if (lurchMps2 * p.JoltSensitivity > RoughLurchMps2) Raise(a.Id, p.Segment, ComplaintReason.RoughRide);
            }
        }

        /// <summary>For things seen at the kerb or by the crew: left behind, no bike space, seat not given up. False if already said.</summary>
        public bool Raise(int passengerId, RiderSegment segment, ComplaintReason reason)
        {
            if (!_said.Add(((long)passengerId << 8) | (byte)reason)) return false;
            Complained?.Invoke(new RiderComplaint(passengerId, segment, reason));
            return true;
        }

        /// <summary>The complaint that goes with leaving somebody at the kerb.</summary>
        public static ComplaintReason ReasonFor(AccessVerdict verdict) =>
            verdict == AccessVerdict.NoBikeSpace ? ComplaintReason.NoBikeSpace
            : verdict == AccessVerdict.BusTooFull || verdict == AccessVerdict.Ok ? ComplaintReason.LeftBehind
            : ComplaintReason.NotAccessible;

        /// <summary>Has somebody who has stood at a stop this long given up and gone?</summary>
        public static bool GivesUpWaiting(RiderSegment segment, float waitedSec) => waitedSec > RiderProfiles.For(segment).StopPatienceSec;
    }

    /// <summary>Who goes through the door when, and how long each takes.</summary>
    public static class DoorFlow
    {
        public static float BoardSeconds(PassengerAgent a) => BoardingFlow.DoorSecPerPassenger * (RiderBehaviour.TryProfile(a, out var p) ? p.BoardFactor : 1f);
        public static float AlightSeconds(PassengerAgent a) => BoardingFlow.DoorSecPerPassenger * (RiderBehaviour.TryProfile(a, out var p) ? p.AlightFactor : 1f);

        // the quick get out first, those who need the room or the ramp wait until the door is clear
        static int ExitRank(PassengerAgent a)
        {
            if (!RiderBehaviour.TryProfile(a, out var p)) return 2;
            switch (p.Segment)
            {
                case RiderSegment.InAHurry: return 0;
                case RiderSegment.Student: case RiderSegment.Commuter: case RiderSegment.OfficeWorker: return 1;
                case RiderSegment.Tourist: case RiderSegment.LuggageCarrier: case RiderSegment.Cyclist: return 3;
                case RiderSegment.Elderly: case RiderSegment.MobilityAid: return 4;
                case RiderSegment.ParentWithChild: return 5;
                case RiderSegment.WheelchairUser: return 6;
                default: return 2;
            }
        }

        /// <summary>A new list in the order the riders leave: by rank, then those standing by the door, then id.</summary>
        public static List<PassengerAgent> ExitOrder(IEnumerable<PassengerAgent> leaving)
        {
            var list = new List<PassengerAgent>(leaving ?? new PassengerAgent[0]);
            list.Sort((x, y) =>
            {
                int c = ExitRank(x).CompareTo(ExitRank(y)); if (c != 0) return c;
                c = (y.Spot == SpotChoice.StandNearDoor).CompareTo(x.Spot == SpotChoice.StandNearDoor);
                return c != 0 ? c : x.Id.CompareTo(y.Id);
            });
            return list;
        }
    }
}
