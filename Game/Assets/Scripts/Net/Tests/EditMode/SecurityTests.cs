using System;
using System.Collections.Generic;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Contracts.Reference;

namespace TerribleTransit.Net.Tests
{
    /// <summary>A12: what a modified client can try, and vote-kick.</summary>
    public class SecurityTests
    {
        const string Build = "tt-0.1.0-test";

        /// <summary>The loopback transport, plus an identity per connection as a network address would give one.</summary>
        sealed class Addressed : ITransportAdapter, IPeerIdentity
        {
            readonly ITransportAdapter _t; readonly Dictionary<ulong, string> _who = new Dictionary<ulong, string>();
            public string NextCaller;
            public Addressed(ITransportAdapter t) { _t = t; _t.PeerConnected += p => { _who[p] = NextCaller; PeerConnected?.Invoke(p); }; _t.PeerDisconnected += (p, r) => PeerDisconnected?.Invoke(p, r); _t.DataReceived += (p, c, s) => DataReceived?.Invoke(p, c, s); }
            public string IdentityOf(ulong peer) => _who.TryGetValue(peer, out var w) ? w : null;
            public TransportState State => _t.State; public ulong LocalPeerId => _t.LocalPeerId; public bool IsHost => _t.IsHost; public int ConnectedPeerCount => _t.ConnectedPeerCount;
            public Result StartHost(TransportConfig c) => _t.StartHost(c); public Result Connect(ulong a, TransportConfig c) => _t.Connect(a, c); public void Shutdown() => _t.Shutdown();
            public Result Send(ulong p, NetChannel c, ArraySegment<byte> d) => _t.Send(p, c, d); public void Disconnect(ulong p, DisconnectReason r) => _t.Disconnect(p, r);
            public void Poll() => _t.Poll(); public bool TryGetStats(ulong p, out TransportStats s) => _t.TryGetStats(p, out s);
            public event Action<ulong> PeerConnected; public event Action<ulong, DisconnectReason> PeerDisconnected; public event Action<ulong, NetChannel, ArraySegment<byte>> DataReceived;
        }

        sealed class Rig
        {
            public LoopbackNetwork Net = new LoopbackNetwork(); public long NowMs = 1_000_000; public SessionService Host; public Addressed Front; public List<SessionService> C = new List<SessionService>(); readonly List<ITransportAdapter> _ts = new List<ITransportAdapter>();
            SessionService New(string name, ITransportAdapter t) { _ts.Add(t); var s = new SessionService(t, name, () => NowMs, (ulong)(_ts.Count * 13)); s.SetBuildId(Build); return s; }
            public Rig(int clients)
            {
                Front = new Addressed(Net.CreateEndpoint()); Host = New("Host", Front); Assert.IsTrue(Host.CreateSession(SessionOptions.Default("co", Build)).IsOk);
                for (int i = 0; i < clients; i++) Add("machine" + i);
            }
            public SessionService Add(string machine) { Front.NextCaller = machine; var c = New("P" + C.Count, Net.CreateEndpoint()); Assert.IsTrue(c.Join(Host.HostAddress.ToString()).IsOk); C.Add(c); Pump(); return c; }
            public void Pump(int n = 12) { for (int i = 0; i < n; i++) foreach (var t in _ts) t.Poll(); }
        }

        /// <summary>DR-0015: EventEnded carries the client's look and resync request, so it is bounded instead of refused.</summary>
        [Test] public void The_Client_Extra_Kind_Is_Bounded()
        {
            Assert.IsTrue(ClientCommandRules.IsClientKind(NetMessageKind.EventEnded));
            Assert.IsFalse(ClientCommandRules.HasValidShape(NetMessageKind.EventEnded, 2));
            Assert.IsTrue(ClientCommandRules.HasValidShape(NetMessageKind.EventEnded, 3));
            Assert.IsFalse(ClientCommandRules.HasValidShape(NetMessageKind.EventEnded, 65));
        }

        /// <summary>Money, rank, results and every piece of world state flow from the host only.</summary>
        [TestCase(NetMessageKind.Reward)] [TestCase(NetMessageKind.PlayerState)] [TestCase(NetMessageKind.BusState)] [TestCase(NetMessageKind.ObjectState)]
        [TestCase(NetMessageKind.PassengerState)] [TestCase(NetMessageKind.BagState)] [TestCase(NetMessageKind.EventStarted)]
        public void State_From_A_Client_Never_Reaches_The_Game_And_Costs_The_Seat(NetMessageKind kind)
        {
            var r = new Rig(2); int reached = 0; r.Host.Subscribe(kind, (PlayerId f, in NetEnvelope h, ArraySegment<byte> p) => reached++);
            for (int i = 0; i < 3; i++) r.C[0].Send(PlayerId.None, kind, NetChannel.ReliableOrdered, new byte[64]);
            r.Pump();
            Assert.AreEqual(0, reached); Assert.AreEqual(2, r.Host.PlayerCount); Assert.AreEqual(LeaveReason.Malformed, r.C[0].LastLeaveReason);
        }

