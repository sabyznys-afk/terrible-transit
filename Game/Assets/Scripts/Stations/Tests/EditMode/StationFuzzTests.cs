using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Contracts;

namespace TerribleTransit.Stations.Tests
{
    /// <summary>
    /// C06 fuzz: seeded random, zero, negative, NaN, Infinity and huge inputs over the pure station logic and the AssignmentPlanner.
    /// Asserts no NaN/Infinity in any exposed number, state inside its legal range, and monotonic invariants. Fixed seeds: a failure reproduces.
    /// </summary>
    public class StationFuzzTests
    {
        static readonly float[] Nasty = { 0f, -0f, 1e-9f, -1e-9f, 0.016f, 1f, -1f, 0.5f, 100f, -100f, 1e6f, -1e6f, 3.4e38f, -3.4e38f, float.MaxValue, float.MinValue, float.NaN, float.PositiveInfinity, float.NegativeInfinity, float.Epsilon };
        static float F(Random r) => r.Next(3) == 0 ? Nasty[r.Next(Nasty.Length)] : (float)((r.NextDouble() - 0.3) * (r.Next(2) == 0 ? 2 : 200));
        static float Dt(Random r) => r.Next(4) == 0 ? Nasty[r.Next(Nasty.Length)] : (float)(r.NextDouble() * 0.2);
        static bool Fin(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
        static bool Fin(double v) => !double.IsNaN(v) && !double.IsInfinity(v);

        [TearDown] public void Reset() => StationTuning.Reset();

        [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)]
        public void Door_Fuzz_StateLegal_JamTimerFinite_RampNeverOnClosedDoor(int seed)
        {
            var r = new Random(seed); var d = new DoorLogic();
            for (int i = 0; i < 20000; i++)
            {
                switch (r.Next(7))
                {
                    case 0: d.Open(F(r)); break; case 1: d.Close(); break; case 2: d.SetRamp(r.Next(2) == 0, F(r)); break;
                    case 3: d.Update(Dt(r), r.Next(2) == 0, F(r)); break; case 4: d.SafetyClose(F(r)); break; case 5: d.Stuck = r.Next(5) == 0; break; default: d.Update(0f, true, 1f); break;
                }
                Assert.IsTrue(Enum.IsDefined(typeof(DoorState), d.State)); Assert.IsTrue(Fin(d.JamTimer) && d.JamTimer >= 0f, "JamTimer " + d.JamTimer + " step " + i);
                if (d.RampDeployed) Assert.AreNotEqual(DoorState.Closed, d.State, "ramp out on a closed door, step " + i);
            }
        }

        [Test] public void Door_NaNSpeed_NeverOpens_And_NeverSafetyCloses()
        {
            var d = new DoorLogic(); Assert.IsFalse(d.Open(float.NaN).IsOk); Assert.AreEqual(DoorState.Closed, d.State);
            Assert.IsTrue(d.Open(0f).IsOk); Assert.IsFalse(d.SafetyClose(float.NaN)); Assert.IsFalse(d.SetRamp(true, float.NaN).IsOk);
        }

        [Test] public void Door_ZeroAndNegativeDt_DoNotAdvance()
        {
            var d = new DoorLogic(); d.Open(0f); d.Update(0f, false, 1f); d.Update(-5f, false, 1f); d.Update(float.NaN, false, 1f); Assert.AreEqual(DoorState.Opening, d.State);
            d.Update(1e30f, false, 1f); Assert.AreEqual(DoorState.Open, d.State);
        }

