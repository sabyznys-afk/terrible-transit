using System;
using System.Collections.Generic;
using System.Linq;
using TerribleTransit.UI;
using TerribleTransit.UI.Runtime;
using UnityEngine;
using UnityEngine.UI;
using Screen = TerribleTransit.UI.Screen;

namespace TerribleTransit.Game
{
    public sealed partial class MenuController
    {
        /// <summary>
        /// The pause desk: the choices on the left, the state of the shift on a control-room instrument on the right. A lamp, a
        /// symbol and words say whether the shift waits (alone) or runs on (in a session).
        /// </summary>
        sealed class PausePage : FlowPage
        {
            Text _readout; RectTransform _readoutWell;

            public override string Signature() => Game.Link == null ? "paused" : "live";

            public override void Build(IReadOnlyList<MenuFlow.Item> items)
            {
                bool live = Game.Link != null, removing = items.Count > 0 && items[0].Id == "crew.back";
                float margin = Short ? 14f : 32f, head = Short ? 50f : 68f, pad = 16f;
                float w = Mathf.Min(820f, W - margin * 2f);
                float main = Short ? 48f : 60f, spacing = Short ? 6f : 9f;
                float room = H - margin * 2f - head - pad * 2f - 34f;
                float other = Mathf.Min(46f, Mathf.Floor((room - main) / Mathf.Max(1, items.Count - 1)) - spacing);
                float list = main + (items.Count - 1) * (other + spacing);
                float h = head + pad * 2f + Mathf.Max(list, Short ? 300f : 360f);
                float x = Mathf.Round((W - w) / 2f), y = Mathf.Round((H - h - 34f) / 2f);

                M._shade.color = UiKit.Tok(UiKit.Alpha(UiPalette.InkSunken, 0.9f));       // the shift's HUD stays behind; the desk and its keys must read over it
                var desk = Card("Desk", x, y, w, h, 0.97f);
                var band = At(desk, "Band", 0f, 0f, w, head, UiPalette.Teal, UiMetrics.RadiusLarge);
                At(desk, "Square", 0f, head - 12f, w, 12f, UiPalette.Teal, 0);
                Dot(band, 14f, (head - 40f) / 2f, 40f, UiPalette.Cream, "Bullet");
                Icon(band, 20f, (head - 28f) / 2f, 28f, removing ? UiIcon.People : UiIcon.Bus, UiPalette.TealDeep);
                if (!removing) M.Show(M._heading, x + 66f, y + 2f, w - 82f, head - 4f);
                else Words(desk, 66f, 2f, w - 82f, head - 4f, UiFace.SignHeavy, 44, UiPalette.Cream, TextAnchor.MiddleLeft, "Title").text = T("menu.crew.remove");

                float buttons = Mathf.Floor(w * 0.45f);
                float at = y + head + pad;
                for (int i = 0; i < items.Count; i++)
                {
                    var item = items[i];
                    bool first = i == 0;
                    bool danger = item.Id == "leave" || item.Id == "end" || item.Id == "endnight" || item.Id.StartsWith("crew.") && item.Id != "crew.back" && item.Id != "crew.remove";
                    Choice(item, x + pad, at, buttons, first ? main : other, IconOf(item.Id), first ? Kind.Primary : danger ? Kind.Danger : Kind.Plain);
                    at += (first ? main : other) + spacing;
                }

                // the instrument
                float ix = pad * 2f + buttons, iw = w - ix - pad, ih = h - head - pad * 2f;
                var dial = At(desk, "Instrument", ix, head + pad, iw, ih, UiPalette.InkSunken, UiMetrics.RadiusLarge);
                UiKit.Outline(dial, UiPalette.Line, UiMetrics.RadiusLarge, 2);
                float lamp = Short ? 84f : 124f, lx = (iw - lamp) / 2f, ly = Short ? 14f : 26f;
                var ring = Dot(dial, lx, ly, lamp, live ? ColorVisionPalette.Good : UiPalette.Cream, "Lamp");
                var face = Dot(ring.rectTransform, 6f, 6f, lamp - 12f, UiPalette.InkSunken, "Face").rectTransform;
                if (live) UiKit.Icon(face, UiKit.Centre, Vector2.zero, lamp * 0.46f, UiIcon.Signal, ColorVisionPalette.Good);
                else
                    foreach (float side in new[] { -1f, 1f })        // the pause sign
                        UiKit.Box(face, "Bar", UiKit.Centre, new Vector2(side * lamp * 0.11f, 0f), new Vector2(lamp * 0.13f, lamp * 0.4f), UiPalette.Cream, 3);

                float ty = ly + lamp + (Short ? 8f : 16f), title = Short ? 40f : 54f;
                Words(dial, 12f, ty, iw - 24f, title, UiFace.SignHeavy, Short ? 32 : 42, UiPalette.Cream, TextAnchor.MiddleCenter, "State")
                    .text = T(live ? "menu.pause.live" : "menu.pause.paused").ToUpperInvariant();
                ty += title + 4f;
                var note = Words(dial, 20f, ty, iw - 40f, Short ? 48f : 56f, UiFace.Regular, Short ? UiTypeScale.Label : UiTypeScale.Body, UiPalette.Muted, TextAnchor.UpperCenter, "Note");
                note.text = T(live ? "menu.body.live" : "menu.body.paused");
                ty += (Short ? 48f : 56f) + 10f;
                float well = Mathf.Min(108f, ih - ty - 12f);
                _readoutWell = At(dial, "Readout", 12f, ih - well - 12f, iw - 24f, Mathf.Max(0f, well), UiPalette.InkRaised, UiMetrics.RadiusMedium);
                _readout = Words(_readoutWell, 12f, 4f, iw - 48f, Mathf.Max(20f, well - 8f), UiFace.Bold, UiTypeScale.Label, UiPalette.Cream, TextAnchor.MiddleCenter, "Level");

                Hints(x, y + h + 8f, w);
            }

