using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Economy;
using TerribleTransit.Game;
using TerribleTransit.Net;
using TerribleTransit.Passengers;
using TerribleTransit.Recovery;
using TerribleTransit.Save;
using TerribleTransit.Stations;

namespace TerribleTransit.Multiplayer.Tests
{
    /// <summary>
    /// J14: runs Tests/Multiplayer/scenarios.json at 2, 4 and 8 players on <see cref="ShiftRig"/>. Each scenario's "coverage"
    /// there says how much of its invariant this proves; "needs-unity" ones are reported as ignored, never as passed.
    /// Set TT_MP_REPORT to a file path for a plain text report, TT_SOAK_MINUTES for a longer MP-20.
    /// </summary>
    public class ScenarioSuite
    {
        sealed class Scenario { public string Id, Coverage; public int[] Players; }

        static List<Scenario> Listed()
        {
            var text = File.ReadAllText(Repo.File("Tests/Multiplayer/scenarios.json"));
            var list = new List<Scenario>();
            foreach (Match o in Regex.Matches(text, "\\{[^{}]*\\}"))
            {
                string Field(string name) => Regex.Match(o.Value, "\"" + name + "\"\\s*:\\s*\"([^\"]*)\"").Groups[1].Value;
                var players = Regex.Match(o.Value, "\"players\"\\s*:\\s*\\[([^\\]]*)\\]").Groups[1].Value;
                list.Add(new Scenario { Id = Field("id"), Coverage = Field("coverage"), Players = players.Split(',').Select(p => int.Parse(p.Trim())).ToArray() });
            }
            return list;
        }

        static IEnumerable<TestCaseData> Cases()
        {
            foreach (var s in Listed())
                foreach (var players in s.Players)
                    yield return new TestCaseData(s.Id, players, s.Coverage).SetName(s.Id.Replace("-", "") + "_" + players + "p");
        }

        static readonly Dictionary<string, Action<int>> Runs = new Dictionary<string, Action<int>>
        {
            { "MP-01", n => OneStationManyAskers(n, StationId.Mechanic) }, { "MP-02", OneSuitcaseManyHands }, { "MP-03", n => OneStationManyAskers(n, StationId.DoorOperator) },
            { "MP-04", DropAtAStation }, { "MP-05", DropWhileCarrying }, { "MP-06", HostLost }, { "MP-07", KilledWhileSaving }, { "MP-08", DropWhileBoarding },
            { "MP-09", JoinWhileBoarding }, { "MP-10", JoinDuringAnEvent }, { "MP-11", RejoinInTime }, { "MP-12", RejoinTooLate }, { "MP-13", StaleEpoch },
            { "MP-15", ThousandRewards }, { "MP-16", Garbage }, { "MP-17", WrongPackets }, { "MP-18", Flood }, { "MP-19", ProcessKilled }, { "MP-20", Soak }
        };

        static readonly List<string> Report = new List<string>();

        [TestCaseSource(nameof(Cases))]
        public void Scenario_Keeps_Its_Invariant(string id, int players, string coverage)
        {
            if (coverage == "needs-unity")
            {
                Assert.IsFalse(Runs.ContainsKey(id), id + " is run here: say how well in scenarios.json");
                Report.Add(id + " " + players + "p NOT RUN (needs Unity)");
                Assert.Ignore("needs Unity");
            }
            Assert.IsTrue(coverage == "headless" || coverage == "partial", id + ": coverage '" + coverage + "'");
            Assert.IsTrue(Runs.TryGetValue(id, out var run), id + " has no scenario code");
            Report.Add(id + " " + players + "p FAILED");
            run(players);
            Report[Report.Count - 1] = id + " " + players + "p passed (" + coverage + ")";
        }

        [Test] public void All_Twenty_Scenarios_Are_Listed() => CollectionAssert.AreEqual(Enumerable.Range(1, 20).Select(i => "MP-" + i.ToString("00")), Listed().Select(s => s.Id));

