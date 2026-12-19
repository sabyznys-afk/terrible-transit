using System;
using System.Collections.Generic;
using System.IO;
using TerribleTransit.Audio;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// A07: loads the generated audio CANDIDATES (Assets/Audio/Candidates, 16 bit PCM WAV) from disk at run time, so that nothing has to be
    /// imported or referenced by the scene. Everything is silent and safe when a file is missing, is a Git LFS pointer, or is not 16 bit PCM:
    /// the loaders return null and the caller falls back to what it had. Nothing here is approved audio.
    /// A player build does not contain these files unless they are copied to StreamingAssets/AudioCandidates (not done by the build yet).
    /// </summary>
    public static class CandidateAudio
    {
        /// <summary>Folders searched in this order; tests may put their own first.</summary>
        public static readonly List<string> Roots = new List<string>();

        static IEnumerable<string> SearchRoots()
        {
            foreach (var r in Roots) yield return r;
            yield return Path.Combine(Application.streamingAssetsPath, "AudioCandidates");
            yield return Path.Combine(Application.dataPath, "Audio", "Candidates");
        }

        /// <summary>Full path of "music/music_city_base.wav" style relative paths, or null when no root has the file.</summary>
        public static string Find(string relative)
        {
            foreach (var root in SearchRoots())
            {
                try { var p = Path.Combine(root, relative); if (File.Exists(p)) return p; }
                catch (ArgumentException) { }
            }
            return null;
        }

        public static bool Exists(string relative) => Find(relative) != null;

        /// <summary>Parses a RIFF/WAVE file of 16 bit PCM. False (never a throw) for anything else, a damaged or truncated file included.</summary>
        public static bool TryParseWav(byte[] data, out float[] samples, out int channels, out int sampleRate)
        {
            samples = null; channels = 0; sampleRate = 0;
            if (data == null || data.Length < 44 || data[0] != 'R' || data[1] != 'I' || data[2] != 'F' || data[3] != 'F' || data[8] != 'W' || data[9] != 'A' || data[10] != 'V' || data[11] != 'E') return false;
            int pos = 12; int format = 0, bits = 0; int dataAt = -1, dataLen = 0;
            while (pos + 8 <= data.Length)
            {
                int len = BitConverter.ToInt32(data, pos + 4);
                if (len < 0) return false;
                bool isFmt = data[pos] == 'f' && data[pos + 1] == 'm' && data[pos + 2] == 't' && data[pos + 3] == ' ';
                bool isData = data[pos] == 'd' && data[pos + 1] == 'a' && data[pos + 2] == 't' && data[pos + 3] == 'a';
                if (isFmt && len >= 16 && pos + 8 + 16 <= data.Length)
                {
                    format = BitConverter.ToInt16(data, pos + 8); channels = BitConverter.ToInt16(data, pos + 10);
                    sampleRate = BitConverter.ToInt32(data, pos + 12); bits = BitConverter.ToInt16(data, pos + 22);
                }
                else if (isData) { dataAt = pos + 8; dataLen = Math.Min(len, data.Length - dataAt); break; }
                long next = (long)pos + 8 + len + (len & 1);
                if (next > data.Length) break;
                pos = (int)next;
            }
            if (format != 1 || bits != 16 || channels < 1 || channels > 2 || sampleRate < 8000 || sampleRate > 192000 || dataAt < 0 || dataLen < 2) return false;
            int count = dataLen / 2 / channels * channels;
            if (count <= 0) return false;
            samples = new float[count];
            for (int i = 0; i < count; i++) samples[i] = BitConverter.ToInt16(data, dataAt + i * 2) / 32768f;
            return true;
        }

        /// <summary>The clip of a candidate file, or null.</summary>
        public static AudioClip Load(string relative)
        {
            string path = Find(relative);
            if (path == null) return null;
            try
            {
                if (!TryParseWav(File.ReadAllBytes(path), out var samples, out int channels, out int rate)) return null;
                var clip = AudioClip.Create(Path.GetFileNameWithoutExtension(path), samples.Length / channels, channels, rate, false);
                clip.SetData(samples, 0);
                return clip;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return null; }
        }

        // names once: Enum.ToString every frame would allocate
        static readonly string[] RoadKinds = Enum.GetNames(typeof(ShiftEventKind));
        static string RoadKind(byte kind) => kind < RoadKinds.Length ? RoadKinds[kind] : null;

        /// <summary>H02: what the action cues need from the view a screen shows (the same on the host and on a client).</summary>
        public static void Fill(CueSnapshot s, ShiftView v)
        {
            s.Dispute = v.Dispute; s.FuseBlown = v.FuseBlown; s.Overheating = v.Overheating; s.DoorJammed = v.Door == TerribleTransit.Stations.DoorState.Jammed;
            s.Promoted = v.Promoted; s.Heat = v.Heat; s.Fuel = v.Fuel; s.Tyres = v.Tyres; s.Music = (int)v.Music; s.Delivered = v.Delivered; s.Fares = v.Fares; s.Missed = v.Missed;
            s.FareQueue = v.FareQueue; s.DisputesLost = v.DisputesLost; s.RoofItems = v.RoofItems; s.Unstrapped = v.Unstrapped; s.RoofLost = v.RoofLost;
            s.Stamps = v.Stamps; s.Stars = v.Stars; s.NextStop = v.NextStop; s.BagKnocks = v.BagKnocks; s.LastKnockId = v.LastKnockId;
            s.RoadWarnings = v.RoadWarnings; s.RoadHits = v.RoadHits; s.RoadAvoids = v.RoadAvoids;
            s.LastWarnKind = RoadKind(v.LastWarnKind); s.LastHitKind = RoadKind(v.LastHitKind);
            int crewed = 0; for (int i = 0; i < v.Operators.Length; i++) if (v.Operators[i] != 0) crewed |= 1 << i; s.CrewedStations = crewed;
            s.Passengers.Clear();
            foreach (var p in v.Passengers) s.Passengers.Add(new CuePassenger { Id = p.Id, Archetype = ShiftView.ArchetypeName(p.Archetype), State = (int)p.State, Aboard = p.Stop < 0 });
        }

        // ------------------------------------------------------------ music
        public static readonly string[] MusicLayers = { "base", "rhythm", "tension", "chaos" };

        /// <summary>Theme id of the stem file names (Documentation/AUDIO_MUSIC_STEMS_MANIFEST.json); null for Silent.</summary>
        public static string MusicId(MusicTheme theme)
        {
            switch (theme)
            {
                case MusicTheme.Garage: return "garage";
                case MusicTheme.RegionUrban: return "city";
                case MusicTheme.RegionHighway: return "coast";
                case MusicTheme.RegionHills: return "highland";
                case MusicTheme.Results: return "results";
                default: return null;
            }
        }

        public static string MusicFile(MusicTheme theme, int layer) => "music/music_" + MusicId(theme) + "_" + MusicLayers[layer] + ".wav";

        /// <summary>The theme of a route folder (Stage2/RouteC_Harbour ...): hills, coast or the city by default.</summary>
        public static MusicTheme ThemeOfRoute(string folder)
        {
            string f = (folder ?? "").ToLowerInvariant();
            if (f.Contains("hill") || f.Contains("ridge") || f.Contains("quarry")) return MusicTheme.RegionHills;
            if (f.Contains("harbo") || f.Contains("intercity") || f.Contains("coast")) return MusicTheme.RegionHighway;
            return MusicTheme.RegionUrban;
        }

        // ------------------------------------------------------------ sounds
        /// <summary>Registers the candidate file of every GameSound that has one: action id sfx.game.&lt;snake&gt; to the clip stem sfx_game_&lt;snake&gt;.</summary>
        public static ActionSoundBank GameSoundBank()
        {
            var bank = new ActionSoundBank();
            foreach (GameSound s in Enum.GetValues(typeof(GameSound)))
            {
                string id = AudioActionIds.GameSound(s.ToString());
                if (Exists("game/" + AudioActionIds.FileStem(id) + ".wav")) bank.Register(id, AudioActionIds.FileStem(id));
            }
            return bank;
        }
    }

    /// <summary>
    /// A07: plays the adaptive music candidates (<see cref="MusicDirector"/>, five themes of four stems) when switched on. Driven by the chaos level and the
    /// theme the game asks for, never by a timer. A theme whose files cannot be loaded is skipped by the director (silence, never an error).
    /// All 4 stems of a theme start on one dspTime, so they stay in step.
    /// </summary>
    public sealed class CandidateMusic : MonoBehaviour
    {
        public const float StartDelaySeconds = 0.15f;
        readonly Dictionary<MusicTheme, AudioClip[]> _clips = new Dictionary<MusicTheme, AudioClip[]>();
        readonly HashSet<MusicTheme> _missing = new HashSet<MusicTheme>();
        readonly Dictionary<MusicTheme, AudioSource[]> _sources = new Dictionary<MusicTheme, AudioSource[]>();
        readonly List<MusicTheme> _scratch = new List<MusicTheme>();
        public MusicDirector Director { get; private set; }
        // H03: what the game knows beyond the arguments of Tick, set every frame by DemoGame.SyncActionAudio
        /// <summary>Asked for instead of the theme given to <see cref="Tick"/> (the results, a free-drive line outside the city); null: no override.</summary>
        public MusicTheme? ThemeOverride;
        /// <summary>The chaos is at least this (a joined player reads it from the replicated view).</summary>
        public float ChaosFloor;
        /// <summary>The menu on screen is one the music belongs to (the results page): it plays on, on real time.</summary>
        public bool KeepPlaying;
        /// <summary>The theme and the chaos level last given to the director.</summary>
        public MusicTheme Requested { get; private set; }
        public float Chaos { get; private set; }
        /// <summary>Stems are up and not paused.</summary>
        public bool Sounding => _sources.Count > 0 && !_paused;
        bool _paused;
        /// <summary>The theme that is, or is about to be, heard; Silent when off.</summary>
        public MusicTheme Playing => Director == null ? MusicTheme.Silent : Director.Current;
        public int ActiveSources { get { int n = 0; foreach (var set in _sources.Values) foreach (var s in set) if (s != null && s.isPlaying) n++; return n; } }
        /// <summary>The themes that could not be loaded (files missing or unreadable).</summary>
        public int MissingThemes => _missing.Count;

        public static CandidateMusic Create(Transform parent)
        {
            var m = new GameObject("MusicCandidates").AddComponent<CandidateMusic>(); m.transform.SetParent(parent, false);
            m.Director = new MusicDirector(m.HasClips);
            return m;
        }

        bool HasClips(MusicTheme theme)
        {
            if (_clips.ContainsKey(theme)) return true;
            if (_missing.Contains(theme)) return false;
            var set = new AudioClip[MusicDirector.LayerCount];
            for (int i = 0; i < set.Length; i++)
            {
                set[i] = CandidateAudio.Load(CandidateAudio.MusicFile(theme, i));
                if (set[i] == null) { foreach (var c in set) if (c != null) Destroy(c); _missing.Add(theme); return false; }
            }
            _clips[theme] = set; return true;
        }

        /// <summary>Call once per frame. <paramref name="on"/> false stops everything (the director keeps its state).</summary>
        public void Tick(bool on, float dt, float chaos01, MusicTheme theme, float volume01, bool paused)
        {
            if (!on || Director == null) { StopAll(); return; }
            if (KeepPlaying) { paused = false; dt = Time.unscaledDeltaTime; }      // the world (and its delta time) stands still behind a menu
            _paused = paused;
            Requested = ThemeOverride ?? theme; Chaos = Mathf.Max(chaos01, ChaosFloor);
            Director.UserVolume = volume01;
            Director.RequestTheme(Requested);
            if (!paused) Director.Update(dt, Chaos);
            var mix = Director.Mix();
            _scratch.Clear();
            if (mix.Current != MusicTheme.Silent) _scratch.Add(mix.Current);
            if (mix.Outgoing != MusicTheme.Silent && mix.Outgoing != mix.Current) _scratch.Add(mix.Outgoing);
            // themes no longer heard give their voices back
            var done = new List<MusicTheme>();
            foreach (var key in _sources.Keys) if (!_scratch.Contains(key)) done.Add(key);
            foreach (var key in done) Drop(key);
            foreach (var t in _scratch)
            {
                if (!_sources.TryGetValue(t, out var set)) set = StartTheme(t);
                if (set == null) continue;
                bool outgoing = t == mix.Outgoing && t != mix.Current;
                for (int i = 0; i < set.Length; i++)
                {
                    set[i].volume = Director.StemGain(outgoing, i, 1f);
                    if (paused && set[i].isPlaying) set[i].Pause(); else if (!paused) set[i].UnPause();
                }
            }
        }

        AudioSource[] StartTheme(MusicTheme theme)
        {
            if (!_clips.TryGetValue(theme, out var clips)) return null;
            var set = new AudioSource[clips.Length]; double at = AudioSettings.dspTime + StartDelaySeconds;
            for (int i = 0; i < set.Length; i++)
            {
                var s = new GameObject("stem_" + CandidateAudio.MusicId(theme) + "_" + CandidateAudio.MusicLayers[i]).AddComponent<AudioSource>();
                s.transform.SetParent(transform, false);
                s.playOnAwake = false; s.loop = true; s.spatialBlend = 0f; s.clip = clips[i]; s.volume = 0f;
                s.PlayScheduled(at); set[i] = s;
            }
            _sources[theme] = set; return set;
        }

        void Drop(MusicTheme theme)
        {
            if (_sources.TryGetValue(theme, out var set)) foreach (var s in set) if (s != null) Destroy(s.gameObject);
            _sources.Remove(theme);
        }

        void StopAll()
        {
            if (_sources.Count == 0) return;
            var keys = new List<MusicTheme>(_sources.Keys);
            foreach (var k in keys) Drop(k);
        }
    }
}
