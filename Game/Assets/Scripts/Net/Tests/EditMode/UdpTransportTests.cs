using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Contracts.Tests;

namespace TerribleTransit.Net.Tests
{
    /// <summary>The UDP transport against the shared transport contract, over real sockets on this machine.</summary>
    public sealed class UdpTransportTests : TransportContractTests
    {
        readonly List<UdpTransport> _made = new List<UdpTransport>();
        UdpTransport New() { var t = new UdpTransport(); _made.Add(t); return t; }

        [TearDown] public void CloseSockets() { foreach (var t in _made) t.Shutdown(); _made.Clear(); }

        protected override void CreatePair(out ITransportAdapter host, out ITransportAdapter client, out Action pump)
        {
            var h = New(); var c = New(); host = h; client = c;
            pump = () => { h.Poll(); c.Poll(); Thread.Sleep(2); };
        }

        static void PumpUntil(Func<bool> done, IReadOnlyList<UdpTransport> all, int timeoutMs = 8000)
        {
            var end = DateTime.UtcNow.AddMilliseconds(timeoutMs);
            while (!done() && DateTime.UtcNow < end) { foreach (var t in all) t.Poll(); Thread.Sleep(2); }
            foreach (var t in all) t.Poll();
        }

        [Test] public void Reliable_Channels_Survive_Thirty_Percent_Loss_In_Both_Directions()
        {
            var h = New(); var c = New(); h.StartHost(TransportConfig.Default); c.Connect(h.LocalPeerId, TransportConfig.Default);
            PumpUntil(() => h.ConnectedPeerCount == 1 && c.State == TransportState.Running, _made);
            h.SimulatedLoss = c.SimulatedLoss = 0.3f;
            var ordered = new List<int>(); var unordered = new HashSet<int>(); int unorderedCount = 0;
            h.DataReceived += (p, ch, s) =>
            {
                int v = s.Array[s.Offset] | (s.Array[s.Offset + 1] << 8);
                if (ch == NetChannel.ReliableOrdered) ordered.Add(v); else if (ch == NetChannel.ReliableUnordered) { unordered.Add(v); unorderedCount++; }
            };
            for (int i = 0; i < 300; i++)
            {
                var data = new ArraySegment<byte>(new[] { (byte)i, (byte)(i >> 8) });
                Assert.IsTrue(c.Send(h.LocalPeerId, NetChannel.ReliableOrdered, data).IsOk);
                Assert.IsTrue(c.Send(h.LocalPeerId, NetChannel.ReliableUnordered, data).IsOk);
            }
            PumpUntil(() => ordered.Count == 300 && unordered.Count == 300, _made, 20000);
            CollectionAssert.AreEqual(Enumerable.Range(0, 300).ToList(), ordered, "every message once, in order");
            Assert.AreEqual(300, unordered.Count); Assert.AreEqual(300, unorderedCount, "no duplicates");
            Assert.IsTrue(c.TryGetStats(h.LocalPeerId, out var stats)); Assert.Greater(stats.Retransmits, 0);
        }

        [Test] public void Simulated_Latency_Holds_Datagrams_Back_And_Jitter_Keeps_Reliable_Order()
        {
            long now = 0;
            var h = new UdpTransport(0, null, () => now); var c = new UdpTransport(0, null, () => now); _made.Add(h); _made.Add(c);
            h.StartHost(TransportConfig.Default); c.Connect(h.LocalPeerId, TransportConfig.Default);
            PumpUntil(() => h.ConnectedPeerCount == 1 && c.State == TransportState.Running, _made);
            var got = new List<int>(); h.DataReceived += (p, ch, s) => got.Add(s.Array[s.Offset]);

            c.SimulatedDelayMs = 100;
            c.Send(h.LocalPeerId, NetChannel.ReliableOrdered, new ArraySegment<byte>(new byte[] { 1 }));
            for (int i = 0; i < 20; i++) { c.Poll(); h.Poll(); Thread.Sleep(2); }
            Assert.IsEmpty(got, "still on the way");
            now += 100;
            PumpUntil(() => got.Count == 1, _made);
            CollectionAssert.AreEqual(new[] { 1 }, got);

            got.Clear(); c.SimulatedJitterMs = 80;
            for (int i = 0; i < 40; i++) c.Send(h.LocalPeerId, NetChannel.ReliableOrdered, new ArraySegment<byte>(new[] { (byte)i }));
            for (int i = 0; i < 100 && got.Count < 40; i++) { now += 20; for (int k = 0; k < 5; k++) { c.Poll(); h.Poll(); Thread.Sleep(1); } }
            CollectionAssert.AreEqual(Enumerable.Range(0, 40).ToList(), got, "shuffled on the way, delivered in order");
        }

