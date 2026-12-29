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
            for (int i = 0; i < 2; i++) _cameras[i].enabled = Showing && i == _turn;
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
            }
            if (_quad != null) DestroyImmediate(_quad);
        }

        void OnDestroy() => Clear();
    }
}
