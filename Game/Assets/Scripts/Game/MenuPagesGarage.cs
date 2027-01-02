using System;
using System.Collections.Generic;
using System.Linq;
using TerribleTransit.Contracts;
using TerribleTransit.Cosmetics;
using TerribleTransit.Meta;
using TerribleTransit.Sim;
using TerribleTransit.UI;
using TerribleTransit.UI.Runtime;
using UnityEngine;
using UnityEngine.UI;
using Screen = TerribleTransit.UI.Screen;

namespace TerribleTransit.Game
{
    public sealed partial class MenuController
    {
        /// <summary>F09 what the garage, parts, route, settings, tutorial and wardrobe pages have in common.</summary>
        abstract class ShopPage : DefaultPage
        {
            protected static void Shown(Component c, bool on) { if (c.gameObject.activeSelf != on) c.gameObject.SetActive(on); }
            protected static void Tint(Graphic g, uint argb) { var c = UiKit.Tok(argb); if (g.color != c) g.color = c; }
            protected static void Glyph(Image image, UiIcon icon) { var sprite = UiArt.Icon(icon); if (image.sprite != sprite) image.sprite = sprite; }

            protected static Image Mark(RectTransform parent, float x, float y, float size, UiIcon icon, uint colour, string name = "mark")
                => UiKit.Icon(parent, UiKit.TopLeft, new Vector2(x, -y), size, icon, colour, name);

            protected static void Place(Text text, float x, float y, float w, float h)
            {
                text.rectTransform.anchoredPosition = new Vector2(x, -y); text.rectTransform.sizeDelta = new Vector2(w, h);
            }

            protected static Image[] Blocks(RectTransform segments) => Enumerable.Range(0, segments.childCount).Select(i => segments.GetChild(i).GetComponent<Image>()).ToArray();

            protected static void Fill(Image[] blocks, int lit, uint on, uint off)
            {
                for (int i = 0; i < blocks.Length; i++) Tint(blocks[i], i < lit ? on : off);
            }

            /// <summary>Money, rank and contract tier as three small entries with their icons: the lines of the company summary.</summary>
            protected sealed class Wallet
            {
                static readonly UiIcon[] Icons = { UiIcon.Coin, UiIcon.Star, UiIcon.Ticket };
                RectTransform _root; readonly Text[] _lines = new Text[3]; readonly Image[] _marks = new Image[3]; string _shown;

                public void Build(ShopPage page, RectTransform parent, float x, float y, float w, float h, bool stacked)
                {
                    _shown = null;
                    _root = page.At(parent, "Wallet", x, y, w, h, UiPalette.InkRaised);
                    float left = 12f, row = stacked ? h / 3f : h;
                    float[] share = { 0.24f, 0.48f, 0.28f };
                    for (int i = 0; i < 3; i++)
                    {
                        float cell = stacked ? w - 24f : (w - 24f) * share[i];
                        float cx = stacked ? 12f : left, cy = stacked ? i * row : 0f;
                        _marks[i] = Mark(_root, cx, cy + (row - 18f) / 2f, 18f, Icons[i], UiPalette.Amber);
                        _lines[i] = page.Words(_root, cx + 26f, cy + 1f, cell - 34f, row - 2f, UiFace.Bold, UiTypeScale.Label, UiPalette.Cream, TextAnchor.MiddleLeft);
                        left += cell;
                    }
                }

                public void Show(string summary)
                {
                    if (summary == _shown) return;
                    _shown = summary;
                    var parts = summary.Length > 0 ? summary.Split('\n') : new string[0];
                    Shown(_root, parts.Length > 0);
                    for (int i = 0; i < 3; i++)
                    {
                        Shown(_marks[i], i < parts.Length); Shown(_lines[i], i < parts.Length);
                        if (i < parts.Length) _lines[i].text = parts[i];
                    }
                }
            }

            /// <summary>Why the shop said no, with a warning sign; hidden while it has nothing to say.</summary>
            protected sealed class Refusal
            {
                Image _mark; Text _text;
                public void Build(ShopPage page, RectTransform parent, float x, float y, float w, float h)
                {
                    _mark = Mark(parent, x, y + (h - 18f) / 2f, 18f, UiIcon.Warning, UiPalette.Attention);
                    _text = page.Words(parent, x + 26f, y, w - 26f, h, UiFace.Bold, UiTypeScale.Label, UiPalette.Attention, TextAnchor.MiddleLeft, "Refusal");
                    Shown(_mark, false); Shown(_text, false);
                }

                public void Show(string said)
                {
                    bool on = said.Length > 0;
                    Shown(_mark, on); Shown(_text, on);
                    if (on) Set(_text, said);
                }
            }
        }

        // ================================================================ garage
        /// <summary>The showroom: the company's buses on the left, the chosen or pointed-at one in the round on the right with what it can do.</summary>
        sealed class GaragePage : ShopPage
        {
            protected override UiIcon Icon => UiIcon.Bus;

            sealed class BusRow { public Row Row; public int Bus; public Image Ride, Mark; public Text State; public bool Marked; }

            struct Sheet { public int Seats, Riders, Stations; public float Speed, Accel, Brake; }

            const float FirstYaw = 52f;                    // from the front and the door side, a little more side than front

            static readonly string[] SpecKeys = { "garage.spec.seats", "garage.spec.riders", "garage.spec.stations", "garage.spec.speed", "garage.spec.accel", "garage.spec.brakes" };

            readonly List<BusRow> _buses = new List<BusRow>();
            readonly Dictionary<int, Sheet> _sheets = new Dictionary<int, Sheet>();
            readonly Text[] _specValues = new Text[6];
            readonly Image[][] _specBars = new Image[6][];
            readonly Wallet _wallet = new Wallet();
            readonly Refusal _refusal = new Refusal();
            Action _others;
            GaragePreview _preview;
            RawImage _view;
            RectTransform _stage;
            Text _name, _state, _note, _noModel;
            Image _stateMark;
            Sheet _most;
            float _yaw = FirstYaw, _again;
            int _shown;
            (int bus, float yaw, int width, int height)? _drawn;

            public override void Build(IReadOnlyList<MenuFlow.Item> items)
            {
                _buses.Clear(); _sheets.Clear(); _drawn = null; _shown = -1;
                var area = Frame(UiIcon.Bus, 1240f);
                bool low = Short;
                float list = Mathf.Round(Mathf.Clamp(area.width * 0.31f, 280f, 380f));
                float bus = low ? 50f : 66f, gap = low ? 6f : 8f, other = low ? 34f : 44f, y = area.y;
                // with the later buses listed the rows are shorter, so that all of them fit
                int buses = items.Count(i => i.Id.StartsWith("bus."));
                if (buses > 0) bus = Mathf.Min(bus, Mathf.Floor((area.height - (items.Count - buses) * (other + gap)) / buses) - gap);
                bool tight = bus < (low ? 50f : 60f);

                foreach (var item in items)
                {
                    if (item.Id.StartsWith("bus."))
                    {
                        var row = M.AddRow(item, area.x, y, list, bus, tight ? UiTypeScale.Label : low ? UiTypeScale.Body : UiTypeScale.Title);
                        Place(row.Label, 54f, tight ? 1f : low ? 3f : 7f, list - 62f, tight ? 22f : low ? 24f : 30f);
                        var entry = new BusRow { Row = row, Bus = int.Parse(item.Id.Substring(4)) };
                        entry.Ride = Mark(row.Rect, 14f, (bus - 28f) / 2f, 28f, UiIcon.Bus, UiPalette.Cream);
                        entry.Mark = Mark(row.Rect, 54f, bus - (tight ? 16f : low ? 20f : 26f), 14f, UiIcon.Check, UiPalette.Muted);
                        entry.State = Words(row.Rect, 74f, bus - (tight ? 19f : low ? 23f : 29f), list - 82f, tight ? 18f : 20f, UiFace.Regular, UiTypeScale.Caption, UiPalette.Muted, TextAnchor.MiddleLeft, "State");
                        row.Paint = focused =>
                        {
                            Tint(entry.Ride, focused ? UiPalette.Ink : UiPalette.Cream);
                            Tint(entry.Mark, focused ? UiPalette.Ink : UiPalette.Muted);
                            Tint(entry.State, focused ? UiPalette.Ink : UiPalette.Muted);
                        };
                        _buses.Add(entry);
                        y += bus + gap;
                    }
                    else
                    {
                        var row = M.AddRow(item, area.x, y, list, other, low ? UiTypeScale.Label : UiTypeScale.Body, 54f);
                        var mark = Mark(row.Rect, 17f, (other - 22f) / 2f, 22f, item.Id == "back" ? UiIcon.Left : UiIcon.Wrench, UiPalette.Cream);
                        row.Paint = focused => Tint(mark, focused ? UiPalette.Ink : UiPalette.Cream);
                        y += other + gap;
                    }
                }

                for (int i = 0; i < DepotCatalog.AllBuses.Count; i++)
                {
                    var sheet = SheetOf(i);
                    _most.Seats = Mathf.Max(_most.Seats, sheet.Seats); _most.Riders = Mathf.Max(_most.Riders, sheet.Riders); _most.Stations = Mathf.Max(_most.Stations, sheet.Stations);
                    _most.Speed = Mathf.Max(_most.Speed, sheet.Speed); _most.Accel = Mathf.Max(_most.Accel, sheet.Accel); _most.Brake = Mathf.Max(_most.Brake, sheet.Brake);
                }
                Showroom(area.x + list + 20f, area.y, area.width - list - 20f, area.height);
            }

