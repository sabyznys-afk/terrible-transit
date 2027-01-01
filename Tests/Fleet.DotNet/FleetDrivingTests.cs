using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.CityGen;
using TerribleTransit.Contracts;
using TerribleTransit.Fleet;
using TerribleTransit.Game;
using TerribleTransit.Routes;
using TerribleTransit.Sim;
using TerribleTransit.Stations;

/// <summary>Circles, braking, joint and identity, all through the game's own driving model.</summary>
public sealed class FleetDrivingTests
{
    static readonly string[] Ids = FleetCatalog.All.Select(s => s.Id).ToArray();
    static readonly HandlingProfile[] Existing = { HandlingProfiles.Minibus, HandlingProfiles.City, HandlingProfiles.Regional, HandlingProfiles.Highway, HandlingProfiles.Party };

    // open ground with a straight line on it, and the bus standing at its start heading +z
    static BusRouteFollower Open(VehicleSpec s)
    {
        var chunk = new ChunkData { Id = "straight", Stage = 1, Points = new[] { new Float3(0f, 0f, 0f), new Float3(0f, 0f, 150f), new Float3(0f, 0f, 300f) }, Stops = new float[0] };
        var bus = BusRouteFollower.ForProfile(new RouteSource("open", new List<ChunkData> { chunk }), s.Handling);
        bus.EnableFreeRoam(new RoamWorld(-600f, 600f, -600f, 600f, null), s.LengthM / 2f, s.WidthM / 2f);
        Assert.IsTrue(bus.PlaceAt(0f, 0f, 0f));
        return bus;
    }

    static void Corners(RoamBox box, List<(float x, float z)> into)
    {
        foreach (float right in new[] { -box.HalfWidth, box.HalfWidth })
            foreach (float forward in new[] { -box.HalfLength, box.HalfLength }) { box.Point(right, forward, out float x, out float z); into.Add((x, z)); }
    }

    [TestCaseSource(nameof(Ids))]
    public void TheDrivenCircleAtFullLockIsTheSpecs(string id)
    {
        var s = FleetCatalog.ById(id); var bus = Open(s);
        bus.AutoSteer = false; bus.SteerCommand = 1f; bus.TargetSpeedMps = VehicleSpec.WalkingPaceMps; bus.AssistLevel = 0f;   // the autopilot would ignore the wheel
        for (int i = 0; i < 300; i++) bus.Step();                      // the wheel is at its lock
        var path = new List<(float x, float z)>(); var corners = new List<(float x, float z)>();
        for (int i = 0; i < 2400; i++) { bus.Step(); path.Add((bus.Position.X, bus.Position.Z)); Corners(bus.Box, corners); }
        float cx = (path.Min(p => p.x) + path.Max(p => p.x)) / 2f, cz = (path.Min(p => p.z) + path.Max(p => p.z)) / 2f;
        double radius = (path.Max(p => p.x) - path.Min(p => p.x)) / 2.0;
        double outer = corners.Max(p => Math.Sqrt((p.x - cx) * (p.x - cx) + (p.z - cz) * (p.z - cz)));
        TestContext.Progress.WriteLine($"{id}: turning radius {radius:0.00} m (spec {s.TurningRadiusM:0.00}), outer corner {outer:0.00} m (spec {s.OuterTurningRadiusM:0.00}), inner side {s.InnerTurningRadiusM:0.00} m");
        double pivot = s.Handling.RearAxleM;      // the spec's circle is the rear axle's; the middle, measured here, runs a little wider
        Assert.AreEqual(Math.Sqrt(s.TurningRadiusM * s.TurningRadiusM + pivot * pivot), radius, 0.1);
        Assert.AreEqual(s.OuterTurningRadiusM, outer, 0.15);
        Assert.AreEqual(0, bus.AutoReturns);
    }

    [Test]
    public void TheHopperTurnsTighterThanAnyOtherBus()
    {
        double hopper = FleetCatalog.Hopper.TurningRadiusM;
        foreach (var other in Existing) Assert.Less(hopper, RoadScenarioDrive.TightestRadiusM(other) - 0.4, other.Id);
    }

    static (float seconds, float metres) SpeedUpAndStop(VehicleSpec s)
    {
        var bus = Open(s); bus.TargetSpeedMps = 10f;
        int ticks = 0; while (bus.SignedSpeedMps < 9.99f && ticks < 3000) { bus.Step(); ticks++; }
        float from = bus.OdometerM; bus.TargetSpeedMps = 0f;
        for (int i = 0; i < 3000 && bus.SignedSpeedMps > 0.001f; i++) bus.Step();
        return (ticks / 60f, bus.OdometerM - from);
    }

    [Test]
    public void TheyPullAwayAndStopDifferently()
    {
        var driven = FleetCatalog.All.ToDictionary(s => s.Id, SpeedUpAndStop);
        foreach (var pair in driven) TestContext.Progress.WriteLine($"{pair.Key}: 0 to 36 km/h in {pair.Value.seconds:0.0} s, stops from there in {pair.Value.metres:0.0} m");
        Assert.Less(driven["hopper"].seconds, driven["articulated"].seconds);
        Assert.Less(driven["hopper"].metres, driven["articulated"].metres);
        Assert.Greater(driven["heritage"].seconds, driven["hopper"].seconds + 1.5f);
        Assert.Greater(driven["heritage"].metres, driven["articulated"].metres + 2f, "drum brakes");
    }