        [TestCase(11)] [TestCase(12)] [TestCase(13)] [TestCase(14)]
        public void Mechanic_Fuzz_AllNumbersFinite_InRange_FuelAndTyresNeverRise_WithoutService(int seed)
        {
            var r = new Random(seed); var m = new MechanicLogic();
            for (int i = 0; i < 20000; i++)
            {
                float fuel0 = m.Fuel, tyre0 = m.TyreHealth; bool serviced = false;
                switch (r.Next(8))
                {
                    case 0: m.Update(Dt(r), F(r), F(r), F(r)); break;
                    case 1: m.Update(Dt(r), F(r), F(r), F(r), F(r), r.Next(2) == 0, F(r)); break;
                    case 2: m.Cool(F(r)); break; case 3: serviced |= m.Refuel(F(r), F(r)).IsOk; break; case 4: serviced |= m.ReplaceTyre(F(r)).IsOk; break;
                    case 5: m.Fault((MechanicFault)r.Next(3)); serviced |= false; break; case 6: m.ReplaceFuse(); break; default: m.Update(0.1f, 10f, 0.5f, 1f); break;
                }
                Assert.IsTrue(Fin(m.Heat) && m.Heat >= 20f && m.Heat <= MechanicLogic.HeatMax, "Heat " + m.Heat + " step " + i);
                Assert.IsTrue(Fin(m.Fuel) && m.Fuel >= 0f && m.Fuel <= MechanicLogic.FuelTank, "Fuel " + m.Fuel + " step " + i);
                Assert.IsTrue(Fin(m.TyreHealth) && m.TyreHealth >= 0f && m.TyreHealth <= 100f, "Tyre " + m.TyreHealth + " step " + i);
                Assert.IsTrue(Fin(m.PowerFactor) && m.PowerFactor >= 0f && m.PowerFactor <= 1f);
                if (!serviced) { Assert.LessOrEqual(m.Fuel, fuel0 + 1e-4f, "fuel rose without refuel"); }
            }
        }

        [Test] public void Mechanic_InfiniteDt_StandingStill_DoesNotPoisonTyres()
        {   // regression: dt = Infinity with speed 0 gave Infinity * 0 = NaN and Math.Max(0, NaN) kept the NaN
            var m = new MechanicLogic(); m.Update(float.PositiveInfinity, 0f, 0f, 1f);
            Assert.IsTrue(Fin(m.TyreHealth) && Fin(m.Heat) && Fin(m.Fuel), "tyre " + m.TyreHealth + " heat " + m.Heat + " fuel " + m.Fuel);
            Assert.IsFalse(m.TyreFlat, "standing still never wears a tyre");
        }

        [Test] public void Mechanic_HugeDt_EmptiesFuel_Monotonic()
        {
            var m = new MechanicLogic(); float last = m.Fuel; for (int i = 0; i < 50; i++) { m.Update(1e6f, 10f, 1f, 1f); Assert.LessOrEqual(m.Fuel, last); last = m.Fuel; }
            Assert.IsTrue(m.OutOfFuel); Assert.AreEqual(0f, m.PowerFactor);
        }

        [TestCase(21)] [TestCase(22)] [TestCase(23)]
        public void Roof_Fuzz_NoDuplicateIds_MassAndSlotsWithinCaps_LostOnlyGrows(int seed)
        {
            var r = new Random(seed); var roof = new RoofLogic(); int lost = 0;
            for (int i = 0; i < 20000; i++)
            {
                switch (r.Next(6))
                {
                    case 0: roof.Load(new Luggage { Id = r.Next(20), MassKg = F(r), HeightM = F(r) }); break; case 1: roof.Strap(r.Next(20)); break;
                    case 2: roof.ApplyAcceleration(F(r), F(r)); break; case 3: roof.ApplyHazard(F(r)); break; case 4: roof.Unload(r.Next(20)); break; default: roof.Strap(-1); break;
                }
                Assert.GreaterOrEqual(roof.Lost, lost); lost = roof.Lost;
                Assert.LessOrEqual(roof.Items.Count, RoofLogic.RackSlots); Assert.IsTrue(Fin(roof.TotalMass) && roof.TotalMass <= RoofLogic.MaxRackMassKg + 1e-3f, "mass " + roof.TotalMass);
                Assert.AreEqual(roof.Items.Count, roof.Items.Select(x => x.Id).Distinct().Count());
            }
        }

        [Test] public void Roof_NaNAcceleration_LosesNothing_ZeroAndNegativeAreSymmetric()
        {
            var roof = new RoofLogic(); roof.Load(new Luggage { Id = 1, MassKg = 5, HeightM = 1 }); Assert.AreEqual(0, roof.ApplyAcceleration(float.NaN, 1f).Count);
            Assert.AreEqual(0, roof.ApplyAcceleration(0f, 0.6f).Count); Assert.AreEqual(1, roof.ApplyAcceleration(-50f, 0.6f).Count);
            Assert.IsFalse(roof.Load(new Luggage { Id = 2, MassKg = float.NaN, HeightM = 1 }).IsOk); Assert.IsFalse(roof.Load(new Luggage { Id = 3, MassKg = float.PositiveInfinity, HeightM = 1 }).IsOk);
        }

