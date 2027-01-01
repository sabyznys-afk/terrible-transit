using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Unity.Profiling;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// What stands behind the single highest numbers of a -ttPerf report. "triangles" there is the largest of several
    /// thousand frames, which says nothing about the usual frame and can differ by millions from run to run. This keeps
    /// every measured frame: the usual and the high counts go into the report, the frames themselves into
    /// report.json.frames.csv (metres driven, frame time, triangles, SetPass calls, shadow casters), so a peak can be
    /// placed on the route and compared between two builds.
    /// </summary>
    public sealed class PerfTrace
    {
        struct Frame { public float Metres, Ms; public long Triangles, SetPass, Casters; }

        readonly List<Frame> _frames = new List<Frame>(40000);      // room for four minutes at 160 frames a second, no growing while measuring
        ProfilerRecorder _casters = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Shadow Casters Count");

        public void Sample(float metres, float ms, ProfilerRecorder triangles, ProfilerRecorder setPass) => _frames.Add(new Frame
        {
            Metres = metres, Ms = ms,
            Triangles = triangles.Valid ? triangles.LastValue : 0,
            SetPass = setPass.Valid ? setPass.LastValue : 0,
            Casters = _casters.Valid ? _casters.LastValue : 0,
        });

        /// <summary>Writes the frames beside the report and returns the fields to add to it.</summary>
        public string Finish(string reportPath)
        {
            _casters.Dispose();
            var culture = CultureInfo.InvariantCulture;
            var csv = new StringBuilder("metres,ms,triangles,setPass,shadowCasters\n");
            foreach (var f in _frames)
                csv.Append(f.Metres.ToString("0.00", culture)).Append(',').Append(f.Ms.ToString("0.00", culture)).Append(',')
                   .Append(f.Triangles).Append(',').Append(f.SetPass).Append(',').Append(f.Casters).Append('\n');
            File.WriteAllText(reportPath + ".frames.csv", csv.ToString());
            if (_frames.Count == 0) return "\"trianglesP50\":null";
            var sorted = _frames.Select(f => f.Triangles).OrderBy(t => t).ToList();
            long At(double q) => sorted[Mathf.Clamp(Mathf.CeilToInt((float)(q * sorted.Count)) - 1, 0, sorted.Count - 1)];
            var peak = _frames[0];
            foreach (var f in _frames) if (f.Triangles > peak.Triangles) peak = f;
            long median = At(0.5);
            int high = _frames.Count(f => f.Triangles > median + median / 4);
            return string.Join(",",
                $"\"trianglesP50\":{median}", $"\"trianglesP95\":{At(0.95)}", $"\"trianglesP99\":{At(0.99)}",
                $"\"framesOverMedianByQuarter\":{high}", $"\"trianglesPeakAtMetres\":{peak.Metres.ToString("0.0", culture)}",
                $"\"trianglesPeakFrameMs\":{peak.Ms.ToString("0.00", culture)}", $"\"trianglesPeakSetPass\":{peak.SetPass}",
                $"\"trianglesPeakShadowCasters\":{peak.Casters}");
        }
    }
}
