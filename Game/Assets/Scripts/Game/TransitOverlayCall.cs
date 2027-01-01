using TerribleTransit.UI;
using TerribleTransit.UI.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace TerribleTransit.Game
{
    /// <summary>The decision card under the line's row.</summary>
    public sealed partial class TransitOverlay
    {
        const float CallTop = 214f, CallHeight = 190f;

        RectTransform _call;
        Text _callText;

        partial void BuildCall(RectTransform root)
        {
            _call = UiKit.Node(root, "Call", UiKit.Top, new Vector2(0f, -CallTop), new Vector2(Width, CallHeight));
            var plate = UiKit.Box(_call, "plate", UiKit.Top, Vector2.zero, new Vector2(Width, CallHeight), UiPalette.InkSunken, UiMetrics.RadiusLarge);
            UiKit.Outline(plate, UiPalette.Amber, UiMetrics.RadiusLarge, 2);
            _callText = UiKit.Text(_call, UiKit.Top, new Vector2(0f, -10f), new Vector2(Width - 32f, CallHeight - 20f), UiFace.Bold, 18, UiPalette.Cream, TextAnchor.MiddleCenter, true, "CallText");
            _call.gameObject.SetActive(false);
        }

        partial void RefreshCall(bool shown)
        {
            string text = shown ? _game.CallText() : "";
            if (_call.gameObject.activeSelf != text.Length > 0) _call.gameObject.SetActive(text.Length > 0);
            if (text.Length > 0 && _callText.text != text) _callText.text = text;
        }

        /// <summary>What the decision card says now; empty while it is hidden.</summary>
        public string CardText => _call.gameObject.activeSelf ? _callText.text : "";
    }
}