    [Test]
    public void NoBusIsAnotherInNewPaint()
    {
        var ids = FleetCatalog.All.Select(s => s.Id).ToList();
        CollectionAssert.AllItemsAreUnique(ids);
        foreach (var other in Existing) CollectionAssert.DoesNotContain(ids, other.Id);
        Func<VehicleSpec, double>[] numbers = { s => s.LengthM, s => s.WidthM, s => s.TurningRadiusM, s => s.Handling.MaxAccelMps2, s => s.Handling.MaxBrakeMps2, s => s.Handling.MaxSpeedMps, s => s.TankLitres, s => s.FuelFactor, s => s.Capacity, s => s.Seats, s => s.Price, s => s.MinRank };
        for (int n = 0; n < numbers.Length; n++) CollectionAssert.AllItemsAreUnique(FleetCatalog.All.Select(numbers[n]).ToList(), "number " + n);
        foreach (var s in FleetCatalog.All)
        {
            Assert.AreEqual(s.Id, s.Handling.Id); Assert.AreEqual(s.BaseType, s.Handling.Type);
            Assert.AreSame(s.Handling, FleetCatalog.HandlingById(s.Id));
            Assert.IsTrue(s.Handling.Transmission.IsValid(out var why), why);
            Assert.AreEqual(BusDamage.SystemCount, s.WearScale.Length);
            Assert.IsTrue(s.WearScale.All(w => w > 0.5f && w < 2f));
            Assert.IsNotEmpty(s.Scenarios);
            foreach (var line in s.Scenarios) Assert.IsTrue(RoadScenarios.All.Any(r => r.Id == line), line);
        }
        Assert.AreSame(HandlingProfiles.City, FleetCatalog.HandlingById("city"));
        Assert.Greater(FleetCatalog.Heritage.Wear(BusSystem.Brakes, 10f), FleetCatalog.Hopper.Wear(BusSystem.Brakes, 10f));
    }

    [Test]
    public void FuelAndRangeDiffer()
    {
        var range = new Dictionary<string, float>();
        foreach (var s in FleetCatalog.All)
        {
            var spec = new FuelSpec(s.TankLitres, s.FuelFactor, s.EmptyKg);
            range[s.Id] = FuelTable.RangeKm(spec, 100f, s.Capacity / 2);
            TestContext.Progress.WriteLine($"{s.Id}: {FuelTable.LitresPerKm(spec, s.Capacity / 2):0.0} game litres per km half full, {range[s.Id]:0.0} km on a tank");
        }
        float city = FuelTable.LitresPerKm(FuelTable.Of(BusType.CityBus), 13);
        float Per(VehicleSpec s) => FuelTable.LitresPerKm(new FuelSpec(s.TankLitres, s.FuelFactor, s.EmptyKg), s.Capacity / 2);
        Assert.Less(Per(FleetCatalog.Hopper), city); Assert.Greater(Per(FleetCatalog.Heritage), city);
        Assert.Greater(Per(FleetCatalog.Articulated), Per(FleetCatalog.Heritage));
    }

    // ---- the joint

    [Test]
    public void TheJointStaysStraightOnAStraightRoad()
    {
        var joint = new Articulation(FleetCatalog.Articulated.Joint);
        joint.Reset(3f, 4f, 0.5f);
        for (int i = 1; i <= 600; i++) joint.Step(3f + (float)Math.Sin(0.5) * i * 0.1f, 4f + (float)Math.Cos(0.5) * i * 0.1f, 0.5f);
        Assert.AreEqual(0f, joint.JointRad, 1e-3f);
    }

    [Test]
    public void TheRearSectionCutsInAsTheCircleSaysItShould()
    {
        var s = FleetCatalog.Articulated; var bus = Open(s); var joint = new Articulation(s.Joint);
        joint.Reset(0f, 0f, 0f);
        bus.AutoSteer = false; bus.SteerCommand = 1f; bus.TargetSpeedMps = VehicleSpec.WalkingPaceMps; bus.AssistLevel = 0f;   // the autopilot would ignore the wheel
        var path = new List<(float x, float z)>(); var rear = new List<(float x, float z)>();
        for (int i = 0; i < 3000; i++)
        {
            bus.Step(); joint.Step(bus.Position.X, bus.Position.Z, bus.YawDegrees * (float)Math.PI / 180f);
            Assert.IsFalse(joint.AtStop, "full lock must not fold the joint to its stop");
            if (i < 900) continue;
            path.Add((bus.Position.X, bus.Position.Z)); rear.Add((joint.AxleX, joint.AxleZ));
        }
        double front = (path.Max(p => p.x) - path.Min(p => p.x)) / 2.0, back = (rear.Max(p => p.x) - rear.Min(p => p.x)) / 2.0;
        double expected = Articulation.SteadyAxleRadius(s.TurningRadiusM, s.Joint.HitchBehindM, s.Joint.HitchToAxleM);
        TestContext.Progress.WriteLine($"articulated: joint {joint.JointRad * 180 / Math.PI:0.0} deg, rear axle radius {back:0.00} m, front {front:0.00} m");
        Assert.AreEqual(expected, back, 0.1);
        Assert.Less(back, front - 0.8);
        Assert.Greater(joint.JointRad, 0.5f, "bends the right way in a right-hand circle");
    }

    [Test]
    public void TheJointNeverFoldsPastItsStop()
    {
        var spec = FleetCatalog.Articulated.Joint; var joint = new Articulation(spec);
        joint.Reset(0f, 0f, 0f);
        for (int i = 1; i <= 400; i++) joint.Step(0f, -i * 0.05f, i * 0.002f);          // pushed backwards, turning
        Assert.LessOrEqual(Math.Abs(joint.JointRad), spec.MaxJointDeg * (float)Math.PI / 180f + 1e-4f);
        Assert.IsTrue(joint.AtStop);
    }
}
