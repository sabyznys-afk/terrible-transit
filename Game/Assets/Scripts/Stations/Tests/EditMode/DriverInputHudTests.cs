using System;
using System.Collections.Generic;
using NUnit.Framework;
using TerribleTransit.Contracts;

namespace TerribleTransit.Stations.Tests
{
    public class DriverInputHudTests
    {
        sealed class FakeInput : IInputService, IAxisInputSource
        {
            public Dictionary<string, float> Axes = new Dictionary<string, float>(); public HashSet<string> Down = new HashSet<string>(); public bool UseAxes = true;
            public bool Pressed(string a, PlayerId p) => Down.Contains(a);
            public string GlyphFor(string a) => a;
            public float Axis(string a, PlayerId p) => Axes.TryGetValue(a, out var v) ? v : 0f;
        }
        sealed class DigitalOnly : IInputService { public HashSet<string> Down = new HashSet<string>(); public bool Pressed(string a, PlayerId p) => Down.Contains(a); public string GlyphFor(string a) => a; }

        static readonly PlayerId Me = new PlayerId(7), Other = new PlayerId(8);
        sealed class Rig
        {
            public StationRegistry Reg = new StationRegistry(); public StationCore St; public FakeInput In = new FakeInput(); public DriverInputAdapter A; public List<DriverInput> Pushed = new List<DriverInput>(); public int Cleared;
            public Rig(DriverInputSettings s = null) { St = new StationCore(StationId.Driver, Reg); A = new DriverInputAdapter(In, Me, new CoreStation(St), Pushed.Add, () => Cleared++, s ?? new DriverInputSettings { SmoothingSeconds = 0f }); }
        }
        // StationCore is not an IStation: tiny adapter for tests
        sealed class CoreStation : IStation
        {
            readonly StationCore _c; public CoreStation(StationCore c) { _c = c; }
            public StationId Id => _c.Id; public bool IsManned => _c.IsManned; public PlayerId Operator => _c.Operator; public float Efficiency => _c.Efficiency;
            public Result SetOperator(PlayerId p) => _c.SetOperator(p); public void SetOperator(ulong p) => _c.SetOperator(new PlayerId(p));
            public event Action<StationId, PlayerId, PlayerId> OperatorChanged { add { _c.OperatorChanged += value; } remove { _c.OperatorChanged -= value; } }
        }

        [Test] public void Nothing_Is_Pushed_Unless_Local_Player_Is_Operator()
        {
            var r = new Rig(); r.In.Axes[DriverActions.Throttle] = 1f;
            Assert.IsFalse(r.A.Update(0.016f)); Assert.AreEqual(0, r.Pushed.Count);
            r.St.SetOperator(Other); Assert.IsFalse(r.A.Update(0.016f)); Assert.AreEqual(0, r.Pushed.Count, "someone else drives");
            r.St.SetOperator(Me); Assert.IsTrue(r.A.Update(0.016f)); Assert.AreEqual(1f, r.Pushed[0].Throttle);
        }

        [Test] public void Operator_Change_Stops_Input_Clears_Sink_Once_And_Resets_Smoothing()
        {
            var r = new Rig(new DriverInputSettings { SmoothingSeconds = 0.1f }); r.St.SetOperator(Me); r.In.Axes[DriverActions.Throttle] = 1f;
            for (int i = 0; i < 30; i++) r.A.Update(0.016f); Assert.Greater(r.A.Last.Throttle, 0.9f);
            r.St.SetOperator(PlayerId.None); r.A.Update(0.016f); r.A.Update(0.016f); Assert.AreEqual(1, r.Cleared); int n = r.Pushed.Count; r.A.Update(0.016f); Assert.AreEqual(n, r.Pushed.Count);
            r.St.SetOperator(Me); r.A.Update(0.016f); Assert.Less(r.A.Last.Throttle, 0.3f, "smoothing restarts from zero after leaving");
        }

        [Test] public void Deadzone_Zeroes_Small_Values_And_Rescales_The_Rest()
        {
            var r = new Rig(); r.St.SetOperator(Me);
            r.In.Axes[DriverActions.Steer] = 0.1f; r.A.Update(0.016f); Assert.AreEqual(0f, r.A.Last.Steer);
            r.In.Axes[DriverActions.Steer] = -0.575f; r.A.Update(0.016f); Assert.AreEqual(-0.5f, r.A.Last.Steer, 1e-4f);   // (0.575-0.15)/0.85
            r.In.Axes[DriverActions.Steer] = 1f; r.A.Update(0.016f); Assert.AreEqual(1f, r.A.Last.Steer, 1e-4f);
        }

