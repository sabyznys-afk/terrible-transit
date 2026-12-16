using System;
using System.Collections.Generic;

namespace TerribleTransit.UI
{
    /// <summary>
    /// F05 captions: turns sound and bark events into timed caption lines (string-table keys, never display text).
    /// Pure: the caller passes the clock. A line lasts <see cref="MinSeconds"/> plus <see cref="SecondsPerChar"/> per character
    /// of its translated text, capped at <see cref="MaxSeconds"/>. The same caption again while it is on screen extends it
    /// instead of stacking; at most <see cref="MaxLines"/> lines show, the oldest drops first. Nothing is added while disabled.
    /// </summary>
    public sealed class SubtitleCaptions
    {
        public struct Line { public string Key, Speaker; public double Start, End; }

        public bool Enabled;
        public double MinSeconds = 1.5, SecondsPerChar = 0.06, MaxSeconds = 6.0;
        public int MaxLines = 3;

        /// <summary>Caption key for each GameSound name (UiClick and Footstep are deliberately silent on screen).</summary>
        public static readonly IReadOnlyDictionary<string, string> DefaultSoundKeys = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "DoorOpen", "caption.door_open" }, { "DoorClose", "caption.door_close" }, { "Fare", "caption.fare" },
            { "Angry", "caption.angry" }, { "Missed", "caption.missed" }, { "Fuse", "caption.fuse" }, { "Bump", "caption.bump" },
            { "StopChime", "caption.stop_chime" }, { "RouteEnd", "caption.route_end" }, { "Stamp", "caption.stamp" },
            { "BrakeHiss", "caption.brake_hiss" }, { "Warning", "caption.warning" }, { "Thud", "caption.thud" },
            { "RoadWarn", "caption.road_warn" }, { "RoadHit", "caption.road_hit" }, { "BagWhoosh", "caption.bag_whoosh" },
        };

        readonly Func<string, string> _t;
        readonly Dictionary<string, string> _sounds;
        readonly List<Line> _lines = new List<Line>();

        /// <param name="translate">Key to text (used for line length and rendering); null = the key itself.</param>
        public SubtitleCaptions(Func<string, string> translate = null, IReadOnlyDictionary<string, string> soundKeys = null)
        {
            _t = translate ?? (k => k);
            _sounds = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var kv in soundKeys ?? DefaultSoundKeys) _sounds[kv.Key] = kv.Value;
        }

        public double DurationOf(string key)
        {
            int chars = (_t(key) ?? "").Length;
            return Math.Min(MaxSeconds, Math.Max(MinSeconds, MinSeconds + chars * SecondsPerChar));
        }

        /// <summary>A sound played; true if it made (or extended) a caption.</summary>
        public bool OnSound(string soundId, double now) => soundId != null && _sounds.TryGetValue(soundId, out var key) && Push(key, now, null);

        /// <summary>Someone said something (a bark): the caption reads "Speaker: text".</summary>
        public bool OnBark(string speaker, string textKey, double now) => Push(textKey, now, speaker);

        public bool Push(string key, double now, string speaker)
        {
            if (!Enabled || string.IsNullOrEmpty(key)) return false;
            Expire(now);
            double end = now + DurationOf(key);
            for (int i = 0; i < _lines.Count; i++)
            {
                if (_lines[i].Key != key || _lines[i].Speaker != speaker) continue;
                var l = _lines[i]; l.End = Math.Max(l.End, end); _lines[i] = l; return true;
            }
            _lines.Add(new Line { Key = key, Speaker = speaker, Start = now, End = end });
            while (_lines.Count > Math.Max(1, MaxLines)) _lines.RemoveAt(0);
            return true;
        }

        void Expire(double now) => _lines.RemoveAll(l => l.End <= now);

        /// <summary>Lines still on screen at <paramref name="now"/>, oldest first.</summary>
        public IReadOnlyList<Line> Active(double now) { Expire(now); return _lines; }

        /// <summary>The HUD text: one line per caption, empty when there is nothing (or captions are off).</summary>
        public string Render(double now)
        {
            if (!Enabled) { _lines.Clear(); return ""; }
            Expire(now);
            var parts = new List<string>(_lines.Count);
            foreach (var l in _lines) parts.Add(string.IsNullOrEmpty(l.Speaker) ? _t(l.Key) : l.Speaker + ": " + _t(l.Key));
            return string.Join("\n", parts);
        }

        public void Clear() => _lines.Clear();
    }
}
