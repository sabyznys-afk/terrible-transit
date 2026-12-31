using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TerribleTransit.Game
{
    /// <summary>
    /// Rain on the cab side of the windscreen and two moving wipers that clear it. The pane is found by its part name
    /// (glass_windscreen) and the model's parked wipers are swapped for two that can turn; a bus without that part gets nothing.
    /// </summary>
    public sealed class FxWindscreen
    {
        const float Period = 1.6f, Parked = 172f, Far = 65f, Inner = 0.22f;

        Transform _bus;
        Renderer _glass;
        MeshRenderer _drops;
        Material _material, _arm;
        Transform _left, _right;
        readonly List<Renderer> _modelWipers = new List<Renderer>();
        float _phase, _idle = 1000f, _amount;

        public void Tick(Transform bus, float rain, float dt)
        {
            if (bus != _bus || (_glass != null && _drops == null)) Build(bus);
            if (_drops == null) return;
            bool wipe = rain > 0.05f;
            if (wipe) { _phase = Mathf.Repeat(_phase + dt / Period, 1f); _idle = 0f; }
            else if (_phase > 0f)                                   // finish the stroke and park
            {
                _phase += dt / Period;
                if (_phase >= 1f) _phase = 0f;
            }
            else _idle = Mathf.Min(1000f, _idle + dt);
            _amount = Mathf.MoveTowards(_amount, wipe ? Mathf.Clamp01(rain) : 0f, dt * (wipe ? 0.5f : 0.15f));

            float angle = Mathf.Lerp(Parked, Far, 0.5f - 0.5f * Mathf.Cos(_phase * Mathf.PI * 2f));
            var turn = Quaternion.Euler(0f, 0f, angle);
            _left.localRotation = turn; _right.localRotation = turn;

            _drops.enabled = _amount > 0.01f && _glass != null && _glass.enabled && _glass.gameObject.activeInHierarchy;
            if (!_drops.enabled) return;
            _material.SetMatrix("_WorldToBus", bus.worldToLocalMatrix);
            _material.SetVector("_BusForward", bus.forward);
            _material.SetFloat("_Phase", _phase);
            _material.SetFloat("_Idle", _idle);
            _material.SetFloat("_Amount", _amount);
            _material.SetFloat("_Fill", Mathf.Lerp(7f, 1.8f, rain));
        }

        void Build(Transform bus)
        {
            Dispose();
            _bus = bus;
            _glass = null;
            foreach (var r in bus.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name.StartsWith("glass_windscreen") && (_glass == null || r.name.EndsWith("LOD0"))) _glass = r;
                if (r.name.StartsWith("windscreen_wipers") && r.enabled) _modelWipers.Add(r);
            }
            var filter = _glass != null ? _glass.GetComponent<MeshFilter>() : null;
            var shader = Resources.Load<Shader>("TTFxDrops");
            if (filter == null || filter.sharedMesh == null || shader == null) { _glass = null; _modelWipers.Clear(); return; }

            // where the pane is in the bus's own frame
            var bounds = filter.sharedMesh.bounds;
            Vector3 min = Vector3.one * float.MaxValue, max = Vector3.one * float.MinValue;
            for (int i = 0; i < 8; i++)
            {
                var corner = bounds.center + Vector3.Scale(bounds.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1));
                var p = bus.InverseTransformPoint(_glass.transform.TransformPoint(corner));
                min = Vector3.Min(min, p); max = Vector3.Max(max, p);
            }
            float middle = (min.x + max.x) * 0.5f, half = (max.x - min.x) * 0.5f, y = min.y + 0.02f;
            float length = Mathf.Min(0.9f, Mathf.Min(0.85f * half, 0.75f * (max.y - min.y)));
            var a = new Vector2(middle + 0.8f * half, y);
            var b = new Vector2(middle - 0.05f * half, y);

            _material = new Material(shader);
            _material.SetVector("_Pivots", new Vector4(a.x, a.y, b.x, b.y));
            _material.SetVector("_Sweep", new Vector4(Parked * Mathf.Deg2Rad, Far * Mathf.Deg2Rad, Inner, length));
            _material.SetFloat("_Period", Period);

            var go = new GameObject("FxDrops", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(_glass.transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
            _drops = go.GetComponent<MeshRenderer>();
            var materials = new Material[filter.sharedMesh.subMeshCount];
            for (int i = 0; i < materials.Length; i++) materials[i] = _material;
            _drops.sharedMaterials = materials;
            _drops.shadowCastingMode = ShadowCastingMode.Off; _drops.receiveShadows = false;
            _drops.enabled = false;

            _arm = new Material(GraphicsSettings.currentRenderPipeline.defaultMaterial.shader) { color = new Color(0.04f, 0.04f, 0.045f) };
            _left = Wiper(bus, new Vector3(a.x, a.y, max.z + 0.025f), length);
            _right = Wiper(bus, new Vector3(b.x, b.y, max.z + 0.025f), length);
            foreach (var r in _modelWipers) r.enabled = false;
        }

        Transform Wiper(Transform bus, Vector3 at, float length)
        {
            var pivot = new GameObject("FxWiper").transform;
            pivot.SetParent(bus, false);
            pivot.localPosition = at;
            Bar(pivot, new Vector3(length * 0.5f, 0f, 0.012f), new Vector3(length, 0.012f, 0.012f));
            Bar(pivot, new Vector3((Inner + length) * 0.5f, 0f, -0.004f), new Vector3(length - Inner, 0.03f, 0.014f));
            return pivot;
        }

        void Bar(Transform parent, Vector3 at, Vector3 size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at; go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = _arm;
        }

        public void Dispose()
        {
            foreach (var r in _modelWipers) if (r != null) r.enabled = true;
            _modelWipers.Clear();
            if (_drops != null) Object.Destroy(_drops.gameObject);
            if (_left != null) Object.Destroy(_left.gameObject);
            if (_right != null) Object.Destroy(_right.gameObject);
            if (_material != null) Object.Destroy(_material);
            if (_arm != null) Object.Destroy(_arm);
            _drops = null; _left = _right = null; _bus = null;
        }
    }
}
