#if ENABLE_INPUT_SYSTEM
using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;
using UnityEngine.InputSystem;

namespace TerribleTransit.Stations.InputBridge
{
    /// <summary>
    /// Thin IInputService over the Unity Input System with an action map defined in code (no InputActionAsset): keyboard + gamepad for the driver station and Interact.
    /// Serves the LOCAL player only: the PlayerId argument is accepted but not used to pick a device (remote players' input arrives over the network, not here).
    /// Compiled only when the project's Active Input Handling includes the Input System (ENABLE_INPUT_SYSTEM).
    /// </summary>
    public sealed class InputSystemInputService : IInputService, IAxisInputSource, IDisposable
    {
        readonly InputActionMap _map = new InputActionMap("Driver");
        readonly Dictionary<string, InputAction> _actions = new Dictionary<string, InputAction>(StringComparer.Ordinal);
        public const float PressedThreshold = 0.5f;

        public InputSystemInputService()
        {
            Add(DriverActions.Throttle, "<Keyboard>/w", "<Keyboard>/upArrow", "<Gamepad>/rightTrigger");
            Add(DriverActions.Brake, "<Keyboard>/s", "<Keyboard>/downArrow", "<Gamepad>/leftTrigger");
            var steer = _map.AddAction(DriverActions.Steer, InputActionType.Value, expectedControlLayout: "Axis");
            steer.AddCompositeBinding("1DAxis").With("Negative", "<Keyboard>/a").With("Positive", "<Keyboard>/d");
            steer.AddCompositeBinding("1DAxis").With("Negative", "<Keyboard>/leftArrow").With("Positive", "<Keyboard>/rightArrow");
            steer.AddBinding("<Gamepad>/leftStick/x");
            _actions[DriverActions.Steer] = steer;
            // manual gearbox: Z = shift down, X = shift up (layout independent, unused elsewhere), Left Shift (held) = clutch; pad: bumpers shift, d-pad down = clutch
            Add(DriverActions.ShiftDown, "<Keyboard>/z", "<Gamepad>/leftShoulder");
            Add(DriverActions.ShiftUp, "<Keyboard>/x", "<Gamepad>/rightShoulder");
            Add(DriverActions.Clutch, "<Keyboard>/leftShift", "<Gamepad>/dpad/down");
            Add(InteractionInput.InteractAction, "<Keyboard>/e", "<Gamepad>/buttonSouth");
            _map.Enable();
        }

        void Add(string id, params string[] paths)
        {
            var a = _map.AddAction(id, InputActionType.Value, expectedControlLayout: "Axis");
            foreach (var p in paths) a.AddBinding(p);
            _actions[id] = a;
        }

        public float Axis(string action, PlayerId player) => _actions.TryGetValue(action ?? "", out var a) ? a.ReadValue<float>() : 0f;

        public bool Pressed(string action, PlayerId player)
        {
            if (action == DriverActions.SteerLeft) return Axis(DriverActions.Steer, player) <= -PressedThreshold;
            if (action == DriverActions.SteerRight) return Axis(DriverActions.Steer, player) >= PressedThreshold;
            return _actions.TryGetValue(action ?? "", out var a) && a.ReadValue<float>() >= PressedThreshold;
        }

        public string GlyphFor(string action) => _actions.TryGetValue(action ?? "", out var a) ? a.GetBindingDisplayString() : "";
        public bool HasAction(string action) => _actions.ContainsKey(action ?? "");
        public void Dispose() { _map.Disable(); _map.Dispose(); }
    }
}
#endif
