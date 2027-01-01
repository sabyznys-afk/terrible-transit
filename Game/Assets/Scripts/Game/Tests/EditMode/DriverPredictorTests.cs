using System;
using System.Collections.Generic;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Game;
using TerribleTransit.Sim;
using TerribleTransit.Stations;

namespace TerribleTransit.Game.EditModeTests
{
    /// <summary>A04: a client driver's predicted bus against the host's, over a simulated link with delay.</summary>
    public class DriverPredictorTests
    {
        const float Dt = 1f / 60f, Limit = 13.9f;

        /// <summary>A long left-hand arc of 200 m radius in ten chunks.</summary>
        sealed class Arc : IRouteSource
        {
            const float R = 200f, Len = 100f;
            public string RouteId => "arc"; public int ChunkCount => 10; public float TotalLengthMeters => 1000f;
            public Result<ChunkInfo> GetChunk(int i) => i >= 0 && i < 10 ? Result<ChunkInfo>.Ok(new ChunkInfo { Index = i, LengthMeters = Len }) : Result<ChunkInfo>.Fail(ErrorCode.NotFound, "chunk");
            public RoutePoint Sample(int c, float t)
            {
                double a = (c + t) * Len / R;
                return new RoutePoint { Position = new Float3((float)(R * (1 - Math.Cos(a))), 0f, (float)(R * Math.Sin(a))), Tangent = new Float3((float)Math.Sin(a), 0f, (float)Math.Cos(a)), Up = new Float3(0f, 1f, 0f), Curvature = 1f / R };
            }
            public Float3 SampleCenterline(int c, float t) => Sample(c, t).Position;
            public IReadOnlyList<float> StopPositions(int c) => new float[0];
            public Result EnsureLoaded(int c) => Result.Ok; public bool IsLoaded(int c) => true; public void Release(int c) { }
            public Result Validate(List<string> issues) => Result.Ok;
        }

        sealed class Pedals : IInputService, IAxisInputSource
        {
            public float Throttle, Brake, Steer;
            public float Axis(string action, PlayerId p) => action == DriverActions.Throttle ? Throttle : action == DriverActions.Brake ? Brake : action == DriverActions.Steer ? Steer : 0f;
            public bool Pressed(string action, PlayerId p) => Axis(action, p) > 0.5f;
            public string GlyphFor(string action) => action;
        }

        sealed class Seat : IStation
        {
            public StationId Id => StationId.Driver; public bool IsManned => true; public PlayerId Operator { get; set; } public float Efficiency => 1f;
            public Result SetOperator(PlayerId player) { Operator = player; return Result.Ok; }
            public void SetOperator(ulong playerId) => Operator = new PlayerId(playerId);
            public event Action<StationId, PlayerId, PlayerId> OperatorChanged { add { } remove { } }
        }

        static DrivingController NewController()
        {
            var bus = new BusRouteFollower(new Arc(), HandlingProfiles.City.Type, HandlingProfiles.City.Id) { AssistLevel = 0.8f };
            return new DrivingController(bus, HandlingProfiles.City) { ManualAllowed = false };
        }

        /// <summary>The host as CrewLink and BusDriveBehaviour run it: the real input adapter, then one controller tick.</summary>
        sealed class Host
        {
            public readonly DrivingController Car = NewController();
            public readonly Pedals Pedals = new Pedals();
            readonly DriverInputAdapter _adapter; DriverCommand _cmd;
            public uint Sequence; public float Held;

            public Host()
            {
                var me = new PlayerId(2);
                _adapter = new DriverInputAdapter(Pedals, me, new Seat { Operator = me }, i => _cmd = new DriverCommand { Input = i, Valid = true });
            }

            public void Hear(uint sequence, float throttle, float brake, float steer) { Sequence = sequence; Held = 0f; Pedals.Throttle = throttle; Pedals.Brake = brake; Pedals.Steer = steer; }
            public void Step() { _adapter.Update(Dt); Car.Tick(Dt, _cmd, Limit, 1f); Held += Dt; }

            public DriverAck Ack() => new DriverAck
            {
                Sequence = Sequence, HeldSeconds = Held, Power = Car.Power, SteerBias = Car.SteerBias,
                BrakeFactor = Car.Bus.MaxBrakeMps2 / HandlingProfiles.City.MaxBrakeMps2, Bus = Car.Bus.Capture(),
                GearBox = (byte)(Car.IsManual ? Car.Gear + 2 : 0), Handling = Car.Bus.Handling
            };
        }

