using System;
using System.Collections.Generic;
using System.Linq;
using TerribleTransit.CityGen;
using TerribleTransit.UI;
using TerribleTransit.UI.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace TerribleTransit.Game
{
    public sealed partial class MenuController
    {
        /// <summary>
        /// The route page's card for a fixed line: destination, service times, allowed buses, goals and every stop with its due
        /// time and how busy it is. It takes the place of the drawn line with its stop numbers.
        /// </summary>
        sealed class TransitBoard
        {
            readonly MenuController _menu;
            readonly RectTransform _card;
            readonly Vector2 _usual;
            readonly Text _head, _left, _right;

            public TransitBoard(MenuController menu, RectTransform card, float top, float height)
            {
                _menu = menu; _card = card; _usual = card.sizeDelta;
                float w = card.sizeDelta.x - 40f, room = Mathf.Max(120f, height - top - 12f), head = Mathf.Round(room * 0.48f);
                _full = new Vector2(card.sizeDelta.x, height);
                _head = Words(card, 20f, top, w, head, "TransitHead");
                _left = Words(card, 20f, top + head + 4f, w / 2f - 6f, room - head - 4f, "TransitStops");
                _right = Words(card, 26f + w / 2f, top + head + 4f, w / 2f - 6f, room - head - 4f, "TransitStopsMore");
            }

            readonly Vector2 _full;

            static Text Words(RectTransform parent, float x, float y, float w, float h, string name)
            {
                var t = UiKit.Text(parent, UiKit.TopLeft, new Vector2(x, -y), new Vector2(w, h), UiFace.Regular, UiTypeScale.Label, UiPalette.Cream, TextAnchor.UpperLeft, true, name);
                t.resizeTextMinSize = 12;
                return t;
            }

            /// <summary>Fill the card for this line. False, and the card as it was, for every other line.</summary>
            public bool Show(int index)
            {
                var line = _menu._game.TransitLineAt(index);
                var plan = line == null ? null : _menu._game.TransitPlanOf(line);
                _head.gameObject.SetActive(plan != null); _left.gameObject.SetActive(plan != null); _right.gameObject.SetActive(plan != null);
                _card.sizeDelta = plan != null ? _full : _usual;
                var shadow = HudKit.ShadowOf(_card);
                if (shadow != null) UiKit.FitShadow(shadow, _card);
                if (plan == null) return false;
                var info = LineInfo.For(line, plan.Route);
                _head.text = _menu.LineHead(line, info);
                var stops = info.Stops.Select((s, i) => (i + 1) + ". " + s.Name + "  " + DemoGame.Clock((float)s.ArriveSec)
                    + (s.Terminus ? "" : "  \u00b7  " + _menu.T("transit.demand." + s.Demand.ToString().ToLowerInvariant()))).ToList();
                int half = (stops.Count + 1) / 2;
                _left.text = string.Join("\n", stops.Take(half));
                _right.text = string.Join("\n", stops.Skip(half));
                return true;
            }
        }

        // destination, service, buses, journey and goals
        string LineHead(TransitLine line, LineInfo info)
        {
            var s = info.Service;
            string every = s.HeadwaySec == s.PeakHeadwaySec
                ? string.Format(T("transit.info.service"), TimeOfDay(s.FirstSec), TimeOfDay(s.LastSec), s.HeadwaySec / 60)
                : string.Format(T("transit.info.service_peak"), TimeOfDay(s.FirstSec), TimeOfDay(s.LastSec), s.HeadwaySec / 60, s.PeakHeadwaySec / 60);
            var lines = new List<string>
            {
                string.Format(T("transit.info.destination"), info.Number, T(line.DestinationKey)),
                every,
                string.Format(T("transit.info.buses"), string.Join(", ", DepotCatalog.AllBuses.Where(b => line.Allows(b.Id)).Select(b => T(b.NameKey)))),
                string.Format(T("transit.info.journey"), Mathf.RoundToInt((float)info.JourneySec / 60f), (info.LengthM / 1000).ToString("0.0")),
                T("transit.info.goals")
            };
            lines.AddRange(info.Objectives.Select(o => "\u00b7 " + _game.ObjectiveText(o)));
            lines.Add(T("transit.info.stops"));
            return string.Join("\n", lines);
        }

        static string TimeOfDay(int sec) => (sec / 3600 % 24).ToString("00") + ":" + (sec / 60 % 60).ToString("00");
    }
}
