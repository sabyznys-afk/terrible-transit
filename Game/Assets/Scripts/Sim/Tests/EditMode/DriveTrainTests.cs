using System;
using System.Collections.Generic;
using NUnit.Framework;
using TerribleTransit.Contracts;

namespace TerribleTransit.Sim.Tests
{
    /// <summary>Gearbox model (SIMULATED, tuning values are assumptions): see Documentation/GEARBOX.md.</summary>
    public class DriveTrainTests
    {
        const float Dt = 1f / 60f;
        static readonly BusType[] Types = { BusType.Minibus, BusType.CityBus, BusType.RegionalCoach, BusType.HighwayCoach, BusType.PartyBus };

        static TransmissionSpec ManualSpec() { var s = new TransmissionSpec(); s.Mode = TransmissionMode.Manual; return s; }
        static DriveTrain NewManual() => new DriveTrain(ManualSpec());
        static DriveTrainInput In(float thr = 0f, float v = 0f, float clutch = 0f, bool up = false, bool down = false) => new DriveTrainInput { Throttle01 = thr, WheelSpeedMps = v, ClutchPedal01 = clutch, ShiftUp = up, ShiftDown = down };
        static void Run(DriveTrain d, float seconds, DriveTrainInput i) { int n = (int)(seconds * 60f); for (int k = 0; k < n; k++) d.Update(Dt, i); }
        /// <summary>Clutch fully in, shift pulse, wait for the synchro, ending with the clutch still pressed.</summary>
        static void Shift(DriveTrain d, bool up, float v, float thr = 0f) { Run(d, 0.4f, In(thr, v, 1f)); d.Update(Dt, In(thr, v, 1f, up, !up)); Run(d, 0.5f, In(thr, v, 1f)); }

        // ---------------------------------------------------------------- data
        [Test] public void Every_Profile_Has_Valid_Transmission_Data_And_Defaults_To_Automatic()
        {
            var ids = new HashSet<string>();
            foreach (var t in Types)
            {
                var p = HandlingProfiles.For(t); Assert.IsNotNull(p.Transmission, p.Id); Assert.IsTrue(p.Transmission.IsValid(out var why), p.Id + ": " + why); ids.Add(p.Id);
                Assert.AreEqual(TransmissionMode.Automatic, p.Transmission.Mode, p.Id + " ships automatic: nothing changes unless a bus is set to manual");
                Assert.GreaterOrEqual(p.Transmission.GearCount, 5, p.Id); Assert.GreaterOrEqual(p.MaxSpeedMps, 1f);
                var d = new DriveTrain(p.Transmission); Assert.Greater(d.WheelRpm(p.Transmission.GearCount, p.MaxSpeedMps), 0f); Assert.LessOrEqual(d.WheelRpm(p.Transmission.GearCount, p.MaxSpeedMps), p.Transmission.RedlineRpm, p.Id + ": top speed is reachable in the top gear below redline");
            }
            Assert.AreEqual(5, ids.Count);
        }

        [Test] public void Invalid_Specs_Are_Rejected()
        {
            Assert.Throws<ArgumentNullException>(() => new DriveTrain(null));
            var bad = new TransmissionSpec { GearRatios = new[] { 1f, 2f } }; Assert.IsFalse(bad.IsValid(out _)); Assert.Throws<ArgumentException>(() => new DriveTrain(bad));
            Assert.IsFalse(new TransmissionSpec { GearRatios = new float[0] }.IsValid(out _)); Assert.IsFalse(new TransmissionSpec { IdleRpm = 3000f }.IsValid(out _)); Assert.IsFalse(new TransmissionSpec { StallRpm = 900f }.IsValid(out _));
        }

        [Test] public void Spec_Clone_Is_Independent()
        {
            var a = new TransmissionSpec(); var b = a.Clone(); b.Mode = TransmissionMode.Manual; b.GearRatios[0] = 9f; Assert.AreEqual(TransmissionMode.Automatic, a.Mode); Assert.AreNotEqual(9f, a.GearRatios[0]);
        }

