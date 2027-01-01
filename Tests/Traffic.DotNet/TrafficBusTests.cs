using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Traffic;

/// <summary>What traffic does around a bus that brakes, pulls out, stands across a lane or drives any way it likes.</summary>
public class TrafficBusTests
{
    const float Lane = TrafficSim.LaneX;

    static TrafficBus Bus(float s, float speed, float x = Lane, float yaw = 0f) =>
        new TrafficBus { S = s, X = x, Speed = speed, Yaw = yaw, Length = 12f, Width = 2.55f, CanAvoid = true };

    static TrafficSim Empty(int seed = 1) => new TrafficSim(3000f, seed) { Spawning = false };

    static List<BusContact> Run(TrafficSim sim, float seconds, Func<float, TrafficBus> bus, Action<TrafficBus> check = null)
    {
        var hits = new List<BusContact>();
        for (float t = 0f; t < seconds; t += 0.05f)
        {
            var b = bus(t);
            sim.Step(0.05f, b);
            sim.TakeCollisions(hits);
            check?.Invoke(b);
        }
        return hits;
    }

    static bool Apart(Vehicle a, Vehicle b) =>
        Math.Abs(a.X - b.X) >= (a.Spec.Width + b.Spec.Width) * 0.5f - 0.01f || Math.Abs(a.S - b.S) >= (a.Spec.Length + b.Spec.Length) * 0.5f - 0.01f;

    [Test]
    public void EveryKindStopsBehindABusBrakingHardFromSpeed()
    {
        foreach (VehicleKind kind in Enum.GetValues(typeof(VehicleKind)))
        {
            var sim = Empty();
            var spec = VehicleSpec.Of(kind);
            // following at its own headway behind a bus going as fast as it likes to, which then stops dead at 8 m/s2
            float cruise = spec.TopSpeed * 0.8f, s = 500f, speed = cruise, last = 0f;
            var car = sim.Add(kind, 1, s - 6f - spec.Length * 0.5f - (2.2f + cruise * spec.HeadwaySeconds), cruise);
            var hits = Run(sim, 8f, t =>
            {
                float dt = t - last; last = t;
                if (t > 2f) speed = Math.Max(0f, speed - 8f * dt);
                s += speed * dt;
                return Bus(s, speed);
            });
            Assert.IsEmpty(hits, kind.ToString());
            Assert.Less(car.Front, s - 6f, kind.ToString());
        }
    }

    [Test]
    public void TrafficGivesWayToABusPullingOutOfABay()
    {
        var sim = Empty();
        float x = Lane + 3f, last = 0f, s = 500f, speed = 0f;
        var car = sim.Add(VehicleKind.Sedan, 1, 440f, 11f);
        float slowest = 11f;
        var hits = Run(sim, 12f, t =>
        {
            float dt = t - last; last = t;
            if (t > 1f) { speed = Math.Min(6f, speed + 1.2f * dt); s += speed * dt; x = Math.Max(Lane, x - 1f * dt); }
            return Bus(s, speed, x);
        }, _ => slowest = Math.Min(slowest, car.Speed));
        Assert.IsEmpty(hits);
        Assert.Less(slowest, 8f, "it slowed for the bus coming out");
    }

    [Test]
    public void ABusInItsBayIsPassedWithoutSlowing()
    {
        var sim = Empty();
        var car = sim.Add(VehicleKind.Sedan, 1, 440f, 11f);
        var hits = Run(sim, 12f, _ => Bus(500f, 0f, Lane + 3f), _ => Assert.Greater(car.Speed, 10f));
        Assert.IsEmpty(hits);
        Assert.Greater(car.Rear, 506f);
    }

    [Test]
    public void ACarBesideABusThatDrivesOffDropsBackAndComesHome()
    {
        var sim = Empty();
        var car = sim.Add(VehicleKind.Truck, 1, 484f, 0f);
        float s = 500f, speed = 0f, last = 0f;
        bool pulled = false, away = false;
        var hits = Run(sim, 60f, t =>
        {
            float dt = t - last; last = t;
            away |= pulled && car.Front > s - 4f;           // drive off once it is alongside
            if (away) { speed = Math.Min(12f, speed + 2f * dt); s += speed * dt; }
            return Bus(s, speed);
        }, _ => pulled |= car.Overtaking);
        Assert.IsTrue(pulled, "it never pulled out");
        Assert.IsTrue(away, "it never drew alongside");
        Assert.IsEmpty(hits);
        Assert.IsFalse(car.Overtaking);
        Assert.AreEqual(Lane, car.X, 0.05f);
    }

