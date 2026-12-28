using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;

namespace TerribleTransit.UI
{
    /// <summary>Design tokens of "Toybox Transit" (Documentation/UI_DESIGN_SYSTEM.md). The wider palette is <see cref="UiPalette"/>.</summary>
    public static class UiTokens
    {
        // literal values: Tools/Validation/check_station_hud.py reads them from this line (the same colours as UiPalette Ink, Attention, Cream, Muted)
        public const uint Background = 0xFF15222B, Surface = 0xFF15222B, Accent = 0xFFFFB21F, Text = 0xFFF5F1E6, TextMuted = 0xFFB7C3CB, Danger = 0xFFFF6B5E;
        public static readonly int[] Spacing = { 0, 4, 8, 12, 16, 24, 32, 48 };       // px scale
        public static readonly int[] FontSizes = { 12, 14, 16, 20, 28, 40 };         // the indexed scale of HudCatalogue
        public const float MinTouchTargetPx = 44f, FocusRingPx = 3f;
    }

    public enum UiAction { Up, Down, Left, Right, Confirm, Back }

    /// <summary>Maps UI actions onto IInputService action ids; one set of ids serves controller and keyboard+mouse (the input service binds both).</summary>
    public sealed class UiInput
    {
        // built once: the menu asks every frame, and building the string each time allocated on every one (same order as UiAction)
        static readonly string[] Ids = { "ui.up", "ui.down", "ui.left", "ui.right", "ui.confirm", "ui.back" };
        public static string ActionId(UiAction a) => Ids[(int)a];
        readonly IInputService _input; readonly PlayerId _player;
        readonly Dictionary<UiAction, bool> _held = new Dictionary<UiAction, bool>();
        public UiInput(IInputService input, PlayerId player) { _input = input ?? throw new ArgumentNullException(nameof(input)); _player = player; }
        public string Glyph(UiAction a) => _input.GlyphFor(ActionId(a));
        /// <summary>True once per press (edge), so holding a key does not skip through the menu.</summary>
        public bool Pressed(UiAction a)
        {
            bool now = _input.Pressed(ActionId(a), _player); _held.TryGetValue(a, out bool was); _held[a] = now; return now && !was;
        }
    }

    public sealed class Focusable
    {
        public string Id; public bool Enabled = true; public Action OnConfirm;
        public string Up, Down, Left, Right;          // neighbour ids; null = stay
    }

    /// <summary>Directional focus navigation over an explicit graph (screens declare their neighbours). Disabled items are skipped.</summary>
    public sealed class UiNavigator
    {
        readonly Dictionary<string, Focusable> _items = new Dictionary<string, Focusable>(StringComparer.Ordinal);
        public string FocusedId { get; private set; }
        public event Action<string> FocusChanged; public event Action BackRequested;

        public Result Add(Focusable f)
        {
            if (f == null || string.IsNullOrEmpty(f.Id)) return Result.Fail(ErrorCode.InvalidArgument, "focusable needs an id");
            if (_items.ContainsKey(f.Id)) return Result.Fail(ErrorCode.Duplicate, f.Id);
            _items[f.Id] = f; if (FocusedId == null && f.Enabled) SetFocus(f.Id); return Result.Ok;
        }

        public Result SetFocus(string id)
        {
            if (!_items.TryGetValue(id ?? "", out var f)) return Result.Fail(ErrorCode.NotFound, id);
            if (!f.Enabled) return Result.Fail(ErrorCode.InvalidState, "disabled");
            if (FocusedId != id) { FocusedId = id; FocusChanged?.Invoke(id); }
            return Result.Ok;
        }

        /// <summary>Validate that every neighbour reference resolves (run in tests for each screen).</summary>
        public List<string> Validate()
        {
            var issues = new List<string>();
            foreach (var f in _items.Values) foreach (var n in new[] { f.Up, f.Down, f.Left, f.Right }) if (n != null && !_items.ContainsKey(n)) issues.Add(f.Id + " -> unknown " + n);
            if (_items.Count > 0 && FocusedId == null) issues.Add("nothing focusable");
            return issues;
        }

        public void Handle(UiAction a)
        {
            if (FocusedId == null) return;
            var cur = _items[FocusedId];
            switch (a)
            {
                case UiAction.Confirm: cur.OnConfirm?.Invoke(); return;
                case UiAction.Back: BackRequested?.Invoke(); return;
            }
            string next = a == UiAction.Up ? cur.Up : a == UiAction.Down ? cur.Down : a == UiAction.Left ? cur.Left : cur.Right;
            for (int hops = 0; next != null && _items.TryGetValue(next, out var f) && hops < _items.Count; hops++)
            {
                if (f.Enabled) { SetFocus(next); return; }
                next = a == UiAction.Up ? f.Up : a == UiAction.Down ? f.Down : a == UiAction.Left ? f.Left : f.Right;     // skip disabled item in the same direction
            }
        }

        /// <summary>Poll all actions from the input service once per frame.</summary>
        public void Poll(UiInput input) { foreach (UiAction a in Enum.GetValues(typeof(UiAction))) if (input.Pressed(a)) Handle(a); }
    }
}