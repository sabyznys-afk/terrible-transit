using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using TerribleTransit.Contracts;
using TerribleTransit.Passengers;
using TerribleTransit.Stations;
using Unity.Profiling;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// Frame-time measurement in the built game: -ttPerf report.json. Forty passengers and eight crew stand-ins (passenger models,
    /// there are no crew characters yet) in a bus driving down the street, vsync off. Warm-up is not counted.
    /// Other loads: -ttPerfRiders N, -ttPerfFalls (somebody is thrown off their feet every second), -ttPerfRoam (free roam),
    /// -ttPerfSeconds S (a longer measurement, for a whole session).
    /// To compare one thing at a time: -ttPerfNoMirrors, -ttPerfNoShadows, -ttPerfNoSplit (CityWorld: meshes drawn whole),
    /// -ttPerfNoPrewarm (nothing set up ahead of the first fall), -ttPerfLife (walkers and traffic, which automated runs leave
    /// out). After the timed part a triangle breakdown of the last view is measured (<see cref="PerfCensus"/>; -ttPerfNoCensus skips it).
    /// </summary>
    public sealed class PerfProbe : MonoBehaviour
    {
        const float WarmUp = 15f;
        float Measure = 30f, _nextFall; int _riders = 40, _thrown; bool _falls, _roam;

        static int Number(string name, int otherwise, int most)
        {
            var a = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(a, name);
            return i >= 0 && i + 1 < a.Length && int.TryParse(a[i + 1], out int n) ? Mathf.Clamp(n, 0, most) : otherwise;
        }

        static bool Has(string name) => Array.IndexOf(Environment.GetCommandLineArgs(), name) >= 0;
        public DemoGame Game; public string ReportPath;
        readonly List<float> _frames = new List<float>(20000);
        ProfilerRecorder _batches, _setPass, _triangles, _memory, _gc, _draws, _gfxMemory;
        long _maxBatches, _maxSetPass, _maxTriangles, _maxMemory, _gcBytes, _maxDraws, _maxGfxMemory;
        readonly List<float> _fallMs = new List<float>(); int _tumblesSeen, _fallWindow; float _fallWorst;
        bool _noMirrors, _noShadows; PerfCensus _census; string _timed; float _age, _startDistance; bool _setUp, _day;
        PerfTrace _trace;

        sealed class Cruise : IInputService, IAxisInputSource
        {
            public float Throttle = 0.35f;
            public float Axis(string action, PlayerId p) => action == DriverActions.Throttle ? Throttle : 0f;
            public bool Pressed(string action, PlayerId p) => Axis(action, p) > 0.5f;
            public string GlyphFor(string action) => action;
        }

        public static string RequestedReport()
        {
            var a = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(a, "-ttPerf");
            return i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
        }

        /// <summary>-ttPerfDay (next to -ttPerf): the day cycle runs during the measurement, as it does for a player (a plain -ttPerf keeps the chosen look still).</summary>
        public static bool DayRequested() => Array.IndexOf(Environment.GetCommandLineArgs(), "-ttPerfDay") >= 0;

        void Awake() { Application.runInBackground = true; }

        void SetUp()
        {
            _setUp = true;
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
            _riders = Number("-ttPerfRiders", 40, 60); Measure = Mathf.Max(5, Number("-ttPerfSeconds", 30, 3600));
            _falls = Has("-ttPerfFalls"); _roam = Has("-ttPerfRoam") || PerfScenario.Name == "swerve";
            _noMirrors = Has("-ttPerfNoMirrors"); _noShadows = Has("-ttPerfNoShadows");
            if (Has("-ttPerfLife")) { Game.CityLifeOn = true; Game.TrafficOn = true; }
            if (_roam) Game.FreeRoam = true;
            Game.SpawnBus(PerfScenario.Start(Game, new Cruise()));
            _day = DayRequested();
            if (_day && Game.Weather != null && Game.DayMinutes > 0f) Game.Weather.StartDay(Game.DayMinutes * 60f, 0.36f);
            var names = Game.PassengerPrefabs.Select(p => p.GetComponent<PassengerFigure>().Archetype).Select(n => n == "ron" ? "ron_and_rhonda" : n).ToArray();          // the pair's model is named after him
            for (int i = 0; i < _riders; i++) Game.Shift.Sim.Add(new PassengerAgent(900 + i, names[i % names.Length], new RuleCardData { CardId = "perf" + i, ArchetypeId = names[i % names.Length] }));
            var anchors = Game.BusVisual.Find("Anchors");
            int n = 0;
            foreach (Transform t in anchors)
            {
                if (!t.name.StartsWith("Station_") || n >= 8) continue;
                var g = Instantiate(Game.PassengerPrefabs[n % Game.PassengerPrefabs.Length], Game.BusVisual);
                g.name = "CrewStandIn" + n++; g.transform.localPosition = t.localPosition;
            }
            PerfScenario.SetUp(Game);
            _batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            _setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            _triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            _memory = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Used Memory");
            _gc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            _draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            _gfxMemory = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Gfx Used Memory");
            _trace = new PerfTrace();
        }

        void Update()
        {
            if (Game.Bus == null) return;
            if (!_setUp) { SetUp(); return; }
            if (_census != null)
            {
                if (_census.Tick(_triangles)) Write(_timed + "," + _census.Json() + "}");
                return;
            }
            if (_noMirrors && Game.Mirrors != null) Game.Mirrors.Suppressed = true;
            if (_noShadows && Game.Weather != null && Game.Weather.Sun != null) Game.Weather.Sun.shadows = LightShadows.None;
            foreach (var a in Game.Shift.Sim.Agents) Game.Shift.Sim.AdjustMood(a.Id, 1f);        // keep all forty aboard
            PerfScenario.Tick(Game);
            _age += _age < WarmUp ? Mathf.Min(Time.unscaledDeltaTime, 0.25f) : Time.unscaledDeltaTime;     // a loading stall is not warm-up
            if (_age < WarmUp) { _startDistance = Game.BusDistance; if (Game.Crowd != null) _tumblesSeen = Game.Crowd.Tumbles; return; }
            FallFrames(Time.unscaledDeltaTime * 1000f);
            _frames.Add(Time.unscaledDeltaTime * 1000f);
            _trace.Sample(Game.BusDistance - _startDistance, Time.unscaledDeltaTime * 1000f, _triangles, _setPass);
            if (_falls && _age >= _nextFall && Game.Crowd != null)
            {
                _nextFall = _age + 1f;
                var standing = Game.Crowd.Riders.Select(r => r.Id).ToList();
                // sideways, turn and turn about, the next rider each time
                if (standing.Count > 0) Game.Crowd.Knock(standing[_thrown % standing.Count], Game.BusVisual.right * (_thrown++ % 2 == 0 ? 1.5f : -1.5f));
            }
            if (_batches.Valid) _maxBatches = Math.Max(_maxBatches, _batches.LastValue);
            if (_setPass.Valid) _maxSetPass = Math.Max(_maxSetPass, _setPass.LastValue);
            if (_triangles.Valid) _maxTriangles = Math.Max(_maxTriangles, _triangles.LastValue);
            if (_memory.Valid) _maxMemory = Math.Max(_maxMemory, _memory.LastValue);
            if (_gc.Valid) _gcBytes += _gc.LastValue;
            if (_draws.Valid) _maxDraws = Math.Max(_maxDraws, _draws.LastValue);
            if (_gfxMemory.Valid) _maxGfxMemory = Math.Max(_maxGfxMemory, _gfxMemory.LastValue);
            if (_age >= WarmUp + Measure) Finish();
        }

        // the slowest of the two frames from one in which somebody went down: the one that started the ragdoll is among them
        void FallFrames(float ms)
        {
            if (Game.Crowd == null) return;
            if (Game.Crowd.Tumbles > _tumblesSeen) { _tumblesSeen = Game.Crowd.Tumbles; _fallWindow = 2; _fallWorst = 0f; }
            if (_fallWindow <= 0) return;
            _fallWorst = Mathf.Max(_fallWorst, ms);
            if (--_fallWindow == 0) _fallMs.Add(_fallWorst);
        }

        string FallJson()
        {
            string N(float v) => v.ToString("0.00", CultureInfo.InvariantCulture);
            var later = _fallMs.Skip(1).OrderBy(f => f).ToList();
            return $"\"ragdollStarts\":{_fallMs.Count},\"firstFallFrameMs\":{(_fallMs.Count > 0 ? N(_fallMs[0]) : "null")}"
                + $",\"laterFallFrameMsMedian\":{(later.Count > 0 ? N(later[later.Count / 2]) : "null")}"
                + $",\"laterFallFrameMsMax\":{(later.Count > 0 ? N(later[later.Count - 1]) : "null")}";
        }

        void Finish()
        {
            var sorted = _frames.OrderBy(f => f).ToList();
            float At(float q) => sorted[Mathf.Clamp(Mathf.CeilToInt(q * sorted.Count) - 1, 0, sorted.Count - 1)];
            string N(float v) => v.ToString("0.00", CultureInfo.InvariantCulture);
            string Counter(ProfilerRecorder r, long v) => r.Valid && v > 0 ? v.ToString(CultureInfo.InvariantCulture) : "null";
            var json = "{" + string.Join(",", new[]
            {
                $"\"frames\":{sorted.Count}", $"\"seconds\":{N(Measure)}", $"\"meanMs\":{N(sorted.Average())}", $"\"p50Ms\":{N(At(0.5f))}",
                $"\"p95Ms\":{N(At(0.95f))}", $"\"p99Ms\":{N(At(0.99f))}", $"\"maxMs\":{N(sorted[sorted.Count - 1])}",
                $"\"batches\":{Counter(_batches, _maxBatches)}", $"\"setPass\":{Counter(_setPass, _maxSetPass)}", $"\"triangles\":{Counter(_triangles, _maxTriangles)}",
                $"\"memoryBytes\":{Counter(_memory, _maxMemory)}", $"\"gfxMemoryBytes\":{Counter(_gfxMemory, _maxGfxMemory)}", $"\"drawCalls\":{Counter(_draws, _maxDraws)}",
                $"\"framesOver17Ms\":{sorted.Count(f => f > 16.7f)}", $"\"framesOver25Ms\":{sorted.Count(f => f > 25f)}", $"\"framesOver33Ms\":{sorted.Count(f => f > 33.3f)}",
                FallJson(),
                $"\"mirrors\":{(_noMirrors ? "false" : "true")}", $"\"splitMeshes\":{(CityWorld.SplitMeshes ? "true" : "false")}",
                $"\"shadows\":{(_noShadows ? "false" : "true")}", $"\"life\":{(Has("-ttPerfLife") ? "true" : "false")}", $"\"gcBytesPerFrame\":{(_gc.Valid ? (_gcBytes / Math.Max(1, sorted.Count)).ToString() : "null")}",
                PerfScenario.Json(Game), $"\"passengers\":{Game.Shift.Aboard}", $"\"passengerModels\":{Game.Crowd.Riders.Count()}", $"\"riders\":{_riders}", $"\"falls\":{Game.Crowd.Falls}", $"\"freeRoam\":{(_roam ? "true" : "false")}", $"\"metresDriven\":{N(Game.BusDistance - _startDistance)}",
                $"\"width\":{Screen.width}", $"\"height\":{Screen.height}", $"\"dayCycle\":{(_day ? "true" : "false")}", $"\"developmentBuild\":{(Debug.isDebugBuild ? "true" : "false")}",
                $"\"quality\":\"{QualitySettings.names[QualitySettings.GetQualityLevel()]}\"", $"\"api\":\"{SystemInfo.graphicsDeviceType}\"",
                _trace.Finish(ReportPath),
                $"\"gpu\":\"{SystemInfo.graphicsDeviceName}\"", $"\"cpu\":\"{SystemInfo.processorType}\"", $"\"ramMb\":{SystemInfo.systemMemorySize}", $"\"os\":\"{SystemInfo.operatingSystem}\""
            });
            // the frame times are done; the breakdown stops the game and takes a few seconds more
            if (Has("-ttPerfNoCensus") || !_triangles.Valid) { Write(json + "}"); return; }
            _timed = json;
            File.WriteAllText(ReportPath, json + "}");      // kept even if the breakdown does not finish
            _census = new PerfCensus(Game, Game.BusDistance);
        }

        void Write(string json)
        {
            File.WriteAllText(ReportPath, json);
            Debug.Log("ttPerf " + json);
            _batches.Dispose(); _setPass.Dispose(); _triangles.Dispose(); _memory.Dispose(); _gc.Dispose(); _draws.Dispose(); _gfxMemory.Dispose();
            enabled = false;
            Application.Quit();
        }
    }
}