        // ---------------------------------------------------------------- automatic
        [Test] public void Automatic_Never_Changes_Traction_And_Shifts_Up_With_Speed_And_Down_When_Slowing()
        {
            var d = new DriveTrain(new TransmissionSpec()); int last = d.Gear; Assert.AreEqual(1, d.Gear); float v = 0f;
            for (int i = 0; i < 60 * 40; i++) { v = Math.Min(22f, v + 2.6f * Dt); d.Update(Dt, In(1f, v)); Assert.AreEqual(1f, d.TorqueFactor, "automatic leaves the bus's acceleration alone"); Assert.GreaterOrEqual(d.Gear, last, "no down-shift while accelerating"); last = d.Gear; Assert.That(d.Rpm, Is.InRange(0f, d.Spec.RedlineRpm + 1f)); }
            Assert.GreaterOrEqual(d.Gear, 3, "22 m/s needs a high gear"); Assert.IsFalse(d.Stalled);
            for (int i = 0; i < 60 * 40; i++) { v = Math.Max(0f, v - 5f * Dt); d.Update(Dt, In(0f, v)); }
            Assert.AreEqual(1, d.Gear, "back in first at a standstill");
        }

        [Test] public void Automatic_Kicks_Down_At_Full_Throttle()
        {
            var d = new DriveTrain(new TransmissionSpec()); float v = 0f;
            for (int i = 0; i < 60 * 12; i++) { v = Math.Min(13f, v + 2.6f * Dt); d.Update(Dt, In(0.3f, v)); }
            while (v > 5.8f) { v -= 1f * Dt; d.Update(Dt, In(0.3f, v)); }
            Run(d, 1f, In(0.3f, 5.8f)); Assert.AreEqual(3, d.Gear, "cruising in third at ~1000 rpm");
            d.Update(Dt, In(1f, 5.8f)); Assert.AreEqual(2, d.Gear, "floor it: kick-down");
        }

        [Test] public void Automatic_Up_Shifts_Take_Time()
        {
            var d = new DriveTrain(new TransmissionSpec()); float v = 0f; bool saw = false;
            for (int i = 0; i < 60 * 10; i++) { v += 2.6f * Dt; d.Update(Dt, In(1f, v)); saw |= d.Shifting; Assert.AreEqual(1f, d.TorqueFactor); }
            Assert.IsTrue(saw, "up-shifts are visible to the HUD without cutting the modelled traction");
        }

        [Test] public void Automatic_Rpm_Is_Idle_At_Rest_And_Rises_With_Throttle_At_Launch()
        {
            var d = new DriveTrain(new TransmissionSpec()); Run(d, 1f, In(0f, 0f)); Assert.AreEqual(d.Spec.IdleRpm, d.Rpm, 5f); Run(d, 1f, In(1f, 0.5f)); Assert.Greater(d.Rpm, d.Spec.IdleRpm + 300f); Assert.LessOrEqual(d.Rpm, d.Spec.RedlineRpm);
        }

        // ---------------------------------------------------------------- manual
        [Test] public void Manual_Starts_In_Neutral_Without_Traction()
        {
            var d = NewManual(); Assert.AreEqual(0, d.Gear); Run(d, 1f, In(1f, 0f)); Assert.AreEqual(0f, d.TorqueFactor); Assert.IsFalse(d.Stalled, "neutral never stalls"); Assert.Greater(d.Rpm, d.Spec.IdleRpm + 500f, "revs freely with throttle");
        }

