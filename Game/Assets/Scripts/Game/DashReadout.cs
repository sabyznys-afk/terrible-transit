using System.Collections.Generic;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// The speed on the city bus's instrument screen, which its model leaves blank: seven-segment digits drawn as geometry, so
    /// the wheel and the driver's hands in front of the screen hide them as they should.
    /// </summary>
    public sealed class DashReadout
    {
        const float Height = 0.040f, Width = 0.021f, Stroke = 0.0065f, Gap = 0.010f;
        // where the screen is, from the anchor of the driver's controls, and how far it leans back
        // (ASSET_PIPELINE_RECIPES/city_bus_14m5/model_city.py, cluster())
        static readonly Vector3 FromControl = new Vector3(0f, -0.008f, 0.355f);
        static readonly Vector3 OnScreen = new Vector3(0f, 0.009f, 0.008f);
        const float Lean = -60f;
        static readonly Color Ink = new Color32(0xF7, 0xF4, 0xEC, 255);

        // the seven bars of a digit: top, upper right, lower right, bottom, lower left, upper left, middle (bits 0 to 6)
        static readonly int[] Bars = { 0x3F, 0x06, 0x5B, 0x4F, 0x66, 0x6D, 0x7D, 0x07, 0x7F, 0x6F };

        readonly Mesh _mesh;
        readonly List<Vector3> _points = new List<Vector3>();
        readonly List<int> _order = new List<int>();

        public Transform Root { get; }
        /// <summary>The number on the screen now.</summary>
        public int Shown { get; private set; } = -1;

        // the marks under and beside the speed: the gear (or P while parked) and the two indicator arrows
        const float MarkSize = 0.62f, MarkDown = -0.036f, ArrowOut = 0.062f, ArrowSize = 0.02f;
        static readonly Color Amber = new Color32(0xFF, 0x9A, 0x12, 255), ParkRed = new Color32(0xF0, 0x4A, 0x3A, 255);
        Mesh _markMesh;
        MeshRenderer _mark;
        readonly GameObject[] _arrows = new GameObject[2];
        Material _cream, _red;
        /// <summary>The gear letter on the screen now: D, r, n, P or a digit.</summary>
        public char Gear { get; private set; }

        DashReadout(Transform bus, Transform control, Material like)
        {
            var g = new GameObject("DashReadout", typeof(MeshFilter), typeof(MeshRenderer));
            Root = g.transform; Root.SetParent(bus, false);
            var lean = Quaternion.Euler(Lean, 0f, 0f);
            Root.localPosition = bus.InverseTransformPoint(control.position) + FromControl + lean * OnScreen;
            Root.localRotation = lean;
            _mesh = new Mesh { name = "dash_digits" };
            g.GetComponent<MeshFilter>().sharedMesh = _mesh;
            var r = g.GetComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _cream = Glow(like, Ink);
            _red = Glow(like, ParkRed);
            if (_cream != null) r.sharedMaterial = _cream;
            _markMesh = new Mesh { name = "dash_gear" };
            _mark = Child("DashGear", _markMesh, _cream);
            var amber = Glow(like, Amber);
            for (int side = 0; side < 2; side++)
            {
                float s = side == 0 ? -1f : 1f, x = s * ArrowOut, z = 0f;
                var arrow = new Mesh { name = "dash_arrow" };
                arrow.SetVertices(new List<Vector3> { new Vector3(x - s * ArrowSize * 0.4f, 0f, z - ArrowSize * 0.5f),
                    new Vector3(x - s * ArrowSize * 0.4f, 0f, z + ArrowSize * 0.5f), new Vector3(x + s * ArrowSize * 0.6f, 0f, z) });
                // wound to face out of the screen, whichever way the arrow points
                arrow.SetTriangles(side == 0 ? new[] { 0, 2, 1 } : new[] { 0, 1, 2 }, 0);
                arrow.RecalculateNormals(); arrow.RecalculateBounds();
                _arrows[side] = Child(side == 0 ? "DashArrowLeft" : "DashArrowRight", arrow, amber).gameObject;
                _arrows[side].SetActive(false);
            }
            Show(0f);
        }

        // the bus's own glowing material, plain white instead of the palette, so it is lit like every other screen
        static Material Glow(Material like, Color colour)
        {
            if (like == null) return null;
            var glow = new Material(like) { name = "dash_digits" };
            glow.SetTexture("_BaseMap", Texture2D.whiteTexture); glow.SetTexture("_EmissionMap", Texture2D.whiteTexture);
            glow.SetColor("_BaseColor", colour); glow.SetColor("_EmissionColor", colour * 0.6f);
            return glow;
        }

        MeshRenderer Child(string name, Mesh mesh, Material material)
        {
            var g = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            g.transform.SetParent(Root, false);
            g.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.GetComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (material != null) r.sharedMaterial = material;
            return r;
        }

        /// <summary>The gear (-1 reverse, 0 neutral, 1 and up), an automatic's D, the parking brake, and which indicator arrow is lit.</summary>
        public void Status(bool automatic, int gear, bool reversing, bool parked, int litSide)
        {
            char mark = parked ? 'P' : reversing || (!automatic && gear < 0) ? 'r' : automatic ? 'D' : gear == 0 ? 'n' : (char)('0' + Mathf.Min(9, gear));
            for (int side = 0; side < 2; side++)
            {
                bool on = litSide == (side == 0 ? -1 : 1);
                if (_arrows[side].activeSelf != on) _arrows[side].SetActive(on);
            }
            if (mark == Gear) return;
            Gear = mark;
            int bars = mark == 'P' ? 0x73 : mark == 'r' ? 0x50 : mark == 'D' ? 0x5E : mark == 'n' ? 0x54 : Bars[mark - '0'];
            _points.Clear(); _order.Clear();
            Digit(bars, -Width / 2f);
            for (int i = 0; i < _points.Count; i++) _points[i] = _points[i] * MarkSize + new Vector3(0f, 0f, MarkDown);
            _markMesh.Clear();
            _markMesh.SetVertices(_points);
            _markMesh.SetTriangles(_order, 0);
            _markMesh.RecalculateNormals();
            _markMesh.RecalculateBounds();
            var material = mark == 'P' ? _red : _cream;
            if (material != null) _mark.sharedMaterial = material;
        }

        /// <summary>The readout for this bus, or null when it has no driver's controls to place it by.</summary>
        public static DashReadout Create(Transform bus)
        {
            var control = bus.Find("Anchors/Control_Driver");
            if (control == null) return null;
            Material like = null;
            foreach (var r in bus.GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.sharedMaterials)
                    if (like == null && m != null && m.name.Contains("glow")) like = m;
            return new DashReadout(bus, control, like);
        }

        /// <summary>Shows a speed in whole km/h, as the gauge on the screen rounds it; reversing shows no sign.</summary>
        public void Show(float kph)
        {
            int value = Mathf.Min(199, Mathf.Abs(Mathf.RoundToInt(kph)));
            if (value == Shown) return;
            Shown = value;
            var digits = value.ToString(System.Globalization.CultureInfo.InvariantCulture);
            _points.Clear(); _order.Clear();
            float left = -(digits.Length * Width + (digits.Length - 1) * Gap) / 2f;
            for (int i = 0; i < digits.Length; i++) Digit(Bars[digits[i] - '0'], left + i * (Width + Gap));
            _mesh.Clear();
            _mesh.SetVertices(_points);
            _mesh.SetTriangles(_order, 0);
            _mesh.RecalculateNormals();
            _mesh.RecalculateBounds();
        }

        void Digit(int bars, float x)
        {
            float top = Height / 2f, bottom = -top, s = Stroke, right = x + Width, mid = s / 2f;
            if ((bars & 0x01) != 0) Bar(x, right, top - s, top);
            if ((bars & 0x02) != 0) Bar(right - s, right, 0f, top);
            if ((bars & 0x04) != 0) Bar(right - s, right, bottom, 0f);
            if ((bars & 0x08) != 0) Bar(x, right, bottom, bottom + s);
            if ((bars & 0x10) != 0) Bar(x, x + s, bottom, 0f);
            if ((bars & 0x20) != 0) Bar(x, x + s, 0f, top);
            if ((bars & 0x40) != 0) Bar(x, right, -mid, mid);
        }

        // a flat rectangle in the screen's plane (x to the driver's right, z up the screen), facing out of it (+y)
        void Bar(float x0, float x1, float z0, float z1)
        {
            int first = _points.Count;
            _points.Add(new Vector3(x0, 0f, z0)); _points.Add(new Vector3(x0, 0f, z1));
            _points.Add(new Vector3(x1, 0f, z1)); _points.Add(new Vector3(x1, 0f, z0));
            _order.Add(first); _order.Add(first + 1); _order.Add(first + 2);
            _order.Add(first); _order.Add(first + 2); _order.Add(first + 3);
        }
    }
}
