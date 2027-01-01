using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor.Profiling;
using UnityEditorInternal;
using UnityEngine;

namespace TerribleTransit.EditorTools
{
    /// <summary>
    /// Reads the profiler log of a development player (-profiler-log-file run.raw) and writes what its slow frames spend
    /// more on than its ordinary ones, thread by thread and sample path by sample path:
    /// Unity -batchmode -quit -executeMethod TerribleTransit.EditorTools.ProfileDump.Run -ttProfileIn run.raw -ttProfileOut slow.txt
    /// -ttProfileSlowMs N sets how far over the median a frame has to be to count as slow (default 5).
    /// </summary>
    public static class ProfileDump
    {
        const int Frames = 2000, Rows = 40;

        sealed class Cost { public double Slow, Ordinary; public int SlowCalls, OrdinaryCalls; }

        static string Arg(string name)
        {
            var a = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(a, name);
            return i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
        }

        static string N(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);

        public static void Run()
        {
            string input = Arg("-ttProfileIn"), output = Arg("-ttProfileOut");
            if (input == null || output == null) throw new ArgumentException("-ttProfileIn and -ttProfileOut are required");
            float over = float.TryParse(Arg("-ttProfileSlowMs"), NumberStyles.Float, CultureInfo.InvariantCulture, out var given) ? given : 5f;
            // the editor keeps 300 frames of a loaded log unless told otherwise, and the setting is not public
            var history = AppDomain.CurrentDomain.GetAssemblies().SelectMany(a => a.GetTypes()).FirstOrDefault(t => t.Name == "ProfilerUserSettings")
                ?.GetProperty("frameCount", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            if (history != null) history.SetValue(null, Frames);
            else Debug.LogWarning("ProfileDump: the frame history size could not be set");
            if (!ProfilerDriver.LoadProfile(input, false)) throw new IOException("the profiler log did not load: " + input);

            var times = new List<(int Frame, float Ms)>();
            for (int f = ProfilerDriver.firstFrameIndex; f >= 0 && f <= ProfilerDriver.lastFrameIndex; f++)
                using (var view = ProfilerDriver.GetRawFrameDataView(f, 0))
                    if (view.valid) times.Add((f, view.frameTimeMs));
            if (times.Count == 0) throw new InvalidDataException("no frames in " + input);
            var sorted = times.Select(t => t.Ms).OrderBy(m => m).ToList();
            float median = sorted[sorted.Count / 2];
            var slow = new HashSet<int>(times.Where(t => t.Ms > median + over).Select(t => t.Frame));
            int ordinaryCount = times.Count - slow.Count;

            var costs = new Dictionary<string, Cost>(StringComparer.Ordinal);
            var worst = times.OrderByDescending(t => t.Ms).Skip(Math.Min(3, times.Count / 100)).FirstOrDefault().Frame;
            var tree = new StringBuilder();
            foreach (var (frame, ms) in times)
            {
                bool isSlow = slow.Contains(frame);
                for (int thread = 0; ; thread++)
                    using (var view = ProfilerDriver.GetRawFrameDataView(frame, thread))
                    {
                        if (!view.valid) break;
                        string name = view.threadName;
                        if (name != "Main Thread" && name != "Render Thread") continue;
                        var open = new List<(string Path, int Left)>();
                        for (int i = 0; i < view.sampleCount; i++)
                        {
                            string path = (open.Count > 0 ? open[open.Count - 1].Path : name) + "/" + view.GetSampleName(i);
                            int children = view.GetSampleChildrenCount(i);
                            double self = view.GetSampleTimeMs(i);
                            for (int c = 0, at = i + 1; c < children; c++, at += view.GetSampleChildrenCountRecursive(at) + 1) self -= view.GetSampleTimeMs(at);
                            if (!costs.TryGetValue(path, out var cost)) costs.Add(path, cost = new Cost());
                            if (isSlow) { cost.Slow += self; cost.SlowCalls++; }
                            else { cost.Ordinary += self; cost.OrdinaryCalls++; }
                            if (frame == worst && view.GetSampleTimeMs(i) >= 0.4f)
                                tree.Append(' ', open.Count * 2).Append(view.GetSampleName(i)).Append("  ").Append(N(view.GetSampleTimeMs(i))).Append('\n');
                            if (open.Count > 0) open[open.Count - 1] = (open[open.Count - 1].Path, open[open.Count - 1].Left - 1);
                            if (children > 0) open.Add((path, children));
                            while (open.Count > 0 && open[open.Count - 1].Left == 0) open.RemoveAt(open.Count - 1);
                        }
                    }
            }

            var text = new StringBuilder();
            text.Append($"frames {times.Count}, median {N(median)} ms, slow (over median + {N(over)}) {slow.Count}\n");
            var ids = times.Where(t => slow.Contains(t.Frame)).Select(t => t.Frame).ToList();
            text.Append("frames between slow frames: ").Append(string.Join(" ", ids.Zip(ids.Skip(1), (a, b) => b - a).Take(60))).Append('\n');
            text.Append("\nself ms per frame: slow | ordinary | calls per frame slow | ordinary | path (ordered by what slow frames add)\n");
            foreach (var pair in costs.OrderByDescending(p => p.Value.Slow / Math.Max(1, slow.Count) - p.Value.Ordinary / Math.Max(1, ordinaryCount)).Take(Rows))
                text.Append($"{N(pair.Value.Slow / Math.Max(1, slow.Count)),7} | {N(pair.Value.Ordinary / Math.Max(1, ordinaryCount)),7} | "
                    + $"{N((double)pair.Value.SlowCalls / Math.Max(1, slow.Count)),6} | {N((double)pair.Value.OrdinaryCalls / Math.Max(1, ordinaryCount)),6} | {pair.Key}\n");
            text.Append($"\none of the slowest frames ({worst}), samples of 0.4 ms and more:\n").Append(tree);
            File.WriteAllText(output, text.ToString());
            Debug.Log($"ProfileDump: {output}, {slow.Count} slow of {times.Count} frames");
        }
    }
}
