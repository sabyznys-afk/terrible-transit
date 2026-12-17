using System.Collections.Generic;
using TerribleTransit.Audio;
using TerribleTransit.Contracts;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// The game's sound: a mixer with one gain per <see cref="AudioBusId"/> (names as in the audio architecture; a Unity AudioMixer
    /// asset can replace the gains later), a pool of voices limited by <see cref="VoiceLimiter"/>, the looping engine, street and
    /// radio beds, and the event sounds. Sounds come from <see cref="AudioCues"/> over the replicated view, so a joined player hears
    /// what the host's shift does without any sound message. All clips are PLACEHOLDERS (<see cref="PlaceholderSounds"/>).
    /// </summary>
    public sealed class GameAudio : MonoBehaviour
    {
        public const int Voices = 12;
        static readonly int[] Priority = { 6, 6, 4, 5, 5, 6, 5, 5, 7, 3, 8, 1, 4, 7, 3, 7, 6, 3 };       // by GameSound (Thud, RoadWarn, RoadHit, BagWhoosh appended)

        readonly Dictionary<GameSound, AudioClip> _clips = new Dictionary<GameSound, AudioClip>();
        readonly Dictionary<GameLoop, AudioClip> _loops = new Dictionary<GameLoop, AudioClip>();
        readonly Dictionary<GameSound, int> _played = new Dictionary<GameSound, int>();
        readonly AudioCues _cues = new AudioCues();
        readonly FootstepCues _steps = new FootstepCues();
        readonly List<GameSound> _events = new List<GameSound>();
        readonly List<ulong> _stepping = new List<ulong>();
        readonly VoiceLimiter _limiter = new VoiceLimiter(Voices);
        AudioSource[] _pool; int[] _voiceIds; int _nextVoice = 1;
        AudioSource _engine, _ambience, _music, _bed;
        float _bedLevel; bool _loggedShift;
        static bool _loggedStart;
        readonly float[] _volume = { 1f, 1f, 1f, 1f, 1f, 1f };      // by AudioBusId, 0..1

        /// <summary>The sound is paused (a menu is open over the shift).</summary>
        public bool Paused;
        /// <summary>What the loops are asked to do now (for tests and for debugging without an audio device).</summary>
        public float EnginePitch { get; private set; } = 0.8f;
        public float EngineVolume { get; private set; }
        public GameLoop? MusicPlaying { get; private set; }
        /// <summary>Where the music loop is, seconds (it must not fall back to 0 when a menu closes).</summary>
        public float PlaybackTime { get; private set; }
        public int ActiveVoices => _limiter.Active;
        /// <summary>Engine load now, -1 (braking) .. 1 (full throttle): the smoothed acceleration of the bus. For tests and debugging.</summary>
        public float EngineLoad { get; private set; }
        /// <summary>Entries in the priority table; must equal the number of <see cref="GameSound"/> values (a test checks it).</summary>
        public static int PriorityCount => Priority.Length;
        public const float FullThrottleMps2 = 3f, LoadSmoothSeconds = 0.25f;
        float _lastMps; bool _hasLastMps;

        public static GameAudio Create(Transform parent)
        {
            var a = new GameObject("Audio").AddComponent<GameAudio>(); a.transform.SetParent(parent, false);
            return a;
        }

        /// <summary>Automated runs (batch mode, any -tt argument, or -mute) never make a sound: the owner's speakers stay quiet during checks.</summary>
        public static bool AutomatedRun => IsAutomated(System.Environment.GetCommandLineArgs(), Application.isBatchMode);

        /// <summary>The mute rule as a pure function: batch mode, -mute or any -tt argument. A normal launch (no such argument) is never muted.</summary>
        public static bool IsAutomated(string[] args, bool batchMode)
        {
            if (batchMode) return true;
            if (args != null) foreach (var a in args) if (a == "-mute" || a != null && a.StartsWith("-tt")) return true;
            return false;
        }

        void Awake()
        {
            if (AutomatedRun) AudioListener.volume = 0f;
            else { AudioListener.volume = 1f; AudioListener.pause = false; }      // a normal launch is never muted by the game
            foreach (var s in PlaceholderSounds.AllSounds()) _clips[s] = PlaceholderSounds.Clip(s);
            foreach (var l in PlaceholderSounds.AllLoops()) _loops[l] = PlaceholderSounds.Clip(l);
            _pool = new AudioSource[Voices]; _voiceIds = new int[Voices];
            for (int i = 0; i < Voices; i++) _pool[i] = Source("voice" + i, false);
            _engine = Source("engine", true); _engine.clip = _loops[GameLoop.Engine];
            _ambience = Source("ambience", true); _ambience.clip = _loops[GameLoop.Ambience];
            _music = Source("music", true);
            _bed = Source("bed", true); _bed.clip = _loops[GameLoop.MenuBed];
        }

        void Start()
        {
            if (_loggedStart) return;
            _loggedStart = true;
            Debug.Log(StateLine("start"));
            if (!AutomatedRun && (AudioListenerCount() == 0 || AudioListener.volume <= 0f)) Debug.LogError("[audio] no enabled AudioListener or the master listener volume is 0: the game would be silent");
        }

        static int AudioListenerCount()
        {
            int n = 0;
            foreach (var l in FindObjectsByType<AudioListener>(FindObjectsSortMode.None)) if (l.enabled && l.gameObject.activeInHierarchy) n++;
            return n;
        }

        /// <summary>One line of audio state for the player log ("[audio] ..."): enough to tell a game-side silence from a device-side one.</summary>
        public string StateLine(string where)
        {
            var cfg = AudioSettings.GetConfiguration();
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            return "[audio] " + where + " automated=" + AutomatedRun + " listeners=" + AudioListenerCount() + " listenerVolume=" + AudioListener.volume.ToString("0.00", inv)
                + " listenerPause=" + AudioListener.pause + " mixer=gain-table master=" + _volume[0].ToString("0.00", inv) + " music=" + _volume[1].ToString("0.00", inv)
                + " sfx=" + _volume[2].ToString("0.00", inv) + " ambience=" + _volume[3].ToString("0.00", inv) + " ui=" + _volume[4].ToString("0.00", inv)
                + " config=" + cfg.sampleRate + "Hz/" + cfg.speakerMode + "/dsp" + cfg.dspBufferSize + "/voices" + cfg.numRealVoices + "+" + cfg.numVirtualVoices
                + " output=" + AudioSettings.outputSampleRate + "Hz/" + AudioSettings.driverCapabilities + " clips=" + _clips.Count + "+" + _loops.Count;
        }

        AudioSource Source(string name, bool loop)
        {
            var s = new GameObject(name).AddComponent<AudioSource>(); s.transform.SetParent(transform, false);
            s.playOnAwake = false; s.loop = loop; s.spatialBlend = 0f; s.dopplerLevel = 0f; s.rolloffMode = AudioRolloffMode.Linear; s.minDistance = 2f; s.maxDistance = 25f;
            return s;
        }

        // ------------------------------------------------------------ mixer
        /// <summary>Set one bus, 0..1.</summary>
        public void SetVolume(AudioBusId bus, float volume01) => _volume[(int)bus] = float.IsNaN(volume01) ? 0f : Mathf.Clamp01(volume01);
        public float Volume(AudioBusId bus) => _volume[(int)bus];
        /// <summary>What a source on this bus plays at: its own bus times the master.</summary>
        public float BusGain(AudioBusId bus) => bus == AudioBusId.Master ? _volume[0] : _volume[0] * _volume[(int)bus];

        /// <summary>Whether the quiet menu/depot bed is requested now, and its smoothed level 0..1 (for tests).</summary>
        public bool BedWanted { get; private set; }
        public float BedLevel => _bedLevel;

        public void Apply(GameSettings s) { for (int i = 0; i < _volume.Length; i++) _volume[i] = GameSettings.Volume01(s.Volumes[i]); }

        // ------------------------------------------------------------ one-shots
        // A07: the generated sound candidates, only when switched on (Settings: off by default). A sound without a candidate file keeps its placeholder.
        public bool SoundCandidates { get; set; }
        TerribleTransit.Audio.ActionSoundBank _candidateBank;
        readonly Dictionary<GameSound, AudioClip> _candidateClips = new Dictionary<GameSound, AudioClip>();
        /// <summary>How many one-shots were played from a candidate file (for tests; 0 while the switch is off).</summary>
        public int CandidatePlays { get; private set; }

        AudioClip CandidateFor(GameSound sound)
        {
            if (_candidateClips.TryGetValue(sound, out var c)) return c;
            if (_candidateBank == null) _candidateBank = CandidateAudio.GameSoundBank();
            string id = TerribleTransit.Audio.AudioActionIds.GameSound(sound.ToString());
            if (_candidateBank.TryResolve(id, 0, out var stem)) c = CandidateAudio.Load("game/" + stem + ".wav");
            _candidateClips[sound] = c; return c;
        }

        public int Played(GameSound sound) => _played.TryGetValue(sound, out int n) ? n : 0;

        /// <summary>A sound was asked for (also when the voice limit drops it): what the captions listen to.</summary>
        public event System.Action<GameSound> Sounded;

        /// <summary>Play an event sound; at a world position it is heard from there, otherwise it is flat. False when the voice limit refused it.</summary>
        public bool Play(GameSound sound, Vector3? at = null)
        {
            Sounded?.Invoke(sound);
            var bus = sound == GameSound.UiClick ? AudioBusId.Ui : AudioBusId.Sfx;
            int id = _nextVoice++;
            if (!_limiter.TryStart(id, Priority[(int)sound], out int evicted)) return false;
            if (evicted >= 0) for (int i = 0; i < Voices; i++) if (_voiceIds[i] == evicted) { _pool[i].Stop(); _voiceIds[i] = 0; }
            int slot = -1;
            for (int i = 0; i < Voices && slot < 0; i++) if (_voiceIds[i] == 0) slot = i;
            for (int i = 0; i < Voices && slot < 0; i++) if (!_pool[i].isPlaying) { _limiter.Stop(_voiceIds[i]); slot = i; }
            if (slot < 0) { _limiter.Stop(id); return false; }
            var s = _pool[slot]; _voiceIds[slot] = id;
            var candidate = SoundCandidates ? CandidateFor(sound) : null;
            if (candidate != null) CandidatePlays++;
            s.clip = candidate != null ? candidate : _clips[sound]; s.volume = BusGain(bus); s.pitch = 1f;
            if (at.HasValue) { s.transform.position = at.Value; s.spatialBlend = 1f; } else s.spatialBlend = 0f;
            s.Play(); _played[sound] = Played(sound) + 1;
            return true;
        }

        // a voice whose clip has ended is free again
        void Release()
        {
            for (int i = 0; i < Voices; i++)
                if (_voiceIds[i] != 0 && !_pool[i].isPlaying) { _limiter.Stop(_voiceIds[i]); _voiceIds[i] = 0; }
        }

        // ------------------------------------------------------------ the shift
        /// <summary>Call once per frame with what the screen shows. <paramref name="busBody"/> places the footsteps.</summary>
        public void Tick(ShiftView v, Transform busBody, PlayerId me, float dt, bool inShift, float floorY)
        {
            if (AutomatedRun && AudioListener.volume != 0f) AudioListener.volume = 0f;
            Release();
            if (inShift && !_loggedShift) { _loggedShift = true; Debug.Log(StateLine("shift")); }
            if (!inShift) { _cues.Reset(); _steps.Reset(); _hasLastMps = false; Loops(null, 0f, dt); return; }

            _events.Clear(); _cues.Read(v, _events);
            foreach (var e in _events) Play(e);

            _stepping.Clear(); _steps.Read(v, dt, _stepping);
            foreach (var who in _stepping)
            {
                if (!v.TryCrew(who, out var c)) continue;
                if (who == me.Value) Play(GameSound.Footstep);
                else Play(GameSound.Footstep, busBody.TransformPoint(new Vector3(c.X, floorY, c.Z)));
            }
            Loops(v, v.SpeedKph / 3.6f, dt);
        }

        /// <summary>Call once per frame where no shift is on screen (the depot yard, which DemoGame's shift update skips): voices are freed and the bed plays.</summary>
        public void TickIdle(float dt) => Tick(null, null, default, dt, false, 0f);

        /// <summary>
        /// The engine's target pitch and volume: the speed curve as before, plus the load. Pushing (load &gt; 0) revs it up and makes it
        /// louder; braking (load &lt; 0) lets it fall a little. A blown fuse stays at the old low volume. Pure, so a test can call it.
        /// </summary>
        public static void EngineResponse(float speedMps, float loadMinus1To1, bool fuseBlown, out float pitch, out float volume)
        {
            float speed01 = Mathf.Clamp01(float.IsNaN(speedMps) ? 0f : speedMps / 18f), load = float.IsNaN(loadMinus1To1) ? 0f : Mathf.Clamp(loadMinus1To1, -1f, 1f);
            pitch = Mathf.Clamp(Mathf.Lerp(0.8f, 2.0f, speed01) + 0.18f * load, 0.6f, 2.2f);
            volume = fuseBlown ? 0.2f : Mathf.Clamp01(0.4f + 0.45f * speed01 + 0.15f * Mathf.Max(load, 0f) - 0.05f * Mathf.Max(-load, 0f));
        }

        void Loops(ShiftView v, float speedMps, float dt)
        {
            bool on = v != null && !Paused;
            // load = smoothed acceleration; no allocation, one exponential per frame. The first frame after a menu or restart only sets the baseline.
            if (v == null || !_hasLastMps) { EngineLoad = 0f; }
            else if (dt > 0f)
            {
                float accel = Mathf.Clamp((speedMps - _lastMps) / dt / FullThrottleMps2, -1f, 1f);
                EngineLoad = Mathf.Lerp(EngineLoad, float.IsNaN(accel) ? 0f : accel, 1f - Mathf.Exp(-dt / LoadSmoothSeconds));
            }
            _lastMps = speedMps; _hasLastMps = v != null;
            float speed01 = Mathf.Clamp01(speedMps / 18f);
            EngineResponse(speedMps, EngineLoad, v != null && v.FuseBlown, out float pitch, out float volume);
            EnginePitch = pitch;
            EngineVolume = on ? volume : 0f;
            Drive(_engine, on, EngineVolume * BusGain(AudioBusId.Sfx), EnginePitch);
            Drive(_ambience, on, (0.7f + 0.3f * speed01) * BusGain(AudioBusId.Ambience), 1f);

            // the tune keeps its place while a menu is open: only a change of setting (or leaving the shift) stops it
            bool inShift = v != null;
            GameLoop? tune = inShift && v.Music == TerribleTransit.Stations.EntertainerMode.Radio ? GameLoop.Radio : inShift && v.Music == TerribleTransit.Stations.EntertainerMode.Karaoke ? GameLoop.Karaoke : (GameLoop?)null;
            if (tune != MusicPlaying)
            {
                MusicPlaying = tune; _music.Stop();
                if (tune.HasValue) { _music.clip = _loops[tune.Value]; _music.Play(); }
            }
            if (tune.HasValue) { if (Paused && _music.isPlaying) _music.Pause(); else if (!Paused) _music.UnPause(); }
            PlaybackTime = _music.clip != null && (tune.HasValue || _music.isPlaying) ? _music.time : 0f;      // reading time of a source without a clip logs a warning every frame
            _music.volume = 0.8f * BusGain(AudioBusId.Music);

            // the bed under the title, menus and depot: fades in and out on real time (the world is frozen behind a menu)
            BedWanted = v == null;
            _bedLevel = Mathf.MoveTowards(_bedLevel, BedWanted ? 1f : 0f, Time.unscaledDeltaTime * 1.5f);
            Drive(_bed, _bedLevel > 0.001f, 0.5f * _bedLevel * BusGain(AudioBusId.Music), 1f);
        }

        static void Drive(AudioSource s, bool on, float volume, float pitch)
        {
            s.volume = volume; s.pitch = pitch;
            if (on && !s.isPlaying) s.Play(); else if (!on && s.isPlaying) s.Pause();
        }
    }
}