        [Test] public void Command_Spam_Is_Dropped_Without_Throwing_The_Player_Out()
        {
            var r = new Rig(1); int reached = 0; r.Host.Subscribe(NetMessageKind.StationOperate, (PlayerId f, in NetEnvelope h, ArraySegment<byte> p) => reached++);
            for (int i = 0; i < 60; i++) r.C[0].Send(PlayerId.None, NetMessageKind.StationOperate, NetChannel.ReliableOrdered, new byte[2]);
            r.Pump(20);
            Assert.AreEqual(20, reached, "a burst of 20, then 10 a second"); Assert.AreEqual(2, r.Host.PlayerCount);
            r.NowMs += 1000; for (int i = 0; i < 30; i++) r.C[0].Send(PlayerId.None, NetMessageKind.StationOperate, NetChannel.ReliableOrdered, new byte[2]);
            r.Pump(20); Assert.AreEqual(30, reached);
        }

        [Test] public void Vote_Kick_Needs_A_Majority_Of_The_Others_And_Tells_Them_The_Count()
        {
            var r = new Rig(3); var target = r.C[2].LocalPlayer; var seen = new List<(PlayerId, int, int)>(); r.C[1].VoteKickProgress += (p, v, n) => seen.Add((p, v, n));
            int targetHeard = 0; r.C[2].VoteKickProgress += (p, v, n) => targetHeard++;
            Assert.IsTrue(r.C[0].VoteKick(target).IsOk); r.Pump(); r.C[0].VoteKick(target); r.Pump();
            Assert.AreEqual(4, r.Host.PlayerCount, "asking twice is one vote"); Assert.AreEqual((target, 1, 2), seen[0]);
            Assert.IsTrue(r.C[1].VoteKick(target).IsOk); r.Pump();
            Assert.AreEqual(3, r.Host.PlayerCount); Assert.AreEqual(LeaveReason.Kicked, r.C[2].LastLeaveReason); Assert.AreEqual(0, targetHeard);
        }

        [Test] public void Votes_Run_Out_And_The_Host_Or_Oneself_Cannot_Be_Voted_Out()
        {
            var r = new Rig(3); var target = r.C[2].LocalPlayer;
            Assert.AreEqual(ErrorCode.Denied, r.C[0].VoteKick(r.Host.LocalPlayer).Code); Assert.AreEqual(ErrorCode.InvalidArgument, r.C[0].VoteKick(r.C[0].LocalPlayer).Code); Assert.AreEqual(ErrorCode.NotFound, r.C[0].VoteKick(new PlayerId(999)).Code);
            r.C[0].VoteKick(target); r.Pump(); r.NowMs += 31_000; r.C[1].VoteKick(target); r.Pump(); Assert.AreEqual(4, r.Host.PlayerCount);
            Assert.IsTrue(r.Host.VoteKick(target).IsOk); r.Pump(); Assert.AreEqual(3, r.Host.PlayerCount, "the host's own vote counts too");
        }

        [Test] public void Two_Players_Cannot_Vote_Anybody_Out()
        {
            var r = new Rig(2); r.C[0].VoteKick(r.C[1].LocalPlayer); r.Pump(); Assert.AreEqual(3, r.Host.PlayerCount, "one vote is never enough");
            Assert.AreEqual(2, VoteKickTracker.Needed(1)); Assert.AreEqual(2, VoteKickTracker.Needed(3)); Assert.AreEqual(4, VoteKickTracker.Needed(7));
        }

        [Test] public void A_Kicked_Player_Cannot_Walk_Straight_Back_In_From_The_Same_Address()
        {
            var r = new Rig(2); Assert.IsTrue(r.Host.Kick(r.C[0].LocalPlayer, "spam").IsOk); r.Pump();
            var again = r.Add("machine0"); Assert.AreEqual(2, r.Host.PlayerCount); Assert.AreEqual(LeaveReason.Kicked, again.LastLeaveReason); Assert.AreEqual(SessionState.None, again.State);
            var other = r.Add("machine7"); Assert.AreEqual(3, r.Host.PlayerCount); Assert.AreEqual(SessionState.Lobby, other.State);
        }
    }
}