        [Test] public void Manual_Shift_Needs_The_Clutch_Is_Edge_Counted_And_Bounded()
        {
            var d = NewManual(); d.Update(Dt, In(0f, 0f, 0f, true)); Assert.AreEqual(0, d.Gear, "no clutch: refused (grind)"); Assert.AreEqual(1, d.Grinds); Assert.Less(d.Jolt, 0f);
            Shift(d, true, 0f); Assert.AreEqual(1, d.Gear);
            Run(d, 0.3f, In(0f, 0f, 1f)); d.Update(Dt, In(0f, 0f, 1f, true)); d.Update(Dt, In(0f, 0f, 1f, true)); Assert.AreEqual(2, d.Gear, "a shift in progress ignores further pulses: one gear per press");
            Run(d, 0.6f, In(0f, 0f, 1f)); Shift(d, false, 0f); Assert.AreEqual(1, d.Gear); Shift(d, false, 0f); Assert.AreEqual(0, d.Gear); Shift(d, false, 0f); Assert.AreEqual(0, d.Gear, "cannot go below neutral");
            for (int i = 0; i < 12; i++) Shift(d, true, 0f); Assert.AreEqual(d.Spec.GearCount, d.Gear, "cannot skip beyond the top gear");
        }

        [Test] public void Manual_Drive_Is_Cut_While_Shifting()
        {
            var d = NewManual(); Shift(d, true, 3f); Run(d, 0.3f, In(0.5f, 3f, 0.5f)); d.Update(Dt, In(0.5f, 3f, 1f)); Run(d, 0.3f, In(0.5f, 3f, 1f)); d.Update(Dt, In(0.5f, 3f, 1f, true));
            Assert.IsTrue(d.Shifting); Assert.AreEqual(0f, d.TorqueFactor, "no torque during the shift"); Run(d, d.Spec.ShiftTimeS + 0.1f, In(0.5f, 3f, 1f)); Assert.IsFalse(d.Shifting);
        }

        [Test] public void Launching_In_Second_Gear_With_The_Clutch_Out_Stalls_And_Restart_Needs_The_Clutch()
        {
            var d = NewManual(); Shift(d, true, 0f); Shift(d, true, 0f); Assert.AreEqual(2, d.Gear);
            Run(d, 0.6f, In(0.3f, 0f, 0f)); Run(d, 1f, In(0.3f, 0f, 0f)); Assert.IsTrue(d.Stalled); Assert.AreEqual(1, d.Stalls); Assert.AreEqual(0f, d.TorqueFactor);
            Run(d, 2f, In(0.3f, 0f, 0f)); Assert.IsTrue(d.Stalled, "clutch out, in gear: stays stalled");
            Run(d, 1.2f, In(0f, 0f, 1f)); Assert.IsFalse(d.Stalled, "clutch pressed for the restart delay restarts the engine"); Assert.AreEqual(d.Spec.IdleRpm, d.Rpm, 1f);
        }

        [Test] public void Launching_In_First_With_Clutch_Slip_Does_Not_Stall_And_Pulls()
        {
            var d = NewManual(); Shift(d, true, 0f); Assert.AreEqual(1, d.Gear); float best = 0f; float v = 0f;
            for (int i = 0; i < 60 * 3; i++) { d.Update(Dt, In(0.6f, v, 0.5f)); best = Math.Max(best, d.TorqueFactor); v = Math.Min(3f, v + 1.5f * Dt * d.TorqueFactor); Assert.IsFalse(d.Stalled, "tick " + i); }
            Assert.Greater(best, 0.3f, "slipping the clutch transmits torque"); Assert.Greater(d.ClutchSlip01 + best, 0f);
            for (int i = 0; i < 60 * 2; i++) { d.Update(Dt, In(0.6f, 3f, 0f)); Assert.IsFalse(d.Stalled, "clutch out at 3 m/s in first is fine"); }
            Assert.Greater(d.TorqueFactor, 0.5f);
        }

        [Test] public void Rpm_Is_Locked_To_The_Wheels_With_The_Clutch_Out_And_Clamped_Over_Redline()
        {
            var d = NewManual(); Shift(d, true, 0f); Shift(d, true, 0f); Run(d, 2f, In(0.3f, 8f, 0f));
            Assert.AreEqual(d.WheelRpm(2, 8f), d.Rpm, 30f); Assert.IsFalse(d.OverRev);
            var o = NewManual(); Shift(o, true, 0f); Run(o, 2f, In(1f, 12f, 0f));      // first gear at 12 m/s is far beyond the redline
            Assert.IsTrue(o.OverRev); Assert.AreEqual(0f, o.TorqueFactor, "limiter cuts torque above redline"); Assert.LessOrEqual(o.Rpm, o.Spec.RedlineRpm * 1.151f);
        }

