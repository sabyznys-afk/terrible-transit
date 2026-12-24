using System.Collections.Generic;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Routes;
using TerribleTransit.Sim;
using TerribleTransit.Stations;

namespace TerribleTransit.Game.Tests
{
    /// <summary>Nobody at the wheel: the bus stops at the next stop and waits, serves it, and moves on by one only when told to.</summary>
    public class UnmannedStopTests
    {
        const float Dt = 1f / 60f;
        static readonly float[] Stops = { 150f, 300f, 450f };

        sealed class Rig
        {
            public readonly DrivingController Drive; public readonly DemoShift Shift = new DemoShift(Stops); public readonly UnmannedStop Rule = new UnmannedStop();
            public float At { get; private set; }
            public float Speed => Drive.Bus.SpeedKph / 3.6f;

            public void Run(float seconds, bool rule = true)
            {
                for (float t = 0f; t < seconds; t += Dt)
                {
                    Drive.AutoCapMps = rule ? Rule.Cap(At, Speed, Stops, Shift.Served) : float.PositiveInfinity;
                    if (Shift.Door.State != DoorState.Closed) Drive.Tick(Dt, default, 0f, StationRules.ClunkyAutoEfficiency);
                    else Drive.Tick(Dt, default, 13.9f, StationRules.ClunkyAutoEfficiency);
                    float before = At;
                    At = 0f; var b = Drive.Bus;
                    for (int c = 0; c < b.RouteChunk; c++) At += Length(c);
                    At += b.RouteT * Length(b.RouteChunk);
                    Assert.GreaterOrEqual(At, before - 0.01f);
                    Shift.Tick(Dt, At, Speed, b);
                }
            }
            float Length(int chunk) => _route.GetChunk(chunk).Value.LengthMeters;

            readonly IRouteSource _route;
            Rig(IRouteSource route) { _route = route; Drive = new DrivingController(new BusRouteFollower(route), HandlingProfiles.City); }
            public static Rig Make()
            {
                var specs = new List<string> { "id: r0\nstart: [0,0,0]\ngenerate:\n  kind: straight\n" };
                for (int i = 1; i < 5; i++) specs.Add("id: r" + i + "\ngenerate:\n  kind: straight\n");
                return new Rig(new RouteSource("r", RouteBaker.BakeSpecs(specs).Value));
            }
        }

        // a new leg can have fewer stops than the one the target was chosen on
        [Test] public void A_Shorter_List_Of_Stops_Is_Chosen_From_Afresh()
        {
            var rule = new UnmannedStop();
            rule.Cap(400f, 0f, Stops, i => false);
            Assert.AreEqual(2, rule.Target);
            Assert.DoesNotThrow(() => rule.Cap(0f, 0f, new[] { 150f }, i => false));
            Assert.AreEqual(0, rule.Target);
        }

        [Test] public void It_Stops_At_The_Next_Stop_Serves_It_And_Waits()
        {
            var rig = Rig.Make();
            rig.Run(60f);
            Assert.AreEqual(150f, rig.At, DemoShift.DockDistanceM);
            Assert.AreEqual(0f, rig.Speed, 0.05f);
            Assert.IsTrue(rig.Rule.Waiting);
            Assert.IsTrue(rig.Shift.Served(0), "the door opened and the stop counted");
            Assert.AreEqual(0, rig.Shift.Missed);
            float stood = rig.At;
            rig.Run(120f);
            Assert.AreEqual(stood, rig.At, 0.5f, "it does not roll on once the stop is done");
        }

        [Test] public void Told_To_Drive_On_It_Takes_The_Following_Stop_And_Misses_None()
        {
            var rig = Rig.Make();
            rig.Run(60f);
            rig.Rule.DriveOn();
            rig.Run(60f);
            Assert.AreEqual(300f, rig.At, DemoShift.DockDistanceM);
            Assert.IsTrue(rig.Shift.Served(1));
            Assert.AreEqual(0, rig.Shift.Missed);
        }

        [Test] public void A_Stop_Too_Close_To_Halt_At_Is_Left_For_The_Next_One()
        {
            var rule = new UnmannedStop();
            Assert.Greater(rule.Cap(150f + DemoShift.DockDistanceM - 2f, 10f, Stops, _ => false), 0f);
            Assert.AreEqual(1, rule.Target);
        }

        [Test] public void With_No_Stop_Left_Or_Off_The_Road_It_Just_Stops()
        {
            var rule = new UnmannedStop();
            Assert.AreEqual(0f, rule.Cap(100f, 8f, Stops, _ => true));
            Assert.AreEqual(-1, rule.Target);
            Assert.AreEqual(0f, new UnmannedStop().Cap(100f, 8f, Stops, _ => false, onRoad: false));
        }

        [Test] public void The_Cap_Is_For_Clunky_Auto_Only()
        {
            var rig = Rig.Make();
            rig.Drive.AutoCapMps = 0f;
            var cmd = new DriverCommand { Input = new DriverInput { Throttle = 0.3f }, Valid = true };
            for (int i = 0; i < 120; i++) rig.Drive.Tick(Dt, cmd, 13.9f, 1f);
            Assert.Greater(rig.Speed, 1f, "a player at the wheel is not held back");
        }
    }
}
