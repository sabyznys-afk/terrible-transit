using System;
using System.Collections.Generic;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Game;
using TerribleTransit.Sim;
using TerribleTransit.Stations;

namespace TerribleTransit.Game.EditModeTests
{
    /// <summary>
    /// How the city bus handles, measured on the driving model without the engine (Tests/Handling.DotNet runs these too). Every
    /// number here comes out of the model, not off a real bus; the bounds say what the game is meant to feel like.
    /// </summary>
    public class HandlingTests
    {
        const float Dt = 1f / 60f, Limit = 13.9f, Kph50 = 50f / 3.6f;

        /// <summary>A straight road north from the origin, 2 km.</summary>
        sealed class Straight : IRouteSource
        {
            const float Len = 100f;
            public string RouteId => "straight"; public int ChunkCount => 20; public float TotalLengthMeters => 2000f;
            public Result<ChunkInfo> GetChunk(int i) => i >= 0 && i < 20 ? Result<ChunkInfo>.Ok(new ChunkInfo { Index = i, LengthMeters = Len }) : Result<ChunkInfo>.Fail(ErrorCode.NotFound, "chunk");
            public RoutePoint Sample(int c, float t) => new RoutePoint { Position = new Float3(0f, 0f, (c + t) * Len), Tangent = new Float3(0f, 0f, 1f), Up = new Float3(0f, 1f, 0f) };
            public Float3 SampleCenterline(int c, float t) => Sample(c, t).Position;
            public IReadOnlyList<float> StopPositions(int c) => new float[0];
            public Result EnsureLoaded(int c) => Result.Ok; public bool IsLoaded(int c) => true; public void Release(int c) { }
            public Result Validate(List<string> issues) => Result.Ok;
        }

        static DrivingController Car()
        {
            var p = HandlingProfiles.City;
            return new DrivingController(new BusRouteFollower(new Straight(), p.Type, p.Id), p) { ManualAllowed = false };
        }

        // free of the road: an open field, nothing to hit
        static DrivingController Free()
        {
            var car = Car();
            car.Bus.EnableFreeRoam(new RoamWorld(-1000f, 1000f, -1000f, 3000f, null), 7.25f, 1.275f);
            return car;
        }

        static void Tick(DrivingController car, float throttle, float brake = 0f, float steer = 0f) =>
            car.Tick(Dt, new DriverCommand { Input = new DriverInput { Throttle = throttle, Brake = brake, Steer = steer }, Valid = true }, Limit, 1f);

        static float Speed(DrivingController car) => car.Bus.SpeedKph / 3.6f;

        static void UpTo(DrivingController car, float mps)
        {
            for (int i = 0; Speed(car) < mps; i++) { Assert.Less(i, 3600, "never reached " + mps + " m/s"); Tick(car, 1f); }
        }

        /// <summary>Metres to a stand from 50 km/h; the pedal is asked for its position the given seconds after it was reached for.</summary>
        static float Stopping(Func<float, float> brake, BusHandling? handling = null)
        {
            var car = Car();
            UpTo(car, Kph50);
            car.Bus.Handling = handling ?? BusHandling.Sound;
            float from = car.Bus.Position.Z, t = 0f;
            while (Speed(car) > 0.01f) { t += Dt; Assert.Less(t, 30f); Tick(car, 0f, brake(t)); }
            return car.Bus.Position.Z - from;
        }

        static Func<float, float> Keyed(float heldSeconds = 100f)
        {
            var pedal = PedalRamp.Brake();
            return t => pedal.Update(t <= heldSeconds, t);
        }

        [Test] public void Stopping_From_Fifty_A_Stamped_Pedal_A_Held_Key_And_Lifting_Off()
        {
            float stamped = Stopping(t => 1f), keyed = Stopping(Keyed()), lifted = Stopping(t => 0f);
            TestContext.Progress.WriteLine($"MODEL stop from 50 km/h: pedal {stamped:0.0} m, held key {keyed:0.0} m, lifting off {lifted:0.0} m");
            Assert.That(stamped, Is.InRange(18f, 21f), "5 m/s2 from 50 km/h is 19.3 m");
            Assert.That(keyed, Is.InRange(stamped + 1f, stamped + 7f), "the key's pedal takes a moment to go down: still an emergency stop");
            Assert.That(lifted, Is.InRange(44f, 52f), "lifting off is 2 m/s2");
        }

