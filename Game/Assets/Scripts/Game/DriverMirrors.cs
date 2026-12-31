using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace TerribleTransit.Game
{
    /// <summary>
    /// The two outside mirrors as the seated driver sees them (DR-0026). Each head shows what is behind it. Nothing is drawn
    /// unless somebody sits at the wheel in first person, and then one mirror a frame, without shadows, 100 m far.
    /// </summary>
    public sealed class DriverMirrors : MonoBehaviour
    {
        public const float FarM = 100f, Fov = 50f, GlassWidth = 0.15f, GlassHeight = 0.34f;
        public const int Width = 128, Height = 288;

        readonly Camera[] _cameras = new Camera[2];
        readonly RenderTexture[] _textures = new RenderTexture[2];
        readonly Material[] _materials = new Material[2];
        readonly Transform[] _glass = new Transform[2];
        readonly GameObject[] _cracks = new GameObject[2];
        readonly Mesh[] _crackMeshes = new Mesh[2];
        readonly int[] _knock = new int[2];
        Material _crackMaterial;
        Mesh _quad;
        Transform _bus, _root;
        float _halfWidth, _halfLength;
        int _turn;

        /// <summary>0 is the left mirror, 1 the right.</summary>
        public Camera CameraOf(int side) => _cameras[side];
        public Transform Root => _root;
        public bool Showing { get; private set; }

        public void Tick(Camera view, Transform bus, float halfWidth, float halfLength, bool show)
        {
            if (show && (_root == null || bus != _bus || halfWidth != _halfWidth || halfLength != _halfLength)) Fit(view, bus, halfWidth, halfLength);
            Showing = show && _root != null;
            if (_root == null) return;
            _root.gameObject.SetActive(Showing);
            _turn ^= 1;
            for (int i = 0; i < 2; i++) _cameras[i].enabled = Showing && i == _turn && _knock[i] < 3;
        }

        /// <summary>A mirror that was struck: swung about its arm, cracked (level 2), or broken and dark (level 3).</summary>
        public void Knock(int side, int level, Vector3 pivot, Quaternion turn)
        {
            if (_root == null || level == _knock[side]) return;
            _knock[side] = level;
            var at = GlassAt(side, _halfWidth, _halfLength);
            var place = pivot + turn * (at - pivot);
            _glass[side].localPosition = place;
            _glass[side].localRotation = turn * Quaternion.LookRotation(Vector3.forward);
            _cameras[side].transform.localPosition = place;
            _cameras[side].transform.localRotation = turn * Quaternion.Euler(4f, 180f + (side == 0 ? 8f : -8f), 0f);
            _materials[side].color = level >= 3 ? new Color(0.18f, 0.19f, 0.22f) : Color.white;
            if (_cracks[side] != null) { DestroyImmediate(_cracks[side]); DestroyImmediate(_crackMeshes[side]); }
            if (level < 2) return;
            if (_crackMaterial == null) _crackMaterial = new Material(Shader.Find("Sprites/Default"));
            var crack = new GameObject("MirrorCrack" + side, typeof(MeshFilter), typeof(MeshRenderer));
            crack.transform.SetParent(_glass[side], false);
            _crackMeshes[side] = CrackMesh(level >= 3 ? 11 : 7);
            crack.GetComponent<MeshFilter>().sharedMesh = _crackMeshes[side];
            var renderer = crack.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = _crackMaterial; renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.sortingOrder = 1;                                  // over the glass
            _cracks[side] = crack;
        }

        // rays from the point struck, just on the driver's side of the glass
        static Mesh CrackMesh(int rays)
        {
            var points = new System.Collections.Generic.List<Vector3>();
            var order = new System.Collections.Generic.List<int>();
            var from = new Vector2(0.015f, 0.05f);
            for (int i = 0; i < rays; i++)
            {
                float a = 2f * Mathf.PI * (i + 0.35f * Mathf.Sin(i * 2.7f)) / rays;
                var to = new Vector2(Mathf.Clamp(from.x + Mathf.Cos(a) * 0.16f, -GlassWidth * 0.5f, GlassWidth * 0.5f),
                    Mathf.Clamp(from.y + Mathf.Sin(a) * 0.16f, -GlassHeight * 0.5f, GlassHeight * 0.5f));
                var side = new Vector2(-(to.y - from.y), to.x - from.x).normalized * 0.0014f;
                int n = points.Count;
                points.Add(new Vector3(from.x - side.x, from.y - side.y, -0.004f));
                points.Add(new Vector3(from.x + side.x, from.y + side.y, -0.004f));
                points.Add(new Vector3(to.x, to.y, -0.004f));
                order.Add(n); order.Add(n + 1); order.Add(n + 2);
            }
            var mesh = new Mesh { name = "MirrorCrack" };
            mesh.SetVertices(points); mesh.SetTriangles(order, 0);
            var white = new Color[points.Count]; for (int i = 0; i < white.Length; i++) white[i] = Color.white;
            mesh.colors = white;
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Where the glass of a mirror is, in the bus's own frame: left of the windscreen's corner or right of it.</summary>
        public static Vector3 GlassAt(int side, float halfWidth, float halfLength) =>
            new Vector3((side == 0 ? -1f : 1f) * (halfWidth + 0.25f), 2.14f, halfLength + 0.26f);

        void Fit(Camera view, Transform bus, float halfWidth, float halfLength)
        {
            Clear();
            _bus = bus; _halfWidth = halfWidth; _halfLength = halfLength;
            _root = new GameObject("DriverMirrors").transform;
            _root.SetParent(bus, false);
            _quad = Quad();
            var shader = Shader.Find("Sprites/Default");
            for (int i = 0; i < 2; i++)
            {
                var at = GlassAt(i, halfWidth, halfLength);
                _textures[i] = new RenderTexture(Width, Height, 16) { name = "Mirror" + i };
                var camera = new GameObject("MirrorCamera" + i, typeof(Camera)).GetComponent<Camera>();
                camera.transform.SetParent(_root, false);
                camera.transform.localPosition = at;
                camera.transform.localRotation = Quaternion.Euler(4f, 180f + (i == 0 ? 8f : -8f), 0f);      // back, and a little out
                camera.CopyFrom(view);
                camera.transform.localPosition = at;
                camera.transform.localRotation = Quaternion.Euler(4f, 180f + (i == 0 ? 8f : -8f), 0f);
                camera.targetTexture = _textures[i];
                camera.fieldOfView = Fov; camera.nearClipPlane = 0.3f; camera.farClipPlane = FarM;
                camera.depth = view.depth - 1f;
                camera.enabled = false;
                var data = camera.GetUniversalAdditionalCameraData();
                data.renderShadows = false; data.renderPostProcessing = false;
                _cameras[i] = camera;

                var glass = new GameObject("MirrorGlass" + i, typeof(MeshFilter), typeof(MeshRenderer));
                glass.transform.SetParent(_root, false);
                glass.transform.localPosition = at;
                glass.transform.localRotation = Quaternion.LookRotation(Vector3.forward);      // the quad faces backwards, at the driver
                glass.GetComponent<MeshFilter>().sharedMesh = _quad;
                _materials[i] = new Material(shader) { mainTexture = _textures[i] };
                _glass[i] = glass.transform; _knock[i] = 0;
                var renderer = glass.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = _materials[i];
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        // seen from behind (from -z); the picture is flipped left to right, as a mirror shows it
        static Mesh Quad()
        {
            float w = GlassWidth * 0.5f, h = GlassHeight * 0.5f;
            var mesh = new Mesh { name = "MirrorGlass" };
            mesh.vertices = new[] { new Vector3(-w, -h, 0f), new Vector3(-w, h, 0f), new Vector3(w, h, 0f), new Vector3(w, -h, 0f) };
            mesh.uv = new[] { new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0f) };
            mesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateBounds();
            return mesh;
        }

        void Clear()
        {
            if (_root != null) DestroyImmediate(_root.gameObject);
            _root = null;
            for (int i = 0; i < 2; i++)
            {
                _cameras[i] = null;
                if (_textures[i] != null) { _textures[i].Release(); DestroyImmediate(_textures[i]); }
                if (_materials[i] != null) DestroyImmediate(_materials[i]);
                _textures[i] = null; _materials[i] = null;
                if (_crackMeshes[i] != null) DestroyImmediate(_crackMeshes[i]);
                _cracks[i] = null; _crackMeshes[i] = null; _glass[i] = null; _knock[i] = 0;
            }
            if (_crackMaterial != null) DestroyImmediate(_crackMaterial);
            if (_quad != null) DestroyImmediate(_quad);
        }

        void OnDestroy() => Clear();
    }
}
