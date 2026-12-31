using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// EX-A: the little the atmosphere layer (<see cref="AtmosphereAudio"/>) needs from inside <see cref="GameAudio"/>: the bus's own
    /// engine and door clips in place of the placeholders, the placeholder street hum turned off while a district is heard, and a
    /// voice from the shared pool for its one-shots.
    /// </summary>
    public sealed partial class GameAudio
    {
        AudioClip _plainEngine, _plainDoorOpen, _plainDoorClose;

        /// <summary>The engine loop now in use, and the door sounds (for tests and debugging).</summary>
        public AudioClip EngineClip => _engine != null ? _engine.clip : null;
        public AudioClip DoorClip(bool open) => _clips[open ? GameSound.DoorOpen : GameSound.DoorClose];

        /// <summary>The engine of this bus; null puts the placeholder back.</summary>
        public void SetEngineClip(AudioClip clip)
        {
            if (_plainEngine == null) _plainEngine = _engine.clip;
            var next = clip != null ? clip : _plainEngine;
            if (_engine.clip == next) return;
            _engine.Stop(); _engine.clip = next;      // the next Tick starts it again
        }

        /// <summary>The doors of this bus; null puts the placeholder back.</summary>
        public void SetDoorClips(AudioClip open, AudioClip close)
        {
            if (_plainDoorOpen == null) { _plainDoorOpen = _clips[GameSound.DoorOpen]; _plainDoorClose = _clips[GameSound.DoorClose]; }
            _clips[GameSound.DoorOpen] = open != null ? open : _plainDoorOpen;
            _clips[GameSound.DoorClose] = close != null ? close : _plainDoorClose;
        }

        /// <summary>The placeholder street hum, silenced while the district's own ambience is playing.</summary>
        public bool StreetHumMuted { get => _ambience.mute; set => _ambience.mute = value; }

        /// <summary>The level's rain sky (a candidate bed) is being heard: the atmosphere then leaves out its own rain.</summary>
        public bool RainSkyHeard => _sky != null && _sky.isPlaying && _skyId != null && _skyId.Contains("rain");

        /// <summary>A one-shot of the atmosphere on a voice of the shared pool; false when the voice limit refused it.</summary>
        public bool PlayExtra(AudioClip clip, int priority, Vector3? at = null) =>
            clip != null && StartVoice(clip, TerribleTransit.Audio.AudioBusId.Sfx, priority, at);
    }
}
