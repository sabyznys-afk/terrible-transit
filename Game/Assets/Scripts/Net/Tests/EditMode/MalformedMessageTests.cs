using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Contracts.Reference;

namespace TerribleTransit.Net.Tests
{
    /// <summary>A18: what a hostile or broken peer may send, and what happens to it.</summary>
    public class MalformedMessageTests
    {
        const string Build = "tt-0.1.0-test";

        sealed class Rig
        {
            public LoopbackNetwork Net = new LoopbackNetwork(); public long NowMs = 1_000_000; public SessionService Host; public List<SessionService> Clients = new List<SessionService>(); readonly List<LoopbackTransport> _ts = new List<LoopbackTransport>();
            SessionService New(string name) { var t = Net.CreateEndpoint(); _ts.Add(t); var s = new SessionService(t, name, () => NowMs, (ulong)(_ts.Count * 31)); s.SetBuildId(Build); return s; }
            public Rig(int clients)
            {
                Host = New("Host"); Assert.IsTrue(Host.CreateSession(SessionOptions.Default("co", Build)).IsOk);
                for (int i = 0; i < clients; i++) { var c = New("P" + i); Assert.IsTrue(c.Join(Host.HostAddress.ToString()).IsOk); Clients.Add(c); Pump(); }
            }
            public void Pump(int n = 12) { for (int i = 0; i < n; i++) foreach (var t in _ts) t.Poll(); }
            public void Say(int client, NetMessageKind kind, int bytes) { Clients[client].Send(PlayerId.None, kind, NetChannel.ReliableOrdered, new byte[bytes]); Pump(); }
        }

        [Test] public void Three_Wrongly_Shaped_Commands_In_Ten_Seconds_Disconnect_As_Malformed()
        {
            var r = new Rig(2); var left = new List<LeaveReason>(); r.Host.PlayerLeft += (p, why) => left.Add(why);
            int delivered = 0; r.Host.Subscribe(NetMessageKind.StationOperate, (PlayerId f, in NetEnvelope h, ArraySegment<byte> p) => delivered++);
            r.Say(0, NetMessageKind.StationOperate, 5); r.Say(0, NetMessageKind.StationOperate, 0);
            Assert.AreEqual(3, r.Host.PlayerCount, "two strikes are not enough"); Assert.AreEqual(0, delivered, "no handler ever sees a wrongly shaped message");
            r.Say(0, NetMessageKind.GrabIntent, 40);
            Assert.AreEqual(2, r.Host.PlayerCount); CollectionAssert.AreEqual(new[] { LeaveReason.Malformed }, left);
            Assert.AreEqual(LeaveReason.Malformed, r.Clients[0].LastLeaveReason, "the client is told why, it is not 'host lost'");
            Assert.AreEqual(SessionState.None, r.Clients[0].State); Assert.AreEqual(SessionState.Lobby, r.Clients[1].State);
        }

        [Test] public void Strikes_Older_Than_Ten_Seconds_Are_Forgotten()
        {
            var r = new Rig(1);
            for (int i = 0; i < 6; i++) { r.Say(0, NetMessageKind.StationOperate, 9); r.NowMs += 6000; }
            Assert.AreEqual(2, r.Host.PlayerCount);
        }

        [Test] public void Rate_Limited_Peer_Leaves_The_Roster_At_Once_And_Is_Reported_Once()
        {
            var r = new Rig(2); var codes = new List<ErrorCode>(); r.Host.ProtocolViolation += (c, s) => { if (s.StartsWith("flood")) codes.Add(c); };
            for (int i = 0; i < 600; i++) r.Clients[0].Send(PlayerId.None, NetMessageKind.PlayerInput, NetChannel.ReliableOrdered, new byte[14]);
            r.Pump(20);
            Assert.AreEqual(2, r.Host.PlayerCount); Assert.AreEqual(1, codes.Count); Assert.AreEqual(ErrorCode.RateLimited, codes[0]);
            Assert.AreEqual(LeaveReason.Malformed, r.Clients[0].LastLeaveReason); Assert.AreEqual(SessionState.Lobby, r.Clients[1].State);
        }

        // ------------------------------------------------------------ fuzz
        /// <summary>A transport the test drives by hand: whatever it says arrived, arrived.</summary>
        sealed class Injector : ITransportAdapter
        {
            public readonly HashSet<ulong> Cut = new HashSet<ulong>();
            public TransportState State => TransportState.Running; public ulong LocalPeerId => 1; public bool IsHost { get; private set; } public int ConnectedPeerCount => 1;
            public Result StartHost(TransportConfig c) { IsHost = true; return Result.Ok; }
            public Result Connect(ulong host, TransportConfig c) => Result.Ok;
            public void Shutdown() { }
            public Result Send(ulong peer, NetChannel ch, ArraySegment<byte> payload) => Result.Ok;
            public void Disconnect(ulong peer, DisconnectReason reason) => Cut.Add(peer);
            public void Poll() { }
            public bool TryGetStats(ulong peer, out TransportStats stats) { stats = default; return false; }
            public event Action<ulong> PeerConnected; public event Action<ulong, DisconnectReason> PeerDisconnected; public event Action<ulong, NetChannel, ArraySegment<byte>> DataReceived;
            public void Up(ulong peer) => PeerConnected?.Invoke(peer);
            public void Down(ulong peer, DisconnectReason why) => PeerDisconnected?.Invoke(peer, why);
            public void Data(ulong peer, byte[] data) => DataReceived?.Invoke(peer, NetChannel.ReliableOrdered, new ArraySegment<byte>(data));
        }

