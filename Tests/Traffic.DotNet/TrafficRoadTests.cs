using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Traffic;

/// <summary>Traffic on a road network: junctions, signals, priority, closures, and the bus anywhere on it.</summary>
public class TrafficRoadTests
{
    // a crossroads: west-east is the x axis, south-north the z axis, every arm 200 m
    sealed class Cross
    {
        public TrafficNet Net = new TrafficNet();
        public int FromWest, FromEast, FromSouth, FromNorth;
        public int ToWest => TrafficNet.Twin(FromWest);
        public int ToEast => TrafficNet.Twin(FromEast);
        public int ToSouth => TrafficNet.Twin(FromSouth);
        public int ToNorth => TrafficNet.Twin(FromNorth);

        public Cross(int eastWestRank = 1, int northSouthRank = 1, bool signal = false)
        {
            int c = Net.AddNode(0, 0, signal);
            FromWest = Net.AddStreet(Net.AddNode(-200, 0), c, 8f, eastWestRank);
            FromEast = Net.AddStreet(Net.AddNode(200, 0), c, 8f, eastWestRank);
            FromSouth = Net.AddStreet(Net.AddNode(0, -200), c, 8f, northSouthRank);
            FromNorth = Net.AddStreet(Net.AddNode(0, 200), c, 8f, northSouthRank);
            Net.Finish();
        }
    }

    static TrafficSim Empty(TrafficNet net, int seed = 1) => new TrafficSim(net, seed) { Spawning = false };

    static TrafficBus Bus(float x, float z, float heading = 0f, float speed = 0f) =>
        new TrafficBus { PosX = x, PosZ = z, Heading = heading, Speed = speed, Length = 12f, Width = 2.55f, CanAvoid = true };

    static TrafficBus FarAway => Bus(-150f, 150f);

    static List<BusContact> Run(TrafficSim sim, float seconds, Func<float, TrafficBus> bus, Action<float> check = null)
    {
        var hits = new List<BusContact>();
        for (float t = 0f; t < seconds; t += 0.05f)
        {
            sim.Step(0.05f, bus(t));
            sim.TakeCollisions(hits);
            var all = sim.Vehicles;
            for (int i = 0; i < all.Count; i++)
                for (int j = i + 1; j < all.Count; j++)
                    if (!all[i].Crashed && !all[j].Crashed)
                        Assert.IsFalse(TrafficSim.Overlapping(all[i], all[j]),
                                       $"overlap t={t:0.0}: " + Tell(all[i]) + " | " + Tell(all[j]));
            check?.Invoke(t);
        }
        return hits;
    }

    static string Tell(Vehicle v) =>
        $"#{v.Id} {v.Kind} arc {v.Arc}->{v.Next} s {v.S:0.0} x {v.X:0.0} at ({v.PosX:0.0}, {v.PosZ:0.0}) h {v.Heading:0.00} v {v.Speed:0.0} grant {v.GrantNode} turn {v.Turn} over {v.Overtaking}";

    const float East = (float)(Math.PI / 2);

    [Test]
    public void CarsQueueBehindABusStoppedShortOfAJunction()
    {
        var net = new Cross().Net;
        var cross = new Cross();
        var sim = Empty(cross.Net);
        var first = sim.AddOn(VehicleKind.Sedan, cross.FromWest, 40f, 11f);
        var second = sim.AddOn(VehicleKind.Van, cross.FromWest, 15f, 11f);
        // the bus stands in the lane, and a wall of blocks keeps the oncoming side shut so nobody passes
        sim.Blocks.Add(new LaneBlock { Arc = cross.FromWest, From = 185f, To = 186f });
        var bus = Bus(-40f, -1.75f, East);
        var hits = Run(sim, 20f, _ => bus, t => { if (t < 2f) Assert.IsFalse(first.Overtaking); });
        Assert.IsEmpty(hits);
        Assert.Less(first.PosX, -46f - first.Spec.Length * 0.5f + 0.1f, "behind the bus");
        Assert.Less(second.PosX, first.PosX - (first.Spec.Length + second.Spec.Length) * 0.5f + 0.1f, "behind the first");
        Assert.Less(second.Speed, 0.5f);
    }