        [Test] public void Smoothing_Approaches_Target_Gradually_And_Monotonically()
        {
            var r = new Rig(new DriverInputSettings { SmoothingSeconds = 0.1f }); r.St.SetOperator(Me); r.In.Axes[DriverActions.Throttle] = 1f; float prev = 0f;
            for (int i = 0; i < 60; i++) { r.A.Update(0.016f); Assert.GreaterOrEqual(r.A.Last.Throttle, prev); prev = r.A.Last.Throttle; if (i == 0) Assert.Less(prev, 0.2f); }
            Assert.Greater(prev, 0.99f);
        }

        [Test] public void A_Released_Pedal_Reads_Exactly_Zero_Again()
        {
            var r = new Rig(new DriverInputSettings()); r.St.SetOperator(Me);
            r.In.Axes[DriverActions.Throttle] = 1f; r.In.Axes[DriverActions.Steer] = -1f;
            for (int i = 0; i < 120; i++) r.A.Update(1f / 60f);
            Assert.AreEqual(1f, r.A.Last.Throttle); Assert.AreEqual(-1f, r.A.Last.Steer);
            r.In.Axes.Clear();
            for (int i = 0; i < 120; i++) r.A.Update(1f / 60f);
            Assert.AreEqual(0f, r.A.Last.Throttle); Assert.AreEqual(0f, r.A.Last.Steer);
        }

        [Test] public void NaN_Infinity_And_Out_Of_Range_Axes_Never_Produce_Invalid_Output()
        {
            var r = new Rig(); r.St.SetOperator(Me);
            foreach (var v in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity, 5f, -5f })
            {
                r.In.Axes[DriverActions.Throttle] = v; r.In.Axes[DriverActions.Brake] = v; r.In.Axes[DriverActions.Steer] = v; r.A.Update(0.016f); var d = r.A.Last;
                Assert.IsFalse(float.IsNaN(d.Throttle) || float.IsNaN(d.Brake) || float.IsNaN(d.Steer)); Assert.That(d.Throttle, Is.InRange(0f, 1f)); Assert.That(d.Steer, Is.InRange(-1f, 1f));
            }
            r.A.Update(float.NaN); Assert.IsFalse(float.IsNaN(r.A.Last.Steer));
        }

        [Test] public void Invert_Options_Flip_Steer_And_Swap_Throttle_And_Brake()
        {
            var r = new Rig(new DriverInputSettings { SmoothingSeconds = 0f, InvertSteer = true, InvertThrottleBrake = true }); r.St.SetOperator(Me);
            r.In.Axes[DriverActions.Steer] = 1f; r.In.Axes[DriverActions.Throttle] = 1f; r.A.Update(0.016f);
            Assert.AreEqual(-1f, r.A.Last.Steer); Assert.AreEqual(0f, r.A.Last.Throttle); Assert.AreEqual(1f, r.A.Last.Brake);
        }

        [Test] public void Digital_Keyboard_Fallback_Works_When_Service_Has_No_Axes()
        {
            var reg = new StationRegistry(); var st = new StationCore(StationId.Driver, reg); st.SetOperator(Me); var inp = new DigitalOnly(); var pushed = new List<DriverInput>();
            var a = new DriverInputAdapter(inp, Me, new CoreStation(st), pushed.Add, null, new DriverInputSettings { SmoothingSeconds = 0f });
            inp.Down.Add(DriverActions.Throttle); inp.Down.Add(DriverActions.SteerLeft); a.Update(0.016f);
            Assert.AreEqual(1f, a.Last.Throttle); Assert.AreEqual(-1f, a.Last.Steer); Assert.AreEqual(0f, a.Last.Brake);
        }

