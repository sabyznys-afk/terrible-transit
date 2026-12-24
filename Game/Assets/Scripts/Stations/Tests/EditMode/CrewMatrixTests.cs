using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Contracts;

namespace TerribleTransit.Stations.Tests
{
    /// <summary>
    /// C05 machine-checkable crew matrix for crews 2..8. The expectation below is typed out SEPARATELY from StationMatrix.cs, from DR-0013.
    /// The matrix is AGENT-DERIVED and PROVISIONAL: the owner has not approved it. Tools/Validation/check_station_matrix.py compares the code table with
    /// Documentation/Decisions/DR-0013-station-matrix.md and Documentation/STATION_MATRIX.md and fails run_all on drift.
    /// </summary>
    public class CrewMatrixTests
    {
        // DR-0013: groups per crew size, and the stations left to Clunky Auto.
        static readonly Dictionary<int, string[]> Groups = new Dictionary<int, string[]>
        {
            { 2, new[] { "DN", "OR" } }, { 3, new[] { "D", "OR", "SM" } }, { 4, new[] { "D", "NC", "EO", "SM" } }, { 5, new[] { "D", "NC", "EO", "RS", "M" } },
            { 6, new[] { "D", "NC", "O", "E", "RS", "M" } }, { 7, new[] { "D", "N", "C", "O", "E", "RS", "M" } }, { 8, new[] { "D", "N", "C", "O", "E", "R", "S", "M" } },
        };
        static readonly Dictionary<int, string> Clunky = new Dictionary<int, string> { { 2, "CESM" }, { 3, "NCE" }, { 4, "R" }, { 5, "" }, { 6, "" }, { 7, "" }, { 8, "" } };
        // the only double-hat pairs DR-0013 lists, with the crew sizes they appear in
        static readonly Dictionary<string, int[]> Pairs = new Dictionary<string, int[]>
        {
            { "DN", new[] { 2 } }, { "OR", new[] { 2, 3 } }, { "SM", new[] { 3, 4 } }, { "NC", new[] { 4, 5, 6 } }, { "EO", new[] { 4, 5 } }, { "RS", new[] { 5, 6, 7 } },
        };
        static readonly Dictionary<char, StationId> L = new Dictionary<char, StationId>
        {
            { 'D', StationId.Driver }, { 'N', StationId.Navigator }, { 'C', StationId.Conductor }, { 'E', StationId.Entertainer },
            { 'O', StationId.DoorOperator }, { 'R', StationId.RoofOperator }, { 'S', StationId.Supervisor }, { 'M', StationId.Mechanic },
        };
        static PlayerId P(int i) => new PlayerId((ulong)i);
        static List<PlayerId> Crew(int n, int first = 1) => Enumerable.Range(first, n).Select(P).ToList();
        static StationId[] Stn(string s) => s.Select(c => L[c]).ToArray();
        static AssignmentPlanner Planned(int n) { var a = new AssignmentPlanner(); Assert.IsTrue(a.SetCrew(Crew(n)).IsOk); return a; }

        static IEnumerable<int> Sizes() => Groups.Keys;

        [TestCaseSource(nameof(Sizes))] public void Matrix_EqualsDR0013(int n)
        {
            var got = StationMatrix.Groups(n); Assert.AreEqual(Groups[n].Length, got.Count);
            for (int i = 0; i < got.Count; i++) CollectionAssert.AreEqual(Stn(Groups[n][i]), got[i], "group " + i + " at " + n);
            CollectionAssert.AreEquivalent(Stn(Clunky[n]), StationMatrix.ClunkyAuto(n), "Clunky Auto set at " + n);
        }

        [TestCaseSource(nameof(Sizes))] public void FullCoverage_EveryStationHeldOnceOrClunkyAuto_NoIdlePlayer(int n)
        {
            var a = Planned(n); var held = new List<StationId>();
            foreach (var p in a.Crew) { Assert.GreaterOrEqual(a.StationsOf(p).Count, 1, "idle player"); held.AddRange(a.StationsOf(p)); }
            Assert.AreEqual(held.Count, held.Distinct().Count(), "held twice");
            foreach (var s in StationMatrix.BusOrder) Assert.AreEqual(!held.Contains(s), a.IsClunkyAuto(s), s + " at " + n);
            Assert.AreEqual(8, held.Count + StationMatrix.ClunkyAuto(n).Count);
            if (n >= 5) Assert.AreEqual(0, StationMatrix.ClunkyAuto(n).Count, "crews of 5+ cover everything");
            Assert.AreNotEqual(PlayerId.None, a.OperatorOf(StationId.Driver));
        }

        [TestCaseSource(nameof(Sizes))] public void DoubleHat_OnlyWhereListed_AndOnlyNeighbours(int n)
        {
            var a = Planned(n);
            foreach (var p in a.Crew)
            {
                var s = a.StationsOf(p); if (s.Count < 2) continue;
                string key = new string(s.Select(x => L.First(kv => kv.Value == x).Key).ToArray());
                Assert.IsTrue(Pairs.ContainsKey(key) && Pairs[key].Contains(n), "pair " + key + " not listed for crew " + n);
                Assert.IsTrue(StationMatrix.IsLegalPair(s[0], s[1]));
            }
            Assert.AreEqual(Groups[n].Count(g => g.Length > 1) > 0, a.AnyDoubleHat);
            if (n > 2) Assert.IsFalse(a.StationsOf(a.OperatorOf(StationId.Driver)).Count > 1, "driver double-hats above two players");
        }