            Sheet SheetOf(int index)
            {
                if (_sheets.TryGetValue(index, out var sheet)) return sheet;
                var body = Game.BodyOfBus(index);
                var data = body != null ? body.Layout : Game.BusLayoutData;
                var layout = data != null ? BusLayout.Parse(data.text) : null;
                var handling = DepotCatalog.AllBuses[index].Handling;
                sheet = new Sheet
                {
                    Seats = body != null ? layout.seats.Length : DemoShift.Seats,
                    Riders = body != null ? layout.seats.Length + layout.standing.Length : DemoShift.Capacity,
                    Stations = layout != null && layout.stations != null ? layout.stations.Length : 0,
                    Speed = handling.MaxSpeedKph, Accel = handling.MaxAccelMps2, Brake = handling.MaxBrakeMps2,
                };
                return _sheets[index] = sheet;
            }

            void Showroom(float x, float y, float w, float h)
            {
                bool low = Short || h < 500f;           // an ultrawide screen is not short, its showroom still is
                var card = Card("Showroom", x, y, w, h);
                // everything under the picture has a fixed height; the picture takes at most what is left
                float under = low ? 14f + 32f + 40f + 66f + 22f + 40f : 14f + 42f + 54f + 90f + 28f + 46f;
                float stageHeight = Mathf.Round(Mathf.Min(h * 0.6f, h - under - 10f));
                _stage = At(card, "Stage", 10f, 10f, w - 20f, stageHeight, UiPalette.InkSunken, UiMetrics.RadiusSmall);
                var view = UiKit.Stretch(UiKit.Node(_stage, "View", UiKit.Centre, Vector2.zero, Vector2.zero));
                _view = view.gameObject.AddComponent<RawImage>(); _view.raycastTarget = false; _view.enabled = false;
                _noModel = Words(_stage, 14f, 8f, w - 48f, 40f, UiFace.Regular, UiTypeScale.Caption, UiPalette.Attention, TextAnchor.UpperLeft, "NoModel");
                _noModel.text = T("depot.placeholder.long");

                // turn the bus: Left and Right, or these two keys with the mouse
                float hint = w - 20f - 190f;
                Turn(_stage, "TurnLeft", hint, stageHeight - 32f, UiIcon.Left, -1);
                Turn(_stage, "TurnRight", hint + 32f, stageHeight - 32f, UiIcon.Right, 1);
                var turn = Words(_stage, hint + 70f, stageHeight - 31f, 112f, 24f, UiFace.Regular, UiTypeScale.Caption, UiPalette.Muted, TextAnchor.MiddleLeft, "TurnHint");
                turn.text = T("garage.turn");

                float top = stageHeight + 14f, inner = w - 40f;
                _name = Words(card, 20f, top, inner * 0.62f, low ? 32f : 42f, UiFace.SignHeavy, low ? 26 : 34, UiPalette.Cream, TextAnchor.MiddleLeft, "BusName");
                _stateMark = Mark(card, 20f + inner * 0.62f + 8f, top + (low ? 8f : 12f), 18f, UiIcon.Check, UiPalette.Amber, "StateMark");
                _state = Words(card, 20f + inner * 0.62f + 34f, top, inner * 0.38f - 34f, low ? 32f : 42f, UiFace.Bold, UiTypeScale.Label, UiPalette.Cream, TextAnchor.MiddleLeft, "BusState");
                top += low ? 32f : 42f;
                float noteHeight = low ? 38f : 46f;
                _note = Words(card, 20f, top, inner, noteHeight, UiFace.Regular, low ? UiTypeScale.Caption : UiTypeScale.Label, UiPalette.Muted, TextAnchor.UpperLeft, "BusNote");
                top += noteHeight + (low ? 2f : 8f);

                float column = (inner - 24f) / 2f, line = low ? 22f : 30f;
                for (int i = 0; i < 6; i++)
                {
                    float cx = 20f + (i / 3) * (column + 24f), cy = top + (i % 3) * line;
                    float label = Mathf.Round(column * 0.42f), value = 74f, bar = column - label - value - 8f;
                    var caption = Words(card, cx, cy, label - 6f, line, UiFace.Regular, low ? UiTypeScale.Caption : UiTypeScale.Label, UiPalette.Muted, TextAnchor.MiddleLeft, "SpecName");
                    caption.text = T(SpecKeys[i]);
                    var segments = UiKit.Segments(card, UiKit.TopLeft, new Vector2(cx + label, -(cy + (line - 10f) / 2f)), bar, 10f, 10, 0, UiPalette.Amber, UiPalette.InkSunken, "Spec" + i);
                    _specBars[i] = Blocks(segments);
                    _specValues[i] = Words(card, cx + label + bar + 8f, cy, value, line, UiFace.Bold, UiTypeScale.Label, UiPalette.Cream, TextAnchor.MiddleLeft, "SpecValue");
                }

                float strip = low ? 30f : 36f, bottom = h - strip - 10f;
                _wallet.Build(this, card, 10f, bottom, w - 20f, strip, false);
                _refusal.Build(this, card, 20f, bottom - (low ? 22f : 28f), inner, low ? 20f : 24f);
            }

            void Turn(RectTransform stage, string name, float x, float y, UiIcon icon, int direction)
            {
                var key = At(stage, name, x, y, 28f, 26f, UiPalette.Cream, UiMetrics.RadiusSmall);
                key.GetComponent<Image>().raycastTarget = true;
                UiKit.Icon(key, UiKit.Centre, Vector2.zero, 16f, icon, UiPalette.Ink);
                var button = key.gameObject.AddComponent<Button>(); button.navigation = new Navigation { mode = Navigation.Mode.None };
                button.onClick.AddListener(() => { UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(null); Adjust(direction); M._dirty = true; });
            }

            public override bool Adjust(int direction)
            {
                _yaw = Mathf.Repeat(_yaw + direction * 45f, 360f);
                return true;
            }

            // what stands behind a bus's name: chosen, its price, why it is locked, or that it is already the company's
            string StateOf(int bus, out UiIcon icon)
            {
                if (bus == M.ChosenBus) { icon = UiIcon.Check; return T("depot.chosen"); }
                string tag = Game.BusTag(bus);
                if (tag.Length > 0)
                {
                    var sale = Garage.BusById(DepotCatalog.AllBuses[bus].ItemId);
                    icon = sale != null && tag != string.Format(T("garage.buy"), Math.Round(sale.Price)) ? UiIcon.Lock : UiIcon.Coin;
                    return tag;
                }
                icon = UiIcon.Home;
                return Game.ShopOpen ? T("garage.owned") : "";
            }

