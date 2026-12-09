using System;
using System.Collections.Generic;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Routes;

namespace TerribleTransit.Sim.Tests
{
    public class HandlingProfileTests
    {
        static readonly BusType[] Types = { BusType.Minibus, BusType.CityBus, BusType.RegionalCoach, BusType.HighwayCoach, BusType.PartyBus };
        static RouteSource Straight()
        {
            var specs = new List<string> { "id: h0\nstart: [0,0,0]\ngenerate:\n  kind: straight\n" }; for (int i = 1; i < 12; i++) specs.Add("id: h" + i + "\ngenerate:\n  kind: straight\n");
            return new RouteSource("h", RouteBaker.BakeSpecs(specs).Value);
        }

        struct M { public float T15, StopDist, Top; }
        static M Measure(HandlingProfile p)
        {
            var b = BusRouteFollower.ForProfile(Straight(), p); var m = new M(); b.TargetSpeedMps = 15f; int ticks = 0;
            while (b.SpeedKph / 3.6f < 14.99f && ticks < 6000) { b.Step(); ticks++; } m.T15 = ticks / 60f;
            b.TargetSpeedMps = 0f; float startDist = b.RouteChunk * 150f + b.RouteT * 150f; while (b.SpeedKph > 0.01f && ticks < 12000) { b.Step(); ticks++; }
            m.StopDist = b.RouteChunk * 150f + b.RouteT * 150f - startDist;
            var t = BusRouteFollower.ForProfile(Straight(), p); t.TargetSpeedMps = 99f; for (int i = 0; i < 60 * 40; i++) t.Step(); m.Top = t.SpeedKph / 3.6f; return m;
        }

        [Test] public void All_5_Profiles_Differ_Measurably_In_Accel_Braking_And_Top_Speed()
        {
            var ms = new M[5]; for (int i = 0; i < 5; i++) ms[i] = Measure(HandlingProfiles.For(Types[i]));
            for (int i = 0; i < 5; i++) for (int j = i + 1; j < 5; j++)
            {
                Assert.Greater(Math.Abs(ms[i].Top - ms[j].Top), 0.5f, $"top speed {Types[i]} vs {Types[j]}");
                Assert.Greater(Math.Abs(ms[i].StopDist - ms[j].StopDist) / Math.Max(ms[i].StopDist, ms[j].StopDist), 0.05f, $"braking distance {Types[i]} vs {Types[j]}");
                Assert.Greater(Math.Abs(ms[i].T15 - ms[j].T15) / Math.Max(ms[i].T15, ms[j].T15), 0.05f, $"time to 15 m/s {Types[i]} vs {Types[j]}");
            }
            for (int i = 0; i < 5; i++) Assert.That(ms[i].Top, Is.EqualTo(HandlingProfiles.For(Types[i]).MaxSpeedMps).Within(0.01f));
        }

        [Test] public void Profile_Id_And_Type_Reach_IBusState_And_Lookup_Works()
        {
            foreach (var t in Types) { var p = HandlingProfiles.For(t); var b = BusRouteFollower.ForProfile(Straight(), p); Assert.AreEqual(t, b.Type); Assert.AreEqual(p.Id, b.HandlingProfileId); Assert.AreSame(p, HandlingProfiles.ById(p.Id)); }
            Assert.IsNull(HandlingProfiles.ById("nope")); Assert.Throws<ArgumentNullException>(() => new BusRouteFollower(Straight()).ApplyProfile(null));
        }

        [Test] public void Profile_Values_Are_Sane() { foreach (var t in Types) { var p = HandlingProfiles.For(t); Assert.Greater(p.MaxAccelMps2, 0f); Assert.Greater(p.MaxBrakeMps2, p.MaxAccelMps2); Assert.LessOrEqual(p.MaxSpeedMps, BusRouteFollower.MaxSpeedMps); Assert.That(p.LurchK, Is.InRange(LurchForce.MinK, LurchForce.MaxK)); } }
    }
}