        [Test] public void Downshift_Into_A_Gear_That_Would_Wildly_Over_Rev_Is_Refused()
        {
            var d = NewManual(); for (int i = 0; i < 3; i++) Shift(d, true, 0f); Assert.AreEqual(3, d.Gear);
            Run(d, 0.3f, In(0f, 20f, 1f)); d.Update(Dt, In(0f, 20f, 1f, false, true));
            Assert.AreEqual(3, d.Gear, "second gear at 20 m/s would be far above the redline"); Assert.AreEqual(1, d.RefusedDownshifts, "money-shift protection"); Assert.IsFalse(d.Shifting);
            Assert.Greater(d.WheelRpm(2, 20f), d.Spec.RedlineRpm * DriveTrain.OverRevRefuse);
        }

        [Test] public void Rev_Matching_A_Downshift_Gives_A_Smoother_Clutch_Drop_Than_Not_Matching()
        {
            float Drop(float throttleBlip)
            {
                var d = NewManual(); for (int i = 0; i < 3; i++) Shift(d, true, 8f); Shift(d, false, 8f, throttleBlip);      // 3 -> 2 at 8 m/s, clutch in
                Run(d, 0.6f, In(throttleBlip, 8f, 1f)); float min = 0f;
                for (int i = 0; i < 40; i++) { float pedal = Math.Max(0f, 1f - i * Dt / 0.15f); d.Update(Dt, In(throttleBlip, 8f, pedal)); min = Math.Min(min, d.Jolt); }
                return min;
            }
            var d0 = NewManual(); float matched = (d0.WheelRpm(2, 8f) - d0.Spec.IdleRpm) / (0.9f * (d0.Spec.RedlineRpm - d0.Spec.IdleRpm));
            float bad = Drop(0f), good = Drop(matched);
            Assert.Less(bad, -0.5f, "dropping the clutch at the wrong revs jerks the bus"); Assert.Greater(good, bad * 0.2f, "matched revs: close to no jolt"); Assert.Greater(good, -0.3f);
        }

        [Test] public void Torque_Factor_Falls_With_Higher_Gears_At_The_Same_Engine_Speed()
        {
            float prev = float.MaxValue; var spec = ManualSpec();
            for (int g = 1; g <= spec.GearCount; g++)
            {
                var d = new DriveTrain(spec); for (int k = 0; k < g; k++) Shift(d, true, 0f);
                float v = 1600f / (spec.TotalRatio(g) * 60f / (2f * (float)Math.PI * spec.WheelRadiusM)); Run(d, 2f, In(0.5f, v, 0f));
                Assert.AreEqual(g, d.Gear); Assert.AreEqual(1600f, d.Rpm, 80f); Assert.LessOrEqual(d.TorqueFactor, prev + 1e-4f, "gear " + g); prev = d.TorqueFactor;
            }
            Assert.Less(prev, 0.5f, "top gear pulls weakly");
        }

        [Test] public void Engine_Load_Is_Higher_When_Lugging_Than_At_The_Right_Revs()
        {
            var spec = ManualSpec(); var lug = new DriveTrain(spec); for (int k = 0; k < 5; k++) Shift(lug, true, 0f);
            // 5th gear at 9 m/s ~ low rpm, 2nd gear at 9 m/s ~ good rpm
            var ok2 = new DriveTrain(spec); Shift(ok2, true, 0f); Shift(ok2, true, 0f); Run(lug, 2f, In(0.8f, 9f, 0f)); Run(ok2, 2f, In(0.8f, 9f, 0f));
            Assert.Greater(lug.EngineLoad01, ok2.EngineLoad01, "same throttle, higher load at lower rpm (heat)"); Assert.Less(lug.Rpm, ok2.Rpm);
        }

