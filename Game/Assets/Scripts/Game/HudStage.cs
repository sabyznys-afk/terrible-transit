using TerribleTransit.Contracts;
using TerribleTransit.Levels;
using TerribleTransit.UI;
using TerribleTransit.UI.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace TerribleTransit.Game
{
    /// <summary>
    /// What the shift HUD reads from the running game besides the shift view: the line number on the route card, whether the level
    /// on the ticket was passed, and the start hint, which gets the same card as the other HUD signs.
    /// </summary>
    sealed class HudStage : MonoBehaviour
    {
        public ShiftHud Hud;
        DemoGame _game; float _look; int _line = int.MinValue;
        Canvas _hint; RectTransform _card; Text _hintText, _band; ILocalization _loc; string _bandWords;

        public static void Attach(ShiftHud hud, ILocalization loc)
        {
            var stage = hud.gameObject.AddComponent<HudStage>(); stage.Hud = hud; stage._loc = loc;
        }

        void LateUpdate()
        {
            if (_game == null)
            {
                if (Time.unscaledTime < _look) return;
                _look = Time.unscaledTime + 0.5f;
                _game = FindAnyObjectByType<DemoGame>();
                if (_game == null || _game.ShiftHud != Hud) { _game = null; return; }
            }
            int line = _game.InDepot ? -1 : _game.ShiftRoute;
            if (line != _line) { _line = line; Hud.LineNumber = line < 0 ? "" : _game.LineNumberOf(line); }
            var run = _game.Run;
            Hud.ResultMood = run == null ? 0 : run.Status == LevelStatus.Passed ? 1 : run.Status == LevelStatus.Failed ? -1 : 0;
            Dress();
        }

        /// <summary>The start hint is one text on a card (DemoGame): give it the sign band and keep it clear of the station plate.</summary>
        void Dress()
        {
            var canvas = _game.StartHintCanvas;
            if (canvas == null || !canvas.enabled) { HudKit.HintWidth = HudKit.HintBottom = 0f; return; }
            if (canvas != _hint)
            {
                _hint = canvas;
                _card = canvas.transform.Find("Card") as RectTransform;
                _hintText = _card != null ? _card.GetComponentInChildren<Text>() : null;
                if (_hintText == null) return;
                HudKit.SignBand(_card, UiIcon.Gamepad);
                _band = HudKit.BandText(_card, 340f);
                _bandWords = null;
            }
            if (_hintText == null) return;
            string words = _loc.T("menu.settings.controls");
            if (!ReferenceEquals(words, _bandWords)) { _bandWords = words; _band.text = words; }
            var screen = (RectTransform)canvas.transform;
            float width = Mathf.Clamp(screen.rect.width / 2f - 308f, 290f, 340f);
            var size = new Vector2(width, 236f);
            // a player's screen keeps the road and the dashboard free: the hint stands at the top right, under the crew list if that is up
            bool top = _game.TidyHud;
            float y = HudKit.CrewShown ? 268f : 40f;
            var corner = new Vector2(1f, top ? 1f : 0f);
            var at = top ? new Vector2(-64f, -y) : new Vector2(-40f, 40f);
            HudKit.HintWidth = top && !HudKit.CrewShown ? width : 0f;
            HudKit.HintBottom = top ? y + size.y : 0f;
            if (_card.sizeDelta == size && _card.anchoredPosition == at && _card.pivot == corner) return;
            _card.anchorMin = _card.anchorMax = _card.pivot = corner;
            _card.sizeDelta = size; _card.anchoredPosition = at;
            _hintText.rectTransform.anchoredPosition = new Vector2(12f, -40f);
            _hintText.rectTransform.sizeDelta = new Vector2(width - 24f, size.y - 46f);
            _band.rectTransform.sizeDelta = new Vector2(width - 46f, HudKit.Band - 6f);
        }
    }
}