            public override void Refresh()
            {
                foreach (var entry in _buses)
                {
                    Set(entry.Row.Label, T(entry.Row.Item.LabelKey));
                    string state = StateOf(entry.Bus, out var icon);
                    Set(entry.State, state);
                    Shown(entry.Mark, state.Length > 0);
                    Glyph(entry.Mark, icon);
                }

                int bus = M.FocusedIndex("bus.", M.ChosenBus);
                var chosen = DepotCatalog.AllBuses[bus];
                string now = StateOf(bus, out var mark);
                Set(_state, now); Shown(_stateMark, now.Length > 0); Glyph(_stateMark, mark);
                if (bus != _shown)
                {
                    _shown = bus;
                    var sheet = SheetOf(bus);
                    _name.text = T(chosen.NameKey);
                    _note.text = T(chosen.NoteKey);
                    Spec(0, sheet.Seats, _most.Seats, sheet.Seats.ToString());
                    Spec(1, sheet.Riders, _most.Riders, sheet.Riders.ToString());
                    Spec(2, sheet.Stations, _most.Stations, sheet.Stations.ToString());
                    Spec(3, sheet.Speed, _most.Speed, string.Format(T("hud.speed_now"), Mathf.RoundToInt(sheet.Speed)));
                    Spec(4, sheet.Accel, _most.Accel, string.Format(T("garage.spec.mps2"), sheet.Accel.ToString("0.0")));
                    Spec(5, sheet.Brake, _most.Brake, string.Format(T("garage.spec.mps2"), sheet.Brake.ToString("0.0")));
                }
                _wallet.Show(Game.GarageSummary());
                _refusal.Show(M._shopSays);
                Draw(bus);
            }

            void Spec(int i, float value, float most, string words)
            {
                _specValues[i].text = words;
                Fill(_specBars[i], most > 0f ? Mathf.Max(1, Mathf.RoundToInt(10f * value / most)) : 0, UiPalette.Amber, UiPalette.InkSunken);
            }

            // the picture is drawn when the bus, the angle or the size changed, and once more shortly after (shaders compiled late)
            void Draw(int bus)
            {
                var body = Game.BodyOfBus(bus);
                bool own = body != null || DepotCatalog.AllBuses[bus].Type == BusType.CityBus && DepotCatalog.AllBuses[bus].Fleet == null;
                Shown(_noModel, !own);
                var prefab = body != null ? body.Prefab : Game.BusPrefab;
                if (!GaragePreview.Possible || prefab == null) return;

                float scale = M.Canvas.scaleFactor;
                int width = Mathf.RoundToInt(_stage.sizeDelta.x * scale), height = Mathf.RoundToInt(_stage.sizeDelta.y * scale);
                var key = (bus, _yaw, width, height);
                bool now = !key.Equals(_drawn) || _preview == null;
                if (!now && !(_again > 0f && Time.unscaledTime >= _again)) return;
                _again = now ? Time.unscaledTime + 0.4f : 0f;
                _drawn = key;
                if (_preview == null) _preview = GaragePreview.Create(M.transform);
                _preview.Use(prefab, UiKit.Tok(UiPalette.Line));
                _preview.Draw(_yaw, width, height, UiKit.Tok(UiPalette.InkSunken), Game.Weather);
                if (_view.texture != _preview.Texture) _view.texture = _preview.Texture;
                _view.enabled = _preview.Texture != null;
            }

            public override void Leave()
            {
                if (_preview != null) _preview.Release();
                _preview = null; _drawn = null; _again = 0f; _yaw = FirstYaw;
            }
        }

        // ================================================================ parts
        /// <summary>The parts shelf: what each upgrade does, how far it is fitted (pips) and what the next level costs.</summary>
        sealed class UpgradesPage : ShopPage
        {
            protected override UiIcon Icon => UiIcon.Wrench;

            sealed class Part
            {
                public Row Row; public UpgradeKind Kind; public Image Tile, Picture, PriceMark; public Text Note, Level, Price; public Image[] Pips; public int Fitted = -1; public bool Focused;
            }

            readonly List<Part> _parts = new List<Part>();
            readonly Wallet _wallet = new Wallet();
            readonly Refusal _refusal = new Refusal();

            static UiIcon PictureOf(UpgradeKind kind)
                => kind == UpgradeKind.Tyres ? UiIcon.Route : kind == UpgradeKind.Cooling ? UiIcon.Gear : kind == UpgradeKind.Fuel ? UiIcon.Power : UiIcon.Door;

            public override void Build(IReadOnlyList<MenuFlow.Item> items)
            {
                _parts.Clear();
                var area = Frame(UiIcon.Wrench, 1180f);
                bool low = Short;
                float side = Mathf.Round(Mathf.Clamp(area.width * 0.29f, 250f, 330f)), w = area.width - side - 16f;
                float back = low ? 36f : 44f, gap = low ? 6f : 10f;
                int count = items.Count(i => i.Id.StartsWith("upgrade."));
                float h = count > 0 ? Mathf.Floor(Mathf.Min(112f, (area.height - back - gap * count) / count)) : 0f;
                float y = area.y, right = 210f;

                foreach (var item in items)
                {
                    if (!item.Id.StartsWith("upgrade."))
                    {
                        var plain = M.AddRow(item, area.x, y, w, back, UiTypeScale.Body, 54f);
                        var arrow = Mark(plain.Rect, 17f, (back - 22f) / 2f, 22f, UiIcon.Left, UiPalette.Cream);
                        plain.Paint = focused => Tint(arrow, focused ? UiPalette.Ink : UiPalette.Cream);
                        continue;
                    }
                    var row = M.AddRow(item, area.x, y, w, h, UiTypeScale.Title, 84f);
                    var part = new Part { Row = row, Kind = UpgradeOf(item.Id) };
                    Place(row.Label, 84f, h * 0.08f, w - 84f - right - 12f, h * 0.42f);
                    float tile = Mathf.Min(56f, h - 16f);
                    var box = At(row.Rect, "Tile", 14f, (h - tile) / 2f, tile, tile, UiPalette.InkSunken);
                    part.Tile = box.GetComponent<Image>();
                    part.Picture = UiKit.Icon(box, UiKit.Centre, Vector2.zero, tile * 0.62f, PictureOf(part.Kind), UiPalette.Cream);
                    part.Note = Words(row.Rect, 84f, h * 0.5f, w - 84f - right - 12f, h * 0.44f, UiFace.Regular, UiTypeScale.Label, UiPalette.Muted, TextAnchor.UpperLeft, "Note");
                    part.Note.text = T("upgrade.note." + UpgradeName(part.Kind));

                    float x = w - right;
                    part.Pips = new Image[BusUpgrades.MaxLevel];
                    for (int i = 0; i < part.Pips.Length; i++)
                    {
                        var pip = At(row.Rect, "Pip" + i, x + i * 38f, h * 0.29f - 7f, 32f, 14f, UiPalette.InkSunken, UiMetrics.RadiusSmall);
                        part.Pips[i] = pip.GetComponent<Image>();
                        UiKit.Outline(pip, UiPalette.Muted, UiMetrics.RadiusSmall, 1);
                    }
                    part.Level = Words(row.Rect, x + part.Pips.Length * 38f + 8f, h * 0.29f - 12f, 60f, 24f, UiFace.Bold, UiTypeScale.Label, UiPalette.Cream, TextAnchor.MiddleLeft, "Level");
                    part.PriceMark = Mark(row.Rect, x, h * 0.68f - 9f, 18f, UiIcon.Coin, UiPalette.Amber);
                    part.Price = Words(row.Rect, x + 26f, h * 0.68f - 14f, right - 36f, 28f, UiFace.Bold, UiTypeScale.Label, UiPalette.Cream, TextAnchor.MiddleLeft, "Price");
                    row.Paint = focused => Paint(part, focused);
                    _parts.Add(part);
                    y += h + gap;
                }

                float top = low ? 96f : 108f, wallet = low ? 108f : 132f;
                var card = Card("Company", area.x + w + 16f, area.y, side, Mathf.Min(area.height, top + wallet + 72f));
                var help = Words(card, 18f, 16f, side - 36f, low ? 70f : 90f, UiFace.Regular, UiTypeScale.Body, UiPalette.Cream, TextAnchor.UpperLeft, "Help");
                help.text = T("menu.body.upgrades");
                _wallet.Build(this, card, 10f, top, side - 20f, wallet, true);
                _refusal.Build(this, card, 18f, top + wallet + 12f, side - 30f, 48f);
            }

