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
