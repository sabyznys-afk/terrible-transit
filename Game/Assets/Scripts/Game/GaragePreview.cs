using TerribleTransit.WN;
using UnityEngine;
using UnityEngine.Rendering;

namespace TerribleTransit.Game
{
    /// <summary>
    /// F09 the garage's showroom picture: one bus model on a turntable far below the world, drawn by its own switched-off camera into a
    /// texture. It is drawn only when the page asks (another bus, angle or size), so a still page costs nothing and nothing moves by
    /// itself. The town's sun, fog, night and rain are set aside for that one picture and put back at once.
    /// </summary>
    sealed class GaragePreview : MonoBehaviour
    {
        const int Layer = 30;                                   // unused by the project; only the showroom camera draws it
        const float Fov = 22f, Pitch = 10f, TableShare = 1.02f;
        static readonly Vector3 Below = new Vector3(0f, -2000f, 0f);

        static readonly int Night = Shader.PropertyToID("_TT_Night"), Wetness = Shader.PropertyToID("_TT_Wetness"),
            Rain = Shader.PropertyToID("_TT_Rain"), AirNear = Shader.PropertyToID("_TT_AirNear");

        Camera _camera;
        Light _key, _fill;
        Transform _stage;
        GameObject _model, _table, _modelOf;
        Bounds _bounds;

        public RenderTexture Texture { get; private set; }

        /// <summary>False where nothing can be drawn (a run without a graphics device).</summary>
        public static bool Possible => SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;

        public static GaragePreview Create(Transform owner)
        {
            var go = new GameObject("GaragePreview");
            go.transform.SetParent(owner, false);
            go.transform.SetPositionAndRotation(Below, Quaternion.identity);
            var preview = go.AddComponent<GaragePreview>();
            preview.Build();
            return preview;
        }

        void Build()
        {
            _stage = new GameObject("Stage").transform;
            _stage.SetParent(transform, false);

            var eye = new GameObject("Camera");
            eye.transform.SetParent(transform, false);
            _camera = eye.AddComponent<Camera>();
            _camera.enabled = false;
            _camera.cullingMask = 1 << Layer;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.fieldOfView = Fov;
            _camera.nearClipPlane = 0.5f; _camera.farClipPlane = 300f;
            _camera.allowHDR = false;

            _key = Lamp("Key", new Vector3(38f, -145f, 0f), new Color(1f, 0.95f, 0.86f), 1.25f);
            _key.shadows = LightShadows.Soft; _key.shadowStrength = 0.7f;
            _fill = Lamp("Fill", new Vector3(20f, 70f, 0f), new Color(0.62f, 0.76f, 0.95f), 0.55f);
        }

        Light Lamp(string name, Vector3 euler, Color colour, float intensity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localRotation = Quaternion.Euler(euler);
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional; light.color = colour; light.intensity = intensity; light.shadows = LightShadows.None;
            light.enabled = false;
            return light;
        }