        [Test] public void Force_Automatic_Never_Stalls_And_Does_Not_Reduce_Traction()
        {
            var d = NewManual(); d.ForceAutomatic = true; Assert.IsFalse(d.IsManual); float v = 0f;
            for (int i = 0; i < 60 * 20; i++) { v = Math.Min(15f, v + 2.6f * Dt); d.Update(Dt, In(1f, v)); Assert.IsFalse(d.Stalled); Assert.AreEqual(1f, d.TorqueFactor); Assert.GreaterOrEqual(d.Gear, 1); }
        }

        [Test] public void Switching_Mode_At_Runtime_Resets_The_Gearbox()
        {
            var spec = new TransmissionSpec(); var d = new DriveTrain(spec); Run(d, 0.2f, In(0.5f, 4f)); Assert.AreEqual(1, d.Gear); spec.Mode = TransmissionMode.Manual; d.Update(Dt, In(0f, 0f)); Assert.AreEqual(0, d.Gear, "manual starts in neutral");
            spec.Mode = TransmissionMode.Automatic; d.Update(Dt, In(0f, 0f)); Assert.AreEqual(1, d.Gear);
        }

        [Test] public void Hostile_Inputs_Are_Sanitised()
        {
            var d = NewManual(); float[] bad = { float.NaN, float.PositiveInfinity, float.NegativeInfinity, -5f, 99f };
            foreach (var x in bad) for (int i = 0; i < 60; i++) { d.Update(Dt, new DriveTrainInput { Throttle01 = x, Brake01 = x, WheelSpeedMps = x, ClutchPedal01 = x, ShiftUp = i % 7 == 0, ShiftDown = i % 11 == 0 }); Assert.IsFalse(float.IsNaN(d.Rpm + d.TorqueFactor + d.EngineLoad01 + d.Jolt + d.Clutch01) || float.IsInfinity(d.Rpm), "input " + x); }
            d.Update(0f, In()); d.Update(-1f, In()); d.Update(float.NaN, In()); d.Update(float.PositiveInfinity, In()); Assert.IsFalse(float.IsNaN(d.Rpm));
            Assert.AreEqual(0f, d.WheelRpm(7, 5f), "gear out of range"); Assert.AreEqual(0f, d.WheelRpm(0, 5f));
        }

        [Test] public void Identical_Inputs_Give_Identical_Traces()
        {
            List<float> Go()
            {
                var d = NewManual(); var t = new List<float>(); float v = 0f;
                for (int i = 0; i < 60 * 30; i++) { bool up = i % 200 == 90, down = i % 500 == 400; d.Update(Dt, In(0.5f + 0.4f * (float)Math.Sin(i * 0.01), v, i % 200 < 120 && i % 200 > 60 ? 1f : 0.2f, up, down)); v = Math.Max(0f, v + (d.TorqueFactor * 2f - 0.3f) * Dt); t.Add(d.Rpm); t.Add(d.Gear); t.Add(d.TorqueFactor); }
                return t;
            }
            CollectionAssert.AreEqual(Go(), Go());
        }
        // ---------------------------------------------------------------- lever assist (AutoClutch)
        static DriveTrain NewLever() { var d = NewManual(); d.AutoClutch = true; return d; }
        static void Pulse(DriveTrain d, bool up, float v = 0f, float thr = 0f) { d.Update(Dt, In(thr, v, 0f, up, !up)); Run(d, 0.5f, In(thr, v, 0f)); }

        // ---------------------------------------------------------------- the Q selector (DR-0023): straight to a gear
        static DriveTrain Selector() { var d = NewManual(); d.AutoClutch = true; return d; }
        static GearChoice Pick(DriveTrain d, int gear, float signedMps) { var r = d.SelectGear(gear, signedMps); Run(d, 0.5f, In(0f, Math.Abs(signedMps))); return r; }

        [Test] public void The_City_Bus_Has_Five_Forward_Gears()
        {
            Assert.AreEqual(5, HandlingProfiles.City.Transmission.GearCount);
        }

