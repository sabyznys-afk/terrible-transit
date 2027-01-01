using System;
using System.Collections.Generic;
using TerribleTransit.CityGen;
using TerribleTransit.Sim;

namespace TerribleTransit.Game
{
    /// <summary>
    /// What of a generated city is solid for a free-driving bus: buildings, parked cars, the railway's piers and embankments,
    /// the big things of the industrial and retail yards, the river except under a road's bridge deck, and the map's edge;
    /// also tree trunks, lamp and signal posts, benches, fences and guard rails, and the shelter and bench of every stop.
    /// Bushes, planters and other small furniture are not solid. Nothing may reach into the road line. Pure C#.
    /// </summary>
    public static class FreeRoamCity
    {
        /// <summary>Kept inside the city's rectangle by this much.</summary>
        const double EdgeM = 2;
        // Sizes of the thin things, metres. Read off the mesh builders and asset recipes, not measured in the engine; never driven by a person.
        const double TrunkM = 0.45, PostM = 0.35, BenchM = 1.8, BenchDeepM = 0.65, RailM = 0.2;
        /// <summary>The stop's shelter as CityWorld.PlaceStops puts it (BM_BusStop recipe): metres along behind the stop, out from the road's middle, length, depth.</summary>
        internal const double ShelterBack = 1.2, ShelterOut = 5.9, ShelterLength = 3.9, ShelterDepth = 1.05;
        internal const double StopBenchBack = 6.5;

        /// <summary>No city (the plain street): only the strip along the road is drivable.</summary>
        public static RoamWorld Street(IReadOnlyList<(float X, float Z)> roadLine) => new RoamWorld(1f, 0f, 1f, 0f, roadLine);

        /// <summary>The ground the bench behind a stop takes.</summary>
        public static RoamBox BenchBox(StopSite stop)
        {
            double r = stop.Yaw * Math.PI / 180.0;
            var forward = new P2(Math.Sin(r), Math.Cos(r));
            var at = stop.At - forward * StopBenchBack + forward.Right * StreetDetail.BenchOffset;
            return new RoamBox((float)at.X, (float)at.Z, (float)(BenchDeepM * 0.5), (float)(BenchM * 0.5), (float)r);
        }

        /// <summary>The ground a stop's shelter takes.</summary>
        public static RoamBox ShelterBox(StopSite stop)
        {
            double r = stop.Yaw * Math.PI / 180.0;
            var forward = new P2(Math.Sin(r), Math.Cos(r));
            var at = stop.At - forward * ShelterBack + forward.Right * ShelterOut;
            return new RoamBox((float)at.X, (float)at.Z, (float)(ShelterDepth * 0.5), (float)(ShelterLength * 0.5), (float)r);
        }

