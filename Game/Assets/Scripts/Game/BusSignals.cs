using System.Collections.Generic;
using TerribleTransit.Sim;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// The indicator lamps and the moving wipers of the player's bus. The models have neither as separate parts, so the lamps are
    /// added beside the head and tail lamps and, while it rains, the modelled wipers (one fixed mesh) give way to two that sweep.
    /// Presentation only: nothing here changes how the bus drives.
    /// </summary>
    public sealed class BusSignals
    {
        const string WiperPart = "windscreen_wipers";
        static readonly Color Amber = new Color32(0xFF, 0x9A, 0x12, 255), Unlit = new Color32(0x7A, 0x52, 0x18, 255),
                              Rubber = new Color32(0x1C, 0x1D, 0x20, 255);

        readonly TurnSignal _signal = new TurnSignal();
        readonly WiperMotion _wipers = new WiperMotion();
        readonly Transform _bus;
        readonly List<Renderer>[] _lamps = { new List<Renderer>(), new List<Renderer>() };       // left, right
        readonly List<Renderer> _modelled = new List<Renderer>();
        readonly List<Transform> _arms = new List<Transform>();
        Material _lit, _dark, _rubber;
        bool _sweeping;
        int _litSide;

        /// <summary>-1 left, 0 none, 1 right.</summary>
        public int Side => _signal.Side;
        public bool Lit => _signal.Lit;
        public bool Wiping => _sweeping;

        public BusSignals(Transform bus)
        {
            _bus = bus;
            Material glow = null, plain = null;
            Bounds? wipers = null;
            var lampParts = new List<Renderer>();
            foreach (var r in bus.GetComponentsInChildren<Renderer>(true))
            {
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null) continue;
                    if (glow == null && m.name.Contains("glow")) glow = m;
                    if (plain == null && m.name.Contains("palette") && !m.name.Contains("glow")) plain = m;
                }
                if (r.name.StartsWith(WiperPart))
                {
                    _modelled.Add(r);
                    if (r.name == WiperPart) wipers = InBus(r);
                }
                if (r.name == "headlight_left" || r.name == "headlight_right" || r.name == "tail_light_left" || r.name == "tail_light_right")
                    lampParts.Add(r);
            }
            _lit = Painted(glow, Amber, Amber * 3.5f);
            _dark = Painted(glow, Unlit, Color.black);
            _rubber = Painted(plain, Rubber, Color.black);
            // a model without the bus's own materials gets neither: a bare primitive would not draw properly in a build
            if (_lit != null) foreach (var r in lampParts) Lamp(r);
            if (_rubber != null && wipers.HasValue) Wipers(wipers.Value);
        }

        /// <summary>One frame: the angle of the front wheels and how hard it rains.</summary>
        public void Tick(float wheelDeg, float rain, float dt, bool lightsOut)
        {
            _signal.Step(dt, wheelDeg);
            int lit = _signal.Lit && !lightsOut ? _signal.Side : 0;
            if (lit != _litSide)
            {
                _litSide = lit;
                for (int side = 0; side < 2; side++)
                    foreach (var r in _lamps[side]) r.sharedMaterial = lit == (side == 0 ? -1 : 1) ? _lit : _dark;
            }
            if (_arms.Count == 0) return;
            _wipers.Step(dt, rain);
            if (_wipers.Moving != _sweeping)
            {
                _sweeping = _wipers.Moving;
                foreach (var r in _modelled) if (r != null) r.enabled = !_sweeping;
                foreach (var arm in _arms) arm.gameObject.SetActive(_sweeping);
            }
            if (!_sweeping) return;
            var turn = Quaternion.AngleAxis(-_wipers.AngleDeg, Vector3.forward);      // parked they lie toward -x; up they go
            foreach (var arm in _arms) arm.localRotation = turn;
        }

        // a renderer's box in the bus's own frame
        Bounds InBus(Renderer r)
        {
            var box = r.localBounds;
            var found = new Bounds(_bus.InverseTransformPoint(r.transform.TransformPoint(box.center)), Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                var corner = box.center + Vector3.Scale(box.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                found.Encapsulate(_bus.InverseTransformPoint(r.transform.TransformPoint(corner)));
            }
            return found;
        }

        // just outboard of a head or tail lamp, on the same face of the bus
        void Lamp(Renderer beside)
        {
            var box = InBus(beside);
            float side = box.center.x < 0f ? -1f : 1f, end = box.center.z < 0f ? box.min.z - 0.008f : box.max.z + 0.008f;
            var lamp = Box("indicator", _bus, new Vector3(box.center.x + side * (box.extents.x + 0.05f), box.center.y, end),
                           new Vector3(0.075f, 0.13f, 0.02f), _dark);
            _lamps[side < 0f ? 0 : 1].Add(lamp);
        }

        // the pivots and the blades where the recipe parks them (model_outside.py, wipers())
        void Wipers(Bounds parked)
        {
            float right = parked.max.x - 0.035f;
            foreach (float x in new[] { right, right - 0.86f })
            {
                var pivot = new GameObject("wiper_arm").transform;
                pivot.SetParent(_bus, false);
                pivot.localPosition = new Vector3(x, parked.center.y, parked.center.z);
                Box("arm", pivot, new Vector3(-0.2f, 0.01f, 0f), new Vector3(0.41f, 0.022f, 0.016f), _rubber);
                Box("blade", pivot, new Vector3(-0.4f, 0.021f, 0f), new Vector3(0.54f, 0.03f, 0.022f), _rubber);
                pivot.gameObject.SetActive(false);
                _arms.Add(pivot);
            }
        }

        static Renderer Box(string name, Transform parent, Vector3 at, Vector3 size, Material material)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = name;
            Object.DestroyImmediate(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false); g.transform.localPosition = at; g.transform.localScale = size;
            var r = g.GetComponent<Renderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return r;
        }

        // the bus's own material with plain white in place of the palette, so it is lit like the rest of the bus
        static Material Painted(Material like, Color colour, Color glow)
        {
            if (like == null) return null;
            var m = new Material(like) { name = "bus_signal" };
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", Texture2D.whiteTexture);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", colour);
            if (m.HasProperty("_EmissionMap")) m.SetTexture("_EmissionMap", Texture2D.whiteTexture);
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", glow);
            return m;
        }
    }
}