    [Test]
    public void ABusStandingAcrossBothLanesStopsBothWaysAndNothingGoesThroughIt()
    {
        var sim = Empty();
        var with = sim.Add(VehicleKind.Sedan, 1, 440f, 11f);
        var against = sim.Add(VehicleKind.Van, -1, 560f, 11f);
        var hits = Run(sim, 40f, _ => Bus(500f, 0f, 0f, (float)(Math.PI / 2)));
        Assert.IsEmpty(hits);
        Assert.IsFalse(with.Overtaking);
        Assert.IsFalse(against.Overtaking);
        Assert.Less(with.Speed, 0.1f);
        Assert.Less(against.Speed, 0.1f);
        Assert.Less(with.Front, 500f - 2.55f * 0.5f);
        Assert.Greater(against.Front, 500f + 2.55f * 0.5f);
    }

    [Test]
    public void OncomingTrafficPassesABusStandingInItsLane()
    {
        var sim = Empty();
        var car = sim.Add(VehicleKind.Sedan, -1, 560f, 10f);
        bool moved = false;
        var hits = Run(sim, 60f, _ => Bus(500f, 0f, -Lane), _ => moved |= car.Overtaking);
        Assert.IsTrue(moved);
        Assert.IsEmpty(hits);
        Assert.Less(car.Rear, 494f);
        Assert.AreEqual(-Lane, car.X, 0.05f);
    }

    [Test]
    public void AWreckIsShovedAlongNotDrivenThroughAndReportedOnce()
    {
        var sim = Empty();
        var wreck = sim.Add(VehicleKind.SmallCar, 1, 515f);
        wreck.Crashed = true;
        float s = 500f, last = 0f;
        var hits = Run(sim, 4f, t =>
        {
            float dt = t - last; last = t;
            s += 5f * dt;
            return Bus(s, 5f);
        }, b => Assert.GreaterOrEqual(wreck.S - b.S, (12f + 3.6f) * 0.5f - 0.3f, "inside the bus"));
        Assert.AreEqual(1, hits.Count);
        Assert.Greater(wreck.S, 520f);
    }

    [Test]
    public void TheHitSideFollowsTheBussOwnHeading()
    {
        var sim = Empty();
        var car = sim.Add(VehicleKind.Sedan, 1, 500f);
        car.Crashed = true;
        // the bus points back down the street and meets the car with its nose
        var hits = Run(sim, 0.1f, _ => Bus(508f, -3f, Lane, (float)Math.PI));
        Assert.AreEqual(1, hits.Count);
        Assert.AreEqual(BusZone.Front, hits[0].Zone);
        Assert.AreEqual(3f, hits[0].ClosingSpeed, 0.5f);
    }

    [Test]
    public void ATurnedBusDoesNotHitWhatOnlyItsBoundingBoxWouldTouch()
    {
        var sim = Empty();
        // beside the middle of a bus turned 45 degrees: well inside the box around it, clear of the bus itself
        var car = sim.Add(VehicleKind.SmallCar, 1, 505f);
        car.Crashed = true; car.X = -2.5f;
        Assert.IsEmpty(Run(sim, 0.1f, _ => Bus(500f, 0f, 1.5f, (float)(Math.PI / 4))));
    }

    [Test]
    public void TheNextCarGoesRoundAWreckAndTheWreckGoesInTheEnd()
    {
        var sim = Empty();
        var wreck = sim.Add(VehicleKind.Sedan, 1, 520f);
        wreck.Crashed = true;
        var car = sim.Add(VehicleKind.SmallCar, 1, 480f, 9f);
        Run(sim, 40f, _ => Bus(440f, 0f, 30f), _ => { if (sim.Vehicles.Contains(wreck)) Assert.IsTrue(Apart(car, wreck), "through the wreck"); });
        Assert.Greater(car.Rear, wreck.Front);
        Run(sim, 60f, _ => Bus(440f, 0f, 30f));
        Assert.IsFalse(sim.Vehicles.Contains(wreck));
    }

    [Test]
    public void ABusPutSomewhereElseIsNotHitByWhatStoodThere()
    {
        var sim = Empty();
        sim.Add(VehicleKind.Sedan, 1, 900f);
        sim.Step(0.05f, Bus(500f, 0f));
        Assert.IsEmpty(Run(sim, 1f, _ => Bus(900f, 0f)));
        Assert.IsEmpty(sim.Vehicles);
    }

