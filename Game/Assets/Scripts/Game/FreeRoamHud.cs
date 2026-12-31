using System.Collections.Generic;
using TerribleTransit.CityGen;
using TerribleTransit.Contracts;
using TerribleTransit.Localization;
using TerribleTransit.Sim;
using TerribleTransit.Stations;
using TerribleTransit.UI;
using TerribleTransit.UI.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace TerribleTransit.Game
{
    /// <summary>
    /// Navigation for free driving: an arrow with the distance to the next stop and a north-up minimap around the bus (roads,
    /// buildings, water, the route as a recommendation, stops, the edge of the map). The map is a printed transit map on a sign
    /// card, the arrow a destination sign.
    /// </summary>
    public sealed class FreeRoamHud : MonoBehaviour
    {
        /// <summary>Metres one pixel of the map picture covers, and metres of city the minimap shows side to side.</summary>
        const float PixelM = 3f, ViewM = 480f, MarginM = 260f;
        const float MapSize = 190f, SmallMapSize = 150f, LeastMapSize = 84f, MapBottom = 180f;        // bottom left, above the speed card
        const float CardEdge = 12f, CardHead = 42f, ArrowMax = 340f, ArrowMin = 260f;

        const float TurnHeight = 44f;

        public Canvas Canvas { get; private set; }
        ILocalization _loc;
        RectTransform _root, _box, _shadow, _band, _map, _bus, _arrow, _arrowBox, _arrowShadow;
        RawImage _picture;
        Text _distance, _keys, _title, _turn;
        Color32[] _linePixels;
        int _wayBack;
        Vector3? _toward;
        readonly List<Image> _dots = new List<Image>(), _faces = new List<Image>();
        Texture2D _city, _withLine;
        float _x0, _z0, _size = -1f, _bottom = -1f, _head, _arrowWidth = -1f;
        string _keyWords, _distanceWords; int _metres = int.MinValue;
        Sprite _triangle;

        public static FreeRoamHud Create(ILocalization loc, RoamWorld world, CityPlan plan, Transform parent)
        {
            var go = new GameObject("FreeRoamHud", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(parent, false);
            var hud = go.AddComponent<FreeRoamHud>(); hud._loc = loc;
            hud.Canvas = go.GetComponent<Canvas>(); hud.Canvas.renderMode = RenderMode.ScreenSpaceOverlay; hud.Canvas.sortingOrder = -5;
            var s = go.GetComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = DriverHudView.Reference; s.matchWidthOrHeight = 0.5f;
            hud._root = (RectTransform)go.transform;
            hud.Build();
            hud.Paint(world, plan);
            HudKit.Coverable(go);
            hud.Show(false);                  // until the shift screen is up
            return hud;
        }

        /// <summary>Off while another controls hint is on screen; the box then holds the arrow and the distance only.</summary>
        public bool KeysShown
        {
            set
            {
                if (_keys.gameObject.activeSelf == value) return;
                _keys.gameObject.SetActive(value); _arrowWidth = -1f;          // laid out again by the next Render
                LayArrow(_root.rect.width);
            }
        }

        /// <summary>The arrow sign keeps between the side columns and is as tall as its key help.</summary>
        void LayArrow(float canvasWidth)
        {
            float width = _compact ? CompactWidth : Mathf.Clamp(canvasWidth - 824f, ArrowMin, ArrowMax);
            if (width == _arrowWidth) return;
            _arrowWidth = width;
            _keys.rectTransform.sizeDelta = new Vector2(width - 12f, 100f);
            float keys = _keys.gameObject.activeSelf && _keys.text.Length > 0 ? Mathf.Max(40f, HudKit.Height(_keys, width - 12f) + 2f) : 40f;
            _keys.rectTransform.sizeDelta = new Vector2(width - 12f, keys);
            _distance.rectTransform.sizeDelta = new Vector2(width - 68f, 40f);
            bool turning = _turn.gameObject.activeSelf;
            float below = _keys.gameObject.activeSelf ? keys + 4f : 0f;
            if (_compact)
            {
                // one row: the needle and beside it the words, or the distance when there are none
                _turn.rectTransform.sizeDelta = new Vector2(width - 64f, TurnHeight);
                float words = turning ? Mathf.Clamp(HudKit.Height(_turn, width - 64f), TurnHeight, TurnHeight * 1.5f) : TurnHeight;
                _turn.rectTransform.sizeDelta = new Vector2(width - 64f, words);
                _distance.enabled = !turning;
                _arrowBox.sizeDelta = new Vector2(width, words + 8f + below);
            }
            else
            {
                _turn.rectTransform.sizeDelta = new Vector2(width - 16f, TurnHeight);
                _arrowBox.sizeDelta = new Vector2(width, 52f + below + (turning ? TurnHeight : 0f));
            }
            UiKit.FitShadow(_arrowShadow, _arrowBox);
        }

        /// <summary>The map sits small at the bottom edge, to leave the left column to a station HUD and the side board.</summary>
        public bool Lowered { get; set; }

        /// <summary>
        /// The driving screen of a player: the arrow is a small sign under the route card and stands only while it has something
        /// to say (a turn, a warning, the stop off to one side); the map only when asked for or when the bus has lost the route.
        /// </summary>
        public bool Compact
        {
            get => _compact;
            set { if (_compact == value) return; _compact = value; Shape(); }
        }
        public bool Details, Lost;
        public bool MapShown { get; private set; } = true;
        public bool ArrowShown { get; private set; }
        const float CompactWidth = ShiftHud.CompactRouteWidth, OffViewDeg = 45f, BackInViewDeg = 30f, OffViewBeyondM = 20f;
        bool _compact, _offView;

        void Shape()
        {
            var corner = _compact ? UiKit.TopLeft : UiKit.Bottom;
            _arrowBox.anchorMin = _arrowBox.anchorMax = _arrowBox.pivot = corner;
            _arrowBox.anchoredPosition = _compact ? new Vector2(64f, -(HudKit.RouteBottom + 8f)) : new Vector2(0f, 154f);
            var turn = _turn.rectTransform;
            turn.anchorMin = turn.anchorMax = turn.pivot = _compact ? UiKit.TopLeft : new Vector2(0.5f, 1f);
            turn.anchoredPosition = _compact ? new Vector2(56f, -4f) : new Vector2(0f, -50f);
            _turn.alignment = _compact ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter;
            _distance.enabled = true;
            if (!_compact) { HudKit.Visible(_arrowBox, true); HudKit.Visible(_arrowShadow, true); }
            _arrowWidth = -1f;
        }

        public void Show(bool on) { if (Canvas != null && Canvas.enabled != on) Canvas.enabled = on; }

        /// <summary>The navigator's words: a warning, the next corner, and a point to steer for instead of the next stop.</summary>
        public void Say(string warning, string turn, Vector3? toward)
        {
            _toward = toward;
            string words = warning == null ? turn ?? "" : turn == null ? warning : warning + "\n" + turn;
            if (_turn.text == words && _turn.gameObject.activeSelf == words.Length > 0) return;
            _turn.text = words;
            _turn.gameObject.SetActive(words.Length > 0);
            _arrowWidth = -1f;
        }

        /// <summary>The words shown above the distance.</summary>
        public string Said => _turn.gameObject.activeSelf ? _turn.text : "";

        /// <summary>The way back to the route, drawn over it; null takes it away. Redrawn only when the version changes.</summary>
        public void ShowWayBack(IReadOnlyList<P2> line, int version)
        {
            if (version == _wayBack || _linePixels == null) return;
            _wayBack = version;
            var px = (Color32[])_linePixels.Clone(); int w = _city.width, h = _city.height;
            if (line != null)
                for (int i = 0; i + 1 < line.Count; i++) Line(px, w, h, (float)line[i].X, (float)line[i].Z, (float)line[i + 1].X, (float)line[i + 1].Z, 2, new Color32(226, 132, 24, 255));
            _withLine.SetPixels32(px); _withLine.Apply(false);
        }

        void Build()
        {
            _triangle = Triangle();
            _box = HudKit.Card(_root, "Map", UiKit.BottomLeft, new Vector2(64f, MapBottom), new Vector2(MapSize + CardEdge, MapSize + CardHead));
            _shadow = HudKit.ShadowOf(_box);
            _band = HudKit.SignBand(_box, UiIcon.Route);
            _title = HudKit.BandText(_box, MapSize + CardEdge);
            var view = new GameObject("View", typeof(RectTransform), typeof(RectMask2D));
            _map = (RectTransform)view.transform; _map.SetParent(_box, false);
            _map.anchorMin = _map.anchorMax = _map.pivot = new Vector2(0.5f, 0f); _map.anchoredPosition = new Vector2(0f, CardEdge / 2f); _map.sizeDelta = new Vector2(MapSize, MapSize);
            _picture = new GameObject("Picture", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            var rt = _picture.rectTransform; rt.SetParent(_map, false); rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            _picture.raycastTarget = false;
            // the bus: a dark arrow head with a light edge, readable on roads, water and ground
            _bus = Mark(_map, "Bus", 24f, UiStyle.Tok(UiPalette.Ink), _triangle);
            Mark(_bus, "face", 15f, UiStyle.Tok(UiPalette.Amber), _triangle).anchoredPosition = new Vector2(0f, -1f);

            _arrowBox = HudKit.Card(_root, "Arrow", UiKit.Bottom, new Vector2(0f, 154f), new Vector2(ArrowMax, 96f));
            _arrowShadow = HudKit.ShadowOf(_arrowBox);
            var disc = UiKit.Disc(_arrowBox, UiKit.TopLeft, new Vector2(8f, -6f), 40f, UiPalette.Amber, "needleDisc");
            _arrow = Mark(disc.rectTransform, "Needle", 30f, UiStyle.Tok(UiPalette.Ink), _triangle);
            _distance = Label(_arrowBox, "Distance", new Vector2(0f, 1f), new Vector2(58f, -6f), new Vector2(ArrowMax - 68f, 40f), UiFace.Sign, 26, UiPalette.Cream, TextAnchor.MiddleLeft);
            _keys = Label(_arrowBox, "Keys", new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(ArrowMax - 12f, 40f), UiFace.Regular, 14, UiPalette.Muted, TextAnchor.MiddleCenter);
            _turn = Label(_arrowBox, "Turn", new Vector2(0.5f, 1f), new Vector2(0f, -50f), new Vector2(ArrowMax - 16f, TurnHeight), UiFace.Sign, 18, UiPalette.Amber, TextAnchor.MiddleCenter);
            _turn.gameObject.SetActive(false);
        }

        static RectTransform Mark(RectTransform parent, string name, float size, Color color, Sprite sprite)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            var rt = image.rectTransform; rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f); rt.sizeDelta = new Vector2(size, size);
            image.sprite = sprite; image.color = color; image.raycastTarget = false;
            return rt;
        }

        static Text Label(RectTransform parent, string name, Vector2 anchor, Vector2 at, Vector2 size, UiFace face, int font, uint color, TextAnchor align)
        {
            var text = UiKit.Text(parent, anchor, at, size, face, font, color, align, true, name);
            text.resizeTextMinSize = 12;
            return text;
        }

        static Sprite Triangle()
        {
            const int n = 48;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float up = (y + 0.5f) / n, half = 0.45f * (1f - up), off = Mathf.Abs((x + 0.5f) / n - 0.5f);
                    bool inside = off <= half && up >= 0.06f && !(up < 0.32f && off < (0.32f - up) * 0.9f);      // an arrow head with a notch
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(inside ? 255 : 0));
                }
            t.SetPixels32(px); t.Apply(false, true);
            return Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        }

        // ------------------------------------------------------------ the picture of the city

        void Paint(RoamWorld world, CityPlan plan)
        {
            float minX = world.MinX, maxX = world.MaxX, minZ = world.MinZ, maxZ = world.MaxZ;
            bool edged = maxX > minX;
            if (!edged) { minX = -500f; maxX = 1000f; minZ = -300f; maxZ = 2100f; }
            _x0 = minX - MarginM; _z0 = minZ - MarginM;
            // the longest road runs a little past the city's north edge
            int w = Mathf.CeilToInt((maxX - minX + 2 * MarginM) / PixelM), h = Mathf.CeilToInt((Mathf.Max(maxZ, 2700f) - minZ + 2 * MarginM) / PixelM);
            var px = new Color32[w * h];
            // printed on paper: pale ground, white streets, blue water; the line of the shift is drawn in the company's teal
            Color32 outside = new Color32(182, 176, 160, 255), ground = new Color32(226, 222, 204, 255), water = new Color32(132, 182, 208, 255),
                solid = new Color32(192, 182, 160, 255), road = new Color32(255, 254, 248, 255), edge = new Color32(190, 66, 48, 255);
            for (int j = 0; j < h; j++)
                for (int i = 0; i < w; i++)
                {
                    float x = _x0 + (i + 0.5f) * PixelM, z = _z0 + (j + 0.5f) * PixelM;
                    px[j * w + i] = x >= world.MinX && x <= world.MaxX && z >= world.MinZ && z <= world.MaxZ ? world.Ground(x, z) ? ground : water : outside;
                }
            foreach (var box in world.Solids)
            {
                if (box.HalfWidth < 1f && box.HalfLength < 1f) continue;      // trunks, posts and benches would speckle the map
                float r = box.Radius;
                for (float z = box.Z - r; z <= box.Z + r; z += PixelM)
                    for (float x = box.X - r; x <= box.X + r; x += PixelM)
                        if (box.Distance(x, z) < PixelM * 0.5f) Dot(px, w, h, x, z, 0, solid);
            }
            if (plan != null)
                foreach (var street in plan.Roads)
                    for (int i = 0; i + 1 < street.Points.Count; i++)
                        Line(px, w, h, (float)street.Points[i].X, (float)street.Points[i].Z, (float)street.Points[i + 1].X, (float)street.Points[i + 1].Z, street.Width >= 10 ? 2 : 1, road);
            if (edged)
            {
                Line(px, w, h, world.MinX, world.MinZ, world.MaxX, world.MinZ, 1, edge); Line(px, w, h, world.MinX, world.MaxZ, world.MaxX, world.MaxZ, 1, edge);
                Line(px, w, h, world.MinX, world.MinZ, world.MinX, world.MaxZ, 1, edge); Line(px, w, h, world.MaxX, world.MinZ, world.MaxX, world.MaxZ, 1, edge);
            }
            _city = Picture(w, h); _city.SetPixels32(px); _city.Apply(false);
            _withLine = Picture(w, h);
        }

        static Texture2D Picture(int w, int h) => new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };

        /// <summary>The line of this shift, drawn over the city.</summary>
        public void SetLine(IRouteSource route)
        {
            var px = _city.GetPixels32(); int w = _city.width, h = _city.height;
            var line = CityWorld.RouteLine(route);
            var accent = new Color32(5, 117, 127, 255);
            for (int i = 0; i + 1 < line.Count; i++) Line(px, w, h, (float)line[i].X, (float)line[i].Z, (float)line[i + 1].X, (float)line[i + 1].Z, 2, accent);
            _withLine.SetPixels32(px); _withLine.Apply(false);
            _picture.texture = _withLine;
            _linePixels = px; _wayBack = 0;
        }

        void Dot(Color32[] px, int w, int h, float x, float z, int r, Color32 c)
        {
            int cx = (int)((x - _x0) / PixelM), cz = (int)((z - _z0) / PixelM);
            for (int j = cz - r; j <= cz + r; j++)
                for (int i = cx - r; i <= cx + r; i++)
                    if (i > 1 && j > 1 && i < w - 2 && j < h - 2) px[j * w + i] = c;       // the border keeps the outside colour: the clamped edge shows it
        }

        void Line(Color32[] px, int w, int h, float ax, float az, float bx, float bz, int r, Color32 c)
        {
            int steps = Mathf.Max(1, Mathf.CeilToInt(Mathf.Sqrt((bx - ax) * (bx - ax) + (bz - az) * (bz - az)) / PixelM));
            for (int i = 0; i <= steps; i++) Dot(px, w, h, Mathf.Lerp(ax, bx, (float)i / steps), Mathf.Lerp(az, bz, (float)i / steps), r, c);
        }

        void OnDestroy() { if (_city != null) Destroy(_city); if (_withLine != null) Destroy(_withLine); }

        // ------------------------------------------------------------ every frame

        /// <summary>The map keeps below the left column (route card, side board, station plate): smaller, or not drawn at all.</summary>
        void Place()
        {
            var canvas = _root.rect;
            float bottom = Lowered ? 40f : Mathf.Max(_compact ? HudKit.PlateTop + 12f : MapBottom, HudKit.FuelTop + 10f);
            float most = !Lowered && canvas.width >= 1200f ? MapSize : SmallMapSize;
            float head = HudKit.MapTitleTaken ? CardEdge : CardHead;
            float column = _compact && ArrowShown ? Mathf.Max(HudKit.LeftColumnBottom, HudKit.RouteBottom + 8f + _arrowBox.sizeDelta.y) : HudKit.LeftColumnBottom;
            float room = canvas.height - column - bottom - head - 12f;
            float size = Mathf.Floor(Mathf.Min(most, Mathf.Max(LeastMapSize, room)));
            bool fits = room >= LeastMapSize;
            MapShown = fits && (!_compact || Details || Lost);
            HudKit.Visible(_box, MapShown); HudKit.Visible(_shadow, MapShown);
            if (size == _size && bottom == _bottom && head == _head) return;
            _size = size; _bottom = bottom; _head = head;
            HudKit.Active(_band, head == CardHead); HudKit.Active(_title, head == CardHead);
            _box.anchoredPosition = new Vector2(64f, bottom);
            _map.sizeDelta = new Vector2(size, size); _box.sizeDelta = new Vector2(size + CardEdge, size + head);
            _title.rectTransform.sizeDelta = new Vector2(size + CardEdge - 46f, HudKit.Band - 6f);
            UiKit.FitShadow(_shadow, _box);
        }

        /// <summary>Draws from the stops' places and what the host sends, so a client shows the same.</summary>
        public void Render(IReadOnlyList<Float3> spots, ShiftView view, Transform bus, Camera camera)
        {
            Place();
            float size = _size;
            // a manual box never backs up on the held brake: its R is picked on the gear selector
            string keys = _loc.T(view.GearBox > 0 ? "hud.free.map_help_manual" : "hud.free.map_help");
            if (!ReferenceEquals(keys, _keyWords))
            {
                _keyWords = keys; _title.text = _loc.T("hud.map.title");
                if (_keys.text != keys) { _keys.text = keys; _arrowWidth = -1f; }
            }
            LayArrow(_root.rect.width);
            // above the station plate (one with a second row of words stands taller); at the bottom edge while the plate is put away
            float lift = HudKit.StationTop > 0f ? Mathf.Max(154f, HudKit.StationTop + 10f) : 36f;
            var place = _compact ? new Vector2(64f, -(HudKit.RouteBottom + 8f)) : new Vector2(0f, lift);
            if (_arrowBox.anchoredPosition != place) { _arrowBox.anchoredPosition = place; UiKit.FitShadow(_arrowShadow, _arrowBox); }
            // the small sign stands at the top, so nothing at the bottom has to keep clear of it
            HudKit.ArrowTop = !_compact && _arrowBox.gameObject.activeSelf && Canvas.enabled ? lift + _arrowBox.sizeDelta.y : 0f;

            var at = bus.position;
            float texW = _withLine.width * PixelM, texH = _withLine.height * PixelM;
            _picture.uvRect = new Rect((at.x - _x0 - ViewM * 0.5f) / texW, (at.z - _z0 - ViewM * 0.5f) / texH, ViewM / texW, ViewM / texH);
            _bus.localRotation = Quaternion.Euler(0f, 0f, -bus.eulerAngles.y);

            float scale = size / ViewM;
            int count = spots.Count;
            while (_dots.Count < count)
            {
                var stop = Mark(_map, "Stop", 11f, Color.white, UiStyle.Disc());
                _dots.Add(stop.GetComponent<Image>()); _faces.Add(Mark(stop, "face", 5f, Color.white, UiStyle.Disc()).GetComponent<Image>());
            }
            _bus.SetAsLastSibling();
            for (int i = 0; i < _dots.Count; i++)
            {
                var dot = _dots[i];
                bool used = i < count;
                dot.gameObject.SetActive(used);
                if (!used) continue;
                var p = spots[i];
                var off = new Vector2(p.X - at.x, p.Z - at.z) * scale;
                bool target = i == view.NextStop, served = i < view.ServedStops.Length && view.ServedStops[i];
                if (target) off = new Vector2(Mathf.Clamp(off.x, -size * 0.5f + 10f, size * 0.5f - 10f), Mathf.Clamp(off.y, -size * 0.5f + 10f, size * 0.5f - 10f));
                dot.rectTransform.anchoredPosition = off;
                // size and ring tell them apart, not the colour alone: the next stop is large, a served one a small plain dot
                dot.rectTransform.sizeDelta = Vector2.one * (served ? 8f : target ? 18f : 11f);
                dot.color = UiStyle.Tok(served ? UiPalette.MutedOnCream : UiPalette.Ink);
                _faces[i].enabled = !served;
                _faces[i].rectTransform.sizeDelta = Vector2.one * (target ? 11f : 5f);
                _faces[i].color = UiStyle.Tok(target ? UiPalette.Amber : UiPalette.Cream);
            }

            int next = view.NextStop;
            bool has = next >= 0 && next < count;
            if (_arrowBox.gameObject.activeSelf != has) { _arrowBox.gameObject.SetActive(has); _arrowShadow.gameObject.SetActive(has); }
            if (!has) { ArrowShown = false; return; }
            var spot = spots[next];
            var to = _toward.HasValue ? new Vector3(_toward.Value.x - at.x, 0f, _toward.Value.z - at.z) : new Vector3(spot.X - at.x, 0f, spot.Z - at.z);
            var ahead = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up);
            float turnTo = Vector3.SignedAngle(ahead, to, Vector3.up);
            _arrow.localRotation = Quaternion.Euler(0f, 0f, -turnTo);
            _offView = Mathf.Abs(turnTo) > (_offView ? BackInViewDeg : OffViewDeg) && view.NextStopDistance > OffViewBeyondM;
            ArrowShown = !_compact || !Lowered && (Details || _offView || _turn.gameObject.activeSelf || _keys.gameObject.activeSelf);
            if (_compact) { HudKit.Visible(_arrowBox, ArrowShown); HudKit.Visible(_arrowShadow, ArrowShown); }
            string words = _loc.T("hud.free.next");
            int metres = Mathf.RoundToInt(view.NextStopDistance);
            if (metres != _metres || !ReferenceEquals(words, _distanceWords)) { _metres = metres; _distanceWords = words; _distance.text = string.Format(words, metres); }
        }
    }
}
