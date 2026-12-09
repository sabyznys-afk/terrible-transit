using System;
using System.Collections.Generic;

namespace TerribleTransit.Audio
{
    /// <summary>Mixer groups. Unity AudioMixer assets later mirror these names 1:1.</summary>
    public enum AudioBusId { Master, Music, Sfx, Ambience, Ui, VoiceChat }

    public static class AudioDefaults
    {
        public const int MaxVoices = 32;                 // simultaneous one-shot voices (placeholder budget, tune on target hardware)
        public const float DuckDepthDb = -12f;           // music/sfx/ambience attenuation while someone speaks
        public const float DuckAttackSec = 0.05f, DuckReleaseSec = 0.4f;
        public static bool IsDuckable(AudioBusId b) => b == AudioBusId.Music || b == AudioBusId.Sfx || b == AudioBusId.Ambience;
    }

    /// <summary>
    /// Voice budget. When full, a request with STRICTLY higher priority evicts the lowest-priority voice (oldest first);
    /// otherwise it is refused (caller drops the sound). Same stability rule as the body budget.
    /// </summary>
    public sealed class VoiceLimiter
    {
        sealed class Voice { public int Id, Priority; public long Seq; }
        readonly Dictionary<int, Voice> _voices = new Dictionary<int, Voice>(); long _seq;
        public int Capacity { get; }
        public int Active => _voices.Count;
        public VoiceLimiter(int capacity = AudioDefaults.MaxVoices) { if (capacity < 1) throw new ArgumentOutOfRangeException(nameof(capacity)); Capacity = capacity; }

        public bool TryStart(int voiceId, int priority, out int evictedVoiceId)
        {
            evictedVoiceId = -1;
            if (_voices.TryGetValue(voiceId, out var ex)) { ex.Priority = priority; return true; }
            if (_voices.Count >= Capacity)
            {
                Voice low = null; foreach (var v in _voices.Values) if (low == null || v.Priority < low.Priority || (v.Priority == low.Priority && v.Seq < low.Seq)) low = v;
                if (low == null || priority <= low.Priority) return false;
                _voices.Remove(low.Id); evictedVoiceId = low.Id;
            }
            _voices[voiceId] = new Voice { Id = voiceId, Priority = priority, Seq = _seq++ };
            return true;
        }
        public void Stop(int voiceId) => _voices.Remove(voiceId);
    }

    /// <summary>Voice chat ducking: a smoothed gain (dB) applied to duckable buses while any speaker is active.</summary>
    public sealed class DuckingController
    {
        readonly float _depthDb, _attack, _release;
        float _currentDb;
        public DuckingController(float depthDb = AudioDefaults.DuckDepthDb, float attackSec = AudioDefaults.DuckAttackSec, float releaseSec = AudioDefaults.DuckReleaseSec)
        { if (depthDb > 0f) throw new ArgumentOutOfRangeException(nameof(depthDb)); _depthDb = depthDb; _attack = Math.Max(1e-3f, attackSec); _release = Math.Max(1e-3f, releaseSec); }

        public float CurrentDb => _currentDb;
        public float GainFor(AudioBusId bus) => AudioDefaults.IsDuckable(bus) ? DbToLinear(_currentDb) : 1f;

        /// <summary>Advance by dt seconds. Exponential approach to the target (-depth while speaking, 0 dB otherwise).</summary>
        public void Update(bool someoneSpeaking, float dt)
        {
            if (!(dt > 0f)) return;
            float target = someoneSpeaking ? _depthDb : 0f, tau = someoneSpeaking ? _attack : _release;
            _currentDb += (target - _currentDb) * (1f - (float)Math.Exp(-dt / tau));
        }
        public static float DbToLinear(float db) => (float)Math.Pow(10.0, db / 20.0);
        public static float LinearToDb(float lin) => 20f * (float)Math.Log10(Math.Max(1e-9f, lin));
    }

    /// <summary>Offline "loudness render" of synthetic signals through the ducker. Synthetic and deterministic: proves the control law, not the final mix.</summary>
    public static class LoudnessRender
    {
        public const int SampleRate = 48000;

        /// <summary>RMS level in dBFS of (music sine at musicLevel) * ducking gain, over [fromSec,toSec), voice active during [voiceOn,voiceOff).</summary>
        public static float RmsDb(float musicLevel, float voiceOn, float voiceOff, float fromSec, float toSec, AudioBusId bus = AudioBusId.Music)
        {
            var duck = new DuckingController(); double sum = 0; long n = 0; float dt = 1f / SampleRate;
            long total = (long)(toSec * SampleRate);
            for (long i = 0; i < total; i++)
            {
                float t = i * dt; duck.Update(t >= voiceOn && t < voiceOff, dt);
                if (t < fromSec) continue;
                double s = musicLevel * Math.Sin(2.0 * Math.PI * 220.0 * t) * duck.GainFor(bus); sum += s * s; n++;
            }
            return n == 0 ? float.NegativeInfinity : 20f * (float)Math.Log10(Math.Max(1e-9, Math.Sqrt(sum / n)));
        }
    }
}