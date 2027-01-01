using System;
using System.Collections.Generic;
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
        /// <summary>Haze colour close by; it also is Unity's own fog for materials outside the Toybox shaders.</summary>
        public Color Fog; public float FogStart, FogEnd;
        /// <summary>Colour of the far distance and the sky's horizon.</summary>
        public Color FarHaze;
        /// <summary>Haze per metre (0: Unity's linear fog only), the most it may hide, how fast it thins with height, clear metres, glow toward the sun.</summary>
        public float AirDensity, AirMax, AirFalloff, AirStart, SunScatter;
        /// <summary>Share of the haze a viewpoint some 300 m up loses, so the city still reads from above.</summary>
        public float AirHighRelief;
        public float Night;
        public float Wetness, Puddles, Rain;
        public float Exposure, Saturation, Contrast, Temperature, Bloom;
        /// <summary>Sun shafts: strength (0: off), how much the clouds cut them, how much far hazy buildings let through.</summary>
        public float Shafts, ShaftClouds, ShaftHaze;
        /// <summary>Visibility of the stars and of the Milky Way among them.</summary>
        public float Stars, MilkyWay;

        static Color C(int hex) => new Color32((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex, 255);

        public static WeatherPreset[] Defaults() => new[]
        {
            new WeatherPreset { Name = "sunny", SunAngle = new Vector2(39f, 38f), SunColour = C(0xFFE2B6), SunIntensity = 1.38f, ShadowStrength = 0.86f,
                AmbientSky = C(0x93AFDA), AmbientEquator = C(0x818490), AmbientGround = C(0x6E5C4A),
                Zenith = C(0x3F7FD6), Horizon = C(0xAFD2F2), CloudColour = C(0xFFF8EE), Clouds = 0.34f, SunDisc = 1f,
                Fog = C(0xC6DCEC), FarHaze = C(0xB9D8F2), FogStart = 250f, FogEnd = 5500f,
                AirDensity = 0.00028f, AirMax = 0.82f, AirFalloff = 0.0032f, AirStart = 150f, SunScatter = 0.22f,
                Exposure = 0f, Saturation = 10f, Contrast = 10f, Temperature = 5f, Bloom = 0.3f,
                Shafts = 0.32f, ShaftClouds = 1f },
            new WeatherPreset { Name = "overcast", SunAngle = new Vector2(58f, 25f), SunColour = C(0xDCE3EC), SunIntensity = 0.75f, ShadowStrength = 0.6f,
                AmbientSky = C(0xAEB8C6), AmbientEquator = C(0x90959C), AmbientGround = C(0x66625C),
                Zenith = C(0x8496AC), Horizon = C(0xBAC5CF), CloudColour = C(0xD6DBE0), Clouds = 0.95f, SunDisc = 0f,
                Fog = C(0xBCC5CE), FarHaze = C(0xB6C2CE), FogStart = 200f, FogEnd = 3600f,
                AirDensity = 0.00045f, AirMax = 0.86f, AirFalloff = 0.003f, AirStart = 120f, SunScatter = 0f,
                Exposure = 0f, Saturation = 4f, Contrast = 8f, Temperature = -4f, Bloom = 0.35f,
                Shafts = 0.03f, ShaftClouds = 0.85f, ShaftHaze = 0.2f },
            new WeatherPreset { Name = "rain", SunAngle = new Vector2(50f, 30f), SunColour = C(0xBFD0E4), SunIntensity = 0.42f, ShadowStrength = 0.36f,
                AmbientSky = C(0x99A8BC), AmbientEquator = C(0x858B94), AmbientGround = C(0x5A585A),
                Zenith = C(0x55637A), Horizon = C(0x8E9AA8), CloudColour = C(0x8D97A4), Clouds = 1f, SunDisc = 0f,
                Fog = C(0x8F9BA8), FarHaze = C(0x8E9AA8), FogStart = 80f, FogEnd = 3000f,
                AirDensity = 0.0006f, AirMax = 0.75f, AirFalloff = 0.002f, AirStart = 120f, SunScatter = 0f,
                Wetness = 1f, Puddles = 0.75f, Rain = 1f,
                Exposure = 0.1f, Saturation = 2f, Contrast = 8f, Temperature = -10f, Bloom = 0.6f,
                Shafts = 0.1f, ShaftClouds = 0.6f, ShaftHaze = 0.35f },
            new WeatherPreset { Name = "fog", SunAngle = new Vector2(30f, 35f), SunColour = C(0xF4EBDD), SunIntensity = 0.65f, ShadowStrength = 0.45f,
                AmbientSky = C(0xBCC6D0), AmbientEquator = C(0xAAADB0), AmbientGround = C(0x7A736A),
                Zenith = C(0xA9BACB), Horizon = C(0xCDD3D8), CloudColour = C(0xDADDE0), Clouds = 0.6f, SunDisc = 0.25f,
                Fog = C(0xC9CFD4), FarHaze = C(0xC6CED6), FogStart = 15f, FogEnd = 420f, Wetness = 0.25f,
                AirDensity = 0.0065f, AirMax = 0.95f, AirFalloff = 0.012f, AirStart = 12f, SunScatter = 0.18f, AirHighRelief = 0.65f,
                Exposure = -0.05f, Saturation = -6f, Contrast = -2f, Temperature = 0f, Bloom = 0.45f,
                Shafts = 0.24f, ShaftClouds = 0.8f, ShaftHaze = 0.7f },
            new WeatherPreset { Name = "golden_hour", SunAngle = new Vector2(14f, 132f), SunColour = C(0xFFAC60), SunIntensity = 1.55f, ShadowStrength = 0.8f,
                AmbientSky = C(0x8C93C6), AmbientEquator = C(0x9E7F72), AmbientGround = C(0x5E4A44),
                Zenith = C(0x4F62AC), Horizon = C(0xF2B48C), CloudColour = C(0xFCC39C), Clouds = 0.42f, SunDisc = 1f,
                Fog = C(0xD9B09A), FarHaze = C(0xC9A6AC), FogStart = 200f, FogEnd = 4500f,
                AirDensity = 0.00036f, AirMax = 0.84f, AirFalloff = 0.0032f, AirStart = 120f, SunScatter = 0.6f,
                Exposure = 0.12f, Saturation = 12f, Contrast = 10f, Temperature = 12f, Bloom = 0.48f,
                Shafts = 0.85f, ShaftClouds = 1f, ShaftHaze = 0.1f, Stars = 0.1f },
            // the sun is the moon here
            new WeatherPreset { Name = "night", SunAngle = new Vector2(19f, 207f), SunColour = C(0xC3D4F5), SunIntensity = 0.3f, ShadowStrength = 0.6f,
                AmbientSky = C(0x44557E), AmbientEquator = C(0x363D55), AmbientGround = C(0x22202A),
                Zenith = C(0x050A1F), Horizon = C(0x23335F), CloudColour = C(0x2B3554), Clouds = 0.3f, SunDisc = 0f,
                Fog = C(0x1B2644), FarHaze = C(0x293A66), FogStart = 150f, FogEnd = 3500f,
                AirDensity = 0.00045f, AirMax = 0.85f, AirFalloff = 0.003f, AirStart = 90f, SunScatter = 0.1f,
                Night = 1f, Exposure = 0.3f, Saturation = 8f, Contrast = 8f, Temperature = -6f, Bloom = 0.9f,
                Stars = 1f, MilkyWay = 1f },
        };
    }

    /// <summary>
    /// Applies a weather preset to the light, sky, fog, the Toybox shaders' wetness globals, the rain effects, the post
    /// volume and the reflections. F5-F10 switch in a running player (the number keys are the game's stations). Presentation only: it changes no gameplay.
    /// </summary>
    public sealed class ToyboxWeather : MonoBehaviour
    {
        public WeatherPreset[] Presets = WeatherPreset.Defaults();
        public int Current;
        /// <summary>How far the eye reaches in metres (a fog-bound line); 0 keeps the preset's own air. Applying a preset clears it.</summary>
        public float SightM;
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
        /// <summary>The camera the rain falls around; Camera.main when unset.</summary>
        public Camera Target;
        /// <summary>Screen-space sun shafts in game cameras; each preset sets how strong.</summary>
        public bool SunShafts = true;
        /// <summary>The first of the preset keys, one key per preset.</summary>
        public const KeyCode FirstKey = KeyCode.F5;

        [SerializeField] ParticleSystem _rain, _splash;
        [SerializeField] ParticleSystem[] _spray = new ParticleSystem[0];
        readonly Matrix4x4[] _shelter = new Matrix4x4[8];
        readonly List<UnityEngine.Object> _owned = new List<UnityEngine.Object>();
        ToyboxSunShafts _shafts;

        public string CurrentName => Presets[Current].Name;

        /// <summary>Length of one day in seconds; 0 keeps the chosen preset still. F5-F10 or <see cref="Apply(int)"/> stop the cycle.</summary>
        public float DayLengthSeconds;
        /// <summary>Where the day is: 0 midnight, 0.25 sunrise, 0.5 noon, 0.75 sunset.</summary>
        [Range(0f, 1f)] public float TimeOfDay = 0.42f;
        /// <summary>Freezes the clock (stills) while the sun stays where the time puts it.</summary>
        public bool ClockStopped;
        WeatherPreset _live;
        float _probeClock, _applyClock;
        /// <summary>While the day runs, how often the light, sky, fog and post volume are rewritten (seconds).</summary>
        public const float ApplySeconds = 0.1f;
        WeatherPreset Cur => _live ?? Presets[Current];
        public bool CycleOn => DayLengthSeconds > 0f;
        /// <summary>The look in force right now (a preset, or the blend the day cycle has made).</summary>
        public WeatherPreset Look => Cur;

        public void Apply(string name)
        {
            var i = Array.FindIndex(Presets, p => p.Name == name);
            if (i < 0) throw new ArgumentException("no weather preset named " + name);
            Apply(i);
        }

        public void Apply(int index)
        {
            Current = Mathf.Clamp(index, 0, Presets.Length - 1);
            DayLengthSeconds = 0f; _live = null; SightM = 0f;
            ApplyCurrent(true);
        }

        void ApplyCurrent(bool reflections, bool push = true)
        {
            var p = Cur;
            var toSun = Quaternion.Euler(p.SunAngle.x, p.SunAngle.y, 0f) * Vector3.back;
            if (Sun != null)
            {
                Sun.transform.rotation = Quaternion.LookRotation(-toSun);
                Sun.color = p.SunColour; Sun.intensity = p.SunIntensity; Sun.shadowStrength = p.ShadowStrength;
                if (Sun.shadows != LightShadows.Soft) Sun.shadows = LightShadows.Soft;
                if (RenderSettings.sun != Sun) RenderSettings.sun = Sun;
            }
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = p.AmbientSky;
            RenderSettings.ambientEquatorColor = p.AmbientEquator;
            RenderSettings.ambientGroundColor = p.AmbientGround;
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = p.Fog; RenderSettings.fogStartDistance = p.FogStart; RenderSettings.fogEndDistance = p.FogEnd;
            if (Sky != null)
            {
                Sky.SetColor("_Zenith", p.Zenith); Sky.SetColor("_Horizon", p.Horizon); Sky.SetColor("_Ground", p.AirDensity > 0f ? p.FarHaze : p.Fog);
                Sky.SetFloat("_Night", p.Night);
                Sky.SetFloat("_Stars", p.Stars); Sky.SetFloat("_MilkyWay", p.MilkyWay);
                Sky.SetColor("_CloudColour", p.CloudColour); Sky.SetFloat("_Clouds", p.Clouds);
                Sky.SetColor("_SunColour", p.SunColour); Sky.SetFloat("_SunDisc", p.SunDisc); Sky.SetVector("_SunDirection", toSun);
                RenderSettings.skybox = Sky;
            }
            if (push) PushGlobals();
            ApplyPost(p);
            SetEmission(_rain, 2600f * p.Rain);
            SetEmission(_splash, 420f * p.Rain);
            foreach (var spray in _spray) SetEmission(spray, p.Wetness > 0.5f ? Mathf.Clamp01(SpraySpeed / 10f) * 90f : 0f);
            if (!reflections) return;
            if (Probe != null) Probe.RenderProbe();
            else if (Application.isPlaying) DynamicGI.UpdateEnvironment();      // reflections follow the sky
        }

        /// <summary>Starts a moving day: the sun crosses the sky, light and sky colours follow it through dusk and night.</summary>
        public void StartDay(float lengthSeconds, float timeOfDay)
        {
            DayLengthSeconds = Mathf.Max(0f, lengthSeconds); TimeOfDay = Mathf.Repeat(timeOfDay, 1f);
            if (DayLengthSeconds > 0f) { UpdateDay(); ApplyCurrent(true); }
        }

        WeatherPreset _sunnyLook, _goldLook, _nightLook, _liveBuffer; WeatherPreset[] _looksFor;

        WeatherPreset Preset(string name) => Array.Find(Presets, p => p.Name == name) ?? Presets[0];

        // the three looks the day blends, found once per preset array (not by name, with a closure, every frame)
        void CacheLooks()
        {
            if (_looksFor == Presets && _sunnyLook != null) return;
            _looksFor = Presets; _sunnyLook = Preset("sunny"); _goldLook = Preset("golden_hour"); _nightLook = Preset("night");
        }

        static float L(float a, float b, float k) => Mathf.Lerp(a, b, k);
        static Color L(Color a, Color b, float k) => Color.Lerp(a, b, k);

        /// <summary>Every blended field (the floats and colours of <see cref="WeatherPreset"/>) written explicitly: no reflection, no boxing, no allocation.</summary>
        static void Blend(WeatherPreset a, WeatherPreset b, float k, WeatherPreset r)
        {
            r.SunColour = L(a.SunColour, b.SunColour, k); r.SunIntensity = L(a.SunIntensity, b.SunIntensity, k); r.ShadowStrength = L(a.ShadowStrength, b.ShadowStrength, k);
            r.AmbientSky = L(a.AmbientSky, b.AmbientSky, k); r.AmbientEquator = L(a.AmbientEquator, b.AmbientEquator, k); r.AmbientGround = L(a.AmbientGround, b.AmbientGround, k);
            r.Zenith = L(a.Zenith, b.Zenith, k); r.Horizon = L(a.Horizon, b.Horizon, k); r.CloudColour = L(a.CloudColour, b.CloudColour, k);
            r.Clouds = L(a.Clouds, b.Clouds, k); r.SunDisc = L(a.SunDisc, b.SunDisc, k);
            r.Fog = L(a.Fog, b.Fog, k); r.FogStart = L(a.FogStart, b.FogStart, k); r.FogEnd = L(a.FogEnd, b.FogEnd, k);
            r.FarHaze = L(a.FarHaze, b.FarHaze, k);
            r.AirDensity = L(a.AirDensity, b.AirDensity, k); r.AirMax = L(a.AirMax, b.AirMax, k); r.AirFalloff = L(a.AirFalloff, b.AirFalloff, k);
            r.AirStart = L(a.AirStart, b.AirStart, k); r.SunScatter = L(a.SunScatter, b.SunScatter, k); r.AirHighRelief = L(a.AirHighRelief, b.AirHighRelief, k);
            r.Night = L(a.Night, b.Night, k);
            r.Wetness = L(a.Wetness, b.Wetness, k); r.Puddles = L(a.Puddles, b.Puddles, k); r.Rain = L(a.Rain, b.Rain, k);
            r.Exposure = L(a.Exposure, b.Exposure, k); r.Saturation = L(a.Saturation, b.Saturation, k); r.Contrast = L(a.Contrast, b.Contrast, k);
            r.Temperature = L(a.Temperature, b.Temperature, k); r.Bloom = L(a.Bloom, b.Bloom, k);
            r.Shafts = L(a.Shafts, b.Shafts, k); r.ShaftClouds = L(a.ShaftClouds, b.ShaftClouds, k); r.ShaftHaze = L(a.ShaftHaze, b.ShaftHaze, k);
            r.Stars = L(a.Stars, b.Stars, k); r.MilkyWay = L(a.MilkyWay, b.MilkyWay, k);
        }

        /// <summary>The look at a point of the day: night, golden hour and sunny blended by the sun's height. A new object each call; the day cycle itself reuses one.</summary>
        public WeatherPreset DayLook(float time)
        {
            var look = new WeatherPreset { Name = "day" };
            DayLookInto(time, look);
            return look;
        }

        void DayLookInto(float time, WeatherPreset look)
        {
            CacheLooks();
            var phase = (time - 0.25f) * 2f * Mathf.PI;
            var elevation = 58f * Mathf.Sin(phase);                       // degrees above the horizon (negative: night)
            WeatherPreset a, b; float k;
            if (elevation <= -6f) { a = _nightLook; b = _nightLook; k = 0f; }
            else if (elevation < 8f) { a = _nightLook; b = _goldLook; k = Mathf.SmoothStep(0f, 1f, (elevation + 6f) / 14f); }
            else { a = _goldLook; b = _sunnyLook; k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((elevation - 8f) / 32f)); }
            look.Name = "day";
            Blend(a, b, k, look);
            // the sun (or at night the moon) walks one arc: east to west, the moon over the night
            var heading = Mathf.Repeat(70f + 190f * Mathf.InverseLerp(0.22f, 0.78f, time), 360f);
            var nightFraction = Mathf.Clamp01((time >= 0.5f ? time - 0.75f : time + 0.25f) / 0.5f);       // 0..1 across the night
            var moon = new Vector2(10f + 32f * Mathf.Sin(nightFraction * Mathf.PI), 250f - 150f * nightFraction);
            var sun = new Vector2(Mathf.Max(elevation, 2.5f), heading);
            if (elevation <= -6f) look.SunAngle = moon;
            else if (elevation < 8f) look.SunAngle = new Vector2(Mathf.Lerp(moon.x, sun.x, k), Mathf.LerpAngle(moon.y, sun.y, k));
            else look.SunAngle = sun;
        }

        void UpdateDay()
        {
            if (!ClockStopped && DayLengthSeconds > 0f) TimeOfDay = Mathf.Repeat(TimeOfDay + Time.deltaTime / DayLengthSeconds, 1f);
            if (_liveBuffer == null) _liveBuffer = new WeatherPreset { Name = "day" };
            DayLookInto(TimeOfDay, _liveBuffer);
            _live = _liveBuffer;
        }

        static readonly int IdWetness = Shader.PropertyToID("_TT_Wetness"), IdPuddles = Shader.PropertyToID("_TT_Puddles"), IdRain = Shader.PropertyToID("_TT_Rain"),
            IdNight = Shader.PropertyToID("_TT_Night"), IdAirNear = Shader.PropertyToID("_TT_AirNear"), IdAirFar = Shader.PropertyToID("_TT_AirFar"),
            IdAirParams = Shader.PropertyToID("_TT_AirParams"), IdSunDir = Shader.PropertyToID("_TT_SunDir"), IdSunGlow = Shader.PropertyToID("_TT_SunGlow"),
            IdSkyZenith = Shader.PropertyToID("_TT_SkyZenith"), IdShelter = Shader.PropertyToID("_TT_Shelter"), IdShelterCount = Shader.PropertyToID("_TT_ShelterCount");

        public void PushGlobals()
        {
            var p = Cur;
            Shader.SetGlobalFloat(IdWetness, p.Wetness);
            Shader.SetGlobalFloat(IdPuddles, p.Puddles);
            Shader.SetGlobalFloat(IdRain, p.Rain);
            Shader.SetGlobalFloat(IdNight, p.Night);
            var toSun = Quaternion.Euler(p.SunAngle.x, p.SunAngle.y, 0f) * Vector3.back;
            // the Toybox shaders haze by these and ignore Unity's fog, so a short sight distance has to be written here:
            // clear to a fifth of it, 95 % hidden at it
            bool near = SightM > 0f;
            float start = near ? SightM * 0.2f : p.AirStart;
            Shader.SetGlobalVector(IdAirNear, Packed(p.Fog, near ? 3.5f / (SightM - start) : p.AirDensity));
            Shader.SetGlobalVector(IdAirFar, Packed(near ? p.Fog : p.FarHaze, near ? 0.98f : p.AirMax));
            Shader.SetGlobalVector(IdAirParams, new Vector4(near ? 0f : p.AirFalloff, start, p.SunScatter, near ? 0f : p.AirHighRelief));
            Shader.SetGlobalVector(IdSunDir, toSun);
            Shader.SetGlobalVector(IdSunGlow, Packed(p.SunColour, 0f));
            Shader.SetGlobalVector(IdSkyZenith, Packed(p.Zenith, 0f));
            var count = 0;
            foreach (var shelter in Shelters)
                if (shelter != null && count < _shelter.Length) _shelter[count++] = shelter.worldToLocalMatrix;
            Shader.SetGlobalMatrixArray(IdShelter, _shelter);
            Shader.SetGlobalFloat(IdShelterCount, count);
        }

        static Vector4 Packed(Color colour, float w)
        {
            var c = QualitySettings.activeColorSpace == ColorSpace.Linear ? colour.linear : colour;
            return new Vector4(c.r, c.g, c.b, w);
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
            if (!Mathf.Approximately(emission.rateOverTime.constant, rate)) emission.rateOverTime = rate;
            if (rate <= 0f && system.particleCount > 0) system.Clear();
        }

        void OnEnable()
        {
            Apply(Current);
            RenderPipelineManager.beginCameraRendering += EnqueueShafts;
        }

        // Game cameras only (not the scene view, previews or reflection probes); nothing is enqueued when nothing would show.
        void EnqueueShafts(ScriptableRenderContext context, Camera camera)
        {
            if (!SunShafts || camera.cameraType != CameraType.Game) return;
            var p = Cur;
            if (p.Shafts <= 0f || !(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset)) return;
            var data = camera.GetUniversalAdditionalCameraData();
            if (data.renderType != CameraRenderType.Base) return;
            if (_shafts == null) _shafts = new ToyboxSunShafts();
            var toSun = Quaternion.Euler(p.SunAngle.x, p.SunAngle.y, 0f) * Vector3.back;
            if (_shafts.Prepare(camera, toSun, p.SunColour, p.Shafts, p.Clouds, p.ShaftClouds, p.ShaftHaze))
                data.scriptableRenderer.EnqueuePass(_shafts);
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= EnqueueShafts;
            _shafts?.Dispose();
            _shafts = null;
            Shader.SetGlobalFloat("_TT_Wetness", 0f);
            Shader.SetGlobalFloat("_TT_Puddles", 0f);
            Shader.SetGlobalFloat("_TT_Rain", 0f);
            Shader.SetGlobalFloat("_TT_ShelterCount", 0f);
            Shader.SetGlobalFloat("_TT_Night", 0f);
            Shader.SetGlobalVector("_TT_AirNear", Vector4.zero);
            Shader.SetGlobalVector("_TT_AirFar", Vector4.zero);
            Shader.SetGlobalVector("_TT_SunGlow", Vector4.zero);
        }

        void OnDestroy()
        {
            foreach (var item in _owned) if (item != null) Destroy(item);
            _owned.Clear();
        }

        void LateUpdate()
        {
            if (CycleOn)
            {
                UpdateDay();
                // a whole day takes minutes, so the light, sky and post volume are written ten times a second, not every frame
                _applyClock += Time.deltaTime; _probeClock += Time.deltaTime;
                if (_applyClock >= ApplySeconds)
                {
                    _applyClock = 0f;
                    var reflect = _probeClock > 4f;                 // reflections are the costly part: every few seconds
                    if (reflect) _probeClock = 0f;
                    ApplyCurrent(reflect, false);
                }
            }
            PushGlobals();                                  // once a frame (the shelters move with the bus)
            FollowCamera(Target != null ? Target : Camera.main);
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
            var i = e.keyCode - FirstKey;
            if (i >= 0 && i < Presets.Length) Apply(i);
        }

        /// <summary>-ttDayCycle SECONDS makes the day move (default start 0.42); -ttTimeOfDay 0..1 fixes it for stills. Returns false when neither is given.</summary>
        public static bool RequestedDay(out float length, out float time, out bool stopped)
        {
            length = 0f; time = 0.42f; stopped = false;
            var args = Environment.GetCommandLineArgs();
            for (var i = 0; i + 1 < args.Length; i++)
            {
                if (args[i] == "-ttDayCycle" && float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var l)) length = l;
                if (args[i] == "-ttTimeOfDay" && float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var t)) { time = t; stopped = true; if (length <= 0f) length = 1f; }
            }
            return length > 0f;
        }

        /// <summary>The preset asked for with -ttWeather NAME; "sunny" without it or for an unknown name.</summary>
        public static string Requested()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-ttWeather");
            if (i < 0 || i + 1 >= args.Length) return "sunny";
            var name = args[i + 1].ToLowerInvariant();
            if (Array.Exists(WeatherPreset.Defaults(), p => p.Name == name)) return name;
            Debug.LogWarning("-ttWeather: no preset named " + args[i + 1] + ", using sunny");
            return "sunny";
        }

        /// <summary>
        /// The whole weather rig built at run time for a scene that has none: sky, rain, grading and the controller.
        /// The materials and the grading profile (a VolumeProfile) come from the scene so a player build keeps their
        /// shaders; a missing one is made from the shader, and the profile from code.
        /// </summary>
        public static ToyboxWeather CreateRuntime(Transform parent, Light sun, Camera camera, Material sky, Material rain,
            Material splash, ScriptableObject grade, string preset)
        {
            var go = new GameObject("Weather");
            go.SetActive(false);                        // wire everything before OnEnable applies a preset
            go.transform.SetParent(parent, false);
            var weather = go.AddComponent<ToyboxWeather>();
            weather.Sun = sun;
            weather.Target = camera;
            weather.Sky = weather.Copy(sky, "TerribleTransit/ToyboxSky");
            weather.RainMaterial = weather.Copy(rain, "TerribleTransit/ToyboxRain");
            weather.SplashMaterial = weather.Copy(splash, "TerribleTransit/ToyboxRain");
            if (splash == null && weather.SplashMaterial != null) weather.SplashMaterial.SetFloat("_Ring", 1f);

            var profile = grade as VolumeProfile;
            if (profile == null) profile = weather.DefaultGrade();
            var post = new GameObject("Post").AddComponent<Volume>();
            post.transform.SetParent(go.transform, false);
            post.isGlobal = true;
            post.sharedProfile = profile;
            weather.Post = post;
            if (camera != null) camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;

            weather.BuildEffects();
            weather.Current = Mathf.Max(0, Array.FindIndex(weather.Presets, p => p.Name == preset));
            go.SetActive(true);
            if (RequestedDay(out var dayLength, out var dayTime, out var stopped)) { weather.ClockStopped = stopped; weather.StartDay(dayLength, dayTime); }
            return weather;
        }

        /// <summary>Lets the rain fall again after <see cref="Prewarm"/> paused it for a still.</summary>
        public void Resume()
        {
            foreach (var system in new[] { _rain, _splash })
                if (system != null) system.Play();
            foreach (var system in _spray)
                if (system != null) system.Play();
        }

        /// <summary>A second camera (screenshots) graded like the game's.</summary>
        public static void MatchPost(Camera from, Camera to) =>
            to.GetUniversalAdditionalCameraData().renderPostProcessing = from.GetUniversalAdditionalCameraData().renderPostProcessing;

        Material Copy(Material from, string shaderName)
        {
            Material copy = null;
            if (from != null) copy = new Material(from);
            else
            {
                var shader = Shader.Find(shaderName);
                if (shader != null) copy = new Material(shader);
                else Debug.LogWarning("weather: shader " + shaderName + " is not in this build");
            }
            if (copy != null) _owned.Add(copy);
            return copy;
        }

        VolumeProfile DefaultGrade()
        {
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            _owned.Add(profile);
            profile.Add<Tonemapping>(true).mode.Override(TonemappingMode.Neutral);
            var bloom = profile.Add<Bloom>(true); bloom.threshold.Override(1.05f); bloom.scatter.Override(0.6f);
            profile.Add<ColorAdjustments>(true);
            profile.Add<WhiteBalance>(true);
            var vignette = profile.Add<Vignette>(true); vignette.intensity.Override(0.18f); vignette.smoothness.Override(0.5f);
            return profile;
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
