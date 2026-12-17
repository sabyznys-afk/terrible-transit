using System;
using System.Collections.Generic;

namespace TerribleTransit.Audio
{
    public enum MusicTheme { Silent = 0, Garage = 1, RegionUrban = 2, RegionHills = 3, RegionHighway = 4, Results = 5 }

    /// <summary>Gains of one theme's stems. Layer 0 = base bed, 1 = rhythm, 2 = tension, 3 = chaos.</summary>
    public struct MusicMix
    {
        public MusicTheme Current, Outgoing; public float CurrentFade, OutgoingFade; public float[] CurrentLayers, OutgoingLayers; public float MasterGain;
    }

    /// <summary>
    /// Adaptive music brain (H03). Pure logic, driven by real game state (chaos 0..1, theme) - not by timers.
    /// - Layers switch on at ChaosThresholds with hysteresis, and fade (never cut) at LayerFadePerSec.
    /// - Theme changes wait for the next bar boundary (BeatsPerBar at Bpm) for at most MaxWaitBars, then equal-power crossfade CrossfadeSec.
    /// - A theme whose clips are missing is skipped (MissingClip raised, previous theme keeps playing; never throws, never silent by accident).
    /// Assets are NOT part of this class: the engine side maps (theme, layer) to AudioSources.
    /// </summary>
    public sealed class MusicDirector
    {
        public const int LayerCount = 4;
        public static readonly float[] ChaosThresholds = { 0f, 0.25f, 0.5f, 0.75f };      // PLACEHOLDER tuning
        public const float Hysteresis = 0.05f, LayerFadePerSec = 0.5f, CrossfadeSec = 2f, Bpm = 110f; public const int BeatsPerBar = 4, MaxWaitBars = 2;
        readonly Func<MusicTheme, bool> _hasClips; readonly float[] _cur = new float[LayerCount]; readonly float[] _out = new float[LayerCount]; readonly bool[] _on = new bool[LayerCount];
        MusicTheme _pending = MusicTheme.Silent; bool _hasPending; float _barClock, _waited, _xf = 1f; float _userVolume = 1f;
        public MusicTheme Current { get; private set; } = MusicTheme.Silent; public MusicTheme Outgoing { get; private set; } = MusicTheme.Silent;
        public event Action<MusicTheme> MissingClip; public event Action<MusicTheme, MusicTheme> ThemeChanged;
        public static float BarSeconds => 60f / Bpm * BeatsPerBar;

        public MusicDirector(Func<MusicTheme, bool> hasClips = null) { _hasClips = hasClips ?? (_ => true); }

        public float UserVolume { get => _userVolume; set => _userVolume = float.IsNaN(value) ? 0f : Math.Min(1f, Math.Max(0f, value)); }

        public void RequestTheme(MusicTheme t)
        {
            if (!Enum.IsDefined(typeof(MusicTheme), t)) return;
            if (t != MusicTheme.Silent && !_hasClips(t)) { MissingClip?.Invoke(t); return; }
            if (t == Current && !_hasPending) return; if (_hasPending && t == _pending) return;
            if (t == Current) { _hasPending = false; return; }
            if (Current == MusicTheme.Silent && _xf >= 1f) { Begin(t); return; }                    // nothing playing: start at once (fade-in, no cut)
            _pending = t; _hasPending = true; _waited = 0f;
        }

        void Begin(MusicTheme t)
        {
            var old = Current; Outgoing = old; Array.Copy(_cur, _out, LayerCount); Current = t; Array.Clear(_cur, 0, LayerCount); _xf = 0f; _hasPending = false; ThemeChanged?.Invoke(old, t);
        }

        public void Update(float dt, float chaos01)
        {
            if (!(dt > 0f) || dt > 1f) return; float chaos = float.IsNaN(chaos01) ? 0f : Math.Min(1f, Math.Max(0f, chaos01));
            _barClock += dt; float bar = BarSeconds; bool boundary = false; while (_barClock >= bar) { _barClock -= bar; boundary = true; }
            if (_hasPending && _xf >= 1f) { if (boundary) Begin(_pending); else { _waited += dt; if (_waited >= MaxWaitBars * bar) Begin(_pending); } }       // never start a crossfade while another is running: no gain discontinuity
            for (int i = 0; i < LayerCount; i++)
            {
                if (!_on[i] && chaos >= ChaosThresholds[i] + (i == 0 ? 0f : 0f)) _on[i] = true; else if (_on[i] && i > 0 && chaos < ChaosThresholds[i] - Hysteresis - 1e-4f) _on[i] = false;
                float target = Current == MusicTheme.Silent ? 0f : (_on[i] ? 1f : 0f); float step = LayerFadePerSec * dt;
                _cur[i] = _cur[i] < target ? Math.Min(target, _cur[i] + step) : Math.Max(target, _cur[i] - step);
            }
            if (_xf < 1f) { _xf = Math.Min(1f, _xf + dt / CrossfadeSec); if (_xf >= 1f) { Outgoing = MusicTheme.Silent; Array.Clear(_out, 0, LayerCount); } }
        }

        public bool LayerActive(int i) => i >= 0 && i < LayerCount && _on[i];

        public MusicMix Mix()
        {
            // equal-power crossfade; layers gains already ramp, so every output gain moves continuously
            float inG = (float)Math.Sin(_xf * Math.PI / 2), outG = (float)Math.Cos(_xf * Math.PI / 2);
            return new MusicMix { Current = Current, Outgoing = Outgoing, CurrentFade = inG, OutgoingFade = Outgoing == MusicTheme.Silent ? 0f : outG, CurrentLayers = (float[])_cur.Clone(), OutgoingLayers = (float[])_out.Clone(), MasterGain = _userVolume };
        }

        /// <summary>Effective linear gain of one stem (theme layer) including crossfade, user volume and an external duck gain (0..1).</summary>
        public float StemGain(bool outgoing, int layer, float duckGain)
        {
            var m = Mix(); float g = outgoing ? m.OutgoingFade * m.OutgoingLayers[layer] : m.CurrentFade * m.CurrentLayers[layer]; float d = float.IsNaN(duckGain) ? 1f : Math.Min(1f, Math.Max(0f, duckGain)); return g * m.MasterGain * d;
        }
    }
}