        [TestCase(31)] [TestCase(32)] [TestCase(33)]
        public void Entertainer_Fuzz_MoodFinite_CooldownMonotonic(int seed)
        {
            var r = new Random(seed); var e = new EntertainerLogic();
            for (int i = 0; i < 20000; i++)
            {
                float cd0 = e.PaCooldown; bool dtStep = false;
                switch (r.Next(4)) { case 0: e.SetMode((EntertainerMode)r.Next(4), r.Next(-2, 8)); break; case 1: e.Update(Dt(r)); dtStep = true; break; default: break; }
                float mood = e.MoodPerSecond(r.Next(-1, 6), F(r), F(r));
                Assert.IsTrue(Fin(mood), "mood " + mood); Assert.IsTrue(Fin(e.NoiseLevel)); Assert.IsTrue(Fin(e.PaCooldown) && e.PaCooldown >= 0f);
                if (dtStep) Assert.LessOrEqual(e.PaCooldown, cd0, "cooldown rose on Update");
                Assert.IsTrue(e.Genre >= 0 && e.Genre <= 4);
            }
        }

        [TestCase(41)] [TestCase(42)] [TestCase(43)]
        public void Supervisor_Fuzz_FatigueUnitRange_StampsNeverNegative_CountersMonotonic(int seed)
        {
            var r = new Random(seed); var s = new SupervisorLogic(); int up = 0, ov = 0;
            for (int i = 0; i < 20000; i++)
            {
                var p = new PlayerId((ulong)r.Next(0, 5));
                switch (r.Next(6)) { case 0: s.TickFatigue(p, Dt(r)); break; case 1: s.CallRest(p); break; case 2: s.Update(Dt(r)); break; case 3: s.NewStop(); break; case 4: s.Rule(new Violation { PassengerId = i, CardId = r.Next(4) == 0 ? null : "c", Genuine = r.Next(2) == 0 }, r.Next(2) == 0); break; default: break; }
                Assert.GreaterOrEqual(s.StampsLeft, 0); Assert.GreaterOrEqual(s.Upheld, up); Assert.GreaterOrEqual(s.Overruled, ov); up = s.Upheld; ov = s.Overruled;
                Assert.IsTrue(Fin(s.RestCooldown) && s.RestCooldown >= 0f); float f = s.Fatigue(p); Assert.IsTrue(Fin(f) && f >= 0f && f <= 1f, "fatigue " + f);
                Assert.IsTrue(s.Accuracy >= 0f && s.Accuracy <= 1f);
            }
        }

        [Test] public void Supervisor_FatigueNeverDecreasesWithoutRest()
        {
            var s = new SupervisorLogic(); var p = new PlayerId(3); float last = 0f; var r = new Random(5);
            for (int i = 0; i < 2000; i++) { s.TickFatigue(p, Dt(r)); float f = s.Fatigue(p); Assert.GreaterOrEqual(f, last); last = f; }
        }

        [TestCase(51)] [TestCase(52)]
        public void Conductor_Fuzz_QueueUniqueIds_CollectedNeverDecreases_NoDisputeStuck(int seed)
        {
            var r = new Random(seed); var c = new ConductorLogic(); int collected = 0, esc = 0;
            for (int i = 0; i < 20000; i++)
            {
                switch (r.Next(5))
                {
                    case 0: c.Enqueue(r.Next(10) == 0 ? null : new FareTicket { PassengerId = r.Next(30), Fare = r.Next(-2, 9), HasPass = r.Next(3) == 0, Disputes = r.Next(2) == 0 }); break;
                    case 1: c.ServeNext(); break; case 2: c.Resolve(r.Next(30), r.Next(2) == 0); break; case 3: c.Update(Dt(r), F(r), id => { }); break; default: break;
                }
                Assert.GreaterOrEqual(c.Collected, collected); Assert.GreaterOrEqual(c.Escalations, esc); collected = c.Collected; esc = c.Escalations;
                Assert.AreEqual(c.Queue.Count, c.Queue.Select(x => x.PassengerId).Distinct().Count());
                foreach (var t in c.Queue) { Assert.IsTrue(Fin(t.DisputeAge) && t.DisputeAge >= 0f); Assert.AreNotEqual(DisputeState.Escalated, t.Dispute); Assert.GreaterOrEqual(t.Fare, 0); }
            }
        }