        /// <param name="stops">The stops the city draws, so their shelters and benches are solid.</param>
        /// <param name="details">The city's street detail, so its benches, fences, rails and posts are solid.</param>
        public static RoamWorld Build(CityPlan city, IReadOnlyList<(float X, float Z)> roadLine, bool sites = true,
            IReadOnlyList<StopSite> stops = null, IReadOnlyList<DetailSpec> details = null)
        {
            var plan = city.Masterplan;
            var decks = Decks(city);
            bool Water(float x, float z)
            {
                if (Math.Abs(z - Masterplan.RiverZ(x)) >= plan.RiverHalfWidth + 2.4) return false;
                foreach (var (a, b, half) in decks)
                {
                    P2 ab = b - a, ap = new P2(x, z) - a;
                    double len = P2.Dot(ab, ab), t = len < 1e-9 ? 0 : Math.Max(0, Math.Min(1, P2.Dot(ap, ab) / len));
                    if ((ap - ab * t).Length <= half) return false;
                }
                return true;
            }
            var world = new RoamWorld((float)(plan.MinX + EdgeM), (float)(plan.MaxX - EdgeM), (float)(plan.MinZ + EdgeM), (float)(plan.MaxZ - EdgeM), roadLine, Water);

            void Solid(P2 at, double width, double depth, double yawDeg) =>
                world.Add(new RoamBox((float)at.X, (float)at.Z, (float)(width * 0.5), (float)(depth * 0.5), (float)(yawDeg * Math.PI / 180.0)));

            foreach (var b in city.Buildings) Solid(b.Footprint.Center, b.Footprint.Width, b.Footprint.Depth, b.Footprint.Yaw);
            void Trunk(P2 at, double scale = 1) => Solid(at, TrunkM * scale, TrunkM * scale, 0);
            var carriage = Carriageway.For(city);
            foreach (var placed in city.Props)
            {
                var p = carriage.Kerbside(placed);          // nothing stands on a rounded junction corner
                switch (p.Kind)
                {
                    case PropKind.Car: Solid(p.At, 1.9 * p.Scale, 4.4 * p.Scale, p.Yaw); break;
                    case PropKind.TreeRound: case PropKind.TreeTall: case PropKind.TreeSmall: case PropKind.ForestTree: Trunk(p.At, p.Scale); break;
                    case PropKind.Lamp: Solid(p.At, PostM, PostM, p.Yaw); break;
                    case PropKind.Bench: Solid(p.At, BenchM, BenchDeepM, p.Yaw); break;
                }
            }

            if (stops != null)
                foreach (var stop in stops)
                {
                    double r = stop.Yaw * Math.PI / 180.0;
                    var forward = new P2(Math.Sin(r), Math.Cos(r));
                    world.Add(ShelterBox(stop));
                    world.Add(BenchBox(stop));
                }

            if (details != null)
                foreach (var d in details)
                {
                    if (d.Y >= 1) continue;
                    switch (d.Kind)
                    {
                        case DetailKind.Bench: case DetailKind.Fence: case DetailKind.GuardRail:
                        case DetailKind.TrafficLight: case DetailKind.PedestrianLight: case DetailKind.RiverLight: case DetailKind.StreetClock:
                            Solid(d.At, Math.Max(d.W, RailM), Math.Max(d.D, RailM), d.Yaw); break;
                    }
                }

            // the railway: what no arch spans is a pier; the ends run into embankments
            var bounds = LandBounds.Of(plan);
            double from = bounds.PortalWest, to = bounds.PortalEast, first = from + Viaduct.EmbankmentM, last = to - Viaduct.EmbankmentM, at = first;
            var bays = Viaduct.Bays(city, first + 3, last - 3);
            for (int i = 0; i <= bays.Count; i++)
            {
                double end = i < bays.Count ? bays[i].A : last;
                if (end - at > 0.2) Solid(new P2((at + end) * 0.5, plan.RailZ), end - at, 2 * Viaduct.HalfWidth, 0);
                if (i < bays.Count) at = bays[i].B;
            }
            foreach (var (a, b) in new[] { (from, first), (last, to) }) Solid(new P2((a + b) * 0.5, plan.RailZ), b - a, 24, 0);

            if (!sites) return world;
            void Item(SiteItem item) { if (item.Y < 1) Solid(item.At, item.W, item.D, item.Yaw); }
            // a fence drawn as a line of points: one thin box for each run between two of them
            void Run(P2[] points)
            {
                for (int i = 0; points != null && i + 1 < points.Length; i++)
                {
                    var along = points[i + 1] - points[i];
                    double length = Math.Sqrt(P2.Dot(along, along));
                    if (length > 0.05) Solid((points[i] + points[i + 1]) * 0.5, RailM, length, Math.Atan2(along.X, along.Z) * 180.0 / Math.PI);
                }
            }
            foreach (var item in Parks.Plan(city))
                switch (item.Kind)
                {
                    case Parks.TreeCluster: foreach (var trunk in item.Points) Trunk(trunk); break;
                    case Parks.Fence: Run(item.Points); break;
                    case Parks.Lamp: Solid(item.At, PostM, PostM, item.Yaw); break;
                    case Parks.Bench: Solid(item.At, BenchM, BenchDeepM, item.Yaw); break;
                    case Parks.Floodlight: Solid(item.At, PostM, PostM, item.Yaw); break;
                }
            // the trees that reach into the city's edge
            foreach (var item in Forest.Plan(city))
                if (item.Kind == Forest.Fringe)
                    foreach (var trunk in Forest.Places(item)) Trunk(trunk);
            foreach (var item in Industry.Plan(city))
                switch (item.Kind)
                {
                    case Industry.Hall: case Industry.Furnace: case Industry.Stoves: case Industry.Chimney: case Industry.Gasholder:
                    case Industry.Warehouse: case Industry.Truck: case Industry.Gatehouse: case Industry.Wagon: case Industry.Loco:
                    case Industry.Containers: case Industry.Storage: case Industry.Tank: case Industry.CoolingTower:
                    case Industry.Transformer: case Industry.Office: case Industry.Fence: Item(item); break;
                }
            foreach (var item in Hubs.Plan(city))
                switch (item.Kind)
                {
                    case Hubs.Store: case Hubs.Office: case Hubs.CarRow: case Hubs.Bus: case Hubs.Terminal: case Hubs.DepotShed:
                    case Hubs.Fence: case Hubs.LampPost: Item(item); break;
                    case Hubs.Grove: foreach (var trunk in item.Points) Trunk(trunk); break;
                }
            return world;
        }

        // where a road crosses the river (the same rule CityGround.Bridges draws by)
        static List<(P2 A, P2 B, double Half)> Decks(CityPlan city)
        {
            var decks = new List<(P2, P2, double)>();
            double reach = city.Masterplan.RiverHalfWidth + 8;
            foreach (var road in city.Roads)
            {
                if (road.Points.Count < 2) continue;
                var path = new Path2(road.Points);
                double half = road.Class == RoadClass.Route ? CityGround.RoadHalfM + CityGround.WalkWidthM : (road.Width + 2.5) * 0.5;
                P2? previous = null;
                for (double s = 0; s <= path.Length; s += 4)
                {
                    var p = path.At(s, out var dir);
                    if (Math.Abs(p.Z - Masterplan.RiverZ(p.X)) >= reach || Math.Abs(Math.Abs(dir.X) - 1) <= 0.3) { previous = null; continue; }
                    if (previous.HasValue) decks.Add((previous.Value, p, half));
                    previous = p;
                }
            }
            return decks;
        }
    }
}
