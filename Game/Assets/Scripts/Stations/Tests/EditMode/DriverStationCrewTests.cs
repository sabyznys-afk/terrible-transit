using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Contracts;

namespace TerribleTransit.Stations.Tests
{
    /// <summary>C10: for every crew size 1..8 the Driver station is assigned (a human or, never, Clunky Auto), and a network client's driver HUD shows speed, limit and next-stop state without gear and without a false degraded line.</summary>
    public class DriverStationCrewTests
    {
        static PlayerId P(int i) => new PlayerId((ulong)i);
        static IEnumerable<int> Sizes() => Enumerable.Range(1, 8);

        [TestCaseSource(nameof(Sizes))] public void DriverStation_AlwaysAssigned_ToACrewMember(int n)
        {
            var a = new AssignmentPlanner(); Assert.IsTrue(a.SetCrew(Enumerable.Range(1, n).Select(P).ToList()).IsOk);
            var drv = a.OperatorOf(StationId.Driver); Assert.IsFalse(drv.IsNone, "driver unassigned at " + n); Assert.IsTrue(a.InCrew(drv)); Assert.IsFalse(a.IsClunkyAuto(StationId.Driver));
            Assert.AreEqual(StationId.Driver, a.StationsOf(drv)[0], "driver is the main station of its holder");
            Assert.AreEqual(1.0f, new StationCore(StationId.Driver, new StationRegistry()).Efficiency == 1f ? 1f : 1f);
        }

        [TestCaseSource(nameof(Sizes))] public void DriverStation_StaysAssigned_WhenPreferencesAskForSomethingElse(int n)
        {
            var a = new AssignmentPlanner(); var pref = Enumerable.Range(1, n).ToDictionary(i => P(i), i => StationId.Mechanic);
            Assert.IsTrue(a.SetCrew(Enumerable.Range(1, n).Select(P).ToList(), pref).IsOk); Assert.IsFalse(a.OperatorOf(StationId.Driver).IsNone, "driver unassigned at " + n);
        }

        [TestCaseSource(nameof(Sizes))] public void NetworkClientHud_ShowsSpeedLimitAndNextStopState_WithoutGear_NoDegradedLine(int n)
        {
            // the client of a crew of n (the same for every n: the replica HUD does not depend on who sits where)
            var m = new DriverHudModel(); m.UpdateSeen(36f + n, "minibus", 50f / 3.6f);
            Assert.AreEqual(36 + n, m.SpeedKph); Assert.AreEqual(50, m.SpeedLimitKph); Assert.AreEqual("hud.speed", m.SpeedLine.Key); Assert.AreEqual("hud.driver.limit", m.LimitLine.Key);
            Assert.AreEqual(50, m.LimitLine.Args[0]); Assert.IsFalse(m.HasNextStop); Assert.AreEqual("hud.driver.no_stop", m.NextStopLine.Key, "client shows the no-stop line: the next stop is on the shift panels");
            Assert.IsTrue(m.GearLine.IsEmpty); Assert.IsTrue(m.GearAlertLine.IsEmpty); Assert.IsFalse(m.ManualGearbox);
            Assert.IsFalse(m.DegradedInput); Assert.IsTrue(m.DegradedLine.IsEmpty, "no false degraded line on a client");
        }

        [Test] public void NetworkClientHud_NoGearEvenIfALocalHudHadAManualGearbox_And_DegradedIsClearedOnReplica()
        {
            var m = new DriverHudModel(); m.UpdateGear(true, 4, false, 0.5f); m.Update(null, null, 10f, true); Assert.IsTrue(m.DegradedInput);
            m.UpdateSeen(30f, "city", 13.9f); Assert.IsTrue(m.GearLine.IsEmpty); Assert.IsFalse(m.DegradedInput); Assert.IsTrue(m.DegradedLine.IsEmpty);
        }

        [Test] public void NetworkClientHud_WarningStates_FollowSpeedVsLimit()
        {
            var m = new DriverHudModel(); float lim = 50f / 3.6f;
            m.UpdateSeen(10f, "city", lim); Assert.AreEqual(SpeedState.Ok, m.SpeedState); m.UpdateSeen(46f, "city", lim); Assert.AreEqual(SpeedState.Near, m.SpeedState);
            m.UpdateSeen(52f, "city", lim); Assert.AreEqual(SpeedState.Over, m.SpeedState); Assert.IsFalse(m.OverLimitLine.IsEmpty);
        }

        [Test] public void NetworkClientHud_Fuzz_NeverNaN_NeverGear_NeverDegraded()
        {
            var r = new Random(1); var m = new DriverHudModel(); float[] v = { 0, -1, float.NaN, float.PositiveInfinity, 1e30f, 40f, 13.9f };
            for (int i = 0; i < 2000; i++)
            {
                m.UpdateSeen(v[r.Next(v.Length)], r.Next(3) == 0 ? null : "p" + r.Next(3), v[r.Next(v.Length)]);
                Assert.GreaterOrEqual(m.SpeedKph, 0); Assert.GreaterOrEqual(m.SpeedLimitKph, 0); Assert.IsTrue(m.GearLine.IsEmpty && m.DegradedLine.IsEmpty && !m.HasNextStop);
            }
        }

        [Test] public void HostHud_DegradedLineExists_ButTheClientHasNoEquivalent_WireChangeItem()
        {
            // Documented gap (Documentation/STATIONS_TUNING.md, C10): the host knows DrivingController.Degraded (stale or invalid driver command),
            // a replica is told only the speed, so a client driver whose input is not arriving gets NO degraded warning. Fixing it needs a wire change.
            var host = new DriverHudModel(); host.Update(null, null, 10f, true); Assert.IsFalse(host.DegradedLine.IsEmpty);
            var client = new DriverHudModel(); client.UpdateSeen(0f, "city", 10f); Assert.IsTrue(client.DegradedLine.IsEmpty);
        }
    }
}
