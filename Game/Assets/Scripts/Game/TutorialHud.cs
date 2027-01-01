using TerribleTransit.UI;
using TerribleTransit.UI.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace TerribleTransit.Game
{
    /// <summary>A07 / F04: the tutorial's prompt card under the crew list, on the HUD's sign card. 1280x800 reference, every string through the translate function.</summary>
    public sealed class TutorialHud : MonoBehaviour
    {
        public static readonly HudRect Plate = new HudRect(856, 268, 360, 188);     // the right column, under the crew list
        public Canvas Canvas { get; private set; }
        public Text Prompt { get; private set; }
        Text _progress, _next, _skip, _title;
        RectTransform _plate, _shadow;
        float _lift;
        /// <summary>A player's screen: the card stands at the top right, over the sky, unless the crew list is there.</summary>
        public bool Compact;
        const float TopY = 40f;

        public static TutorialHud Create(Transform parent)
        {
            var root = HudUi.CreateCanvas("TutorialHud", parent, true, 9, out var canvas);
            var v = root.gameObject.AddComponent<TutorialHud>(); v.Canvas = canvas;
            float right = HudUi.Reference.x - Plate.X - Plate.W;
            v._plate = HudKit.Card(root, "Plate", UiKit.TopRight, new Vector2(-right, -Plate.Y), new Vector2(Plate.W, Plate.H));
            v._shadow = HudKit.ShadowOf(v._plate);
            HudKit.SignBand(v._plate, UiIcon.Info);
            v._title = HudKit.BandText(v._plate, 200f);
            v._progress = Line(root, "Progress", new HudRect(1110, 273, 94, 26), 1, UiTokens.Text, TextAnchor.MiddleRight);
            v.Prompt = Line(root, "Prompt", new HudRect(868, 308, 336, 92), 2, UiTokens.Text, TextAnchor.UpperLeft);
            v.Prompt.resizeTextMinSize = 14;
            v._skip = Line(root, "SkipHint", new HudRect(868, 402, 336, 22), 1, UiTokens.TextMuted, TextAnchor.MiddleLeft);
            v._next = Line(root, "Next", new HudRect(868, 426, 336, 22), 1, UiTokens.Accent, TextAnchor.MiddleLeft);
            UiFontSet.Set(v._next, UiFace.Bold);
            HudKit.Coverable(root.gameObject);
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

        // every part of the card moves together
        bool Raise()
        {
            float lift = Compact && !HudKit.CrewShown ? Plate.Y - TopY : 0f;
            if (lift == _lift) return false;
            var by = new Vector2(0f, lift - _lift);
            foreach (var part in new[] { _plate, _shadow, _progress.rectTransform, Prompt.rectTransform, _skip.rectTransform, _next.rectTransform }) part.anchoredPosition += by;
            _lift = lift;
            return true;
        }

        public void Show(string prompt, string progress, string next) => Show(prompt, progress, next, "");

        public void Show(string prompt, string progress, string next, string skip)
        {
            bool changed = false;
            if (_skip.text != (skip ?? "")) { _skip.text = skip ?? ""; changed = true; }
            Canvas.enabled = !string.IsNullOrEmpty(prompt);
            if (Prompt.text != (prompt ?? "")) { Prompt.text = prompt ?? ""; changed = true; }
            if (_progress.text != progress) _progress.text = progress ?? "";
            if (_next.text != next) { _next.text = next ?? ""; changed = true; }
            string heading = HudKit.Translate != null ? HudKit.Translate("menu.title.tutorial") : "";
            if (_title.text != heading) _title.text = heading;
            if (Raise()) changed = true;
            if (changed) Lay();
            HudKit.RightColumnBottom = Canvas.enabled ? Plate.Y - _lift + _plate.sizeDelta.y : 0f;
            HudKit.TutorialWidth = Canvas.enabled && _lift > 0f ? Plate.W : 0f;
        }

        /// <summary>The card is as tall as the prompt and whichever of the two key lines it has.</summary>
        void Lay()
        {
            var prompt = Prompt.rectTransform;
            float height = Mathf.Clamp(HudKit.Height(Prompt, 336f), 22f, 132f), y = Plate.Y - _lift + 40f;
            prompt.sizeDelta = new Vector2(336f, height);
            y += height + 4f;
            foreach (var line in new[] { _skip, _next })
            {
                if (line.text.Length == 0) continue;
                var rt = line.rectTransform; rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, -y);
                y += rt.sizeDelta.y + 2f;
            }
            _plate.sizeDelta = new Vector2(Plate.W, y + 8f - Plate.Y + _lift);
            UiKit.FitShadow(_shadow, _plate);
        }

        public void Hide() { if (Canvas != null) Canvas.enabled = false; HudKit.RightColumnBottom = HudKit.TutorialWidth = 0f; }
    }
}
