using TerribleTransit.Contracts;
using TerribleTransit.Stations;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// Driver input from the legacy Input Manager (the project's active input handling), so no project setting has to change.
    /// "Horizontal"/"Vertical" are bound by Unity to A/D/W/S, the arrow keys and the gamepad left stick.
    /// </summary>
    public sealed class KeyboardGamepadInput : IInputService, IAxisInputSource
    {
        /// <summary>True while a menu owns the keys: the controls then read as released.</summary>
        public System.Func<bool> Blocked;

        public float Axis(string action, PlayerId player)
        {
            if (Blocked != null && Blocked()) return 0f;
            if (action == DriverActions.Steer) return Input.GetAxisRaw("Horizontal");
            if (action == DriverActions.ShiftUp) return GameKeys.Held(KeyCode.X) ? 1f : 0f;
            if (action == DriverActions.ShiftDown) return GameKeys.Held(KeyCode.Z) ? 1f : 0f;
            if (action == DriverActions.Clutch) return GameKeys.Held(KeyCode.LeftShift) ? 1f : 0f;
            float v = Input.GetAxisRaw("Vertical");
            if (action == DriverActions.Throttle) return Mathf.Max(0f, v);
            if (action == DriverActions.Brake) return Mathf.Max(0f, -v);
            return 0f;
        }

        public bool Pressed(string action, PlayerId player) => Axis(action, player) > 0.5f;
        public string GlyphFor(string action) => action == DriverActions.Steer ? "A/D" : action == DriverActions.Brake ? "S" : "W";
    }
}
