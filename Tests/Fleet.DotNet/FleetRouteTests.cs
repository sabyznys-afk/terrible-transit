using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.CityGen;
using TerribleTransit.Contracts;
using TerribleTransit.Fleet;
using TerribleTransit.Game;
using TerribleTransit.Sim;

/// <summary>Route restrictions: every line a bus may serve is planned for it and driven in the city without a touch.</summary>
public sealed class FleetRouteTests
{
    static readonly Dictionary<string, RoadPlanner> Planners = new Dictionary<string, RoadPlanner>();

    static float DriveHalfWidth(VehicleSpec s) => RoadScenarioDrive.BodyHalfWidth(s.HalfWidth);

    static RoadPlanner Planner(VehicleSpec s)
    {
        if (Planners.TryGetValue(s.Id, out var known)) return known;
        var city = FleetCity.Shared;
        return Planners[s.Id] = RoadScenarioDrive.Planner(city.Plan, city.Graph, city.World, s.Handling, s.HalfLength, DriveHalfWidth(s));
    }

    // drive to the end on the autopilot; an articulated bus's two sections are checked against the city at every step
    static void Drive(VehicleSpec s, IRouteSource line, RoamWorld world, float metres, string what)
    {
        var bus = BusRouteFollower.ForProfile(line, s.Handling);
        bus.Sequential = true;
        bus.EnableFreeRoam(world, s.HalfLength, DriveHalfWidth(s));
        bus.AutoSteer = true; bus.TargetSpeedMps = 3.5f;
        var joint = s.Joint == null ? null : new Articulation(s.Joint);
        joint?.Reset(bus.Position.X, bus.Position.Z, bus.YawDegrees * (float)Math.PI / 180f);
        int ticks = 0, limit = (int)(metres / 3.5 * 60 * 1.5), touches = 0, rearHits = 0, stops = 0;
        float widest = 0f; string firstHit = null;
        while (!bus.AtEnd && ticks++ < limit && bus.Returns == 0)
        {
            bus.Step();
            if (bus.EdgeContact) touches++;
            if (joint == null) continue;
            joint.Step(bus.Position.X, bus.Position.Z, bus.YawDegrees * (float)Math.PI / 180f);
            widest = Math.Max(widest, Math.Abs(joint.JointRad)); if (joint.AtStop) stops++;
            float hw = DriveHalfWidth(s), nose = s.LengthM / 2f;
            if (!world.Free(joint.FrontBox(hw, nose)) || !world.Free(joint.RearBox(hw, nose - s.Joint.HitchBehindM)))
            {
                rearHits++;
                firstHit = firstHit ?? $"({bus.Position.X:0},{bus.Position.Z:0}) at {bus.RouteDistanceM:0} m";
            }
        }
        string where = $"{what} at {bus.RouteDistanceM:0} of {metres:0} m ({bus.Position.X:0},{bus.Position.Z:0})";
        TestContext.Progress.WriteLine($"{s.Id} {where}: touches {touches}" + (joint == null ? "" : $", joint up to {widest * 180 / Math.PI:0} deg, sections touching {rearHits} steps {firstHit}"));
        Assert.AreEqual(0, bus.Returns, "put back on the road: " + where);
        Assert.AreEqual(0, touches, "touched something: " + where);
        Assert.IsTrue(bus.AtEnd, "did not arrive: " + where);
        Assert.AreEqual(0, stops, "the joint hit its stop: " + where);
        Assert.AreEqual(0, rearHits, "a section of the articulated bus met something, first " + firstHit + ": " + where);
    }

    static IEnumerable<TestCaseData> Lines() =>
        from s in FleetCatalog.All from line in s.Scenarios select new TestCaseData(s.Id, line);

    [TestCaseSource(nameof(Lines))]
    public void EveryScenarioTheBusMayServeTakesIt(string id, string scenarioId)
    {
        var city = FleetCity.Shared; var s = FleetCatalog.ById(id); var planner = Planner(s);
        var scenario = RoadScenarios.All.Single(r => r.Id == scenarioId);
        for (int seed = 1; seed <= 2; seed++)
        {
            var route = RoadScenarioDrive.PlanFitting(planner, scenario, seed);
            Assert.IsNotNull(route, "no route fits for seed " + seed);
            Assert.GreaterOrEqual(route.TightestRadiusM, planner.Options.MinRadiusM, "seed " + seed);
            var stops = RoadScenarioDrive.Stops(city.Graph, route, city.World, s.HalfLength, DriveHalfWidth(s));
            var world = FreeRoamCity.Build(city.Plan, city.RoadLine, stops: stops.Where(x => x.Shelter).Select(x => x.Site).ToList());
            Drive(s, RoadScenarioDrive.Source(route), world, (float)route.LengthM, $"{scenarioId} seed {seed}");
        }
    }

    static readonly string[] Ids = FleetCatalog.All.Select(s => s.Id).ToArray();

    [TestCaseSource(nameof(Ids))]
    public void TheDowntownRoadTakesIt(string id)
    {
        var city = FleetCity.Shared; var s = FleetCatalog.ById(id);
        float length = 0f; for (int c = 0; c < city.Fixed.ChunkCount; c++) length += city.Fixed.GetChunk(c).Value.LengthMeters;
        Drive(s, city.Fixed, city.World, length, "downtown road");
    }
}
