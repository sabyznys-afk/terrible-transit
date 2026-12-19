using TerribleTransit.Contracts;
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
            if (_missing) return 0f;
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
    /// Driver input from the legacy Input Manager (the project's active input handling), read through the player's key map.
    /// </summary>
    public sealed class KeyboardGamepadInput : IInputService, IAxisInputSource
    {
        /// <summary>True while a menu owns the keys: the controls then read as released.</summary>
        public System.Func<bool> Blocked;
        /// <summary>Key map to read; null means <see cref="KeyBindings.Active"/> (the saved settings).</summary>
        public KeyBindings Bindings;

        KeyBindings Map => Bindings ?? KeyBindings.Active;

        public float Axis(string action, PlayerId player)
        {
            if (Blocked != null && Blocked()) return 0f;
            var keys = Map;
            if (action == DriverActions.ShiftUp) return keys.Held(KeyBindings.ShiftUp) ? 1f : 0f;
            if (action == DriverActions.ShiftDown) return keys.Held(KeyBindings.ShiftDown) ? 1f : 0f;
            if (action == DriverActions.Clutch) return keys.Held(KeyBindings.Clutch) ? 1f : 0f;
            var drive = PlayerAxes.Drive(keys);
            if (action == DriverActions.Steer) return drive.x;
            if (action == DriverActions.Throttle) return Mathf.Max(0f, drive.y);
            if (action == DriverActions.Brake) return Mathf.Max(0f, -drive.y);
            return 0f;
        }

        public bool Pressed(string action, PlayerId player) => Axis(action, player) > 0.5f;
        public string GlyphFor(string action) => action == DriverActions.Steer ? Map.Keys("/", KeyBindings.SteerLeft, KeyBindings.SteerRight)
            : Map.Keys("/", action == DriverActions.Brake ? KeyBindings.Brake : KeyBindings.Throttle);
    }
}