        [OneTimeTearDown] public void Write()
        {
            var path = Environment.GetEnvironmentVariable("TT_MP_REPORT");
            if (!string.IsNullOrEmpty(path)) File.WriteAllLines(path, Report);
        }

        // ------------------------------------------------------------ helpers
        static PlayerId Id(ShiftRig.Node n) => n.Session.LocalPlayer;
        static void Take(ShiftRig.Node c, StationId station) => c.Wire.Send(PlayerId.None, NetMessageKind.StationOperate, NetChannel.ReliableOrdered, new[] { (byte)CrewCommand.Take, (byte)station });
        static void Grab(ShiftRig.Node c) => c.Wire.Send(PlayerId.None, NetMessageKind.GrabIntent, NetChannel.ReliableOrdered, new byte[] { 1 });
        static void Healthy(ShiftRig rig, int passengers)
        {
            Assert.IsNull(rig.Conservation(passengers));
            rig.Flush();
            foreach (var c in rig.Live) Assert.IsNull(rig.Mismatch(c));
        }
        static int People(ShiftRig rig) => rig.Shift.Boardings.Count;

        // ------------------------------------------------------------ claims and objects
        static void OneStationManyAskers(int players, StationId station)
        {
            var rig = new ShiftRig(players);
            rig.Net.LatencyPolls = 1;
            foreach (var c in rig.Live) Take(c, station);
            if (players == 2) { rig.Roster.WalkTo(rig.Host.Session.LocalPlayer, station, TerribleTransit.Crew.CrewDoors.Moving); rig.Claim(rig.Host.Session.LocalPlayer, null); }
            rig.Run(300, () => !rig.Stations[(int)station].Operator.IsNone);
            var owner = rig.Stations[(int)station].Operator;
            Assert.IsFalse(owner.IsNone, "somebody got it");
            rig.Run(2);           // one round trip
            foreach (var c in rig.Live) Assert.AreEqual(owner.Value, c.View.Operators[(int)station], "everyone, the losers too, sees who has it");
            rig.Run(100);
            Assert.AreEqual(owner, rig.Stations[(int)station].Operator, "and it stays theirs");
            Assert.AreEqual(1, rig.All.Count(x => rig.StationOf(Id(x)) == station));
        }

        static void OneSuitcaseManyHands(int players)
        {
            var rig = new ShiftRig(players);
            Assert.IsTrue(rig.Roster.TryGet(Id(rig.Live.First()), out var body));
            var bag = rig.Bags.Spawn(body.X, body.Z);
            foreach (var c in rig.Live) Grab(c);
            rig.Run(3);
            Assert.AreNotEqual(0UL, bag.Carrier, "picked up");
            Assert.AreEqual(1, rig.All.Count(x => rig.Bags.Carrying(Id(x).Value) != null), "by exactly one");
            foreach (var c in rig.Live) Assert.AreEqual(bag.Carrier, c.Bags.All.Single().Carrier);
            var carrier = new PlayerId(bag.Carrier);
            Assert.IsTrue(rig.Roster.TryGet(carrier, out var at));
            Assert.IsTrue(rig.Bags.Throw(carrier.Value, at, 0f));
            float speed = bag.VZ;
            Assert.IsFalse(rig.Bags.Throw(carrier.Value, at, 0f), "no second impulse");
            Assert.AreEqual(speed, bag.VZ);
        }

        // ------------------------------------------------------------ losing people
        static void DropAtAStation(int players)
        {
            var rig = new ShiftRig(players);
            var c = rig.Live.First(); var who = Id(c);
            Assert.IsTrue(rig.Claim(who, StationId.Conductor)); rig.Run(5);
            rig.Crash(c);
            float waited = 0f;
            while (rig.StationOf(who) != null && waited < 15f) { rig.Step(); waited += ShiftRig.Dt; }
            Assert.LessOrEqual(waited, 2f, "released");
            Assert.IsTrue(rig.Stations[(int)StationId.Conductor].Operator.IsNone);
            rig.Run(150, () => !rig.InRoster(who));
            Assert.IsFalse(rig.InRoster(who), "and the transport gave the link up");
            Healthy(rig, People(rig));
        }

