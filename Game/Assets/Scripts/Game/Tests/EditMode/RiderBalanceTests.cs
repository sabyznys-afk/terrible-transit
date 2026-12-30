using NUnit.Framework;
using TerribleTransit.Sim;
using TerribleTransit.Stations;
using UnityEngine;

namespace TerribleTransit.Game.EditModeTests
{
    /// <summary>How riders keep their feet (DR-0032): the pure part.</summary>
    public class RiderBalanceTests
    {
        const float Dt = 0.02f, Delay = 0.15f;
        /// <summary>The frailest and the steadiest rider (PassengerCrowd.Rider.Brace).</summary>
        const float Frail = 0.71f, Steady = 1.42f;

        static int Falls(float brace, RiderPosture posture, RiderSupport support, Vector2 accel, float seconds = 2f)
        {
            var b = new RiderBalance(); int falls = 0;
            for (float t = 0; t < seconds; t += Dt) if (b.Step(Dt, accel, posture, support, brace, Delay) == BalanceOutcome.Fall) falls++;
            return falls;
        }

        static Vector2 Braking(float mps2) => new Vector2(0f, -mps2);
        static Vector2 RightBend(float mps2) => new Vector2(mps2, 0f);

        [Test] public void Careful_Driving_Drops_Nobody()
        {
            foreach (float brace in new[] { Frail, 1f, Steady })
                foreach (var posture in new[] { RiderPosture.Standing, RiderPosture.Walking, RiderPosture.Seated })
                {
                    Assert.AreEqual(0, Falls(brace, posture, RiderSupport.None, Braking(DrivingController.LiftOffMps2)), $"lifting off, {brace} {posture}");
                    Assert.AreEqual(0, Falls(brace, posture, RiderSupport.None, RightBend(2.5f)), $"a normal corner, {brace} {posture}");
                }
        }

        [Test] public void An_Emergency_Stop_Drops_Somebody_Standing_Free_But_Not_Somebody_Holding_On()
        {
            float brake = HandlingProfiles.City.MaxBrakeMps2;
            Assert.Greater(Falls(1f, RiderPosture.Standing, RiderSupport.None, Braking(brake)), 0, "standing free");
            Assert.Greater(Falls(1f, RiderPosture.Walking, RiderSupport.None, Braking(brake)), 0, "walking");
            Assert.AreEqual(0, Falls(1f, RiderPosture.Standing, RiderSupport.Pole, Braking(brake)), "at a pole");
            Assert.AreEqual(0, Falls(1f, RiderPosture.Standing, RiderSupport.Rail, Braking(brake)), "at a rail");
            Assert.AreEqual(0, Falls(Frail, RiderPosture.Seated, RiderSupport.Seat, Braking(9f)), "a seat keeps anybody");
        }

        [Test] public void A_Limit_Corner_Does_The_Same()
        {
            float corner = HandlingProfiles.City.MaxLatAccelMps2;
            Assert.Greater(Falls(1f, RiderPosture.Standing, RiderSupport.None, RightBend(corner)), 0);
            Assert.AreEqual(0, Falls(1f, RiderPosture.Standing, RiderSupport.Pole, RightBend(corner)));
            Assert.AreEqual(0, Falls(1f, RiderPosture.Seated, RiderSupport.Seat, RightBend(corner)));
        }

        [Test] public void A_Jolt_Shorter_Than_The_Reaction_Delay_Drops_Nobody()
        {
            var b = new RiderBalance();
            for (int i = 0; i < 5; i++) Assert.AreNotEqual(BalanceOutcome.Fall, b.Step(Dt, Braking(8f), RiderPosture.Standing, RiderSupport.None, 1f, Delay));
            Assert.Greater(b.Slip.y, 0f, "the body has kept some of the speed the bus lost");
            b.Step(Dt, Vector2.zero, RiderPosture.Standing, RiderSupport.None, 1f, Delay);
            Assert.AreEqual(Vector2.zero, b.Slip);
        }

