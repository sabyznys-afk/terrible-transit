using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Contracts.Reference;
using TerribleTransit.Game;
using TerribleTransit.Net;
using TerribleTransit.Passengers;

namespace TerribleTransit.Recovery.EditModeTests
{
    /// <summary>
    /// A08: the host is killed in the middle of a shift and a client finishes it from its mirror. A model: the session layer runs
    /// over the in-process loopback transport and the shift is <see cref="DemoShift"/> on a straight line, not a Unity scene.
    /// </summary>
    public sealed class HostKillTests
    {
        static readonly float[] Stops = { 0f, 250f, 500f, 750f, 1000f };
        const float Dt = 0.1f, Speed = 10f, Dwell = 20f;

        /// <summary>Drives to each open stop, waits there, goes on.</summary>
        sealed class Drive
        {
            public readonly DemoShift Shift; public float Distance, Waited;
            public Drive(DemoShift shift, float distance = 0f) { Shift = shift; Distance = distance; }
            public void Step()
            {
                int next = Shift.NextStop;
                bool there = Shift.DockedStop >= 0 || next >= 0 && Distance >= Shift.StopDistance(next) - 0.01f;
                if (there && Waited < Dwell) { Waited += Dt; Shift.Tick(Dt, Distance, 0f, null); return; }
                if (next >= 0) Distance = Math.Min(Distance + Speed * Dt, Shift.StopDistance(next));
                if (next >= 0 && Distance < Shift.StopDistance(next)) Waited = 0f;
                Shift.Tick(Dt, Distance, Speed, null);
            }
            public void ToTheEnd() { for (int i = 0; i < 20000 && !Shift.Finished; i++) Step(); }
        }

        sealed class Rig
        {
            public readonly LoopbackNetwork Net = new LoopbackNetwork(); readonly List<LoopbackTransport> _ts = new List<LoopbackTransport>();
            public long NowMs = 1_000_000; public SessionService Host; public readonly List<SessionService> Clients = new List<SessionService>();
            public readonly List<CheckpointMirror> Mirrors = new List<CheckpointMirror>();

            SessionService New(string name) { var t = Net.CreateEndpoint(); _ts.Add(t); var s = new SessionService(t, name, () => NowMs, (ulong)(_ts.Count * 31)); s.SetBuildId("b"); return s; }
            public Rig(int clients)
            {
                Host = New("Host"); Assert.IsTrue(Host.CreateSession(SessionOptions.Default("co", "b")).IsOk);
                for (int i = 0; i < clients; i++)
                {
                    var c = New("P" + i); Assert.IsTrue(c.Join(Host.HostAddress.ToString()).IsOk); Clients.Add(c); Pump();
                    var mirror = new CheckpointMirror(); CheckpointLink.Listen(c, mirror); Mirrors.Add(mirror);
                }
                foreach (var c in Clients) c.SetReady(true);
                Host.SetReady(true); Pump(); Assert.IsTrue(Host.StartShift(default).IsOk); Pump();
            }
            public void Pump(int n = 4) { for (int i = 0; i < n; i++) foreach (var t in _ts) t.Poll(); }
            public void KillHost() { _ts[0].Shutdown(); _ts.RemoveAt(0); Pump(12); }
        }

        static ShiftCheckpoint Capture(Drive d)
        {
            var c = new ShiftCheckpoint { ShiftId = "shift", RouteDistanceM = d.Distance };
            d.Shift.Capture(c);
            return c;
        }

        static int Done(DemoShift s) => s.DoneCount;
        static int Riders(ShiftCheckpoint c) => c.Passengers.Count(p => p.Stop < 0);

        static IEnumerable<int> Kills() => Enumerable.Range(0, 20);