        [Test] public void DoubleHatPairsListed_AreExactlyThoseUsedInTheMatrix()
        {
            var used = new Dictionary<string, List<int>>();
            foreach (var kv in Groups) foreach (var g in kv.Value.Where(x => x.Length == 2)) { if (!used.ContainsKey(g)) used[g] = new List<int>(); used[g].Add(kv.Key); }
            CollectionAssert.AreEquivalent(Pairs.Keys, used.Keys); foreach (var k in Pairs.Keys) CollectionAssert.AreEquivalent(Pairs[k], used[k], k);
        }

        [Test] public void JoinLeave_Sequences_StayConsistent_And_Deterministic()
        {
            for (int start = 2; start <= 8; start++)
                for (int target = 2; target <= 8; target++)
                {
                    var a = Planned(start); var b = Planned(start);
                    int next = 100;
                    for (int n = start; n != target; n += Math.Sign(target - n))
                    {
                        var c = a.Crew.ToList(); if (target > n) c.Add(P(next++)); else c.RemoveAt(c.Count - 1);       // the newest joins last and leaves first
                        Assert.IsTrue(a.SetCrew(c).IsOk); Assert.IsTrue(b.SetCrew(c).IsOk);
                        Assert.AreEqual(c.Count, a.CrewSize);
                        foreach (var p in a.Crew) Assert.GreaterOrEqual(a.StationsOf(p).Count, 1);
                        foreach (var s in StationMatrix.BusOrder) Assert.AreEqual(b.OperatorOf(s), a.OperatorOf(s), "deterministic");
                    }
                    CollectionAssert.AreEqual(Groups[target].Select(Stn), Enumerable.Range(0, StationMatrix.Groups(target).Count).Select(i => StationMatrix.Groups(target)[i]));
                    Assert.AreNotEqual(PlayerId.None, a.OperatorOf(StationId.Driver), start + "->" + target);
                }
        }

        [Test] public void Join_ThenLeaveSamePlayer_RestoresEveryoneTheirMainStation()
        {
            for (int n = 2; n <= 7; n++)
            {
                var a = Planned(n); var before = a.Crew.ToDictionary(p => p.Value, p => a.StationsOf(p)[0]);
                var c = a.Crew.ToList(); c.Add(P(99)); a.SetCrew(c); c.RemoveAt(c.Count - 1); a.SetCrew(c);
                foreach (var p in a.Crew) Assert.AreEqual(before[p.Value], a.StationsOf(p)[0], "crew " + n + " player " + p.Value);
            }
        }

        [Test] public void DriverHolderKeepsTheWheel_WhenOthersJoinAndLeave()
        {
            var a = Planned(4); var drv = a.OperatorOf(StationId.Driver); var r = new Random(3);
            for (int i = 0; i < 300; i++)
            {
                var c = a.Crew.ToList(); if (c.Count < 8 && (c.Count <= 2 || r.Next(2) == 0)) c.Add(P(200 + i)); else { var cand = c.Where(p => p != drv).ToList(); c.Remove(cand[r.Next(cand.Count)]); }
                Assert.IsTrue(a.SetCrew(c).IsOk); Assert.AreEqual(drv, a.OperatorOf(StationId.Driver), "step " + i);
            }
        }

        [Test] public void Swap_Sequences_KeepTheTableIntact_AndSwapTwiceRestores()
        {
            var r = new Random(9);
            for (int n = 2; n <= 8; n++)
            {
                var a = Planned(n); double now = 0; var table = Enumerable.Range(0, n).Select(i => string.Join("", a.StationsOf(P(i + 1)))).OrderBy(x => x).ToList();
                for (int i = 0; i < 200; i++)
                {
                    now += 31; int x = r.Next(1, n + 1), y = r.Next(1, n + 1); var before = a.Operators();
                    var res = a.Swap(P(x), P(y), now);
                    if (x == y) { Assert.IsFalse(res.IsOk); Assert.IsTrue(before.SequenceEqual(a.Operators())); continue; }
                    Assert.IsTrue(res.IsOk);
                    CollectionAssert.AreEqual(table, Enumerable.Range(0, n).Select(k => string.Join("", a.StationsOf(P(k + 1)))).OrderBy(z => z).ToList(), "the set of groups never changes");
                    now += 31; Assert.IsTrue(a.Swap(P(x), P(y), now).IsOk); Assert.IsTrue(before.SequenceEqual(a.Operators()), "swapping back restores");
                }
            }
        }

        [Test] public void Swap_Cooldown_30s_RateLimited()
        {
            var a = Planned(4); Assert.IsTrue(a.Swap(P(1), P(2), 100).IsOk);
            Assert.AreEqual(ErrorCode.RateLimited, a.Swap(P(1), P(3), 129.9).Code); Assert.AreEqual(ErrorCode.RateLimited, a.Swap(P(3), P(2), 120).Code);
            Assert.IsTrue(a.Swap(P(1), P(3), 130).IsOk); Assert.AreEqual(0.0, a.SwapCooldownLeft(P(4), 130));
        }

