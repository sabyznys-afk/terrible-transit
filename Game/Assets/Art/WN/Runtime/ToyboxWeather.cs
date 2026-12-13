using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TerribleTransit.WN
{
    /// <summary>One weather look. All values are art choices, tuned by eye in the showcase.</summary>
    [Serializable]
    public sealed class WeatherPreset
    {
        public string Name;
        public Vector2 SunAngle;                 // elevation, heading (degrees)
        public Color SunColour; public float SunIntensity, ShadowStrength;
        public Color AmbientSky, AmbientEquator, AmbientGround;
        public Color Zenith, Horizon, CloudColour; public float Clouds, SunDisc;
        public Color Fog; public float FogStart, FogEnd;
        public float Wetness, Puddles, Rain;
        public float Exposure, Saturation, Contrast, Temperature, Bloom;

        static Color C(int hex) => new Color32((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex, 255);

        public static WeatherPreset[] Defaults() => new[]
        {
            new WeatherPreset { Name = "sunny", SunAngle = new Vector2(44f, 40f), SunColour = C(0xFFE9C8), SunIntensity = 1.25f, ShadowStrength = 0.82f,
                AmbientSky = C(0x9FB8DC), AmbientEquator = C(0x8E9096), AmbientGround = C(0x6E5F50),
                Zenith = C(0x4F8BD8), Horizon = C(0xC6E0F2), CloudColour = C(0xFFF8EE), Clouds = 0.32f, SunDisc = 1f,
                Fog = C(0xC4DAEC), FogStart = 240f, FogEnd = 1650f,
                Exposure = 0f, Saturation = 8f, Contrast = 8f, Temperature = 4f, Bloom = 0.35f },
            new WeatherPreset { Name = "overcast", SunAngle = new Vector2(58f, 25f), SunColour = C(0xDCE3EC), SunIntensity = 0.45f, ShadowStrength = 0.4f,
                AmbientSky = C(0xC2CCD8), AmbientEquator = C(0xA4A9AF), AmbientGround = C(0x77726C),
                Zenith = C(0x8C9BAE), Horizon = C(0xC3CBD3), CloudColour = C(0xD6DBE0), Clouds = 0.95f, SunDisc = 0f,
                Fog = C(0xB9C3CD), FogStart = 180f, FogEnd = 1200f,
                Exposure = 0f, Saturation = -4f, Contrast = 0f, Temperature = -8f, Bloom = 0.35f },
            new WeatherPreset { Name = "rain", SunAngle = new Vector2(50f, 30f), SunColour = C(0xBFD0E4), SunIntensity = 0.4f, ShadowStrength = 0.35f,
                AmbientSky = C(0x99A8BC), AmbientEquator = C(0x858B94), AmbientGround = C(0x5A585A),
                Zenith = C(0x586577), Horizon = C(0x939EAA), CloudColour = C(0x8D97A4), Clouds = 1f, SunDisc = 0f,
                Fog = C(0x8F9BA8), FogStart = 100f, FogEnd = 700f,
                Wetness = 1f, Puddles = 0.75f, Rain = 1f,
                Exposure = 0.1f, Saturation = 0f, Contrast = 6f, Temperature = -10f, Bloom = 0.6f },
            new WeatherPreset { Name = "fog", SunAngle = new Vector2(30f, 35f), SunColour = C(0xF4EBDD), SunIntensity = 0.6f, ShadowStrength = 0.45f,
                AmbientSky = C(0xBCC6D0), AmbientEquator = C(0xAAADB0), AmbientGround = C(0x7A736A),
                Zenith = C(0xB4C0CB), Horizon = C(0xCDD3D8), CloudColour = C(0xDADDE0), Clouds = 0.8f, SunDisc = 0.25f,
                Fog = C(0xC9CFD4), FogStart = 12f, FogEnd = 140f, Wetness = 0.25f,
                Exposure = -0.05f, Saturation = -8f, Contrast = -4f, Temperature = 0f, Bloom = 0.45f },
            new WeatherPreset { Name = "golden_hour", SunAngle = new Vector2(18f, 55f), SunColour = C(0xFFB36B), SunIntensity = 1.3f, ShadowStrength = 0.8f,
                AmbientSky = C(0x8F93C0), AmbientEquator = C(0xA0806E), AmbientGround = C(0x5C4A45),
                Zenith = C(0x5C6FB4), Horizon = C(0xF5B98A), CloudColour = C(0xFFCFA8), Clouds = 0.4f, SunDisc = 1f,
                Fog = C(0xD9A98E), FogStart = 200f, FogEnd = 1500f,
                Exposure = 0.05f, Saturation = 10f, Contrast = 8f, Temperature = 14f, Bloom = 0.6f },
        };
    }

    /// <summary>
    /// Applies a weather preset to the light, sky, fog, the Toybox shaders' wetness globals, the rain effects, the post
    /// volume and the reflection probe. Keys 1-5 switch in a running player. Presentation only: it changes no gameplay.
    /// </summary>
    public sealed class ToyboxWeather : MonoBehaviour
    {
        public WeatherPreset[] Presets = WeatherPreset.Defaults();
        public int Current;
        public Light Sun;
        public Material Sky, RainMaterial, SplashMaterial;
        public ReflectionProbe Probe;
        public Volume Post;
        public float GroundHeight;
        /// <summary>Unit cubes whose insides stay dry.</summary>
        public Transform[] Shelters = new Transform[0];
        /// <summary>Where tyres throw water.</summary>
        public Transform[] SprayPoints = new Transform[0];
        /// <summary>Speed of the vehicle that owns the spray points (m/s).</summary>
        public float SpraySpeed;

        [SerializeField] ParticleSystem _rain, _splash;
        [SerializeField] ParticleSystem[] _spray = new ParticleSystem[0];
        readonly Matrix4x4[] _shelter = new Matrix4x4[8];

        public string CurrentName => Presets[Current].Name;

        public void Apply(string name)
        {
            var i = Array.FindIndex(Presets, p => p.Name == name);
            if (i < 0) throw new ArgumentException("no weather preset named " + name);
            Apply(i);
        }

        public void Apply(int index)
        {
            Current = Mathf.Clamp(index, 0, Presets.Length - 1);
            var p = Presets[Current];
            var toSun = Quaternion.Euler(p.SunAngle.x, p.SunAngle.y, 0f) * Vector3.back;
            if (Sun != null)
            {
                Sun.transform.rotation = Quaternion.LookRotation(-toSun);
                Sun.color = p.SunColour; Sun.intensity = p.SunIntensity; Sun.shadowStrength = p.ShadowStrength;
                Sun.shadows = LightShadows.Soft;
                RenderSettings.sun = Sun;
            }
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = p.AmbientSky;
            RenderSettings.ambientEquatorColor = p.AmbientEquator;
            RenderSettings.ambientGroundColor = p.AmbientGround;
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = p.Fog; RenderSettings.fogStartDistance = p.FogStart; RenderSettings.fogEndDistance = p.FogEnd;
            if (Sky != null)
            {
                Sky.SetColor("_Zenith", p.Zenith); Sky.SetColor("_Horizon", p.Horizon); Sky.SetColor("_Ground", p.Fog);
                Sky.SetColor("_CloudColour", p.CloudColour); Sky.SetFloat("_Clouds", p.Clouds);
                Sky.SetColor("_SunColour", p.SunColour); Sky.SetFloat("_SunDisc", p.SunDisc); Sky.SetVector("_SunDirection", toSun);
                RenderSettings.skybox = Sky;
            }
            PushGlobals();
            ApplyPost(p);
            SetEmission(_rain, 2600f * p.Rain);
            SetEmission(_splash, 420f * p.Rain);
            foreach (var spray in _spray) SetEmission(spray, p.Wetness > 0.5f ? Mathf.Clamp01(SpraySpeed / 10f) * 90f : 0f);
            if (Probe != null) Probe.RenderProbe();
        }

        public void PushGlobals()
        {
            var p = Presets[Current];
            Shader.SetGlobalFloat("_TT_Wetness", p.Wetness);
            Shader.SetGlobalFloat("_TT_Puddles", p.Puddles);
            Shader.SetGlobalFloat("_TT_Rain", p.Rain);
            var count = 0;
            foreach (var shelter in Shelters)
                if (shelter != null && count < _shelter.Length) _shelter[count++] = shelter.worldToLocalMatrix;
            Shader.SetGlobalMatrixArray("_TT_Shelter", _shelter);
            Shader.SetGlobalFloat("_TT_ShelterCount", count);
        }

        void ApplyPost(WeatherPreset p)
        {
            if (Post == null) return;
            var profile = Application.isPlaying ? Post.profile : Post.sharedProfile;
            if (profile == null) return;
            if (profile.TryGet(out ColorAdjustments grade))
            {
                grade.postExposure.Override(p.Exposure); grade.saturation.Override(p.Saturation); grade.contrast.Override(p.Contrast);
            }
            if (profile.TryGet(out WhiteBalance balance)) balance.temperature.Override(p.Temperature);
            if (profile.TryGet(out Bloom bloom)) bloom.intensity.Override(p.Bloom);
        }

        static void SetEmission(ParticleSystem system, float rate)
        {
            if (system == null) return;
            var emission = system.emission;
            emission.rateOverTime = rate;
            if (rate <= 0f) system.Clear();
        }

        void OnEnable() => Apply(Current);

        void OnDisable()
        {
            Shader.SetGlobalFloat("_TT_Wetness", 0f);
            Shader.SetGlobalFloat("_TT_Puddles", 0f);
            Shader.SetGlobalFloat("_TT_Rain", 0f);
            Shader.SetGlobalFloat("_TT_ShelterCount", 0f);
        }

        void LateUpdate()
        {
            PushGlobals();                                  // shelters move with the bus
            FollowCamera(Camera.main);
        }

        /// <summary>Keeps the falling rain around the viewer.</summary>
        public void FollowCamera(Camera camera)
        {
            if (camera == null) return;
            var at = camera.transform.position;
            var ahead = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized * 9f;
            if (_rain != null) _rain.transform.position = new Vector3(at.x, at.y + 9f, at.z) + ahead;
            if (_splash != null) _splash.transform.position = new Vector3(at.x, GroundHeight + 0.03f, at.z) + ahead;
        }

        /// <summary>Fills the air for a still picture, where no frames have passed.</summary>
        public void Prewarm(Camera camera)
        {
            FollowCamera(camera);
            foreach (var system in new[] { _rain, _splash })
                if (system != null) { system.Simulate(2f, true, true); system.Pause(); }
            foreach (var system in _spray)
                if (system != null) { system.Simulate(1f, true, true); system.Pause(); }
        }

        void OnGUI()
        {
            var e = Event.current;
            if (e.type != EventType.KeyDown) return;
            var i = e.keyCode - KeyCode.Alpha1;
            if (i >= 0 && i < Presets.Length) Apply(i);
        }

        /// <summary>Creates the particle systems (called once when a scene is built).</summary>
        public void BuildEffects()
        {
            _rain = Particles("Rain", RainMaterial, 0.9f, 0.035f, 2200, new Color(1f, 1f, 1f, 1f));
            var main = _rain.main; main.startSpeed = 0f;
            var shape = _rain.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(30f, 1f, 30f);
            var fall = _rain.velocityOverLifetime; fall.enabled = true; fall.space = ParticleSystemSimulationSpace.World;
            fall.x = 0.8f; fall.y = -15f; fall.z = 0.4f;
            var renderer = _rain.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch; renderer.lengthScale = 14f; renderer.velocityScale = 0f;

            _splash = Particles("Splashes", SplashMaterial, 0.28f, 0.13f, 400, new Color(1f, 1f, 1f, 0.8f));
            var ground = _splash.shape; ground.shapeType = ParticleSystemShapeType.Box; ground.scale = new Vector3(24f, 0.01f, 24f);
            var still = _splash.main; still.startSpeed = 0f;
            var grow = _splash.sizeOverLifetime; grow.enabled = true; grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.25f, 1f, 1f));
            _splash.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;

            _spray = new ParticleSystem[SprayPoints.Length];
            for (var i = 0; i < SprayPoints.Length; i++)
            {
                var s = Particles("Spray", RainMaterial, 0.5f, 0.16f, 80, new Color(1f, 1f, 1f, 0.45f));
                s.transform.SetParent(SprayPoints[i], false);
                var start = s.main; start.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 4f); start.gravityModifier = 0.6f;
                var cone = s.shape; cone.shapeType = ParticleSystemShapeType.Cone; cone.angle = 22f; cone.radius = 0.12f;
                cone.rotation = new Vector3(-25f, 180f, 0f);
                _spray[i] = s;
            }
        }

        ParticleSystem Particles(string name, Material material, float life, float size, int max, Color colour)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.startLifetime = life; main.startSize = size; main.maxParticles = max; main.startColor = colour;
            main.simulationSpace = ParticleSystemSimulationSpace.World; main.playOnAwake = true; main.loop = true;
            system.useAutoRandomSeed = false; system.randomSeed = 7u;
            var emission = system.emission; emission.rateOverTime = 0f;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
            system.Play();
            return system;
        }
    }
}