    [Test]
    public void AJamFarFromTheBusIsCleared()
    {
        var sim = Empty();
        sim.Blocks.Add(new LaneBlock { From = 650f, To = 660f, Direction = 1 });
        sim.Blocks.Add(new LaneBlock { From = 600f, To = 700f, Direction = -1 });
        sim.Add(VehicleKind.Sedan, 1, 640f);
        sim.Add(VehicleKind.Sedan, -1, 705f);
        Run(sim, 70f, _ => Bus(500f, 0f, 30f));
        Assert.IsEmpty(sim.Vehicles);
    }

    [Test]
    public void AFreeDrivingBusNeverEndsUpInsideTraffic()
    {
        // a bus weaving over both lanes and turning, in thick traffic: no two vehicles that still drive may share room
        var sim = new TrafficSim(3000f, 9) { Density = TrafficDensity.Rush };
        float s = 100f, last = 0f;
        Run(sim, 200f, t =>
        {
            float dt = t - last; last = t;
            float speed = (t % 40f) < 25f ? 7f : 0f;
            s += speed * dt;
            return Bus(s, speed, (float)Math.Sin(t * 0.2) * 2.5f, (float)Math.Sin(t * 0.13) * 0.5f);
        }, _ =>
        {
            var on = sim.Vehicles.Where(v => !v.Crashed).ToList();
            for (int i = 0; i < on.Count; i++)
                for (int j = i + 1; j < on.Count; j++)
                    Assert.IsTrue(Apart(on[i], on[j]), $"t={sim.Seconds:0.0}: {on[i].S:0.0}/{on[i].X:0.0} and {on[j].S:0.0}/{on[j].X:0.0}");
        });
    }

    [Test]
    public void AClientHearsTheHostsTraffic()
    {
        var host = new TrafficSim(3000f, 3) { Density = TrafficDensity.Event };
        Run(host, 20f, _ => Bus(600f, 0f));
        var wire = TrafficWire.Encode(host, 600f);
        Assert.LessOrEqual(wire.Length, 249, "one gameplay message");
        var copy = new TrafficSim(3000f, 99) { Spawning = false };
        Assert.IsTrue(TrafficWire.TryApply(wire, copy));
        Assert.AreEqual(Math.Min(host.Vehicles.Count, TrafficWire.MaxVehicles), copy.Vehicles.Count);
        Assert.AreEqual(host.Seconds, copy.Seconds);
        foreach (var c in copy.Vehicles)
        {
            var h = host.Vehicles.Single(v => v.Id == c.Id);
            Assert.AreEqual(h.Kind, c.Kind);
            Assert.AreEqual(h.Direction, c.Direction);
            Assert.AreEqual(h.S, c.S, 0.13f);
            Assert.AreEqual(h.X, c.X, 0.07f);
            Assert.AreEqual(h.Speed, c.Speed, 0.06f);
            Assert.AreEqual(h.Braking, c.Braking);
        }
        var rolling = copy.Vehicles.First(v => v.Speed > 1f);
        float before = rolling.S;
        for (int i = 0; i < 40; i++) copy.Coast(0.05f);
        Assert.AreEqual(before + rolling.Direction * rolling.Speed * TrafficSim.CoastSeconds, rolling.S, 0.01f, "rolls on briefly, then stands");
    }

    [Test]
    public void AMangledMessageChangesNothing()
    {
        var sim = new TrafficSim(3000f, 3) { Spawning = false };
        sim.Add(VehicleKind.Van, 1, 10f);
        Assert.IsFalse(TrafficWire.TryApply(null, sim));
        Assert.IsFalse(TrafficWire.TryApply(new byte[3], sim));
        Assert.IsFalse(TrafficWire.TryApply(new byte[] { 0, 0, 0, 0, 2, 1, 2, 3 }, sim));
        Assert.IsFalse(TrafficWire.TryApply(new byte[] { 0, 0, 0, 0, 1, 1, 0, 200, 0, 0, 0, 0 }, sim));
        Assert.AreEqual(1, sim.Vehicles.Count);
        Assert.IsTrue(TrafficWire.TryApply(new byte[5], sim));
        Assert.IsEmpty(sim.Vehicles);
    }
}
