using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.CityGen;
using TerribleTransit.Game;
using TerribleTransit.Passengers;
using TerribleTransit.Sim;

/// <summary>The fixed lines of the network: planned over the game's city, driven by every bus allowed on them.</summary>
public sealed class TransitLineTests
{
    /// <summary>A change of the city, the graph, the planner or a line changes these; host and client run the same build.</summary>
    static readonly Dictionary<string, string> Golden = new Dictionary<string, string> { { "x1", "c4914fc8327ff977" }, { "s24", "2dee81c688b8c365" }, { "n7", "98e55d42c111c27e" } };

    static TransitBus Bus(string id)
    {
        var d = Depot.Of(id);
        return new TransitBus(id, d.Profile, d.HalfLength, d.HalfWidth);
    }

    static readonly Dictionary<string, TransitPlan> Plans = new Dictionary<string, TransitPlan>();

    static TransitPlan Plan(string id)
    {
        if (Plans.TryGetValue(id, out var known)) return known;
        var city = City.Shared;
        var plan = TransitNetwork.Plan(TransitLines.ById(id), city.Plan, city.Graph, city.World, Bus);
        Assert.IsNotNull(plan, "no route for line " + id);
        return Plans[id] = plan;
    }

    static IEnumerable<string> Ids() => TransitLines.All.Select(l => l.Id);

    static IEnumerable<TestCaseData> LineBuses() => from line in TransitLines.All from bus in line.Buses select new TestCaseData(line.Id, bus);

    [TestCaseSource(nameof(Ids))]
    public void TheLineIsStillTheSameStreets(string id)
    {
        var route = Plan(id).Route;
        TestContext.Progress.WriteLine($"line {id}: {route.Hash}, {route.LengthM:0} m, {route.Stops.Count} stops, " + string.Join(" | ", route.Stops.Select(s => $"{s.Name}@{s.DistanceM:0}")));
        Assert.AreEqual(Golden[id], route.Hash);
        var again = City.Make();
        Assert.AreEqual(route.Hash, TransitNetwork.Plan(TransitLines.ById(id), again.Plan, again.Graph, again.World, Bus).Route.Hash, "a second build");
    }

    [TestCaseSource(nameof(Ids))]
    public void StopsAreInDrivingOrderAtTheirPlacesAndKeepRight(string id)
    {
        var plan = Plan(id); var line = plan.Line; var route = plan.Route;
        Assert.AreEqual(line.Stops.Count, route.Stops.Count);
        var path = new Path2(route.Line);
        double before = 0;
        for (int i = 0; i < route.Stops.Count; i++)
        {
            var stop = route.Stops[i];
            Assert.AreEqual(line.Stops[i].Name, stop.Name);
            Assert.GreaterOrEqual(stop.DistanceM - before, 150, stop.Name);
            Assert.LessOrEqual(stop.DistanceM - before, line.MaxLegM + 50, stop.Name);
            before = stop.DistanceM;
            var at = path.At(stop.DistanceM, out var way);
            Assert.LessOrEqual(P2.Distance(at, line.Stops[i].Near), line.Stops[i].RadiusM + 4, stop.Name);
            // the stop's street, driven on its right-hand side
            var street = new Path2(plan.Planner.Graph.StreetPoints(stop.Arc));   // lanes are laid along the built street
            double off = street.Nearest(at, out var middle, out var direction, out _);
            Assert.Greater(P2.Dot(direction, way), 0.9, stop.Name);
            Assert.Greater(P2.Dot(at - middle, direction.Right), 0, stop.Name);
            // its lane, or nearer the kerb where a corner connector moves the bus out (at most 1.5 m), and never over the kerb
            Assert.That(off, Is.InRange(plan.Planner.Options.LaneOffsetM - 0.6, plan.Planner.Options.LaneOffsetM + 1.6), stop.Name);
            Assert.LessOrEqual(off + plan.HalfWidth, plan.Planner.Graph.EdgeOf(stop.Arc).Width * 0.5, stop.Name);
        }
        CollectionAssert.AreEqual(line.Stops.Select(s => s.Name), route.Turns.Where(t => t.Kind == TurnKind.Stop).Select(t => t.Street));
    }

