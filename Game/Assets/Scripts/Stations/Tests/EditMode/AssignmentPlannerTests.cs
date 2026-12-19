using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Contracts;

namespace TerribleTransit.Stations.Tests
{
    /// <summary>C05: table-driven tests of the station matrix and the planner for every crew size 1..8 (2..8 are the supported ones). Matrix is PROVISIONAL (DR-0013).</summary>
    public class AssignmentPlannerTests
    {
        // Golden matrix: letters are D N C E O R S M = Driver Navigator Conductor Entertainer DoorOperator RoofOperator Supervisor Mechanic.
        // Groups are separated by '|', stations inside a group (double-hat) are written together. Typed out a second time on purpose:
        // a change to StationMatrix must be a conscious change here and in DR-0013.
        static readonly Dictionary<int, string> Golden = new Dictionary<int, string>
        {
            { 1, "DN" }, { 2, "DN|OR" }, { 3, "D|OR|SM" }, { 4, "D|NC|EO|SM" },
            { 5, "D|NC|EO|RS|M" }, { 6, "D|NC|O|E|RS|M" }, { 7, "D|N|C|O|E|RS|M" }, { 8, "D|N|C|O|E|R|S|M" },
        };
        static readonly Dictionary<char, StationId> Letter = new Dictionary<char, StationId>
        {
            { 'D', StationId.Driver }, { 'N', StationId.Navigator }, { 'C', StationId.Conductor }, { 'E', StationId.Entertainer },
            { 'O', StationId.DoorOperator }, { 'R', StationId.RoofOperator }, { 'S', StationId.Supervisor }, { 'M', StationId.Mechanic },
        };
        static readonly int[] Covered = { 0, 2, 4, 5, 7, 8, 8, 8, 8 };

        static string Describe(int n) => string.Join("|", StationMatrix.Groups(n).Select(g => new string(g.Select(s => Letter.First(kv => kv.Value == s).Key).ToArray())));
        static PlayerId P(int i) => new PlayerId((ulong)i);
        static List<PlayerId> Crew(int n) => Enumerable.Range(1, n).Select(P).ToList();
        static AssignmentPlanner Planned(int n) { var a = new AssignmentPlanner(); Assert.IsTrue(a.SetCrew(Crew(n)).IsOk); return a; }

        [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)] [TestCase(5)] [TestCase(6)] [TestCase(7)] [TestCase(8)]
        public void Matrix_MatchesGolden_AndKeepsItsRules(int n)
        {
            Assert.AreEqual(Golden[n], Describe(n), "matrix row for " + n + " players");
            var groups = StationMatrix.Groups(n);
            Assert.AreEqual(n, groups.Count, "one group per player");
            var all = groups.SelectMany(g => g).Concat(StationMatrix.ClunkyAuto(n)).ToList();
            Assert.AreEqual(8, all.Count, "every station exactly once, held or Clunky Auto");
            Assert.AreEqual(8, all.Distinct().Count());
            foreach (var g in groups)
            {
                Assert.LessOrEqual(g.Length, StationMatrix.MaxHats);
                if (g.Length == 2) Assert.IsTrue(StationMatrix.IsLegalPair(g[0], g[1]), "double-hat partners are neighbours in the bus: " + g[0] + "+" + g[1]);
                if (g.Length == 2 && n > 2) CollectionAssert.DoesNotContain(g, StationId.Driver, "the driver does not double-hat above two players");
            }
            Assert.AreEqual(Covered[n], StationMatrix.CoveredStations(n));
            if (n >= 5) Assert.AreEqual(0, StationMatrix.ClunkyAuto(n).Count, "from five players every station is staffed");
            if (n >= 2) Assert.AreEqual(n >= 5 ? 0 : 8 - Covered[n], StationMatrix.ClunkyAuto(n).Count);
        }

        [Test] public void Matrix_Coverage_NeverFallsWhenCrewGrows()
        {
            for (int n = 2; n <= 8; n++) Assert.GreaterOrEqual(StationMatrix.CoveredStations(n), StationMatrix.CoveredStations(n - 1));
            for (int n = 1; n <= 8; n++) CollectionAssert.Contains(StationMatrix.Groups(n).SelectMany(g => g).ToList(), StationId.Driver, "the driver is always staffed");
        }