            void Paint(Part part, bool focused)
            {
                part.Focused = focused;
                Tint(part.Note, focused ? UiPalette.Ink : UiPalette.Muted);
                Tint(part.Level, focused ? UiPalette.Ink : UiPalette.Cream);
                Tint(part.Price, focused ? UiPalette.Ink : UiPalette.Cream);
                Tint(part.PriceMark, focused ? UiPalette.Ink : UiPalette.Amber);
                Fill(part.Pips, part.Fitted, focused ? UiPalette.Ink : UiPalette.Amber, focused ? UiKit.Alpha(UiPalette.Ink, 0.18f) : UiPalette.InkSunken);
            }

            public override void Refresh()
            {
                foreach (var part in _parts)
                {
                    Set(part.Row.Label, T(part.Row.Item.LabelKey));
                    // "1/3  ·  Buy for 900": the level under the pips, the price or the rank it needs below
                    string tag = Game.UpgradeTag(part.Kind);
                    int cut = tag.IndexOf("  ·  ", StringComparison.Ordinal);
                    string price = cut < 0 ? "" : tag.Substring(cut + 5);
                    part.Fitted = BusUpgrades.Level(Game.Shop, part.Kind);
                    Set(part.Level, cut < 0 ? tag : tag.Substring(0, cut));
                    Set(part.Price, price);
                    var next = BusUpgrades.Next(Game.Shop, part.Kind);
                    Shown(part.PriceMark, price.Length > 0 || next == null);
                    Glyph(part.PriceMark, next == null ? UiIcon.Check : Game.Economy.Rank < next.MinRank ? UiIcon.Lock : UiIcon.Coin);
                }
                _wallet.Show(Game.GarageSummary());
                _refusal.Show(M._shopSays);
            }
        }

        // ================================================================ routes
        /// <summary>The line map: every line with its number, colour, stops and length drawn as a route, and the pointed-at one in full.</summary>
        sealed class RoutePage : ShopPage
        {
            protected override UiIcon Icon => UiIcon.Route;

            sealed class Line { public Row Row; public int Index; public Image Mark; public Text State; }

            readonly List<Line> _lines = new List<Line>();
            readonly List<Image> _points = new List<Image>(), _cores = new List<Image>();
            readonly List<Text> _numbers = new List<Text>();
            Action _scroll;
            TransitBoard _transit;
            Text _bullet, _name, _note, _info, _state;
            Image _disc, _stateMark;
            RectTransform _track;
            float _mapWidth, _mapTop, _longest;
            int _shown;
            string _said;

            static uint ColourOf(int line) => ShiftHud.RoleColours[line % ShiftHud.RoleColours.Length];

            // every stop along a line, served or passed by
            static int Halts(DepotRoute line) => Mathf.Max(2, line.Stops * Mathf.Max(1, line.StopEvery) - (Mathf.Max(1, line.StopEvery) - 1));

            public override void Build(IReadOnlyList<MenuFlow.Item> items)
            {
                _lines.Clear(); _points.Clear(); _cores.Clear(); _numbers.Clear(); _shown = -1;
                var area = Frame(UiIcon.Route, 1240f);
                _longest = Mathf.Max(1f, Game.Lines.Max(l => l.LengthM));
                float list = Mathf.Round(Mathf.Clamp(area.width * 0.52f, 440f, 640f));

                _scroll = Column(items, area.x, area.y, list - 14f, area.height, 62f, 34f, (row, i) =>
                {
                    if (!row.Item.Id.StartsWith("line."))
                    {
                        float tall = row.Rect.sizeDelta.y;
                        Place(row.Label, 46f, 0f, row.Rect.sizeDelta.x - 56f, tall);
                        var arrow = Mark(row.Rect, 16f, tall / 2f - 9f, 18f, UiIcon.Left, UiPalette.Cream);
                        row.Paint = focused => Tint(arrow, focused ? UiPalette.Ink : UiPalette.Cream);
                        return;
                    }
                    int index = int.Parse(row.Item.Id.Substring(5));
                    var route = Game.Lines[index];
                    float w = row.Rect.sizeDelta.x, h = row.Rect.sizeDelta.y;
                    var line = new Line { Row = row, Index = index };
                    float disc = Mathf.Min(34f, h - 6f);
                    UiKit.Bullet(row.Rect, UiKit.Left, new Vector2(10f, 0f), disc, Game.LineNumberOf(index), ColourOf(index));
                    float left = disc + 22f, name = Mathf.Round((w - left) * 0.66f);
                    Place(row.Label, left, 1f, name, h - 14f);
                    line.Mark = Mark(row.Rect, w - 24f, h / 2f - 16f, 16f, UiIcon.Check, UiPalette.Cream);
                    line.State = Words(row.Rect, left + name + 8f, 1f, w - left - name - 36f, h - 14f, UiFace.Regular, UiTypeScale.Caption, UiPalette.Muted, TextAnchor.MiddleRight, "State");
                    // the little map: as long as the line, a dot for every stop it serves
                    float length = Mathf.Max(60f, (w - left - 16f) * route.LengthM / _longest), my = h - 9f;
                    var bar = At(row.Rect, "Map", left, my - 2f, length, 4f, ColourOf(index), 2);
                    var edge = bar.gameObject.AddComponent<Shadow>(); edge.effectColor = UiKit.Tok(UiPalette.InkSunken); edge.effectDistance = new Vector2(0f, -1f);
                    int halts = Halts(route), every = Mathf.Max(1, route.StopEvery);
                    for (int k = 0; k < halts; k++)
                    {
                        bool served = k % every == 0;
                        float size = served ? 8f : 4f;
                        UiKit.Disc(bar, UiKit.Left, new Vector2(k * (length - size) / (halts - 1), 0f), size, served ? UiPalette.Cream : UiPalette.InkSunken, "Stop");
                    }
                    row.Paint = focused =>
                    {
                        Tint(line.Mark, focused ? UiPalette.Ink : UiPalette.Cream);
                        Tint(line.State, focused ? UiPalette.Ink : UiPalette.Muted);
                    };
                    _lines.Add(line);
                });
                Detail(area.x + list + 16f, area.y, area.width - list - 16f, area.height);
            }

            void Detail(float x, float y, float w, float h)
            {
                bool low = Short;
                float disc = low ? 52f : 68f;
                float track = 32f + disc + (low ? 64f : 82f) + 36f + (low ? 40f : 52f);       // where the drawn line goes
                float tall = Mathf.Min(h, track + 56f);                                      // the card ends under its stop numbers
                var card = Card("Line", x, y, w, tall);
                _disc = UiKit.Disc(card, UiKit.TopLeft, new Vector2(20f, -20f), disc, ColourOf(0), "Number");
                _bullet = UiKit.Text(_disc.rectTransform, UiKit.Centre, Vector2.zero, new Vector2(disc, disc), UiFace.SignHeavy, low ? 34 : 46, UiPalette.Ink, TextAnchor.MiddleCenter);
                _name = Words(card, 36f + disc, 20f, w - disc - 56f, disc, UiFace.SignHeavy, low ? 26 : 34, UiPalette.Cream, TextAnchor.MiddleLeft, "LineName");
                float top = 32f + disc;
                _note = Words(card, 20f, top, w - 40f, low ? 58f : 72f, UiFace.Regular, UiTypeScale.Body, UiPalette.Muted, TextAnchor.UpperLeft, "LineNote");
                top += low ? 64f : 82f;
                _info = Words(card, 20f, top - 3f, w - 40f, 34f, UiFace.Bold, UiTypeScale.Title, UiPalette.Cream, TextAnchor.MiddleLeft, "LineInfo");
                top += 36f;
                _stateMark = Mark(card, 20f, top + 3f, 18f, UiIcon.Check, UiPalette.Amber, "ChosenMark");
                _state = Words(card, 46f, top, w - 66f, 24f, UiFace.Bold, UiTypeScale.Label, UiPalette.Cream, TextAnchor.MiddleLeft, "ChosenState");
                _state.text = T("depot.chosen");

                _mapTop = Mathf.Min(tall - 56f, track); _mapWidth = w - 48f;
                _track = At(card, "Track", 24f, _mapTop, _mapWidth, 8f, ColourOf(0), 4);
                int most = Game.Lines.Max(Halts);
                for (int k = 0; k < most; k++)
                {
                    var point = UiKit.Disc(_track, UiKit.Left, Vector2.zero, 16f, UiPalette.Cream, "Stop" + k);
                    point.rectTransform.pivot = UiKit.Centre;
                    var core = UiKit.Disc(point.rectTransform, UiKit.Centre, Vector2.zero, 8f, UiPalette.Ink);
                    var number = Words(card, 0f, _mapTop + 16f, 28f, 20f, UiFace.Bold, UiTypeScale.Caption, UiPalette.Muted, TextAnchor.UpperCenter, "StopNumber");
                    _points.Add(point); _cores.Add(core); _numbers.Add(number);
                }
                _transit = new TransitBoard(M, card, top + 28f, h);
            }