    [Test]
    public void TheThreeLinesDriveDifferently()
    {
        var x = Plan("x1"); var s = Plan("s24"); var n = Plan("n7");
        double Leg(TransitPlan p) => p.Route.Stops[p.Route.Stops.Count - 1].DistanceM / p.Route.Stops.Count;
        double Turns(TransitPlan p) => p.Route.Turns.Count(t => t.Kind != TurnKind.Stop) / (p.Route.LengthM / 1000);
        double Demand(TransitPlan p) => p.Line.Stops.Take(p.Line.Stops.Count - 1).Average(c => c.MeanWaiting);
        foreach (var p in new[] { x, s, n }) TestContext.Progress.WriteLine($"{p.Line.Id}: mean leg {Leg(p):0} m, {Turns(p):0.0} turns per km, {Demand(p):0.0} waiting per stop");
        Assert.Less(Leg(x), Leg(s) * 0.5, "the express calls more often");
        Assert.Less(Leg(x), Leg(n));
        Assert.Greater(Turns(x), Turns(s) * 1.2, "the express turns more than the suburban line");
        Assert.Greater(Turns(x), Turns(n), "the express turns more than the night line");
        Assert.Greater(x.Route.Stops.Count, s.Route.Stops.Count);
        Assert.Greater(Demand(x), Demand(s) * 1.5);
        Assert.Greater(Demand(s), Demand(n));
        Assert.IsTrue(n.Line.Night);
        Assert.Greater(n.Line.VisibilityM, 0);
        var city = City.Shared;
        for (int i = 0; i < n.Route.Stops.Count; i++)
        {
            var at = new Path2(n.Route.Line).At(n.Route.Stops[i].DistanceM, out _);
            Assert.AreEqual(DistrictType.Industrial, city.Plan.Masterplan.DistrictAt(at).Type, n.Route.Stops[i].Name);
        }
    }

    /// <summary>Clear of everything solid, never a body up on the raised pavement, and driven to the end without a touch.</summary>
    [TestCaseSource(nameof(LineBuses))]
    public void EveryAllowedBusDrivesTheLine(string lineId, string busId)
    {
        var city = City.Shared;
        var plan = Plan(lineId); var route = plan.Route;
        var bus = Depot.Of(busId);
        Assert.GreaterOrEqual(route.TightestRadiusM, RoadScenarioDrive.Options(bus.Profile, null).MinRadiusM);
        var free = RoadScenarioDrive.PathFree(city.World, bus.HalfLength + RoadScenarioDrive.LengthSlackM, bus.HalfWidth + RoadScenarioDrive.SideRoomM);
        Assert.IsTrue(free(route.Line), "the line meets something solid");

        var stops = RoadScenarioDrive.Stops(city.Graph, route, city.World, plan.HalfLength, plan.HalfWidth);
        var world = FreeRoamCity.Build(city.Plan, city.RoadLine, stops: stops.Where(s => s.Shelter).Select(s => s.Site).ToList());
        var follower = BusRouteFollower.ForProfile(RoadScenarioDrive.Source(route), bus.Profile);
        follower.Sequential = true;
        follower.EnableFreeRoam(world, bus.HalfLength, bus.HalfWidth);
        follower.AutoSteer = true; follower.TargetSpeedMps = 3.5f;
        var street = new Path2(city.Plan.Roads[0].Points);
        int ticks = 0, limit = (int)(route.LengthM / 3.5 * 60 * 1.5), touches = 0, onPavement = 0;
        float furthest = 0f, jump = 0f;
        string firstOn = "";
        // reported, not judged: how far a body hangs past the carriageway onto ground that is level with it (corners)
        var roads = new HighwayFitTests.CarriagewayMap(city.Plan);
        double past = 0; string pastAt = "";
        while (!follower.AtEnd && ticks++ < limit && follower.Returns == 0)
        {
            follower.Step();
            if (follower.EdgeContact) touches++;
            jump = Math.Max(jump, follower.RouteDistanceM - furthest); furthest = Math.Max(furthest, follower.RouteDistanceM);
            if (ticks % 6 != 0) continue;
            var box = follower.Box;
            for (int f = -4; f <= 4; f++)
                foreach (float side in new[] { -1f, 1f })
                {
                    box.Point(side * box.HalfWidth, f * box.HalfLength / 4f, out float x, out float z);
                    double off = roads.Outside(x, z);
                    if (off > past) { past = off; pastAt = $"({x:0},{z:0})"; }
                    if (!TransitNetwork.OnPavement(city.Plan, street, new P2(x, z))) continue;
                    onPavement++;
                    if (firstOn == "") firstOn = $"({x:0.0},{z:0.0})";
                }
        }
        string where = $"{lineId} {busId}: at {follower.RouteDistanceM:0} of {route.LengthM:0} m ({follower.Position.X:0},{follower.Position.Z:0})";
        TestContext.Progress.WriteLine($"DRIVE {where}, touches {touches}, returns {follower.Returns}, on raised pavement {onPavement} {firstOn}, jump {jump:0.0} m, past the carriageway on level ground {past:0.0} m {pastAt}");
        Assert.AreEqual(0, follower.Returns, "put back on the road: " + where);
        Assert.AreEqual(0, touches, "touched something: " + where);
        Assert.IsTrue(follower.AtEnd, "did not arrive: " + where);
        Assert.Less(jump, 6f, "the match leapt ahead: " + where);
        Assert.AreEqual(0, onPavement, "raised pavement: " + where + " " + firstOn);
    }