        [TestCaseSource(nameof(Kills))]
        public void A_killed_host_is_recovered_from_a_clients_mirror(int kill)
        {
            var whole = new Drive(new DemoShift(Stops, (ulong)kill + 1)); whole.ToTheEnd();
            var rig = new Rig(1 + kill % 3);
            var host = new Drive(new DemoShift(Stops, (ulong)kill + 1));
            var sender = new CheckpointSender(rig.Host);
            var rng = new DeterministicRng((ulong)(1000 + kill));
            int steps = 1 + rng.NextInt(1400);          // anywhere from the first tick to just before the end
            for (int i = 0; i < steps && !host.Shift.Finished; i++)
            {
                host.Step(); rig.NowMs += 100;
                sender.Tick(Dt, Done(host.Shift), () => Capture(host)); rig.Pump(1);
            }
            Assert.IsFalse(host.Shift.Finished, "the kill has to fall inside the shift");
            rig.KillHost();

            for (int n = 0; n < rig.Clients.Count; n++)
            {
                Assert.AreEqual(SessionState.HostLost, rig.Clients[n].State);
                var c = rig.Mirrors[n].Latest;
                Assert.IsNotNull(c, "client " + n + " holds a checkpoint");
                Assert.AreEqual(Done(host.Shift), c.StopDone.Count(x => x), "no served stop is driven again");
                Assert.LessOrEqual(host.Distance - c.RouteDistanceM, Speed * CheckpointSender.IntervalSec + 1f, "at most one interval of road is lost");
            }

            var mirror = rig.Mirrors[0].Latest;
            var resumed = new Drive(new DemoShift(Stops, 999), mirror.RouteDistanceM);
            Assert.IsTrue(resumed.Shift.Restore(mirror));
            Assert.AreEqual(mirror.Delivered, resumed.Shift.Delivered);
            Assert.AreEqual(mirror.Fares, resumed.Shift.Fares);
            Assert.AreEqual(Riders(mirror), resumed.Shift.Aboard);
            resumed.ToTheEnd();
            Assert.IsTrue(resumed.Shift.Finished, "the shift is finished");
            Assert.AreEqual(whole.Shift.Missed, resumed.Shift.Missed, "no stop is lost by the recovery");
            Assert.GreaterOrEqual(resumed.Shift.Delivered, mirror.Delivered + Riders(mirror) - resumed.Shift.LeftAngry, "everybody aboard is still carried");
            Assert.AreEqual(0, resumed.Shift.Aboard);
        }

        [Test] public void Restore_refuses_a_checkpoint_of_another_line()
        {
            var c = Capture(new Drive(new DemoShift(Stops)));
            var other = new DemoShift(new[] { 0f, 100f });
            Assert.IsFalse(other.Restore(c)); Assert.IsFalse(other.Restore(null));
            c.Passengers.Add(new CheckpointPassenger { Id = 1000, Archetype = "carl", Stop = 77 });
            Assert.IsFalse(new DemoShift(Stops).Restore(c));
        }

        [Test] public void Capture_then_restore_is_the_same_shift()
        {
            var d = new Drive(new DemoShift(Stops, 4)); for (int i = 0; i < 700; i++) d.Step();
            d.Shift.Damage.Strain(TerribleTransit.Sim.BusSystem.Door, 25f);
            var a = Capture(d);
            var s = new DemoShift(Stops, 12); Assert.IsTrue(s.Restore(a));
            var b = new ShiftCheckpoint { ShiftId = "shift", RouteDistanceM = d.Distance }; s.Capture(b);
            Assert.AreEqual(a.Delivered, b.Delivered); Assert.AreEqual(a.Fares, b.Fares); Assert.AreEqual(a.Missed, b.Missed);
            Assert.AreEqual(a.Heat, b.Heat); Assert.AreEqual(a.Fuel, b.Fuel); CollectionAssert.AreEqual(a.Wear, b.Wear); CollectionAssert.AreEqual(a.StopDone, b.StopDone);
            Assert.AreEqual(Riders(a), Riders(b));
            Assert.AreEqual(a.Passengers.Count, b.Passengers.Count);
            foreach (var p in a.Passengers)
            {
                var q = b.Passengers.Single(x => x.Id == p.Id);
                Assert.AreEqual(p.Archetype, q.Archetype); Assert.AreEqual(p.Stop, q.Stop); Assert.AreEqual(p.Mood, q.Mood, 0.001f); Assert.AreEqual(p.OwesFare, q.OwesFare);
            }
        }

        [Test] public void Only_the_host_may_send_a_checkpoint()
        {
            var rig = new Rig(1);
            Assert.AreEqual(ErrorCode.Denied, rig.Clients[0].Send(PlayerId.None, NetMessageKind.HostMirrorCheckpoint, NetChannel.ReliableOrdered, new byte[4]).Code);
            Assert.IsTrue(rig.Host.Send(PlayerId.None, NetMessageKind.HostMirrorCheckpoint, NetChannel.ReliableOrdered, new byte[4]).IsOk);
            Assert.AreEqual(ErrorCode.Denied, rig.Host.Send(PlayerId.None, NetMessageKind.Heartbeat, NetChannel.ReliableOrdered, null).Code);
        }
    }
}
