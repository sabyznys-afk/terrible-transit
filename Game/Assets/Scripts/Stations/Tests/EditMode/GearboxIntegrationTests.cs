using System;
using System.Collections.Generic;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Routes;
using TerribleTransit.Sim;

namespace TerribleTransit.Stations.Tests
{
    /// <summary>Gearbox and autopilot wiring in DrivingController / DriverInputAdapter / MechanicLogic (SIMULATED, 60 Hz).</summary>
    public class GearboxIntegrationTests
    {
        const float Dt = 1f / 60f;
        static readonly int[] Turns = { 0, 0, 30, -30, 0, 45, 0, -45, 0, 20, -20, 0 };

        static RouteSource Route(bool curvy = false)
        {
            var specs = new List<string>(); for (int i = 0; i < Turns.Length; i++) specs.Add((i == 0 ? "id: g0\nstart: [0,0,0]\n" : "id: g" + i + "\n") + (!curvy || Turns[i] == 0 ? "generate:\n  kind: straight\n" : "generate:\n  kind: arc\n  turn_degrees: " + Turns[i] + "\n"));
            return new RouteSource("gear", RouteBaker.BakeSpecs(specs).Value);
        }
        static HandlingProfile Profile(TransmissionMode mode)
        {
            var c = HandlingProfiles.City; return new HandlingProfile { Id = c.Id, Type = c.Type, MaxAccelMps2 = c.MaxAccelMps2, MaxBrakeMps2 = c.MaxBrakeMps2, MaxSpeedMps = c.MaxSpeedMps, LurchK = c.LurchK, Transmission = new TransmissionSpec { Mode = mode } };
        }
        static DrivingController Make(TransmissionMode mode, bool curvy = false) => new DrivingController(new BusRouteFollower(Route(curvy)), Profile(mode));
        static DriverCommand Cmd(float thr = 0f, float clutch = 0f, bool up = false, bool down = false, float steer = 0f, bool valid = true) => new DriverCommand { Input = new DriverInput { Throttle = thr, Clutch = clutch, ShiftUp = up, ShiftDown = down, Steer = steer }, Valid = valid };
        static void Run(DrivingController d, float seconds, DriverCommand c, float limit = 40f, float eff = 1f) { int n = (int)(seconds * 60f); for (int i = 0; i < n; i++) d.Tick(Dt, c, limit, eff); }
        static void ShiftUp(DrivingController d) { Run(d, 0.4f, Cmd(0f, 1f)); d.Tick(Dt, Cmd(0f, 1f, true), 40f, 1f); Run(d, 0.5f, Cmd(0f, 1f)); }
        static float Speed(DrivingController d) => d.Bus.SpeedKph / 3.6f;

        /// <summary>A lever-mode bus standing on open ground, the way the played game drives (reverse exists only there).</summary>
        static DrivingController Free()
        {
            var line = new List<(float X, float Z)>(); for (float z = 0f; z <= 600f; z += 4f) line.Add((0f, z));
            var d = Make(TransmissionMode.Automatic);
            d.Bus.EnableFreeRoam(new RoamWorld(-100f, 100f, -100f, 700f, line, null), 6f, 1.275f);
            d.SetManual(true); Run(d, 0.1f, Cmd());
            Assert.IsTrue(d.Bus.PlaceAt(0f, 100f, 0f));
            return d;
        }
        static DriverCommand Pedals(float thr, float brake) => new DriverCommand { Input = new DriverInput { Throttle = thr, Brake = brake }, Valid = true };

        [Test] public void In_Reverse_The_Throttle_Backs_The_Bus_Up_And_The_Brake_Stops_It()
        {
            var d = Free(); Assert.AreEqual(GearChoice.Selected, d.SelectGear(-1));
            float z = d.Bus.Position.Z;
            Run(d, 3f, Pedals(1f, 0f));
            Assert.Less(d.Bus.Position.Z, z - 2f, "backwards"); Assert.Less(d.Bus.SignedSpeedMps, -1f);
            Run(d, 1.5f, Pedals(0f, 1f));
            Assert.AreEqual(0f, d.Bus.SpeedKph, 0.1f, "the brake is a brake in reverse");
        }

