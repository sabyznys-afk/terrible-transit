using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;
using TerribleTransit.Contracts.Reference;

namespace TerribleTransit.Net
{
    /// <summary>Configured network condition for emulation. Acceptance range: RTT 20-250 ms, loss 0-10 percent.</summary>
    public readonly struct NetProfile
    {
        public readonly float RttMs, LossPercent;
        public NetProfile(float rttMs, float lossPercent) { RttMs = rttMs; LossPercent = lossPercent; }
        public bool InRange => RttMs >= 20f && RttMs <= 250f && LossPercent >= 0f && LossPercent <= 10f;
        public static readonly NetProfile Lan = new NetProfile(20, 0), Good = new NetProfile(60, 1), Poor = new NetProfile(150, 5), Awful = new NetProfile(250, 10);
    }

    /// <summary>What the harness measured (not what was configured). Feeds the debug overlay model.</summary>
    public struct NetMeasurement
    {
        public int Sent, Received; public double LossPercent, OneWayMs, RttMs; public float ReportedRttMs, ReportedLossPercent;
    }

    /// <summary>
    /// Drives the contract LoopbackNetwork with a profile and measures real loss and delay of unreliable packets.
    /// Simulated time: one Poll = MsPerPoll ms; the harness sets LatencyPolls=1 and MsPerPoll=RTT/2 so the delay is exact for any RTT.
    /// Jitter is NOT modelled (the frozen loopback has no jitter hook).
    /// </summary>
    public static class NetEmulationHarness
    {
        public static Result<NetMeasurement> Measure(NetProfile profile, int packets = 20000)
        {
            if (!profile.InRange) return Result<NetMeasurement>.Fail(ErrorCode.InvalidArgument, "profile outside RTT 20-250 ms / loss 0-10 percent");
            if (packets < 100 || packets > 1_000_000) return Result<NetMeasurement>.Fail(ErrorCode.InvalidArgument, "packets 100..1000000");
            var net = new LoopbackNetwork { LossPercent = profile.LossPercent, LatencyPolls = 1, MsPerPoll = Math.Max(1, (int)Math.Round(profile.RttMs / 2f)) };
            var host = net.CreateEndpoint(); var client = net.CreateEndpoint();
            var cfg = TransportConfig.Default; cfg.IdleTimeoutMs = int.MaxValue / 2;
            host.StartHost(cfg); client.Connect(host.LocalPeerId, cfg);
            for (int i = 0; i < 6; i++) { host.Poll(); client.Poll(); }
            int received = 0; long delaySum = 0; var sentAt = new Dictionary<int, int>(); int poll = 0;
            host.DataReceived += (p, ch, seg) => { received++; int id = BitConverter.ToInt32(seg.Array, seg.Offset); if (sentAt.TryGetValue(id, out int s)) delaySum += poll - s; };
            for (int i = 0; i < packets; i++)
            {
                sentAt[i] = poll; client.Send(host.LocalPeerId, NetChannel.Unreliable, new ArraySegment<byte>(BitConverter.GetBytes(i)));
                poll++; host.Poll(); client.Poll();
                if (i % 512 == 0) sentAt.Remove(i - 1024);          // keep the map small
            }
            for (int i = 0; i < 4; i++) { poll++; host.Poll(); client.Poll(); }
            host.TryGetStats(client.LocalPeerId, out var st);
            double oneWay = received > 0 ? (double)delaySum / received * net.MsPerPoll : 0;
            return Result<NetMeasurement>.Ok(new NetMeasurement { Sent = packets, Received = received, LossPercent = 100.0 * (packets - received) / packets, OneWayMs = oneWay, RttMs = 2 * oneWay, ReportedRttMs = st.RttMs, ReportedLossPercent = st.LossPercent });
        }

        /// <summary>One-line text for the debug overlay (UI binds this later; no literals in UI code).</summary>
        public static string OverlayLine(NetMeasurement m) => $"rtt {m.RttMs:0} ms  loss {m.LossPercent:0.0}%  rx {m.Received}/{m.Sent}";
    }
}