        /// <summary>Put this model on the turntable (null: an empty one).</summary>
        public void Use(GameObject prefab, Color table)
        {
            if (prefab == _modelOf && _model != null) return;
            if (_model != null) Destroy(_model);
            _model = null; _modelOf = prefab;
            if (prefab == null) return;
            _stage.gameObject.SetActive(true);
            _model = RouteScenery.Spawn(prefab, _stage.position, _stage.rotation, _stage);
            _model.name = "ShowroomBus";
            foreach (var part in _model.GetComponentsInChildren<Renderer>(true))
                if (part.name.StartsWith("roof_bag_")) part.enabled = false;
            _ = new BusDamageView(_model.transform);              // the damage models start hidden, as on the road
            foreach (var t in _model.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;

            bool any = false;
            foreach (var part in _model.GetComponentsInChildren<Renderer>(false))
            {
                if (!part.enabled) continue;
                if (!any) { _bounds = part.bounds; any = true; } else _bounds.Encapsulate(part.bounds);
            }
            if (!any) _bounds = new Bounds(_stage.position + Vector3.up * 1.6f, new Vector3(2.6f, 3.2f, 12f));

            if (_table == null)
            {
                _table = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                _table.name = "Turntable"; _table.layer = Layer;
                Destroy(_table.GetComponent<Collider>());
                _table.transform.SetParent(_stage, false);
                var block = new MaterialPropertyBlock();
                block.SetColor("_BaseColor", table); block.SetFloat("_Smoothness", 0.15f);
                _table.GetComponent<Renderer>().SetPropertyBlock(block);
            }
            float across = Mathf.Max(_bounds.size.x, _bounds.size.z) * TableShare;
            _table.transform.position = new Vector3(_bounds.center.x, _bounds.min.y - 0.11f, _bounds.center.z);
            _table.transform.localScale = new Vector3(across, 0.1f, across);
            _stage.gameObject.SetActive(false);
        }

        /// <summary>Draw the bus seen from <paramref name="yaw"/> degrees round it (0: from ahead) into a texture of this size.</summary>
        public void Draw(float yaw, int width, int height, Color wall, ToyboxWeather weather)
        {
            if (!Possible || _model == null) return;
            width = Mathf.Clamp(width, 64, 1600); height = Mathf.Clamp(height, 64, 900);
            if (Texture == null || Texture.width != width || Texture.height != height)
            {
                Free();
                Texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { name = "GaragePreview", antiAliasing = 4 };
                Texture.Create();
            }

            var look = Quaternion.Euler(Pitch, yaw + 180f, 0f);
            float tanV = Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad), tanH = tanV * width / height;
            var back = Quaternion.Inverse(look);
            Vector3 min = _bounds.min, max = _bounds.max, centre = _bounds.center;
            // the nearest camera that holds every point, moved sideways and up so that the picture is filled evenly
            float right = float.MinValue, left = float.MinValue, above = float.MinValue, below = float.MinValue;
            void Fit(Vector3 point)
            {
                var v = back * (point - centre);
                right = Mathf.Max(right, v.x - tanH * v.z); left = Mathf.Max(left, -v.x - tanH * v.z);
                above = Mathf.Max(above, v.y - tanV * v.z); below = Mathf.Max(below, -v.y - tanV * v.z);
            }
            for (int i = 0; i < 8; i++) Fit(new Vector3((i & 1) == 0 ? min.x : max.x, (i & 2) == 0 ? min.y : max.y, (i & 4) == 0 ? min.z : max.z));
            float radius = Mathf.Max(_bounds.size.x, _bounds.size.z) * TableShare * 0.5f;
            for (int i = 0; i < 16; i++)          // the turntable's rim stays in the picture too
                Fit(new Vector3(centre.x + radius * Mathf.Cos(i * Mathf.PI / 8f), min.y - 0.2f, centre.z + radius * Mathf.Sin(i * Mathf.PI / 8f)));
            float far = Mathf.Max(1f, (right + left) / (2f * tanH), (above + below) / (2f * tanV)) * 1.04f;
            _camera.transform.SetPositionAndRotation(centre + look * new Vector3((right - left) / 2f, (above - below) / 2f, -far), look);
            _camera.backgroundColor = wall;
            _camera.aspect = (float)width / height;

            // set the town aside: its sun, haze, night and rain must not colour the showroom
            var suns = FindObjectsByType<Light>(FindObjectsSortMode.None);
            var off = new bool[suns.Length];
            for (int i = 0; i < suns.Length; i++)
                if (suns[i] != _key && suns[i] != _fill && suns[i].type == LightType.Directional && suns[i].enabled) { suns[i].enabled = false; off[i] = true; }
            var sun = RenderSettings.sun; bool fog = RenderSettings.fog; var ambient = RenderSettings.ambientProbe;
            float night = Shader.GetGlobalFloat(Night), wet = Shader.GetGlobalFloat(Wetness), rain = Shader.GetGlobalFloat(Rain);
            Vector4 air = Shader.GetGlobalVector(AirNear);
            bool shafts = weather != null && weather.SunShafts;
            var soft = new SphericalHarmonicsL2();
            soft.AddAmbientLight(new Color(0.34f, 0.38f, 0.44f));
            try
            {
                if (weather != null) weather.SunShafts = false;
                RenderSettings.sun = _key; RenderSettings.fog = false; RenderSettings.ambientProbe = soft;
                Shader.SetGlobalFloat(Night, 0f); Shader.SetGlobalFloat(Wetness, 0f); Shader.SetGlobalFloat(Rain, 0f);
                Shader.SetGlobalVector(AirNear, Vector4.zero);
                _key.enabled = _fill.enabled = true;
                _stage.gameObject.SetActive(true);

                var request = new RenderPipeline.StandardRequest();
                if (RenderPipeline.SupportsRenderRequest(_camera, request))
                {
                    request.destination = Texture;
                    RenderPipeline.SubmitRenderRequest(_camera, request);
                }
                else { _camera.targetTexture = Texture; _camera.Render(); _camera.targetTexture = null; }
            }
            finally
            {
                _stage.gameObject.SetActive(false);
                _key.enabled = _fill.enabled = false;
                for (int i = 0; i < suns.Length; i++) if (off[i] && suns[i] != null) suns[i].enabled = true;
                RenderSettings.sun = sun; RenderSettings.fog = fog; RenderSettings.ambientProbe = ambient;
                Shader.SetGlobalFloat(Night, night); Shader.SetGlobalFloat(Wetness, wet); Shader.SetGlobalFloat(Rain, rain);
                Shader.SetGlobalVector(AirNear, air);
                if (weather != null) weather.SunShafts = shafts;
            }
        }

        /// <summary>Gone for good: the camera, the model and the texture.</summary>
        public void Release()
        {
            Free();
            if (this == null) return;
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        void Free()
        {
            if (Texture == null) return;
            Texture.Release(); Destroy(Texture); Texture = null;
        }

        void OnDestroy() => Free();
    }
}
