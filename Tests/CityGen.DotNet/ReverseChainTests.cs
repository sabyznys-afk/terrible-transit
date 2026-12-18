using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Stations;

/// <summary>
/// Reversing through the chain a played game uses: the axis a held key or a pushed stick reads, DriverInputAdapter once per
/// frame (its real deadzone and smoothing), DrivingController, BusRouteFollower. The throttle is used first, as a player does.
/// </summary>
public class ReverseChainTests
{
    sealed class Axes : IInputService, IAxisInputSource
    {
        public float Throttle, Brake;
        public bool Pressed(string a, PlayerId p) => Axis(a, p) > 0.5f;
        public string GlyphFor(string a) => a;
        public float Axis(string a, PlayerId p) => a == DriverActions.Throttle ? Throttle : a == DriverActions.Brake ? Brake : 0f;
    }

    sealed class Seat : IStation
    {
        public StationId Id => StationId.Driver; public bool IsManned => true; public PlayerId Operator => new PlayerId(1); public float Efficiency => 1f;
        public Result SetOperator(PlayerId p) => Result.Ok; public void SetOperator(ulong p) { }
        public event System.Action<StationId, PlayerId, PlayerId> OperatorChanged { add { } remove { } }
    }

    [TestCase(1f, TestName = "Held_Key_Or_Trigger_Reverses")]
    [TestCase(0.75f, TestName = "Pad_Stick_Pulled_Back_Reverses")]
    public void Brake_After_Driving_Reverses(float pull)
    {
        var bus = FreeRoamCityTests.Bus("Stage3/RouteE_Quarry", out _, out _);
        var drive = new DrivingController(bus, TerribleTransit.Sim.HandlingProfiles.City);
        var axes = new Axes(); var command = default(DriverCommand);
        var input = new DriverInputAdapter(axes, new PlayerId(1), new Seat(), i => command = new DriverCommand { Input = i, Valid = true });
        void Play(float seconds)
        {
            for (int i = 0; i < (int)(seconds * 60f); i++) { input.Update(1f / 60f); drive.Tick(1f / 60f, command, 30f, 1f); }
        }

        axes.Throttle = 0.2f; Play(3f);
        axes.Throttle = 0f; axes.Brake = pull; Play(3f);                    // stops, waits, backs up
        Assert.IsTrue(bus.Reversing, "not reversing: throttle " + input.Last.Throttle + ", reverse input " + bus.ReverseInput);
        axes.Brake = 0f; Play(3f);
        Assert.AreEqual(0f, input.Last.Brake, "a released pedal reads exactly zero");
        Assert.IsFalse(bus.Reversing);
    }
}
