using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Traffic;

public class TrafficTests
{
    static TrafficBus Bus(float s, float speed, bool canAvoid = true) =>
        new TrafficBus { S = s, X = TrafficSim.LaneX, Speed = speed, Length = 12f, Width = 2.55f, CanAvoid = canAvoid };

    static void Run(TrafficSim sim, float seconds, Func<float, TrafficBus> bus, Action check = null)
    {
        for (float t = 0f; t < seconds; t += 0.1f)
        {
            sim.Step(0.1f, bus(t));
            check?.Invoke();
        }
    }

    static void AssertNoOverlap(TrafficSim sim)
    {
        var all = sim.Vehicles;
        for (int i = 0; i < all.Count; i++)
            for (int j = i + 1; j < all.Count; j++)
            {
                var a = all[i]; var b = all[j];
                bool overlap = Math.Abs(a.X - b.X) < (a.Spec.Width + b.Spec.Width) * 0.5f - 0.01f
                               && Math.Abs(a.S - b.S) < (a.Spec.Length + b.Spec.Length) * 0.5f - 0.01f;
                Assert.IsFalse(overlap, $"t={sim.Seconds:0.0}: {a.Kind} {a.Id} at {a.S:0.0}/{a.X:0.0} and {b.Kind} {b.Id} at {b.S:0.0}/{b.X:0.0}");
            }
    }

    // a bus that drives, stops every 250 m for 20 s and obeys nothing else
    static Func<float, TrafficBus> StoppingBus()
    {
        float s = 0f, last = 0f, dwell = 0f, next = 250f, speed = 0f;
        return t =>
        {
            float dt = t - last; last = t;
            if (dwell > 0f) { dwell -= dt; speed = 0f; }
            else
            {
                speed = Math.Min(8f, speed + 1.2f * dt);
                s += speed * dt;
                if (s >= next) { next += 250f; dwell = 20f; speed = 0f; }
            }
            return Bus(s, speed);
        };
    }

    [TestCase(TrafficDensity.Quiet, 1)]
    [TestCase(TrafficDensity.Normal, 2)]
    [TestCase(TrafficDensity.Rush, 3)]
    [TestCase(TrafficDensity.Event, 4)]
    public void VehiclesNeverOverlapEachOther(TrafficDensity density, int seed)
    {
        var sim = new TrafficSim(3000f, seed) { Density = density };
        sim.StopLines.AddRange(SignalPlan.FromPoles(new[] { (400f, 4.4f), (415f, -4.4f), (900f, 4.4f), (915f, -4.4f), (1600f, 4.4f) }));
        Run(sim, 400f, StoppingBus(), () => AssertNoOverlap(sim));
    }

    [Test]
    public void DensitiesAreOrdered()
    {
        int Count(TrafficDensity d)
        {
            var sim = new TrafficSim(3000f, 7) { Density = d };
            sim.Step(0.1f, Bus(1000f, 0f));
            return sim.Vehicles.Count;
        }
        Assert.Less(Count(TrafficDensity.Night), Count(TrafficDensity.Normal));
        Assert.Less(Count(TrafficDensity.Normal), Count(TrafficDensity.Rush));
    }

    [Test]
    public void FollowerStopsBehindAStandingBusWhenTheOtherLaneIsBusy()
    {
        var sim = new TrafficSim(2000f, 1);
        var car = Filled(sim, 500f, 1, 420f, 12f);
        // the other lane is never clear: a queue of standing vehicles in it
        for (float s = 420f; s < 700f; s += 20f) sim.Add(VehicleKind.Sedan, -1, s).Crashed = true;
        Run(sim, 40f, _ => Bus(500f, 0f));
        Assert.Less(car.Speed, 0.1f);
        Assert.IsFalse(car.Overtaking);
        float gap = 500f - 6f - car.Front;
        Assert.That(gap, Is.InRange(0.5f, 5f));
    }

    [Test]
    public void OvertakesAStandingBusWhenTheOtherLaneIsClear()
    {
        var sim = new TrafficSim(2000f, 1);
        var car = Filled(sim, 500f, 1, 440f, 10f);
        bool moved = false, touched = false;
        var hits = new List<BusContact>();
        Run(sim, 60f, _ => Bus(500f, 0f), () => { moved |= car.Overtaking; sim.TakeCollisions(hits); });
        touched = hits.Any(h => h.VehicleId == car.Id);
        Assert.IsTrue(moved, "it never pulled out");
        Assert.IsFalse(touched);
        Assert.Greater(car.Rear, 506f);
        Assert.AreEqual(TrafficSim.LaneX, car.X, 0.05f, "back in its lane");
    }

