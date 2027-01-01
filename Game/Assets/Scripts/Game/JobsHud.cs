using TerribleTransit.UI;
using TerribleTransit.UI.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace TerribleTransit.Game
{
    /// <summary>The job menu and job panel: one card on the left, built in code like the rest of the HUD.</summary>
    public sealed class JobsHud
    {
        const float Width = 560f, Height = 640f, SmallHeight = 240f, Bar = Width - 40f;
        GameObject _root;
        RectTransform _card, _bar, _fill;
        bool _small;
        Text _title, _body;

        public bool Shown => _root != null && _root.activeSelf;
        public string TitleText => Shown ? _title.text : "";
        public string BodyText => Shown ? _body.text : "";

        public static JobsHud Create(Transform parent)
        {
            var go = new GameObject("JobsHud", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(parent, false);
            var canvas = go.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 8;
            var scaler = go.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = TerribleTransit.Stations.DriverHudView.Reference; scaler.matchWidthOrHeight = 0.5f;
            HudKit.Coverable(go);
            var hud = new JobsHud { _root = go };
            var card = UiStyle.Card((RectTransform)go.transform, "JobsCard", new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(Width, Height), UiStyle.Panel);
            hud._card = card;
            hud._title = UiStyle.Label(card, new Vector2(20f, -14f), new Vector2(Bar, 34f), 24, UiPalette.Amber);
            hud._bar = UiStyle.Card(card, "Bar", new Vector2(0f, 1f), new Vector2(20f, -54f), new Vector2(Bar, 8f), UiPalette.InkSunken, UiStyle.RadiusSmall);
            hud._fill = UiStyle.Card(hud._bar, "Fill", new Vector2(0f, 1f), Vector2.zero, new Vector2(0f, 8f), UiPalette.Teal, UiStyle.RadiusSmall);
            hud._body = UiStyle.Label(card, new Vector2(20f, -72f), new Vector2(Bar, Height - 88f), 18, UiPalette.Cream);
            go.SetActive(false);
            return hud;
        }

        public void Hide() { if (_root != null && _root.activeSelf) _root.SetActive(false); }

        /// <summary>
        /// <paramref name="progress"/> below 0 hides the bar. A <paramref name="small"/> card sits high up, out of the way of a
        /// job done on foot.
        /// </summary>
        public void Show(string title, float progress, string body, bool small = false)
        {
            if (_root == null) return;
            if (_small != small)
            {
                _small = small;
                _card.sizeDelta = new Vector2(Width, small ? SmallHeight : Height);
                _card.anchoredPosition = new Vector2(16f, small ? (Height - SmallHeight) * 0.5f : 0f);
            }
            if (!_root.activeSelf) _root.SetActive(true);
            _title.text = title; _body.text = body;
            if (_bar.gameObject.activeSelf != progress >= 0f) _bar.gameObject.SetActive(progress >= 0f);
            _fill.sizeDelta = new Vector2(Bar * Mathf.Clamp01(progress), 8f);
        }
    }
}