        static void DropWhileCarrying(int players)
        {
            var rig = new ShiftRig(players);
            var c = rig.Live.First(); var who = Id(c);
            Assert.IsTrue(rig.Roster.TryGet(who, out var body));
            var bag = rig.Bags.Spawn(body.X, body.Z);
            Grab(c); rig.Run(5);
            Assert.AreEqual(who.Value, bag.Carrier);
            float x = bag.X, z = bag.Z;
            rig.Crash(c);
            rig.Run(150, () => bag.Carrier == 0);
            Assert.AreEqual(0UL, bag.Carrier, "back with the host");
            Assert.AreEqual(x, bag.X, 0.01f); Assert.AreEqual(z, bag.Z, 0.01f);
        }

        static string SaveFolder() => Path.Combine(Path.GetTempPath(), "tt-mp-" + Guid.NewGuid().ToString("N"));

        static void HostLost(int players)
        {
            var dir = SaveFolder();
            try
            {
                var rig = new ShiftRig(players);
                var store = new CompanySaveStore(dir); var doc = new SaveDocument(SaveFormat.CurrentVersion); doc.Set("company", "before");
                Assert.AreEqual(CompanySaveStore.SaveStatus.Saved, store.Save(doc));
                rig.Host.Transport.SimulateCrash();
                for (int i = 0; i < 150; i++) foreach (var c in rig.Live) c.Transport.Poll();
                foreach (var c in rig.Live) Assert.AreEqual(SessionState.HostLost, c.Session.State);
                Assert.AreEqual(CompanySaveStore.LoadStatus.Loaded, new CompanySaveStore(dir).Load(out var read));
                Assert.AreEqual("before", read.Get("company"));
            }
            finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
        }

        static void KilledWhileSaving(int players)
        {
            foreach (SaveStep step in Enum.GetValues(typeof(SaveStep)))
            {
                var dir = SaveFolder();
                try
                {
                    var store = new CompanySaveStore(dir); var doc = new SaveDocument(SaveFormat.CurrentVersion);
                    doc.Set("company", "old"); store.Save(doc);
                    doc.Set("company", "new");
                    store.FaultInjector = s => { if (s == step) throw new IOException("killed"); };
                    Assert.Throws<IOException>(() => store.Save(doc));
                    var status = new CompanySaveStore(dir).Load(out var read);
                    Assert.IsTrue(status == CompanySaveStore.LoadStatus.Loaded || status == CompanySaveStore.LoadStatus.LoadedFromBackup, step + ": " + status);
                    CollectionAssert.Contains(new[] { "old", "new" }, read.Get("company"), step.ToString());
                }
                finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
            }
        }

        // ------------------------------------------------------------ boarding and events
        static ShiftRig Boarding(int players)
        {
            var rig = new ShiftRig(players, 5, 40, new[] { 100f, 400f });
            rig.Run(60, () => rig.Shift.Boarding); rig.Run(50);
            Assert.IsTrue(rig.Shift.Boarding && rig.Shift.Aboard > 0, "in the middle of boarding");
            return rig;
        }

        static void DropWhileBoarding(int players)
        {
            var rig = Boarding(players);
            rig.Claim(Id(rig.Live.First()), StationId.DoorOperator);
            rig.Crash(rig.Live.First());
            for (int i = 0; i < 600 && rig.Shift.Boarding; i++) { rig.Step(); Assert.IsNull(rig.Conservation(40)); }
            rig.Run(100);
            Assert.IsFalse(rig.Shift.Boarding);
            Healthy(rig, 40);
        }

        static void JoinWhileBoarding(int players)
        {
            var rig = Boarding(players - 1);
            var late = rig.Join();
            rig.Run(5);
            Assert.IsTrue(rig.Shift.Boarding, "still boarding");
            Assert.Greater(late.PassengerStates, 0);
            Assert.AreEqual(40 - rig.Shift.Boardings.CountIn(Berth.Alighted), late.View.Passengers.Count, "nobody in the door is missing");
            rig.Run(600, () => !rig.Shift.Boarding); rig.Run(5);
            Healthy(rig, 40);
        }