            public override void Refresh()
            {
                _scroll?.Invoke();
                foreach (var line in _lines)
                {
                    bool chosen = line.Index == M.ChosenRoute;
                    Set(line.Row.Label, T(line.Row.Item.LabelKey));
                    Shown(line.Mark, chosen);
                    Set(line.State, chosen ? T("depot.chosen") : "");
                }
                int at = M.FocusedIndex("line.", M.ChosenRoute);
                Shown(_state, at == M.ChosenRoute); Shown(_stateMark, at == M.ChosenRoute);
                if (at == _shown && _said == Game.RouteRefused) return;
                _shown = at; _said = Game.RouteRefused;
                var route = Game.Lines[at];
                uint colour = ColourOf(at);
                Tint(_disc, colour); Tint(_track.GetComponent<Image>(), colour);
                _bullet.text = Game.LineNumberOf(at);
                _name.text = T(route.NameKey);
                _note.text = T(route.NoteKey) + (Game.RouteRefused.Length > 0 ? "\n" + Game.RouteRefused : "");
                _info.text = string.Format(T(route.InfoKey), route.Stops, Mathf.RoundToInt(route.LengthM));

                float length = _mapWidth;
                int halts = Halts(route), every = Mathf.Max(1, route.StopEvery), served = 0;
                float step = length / (halts - 1);
                for (int k = 0; k < _points.Count; k++)
                {
                    bool here = k < halts, stop = here && k % every == 0;
                    Shown(_points[k], here);
                    if (stop) served++;
                    // numbers under the stops while they have room, else only the two ends
                    bool number = stop && (step * every >= 22f || k == 0 || k >= halts - every);
                    Shown(_numbers[k], number);
                    if (!here) continue;
                    _points[k].rectTransform.sizeDelta = Vector2.one * (stop ? 16f : 8f);
                    _points[k].rectTransform.anchoredPosition = new Vector2(k * step, 0f);
                    Tint(_points[k], stop ? UiPalette.Cream : UiPalette.InkSunken);
                    Shown(_cores[k], stop && (k == 0 || k == halts - 1));
                    if (!number) continue;
                    _numbers[k].rectTransform.anchoredPosition = new Vector2(24f + k * step - 14f, -(_mapTop + 18f));
                    _numbers[k].text = served.ToString();
                }
                bool fixedLine = _transit.Show(at);
                Shown(_track, !fixedLine);
                if (fixedLine) foreach (var number in _numbers) Shown(number, false);
            }
        }

        // ================================================================ settings
        /// <summary>
        /// The settings in four sections shown as a tab column; each row has its control (switch, slider, selector, key caps), and Left and
        /// Right change it. The on-screen keyboard for the name is the ordinary page.
        /// </summary>
        sealed class SettingsPage : ShopPage
        {
            protected override UiIcon Icon => UiIcon.Gear;

            enum Kind { Plain, Switch, Select, Slider, Name, Binding }

            sealed class Entry
            {
                public Row Row; public Kind Kind; public string Action;
                public RectTransform Switch, Knob; public Image SwitchBack, SwitchEdge, KnobBack, Back, Forward, Chevron;
                public Text Value; public Image[] Blocks; public int Level = -1; public bool On;
                public RectTransform[] Caps; public Text[] CapTexts; public (KeyCode first, KeyCode second, bool listening)? Keys;
            }

            const float CapShare = 0.42f;                 // the most of a binding row its key caps take; they stand at its right end

            static readonly string[] Switches = { "fullscreen", "vsync", "camera", "captions", "swapsticks", "invertlook", "reducedmotion", "holdtoggle", "gearbox", "musiccand", "soundcand" };
            static readonly string[] SectionKeys = { "settings.tab.general", "menu.settings.audio", "menu.settings.controls", "menu.settings.accessibility" };
            static readonly string[] SectionItems = { null, "audio", "controls", "access" };

            readonly List<Entry> _entries = new List<Entry>();
            Action _scroll;
            bool _naming;
            Image _infoEdge;

            public override void Build(IReadOnlyList<MenuFlow.Item> items)
            {
                _entries.Clear(); _scroll = null; _infoEdge = null;
                _naming = items.Count > 0 && items[0].Id == "char.A";
                if (_naming) { base.Build(items); return; }

                var screen = M.Flow.Current;
                var area = Frame(UiIcon.Gear, 1180f);
                bool low = Short;
                float tabs = Mathf.Round(Mathf.Clamp(area.width * 0.2f, 180f, 230f)), tab = low ? 40f : 52f, gap = 6f;
                int here = screen == Screen.SettingsAudio ? 1 : screen == Screen.SettingsControls ? 2 : screen == Screen.SettingsAccessibility ? 3 : 0;
                Tabs(items, area, here, tabs, tab, gap);

                float x = area.x + tabs + 16f, room = area.xMax - x;
                var content = items.Where(i => i.Id != "back" && !SectionItems.Contains(i.Id)).ToList();
                if (screen == Screen.SettingsControls)
                {
                    float w = Mathf.Round(Mathf.Min(560f, room * 0.57f));
                    _scroll = Column(content, x, area.y, w - 14f, area.height, 46f, 40f, (row, i) => Decorate(row));
                    float left = x + w + 14f, wide = area.xMax - left;
                    var info = Card("Info", left, area.y, wide, area.height);
                    _infoEdge = UiKit.Outline(info, UiPalette.Amber, UiMetrics.RadiusLarge, 3);
                    _infoEdge.enabled = false;
                    M.Show(M._body, left + 18f, area.y + 16f, wide - 36f, area.height - 32f);
                    return;
                }

                float width = Mathf.Min(760f, room);
                bool named = content.Any(i => i.Id == "name");
                float extra = named ? 92f : 0f;
                float step = Mathf.Floor(Mathf.Clamp((area.height - 16f - extra) / Mathf.Max(1, content.Count), 34f, 58f));
                float tall = step * content.Count + 14f + extra;
                Card("Section", x, area.y, width, Mathf.Min(area.height, tall));
                for (int i = 0; i < content.Count; i++)
                {
                    float cell = step - 6f;
                    var row = M.AddRow(content[i], x + 10f, area.y + 10f + i * step, width - 20f, cell, cell >= 38f ? UiTypeScale.Body : UiTypeScale.Label, 16f, false);
                    Decorate(row);
                }
                if (named) M.ShowField(M._name, M._nameLabel, x + 26f, area.y + 10f + content.Count * step + 6f, Mathf.Min(370f, width - 52f));
            }

            // the sections: on the first page the other three are menu rows; on a section's own page all four only say where you are
            void Tabs(IReadOnlyList<MenuFlow.Item> items, Rect area, int here, float w, float h, float gap)
            {
                for (int i = 0; i < 4; i++)
                {
                    float y = area.y + i * (h + gap);
                    var item = SectionItems[i] == null ? null : items.FirstOrDefault(it => it.Id == SectionItems[i]);
                    if (item != null)
                    {
                        var row = M.AddRow(item, area.x, y, w, h, UiTypeScale.Label, 16f);
                        Place(row.Label, 16f, 0f, w - 46f, h);
                        var arrow = Mark(row.Rect, w - 26f, h / 2f - 8f, 16f, UiIcon.Right, UiPalette.Muted);
                        row.Paint = focused => Tint(arrow, focused ? UiPalette.Ink : UiPalette.Muted);
                        continue;
                    }
                    bool current = i == here;
                    var plate = At(Decor, "Tab" + i, area.x, y, w, h, current ? UiPalette.Teal : UiKit.Alpha(UiPalette.Ink, 0.9f));
                    if (current) UiKit.Box(plate, "Here", UiKit.Left, Vector2.zero, new Vector2(5f, h - 12f), UiPalette.Amber, 2);
                    var words = Words(plate, 16f, 0f, w - 24f, h, current ? UiFace.Bold : UiFace.Regular, UiTypeScale.Label, current ? UiPalette.Cream : UiPalette.Muted, TextAnchor.MiddleLeft);
                    words.text = T(SectionKeys[i]);
                }
                var back = items.FirstOrDefault(it => it.Id == "back");
                if (back == null) return;
                var leave = M.AddRow(back, area.x, area.yMax - h, w, h, UiTypeScale.Label, 46f);
                var mark = Mark(leave.Rect, 16f, h / 2f - 9f, 18f, UiIcon.Left, UiPalette.Cream);
                leave.Paint = focused => Tint(mark, focused ? UiPalette.Ink : UiPalette.Cream);
            }

