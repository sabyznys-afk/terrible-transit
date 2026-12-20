using System.Collections.Generic;
using TerribleTransit.Audio;
using TerribleTransit.Events;
using TerribleTransit.Levels;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// A07: the generated VFX tells (G03 candidates) and the music and sound candidates. Every one is behind a flag, falls back silently when its files are
    /// missing, and nothing here is approved art or sound.
    /// <see cref="VfxTells"/> defaults to on only when the prefabs were built and assigned (Terrible Transit / Art / Build VFX prefabs);
    /// <see cref="MusicCandidates"/> and <see cref="SoundCandidates"/> follow the settings toggles (off by default).
    /// </summary>
    public sealed partial class DemoGame
    {
        /// <summary>The built tell prefabs (Assets/Art/Vfx/Prefabs), assigned by the scene builder; empty when they were not built.</summary>
        public GameObject[] VfxPrefabs = new GameObject[0];
        bool? _vfxTells;
        /// <summary>Spawn the tell effect of every running event. Default: on when <see cref="VfxPrefabs"/> has prefabs.</summary>
        public bool VfxTells { get => _vfxTells ?? (VfxPrefabs != null && VfxPrefabs.Length > 0); set => _vfxTells = value; }
        readonly Dictionary<int, GameObject> _tells = new Dictionary<int, GameObject>();
        public int ActiveTellEffects => _tells.Count;
        /// <summary>The last tell effect id that was looked for (for tests).</summary>
        public string LastTellEffect { get; private set; }

        /// <summary>The tell prefab of an event id, or null: vfx.evt.&lt;id&gt;.tell is built as vfx_evt_&lt;id&gt;_tell.prefab.</summary>
        GameObject TellPrefab(string eventId) => EffectPrefab("vfx.evt." + eventId + ".tell");

        /// <summary>The prefab the builder made for a catalogue effect id (dots become underscores), or null.</summary>
        GameObject EffectPrefab(string effectId)
        {
            if (VfxPrefabs == null || effectId == null) return null;
            string name = effectId.Replace('.', '_');
            foreach (var p in VfxPrefabs) if (p != null && p.name == name) return p;
            return null;
        }

        /// <summary>Where on the bus each catalogue anchor sits (bus-local metres; the bus front is +z). Candidate placement.</summary>
        static Vector3 AnchorOffset(string anchor)
        {
            switch (anchor)
            {
                case "bus_front": return new Vector3(0f, 1.0f, 5.2f);
                case "bus_rear": return new Vector3(0f, 1.0f, -5.2f);
                case "bus_roof": return new Vector3(0f, 3.4f, 0f);
                case "wheel": return new Vector3(1.2f, 0.4f, 3.0f);
                case "door": return new Vector3(1.3f, 1.2f, 1.5f);
                case "engine": return new Vector3(0f, 0.9f, -4.4f);
                case "dashboard": return new Vector3(0f, 1.6f, 3.6f);
                case "above_head": return new Vector3(0f, 3.0f, 0f);
                case "cabin": case "station": return new Vector3(0f, 1.5f, 0f);
                default: return new Vector3(0f, 1.2f, 12f);               // world: ahead of the bus
            }
        }

        void SpawnTell(RunningEvent e)
        {
            if (!VfxTells || BusVisual == null || e == null || _tells.ContainsKey(e.InstanceId)) return;
            string id = e.Spec.TellVfxId; LastTellEffect = id;
            var prefab = TellPrefab(e.Spec.Id);
            if (prefab == null) return;                                          // silent fallback: no prefab, no effect
            var go = Instantiate(prefab, BusVisual);
            go.transform.localPosition = OnThisBus(AnchorOffset(AnchorOf(prefab)));
            go.transform.localRotation = Quaternion.identity;
            _tells[e.InstanceId] = go;
        }

        /// <summary>The anchor the builder wrote into the prefab (child "anchor.&lt;name&gt;"); the bus front when there is none.</summary>
        static string AnchorOf(GameObject prefab)
        {
            foreach (Transform child in prefab.transform) if (child.name.StartsWith("anchor.")) return child.name.Substring(7);
            return "bus_front";
        }

        void EndTell(RunningEvent e)
        {
            if (e == null || !_tells.TryGetValue(e.InstanceId, out var go)) return;
            _tells.Remove(e.InstanceId);
            if (go != null) Destroy(go);
        }

        void ClearTells()
        {
            foreach (var go in _tells.Values) if (go != null) Destroy(go);
            foreach (var go in _actives.Values) if (go != null) Destroy(go);
            _tells.Clear(); _actives.Clear();
            _moments.Reset();
        }

        // ------------------------------------------------------------ J11 damage and comic moments
        readonly VfxMoments _moments = new VfxMoments();
        /// <summary>The last moment effect that was spawned (for tests).</summary>
        public string LastMomentEffect { get; private set; }

        /// <summary>Every frame: one-shot effects for what just happened. Behind <see cref="VfxPhases"/> like the other unseen effects.</summary>
        void TickVfxMoments()
        {
            if (!VfxPhases || BusVisual == null) { _moments.Reset(); return; }
            int airborne = 0; foreach (var bag in Bags.All) if (bag.Airborne) airborne++;
            foreach (var id in _moments.Read(View, airborne))
            {
                var prefab = EffectPrefab(id);
                if (prefab == null) continue;
                var go = Instantiate(prefab, BusVisual);
                go.transform.localPosition = OnThisBus(AnchorOffset(AnchorOf(prefab)));
                go.transform.localRotation = Quaternion.identity;
                LastMomentEffect = id;
                Destroy(go, EndEffectSeconds);
            }
        }

        // ------------------------------------------------------------ E04 active and end effects
        /// <summary>Also show an effect while an event is active and when it ends. Off unless asked for (-vfxPhases): nobody has seen these play.</summary>
        public bool VfxPhases { get; set; }
        public const string VfxPhasesArg = "-vfxPhases";
        public const float EndEffectSeconds = 3f;
        readonly Dictionary<int, GameObject> _actives = new Dictionary<int, GameObject>();
        public int ActivePhaseEffects => _actives.Count;
        /// <summary>The last end effect id that was spawned (for tests).</summary>
        public string LastEndEffect { get; private set; }

        /// <summary>An effect on the bus, where the event's warning was (the effect's own place when the event has no tell prefab).</summary>
        GameObject SpawnPhase(string effectId, string eventId)
        {
            var prefab = EffectPrefab(effectId);
            if (BusVisual == null || prefab == null) return null;
            var tell = TellPrefab(eventId);
            var go = Instantiate(prefab, BusVisual);
            go.transform.localPosition = OnThisBus(AnchorOffset(AnchorOf(tell != null ? tell : prefab)));
            go.transform.localRotation = Quaternion.identity;
            return go;
        }

        void SpawnActive(RunningEvent e)
        {
            if (!VfxPhases || e == null || _actives.ContainsKey(e.InstanceId)) return;
            var go = SpawnPhase(EventEffects.Active(e.Spec.Id), e.Spec.Id);
            if (go != null) _actives[e.InstanceId] = go;
        }

        void EndPhaseEffects(RunningEvent e)
        {
            if (e == null) return;
            if (_actives.TryGetValue(e.InstanceId, out var active)) { _actives.Remove(e.InstanceId); if (active != null) Destroy(active); }
            if (!VfxPhases) return;
            string id = EventEffects.End(e.Spec, e.Result);
            var go = SpawnPhase(id, e.Spec.Id);
            if (go == null) return;
            LastEndEffect = id;
            Destroy(go, EndEffectSeconds);
        }

        // ------------------------------------------------------------ music
        public bool MusicCandidates { get; set; }
        CandidateMusic _candidateMusic;
        public CandidateMusic CandidateMusicPlayer => _candidateMusic;
        /// <summary>The chaos level the music follows, 0..1 (running events, broken systems, angry passengers). A model of the mood, not a measurement.</summary>
        public float ChaosLevel { get; private set; }
        public MusicTheme MusicThemeNow { get; private set; } = MusicTheme.Silent;

        float ComputeChaos()
        {
            if (Replica || Shift == null || InDepot) return 0f;
            float c = 0f;
            if (Runner != null) c += 0.25f * Runner.Running.Count;
            byte mask = Shift.BrokenMask; for (int i = 0; i < 8; i++) if ((mask & (1 << i)) != 0) c += 0.15f;
            int aboard = Shift.Aboard; if (aboard > 0) c += 0.5f * Shift.Angry / aboard;
            return Mathf.Clamp01(c);
        }

        MusicTheme ThemeNow()
        {
            if (InDepot) return MusicTheme.Garage;
            if (LevelOver) return MusicTheme.Results;
            int level = ActiveLevel; if (level <= 0) return MusicTheme.RegionUrban;
            var legs = LegsOf(level);
            int leg = IsNetClient ? _netLeg : 0;
            return leg >= 0 && leg < legs.Count ? CandidateAudio.ThemeOfRoute(legs[leg].Folder) : MusicTheme.RegionUrban;
        }

        /// <summary>Every frame: the sound switch, and the music candidates. Both off means nothing is created and nothing plays.</summary>
        void TickCandidateAudio(float dt)
        {
            if (Audio != null) Audio.SoundCandidates = SoundCandidates;      // the listener volume is 0 in automated runs: candidates stay silent there too
            bool on = MusicCandidates;
            if (on && _candidateMusic == null) _candidateMusic = CandidateMusic.Create(transform);
            if (_candidateMusic == null) return;
            ChaosLevel = ComputeChaos(); MusicThemeNow = ThemeNow();
            _candidateMusic.Tick(on, dt, ChaosLevel, MusicThemeNow, (Settings != null ? GameSettings.Volume01(Settings.Volumes[(int)AudioBusId.Music]) : 1f) * (Audio != null ? Audio.DuckGain(AudioBusId.Music) : 1f), Menu != null && Menu.Open);
        }

        public bool SoundCandidates { get; set; }
    }
}
