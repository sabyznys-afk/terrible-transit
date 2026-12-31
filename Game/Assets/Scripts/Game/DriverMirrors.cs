using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace TerribleTransit.Game
{
    /// <summary>
    /// The two outside mirrors as the seated driver sees them (DR-0026). Each shows what is behind its head. The heads themselves
    /// sit out beyond the front corners, where the corner pillars hide them from the seat, so the pictures hang as two small screens
    /// inside the cab in the same direction, as on a bus with camera mirrors. Nothing is drawn unless somebody sits at the wheel
    /// in first person, and then one mirror a frame, without shadows, 100 m far.
    /// </summary>
    public sealed class DriverMirrors : MonoBehaviour
    {
        public const float FarM = 100f, Fov = 50f;
        /// <summary>A screen's size for each metre it is from the eye, so that both look the same size from the seat.</summary>
        public const float WidthPerMetre = 0.1f, HeightPerMetre = 0.22f;
        public const int Width = 128, Height = 288;

        readonly Camera[] _cameras = new Camera[2];
        readonly RenderTexture[] _textures = new RenderTexture[2];
        readonly Material[] _materials = new Material[2];
        Material _frame;
        Mesh _quad;
        Transform _bus, _root;
        float _halfWidth, _halfLength, _floorY;
        int _turn;

        /// <summary>0 is the left mirror, 1 the right.</summary>
        public Camera CameraOf(int side) => _cameras[side];
        public Transform Root => _root;
        public bool Showing { get; private set; }

        public void Tick(Camera view, Transform bus, float halfWidth, float halfLength, float floorY, bool show)
        {
            if (show && (_root == null || bus != _bus || halfWidth != _halfWidth || halfLength != _halfLength || floorY != _floorY))
                Fit(view, bus, halfWidth, halfLength, floorY);
            Showing = show && _root != null;
            if (_root == null) return;
            _root.gameObject.SetActive(Showing);
            _turn ^= 1;
            for (int i = 0; i < 2; i++) _cameras[i].enabled = Showing && i == _turn;
        }

        // the city bus has its floor this high; a coach's raised floor lifts its mirrors, its seat and its screens with it
        const float CityFloorY = 0.38f;

        /// <summary>Where a mirror head is, in the bus's own frame: left of the windscreen's corner or right of it.</summary>
        public static Vector3 HeadAt(int side, float halfWidth, float halfLength, float floorY) =>
            new Vector3((side == 0 ? -1f : 1f) * (halfWidth + 0.25f), 2.14f + floorY - CityFloorY, halfLength + 0.26f);

        /// <summary>Where that head's picture hangs inside the cab: left on the corner lining, right above the windscreen's corner.
        /// Both checked by rays from the seated eye against all five bus models.</summary>
        public static Vector3 ScreenAt(int side, float halfWidth, float halfLength, float floorY) => side == 0
            ? new Vector3(-(halfWidth - 0.1f), floorY + 1.51f, halfLength - 0.43f)
            : new Vector3(halfWidth - 0.56f, floorY + 1.58f, halfLength - 0.12f);

        /// <summary>The seated driver's eye, as every bus layout places it.</summary>
        public static Vector3 EyeAt(float halfLength, float floorY) => new Vector3(-0.67f, floorY + 1.22f, halfLength - 1.2f);

        void Fit(Camera view, Transform bus, float halfWidth, float halfLength, float floorY)
        {
            Clear();
            _bus = bus; _halfWidth = halfWidth; _halfLength = halfLength; _floorY = floorY;
            _root = new GameObject("DriverMirrors").transform;
            _root.SetParent(bus, false);
            _quad = Quad();
            var shader = Shader.Find("Sprites/Default");
            _frame = new Material(shader) { color = new Color(0.05f, 0.05f, 0.06f, 1f) };
            for (int i = 0; i < 2; i++)
            {
                var at = HeadAt(i, halfWidth, halfLength, floorY);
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

                var screen = ScreenAt(i, halfWidth, halfLength, floorY);
                var from = screen - EyeAt(halfLength, floorY);
                var facing = Quaternion.LookRotation(from, Vector3.up);                  // the quads face -z: at the driver
                var size = new Vector3(WidthPerMetre * from.magnitude, HeightPerMetre * from.magnitude, 1f);
                _materials[i] = new Material(shader) { mainTexture = _textures[i] };
                _materials[i].renderQueue = _frame.renderQueue + 1;
                Plate("MirrorFrame" + i, _frame, screen + from.normalized * 0.004f, facing, size + new Vector3(0.016f, 0.016f, 0f));
                Plate("MirrorGlass" + i, _materials[i], screen, facing, size);
            }
        }

        void Plate(string name, Material material, Vector3 at, Quaternion facing, Vector3 size)
        {
            var plate = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            plate.transform.SetParent(_root, false);
            plate.transform.localPosition = at;
            plate.transform.localRotation = facing;
            plate.transform.localScale = size;
            plate.GetComponent<MeshFilter>().sharedMesh = _quad;
            var renderer = plate.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // seen from behind (from -z); the picture is flipped left to right, as a mirror shows it
        static Mesh Quad()
        {
            const float w = 0.5f, h = 0.5f;             // one unit wide and high, scaled per plate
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
            if (_frame != null) DestroyImmediate(_frame);
        }

        void OnDestroy() => Clear();
    }
}