    [Test]
    public void ACarPullsOutRoundABusStoppedInItsLaneAndGoesOn()
    {
        var cross = new Cross();
        var sim = Empty(cross.Net);
        var car = sim.AddOn(VehicleKind.Sedan, cross.FromWest, 40f, 8f, cross.ToEast);
        var bus = Bus(-110f, -1.75f, East);
        bool passing = false;
        var hits = Run(sim, 40f, _ => bus, _ => passing |= car.Overtaking);
        Assert.IsEmpty(hits);
        Assert.IsTrue(passing, "it used the other lane");
        Assert.IsTrue(car.Arc != cross.FromWest || car.PosX > -100f, "past the bus");
    }

    [Test]
    public void TrafficGivesWayToABusPullingOutOfABay()
    {
        var cross = new Cross();
        var sim = Empty(cross.Net);
        var car = sim.AddOn(VehicleKind.Sedan, cross.FromWest, 5f, 11f, cross.ToEast);
        float slowest = 11f;
        var hits = Run(sim, 12f, t =>
        {
            float gone = Math.Max(0f, t - 1f);
            float speed = Math.Min(6f, 1.2f * gone), x = -130f + 0.6f * gone * gone, z = Math.Min(-1.75f, -4.75f + gone);
            return Bus(x, z, z < -1.75f && gone > 0f ? East - 0.15f : East, speed);
        }, _ => slowest = Math.Min(slowest, car.Speed));
        Assert.IsEmpty(hits);
        Assert.Less(slowest, 8f, "it slowed for the bus coming out");
    }

    [Test]
    public void TheSideStreetGivesWayToTheMainStreet()
    {
        var cross = new Cross(eastWestRank: 2, northSouthRank: 0);
        var sim = Empty(cross.Net);
        var main = sim.AddOn(VehicleKind.Sedan, cross.FromWest, 150f, 10f, cross.ToEast);
        var side = sim.AddOn(VehicleKind.Sedan, cross.FromSouth, 165f, 7f, cross.ToNorth);
        float mainIn = -1f, sideIn = -1f, slowest = 99f;
        Run(sim, 20f, _ => FarAway, t =>
        {
            if (mainIn < 0f && main.PosX > -3f) mainIn = t;
            if (sideIn < 0f && side.PosZ > -3f) sideIn = t;
            slowest = Math.Min(slowest, main.Speed);
        });
        Assert.Greater(mainIn, 0f);
        Assert.Greater(sideIn, mainIn, "the side street waited");
        Assert.Greater(slowest, 5f, "the main street did not stop");
    }

    [Test]
    public void CarsStopAtRedAndGoAtGreenAndTheCrossStreetHasItsOwnPhase()
    {
        var cross = new Cross(2, 1, signal: true);
        var sim = Empty(cross.Net);
        var main = sim.AddOn(VehicleKind.Sedan, cross.FromWest, 120f, 10f, cross.ToEast);
        var side = sim.AddOn(VehicleKind.Sedan, cross.FromSouth, 120f, 10f, cross.ToNorth);
        int crossedOnRed = 0;
        bool mainWas = true, sideWas = true, waited = false, mainThrough = false, sideThrough = false;
        Run(sim, SignalPlan.CycleSeconds * 2f, _ => FarAway, _ =>
        {
            bool m = main.Arc == cross.FromWest && main.Front < cross.Net.Arcs[cross.FromWest].Length - 0.5f;
            bool s = side.Arc == cross.FromSouth && side.Front < cross.Net.Arcs[cross.FromSouth].Length - 0.5f;
            if (mainWas && !m && sim.LightFor(cross.FromWest) == SignalColour.Red) crossedOnRed++;
            if (sideWas && !s && sim.LightFor(cross.FromSouth) == SignalColour.Red) crossedOnRed++;
            mainWas = m; sideWas = s;
            mainThrough |= main.Arc == cross.ToEast; sideThrough |= side.Arc == cross.ToNorth;
            waited |= s && side.Speed < 0.2f;
        });
        Assert.AreEqual(0, crossedOnRed);
        Assert.IsTrue(waited, "one of them met a red light");
        Assert.IsTrue(mainThrough && sideThrough);
        for (float t = 0f; t < SignalPlan.CycleSeconds; t += 0.5f)
            Assert.IsTrue(SignalPlan.At(3, t) == SignalColour.Red || SignalPlan.Cross(3, t) == SignalColour.Red, "never both");
    }

