using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TerribleTransit.UI.Runtime
{
    /// <summary>
    /// F03: uGUI view of one station HUD panel (HudPanelSpec + StationHudModel). Built from code, 1280x800 reference, colours and sizes from UiTokens,
    /// every string through the translate function (ILocalization.T). Only Build/Render touch UnityEngine; the layout data and its checks are engine-free.
    /// CANDIDATE look, awaiting visual approval. Not yet wired into the game scene.
    /// </summary>
    public sealed class StationHudView : MonoBehaviour
    {
        public Canvas Canvas { get; private set; }
        public StationHudModel Model { get; private set; }
        public IReadOnlyDictionary<string, Text> Texts => _texts;
        readonly Dictionary<string, Text> _texts = new Dictionary<string, Text>(StringComparer.Ordinal);
        Func<string, string> _t; int _seen = -1;

        public static StationHudView Create(HudPanelSpec panel, Func<string, string> translate, Transform parent = null, bool overlay = true)
        {
            if (panel == null) throw new ArgumentNullException(nameof(panel));
            var root = HudUi.CreateCanvas("StationHud." + panel.Id, parent, overlay, 8, out var canvas);
            var v = root.gameObject.AddComponent<StationHudView>(); v.Canvas = canvas; v._t = translate ?? throw new ArgumentNullException(nameof(translate));
            v.Model = new StationHudModel(panel);
            if (panel.HasPlate) HudUi.AddPlate(root, "Plate", panel.Plate, UiTokens.Surface);
            foreach (var e in panel.Elements)
                v._texts[e.Id] = HudUi.AddText(root, e.Id, e.Rect, UiTokens.FontSizes[e.FontIndex], e.Color, TextAnchor.MiddleLeft);
            v.Render(); return v;
        }

        /// <summary>Call every frame or after model changes: refreshes only when the model changed.</summary>
        public void Render()
        {
            if (_seen == Model.Version) return; _seen = Model.Version;
            foreach (var e in Model.Panel.Elements)
            {
                var line = Model.Line(e.Id); var t = _texts[e.Id];
                t.gameObject.SetActive(!line.IsEmpty);
                if (!line.IsEmpty) { var s = HudUi.Format(_t, line); if (t.text != s) t.text = s; }
            }
        }
    }
}
