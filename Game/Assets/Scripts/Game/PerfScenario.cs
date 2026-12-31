using System;
using TerribleTransit.Contracts;
using TerribleTransit.Stations;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// Extra loads for -ttPerf: -ttPerfScenario brake (pull away, brake as hard as the bus can, again), swerve (free roam,
    /// following the route and swinging from side to side) or damaged (a wrecked bus driving as -ttPerf drives).
    /// Without the switch nothing here does anything.
    /// </summary>
    public static class PerfScenario
    {
        public const string Switch = "-ttPerfScenario";

        sealed class Input : IInputService, IAxisInputSource
        {
            public float Throttle = 0.35f, Brake, Steer;
            public float Axis(string action, PlayerId p) =>
                action == DriverActions.Throttle ? Throttle : action == DriverActions.Brake ? Brake : action == DriverActions.Steer ? Steer : 0f;
            public bool Pressed(string action, PlayerId p) => Axis(action, p) > 0.5f;
            public string GlyphFor(string action) => action;
        }

        static Input _input;
        static float _age, _phaseAt, _hardest, _last;
        static bool _braking;
        static int _stops, _hits;

        public static string Name
        {
            get
            {
                var a = Environment.GetCommandLineArgs();
                int i = Array.IndexOf(a, Switch);
                var name = i >= 0 && i + 1 < a.Length ? a[i + 1] : "";
                return name == "brake" || name == "swerve" || name == "damaged" ? name : "";
            }
        }

        /// <summary>The input to spawn the measured bus with: the probe's own one unless a scenario drives.</summary>
        public static IInputService Start(DemoGame game, IInputService otherwise)
        {
            _input = null; _age = _phaseAt = _hardest = _last = 0f; _braking = false; _stops = _hits = 0;
            if (Name == "brake" || Name == "swerve") return _input = new Input();
            return otherwise;
        }

        /// <summary>Once, when the bus and its riders are there.</summary>
        public static void SetUp(DemoGame game)
        {
            if (Name != "damaged") return;
            while (_hits < 4) game.Shift.Damage.Collision(1f, _hits++ % 2 == 0 ? 1 : -1);
            game.Batter();
        }

        public static void Tick(DemoGame game)
        {
            if (_input == null || game.Bus == null) return;
            var bus = game.Bus.Controller.Bus;
            float dt = Time.deltaTime, v = bus.SignedSpeedMps;
            _age += dt;
            if (dt > 0f && _braking) _hardest = Mathf.Max(_hardest, (_last - v) / dt);
            _last = v;
            if (Name == "brake")
            {
                if (!_braking && (v * 3.6f > 40f || _age - _phaseAt > 9f)) { _braking = true; _phaseAt = _age; }
                else if (_braking && v < 0.3f && _age - _phaseAt > 1f) { _braking = false; _phaseAt = _age; _stops++; }
                _input.Throttle = _braking ? 0f : 1f;
                _input.Brake = _braking && v > 0.15f ? 1f : 0f;
                return;
            }
            _input.Throttle = v * 3.6f < 30f ? 0.7f : 0.3f;
            var p = RouteScenery.Point(game.Route, Mathf.Min(game.Route.TotalLengthMeters, game.BusDistance + 12f), RouteScenery.LaneOffsetM, 0f, out _);
            float a = SmokeDriver.Bearing(bus.Position.X, bus.Position.Z, bus.YawDegrees * Mathf.Deg2Rad, p.x, p.z);
            _input.Steer = Mathf.Clamp(a * 2.5f + 0.5f * Mathf.Sin(_age * Mathf.PI * 0.5f), -1f, 1f);
        }

        /// <summary>Fields for the probe's report.</summary>
        public static string Json(DemoGame game)
        {
            var c = System.Globalization.CultureInfo.InvariantCulture;
            return "\"scenario\":\"" + Name + "\",\"weather\":\"" + ToyboxWeatherName() + "\",\"hardStops\":" + _stops
                + ",\"peakDecelMps2\":" + _hardest.ToString("0.00", c) + ",\"health\":" + game.BusHealth01.ToString("0.00", c);
        }

        static string ToyboxWeatherName() => TerribleTransit.WN.ToyboxWeather.Requested();
    }
}