    /// <summary>A measuring run, not part of the suite: the autopilot at the speed the timetable assumes. It does not brake for corners.</summary>
    [Explicit, Category("Sweep"), TestCaseSource(nameof(LineBuses))]
    public void AtTimetableSpeed(string lineId, string busId)
    {
        var city = City.Shared;
        var plan = Plan(lineId); var route = plan.Route;
        var bus = Depot.Of(busId);
        var stops = RoadScenarioDrive.Stops(city.Graph, route, city.World, plan.HalfLength, plan.HalfWidth);
        var world = FreeRoamCity.Build(city.Plan, city.RoadLine, stops: stops.Where(s => s.Shelter).Select(s => s.Site).ToList());
        var follower = BusRouteFollower.ForProfile(RoadScenarioDrive.Source(route), bus.Profile);
        follower.Sequential = true;
        follower.EnableFreeRoam(world, bus.HalfLength, bus.HalfWidth);
        follower.AutoSteer = true; follower.TargetSpeedMps = (float)plan.Line.CruiseMps;
        int ticks = 0, limit = (int)(route.LengthM / 3.5 * 60 * 1.5), touches = 0;
        while (!follower.AtEnd && ticks++ < limit && follower.Returns == 0)
        {
            follower.Step();
            if (follower.EdgeContact) touches++;
        }
        TestContext.Progress.WriteLine($"SPEED {lineId} {busId} at {plan.Line.CruiseMps} m/s: arrived {follower.AtEnd}, touches {touches}, returns {follower.Returns}, "
            + $"at {follower.RouteDistanceM:0} of {route.LengthM:0} m ({follower.Position.X:0},{follower.Position.Z:0}), {ticks / 60.0:0} s driving");
    }

    [Test]
    public void TheNetworkHasItsDataForTheScreens()
    {
        CollectionAssert.AllItemsAreUnique(TransitLines.All.Select(l => l.Id));
        CollectionAssert.AllItemsAreUnique(TransitLines.All.Select(l => l.Number));
        foreach (var id in Ids())
        {
            var plan = Plan(id);
            var info = LineInfo.For(plan.Line, plan.Route);
            Assert.AreEqual(plan.Route.Stops.Count, info.Stops.Count);
            Assert.AreEqual(1, info.Stops.Count(s => s.Terminus));
            StringAssert.StartsWith(plan.Line.Number, info.Headsign);
            for (int i = 1; i < info.Stops.Count; i++) Assert.Greater(info.Stops[i].ArriveSec, info.Stops[i - 1].ArriveSec);
            var departures = info.Service.Departures();
            Assert.Greater(departures.Count, 3);
            CollectionAssert.IsOrdered(departures);
            Assert.That(info.JourneySec, Is.InRange(120, 1800));
            TestContext.Progress.WriteLine($"INFO {info.Headsign}: {info.LengthM / 1000:0.00} km, {info.JourneySec / 60:0.0} min, {departures.Count} departures a day");
        }
        var night = TransitLines.IndustrialNight.Service;
        Assert.AreEqual(23 * 3600, night.NextDeparture(12 * 3600));
        Assert.AreEqual(1 * 3600, night.NextDeparture(30 * 60), "after midnight");
        Assert.IsTrue(TransitLines.Express.Service.IsPeak(8 * 3600));
        Assert.IsFalse(TransitLines.Express.Service.IsPeak(12 * 3600));
    }

