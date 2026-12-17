using System;
using System.Collections.Generic;

namespace TerribleTransit.UI
{
    /// <summary>A localisable line: key plus format arguments. Empty key = hidden. The model never holds display text.</summary>
    public readonly struct HudText
    {
        public readonly string Key; public readonly object[] Args;
        public HudText(string key, params object[] args) { Key = key; Args = args ?? Array.Empty<object>(); }
        public bool IsEmpty => string.IsNullOrEmpty(Key);
        public static HudText None => default;
    }

    /// <summary>
    /// Generic model behind one station HUD panel (F03): for each element id of the HudPanelSpec, the line to show now.
    /// The station tasks (C11-C17) fill it from their own logic; until they do, only the static title and hint lines are shown.
    /// Pure C#, engine-free. Setting an id the panel does not have is an error (a typo must not silently hide a line).
    /// </summary>
    public sealed class StationHudModel
    {
        readonly HashSet<string> _ids = new HashSet<string>(StringComparer.Ordinal);
        readonly Dictionary<string, HudText> _lines = new Dictionary<string, HudText>(StringComparer.Ordinal);
        public HudPanelSpec Panel { get; }
        public int Version { get; private set; }

        public StationHudModel(HudPanelSpec panel)
        {
            Panel = panel ?? throw new ArgumentNullException(nameof(panel));
            foreach (var e in panel.Elements) _ids.Add(e.Id);
            Reset();
        }

        /// <summary>Restores the static lines: the element whose id ends in .title and .hint show their spec key, everything else is hidden.</summary>
        public void Reset()
        {
            _lines.Clear();
            foreach (var e in Panel.Elements)
                if (e.Id.EndsWith(".title", StringComparison.Ordinal) || e.Id.EndsWith(".hint", StringComparison.Ordinal)) _lines[e.Id] = new HudText(e.TextKey);
            Version++;
        }

        /// <summary>Shows the element's own key with these arguments (the usual case: "Fares: {0}").</summary>
        public void Show(string elementId, params object[] args)
        {
            Require(elementId); _lines[elementId] = new HudText(KeyOf(elementId), args); Version++;
        }

        public void Hide(string elementId) { Require(elementId); if (_lines.Remove(elementId)) Version++; }

        public HudText Line(string elementId) { Require(elementId); return _lines.TryGetValue(elementId, out var l) ? l : HudText.None; }

        string KeyOf(string id) { foreach (var e in Panel.Elements) if (e.Id == id) return e.TextKey; return null; }
        void Require(string id) { if (!_ids.Contains(id ?? "")) throw new ArgumentException("unknown HUD element '" + id + "' in panel " + Panel.Id); }
    }
}