            void Decorate(Row row)
            {
                var entry = new Entry { Row = row };
                string id = row.Item.Id;
                float w = row.Rect.sizeDelta.x, h = row.Rect.sizeDelta.y;
                entry.Kind = Switches.Contains(id) ? Kind.Switch : id == "language" || id == "cameramode" || id == "colorvision" ? Kind.Select
                    : id == "scale" || id.StartsWith("volume.") ? Kind.Slider : id == "name" ? Kind.Name
                    : id.StartsWith("bind.") && id != "bind.reset" ? Kind.Binding : Kind.Plain;

                switch (entry.Kind)
                {
                    case Kind.Switch:
                        Place(row.Label, 16f, 0f, w - 190f, h);
                        entry.Switch = UiKit.Toggle(row.Rect, UiKit.TopLeft, new Vector2(w - 156f, -(h - 26f) / 2f), false);
                        entry.SwitchBack = entry.Switch.GetComponent<Image>();
                        entry.SwitchEdge = entry.Switch.Find("Outline").GetComponent<Image>();
                        entry.Knob = (RectTransform)entry.Switch.Find("Knob");
                        entry.KnobBack = entry.Knob.GetComponent<Image>();
                        entry.Value = Words(row.Rect, w - 96f, 0f, 84f, h, UiFace.Bold, UiTypeScale.Label, UiPalette.Cream, TextAnchor.MiddleLeft, "Value");
                        break;
                    case Kind.Select:
                    {
                        float wide = Mathf.Round(Mathf.Min(310f, w * 0.56f)), left = w - wide - 10f;
                        Place(row.Label, 16f, 0f, left - 24f, h);
                        entry.Back = Mark(row.Rect, left, h / 2f - 9f, 18f, UiIcon.Left, UiPalette.Muted);
                        entry.Forward = Mark(row.Rect, left + wide - 18f, h / 2f - 9f, 18f, UiIcon.Right, UiPalette.Muted);
                        entry.Value = Words(row.Rect, left + 22f, 0f, wide - 44f, h, UiFace.Bold, UiTypeScale.Label, UiPalette.Cream, TextAnchor.MiddleCenter, "Value");
                        break;
                    }
                    case Kind.Slider:
                    {
                        int steps = id == "scale" ? GameSettings.UiScales.Length : GameSettings.VolumeSteps;
                        float wide = Mathf.Round(Mathf.Min(230f, w * 0.42f)), left = w - wide - 96f;
                        Place(row.Label, 16f, 0f, left - 24f, h);
                        var segments = UiKit.Segments(row.Rect, UiKit.TopLeft, new Vector2(left, -(h - 16f) / 2f), wide, 16f, steps, 0, UiPalette.Amber, UiPalette.InkSunken);
                        entry.Blocks = Blocks(segments);
                        entry.Value = Words(row.Rect, w - 84f, 0f, 76f, h, UiFace.Bold, UiTypeScale.Label, UiPalette.Cream, TextAnchor.MiddleLeft, "Value");
                        break;
                    }
                    case Kind.Name:
                        Place(row.Label, 16f, 0f, w - 70f, h);
                        entry.Chevron = Mark(row.Rect, w - 34f, h / 2f - 9f, 18f, UiIcon.Right, UiPalette.Muted);
                        break;
                    case Kind.Binding:
                    {
                        entry.Action = id.Substring(5);
                        float label = Mathf.Round(w * (1f - CapShare));
                        Place(row.Label, 14f, 0f, label - 18f, h);
                        entry.Caps = new RectTransform[2]; entry.CapTexts = new Text[2];
                        for (int i = 0; i < 2; i++)
                        {
                            var cap = At(row.Rect, "Cap" + i, label, (h - 24f) / 2f, 30f, 24f, UiPalette.Cream, UiMetrics.RadiusSmall);
                            var edge = cap.gameObject.AddComponent<Shadow>(); edge.effectColor = UiKit.Tok(UiPalette.Line); edge.effectDistance = new Vector2(0f, -2f); edge.useGraphicAlpha = false;
                            entry.Caps[i] = cap;
                            entry.CapTexts[i] = Words(cap, 4f, 0f, 22f, 24f, UiFace.Bold, UiTypeScale.Caption, UiPalette.Ink, TextAnchor.MiddleCenter, "Key");
                        }
                        break;
                    }
                }
                row.Paint = focused => Paint(entry, focused);
                _entries.Add(entry);
            }

            void Paint(Entry e, bool focused)
            {
                uint ink = focused ? UiPalette.Ink : UiPalette.Cream;
                if (e.Value != null) Tint(e.Value, ink);
                if (e.Back != null) { Tint(e.Back, focused ? UiPalette.Ink : UiPalette.Muted); Tint(e.Forward, focused ? UiPalette.Ink : UiPalette.Muted); }
                if (e.Chevron != null) Tint(e.Chevron, focused ? UiPalette.Ink : UiPalette.Muted);
                if (e.Kind == Kind.Slider)
                    Fill(e.Blocks, e.Level, focused ? UiPalette.Ink : UiPalette.Amber, focused ? UiKit.Alpha(UiPalette.Ink, 0.2f) : UiPalette.InkSunken);
            }

            bool IsOn(string id)
            {
                var s = Game.Settings;
                switch (id)
                {
                    case "fullscreen": return s.Fullscreen;
                    case "vsync": return s.VSync;
                    case "camera": return s.SteadyCamera;
                    case "captions": return s.Captions;
                    case "swapsticks": return s.SwapSticks;
                    case "invertlook": return s.InvertLook;
                    case "reducedmotion": return s.ReducedMotion;
                    case "holdtoggle": return s.HoldAsToggle;
                    case "gearbox": return s.ManualGearbox;
                    case "musiccand": return s.MusicCandidates;
                    case "soundcand": return s.SoundCandidates;
                    default: return false;
                }
            }

            // what follows "label: " in the row's caption
            string ValueOf(Entry e)
            {
                string caption = M.Caption(e.Row.Item), label = T(e.Row.Item.LabelKey);
                return caption.Length > label.Length + 2 && caption.StartsWith(label, StringComparison.Ordinal) ? caption.Substring(label.Length + 2) : caption;
            }

            public override void Refresh()
            {
                if (_naming) { base.Refresh(); return; }
                _scroll?.Invoke();
                var s = Game.Settings;
                if (_infoEdge != null) _infoEdge.enabled = M._listening != null;
                foreach (var e in _entries)
                {
                    string id = e.Row.Item.Id;
                    switch (e.Kind)
                    {
                        case Kind.Switch:
                        {
                            bool on = IsOn(id);
                            Set(e.Row.Label, T(e.Row.Item.LabelKey));
                            Set(e.Value, M.OnOff(on));
                            Tint(e.SwitchBack, on ? UiPalette.Teal : UiPalette.InkSunken);
                            Tint(e.SwitchEdge, on ? UiPalette.Cream : UiPalette.Muted);
                            Tint(e.KnobBack, on ? UiPalette.Cream : UiPalette.Muted);
                            var at = new Vector2(on ? 25f : 5f, 0f);
                            if (e.Knob.anchoredPosition != at) e.Knob.anchoredPosition = at;
                            break;
                        }
                        case Kind.Select:
                            Set(e.Row.Label, T(e.Row.Item.LabelKey));
                            Set(e.Value, ValueOf(e));
                            break;
                        case Kind.Slider:
                            Set(e.Row.Label, T(e.Row.Item.LabelKey));
                            Set(e.Value, ValueOf(e));
                            e.Level = id == "scale" ? s.UiScale + 1 : s.Volumes[int.Parse(id.Substring(7))];
                            break;
                        case Kind.Name:
                            Set(e.Row.Label, T(e.Row.Item.LabelKey));
                            break;
                        case Kind.Binding:
                            Set(e.Row.Label, M.BindName(e.Action));
                            Caps(e);
                            break;
                    }
                }
            }

