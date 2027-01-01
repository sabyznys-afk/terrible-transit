using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace TerribleTransit.Game
{
    /// <summary>
    /// The two outside mirrors as the seated driver sees them (DR-0026). Each shows what is behind its head. The heads themselves
    /// sit out beyond the front corners, where the corner pillars hide them from the seat, so the pictures hang as two small screens
    /// inside the cab in the same direction, as on a bus with camera mirrors. Nothing is drawn unless somebody sits at the wheel
    /// in first person, and then one mirror a frame (every other frame on the Medium quality level and below), without shadows, 100 m far.
    /// </summary>
    public sealed class DriverMirrors : MonoBehaviour
    {
        public const float FarM = 100f, Fov = 50f;
        /// <summary>A screen's size for each metre it is from the eye, so that both look the same size from the seat.</summary>
        public const float WidthPerMetre = 0.1f, HeightPerMetre = 0.22f;
        public const int Width = 128, Height = 288;
        /// <summary>Quality levels up to this one (Very Low, Low, Medium) redraw the mirrors at half the rate.</summary>
        public const int HalfRateUpToQuality = 2;
        /// <summary>The screens stay but nothing is redrawn: the performance probe measures what the mirrors cost.</summary>
        public bool Suppressed { get; set; }
        int _frame2;
        /// <summary>The knock level of a mirror that is gone: its screen is dark.</summary>
        public const int TornOff = 4;

        readonly Camera[] _cameras = new Camera[2];
        readonly RenderTexture[] _textures = new RenderTexture[2];
        readonly Material[] _materials = new Material[2];
        readonly Transform[] _glass = new Transform[2];
        readonly GameObject[] _cracks = new GameObject[2];
        readonly Mesh[] _crackMeshes = new Mesh[2];
        readonly int[] _knock = new int[2];
        Material _crackMaterial;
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
            bool rest = QualitySettings.GetQualityLevel() <= HalfRateUpToQuality && (++_frame2 & 1) == 0;
            if (!rest) _turn ^= 1;
            for (int i = 0; i < 2; i++) _cameras[i].enabled = Showing && !Suppressed && !rest && i == _turn && _knock[i] < 3;
        }

        /// <summary>A mirror that was struck: swung about its arm, cracked (level 2), or broken and dark (level 3).</summary>
        public void Knock(int side, int level, Vector3 pivot, Quaternion turn)
        {
            if (_root == null || level == _knock[side]) return;
            _knock[side] = level;
            // the head on its arm swings, so the picture shows the road from where it now hangs; the plate before the driver stays
            var at = HeadAt(side, _halfWidth, _halfLength, _floorY);
            _cameras[side].transform.localPosition = pivot + turn * (at - pivot);
            _cameras[side].transform.localRotation = turn * Quaternion.Euler(4f, 180f + (side == 0 ? 8f : -8f), 0f);
            _materials[side].color = level >= TornOff ? Color.black : level >= 3 ? new Color(0.18f, 0.19f, 0.22f) : Color.white;
            if (_cracks[side] != null) { DestroyImmediate(_cracks[side]); DestroyImmediate(_crackMeshes[side]); }
            if (level < 2 || level >= TornOff) return;
            if (_crackMaterial == null) _crackMaterial = new Material(Shader.Find("Sprites/Default"));
            var crack = new GameObject("MirrorCrack" + side, typeof(MeshFilter), typeof(MeshRenderer));
            crack.transform.SetParent(_glass[side], false);
            _crackMeshes[side] = CrackMesh(level >= 3 ? 11 : 7);
            crack.GetComponent<MeshFilter>().sharedMesh = _crackMeshes[side];
            var renderer = crack.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = _crackMaterial; renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _crackMaterial.renderQueue = _materials[side].renderQueue + 1;      // over the glass
            _cracks[side] = crack;
        }

        // rays from the point struck, just on the driver's side of the glass
        static Mesh CrackMesh(int rays)
        {
            var points = new System.Collections.Generic.List<Vector3>();
            var order = new System.Collections.Generic.List<int>();
            var from = new Vector2(0.1f, 0.15f);
            for (int i = 0; i < rays; i++)
            {
                float a = 2f * Mathf.PI * (i + 0.35f * Mathf.Sin(i * 2.7f)) / rays;
                var to = new Vector2(Mathf.Clamp(from.x + Mathf.Cos(a) * 0.8f, -0.5f, 0.5f), Mathf.Clamp(from.y + Mathf.Sin(a) * 0.5f, -0.5f, 0.5f));
                var side = new Vector2(-(to.y - from.y), to.x - from.x).normalized * 0.008f;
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
                _glass[i] = Plate("MirrorGlass" + i, _materials[i], screen, facing, size); _knock[i] = 0;
            }
        }

        Transform Plate(string name, Material material, Vector3 at, Quaternion facing, Vector3 size)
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
            return plate.transform;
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
                if (_crackMeshes[i] != null) DestroyImmediate(_crackMeshes[i]);
                _cracks[i] = null; _crackMeshes[i] = null; _glass[i] = null; _knock[i] = 0;
            }
            if (_crackMaterial != null) DestroyImmediate(_crackMaterial);
            if (_quad != null) DestroyImmediate(_quad);
            if (_frame != null) DestroyImmediate(_frame);
        }

        void OnDestroy() => Clear();
    }
}