        static void JoinDuringAnEvent(int players)
        {
            var rig = new ShiftRig(players - 1);
            rig.Shift.Mechanic.Fault(MechanicFault.Fuse);
            Assert.Greater(rig.Shift.AddCrowdAt(1, 8, new DeterministicRng(4)), 0);
            rig.Run(5);
            var late = rig.Join();
            rig.Run(10);      // one second
            Assert.AreEqual(rig.Shift.Mechanic.FuseBlown, late.View.FuseBlown);
            Healthy(rig, People(rig));
        }

        // ------------------------------------------------------------ coming back
        static ShiftRig.Node DropAndForget(ShiftRig rig)
        {
            var c = rig.Live.First(); var who = Id(c);
            Assert.IsTrue(rig.Claim(who, StationId.Conductor)); rig.Run(5);
            rig.Crash(c);
            rig.Run(150, () => !rig.InRoster(who));
            Assert.IsTrue(c.Token.HasValue);
            return c;
        }

        static void RejoinInTime(int players)
        {
            var rig = new ShiftRig(players);
            var wallet = new CompanyEconomy(); Assert.IsFalse(wallet.AwardFare("shift:1", 50, 0).Value.WasDuplicate);
            var lost = DropAndForget(rig); var who = Id(lost);
            rig.NowMs += 30_000;
            var back = rig.Rejoin(lost.Token.Value);
            rig.Run(10);
            Assert.AreEqual(who, Id(back), "the same player");
            Assert.AreEqual(StationId.Conductor, rig.StationOf(who), "the same seat");
            Assert.IsTrue(wallet.AwardFare("shift:1", 50, 0).Value.WasDuplicate);
            Assert.AreEqual(50, wallet.Get(Currency.Cash));
            Healthy(rig, People(rig));
        }

        static void RejoinTooLate(int players)
        {
            var rig = new ShiftRig(players);
            var lost = DropAndForget(rig); var who = Id(lost);
            rig.NowMs += 6 * 60_000;
            var back = rig.Rejoin(lost.Token.Value);
            Assert.AreNotEqual(SessionState.InShift, back.Session.State, "the token is refused");
            back.Alive = false;
            var again = rig.Join();
            rig.Run(10);
            Assert.AreNotEqual(who, Id(again), "a new player");
            Assert.IsNull(rig.StationOf(Id(again)));
            Assert.IsNull(rig.StationOf(who));
        }

        static void StaleEpoch(int players)
        {
            var rig = new ShiftRig(players);
            var old = rig.Host.Wire.Epoch.Current;
            rig.Host.Wire.Epoch.Advance(); rig.Run(3);
            foreach (var c in rig.Live)
            {
                int refused = rig.Host.Wire.Epoch.Rejected;
                c.Session.Send(PlayerId.None, NetMessageKind.StationOperate, NetChannel.ReliableOrdered, EpochSession.Stamp(old, new[] { (byte)CrewCommand.Take, (byte)StationId.Mechanic }));
                rig.Pump(2);
                Assert.AreEqual(refused + 1, rig.Host.Wire.Epoch.Rejected);
                Assert.IsNull(rig.Roster.GoalOf(Id(c)));
                Assert.IsFalse(c.Wire.Epoch.Accept(old, true), "nor does a client take old state");
            }
        }

        static void ThousandRewards(int players)
        {
            var wallet = new CompanyEconomy();
            for (int i = 0; i < 1000; i++) wallet.AwardFare("shift:x", 100, 0);
            Assert.AreEqual(100, wallet.Get(Currency.Cash));
        }