            void Caps(Entry e)
            {
                var pair = Game.Settings.Bindings.Get(e.Action);
                bool listening = M._listening == e.Action;
                var keys = (pair.Primary, pair.Secondary, listening);
                if (keys.Equals(e.Keys)) return;
                e.Keys = keys;
                string first = listening ? "..." : KeyBindings.KeyName(pair.Primary), second = listening || pair.Secondary == KeyCode.None ? "" : KeyBindings.KeyName(pair.Secondary);
                if (first.Length == 0 && second.Length == 0) first = T("controls.none");
                float row = e.Row.Rect.sizeDelta.x, room = Mathf.Round(row * CapShare) - 8f, x = row - 8f;
                for (int i = 0; i < 2; i++)
                {
                    string key = i == 0 ? first : second;
                    Shown(e.Caps[i], key.Length > 0);
                    if (key.Length == 0) continue;
                    var text = e.CapTexts[i];
                    text.text = key;
                    float most = second.Length > 0 ? (room - 6f) / 2f : room;
                    float width = Mathf.Min(most, Mathf.Max(28f, UiKit.Width(text) + 14f));
                    e.Caps[i].sizeDelta = new Vector2(width, 24f);
                    Place(text, 4f, 0f, width - 8f, 24f);
                    Tint(e.Caps[i].GetComponent<Image>(), listening ? UiPalette.Teal : UiPalette.Cream);
                    Tint(text, listening ? UiPalette.Cream : UiPalette.Ink);
                }
                for (int i = 1; i >= 0; i--)
                {
                    if (!e.Caps[i].gameObject.activeSelf) continue;
                    x -= e.Caps[i].sizeDelta.x;
                    e.Caps[i].anchoredPosition = new Vector2(x, e.Caps[i].anchoredPosition.y);
                    x -= 6f;
                }
                Place(e.Row.Label, 14f, 0f, x - 20f, e.Row.Rect.sizeDelta.y);
            }

            public override bool Adjust(int direction)
            {
                if (_naming) return base.Adjust(direction);
                var e = _entries.FirstOrDefault(x => x.Row.Item.Id == M.Flow.Navigator.FocusedId);
                if (e == null) return false;
                var s = Game.Settings;
                string id = e.Row.Item.Id;
                switch (e.Kind)
                {
                    case Kind.Switch:
                        if (IsOn(id) != direction > 0) e.Row.Item.Do?.Invoke();      // left is off, right is on
                        return true;
                    case Kind.Slider:
                        if (id == "scale")
                        {
                            int size = Mathf.Clamp(s.UiScale + direction, 0, GameSettings.UiScales.Length - 1);
                            if (size != s.UiScale) M.Change(() => s.UiScale = size);
                        }
                        else
                        {
                            int bus = int.Parse(id.Substring(7)), level = Mathf.Clamp(s.Volumes[bus] + direction, 0, GameSettings.VolumeSteps);
                            if (level != s.Volumes[bus]) M.Change(() => s.Volumes[bus] = level);
                        }
                        return true;
                    case Kind.Select:
                        if (id == "language")
                        {
                            var all = GameSettings.Languages;
                            int next = (Array.IndexOf(all, s.EffectiveLanguage) + direction + all.Length) % all.Length;
                            M.Change(() => s.Language = all[Mathf.Max(0, next)]);
                        }
                        else if (id == "colorvision") M.Change(() => s.ColorVision = (s.ColorVision + direction + GameSettings.ColorVisionModes) % GameSettings.ColorVisionModes);
                        else e.Row.Item.Do?.Invoke();
                        return true;
                    default: return false;
                }
            }
        }

        // ================================================================ tutorial
        /// <summary>The practice run: where it stands, as a sign with words, and the choices.</summary>
        sealed class TutorialPage : ShopPage
        {
            protected override UiIcon Icon => UiIcon.Info;
            Image _mark, _disc;

            public override void Build(IReadOnlyList<MenuFlow.Item> items)
            {
                var area = Frame(UiIcon.Info, 960f, 560f);
                bool low = Short;
                float list = Mathf.Round(Mathf.Clamp(area.width * 0.4f, 300f, 380f)), y = area.y;
                foreach (var item in items)
                {
                    bool main = item.Id == "tutorial.start";
                    float h = main ? (low ? 60f : 76f) : (low ? 40f : 48f);
                    var row = M.AddRow(item, area.x, y, list, h, main ? UiTypeScale.Title : UiTypeScale.Body, 58f);
                    if (main) row.Rest = UiPalette.Teal;
                    float size = main ? 30f : 22f;
                    var mark = Mark(row.Rect, 18f, (h - size) / 2f, size, main ? UiIcon.Play : item.Id == "back" ? UiIcon.Left : UiIcon.Cross, UiPalette.Cream);
                    row.Paint = focused => Tint(mark, focused ? UiPalette.Ink : UiPalette.Cream);
                    y += h + 8f;
                }
                float x = area.x + list + 16f, w = area.xMax - x, tall = Mathf.Min(area.height, y - area.y - 8f);       // as tall as the choices beside it
                var card = Card("State", x, area.y, w, tall);
                _disc = UiKit.Disc(card, UiKit.TopLeft, new Vector2(24f, -(tall - 72f) / 2f), 72f, UiPalette.Cream, "Disc");
                _mark = UiKit.Icon(_disc.rectTransform, UiKit.Centre, Vector2.zero, 44f, UiIcon.Info, UiPalette.TealDeep);
                M.Show(M._body, x + 116f, area.y + tall / 2f - 13f, w - 132f, tall / 2f + 5f);
            }

            public override void Refresh()
            {
                var state = Game.Tutorial == null ? TerribleTransit.Tutorial.TutorialState.NotStarted : Game.Tutorial.State;
                Glyph(_mark, state == TerribleTransit.Tutorial.TutorialState.Completed ? UiIcon.Check
                    : state == TerribleTransit.Tutorial.TutorialState.Active ? UiIcon.Play
                    : state == TerribleTransit.Tutorial.TutorialState.Skipped ? UiIcon.Right : UiIcon.Flag);
            }
        }

        // ================================================================ wardrobe
        /// <summary>The wardrobe: the slots and the emote wheel on the left, everything that fits the pointed-at one on the right.</summary>
        sealed class CosmeticsPage : ShopPage
        {
            protected override UiIcon Icon => UiIcon.Person;

            sealed class Slot { public Row Row; public Text Worn; }

            sealed class Tile
            {
                public RectTransform Root; public Image Edge, Mark; public Text Name, Rarity, State; public Image[] Stars;
            }

            readonly List<Slot> _slots = new List<Slot>();
            readonly List<Tile> _tiles = new List<Tile>();
            Action _scroll;
            Text _title, _help;
            float _tileWidth, _tileTop, _tileRoom;
            string _shown;