    [TestCaseSource(nameof(Ids))]
    public void AServiceIsJudgedOnItsStopsAndTimes(string id)
    {
        var plan = Plan(id);
        var table = TransitTimetable.Build(plan.Line, plan.Route);
        int n = plan.Route.Stops.Count;

        var good = new ServiceRun(plan.Line, table);
        for (int i = 0; i < n; i++) { good.Arrive(i, table.ArriveSec[i] + 10); good.Passengers(8, 8); }
        good.Drive(8, plan.Route.LengthM, 1.0 / 60);
        var report = good.Finish(table.JourneySec + 10);
        Assert.IsTrue(report.Completed);
        Assert.AreEqual(n, report.OnTime);
        Assert.AreEqual(10, report.MeanDelaySec, 1e-6);
        Assert.AreEqual(3, report.Stars, string.Join(", ", report.Objectives.Select(o => o.Objective.Kind + " " + o.Met)));

        var late = new ServiceRun(plan.Line, table);
        for (int i = 0; i < n; i++) late.Arrive(i, table.ArriveSec[i] + plan.Line.LateAfterSec + 1);
        for (int i = 0; i < 4; i++) { late.Drive(20, 0, 1.0 / 60); late.Drive(5, 0, 0.5); late.Drive(5, 0, 0.5); }
        var poor = late.Finish(table.JourneySec * 2);
        Assert.IsTrue(poor.Completed);
        Assert.AreEqual(n, poor.Late);
        Assert.AreEqual(4, poor.HarshBrakes);
        Assert.Less(poor.Stars, 3);

        var cut = new ServiceRun(plan.Line, table);
        cut.Arrive(0, table.ArriveSec[0]);
        var short_ = cut.Finish(60);
        Assert.IsFalse(short_.Completed);
        Assert.AreEqual(n - 1, short_.Missed);
        Assert.AreEqual(0, short_.Stars);
        Assert.IsTrue(short_.Objectives.All(o => !o.Met));
    }

    [TestCaseSource(nameof(Ids))]
    public void EachStopIsAsBusyAsTheLineSays(string id)
    {
        var plan = Plan(id);
        var totals = new int[plan.Line.Stops.Count];
        for (ulong seed = 1; seed <= 20; seed++)
        {
            var shift = TransitShift.Create(plan, seed);
            for (int i = 0; i < totals.Length; i++)
            {
                var stop = plan.Line.Stops[i];
                int waiting = shift.Waiting(i).Count;
                totals[i] += waiting;
                if (i == totals.Length - 1) Assert.AreEqual(0, waiting, "nobody boards at the terminus");
                else Assert.That(waiting, Is.InRange(stop.MinWaiting, stop.MaxWaiting), stop.Name + " seed " + seed);
            }
            Assert.AreEqual(Enumerable.Range(0, totals.Length).Sum(i => shift.Waiting(i).Count),
                Enumerable.Range(0, totals.Length).SelectMany(i => shift.Waiting(i)).Select(a => a.Id).Distinct().Count(), "one id each");
        }
        TestContext.Progress.WriteLine($"DEMAND {id}: " + string.Join(", ", totals.Select((t, i) => $"{plan.Line.Stops[i].Name} {t / 20.0:0.0}")));
    }

    [Test]
    public void TheNightLineHasItsOwnTrouble()
    {
        var night = Plan("n7");
        var seen = new HashSet<NightKind>();
        for (ulong seed = 1; seed <= 40; seed++)
        {
            var list = TransitShift.Incidents(night, seed);
            Assert.AreEqual(2, list.Count);
            Assert.That(list[0].AtM, Is.InRange(200f, (float)night.Route.LengthM));
            Assert.That(list[1].AtM, Is.InRange(list[0].AtM + 1f, (float)night.Route.LengthM));
            foreach (var i in list)
            {
                seen.Add(i.Kind);
                Assert.AreEqual(i.Kind == NightKind.Intoxicated, i.Scenario != NightScenario.None);
            }
        }
        Assert.AreEqual(4, seen.Count);
        Assert.AreEqual(0, TransitShift.Incidents(Plan("x1"), 1).Count);
        var stops = night.Route.Stops.Select(s => (float)s.DistanceM).ToList();
        for (ulong seed = 1; seed <= 20; seed++)
            Assert.GreaterOrEqual(ShiftEvents.Plan(seed, stops, (float)night.Line.HazardIntensity).Count, 3, "seed " + seed);
    }
}
