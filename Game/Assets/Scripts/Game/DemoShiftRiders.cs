using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;
using TerribleTransit.Passengers;

namespace TerribleTransit.Game
{
    /// <summary>
    /// The shift's riders with segments (PASSENGERS.md): who waits where depends on the time and the place, each segment has its
    /// own pace through the door, journey and complaints. Opt-in; a shift that never calls <see cref="UseRiders"/> is unchanged.
    /// Pure C#.
    /// </summary>
    public sealed partial class DemoShift
    {
        Dictionary<int, RiderSpec> _riders;
        RiderReactions _reactions;
        /// <summary>How far behind the timetable the bus is now, seconds; the game says. Zero where there is no timetable.</summary>
        public float LatenessSec { get; set; }
        /// <summary>A rider says something about the service. It also goes on the supervisor's desk.</summary>
        public event Action<RiderComplaint> RiderComplained;
        public bool HasRiders => _riders != null;

        /// <summary>
        /// Before the first tick, by day: the waiting crowd becomes riders. With <paramref name="keepCounts"/> every stop keeps the
        /// number it has (a fixed line says how busy its stops are); else time and place raise or lower it. The same seed and
        /// context give the same riders, so a resumed shift finds them again.
        /// </summary>
        public void UseRiders(ulong seed, in DemandContext context, IReadOnlyList<PlaceKind> places, bool keepCounts)
        {
            if (Night != null || _riders != null) return;
            if (places == null || places.Count != _stops.Length) throw new ArgumentException("one place per stop", nameof(places));
            _riders = new Dictionary<int, RiderSpec>();
            Boardings = new BoardingLog();
            int next = 1;
            for (int s = 0; s + 1 < _stops.Length; s++)
            {
                float count = _waiting[s].Count;
                if (keepCounts) count /= RiderDemand.CrowdFactor(context, places[s]);
                _waiting[s].Clear();
                foreach (var spec in RiderDemand.AtStop(seed, context, places, s, count, next, false))
                {
                    _riders[spec.Id] = spec;
                    _waiting[s].Add(spec.CreateAgent(Card));
                    Boardings.Move(spec.Id, Berth.Waiting, s);
                    next = spec.Id + 1;
                }
            }
            _nextId = next;
            var waiting = new List<int>(); foreach (var list in _waiting) foreach (var a in list) waiting.Add(a.Id);
            VipId = waiting.Count == 0 ? -1 : waiting[Math.Min(waiting.Count - 1, (int)(new DeterministicRng(seed ^ VipDraw).NextFloat() * waiting.Count))];
            _reactions = new RiderReactions();
            _reactions.Complained += OnRiderComplaint;
        }

        // Restore: the same rider as before the checkpoint, when this shift generated them
        PassengerAgent RiderAgain(int id, string look) =>
            _riders != null && _riders.TryGetValue(id, out var spec) && spec.Look == look ? spec.CreateAgent(Card) : null;

        void TickRiders(float dt, float lurch) =>
            _reactions?.Step(dt, Sim, LatenessSec, MaxAboard > 0 ? Aboard / (float)MaxAboard : 0f, lurch);

        void OnRiderComplaint(RiderComplaint complaint)
        {
            bool listed = false;
            foreach (var c in _complaints) listed |= c.PassengerId == complaint.PassengerId;
            if (!listed)
            {
                _world.TryGetValue("bus.speed", out var speed); _world.TryGetValue("bus.lurch", out var lurch);
                _complaints.Add(new Complaint { PassengerId = complaint.PassengerId, SpeedKph = speed * 3.6f, Lurch = lurch, Genuine = true });
            }
            RiderComplained?.Invoke(complaint);
        }
    }
}
