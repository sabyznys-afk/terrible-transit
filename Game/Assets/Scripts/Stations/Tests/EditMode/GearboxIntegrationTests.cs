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
            var stale = Make(TransmissionMode.Manual); Run(stale, 30f, new DriverCommand { Input = new DriverInput { Throttle = 1f }, AgeSec = 3f, Valid = true }, 10f, 1f); Assert.IsTrue(stale.Degraded); Assert.AreEqual(6f, Speed(stale), 0.05f); Assert.IsFalse(stale.Stalled);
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
    }
}