            static UiIcon IconOf(string id)
            {
                switch (id)
                {
                    case "resume": return UiIcon.Play;
                    case "end": case "endnight": return UiIcon.Flag;
                    case "restart": return UiIcon.Clock;
                    case "depot": return UiIcon.Home;
                    case "levels": return UiIcon.Route;
                    case "hotseat": return UiIcon.Gamepad;
                    case "settings": return UiIcon.Gear;
                    case "leave": return UiIcon.Door;
                    case "crew.back": return UiIcon.Left;
                    case "crew.remove": return UiIcon.People;
                    default: return id.StartsWith("crew.") ? UiIcon.Cross : UiIcon.Info;
                }
            }

            public override void Refresh()
            {
                // the clock and the limits of the running level and the passenger counts, as the HUD words them
                string text = (Game.ShiftHud.LevelText.Trim() + "\n" + Game.ShiftHud.CrowdText).Trim();
                bool wanted = text.Length > 0 && _readoutWell.sizeDelta.y >= 36f;
                if (_readoutWell.gameObject.activeSelf != wanted) _readoutWell.gameObject.SetActive(wanted);
                if (wanted) Set(_readout, text);
            }
        }

        /// <summary>A small notice board in the middle of the screen: a sign, what it is about, and the choices under it.</summary>
        abstract class SignPage : FlowPage
        {
            protected abstract UiIcon Sign { get; }
            protected virtual float Width => 560f;
            protected virtual bool Disrupted => false;

            public override string Signature() => M.BodyText(M.Flow.Current);

            /// <summary>What happened, in words.</summary>
            protected virtual string Message() => M.BodyText(M.Flow.Current);

            /// <summary>A line with a picture under the message (something that is still going on).</summary>
            protected virtual string Status => "";

            protected virtual Kind KindOf(MenuFlow.Item item, int index) => index == 0 ? Kind.Primary : Kind.Plain;
            protected virtual UiIcon IconOf(MenuFlow.Item item) => item.Id == "back" ? UiIcon.Left : item.Id == "leave" ? UiIcon.Door : UiIcon.Check;