        [Test] public void A_Three_Second_Outage_Keeps_The_Connection_And_Loses_Nothing_Reliable()
        {
            long now = 0;
            var h = new UdpTransport(0, null, () => now); var c = new UdpTransport(0, null, () => now); _made.Add(h); _made.Add(c);
            h.StartHost(TransportConfig.Default); c.Connect(h.LocalPeerId, TransportConfig.Default);
            PumpUntil(() => h.ConnectedPeerCount == 1 && c.State == TransportState.Running, _made);
            var got = new List<int>(); h.DataReceived += (p, ch, s) => got.Add(s.Array[s.Offset]);
            void Run(int ms) { for (int t = 0; t < ms; t += 50) { now += 50; h.Poll(); c.Poll(); Thread.Sleep(1); } }

            h.SimulatedLoss = c.SimulatedLoss = 1f;
            for (int i = 0; i < 5; i++) c.Send(h.LocalPeerId, NetChannel.ReliableOrdered, new ArraySegment<byte>(new[] { (byte)i }));
            Run(3000);
            Assert.IsEmpty(got); Assert.AreEqual(1, h.ConnectedPeerCount, "still counted in"); Assert.AreEqual(TransportState.Running, c.State);
            h.SimulatedLoss = c.SimulatedLoss = 0f;
            Run(3000); PumpUntil(() => got.Count == 5, _made);
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 3, 4 }, got);
        }

        // a connected pair on a clock the test turns, so that "per second" does not depend on how busy this machine is
        (UdpTransport Host, UdpTransport Client, Action<int> Run) Clocked()
        {
            long now = 0;
            var h = new UdpTransport(0, null, () => now); var c = new UdpTransport(0, null, () => now); _made.Add(h); _made.Add(c);
            h.StartHost(TransportConfig.Default); c.Connect(h.LocalPeerId, TransportConfig.Default);
            PumpUntil(() => h.ConnectedPeerCount == 1 && c.State == TransportState.Running, _made);
            void Run(int ms)
            {
                now += ms;
                for (int i = 0; i < 3; i++) { c.Poll(); h.Poll(); Thread.Sleep(1); }
            }
            return (h, c, Run);
        }

        static TransportStats Stats(UdpTransport of, ulong peer) { Assert.IsTrue(of.TryGetStats(peer, out var st)); return st; }

        [Test] public void Byte_Rates_Count_What_Goes_Over_The_Wire_Each_Second()
        {
            var (h, c, run) = Clocked();
            ulong host = h.LocalPeerId, client = c.LocalPeerId;
            var data = new ArraySegment<byte>(new byte[500]);
            for (int i = 0; i < 30; i++) { Assert.IsTrue(c.Send(host, NetChannel.Unreliable, data).IsOk); run(100); }
            // ten datagrams of 500 + 8 header bytes a second (one more or less at the edge of the second), and a few bytes of keep-alive
            Assert.That(Stats(c, host).BytesSentPerSec, Is.InRange(9 * 508, 11 * 508 + 200), "client sends");
            Assert.That(Stats(h, client).BytesRecvPerSec, Is.InRange(9 * 508, 11 * 508 + 200), "host receives");
            Assert.That(Stats(h, client).BytesSentPerSec, Is.InRange(1, 200), "the host sends only keep-alive");
            Assert.That(Stats(c, host).BytesRecvPerSec, Is.InRange(1, 200));

            for (int i = 0; i < 30; i++) run(100);
            Assert.That(Stats(c, host).BytesSentPerSec, Is.InRange(1, 200), "a quiet link is not still busy");
        }

        [Test] public void Sent_Bytes_Include_Every_Resend()
        {
            var (h, c, run) = Clocked();
            c.SimulatedLoss = 1f;
            Assert.IsTrue(c.Send(h.LocalPeerId, NetChannel.ReliableOrdered, new ArraySegment<byte>(new byte[500])).IsOk);
            for (int i = 0; i < 11; i++) run(100);
            Assert.Greater(Stats(c, h.LocalPeerId).BytesSentPerSec, 5 * 508, "one message, sent again and again");
        }

        [Test] public void Loss_Is_Measured_In_The_Direction_It_Happens()
        {
            var (h, c, run) = Clocked();
            ulong host = h.LocalPeerId, client = c.LocalPeerId;
            Assert.AreEqual(0f, Stats(c, host).LossPercent, "nothing measured yet");
            c.SimulatedLoss = 0.3f;
            for (int i = 0; i < 200; i++) run(250);
            Assert.That(Stats(c, host).LossPercent, Is.InRange(10f, 55f), "three in ten of the client's datagrams are lost");
            Assert.AreEqual(0f, Stats(h, client).LossPercent, "none of the host's are");
            c.SimulatedLoss = 0f;
            for (int i = 0; i < 200; i++) run(250);
            Assert.AreEqual(0f, Stats(c, host).LossPercent, "the figure follows the link back");
        }

        [Test] public void A_Silent_Peer_Times_Out_And_A_Missing_Host_Fails_The_Connect()
        {
            var cfg = TransportConfig.Default; cfg.IdleTimeoutMs = 600; cfg.ConnectTimeoutMs = 600;
            var h = New(); var c = New(); h.StartHost(cfg); c.Connect(h.LocalPeerId, cfg);
            PumpUntil(() => h.ConnectedPeerCount == 1 && c.State == TransportState.Running, _made);
            DisconnectReason? why = null; h.PeerDisconnected += (p, r) => why = r;
            c.SimulatedLoss = 1f;                                  // the cable is pulled
            PumpUntil(() => why.HasValue, new[] { h });
            Assert.AreEqual(DisconnectReason.Timeout, why);

            var lost = New(); DisconnectReason? failed = null; lost.PeerDisconnected += (p, r) => failed = r;
            lost.Connect(UdpTransport.Address(IPAddress.Loopback, 1), cfg);
            PumpUntil(() => failed.HasValue, new[] { lost });
            Assert.AreEqual(DisconnectReason.Timeout, failed); Assert.AreEqual(TransportState.Idle, lost.State);
        }

        [Test] public void Eight_Players_Join_Ready_Up_And_Start_A_Shift_Over_Real_Sockets()
        {
            long Now() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            var hostTransport = New(); var host = new SessionService(hostTransport, "Host", Now, 11); host.SetBuildId("udp-test");
            Assert.IsTrue(host.CreateSession(new SessionOptions { MaxPlayers = 8, InviteOnly = true, CompanyId = "co", BuildId = "udp-test" }).IsOk);
            var clients = new List<SessionService>();
            for (int i = 0; i < 7; i++)
            {
                var s = new SessionService(New(), "P" + i, Now, (ulong)(100 + i)); s.SetBuildId("udp-test");
                Assert.IsTrue(s.Join(host.HostAddress.ToString()).IsOk); clients.Add(s);
            }
            PumpUntil(() => host.PlayerCount == 8 && clients.All(c => c.State == SessionState.Lobby && c.PlayerCount == 8), _made);
            Assert.AreEqual(8, host.PlayerCount);
            Assert.AreEqual(8, clients.Select(c => c.LocalPlayer.Value).Concat(new[] { host.LocalPlayer.Value }).Distinct().Count());
            host.SetReady(true); foreach (var c in clients) Assert.IsTrue(c.SetReady(true).IsOk);
            PumpUntil(() => host.Players.All(p => p.Ready), _made);
            Assert.IsTrue(host.StartShift(new ShiftStartParams { ShiftSeed = 5, Bus = BusType.CityBus }).IsOk);
            PumpUntil(() => clients.All(c => c.State == SessionState.InShift), _made);
            foreach (var c in clients) { Assert.AreEqual(SessionState.InShift, c.State); Assert.AreEqual(5, c.LastShift.ShiftSeed); }
        }
    }
}