        [Test] public void Every_Forward_Gear_Tops_Out_Inside_What_A_City_Bus_Can_Do()
        {
            var s = HandlingProfiles.City.Transmission; var d = new DriveTrain(s); float prev = 0f;
            for (int g = 1; g <= s.GearCount; g++)
            {
                float top = s.RedlineRpm / d.WheelRpm(g, 1f);                 // m/s at the redline in this gear
                Assert.Greater(top, prev + 2f, "gear " + g + " adds real speed"); Assert.LessOrEqual(top, HandlingProfiles.City.MaxSpeedMps * 1.05f, "gear " + g + " is reachable"); prev = top;
            }
        }

        [Test] public void Selector_Goes_Straight_To_A_Gear_That_Fits_The_Speed()
        {
            var d = Selector();
            Assert.AreEqual(GearChoice.Selected, Pick(d, 2, 0f)); Assert.AreEqual(2, d.Gear); Assert.AreEqual(GearChoice.Same, d.SelectGear(2, 0f));
            Assert.AreEqual(GearChoice.Selected, Pick(d, 5, 15f)); Assert.AreEqual(5, d.Gear); Assert.AreEqual(1, d.LastShiftDir);
            Assert.AreEqual(GearChoice.Selected, Pick(d, 0, 15f)); Assert.AreEqual(0, d.Gear); Assert.AreEqual(3, d.ShiftCount);
        }

        [Test] public void Selector_Refuses_A_Gear_The_Speed_Cannot_Take_And_Keeps_The_One_It_Had()
        {
            var d = Selector(); Pick(d, 1, 0f);
            Assert.AreEqual(GearChoice.TooSlow, Pick(d, 3, 0f), "third from a standstill only stalls");
            Assert.AreEqual(1, d.Gear);
            Pick(d, 4, 15f);
            Assert.AreEqual(GearChoice.TooFast, Pick(d, 1, 15f), "first at 54 km/h would wreck the engine");
            Assert.AreEqual(4, d.Gear);
            Assert.AreEqual(GearChoice.Unavailable, d.SelectGear(6, 15f)); Assert.AreEqual(GearChoice.Unavailable, d.SelectGear(-2, 15f));
        }

        [Test] public void Reverse_Goes_In_Only_Standing_And_A_Forward_Gear_Not_While_Rolling_Back()
        {
            var d = Selector();
            Assert.AreEqual(GearChoice.Moving, Pick(d, -1, 3f)); Assert.AreEqual(0, d.Gear);
            Assert.AreEqual(GearChoice.Selected, Pick(d, -1, 0f)); Assert.AreEqual(-1, d.Gear);
            Run(d, 2f, In(1f, 2f)); Assert.IsFalse(d.Stalled); Assert.Greater(d.Rpm, d.Spec.IdleRpm);
            Assert.AreEqual(GearChoice.Moving, Pick(d, 1, -2f)); Assert.AreEqual(-1, d.Gear);
            Pulse(d, false); Assert.AreEqual(-1, d.Gear, "there is nothing below reverse");
            Pulse(d, true); Assert.AreEqual(0, d.Gear, "up from reverse is neutral");
        }

        [Test] public void Selector_Does_Nothing_On_An_Automatic()
        {
            var d = new DriveTrain(new TransmissionSpec()); Assert.AreEqual(GearChoice.Unavailable, d.SelectGear(2, 0f)); Assert.AreEqual(1, d.Gear);
        }

