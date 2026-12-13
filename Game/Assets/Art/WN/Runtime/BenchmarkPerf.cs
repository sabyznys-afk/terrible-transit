using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Unity.Profiling;
using UnityEngine;

namespace TerribleTransit.WN
{
    /// <summary>
    /// Frame time of the benchmark showcase in a player build. Does nothing unless the player is started with
    /// -ttPerf REPORT.json: then it adds a crowd, holds each camera position in turn, writes the numbers and quits.
    /// Silent: the listener volume is zero for the whole run.
    /// </summary>
    public sealed class BenchmarkPerf : MonoBehaviour
    {
        [Serializable] public struct View { public string Name; public Vector3 From, To; public float Fov; public string Weather; }

        public View[] Views = new View[0];
        public GameObject[] CrowdPrefabs = new GameObject[0];
        public GameObject[] CrewPrefabs = new GameObject[0];
        public int Crowd = 40;
        public Vector3 CrowdOrigin;
        const int Warmup = 90, Measured = 300;

        string _report;
        int _view = -1, _frame;
        readonly List<float> _times = new List<float>();
        readonly List<string> _lines = new List<string>();
        ProfilerRecorder _batches, _draws, _setPass, _triangles, _memory;
        public ToyboxWeather Weather;

        void Start()
        {
            var args = Environment.GetCommandLineArgs();
            var at = Array.IndexOf(args, "-ttPerf");
            if (at < 0 || at + 1 >= args.Length) { enabled = false; return; }
            _report = args[at + 1];
            Application.runInBackground = true;
            AudioListener.volume = 0f;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            if (CrowdPrefabs.Length > 0)
                for (var i = 0; i < Crowd; i++)
                    Instantiate(CrowdPrefabs[i % CrowdPrefabs.Length], CrowdOrigin + new Vector3(i % 4 * 0.6f, 0f, i / 4 * 0.7f), Quaternion.Euler(0f, -90f, 0f));
            for (var i = 0; i < CrewPrefabs.Length; i++)
                Instantiate(CrewPrefabs[i], CrowdOrigin + new Vector3(2.6f, 0f, i * 0.8f), Quaternion.Euler(0f, -90f, 0f));
            _batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            _draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            _setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            _triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            _memory = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "System Used Memory");
            Next();
        }

        void Next()
        {
            _view++; _frame = 0; _times.Clear();
            if (_view >= Views.Length) { Finish(); return; }
            if (Weather != null && !string.IsNullOrEmpty(Views[_view].Weather)) Weather.Apply(Views[_view].Weather);
            var camera = Camera.main;
            camera.transform.position = Views[_view].From;
            camera.transform.LookAt(Views[_view].To);
            camera.fieldOfView = Views[_view].Fov;
        }

        void Update()
        {
            if (_view < 0 || _view >= Views.Length) return;
            _frame++;
            if (_frame <= Warmup) return;
            _times.Add(Time.unscaledDeltaTime * 1000f);
            if (_times.Count < Measured) return;
            var sorted = _times.OrderBy(t => t).ToArray();
            _lines.Add(string.Format(CultureInfo.InvariantCulture,
                "{{\"view\":\"{0}\",\"frames\":{1},\"medianMs\":{2:0.00},\"p95Ms\":{3:0.00},\"worstMs\":{4:0.00},\"batches\":{5},\"drawCalls\":{6},\"setPass\":{7},\"triangles\":{8},\"memoryMB\":{9},\"weather\":\"{10}\"}}",
                Views[_view].Name, sorted.Length, sorted[sorted.Length / 2], sorted[(int)(sorted.Length * 0.95f)], sorted[sorted.Length - 1],
                Counter(_batches), Counter(_draws), Counter(_setPass), Counter(_triangles), _memory.LastValue / (1024 * 1024),
                Weather != null ? Weather.CurrentName : ""));
            Next();
        }

        /// <summary>A counter that reads zero was not collected by this player: report null, never a zero measurement.</summary>
        static string Counter(ProfilerRecorder r) => r.Valid && r.LastValue > 0 ? r.LastValue.ToString(CultureInfo.InvariantCulture) : "null";

        void Finish()
        {
            var header = string.Format(CultureInfo.InvariantCulture,
                "\"gpu\":\"{0}\",\"cpu\":\"{1}\",\"width\":{2},\"height\":{3},\"developmentBuild\":{4},\"crowd\":{5},\"crew\":{6}",
                SystemInfo.graphicsDeviceName, SystemInfo.processorType.Trim(), Screen.width, Screen.height,
                Debug.isDebugBuild ? "true" : "false", CrowdPrefabs.Length > 0 ? Crowd : 0, CrewPrefabs.Length);
            File.WriteAllText(_report, "{" + header + ",\"views\":[\n " + string.Join(",\n ", _lines) + "\n]}\n");
            Application.Quit(0);
        }

        void OnDestroy() { _draws.Dispose(); _batches.Dispose(); _setPass.Dispose(); _triangles.Dispose(); _memory.Dispose(); }
    }
}
