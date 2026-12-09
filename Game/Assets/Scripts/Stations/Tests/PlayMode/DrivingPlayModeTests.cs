using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Routes;
using TerribleTransit.Sim;
using UnityEngine;
using UnityEngine.TestTools;

namespace TerribleTransit.Stations.PlayModeTests
{
    /// <summary>C10 scene tests: real GameObjects and Unity's FixedUpdate loop, not a hand-written tick loop.</summary>
    public class DrivingPlayModeTests
    {
        static readonly int[] Turns = { 0, 0, 30, -30, 0, 45, 0, -45, 0, 20, -20, 0 };
        float _oldFixed, _oldScale; readonly List<GameObject> _objs = new List<GameObject>();

        [SetUp] public void SetUp() { _oldFixed = Time.fixedDeltaTime; _oldScale = Time.timeScale; Time.fixedDeltaTime = 1f / 60f; Time.timeScale = 4f; }
        [TearDown] public void TearDown() { Time.fixedDeltaTime = _oldFixed; Time.timeScale = _oldScale; foreach (var o in _objs) if (o) Object.Destroy(o); _objs.Clear(); }

        static RouteSource Route()
        {
            var specs = new List<string>(); for (int i = 0; i < Turns.Length; i++) specs.Add((i == 0 ? "id: p0\nstart: [0,0,0]\n" : "id: p" + i + "\n") + (Turns[i] == 0 ? "generate:\n  kind: straight\n" : "generate:\n  kind: arc\n  turn_degrees: " + Turns[i] + "\n"));
            return new RouteSource("scene", RouteBaker.BakeSpecs(specs).Value);
        }
        BusDriveBehaviour Spawn(HandlingProfile p, RouteSource r) { var g = new GameObject("bus_" + p.Id); _objs.Add(g); var b = g.AddComponent<BusDriveBehaviour>(); b.Init(r, p); return b; }
        static IEnumerator Sim(float seconds, System.Action each = null) { float t = 0f; while (t < seconds) { yield return new WaitForFixedUpdate(); t += Time.fixedDeltaTime; each?.Invoke(); } }

        [UnityTest] public IEnumerator Bus_Follows_Route_Centreline_Within_Lane_While_Driven_Through_Curves()
        {
            var r = Route(); var bus = Spawn(HandlingProfiles.City, r); float worst = 0f; bus.PushInput(new DriverInput { Throttle = 0.6f });
            yield return Sim(40f, () => { bus.PushInput(new DriverInput { Throttle = 0.6f }); var b = bus.Controller.Bus; var c = r.Sample(b.RouteChunk, b.RouteT).Position; var d = new Vector3(bus.transform.position.x - c.X, 0f, bus.transform.position.z - c.Z).magnitude; if (d > worst) worst = d; });
            Debug.Log($"C10 PlayMode (MEASURED): City bus, 40 s sim, 0.6 throttle: reached chunk {bus.Controller.Bus.RouteChunk}, worst distance from centreline {worst:0.000} m");
            Assert.Greater(bus.Controller.Bus.RouteChunk, 0); Assert.LessOrEqual(worst, BusRouteFollower.LaneHalfWidthM + 0.01f); Assert.IsFalse(float.IsNaN(bus.transform.position.x));
        }

        [UnityTest] public IEnumerator Steering_Input_Moves_The_Real_Transform_Sideways_And_Centres_Again()
        {
            var r = Route(); var bus = Spawn(HandlingProfiles.City, r); yield return Sim(6f, () => bus.PushInput(new DriverInput { Throttle = 0.3f }));
            Vector3 Lat() { var b = bus.Controller.Bus; var c = r.Sample(b.RouteChunk, b.RouteT).Position; return bus.transform.position - new Vector3(c.X, c.Y, c.Z); }
            Assert.Less(Lat().magnitude, 0.01f); yield return Sim(3f, () => bus.PushInput(new DriverInput { Throttle = 0.3f, Steer = 1f })); Assert.AreEqual(BusRouteFollower.LaneHalfWidthM, Lat().magnitude, 0.05f);
            yield return Sim(3f, () => bus.PushInput(new DriverInput { Throttle = 0.3f, Steer = 0f })); Assert.Less(Lat().magnitude, 0.05f);
        }