            public override void Build(IReadOnlyList<MenuFlow.Item> items)
            {
                _slots.Clear(); _tiles.Clear(); _shown = null;
                var area = Frame(UiIcon.Person, 1240f);
                bool low = Short;
                float list = Mathf.Round(Mathf.Clamp(area.width * 0.35f, 320f, 420f));
                _scroll = Column(items, area.x, area.y, list - 14f, area.height, 50f, 32f, (row, i) =>
                {
                    float w = row.Rect.sizeDelta.x, h = row.Rect.sizeDelta.y;
                    if (row.Item.Id == "back")
                    {
                        Place(row.Label, 46f, 0f, w - 56f, h);
                        var arrow = Mark(row.Rect, 16f, h / 2f - 9f, 18f, UiIcon.Left, UiPalette.Cream);
                        row.Paint = focused => Tint(arrow, focused ? UiPalette.Ink : UiPalette.Cream);
                        return;
                    }
                    var slot = new Slot { Row = row };
                    Place(row.Label, 14f, 0f, w * 0.44f - 16f, h);
                    slot.Worn = Words(row.Rect, w * 0.44f, 0f, w * 0.56f - 12f, h, UiFace.Regular, UiTypeScale.Label, UiPalette.Muted, TextAnchor.MiddleRight, "Worn");
                    row.Paint = focused => Tint(slot.Worn, focused ? UiPalette.Ink : UiPalette.Muted);
                    _slots.Add(slot);
                });

                float x = area.x + list + 16f, wide = area.xMax - x;
                var card = Card("Shelf", x, area.y, wide, area.height);
                _title = Words(card, 18f, 10f, wide - 36f, low ? 30f : 38f, UiFace.SignHeavy, low ? 24 : 32, UiPalette.Cream, TextAnchor.MiddleLeft, "ShelfName");
                float top = low ? 40f : 50f, help = low ? 40f : 56f;
                _help = Words(card, 18f, top, wide - 36f, help, UiFace.Regular, low ? UiTypeScale.Caption : UiTypeScale.Label, UiPalette.Muted, TextAnchor.UpperLeft, "Help");
                _tileTop = top + help + 8f; _tileRoom = area.height - _tileTop - 12f; _tileWidth = Mathf.Floor((wide - 36f - 10f) / 2f);

                var catalogue = Game.CosmeticCatalog;
                int most = catalogue.Emotes.Count;
                for (int i = 0; i < CosmeticCatalog.SlotCount; i++) most = Mathf.Max(most, catalogue.InSlot((CosmeticSlot)i).Count());
                for (int k = 0; k < most; k++)
                {
                    var tile = new Tile { Root = At(card, "Item" + k, 0f, 0f, _tileWidth, 80f, UiPalette.InkRaised) };
                    tile.Edge = UiKit.Outline(tile.Root, UiPalette.Cream, UiMetrics.RadiusMedium, 3);
                    tile.Name = Words(tile.Root, 12f, 4f, _tileWidth - 24f, 24f, UiFace.Bold, UiTypeScale.Label, UiPalette.Cream, TextAnchor.MiddleLeft, "Name");
                    var stars = UiKit.Stars(tile.Root, UiKit.TopLeft, new Vector2(12f, -31f), 13f, 0, 4, UiPalette.Amber, UiPalette.Muted);
                    tile.Stars = Blocks(stars);
                    tile.Rarity = Words(tile.Root, 78f, 28f, _tileWidth - 90f, 19f, UiFace.Regular, UiTypeScale.Caption, UiPalette.Muted, TextAnchor.MiddleLeft, "Rarity");
                    tile.Mark = Mark(tile.Root, 12f, 56f, 15f, UiIcon.Lock, UiPalette.Cream);
                    tile.State = Words(tile.Root, 34f, 50f, _tileWidth - 44f, 30f, UiFace.Regular, UiTypeScale.Caption, UiPalette.Cream, TextAnchor.MiddleLeft, "State");
                    _tiles.Add(tile);
                }
            }

            public override void Refresh()
            {
                _scroll?.Invoke();
                foreach (var slot in _slots)
                {
                    var id = slot.Row.Item.Id;
                    string name, worn;
                    if (id.StartsWith("slot."))
                    {
                        name = T(slot.Row.Item.LabelKey);
                        worn = M.CosmeticName(Game.Loadout?.Worn((CosmeticSlot)int.Parse(id.Substring(5))));
                    }
                    else
                    {
                        int place = int.Parse(id.Substring(6));
                        var emote = Game.Loadout?.WheelEmote(place);
                        name = string.Format(T(slot.Row.Item.LabelKey), place + 1);
                        worn = emote == null ? T("menu.cosmetics.none") : T(emote.NameKey);
                    }
                    Set(slot.Row.Label, name);
                    if (slot.Worn.text == worn) continue;
                    slot.Worn.text = worn;
                    // the value takes what its words need, the slot's name gets the rest of the row
                    float w = slot.Row.Rect.sizeDelta.x, h = slot.Row.Rect.sizeDelta.y, take = Mathf.Min(w * 0.56f - 12f, Mathf.Ceil(UiKit.Width(slot.Worn)) + 4f);
                    Place(slot.Worn, w - 12f - take, 0f, take, h);
                    Place(slot.Row.Label, 14f, 0f, w - 36f - take, h);
                }
                Shelf();
            }

            void Shelf()
            {
                string focused = M.Flow.Navigator.FocusedId;
                if (focused == null || !(focused.StartsWith("slot.") || focused.StartsWith("wheel."))) focused = "slot.0";
                bool wheel = focused.StartsWith("wheel.");
                int at = int.Parse(focused.Substring(focused.IndexOf('.') + 1));
                var here = wheel ? Game.Loadout?.WheelEmote(at) : null;
                var worn = wheel ? null : Game.Loadout?.Worn((CosmeticSlot)at);
                string now = focused + "|" + (wheel ? here?.Id : worn?.Id);
                if (now == _shown) return;
                _shown = now;

                Set(_title, wheel ? string.Format(T("menu.cosmetics.wheel"), at + 1) : T(CosmeticKeys.SlotKey((CosmeticSlot)at)));
                Set(_help, T(wheel ? "menu.cosmetics.wheel_help" : "menu.cosmetics.help"));
                int count = 0;
                if (wheel)
                    foreach (var emote in Game.CosmeticCatalog.Emotes)
                        Fill(count++, emote.NameKey, emote.Rarity, here != null && here.Id == emote.Id, "garage.here", Game.IsUnlocked(emote), emote.Unlock);
                else
                    foreach (var item in Game.CosmeticCatalog.InSlot((CosmeticSlot)at))
                        Fill(count++, item.NameKey, item.Rarity, worn != null && worn.Id == item.Id, "garage.worn", Game.IsUnlocked(item), item.Unlock);

                int rows = Mathf.Max(1, (count + 1) / 2);
                float step = Mathf.Floor(Mathf.Min(96f, _tileRoom / rows)), h = step - 8f;
                for (int k = 0; k < _tiles.Count; k++)
                {
                    var tile = _tiles[k];
                    Shown(tile.Root, k < count);
                    if (k >= count) continue;
                    tile.Root.anchoredPosition = new Vector2(18f + (k % 2) * (_tileWidth + 10f), -(_tileTop + (k / 2) * step));
                    tile.Root.sizeDelta = new Vector2(_tileWidth, h);
                    // a tall tile has its state on a third line, a flat one in its right half
                    bool tall = h >= 72f, stated = tile.State.gameObject.activeSelf;
                    float sx = tall ? 12f : _tileWidth * 0.52f, sy = tall ? 48f : 3f, sh = tall ? h - 50f : h - 6f;
                    tile.Mark.rectTransform.anchoredPosition = new Vector2(sx, -(sy + (sh - 15f) / 2f));
                    Place(tile.State, sx + 22f, sy, _tileWidth - sx - 28f, sh);
                    Place(tile.Name, 12f, 4f, tall || !stated ? _tileWidth - 24f : sx - 18f, 24f);
                    Place(tile.Rarity, 78f, 28f, (tall || !stated ? _tileWidth - 90f : sx - 82f), 19f);
                }
            }

            void Fill(int k, string nameKey, Rarity rarity, bool on, string onKey, bool open, UnlockRule unlock)
            {
                if (k >= _tiles.Count) return;
                var tile = _tiles[k];
                Set(tile.Name, T(nameKey));
                Set(tile.Rarity, T(CosmeticKeys.RarityKey(rarity)));
                for (int i = 0; i < tile.Stars.Length; i++)
                {
                    bool lit = i <= (int)rarity;
                    Glyph(tile.Stars[i], lit ? UiIcon.Star : UiIcon.StarOutline);
                    Tint(tile.Stars[i], lit ? UiPalette.Amber : UiPalette.Muted);
                }
                tile.Edge.enabled = on;
                Shown(tile.Mark, on || !open);
                Glyph(tile.Mark, on ? UiIcon.Check : UiIcon.Lock);
                Shown(tile.State, on || !open);
                Set(tile.State, on ? T(onKey) : open ? "" : M.HowToGet(unlock));
                Tint(tile.Root.GetComponent<Image>(), on ? UiPalette.TealDeep : open ? UiPalette.InkRaised : UiPalette.InkSunken);
                Tint(tile.Name, open || on ? UiPalette.Cream : UiPalette.Muted);
            }
        }
    }
}
