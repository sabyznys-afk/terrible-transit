using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.CityGen;
using TerribleTransit.Game;
using TerribleTransit.Sim;

/// <summary>
/// The highway coach and the S-bend it met a building in: the planner's turn radius keeps <see cref="RoadScenarioDrive.ComfortSlackM"/>
/// in hand above the coach's tightest circle. These pin that the slack changes the coach only, and drive the routes that failed
/// with the old slack. The footprint here is the game's collision box, not the drawn mesh.
/// </summary>
public sealed class HighwayFitTests
{
    const double OldComfortSlackM = 0.75;

    static double TurnRadius(HandlingProfile bus, double slack)
    {
        double min = RoadScenarioDrive.TightestRadiusM(bus) + RoadScenarioDrive.RadiusSlackM;
        return Math.Max(RoadScenarioDrive.ComfortRadiusM, min + slack);
    }

    [Test]
    public void TheWiderComfortSlackChangesOnlyTheHighwayCoach()
    {
        foreach (var bus in new[] { HandlingProfiles.City, HandlingProfiles.Minibus, HandlingProfiles.Party, HandlingProfiles.Regional })
            Assert.AreEqual(TurnRadius(bus, OldComfortSlackM), TurnRadius(bus, RoadScenarioDrive.ComfortSlackM), 1e-9, bus.Id);
        Assert.Greater(TurnRadius(HandlingProfiles.Highway, RoadScenarioDrive.ComfortSlackM), TurnRadius(HandlingProfiles.Highway, OldComfortSlackM) + 1.0);
    }

    /// <summary>Two of the six routes (of thirty measured) on which the coach met a building in an S-bend with the old slack.</summary>
    [TestCase("old_town", 4)]
    [TestCase("east_side", 5)]
    public void TheCoachDrivesTheRoutesThatOnceCaughtIt(string scenarioId, int seed)
    {
        // the coach is offered no generated line now (RoadScenarioDrive.NotOffered): the slack is driven on the planner that
        // judges only what is solid
        var drive = Drive("highway", scenarioId, seed, RoadScenarioDrive.ComfortSlackM);
        Assert.IsTrue(drive.Clean, drive.ToString());
    }

    /// <summary>Drives one planned route on the autopilot and says what it met.</summary>
    public static DriveResult Drive(string busId, string scenarioId, int seed, double? comfortSlack = null)
    {
        var city = City.Shared;
        var bus = Depot.Of(busId);
        var planner = Depot.Planner(busId);
        if (comfortSlack.HasValue)
        {
            var options = RoadScenarioDrive.Options(bus.Profile, RoadScenarioDrive.PathFree(city.World,
                bus.HalfLength + RoadScenarioDrive.LengthSlackM, bus.HalfWidth + RoadScenarioDrive.SideRoomM));
            options.TurnRadiusM = TurnRadius(bus.Profile, comfortSlack.Value);
            planner = new RoadPlanner(city.Graph, options, city.Plan.Landmarks, city.Plan.Masterplan);
        }
        var scenario = RoadScenarios.All.Single(s => s.Id == scenarioId);
        var route = RoadScenarioDrive.PlanFitting(planner, scenario, seed);
        var result = new DriveResult { Bus = busId, Scenario = scenarioId, Seed = seed };
        if (route == null) { result.Refused = true; return result; }

        var stops = RoadScenarioDrive.Stops(city.Graph, route, city.World, bus.HalfLength, bus.HalfWidth);
        var world = FreeRoamCity.Build(city.Plan, city.RoadLine, stops: stops.Where(s => s.Shelter).Select(s => s.Site).ToList());
        var follower = BusRouteFollower.ForProfile(RoadScenarioDrive.Source(route), bus.Profile);
        follower.Sequential = true;
        follower.EnableFreeRoam(world, bus.HalfLength, bus.HalfWidth);
        follower.AutoSteer = true; follower.TargetSpeedMps = 3.5f;
        int ticks = 0, limit = (int)(route.LengthM / 3.5 * 60 * 1.5);
        var roads = new CarriagewayMap(city.Plan);
        while (!follower.AtEnd && ticks++ < limit && follower.Returns == 0)
        {
            follower.Step();
            if (follower.EdgeContact) result.Touches++;
            // where the body is against the carriageway, sampled five times a second
            if (ticks % 12 != 0) continue;
            var box = follower.Box;
            foreach (var (right, forward) in new[] { (-1f, -1f), (-1f, 0f), (-1f, 1f), (1f, -1f), (1f, 0f), (1f, 1f) })
            {
                box.Point(right * box.HalfWidth, forward * box.HalfLength, out float x, out float z);
                double off = roads.Outside(x, z);
                if (off <= result.MaxOffCarriagewayM) continue;
                result.MaxOffCarriagewayM = off; result.OffAtX = x; result.OffAtZ = z;
            }
        }
        result.LengthM = route.LengthM; result.Ticks = ticks; result.Returns = follower.Returns; result.Arrived = follower.AtEnd;
        result.AtM = follower.RouteDistanceM; result.X = follower.Position.X; result.Z = follower.Position.Z;
        return result;
    }

