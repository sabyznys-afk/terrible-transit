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
        public float Axis(string action, PlayerId player)
        {
            if (action == DriverActions.Steer) return Input.GetAxisRaw("Horizontal");
            float v = Input.GetAxisRaw("Vertical");
            if (action == DriverActions.Throttle) return Mathf.Max(0f, v);
            if (action == DriverActions.Brake) return Mathf.Max(0f, -v);
            return 0f;
        }

        public bool Pressed(string action, PlayerId player) => Axis(action, player) > 0.5f;
        public string GlyphFor(string action) => action == DriverActions.Steer ? "A/D" : action == DriverActions.Brake ? "S" : "W";
    }
}
