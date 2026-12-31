using TerribleTransit.Stations;
using TerribleTransit.UI;
using TerribleTransit.UI.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace TerribleTransit.Game
{
    /// <summary>
    /// What the shift HUD does not show: the fixed line's row (number, destination, next stop, due time) and the shift's open
    /// decision with its options and result. Its own canvas, so it does not depend on how the HUD is laid out. It only reads.
    /// </summary>
    public sealed partial class TransitOverlay : MonoBehaviour
    {
        const float Width = 560f, StripTop = 150f, StripHeight = 56f, RefreshSeconds = 0.2f;

        DemoGame _game;
        RectTransform _root, _strip;
        Text _stripText;
        float _timer;

        public static TransitOverlay Create(DemoGame game)
        {
            var go = new GameObject("TransitOverlay", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(game.transform, false);
            var canvas = go.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 1;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = DriverHudView.Reference; scaler.matchWidthOrHeight = 0.5f;
            var overlay = go.AddComponent<TransitOverlay>();
            overlay.Build(game, (RectTransform)go.transform);
            return overlay;
        }

        void Build(DemoGame game, RectTransform root)
        {
            _game = game; _root = root;
            _strip = UiKit.Node(root, "Line", UiKit.Top, new Vector2(0f, -StripTop), new Vector2(Width, StripHeight));
            UiKit.Box(_strip, "plate", UiKit.Top, Vector2.zero, new Vector2(Width, StripHeight), UiPalette.InkSunken, UiMetrics.RadiusMedium);
            _stripText = UiKit.Text(_strip, UiKit.Top, new Vector2(0f, -4f), new Vector2(Width - 20f, StripHeight - 8f), UiFace.Bold, 17, UiPalette.Cream, TextAnchor.MiddleCenter, true, "LineText");
            _strip.gameObject.SetActive(false);
            BuildCall(root);
        }

        partial void BuildCall(RectTransform root);
        partial void RefreshCall(bool shown);

        /// <summary>What the row says now; empty while it is hidden.</summary>
        public string StripText => _strip.gameObject.activeSelf ? _stripText.text : "";

        void Update()
        {
            _timer -= Time.unscaledDeltaTime;
            if (_timer > 0f) return;
            _timer = RefreshSeconds;
            Refresh();
        }

        public void Refresh()
        {
            bool shown = _game != null && !_game.InDepot && _game.Bus != null && (_game.Menu == null || !_game.Menu.Open)
                && _game.ShiftHud != null && _game.ShiftHud.Canvas.enabled && _game.ShiftHud.SummaryText.Length == 0;
            string line = shown ? _game.TransitStrip() : "";
            if (_strip.gameObject.activeSelf != line.Length > 0) _strip.gameObject.SetActive(line.Length > 0);
            if (line.Length > 0 && _stripText.text != line) _stripText.text = line;
            RefreshCall(shown);
        }
    }
}
