using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.CityGen;
using TerribleTransit.Game;
using TerribleTransit.Sim;

/// <summary>
/// The whole body of every depot bus against the drawn carriageway, on every route: front overhang, both axles, rear swing.
/// A model of the game's own driving (kinematic, autopilot at 3.5 m/s), not a measurement in the engine or with a player.
/// </summary>
public sealed class FootprintTests
{
    static IEnumerable<TestCaseData> Lines() =>
        from bus in Depot.Ids from scenario in RoadScenarios.All where LaneRuleTests.Offered(bus, scenario.Id) select new TestCaseData(bus, scenario.Id);

    static RouteScenario Scenario(string id) => RoadScenarios.All.Single(s => s.Id == id);

    static BusFootprint Body(string busId)
    {
        var bus = Depot.Of(busId);
        return RoadScenarioDrive.Body(bus.Profile, bus.HalfLength, bus.HalfWidth);
    }

    [TestCaseSource(nameof(Lines))]
    public void ThePlannedLineKeepsTheWholeBodyOnTheCarriageway(string busId, string scenarioId)
    {
        var road = Carriageway.For(City.Shared.Plan);
        for (int seed = 1; seed <= 3; seed++)
        {
            var route = RoadScenarioDrive.PlanFitting(Depot.Planner(busId), Scenario(scenarioId), seed);
            Assert.IsNotNull(route, "no route fits for seed " + seed);
            double off = BodyTrack.OffCarriageway(new Path2(route.Line), Body(busId), road, out double at);
            Assert.AreEqual(0, off, 0.001, $"seed {seed} at {at:0} of {route.LengthM:0} m");
        }
    }

    /// <summary>The bus as free driving moves it, rear axle and all: no part of it over a kerb, on the pavement or in the blocks.</summary>
    [TestCaseSource(nameof(Lines))]
    public void TheDrivenBusStaysOnTheCarriageway(string busId, string scenarioId)
    {
        var city = City.Shared;
        var bus = Depot.Of(busId);
        var road = Carriageway.For(city.Plan);
        var ground = new StreetGround(city.Plan);
        int seeds = 3;
        for (int seed = 1; seed <= seeds; seed++)
        {
            var route = RoadScenarioDrive.PlanFitting(Depot.Planner(busId), Scenario(scenarioId), seed);
            Assert.IsNotNull(route, "no route fits for seed " + seed);
            var stops = RoadScenarioDrive.Stops(city.Graph, route, city.World, bus.HalfLength, bus.HalfWidth, bus.Profile.RearAxleM);
            var world = FreeRoamCity.Build(city.Plan, city.RoadLine, stops: stops.Where(s => s.Shelter).Select(s => s.Site).ToList());
            var follower = BusRouteFollower.ForProfile(RoadScenarioDrive.Source(route), bus.Profile);
            follower.Sequential = true;
            follower.EnableFreeRoam(world, bus.HalfLength, bus.HalfWidth);
            follower.AutoSteer = true; follower.TargetSpeedMps = 3.5f;

            int ticks = 0, limit = (int)(route.LengthM / 3.5 * 60 * 1.5), touches = 0;
            double worstOff = 0, offAt = 0, worstLine = 0;
            string where = "";
            bool raised = false;
            while (!follower.AtEnd && ticks++ < limit && follower.Returns == 0)
            {
                follower.Step();
                if (follower.EdgeContact) touches++;
                worstLine = Math.Max(worstLine, follower.OffRoadM);
                if (ticks % 6 != 0) continue;           // every 35 cm of road
                var box = follower.Box;
                int parts = (int)Math.Ceiling(box.HalfLength * 2);
                for (int k = 0; k <= parts; k++)
                    foreach (float side in new[] { -1f, 1f })
                    {
                        box.Point(side * box.HalfWidth, box.HalfLength * (2f * k / parts - 1f), out float x, out float z);
                        raised |= ground.Height(x, z) > 0.1f;
                        double off = road.Outside(new P2(x, z));
                        if (off <= worstOff) continue;
                        worstOff = off; offAt = follower.RouteDistanceM; where = $"({x:0.0},{z:0.0})";
                    }
            }
            string at = $"seed {seed}: {worstOff:0.00} m off at {offAt:0} of {route.LengthM:0} m {where}";
            TestContext.Progress.WriteLine($"{busId} {scenarioId} seed {seed}: {route.LengthM:0} m, off the carriageway at most {worstOff:0.00} m, off its line at most {worstLine:0.00} m, touches {touches}");
            Assert.IsTrue(follower.AtEnd && follower.Returns == 0, $"did not arrive, seed {seed} at {follower.RouteDistanceM:0} of {route.LengthM:0} m");
            Assert.AreEqual(0, touches, "touched something, seed " + seed);
            Assert.LessOrEqual(worstOff, 0.03, at);
            Assert.IsFalse(raised, "over a raised pavement, " + at);
        }
    }

