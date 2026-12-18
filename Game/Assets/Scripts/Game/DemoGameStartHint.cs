using TerribleTransit.Stations;
using TerribleTransit.UI;
using TerribleTransit.UI.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace TerribleTransit.Game
{
    /// <summary>A short list of the driving controls, shown when a shift starts straight in the driver's seat; it fades away by itself.</summary>
    public sealed partial class DemoGame
    {
        /// <summary>Seconds the hint stands, and then takes to fade (PROVISIONAL).</summary>
        public const float StartHintSeconds = 9f, StartHintFadeSeconds = 2f;
        Canvas _hintCanvas; CanvasGroup _hintGroup; Text _hintText; float _hintLeft;

        /// <summary>The hint is on screen (also while it fades).</summary>
        public bool StartHintShown => _hintCanvas != null && _hintCanvas.enabled;
        public Canvas StartHintCanvas => _hintCanvas;

        public void ShowStartHint()
        {
            if (_hintCanvas == null) BuildStartHint();
            _hintLeft = StartHintSeconds + StartHintFadeSeconds;
        }

        void BuildStartHint()
        {
            var go = new GameObject("StartHint", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
            go.transform.SetParent(transform, false);
            _hintCanvas = go.GetComponent<Canvas>(); _hintCanvas.renderMode = RenderMode.ScreenSpaceOverlay; _hintCanvas.sortingOrder = 6;
            var s = go.GetComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = DriverHudView.Reference; s.matchWidthOrHeight = 0.5f;
            _hintGroup = go.GetComponent<CanvasGroup>(); _hintGroup.blocksRaycasts = false; _hintGroup.interactable = false;
            var card = UiStyle.Card((RectTransform)go.transform, "Card", new Vector2(1f, 0f), new Vector2(-64f, 176f), new Vector2(360f, 200f), UiStyle.PanelSoft, UiStyle.RadiusMedium);
            _hintText = UiStyle.Label(card, new Vector2(14f, -8f), new Vector2(332f, 186f), 16, UiTokens.Text);
            _hintText.resizeTextForBestFit = true; _hintText.resizeTextMinSize = 12; _hintText.resizeTextMaxSize = 16;
            _hintCanvas.enabled = false;
            ApplyScaleToHudCanvas(_hintCanvas);
        }

        void TickStartHint(float dt)
        {
            if (_hintCanvas == null) return;
            // the tutorial or the key help, once on screen, is the controls hint
            if (TidyHud && (ShiftHud.HelpShown || Tutorial != null && Tutorial.State == TerribleTransit.Tutorial.TutorialState.Active)) _hintLeft = 0f;
            bool show = _hintLeft > 0f && !OnTitle && !InDepot && (Menu == null || !Menu.Open) && !LevelOver && Shift != null && !Shift.Finished;
            if (_hintCanvas.enabled != show) _hintCanvas.enabled = show;
            if (!show) return;
            _hintLeft -= dt;
            _hintGroup.alpha = Mathf.Clamp01(_hintLeft / StartHintFadeSeconds);
            string text = _loc.T("hud.start.hint");
            if (_hintText.text != text) _hintText.text = text;
            if (_hintText.font != UiFonts.Current) _hintText.font = UiFonts.Current;
        }
    }
}