    public sealed class DriveResult
    {
        public string Bus, Scenario;
        public int Seed, Touches, Returns, Ticks;
        public bool Refused, Arrived;
        public double LengthM, AtM, X, Z, MaxOffCarriagewayM, OffAtX, OffAtZ;
        public bool Clean => !Refused && Arrived && Touches == 0 && Returns == 0;
        public override string ToString() => Refused ? $"{Bus} {Scenario} seed {Seed}: refused"
            : $"{Bus} {Scenario} seed {Seed}: {(Clean ? "clean" : "FAILED")}, touches {Touches}, returns {Returns}, arrived {Arrived}, "
              + $"at {AtM:0} of {LengthM:0} m ({X:0},{Z:0}), ticks {Ticks}, off carriageway {MaxOffCarriagewayM:0.00} m at ({OffAtX:0},{OffAtZ:0})";
    }

    /// <summary>The paved carriageways as their centrelines and half widths: how far a point lies outside every one of them.</summary>
    sealed class CarriagewayMap
    {
        const double Cell = 32;
        readonly Dictionary<(int, int), List<(P2 A, P2 B, double Half)>> _cells = new Dictionary<(int, int), List<(P2, P2, double)>>();

        public CarriagewayMap(CityPlan city)
        {
            foreach (var road in city.Roads)
            {
                if (road.Class == RoadClass.Path) continue;
                double half = road.Class == RoadClass.Route ? CityGround.RoadHalfM : road.Width * 0.5;
                for (int i = 0; i + 1 < road.Points.Count; i++)
                {
                    P2 a = road.Points[i], b = road.Points[i + 1];
                    for (int x = (int)Math.Floor((Math.Min(a.X, b.X) - Cell) / Cell); x <= (int)Math.Floor((Math.Max(a.X, b.X) + Cell) / Cell); x++)
                        for (int z = (int)Math.Floor((Math.Min(a.Z, b.Z) - Cell) / Cell); z <= (int)Math.Floor((Math.Max(a.Z, b.Z) + Cell) / Cell); z++)
                        {
                            if (!_cells.TryGetValue((x, z), out var list)) _cells[(x, z)] = list = new List<(P2, P2, double)>();
                            list.Add((a, b, half));
                        }
                }
            }
        }

        public double Outside(double x, double z)
        {
            if (!_cells.TryGetValue(((int)Math.Floor(x / Cell), (int)Math.Floor(z / Cell)), out var list)) return Cell;
            double best = Cell;
            var p = new P2(x, z);
            foreach (var (a, b, half) in list)
            {
                P2 ab = b - a, ap = p - a;
                double len = P2.Dot(ab, ab), t = len < 1e-9 ? 0 : Math.Max(0, Math.Min(1, P2.Dot(ap, ab) / len));
                double d = (ap - ab * t).Length - half;
                if (d < best) best = d;
            }
            return Math.Max(0, best);
        }
    }

    static IEnumerable<TestCaseData> Overruns() =>
        from bus in new[] { "city", "highway" } from scenario in RoadScenarios.All from seed in Enumerable.Range(1, 3) select new TestCaseData(bus, scenario.Id, seed);

