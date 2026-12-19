using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Passengers;
using TerribleTransit.Stations;

namespace TerribleTransit.Game.PlayModeTests
{
    /// <summary>The road events: a plan that only depends on the seed, warnings ahead, effects through the crew's own logic, counterplay.</summary>
    public sealed class ShiftEventsTests
    {
        static readonly float[] Stops = { 100f, 600f, 1100f, 1600f, 2100f, 2600f };

        /// <summary>A seed whose plan STARTS with the kind, so landing it does not drag earlier events along (the plans are deterministic, so this search is too).</summary>
        static ulong SeedWith(ShiftEventKind kind) { for (ulong s = 1; s < 2000; s++) { var p = ShiftEvents.Plan(s, Stops); if (p.Count > 0 && p[0].Kind == kind) return s; } Assert.Fail("no seed has " + kind); return 0; }

        static (DemoShift shift, ShiftEvents events, ShiftEvent ev) Setup(ShiftEventKind kind)
        {
            var seed = SeedWith(kind); var shift = new DemoShift(Stops, 1); var events = new ShiftEvents(seed, Stops);
            return (shift, events, events.All.First(e => e.Kind == kind));
        }

        static void Drive(DemoShift shift, ShiftEvents events, float from, float to, float speed, bool navigator = false)
        {
            for (float d = from; d <= to; d += 5f) { shift.Tick(0.02f, d, speed, null); events.Tick(d, speed, shift, navigator); }
        }

        [Test] public void The_Plan_Depends_Only_On_The_Seed_And_The_Stops()
        {
            var a = ShiftEvents.Plan(7, Stops); var b = ShiftEvents.Plan(7, Stops);
            Assert.AreEqual(string.Join("|", a), string.Join("|", b), "same seed, same road");
            var different = Enumerable.Range(1, 30).Select(s => string.Join("|", ShiftEvents.Plan((ulong)s, Stops))).Distinct().Count();
            Assert.Greater(different, 10, "other seeds give other roads");
            Assert.AreEqual(0, ShiftEvents.Plan(1, new float[] { 100f }).Count, "a route with one stop has no road events");
        }

        [Test] public void Events_Keep_Away_From_Stops_Are_In_Order_And_Never_Plan_A_Rush_Hour_At_The_Terminus()
        {
            for (ulong seed = 1; seed < 200; seed++)
            {
                var plan = ShiftEvents.Plan(seed, Stops); float last = -1f; var ids = new HashSet<int>();
                foreach (var e in plan)
                {
                    Assert.Greater(e.At, last, "in route order"); last = e.At; Assert.IsTrue(ids.Add(e.Id), "unique ids");
                    Assert.Greater(e.At, Stops[0], e.ToString()); Assert.Less(e.At, Stops[Stops.Length - 1], e.ToString());
                    if (e.Kind == ShiftEventKind.RushHour) Assert.Less(e.Stop, Stops.Length - 1, "nobody boards at the terminus");
                    else foreach (var s in Stops) Assert.Greater(System.Math.Abs(e.At - s), ShiftEvents.StopMarginM - 1f, "not on top of a stop: " + e);
                }
            }
        }

        static readonly float[] CityStops = { 75f, 195f, 270f, 390f, 525f, 645f, 720f, 840f, 975f, 1095f, 1170f, 1290f, 1425f, 1545f, 1620f, 1740f };

        [Test] public void The_Real_City_Route_With_Its_Short_Stop_Gaps_Gets_Events_Every_Shift()
        {
            for (ulong seed = 1; seed < 100; seed++)
            {
                var plan = ShiftEvents.Plan(seed, CityStops);
                Assert.GreaterOrEqual(plan.Count, ShiftEvents.MinEvents, "seed " + seed + " has too few events");
                foreach (var e in plan) { Assert.Greater(e.At, CityStops[0]); Assert.Less(e.At, CityStops[CityStops.Length - 1]); }
            }
            Assert.Greater(Enumerable.Range(1, 30).Select(s => string.Join("|", ShiftEvents.Plan((ulong)s, CityStops).Select(e => e.Kind))).Distinct().Count(), 10, "and they differ");
        }