        [Test] public void With_A_Gearbox_The_Brake_Alone_Never_Reverses()
        {
            foreach (int gear in new[] { 0, 1 })
            {
                var d = Free(); if (gear != 0) d.SelectGear(gear);
                float z = d.Bus.Position.Z;
                Run(d, 3f, Pedals(0f, 1f));
                Assert.AreEqual(z, d.Bus.Position.Z, 0.01f, "gear " + gear);
            }
        }

        // doors open or parked: the bus is told to stand (BusDriveBehaviour.Hold), which must not touch the driver's gear
        [Test] public void A_Held_Bus_With_Its_Driver_Seated_Keeps_The_Gear()
        {
            var d = Free(); Assert.AreEqual(GearChoice.Selected, d.SelectGear(-1));
            d.KeepGear = true; Run(d, 3f, default, 0f, StationRules.ClunkyAutoEfficiency);
            Assert.AreEqual(-1, d.Gear); Assert.IsTrue(d.IsManual); Assert.AreEqual(0f, d.Bus.SpeedKph, 0.01f);
            d.KeepGear = false; Run(d, 1f, default, 0f, StationRules.ClunkyAutoEfficiency);
            Assert.AreNotEqual(-1, d.Gear, "nobody at the wheel: the automatic takes over, as before");
        }

        [Test] public void An_Automatic_Still_Reverses_On_The_Held_Brake()
        {
            var d = Free(); d.SetManual(false); float z = d.Bus.Position.Z;
            Run(d, 3f, Pedals(0f, 1f));
            Assert.Less(d.Bus.Position.Z, z - 1f);
        }

        [Test] public void Automatic_Bus_Accelerates_Bit_Identically_To_A_Bare_Follower()
        {
            var d = Make(TransmissionMode.Automatic); var bare = new BusRouteFollower(Route()); bare.ApplyProfile(d.Profile); bare.AutoSteer = false; bare.TargetSpeedMps = 40f;
            for (int i = 0; i < 60 * 30; i++) { d.Tick(Dt, Cmd(0.8f), 40f, 1f); bare.Step(); Assert.AreEqual(bare.SpeedKph, d.Bus.SpeedKph); Assert.AreEqual(bare.Position, d.Bus.Position); }
            Assert.AreEqual(1f, d.Bus.AccelScale); Assert.GreaterOrEqual(d.Gear, 3); Assert.Greater(d.Rpm, d.Drive.Spec.IdleRpm);
        }

        [Test] public void Manual_Bus_Does_Not_Move_In_Neutral_And_Moves_Off_With_Clutch_Slip_In_First()
        {
            var d = Make(TransmissionMode.Manual); Run(d, 3f, Cmd(1f)); Assert.AreEqual(0f, Speed(d), 1e-4f, "neutral: full throttle goes nowhere"); Assert.AreEqual(0, d.Gear);
            ShiftUp(d); Assert.AreEqual(1, d.Gear); Run(d, 4f, Cmd(0.6f, 0.5f)); Assert.Greater(Speed(d), 1f, "slipping the clutch in first pulls away"); Assert.IsFalse(d.Stalled);
            Run(d, 4f, Cmd(0.6f, 0f)); Assert.Greater(Speed(d), 3f); Assert.IsFalse(d.Stalled);
        }