    [Test]
    public void BrakesWhenTheBusStopsSuddenly()
    {
        var sim = new TrafficSim(3000f, 1);
        var car = Filled(sim, 500f, 1, 470f, 10f);
        var hits = new List<BusContact>();
        float s = 500f;
        Run(sim, 20f, t => { if (t < 3f) { s += 1f; return Bus(s, 10f); } return Bus(s, 0f); }, () => sim.TakeCollisions(hits));
        Assert.IsEmpty(hits);
        Assert.IsFalse(car.Crashed);
    }

    [Test]
    public void StopsAtARedLightAndGoesAtGreen()
    {
        var sim = new TrafficSim(2000f, 1);
        sim.StopLines.Add(new StopLine { S = 300f, Direction = 1, Junction = 0 });
        var car = Filled(sim, 100f, 1, 200f, 11f);
        bool ranRed = false, stood = false;
        float before = car.Front;
        Run(sim, SignalPlan.CycleSeconds * 3f, _ => Bus(100f, 0f, false), () =>
        {
            if (before <= 300f && car.Front > 300f && SignalPlan.At(0, sim.Seconds) == SignalColour.Red) ranRed = true;
            stood |= car.Speed < 0.1f && car.Front > 290f && car.Front <= 300.5f;
            before = car.Front;
        });
        Assert.IsFalse(ranRed);
        // it arrived during the first green or stood at the red; either way it is past by now
        Assert.IsTrue(stood || car.Front > 300f);
    }

    [Test]
    public void RunningIntoTheBusIsReportedOnceWithTheZoneThatWasHit()
    {
        var sim = new TrafficSim(2000f, 1);
        var car = Filled(sim, 100f, -1, 130f, 0f);
        car.Crashed = true;                                     // standing wreck
        var hits = new List<BusContact>();
        float s = 110f;
        Run(sim, 5f, _ =>
        {
            s = Math.Min(122f, s + 0.6f);
            var b = Bus(s, 6f); b.X = -TrafficSim.LaneX; return b;
        }, () => sim.TakeCollisions(hits));
        Assert.AreEqual(1, hits.Count);
        Assert.AreEqual(BusZone.Front, hits[0].Zone);
    }

    [Test]
    public void NothingIsPutAheadOfAnUnmannedBus()
    {
        var sim = new TrafficSim(3000f, 5) { Density = TrafficDensity.Rush };
        float s = 100f;
        Run(sim, 120f, t => { s += 0.8f; return Bus(s, 8f, false); }, () =>
            Assert.IsFalse(sim.Vehicles.Any(v => v.Direction > 0 && v.S > s && v.S - s < 55f)));
    }

    [Test]
    public void VehiclesGoWhenTheBusHasMovedOn()
    {
        var sim = new TrafficSim(5000f, 2);
        sim.Step(0.1f, Bus(100f, 0f));
        sim.Step(0.1f, Bus(3000f, 0f));
        Assert.IsTrue(sim.Vehicles.All(v => Math.Abs(v.S - 3000f) <= TrafficSim.AheadM + 20f));
    }

    [Test]
    public void SameSeedSameTraffic()
    {
        string Play()
        {
            var sim = new TrafficSim(3000f, 11) { Density = TrafficDensity.Rush };
            Run(sim, 60f, StoppingBus());
            return string.Join(";", sim.Vehicles.Select(v => $"{v.Kind} {v.S:0.00} {v.X:0.00}"));
        }
        Assert.AreEqual(Play(), Play());
    }

    [Test]
    public void PolesBecomeStopLinesByTheSideTheyStandOn()
    {
        var lines = SignalPlan.FromPoles(new[] { (100f, 4.4f), (112f, -4.4f), (500f, -4.4f) });
        Assert.AreEqual(3, lines.Count);
        Assert.AreEqual(lines[0].Junction, lines[1].Junction);
        Assert.AreNotEqual(lines[0].Junction, lines[2].Junction);
        Assert.AreEqual(1, lines[0].Direction);
        Assert.AreEqual(-1, lines[1].Direction);
    }

    // one vehicle and nothing else
    static Vehicle Filled(TrafficSim sim, float busS, int direction, float s, float speed)
    {
        sim.Spawning = false;
        return sim.Add(VehicleKind.Sedan, direction, s, speed);
    }
}
