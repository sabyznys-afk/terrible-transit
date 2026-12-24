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
    /// buildings, water, the route as a recommendation, stops, the edge of the map). CANDIDATE look.
    /// </summary>
    public sealed class FreeRoamHud : MonoBehaviour
    {
        /// <summary>Metres one pixel of the map picture covers, and metres of city the minimap shows side to side.</summary>
        const float PixelM = 3f, ViewM = 480f, MarginM = 260f;
        const float MapSize = 190f, SmallMapSize = 150f, MapBottom = 150f;        // bottom left, above the speed card

        public Canvas Canvas { get; private set; }
        ILocalization _loc;
        RectTransform _root, _box, _map, _bus, _arrow, _arrowBox;
        RawImage _picture;
        Text _distance, _keys;
        readonly List<Image> _dots = new List<Image>();
        Texture2D _city, _withLine;
        float _x0, _z0;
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
            hud.Show(false);                  // until the shift screen is up
            return hud;
        }

        /// <summary>Off while another controls hint is on screen; the box then holds the arrow and the distance only.</summary>
        public bool KeysShown
        {
            set
            {
                if (_keys.gameObject.activeSelf == value) return;
                _keys.gameObject.SetActive(value); _arrowBox.sizeDelta = new Vector2(290f, value ? 88f : 52f);
            }
        }

        /// <summary>The map sits small at the bottom edge, to leave the left column to a station HUD and the side board.</summary>
        public bool Lowered { get; set; }

        public void Show(bool on) { if (Canvas != null && Canvas.enabled != on) Canvas.enabled = on; }

        void Build()
        {
            _triangle = Triangle();
            _box = UiStyle.Card(_root, "Map", new Vector2(0, 0), new Vector2(64f, MapBottom), new Vector2(MapSize + 8f, MapSize + 8f), UiStyle.PanelSoft, UiStyle.RadiusMedium);
            var view = new GameObject("View", typeof(RectTransform), typeof(RectMask2D));
            _map = (RectTransform)view.transform; _map.SetParent(_box, false);
            _map.anchorMin = _map.anchorMax = _map.pivot = new Vector2(0.5f, 0.5f); _map.sizeDelta = new Vector2(MapSize, MapSize);
            _picture = new GameObject("Picture", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            var rt = _picture.rectTransform; rt.SetParent(_map, false); rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            _picture.raycastTarget = false;
            _bus = Mark(_map, "Bus", 18f, Color.white, _triangle);

            _arrowBox = UiStyle.Card(_root, "Arrow", new Vector2(0.5f, 0f), new Vector2(0f, 154f), new Vector2(290f, 88f), UiStyle.PanelSoft, UiStyle.RadiusMedium);
            _arrow = Mark(_arrowBox, "Needle", 36f, UiStyle.Tok(UiStyle.ButtonFocus), _triangle);
            _arrow.anchorMin = _arrow.anchorMax = new Vector2(0f, 1f); _arrow.anchoredPosition = new Vector2(30f, -26f);
            _distance = Label(_arrowBox, "Distance", new Vector2(0f, 1f), new Vector2(58f, -6f), new Vector2(222f, 40f), 21, UiTokens.Text, TextAnchor.MiddleLeft);
            _keys = Label(_arrowBox, "Keys", new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(278f, 38f), 13, UiTokens.TextMuted, TextAnchor.MiddleCenter);
        }

        static RectTransform Mark(RectTransform parent, string name, float size, Color color, Sprite sprite)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            var rt = image.rectTransform; rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f); rt.sizeDelta = new Vector2(size, size);
            image.sprite = sprite; image.color = color; image.raycastTarget = false;
            return rt;
        }

        static Text Label(RectTransform parent, string name, Vector2 anchor, Vector2 at, Vector2 size, int font, uint color, TextAnchor align)
        {
            var text = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            var rt = text.rectTransform; rt.SetParent(parent, false); rt.anchorMin = rt.anchorMax = rt.pivot = anchor; rt.anchoredPosition = at; rt.sizeDelta = size;
            text.font = UiFonts.Current; text.fontSize = font; text.color = UiStyle.Tok(color); text.alignment = align; text.raycastTarget = false;
            text.resizeTextForBestFit = true; text.resizeTextMaxSize = font; text.resizeTextMinSize = 11;
            var shadow = text.gameObject.AddComponent<Shadow>(); shadow.effectColor = new Color(0f, 0f, 0f, 0.7f);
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
            Color32 outside = new Color32(14, 20, 24, 255), ground = new Color32(52, 70, 62, 255), water = new Color32(44, 92, 130, 255),
                solid = new Color32(112, 118, 122, 255), road = new Color32(190, 188, 176, 255), edge = new Color32(220, 80, 60, 255);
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
            var accent = new Color32(250, 166, 20, 255);
            for (int i = 0; i + 1 < line.Count; i++) Line(px, w, h, (float)line[i].X, (float)line[i].Z, (float)line[i + 1].X, (float)line[i + 1].Z, 2, accent);
            _withLine.SetPixels32(px); _withLine.Apply(false);
            _picture.texture = _withLine;
        }

        void Dot(Color32[] px, int w, int h, float x, float z, int r, Color32 c)
        {
            int cx = (int)((x - _x0) / PixelM), cz = (int)((z - _z0) / PixelM);
            for (int j = cz - r; j <= cz + r; j++)
                for (int i = cx - r; i <= cx + r; i++)
                    if (i > 1 && j > 1 && i < w - 2 && j < h - 2) px[j * w + i] = c;       // the border stays dark: the clamped edge shows it
        }

        void Line(Color32[] px, int w, int h, float ax, float az, float bx, float bz, int r, Color32 c)
        {
            int steps = Mathf.Max(1, Mathf.CeilToInt(Mathf.Sqrt((bx - ax) * (bx - ax) + (bz - az) * (bz - az)) / PixelM));
            for (int i = 0; i <= steps; i++) Dot(px, w, h, Mathf.Lerp(ax, bx, (float)i / steps), Mathf.Lerp(az, bz, (float)i / steps), r, c);
        }

        void OnDestroy() { if (_city != null) Destroy(_city); if (_withLine != null) Destroy(_withLine); }

        // ------------------------------------------------------------ every frame

        public void Render(DemoShift shift, ShiftView view, Transform bus, Camera camera)
        {
            // a narrow canvas (large interface size): a smaller map
            float size = !Lowered && _root.rect.width >= 1200f ? MapSize : SmallMapSize;
            _box.anchoredPosition = new Vector2(64f, Lowered ? 40f : MapBottom);
            _map.sizeDelta = new Vector2(size, size); _box.sizeDelta = new Vector2(size + 8f, size + 8f);
            string keys = _loc.T("hud.free.map_help");
            if (_keys.text != keys) { _keys.font = UiFonts.Current; _distance.font = UiFonts.Current; _keys.text = keys; }

            var at = bus.position;
            float texW = _withLine.width * PixelM, texH = _withLine.height * PixelM;
            _picture.uvRect = new Rect((at.x - _x0 - ViewM * 0.5f) / texW, (at.z - _z0 - ViewM * 0.5f) / texH, ViewM / texW, ViewM / texH);
            _bus.localRotation = Quaternion.Euler(0f, 0f, -bus.eulerAngles.y);

            float scale = size / ViewM;
            while (_dots.Count < shift.StopCount)
                _dots.Add(Mark(_map, "Stop", 10f, Color.white, UiStyle.Disc()).GetComponent<Image>());
            _bus.SetAsLastSibling();
            for (int i = 0; i < _dots.Count; i++)
            {
                var dot = _dots[i];
                bool used = i < shift.StopCount && shift.StopSpots != null;
                dot.gameObject.SetActive(used);
                if (!used) continue;
                var p = shift.StopSpots[i];
                var off = new Vector2(p.X - at.x, p.Z - at.z) * scale;
                bool target = i == view.NextStop;
                if (target) off = new Vector2(Mathf.Clamp(off.x, -size * 0.5f + 8f, size * 0.5f - 8f), Mathf.Clamp(off.y, -size * 0.5f + 8f, size * 0.5f - 8f));
                dot.rectTransform.anchoredPosition = off;
                dot.rectTransform.sizeDelta = Vector2.one * (target ? 15f : 10f);
                dot.color = shift.Served(i) ? UiStyle.Tok(0xFF7C8890) : target ? Color.white : UiStyle.Tok(UiStyle.Good);
            }

            int next = view.NextStop;
            bool has = next >= 0 && next < shift.StopCount && shift.StopSpots != null;
            _arrowBox.gameObject.SetActive(has);
            if (!has) return;
            var spot = shift.StopSpots[next];
            var to = new Vector3(spot.X - at.x, 0f, spot.Z - at.z);
            var ahead = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up);
            _arrow.localRotation = Quaternion.Euler(0f, 0f, -Vector3.SignedAngle(ahead, to, Vector3.up));
            _distance.text = string.Format(_loc.T("hud.free.next"), Mathf.RoundToInt(view.NextStopDistance));
        }
    }
}