        [Test] public void Manual_Bus_Stalls_On_A_Bad_Launch_And_Coasts_Without_Drive()
        {
            var d = Make(TransmissionMode.Manual); ShiftUp(d); ShiftUp(d); Assert.AreEqual(2, d.Gear); Run(d, 2f, Cmd(0.5f, 0f));
            Assert.IsTrue(d.Stalled); Assert.AreEqual(0f, Speed(d), 1e-3f);
            var m = Make(TransmissionMode.Manual); ShiftUp(m); Run(m, 3f, Cmd(0.6f, 0.5f)); Run(m, 3f, Cmd(0.6f, 0f)); float v = Speed(m); Assert.Greater(v, 2f);
            m.Tick(Dt, Cmd(0.6f, 1f), 40f, 1f); Run(m, 1f, Cmd(0.6f, 1f)); Assert.Less(Speed(m), v, "clutch in: no drive, the bus coasts down instead of accelerating");
        }

        [Test] public void Unmanned_Manual_Bus_Shifts_By_Itself_And_Never_Stalls()
        {
            var u = Make(TransmissionMode.Manual); Run(u, 30f, default, 10f, StationRules.ClunkyAutoEfficiency);
            Assert.AreEqual(6f, Speed(u), 0.05f, "Clunky Auto 60 percent of the limit, same as an automatic bus"); Assert.IsFalse(u.Stalled); Assert.GreaterOrEqual(u.Gear, 1); Assert.IsFalse(u.PlayerSteering);
            var stale = Make(TransmissionMode.Manual); Run(stale, 30f, new DriverCommand { Input = new DriverInput { Throttle = 1f }, AgeSec = 3f, Valid = true }, 10f, 1f); Assert.IsTrue(stale.Degraded); Assert.AreEqual(0f, Speed(stale), 0.05f, "a silent driver's bus stands (DR-0021)"); Assert.IsFalse(stale.Stalled);
        }

        [Test] public void Jolt_Reaches_The_Local_Acceleration()
        {
            var d = Make(TransmissionMode.Manual); d.Tick(Dt, Cmd(0f, 0f, true), 40f, 1f); Assert.Less(d.Drive.Jolt, 0f, "grind (shift without clutch)"); Assert.Less(d.Bus.LocalAcceleration.Z, 0f, "the jolt is visible to passengers");
            d.Tick(Dt, Cmd(0f, 0f), 40f, 1f); Assert.AreEqual(0f, d.Bus.ExtraLocalAccelZ, "a jolt lasts one tick");
        }

        [Test] public void Player_Steers_Only_While_Manned_Otherwise_The_Autopilot_Holds_The_Road()
        {
            var d = Make(TransmissionMode.Automatic, true); d.Tick(Dt, Cmd(0.5f, steer: 1f), 40f, 1f); Assert.IsTrue(d.PlayerSteering); Assert.IsFalse(d.Bus.AutoSteer);
            var u = Make(TransmissionMode.Automatic, true); u.Tick(Dt, Cmd(0.5f, steer: 1f), 40f, StationRules.ClunkyAutoEfficiency); Assert.IsFalse(u.PlayerSteering); Assert.IsTrue(u.Bus.AutoSteer);
            float worst = 0f; int n = 0; while (!u.Bus.AtEnd && n < 60 * 60 * 30) { u.Tick(Dt, default, 14f, StationRules.ClunkyAutoEfficiency); worst = Math.Max(worst, Math.Abs(u.Bus.LateralOffsetM)); n++; }
            Assert.IsTrue(u.Bus.AtEnd, "Clunky Auto drives the 12-chunk curvy route to the end"); Assert.LessOrEqual(worst, 0.5f, "and stays on the centreline");
        }

        // ---------------------------------------------------------------- input adapter
        sealed class FakeInput : IInputService, IAxisInputSource
        {
            public Dictionary<string, float> Axes = new Dictionary<string, float>(); public HashSet<string> Down = new HashSet<string>();
            public bool Pressed(string a, PlayerId p) => Down.Contains(a); public string GlyphFor(string a) => a; public float Axis(string a, PlayerId p) => Axes.TryGetValue(a, out var v) ? v : 0f;
        }
        sealed class CoreStation : IStation
        {
            readonly StationCore _c; public CoreStation(StationCore c) { _c = c; }
            public StationId Id => _c.Id; public bool IsManned => _c.IsManned; public PlayerId Operator => _c.Operator; public float Efficiency => _c.Efficiency;
            public Result SetOperator(PlayerId p) => _c.SetOperator(p); public void SetOperator(ulong p) => _c.SetOperator(new PlayerId(p));
            public event Action<StationId, PlayerId, PlayerId> OperatorChanged { add { _c.OperatorChanged += value; } remove { _c.OperatorChanged -= value; } }
        }

