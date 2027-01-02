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

        static readonly HashSet<KeyCode> Holding = new HashSet<KeyCode>();

        /// <summary>
        /// D-pad down as a key. The legacy input manager reports an XInput D-pad as an axis, not as buttons, so it is read from
        /// the "Pad DPad Y" axis and stands in for a pad button number that no common pad has.
        /// </summary>
        public const KeyCode PadDown = KeyCode.JoystickButton19;
        /// <summary>D-pad up, read the same way.</summary>
        public const KeyCode PadUp = KeyCode.JoystickButton18;
        /// <summary>D-pad right, read the same way from the "Pad DPad X" axis.</summary>
        public const KeyCode PadRight = KeyCode.JoystickButton17;

        static int _dpadFrame = -1;
        static int _dpadNow, _dpadWas; static bool _dpadMissing;
        static int _dpadSide, _dpadSideWas; static bool _dpadSideMissing;

        static void SampleDpad()
        {
            if (_dpadFrame == Time.frameCount) return;
            _dpadFrame = Time.frameCount; _dpadWas = _dpadNow; _dpadSideWas = _dpadSide;
            if (!_dpadSideMissing)
                try { _dpadSide = Input.GetAxisRaw("Pad DPad X") > 0.5f ? 1 : 0; } catch (ArgumentException) { _dpadSideMissing = true; }
            if (_dpadMissing) return;
            try { float y = Input.GetAxisRaw("Pad DPad Y"); _dpadNow = y < -0.5f ? -1 : y > 0.5f ? 1 : 0; } catch (ArgumentException) { _dpadMissing = true; }
        }

        static bool DpadHeld(KeyCode key)
        {
            if (key == PadRight) { SampleDpad(); return _dpadSide == 1; }
            int way = key == PadDown ? -1 : key == PadUp ? 1 : 0;
            if (way == 0) return false;
            SampleDpad(); return _dpadNow == way;
        }
        static bool DpadDown(KeyCode key) => DpadHeld(key) && (key == PadRight ? _dpadSideWas != _dpadSide : _dpadWas != _dpadNow);

        /// <summary>Set while the developer's fly camera has the keyboard and pad: the game reads nothing.</summary>
        public static bool Captured;

        /// <summary>Key went down this frame (real keyboard or a test's <see cref="Press"/>).</summary>
        public static bool Down(KeyCode key) => !Captured && (Input.GetKeyDown(key) || IsInjected(key) || DpadDown(key));

        /// <summary>Key is held this frame (real keyboard or a test's <see cref="Press"/>).</summary>
        public static bool Held(KeyCode key) => !Captured && (Input.GetKey(key) || IsInjected(key) || Holding.Contains(key) || DpadHeld(key));

        /// <summary>For tests: the key reads as pressed in the next frame's Update calls, and only in that frame.</summary>
        public static void Press(KeyCode key) => Injected[key] = Time.frameCount + 1;

        /// <summary>For tests: the key reads as held (not as newly pressed) until <see cref="Release"/> or <see cref="Reset"/>.</summary>
        public static void Hold(KeyCode key) => Holding.Add(key);
        public static void Release(KeyCode key) => Holding.Remove(key);

        /// <summary>For tests: forget every pressed and held key.</summary>
        public static void Reset() { Injected.Clear(); Holding.Clear(); }

        static bool IsInjected(KeyCode key) => Injected.Count > 0 && Injected.TryGetValue(key, out int frame) && frame == Time.frameCount;
    }

    /// <summary>
    /// Key help in the string tables: "[[action]]" reads as the key bound to that action now; "[[walk]]", "[[drive]]",
    /// "[[stations]]" and "[[menu.move]]" as the keys of the group. So every help line follows the player's key map.
    /// </summary>
    public static class KeyText
    {
        static readonly System.Text.RegularExpressions.Regex Token = new System.Text.RegularExpressions.Regex(@"\[\[([a-z0-9_.]+)\]\]");

        public static string Expand(string text) => Expand(text, KeyBindings.Active);

        public static string Expand(string text, KeyBindings keys)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf("[[", StringComparison.Ordinal) < 0) return text;
            return Token.Replace(text, m => Name(m.Groups[1].Value, keys));
        }

        static string Name(string token, KeyBindings keys)
        {
            string s;
            switch (token)
            {
                case "walk": s = keys.Keys("/", KeyBindings.WalkForward, KeyBindings.WalkLeft, KeyBindings.WalkBack, KeyBindings.WalkRight); break;
                case "drive": s = keys.Keys("/", KeyBindings.Throttle, KeyBindings.SteerLeft, KeyBindings.Brake, KeyBindings.SteerRight); break;
                case "stations": s = keys.Keys(" ", KeyBindings.GoStations); break;
                case "menu.move": s = keys.Keys("/", KeyBindings.MenuUp, KeyBindings.MenuDown); break;
                default: s = keys.Label(token); break;
            }
            return s.Length > 0 ? s : "-";
        }
    }

    /// <summary>
    /// F05 key remapping: action id -> primary (keyboard) and secondary (pad button, or a second keyboard key) key. Defaults are
    /// the keys the game used before remapping existed. Every button action can be rebound: station, walking, driving, station
    /// numbers, restart and the menu keys. Fixed, so that no map can lock a player out: Esc, Enter, the arrow keys (menus), pad
    /// Back / Start, the mouse, and in menus pad A / B. Sticks and mouse look are analogue and are not keys. Two actions may
    /// share a key only when they are never read together: driving and walking, or a menu key and a key of the game.
    /// Persisted as one string (see <see cref="Serialize"/>) in GameSettings.
    /// </summary>
    public sealed class KeyBindings
    {
        public const string StationAction = "station.action", StationSecond = "station.second", Seat = "station.seat",
            Grab = "bag.grab", Throw = "bag.throw", Pa = "station.pa", Gears = "drive.gears", Genre = "station.genre", Rest = "station.rest",
            Help = "hud.help", Ping = "hud.ping", View = "camera.view", Climb = "crew.climb", ShiftUp = "drive.shift_up", ShiftDown = "drive.shift_down", Clutch = "drive.clutch",
            BackToRoad = "drive.back_to_road", Emote = "crew.emote", Doors = "station.doors", LookBack = "view.back",
            IncidentNext = "trouble.next", IncidentDo = "trouble.do",
            /// <summary>Shows or puts away what the driving screen leaves out: the crew, the map, the counts, the level's rules.</summary>
            Details = "hud.details";
        public const string WalkForward = "walk.forward", WalkBack = "walk.back", WalkLeft = "walk.left", WalkRight = "walk.right", Sprint = "walk.sprint",
            Throttle = "drive.throttle", Brake = "drive.brake", SteerLeft = "drive.left", SteerRight = "drive.right",
            NextStation = "station.next", Restart = "shift.restart", MenuOpen = "menu.open",
            MenuUp = "menu.up", MenuDown = "menu.down", MenuConfirm = "menu.confirm", MenuBack = "menu.back";
        /// <summary>"Walk to station n" (the number keys), in ShiftHud.Order.</summary>
        public static readonly string[] GoStations = { "station.go1", "station.go2", "station.go3", "station.go4", "station.go5", "station.go6", "station.go7", "station.go8" };

        /// <summary>Every bindable action, in the order the Controls screen lists them.</summary>
        public static readonly string[] Actions =
        {
            StationAction, StationSecond, Seat, Grab, Throw, Pa, Gears, Genre, Rest, Help, View, Climb, ShiftUp, ShiftDown, Clutch, BackToRoad,
            Throttle, Brake, SteerLeft, SteerRight, WalkForward, WalkBack, WalkLeft, WalkRight, Sprint,
            "station.go1", "station.go2", "station.go3", "station.go4", "station.go5", "station.go6", "station.go7", "station.go8",
            NextStation, Restart, MenuOpen, MenuUp, MenuDown, MenuConfirm, MenuBack, Ping, Emote, Doors, LookBack, IncidentNext, IncidentDo, Details
        };

        public struct Pair { public KeyCode Primary, Secondary; public Pair(KeyCode p, KeyCode s) { Primary = p; Secondary = s; } }

        static readonly Dictionary<string, Pair> DefaultMap = new Dictionary<string, Pair>(StringComparer.Ordinal)
        {
            { StationAction, new Pair(KeyCode.Space, KeyCode.JoystickButton2) },
            { StationSecond, new Pair(KeyCode.F, KeyCode.JoystickButton3) },
            { Seat, new Pair(KeyCode.E, KeyCode.JoystickButton0) },
            { Grab, new Pair(KeyCode.G, KeyCode.JoystickButton1) },
            { Throw, new Pair(KeyCode.T, KeyCode.JoystickButton8) },
            { Pa, new Pair(KeyCode.J, KeyCode.None) },
            { Gears, new Pair(KeyCode.Q, KeyCode.None) },
            { Genre, new Pair(KeyCode.B, KeyCode.None) },
            { Rest, new Pair(KeyCode.K, KeyCode.None) },
            { Help, new Pair(KeyCode.H, KeyCode.None) },
            { Ping, new Pair(KeyCode.O, KeyCode.None) },
            { Emote, new Pair(KeyCode.U, KeyCode.None) },
            { Doors, new Pair(KeyCode.M, GameKeys.PadUp) },
            { Details, new Pair(KeyCode.Y, GameKeys.PadRight) },
            { View, new Pair(KeyCode.V, KeyCode.JoystickButton9) },
            { LookBack, new Pair(KeyCode.LeftControl, KeyCode.None) },
            { IncidentNext, new Pair(KeyCode.Alpha9, KeyCode.None) },
            { IncidentDo, new Pair(KeyCode.Alpha0, KeyCode.None) },
            { Climb, new Pair(KeyCode.C, KeyCode.JoystickButton4) },
            { ShiftUp, new Pair(KeyCode.X, KeyCode.None) },
            { ShiftDown, new Pair(KeyCode.Z, KeyCode.None) },
            { Clutch, new Pair(KeyCode.LeftShift, KeyCode.None) },
            { BackToRoad, new Pair(KeyCode.L, GameKeys.PadDown) },
            { Throttle, new Pair(KeyCode.W, KeyCode.UpArrow) },
            { Brake, new Pair(KeyCode.S, KeyCode.DownArrow) },
            { SteerLeft, new Pair(KeyCode.A, KeyCode.LeftArrow) },
            { SteerRight, new Pair(KeyCode.D, KeyCode.RightArrow) },
            { WalkForward, new Pair(KeyCode.W, KeyCode.UpArrow) },
            { WalkBack, new Pair(KeyCode.S, KeyCode.DownArrow) },
            { WalkLeft, new Pair(KeyCode.A, KeyCode.LeftArrow) },
            { WalkRight, new Pair(KeyCode.D, KeyCode.RightArrow) },
            { Sprint, new Pair(KeyCode.LeftShift, KeyCode.None) },
            { "station.go1", new Pair(KeyCode.Alpha1, KeyCode.None) },
            { "station.go2", new Pair(KeyCode.Alpha2, KeyCode.None) },
            { "station.go3", new Pair(KeyCode.Alpha3, KeyCode.None) },
            { "station.go4", new Pair(KeyCode.Alpha4, KeyCode.None) },
            { "station.go5", new Pair(KeyCode.Alpha5, KeyCode.None) },
            { "station.go6", new Pair(KeyCode.Alpha6, KeyCode.None) },
            { "station.go7", new Pair(KeyCode.Alpha7, KeyCode.None) },
            { "station.go8", new Pair(KeyCode.Alpha8, KeyCode.None) },
            { NextStation, new Pair(KeyCode.Tab, KeyCode.JoystickButton5) },
            { Restart, new Pair(KeyCode.R, KeyCode.None) },
            { MenuOpen, new Pair(KeyCode.N, KeyCode.None) },
            { MenuUp, new Pair(KeyCode.W, KeyCode.None) },
            { MenuDown, new Pair(KeyCode.S, KeyCode.None) },
            { MenuConfirm, new Pair(KeyCode.Space, KeyCode.None) },
            { MenuBack, new Pair(KeyCode.Backspace, KeyCode.None) },
        };

        static readonly HashSet<KeyCode> ReservedKeys = new HashSet<KeyCode>
        {
            KeyCode.Escape, KeyCode.Return, KeyCode.KeypadEnter,
            KeyCode.UpArrow, KeyCode.DownArrow, KeyCode.LeftArrow, KeyCode.RightArrow,
            KeyCode.JoystickButton6, KeyCode.JoystickButton7,
            KeyCode.Mouse0, KeyCode.Mouse1, KeyCode.Mouse2, KeyCode.Mouse3, KeyCode.Mouse4, KeyCode.Mouse5, KeyCode.Mouse6,
        };

        static bool IsMenuKey(string a) => a == MenuUp || a == MenuDown || a == MenuConfirm || a == MenuBack;
        static bool IsDriving(string a) => a.StartsWith("drive.", StringComparison.Ordinal);
        static bool IsWalking(string a) => a.StartsWith("walk.", StringComparison.Ordinal);
        /// <summary>Moving, choosing a station, restart and opening the menu: another action asking for their key is told it is reserved.</summary>
        static bool IsCore(string a) => IsWalking(a) || a == Throttle || a == Brake || a == SteerLeft || a == SteerRight
            || a.StartsWith("station.go", StringComparison.Ordinal) || a == Restart || a == MenuOpen;

        /// <summary>Whether two actions can be read in the same moment, so that they must not share a key.</summary>
        public static bool Overlap(string a, string b)
        {
            if (IsMenuKey(a) || IsMenuKey(b)) return (IsMenuKey(a) || a == MenuOpen) && (IsMenuKey(b) || b == MenuOpen);
            return !(IsDriving(a) && IsWalking(b) || IsWalking(a) && IsDriving(b));
        }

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

        /// <summary>The first other action that would be read together with <paramref name="action"/> and uses <paramref name="key"/>, or null.</summary>
        public string UsedBy(KeyCode key, string action)
        {
            if (key == KeyCode.None) return null;
            foreach (var a in Actions)
            {
                if (a == action || action != null && !Overlap(action, a)) continue;
                var p = Get(a); if (p.Primary == key || p.Secondary == key) return a;
            }
            return null;
        }

        public enum BindResult { Ok, UnknownAction, Reserved, Conflict }

        static bool IsPadButton(KeyCode k) => k >= KeyCode.JoystickButton0 && k <= KeyCode.JoystickButton19;

        /// <summary>
        /// Bind one slot. Refuses fixed keys, the keys of moving, stations, restart and the menu key (Reserved), and keys another
        /// action uses (Conflict); <paramref name="conflictWith"/> names the owner when there is one. KeyCode.None clears the slot.
        /// </summary>
        public BindResult TryBind(string action, bool secondary, KeyCode key, out string conflictWith)
        {
            conflictWith = null;
            if (action == null || !DefaultMap.ContainsKey(action)) return BindResult.UnknownAction;
            // the menu's own keys (open, up, down, confirm, back) can be moved but never emptied
            if (key == KeyCode.None && (IsMenuKey(action) || action == MenuOpen) && (secondary ? Get(action).Primary : Get(action).Secondary) == KeyCode.None)
                return BindResult.Reserved;
            if (IsReserved(key) || IsMenuKey(action) && (key == KeyCode.JoystickButton0 || key == KeyCode.JoystickButton1)) return BindResult.Reserved;
            conflictWith = UsedBy(key, action);
            if (conflictWith != null) return IsCore(conflictWith) ? BindResult.Reserved : BindResult.Conflict;
            var p = Get(action); var d = DefaultOf(action);
            if (secondary) p.Secondary = key;
            else
            {
                p.Primary = key;
                // a second keyboard key of the default map (the arrows) goes with the default key, not with a new one
                if (d.Secondary != KeyCode.None && !IsPadButton(d.Secondary))
                {
                    if (key == d.Primary && p.Secondary == KeyCode.None) p.Secondary = d.Secondary;
                    else if (key != d.Primary && p.Secondary == d.Secondary) p.Secondary = KeyCode.None;
                }
            }
            if (p.Primary != KeyCode.None && p.Primary == p.Secondary) { conflictWith = action; return BindResult.Conflict; }
            _map[action] = p;
            return BindResult.Ok;
        }

        /// <summary>Every key that two actions read together, as "key: actionA, actionB" (a saved map edited by hand may hold them).</summary>
        public List<string> Conflicts()
        {
            var issues = new List<string>();
            for (int i = 0; i < Actions.Length; i++)
                for (int j = i + 1; j < Actions.Length; j++)
                {
                    if (!Overlap(Actions[i], Actions[j])) continue;
                    var a = Get(Actions[i]); var b = Get(Actions[j]);
                    foreach (var k in new[] { a.Primary, a.Secondary })
                        if (k != KeyCode.None && (b.Primary == k || b.Secondary == k)) issues.Add(k + ": " + Actions[i] + ", " + Actions[j]);
                }
            issues.Sort(StringComparer.Ordinal);
            return issues;
        }

        /// <summary>The bound keys of an action as the player reads them: "Space / Pad 2"; empty when nothing is bound.</summary>
        public string Label(string action)
        {
            var p = Get(action);
            string keys = KeyName(p.Primary);
            if (p.Secondary != KeyCode.None) keys += (keys.Length > 0 ? " / " : "") + KeyName(p.Secondary);
            return keys;
        }

        /// <summary>The first key of each action, joined: "W/A/S/D", "1 2 3".</summary>
        public string Keys(string separator, params string[] actions)
        {
            var sb = new StringBuilder();
            foreach (var a in actions)
            {
                var p = Get(a);
                if (sb.Length > 0) sb.Append(separator);
                sb.Append(KeyName(p.Primary != KeyCode.None ? p.Primary : p.Secondary));
            }
            return sb.ToString();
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
            // Q became the gear selector: a saved map still holding PA's old default moves PA to its new key
            var pa = b.Get(Pa); var gears = b.Get(Gears);
            if (pa.Primary == KeyCode.Q && gears.Primary == KeyCode.Q) { pa.Primary = b.UsedBy(DefaultOf(Pa).Primary, Pa) == null ? DefaultOf(Pa).Primary : KeyCode.None; b._map[Pa] = pa; }
            if (gears.Primary == DefaultOf(Gears).Primary && b.UsedBy(gears.Primary, Gears) != null)
            { gears.Primary = KeyCode.None; b._map[Gears] = gears; }
            // Tab became the next station key after saved maps could already hold it: the player's own binding keeps it
            var next = b.Get(NextStation);
            if (next.Primary == DefaultOf(NextStation).Primary && b.UsedBy(next.Primary, NextStation) != null)
            { next.Primary = KeyCode.None; b._map[NextStation] = next; }
            // and the emote key
            var emote = b.Get(Emote);
            if (emote.Primary == DefaultOf(Emote).Primary && b.UsedBy(emote.Primary, Emote) != null)
            { emote.Primary = KeyCode.None; b._map[Emote] = emote; }
            // and the door button
            var doors = b.Get(Doors);
            if (doors.Primary == DefaultOf(Doors).Primary && b.UsedBy(doors.Primary, Doors) != null)
            { doors.Primary = KeyCode.None; b._map[Doors] = doors; }
            // and the look-back key
            var rear = b.Get(LookBack);
            if (rear.Primary == DefaultOf(LookBack).Primary && b.UsedBy(rear.Primary, LookBack) != null)
            { rear.Primary = KeyCode.None; b._map[LookBack] = rear; }
            // and the two incident keys
            foreach (var a in new[] { IncidentNext, IncidentDo })
            {
                var mine = b.Get(a);
                if (mine.Primary == DefaultOf(a).Primary && b.UsedBy(mine.Primary, a) != null) { mine.Primary = KeyCode.None; b._map[a] = mine; }
            }
            // and the details key and its pad direction
            var details = b.Get(Details);
            if (details.Primary == DefaultOf(Details).Primary && b.UsedBy(details.Primary, Details) != null) { details.Primary = KeyCode.None; b._map[Details] = details; }
            if (details.Secondary == GameKeys.PadRight && b.UsedBy(GameKeys.PadRight, Details) != null) { details.Secondary = KeyCode.None; b._map[Details] = details; }
            // so did "back to the road"
            var home = b.Get(BackToRoad);
            if (home.Primary == DefaultOf(BackToRoad).Primary && b.UsedBy(home.Primary, BackToRoad) != null)
            { home.Primary = KeyCode.None; b._map[BackToRoad] = home; }
            // the pad's button for it: an action the player put on that button keeps it; otherwise a map saved before it existed gets it
            bool given = b.UsedBy(GameKeys.PadDown, BackToRoad) != null;
            if (given && home.Secondary == GameKeys.PadDown) { home.Secondary = KeyCode.None; b._map[BackToRoad] = home; }
            else if (!given && home.Secondary == KeyCode.None) { home.Secondary = GameKeys.PadDown; b._map[BackToRoad] = home; }
            // a hand-edited save cannot leave a menu key empty either
            foreach (var a in new[] { MenuOpen, MenuUp, MenuDown, MenuConfirm, MenuBack })
                if (b.Primary(a) == KeyCode.None && b.Secondary(a) == KeyCode.None) b._map[a] = DefaultOf(a);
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
            if (k == GameKeys.PadDown) return "D-pad Down";
            if (k == GameKeys.PadUp) return "D-pad Up";
            if (k == GameKeys.PadRight) return "D-pad Right";
            string s = k.ToString();
            if (s.StartsWith("JoystickButton", StringComparison.Ordinal)) return "Pad " + s.Substring(14);
            if (s.StartsWith("Alpha", StringComparison.Ordinal)) return s.Substring(5);
            if (s.EndsWith("Arrow", StringComparison.Ordinal)) return s.Substring(0, s.Length - 5);          // "Down", as the menus call it
            return s;
        }
    }
}
