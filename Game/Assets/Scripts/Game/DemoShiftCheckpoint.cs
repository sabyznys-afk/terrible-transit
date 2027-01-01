using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;
using TerribleTransit.Passengers;
using TerribleTransit.Recovery;
using TerribleTransit.Sim;
using TerribleTransit.Stations;

namespace TerribleTransit.Game
{
    /// <summary>A08: the shift's part of a checkpoint.</summary>
    public sealed partial class DemoShift
    {
        int _restoredFares, _restoredDisputes;
        /// <summary>Mistakes on the roof and at the stamp desk made before a resume.</summary>
        public int RestoredMistakes { get; private set; }

        public void Capture(ShiftCheckpoint c)
        {
            c.StopDone = (bool[])_done.Clone();
            c.VipsDelivered = VipsDelivered; c.VipId = VipId;
            c.Delivered = Delivered; c.LeftAngry = LeftAngry; c.Missed = Missed; c.Fares = Fares; c.DisputesLost = DisputesLost;
            c.Mistakes = RestoredMistakes + Roof.Lost + Supervisor.Overruled + IncidentsIgnored;
            c.Heat = Mechanic.Heat; c.Fuel = Mechanic.Fuel; c.Tyres = Mechanic.TyreHealth; c.FuseBlown = Mechanic.FuseBlown;
            for (int i = 0; i < BusDamage.SystemCount; i++) c.Wear[i] = Damage.Wear((BusSystem)i);
            var owing = new HashSet<int>(); foreach (var ticket in Conductor.Queue) owing.Add(ticket.PassengerId);
            c.Passengers.Clear();
            foreach (var a in Sim.Agents) if (a.State != PassengerState.Alighted) c.Passengers.Add(Kept(a, -1, owing.Contains(a.Id)));
            foreach (var a in _pending) c.Passengers.Add(Kept(a, -1, false));       // let in at the door: they are on board
            for (int s = 0; s < _waiting.Length; s++) foreach (var a in _waiting[s]) c.Passengers.Add(Kept(a, s, false));
            c.Luggage.Clear();
            foreach (var l in Roof.Items) c.Luggage.Add(new CheckpointLuggage { Id = l.Id, MassKg = l.MassKg, HeightM = l.HeightM, Strapped = l.Strapped });
            c.DeliveredTypes.Clear(); c.DeliveredTypes.AddRange(_deliveredTypes);
            // the night draw itself is not saved: a resumed night rolls its own crowds and quiet times from here on
            c.Night = Night != null;
            if (Night == null) return;
            c.Calls = Calls; c.EverServed = (bool[])_everServed.Clone(); c.Called = (bool[])_called.Clone(); c.ReopenIn = (float[])_reopenIn.Clone();
        }

        static CheckpointPassenger Kept(PassengerAgent a, int stop, bool owes) =>
            new CheckpointPassenger { Id = a.Id, Archetype = a.ArchetypeId, Stop = stop, Mood = a.Mood, OwesFare = owes, Bound = a.Destination + 1 };

        /// <summary>Call on a shift that has not run yet, on the same line. False, and nothing changes, when the checkpoint does not fit.</summary>
        public bool Restore(ShiftCheckpoint c)
        {
            if (c?.StopDone == null || c.StopDone.Length != _stops.Length) return false;
            if (c.Night != (Night != null)) return false;      // a day is not a night
            if (c.Night && (c.EverServed?.Length != _stops.Length || c.Called?.Length != _stops.Length || c.ReopenIn?.Length != _stops.Length)) return false;
            var ids = new HashSet<int>();
            foreach (var p in c.Passengers) if (p.Stop < -1 || p.Stop >= _stops.Length || p.Bound < 0 || p.Bound > _stops.Length || p.Archetype == null || !ids.Add(p.Id)) return false;

            Array.Copy(c.StopDone, _done, _done.Length);
            VipsDelivered = c.VipsDelivered; VipId = c.VipId;      // the resumer's own draw would pick another
            Delivered = c.Delivered; LeftAngry = c.LeftAngry; Missed = c.Missed;
            _restoredFares = c.Fares; _restoredDisputes = c.DisputesLost; RestoredMistakes = c.Mistakes;
            Mechanic.Restore(c.Heat, c.Fuel, c.Tyres, c.FuseBlown);
            for (int i = 0; i < BusDamage.SystemCount; i++) Damage.Strain((BusSystem)i, c.Wear[i]);

            foreach (var list in _waiting) list.Clear();
            _pending.Clear();
            var aboard = new List<PassengerAgent>();
            var moods = new Dictionary<int, float>();
            var owing = new HashSet<int>();
            var bound = new Dictionary<int, int>();
            if (c.Night)
            {
                Calls = c.Calls; _ended = false;
                Array.Copy(c.EverServed, _everServed, _stops.Length); Array.Copy(c.Called, _called, _stops.Length); Array.Copy(c.ReopenIn, _reopenIn, _stops.Length);
            }
            foreach (var p in c.Passengers)
            {
                bound[p.Id] = p.Bound;
                var agent = RiderAgain(p.Id, p.Archetype) ?? new PassengerAgent(p.Id, p.Archetype, Card(p.Archetype, p.Id));
                _nextId = Math.Max(_nextId, p.Id + 1);
                moods[p.Id] = p.Mood;
                if (p.OwesFare) owing.Add(p.Id);
                if (p.Stop < 0) aboard.Add(agent); else _waiting[p.Stop].Add(agent);
            }
            // seats are handed out again the way boarding does it
            var queue = new List<PassengerAgent>(aboard);
            new BoardingFlow(SeatCount, Fare).RunQueue(queue, MaxAboard, AutoEfficiency, AutoEfficiency, true, _priority, _rng);
            // a rider keeps their destination; one without (let in at the door as it was saved) is bound onwards from the furthest stop served
            int from = -1; for (int i = 0; i < _stops.Length - 1; i++) if (_done[i]) from = i;
            foreach (var a in aboard) if (Sim.Add(a).IsOk) { Sim.AdjustMood(a.Id, moods[a.Id] - a.Mood); a.Destination = bound[a.Id] > 0 ? bound[a.Id] - 1 : DestinationFrom(a, from); }
            foreach (var list in _waiting) foreach (var a in list) SetMood(a, moods[a.Id]);
            foreach (var a in aboard) if (owing.Contains(a.Id)) Conductor.Enqueue(new FareTicket { PassengerId = a.Id, Fare = Fare });
            foreach (var l in c.Luggage)
            {
                var piece = new Luggage { Id = l.Id, MassKg = l.MassKg, HeightM = l.HeightM };
                if (Roof.Load(piece).IsOk && l.Strapped) Roof.Strap(l.Id);
            }
            _deliveredTypes.Clear(); foreach (var type in c.DeliveredTypes) _deliveredTypes.Add(type);
            return true;
        }

        // the simulation only adjusts the moods of those it holds: somebody waiting is held for a moment
        void SetMood(PassengerAgent a, float mood)
        {
            var scratch = new PassengerSimulation(new TerribleTransit.Sim.CheckedBodyBudget());
            if (scratch.Add(a).IsOk) scratch.AdjustMood(a.Id, mood - a.Mood);
        }
    }
}