        // ---------------------------------------------------------------- HUD model
        sealed class Bus : IBusState
        {
            public float Kph; public int Chunk; public float T; public string Profile = "city";
            public Float3 Position => Float3.Zero; public Float3 Velocity => Float3.Zero; public Float3 LocalAcceleration => Float3.Zero; public Float3 LocalVelocity => Float3.Zero;
            public float YawDegrees => 0f; public float SpeedKph => Kph; public BusType Type => BusType.CityBus; public string HandlingProfileId => Profile; public uint Tick => 0; public int RouteChunk => Chunk; public float RouteT => T;
        }
        sealed class Route : IRouteSource
        {
            public List<float>[] Stops; public int N => Stops.Length;
            public string RouteId => "fake"; public int ChunkCount => N; public float TotalLengthMeters => N * 150f;
            public Result<ChunkInfo> GetChunk(int i) => i >= 0 && i < N ? Result<ChunkInfo>.Ok(new ChunkInfo { Index = i, LengthMeters = 150f }) : Result<ChunkInfo>.Fail(ErrorCode.NotFound, "chunk");
            public RoutePoint Sample(int c, float t) => default; public Float3 SampleCenterline(int c, float t) => Float3.Zero;
            public IReadOnlyList<float> StopPositions(int c) => Stops[c];
            public Result EnsureLoaded(int c) => Result.Ok; public bool IsLoaded(int c) => true; public void Release(int c) { }
            public Result Validate(List<string> issues) => Result.Ok;
        }
        static Route R(params float[][] s) { var r = new Route { Stops = new List<float>[s.Length] }; for (int i = 0; i < s.Length; i++) r.Stops[i] = new List<float>(s[i]); return r; }

        [Test] public void Hud_Speed_Limit_And_Over_Limit_States()
        {
            var m = new DriverHudModel(); var b = new Bus { Kph = 36f }; m.Update(b, null, 10f, false);   // limit 36 km/h
            Assert.AreEqual(36, m.SpeedKph); Assert.AreEqual(36, m.SpeedLimitKph); Assert.AreEqual(SpeedState.Near, m.SpeedState); Assert.IsTrue(m.OverLimitLine.IsEmpty);
            b.Kph = 20f; m.Update(b, null, 10f, false); Assert.AreEqual(SpeedState.Ok, m.SpeedState);
            b.Kph = 45f; m.Update(b, null, 10f, false); Assert.AreEqual(SpeedState.Over, m.SpeedState); Assert.AreEqual("hud.driver.over_limit", m.OverLimitLine.Key);
            b.Kph = 99f; m.Update(b, null, float.NaN, false); Assert.AreEqual(SpeedState.Ok, m.SpeedState, "NaN limit means no limit");
        }

        // host's speed (km/h), limit (m/s), expected shown speed, expected state
        [TestCase(0f, 10f, 0, SpeedState.Ok)] [TestCase(33f, 10f, 33, SpeedState.Near)] [TestCase(45f, 10f, 45, SpeedState.Over)]
        [TestCase(float.NaN, 10f, 0, SpeedState.Ok)] [TestCase(45f, 0f, 45, SpeedState.Ok)]
        public void A_Clients_Hud_Reads_The_Hosts_Speed(float kph, float limit, int shown, SpeedState state)
        {
            var m = new DriverHudModel(); m.Update(new Bus { Kph = 1f }, null, 20f, true);
            m.UpdateSeen(kph, "city", limit);
            Assert.AreEqual(shown, m.SpeedKph); Assert.AreEqual(state, m.SpeedState); Assert.AreEqual("hud.driver.profile.city", m.ProfileKey);
            Assert.IsTrue(m.DegradedLine.IsEmpty, "the client is not told about Clunky Auto"); Assert.IsFalse(m.HasNextStop);
        }

        [Test] public void Hud_Lines_Are_Keys_Only_Profile_And_Degraded()
        {
            var m = new DriverHudModel(); m.Update(new Bus { Kph = 10f, Profile = "highway" }, null, 20f, true);
            Assert.AreEqual("hud.speed", m.SpeedLine.Key); Assert.AreEqual("hud.driver.profile", m.ProfileLine.Key); Assert.AreEqual("hud.driver.profile.highway", m.ProfileLine.Args[0]);
            Assert.AreEqual("hud.driver.degraded", m.DegradedLine.Key); m.Update(new Bus { Kph = 10f }, null, 20f, false); Assert.IsTrue(m.DegradedLine.IsEmpty);
            Assert.AreEqual("hud.driver.no_stop", m.NextStopLine.Key);
        }

