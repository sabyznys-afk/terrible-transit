using System;
using System.Collections.Generic;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Contracts.Reference;

namespace TerribleTransit.Net.Tests
{
    /// <summary>A15: two players after the same thing. The host takes requests in the order they arrive; one wins, the other is told.</summary>
    public class ArbitrationTests
    {
        static readonly ClaimKey Seat = ClaimKey.Station((int)StationId.Conductor);
        static PlayerId P(ulong n) => new PlayerId(n);

        [Test] public void Second_Claim_Is_Refused_Until_The_First_Lets_Go_Or_Runs_Out()
        {
            var a = new InteractionArbiter();
            Assert.IsTrue(a.TryClaim(P(1), Seat, 0, 10).IsOk); Assert.IsTrue(a.TryClaim(P(1), Seat, 1, 10).IsOk, "asking again is no conflict");
            Assert.AreEqual(ErrorCode.Conflict, a.TryClaim(P(2), Seat, 1, 10).Code); Assert.AreEqual(P(1), a.HolderOf(Seat, 1));
            Assert.IsFalse(a.Release(P(2), Seat), "only the holder lets go"); Assert.IsTrue(a.Release(P(1), Seat)); Assert.IsTrue(a.TryClaim(P(2), Seat, 2, 10).IsOk);
            Assert.AreEqual(PlayerId.None, a.HolderOf(Seat, 12.5)); Assert.IsTrue(a.TryClaim(P(1), Seat, 12.5, 10).IsOk, "a lease that ran out is free");
        }

        [Test] public void One_Claim_Of_A_Kind_Per_Player_And_Claims_Nobody_Pursues_Are_Dropped()
        {
            var a = new InteractionArbiter(); var other = ClaimKey.Station((int)StationId.Mechanic);
            a.TryClaim(P(1), Seat, 0, 10); a.TryClaim(P(1), other, 0, 10);
            Assert.AreEqual(PlayerId.None, a.HolderOf(Seat, 0), "walking somewhere else gives up the first"); Assert.AreEqual(P(1), a.HolderOf(other, 0));
            a.Retain((key, who) => false); Assert.AreEqual(PlayerId.None, a.HolderOf(other, 0));
            Assert.AreEqual(ErrorCode.InvalidArgument, a.TryClaim(PlayerId.None, Seat, 0, 10).Code);
        }

        [Test] public void Ten_Thousand_Contested_Ticks_Never_Give_Two_Owners()
        {
            var a = new InteractionArbiter(); var rng = new Random(1515); var owner = new Dictionary<ClaimKey, ulong>();
            for (int tick = 0; tick < 10_000; tick++)
            {
                var key = ClaimKey.Station(rng.Next(8)); ulong first = (ulong)rng.Next(1, 9), second = first % 8 + 1;
                if (a.HolderOf(key, tick) is var held && !held.IsNone) { a.Release(held, key); owner.Remove(key); }
                int winners = 0;
                foreach (var who in new[] { first, second })
                    if (a.TryClaim(P(who), key, tick, 1000).IsOk)
                    {
                        winners++;
                        foreach (var k in new List<ClaimKey>(owner.Keys)) if (owner[k] == who) owner.Remove(k);      // one station each
                        owner[key] = who;
                    }
                Assert.AreEqual(1, winners, "tick " + tick);
                foreach (var kv in owner) Assert.AreEqual(P(kv.Value), a.HolderOf(kv.Key, tick));
            }
        }

        [TestCase(0)] [TestCase(100)] [TestCase(200)]
        public void Two_Clients_Claiming_In_The_Same_Tick_Get_One_Winner_And_One_Denial_Within_A_Round_Trip(int rttMs)
        {
            var net = new LoopbackNetwork { MsPerPoll = 10, LatencyPolls = rttMs / 20 }; long now = 1_000_000; var ts = new List<LoopbackTransport>();
            SessionService New(string name) { var t = net.CreateEndpoint(); ts.Add(t); var s = new SessionService(t, name, () => now, (ulong)ts.Count); s.SetBuildId("b"); return s; }
            void Poll() { foreach (var t in ts) t.Poll(); }
            var host = New("Host"); Assert.IsTrue(host.CreateSession(SessionOptions.Default("co", "b")).IsOk);
            var clients = new[] { New("A"), New("B") };
            foreach (var c in clients) { c.Join(host.HostAddress.ToString()); for (int i = 0; i < 60; i++) Poll(); Assert.AreEqual(SessionState.Lobby, c.State); }
            var arbiter = new InteractionArbiter();
            host.Subscribe(NetMessageKind.StationOperate, (PlayerId from, in NetEnvelope h, ArraySegment<byte> p) =>
            {
                if (!arbiter.TryClaim(from, ClaimKey.Station(p.Array[p.Offset + 1]), 0, 10).IsOk) ClaimDenial.Send(host, from, ClaimKind.Station, p.Array[p.Offset + 1]);
            });
            var denied = new int[2]; int polls = 0;
            for (int i = 0; i < 2; i++)
            {
                int me = i;
                clients[i].Subscribe(NetMessageKind.StationOperate, (PlayerId from, in NetEnvelope h, ArraySegment<byte> p) =>
                {
                    if (ClaimDenial.TryDecode(p, out var kind, out int id) && kind == ClaimKind.Station && id == (int)StationId.Conductor) denied[me] = polls;
                });
            }
            foreach (var c in clients) c.Send(PlayerId.None, NetMessageKind.StationOperate, NetChannel.ReliableOrdered, new[] { (byte)0, (byte)StationId.Conductor });
            int roundTrip = 2 * Math.Max(1, net.LatencyPolls) + 1;
            for (polls = 1; polls <= roundTrip + 20; polls++) Poll();
            Assert.AreEqual(1, (denied[0] > 0 ? 1 : 0) + (denied[1] > 0 ? 1 : 0), "exactly one loser");
            int loser = denied[0] > 0 ? 0 : 1;
            Assert.LessOrEqual(denied[loser], roundTrip); Assert.AreEqual(clients[1 - loser].LocalPlayer, arbiter.HolderOf(Seat, 0));
        }

        [Test] public void A_Station_Request_Is_Not_Mistaken_For_A_Denial()
        {
            Assert.IsFalse(ClaimDenial.TryDecode(new ArraySegment<byte>(new byte[] { 0, 2 }), out _, out _));
            Assert.IsFalse(ClaimDenial.TryDecode(new ArraySegment<byte>(new byte[] { 1, 2, 3, 4 }), out _, out _));
        }
    }
}