        [Test] public void An_Event_Is_Announced_Ahead_Further_With_A_Navigator_And_Lands_Exactly_Once()
        {
            var (shift, events, ev) = Setup(ShiftEventKind.Pothole); int warned = 0, happened = 0; events.Warned += e => warned++; events.Happened += e => happened++;
            events.Tick(ev.At - ShiftEvents.WarnM - 20f, 10f, shift, false); Assert.AreEqual(0, warned, "too far to hear of it");
            events.Tick(ev.At - ShiftEvents.WarnM - 20f, 10f, shift, true); Assert.AreEqual(1, warned, "a manned navigator sees further");
            events.Tick(ev.At - 10f, 10f, shift, false); Assert.AreEqual(1, warned, "announced once"); Assert.AreEqual(0, happened);
            events.Tick(ev.At + 1f, 10f, shift, false); events.Tick(ev.At + 5f, 10f, shift, false); events.Tick(ev.At + 50f, 10f, shift, false);
            Assert.AreEqual(1, events.All.Count(e => e == ev && e.Phase == ShiftEventPhase.Happened)); Assert.AreEqual(1, events.All.Count(e => e.Kind == ShiftEventKind.Pothole && e.Phase == ShiftEventPhase.Happened && e == ev));
        }

        [Test] public void A_Pothole_Is_Gentle_When_Slow_And_Throws_Loose_Luggage_When_Fast()
        {
            var (slowShift, slowEvents, slowEv) = Setup(ShiftEventKind.Pothole); slowShift.Roof.Load(new Luggage { Id = 1, MassKg = 10f, HeightM = 0.4f });
            slowEvents.Tick(slowEv.At + 1f, 2f, slowShift, false);
            Assert.AreEqual(ShiftEventOutcome.Avoided, slowEv.Outcome); Assert.AreEqual(1, slowShift.Roof.Items.Count, "crept over it: the bag stays");
            var (fastShift, fastEvents, fastEv) = Setup(ShiftEventKind.Pothole); fastShift.Roof.Load(new Luggage { Id = 1, MassKg = 10f, HeightM = 0.4f });
            fastEvents.Tick(fastEv.At + 1f, 15f, fastShift, false);
            Assert.AreEqual(ShiftEventOutcome.Hit, fastEv.Outcome); Assert.AreEqual(0, fastShift.Roof.Items.Count, "flew over it: the loose bag is gone"); Assert.Greater(fastEv.Effect, 0.5f);
        }

        [Test] public void A_Low_Bridge_Takes_Tall_Bags_Unless_The_Roof_Operator_Is_There()
        {
            var (a, ea, eva) = Setup(ShiftEventKind.LowBridge); a.Roof.Load(new Luggage { Id = 1, MassKg = 10f, HeightM = 0.7f }); a.Roof.Load(new Luggage { Id = 2, MassKg = 10f, HeightM = 0.3f });
            ea.Tick(eva.At + 1f, 8f, a, false);
            Assert.AreEqual(ShiftEventOutcome.Hit, eva.Outcome); Assert.AreEqual(1, a.Roof.Items.Count, "the tall bag went, the flat one stayed"); Assert.AreEqual(2, a.Roof.Items[0].Id);
            var (b, eb, evb) = Setup(ShiftEventKind.LowBridge); b.RoofManned = true; b.Roof.Load(new Luggage { Id = 1, MassKg = 10f, HeightM = 0.7f });
            eb.Tick(evb.At + 1f, 8f, b, false);
            Assert.AreEqual(ShiftEventOutcome.Avoided, evb.Outcome); Assert.AreEqual(1, b.Roof.Items.Count, "a manned roof lays the tall bags flat");
        }

        [Test] public void A_Rush_Hour_Puts_More_People_At_That_Stop_The_Same_Way_Every_Time()
        {
            var (shift, events, ev) = Setup(ShiftEventKind.RushHour); int before = shift.Waiting(ev.Stop).Count;
            events.Tick(ev.At + 1f, 8f, shift, false);
            int added = shift.Waiting(ev.Stop).Count - before; Assert.That(added, Is.InRange(3, 5)); Assert.AreEqual((int)ev.Effect, added);
            var ids = shift.Waiting(ev.Stop).Select(p => p.Id).ToList(); Assert.AreEqual(ids.Count, ids.Distinct().Count(), "new ids are unique");
            var (shift2, events2, ev2) = Setup(ShiftEventKind.RushHour); events2.Tick(ev2.At + 1f, 8f, shift2, false);
            Assert.AreEqual(string.Join(",", shift.Waiting(ev.Stop).Select(p => p.ArchetypeId)), string.Join(",", shift2.Waiting(ev2.Stop).Select(p => p.ArchetypeId)), "repeatable");
        }

