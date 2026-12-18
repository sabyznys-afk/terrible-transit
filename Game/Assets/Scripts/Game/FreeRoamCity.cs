using System;
using System.Collections.Generic;
using TerribleTransit.CityGen;
using TerribleTransit.Sim;

namespace TerribleTransit.Game
{
    /// <summary>
    /// What of a generated city is solid for a free-driving bus: buildings, parked cars, the railway's piers and embankments,
    /// the big things of the industrial and retail yards, the river except under a road's bridge deck, and the map's edge.
    /// Trees, lamps, benches, fences and park furniture are not solid. Pure C#.
    /// </summary>
    public static class FreeRoamCity
    {
        /// <summary>Kept inside the city's rectangle by this much.</summary>
        const double EdgeM = 2;

        /// <summary>No city (the plain street): only the strip along the road is drivable.</summary>
        public static RoamWorld Street(IReadOnlyList<(float X, float Z)> roadLine) => new RoamWorld(1f, 0f, 1f, 0f, roadLine);

        public static RoamWorld Build(CityPlan city, IReadOnlyList<(float X, float Z)> roadLine, bool sites = true)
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
            foreach (var p in city.Props) if (p.Kind == PropKind.Car) Solid(p.At, 1.9 * p.Scale, 4.4 * p.Scale, p.Yaw);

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
            foreach (var item in Industry.Plan(city))
                switch (item.Kind)
                {
                    case Industry.Hall: case Industry.Furnace: case Industry.Stoves: case Industry.Chimney: case Industry.Gasholder:
                    case Industry.Warehouse: case Industry.Truck: case Industry.Gatehouse: case Industry.Wagon: case Industry.Loco:
                    case Industry.Containers: case Industry.Storage: case Industry.Tank: case Industry.CoolingTower:
                    case Industry.Transformer: case Industry.Office: Item(item); break;
                }
            foreach (var item in Hubs.Plan(city))
                switch (item.Kind)
                {
                    case Hubs.Store: case Hubs.Office: case Hubs.CarRow: case Hubs.Bus: case Hubs.Terminal: case Hubs.DepotShed: Item(item); break;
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
