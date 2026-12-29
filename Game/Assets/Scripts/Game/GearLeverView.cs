using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// The gear lever in the cab: a shaft and a knob (greybox placeholder art, final model awaits owner approval). Visible only while the player drives a manual
    /// box in first person; the knob moves through the gate laid out by <see cref="GearGate"/>. Sits beside the driver's control anchor, like <see cref="FirstPersonHands"/>.
    /// </summary>
    public sealed class GearLeverView
    {
        public static readonly Vector3 OffsetFromWheelHub = new Vector3(0.45f, -0.5f, -0.1f);
        const float ShaftLen = 0.32f;
        readonly Transform _root, _pivot, _knob; float _x, _z;

        public Transform Root => _root;
        public Transform Knob => _knob;
        public bool Visible => _root != null && _root.gameObject.activeSelf;

        public GearLeverView(DemoBusArt art, Material material)
        {
            _root = new GameObject("GearLever_greybox").transform; _root.SetParent(art.Root, false);
            var hub = art.SteeringWheel != null ? art.Root.InverseTransformPoint(art.SteeringWheel.position) : FirstPersonHands.FallbackHub;
            _root.localPosition = hub + OffsetFromWheelHub;
            _pivot = new GameObject("pivot").transform; _pivot.SetParent(_root, false);
            var shaft = Part(PrimitiveType.Cylinder, "shaft", material, new Color(0.15f, 0.15f, 0.15f)); shaft.SetParent(_pivot, false);
            shaft.localScale = new Vector3(0.025f, ShaftLen * 0.5f, 0.025f); shaft.localPosition = new Vector3(0f, ShaftLen * 0.5f, 0f);
            _knob = Part(PrimitiveType.Sphere, "knob", material, new Color(0.75f, 0.1f, 0.1f)); _knob.SetParent(_pivot, false);
            _knob.localScale = Vector3.one * 0.07f; _knob.localPosition = new Vector3(0f, ShaftLen, 0f);
            _root.gameObject.SetActive(false);
        }

        static Transform Part(PrimitiveType type, string name, Material material, Color colour)
        {
            var g = GameObject.CreatePrimitive(type); g.name = name;
            var c = g.GetComponent<Collider>(); if (c != null) Object.DestroyImmediate(c);
            var r = g.GetComponent<Renderer>(); if (material != null) r.sharedMaterial = material;
            var block = new MaterialPropertyBlock(); block.SetColor("_BaseColor", colour); r.SetPropertyBlock(block);
            return g.transform;
        }

        /// <summary>Every frame: show while <paramref name="show"/>, and walk the lever to the gear.</summary>
        public void Tick(bool show, int gear, int gearCount, float dt)
        {
            if (_root == null) return;
            if (_root.gameObject.activeSelf != show) _root.gameObject.SetActive(show);
            if (!show) return;
            // reverse has its own corner, left of first
            var (tx, tz) = gear == -1 ? (-GearGate.RowSpanDeg * 0.5f, -GearGate.MaxDeg) : GearGate.Angles(gear, gearCount); float step = GearGate.SpeedDegPerSec * Mathf.Max(0f, dt);
            _x = GearGate.Approach(_x, tx, step); _z = GearGate.Approach(_z, tz, step);
            _pivot.localRotation = Quaternion.Euler(_x, 0f, _z);
        }
    }
}
