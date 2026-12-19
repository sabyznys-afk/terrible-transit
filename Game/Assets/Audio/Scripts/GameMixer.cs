namespace TerribleTransit.Audio
{
    /// <summary>
    /// H01: the game's mixer as plain numbers, so it can be tested and rendered without an engine or an audio device: one volume per
    /// <see cref="AudioBusId"/> group, the master on top, and voice ducking on the duckable groups. A Unity AudioMixer asset can replace it later.
    /// </summary>
    public sealed class GameMixer
    {
        readonly float[] _volume = { 1f, 1f, 1f, 1f, 1f, 1f };      // by AudioBusId, 0..1
        readonly DuckingController _duck = new DuckingController();
        /// <summary>How far the duckable groups are turned down now, dB (0 or negative).</summary>
        public float DuckDb => _duck.CurrentDb;

        public void SetVolume(AudioBusId bus, float volume01) => _volume[(int)bus] = float.IsNaN(volume01) || volume01 < 0f ? 0f : volume01 > 1f ? 1f : volume01;
        public float Volume(AudioBusId bus) => _volume[(int)bus];
        /// <summary>Advance the ducking. <paramref name="someoneSpeaking"/> is the voice chat (or any voice that must stay on top).</summary>
        public void Update(bool someoneSpeaking, float dt) => _duck.Update(someoneSpeaking, dt);
        /// <summary>What a source on this group plays at.</summary>
        public float Gain(AudioBusId bus) => (bus == AudioBusId.Master ? _volume[0] : _volume[0] * _volume[(int)bus]) * _duck.GainFor(bus);
    }
}
