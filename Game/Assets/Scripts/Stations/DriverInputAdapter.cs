using System;
using TerribleTransit.Contracts;

namespace TerribleTransit.Stations
{
    /// <summary>Analogue axis access that the frozen IInputService contract does not offer (it only has Pressed/GlyphFor). An input service may implement this too; the adapter then reads real axes, otherwise it falls back to digital Pressed().</summary>
    public interface IAxisInputSource { float Axis(string action, PlayerId player); }

    /// <summary>Action ids for the driver station (keyboard and gamepad are both bound to these ids by the input service).</summary>
    public static class DriverActions
    {
        public const string Throttle = "drive.throttle", Brake = "drive.brake", Steer = "drive.steer";   // axes: throttle/brake 0..1, steer -1..+1
        public const string SteerLeft = "drive.steer.left", SteerRight = "drive.steer.right";            // digital fallback
        /// <summary>Manual gearbox (only acts on buses whose transmission is Manual): shift pulses (digital, edge detected here) and the clutch pedal (axis 0..1, or digital 0/1).</summary>
        public const string ShiftUp = "drive.shift.up", ShiftDown = "drive.shift.down", Clutch = "drive.clutch";
    }

    /// <summary>Tuning for DriverInputAdapter. PROVISIONAL values, to be tuned in playtests.</summary>
    public sealed class DriverInputSettings
    {
        public float Deadzone = 0.15f;            // raw |axis| below this reads as 0; the rest is rescaled to 0..1
        public float SmoothingSeconds = 0.08f;    // exponential smoothing time constant; 0 = off
        public bool InvertSteer, InvertThrottleBrake;   // invert steer sign / swap throttle and brake axes
    }

    /// <summary>
    /// Turns IInputService into DriverInput for the local player and pushes it only while that player is the DriverStation operator.
    /// Anyone else (or nobody) operating: nothing is pushed, the sink is cleared once and smoothing state resets, so the bus falls back to Clunky Auto.
    /// Pure C#: the Unity wrapper is DriverInputBehaviour.
    /// </summary>
    public sealed class DriverInputAdapter
    {
        readonly IInputService _input; readonly IAxisInputSource _axes; readonly IStation _station; readonly Action<DriverInput> _push; readonly Action _clear;
        float _thr, _brk, _steer; bool _active, _upWas, _downWas;
        public PlayerId LocalPlayer { get; set; }
        public DriverInputSettings Settings { get; }
        public DriverInput Last { get; private set; }
        public bool IsActive => _active;

        public DriverInputAdapter(IInputService input, PlayerId localPlayer, IStation driverStation, Action<DriverInput> push, Action clear = null, DriverInputSettings settings = null)
        {
            _input = input ?? throw new ArgumentNullException(nameof(input)); _station = driverStation ?? throw new ArgumentNullException(nameof(driverStation)); _push = push ?? throw new ArgumentNullException(nameof(push));
            _axes = input as IAxisInputSource; _clear = clear; LocalPlayer = localPlayer; Settings = settings ?? new DriverInputSettings();
        }

        public bool LocalPlayerIsOperator => !LocalPlayer.IsNone && _station.Operator == LocalPlayer;

        /// <summary>Call once per frame. Returns true when a command was pushed.</summary>
        public bool Update(float dt)
        {
            if (!LocalPlayerIsOperator)
            {
                if (_active) { _active = false; _thr = _brk = _steer = 0f; _upWas = _downWas = false; Last = default; _clear?.Invoke(); }
                return false;
            }
            _active = true;
            float thr = Read(DriverActions.Throttle, null, null), brk = Read(DriverActions.Brake, null, null), st = Read(DriverActions.Steer, DriverActions.SteerLeft, DriverActions.SteerRight);
            if (Settings.InvertThrottleBrake) { float t = thr; thr = brk; brk = t; }
            if (Settings.InvertSteer) st = -st;
            float k = Settings.SmoothingSeconds > 0f && dt > 0f && !float.IsNaN(dt) ? 1f - (float)Math.Exp(-dt / Settings.SmoothingSeconds) : 1f;
            _thr = Approach(_thr, thr, k); _brk = Approach(_brk, brk, k); _steer = Approach(_steer, st, k);
            bool up = _input.Pressed(DriverActions.ShiftUp, LocalPlayer), down = _input.Pressed(DriverActions.ShiftDown, LocalPlayer);
            float clutch = Num.Clamp01(Read(DriverActions.Clutch, null, null));
            Last = new DriverInput { Throttle = Num.Clamp01(_thr), Brake = Num.Clamp01(_brk), Steer = Num.Clamp(_steer, -1f, 1f), ShiftUp = up && !_upWas, ShiftDown = down && !_downWas, Clutch = clutch };
            _upWas = up; _downWas = down;
            _push(Last); return true;
        }

        /// <summary>Nearer than this the smoothed value is the target itself.</summary>
        public const float SettledWithin = 0.001f;

        // Exponential smoothing alone never arrives: a released pedal stayed a hair above 0 for good, and "throttle released"
        // (which reversing asks for) was then never true again.
        static float Approach(float value, float target, float k)
        {
            float next = value + (target - value) * k;
            return Math.Abs(target - next) < SettledWithin ? target : next;
        }

        /// <summary>Raw reading to a clean value: NaN/Inf to 0, clamp, deadzone with rescale. Analogue axis first, else digital action(s).</summary>
        float Read(string axisId, string negId, string posId)
        {
            float v;
            if (_axes != null) v = Sanitize(_axes.Axis(axisId, LocalPlayer));
            else if (negId != null) v = (_input.Pressed(posId, LocalPlayer) ? 1f : 0f) - (_input.Pressed(negId, LocalPlayer) ? 1f : 0f);
            else v = _input.Pressed(axisId, LocalPlayer) ? 1f : 0f;
            return ApplyDeadzone(v, Settings.Deadzone);
        }

        public static float Sanitize(float v) => float.IsNaN(v) || float.IsInfinity(v) ? 0f : Num.Clamp(v, -1f, 1f);
        public static float ApplyDeadzone(float v, float dz)
        {
            dz = Num.Clamp(dz, 0f, 0.95f); float a = Math.Abs(v); if (a <= dz) return 0f;
            return Math.Sign(v) * Math.Min(1f, (a - dz) / (1f - dz));
        }
    }
}
