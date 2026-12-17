using System;
using TerribleTransit.UI;
using TerribleTransit.UI.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace TerribleTransit.Game
{
    /// <summary>A07 / F04: the tutorial's prompt strip under the alert line. Candidate look (UiTokens only), 1280x800 reference, every string through the translate function.</summary>
    public sealed class TutorialHud : MonoBehaviour
    {
        public static readonly HudRect Plate = new HudRect(320, 84, 616, 92);
        public Canvas Canvas { get; private set; }
        public Text Prompt { get; private set; }
        Text _progress, _next;

        public static TutorialHud Create(Transform parent)
        {
            var root = HudUi.CreateCanvas("TutorialHud", parent, true, 9, out var canvas);
            var v = root.gameObject.AddComponent<TutorialHud>(); v.Canvas = canvas;
            HudUi.AddPlate(root, "Plate", Plate, UiTokens.Surface);
            v.Prompt = HudUi.AddText(root, "Prompt", new HudRect(336, 90, 584, 56), UiTokens.FontSizes[2], UiTokens.Text, TextAnchor.UpperLeft);
            v._progress = HudUi.AddText(root, "Progress", new HudRect(336, 148, 280, 22), UiTokens.FontSizes[1], UiTokens.TextMuted, TextAnchor.MiddleLeft);
            v._next = HudUi.AddText(root, "Next", new HudRect(620, 148, 300, 22), UiTokens.FontSizes[1], UiTokens.Accent, TextAnchor.MiddleRight);
            canvas.enabled = false;
            return v;
        }

        public void Show(string prompt, string progress, string next)
        {
            Canvas.enabled = !string.IsNullOrEmpty(prompt);
            if (Prompt.text != prompt) Prompt.text = prompt ?? "";
            if (_progress.text != progress) _progress.text = progress ?? "";
            if (_next.text != next) _next.text = next ?? "";
        }

        public void Hide() { if (Canvas != null) Canvas.enabled = false; }
    }
}
