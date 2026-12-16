using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace TerribleTransit.Game.EditModeTests
{
    /// <summary>A04 slice 1: the client's bus pose buffer. Pure C#, no scene; the network is a seeded model (assumed 50 ms +-30 ms, 20 % loss).</summary>
    public class ReplicaInterpolatorTests
    {
        const float Speed = 10f, Radius = 60f, Frame = 1f / 60f;

        // the host's bus on a circle at a constant speed, at server time ts
        static void Pose(float ts, out Vector3 pos, out Quaternion rot, out float dist)
        {
            float a = Speed * ts / Radius;
            pos = new Vector3(Radius * Mathf.Sin(a), 0f, Radius * (1f - Mathf.Cos(a)));
            rot = Quaternion.LookRotation(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), Vector3.up);
            dist = Speed * ts;
        }

        struct Packet { public float Arrive, Sent; }

        static List<Packet> Network(int seed, float seconds, float jitter, float loss)
        {
            var rng = new System.Random(seed); var list = new List<Packet>();
            for (float ts = 0f; ts < seconds; ts += ReplicaInterpolator.SendInterval)
            {
                double drop = rng.NextDouble(), noise = rng.NextDouble() * 2.0 - 1.0;
                if (drop < loss) continue;
                list.Add(new Packet { Sent = ts, Arrive = ts + 0.05f + (float)noise * jitter });
            }
            list.Sort((x, y) => x.Arrive.CompareTo(y.Arrive));
            return list;
        }

        [Test]
        public void StaysContinuousAndBoundedUnderJitterAndLoss()
        {
            foreach (int seed in new[] { 1, 7, 42 })
            {
                var net = Network(seed, 12f, 0.03f, 0.2f);
                var ip = new ReplicaInterpolator();
                int next = 0; float lastSent = -1f, newestDist = 0f; bool have = false; Vector3 prev = default;
                float maxStep = 0f, maxLag = 0f;
                for (float now = 0f; now < 11.5f; now += Frame)
                {
                    while (next < net.Count && net[next].Arrive <= now)
                    {
                        var p = net[next++];
                        if (p.Sent <= lastSent) continue;                      // UnreliableSequenced drops older packets
                        lastSent = p.Sent; Pose(p.Sent, out var pos, out var rot, out var d);
                        ip.Push(now, pos, rot, d, Speed); newestDist = d;
                    }
                    if (!ip.Sample(now, out var drawn, out _)) continue;
                    if (now > 1f)
                    {
                        if (have) maxStep = Math.Max(maxStep, (drawn - prev).magnitude);
                        maxLag = Math.Max(maxLag, (newestDist - ip.Distance) / Speed);
                    }
                    prev = drawn; have = now > 1f;
                }
                Assert.LessOrEqual(maxStep, Speed * Frame * 1.05f + 0.05f, $"seed {seed}: a frame stepped {maxStep:F3} m");
                Assert.LessOrEqual(maxLag, 0.3f, $"seed {seed}: drawn pose lagged {maxLag:F3} s");
            }
        }

        [Test]
        public void SnapsOnAnInjectedJump()
        {
            var ip = new ReplicaInterpolator(); float now = 0f, ts = 0f;
            for (int i = 0; i < 40; i++, ts += 0.05f)
            {
                ip.Push(now, new Vector3(0f, 0f, Speed * ts), Quaternion.identity, Speed * ts, Speed);
                for (int f = 0; f < 3; f++) { ip.Sample(now, out _, out _); now += Frame; }
            }
            var jump = new Vector3(0f, 0f, Speed * ts + 20f);
            Assert.IsTrue(ip.Push(now, jump, Quaternion.identity, Speed * ts + 20f, Speed));
            Assert.IsTrue(ip.Sample(now, out var drawn, out var rot));
            Assert.IsTrue(ip.Snapped);
            Assert.Less((drawn - jump).magnitude, 1e-4f);
            Assert.Less(Quaternion.Angle(rot, Quaternion.identity), 0.01f);
        }

        [Test]
        public void IgnoresNonFiniteAndRepeatedPoses()
        {
            var ip = new ReplicaInterpolator();
            Assert.IsFalse(ip.Push(0f, new Vector3(float.NaN, 0f, 0f), Quaternion.identity, 0f, 0f));
            Assert.IsFalse(ip.Push(0f, Vector3.zero, Quaternion.identity, float.PositiveInfinity, 0f));
            Assert.IsFalse(ip.Push(0f, Vector3.zero, new Quaternion(0f, float.NaN, 0f, 1f), 0f, 0f));
            Assert.IsFalse(ip.Push(float.NaN, Vector3.zero, Quaternion.identity, 0f, 0f));
            Assert.IsFalse(ip.Push(0f, Vector3.zero, new Quaternion(0f, 0f, 0f, 0f), 0f, 0f));   // default rotation before any BusState
            Assert.AreEqual(0, ip.Count);
            Assert.IsFalse(ip.Sample(0f, out _, out _));

            Assert.IsTrue(ip.Push(0f, Vector3.one, Quaternion.identity, 0f, 0f));
            Assert.IsFalse(ip.Push(0.02f, Vector3.one, Quaternion.identity, 0f, 0f));          // the View repeats the last pose
            Assert.IsFalse(ip.Push(0.05f, new Vector3(1f, float.NaN, 1f), Quaternion.identity, 0f, 0f));
            Assert.AreEqual(1, ip.Count);
            Assert.IsTrue(ip.Sample(0.06f, out var drawn, out _));
            Assert.Less((drawn - Vector3.one).magnitude, 1e-5f);
        }

        [Test]
        public void ResetForgetsTheOldShift()
        {
            var ip = new ReplicaInterpolator();
            for (int i = 0; i < 10; i++) ip.Push(i * 0.05f, new Vector3(0f, 0f, i * 0.5f), Quaternion.identity, i * 0.5f, Speed);
            ip.Sample(0.5f, out _, out _);
            ip.Reset();
            Assert.AreEqual(0, ip.Count);
            Assert.IsFalse(ip.Sample(0.6f, out _, out _));
            var start = new Vector3(100f, 0f, -40f);
            ip.Push(0.7f, start, Quaternion.Euler(0f, 90f, 0f), 0f, 0f);
            Assert.IsTrue(ip.Sample(0.7f, out var drawn, out var rot));
            Assert.Less((drawn - start).magnitude, 1e-5f, "the first pose after a reset is drawn as is, without blending from the old one");
            Assert.Less(Quaternion.Angle(rot, Quaternion.Euler(0f, 90f, 0f)), 0.01f);
        }

        [Test]
        public void DeadReckonsAtMostAQuarterSecondThenHolds()
        {
            var ip = new ReplicaInterpolator(); float now = 0f, lastZ = 0f;
            for (int i = 0; i <= 40; i++)
            {
                lastZ = Speed * i * 0.05f;
                ip.Push(now, new Vector3(0f, 0f, lastZ), Quaternion.identity, lastZ, Speed);
                for (int f = 0; f < 3; f++) { ip.Sample(now, out _, out _); now += Frame; }
            }
            Vector3 drawn = default, before = default;
            for (int f = 0; f < 120; f++) { before = drawn; ip.Sample(now, out drawn, out _); now += Frame; }  // the host goes silent for 2 s
            Assert.LessOrEqual(drawn.z, lastZ + Speed * ReplicaInterpolator.MaxExtrapolation + 1e-3f);
            Assert.Greater(drawn.z, lastZ, "it dead-reckons past the newest pose");
            Assert.Less((drawn - before).magnitude, 1e-4f, "then it holds");
        }
    }
}