        static byte[] Bytes(Random rng, int n) { var b = new byte[n]; rng.NextBytes(b); return b; }
        static byte[] Hello() { var w = new ByteWriter(); w.Str(Build, 60); w.Str("fuzz", 12); return NetEnvelope.Encode(NetMessageKind.Hello, 0, 0, w.ToArray()); }

        /// <summary>Random noise, a real header on noise, and real messages with a few bytes spoiled.</summary>
        static byte[] Hostile(Random rng, NetMessageKind[] kinds)
        {
            var kind = kinds[rng.Next(kinds.Length)];
            switch (rng.Next(5))
            {
                case 0: return Bytes(rng, rng.Next(0, 64));
                case 1: { var b = Bytes(rng, rng.Next(12, 1300)); b[0] = NetEnvelope.Magic; b[1] = ContractVersion.WireProtocol; return b; }
                case 2: return NetEnvelope.Encode(kind, (ushort)rng.Next(), (uint)rng.Next(), Bytes(rng, rng.Next(0, Math.Min(EnvelopeValidator.MaxPayloadFor(kind), 80) + 1)));
                case 3: return NetEnvelope.Encode(kind, 0, 0, Bytes(rng, new[] { 0, 1, 2, 8, 14, 21 }[rng.Next(6)]));
                default:
                {
                    var b = rng.Next(2) == 0 ? Hello() : NetEnvelope.Encode(kind, 0, 0, Bytes(rng, rng.Next(0, 24)));
                    for (int i = rng.Next(1, 4); i > 0; i--) b[rng.Next(b.Length)] = (byte)rng.Next(256);
                    return b;
                }
            }
        }

        [Test] public void Two_Hundred_Thousand_Hostile_Inputs_Never_Throw()
        {
            var rng = new Random(1812); var kinds = (NetMessageKind[])Enum.GetValues(typeof(NetMessageKind)); long now = 1_000_000;
            var toHost = new Injector(); var host = new SessionService(toHost, "Host", () => now); host.SetBuildId(Build); Assert.IsTrue(host.CreateSession(SessionOptions.Default("co", Build)).IsOk);
            var toClient = new Injector(); var client = new SessionService(toClient, "Client", () => now); client.SetBuildId(Build); Assert.IsTrue(client.Join("7").IsOk);
            int dispatched = 0;
            foreach (var k in kinds)
                if ((ushort)k >= 32 && (ushort)k < 96)
                {
                    host.Subscribe(k, (PlayerId f, in NetEnvelope h, ArraySegment<byte> p) => dispatched++);
                    client.Subscribe(k, (PlayerId f, in NetEnvelope h, ArraySegment<byte> p) => dispatched++);
                }
            ulong peer = 100; int kicked = 0; bool up = false; toClient.Up(7);
            for (int i = 0; i < 150_000; i++)
            {
                if (!up || toHost.Cut.Contains(peer)) { if (up) { kicked++; toHost.Down(peer, DisconnectReason.Local); } peer++; toHost.Up(peer); toHost.Data(peer, Hello()); up = true; }
                now += 5;
                toHost.Data(peer, Hostile(rng, kinds));
            }
            for (int i = 0; i < 50_000; i++)
            {
                if (client.State == SessionState.None && client.Role == SessionRole.None) { Assert.IsTrue(client.Join("7").IsOk); toClient.Up(7); }
                if (client.State == SessionState.HostLost) { client.Leave(LeaveReason.Local); continue; }
                toClient.Data(7, Hostile(rng, kinds));
            }
            Assert.AreEqual(SessionState.Lobby, host.State); Assert.Greater(kicked, 100, "hostile peers strike out"); Assert.Greater(dispatched, 100, "the fuzz reaches the handlers, not only the header check");
            Assert.LessOrEqual(host.Players.Count, 8); Assert.IsTrue(host.Players[0].IsHost);
        }

        [Test] public void Udp_Ignores_An_Unordered_Sequence_Far_Ahead_So_A_Peer_Cannot_Grow_The_Host_Without_Bound()
        {
            var host = new UdpTransport();
            try
            {
                Assert.IsTrue(host.StartHost(TransportConfig.Default).IsOk); var to = new IPEndPoint(IPAddress.Loopback, host.Port);
                int got = 0; host.DataReceived += (p, ch, s) => got++;
                using (var raw = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
                {
                    raw.SendTo(new byte[] { 0x54, 0x54, 1, 3 }, to);                                    // connect (protocol 3)
                    raw.SendTo(new byte[] { 0x54, 0x54, 4, 1, 0x40, 0x42, 0x0F, 0, 9 }, to);             // unordered, sequence 1 000 000
                    raw.SendTo(new byte[] { 0x54, 0x54, 4, 1, 2, 0, 0, 0, 9 }, to);                      // unordered, sequence 2
                    for (int i = 0; i < 100; i++) { host.Poll(); System.Threading.Thread.Sleep(2); }
                }
                Assert.AreEqual(1, got);
            }
            finally { host.Shutdown(); }
        }
    }
}
