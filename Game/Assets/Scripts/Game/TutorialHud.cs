using System;
using TerribleTransit.UI;
using TerribleTransit.UI.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace TerribleTransit.Game
{
    /// <summary>A07 / F04: the tutorial's prompt card under the crew list. Candidate look (UiTokens only), 1280x800 reference, every string through the translate function.</summary>
    public sealed class TutorialHud : MonoBehaviour
    {
        public static readonly HudRect Plate = new HudRect(856, 268, 360, 148);     // the right column, under the crew list
        public Canvas Canvas { get; private set; }
        public Text Prompt { get; private set; }
        Text _progress, _next, _skip;

        public static TutorialHud Create(Transform parent)
        {
            var root = HudUi.CreateCanvas("TutorialHud", parent, true, 9, out var canvas);
            var v = root.gameObject.AddComponent<TutorialHud>(); v.Canvas = canvas;
            HudUi.PlaceRight(HudUi.AddPlate(root, "Plate", Plate, UiTokens.Surface).rectTransform, Plate);
            v.Prompt = Line(root, "Prompt", new HudRect(868, 274, 336, 90), 2, UiTokens.Text, TextAnchor.UpperLeft);
            v._skip = Line(root, "SkipHint", new HudRect(868, 366, 336, 22), 1, UiTokens.TextMuted, TextAnchor.MiddleLeft);
            v._progress = Line(root, "Progress", new HudRect(868, 390, 100, 22), 1, UiTokens.TextMuted, TextAnchor.MiddleLeft);
            v._next = Line(root, "Next", new HudRect(972, 390, 232, 22), 1, UiTokens.Accent, TextAnchor.MiddleRight);
            canvas.enabled = false;
            return v;
        }

        static Text Line(RectTransform root, string name, HudRect r, int size, uint colour, TextAnchor align)
        {
            var t = HudUi.AddText(root, name, r, UiTokens.FontSizes[size], colour, align); HudUi.PlaceRight(t.rectTransform, r);
            t.resizeTextForBestFit = true; t.resizeTextMinSize = UiTokens.FontSizes[0]; t.resizeTextMaxSize = UiTokens.FontSizes[size];
            return t;
        }

        public Text SkipHint => _skip;

        public void Show(string prompt, string progress, string next) => Show(prompt, progress, next, "");

        public void Show(string prompt, string progress, string next, string skip)
        {
            if (_skip.text != (skip ?? "")) _skip.text = skip ?? "";
            Canvas.enabled = !string.IsNullOrEmpty(prompt);
            if (Prompt.text != prompt) Prompt.text = prompt ?? "";
            if (_progress.text != progress) _progress.text = progress ?? "";
            if (_next.text != next) _next.text = next ?? "";
        }

        public void Hide() { if (Canvas != null) Canvas.enabled = false; }
    }
}