    [Test]
    public void TwoStreetsIntoOneTakeTurns()
    {
        var cross = new Cross();
        var sim = Empty(cross.Net);
        for (int i = 0; i < 3; i++)
        {
            sim.AddOn(VehicleKind.Sedan, cross.FromWest, 150f - i * 14f, 7f, cross.ToEast);
            sim.AddOn(VehicleKind.Sedan, cross.FromSouth, 150f - i * 14f, 7f, cross.ToEast);
        }
        Run(sim, 45f, _ => FarAway);
        Assert.IsTrue(sim.Vehicles.All(v => v.Arc != cross.FromWest && v.Arc != cross.FromSouth), "all six got through");
    }

    [Test]
    public void AClosedStreetIsNotTurnedInto()
    {
        var cross = new Cross();
        var sim = Empty(cross.Net);
        var cars = new List<Vehicle>();
        for (int i = 0; i < 6; i++) cars.Add(sim.AddOn(VehicleKind.SmallCar, cross.FromWest, 140f - i * 18f, 6f));
        sim.Close(cross.ToEast);
        sim.Close(cross.ToNorth);
        Run(sim, 40f, _ => FarAway);
        // south and back again from its far end
        Assert.IsTrue(cars.All(c => c.Arc == cross.ToSouth || c.Arc == cross.FromSouth), "the one street left: " + string.Join(",", cars.Select(c => c.Arc)));
    }

    [Test]
    public void ABlockedLaneIsPassedAndNoOneDrivesIntoAnother()
    {
        var cross = new Cross();
        var sim = Empty(cross.Net);
        var car = sim.AddOn(VehicleKind.Sedan, cross.FromWest, 30f, 8f, cross.ToEast);
        sim.Blocks.Add(new LaneBlock { Arc = cross.FromWest, From = 90f, To = 98f });
        bool passing = false;
        Run(sim, 40f, _ => FarAway, _ => passing |= car.Overtaking);
        Assert.IsTrue(passing);
        Assert.AreNotEqual(cross.FromWest, car.Arc);
    }

    [TestCase(0f, 0f, 0f, TestName = "AnyBus_InTheMiddleOfTheJunction")]
    [TestCase(-80f, 0f, 0f, TestName = "AnyBus_SidewaysAcrossBothLanes")]
    [TestCase(1.75f, 60f, 0f, TestName = "AnyBus_OnTheOtherStreet")]
    public void NobodyDrivesIntoABusWhereverItStands(float x, float z, float heading)
    {
        var cross = new Cross();
        var sim = Empty(cross.Net);
        int[] from = { cross.FromWest, cross.FromEast, cross.FromSouth, cross.FromNorth };
        foreach (int arc in from)
            for (int i = 0; i < 2; i++) sim.AddOn(VehicleKind.Sedan, arc, 90f - i * 25f, 9f);
        var bus = Bus(x, z, heading);
        Assert.IsEmpty(Run(sim, 40f, _ => bus));
    }

    [Test]
    public void TrafficWaitsForABusCrossingTheJunction()
    {
        var cross = new Cross(eastWestRank: 2, northSouthRank: 0);
        var sim = Empty(cross.Net);
        var car = sim.AddOn(VehicleKind.Sedan, cross.FromWest, 140f, 11f, cross.ToEast);
        // the bus comes up from the side street without stopping, against the priority
        var hits = Run(sim, 12f, t => Bus(1.75f, -45f + 7f * t, 0f, 7f));
        Assert.IsEmpty(hits);
        Assert.AreNotEqual(cross.FromWest, car.Arc, "and goes on afterwards");
    }

