using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// The one place the menu and the depot read the keys they share (Esc, N, pad Start), so a PlayMode test can press a key through
    /// the same path a player's key takes. <see cref="Press"/> makes a key count as pressed for exactly one frame, the next one.
    /// </summary>
    public static class GameKeys
    {
        static readonly Dictionary<KeyCode, int> Injected = new Dictionary<KeyCode, int>();

        /// <summary>Key went down this frame (real keyboard or a test's <see cref="Press"/>).</summary>
        public static bool Down(KeyCode key) => Input.GetKeyDown(key) || IsInjected(key);

        /// <summary>Key is held this frame (real keyboard or a test's <see cref="Press"/>).</summary>
        public static bool Held(KeyCode key) => Input.GetKey(key) || IsInjected(key);

        /// <summary>For tests: the key reads as pressed in the next frame's Update calls, and only in that frame.</summary>
        public static void Press(KeyCode key) => Injected[key] = Time.frameCount + 1;

        /// <summary>For tests: forget every pressed key.</summary>
        public static void Reset() => Injected.Clear();

        static bool IsInjected(KeyCode key) => Injected.Count > 0 && Injected.TryGetValue(key, out int frame) && frame == Time.frameCount;
    }

    /// <summary>
    /// F05 key remapping: action id -> primary (keyboard) and secondary (gamepad) key. Defaults are the keys the game used before
    /// remapping existed. Keys the menus and walking need (Esc, Enter, N, W A S D, arrows, 1-8, R, pad Start/Back, mouse) are
    /// reserved and cannot be bound. A key may serve only one action: <see cref="TryBind"/> refuses a conflict and names it.
    /// Persisted as one string (see <see cref="Serialize"/>) in GameSettings.
    /// </summary>
    public sealed class KeyBindings
    {
        public const string StationAction = "station.action", StationSecond = "station.second", Seat = "station.seat",
            Grab = "bag.grab", Throw = "bag.throw", Pa = "station.pa", Genre = "station.genre", Rest = "station.rest",
            Help = "hud.help", View = "camera.view", Climb = "crew.climb", ShiftUp = "drive.shift_up", ShiftDown = "drive.shift_down", Clutch = "drive.clutch";

        /// <summary>Every bindable action, in the order the Controls screen lists them.</summary>
        public static readonly string[] Actions = { StationAction, StationSecond, Seat, Grab, Throw, Pa, Genre, Rest, Help, View, Climb, ShiftUp, ShiftDown, Clutch };

        public struct Pair { public KeyCode Primary, Secondary; public Pair(KeyCode p, KeyCode s) { Primary = p; Secondary = s; } }

        static readonly Dictionary<string, Pair> DefaultMap = new Dictionary<string, Pair>(StringComparer.Ordinal)
        {
            { StationAction, new Pair(KeyCode.Space, KeyCode.JoystickButton2) },
            { StationSecond, new Pair(KeyCode.F, KeyCode.JoystickButton3) },
            { Seat, new Pair(KeyCode.E, KeyCode.JoystickButton0) },
            { Grab, new Pair(KeyCode.G, KeyCode.JoystickButton1) },
            { Throw, new Pair(KeyCode.T, KeyCode.JoystickButton8) },
            { Pa, new Pair(KeyCode.Q, KeyCode.None) },
            { Genre, new Pair(KeyCode.B, KeyCode.None) },
            { Rest, new Pair(KeyCode.K, KeyCode.None) },
            { Help, new Pair(KeyCode.H, KeyCode.None) },
            { View, new Pair(KeyCode.V, KeyCode.JoystickButton9) },
            { Climb, new Pair(KeyCode.C, KeyCode.JoystickButton4) },
            { ShiftUp, new Pair(KeyCode.X, KeyCode.None) },
            { ShiftDown, new Pair(KeyCode.Z, KeyCode.None) },
            { Clutch, new Pair(KeyCode.LeftShift, KeyCode.None) },
        };

        static readonly HashSet<KeyCode> ReservedKeys = new HashSet<KeyCode>
        {
            KeyCode.Escape, KeyCode.Return, KeyCode.KeypadEnter, KeyCode.N, KeyCode.R, KeyCode.W, KeyCode.A, KeyCode.S, KeyCode.D,
            KeyCode.UpArrow, KeyCode.DownArrow, KeyCode.LeftArrow, KeyCode.RightArrow,
            KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3, KeyCode.Alpha4, KeyCode.Alpha5, KeyCode.Alpha6, KeyCode.Alpha7, KeyCode.Alpha8,
            KeyCode.JoystickButton5, KeyCode.JoystickButton6, KeyCode.JoystickButton7,
            KeyCode.Mouse0, KeyCode.Mouse1, KeyCode.Mouse2, KeyCode.Mouse3, KeyCode.Mouse4, KeyCode.Mouse5, KeyCode.Mouse6,
        };

        /// <summary>The binding the whole game reads (KeyboardGamepadInput). GameSettings.Load points it at the player's saved map.
        /// Declared after DefaultMap and ReservedKeys on purpose: static initialisers run in source order.</summary>
        public static KeyBindings Active = Defaults();

        readonly Dictionary<string, Pair> _map = new Dictionary<string, Pair>(StringComparer.Ordinal);

        public static KeyBindings Defaults() { var b = new KeyBindings(); b.ResetToDefaults(); return b; }
        public static bool IsReserved(KeyCode key) => ReservedKeys.Contains(key);
        public static Pair DefaultOf(string action) => DefaultMap.TryGetValue(action ?? "", out var p) ? p : new Pair(KeyCode.None, KeyCode.None);

        public void ResetToDefaults() { _map.Clear(); foreach (var kv in DefaultMap) _map[kv.Key] = kv.Value; }

        public Pair Get(string action) => _map.TryGetValue(action ?? "", out var p) ? p : new Pair(KeyCode.None, KeyCode.None);
        public KeyCode Primary(string action) => Get(action).Primary;
        public KeyCode Secondary(string action) => Get(action).Secondary;

        /// <summary>The action (other than <paramref name="except"/>) that already uses <paramref name="key"/> in either slot, or null.</summary>
        public string UsedBy(KeyCode key, string except = null)
        {
            if (key == KeyCode.None) return null;
            foreach (var a in Actions)
            {
                if (a == except) continue;
                var p = Get(a); if (p.Primary == key || p.Secondary == key) return a;
            }
            return null;
        }

        public enum BindResult { Ok, UnknownAction, Reserved, Conflict }

        /// <summary>Bind one slot. Refuses reserved keys and keys another action uses (<paramref name="conflictWith"/> names it). KeyCode.None clears the slot.</summary>
        public BindResult TryBind(string action, bool secondary, KeyCode key, out string conflictWith)
        {
            conflictWith = null;
            if (action == null || !DefaultMap.ContainsKey(action)) return BindResult.UnknownAction;
            if (IsReserved(key)) return BindResult.Reserved;
            conflictWith = UsedBy(key, action);
            if (conflictWith != null) return BindResult.Conflict;
            var p = Get(action);
            if (secondary) p.Secondary = key; else p.Primary = key;
            if (p.Primary != KeyCode.None && p.Primary == p.Secondary) { conflictWith = action; return BindResult.Conflict; }
            _map[action] = p;
            return BindResult.Ok;
        }

        /// <summary>Every key that two or more slots share, as "key: actionA, actionB" (a saved map edited by hand may hold them).</summary>
        public List<string> Conflicts()
        {
            var users = new Dictionary<KeyCode, List<string>>();
            foreach (var a in Actions)
            {
                var p = Get(a);
                foreach (var k in new[] { p.Primary, p.Secondary })
                {
                    if (k == KeyCode.None) continue;
                    if (!users.TryGetValue(k, out var l)) users[k] = l = new List<string>();
                    l.Add(a);
                }
            }
            var issues = new List<string>();
            foreach (var kv in users) if (kv.Value.Count > 1) issues.Add(kv.Key + ": " + string.Join(", ", kv.Value));
            issues.Sort(StringComparer.Ordinal);
            return issues;
        }

        public bool Held(string action) { var p = Get(action); return HeldKey(p.Primary) || HeldKey(p.Secondary); }
        public bool Down(string action) { var p = Get(action); return DownKey(p.Primary) || DownKey(p.Secondary); }
        static bool HeldKey(KeyCode k) => k != KeyCode.None && GameKeys.Held(k);
        static bool DownKey(KeyCode k) => k != KeyCode.None && GameKeys.Down(k);

        /// <summary>"action=Primary,Secondary;..." with KeyCode names; only slots that differ from the default are written.</summary>
        public string Serialize()
        {
            var sb = new StringBuilder();
            foreach (var a in Actions)
            {
                var p = Get(a); var d = DefaultOf(a);
                if (p.Primary == d.Primary && p.Secondary == d.Secondary) continue;
                if (sb.Length > 0) sb.Append(';');
                sb.Append(a).Append('=').Append(p.Primary).Append(',').Append(p.Secondary);
            }
            return sb.ToString();
        }

        /// <summary>Reads <see cref="Serialize"/> output. Unknown actions, unknown key names and reserved keys are ignored (the default stays);
        /// if what is left has conflicts the whole map falls back to defaults, so a bad save can never lock a player out.</summary>
        public static KeyBindings Parse(string text)
        {
            var b = Defaults();
            if (string.IsNullOrEmpty(text)) return b;
            foreach (var part in text.Split(';'))
            {
                int eq = part.IndexOf('='); if (eq <= 0) continue;
                string action = part.Substring(0, eq).Trim();
                if (!DefaultMap.ContainsKey(action)) continue;
                var keys = part.Substring(eq + 1).Split(',');
                var p = b.Get(action);
                if (keys.Length > 0 && TryKey(keys[0], out var k0)) p.Primary = k0;
                if (keys.Length > 1 && TryKey(keys[1], out var k1)) p.Secondary = k1;
                b._map[action] = p;
            }
            if (b.Conflicts().Count > 0) b.ResetToDefaults();
            return b;
        }

        static bool TryKey(string s, out KeyCode key)
        {
            key = KeyCode.None;
            s = (s ?? "").Trim();
            if (s.Length == 0 || char.IsDigit(s[0]) || s[0] == '-') return false;     // names only, never raw numbers
            if (!Enum.TryParse(s, false, out key) || !Enum.IsDefined(typeof(KeyCode), key)) return false;
            return !IsReserved(key);
        }

        /// <summary>Short name of a key for the Controls screen ("Space", "Pad 2"); empty for none.</summary>
        public static string KeyName(KeyCode k)
        {
            if (k == KeyCode.None) return "";
            string s = k.ToString();
            if (s.StartsWith("JoystickButton", StringComparison.Ordinal)) return "Pad " + s.Substring(14);
            if (s.StartsWith("Alpha", StringComparison.Ordinal)) return s.Substring(5);
            return s;
        }
    }
}