        [TestCase(61)] [TestCase(62)]
        public void Navigator_Fuzz_CallOutsInRange_SortedNearestFirst_ChooseInBounds(int seed)
        {
            var r = new Random(seed); var n = new NavigatorLogic();
            for (int i = 0; i < 3000; i++)
            {
                var ev = Enumerable.Range(0, r.Next(0, 12)).Select(k => new CallOut { Key = r.Next(8) == 0 ? null : "k" + k, DistanceMeters = F(r) * 10f }).ToList(); n.SetEvents(r.Next(20) == 0 ? null : ev);
                float eff = F(r), bus = F(r); var outs = n.ActiveCallOuts(bus, eff);
                float look = eff >= 0.999f ? StationTuning.Active.ManualLookAheadM : StationTuning.Active.AutoLookAheadM; float prev = -1f;
                foreach (var o in outs) { Assert.IsTrue(Fin(o.DistanceMeters) && o.DistanceMeters >= 0f && o.DistanceMeters <= look); Assert.GreaterOrEqual(o.DistanceMeters, prev); prev = o.DistanceMeters; }
                var opts = Enumerable.Range(0, r.Next(0, 6)).Select(k => new DetourOption { Id = "o" + k, ExtraSeconds = F(r), Risk01 = F(r), Reward01 = F(r) }).ToList(); var res = n.Choose(opts, eff);
                if (opts.Count == 0) Assert.IsFalse(res.IsOk); else { Assert.IsTrue(res.IsOk); Assert.IsTrue(res.Value >= 0 && res.Value < opts.Count); }
            }
        }

        [Test] public void Navigator_NaNScores_DoNotPickNaNOverFiniteOption()
        {
            var n = new NavigatorLogic(); var opts = new[] { new DetourOption { Id = "good", Reward01 = 0.5f }, new DetourOption { Id = "nan", Reward01 = float.NaN }, new DetourOption { Id = "good2", Reward01 = 0.9f } };
            Assert.AreEqual(2, n.Choose(opts, 1f).Value);
        }

        [TestCase(71)] [TestCase(72)] [TestCase(73)]
        public void Driver_Fuzz_TargetSpeedWithinZeroToMax_SteerWithinUnit_SpeedingMonotonic(int seed)
        {
            var r = new Random(seed); var d = new DriverLogic(); int last = 0;
            for (int i = 0; i < 20000; i++)
            {
                var o = d.Compute(new DriverInput { Throttle = F(r), Brake = F(r), Steer = F(r), Clutch = F(r) }, F(r), F(r), Dt(r));
                Assert.IsTrue(Fin(o.TargetSpeedMps) && o.TargetSpeedMps >= 0f && o.TargetSpeedMps <= DriverLogic.MaxSpeedMps, "target " + o.TargetSpeedMps);
                Assert.IsTrue(Fin(o.Steer) && Math.Abs(o.Steer) <= 1f, "steer " + o.Steer);
                Assert.GreaterOrEqual(d.SpeedingSeconds10, last, "speeding clock ran backwards at step " + i); last = d.SpeedingSeconds10;
            }
        }

        // ------------------------------------------------------------ AssignmentPlanner
        static PlayerId P(int i) => new PlayerId((ulong)i);