        static void ProcessKilled(int players)
        {
            var rig = new ShiftRig(players, 9, 20);
            var lost = DropAndForget(rig); var who = Id(lost);
            int before = rig.Shift.Aboard;
            rig.Run(100);
            Assert.GreaterOrEqual(rig.Shift.Aboard, before, "the shift goes on");
            var back = rig.Rejoin(lost.Token.Value);
            rig.Run(10);
            Assert.AreEqual(who, Id(back));
            Assert.Greater(back.States, 0);
            Healthy(rig, People(rig));
        }

        // ------------------------------------------------------------ hostile input
        static LoopbackSender Stranger(ShiftRig rig)
        {
            var t = rig.Net.CreateEndpoint();
            Assert.IsTrue(t.Connect(rig.Host.Session.HostAddress, TransportConfig.Default).IsOk);
            for (int i = 0; i < 3; i++) { rig.Pump(1); t.Poll(); }
            var lost = new bool[1]; t.PeerDisconnected += (p, why) => lost[0] = true;
            return new LoopbackSender
            {
                Send = data => { t.Send(rig.Host.Session.HostAddress, NetChannel.ReliableOrdered, new ArraySegment<byte>(data)); rig.Pump(2); t.Poll(); t.Poll(); },
                Dropped = () => lost[0]
            };
        }

        sealed class LoopbackSender { public Action<byte[]> Send; public Func<bool> Dropped; }

        static void Garbage(int players)
        {
            var rng = new Random(players);
            var data = new byte[1200];
            for (int i = 0; i < 200_000; i++)
            {
                rng.NextBytes(data);
                if (i % 2 == 0) { data[0] = NetEnvelope.Magic; data[1] = ContractVersion.WireProtocol; }       // past the first gate half the time
                Assert.DoesNotThrow(() => EnvelopeValidator.Parse(data, 0, rng.Next(data.Length)));
            }
            var rig = new ShiftRig(players - 1);
            // random bytes in every shape a client may send reach the handlers. Anything else (a host-only kind, a wrong size)
            // gets its sender struck out since A18, which the ClientCommandRules tests cover
            var kinds = Enum.GetValues(typeof(NetMessageKind)).Cast<NetMessageKind>().Where(TerribleTransit.Net.ClientCommandRules.IsClientKind).Where(k => k != NetMessageKind.VoteKick).ToArray();
            foreach (var c in rig.Live)
                for (int i = 0; i < 40; i++)
                {
                    var kind = kinds[rng.Next(kinds.Length)];
                    int length = rng.Next(1, 30);
                    while (!TerribleTransit.Net.ClientCommandRules.HasValidShape(kind, length)) length = rng.Next(1, 30);
                    var junk = new byte[length]; rng.NextBytes(junk);
                    c.Wire.Send(PlayerId.None, kind, NetChannel.ReliableOrdered, junk);
                    rig.Step();
                }
            var stranger = Stranger(rig);
            for (int i = 0; i < 3; i++) stranger.Send(new byte[] { 1, 2, 3 });
            Assert.IsTrue(stranger.Dropped(), "three strikes");
            Assert.AreEqual(1 + rig.Live.Count(), rig.Host.Session.PlayerCount, "nobody else was thrown out");
            Healthy(rig, People(rig));
        }

        static void WrongPackets(int players)
        {
            var rig = new ShiftRig(players - 1);
            var codes = new List<ErrorCode>(); rig.Host.Session.ProtocolViolation += (code, why) => codes.Add(code);
            var good = NetEnvelope.Encode(NetMessageKind.StationOperate, 1, 1, new byte[2]);
            var wrongVersion = (byte[])good.Clone(); wrongVersion[1]++;
            var wrongKind = (byte[])good.Clone(); wrongKind[2] = 0xFF; wrongKind[3] = 0xFF;
            var oversized = NetEnvelope.Encode(NetMessageKind.StationOperate, 1, 1, new byte[EnvelopeValidator.MaxPayloadFor(NetMessageKind.StationOperate) + 1]);
            var stranger = Stranger(rig);
            foreach (var packet in new[] { wrongVersion, wrongKind, oversized })
            {
                int before = codes.Count;
                Assert.DoesNotThrow(() => stranger.Send(packet));
                Assert.Greater(codes.Count, before, "reported");
                Assert.AreNotEqual(ErrorCode.Ok, codes[codes.Count - 1]);
            }
            var oldBuild = new SessionService(rig.Net.CreateEndpoint(), "old", () => rig.NowMs);
            oldBuild.SetBuildId("older");
            Assert.IsTrue(oldBuild.Join(rig.Host.Session.HostAddress.ToString()).IsOk);
            Assert.AreNotEqual(SessionState.InShift, oldBuild.State);
            Healthy(rig, People(rig));
        }

