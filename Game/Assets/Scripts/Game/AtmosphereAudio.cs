using System.Collections.Generic;
using System.Text;
using TerribleTransit.Audio;
using TerribleTransit.CityGen;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>What the atmosphere is told about the shift, once per frame.</summary>
    public struct AtmosphereState
    {
        /// <summary>A shift is on screen; false silences the beds.</summary>
        public bool InShift;
        public bool Paused, Night;
        /// <summary>Depot bus id: city, mini, party, regional, highway.</summary>
        public string Bus;
        public float SpeedKph, Rain, Wetness;
        public int Aboard;
        /// <summary>District ambience key (<see cref="AtmosphereAudio.DistrictKey"/>), null where there is no city.</summary>
        public string District;
        /// <summary>Road loop key (<see cref="AtmosphereAudio.SurfaceKey"/>).</summary>
        public string Surface;
    }

    /// <summary>
    /// EX-A: atmosphere over the game's sound: the bus's own engine and doors, the road under the wheels, rain on the roof, the
    /// district around, the passengers, and the announcement before a stop. The files are in Assets/Audio/Resources/Atmosphere,
    /// so they are in a player build; all of them are procedural (Tools/Audio/make_atmosphere.py), never listened to, and hold no
    /// words. A missing file leaves what was there before (placeholder engine, doors and hum) or silence.
    /// </summary>
    public sealed class AtmosphereAudio : MonoBehaviour
    {
        public const string Folder = "Atmosphere/";
        public const float FadePerSecond = 0.7f, AnnounceWithinM = 80f, StopMatchM = 60f;
        public const int FullCrowd = 12;

        GameAudio _audio;
        readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        AudioSource[] _district, _road; string[] _districtKey, _roadKey; float[] _districtLevel, _roadLevel; int _districtNow, _roadNow;
        AudioSource _rain, _wet, _murmur;
        float _rainLevel, _wetLevel, _murmurLevel, _paxIn = 4f, _phraseIn = -1f;
        AudioClip _phrase;
        string _bus;
        readonly System.Random _random = new System.Random(71);
        static readonly string[] PaxSounds = { "pax_cough", "pax_rustle", "pax_phone", "pax_hum" };

        /// <summary>For tests and debugging: what is heard now, and how many announcements were started.</summary>
        public string District => _districtKey[_districtNow];
        public string Surface => _roadKey[_roadNow];
        public float RainLevel => _rainLevel;
        public float CrowdLevel => _murmurLevel;
        public int Announcements { get; private set; }
        public string LastAnnounced { get; private set; }

        /// <summary>Where a random passenger noise comes from (a passenger aboard), or null for flat.</summary>
        public System.Func<System.Random, Vector3?> PaxAt;

        public static AtmosphereAudio Create(Transform parent, GameAudio audio)
        {
            var a = new GameObject("Atmosphere").AddComponent<AtmosphereAudio>(); a.transform.SetParent(parent, false);
            a._audio = audio; return a;
        }

        void Awake()
        {
            _district = new[] { Source("district0"), Source("district1") }; _districtKey = new string[2]; _districtLevel = new float[2];
            _road = new[] { Source("road0"), Source("road1") }; _roadKey = new string[2]; _roadLevel = new float[2];
            _rain = Source("rain"); _wet = Source("wet"); _murmur = Source("murmur");
        }

        AudioSource Source(string name)
        {
            var s = new GameObject(name).AddComponent<AudioSource>(); s.transform.SetParent(transform, false);
            s.playOnAwake = false; s.loop = true; s.spatialBlend = 0f;
            return s;
        }

        /// <summary>A file of the set by name, or null.</summary>
        public AudioClip Clip(string name)
        {
            if (!_clips.TryGetValue(name, out var c)) _clips[name] = c = Resources.Load<AudioClip>(Folder + name);
            return c;
        }

        // ------------------------------------------------------------ rules (pure, so a test can call them)
        /// <summary>The ambience of a named district of the masterplan, else of the district's type.</summary>
        public static string DistrictKey(string name, DistrictType type)
        {
            if (name == "Station East") return "station";
            if (name == "Lindfield Estate" || name == "Eastgate Estate") return "estate";
            switch (type)
            {
                case DistrictType.Historic: return "oldtown";
                case DistrictType.Commercial: return "shopping";
                case DistrictType.Business: return "business";
                case DistrictType.Residential: return "terraces";
                case DistrictType.Industrial: return "industrial";
                case DistrictType.Outskirts: return "village";
                default: return "suburb";
            }
        }

        /// <summary>The road loop: the bridge over the river, cobbles in the old town, a gravel lane in the villages, else asphalt.</summary>
        public static string SurfaceKey(bool overRiver, DistrictType type) =>
            overRiver ? "bridge" : type == DistrictType.Historic ? "cobble" : type == DistrictType.Outskirts ? "gravel" : "asphalt";

        /// <summary>The doors of a depot bus: the minibus has a sliding door, the rest work on air.</summary>
        public static string DoorKind(string bus) => bus == "mini" ? "slide" : "air";

        /// <summary>The road is silent at a standstill and full from 50 km/h.</summary>
        public static float RoadLevel(float speedKph) => Mathf.Clamp01(Mathf.Abs(speedKph) / 50f);

        public static float CrowdTarget(int aboard) => aboard <= 0 ? 0f : Mathf.Lerp(0.2f, 1f, Mathf.Clamp01((aboard - 1f) / (FullCrowd - 1f)));

        /// <summary>The file name of a stop's announcement: "Pod Loukami" is stop_pod_loukami.</summary>
        public static string StopFile(string stop)
        {
            var b = new StringBuilder("stop_"); bool gap = false;
            foreach (char ch in stop.ToLowerInvariant())
            {
                if (ch >= 'a' && ch <= 'z' || ch >= '0' && ch <= '9') { if (gap && b.Length > 5) b.Append('_'); b.Append(ch); gap = false; }
                else gap = true;
            }
            return b.ToString();
        }

        /// <summary>The stop of a fixed line within <paramref name="withinM"/> of a place: the nearest one, or null.</summary>
        public static TransitLine NearestLineStop(double x, double z, double withinM, out string stop)
        {
            TransitLine best = null; stop = null; double nearest = withinM * withinM;
            foreach (var line in TransitLines.All)
                foreach (var s in line.Stops)
                {
                    double dx = s.Near.X - x, dz = s.Near.Z - z, d = dx * dx + dz * dz;
                    if (d <= nearest) { nearest = d; best = line; stop = s.Name; }
                }
            return best;
        }

        // ------------------------------------------------------------ announcements
        /// <summary>The line's chime, then the stop's phrase. A null line or stop, or one without a file, gets the general ones.</summary>
        public void Announce(string lineId, string stop)
        {
            var chime = (lineId != null ? Clip("chime_" + lineId) : null) ?? Clip("chime_generic");
            _phrase = (stop != null ? Clip(StopFile(stop)) : null) ?? Clip(_random.Next(2) == 0 ? "stop_generic_a" : "stop_generic_b");
            if (!_audio.PlayExtra(chime, 6)) { _phrase = null; return; }
            _phraseIn = chime.length + 0.1f;
            Announcements++; LastAnnounced = _phrase != null ? _phrase.name : null;
        }

        // ------------------------------------------------------------ each frame
        public void Tick(in AtmosphereState s, float dt)
        {
            bool on = s.InShift && !s.Paused;
            if (s.Bus != _bus)
            {
                _bus = s.Bus;
                _audio.SetEngineClip(_bus != null ? Clip("engine_" + _bus) : null);
                string door = DoorKind(_bus);
                _audio.SetDoorClips(Clip("door_open_" + door), Clip("door_close_" + door));
            }

            float ambience = _audio.BusGain(AudioBusId.Ambience), sfx = _audio.BusGain(AudioBusId.Sfx);
            float speed01 = RoadLevel(s.SpeedKph);

            // district: a cross-fade from the one left behind to the one entered; quieter at night
            string district = s.InShift ? s.District : null;
            Change(_district, _districtKey, _districtLevel, ref _districtNow, district, "amb_");
            float street = 0.8f * (s.Night ? 0.6f : 1f) * (1f - 0.35f * Mathf.Clamp01(s.Rain));
            for (int i = 0; i < 2; i++)
            {
                _districtLevel[i] = Mathf.MoveTowards(_districtLevel[i], i == _districtNow && district != null ? 1f : 0f, dt * FadePerSecond);
                Drive(_district[i], on && _districtLevel[i] > 0.001f, street * _districtLevel[i] * ambience, 1f);
            }
            _audio.StreetHumMuted = district != null && _district[_districtNow].clip != null;

            // road: the surface under the wheels, louder and a little higher with speed
            string surface = s.InShift ? s.Surface : null;
            Change(_road, _roadKey, _roadLevel, ref _roadNow, surface, "road_");
            for (int i = 0; i < 2; i++)
            {
                _roadLevel[i] = Mathf.MoveTowards(_roadLevel[i], i == _roadNow && surface != null ? 1f : 0f, dt * FadePerSecond * 3f);
                Drive(_road[i], on && _roadLevel[i] * speed01 > 0.001f, 0.8f * speed01 * _roadLevel[i] * sfx, 0.85f + 0.3f * speed01);
            }

            _wetLevel = Mathf.MoveTowards(_wetLevel, s.InShift ? Mathf.Clamp01(s.Wetness) * speed01 : 0f, dt);
            Bed(_wet, "road_wet", on, _wetLevel, 0.7f * sfx, 0.9f + 0.2f * speed01);
            _rainLevel = Mathf.MoveTowards(_rainLevel, s.InShift && !_audio.RainSkyHeard ? Mathf.Clamp01(s.Rain) : 0f, dt * FadePerSecond);
            Bed(_rain, "rain_roof", on, _rainLevel, ambience, 1f);
            _murmurLevel = Mathf.MoveTowards(_murmurLevel, s.InShift ? CrowdTarget(s.Aboard) : 0f, dt * FadePerSecond);
            Bed(_murmur, "pax_murmur", on, _murmurLevel, 0.8f * ambience, 1f);

            if (!on) { if (!s.InShift) { _phraseIn = -1f; _phrase = null; } return; }
            if (_phraseIn >= 0f && (_phraseIn -= dt) < 0f) { _audio.PlayExtra(_phrase, 6); _phrase = null; }
            // now and then somebody aboard coughs, rustles, gets a message or hums; more often in a fuller bus
            if (s.Aboard > 0 && (_paxIn -= dt) <= 0f)
            {
                _paxIn = Mathf.Lerp(12f, 3f, _murmurLevel) * (0.6f + 0.8f * (float)_random.NextDouble());
                _audio.PlayExtra(Clip(PaxSounds[_random.Next(PaxSounds.Length)]), 1, PaxAt?.Invoke(_random));
            }
        }

        // the other source of the pair takes the new loop; the old one fades out on its own
        void Change(AudioSource[] pair, string[] keys, float[] levels, ref int now, string key, string prefix)
        {
            if (key == null || keys[now] == key) return;
            now = 1 - now;
            if (keys[now] == key) return;      // still fading out: it just comes back
            keys[now] = key; levels[now] = 0f;
            pair[now].Stop(); pair[now].clip = Clip(prefix + key);
        }

        void Bed(AudioSource source, string file, bool on, float level, float gain, float pitch)
        {
            if (source.clip == null && level > 0.001f) source.clip = Clip(file);
            Drive(source, on && level > 0.001f, level * gain, pitch);
        }

        static void Drive(AudioSource s, bool on, float volume, float pitch)
        {
            if (s.clip == null) return;
            s.volume = volume; s.pitch = pitch;
            if (on && !s.isPlaying) s.Play(); else if (!on && s.isPlaying) s.Pause();
        }
    }
}