        [Test] public void Adapter_Turns_Shift_Keys_Into_Single_Pulses_And_Reads_The_Clutch()
        {
            var me = new PlayerId(7); var reg = new StationRegistry(); var st = new StationCore(StationId.Driver, reg); var input = new FakeInput(); var pushed = new List<DriverInput>();
            var a = new DriverInputAdapter(input, me, new CoreStation(st), pushed.Add, null, new DriverInputSettings { SmoothingSeconds = 0f }); st.SetOperator(me);
            input.Down.Add(DriverActions.ShiftUp); a.Update(0.016f); a.Update(0.016f); a.Update(0.016f); input.Down.Remove(DriverActions.ShiftUp); a.Update(0.016f); input.Down.Add(DriverActions.ShiftUp); a.Update(0.016f);
            int ups = 0; foreach (var p in pushed) if (p.ShiftUp) ups++; Assert.AreEqual(2, ups, "holding a key is one shift; releasing and pressing again is another"); Assert.IsTrue(pushed[0].ShiftUp); Assert.IsFalse(pushed[1].ShiftUp);
            input.Down.Clear(); input.Down.Add(DriverActions.ShiftDown); a.Update(0.016f); Assert.IsTrue(a.Last.ShiftDown); Assert.IsFalse(a.Last.ShiftUp);
            input.Axes[DriverActions.Clutch] = 1f; a.Update(0.016f); Assert.AreEqual(1f, a.Last.Clutch); input.Axes[DriverActions.Clutch] = 0.5f; a.Update(0.016f); Assert.That(a.Last.Clutch, Is.InRange(0.2f, 0.5f));
            input.Axes[DriverActions.Clutch] = float.NaN; a.Update(0.016f); Assert.AreEqual(0f, a.Last.Clutch);
        }

        [Test] public void Existing_Driver_Input_Is_Unchanged_When_No_Gear_Keys_Are_Pressed()
        {
            var me = new PlayerId(7); var reg = new StationRegistry(); var st = new StationCore(StationId.Driver, reg); var input = new FakeInput(); var pushed = new List<DriverInput>();
            var a = new DriverInputAdapter(input, me, new CoreStation(st), pushed.Add, null, new DriverInputSettings { SmoothingSeconds = 0f }); st.SetOperator(me); input.Axes[DriverActions.Throttle] = 1f; a.Update(0.016f);
            Assert.AreEqual(1f, a.Last.Throttle); Assert.IsFalse(a.Last.ShiftUp); Assert.IsFalse(a.Last.ShiftDown); Assert.AreEqual(0f, a.Last.Clutch);
        }

        // ---------------------------------------------------------------- engine heat hook
        [Test] public void Mechanic_Heat_Overload_Matches_The_Old_Formula_And_Adds_Load_And_Penalties()
        {
            var a = new MechanicLogic(); var b = new MechanicLogic(); var lug = new MechanicLogic(); var over = new MechanicLogic(); var slip = new MechanicLogic();
            for (int i = 0; i < 600; i++) { a.Update(Dt, 10f, 0.7f, 1f); b.Update(Dt, 10f, 0.7f, 1f, 0.7f, false, 0f); lug.Update(Dt, 10f, 0.7f, 1f, 1f, false, 0f); over.Update(Dt, 10f, 0.7f, 1f, 0.7f, true, 0f); slip.Update(Dt, 10f, 0.7f, 1f, 0.7f, false, 1f); }
            Assert.AreEqual(a.Heat, b.Heat, 1e-4f, "load = throttle and no penalties equals the old signature"); Assert.AreEqual(a.Fuel, b.Fuel, 1e-4f);
            Assert.Greater(lug.Heat, a.Heat); Assert.Greater(over.Heat, a.Heat); Assert.Greater(slip.Heat, a.Heat);
        }
        // ---------------------------------------------------------------- lever mode (player option "manual gearbox")
        static DrivingController Lever(bool curvy = false) { var d = Make(TransmissionMode.Automatic, curvy); d.SetManual(true); return d; }
        static void PulseUp(DrivingController d, float thr = 0f) { d.Tick(Dt, Cmd(thr, 0f, true), 40f, 1f); Run(d, 0.5f, Cmd(thr)); }

