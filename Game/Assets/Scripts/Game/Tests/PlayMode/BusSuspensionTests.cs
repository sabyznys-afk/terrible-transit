using NUnit.Framework;
using UnityEngine;

namespace TerribleTransit.Game.PlayModeTests
{
    /// <summary>The body spring of the bus: right direction, comfortable limits, settles, stable at any frame rate.</summary>
    public sealed class BusSuspensionTests
    {
        static void Run(BusSuspension s, float seconds, float longAccel, float lateral, float dt = 0.02f) { for (float t = 0; t < seconds; t += dt) s.Step(dt, longAccel, lateral); }

        [Test] public void Braking_Dips_The_Nose_Acceleration_Squats_And_It_Settles_Back()
        {
            var s = new BusSuspension(); Run(s, 3f, -5f, 0f);
            Assert.Greater(s.Pitch, 1.8f, "nose down under a 5 m/s2 brake"); Assert.LessOrEqual(s.Pitch, BusSuspension.MaxPitch * 1.15f, "limited, one small overshoot at most");
            Run(s, 4f, 0f, 0f); Assert.AreEqual(0f, s.Pitch, 0.05f, "back on level"); 
            Run(s, 3f, 3f, 0f); Assert.Less(s.Pitch, -1f, "tail squats while accelerating");
        }

        [Test] public void A_Right_Turn_Leans_The_Body_Outward_To_The_Left_And_Left_Turn_The_Other_Way()
        {
            var s = new BusSuspension(); Run(s, 3f, 0f, 3f); float right = s.Roll;
            Assert.Greater(right, 1f, "right turn: the right side rises, the body leans outward (positive roll lifts +x)"); Assert.LessOrEqual(right, BusSuspension.MaxRoll * 1.15f);
            var l = new BusSuspension(); Run(l, 3f, 0f, -3f); Assert.AreEqual(-right, l.Roll, 0.05f, "mirror image");
        }

        [Test] public void The_Spring_Overshoots_Once_Not_Forever_And_Is_Stable_At_Low_Frame_Rates()
        {
            var s = new BusSuspension(); float peak = 0f, last = 0f; int crossings = 0;
            for (float t = 0; t < 6f; t += 0.02f) { s.Step(0.02f, t < 1f ? -5f : 0f, 0f); peak = Mathf.Max(peak, s.Pitch); if (last > 0.05f && s.Pitch < -0.05f) crossings++; last = s.Pitch; }
            Assert.LessOrEqual(crossings, 1, "damped"); Assert.Less(Mathf.Abs(s.Pitch), 0.1f);
            var slow = new BusSuspension(); for (int i = 0; i < 60; i++) slow.Step(0.25f, -5f, 3f);        // 4 fps
            Assert.IsFalse(float.IsNaN(slow.Pitch) || Mathf.Abs(slow.Pitch) > 4f, "no blow-up at a bad frame rate");
        }

        [Test] public void Bad_Input_And_A_Steady_Camera_Setting_Are_Handled()
        {
            var s = new BusSuspension(); s.Step(0.02f, float.NaN, float.PositiveInfinity); Assert.IsFalse(float.IsNaN(s.Pitch) || float.IsNaN(s.Roll));
            var calm = new BusSuspension { Scale = 0.35f }; var full = new BusSuspension(); Run(calm, 3f, -5f, 3f); Run(full, 3f, -5f, 3f);
            Assert.Less(Mathf.Abs(calm.Pitch), Mathf.Abs(full.Pitch) * 0.5f, "the steady-camera option cuts the motion");
        }
    }
}