    // ---------------------------------------------------------------- the carriageway itself

    static List<Road> Crossroads(double width) => new List<Road>
    {
        new Road { Class = RoadClass.Local, Name = "ns", Width = width, Points = new List<P2> { new P2(0, -200), new P2(0, 200) } },
        new Road { Class = RoadClass.Local, Name = "ew", Width = width, Points = new List<P2> { new P2(-200, 0), new P2(200, 0) } }
    };

    [Test]
    public void AJunctionCornerIsRoundedWithAnOrdinaryKerbRadiusAndNoMore()
    {
        var road = new Carriageway(Crossroads(8));
        Assert.AreEqual(4, road.Corners.Count);
        foreach (var corner in road.Corners) Assert.AreEqual(Carriageway.KerbRadiusM, corner.Radius, 0.01);
        Assert.IsTrue(road.Contains(new P2(5, 5)), "inside the rounded corner");
        Assert.IsFalse(road.Contains(new P2(8, 8)), "beyond the kerb");
        Assert.IsFalse(road.Contains(new P2(4.6, 40)), "beside a street, away from the junction");
        // the arc stands radius * (root 2 - 1) off the square corner along the diagonal
        Assert.AreEqual((Math.Sqrt(2) - 1) * 10, Math.Sqrt(2) * (LastOnDiagonal(road) - 4), 0.05);
    }

    static double LastOnDiagonal(Carriageway road)
    {
        double d = 4;
        while (road.Contains(new P2(d + 0.01, d + 0.01))) d += 0.01;
        return d;
    }

    [Test]
    public void WhatStoodOnASquareCornerStepsBackBehindTheKerb()
    {
        var road = new Carriageway(Crossroads(8));
        var post = new P2(4.4, 4.4);
        var moved = road.Kerbside(post, 0.5);
        Assert.IsFalse(road.Contains(moved));
        Assert.Greater(road.Outside(moved), 0.4);
        Assert.AreEqual(4.5, road.Kerbside(new P2(4.5, 60), 0.5).X, 1e-9, "a post along the street stays");
    }

    [Test]
    public void ABuildingOnTheCornerKeepsItsGround()
    {
        var road = new Carriageway(Crossroads(8), p => p.X > 5 && p.Z > 5);
        foreach (var corner in road.Corners)
            if (corner.Centre.X > 0 && corner.Centre.Z > 0) Assert.Less(corner.Radius, 4);
        Assert.IsFalse(road.Contains(new P2(5.5, 5.5)));
    }

    /// <summary>
    /// Right and left at a crossroads of two-lane streets, for every bus: which turns it can make without leaving its lane, and
    /// that none of those takes any part of it over the kerb. A long bus between narrow streets has no such turn (the owner's
    /// rule: then it is not sent there). The table is what the model gives; a change to it is a change to where buses may go.
    /// </summary>
    [Test]
    public void EveryBusTurnsBothWaysAtACrossroads([Values("city", "mini", "party", "regional", "highway")] string busId,
                                                   [Values(8.0, 9.0, 12.0)] double width)
    {
        var roads = Crossroads(width);
        var graph = RoadGraph.Build(roads);
        var bus = Depot.Of(busId);
        var options = RoadScenarioDrive.Options(bus.Profile, null);
        options.Road = new Carriageway(roads);
        options.Body = Body(busId);
        var planner = new RoadPlanner(graph, options);
        int into = Enumerable.Range(0, graph.ArcCount).Single(a => graph.Nodes[graph.To(a)].At.Length < 1 && graph.Nodes[graph.From(a)].At.Z < -100);
        var made = new List<string>();
        foreach (int next in graph.Out(graph.To(into)))
        {
            if (next == RoadGraph.Twin(into) || Math.Abs(graph.TurnDegrees(into, next)) < 45) continue;
            var way = planner.Connector(into, next);
            TestContext.Progress.WriteLine($"{busId} {width} m {graph.TurnDegrees(into, next):0}: fits {way.Fits}, radius {way.RadiusM:0.0}, " +
                $"moved {way.InShiftM:0.0} in {way.OutShiftM:0.0} out, into the oncoming lane {way.OncomingM:0.0} m");
            if (!way.Fits) continue;
            made.Add(graph.TurnDegrees(into, next) > 0 ? "right" : "left");
            var route = planner.Build("turn", 0, new[] { into, next }, 80, new PlannedStop[0]);
            var path = new Path2(route.Line);
            var line = new List<P2>();
            for (double s = 0; s < path.Length - 80; s += 1) line.Add(path.At(s, out _));
            Assert.AreEqual(0, BodyTrack.OffCarriageway(new Path2(line), options.Body.Value, options.Road, out _), 0.001, "over the kerb");
            Assert.LessOrEqual(new LaneRule(graph, options.Road).Along(route.Line, route.Arcs, route.JunctionsM, options.Body.Value, out _),
                LaneRule.ToleranceM, "in the opposing lane");
        }
        string can = width >= 12 ? busId == "mini" || busId == "regional" ? "left right" : "left" : busId == "mini" ? "left" : "";
        Assert.AreEqual(can, string.Join(" ", made.OrderBy(m => m, StringComparer.Ordinal)));
    }