        [Test] public void ManualGearbox_False_Is_Identical_To_Today()
        {
            var a = Make(TransmissionMode.Automatic); var b = Make(TransmissionMode.Automatic); b.SetManual(false); Assert.IsFalse(b.ManualGearbox); Assert.IsFalse(b.IsManual);
            for (int i = 0; i < 60 * 40; i++) { var c = Cmd(0.8f, 1f, i % 90 == 0, i % 130 == 0); a.Tick(Dt, c, 40f, 1f); b.Tick(Dt, c, 40f, 1f); Assert.AreEqual(a.Bus.SpeedKph, b.Bus.SpeedKph); Assert.AreEqual(a.Bus.Position, b.Bus.Position); Assert.AreEqual(a.Gear, b.Gear); }
            Assert.AreEqual(0, b.ShiftCount);
        }

        [Test] public void SetManual_On_Starts_Neutral_And_Off_Returns_To_Gear_1()
        {
            var d = Make(TransmissionMode.Automatic); Run(d, 0.2f, Cmd()); Assert.AreEqual(1, d.Gear); d.SetManual(true); Assert.IsTrue(d.ManualGearbox); Run(d, 0.1f, Cmd()); Assert.IsTrue(d.IsManual); Assert.AreEqual(0, d.Gear);
            d.SetManual(false); Run(d, 0.1f, Cmd()); Assert.IsFalse(d.IsManual); Assert.AreEqual(1, d.Gear);
        }

        [Test] public void SetManual_While_Rolling_Picks_A_Gear_Instead_Of_Neutral()
        {
            var d = Make(TransmissionMode.Automatic); Run(d, 14f, Cmd(1f)); Assert.Greater(Speed(d), 8f); d.SetManual(true); Assert.GreaterOrEqual(d.Gear, 2); Run(d, 1f, Cmd(0.5f)); Assert.GreaterOrEqual(d.Gear, 2); Assert.IsFalse(d.Stalled); Assert.Greater(Speed(d), 5f, "no sudden loss of drive");
        }

        [Test] public void Lever_Controller_Never_Mutates_The_Shared_Profile()
        {
            var d = new DrivingController(new BusRouteFollower(Route()), HandlingProfiles.City); d.SetManual(true); Run(d, 2f, Cmd(0.5f)); PulseUp(d);
            Assert.AreEqual(TransmissionMode.Automatic, HandlingProfiles.City.Transmission.Mode); Assert.IsFalse(ReferenceEquals(d.Drive.Spec, HandlingProfiles.City.Transmission), "the controller owns a clone");
            var other = new DrivingController(new BusRouteFollower(Route()), HandlingProfiles.City); Run(other, 0.2f, Cmd()); Assert.IsFalse(other.ManualGearbox); Assert.AreEqual(1, other.Gear);
        }

        [Test] public void Lever_Shift_Needs_No_Clutch_Never_Grinds_And_Pulls_Away()
        {
            var d = Lever(); Run(d, 2f, Cmd(1f)); Assert.AreEqual(0f, Speed(d), 1e-4f, "neutral: full throttle goes nowhere"); PulseUp(d); Assert.AreEqual(1, d.Gear); Run(d, 5f, Cmd(0.7f)); Assert.Greater(Speed(d), 3f); Assert.AreEqual(0, d.Drive.Grinds); Assert.IsFalse(d.Stalled);
        }

