using TerribleTransit.Contracts;
using TerribleTransit.Sim;
using TerribleTransit.Stations;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// Movement from the player's bound keys plus the analogue left stick ("Stick X"/"Stick Y" in the Input Manager, stick only,
    /// so that a rebound key does not leave the old one working).
    /// </summary>
    public static class PlayerAxes
    {
        /// <summary>F05: the pad's sticks trade places (move and steer on the right, look on the left). GameSettings sets it.</summary>
        public static bool SwapSticks;
        /// <summary>F05: looking up and down is turned round, for the mouse and the pad. GameSettings sets it.</summary>
        public static bool InvertLook;
        /// <summary>What a vertical look reading is multiplied by.</summary>
        public static float LookYSign => InvertLook ? -1f : 1f;

        /// <summary>The Input Manager axis to read for <paramref name="axis"/> when the sticks are swapped or not.</summary>
        public static string AxisName(string axis, bool swap)
        {
            if (!swap) return axis;
            switch (axis)
            {
                case "Stick X": return "Look Pad X";
                case "Stick Y": return "Look Pad Y";
                case "Look Pad X": return "Stick X";
                case "Look Pad Y": return "Stick Y";
                default: return axis;
            }
        }

        static bool _missing;
        /// <summary>A stick axis as the player arranged the sticks; 0 in a build that lacks the axes.</summary>
        public static float Stick(string axis)
        {
            if (_missing || GameKeys.Captured) return 0f;
            try { return Input.GetAxisRaw(AxisName(axis, SwapSticks)); } catch (System.ArgumentException) { _missing = true; return 0f; }
        }

        static float Pair(KeyBindings keys, string plus, string minus, string stick) =>
            Mathf.Clamp((keys.Held(plus) ? 1f : 0f) - (keys.Held(minus) ? 1f : 0f) + Stick(stick), -1f, 1f);

        /// <summary>x right, y forward.</summary>
        public static Vector2 Walk(KeyBindings keys) => new Vector2(
            Pair(keys, KeyBindings.WalkRight, KeyBindings.WalkLeft, "Stick X"), Pair(keys, KeyBindings.WalkForward, KeyBindings.WalkBack, "Stick Y"));

        /// <summary>x right, y throttle (negative: brake).</summary>
        public static Vector2 Drive(KeyBindings keys) => new Vector2(
            Pair(keys, KeyBindings.SteerRight, KeyBindings.SteerLeft, "Stick X"), Pair(keys, KeyBindings.Throttle, KeyBindings.Brake, "Stick Y"));
    }

    /// <summary>
    /// F07: the pad's bumpers shift gears (LB down, RB up) only while the player sits at the wheel with the manual gearbox on. At every
    /// other moment LB is "climb" and RB is "next station", so those two actions give the bumpers up while the claim lasts and take
    /// them back when the player leaves the wheel or turns the manual box off. Pure logic, so it can be tested without a pad.
    /// </summary>
    public static class PadGearShift
    {
        /// <summary>Left bumper (legacy Input Manager joystick button 4): shift down.</summary>
        public const KeyCode ShiftDownButton = KeyCode.JoystickButton4;
        /// <summary>Right bumper (legacy Input Manager joystick button 5): shift up.</summary>
        public const KeyCode ShiftUpButton = KeyCode.JoystickButton5;

        /// <summary>True when the bumpers mean "shift": seated as the driver and the manual gearbox is active.</summary>
        public static bool Claims(bool seatedAsDriver, bool manualGearboxActive) => seatedAsDriver && manualGearboxActive;

        public static bool IsBumper(KeyCode key) => key == ShiftDownButton || key == ShiftUpButton;

        /// <summary>Whether a key slot of another action still counts: a bumper does not while <paramref name="claimed"/>.</summary>
        public static bool Counts(KeyCode key, bool claimed) => key != KeyCode.None && !(claimed && IsBumper(key));

        /// <summary>Action went down this frame, ignoring bumper slots while the bumpers shift gears.</summary>
        public static bool Down(KeyBindings keys, string action, bool claimed)
        {
            var p = keys.Get(action);
            return Counts(p.Primary, claimed) && GameKeys.Down(p.Primary) || Counts(p.Secondary, claimed) && GameKeys.Down(p.Secondary);
        }

        /// <summary>Action is held this frame, ignoring bumper slots while the bumpers shift gears.</summary>
        public static bool Held(KeyBindings keys, string action, bool claimed)
        {
            var p = keys.Get(action);
            return Counts(p.Primary, claimed) && GameKeys.Held(p.Primary) || Counts(p.Secondary, claimed) && GameKeys.Held(p.Secondary);
        }
    }

    /// <summary>
    /// F07 controller completeness: every bindable action either has a default pad button in <see cref="KeyBindings"/> or is listed here
    /// with the reason it does not (analogue stick or trigger, context bumpers, fixed menu button, or an open gap). A test keeps the
    /// two lists in step, so a new action cannot be added without deciding how a pad reaches it.
    /// </summary>
    public static class PadCoverage
    {
        public const string Stick = "analogue: left stick (move, steer, throttle, brake); the keys are the keyboard alternative";
        public const string Bumpers = "pad: LB shift down / RB shift up, only while seated as driver with the manual gearbox (PadGearShift)";
        public const string FixedMenu = "pad: menu buttons are fixed on purpose (stick or D-pad, A confirm, B back, Start / Back open the menu)";
        public const string Gap = "GAP: no default pad button; every free pad button is taken, so it needs a design decision (D-pad pseudo-keys or a chord)";

        /// <summary>Actions with no default pad button on the secondary slot, and why.</summary>
        public static readonly System.Collections.Generic.IReadOnlyDictionary<string, string> NoDefaultPadButton =
            new System.Collections.Generic.Dictionary<string, string>(System.StringComparer.Ordinal)
        {
            { KeyBindings.ShiftUp, Bumpers }, { KeyBindings.ShiftDown, Bumpers },
            { KeyBindings.IncidentNext, "every pad button is taken: D-pad up chooses an answer away from the wheel and the doors" },
            { KeyBindings.IncidentDo, "every pad button is taken: D-pad down gives the chosen answer away from the wheel and the doors" },
            { KeyBindings.Clutch, "lever mode has no clutch pedal (the manual box shifts without grinding); the pad needs none" },
            { KeyBindings.Throttle, Stick }, { KeyBindings.Brake, Stick }, { KeyBindings.SteerLeft, Stick }, { KeyBindings.SteerRight, Stick },
            { KeyBindings.WalkForward, Stick }, { KeyBindings.WalkBack, Stick }, { KeyBindings.WalkLeft, Stick }, { KeyBindings.WalkRight, Stick },
            { "station.go1", "pad: RB (next station) cycles through every station in order" }, { "station.go2", "pad: RB (next station) cycles through every station in order" },
            { "station.go3", "pad: RB (next station) cycles through every station in order" }, { "station.go4", "pad: RB (next station) cycles through every station in order" },
            { "station.go5", "pad: RB (next station) cycles through every station in order" }, { "station.go6", "pad: RB (next station) cycles through every station in order" },
            { "station.go7", "pad: RB (next station) cycles through every station in order" }, { "station.go8", "pad: RB (next station) cycles through every station in order" },
            { KeyBindings.Restart, "keyboard only: restarting a shift is a deliberate, confirmed action (R twice); the menu offers it to a pad" },
            { KeyBindings.MenuOpen, "pad: Start and Back open the menu (fixed)" },
            { KeyBindings.MenuUp, FixedMenu }, { KeyBindings.MenuDown, FixedMenu }, { KeyBindings.MenuConfirm, FixedMenu }, { KeyBindings.MenuBack, FixedMenu },
            { KeyBindings.Pa, Gap }, { KeyBindings.Sprint, Gap }, { KeyBindings.Gears, "pad: the bumpers shift while the manual gearbox is on; the selector needs the mouse" }, { KeyBindings.Genre, Gap }, { KeyBindings.Rest, Gap }, { KeyBindings.Help, Gap }, { KeyBindings.Ping, Gap }, { KeyBindings.Emote, Gap }, { KeyBindings.LookBack, Gap },
        };
    }

    /// <summary>
    /// Driver input from the legacy Input Manager (the project's active input handling), read through the player's key map.
    /// </summary>
    public sealed class KeyboardGamepadInput : IInputService, IAxisInputSource
    {
        /// <summary>True while a menu owns the keys: the controls then read as released.</summary>
        public System.Func<bool> Blocked;
        /// <summary>Key map to read; null means <see cref="KeyBindings.Active"/> (the saved settings).</summary>
        public KeyBindings Bindings;
        /// <summary>F07: true while the pad's bumpers shift gears (seated as driver, manual gearbox); see <see cref="PadGearShift"/>. Null: never.</summary>
        public System.Func<bool> BumpersShift;

        readonly HoldToggle _clutchToggle = new HoldToggle();
        readonly PedalRamp _throttlePedal = PedalRamp.Throttle(), _brakePedal = PedalRamp.Brake();
        static readonly float Deadzone = new DriverInputSettings().Deadzone;
        KeyBindings Map => Bindings ?? KeyBindings.Active;

        public float Axis(string action, PlayerId player)
        {
            if (Blocked != null && Blocked()) { _clutchToggle.Reset(); _throttlePedal.Reset(); _brakePedal.Reset(); return 0f; }
            var keys = Map;
            bool bumpers = BumpersShift != null && BumpersShift();
            if (action == DriverActions.ShiftUp) return keys.Held(KeyBindings.ShiftUp) || bumpers && GameKeys.Held(PadGearShift.ShiftUpButton) ? 1f : 0f;
            if (action == DriverActions.ShiftDown) return keys.Held(KeyBindings.ShiftDown) || bumpers && GameKeys.Held(PadGearShift.ShiftDownButton) ? 1f : 0f;
            if (action == DriverActions.Clutch) return _clutchToggle.Update(keys.Held(KeyBindings.Clutch), Time.frameCount) ? 1f : 0f;     // F05: a toggle when the hold-or-toggle setting is on
            if (action == DriverActions.Steer) return PlayerAxes.Drive(keys).x;
            if (action == DriverActions.Throttle) return Pedal(keys, false);
            if (action == DriverActions.Brake) return Pedal(keys, true);
            return 0f;
        }

        // The stick is read as it is; a key moves a pedal that travels (PedalRamp). With both keys down the brake wins: that is
        // the foot that has to work in an emergency.
        float Pedal(KeyBindings keys, bool brake)
        {
            bool stop = keys.Held(KeyBindings.Brake), go = keys.Held(KeyBindings.Throttle) && !stop;
            float level = brake ? _brakePedal.Update(stop, Time.time) : _throttlePedal.Update(go, Time.time);
            float key = level > 0f ? Deadzone + (1f - Deadzone) * level : 0f;      // the adapter takes the dead zone off again
            float stick = PlayerAxes.Stick("Stick Y");
            return Mathf.Clamp01(Mathf.Max(key, brake ? -stick : stick));
        }

        public bool Pressed(string action, PlayerId player) => Axis(action, player) > 0.5f;
        public string GlyphFor(string action) => action == DriverActions.Steer ? Map.Keys("/", KeyBindings.SteerLeft, KeyBindings.SteerRight)
            : Map.Keys("/", action == DriverActions.Brake ? KeyBindings.Brake : KeyBindings.Throttle);
    }
}
