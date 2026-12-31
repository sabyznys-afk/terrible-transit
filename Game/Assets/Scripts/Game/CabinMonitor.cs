using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace TerribleTransit.Game
{
    /// <summary>
    /// A small cabin-camera screen over the windscreen, as city buses have. The driver sits with their back to the passengers, so
    /// without it a fall behind them is never seen. Dark and not drawn until somebody is on the floor; it goes out a moment after
    /// they are up. Only for the player at the wheel in first person, so it costs nothing otherwise.
    /// </summary>
    public sealed class CabinMonitor : MonoBehaviour
    {
        public const float Width = 0.3f, Height = 0.19f, Linger = 1.5f, Fov = 62f;
        public const int PixelsWide = 320, PixelsHigh = 200;
        /// <summary>Where the screen hangs (bus-local): above the windscreen, right of the driver's line of sight.</summary>
        public static readonly Vector3 At = new Vector3(-0.1f, 1.98f, 6.78f);
        /// <summary>The seated driver's eye, which the screen faces.</summary>
        static readonly Vector3 Eye = new Vector3(-0.68f, 1.6f, 5.91f);

        Camera _camera; RenderTexture _texture; Material _picture, _frame; Mesh _quad; Transform _root, _bus; Vector3 _subject; float _left;

        public bool Showing { get; private set; }
        public Camera Camera => _camera;

        /// <summary>One frame. <paramref name="down"/> is the pelvis of somebody on the floor (bus-local), or null.</summary>
        public void Tick(Camera view, Transform bus, TerribleTransit.Crew.CrewLayout layout, Vector3? down, bool atWheel, float dt)
        {
            if (down.HasValue) { _subject = down.Value; _left = Linger; }
            else _left -= dt;
            bool show = atWheel && _left > 0f;
            if (show && (_root == null || bus != _bus)) Fit(view, bus);
            Showing = show && _root != null;
            if (!show && _warm > 0 && _camera != null)
            {
                _warm--;
                _root.gameObject.SetActive(false);          // the camera draws into its texture; nothing is shown
                _camera.enabled = _warm > 0;
                if (_warm > 0) Aim(layout);
                return;
            }
            if (_root == null) return;
            if (_root.gameObject.activeSelf != Showing) _root.gameObject.SetActive(Showing);
            if (_camera != null) _camera.enabled = Showing;
            if (!Showing) return;
            Aim(layout);
        }

        int _warm;

        /// <summary>
        /// Makes the screen ahead of time and has its camera draw the cabin once, unseen. Its texture has no multisampling, unlike
        /// the game view, so the first picture compiles pipeline states: better on a quiet frame than on the frame of a fall.
        /// </summary>
        public void Prewarm(Camera view, Transform bus, TerribleTransit.Crew.CrewLayout layout)
        {
            if (_root != null && bus == _bus) return;
            Fit(view, bus);
            _subject = new Vector3(0f, layout.floorY, 0f);
            _root.gameObject.SetActive(false);
            _camera.transform.localPosition = Vector3.zero;
            Aim(layout);
            _warm = 3;
            _camera.enabled = true;
        }

        void Aim(TerribleTransit.Crew.CrewLayout layout)
        {
            // from up the aisle in front of them, or behind when they lie right at the front
            float z = _subject.z + 2.1f <= layout.halfLength - 1.9f ? _subject.z + 2.1f : _subject.z - 2.1f;
            var from = new Vector3(0f, layout.floorY + 1.95f, Mathf.Clamp(z, -layout.halfLength + 0.3f, layout.halfLength - 0.3f));
            var at = new Vector3(_subject.x * 0.7f, layout.floorY + 0.35f, _subject.z);
            _camera.transform.localPosition = from;
            _camera.transform.localRotation = Quaternion.LookRotation(at - from, Vector3.up);
        }

        void Fit(Camera view, Transform bus)
        {
            Clear();
            _bus = bus;
            _root = new GameObject("CabinMonitor").transform;
            _root.SetParent(bus, false);
            _root.localPosition = At;
            _root.localRotation = Quaternion.LookRotation(At - Eye, Vector3.up);       // the quads face -z: at the driver
            _texture = new RenderTexture(PixelsWide, PixelsHigh, 16) { name = "CabinMonitor" };
            var camera = new GameObject("CabinMonitorCamera", typeof(Camera)).GetComponent<Camera>();
            camera.CopyFrom(view);
            camera.transform.SetParent(bus, false);
            camera.targetTexture = _texture; camera.fieldOfView = Fov; camera.nearClipPlane = 0.1f; camera.farClipPlane = 60f;
            camera.depth = view.depth - 1f; camera.enabled = false;
            var data = camera.GetUniversalAdditionalCameraData();
            data.renderShadows = false; data.renderPostProcessing = false;
            _camera = camera;
            _quad = Quad();
            var shader = Shader.Find("Sprites/Default");
            _frame = new Material(shader) { color = new Color(0.05f, 0.05f, 0.06f, 1f) };
            _picture = new Material(shader) { mainTexture = _texture };
            _picture.renderQueue = _frame.renderQueue + 1;
            Plate("Frame", _frame, new Vector3(0f, 0f, 0.004f), new Vector3(Width + 0.03f, Height + 0.03f, 1f));
            Plate("Picture", _picture, Vector3.zero, new Vector3(Width, Height, 1f));
        }

        void Plate(string name, Material material, Vector3 at, Vector3 size)
        {
            var g = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            g.transform.SetParent(_root, false); g.transform.localPosition = at; g.transform.localScale = size;
            g.GetComponent<MeshFilter>().sharedMesh = _quad;
            var r = g.GetComponent<MeshRenderer>(); r.sharedMaterial = material; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // one unit wide and high, seen from -z
        static Mesh Quad()
        {
            var mesh = new Mesh { name = "CabinMonitor" };
            mesh.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(0.5f, -0.5f, 0f) };
            mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) };
            mesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateBounds();
            return mesh;
        }

        void Clear()
        {
            if (_root != null) DestroyImmediate(_root.gameObject);
            if (_camera != null) DestroyImmediate(_camera.gameObject);
            if (_texture != null) { _texture.Release(); DestroyImmediate(_texture); }
            if (_picture != null) DestroyImmediate(_picture);
            if (_frame != null) DestroyImmediate(_frame);
            if (_quad != null) DestroyImmediate(_quad);
            _root = null; _camera = null; _texture = null;
        }

        void OnDestroy() => Clear();
    }
}