        [Test] public void Hud_Next_Stop_Distance_Same_Chunk_Later_Chunk_And_None()
        {
            var r = R(new[] { 0.2f, 0.8f }, new float[0], new[] { 0.5f });
            Assert.AreEqual(60f, DriverHudModel.DistanceToNextStop(new Bus { Chunk = 0, T = 0.4f }, r).Value, 1e-3f, "0.4 -> 0.8 of 150 m");
            Assert.AreEqual(30f + 150f + 75f, DriverHudModel.DistanceToNextStop(new Bus { Chunk = 0, T = 0.8f }, r).Value, 1e-3f, "passed the last stop of chunk 0: remainder + chunk 1 + half of chunk 2");
            Assert.IsNull(DriverHudModel.DistanceToNextStop(new Bus { Chunk = 2, T = 0.6f }, r));
            Assert.IsNull(DriverHudModel.DistanceToNextStop(null, r)); Assert.IsNull(DriverHudModel.DistanceToNextStop(new Bus(), null));
            var m = new DriverHudModel(); m.Update(new Bus { Chunk = 0, T = 0.4f }, r, 10f, false); Assert.IsTrue(m.HasNextStop); Assert.AreEqual(60, m.NextStopMeters); Assert.AreEqual("hud.stop_next", m.NextStopLine.Key);
        }
        // ---------------------------------------------------------------- gear line (manual gearbox option)
        [Test] public void Gear_Lines_Are_Empty_In_Automatic()
        {
            var m = new DriverHudModel(); Assert.IsTrue(m.GearLine.IsEmpty); Assert.IsTrue(m.GearAlertLine.IsEmpty);
            m.UpdateGear(false, 3, true, 1f); Assert.IsTrue(m.GearLine.IsEmpty, "automatic shows no gear"); Assert.IsTrue(m.GearAlertLine.IsEmpty);
            m.UpdateGear((DrivingController)null); Assert.IsTrue(m.GearLine.IsEmpty);
        }

        [Test] public void Gear_Line_Shows_The_Gear_Or_Neutral_In_Manual()
        {
            var m = new DriverHudModel(); m.UpdateGear(true, 3, false, 0.4f); Assert.AreEqual("hud.gear", m.GearLine.Key); Assert.AreEqual(3, m.GearLine.Args[0]); Assert.IsTrue(m.GearAlertLine.IsEmpty);
            m.UpdateGear(true, 0, false, 0.1f); Assert.AreEqual("hud.gear.neutral", m.GearLine.Key); Assert.IsTrue(m.GearAlertLine.IsEmpty);
            m.UpdateGear(true, -1, false, 0.1f); Assert.AreEqual("hud.gear.reverse", m.GearLine.Key);
            m.UpdateGear(true, -4, false, 0.1f); Assert.AreEqual("hud.gear.neutral", m.GearLine.Key, "a negative gear is neutral");
        }

        [Test] public void Gear_Alert_For_Stall_And_Redline_Replaces_The_Calm_Line()
        {
            var m = new DriverHudModel(); m.UpdateGear(true, 2, true, 0f); Assert.AreEqual("hud.gear.stalled", m.GearAlertLine.Key); Assert.IsTrue(m.GearLine.IsEmpty);
            m.UpdateGear(true, 0, true, 0f); Assert.AreEqual("hud.gear.stalled", m.GearAlertLine.Key);
            m.UpdateGear(true, 4, false, 0.99f); Assert.IsTrue(m.AtRedline); Assert.AreEqual("hud.gear", m.GearAlertLine.Key); Assert.AreEqual(4, m.GearAlertLine.Args[0]); Assert.IsTrue(m.GearLine.IsEmpty);
            m.UpdateGear(true, 4, false, 0.5f); Assert.IsFalse(m.AtRedline); Assert.IsTrue(m.GearAlertLine.IsEmpty); Assert.AreEqual("hud.gear", m.GearLine.Key);
            m.UpdateGear(true, 0, false, 1f); Assert.IsFalse(m.AtRedline, "neutral revving is not the limiter warning"); m.UpdateGear(true, 2, false, float.NaN); Assert.AreEqual(0f, m.Rpm01);
        }

        [Test] public void Gear_Line_Follows_A_Lever_Controller_And_A_Clients_Hud_Shows_None()
        {
            var route = new TerribleTransit.Routes.RouteSource("g", TerribleTransit.Routes.RouteBaker.BakeSpecs(new List<string> { "id: g0\nstart: [0,0,0]\ngenerate:\n  kind: straight\n" }).Value);
            var c = new DrivingController(new TerribleTransit.Sim.BusRouteFollower(route), TerribleTransit.Sim.HandlingProfiles.City); var m = new DriverHudModel();
            m.UpdateGear(c); Assert.IsTrue(m.GearLine.IsEmpty, "automatic"); c.SetManual(true); c.Tick(0.016f, new DriverCommand { Input = new DriverInput(), Valid = true }, 20f, 1f);
            m.UpdateGear(c); Assert.AreEqual("hud.gear.neutral", m.GearLine.Key);
            m.UpdateSeen(10f, "city", 10f); Assert.IsTrue(m.GearLine.IsEmpty); Assert.IsTrue(m.GearAlertLine.IsEmpty);
        }

    }
}