        [Test] public void A_Blown_Fuse_And_A_Flat_Tyre_Are_Fixed_By_The_Mechanic_And_Cost_Power_Until_Then()
        {
            var (shift, events, ev) = Setup(ShiftEventKind.BlownFuse);
            events.Tick(ev.At + 1f, 8f, shift, false); Assert.IsTrue(shift.Mechanic.FuseBlown); Assert.AreEqual(0.5f, shift.Mechanic.PowerFactor, 0.01f);
            Assert.IsTrue(shift.MechanicAction(0f).IsOk, "the mechanic's button replaces it"); Assert.IsFalse(shift.Mechanic.FuseBlown);
            var (tyreShift, tyreEvents, tyreEv) = Setup(ShiftEventKind.FlatTyre);
            tyreEvents.Tick(tyreEv.At + 1f, 8f, tyreShift, false); Assert.IsTrue(tyreShift.Mechanic.TyreFlat); Assert.AreEqual(0f, tyreShift.Mechanic.PowerFactor);
            Assert.IsFalse(tyreShift.MechanicAction(8f).IsOk, "not while rolling"); Assert.IsTrue(tyreShift.MechanicAction(0f).IsOk); Assert.IsFalse(tyreShift.Mechanic.TyreFlat);
        }

        [Test] public void The_Road_Event_Counts_Travel_In_The_Replicated_View_And_Bad_Kinds_Are_Refused()
        {
            var a = new ShiftView(); a.RoadWarnings = 3; a.RoadHits = 2; a.RoadAvoids = 1; a.LastWarnKind = (byte)ShiftEventKind.LowBridge; a.LastHitKind = (byte)ShiftEventKind.FlatTyre;
            var bytes = a.EncodeScalars(); Assert.LessOrEqual(bytes.Length, ShiftView.ScalarLimit, "still fits the snapshot limit");
            var b = new ShiftView(); Assert.IsTrue(b.DecodeScalars(bytes));
            Assert.AreEqual(3, b.RoadWarnings); Assert.AreEqual(2, b.RoadHits); Assert.AreEqual(1, b.RoadAvoids); Assert.AreEqual((byte)ShiftEventKind.LowBridge, b.LastWarnKind); Assert.AreEqual((byte)ShiftEventKind.FlatTyre, b.LastHitKind);
            var bad = (byte[])bytes.Clone(); bad[bad.Length - 1] = 99;                                    // an event kind that does not exist
            var c = new ShiftView(); c.RoadHits = 7; Assert.IsFalse(c.DecodeScalars(bad)); Assert.AreEqual(7, c.RoadHits, "a refused message changes nothing");
            var neg = (byte[])bytes.Clone(); neg[neg.Length - 2 - 12 + 3] = 0xFF;                           // top byte of RoadWarnings: a negative count
            Assert.IsFalse(new ShiftView().DecodeScalars(neg));
        }

        [Test] public void A_Whole_Shift_Drive_Meets_Every_Planned_Event_In_Order_Without_Errors()
        {
            var shift = new DemoShift(Stops, 1); var events = new ShiftEvents(3, Stops); var order = new List<int>(); events.Happened += e => order.Add(e.Id);
            Drive(shift, events, 0f, 2700f, 9f);
            Assert.AreEqual(events.All.Count, events.HappenedCount); Assert.That(order, Is.Ordered); Assert.IsTrue(events.All.All(e => e.Phase == ShiftEventPhase.Happened && e.Outcome != ShiftEventOutcome.None));
        }

        /// <summary>J11: the one way a rush hour is avoided - its stop was served before the bus got to the event (free driving serves stops in any order).</summary>
        [Test] public void A_Rush_Hour_At_A_Stop_Already_Served_Is_Avoided()
        {
            var stops = new List<float> { 0f, 200f, 400f, 600f, 800f };
            for (ulong seed = 1; seed < 200; seed++)
            {
                var events = new ShiftEvents(seed, stops, 1f);
                ShiftEvent rush = null; foreach (var e in events.All) if (e.Kind == ShiftEventKind.RushHour) { rush = e; break; }
                if (rush == null) continue;
                var shift = new DemoShift(stops, seed);
                for (int i = 0; i < 100 && !shift.Served(rush.Stop); i++) shift.Tick(0.1f, stops[rush.Stop], 0f, null);
                Assert.IsTrue(shift.Served(rush.Stop));
                events.Tick(rush.At, 0f, shift, false);
                Assert.AreEqual(ShiftEventOutcome.Avoided, rush.Outcome);
                return;
            }
            Assert.Fail("no seed planned a rush hour");
        }
    }
}
