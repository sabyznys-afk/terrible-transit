using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Game;

namespace TerribleTransit.Events.EditModeTests
{
    /// <summary>
    /// B04: one SIMULATED hour (216,000 steps at 60 Hz) of the game's own shift, roughly driven, with the budget the game uses. Tumbling figures are
    /// modelled as the crowd counts them (no physics here: the Unity PlayMode soak covers PhysX).
    /// </summary>
    public sealed class ShiftBodyBudgetSoakTests
    {
        sealed class Rough : IBusState
        {
            public Float3 Position => default; public Float3 Velocity => default; public Float3 LocalVelocity => default;
            public Float3 LocalAcceleration { get; set; }
            public float YawDegrees => 0f; public float SpeedKph => 0f;
            public BusType Type => BusType.CityBus; public string HandlingProfileId => "default";
            public uint Tick => 0; public int RouteChunk => 0; public float RouteT => 0f;
        }

        [Test] public void One_Hour_Of_Shifts_Never_Exceeds_60_Dynamic_Roots()
        {
            const int Steps = 60 * 60 * 60; const float Dt = 1f / 60f;
            var rnd = new System.Random(4); var bus = new Rough(); var stops = new[] { 100f, 300f, 500f, 700f, 900f };
            DemoShift shift = null; float at = 0f, speed = 0f, dwell = 0f; int shifts = 0, max = 0, active = 0, tumbles = 0; long checks = 0;
            for (int step = 0; step < Steps; step++)
            {
                if (shift == null || shift.Finished) { if (shift != null) checks += shift.Bodies.Checks; shift = new DemoShift(stops, (ulong)++shifts, true, 8, 14); at = 0f; }
                // dock at each stop and wait there while people get on
                if (dwell <= 0f && shift.NextStop >= 0 && at >= shift.StopDistance(shift.NextStop)) { at = shift.StopDistance(shift.NextStop); dwell = 25f; }
                bool stopped = dwell > 0f; if (stopped) dwell -= Dt;
                speed = stopped ? 0f : 12f; at += speed * Dt;
                bus.LocalAcceleration = new Float3(0f, 0f, step % 240 < 60 ? 6f : 0f);
                shift.Tick(Dt, at, speed, bus);
                if (rnd.Next(20) == 0)
                {
                    int id = PassengerCrowdIds.Base + rnd.Next(1, 80);
                    if (rnd.Next(3) == 0) shift.Bodies.Release(id); else if (shift.Bodies.TryAcquire(BodyKind.LooseObject, id, 0, out _)) tumbles++;
                }
                Assert.AreEqual(0, shift.Bodies.InvariantViolations, "step " + step);
                if (shift.Bodies.DynamicRoots > max) max = shift.Bodies.DynamicRoots;
                if (shift.Bodies.Count(BodyKind.ActivePassenger) > active) active = shift.Bodies.Count(BodyKind.ActivePassenger);
            }
            checks += shift.Bodies.Checks;
            TestContext.WriteLine("B04 shift soak: " + shifts + " shifts, " + checks + " budget checks, max dynamic roots " + max + ", max active passengers " + active);
            Assert.LessOrEqual(max, BodyBudgetLimits.Total);
            Assert.Greater(tumbles, 0); Assert.Greater(active, 0, "the simulation promoted through the same budget");
        }

        static class PassengerCrowdIds { public const int Base = 3000000; }      // PassengerCrowd.RagdollRootIdBase (not compiled without Unity)
    }
}
