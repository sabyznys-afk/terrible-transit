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
    public sealed partial class GameAudio : MonoBehaviour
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
        readonly GameMixer _mixer = new GameMixer();
        /// <summary>H01: somebody is talking (voice chat, when it exists): music, effects and ambience are turned down.</summary>
        public bool VoiceSpeaking;
        public float DuckDb => _mixer.DuckDb;
        public float DuckGain(AudioBusId bus) => _mixer.Volume(bus) > 0f && _mixer.Volume(AudioBusId.Master) > 0f ? _mixer.Gain(bus) / (_mixer.Volume(AudioBusId.Master) * _mixer.Volume(bus)) : 1f;
        AudioBusId[] _voiceBus; bool _ducked;

        /// <summary>The sound is paused (a menu is open over the shift).</summary>
        public bool Paused;
        /// <summary>What the loops are asked to do now (for tests and for debugging without an audio device).</summary>
        public float EnginePitch { get; private set; } = 0.8f;
        public float EngineVolume { get; private set; }
        /// <summary>The engine has stopped (an empty tank, DR-0033): no engine sound.</summary>
        public bool EngineDead;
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
        public static bool AutomatedRun => DemoGame.UnderTestRunner || IsAutomated(System.Environment.GetCommandLineArgs(), Application.isBatchMode);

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
            _pool = new AudioSource[Voices]; _voiceIds = new int[Voices]; _voiceBus = new AudioBusId[Voices];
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
                + " listenerPause=" + AudioListener.pause + " mixer=gain-table master=" + Volume(AudioBusId.Master).ToString("0.00", inv) + " music=" + Volume(AudioBusId.Music).ToString("0.00", inv)
                + " sfx=" + Volume(AudioBusId.Sfx).ToString("0.00", inv) + " ambience=" + Volume(AudioBusId.Ambience).ToString("0.00", inv) + " ui=" + Volume(AudioBusId.Ui).ToString("0.00", inv)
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
        public void SetVolume(AudioBusId bus, float volume01) => _mixer.SetVolume(bus, volume01);
        public float Volume(AudioBusId bus) => _mixer.Volume(bus);
        /// <summary>What a source on this bus plays at: its own bus times the master, less any voice ducking.</summary>
        public float BusGain(AudioBusId bus) => _mixer.Gain(bus);

        /// <summary>Whether the quiet menu/depot bed is requested now, and its smoothed level 0..1 (for tests).</summary>
        public bool BedWanted { get; private set; }
        public float BedLevel => _bedLevel;
        /// <summary>H03: the adaptive music candidates are being heard: the placeholder menu/depot bed makes way for them.</summary>
        public bool ScoreSounding { get; set; }

        public void Apply(GameSettings s) { for (int i = 0; i < s.Volumes.Length && i <= (int)AudioBusId.VoiceChat; i++) SetVolume((AudioBusId)i, GameSettings.Volume01(s.Volumes[i])); }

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
        public bool Play(GameSound sound, Vector3? at = null) => Play(sound, null, at);

        /// <summary>H02: as above, but with the candidates on an action id with a file of its own is heard instead of the general sound (the caption stays the general one).</summary>
        public bool Play(GameSound sound, string actionId, Vector3? at = null)
        {
            Sounded?.Invoke(sound);
            var bus = sound == GameSound.UiClick ? AudioBusId.Ui : AudioBusId.Sfx;
            var candidate = SoundCandidates ? (actionId != null ? ActionClip(actionId, 0) : null) ?? CandidateFor(sound) : null;
            var clip = candidate != null ? candidate : _clips[sound];
            if (!StartVoice(clip, bus, Priority[(int)sound], at)) return false;
            if (candidate != null) CandidatePlays++;
            _played[sound] = Played(sound) + 1;
            return true;
        }

        bool StartVoice(AudioClip clip, AudioBusId bus, int priority, Vector3? at)
        {
            int id = _nextVoice++;
            if (!_limiter.TryStart(id, priority, out int evicted)) return false;
            if (evicted >= 0) for (int i = 0; i < Voices; i++) if (_voiceIds[i] == evicted) { _pool[i].Stop(); _voiceIds[i] = 0; }
            int slot = -1;
            for (int i = 0; i < Voices && slot < 0; i++) if (_voiceIds[i] == 0) slot = i;
            for (int i = 0; i < Voices && slot < 0; i++) if (!_pool[i].isPlaying) { _limiter.Stop(_voiceIds[i]); slot = i; }
            if (slot < 0) { _limiter.Stop(id); return false; }
            var s = _pool[slot]; _voiceIds[slot] = id; _voiceBus[slot] = bus;
            s.clip = clip; s.volume = BusGain(bus); s.pitch = 1f;
            if (at.HasValue) { s.transform.position = at.Value; s.spatialBlend = 1f; } else s.spatialBlend = 0f;
            s.Play();
            return true;
        }

        // ------------------------------------------------------------ H02/H04: sounds by action id (candidates only: nothing while the switch is off)
        public const float ActionRepeatSeconds = 0.12f, PassengerRepeatSeconds = 1f, ThresholdRepeatSeconds = 5f;
        // a speed or a temperature held at its limit crosses it again and again
        public static float RepeatSeconds(string id) =>
            id.StartsWith("sfx.station.driver.speed_") || id == "sfx.station.mechanic.fault_overheat" ? ThresholdRepeatSeconds
            : id.StartsWith("sfx.passenger.") ? PassengerRepeatSeconds : ActionRepeatSeconds;
        readonly Dictionary<string, AudioClip> _actionClips = new Dictionary<string, AudioClip>();
        readonly Dictionary<string, float> _actionAt = new Dictionary<string, float>();
        readonly Dictionary<int, int> _utterances = new Dictionary<int, int>();
        readonly ActionCueReader _actionReader = new ActionCueReader();
        readonly List<ActionCue> _actionCues = new List<ActionCue>();
        readonly List<GameSound> _replaced = new List<GameSound>();      // general sounds an action sound stood in for this read
        readonly CueSnapshot _snapshot = new CueSnapshot();
        AudioSource _sky; string _skyId;
        /// <summary>Where a passenger is heard from (by passenger id); null or no answer: flat.</summary>
        public System.Func<int, Vector3?> PassengerAt;
        /// <summary>Host: the attempt was failed, so the result screen's one star makes no star sound.</summary>
        public bool ShiftFailed;
        /// <summary>A client on a level that the host has not judged yet: the stars are not heard until it has.</summary>
        public bool StarsPending;
        /// <summary>Every action id a clip was started for, in order of first use, with the number of times (for tests and debugging).</summary>
        public readonly Dictionary<string, int> ActionsPlayed = new Dictionary<string, int>();

        static int ActionPriority(string id) =>
            id.StartsWith("bark.") || id.StartsWith("sfx.passenger.") ? 2 : id.StartsWith("sfx.station.") ? 4 : id.StartsWith("sfx.ui.") ? 7 : 6;

        AudioClip ActionClip(string actionId, int variant)
        {
            string stem = actionId.StartsWith("bark.") ? AudioActionIds.BarkFileStem(actionId.Substring(5), variant) : AudioActionIds.FileStem(actionId);
            if (!_actionClips.TryGetValue(stem, out var clip)) _actionClips[stem] = clip = CandidateAudio.Load(AudioActionIds.Folder(actionId) + "/" + stem + ".wav");
            return clip;
        }

        /// <summary>Play the sound of a catalogue action. False while the candidates are off, without a file, just played, or over the voice limit.</summary>
        public bool PlayAction(string actionId, Vector3? at = null, int variant = 1)
        {
            if (!SoundCandidates || actionId == null) return false;
            float now = Time.unscaledTime;
            if (_actionAt.TryGetValue(actionId, out float last) && now - last < RepeatSeconds(actionId)) return false;
            var clip = ActionClip(actionId, variant);
            var bus = actionId.StartsWith("sfx.ui.") ? AudioBusId.Ui : AudioBusId.Sfx;
            if (clip == null || !StartVoice(clip, bus, ActionPriority(actionId), at)) return false;
            _actionAt[actionId] = now; CandidatePlays++;
            ActionsPlayed.TryGetValue(actionId, out int n); ActionsPlayed[actionId] = n + 1;
            return true;
        }

        /// <summary>The ambience bed of the level's sky (null: none). Heard in a shift only, with the candidates on.</summary>
        public void SetSky(string actionId) => _skyId = actionId;

        void DriveSky(bool on)
        {
            var clip = on && SoundCandidates && _skyId != null ? ActionClip(_skyId, 1) : null;
            if (_sky == null) { if (clip == null) return; _sky = Source("sky", true); }
            if (clip != null && _sky.clip != clip) { _sky.Stop(); _sky.clip = clip; }
            Drive(_sky, clip != null, 0.6f * BusGain(AudioBusId.Ambience), 1f);
        }

        /// <summary>A new shift starts: what differs from the old one is not an action of anybody.</summary>
        public void NewShift() => _actionReader.Reset();

        // the general sound is not played, but it still counts as asked for: the captions listen to that
        void Replace(GameSound sound) { if (_events.Remove(sound)) _replaced.Add(sound); }

        void ReadActions(ShiftView v, float dt)
        {
            _replaced.Clear();
            if (!SoundCandidates || v.AwaitingHost) { _actionReader.Reset(); return; }
            _snapshot.Failed = ShiftFailed; CandidateAudio.Fill(_snapshot, v);
            if (StarsPending) _snapshot.Stars = 0;
            _actionCues.Clear(); _actionReader.Read(_snapshot, dt, _actionCues);
            foreach (var cue in _actionCues)
            {
                int variant = 1;
                if (cue.Id.StartsWith("bark."))
                {
                    _utterances.TryGetValue(cue.Passenger, out int u); _utterances[cue.Passenger] = u + 1;
                    variant = BarkNameMap.PickVariant(cue.Passenger, u);
                }
                Vector3? at = cue.Passenger >= 0 ? PassengerAt?.Invoke(cue.Passenger) : null;
                // where an action has a sound of its own, the general sound of the same moment is left out
                if (PlayAction(cue.Id, at, variant))
                {
                    if (cue.Id.StartsWith("sfx.road.") && cue.Id.EndsWith(".warn")) Replace(GameSound.RoadWarn);
                    else if (cue.Id.StartsWith("sfx.road.") && cue.Id.EndsWith(".hit")) Replace(GameSound.RoadHit);
                    else if (cue.Id == "sfx.station.mechanic.fault_fuse") Replace(GameSound.Fuse);
                }
            }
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
            _mixer.Update(VoiceSpeaking, Time.unscaledDeltaTime);
            bool ducked = _mixer.DuckDb < -0.01f;
            if (ducked || _ducked) for (int i = 0; i < Voices; i++) if (_voiceIds[i] != 0) _pool[i].volume = BusGain(_voiceBus[i]);
            _ducked = ducked;
            if (inShift && !_loggedShift) { _loggedShift = true; Debug.Log(StateLine("shift")); }
            if (!inShift) { _cues.Reset(); _steps.Reset(); _actionReader.Reset(); _hasLastMps = false; DriveSky(false); Loops(null, 0f, dt); return; }

            _events.Clear(); _cues.Read(v, _events);
            ReadActions(v, dt);
            foreach (var e in _events) Play(e);
            foreach (var e in _replaced) { Sounded?.Invoke(e); _played[e] = Played(e) + 1; }
            DriveSky(!Paused);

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
            EngineVolume = on && !EngineDead ? volume : 0f;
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
            BedWanted = v == null && !ScoreSounding;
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