    // ---------------------------------------------------------------- what is drawn and what is walked on

    [Test]
    public void TheRoundedCornersAreDrawnWhereTheGroundSaysRoad()
    {
        var city = City.Shared.Plan;
        var road = Carriageway.For(city);
        var mesh = new MeshData();
        CityGround.Roads(mesh, city);
        CityGround.RouteRoad(mesh, city);
        var drawn = new DrawnGround(mesh);
        var ground = new StreetGround(city);
        var street = new Path2(city.Roads[0].Points);
        var random = new CityRandom(1, CityStream.Road, 7);
        int looked = 0, missing = 0;
        foreach (var corner in road.Corners.Where((c, i) => i % 7 == 0 || street.Distance(c.Corner) < 12))
        {
            // a point well inside the paved part of the corner
            var arc = corner.Arc(8)[4];
            var p = corner.Corner + (arc - corner.Corner) * random.Range(0.4, 0.7);
            if (!road.InCorner(p)) continue;
            // past the edge of town the ground is the open country's, street or corner alike
            if (LandBounds.Of(city.Masterplan).Outside(p.X, p.Z) > 0) continue;
            looked++;
            float y = drawn.Height(p);
            if (float.IsNaN(y) || y > 0.05f || y < 0f || ground.Height(p.X, p.Z) > 0.05f || ground.Height(p.X, p.Z) < 0f) missing++;
        }
        TestContext.Progress.WriteLine($"rounded corners looked at {looked}, not drawn or not walked on as road {missing}");
        Assert.Greater(looked, 200);
        Assert.AreEqual(0, missing);
    }

    /// <summary>The highest surface of a mesh under a point, up to half a metre.</summary>
    sealed class DrawnGround
    {
        const double Cell = 8;
        readonly Dictionary<(int, int), List<int>> _cells = new Dictionary<(int, int), List<int>>();
        readonly MeshData _mesh;

        public DrawnGround(MeshData mesh)
        {
            _mesh = mesh;
            for (int t = 0; t + 2 < mesh.Triangles.Count; t += 3)
            {
                var xs = new[] { X(t), X(t + 1), X(t + 2) };
                var zs = new[] { Z(t), Z(t + 1), Z(t + 2) };
                for (int x = (int)Math.Floor(xs.Min() / Cell); x <= (int)Math.Floor(xs.Max() / Cell); x++)
                    for (int z = (int)Math.Floor(zs.Min() / Cell); z <= (int)Math.Floor(zs.Max() / Cell); z++)
                    {
                        if (!_cells.TryGetValue((x, z), out var list)) _cells[(x, z)] = list = new List<int>();
                        list.Add(t);
                    }
            }
        }

        double X(int i) => _mesh.Positions[_mesh.Triangles[i] * 3];
        double Y(int i) => _mesh.Positions[_mesh.Triangles[i] * 3 + 1];
        double Z(int i) => _mesh.Positions[_mesh.Triangles[i] * 3 + 2];

        public float Height(P2 p)
        {
            double best = double.NaN;
            if (!_cells.TryGetValue(((int)Math.Floor(p.X / Cell), (int)Math.Floor(p.Z / Cell)), out var list)) return float.NaN;
            foreach (int t in list)
            {
                double ax = X(t), az = Z(t), bx = X(t + 1), bz = Z(t + 1), cx = X(t + 2), cz = Z(t + 2);
                double det = (bz - cz) * (ax - cx) + (cx - bx) * (az - cz);
                if (Math.Abs(det) < 1e-9) continue;
                double u = ((bz - cz) * (p.X - cx) + (cx - bx) * (p.Z - cz)) / det, v = ((cz - az) * (p.X - cx) + (ax - cx) * (p.Z - cz)) / det, w = 1 - u - v;
                if (u < -1e-6 || v < -1e-6 || w < -1e-6) continue;
                double y = u * Y(t) + v * Y(t + 1) + w * Y(t + 2);
                if (y < 0.5 && !(y <= best)) best = y;
            }
            return (float)best;
        }
    }
}