        static float Apart(Float3 a, Float3 b) => (float)Math.Sqrt((a - b).SqrMagnitude);

        struct Result_ { public float WorstMetres, WorstUnpredicted, LargestJump; }

        // the client is Delay steps ahead of the host: its state at step k is the host's at step k + Delay
        static Result_ Run(int delay, int steps, Func<int, (float, float, float)> pedals, Action<int, Host> disturb = null, int settleFrom = 0)
        {
            var host = new Host();
            var client = new DriverPredictor(NewController(), HandlingProfiles.City, Limit);
            client.Reconcile(host.Ack());
            var inputs = new Queue<(int, uint, float, float, float)>(); var acks = new Queue<(int, DriverAck)>();
            var clientAt = new List<Float3>(); var hostAt = new List<Float3>(); var drawn = new List<Float3>();
            uint seq = 0;
            for (int k = 0; k < steps + delay; k++)
            {
                if (k % 2 == 0) { var (t, b, s) = pedals(k); seq++; client.Sent(seq, t, b, s); inputs.Enqueue((k + delay, seq, t, b, s)); }
                while (acks.Count > 0 && acks.Peek().Item1 <= k) client.Reconcile(acks.Dequeue().Item2);
                client.Advance(Dt);
                clientAt.Add(client.Bus.Position); drawn.Add(client.Position(1f));
                while (inputs.Count > 0 && inputs.Peek().Item1 <= k) { var i = inputs.Dequeue(); host.Hear(i.Item2, i.Item3, i.Item4, i.Item5); }
                disturb?.Invoke(k, host);
                host.Step(); hostAt.Add(host.Car.Bus.Position);
                if (k % 3 == 0 && k >= delay) acks.Enqueue((k + delay, host.Ack()));
            }
            var r = new Result_();
            for (int k = Math.Max(settleFrom, 0); k < steps; k++)
            {
                r.WorstMetres = Math.Max(r.WorstMetres, Apart(clientAt[k], hostAt[k + delay]));
                r.WorstUnpredicted = Math.Max(r.WorstUnpredicted, Apart(hostAt[k], hostAt[k + delay]));
                if (k > 0) r.LargestJump = Math.Max(r.LargestJump, Apart(drawn[k], drawn[k - 1]));
            }
            return r;
        }

        static (float, float, float) Weave(int k) => (k < 600 ? 0.6f : 0f, k >= 600 && k < 700 ? 0.8f : 0f, (float)Math.Sin(k / 45.0) * 0.5f);

        [Test] public void A_Host_In_Neutral_Keeps_The_Predicted_Bus_Standing()
        {
            var host = new Host(); host.Car.ManualAllowed = true; host.Car.SetManual(true);
            var client = new DriverPredictor(NewController(), HandlingProfiles.City, Limit);
            for (int i = 0; i < 180; i++)
            {
                client.Sent((uint)i, 1f, 0f, 0f); client.Advance(Dt);
                host.Hear((uint)i, 1f, 0f, 0f); host.Step();
                if (i % 6 == 0) Assert.IsTrue(DriverAck.TryDecode(host.Ack().Encode(), out var ack) && client.Reconcile(ack));
            }
            Assert.AreEqual(0f, client.Bus.SpeedKph, 0.5f, "no drive in neutral, on either side");
        }

        [Test] public void The_Client_Drives_What_The_Host_Will_Drive()
        {
            var r = Run(delay: 9, steps: 900, pedals: Weave);        // 150 ms each way
            Assert.Greater(r.WorstUnpredicted, 2f, "the delay alone is metres of bus");
            Assert.Less(r.WorstMetres, 0.3f);
        }

        [Test] public void What_Only_The_Host_Knows_Is_Taken_Over_Without_A_Jump()
        {
            // the engine fails on the host at step 300: the client learns of it a delay later
            var r = Run(delay: 9, steps: 900, pedals: Weave, disturb: (k, h) => { if (k == 300) h.Car.Power = 0.5f; }, settleFrom: 400);
            Assert.Less(r.WorstMetres, 0.3f, "the same bus again");
            var whole = Run(delay: 9, steps: 900, pedals: Weave, disturb: (k, h) => { if (k == 300) h.Car.Power = 0.5f; });
            Assert.Less(whole.LargestJump, 0.6f, "the drawn bus is eased over, not moved at once");
        }