        [Test] public void Lever_Scripted_Shifts_Drive_The_Route_To_The_End()
        {
            var d = Lever(); int n = 0;
            while (!d.Bus.AtEnd && n < 60 * 60 * 20) { bool up = d.Gear == 0 || (d.Gear < d.Drive.Spec.GearCount && d.Rpm01 > 0.75f && !d.Shifting); d.Tick(Dt, Cmd(0.8f, 0f, up), 40f, 1f); n++; }
            Assert.IsTrue(d.Bus.AtEnd, "a lever bus finishes the route"); Assert.Greater(d.ShiftCount, 2); Assert.AreEqual(0, d.Drive.Grinds);
        }

        [Test] public void Neutral_Lever_Bus_Coasts_To_A_Stop()
        {
            var d = Lever(); PulseUp(d); Run(d, 8f, Cmd(0.8f)); float v = Speed(d); Assert.Greater(v, 2f);
            d.Tick(Dt, Cmd(0f, 0f, false, true), 40f, 1f); Run(d, 0.6f, Cmd(0.8f)); Assert.AreEqual(0, d.Gear); Run(d, 12f, Cmd(0.8f)); Assert.Less(Speed(d), 0.05f, "neutral with the throttle held still coasts down");
        }

        [Test] public void Remote_Driver_Is_Forced_Automatic_And_Throttle_Alone_Accelerates()
        {
            var d = Lever(); d.ManualAllowed = false; Run(d, 4f, Cmd(1f)); Assert.IsFalse(d.IsManual); Assert.Greater(Speed(d), 5f, "a remote driver sends no shifts, so the box must not sit in neutral"); Assert.GreaterOrEqual(d.Gear, 1);
            d.ManualAllowed = true; Run(d, 0.1f, Cmd(1f)); Assert.IsTrue(d.IsManual, "back to the lever when the local player drives again");
        }

        [Test] public void Unmanned_Lever_Bus_Is_Automatic_And_Never_Stalls()
        {
            var u = Lever(); Run(u, 30f, default, 10f, StationRules.ClunkyAutoEfficiency); Assert.AreEqual(6f, Speed(u), 0.05f); Assert.IsFalse(u.Stalled); Assert.IsFalse(u.IsManual);
        }

        [Test] public void Shifted_Event_Fires_Once_Per_Real_Shift_With_Direction()
        {
            var d = Lever(); var got = new List<(int g, int dir)>(); d.Shifted += (g, dir) => got.Add((g, dir));
            PulseUp(d); PulseUp(d); d.Tick(Dt, Cmd(0f, 0f, false, true), 40f, 1f); Run(d, 0.5f, Cmd()); d.Tick(Dt, Cmd(0f, 0f, false, true), 40f, 1f); Run(d, 0.5f, Cmd()); d.Tick(Dt, Cmd(0f, 0f, false, true), 40f, 1f);
            Assert.AreEqual(4, got.Count, "up to 1, up to 2, down to 1, down to neutral; the fifth pulse in neutral is nothing"); Assert.AreEqual((1, 1), got[0]); Assert.AreEqual((2, 1), got[1]); Assert.AreEqual((1, -1), got[2]); Assert.AreEqual((0, -1), got[3]);
        }

        [Test] public void Shifted_Event_Is_Silent_In_Automatic_And_For_Forced_Automatic()
        {
            int n = 0; var a = Make(TransmissionMode.Automatic); a.Shifted += (g, dir) => n++; Run(a, 20f, Cmd(1f)); Assert.AreEqual(0, n);
            var r = Lever(); r.ManualAllowed = false; r.Shifted += (g, dir) => n++; Run(r, 20f, Cmd(1f, 0f, true)); Assert.AreEqual(0, n, "a remote driver's box shifts itself without announcing it as a lever shift");
        }
    }
}