        [Test] public void Lever_Shift_Needs_No_Clutch() { var d = NewLever(); Pulse(d, true); Assert.AreEqual(1, d.Gear); Pulse(d, true, 3f); Assert.AreEqual(2, d.Gear); Assert.AreEqual(0, d.Grinds); }
        [Test] public void Lever_Ignores_The_Clutch_Pedal() { var d = NewLever(); Run(d, 0.5f, In(0f, 0f, 1f)); Assert.AreEqual(0f, d.Clutch01); d.Update(Dt, In(0f, 0f, 1f, true)); Assert.AreEqual(1, d.Gear); Assert.AreEqual(0, d.Grinds); }
        [Test] public void Lever_Never_Grinds_Or_Jolts()
        {
            var d = NewLever(); float v = 0f;
            for (int i = 0; i < 60 * 30; i++) { v = Math.Max(0f, v + (d.TorqueFactor * 2f - 0.3f) * Dt); int st = d.Stalls; d.Update(Dt, In(0.7f, v, i % 90 < 30 ? 1f : 0f, i % 25 == 0, i % 40 == 7)); if (d.Stalls == st) Assert.AreEqual(0f, d.Jolt, "tick " + i + " (only a stall may shudder the bus)"); }
            Assert.AreEqual(0, d.Grinds);
        }
        [Test] public void Lever_Pulls_Away_From_A_Stop_In_First_Without_Stalling()
        {
            var d = NewLever(); Pulse(d, true); float v = 0f;
            for (int i = 0; i < 60 * 6; i++) { v = Math.Max(0f, v + (d.TorqueFactor * 2f - 0.3f) * Dt); d.Update(Dt, In(0.7f, v)); Assert.IsFalse(d.Stalled, "tick " + i); }
            Assert.Greater(v, 2f); Assert.AreEqual(0, d.Stalls);
        }
        [Test] public void Lever_Stall_Recovers_By_Itself()
        {
            var d = NewLever(); for (int k = 0; k < 4; k++) Pulse(d, true, 14f); Assert.AreEqual(4, d.Gear);
            Run(d, 0.1f, In(0.5f, 0.3f)); Assert.IsTrue(d.Stalled, "fourth gear at a crawl lugs the engine to a stall"); Assert.AreEqual(1, d.Stalls);
            Run(d, 1.2f, In(0f, 0f, 0f)); Assert.IsFalse(d.Stalled, "restarts without the clutch"); Assert.AreEqual(1, d.Stalls); Assert.AreEqual(d.Spec.IdleRpm, d.Rpm, 1f); Assert.AreEqual(0, d.Gear, "restarts in neutral, so it cannot stall again at once"); Run(d, 2f, In(0.5f, 0f)); Assert.AreEqual(1, d.Stalls); Pulse(d, true); Assert.AreEqual(1, d.Gear);
        }
        [Test] public void Pedal_Model_Stall_Still_Needs_The_Clutch_When_AutoClutch_Is_Off()
        {
            var d = NewManual(); for (int k = 0; k < 4; k++) Shift(d, true, 0f); Run(d, 0.5f, In(0.5f, 0.3f, 0f)); Assert.IsTrue(d.Stalled);
            Run(d, 2f, In(0f, 0f, 0f)); Assert.IsTrue(d.Stalled, "no clutch, in gear: stays stalled"); Run(d, 1f, In(0f, 0f, 1f)); Assert.IsFalse(d.Stalled);
        }
        [Test] public void Lever_Downshift_Refused_Above_Redline_Keeps_Gear()
        {
            var d = NewLever(); for (int k = 0; k < 4; k++) Pulse(d, true, 14f); Assert.AreEqual(4, d.Gear); int n = d.ShiftCount;
            d.Update(Dt, In(0f, 40f, 0f, false, true)); Assert.AreEqual(4, d.Gear); Assert.AreEqual(1, d.RefusedDownshifts); Assert.AreEqual(n, d.ShiftCount);
        }
        [Test] public void Lever_Pulse_Is_One_Gear() { var d = NewLever(); Pulse(d, true); Pulse(d, true, 3f); d.Update(Dt, In(0f, 3f, 0f, true)); d.Update(Dt, In(0f, 3f, 0f, true)); Assert.AreEqual(3, d.Gear, "the second pulse lands inside the shift time"); }
        [Test] public void Lever_Shift_Cuts_Drive_For_The_Shift_Time() { var d = NewLever(); Pulse(d, true); d.Update(Dt, In(0.5f, 3f, 0f, true)); Assert.IsTrue(d.Shifting); Assert.AreEqual(0f, d.TorqueFactor); Run(d, 0.5f, In(0.5f, 3f)); Assert.IsFalse(d.Shifting); }
        [Test] public void ShiftCount_Counts_Only_Real_Shifts()
        {
            var d = NewLever(); Assert.AreEqual(0, d.ShiftCount); Assert.AreEqual(0, d.LastShiftDir);
            Pulse(d, false); Assert.AreEqual(0, d.ShiftCount, "down in neutral: nothing");
            Pulse(d, true); Assert.AreEqual(1, d.ShiftCount); Assert.AreEqual(1, d.LastShiftDir);
            Pulse(d, false); Assert.AreEqual(2, d.ShiftCount); Assert.AreEqual(-1, d.LastShiftDir); Assert.AreEqual(0, d.Gear);
            for (int k = 0; k < 6; k++) Pulse(d, true, 14f); Assert.AreEqual(d.Spec.GearCount, d.Gear); int n = d.ShiftCount; Pulse(d, true, 14f); Assert.AreEqual(n, d.ShiftCount, "up in the top gear: nothing");
            d.Update(Dt, In(0f, 50f, 0f, false, true)); Assert.AreEqual(n, d.ShiftCount, "refused downshift: nothing");
        }
        [Test] public void ShiftCount_Also_Counts_Pedal_Model_Shifts() { var d = NewManual(); d.Update(Dt, In(0f, 0f, 0f, true)); Assert.AreEqual(1, d.Grinds); Assert.AreEqual(0, d.ShiftCount, "a grind is not a shift"); Shift(d, true, 0f); Assert.AreEqual(1, d.ShiftCount); Assert.AreEqual(1, d.LastShiftDir); }
        [Test] public void AutoClutch_Off_Keeps_Old_Grind() { var d = NewManual(); Assert.IsFalse(d.AutoClutch); d.Update(Dt, In(0f, 0f, 0f, true)); Assert.AreEqual(1, d.Grinds); Assert.AreEqual(0, d.Gear); Assert.Less(d.Jolt, 0f); }
        [Test] public void Automatic_Ignores_AutoClutch()
        {
            var a = new DriveTrain(new TransmissionSpec()); var b = new DriveTrain(new TransmissionSpec()) { AutoClutch = true }; float v = 0f;
            for (int i = 0; i < 600; i++) { v = Math.Min(20f, v + 2.6f * Dt); var inp = In(0.8f, v, i % 50 < 10 ? 1f : 0f, i % 97 == 0, i % 131 == 0); a.Update(Dt, inp); b.Update(Dt, inp); Assert.AreEqual(a.Gear, b.Gear); Assert.AreEqual(a.Rpm, b.Rpm); Assert.AreEqual(a.TorqueFactor, b.TorqueFactor); Assert.AreEqual(0, b.ShiftCount); }
        }
        [Test] public void Lever_Is_Deterministic()
        {
            List<float> Go() { var d = NewLever(); var t = new List<float>(); float v = 0f; for (int i = 0; i < 60 * 30; i++) { d.Update(Dt, In(0.6f, v, 0f, i % 150 == 10, i % 400 == 300)); v = Math.Max(0f, v + (d.TorqueFactor * 2f - 0.3f) * Dt); t.Add(d.Rpm); t.Add(d.Gear); t.Add(d.ShiftCount); } return t; }
            CollectionAssert.AreEqual(Go(), Go());
        }
        [Test] public void Lever_Hostile_Inputs_Are_Sanitised() { var d = NewLever(); foreach (var x in new[] { float.NaN, float.PositiveInfinity, -5f, 99f }) for (int i = 0; i < 60; i++) { d.Update(Dt, new DriveTrainInput { Throttle01 = x, Brake01 = x, WheelSpeedMps = x, ClutchPedal01 = x, ShiftUp = i % 7 == 0, ShiftDown = i % 11 == 0 }); Assert.IsFalse(float.IsNaN(d.Rpm + d.TorqueFactor + d.Jolt)); } }
    }
}