        static void Flood(int players)
        {
            var rig = new ShiftRig(players);
            var bad = rig.Live.First(); var who = Id(bad);
            var codes = new List<ErrorCode>(); rig.Host.Session.ProtocolViolation += (code, why) => codes.Add(code);
            for (int i = 0; i < 1000; i++) bad.Wire.Send(PlayerId.None, NetMessageKind.PlayerInput, NetChannel.ReliableOrdered, new byte[21]);
            bad.Alive = false;
            rig.Run(10);
            CollectionAssert.Contains(codes, ErrorCode.RateLimited);
            Assert.IsFalse(rig.InRoster(who), "disconnected");
            Assert.AreEqual(players - 1, rig.Host.Session.PlayerCount, "the others stay");
            foreach (var c in rig.Live) { int had = c.States; rig.Run(5); Assert.Greater(c.States, had); }
        }

        // ------------------------------------------------------------ soak
        static void Soak(int players)
        {
            if (!float.TryParse(Environment.GetEnvironmentVariable("TT_SOAK_MINUTES"), out float minutes)) minutes = 3f;
            var rig = new ShiftRig(players, 11, 6, new[] { 100f, 400f, 700f, 1000f, 1300f });
            rig.Net.LossPercent = 2; rig.Net.LatencyPolls = 1;      // one poll = 100 ms each way
            int steps = (int)(minutes * 60f / ShiftRig.Dt);
            var road = new List<float>(steps); var rates = new List<int>(); int second = 0;
            var heard = rig.Live.ToDictionary(c => c, c => (states: 0, at: 0));
            for (int i = 0; i < steps; i++)
            {
                // drive from stop to stop, standing ten seconds at each
                float cycle = i * ShiftRig.Dt % 40f;
                rig.Speed = cycle < 10f ? 0f : 10f;
                rig.BusDistance = 100f + 300f * ((int)(i * ShiftRig.Dt / 40f)) + (cycle < 10f ? 0f : 10f * (cycle - 10f));
                road.Add(rig.BusDistance);
                rig.Step();
                foreach (var c in rig.Live)
                {
                    if (c.PassengerStates != heard[c].states) heard[c] = (c.PassengerStates, i);
                    Assert.LessOrEqual(i - heard[c].at, 20, "no passenger state for 2 s");
                    if (i >= 20) Assert.GreaterOrEqual(c.View.BusDistance, road[i - 20], "bus more than 2 s behind");
                }
                if (i % 10 == 9)
                {
                    // bytes per client and second at CrewLink's real rates, from the real message sizes (modelled, not measured on a link)
                    var v = rig.Host.View; const int frame = NetEnvelope.HeaderSize + EpochSession.StampBytes + 28;     // 28 = IP and UDP
                    second = 20 * (v.EncodeScalars().Length + v.EncodeCrew().Length + 2 + rig.Bags.Encode().Length + 3 * frame) + 10 * (v.EncodePassengers().Length + frame);
                    rates.Add(second);
                }
            }
            rates.Sort();
            int p95 = rates[(int)(rates.Count * 0.95f)];
            TestContext.WriteLine($"{players}p, {minutes} min: p95 {p95 / 1000f:0.0} KB/s per client (modelled)");
            Assert.LessOrEqual(p95, 40 * 1024);
            rig.Net.LossPercent = 0; rig.Speed = 0f; rig.Run(20);
            Healthy(rig, People(rig));
        }
    }
}