            public override void Build(IReadOnlyList<MenuFlow.Item> items)
            {
                float w = Mathf.Min(Width, W - 48f), pad = 24f;
                float tape = Disrupted ? 16f : 0f, disc = Short ? 60f : 76f;
                float main = Short ? 46f : 58f, other = Short ? 40f : 48f, spacing = 10f;

                var board = At(Decor, "Sign", 0f, 0f, w, 100f, Disrupted ? UiPalette.Cream : UiPalette.Ink, UiMetrics.RadiusLarge);
                uint ink = Disrupted ? UiPalette.Ink : UiPalette.Cream;
                float y = tape + (Short ? 14f : 22f);
                var seal = Dot(board, pad, y, disc, Disrupted ? UiPalette.Ink : UiPalette.Cream, "Seal");
                UiKit.Icon(seal.rectTransform, UiKit.Centre, Vector2.zero, disc * 0.64f, Sign, Disrupted ? UiTokens.Danger : UiPalette.Ink);
                Words(board, pad + disc + 18f, y, w - disc - pad * 2f - 18f, disc, UiFace.SignHeavy, Short ? 34 : 44, ink, TextAnchor.MiddleLeft, "Title").text = T(HeadingKey(M.Flow.Current));
                y += disc + (Short ? 10f : 18f);

                string message = Message();
                if (message.Length > 0)
                {
                    var text = Words(board, pad, y, w - pad * 2f, 40f, UiFace.Regular, UiTypeScale.Body, ink, TextAnchor.UpperLeft, "Message");
                    text.text = message;
                    float high = Mathf.Min(Needed(text, w - pad * 2f), Short ? 130f : 190f);
                    text.rectTransform.sizeDelta = new Vector2(w - pad * 2f, high);
                    y += high + (Short ? 10f : 16f);
                }
                if (Status.Length > 0)
                {
                    Icon(board, pad, y + 3f, 26f, UiIcon.Signal, ink);
                    Words(board, pad + 38f, y, w - pad * 2f - 38f, 32f, UiFace.Bold, UiTypeScale.Body, ink, TextAnchor.MiddleLeft, "Status").text = Status;
                    y += 32f + (Short ? 10f : 16f);
                }

                float buttons = 0f;
                for (int i = 0; i < items.Count; i++) buttons += (i == 0 ? main : other) + spacing;
                float h = y + buttons + (Short ? 8f : 14f);
                float x = Mathf.Round((W - w) / 2f), top = Mathf.Round((H - h - 36f) / 2f);
                Place(board, x, top, w, h);
                UiKit.Shadow(board);
                if (!Disrupted) UiKit.Outline(board, UiPalette.Line, UiMetrics.RadiusLarge, 2);
                else
                {
                    Tape(board, 8f, 8f, w - 16f, tape - 4f, UiPalette.Ink, UiTokens.Danger);
                    UiKit.Outline(board, UiPalette.Ink, UiMetrics.RadiusLarge, 3);
                }

                float at = top + y;
                for (int i = 0; i < items.Count; i++)
                {
                    float high = i == 0 ? main : other;
                    Choice(items[i], x + pad, at, w - pad * 2f, high, IconOf(items[i]), KindOf(items[i], i));
                    at += high + spacing;
                }
                Hints(x, top + h + 10f, w);
            }
        }

        sealed class NewGamePage : SignPage
        {
            protected override UiIcon Sign => UiIcon.Warning;
            protected override Kind KindOf(MenuFlow.Item item, int index) => item.Id == "newgame.yes" ? Kind.Danger : Kind.Plain;
            protected override UiIcon IconOf(MenuFlow.Item item) => item.Id == "newgame.yes" ? UiIcon.Warning : UiIcon.Left;
        }

        sealed class QuitPage : SignPage
        {
            protected override UiIcon Sign => UiIcon.Power;
            protected override float Width => 480f;
            protected override Kind KindOf(MenuFlow.Item item, int index) => item.Id == "back" ? Kind.Plain : Kind.Danger;
            protected override UiIcon IconOf(MenuFlow.Item item) => item.Id == "back" ? UiIcon.Left : UiIcon.Power;
        }

        /// <summary>A service disruption: the connection failed, was lost or is being made again.</summary>
        sealed class ErrorPage : SignPage
        {
            protected override UiIcon Sign => UiIcon.Warning;
            protected override float Width => 620f;
            protected override bool Disrupted => true;
            protected override string Status => M.Flow.Current == Screen.Reconnecting ? T("net.connecting") : "";

            protected override string Message()
            {
                var screen = M.Flow.Current;
                if (screen == Screen.Reconnecting) return T("net.link_lost");
                string why = M.BodyText(screen);
                return why.Length > 0 ? why : T(screen == Screen.HostLost ? "net.host_lost" : "menu.error.generic");
            }

            protected override UiIcon IconOf(MenuFlow.Item item)
            {
                switch (item.Id)
                {
                    case "rejoin": return UiIcon.Signal;
                    case "resume_host": return UiIcon.People;
                    case "resume_alone": return UiIcon.Person;
                    case "leave": return UiIcon.Door;
                    default: return UiIcon.Check;
                }
            }
        }