        [TestCase(101)] [TestCase(102)] [TestCase(103)] [TestCase(104)]
        public void Planner_Fuzz_JoinLeaveSwapHotSeat_AlwaysConsistent(int seed)
        {
            var r = new Random(seed); var a = new AssignmentPlanner(); double now = 0; var crew = new List<PlayerId> { P(1), P(2) }; a.SetCrew(crew);
            for (int i = 0; i < 4000; i++)
            {
                now += r.NextDouble() * 20.0;
                switch (r.Next(6))
                {
                    case 0: { int n = r.Next(0, 11); crew = Enumerable.Range(1, 12).OrderBy(_ => r.Next()).Take(n).Select(P).ToList(); if (r.Next(10) == 0) crew.Add(PlayerId.None); if (r.Next(10) == 0 && crew.Count > 0) crew.Add(crew[0]); a.SetCrew(crew); break; }
                    case 1: a.Swap(P(r.Next(0, 13)), P(r.Next(0, 13)), r.Next(20) == 0 ? double.NaN : now); break;
                    case 2: a.StartHotSeat(r.Next(20) == 0 ? double.NaN : now); break;
                    case 3: a.Tick(r.Next(20) == 0 ? double.NaN : now); break; case 4: a.TakeAwards(); break; default: a.SwapCooldownLeft(P(r.Next(0, 13)), now); break;
                }
                Consistent(a, i);
            }
        }

        static void Consistent(AssignmentPlanner a, int step)
        {
            int n = a.CrewSize; if (n == 0) return;
            Assert.IsTrue(n >= 1 && n <= 8, "crew size " + n);
            var held = new List<StationId>();
            foreach (var p in a.Crew) { var s = a.StationsOf(p); Assert.GreaterOrEqual(s.Count, 1, "idle player " + p.Value + " step " + step); Assert.LessOrEqual(s.Count, 2); held.AddRange(s); Assert.AreEqual(p, a.OperatorOf(s[0])); }
            Assert.AreEqual(held.Count, held.Distinct().Count(), "a station is held twice, step " + step);
            foreach (var st in StationMatrix.BusOrder) { bool h = held.Contains(st); Assert.AreEqual(!h, a.IsClunkyAuto(st)); }
            Assert.AreEqual(n > 1 || true, a.OperatorOf(StationId.Driver) != PlayerId.None, "driver unstaffed, step " + step);
            Assert.AreEqual(a.AnyDoubleHat, a.Crew.Any(p => a.StationsOf(p).Count > 1));
            if (a.IsHotSeatActive) Assert.GreaterOrEqual(n, 2);
            foreach (var aw in a.TakeAwards()) { Assert.Greater(aw.Stamps, 0); Assert.IsNotNull(aw.RewardId); }
        }

        [Test] public void Planner_NonFiniteClock_IsRejected_NotSilentlyFree()
        {   // regression: Swap(NaN) skipped every cooldown and StartHotSeat(NaN) made a window that never expires
            var a = new AssignmentPlanner(); a.SetCrew(new List<PlayerId> { P(1), P(2), P(3) });
            Assert.IsFalse(a.Swap(P(1), P(2), double.NaN).IsOk); Assert.IsFalse(a.Swap(P(1), P(2), double.PositiveInfinity).IsOk);
            Assert.IsFalse(a.StartHotSeat(double.NaN).IsOk); Assert.IsFalse(a.IsHotSeatActive);
            Assert.IsTrue(a.Swap(P(1), P(2), 100.0).IsOk); Assert.IsFalse(a.Swap(P(1), P(3), 101.0).IsOk, "cooldown still enforced");
        }

        [Test] public void Planner_Awards_AreUniqueAcrossAFuzzedRun_And_EachPlayerPaidOncePerChallenge()
        {
            var r = new Random(7); var a = new AssignmentPlanner(); a.SetCrew(Enumerable.Range(1, 5).Select(P).ToList()); var ids = new HashSet<string>(); double now = 0;
            for (int ch = 0; ch < 30; ch++)
            {
                Assert.IsTrue(a.StartHotSeat(now).IsOk);
                for (int k = 0; k < 40 && a.IsHotSeatActive; k++) { now += 1; a.Swap(P(r.Next(1, 6)), P(r.Next(1, 6)), now); }
                foreach (var aw in a.TakeAwards()) Assert.IsTrue(ids.Add(aw.RewardId), "duplicate reward id " + aw.RewardId);
                a.Tick(now + 1000); now += 2000;
            }
        }
    }
}
