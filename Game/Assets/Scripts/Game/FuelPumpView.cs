using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// A pump standing by the kerb, its hose and its nozzle (simple shapes, not final art). The hose is a short verlet chain
    /// between the pump and the nozzle: it sags to the ground, never runs through the bus and never grows past its length.
    /// No colliders: nothing here may touch the bus simulation.
    /// </summary>
    public sealed class FuelPumpView
    {
        const int Points = 16, Passes = 8;
        static readonly Color Body = new Color32(0x05, 0x75, 0x7F, 255), Head = new Color32(0xF2, 0xE8, 0xD5, 255),
            Dark = new Color32(0x22, 0x24, 0x28, 255), Mark = new Color32(0xFA, 0xA6, 0x14, 255);

        readonly Transform _root, _nozzle;
        readonly LineRenderer _hose;
        readonly TextMesh _sign;
        readonly Vector3[] _p = new Vector3[Points], _was = new Vector3[Points];
        bool _strung;

        public Transform Root => _root;
        public Transform Nozzle => _nozzle;
        /// <summary>Where the hose leaves the pump, and where the nozzle hangs.</summary>
        public Vector3 Outlet => _root.TransformPoint(new Vector3(0f, 1.25f, 0.2f));
        public Vector3 Holster => _root.TransformPoint(new Vector3(0f, 0.95f, -0.24f));
        public Vector3 HosePoint(int i) => _p[i];
        public int HosePoints => Points;

        public FuelPumpView(Transform parent, Material material, Vector3 at, Quaternion facing, string sign)
        {
            _root = new GameObject("FuelPump").transform; _root.SetParent(parent, false); _root.SetPositionAndRotation(at, facing);
            Box(_root, "base", new Vector3(0f, 0.02f, 0f), new Vector3(0.7f, 0.04f, 0.9f), material, Mark);
            Box(_root, "column", new Vector3(0f, 0.65f, 0f), new Vector3(0.35f, 1.26f, 0.45f), material, Body);
            Box(_root, "head", new Vector3(0f, 1.45f, 0f), new Vector3(0.4f, 0.34f, 0.5f), material, Head);
            Box(_root, "dial", new Vector3(-0.205f, 1.45f, 0f), new Vector3(0.02f, 0.2f, 0.3f), material, Dark);
            Box(_root, "post", new Vector3(0.1f, 1.95f, 0f), new Vector3(0.06f, 0.7f, 0.06f), material, Dark);

            _sign = new GameObject("sign").AddComponent<TextMesh>(); _sign.transform.SetParent(_root, false);
            _sign.transform.localPosition = new Vector3(0.05f, 2.45f, 0f); _sign.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);    // read from the bus side
            _sign.anchor = TextAnchor.MiddleCenter; _sign.alignment = TextAlignment.Center; _sign.fontSize = 64; _sign.characterSize = 0.05f; _sign.fontStyle = FontStyle.Bold; _sign.color = Mark; _sign.text = sign;
            var font = UiFonts.Current; _sign.font = font; _sign.GetComponent<MeshRenderer>().sharedMaterial = font.material;

            _nozzle = new GameObject("nozzle").transform; _nozzle.SetParent(_root, false);
            Box(_nozzle, "grip", Vector3.zero, new Vector3(0.09f, 0.16f, 0.14f), material, Dark);
            Box(_nozzle, "spout", new Vector3(-0.14f, 0.05f, 0f), new Vector3(0.22f, 0.05f, 0.05f), material, Mark);
            _nozzle.position = Holster;

            _hose = new GameObject("hose").AddComponent<LineRenderer>(); _hose.transform.SetParent(_root, false);
            _hose.useWorldSpace = true; _hose.positionCount = Points; _hose.widthMultiplier = 0.055f; _hose.numCapVertices = 2;
            if (material != null) _hose.sharedMaterial = material;
            Tint(_hose, Dark);
        }

        /// <summary>
        /// Put the nozzle at a world place and let the hose settle. bus is the drawn bus: points that would be inside its body
        /// (or beyond it) are pushed out to the kerb face.
        /// </summary>
        public void Step(Vector3 nozzle, Quaternion turn, Transform bus, float wallX, float halfLength, float longest, float dt)
        {
            _nozzle.SetPositionAndRotation(nozzle, turn);
            Vector3 a = Outlet, b = nozzle;
            float rest = Mathf.Min(longest + 1f, Vector3.Distance(a, b) * 1.1f + 0.7f), segment = rest / (Points - 1), ground = _root.position.y + 0.04f;
            if (!_strung || (_p[Points - 1] - b).sqrMagnitude > 9f || (_p[0] - a).sqrMagnitude > 1f)
            {
                for (int i = 0; i < Points; i++) _p[i] = _was[i] = Vector3.Lerp(a, b, i / (Points - 1f));
                _strung = true;
            }
            float step = Mathf.Clamp(dt, 0f, 0.033f);
            for (int i = 1; i < Points - 1; i++)
            {
                var moved = (_p[i] - _was[i]) * 0.9f; _was[i] = _p[i];
                _p[i] += moved + Vector3.down * (9.8f * step * step);
            }
            _p[0] = a; _p[Points - 1] = b;
            for (int pass = 0; pass < Passes; pass++)
            {
                for (int i = 0; i < Points - 1; i++)
                {
                    var d = _p[i + 1] - _p[i]; float length = d.magnitude;
                    if (length < 1e-5f || length <= segment) continue;          // a hose pushes nothing, it only holds
                    var fix = d * ((length - segment) / length);
                    bool firstFixed = i == 0, lastFixed = i + 1 == Points - 1;
                    if (!firstFixed) _p[i] += lastFixed ? fix : fix * 0.5f;
                    if (!lastFixed) _p[i + 1] -= firstFixed ? fix : fix * 0.5f;
                }
                for (int i = 1; i < Points - 1; i++)
                {
                    if (_p[i].y < ground) _p[i].y = ground;
                    if (bus == null) continue;
                    var local = bus.InverseTransformPoint(_p[i]);
                    if (local.x >= wallX + 0.05f || local.y > 3.2f || Mathf.Abs(local.z) > halfLength + 0.15f) continue;
                    local.x = wallX + 0.05f; _p[i] = bus.TransformPoint(local);
                }
            }
            _hose.SetPositions(_p);
        }

        static void Tint(Renderer r, Color colour)
        {
            var block = new MaterialPropertyBlock(); block.SetColor("_BaseColor", colour); block.SetColor("_Color", colour); r.SetPropertyBlock(block);
        }

        internal static Transform Box(Transform parent, string name, Vector3 at, Vector3 size, Material material, Color colour)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = name;
            Object.DestroyImmediate(g.GetComponent<Collider>());        // at once: a collider alive to the end of the frame can jolt the bus
            g.transform.SetParent(parent, false); g.transform.localPosition = at; g.transform.localScale = size;
            var r = g.GetComponent<Renderer>(); if (material != null) r.sharedMaterial = material;
            Tint(r, colour);
            return g.transform;
        }
    }
}