        /// <summary>E07: two companies, one to keep: each is a file card that is its own button.</summary>
        sealed class CloudPage : FlowPage
        {
            public override string Signature() => M.CloudBody();

            // the two companies stand side by side
            public override bool Adjust(int direction)
            {
                string focused = M.Flow.Navigator.FocusedId;
                string to = focused == "cloud.local" && direction > 0 ? "cloud.remote" : focused == "cloud.remote" && direction < 0 ? "cloud.local" : null;
                return to != null && M.Flow.Navigator.SetFocus(to).IsOk;
            }

            public override void Build(IReadOnlyList<MenuFlow.Item> items)
            {
                var area = Frame(UiIcon.Info, 900f);
                float gap = 16f, later = Short ? 40f : 50f;
                var card = Card("Notice", area.x, area.y, area.width, area.height);
                float y = 12f;
                var text = Words(card, 20f, y, area.width - 40f, Short ? 66f : 90f, UiFace.Regular, UiTypeScale.Body, UiPalette.Cream, TextAnchor.MiddleLeft, "Message");
                text.text = T("menu.cloud.body") + (M._cloudSays.Length > 0 ? "\n\n" + M._cloudSays : "");
                float message = Mathf.Min(Needed(text, area.width - 40f), Short ? 120f : 170f);
                text.rectTransform.sizeDelta = new Vector2(area.width - 40f, message);
                y += message + 10f;

                var rest = items.First(i => i.Id == "cloud.later");
                Choice(rest, area.x + 20f, area.y + y, area.width - 40f, later, UiIcon.Clock);
                y += later + gap;

                Save.SaveDocument here = null, there = null;
                bool known = Game.Storage != null && Game.Storage.PeekCloud(out here, out there);
                float width = Mathf.Floor((area.width - 40f - gap) / 2f), height = Mathf.Min(230f, area.height - y - 16f);
                int n = 0;
                foreach (var item in items.Where(i => i.Id != "cloud.later"))
                {
                    bool local = item.Id == "cloud.local";
                    var row = M.AddRow(item, area.x + 20f + n++ * (width + gap), area.y + y, width, height, Short ? UiTypeScale.Body : UiTypeScale.Title, 16f);
                    float button = Short ? 36f : 52f;
                    Place(row.Label.rectTransform, 16f, height - button - 4f, width - 32f, button);
                    row.Label.alignment = TextAnchor.MiddleCenter;
                    var icon = Icon(row.Rect, 14f, 12f, 30f, local ? UiIcon.Home : UiIcon.Signal, UiPalette.Cream);
                    var name = Words(row.Rect, 54f, 8f, width - 68f, 38f, UiFace.SignHeavy, 30, UiPalette.Cream, TextAnchor.MiddleLeft, "Name");
                    name.text = T(local ? "menu.cloud.this_pc" : "menu.cloud.in_cloud");
                    var facts = Words(row.Rect, 16f, 50f, width - 32f, Mathf.Max(20f, height - 56f - button), UiFace.Regular, UiTypeScale.Label, UiPalette.Cream, TextAnchor.UpperLeft, "Facts");
                    if (known)
                    {
                        string side = M.Side(local ? "menu.cloud.this_pc" : "menu.cloud.in_cloud", CloudSide.Of(local ? here : there));
                        Split(side, out _, out var values);
                        facts.text = values.Replace(" · ", "\n");
                    }
                    var line = UiKit.Dashes(row.Rect, UiKit.TopLeft, new Vector2(12f, -(height - button - 8f)), width - 24f, UiPalette.Muted);
                    row.Paint = focused =>
                    {
                        var ink = UiKit.Tok(focused ? UiPalette.Ink : UiPalette.Cream);
                        icon.color = ink; name.color = ink; facts.color = ink; line.color = UiKit.Tok(focused ? UiPalette.Ink : UiPalette.Muted);
                    };
                }
                // the notice ends where the cards end
                card.sizeDelta = new Vector2(card.sizeDelta.x, Mathf.Min(area.height, y + height + 20f));
                var shadow = Decor.Find("NoticeShadow") as RectTransform;
                if (shadow != null) UiKit.FitShadow(shadow, card);
            }
        }
    }
}
