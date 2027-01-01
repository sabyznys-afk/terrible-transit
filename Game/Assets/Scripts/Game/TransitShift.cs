using System;
using System.Collections.Generic;
using TerribleTransit.CityGen;
using TerribleTransit.Contracts;
using TerribleTransit.Passengers;

namespace TerribleTransit.Game
{
    /// <summary>A night incident a line has waiting: the host starts it when the bus passes this point with somebody aboard.</summary>
    public struct LineIncident
    {
        public float AtM;
        public NightKind Kind;
        public NightScenario Scenario;
    }

    /// <summary>A fixed line's own demand and incidents for a shift. The same seed gives the same shift. Pure C#.</summary>
    public static class TransitShift
    {
        const ulong DemandDraw = 0x44454D414E44UL, IncidentDraw = 0x4E3749434944UL;

        /// <summary>A shift over the line's stops, with each stop as busy as the line says.</summary>
        public static DemoShift Create(TransitPlan plan, ulong seed, bool archetypeCards = false,
            int seats = DemoShift.Seats, int capacity = DemoShift.Capacity, int prioritySeats = DemoShift.PrioritySeats)
        {
            var line = plan.Line;
            var distances = new float[plan.Route.Stops.Count];
            for (int i = 0; i < distances.Length; i++) distances[i] = (float)plan.Route.Stops[i].DistanceM;

            // every boarding stop starts with what the quietest has at least; the rest turns up on top of it
            int floor = int.MaxValue;
            for (int i = 0; i + 1 < line.Stops.Count; i++) floor = Math.Min(floor, line.Stops[i].MinWaiting);
            var shift = new DemoShift(distances, seed, archetypeCards, floor, floor, seats, capacity, prioritySeats);
            var rng = new DeterministicRng(seed ^ DemandDraw);
            for (int i = 0; i + 1 < line.Stops.Count; i++)
            {
                var stop = line.Stops[i];
                int people = stop.MinWaiting + Math.Min(stop.MaxWaiting - stop.MinWaiting, (int)(rng.NextFloat() * (stop.MaxWaiting - stop.MinWaiting + 1)));
                shift.AddCrowdAt(i, people - floor, rng);
            }
            return shift;
        }

        /// <summary>The line's night incidents, spread one to a stretch of the route, never in its first 200 m.</summary>
        public static List<LineIncident> Incidents(TransitPlan plan, ulong seed)
        {
            var list = new List<LineIncident>();
            int count = plan.Line.NightIncidents;
            if (count <= 0) return list;
            var rng = new DeterministicRng(seed ^ IncidentDraw);
            const double Lead = 200;
            double stretch = (plan.Route.LengthM - Lead) / count;
            for (int i = 0; i < count; i++)
            {
                float roll = rng.NextFloat();
                var kind = roll < 0.5f ? NightKind.Intoxicated : roll < 0.7f ? NightKind.Medical : roll < 0.9f ? NightKind.Aggressive : NightKind.Robbery;
                var scenario = kind == NightKind.Intoxicated ? (NightScenario)(1 + Math.Min(3, (int)(rng.NextFloat() * 4))) : NightScenario.None;
                list.Add(new LineIncident { AtM = (float)(Lead + stretch * (i + 0.2 + 0.6 * rng.NextFloat())), Kind = kind, Scenario = scenario });
            }
            return list;
        }
    }
}