        [Test] public void A_Damaged_Bus_Driven_By_Keys_Is_Predicted_Too()
        {
            var throttle = PedalRamp.Throttle(); var brake = PedalRamp.Brake();
            var damaged = new BusHandling { Power = 0.85f, Brakes = 0.6f, SteerPullDeg = 1.4f, Grip = 0.8f, Damping = 0.5f };
            // held, tapped, let go and braked, as keys do it; the pedals' dead zone comes off again in the adapter
            (float, float, float) Keys(int k)
            {
                float t = k * Dt, gas = throttle.Update(k < 300 || (k >= 360 && k % 40 < 10) || (k >= 480 && k < 600), t);
                float stop = brake.Update(k >= 600 && k < 700, t);
                return (gas > 0f ? 0.15f + 0.85f * gas : 0f, stop > 0f ? 0.15f + 0.85f * stop : 0f, 0f);
            }
            var r = Run(delay: 9, steps: 900, pedals: Keys, disturb: (k, h) => h.Car.Bus.Handling = damaged, settleFrom: 120);
            Assert.Greater(r.WorstUnpredicted, 1f);
            Assert.Less(r.WorstMetres, 0.3f);
        }

        [Test] public void Nothing_Is_Predicted_Before_The_Host_Was_Heard_And_Old_Words_Are_Refused()
        {
            var client = new DriverPredictor(NewController(), HandlingProfiles.City, Limit);
            client.Sent(1, 1f, 0f, 0f);
            var start = client.Bus.Position;
            for (int i = 0; i < 60; i++) client.Advance(Dt);
            Assert.IsFalse(client.Ready); Assert.AreEqual(0f, Apart(start, client.Bus.Position));
            var host = new Host(); host.Hear(5, 0f, 0f, 0f);
            Assert.IsTrue(client.Reconcile(host.Ack()));
            host.Hear(4, 0f, 0f, 0f);
            Assert.IsFalse(client.Reconcile(host.Ack()));
            var wrong = host.Ack(); wrong.Sequence = 9; wrong.Bus.Chunk = 99;
            Assert.IsFalse(client.Reconcile(wrong), "a chunk this route does not have");
            wrong = host.Ack(); wrong.Sequence = 9; wrong.Bus.Free = true;
            Assert.IsFalse(client.Reconcile(wrong), "free driving on a bus that follows a route");
        }

        [Test] public void A_Silent_Host_Does_Not_Grow_The_History()
        {
            var client = new DriverPredictor(NewController(), HandlingProfiles.City, Limit);
            client.Reconcile(new Host().Ack());
            for (int i = 0; i < 1000; i++) client.Advance(Dt);
            Assert.AreEqual(DriverPredictor.HistoryLimit, client.Pending);
        }

        [Test] public void The_Ack_Arrives_As_Sent_And_Damage_Is_Refused()
        {
            var host = new Host(); host.Hear(77, 1f, 0f, 0.3f);
            for (int i = 0; i < 200; i++) host.Step();
            host.Car.Power = 0.5f; host.Car.SteerBias = -0.08f;
            var sent = host.Ack(); sent.Hold = true;
            var bytes = sent.Encode();
            Assert.LessOrEqual(bytes.Length, NetExtras.BodyLimit);
            Assert.IsTrue(DriverAck.TryDecode(bytes, out var got));
            CollectionAssert.AreEqual(bytes, got.Encode());
            Assert.AreEqual(77u, got.Sequence); Assert.IsTrue(got.Hold); Assert.AreEqual(sent.Bus.DistInChunk, got.Bus.DistInChunk);
            for (int n = 0; n < bytes.Length; n++) { var cut = new byte[n]; Array.Copy(bytes, cut, n); Assert.IsFalse(DriverAck.TryDecode(cut, out _), "cut at " + n); }
            var bad = sent; bad.Power = 3f; Assert.IsFalse(DriverAck.TryDecode(bad.Encode(), out _));
            bad = sent; bad.Bus.Speed = float.PositiveInfinity; Assert.IsFalse(DriverAck.TryDecode(bad.Encode(), out _));
            var hurt = sent; hurt.Handling = new BusHandling { Power = 0.5f, Brakes = 0.4f, SteerPullDeg = -1.6f, Grip = 0.76f, Damping = 0.3f };
            Assert.IsTrue(DriverAck.TryDecode(hurt.Encode(), out var back));
            Assert.AreEqual(hurt.Handling, back.Handling);
            bad = sent; bad.Handling = new BusHandling { Grip = 2f }; Assert.IsFalse(DriverAck.TryDecode(bad.Encode(), out _));
        }
    }
}
