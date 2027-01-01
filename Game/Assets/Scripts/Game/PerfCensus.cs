using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Unity.Profiling;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// Where the triangles of one view come from, measured in the running build. After the timed part of -ttPerf the game is
    /// stopped (time scale 0) and the same view is drawn with one kind of thing left out at a time, with the sun's shadows on
    /// and off and the driver's mirrors redrawn or not. The differences of the engine's own triangle counter are the shares;
    /// they cover every camera and every pass (depth prepass, colour, shadow cascades). -ttPerfNoCensus skips it.
    /// </summary>
    public sealed class PerfCensus
    {
        /// <summary>Frames thrown away after a change (the counter is of an earlier frame), and frames averaged (both mirrors, also at half rate).</summary>
        public const int Settle = 4, Average = 8;

        sealed class Step { public string Category; public bool Shadows, Mirrors; public double Triangles; }

        readonly DemoGame _game;
        readonly Dictionary<string, List<Renderer>> _kinds = new Dictionary<string, List<Renderer>>();
        readonly Dictionary<string, int> _seen = new Dictionary<string, int>();
        readonly List<Step> _steps = new List<Step>();
        readonly LightShadows _shadows;
        readonly float _timeScale, _metres;
        readonly bool _mirrorsWereOff;
        int _step = -1, _frame;
        long _sum;

        public PerfCensus(DemoGame game, float metres)
        {
            _game = game; _metres = metres;
            _timeScale = Time.timeScale; Time.timeScale = 0f;
            var sun = game.Weather != null ? game.Weather.Sun : null;
            _shadows = sun != null ? sun.shadows : LightShadows.None;
            if (game.Weather != null) game.Weather.ClockStopped = true;
            _mirrorsWereOff = game.Mirrors != null && game.Mirrors.Suppressed;
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!r.enabled) continue;
                string kind = Kind(game, r);
                if (!_kinds.TryGetValue(kind, out var list)) { _kinds[kind] = list = new List<Renderer>(); _seen[kind] = 0; }
                list.Add(r);
                if (r.isVisible) _seen[kind]++;
            }
            bool[] onOff = { true, false };
            foreach (var shadows in onOff)
                foreach (var mirrors in onOff)
                    _steps.Add(new Step { Shadows = shadows, Mirrors = mirrors });
            // only what some camera or shadow cascade draws can change the count
            foreach (var kind in _kinds.Keys.Where(k => _seen[k] > 0).OrderBy(k => k, System.StringComparer.Ordinal))
                foreach (var shadows in onOff)
                    _steps.Add(new Step { Category = kind, Shadows = shadows, Mirrors = true });
        }

        /// <summary>Which share of the report a renderer counts towards.</summary>
        public static string Kind(DemoGame game, Renderer r)
        {
            var t = r.transform;
            if (r.GetComponentInParent<CityLife>() != null) return "street life";
            if (r.GetComponentInParent<PassengerFigure>() != null) return "passengers and crew";
            if (r.GetComponentInParent<TrafficView>() != null) return "traffic";
            if (game.BusVisual != null && t.IsChildOf(game.BusVisual)) return "bus";
            if (r.GetComponentInParent<CityWorld>() == null) return "other";
            for (var up = t; up != null; up = up.parent) if (up.name == "Near" && up.parent != null && up.parent.name.StartsWith("Tile ")) return "city: town prefabs";
            if (r.GetComponentInParent<LODGroup>() != null) return "city: stop furniture";
            return "city: " + r.name;
        }

        /// <summary>Call once a frame; true when every step is measured and the game is as it was.</summary>
        public bool Tick(ProfilerRecorder triangles)
        {
            if (_step < 0) { _step = 0; Apply(); return false; }
            if (++_frame > Settle && triangles.Valid) _sum += triangles.LastValue;
            if (_frame < Settle + Average) { Hold(); return false; }
            _steps[_step].Triangles = _sum / (double)Average;
            Hide(_steps[_step], false);
            if (++_step < _steps.Count) { Apply(); return false; }
            Restore();
            return true;
        }

        void Apply() { _frame = 0; _sum = 0; Hide(_steps[_step], true); Hold(); }

        // every frame: the game switches the mirrors on again each time it runs
        void Hold()
        {
            var s = _steps[_step];
            var sun = _game.Weather != null ? _game.Weather.Sun : null;
            if (sun != null) sun.shadows = s.Shadows ? _shadows : LightShadows.None;
            if (_game.Mirrors != null) _game.Mirrors.Suppressed = !s.Mirrors || _mirrorsWereOff;
        }

        void Hide(Step s, bool hide)
        {
            if (s.Category == null) return;
            foreach (var r in _kinds[s.Category]) if (r != null) r.forceRenderingOff = hide;
        }

        void Restore()
        {
            Time.timeScale = _timeScale;
            var sun = _game.Weather != null ? _game.Weather.Sun : null;
            if (sun != null) sun.shadows = _shadows;
            if (_game.Mirrors != null) _game.Mirrors.Suppressed = _mirrorsWereOff;
        }

        /// <summary>The report field "census".</summary>
        public string Json()
        {
            var culture = CultureInfo.InvariantCulture;
            double All(bool shadows, bool mirrors) => _steps.First(s => s.Category == null && s.Shadows == shadows && s.Mirrors == mirrors).Triangles;
            string N(double v) => System.Math.Round(v).ToString(culture);
            var json = new StringBuilder("\"census\":{");
            json.Append("\"metres\":").Append(_metres.ToString("0.0", culture))
                .Append(",\"all\":").Append(N(All(true, true))).Append(",\"noMirrors\":").Append(N(All(true, false)))
                .Append(",\"noShadows\":").Append(N(All(false, true))).Append(",\"noShadowsNoMirrors\":").Append(N(All(false, false)))
                .Append(",\"categories\":[");
            bool first = true;
            foreach (var pair in _kinds.Where(k => _seen[k.Key] > 0).OrderBy(k => k.Key, System.StringComparer.Ordinal))
            {
                double with = All(true, true) - _steps.First(s => s.Category == pair.Key && s.Shadows).Triangles;
                double without = All(false, true) - _steps.First(s => s.Category == pair.Key && !s.Shadows).Triangles;
                if (!first) json.Append(',');
                first = false;
                json.Append("{\"name\":\"").Append(pair.Key).Append("\",\"renderersSeen\":").Append(_seen[pair.Key])
                    .Append(",\"triangles\":").Append(N(with)).Append(",\"withoutShadows\":").Append(N(without))
                    .Append(",\"shadows\":").Append(N(with - without)).Append('}');
            }
            return json.Append("]}").ToString();
        }
    }
}