        [TestCaseSource(nameof(Sizes))] public void HotSeat_Window60s_FirstChange2Stamps_CompletionBonus5_AllCrew(int n)
        {
            var a = Planned(n); Assert.IsTrue(a.StartHotSeat(10).IsOk); Assert.AreEqual(60.0, a.HotSeatTimeLeft(10)); Assert.AreEqual(HotSeatState.Active, a.HotSeat);
            Assert.IsFalse(a.StartHotSeat(11).IsOk, "one at a time");
            var order = a.Crew.ToList(); double t = 11;
            for (int i = 0; i + 1 < order.Count; i += 2) { Assert.IsTrue(a.Swap(order[i], order[i + 1], t).IsOk); Assert.AreEqual(a.IsHotSeatActive ? 0.0 : 30.0 - 0.0, a.SwapCooldownLeft(order[i], t), "no cooldown while the window is open"); t += 1; }
            if (n % 2 == 1) { Assert.IsTrue(a.Swap(order[0], order[n - 1], t).IsOk, "free swap again inside the window"); }
            Assert.AreEqual(HotSeatState.Completed, a.HotSeat);
            var aw = a.TakeAwards(); Assert.AreEqual(n, aw.Count(x => x.RewardId.EndsWith(":change")));
            Assert.IsTrue(aw.Where(x => x.RewardId.EndsWith(":change")).All(x => x.Stamps == 2));
            Assert.AreEqual(n, aw.Count(x => x.RewardId.EndsWith(":complete"))); Assert.IsTrue(aw.Where(x => x.RewardId.EndsWith(":complete")).All(x => x.Stamps == 5));
            Assert.AreEqual(2 * n, aw.Select(x => x.RewardId).Distinct().Count(), "reward ids unique");
            foreach (var p in a.Crew) Assert.AreEqual(2 + 5, aw.Where(x => x.Player == p).Sum(x => x.Stamps));
        }

        [Test] public void HotSeat_ExpiresAfter60s_PaysOnlyChanges_AndCooldownReturns()
        {
            var a = Planned(4); a.StartHotSeat(0); a.Swap(P(1), P(2), 5); a.Tick(59.9); Assert.IsTrue(a.IsHotSeatActive); a.Tick(60.0);
            Assert.AreEqual(HotSeatState.Expired, a.HotSeat); var aw = a.TakeAwards(); Assert.AreEqual(2, aw.Count); Assert.IsTrue(aw.All(x => x.Stamps == 2));
            Assert.AreEqual(0.0, a.HotSeatTimeLeft(61));
            // pins CURRENT behaviour (open design question, listed in STATIONS_TUNING.md): an in-window swap records its time, so its 30 s cooldown can outlive the window
            var b = Planned(4); b.StartHotSeat(0); b.Swap(P(1), P(2), 55); b.Tick(60.0); Assert.AreEqual(ErrorCode.RateLimited, b.Swap(P(1), P(3), 61).Code);
            Assert.IsTrue(a.Swap(P(1), P(3), 61).IsOk, "a swap at t=5 has cooled down by t=61");
        }

        [Test] public void HotSeat_SecondSeatChangeSamePlayer_PaysNothingExtra_And_CrewChangeCancels()
        {
            var a = Planned(5); a.StartHotSeat(0); a.Swap(P(1), P(2), 1); a.Swap(P(1), P(2), 2); a.Swap(P(1), P(3), 3);
            var aw = a.TakeAwards(); Assert.AreEqual(3, aw.Count, "players 1, 2 and 3 are each paid once"); Assert.IsTrue(a.IsHotSeatActive);
            a.SetCrew(Crew(5, 1).Concat(new[] { P(77) }).ToList()); Assert.AreEqual(HotSeatState.Cancelled, a.HotSeat); Assert.AreEqual(0, a.TakeAwards().Count);
            Assert.IsTrue(a.StartHotSeat(10).IsOk, "a new challenge may start after a cancel");
            Assert.AreEqual(0, a.TakeAwards().Count); a.Swap(P(1), P(2), 11); Assert.AreEqual(2, a.TakeAwards().Count, "the moved set was cleared: the new challenge pays again");
        }

        [Test] public void HotSeat_NeedsTwoPlayers()
        {
            var a = Planned(1); Assert.AreEqual(ErrorCode.InvalidState, a.StartHotSeat(0).Code);
        }

        /// <summary>The documented matrix table as rows, used by the docs generator check (kept here so the rows have one source in the tests too).</summary>
        [Test] public void DocsTableRows_AreDerivedFromTheCodeTable()
        {
            for (int n = 2; n <= 8; n++) Assert.AreEqual(string.Join(", ", Groups[n]), string.Join(", ", StationMatrix.Groups(n).Select(g => new string(g.Select(s => L.First(kv => kv.Value == s).Key).ToArray()))));
        }
    }
}