        [Test] public void The_Body_Leans_Against_The_Bus_Swings_A_Little_Past_And_Comes_Back()
        {
            var b = new RiderBalance(); float most = 0f;
            for (float t = 0; t < 1.5f; t += Dt) { b.Step(Dt, Braking(3f), RiderPosture.Standing, RiderSupport.None, 1f, Delay); most = Mathf.Max(most, b.Lean.x); }
            float rest = 3f * RiderBalance.StandingDegrees;
            Assert.AreEqual(rest, b.Lean.x, 0.1f, "braking tips forward");
            Assert.Greater(most, rest + 0.05f, "a pendulum, not a slider");
            Assert.LessOrEqual(most, RiderBalance.StandingMax + 1e-3f);
            for (float t = 0; t < 1.5f; t += Dt) b.Step(Dt, Vector2.zero, RiderPosture.Standing, RiderSupport.None, 1f, Delay);
            Assert.AreEqual(0f, b.Lean.magnitude, 0.1f, "upright again");
            for (float t = 0; t < 1f; t += Dt) b.Step(Dt, RightBend(3f), RiderPosture.Standing, RiderSupport.None, 1f, Delay);
            Assert.Greater(b.Lean.y, 1f, "a right-hand bend tips to the left");
        }

        [Test] public void A_Seated_Rider_Leans_With_The_Upper_Body()
        {
            var b = new RiderBalance();
            for (float t = 0; t < 2f; t += Dt) Assert.AreEqual(BalanceOutcome.Steady, b.Step(Dt, RightBend(4.5f), RiderPosture.Seated, RiderSupport.Seat, 1f, Delay));
            Assert.That(b.Lean.y, Is.InRange(3f, RiderBalance.SeatedMax));
        }

        [Test] public void The_Acceleration_Depends_On_Where_One_Is_In_The_Bus()
        {
            var turning = new BusMotion { Ax = 2f, Az = -1f, YawRate = 0.5f, YawAccel = 0.4f };
            var p = turning.At(1f, 6f);
            Assert.AreEqual(2f + 0.4f * 6f - 0.25f * 1f, p.x, 1e-4f);
            Assert.AreEqual(-1f - 0.4f * 1f - 0.25f * 6f, p.y, 1e-4f);
            Assert.AreEqual(new Vector2(2f, -1f), turning.At(0f, 0f));
        }

        static Quaternion Yaw(float rad) => new Quaternion(0f, Mathf.Sin(rad * 0.5f), 0f, Mathf.Cos(rad * 0.5f));

        [Test] public void The_Motion_Is_Read_Off_The_Pose_With_The_Right_Sign_In_Reverse_Too()
        {
            foreach (float direction in new[] { 1f, -1f })
            {
                var tracker = new BusMotionTracker(); float z = 0f, v = 8f * direction;
                for (int i = 0; i < 100; i++) { z += v * Dt; tracker.Step(new Vector3(0f, 0f, z), Quaternion.identity, Dt); }
                Assert.AreEqual(0f, tracker.Motion.Az, 0.1f, "steady speed");
                Assert.AreEqual(v, tracker.ForwardSpeed, 0.1f);
                for (int i = 0; i < 50; i++) { v -= direction * 5f * Dt; z += v * Dt; tracker.Step(new Vector3(0f, 0f, z), Quaternion.identity, Dt); }
                Assert.AreEqual(-5f * direction, tracker.Motion.Az, 0.4f, "braking, driving " + direction);
            }
        }

        [Test] public void A_Turn_Is_Felt_Sideways_And_A_Jump_Is_Not_Felt_At_All()
        {
            var tracker = new BusMotionTracker(); float yaw = 0f, x = 0f, z = 0f; const float speed = 10f, rate = 0.3f;
            for (int i = 0; i < 150; i++)
            {
                yaw += rate * Dt; x += Mathf.Sin(yaw) * speed * Dt; z += Mathf.Cos(yaw) * speed * Dt;
                tracker.Step(new Vector3(x, 0f, z), Yaw(yaw), Dt);
            }
            Assert.AreEqual(speed * rate, tracker.Motion.Ax, 0.3f, "turning right accelerates to the right");
            Assert.AreEqual(rate, tracker.Motion.YawRate, 0.02f);
            tracker.Step(new Vector3(x + 200f, 0f, z), Yaw(yaw), Dt);
            Assert.AreEqual(0f, tracker.Motion.Ax, 1e-4f); Assert.AreEqual(0f, tracker.Motion.Az, 1e-4f);
            for (int i = 0; i < 20; i++) tracker.Step(new Vector3(x + 200f, 0f, z), Yaw(yaw), Dt);
            Assert.AreEqual(0f, tracker.Motion.Az, 0.05f, "standing where it was put");
        }
    }
}
