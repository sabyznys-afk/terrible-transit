using System;
using System.Collections.Generic;
using System.Linq;
using TerribleTransit.Contracts;
using TerribleTransit.Net;
using TerribleTransit.UI;
using TerribleTransit.UI.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace TerribleTransit.Game
{
    public sealed partial class MenuController
    {
        /// <summary>Joining a game: the two fields and the choices.</summary>
        sealed class JoinPage : DefaultPage
        {
            protected override UiIcon Icon => UiIcon.Signal;
            protected override float ContentWidth => 920f;
            protected override float ContentHeight => 560f;
        }

        /// <summary>The crew room: the eight jobs of the bus as seats on a duty roster, who holds each and whether they are ready.</summary>
        sealed class LobbyPage : DefaultPage
        {
            protected override UiIcon Icon => UiIcon.People;

            sealed class Seat
            {
                public int Station; public Text Role, Holder; public RectTransform Chip; public Image ChipBack, ChipMark; public Text ChipText; public Image Mine;
                public float Width; public string ChipShown;
            }

            readonly List<Seat> _seats = new List<Seat>();
            Text _host, _intro, _unseated; Image _introGlyph; RectTransform _introCard;

            public override void Build(IReadOnlyList<MenuFlow.Item> items)
            {
                _seats.Clear(); _host = _intro = _unseated = null;
                if (!items.Any(i => i.Id.StartsWith("station."))) { base.Build(items); return; }      // the list of players to remove

                var area = Frame(UiIcon.People, 1180f);
                float actions = Mathf.Min(336f, area.width * 0.34f), gap = 12f;
                float seatWidth = Mathf.Floor((area.width - actions - 24f - gap) / 2f);
                float below = 30f;
                float step = Mathf.Min(100f, Mathf.Floor((area.height - below + 8f) / 4f));

                int n = 0;
                foreach (var item in items.Where(i => i.Id.StartsWith("station.")))
                {
                    int column = n / 4, line = n % 4;
                    SeatCard(item, area.x + column * (seatWidth + gap), area.y + line * step, seatWidth, step - 10f);
                    n++;
                }
                _unseated = Words(Decor, area.x, area.y + 4f * step, seatWidth * 2f + gap, 26f, UiFace.Regular, UiTypeScale.Label, UiPalette.Muted, TextAnchor.MiddleLeft);

                float left = area.xMax - actions, y = area.y;
                foreach (var item in items.Where(i => !i.Id.StartsWith("station.")))
                {
                    bool main = item.Id == "start" || item.Id == "ready";
                    float h = main ? (Short ? 56f : 64f) : (Short ? 36f : 42f);
                    var row = M.AddRow(item, left, y, actions, h, main ? UiTypeScale.Title : UiTypeScale.Label, main ? 56f : 16f);
                    if (main)
                    {
                        row.Rest = UiPalette.Teal;
                        var mark = UiKit.Icon(row.Rect, UiKit.Left, new Vector2(18f, 0f), 26f, item.Id == "start" ? UiIcon.Play : UiIcon.Check, UiPalette.Cream);
                        row.Paint = focused => mark.color = UiKit.Tok(focused ? UiPalette.Ink : UiPalette.Cream);
                    }
                    y += h + (Short ? 7f : 9f);
                }

                float room = area.yMax - y - 4f;
                _introCard = Card("Role", left, y + 4f, actions, Mathf.Clamp(room, 64f, 132f));
                var disc = UiKit.Disc(_introCard, UiKit.TopLeft, new Vector2(14f, -14f), 36f, UiPalette.Cream, "Disc");
                _introGlyph = UiKit.Disc(disc.rectTransform, UiKit.Centre, Vector2.zero, 26f, UiPalette.Ink, "Glyph");
                _intro = Words(_introCard, 60f, 12f, actions - 72f, Mathf.Clamp(room - 24f, 40f, 108f), UiFace.Regular, UiTypeScale.Label, UiPalette.Cream);

                // where the others type in to join, on the board itself
                var plate = At(Decor, "Address", area.xMax - 380f, area.y - (Short ? 56f : 72f) - (Short ? 12f : 16f) + (Short ? 10f : 16f), 364f, Short ? 36f : 40f, UiPalette.Cream, UiMetrics.RadiusMedium);
                _host = Words(plate, 12f, 0f, 340f, Short ? 36f : 40f, UiFace.Bold, UiTypeScale.Body, UiPalette.Ink, TextAnchor.MiddleCenter);
                var heading = M._heading.rectTransform; heading.sizeDelta = new Vector2(Mathf.Max(160f, area.xMax - 396f - heading.anchoredPosition.x), heading.sizeDelta.y);
            }

            void SeatCard(MenuFlow.Item item, float x, float y, float w, float h)
            {
                int station = StationOfItem(item), n = Array.IndexOf(ShiftHud.Order, (StationId)station);
                var row = M.AddRow(item, x, y, w, h, 20, 76f);
                float badge = Mathf.Min(52f, h - 16f);
                var mark = UiStyle.Badge(row.Rect, "Mark", new Vector2(0f, 0.5f), new Vector2(12f, 0f), badge, n, ShiftHud.RoleColours[n]);
                mark.pivot = new Vector2(0f, 0.5f);
                float textLeft = badge + 24f;
                var seat = new Seat { Station = station, Role = row.Label, Width = w };
                row.Label.rectTransform.anchoredPosition = new Vector2(textLeft, -(h * 0.06f)); row.Label.rectTransform.sizeDelta = new Vector2(w - textLeft - 10f, h * 0.48f);
                seat.Holder = Words(row.Rect, textLeft, h * 0.54f, w - textLeft - 112f, h * 0.38f, UiFace.Regular, UiTypeScale.Label, UiPalette.Muted, TextAnchor.MiddleLeft, "Holder");
                seat.Chip = At(row.Rect, "Chip", w - 104f, h - 30f, 96f, 22f, UiPalette.Line, UiMetrics.RadiusSmall);
                seat.ChipBack = seat.Chip.GetComponent<Image>();
                seat.ChipMark = UiKit.Icon(seat.Chip, UiKit.Left, new Vector2(5f, 0f), 14f, UiIcon.Check, UiPalette.Ink);
                seat.ChipText = Words(seat.Chip, 22f, 0f, 70f, 22f, UiFace.Bold, UiTypeScale.Caption, UiPalette.Cream, TextAnchor.MiddleCenter);
                seat.Mine = UiKit.Outline(row.Rect, UiPalette.Cream, UiMetrics.RadiusMedium, 3);
                _seats.Add(seat);
                row.Paint = focused => seat.Holder.color = UiKit.Tok(focused ? UiPalette.Ink : UiPalette.Muted);
            }

            // left and right cross the room: the two columns of seats, then the choices beside them
            public override bool Adjust(int direction)
            {
                if (_seats.Count == 0) return false;
                var items = M.Flow.ItemsOf(M.Flow.Current);
                string focused = M.Flow.Navigator.FocusedId;
                int at = -1;
                for (int i = 0; i < items.Count; i++) if (items[i].Id == focused) at = i;
                if (at < 0) return false;
                int to;
                if (at >= _seats.Count) to = direction < 0 ? _seats.Count / 2 : -1;
                else
                {
                    to = at + direction * (_seats.Count / 2);
                    if (to >= _seats.Count) to = items.ToList().FindIndex(i => i.Id == "start" || i.Id == "ready");
                }
                return to >= 0 && M.Flow.Navigator.SetFocus(items[to].Id).IsOk;
            }

            public override void Refresh()
            {
                base.Refresh();
                var session = Game.Net.Session; var lobby = Game.Net.Lobby;
                if (_seats.Count == 0 || session == null || lobby == null) return;
                M._body.gameObject.SetActive(false);        // everything it says is on the roster, the board and the role card

                _host.transform.parent.gameObject.SetActive(session.IsHost);
                if (session.IsHost) Set(_host, string.Format(T("net.hosting"), UdpTransport.EndPointOf(session.HostAddress).Address));

                foreach (var seat in _seats)
                {
                    var row = M._rows.First(r => r.Label == seat.Role);
                    Set(seat.Role, T(row.Item.LabelKey));
                    ulong who = lobby.Picks[seat.Station];
                    bool taken = who != 0, mine = taken && who == session.LocalPlayer.Value;
                    row.Rest = taken ? UiPalette.InkRaised : UiKit.Alpha(UiPalette.InkRaised, 0.6f);
                    Set(seat.Holder, !taken ? T("menu.lobby.free_seat") : mine ? T("hud.you") : M.NameOf(who));
                    seat.Mine.enabled = mine;
                    seat.Chip.gameObject.SetActive(taken);
                    if (!taken) continue;
                    var player = session.Players.FirstOrDefault(p => p.Id.Value == who);
                    Chip(seat, player.IsHost, player.Ready);
                }

                var waiting = session.Players.Where(p => !lobby.Of(p.Id).HasValue).Select(p => p.Name).ToList();
                string note = waiting.Count > 0 ? string.Join(", ", waiting) + " — " + T("menu.lobby.no_role") : "";
                if (session.IsHost && Game.ResumePending) note = T("net.resume_pending") + (note.Length > 0 ? "   " + note : "");
                Set(_unseated, note);

                string focused = M.Flow.Navigator.FocusedId;
                int station = focused != null && focused.StartsWith("station.") ? int.Parse(focused.Substring(8)) : lobby.Of(session.LocalPlayer) is StationId own ? (int)own : -1;
                _introCard.gameObject.SetActive(station >= 0);
                var shadow = Decor.Find("RoleShadow"); if (shadow != null) shadow.gameObject.SetActive(station >= 0);
                if (station >= 0)
                {
                    int n = Array.IndexOf(ShiftHud.Order, (StationId)station);
                    _introGlyph.sprite = UiStyle.RoleGlyph(n);
                    _introGlyph.transform.parent.GetComponent<Image>().color = UiKit.Tok(ShiftHud.RoleColours[n]);
                    Set(_intro, T("role.intro." + ShiftHud.Keys[n]));
                }
            }

            // ready, waiting or host: a word, a shape and a colour, never the colour alone
            void Chip(Seat seat, bool host, bool ready)
            {
                string text = host ? T("menu.lobby.host") : T(ready ? "menu.lobby.is_ready" : "menu.lobby.waiting");
                bool mark = !host && ready;
                seat.ChipMark.enabled = mark;
                if (seat.ChipShown == text) return;
                seat.ChipShown = text;
                seat.ChipBack.color = UiKit.Tok(host ? UiPalette.Cream : ready ? ColorVisionPalette.Good : UiPalette.Line);
                seat.ChipText.color = UiKit.Tok(host || ready ? UiPalette.Ink : UiPalette.Cream);
                seat.ChipText.text = text;
                float inset = mark ? 22f : 6f, width = Mathf.Min(seat.Width * 0.5f, UiKit.Width(seat.ChipText) + inset + 8f);
                float h = seat.Chip.sizeDelta.y;
                seat.Chip.anchoredPosition = new Vector2(seat.Width - width - 8f, seat.Chip.anchoredPosition.y); seat.Chip.sizeDelta = new Vector2(width, h);
                seat.ChipText.rectTransform.anchoredPosition = new Vector2(inset, 0f); seat.ChipText.rectTransform.sizeDelta = new Vector2(width - inset - 6f, h);
                seat.Holder.rectTransform.sizeDelta = new Vector2(seat.Width - seat.Holder.rectTransform.anchoredPosition.x - width - 16f, seat.Holder.rectTransform.sizeDelta.y);
            }
        }
    }
}