    // a grid of streets 150 m apart with signals on some corners
    static TrafficNet Grid(int n = 5)
    {
        var net = new TrafficNet();
        var id = new int[n, n];
        for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++) id[i, j] = net.AddNode(i * 150f, j * 150f, (i + j) % 3 == 0);
        for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
            {
                if (i + 1 < n) net.AddStreet(id[i, j], id[i + 1, j], 8f, j == 2 ? 2 : 1);
                if (j + 1 < n) net.AddStreet(id[i, j], id[i, j + 1], 8f, i == 2 ? 2 : 0);
            }
        return net.Finish();
    }

    [Test]
    public void FreeRoamAwayFromAnyRouteHasMovingTrafficThatKeepsApart()
    {
        var sim = new TrafficSim(Grid(), 7);
        var bus = Bus(75f, 75f);                    // in the middle of a block, on no street at all
        var used = new HashSet<int>();
        var start = new Dictionary<int, (float, float)>();
        int most = 0;
        var hits = Run(sim, 180f, _ => bus, t =>
        {
            foreach (var v in sim.Vehicles) { used.Add(v.Arc); if (!start.ContainsKey(v.Id)) start[v.Id] = (v.PosX, v.PosZ); }
            most = Math.Max(most, sim.Vehicles.Count);
        });
        Assert.IsEmpty(hits);
        Assert.Greater(sim.Vehicles.Count, 15);
        Assert.LessOrEqual(most, TrafficSim.MaxLive);
        Assert.Greater(used.Count, 20, "they use many streets");
        int moving = sim.Vehicles.Count(v => v.Speed > 1f || v.WaitedSeconds < 45f);
        Assert.GreaterOrEqual(moving, sim.Vehicles.Count * 9 / 10, "no gridlock");
    }

    [Test]
    public void VehiclesComeOnlyOutOfSightAndNightIsQuieterThanRush()
    {
        int Count(TrafficDensity density)
        {
            var sim = new TrafficSim(Grid(), 3) { Density = density };
            var bus = Bus(300f, 300f);
            var known = new HashSet<int>();
            Run(sim, 60f, _ => bus, t =>
            {
                foreach (var v in sim.Vehicles)
                    if (known.Add(v.Id) && t > 0.2f)
                        Assert.Greater(TrafficNet.Distance(v.PosX, v.PosZ, 300f, 300f), 85f, "appeared in sight");
            });
            return sim.Vehicles.Count;
        }
        Assert.Less(Count(TrafficDensity.Night), Count(TrafficDensity.Rush));
    }

    [Test]
    public void TheSameSeedDrivesTheSameAndAClientSeesWhatTheHostDoes()
    {
        var host = new TrafficSim(Grid(), 11);
        var twin = new TrafficSim(Grid(), 11);
        var client = new TrafficSim(Grid(), 99) { Spawning = false };
        var bus = Bus(300f, 301.75f, East);
        for (int i = 0; i < 600; i++) { host.Step(0.05f, bus); twin.Step(0.05f, bus); }

        var data = TrafficWire.EncodeRoads(host, bus.PosX, bus.PosZ);
        CollectionAssert.AreEqual(data, TrafficWire.EncodeRoads(twin, bus.PosX, bus.PosZ));
        Assert.LessOrEqual(data.Length, 249, "one gameplay message");
        Assert.IsTrue(TrafficWire.TryApply(data, client));
        Assert.AreEqual(Math.Min(host.Vehicles.Count, TrafficWire.MaxRoadVehicles), client.Vehicles.Count);
        Assert.AreEqual(host.Seconds, client.Seconds);
        foreach (var seen in client.Vehicles)
        {
            var real = host.Vehicles.Single(v => v.Id == seen.Id);
            Assert.AreEqual(real.Kind, seen.Kind);
            Assert.AreEqual(real.PosX, seen.PosX, 0.13f);
            Assert.AreEqual(real.PosZ, seen.PosZ, 0.13f);
            Assert.AreEqual(1f, Math.Cos(real.Heading - seen.Heading), 0.001);
            Assert.AreEqual(real.Indicator, seen.Indicator);
        }
        Assert.IsFalse(TrafficWire.TryApply(data, new TrafficSim(100f, 1)), "a single street does not take a network's message");
        Assert.IsFalse(TrafficWire.TryApply(data.Take(data.Length - 1).ToArray(), client));
    }
}