    /// <summary>
    /// A measuring run: where the body leaves the carriageway on the line itself, and what lies there. "Raised" is the first
    /// route's kerbed pavement, the only ground in the city that stands above the road; elsewhere the ground is level with it.
    /// </summary>
    [Explicit, Category("Sweep"), TestCaseSource(nameof(Overruns))]
    public void Overrun(string busId, string scenarioId, int seed)
    {
        var city = City.Shared;
        var bus = Depot.Of(busId);
        var route = RoadScenarioDrive.PlanFitting(Depot.Planner(busId), RoadScenarios.All.Single(s => s.Id == scenarioId), seed);
        Assert.IsNotNull(route);
        var roads = new CarriagewayMap(city.Plan);
        var street = new Path2(city.Plan.Roads[0].Points);
        var line = new Path2(route.Line);
        double flat = 0, raised = 0, flatMetres = 0, raisedMetres = 0;
        P2 flatAt = default, raisedAt = default;
        var beyond = new List<double>();
        for (double s = 0; s <= line.Length; s += 1)
        {
            var p = line.At(s, out var way);
            var box = new RoamBox((float)p.X, (float)p.Z, bus.HalfWidth, bus.HalfLength, (float)Math.Atan2(way.X, way.Z));
            bool onFlat = false, onRaised = false;
            for (int f = -4; f <= 4; f++)
                foreach (float side in new[] { -1f, 1f })
                {
                    box.Point(side * box.HalfWidth, f * box.HalfLength / 4f, out float x, out float z);
                    double off = roads.Outside(x, z);
                    if (off <= 0.3) continue;
                    var at = new P2(x, z);
                    double fromStreet = street.Distance(at);
                    bool kerbed = fromStreet > CityGround.RoadHalfM && fromStreet < CityGround.RoadHalfM + CityGround.WalkWidthM && !CityGround.Junction(city.Plan, at);
                    if (kerbed)
                    {
                        onRaised = true; if (off > raised) { raised = off; raisedAt = at; }
                        // how much wider the opening in the pavement would have to be for this point to be on flat ground
                        double need = city.Plan.Roads.Skip(1).Where(r => r.Class != RoadClass.Route).Min(r => Distance(r, at) - r.Width * 0.5);
                        beyond.Add(need);
                    }
                    else { onFlat = true; if (off > flat) { flat = off; flatAt = at; } }
                }
            if (onFlat) flatMetres++;
            if (onRaised) raisedMetres++;
        }
        TestContext.Progress.WriteLine($"OVER {busId} {scenarioId} {seed}: line {line.Length:0} m; flat ground {flatMetres:0} m, worst {flat:0.0} m at ({flatAt.X:0},{flatAt.Z:0}); "
            + $"raised pavement {raisedMetres:0} m, worst {raised:0.0} m at ({raisedAt.X:0},{raisedAt.Z:0})");
        beyond.Sort();
        if (beyond.Count > 0)
            TestContext.Progress.WriteLine($"NEED {busId} {scenarioId} {seed}: {beyond.Count} samples, median {beyond[beyond.Count / 2]:0.0}, 90th {beyond[beyond.Count * 9 / 10]:0.0}, most {beyond[beyond.Count - 1]:0.0}");
    }

    static double Distance(Road road, P2 p)
    {
        double best = double.MaxValue;
        for (int i = 0; i + 1 < road.Points.Count; i++)
        {
            P2 a = road.Points[i], ab = road.Points[i + 1] - a;
            double len = P2.Dot(ab, ab), t = len < 1e-12 ? 0 : Math.Max(0, Math.Min(1, P2.Dot(p - a, ab) / len));
            best = Math.Min(best, P2.Distance(p, a + ab * t));
        }
        return best;
    }

    static IEnumerable<TestCaseData> Sweep() =>
        from bus in Depot.Ids
        from scenario in RoadScenarios.All
        from seed in Enumerable.Range(1, bus == "highway" ? 10 : 3)
        select new TestCaseData(bus, scenario.Id, seed);

    /// <summary>A measuring run, not part of the suite: every bus over every scenario, and the coach also with the old slack.</summary>
    [Explicit, Category("Sweep"), TestCaseSource(nameof(Sweep)), Parallelizable(ParallelScope.None)]
    public void Measure(string busId, string scenarioId, int seed)
    {
        var now = Drive(busId, scenarioId, seed);
        TestContext.Progress.WriteLine("NOW " + now);
        if (busId == "highway") TestContext.Progress.WriteLine("OLD " + Drive(busId, scenarioId, seed, OldComfortSlackM));
        Assert.IsTrue(now.Clean, now.ToString());
    }
}