        // C10: at every crew size somebody has the wheel as their main station, whatever station the others ask for
        [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)] [TestCase(5)] [TestCase(6)] [TestCase(7)] [TestCase(8)]
        public void Plan_SomebodyAlwaysDrivesAsTheirMainStation(int n)
        {
            foreach (var asked in StationMatrix.BusOrder)
            {
                var a = new AssignmentPlanner();
                Assert.IsTrue(a.SetCrew(Crew(n), new Dictionary<PlayerId, StationId> { { P(n), asked } }).IsOk);
                var driver = a.OperatorOf(StationId.Driver);
                Assert.IsFalse(driver.IsNone, n + " players, last one asks for " + asked);
                Assert.AreEqual(StationId.Driver, a.StationsOf(driver)[0], n + " players, last one asks for " + asked);
            }
        }

        [Test] public void Matrix_OutsideRange_Throws()
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(() => StationMatrix.Groups(0));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => StationMatrix.Groups(9));
            Assert.IsFalse(StationMatrix.IsLegalPair(StationId.Driver, StationId.Conductor));
            Assert.IsTrue(StationMatrix.IsLegalPair(StationId.Supervisor, StationId.Mechanic));
        }

        [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)] [TestCase(5)] [TestCase(6)] [TestCase(7)] [TestCase(8)]
        public void Plan_EveryPlayerSeated_EveryStationOwnedOnceOrClunky(int n)
        {
            var a = Planned(n);
            var held = new List<StationId>();
            foreach (var p in a.Crew)
            {
                Assert.GreaterOrEqual(a.StationsOf(p).Count, 1, "player " + p.Value + " has a station");
                Assert.LessOrEqual(a.StationsOf(p).Count, 2);
                held.AddRange(a.StationsOf(p));
                foreach (var s in a.StationsOf(p)) Assert.AreEqual(p, a.OperatorOf(s));
            }
            Assert.AreEqual(held.Count, held.Distinct().Count(), "no station held twice");
            foreach (var s in StationMatrix.BusOrder) Assert.AreEqual(held.Contains(s), !a.IsClunkyAuto(s));
            Assert.AreEqual(8 - held.Count, a.Operators().Count(kv => kv.Value.IsNone));
            Assert.AreEqual(a.Crew.Any(p => a.StationsOf(p).Count > 1), a.AnyDoubleHat);
        }

        [Test] public void Plan_IsDeterministic()
        {
            var a = Planned(6); var b = Planned(6);
            foreach (var s in StationMatrix.BusOrder) Assert.AreEqual(a.OperatorOf(s), b.OperatorOf(s));
        }

        [Test] public void Plan_Preferences_AreHonouredOnce_ThenFallBackToMostImportantFree()
        {
            var a = new AssignmentPlanner();
            var pref = new Dictionary<PlayerId, StationId> { { P(3), StationId.Driver }, { P(2), StationId.Driver }, { P(4), StationId.Mechanic } };
            Assert.IsTrue(a.SetCrew(Crew(4), pref).IsOk);
            Assert.AreEqual(P(2), a.OperatorOf(StationId.Driver), "first in join order wins a contested station");
            Assert.AreEqual(P(4), a.OperatorOf(StationId.Mechanic));
            Assert.AreEqual(P(4), a.OperatorOf(StationId.Supervisor), "supervisor and mechanic share a hat at four players");
            Assert.AreEqual(P(1), a.OperatorOf(StationId.Navigator), "unplaced players take free groups, most important first, in join order");
            Assert.AreEqual(P(3), a.OperatorOf(StationId.Entertainer), "the loser of the contested station comes after P1");
        }

        [Test] public void Plan_PreferenceForClunkyStation_FallsBack()
        {
            var a = new AssignmentPlanner();
            Assert.IsTrue(a.SetCrew(Crew(4), new Dictionary<PlayerId, StationId> { { P(1), StationId.RoofOperator } }).IsOk);   // roof is Clunky Auto at four
            Assert.IsTrue(a.IsClunkyAuto(StationId.RoofOperator));
            Assert.AreEqual(P(1), a.OperatorOf(StationId.Driver), "fallback is the most important group");
        }

        [Test] public void Plan_LateJoin_KeepsMainStations()
        {
            var a = Planned(4);
            var before = a.Crew.ToDictionary(p => p, p => a.StationsOf(p)[0]);
            var five = Crew(5);
            Assert.IsTrue(a.SetCrew(five).IsOk);
            foreach (var p in Crew(4)) CollectionAssert.Contains(a.StationsOf(p).ToList(), before[p], "player " + p.Value + " keeps their main station 4 -> 5");
            Assert.AreEqual(5, a.CrewSize);
        }

        [Test] public void Plan_Leave_RestaffsWithoutGaps()
        {
            var a = Planned(8);
            var seven = Crew(8).Where(p => p != P(3)).ToList();
            Assert.IsTrue(a.SetCrew(seven).IsOk);
            Assert.IsFalse(a.InCrew(P(3)));
            foreach (var s in StationMatrix.BusOrder) Assert.IsFalse(a.IsClunkyAuto(s), s + " staffed at seven");
            Assert.AreEqual(StationId.Driver, a.StationsOf(P(1))[0]);
        }

        [Test] public void Plan_RejectsBadCrews()
        {
            var a = new AssignmentPlanner();
            Assert.AreEqual(ErrorCode.InvalidArgument, a.SetCrew(null).Code);
            Assert.AreEqual(ErrorCode.InvalidArgument, a.SetCrew(new List<PlayerId>()).Code);
            Assert.AreEqual(ErrorCode.InvalidArgument, a.SetCrew(Crew(9)).Code);
            Assert.AreEqual(ErrorCode.InvalidArgument, a.SetCrew(new List<PlayerId> { P(1), PlayerId.None }).Code);
            Assert.AreEqual(ErrorCode.Duplicate, a.SetCrew(new List<PlayerId> { P(1), P(1) }).Code);
            Assert.AreEqual(0, a.CrewSize, "a rejected crew changes nothing");
        }

        [Test] public void Swap_TradesWholeGroups_AndCoolsDown()
        {
            var a = Planned(5);
            var g1 = a.StationsOf(P(1)).ToArray(); var g2 = a.StationsOf(P(2)).ToArray();
            Assert.IsTrue(a.Swap(P(1), P(2), 100.0).IsOk);
            CollectionAssert.AreEqual(g2, a.StationsOf(P(1)).ToArray()); CollectionAssert.AreEqual(g1, a.StationsOf(P(2)).ToArray());
            Assert.AreEqual(ErrorCode.RateLimited, a.Swap(P(1), P(3), 129.9).Code, "cooldown is 30 s");
            Assert.AreEqual(ErrorCode.RateLimited, a.Swap(P(3), P(2), 129.9).Code, "either side cooling blocks the swap");
            Assert.AreEqual(30.0 - 10.0, a.SwapCooldownLeft(P(1), 110.0), 1e-9);
            Assert.IsTrue(a.Swap(P(1), P(3), 130.0).IsOk);
        }

        [Test] public void Swap_RejectsSelfAndOutsiders()
        {
            var a = Planned(3);
            Assert.AreEqual(ErrorCode.InvalidArgument, a.Swap(P(1), P(1), 0).Code);
            Assert.AreEqual(ErrorCode.NotFound, a.Swap(P(1), P(9), 0).Code);
            Assert.AreEqual(ErrorCode.NotFound, a.Swap(PlayerId.None, P(1), 0).Code);
        }

        [TestCase(2)] [TestCase(3)] [TestCase(4)] [TestCase(5)] [TestCase(6)] [TestCase(7)] [TestCase(8)]
        public void Swap_KeepsTheMatrix_ForEveryCrewSize(int n)
        {
            var a = Planned(n); string before = Describe(n);
            Assert.IsTrue(a.Swap(P(1), P(n), 0).IsOk);
            Assert.AreEqual(before, Describe(n));
            var held = a.Crew.SelectMany(p => a.StationsOf(p)).ToList();
            Assert.AreEqual(held.Count, held.Distinct().Count());
            Assert.AreEqual(StationMatrix.CoveredStations(n), held.Count);
        }

        [Test] public void HotSeat_NeedsTwo_AndPaysPerSeatChange_ThenCompletionBonus()
        {
            var solo = Planned(1);
            Assert.AreEqual(ErrorCode.InvalidState, solo.StartHotSeat(0).Code);

            var a = Planned(3);
            Assert.IsTrue(a.StartHotSeat(10.0).IsOk);
            Assert.AreEqual(ErrorCode.InvalidState, a.StartHotSeat(11.0).Code);
            Assert.IsTrue(a.Swap(P(1), P(2), 12.0).IsOk);
            Assert.IsTrue(a.Swap(P(1), P(2), 13.0).IsOk, "no cooldown during Hot-Seat");
            var first = a.TakeAwards();
            Assert.AreEqual(2, first.Count);
            Assert.IsTrue(first.All(x => x.Stamps == AssignmentPlanner.StampsPerSeatChange), "a player is paid once per challenge");
            Assert.AreEqual(0, a.TakeAwards().Count, "awards are drained");
            Assert.IsTrue(a.IsHotSeatActive);
            Assert.IsTrue(a.Swap(P(2), P(3), 14.0).IsOk);        // the third player changes seat: everyone has moved
            var rest = a.TakeAwards();
            Assert.AreEqual(HotSeatState.Completed, a.HotSeat);
            Assert.AreEqual(1 + 3, rest.Count, "one change payment (player 3) and three completion bonuses");
            Assert.AreEqual(3 * AssignmentPlanner.StampsCompletionBonus + AssignmentPlanner.StampsPerSeatChange, rest.Sum(x => x.Stamps));
            Assert.AreEqual(rest.Count, rest.Select(x => x.RewardId).Distinct().Count(), "reward ids are unique (the economy dedupes by id)");
            Assert.AreEqual(ErrorCode.RateLimited, a.Swap(P(1), P(2), 15.0).Code, "cooldown is back after the challenge");
        }

        [Test] public void HotSeat_Expires_AndPaysOnlyWhatWasEarned()
        {
            var a = Planned(4);
            a.StartHotSeat(0.0);
            Assert.AreEqual(AssignmentPlanner.HotSeatWindowSeconds, a.HotSeatTimeLeft(0.0), 1e-9);
            Assert.IsTrue(a.Swap(P(1), P(2), 5.0).IsOk);
            a.Tick(AssignmentPlanner.HotSeatWindowSeconds - 0.01); Assert.IsTrue(a.IsHotSeatActive);
            a.Tick(AssignmentPlanner.HotSeatWindowSeconds);
            Assert.AreEqual(HotSeatState.Expired, a.HotSeat);
            var awards = a.TakeAwards();
            Assert.AreEqual(2, awards.Count); Assert.AreEqual(2 * AssignmentPlanner.StampsPerSeatChange, awards.Sum(x => x.Stamps));
            Assert.AreEqual(0.0, a.HotSeatTimeLeft(70.0));
            Assert.IsTrue(a.StartHotSeat(100.0).IsOk, "a new challenge may follow");
        }

        [Test] public void HotSeat_CrewChange_CancelsTheChallenge()
        {
            var a = Planned(3); a.StartHotSeat(0);
            Assert.IsTrue(a.SetCrew(Crew(4)).IsOk);
            Assert.AreEqual(HotSeatState.Cancelled, a.HotSeat);
            Assert.IsFalse(a.IsHotSeatActive);
        }

        [Test] public void HotSeat_RewardIds_DifferBetweenChallenges()
        {
            var a = Planned(2); var ids = new HashSet<string>();
            for (int round = 0; round < 2; round++)
            {
                Assert.IsTrue(a.StartHotSeat(round * 1000.0).IsOk);
                Assert.IsTrue(a.Swap(P(1), P(2), round * 1000.0 + 1).IsOk);
                foreach (var x in a.TakeAwards()) Assert.IsTrue(ids.Add(x.RewardId), "duplicate reward id " + x.RewardId);
            }
            Assert.AreEqual(8, ids.Count);   // 2 players x (change + completion) x 2 rounds
        }

        [TestCase(2)] [TestCase(3)] [TestCase(4)] [TestCase(5)] [TestCase(6)] [TestCase(7)] [TestCase(8)]
        public void ApplyTo_DrivesTheRealStationCores(int n)
        {
            var reg = new StationRegistry(); var cores = new Dictionary<StationId, StationCore>();
            foreach (var s in StationMatrix.BusOrder) cores[s] = new StationCore(s, reg);
            var a = Planned(n);
            Assert.IsTrue(a.ApplyTo(reg, cores).IsOk);
            Assert.AreEqual(a.AnyDoubleHat, reg.AllowDoubleHat);
            foreach (var s in StationMatrix.BusOrder)
            {
                Assert.AreEqual(a.OperatorOf(s), cores[s].Operator, s.ToString());
                Assert.AreEqual(a.IsClunkyAuto(s) ? StationRules.ClunkyAutoEfficiency : StationRules.ManualEfficiency, cores[s].Efficiency, 1e-6f);
            }
            Assert.IsTrue(a.Swap(P(1), P(2), 0).IsOk);                    // swap, apply again: still consistent, no Conflict
            Assert.IsTrue(a.ApplyTo(reg, cores).IsOk);
            foreach (var s in StationMatrix.BusOrder) Assert.AreEqual(a.OperatorOf(s), cores[s].Operator, "after swap " + s);
        }

        [Test] public void ApplyTo_RejectsNulls() => Assert.AreEqual(ErrorCode.InvalidArgument, new AssignmentPlanner().ApplyTo(null, null).Code);
    }
}
