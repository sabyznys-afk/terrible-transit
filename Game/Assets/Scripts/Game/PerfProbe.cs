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
    /// </summary>
    public sealed class PerfProbe : MonoBehaviour
    {
        const float WarmUp = 15f, Measure = 30f;
        public DemoGame Game; public string ReportPath;
        readonly List<float> _frames = new List<float>(20000);
        ProfilerRecorder _batches, _setPass, _triangles, _memory, _gc;
        long _maxBatches, _maxSetPass, _maxTriangles, _maxMemory, _gcBytes; float _age, _startDistance; bool _setUp, _day;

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
            Game.SpawnBus(new Cruise());
            _day = DayRequested();
            if (_day && Game.Weather != null && Game.DayMinutes > 0f) Game.Weather.StartDay(Game.DayMinutes * 60f, 0.36f);
            var names = Game.PassengerPrefabs.Select(p => p.GetComponent<PassengerFigure>().Archetype).Select(n => n == "ron" ? "ron_and_rhonda" : n).ToArray();          // the pair's model is named after him
            for (int i = 0; i < 40; i++) Game.Shift.Sim.Add(new PassengerAgent(900 + i, names[i % names.Length], new RuleCardData { CardId = "perf" + i, ArchetypeId = names[i % names.Length] }));
            var anchors = Game.BusVisual.Find("Anchors");
            int n = 0;
            foreach (Transform t in anchors)
            {
                if (!t.name.StartsWith("Station_") || n >= 8) continue;
                var g = Instantiate(Game.PassengerPrefabs[n % Game.PassengerPrefabs.Length], Game.BusVisual);
                g.name = "CrewStandIn" + n++; g.transform.localPosition = t.localPosition;
            }
            _batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            _setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            _triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            _memory = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Used Memory");
            _gc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
        }

        void Update()
        {
            if (Game.Bus == null) return;
            if (!_setUp) { SetUp(); return; }
            foreach (var a in Game.Shift.Sim.Agents) Game.Shift.Sim.AdjustMood(a.Id, 1f);        // keep all forty aboard
            _age += _age < WarmUp ? Mathf.Min(Time.unscaledDeltaTime, 0.25f) : Time.unscaledDeltaTime;     // a loading stall is not warm-up
            if (_age < WarmUp) { _startDistance = Game.BusDistance; return; }
            _frames.Add(Time.unscaledDeltaTime * 1000f);
            if (_batches.Valid) _maxBatches = Math.Max(_maxBatches, _batches.LastValue);
            if (_setPass.Valid) _maxSetPass = Math.Max(_maxSetPass, _setPass.LastValue);
            if (_triangles.Valid) _maxTriangles = Math.Max(_maxTriangles, _triangles.LastValue);
            if (_memory.Valid) _maxMemory = Math.Max(_maxMemory, _memory.LastValue);
            if (_gc.Valid) _gcBytes += _gc.LastValue;
            if (_age >= WarmUp + Measure) Finish();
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
                $"\"memoryBytes\":{Counter(_memory, _maxMemory)}", $"\"gcBytesPerFrame\":{(_gc.Valid ? (_gcBytes / Math.Max(1, sorted.Count)).ToString() : "null")}",
                $"\"passengers\":{Game.Shift.Aboard}", $"\"passengerModels\":{Game.Crowd.Riders.Count()}", $"\"metresDriven\":{N(Game.BusDistance - _startDistance)}",
                $"\"width\":{Screen.width}", $"\"height\":{Screen.height}", $"\"dayCycle\":{(_day ? "true" : "false")}", $"\"developmentBuild\":{(Debug.isDebugBuild ? "true" : "false")}",
                $"\"quality\":\"{QualitySettings.names[QualitySettings.GetQualityLevel()]}\"", $"\"api\":\"{SystemInfo.graphicsDeviceType}\"",
                $"\"gpu\":\"{SystemInfo.graphicsDeviceName}\"", $"\"cpu\":\"{SystemInfo.processorType}\"", $"\"ramMb\":{SystemInfo.systemMemorySize}", $"\"os\":\"{SystemInfo.operatingSystem}\""
            }) + "}";
            File.WriteAllText(ReportPath, json);
            Debug.Log("ttPerf " + json);
            _batches.Dispose(); _setPass.Dispose(); _triangles.Dispose(); _memory.Dispose(); _gc.Dispose();
            enabled = false;
            Application.Quit();
        }
    }
}