        [Test] public void A_Tapped_Brake_Is_Gentle_And_The_Pedal_Is_In_Proportion()
        {
            var car = Car(); UpTo(car, Kph50);
            var pedal = PedalRamp.Brake();
            float before = Speed(car), hardest = 0f, t = 0f;
            while (t < 0.4f) { t += Dt; float was = Speed(car); Tick(car, 0f, pedal.Update(t <= 0.15f, t)); hardest = Math.Max(hardest, (was - Speed(car)) / Dt); }
            Assert.That(hardest, Is.InRange(1.9f, 2.6f), "a tap slows little more than lifting off");
            Assert.Less(before - Speed(car), 1.1f);
            float half = Stopping(x => 0.5f), full = Stopping(x => 1f), none = Stopping(x => 0f);
            Assert.That(half, Is.InRange(full + 5f, none - 10f), "half a pedal is between lifting off and all of it");
        }

        [Test] public void A_Tapped_Throttle_Creeps_And_A_Held_One_Builds_To_Full()
        {
            var tapped = Car(); var held = Car();
            var tap = PedalRamp.Throttle(); var hold = PedalRamp.Throttle();
            float tapTop = 0f, early = 0f, late = 0f, t = 0f;
            while (t < 3f)
            {
                t += Dt;
                Tick(tapped, tap.Update(t <= 0.2f, t)); tapTop = Math.Max(tapTop, Speed(tapped));
                float was = Speed(held); Tick(held, hold.Update(true, t));
                float accel = (Speed(held) - was) / Dt;
                if (Math.Abs(t - 0.3f) < Dt / 2f) early = accel;
                if (Math.Abs(t - 1.6f) < Dt / 2f) late = accel;
            }
            Assert.That(tapTop, Is.InRange(0.05f, 0.5f), "a tap moves the bus a little");
            Assert.That(early, Is.InRange(0.8f, 1.8f), "gentle at first");
            Assert.Greater(late, HandlingProfiles.City.MaxAccelMps2 * 0.85f, "all of it once the key has been held");
        }

        [Test] public void Pressing_The_Throttle_Again_At_Speed_Never_Slows_The_Bus()
        {
            var car = Car(); UpTo(car, Kph50);
            for (int i = 0; i < 60; i++) Tick(car, 0f);
            var pedal = PedalRamp.Throttle();
            float t = 0f, from = Speed(car), least = from;
            while (t < 2f) { t += Dt; Tick(car, pedal.Update(true, t)); least = Math.Min(least, Speed(car)); }
            Assert.GreaterOrEqual(least, from - 0.01f);
            Assert.Greater(Speed(car), from + 1f, "and then it picks up");
        }

        [Test] public void A_Pedal_Read_Only_Every_Other_Physics_Step_Still_Never_Slows_The_Bus()
        {
            var car = Car(); UpTo(car, Kph50);
            float level = 0.05f;
            Tick(car, level);                       // the pedal has come up from all the way down
            float from = Speed(car), least = from;
            for (int i = 0; i < 60; i++) { if (i % 2 == 0) level += 0.02f; Tick(car, level); least = Math.Min(least, Speed(car)); }
            Assert.GreaterOrEqual(least, from - 0.01f);
        }

        [Test] public void A_Pedal_Travels_Down_Comes_Up_At_Once_And_Reads_The_Same_Twice()
        {
            var p = PedalRamp.Throttle();
            Assert.AreEqual(0f, p.Update(false, 0f));
            float t = 0f, was = 0f;
            for (int i = 0; i < 90; i++) { t += Dt; float now = p.Update(true, t); Assert.GreaterOrEqual(now, was); was = now; Assert.AreEqual(now, p.Update(true, t)); }
            Assert.AreEqual(1f, was, 1e-3f);
            for (int i = 0; i < 12; i++) { t += Dt; was = p.Update(false, t); }
            Assert.AreEqual(0f, was);
            Assert.AreEqual(PedalRamp.FirstTouch, p.Update(true, t + 30f), 1e-4f, "after a long silence it starts from the top");
        }

        // the bus driven round at full lock and a crawl: the radius of the middle of the bus
        static float Radius(DrivingController car, float mps)
        {
            var bus = car.Bus;
            bus.AutoSteer = false; bus.SteerCommand = 1f;
            for (int i = 0; i < 420; i++) { bus.TargetSpeedMps = mps; bus.Step(Dt); }
            float minX = float.MaxValue, maxX = float.MinValue, turned = 0f, yaw = bus.YawDegrees;
            for (int i = 0; turned < 360f; i++)
            {
                Assert.Less(i, 60 * 400);
                bus.TargetSpeedMps = mps; bus.Step(Dt);
                float d = (bus.YawDegrees - yaw + 540f) % 360f - 180f; yaw = bus.YawDegrees; turned += Math.Abs(d);
                Assert.GreaterOrEqual(d, 0f, "wheel right turns right");
                minX = Math.Min(minX, bus.Position.X); maxX = Math.Max(maxX, bus.Position.X);
            }
            return (maxX - minX) / 2f;
        }