        [UnityTest] public IEnumerator Throttle_Accelerates_And_Brake_Stops_The_Real_Bus()
        {
            var bus = Spawn(HandlingProfiles.Minibus, Route()); yield return Sim(2f, () => bus.PushInput(new DriverInput { Throttle = 1f })); float v1 = bus.Controller.Bus.SpeedKph / 3.6f; Assert.Greater(v1, 3f); Assert.LessOrEqual(v1, HandlingProfiles.Minibus.MaxAccelMps2 * 2f + 0.2f);
            yield return Sim(8f, () => bus.PushInput(new DriverInput { Brake = 1f })); Assert.AreEqual(0f, bus.Controller.Bus.SpeedKph, 0.01f);
        }

        [UnityTest] public IEnumerator Handling_Profiles_Change_The_Measured_Response_In_The_Scene()
        {
            var r = Route(); var mini = Spawn(HandlingProfiles.Minibus, r); var hw = Spawn(HandlingProfiles.Highway, r);
            System.Action push = () => { mini.PushInput(new DriverInput { Throttle = 1f, Steer = 1f }); hw.PushInput(new DriverInput { Throttle = 1f, Steer = 1f }); };
            yield return Sim(0.6f, push); float om = mini.Controller.Bus.LateralOffsetM, oh = hw.Controller.Bus.LateralOffsetM; Assert.Greater(om, oh + 0.3f, "minibus steers faster (0.6 s into the manoeuvre)"); yield return Sim(4.4f, push);
            float vm = mini.Controller.Bus.SpeedKph / 3.6f, vh = hw.Controller.Bus.SpeedKph / 3.6f; Debug.Log($"C10 PlayMode (MEASURED): after 5 s full throttle+steer: minibus {vm:0.00} m/s offset at 0.6 s {om:0.00} m; highway {vh:0.00} m/s offset at 0.6 s {oh:0.00} m");
            Assert.Greater(vm, vh + 0.5f);
        }

        [UnityTest] public IEnumerator Stale_Input_Degrades_To_Clunky_Auto_And_Recovers()
        {
            var bus = Spawn(HandlingProfiles.City, Route()); bus.SpeedLimitMps = 10f; yield return Sim(2f, () => bus.PushInput(new DriverInput { Throttle = 1f })); Assert.IsFalse(bus.Controller.Degraded);
            yield return Sim(2f); Assert.IsTrue(bus.Controller.Degraded, "no input for 2 s"); yield return Sim(8f); Assert.AreEqual(6f, bus.Controller.Bus.SpeedKph / 3.6f, 0.1f);
            yield return Sim(0.5f, () => bus.PushInput(new DriverInput { Throttle = 1f })); Assert.IsFalse(bus.Controller.Degraded);
        }

        [UnityTest] public IEnumerator Driver_Station_Operator_Switches_Between_Player_Control_And_Clunky_Auto()
        {
            var bus = Spawn(HandlingProfiles.City, Route()); bus.SpeedLimitMps = 10f; var st = bus.gameObject.AddComponent<DriverStation>(); st.Init(new StationRegistry()); bus.Station = st;
            yield return Sim(8f, () => bus.PushInput(new DriverInput { Throttle = 1f })); Assert.AreEqual(6f, bus.Controller.Bus.SpeedKph / 3.6f, 0.1f, "unmanned: Clunky Auto 60 percent of limit, player input ignored");
            Assert.IsTrue(st.SetOperator(new PlayerId(1)).IsOk); yield return Sim(6f, () => bus.PushInput(new DriverInput { Throttle = 1f })); Assert.Greater(bus.Controller.Bus.SpeedKph / 3.6f, 10f, "manned: the player can exceed the limit");
            st.SetOperator(PlayerId.None); yield return Sim(8f, () => bus.PushInput(new DriverInput { Throttle = 1f })); Assert.AreEqual(6f, bus.Controller.Bus.SpeedKph / 3.6f, 0.1f, "player leaves: back to Clunky Auto");
        }
        [UnityTest] public IEnumerator Destroying_The_Bus_Mid_Drive_Leaves_No_Errors()
        {
            var bus = Spawn(HandlingProfiles.City, Route()); yield return Sim(1f, () => bus.PushInput(new DriverInput { Throttle = 1f })); Object.Destroy(bus.gameObject); yield return null; yield return Sim(0.5f); Assert.IsTrue(bus == null);
        }
    }
}