using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using TerribleTransit.Levels;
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
        /// F09 the pages of one day's work (day card, route map, job tickets, result ticket, pause desk, disruption signs): the
        /// pieces they share.
        /// </summary>
        abstract class FlowPage : MenuPage
        {
            protected enum Kind { Plain, Primary, Danger, Paper }

            // "Time: 0:37", French "Temps : 0:37", Chinese "时间：0:37"
            static readonly Regex Colon = new Regex(@"^(.*?)(?:\s?:\s|：)\s*(.+)$");
            static readonly Regex Ratio = new Regex(@"^(.*\S)\s+(\d+\s?/\s?\d+)$");

            /// <summary>"label: value" or "label 2/9" taken apart, so the page can set them in two columns.</summary>
            public static bool Split(string line, out string label, out string value)
            {
                var m = Colon.Match(line);
                if (!m.Success) m = Ratio.Match(line);
                label = m.Success ? m.Groups[1].Value.Trim() : line; value = m.Success ? m.Groups[2].Value.Trim() : "";
                return m.Success;
            }

            /// <summary>The fixed part of a "label: {0}" string, to recognise a line made from it in any language.</summary>
            protected string Prefix(string key)
            {
                string t = T(key); int at = t.IndexOf('{');
                return at > 0 ? t.Substring(0, at) : t;
            }

            protected static Image Icon(RectTransform parent, float x, float y, float size, UiIcon icon, uint colour, string name = "icon")
                => UiKit.Icon(parent, UiKit.TopLeft, new Vector2(x, -y), size, icon, colour, name);

            protected static Image Dot(RectTransform parent, float x, float y, float size, uint colour, string name = "disc")
                => UiKit.Disc(parent, UiKit.TopLeft, new Vector2(x, -y), size, colour, name);

            protected static void Place(RectTransform rt, float x, float y, float w, float h)
            {
                rt.anchoredPosition = new Vector2(x, -y); rt.sizeDelta = new Vector2(w, h);
            }

            /// <summary>A sheet of cream paper with a soft shadow.</summary>
            protected RectTransform Paper(string name, float x, float y, float w, float h)
            {
                var rt = At(Decor, name, x, y, w, h, UiPalette.Cream, UiMetrics.RadiusLarge);
                UiKit.Shadow(rt);
                return rt;
            }

            /// <summary>Barrier tape: slanted stripes of one colour over another.</summary>
            protected RectTransform Tape(RectTransform parent, float x, float y, float w, float h, uint back, uint stripe)
            {
                var rt = At(parent, "Tape", x, y, w, h, back, 0);
                rt.gameObject.AddComponent<RectMask2D>();
                float step = h * 2.2f;
                for (float at = 0f; at < w + step; at += step)
                {
                    var bar = UiKit.Box(rt, "s", UiKit.TopLeft, Vector2.zero, new Vector2(h * 1.1f, h * 2f), stripe, 0);
                    bar.pivot = UiKit.Centre; bar.anchoredPosition = new Vector2(at, -h / 2f); bar.localRotation = Quaternion.Euler(0f, 0f, -40f);
                }
                return rt;
            }

            /// <summary>A button with a picture: primary is teal, destructive has a red edge and its sign, paper is cream.</summary>
            protected Row Choice(MenuFlow.Item item, float x, float y, float w, float h, UiIcon icon, Kind kind = Kind.Plain)
            {
                int font = h >= 52f ? UiTypeScale.Title : h >= 40f ? UiTypeScale.Body : UiTypeScale.Label;
                bool narrow = w < 200f;       // a small picture leaves a long word its line
                float size = Mathf.Min(narrow ? 18f : 26f, h - 14f), indent = size + (narrow ? 18f : 24f);
                var row = M.AddRow(item, x, y, w, h, font, indent);
                if (kind == Kind.Primary) row.Rest = UiPalette.Teal;
                if (kind == Kind.Paper) { row.Rest = UiPalette.Cream; row.Ink = UiPalette.Ink; }
                if (kind == Kind.Danger) UiKit.Box(row.Rect, "Stripe", UiKit.Left, Vector2.zero, new Vector2(7f, h), UiTokens.Danger, 3);
                var mark = UiKit.Icon(row.Rect, UiKit.Left, new Vector2(narrow ? 10f : 14f, 0f), size, icon, row.Ink, "Mark");
                uint ink = kind == Kind.Danger ? UiTokens.Danger : row.Ink;
                row.Paint = focused => mark.color = UiKit.Tok(focused ? UiPalette.Ink : ink);
                return row;
            }

            /// <summary>The height a wrapped text of this width needs.</summary>
            protected static float Needed(Text text, float width)
            {
                var settings = text.GetGenerationSettings(new Vector2(width, 0f));
                settings.resizeTextForBestFit = false;
                return Mathf.Ceil(text.cachedTextGeneratorForLayout.GetPreferredHeight(text.text, settings) / text.pixelsPerUnit) + 2f;
            }

            protected static UiIcon StateIcon(LevelProgress progress, int n) =>
                progress.Passed(n) ? UiIcon.Check : !progress.CanPlay(n) ? UiIcon.Lock : progress.Tried(n) ? UiIcon.Cross : UiIcon.Flag;
        }

        /// <summary>
        /// The printed timetable beside the route map and on the day sheet: the facts of one level as aligned label and value rows.
        /// Built once with fixed slots; <see cref="Show"/> only moves and rewrites them.
        /// </summary>
        sealed class Timetable
        {
            const int Slots = 9;
            static readonly string[] Keys = { "level.info.route", "level.info.time", "level.info.angry", "level.info.missed", "level.info.waiting", "level.info.breakdowns", "level.info.weather", "level.info.reward" };
            static readonly UiIcon[] Icons = { UiIcon.Route, UiIcon.Clock, UiIcon.Warning, UiIcon.Pin, UiIcon.People, UiIcon.Wrench, UiIcon.Info, UiIcon.Coin };

            float _w, _h; bool _short;
            Image _band, _bandIcon, _stateIcon, _fill, _emblem; Text _title, _note, _state, _progress; RectTransform _track;
            readonly Image[] _icons = new Image[Slots], _rules = new Image[Slots];
            readonly Text[] _labels = new Text[Slots], _values = new Text[Slots];
            string[] _prefixes;

            public void Build(RectTransform paper, float w, float h, Func<string, string> t)
            {
                _w = w; _h = h; _short = h < 460f;
                _prefixes = Keys.Select(k => { string s = t(k); int at = s.IndexOf('{'); return at > 0 ? s.Substring(0, at) : s; }).ToArray();
                float band = _short ? 44f : 60f;
                _band = UiKit.Box(paper, "Band", UiKit.TopLeft, Vector2.zero, new Vector2(w, band), UiPalette.TealDeep, UiMetrics.RadiusLarge).GetComponent<Image>();
                _bandIcon = UiKit.Icon(paper, UiKit.TopLeft, new Vector2(16f, -(band - 28f) / 2f), 28f, UiIcon.Flag, UiPalette.Cream);
                _title = UiKit.Text(paper, UiKit.TopLeft, new Vector2(56f, -2f), new Vector2(w - 70f, band - 4f), UiFace.SignHeavy, _short ? 28 : 36, UiPalette.Cream, TextAnchor.MiddleLeft, true, "Title");
                for (int i = 0; i < Slots; i++)
                {
                    _rules[i] = UiKit.Box(paper, "Rule", UiKit.TopLeft, Vector2.zero, new Vector2(w - 28f, 1f), UiPalette.CreamDim, 0).GetComponent<Image>();
                    _icons[i] = UiKit.Icon(paper, UiKit.TopLeft, Vector2.zero, 18f, UiIcon.Info, UiPalette.MutedOnCream);
                    _labels[i] = UiKit.Text(paper, UiKit.TopLeft, Vector2.zero, new Vector2(100f, 24f), UiFace.Regular, UiTypeScale.Label, UiPalette.MutedOnCream, TextAnchor.MiddleLeft, true, "Label");
                    _values[i] = UiKit.Text(paper, UiKit.TopLeft, Vector2.zero, new Vector2(100f, 24f), UiFace.Bold, UiTypeScale.Body, UiPalette.Ink, TextAnchor.MiddleRight, true, "Value");
                }
                _emblem = UiKit.Icon(paper, UiKit.TopLeft, Vector2.zero, 96f, UiIcon.Info, UiPalette.CreamDim, "Emblem");
                _note = UiKit.Text(paper, UiKit.TopLeft, Vector2.zero, new Vector2(w - 32f, 100f), UiFace.Regular, UiTypeScale.Body, UiPalette.Ink, TextAnchor.UpperLeft, true, "Note");
                _stateIcon = UiKit.Icon(paper, UiKit.TopLeft, Vector2.zero, 22f, UiIcon.Flag, UiPalette.Ink);
                _state = UiKit.Text(paper, UiKit.TopLeft, Vector2.zero, new Vector2(w - 58f, 44f), UiFace.Bold, UiTypeScale.Label, UiPalette.Ink, TextAnchor.MiddleLeft, true, "State");
                _track = UiKit.Box(paper, "Track", UiKit.TopLeft, Vector2.zero, new Vector2(w - 32f, 8f), UiPalette.CreamDim, 4);
                _fill = UiKit.Box(_track, "Fill", UiKit.Left, Vector2.zero, new Vector2(8f, 8f), UiPalette.Teal, 4).GetComponent<Image>();
                _progress = UiKit.Text(paper, UiKit.TopLeft, Vector2.zero, new Vector2(w - 32f, 40f), UiFace.Regular, UiTypeScale.Label, UiPalette.MutedOnCream, TextAnchor.UpperLeft, true, "Progress");
            }

            /// <param name="rows">"label: value" lines; empty for a page that only has a note.</param>
            /// <param name="state">The level's standing, or null to leave it out.</param>
            public void Show(string title, UiIcon icon, uint band, IReadOnlyList<string> rows, string note, string state, UiIcon stateIcon, string progress, float passed)
            {
                if (_title.text != title) _title.text = title;
                _bandIcon.sprite = UiArt.Icon(icon); _band.color = UiKit.Tok(band);
                float top = _band.rectTransform.sizeDelta.y + (_short ? 4f : 8f);
                float footer = _short ? 46f : 58f;                                     // bar and progress line
                float stateHeight = state == null ? 0f : (_short ? 40f : 48f);
                float room = _h - top - footer - stateHeight - 8f;
                int count = Mathf.Min(Slots, rows.Count);
                float step = Mathf.Min(_short ? 27f : 38f, count > 0 ? room / (count + 0.6f) : 0f);      // the route line is a little taller
                float labelWidth = Mathf.Round((_w - 56f) * 0.66f), y = top;
                for (int i = 0; i < Slots; i++)
                {
                    bool on = i < count;
                    _rules[i].enabled = _icons[i].enabled = on; _labels[i].enabled = _values[i].enabled = on;
                    if (!on) continue;
                    int kind = Array.FindIndex(_prefixes, p => rows[i].StartsWith(p, StringComparison.Ordinal));
                    FlowPage.Split(rows[i], out var label, out var value);
                    bool route = kind == 0;
                    float h = route ? step * 1.6f : step;
                    _icons[i].sprite = UiArt.Icon(kind >= 0 ? Icons[kind] : UiIcon.Info);
                    Place(_icons[i].rectTransform, 14f, y + (h - 18f) / 2f, 18f, 18f);
                    float wide = route ? Mathf.Round((_w - 56f) * 0.26f) : labelWidth;
                    Place(_labels[i].rectTransform, 40f, y, wide - 4f, h);
                    Place(_values[i].rectTransform, 40f + wide, y, _w - 54f - wide, h);
                    _values[i].fontSize = _values[i].resizeTextMaxSize = route ? UiTypeScale.Label : UiTypeScale.Body;
                    if (_labels[i].text != label) _labels[i].text = label;
                    if (_values[i].text != value) _values[i].text = value;
                    y += h;
                    Place(_rules[i].rectTransform, 14f, y - 1f, _w - 28f, 1f);
                }

                float bottom = _h - footer;
                float free = bottom - top - 130f, emblem = Mathf.Min(150f, free - 10f);
                _emblem.enabled = count == 0 && emblem >= 60f;
                if (_emblem.enabled) { _emblem.sprite = UiArt.Icon(icon); Place(_emblem.rectTransform, (_w - emblem) / 2f, top + 130f + (free - emblem) / 2f, emblem, emblem); }
                _note.enabled = note.Length > 0;
                if (note.Length > 0) Place(_note.rectTransform, 16f, y + 8f, _w - 32f, Mathf.Max(24f, bottom - stateHeight - y - 16f));
                if (_note.text != note) _note.text = note;

                _stateIcon.enabled = _state.enabled = state != null;
                if (state != null)
                {
                    float sy = count > 0 ? Mathf.Min(y + 6f, bottom - stateHeight) : bottom - stateHeight;
                    _stateIcon.sprite = UiArt.Icon(stateIcon);
                    Place(_stateIcon.rectTransform, 14f, sy + (stateHeight - 22f) / 2f, 22f, 22f);
                    Place(_state.rectTransform, 44f, sy, _w - 58f, stateHeight);
                    if (_state.text != state) _state.text = state;
                }

                Place(_track, 16f, bottom + 4f, _w - 32f, 8f);
                _fill.rectTransform.sizeDelta = new Vector2(Mathf.Clamp01(passed) * (_w - 32f), 8f); _fill.enabled = passed > 0f;
                Place(_progress.rectTransform, 16f, bottom + 18f, _w - 32f, footer - 22f);
                if (_progress.text != progress) _progress.text = progress;
            }

            static void Place(RectTransform rt, float x, float y, float w, float h) { rt.anchoredPosition = new Vector2(x, -y); rt.sizeDelta = new Vector2(w, h); }
        }

        /// <summary>Today's duty sheet: a calendar leaf with the day's number, the timetable of its level and the way to work.</summary>
        sealed class DayPage : FlowPage
        {
            public override string Signature() => M.DayBody();

            public override void Build(IReadOnlyList<MenuFlow.Item> items)
            {
                var area = Frame(UiIcon.Clock, 960f);
                float left = Mathf.Min(420f, Mathf.Floor(area.width * 0.44f)), gap = 20f;
                float main = Short ? 52f : 68f, other = Short ? 36f : 46f, spacing = Short ? 8f : 10f;
                float buttons = main + (items.Count - 1) * (other + spacing);
                float sheetHeight = area.height - buttons - 14f;

                int day = Game.Day;
                var lines = M.DayBody().Split('\n').ToList();
                string progress = lines[lines.Count - 1];
                var rows = new List<string>(); var state = new List<string>();
                if (day >= 1)
                {
                    int blank = lines.IndexOf("");
                    rows = lines.GetRange(1, blank - 1);
                    state = lines.GetRange(blank + 1, lines.Count - blank - 2);
                }

                // the leaf: two binder holes, the company on a teal band, the number, where this day stands
                var leaf = Paper("Leaf", area.x, area.y, left, sheetHeight);
                float band = Short ? 38f : 54f;
                At(leaf, "Band", 0f, 0f, left, band, UiPalette.TealDeep, UiMetrics.RadiusLarge);
                At(leaf, "Square", 0f, band - 12f, left, 12f, UiPalette.TealDeep, 0);
                foreach (float x in new[] { 22f, left - 34f }) Dot(leaf, x, (band - 12f) / 2f, 12f, UiPalette.Cream, "Hole");
                Words(leaf, 46f, 2f, left - 92f, band - 4f, UiFace.Sign, Short ? 24 : 30, UiPalette.Cream, TextAnchor.MiddleCenter).text = T("menu.head.title").ToUpperInvariant();
                float foot = Short ? 56f : 92f;
                float numberHeight = sheetHeight - band - foot - 8f;
                var number = Words(leaf, 16f, band + 2f, left - 32f, numberHeight, UiFace.SignHeavy, Mathf.RoundToInt(Mathf.Min(230f, numberHeight * 0.74f)), UiPalette.Ink, TextAnchor.MiddleCenter, "Day");
                number.text = day >= 1 ? day.ToString() : "-";
                UiKit.Dashes(leaf, UiKit.TopLeft, new Vector2(16f, -(sheetHeight - foot - 4f)), left - 32f, UiPalette.MutedOnCream);
                if (day >= 1 && state.Count > 0)
                {
                    Icon(leaf, 18f, sheetHeight - foot + (foot - 30f) / 2f, 30f, StateIcon(Game.Progress, day), UiPalette.TealDeep);
                    Words(leaf, 58f, sheetHeight - foot + 2f, left - 72f, foot - 6f, UiFace.Bold, UiTypeScale.Body, UiPalette.Ink, TextAnchor.MiddleLeft, "State").text = string.Join("\n", state);
                }

                float y = area.y + sheetHeight + 14f;
                for (int i = 0; i < items.Count; i++)
                {
                    bool first = i == 0;
                    Choice(items[i], area.x, y, left, first ? main : other, first ? UiIcon.Play : items[i].Id == "back" ? UiIcon.Left : UiIcon.Route, first ? Kind.Primary : Kind.Plain);
                    y += (first ? main : other) + spacing;
                }

                float cardX = area.x + left + gap, cardWidth = area.xMax - cardX;
                var card = Paper("Timetable", cardX, area.y, cardWidth, area.height);
                var table = new Timetable();
                table.Build(card, cardWidth, area.height, T);
                table.Show(day >= 1 ? lines[0] : T("menu.head.levels"), UiIcon.Flag, UiPalette.TealDeep, rows, "", null, UiIcon.Flag, progress,
                    Game.Progress.PassedCount / (float)Mathf.Max(1, Game.LevelCount));
            }
        }

        /// <summary>
        /// The campaign as a route map: each column is a line, each level a stop on it (passed: tick, best time and stars; tried:
        /// cross; open: empty ring; locked: padlock; the line is solid as far as it has been travelled), with the printed timetable
        /// of the focused stop beside it. The contract board takes its place as a row of job tickets.
        /// </summary>
        sealed class LevelsPage : FlowPage
        {
            const int PerLine = 5;
            Timetable _table; string _shown; Text _boardNote;
            readonly List<string> _bottom = new List<string>();
            int _levels, _contracts;

            public override void Build(IReadOnlyList<MenuFlow.Item> items)
            {
                _table = null; _boardNote = null; _shown = null; _bottom.Clear();
                _levels = items.Count(IsLevelButton); _contracts = items.Count(i => i.Id.StartsWith("contract."));
                if (_contracts > 0) Board(items); else Map(items);
            }

            public override bool Adjust(int direction)
            {
                string focused = M.Flow.Navigator.FocusedId;
                if (focused == null) return false;
                if (focused.StartsWith("contract."))
                {
                    int to = int.Parse(focused.Substring(9)) + direction;
                    return to >= 0 && to < _contracts && M.Flow.Navigator.SetFocus("contract." + to).IsOk;
                }
                int at = _bottom.IndexOf(focused);
                if (at >= 0) return at + direction >= 0 && at + direction < _bottom.Count && M.Flow.Navigator.SetFocus(_bottom[at + direction]).IsOk;
                if (!focused.StartsWith("level.")) return false;
                int level = int.Parse(focused.Substring(6)) + direction * PerLine;
                return level >= 1 && level <= _levels && M.Flow.Navigator.SetFocus("level." + level).IsOk;
            }

            // ------------------------------------------------------------ the route map
            void Map(IReadOnlyList<MenuFlow.Item> items)
            {
                var area = Frame(UiIcon.Route, 1200f);
                float cardWidth = Mathf.Clamp(Mathf.Floor(area.width * 0.34f), 340f, 400f), gap = 20f;
                float mapWidth = area.width - cardWidth - gap;
                float entry = Short ? 40f : 54f, head = Short ? 24f : 34f;
                int lines = Mathf.Max(1, (_levels + PerLine - 1) / PerLine);
                float between = 10f;
                float column = Mathf.Min(260f, Mathf.Floor((mapWidth - between * (lines - 1)) / lines));
                float left = area.x + Mathf.Round((mapWidth - (column * lines + between * (lines - 1))) / 2f);
                float top = area.y + head, step = Mathf.Floor((area.height - head - entry - (Short ? 8f : 14f)) / PerLine);
                float card = step - (Short ? 6f : 10f);

                for (int line = 0; line < lines; line++)
                {
                    int first = line * PerLine + 1, last = Mathf.Min(_levels, first + PerLine - 1);
                    float x = left + line * (column + between);
                    var pill = At(Decor, "Line", x, area.y, column, head - (Short ? 4f : 8f), UiPalette.TealDeep, UiMetrics.RadiusSmall);
                    Words(pill, 6f, 0f, column - 12f, head - (Short ? 4f : 8f), UiFace.SignHeavy, Short ? 18 : 22, UiPalette.Cream, TextAnchor.MiddleCenter).text = first + " – " + last;
                }

                int n = 0;
                foreach (var item in items.Where(IsLevelButton))
                {
                    int line = n / PerLine, place = n % PerLine;
                    Stop(item, n + 1, left + line * (column + between), top + place * step, column, card, step - card, place > 0, place < PerLine - 1 && n + 1 < _levels);
                    n++;
                }

                // what is not a level: free drive, the night, the contracts and the way back, each with a look of its own
                var others = items.Where(i => !IsLevelButton(i)).ToList();
                float y = area.yMax - entry, weight = others.Sum(i => i.Id == "back" ? 0.7f : 1f), space = 10f;
                float unit = (mapWidth - space * (others.Count - 1)) / weight, at = area.x;
                foreach (var item in others)
                {
                    float w = Mathf.Floor(unit * (item.Id == "back" ? 0.7f : 1f));
                    Entry(item, at, y, w, entry);
                    _bottom.Add(item.Id);
                    at += w + space;
                }

                float cardX = area.xMax - cardWidth;
                var paper = Paper("Timetable", cardX, area.y, cardWidth, area.height);
                _table = new Timetable();
                _table.Build(paper, cardWidth, area.height, T);
            }

            void Entry(MenuFlow.Item item, float x, float y, float w, float h)
            {
                var icon = item.Id == "level.night" ? UiIcon.Moon : item.Id == "level.contracts" ? UiIcon.Ticket : item.Id == "back" ? UiIcon.Left : UiIcon.Bus;
                var row = Choice(item, x, y, w, h, icon, item.Id == "level.contracts" ? Kind.Paper : Kind.Plain);
                if (item.Id == "level.free") UiKit.Box(row.Rect, "Edge", UiKit.Bottom, Vector2.zero, new Vector2(w - 16f, 4f), UiPalette.Teal, 2);
                if (item.Id == "level.night")
                {
                    row.Rest = UiPalette.InkSunken;
                    UiKit.Outline(row.Rect, UiPalette.Line, UiMetrics.RadiusMedium, 2);
                    Dot(row.Rect, w - 14f, 7f, 4f, UiPalette.Cream, "Star"); Dot(row.Rect, w - 26f, h - 13f, 3f, UiPalette.Muted, "Star"); Dot(row.Rect, w - 40f, 9f, 2.5f, UiPalette.Muted, "Star");
                }
            }

            // one level: a stop on its line
            void Stop(MenuFlow.Item item, int level, float x, float y, float w, float h, float gap, bool above, bool below)
            {
                var progress = Game.Progress;
                bool passed = progress.Passed(level), locked = !progress.CanPlay(level), tried = !passed && !locked && progress.Tried(level);
                bool here = !passed && !locked && level == Game.Day;
                var row = M.AddRow(item, x, y, w, h);
                row.Label.enabled = false;            // the stop draws the number and the mark itself
                if (locked) { row.Rest = UiPalette.InkSunken; row.Ink = UiPalette.Muted; }

                const float centre = 22f;
                float mark = Mathf.Min(30f, h - 14f), middle = h / 2f;
                if (above) Segment(row.Rect, centre, -gap / 2f, middle + gap / 2f, progress.Passed(level - 1));
                if (below) Segment(row.Rect, centre, middle, h - middle + gap / 2f, passed);

                Image disc, inside = null;
                if (locked) disc = At(row.Rect, "Lock", centre - mark / 2f, middle - mark / 2f, mark, mark, UiPalette.Line, UiMetrics.RadiusSmall).GetComponent<Image>();
                else disc = Dot(row.Rect, centre - mark / 2f, middle - mark / 2f, mark, UiPalette.Cream, "Stop");
                if (!passed && !locked) inside = Dot(disc.rectTransform, 3.5f, 3.5f, mark - 7f, UiPalette.InkRaised, "Hole");
                Image symbol = passed || locked || tried ? UiKit.Icon(disc.rectTransform, UiKit.Centre, Vector2.zero, mark * 0.7f, passed ? UiIcon.Check : locked ? UiIcon.Lock : UiIcon.Cross,
                    locked ? UiPalette.Cream : tried ? UiPalette.Cream : UiPalette.Ink, "Sign") : null;

                float textLeft = centre + mark / 2f + 8f;
                bool tall = h >= 66f;
                float upper = tall ? Mathf.Round(h * 0.56f) : h - 20f;
                var number = Words(row.Rect, textLeft, 1f, 40f, upper, UiFace.SignHeavy, tall ? 38 : 30, locked ? UiPalette.Muted : UiPalette.Cream, TextAnchor.MiddleLeft, "Number");
                number.text = level.ToString();

                Text time = null; Image bus = null; Image[] stars = null;
                var best = progress.Best[level - 1];
                if (passed && best.Passed)
                {
                    time = Words(row.Rect, textLeft + 40f, 1f, w - textLeft - 48f, upper, UiFace.Bold, UiTypeScale.Label, UiPalette.Cream, TextAnchor.MiddleRight, "Time");
                    time.text = DemoGame.Clock(best.TimeSec);
                    float size = Mathf.Min(16f, Mathf.Floor((w - textLeft - 16f) / 5.6f));
                    var rt = UiKit.Stars(row.Rect, UiKit.TopLeft, new Vector2(textLeft, -(upper + (h - upper - size) / 2f - 2f)), size, best.Stars, 5, UiPalette.Cream, UiPalette.Muted);
                    stars = rt.GetComponentsInChildren<Image>();
                }
                if (here) bus = Icon(row.Rect, w - 32f, (upper - 22f) / 2f + 2f, 22f, UiIcon.Bus, UiPalette.Cream, "Here");

                row.Paint = focused =>
                {
                    uint ink = focused ? UiPalette.Ink : locked ? UiPalette.Muted : UiPalette.Cream;
                    number.color = UiKit.Tok(ink);
                    disc.color = UiKit.Tok(locked ? (focused ? UiPalette.Ink : UiPalette.Line) : focused ? UiPalette.Ink : UiPalette.Cream);
                    if (inside != null) inside.color = UiKit.Tok(focused ? UiPalette.Amber : UiPalette.InkRaised);
                    if (symbol != null) symbol.color = UiKit.Tok(passed ? (focused ? UiPalette.Cream : UiPalette.Ink) : locked ? UiPalette.Cream : focused ? UiPalette.Ink : UiPalette.Cream);
                    if (time != null) time.color = UiKit.Tok(ink);
                    if (bus != null) bus.color = UiKit.Tok(ink);
                    if (stars != null) for (int i = 0; i < stars.Length; i++) stars[i].color = UiKit.Tok(focused ? UiPalette.Ink : i < best.Stars ? UiPalette.Cream : UiPalette.Muted);
                };
            }

            // solid where the line has been travelled, dashed beyond
            static void Segment(RectTransform row, float x, float y, float length, bool travelled)
            {
                if (travelled) UiKit.Box(row, "Way", UiKit.TopLeft, new Vector2(x - 3f, -y), new Vector2(6f, length), UiPalette.Teal, 0);
                else UiKit.Dashes(row, UiKit.TopLeft, new Vector2(x - 2f, -y), length, UiPalette.Line, true, 4f, 6, 5);
            }

            // ------------------------------------------------------------ the contract board
            void Board(IReadOnlyList<MenuFlow.Item> items)
            {
                var area = Frame(UiIcon.Ticket, 1140f);
                var heading = M._heading.rectTransform;       // the board says what is on the wall, not "choose a level"
                M._heading.gameObject.SetActive(false);
                Words(Decor, heading.anchoredPosition.x, -heading.anchoredPosition.y, heading.sizeDelta.x, heading.sizeDelta.y, UiFace.SignHeavy, 44, UiPalette.Cream, TextAnchor.MiddleLeft, "Title").text = T("contract.board");
                float note = Short ? 30f : 44f, entry = Short ? 40f : 52f, gap = 14f;
                var wall = Card("Wall", area.x, area.y, area.width, area.height);
                _boardNote = Words(wall, 16f, 4f, area.width - 32f, note, UiFace.Regular, UiTypeScale.Body, UiPalette.Cream, TextAnchor.MiddleCenter, "Note");

                float width = Mathf.Floor((area.width - 32f - gap * (_contracts - 1)) / Mathf.Max(1, _contracts));
                float height = area.height - note - entry - 30f;
                // the three tickets are set alike: their rows leave room for the longest bonus goals on the board
                var probe = Words(Decor, 0f, 0f, width - 50f, 100f, UiFace.Bold, height < 340f ? UiTypeScale.Caption : UiTypeScale.Label, UiPalette.Ink);
                float goals = 0f;
                for (int i = 0; i < _contracts; i++)
                {
                    float sum = 0f;
                    var lines = M.ContractBody(i).Split('\n');
                    for (int k = 9; k < lines.Length; k++) sum += GoalHeight(probe, lines[k], width - 50f, height < 340f);
                    goals = Mathf.Max(goals, sum);
                }
                Discard(probe.gameObject);
                for (int i = 0; i < _contracts; i++)
                    JobTicket(items[i], i, area.x + 16f + i * (width + gap), area.y + note + 8f, width, height, goals);

                var others = items.Skip(_contracts).ToList();
                float y = area.y + area.height - entry - 12f, w = Mathf.Min(260f, (area.width - 32f - gap) / 2f);
                float x = area.x + Mathf.Round((area.width - (w * others.Count + gap * (others.Count - 1))) / 2f);
                foreach (var item in others)
                {
                    Choice(item, x, y, w, entry, item.Id == "back" ? UiIcon.Left : UiIcon.Bus);
                    _bottom.Add(item.Id);
                    x += w + gap;
                }
            }

            // a bonus goal is a sentence: it gets the lines it needs
            static float GoalHeight(Text probe, string words, float width, bool tight)
            {
                probe.text = words;
                return Mathf.Max(tight ? 22f : 34f, Needed(probe, width) + 2f);
            }

            // a job ticket: the order on top, the conditions in the middle, the pay on the stub
            void JobTicket(MenuFlow.Item item, int place, float x, float y, float w, float h, float goalsRoom)
            {
                var contract = Game.ContractBoard()[place];
                var lines = M.ContractBody(place).Split('\n');
                var row = M.AddRow(item, x, y, w, h, 34, 16f, true, UiFace.SignHeavy);
                row.Rest = UiPalette.Cream; row.Ink = UiPalette.Ink;
                bool tight = h < 340f;
                float head = tight ? 32f : 52f, stub = tight ? 34f : 62f, tier = tight ? 20f : 24f, tall = tight ? 1.15f : 1.7f;     // tier: a Chinese line stands taller than a Latin one
                Place(row.Label.rectTransform, 16f, 2f, w - 32f, head);
                var texts = new List<Text>(); var images = new List<Image>();

                var sub = Words(row.Rect, 16f, head - 2f, w - 32f, tier, UiFace.Bold, tight ? UiTypeScale.Caption : UiTypeScale.Label, UiPalette.MutedOnCream, TextAnchor.MiddleLeft, "Tier");
                sub.text = lines[0]; texts.Add(sub);
                float top = head + tier + (tight ? 4f : 6f);
                Tear(row.Rect, top - 3f, w);

                // route, time, angry, missed, waiting, breakdowns, weather (the reward is on the stub), then the bonus goals
                var icons = new[] { UiIcon.Route, UiIcon.Clock, UiIcon.Warning, UiIcon.Pin, UiIcon.People, UiIcon.Wrench, UiIcon.Info };
                int goals = contract.Goals.Count;
                float bottom = h - stub - (tight ? 4f : 6f);
                float step = Mathf.Min(30f, Mathf.Floor((bottom - top - 4f - goalsRoom) / (icons.Length - 1 + tall)));
                float at = top + 2f, size = Mathf.Min(17f, step - 1f);
                int font = step < 24f ? UiTypeScale.Caption : UiTypeScale.Label;
                for (int i = 0; i < icons.Length; i++)
                {
                    Split(lines[1 + i], out var label, out var value);
                    float high = i == 0 ? Mathf.Round(step * tall) : step;
                    images.Add(Icon(row.Rect, 14f, at + (high - size) / 2f, size, icons[i], UiPalette.MutedOnCream));
                    if (i == 0)      // the route is long: it has the whole width
                    {
                        var route = Words(row.Rect, 38f, at, w - 50f, high, UiFace.Bold, font, UiPalette.Ink, TextAnchor.MiddleLeft, "Route");
                        route.text = value; texts.Add(route);
                    }
                    else
                    {
                        // the value takes what it needs, the label all the rest
                        var v = Words(row.Rect, 38f, at, w - 50f, high, UiFace.Bold, font, UiPalette.Ink, TextAnchor.MiddleRight, "Value");
                        v.text = value;
                        float wide = Mathf.Min(UiKit.Width(v) + 4f, Mathf.Round((w - 50f) * 0.55f));
                        Place(v.rectTransform, w - 12f - wide, at, wide, high);
                        var l = Words(row.Rect, 38f, at, w - 56f - wide, high, UiFace.Regular, font, UiPalette.MutedOnCream, TextAnchor.MiddleLeft, "Label");
                        l.text = label; texts.Add(l); texts.Add(v);
                    }
                    at += high;
                }
                float gy = bottom;
                for (int i = goals - 1; i >= 0; i--)
                {
                    var goal = Words(row.Rect, 38f, 0f, w - 50f, 40f, UiFace.Bold, tight ? UiTypeScale.Caption : UiTypeScale.Label, UiPalette.Ink, TextAnchor.MiddleLeft, "Goal");
                    float high = GoalHeight(goal, lines[9 + i], w - 50f, tight);
                    gy -= high;
                    Place(goal.rectTransform, 38f, gy, w - 50f, high);
                    texts.Add(goal);
                    images.Add(Icon(row.Rect, 14f, gy + (high - 18f) / 2f, 18f, UiIcon.Star, UiPalette.TealDeep));
                }

                Tear(row.Rect, h - stub, w);
                Split(lines[8], out var reward, out var amount);
                images.Add(Icon(row.Rect, 16f, h - stub + (stub - 26f) / 2f, 26f, UiIcon.Coin, UiPalette.Ink));
                var pay = Words(row.Rect, 50f, h - stub + 2f, w * 0.45f, stub - 4f, UiFace.Regular, UiTypeScale.Label, UiPalette.MutedOnCream, TextAnchor.MiddleLeft, "Reward");
                var sum = Words(row.Rect, w * 0.5f, h - stub + 2f, w * 0.5f - 16f, stub - 4f, UiFace.SignHeavy, tight ? 28 : 40, UiPalette.Ink, TextAnchor.MiddleRight, "Sum");
                pay.text = reward; sum.text = amount; texts.Add(pay); texts.Add(sum);

                // on amber the grey of the paper is too faint
                var inks = texts.Select(t => t.color).ToArray(); var tints = images.Select(i => i.color).ToArray();
                var ink = UiKit.Tok(UiPalette.Ink);
                row.Paint = focused =>
                {
                    for (int i = 0; i < texts.Count; i++) texts[i].color = focused ? ink : inks[i];
                    for (int i = 0; i < images.Count; i++) images[i].color = focused ? ink : tints[i];
                };
            }

            // the perforation of a ticket, with a bite at each side in the colour of the wall behind
            static void Tear(RectTransform ticket, float y, float w)
            {
                UiKit.Dashes(ticket, UiKit.TopLeft, new Vector2(12f, -y + 1f), w - 24f, UiPalette.MutedOnCream);
                Dot(ticket, -8f, y - 8f, 16f, UiPalette.Ink, "Bite"); Dot(ticket, w - 8f, y - 8f, 16f, UiPalette.Ink, "Bite");
            }

            public override void Refresh()
            {
                string focused = M.Flow.Navigator.FocusedId ?? "";
                string body = M._body.text;
                if (_boardNote != null)
                {
                    bool onTicket = focused.StartsWith("contract.");
                    string key = onTicket ? "ticket" : body;
                    if (_shown == key) return;
                    _shown = key; Set(_boardNote, onTicket ? T("contract.board.note") : body.Replace("\n\n", "  ·  "));
                    return;
                }
                if (_table == null) return;
                string signature = focused + "\n" + body;
                if (_shown == signature) return;
                _shown = signature;

                var lines = body.Split('\n').ToList();
                string progress = lines[lines.Count - 1];
                float passed = Game.Progress.PassedCount / (float)Mathf.Max(1, Game.LevelCount);
                var none = new List<string>();
                if (focused.StartsWith("level.") && focused.Length > 6 && char.IsDigit(focused[6]))
                {
                    int level = int.Parse(focused.Substring(6)), blank = lines.IndexOf("");
                    string state = string.Join("\n", lines.GetRange(blank + 1, lines.Count - blank - 2));
                    _table.Show(lines[0], UiIcon.Flag, UiPalette.TealDeep, lines.GetRange(1, blank - 1), "", state, StateIcon(Game.Progress, level), progress, passed);
                    return;
                }
                string note = string.Join("\n", lines.Take(Mathf.Max(0, lines.Count - 2)));
                if (focused == "level.night") _table.Show(T("level.night"), UiIcon.Moon, UiPalette.InkSunken, none, note, null, UiIcon.Moon, progress, passed);
                else if (focused == "level.free") _table.Show(T(Game.AllLevelsOpen ? "level.drive" : "level.free"), UiIcon.Bus, UiPalette.TealDeep, none, note, null, UiIcon.Bus, progress, passed);
                else if (focused == "level.contracts") _table.Show(T("contract.board"), UiIcon.Ticket, UiPalette.TealDeep, none, body, null, UiIcon.Ticket,
                    string.Format(T("level.info.progress"), Game.Progress.PassedCount, Game.LevelCount, Game.Progress.Cash), passed);
                else _table.Show(T("menu.title.levels"), UiIcon.Route, UiPalette.TealDeep, none, "", null, UiIcon.Route, progress, passed);
            }
        }
    }
}