        [Test] public void The_Turning_Circle_Is_That_Of_A_Long_Bus()
        {
            var car = Free();
            float radius = Radius(car, 1.5f), lock_ = car.Bus.SteerAngleRad, wheelbase = car.Bus.WheelbaseM;
            float rear = wheelbase / (float)Math.Tan(lock_), pivot = car.Bus.RearAxleM;           // the rear axle, behind the middle
            float nose = (float)Math.Sqrt((rear + 1.275f) * (rear + 1.275f) + (pivot + 7.25f) * (pivot + 7.25f));
            TestContext.Progress.WriteLine($"MODEL turning radius at 1.5 m/s: middle {radius:0.0} m, outer front corner {nose:0.0} m");
            Assert.AreEqual(Math.Sqrt(rear * rear + pivot * pivot), radius, 0.3f, "the model's geometry: wheelbase over the tangent of the lock, about the pivot");
            Assert.That(radius, Is.InRange(11f, 15f));
            Assert.Greater(nose, radius + 2f, "the nose swings wide");
        }

        [Test] public void Worn_Tyres_Run_Wide_At_Speed()
        {
            var sound = Free(); var worn = Free();
            worn.Bus.Handling = new BusHandling { Power = 1f, Brakes = 1f, Grip = 0.6f, Damping = 1f };
            float a = Radius(sound, 12f), b = Radius(worn, 12f);
            Assert.Greater(b, a * 1.25f);
        }

        [Test] public void Worn_Tyres_Stop_Later_And_Weak_Brakes_Later_Still()
        {
            float sound = Stopping(t => 1f);
            var worn = BusHandling.Sound; worn.Grip = 0.6f;
            var weak = BusHandling.Sound; weak.Brakes = 0.5f;
            Assert.Greater(Stopping(t => 1f, worn), sound * 1.4f);
            Assert.Greater(Stopping(t => 1f, weak), sound * 1.7f);
        }

        [Test] public void A_Pulling_Wheel_Drifts_The_Bus_With_The_Wheel_Straight()
        {
            var car = Free(); car.Bus.Handling = new BusHandling { Power = 1f, Brakes = 1f, Grip = 1f, Damping = 1f, SteerPullDeg = 1.6f };
            for (int i = 0; i < 600; i++) Tick(car, 0.4f);
            Assert.Greater(car.Bus.Position.X, 2f, "positive pull goes right");
        }

        [Test] public void Holding_The_Brake_At_A_Stand_Backs_Up_And_The_Wheel_Works_The_Other_Way_Round()
        {
            var car = Free();
            var pedal = PedalRamp.Brake();
            float t = 0f, fastest = 0f, startedAt = -1f, pushedRight = 0f;
            while (t < 4f)
            {
                t += Dt; Tick(car, 0f, pedal.Update(true, t), 1f);
                if (car.Bus.Reversing && startedAt < 0f) startedAt = t;
                fastest = Math.Min(fastest, car.Bus.SignedSpeedMps);
                pushedRight = Math.Max(pushedRight, car.Bus.LocalAcceleration.X);
            }
            Assert.That(startedAt, Is.InRange(0.6f, 1.6f), "not at once, not for ever");
            Assert.AreEqual(-BusRouteFollower.ReverseSpeedMps, fastest, 0.05f);
            Assert.Less(car.Bus.Position.Z, -4f, "it went back");
            float tailX = car.Bus.Position.X - 7.25f * (float)Math.Sin(car.Bus.YawDegrees * Math.PI / 180.0);
            Assert.Greater(tailX, 0.5f, "wheel right, the tail goes right");
            Assert.That(car.Bus.YawDegrees, Is.InRange(-90f, -5f), "and the nose goes left");
            Assert.Greater(pushedRight, 0.1f, "the turn's centre is to the right, backing up as much as driving on");
            while (Speed(car) > 0.01f) Tick(car, 0f);
            float z = car.Bus.Position.Z;
            for (int i = 0; i < 90; i++) Tick(car, 1f);
            Assert.Greater(car.Bus.Position.Z, z, "the throttle drives forward again");
        }

        [Test] public void The_Body_Dives_Squats_And_Leans_Out_Of_The_Corner()
        {
            var car = Car(); var body = new BusSuspension();
            float squat = 0f, dive = 0f;
            void Ride() => body.Step(Dt, car.Bus.LocalAcceleration.Z, car.Bus.LocalAcceleration.X);
            for (int i = 0; i < 180; i++) { Tick(car, 1f); Ride(); squat = Math.Min(squat, body.Pitch); }
            UpTo(car, 12f);
            for (int i = 0; i < 90; i++) { Tick(car, 0f, 1f); Ride(); dive = Math.Max(dive, body.Pitch); }
            Assert.Less(squat, -0.7f, "tail down while pulling away");
            Assert.Greater(dive, 1.5f, "nose down under the brake");
            var right = Free(); body.Reset(); car = right;
            for (int i = 0; i < 240; i++) { Tick(right, 0.3f, 0f, 1f); Ride(); }
            Assert.Greater(body.Roll, 0.5f, "a right turn lifts the right side: the body leans out to the left");
        }

        static (float peak, float settled) Kick(float damper)
        {
            var body = new BusSuspension { Damper = damper };
            for (int i = 0; i < 120; i++) body.Step(Dt, -5f, 0f);
            float peak = 0f, settled = 0f;
            for (int i = 0; i < 600; i++)
            {
                body.Step(Dt, 0f, 0f);
                peak = Math.Max(peak, -body.Pitch);
                if (Math.Abs(body.Pitch) > 0.1f) settled = i * Dt;
            }
            return (peak, settled);
        }

        [Test] public void Worn_Dampers_Keep_The_Body_Rocking()
        {
            var sound = Kick(1f); var gone = Kick(0.2f);
            Assert.Greater(gone.peak, sound.peak * 2f, "it swings back much further");
            Assert.Greater(gone.settled, sound.settled * 2f, "and for much longer");

            var good = new BusSuspension { Speed = 10f }; var bad = new BusSuspension { Speed = 10f, Damper = 0.5f };
            float goodMost = 0f, badMost = 0f;
            for (int i = 0; i < 600; i++)
            {
                good.Tick(Dt); good.Step(Dt, 0f, 0f); goodMost = Math.Max(goodMost, Math.Abs(good.Pitch));
                bad.Tick(Dt); bad.Step(Dt, 0f, 0f); badMost = Math.Max(badMost, Math.Abs(bad.Pitch));
            }
            Assert.AreEqual(0f, goodMost, 1e-4f, "a sound bus rides level");
            Assert.That(badMost, Is.InRange(0.2f, 1.5f), "a worn one picks up the road");
        }

        [Test] public void Indicators_Come_On_For_A_Turn_Not_For_A_Bend_And_Stop_After_It()
        {
            var signal = new TurnSignal();
            void Run(float seconds, float deg) { for (float t = 0f; t < seconds; t += Dt) signal.Step(Dt, deg); }
            Run(2f, 8f); Assert.AreEqual(0, signal.Side, "a road bend");
            signal.Step(Dt, 15f); Assert.AreEqual(1, signal.Side); Assert.IsTrue(signal.Lit, "lit at once");
            int flashes = 0; bool was = signal.Lit;
            for (float t = 0f; t < 2f; t += Dt) { signal.Step(Dt, 15f); if (signal.Lit && !was) flashes++; was = signal.Lit; }
            Assert.That(flashes, Is.InRange(2, 4));
            Run(0.5f, 0f); Assert.AreEqual(1, signal.Side, "still on just after");
            Run(0.6f, 0f); Assert.AreEqual(0, signal.Side); Assert.IsFalse(signal.Lit);
            signal.Step(Dt, -20f); Assert.AreEqual(-1, signal.Side);
            signal.Step(Dt, 20f); Assert.AreEqual(1, signal.Side, "straight over to the other side");
        }

        [Test] public void Wipers_Sweep_In_Rain_And_Park_When_It_Stops()
        {
            var w = new WiperMotion();
            w.Step(Dt, 0f); Assert.IsFalse(w.Moving);
            float most = 0f;
            for (int i = 0; i < 120; i++) { w.Step(Dt, 1f); most = Math.Max(most, w.AngleDeg); }
            Assert.Greater(most, WiperMotion.SweepDeg - 3f);
            for (int i = 0; i < 180 && w.Moving; i++) w.Step(Dt, 0f);
            Assert.IsFalse(w.Moving); Assert.AreEqual(0f, w.AngleDeg, 1e-3f);
        }
    }
}
