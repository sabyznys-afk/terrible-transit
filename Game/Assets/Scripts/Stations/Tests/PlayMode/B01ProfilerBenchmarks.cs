using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.TestTools;

namespace TerribleTransit.Stations.PlayModeTests
{
    /// <summary>B01: real Unity profiler measurements (ProfilerRecorder) of representative workloads. Assertions are generous regression guards; the real numbers go to Reports/profiler/b01_tables.md.</summary>
    public class B01ProfilerBenchmarks
    {
        static readonly List<WorkloadResult> Results = new List<WorkloadResult>(); static readonly List<string> Extra = new List<string>();

        static WorkloadSpec Normal() => new WorkloadSpec { Id = "A", Title = "A. Normal gameplay", Description = "Bus on a curved 144-chunk route driven by DrivingController (city profile, scripted throttle/brake/steer), 24 passengers with rule cards (PassengerSimulation + BodyBudget, agitated ones become dynamic), 8 StationCore (5 manned) with door/conductor/mechanic logic, 8 loose crates, rendered through a camera into a 1280x720 RenderTexture (rendering is real only if a GPU device exists, see hardware line).", Passengers = 24, Loose = 8, Carry = 0, Visuals = true, Steps = 3000 };
        static WorkloadSpec High() => new WorkloadSpec { Id = "B", Title = "B. High load, 60 dynamic bodies", Description = "Straight route (accelerate, long constant-speed cruise, brake). BodyBudget filled to its F-005 limits: 12 active passengers (forced agitated) + 40 loose + 8 carry proxies = 60 dynamic roots; 40 passengers total (28 kinematic); 8 stations. Used for the acceptance gate (host physics <= 4 ms, jitter <= 2 cm).", Passengers = 40, Loose = 40, Carry = 8, ForceAgitated = true, StraightRoute = true, Visuals = true, Steps = 3000 };
        static WorkloadSpec Throw() => new WorkloadSpec { Id = "C", Title = "C. Vehicle interaction stress (thrown crates)", Description = "Curved route, 24 passengers, 48 crates (40 loose + 8 carry) thrown every 6 steps (10 per sim second) with GrabState.ThrowVelocity (up to 14 m/s, ContinuousDynamic) inside the moving bus-local volume, with lurch forces applied.", Passengers = 24, Loose = 40, Carry = 8, Throwing = true, ContinuousCrates = true, Visuals = false, Steps = 3000 };
        static WorkloadSpec Long() => new WorkloadSpec { Id = "D", Title = "D. Long duration (10 simulated minutes)", Description = "Normal-gameplay workload without rendering, 36000 fixed steps = 600 simulated seconds, manual stepping (Physics.simulationMode = Script), 4 steps per rendered frame (scaled, faster than real time). Memory checkpoints every simulated minute after forced GC.", Passengers = 24, Loose = 8, Carry = 0, Visuals = false, Steps = 36000, StepsPerFrame = 4, CheckpointEverySteps = 3600 };

        IEnumerator Do(WorkloadSpec s, System.Action<WorkloadResult> check)
        {
            var r = new WorkloadResult(); yield return B01.Run(s, r); Results.Add(r); TestContext.WriteLine(B01.Section(r)); UnityEngine.Debug.Log("B01 " + s.Id + " done: phys p95 " + r.PhysStepMs.P95 + " ms");
            check(r);
        }

        [UnityTest, Order(1)] public IEnumerator A_Normal_Gameplay() { yield return Do(Normal(), r => { Assert.Greater(r.PhysStepMs.N, 100, "recorder produced samples"); Assert.Less(r.PhysStepMs.P95, 8.0, "regression guard (generous)"); Assert.LessOrEqual(r.MaxRoots, 60); }); }
        [UnityTest, Order(2)] public IEnumerator B_High_Load_60_Bodies() { yield return Do(High(), r => { Assert.Greater(r.PhysStepMs.N, 100); Assert.LessOrEqual(r.MaxRoots, 60); Assert.Less(r.PhysStepMs.P95, 16.0, "regression guard (generous; design gate 4 ms is reported separately as PASS/FAIL)"); }); }
        [UnityTest, Order(3)] public IEnumerator C_Thrown_Crates_Stress() { yield return Do(Throw(), r => { Assert.Greater(r.Throws, 100); Assert.LessOrEqual(r.Escapes, r.Throws / 10, "at most 10 percent of throws may leave the bus volume"); Assert.Less(r.PhysStepMs.P95, 16.0); }); }
        [UnityTest, Order(4), Timeout(1500000)] public IEnumerator D_Long_Duration_10_Sim_Minutes() { yield return Do(Long(), r => { Assert.AreEqual(11, r.Checkpoints.Count, "checkpoints at minutes 0..10"); Assert.Less(r.LiveSlopeKbPerMin, 1024.0, "managed live-set growth under 1 MB per simulated minute (generous leak guard)"); }); }

        [UnityTest, Order(5)]
        public IEnumerator E_RawBinaryProfilerCapture_Normal_300_Frames()
        {
            var path = Path.Combine(B01.ProfilerDir(), "b01_playmode_normal.raw"); if (File.Exists(path)) File.Delete(path);
            var s = Normal(); s.Steps = 300; s.WarmupSteps = 60; var r = new WorkloadResult();
            Profiler.logFile = path; Profiler.enableBinaryLog = true; Profiler.enabled = true; Profiler.maxUsedMemory = 256 * 1024 * 1024;
            yield return B01.Run(s, r);
            Profiler.enabled = false; Profiler.enableBinaryLog = false; Profiler.logFile = ""; yield return null; yield return null;
            long size = File.Exists(path) ? new FileInfo(path).Length : -1;
            Extra.Add($"- Runtime API capture (UnityEngine.Profiling.Profiler.logFile + enableBinaryLog + enabled) of workload A, 360 steps: `Reports/profiler/b01_playmode_normal.raw` size {(size < 0 ? "FILE NOT CREATED" : size + " bytes")}; Profiler enabled adds overhead so its timing (phys p95 {B01Fmt(r.PhysStepMs.P95)} ms) is NOT used in the tables");
#if UNITY_EDITOR
            var dataPath = Path.Combine(B01.ProfilerDir(), "b01_playmode_normal.data"); try { UnityEditorInternal.ProfilerDriver.SaveProfile(dataPath); } catch (System.Exception e) { Extra.Add("- ProfilerDriver.SaveProfile failed: " + e.Message); }
            Extra.Add($"- ProfilerDriver.SaveProfile (.data, editor profiler buffer): `Reports/profiler/b01_playmode_normal.data` size {(File.Exists(dataPath) ? new FileInfo(dataPath).Length + " bytes" : "FILE NOT CREATED")}");
#endif
            TestContext.WriteLine("raw size " + size);
            Assert.Greater(r.PhysStepMs.N, 100);
        }
        static string B01Fmt(double v) => v.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture);

        [System.Serializable] public class SD { public int n; public double mean, min, p50, p95, max; }
        [System.Serializable] public class CP { public double minute, managedLiveMb, managedRawMb, totalUsedMb, monoMb; }
        [System.Serializable] public class Dto
        {
            public string id, title, description, hardware, unity; public int passengers, loose, carry, warmupSteps, stepsPerFrame, stepsMeasured, frames, maxRoots, maxActivePassengers, throws, escapes, chunkReached, jitterWindowSteps; public bool visuals, busAtEnd;
            public double simSeconds, wallSeconds, zeroGcFrameFraction, jitterCm, jitterAfter1sCm, jitterAfter5sCm, jitterOverShareAfter1s, liveManagedMbStart, liveManagedMbEnd, monoUsedMbStart, monoUsedMbEnd, totalUsedMbStart, totalUsedMbEnd, gcUsedMbStart, gcUsedMbEnd, liveSlopeKbPerMin, totalUsedSlopeKbPerMin; public long netAllocLogicBytes, netAllocPhysBytes;
            public SD physStepMs, simulateMs, logicMs, physicsSimulateInternalMs, physicsProcessingInternalMs, mainThreadMs, frameWallMs, gcBytesFrame, gcAllocCountFrame, drawCalls, setPassCalls, triangles, ftCpuMainMs, ftCpuRenderMs, ftGpuMs; public List<CP> checkpoints = new List<CP>();
        }
        [System.Serializable] public class Notes { public List<string> lines = new List<string>(); }
        static SD D(Stat s) => new SD { n = s.N, mean = s.Mean, min = s.Min, p50 = s.P50, p95 = s.P95, max = s.Max };

        [OneTimeTearDown]
        public void WriteJson()
        {
            // Raw data only: Tools/Build/b01_report.py turns these files into Reports/b01_profiler_evidence.md. JsonUtility writes NaN as the token NaN; the script maps it to NOT MEASURED.
            foreach (var r in Results)
            {
                var d = new Dto { id = r.Spec.Id, title = r.Spec.Title, description = r.Spec.Description, hardware = B01.Hardware(), unity = Application.unityVersion, passengers = r.Spec.Passengers, loose = r.Spec.Loose, carry = r.Spec.Carry, warmupSteps = r.Spec.WarmupSteps, stepsPerFrame = r.Spec.StepsPerFrame, visuals = r.Spec.Visuals,
                    stepsMeasured = r.StepsMeasured, frames = r.Frames, maxRoots = r.MaxRoots, maxActivePassengers = r.MaxActivePassengers, throws = r.Throws, escapes = r.Escapes, chunkReached = r.ChunkReached, busAtEnd = r.BusAtEnd, jitterWindowSteps = r.JitterWindowSteps,
                    simSeconds = r.SimSeconds, wallSeconds = r.WallSeconds, zeroGcFrameFraction = r.ZeroGcFrameFraction, jitterCm = r.JitterCm, jitterAfter1sCm = r.JitterAfter1sCm, jitterAfter5sCm = r.JitterAfter5sCm, jitterOverShareAfter1s = r.JitterOverShareAfter1s, liveManagedMbStart = r.LiveManagedMbStart, liveManagedMbEnd = r.LiveManagedMbEnd, monoUsedMbStart = r.MonoUsedMbStart, monoUsedMbEnd = r.MonoUsedMbEnd,
                    totalUsedMbStart = r.TotalUsedMbStart, totalUsedMbEnd = r.TotalUsedMbEnd, gcUsedMbStart = r.GcUsedMbStart, gcUsedMbEnd = r.GcUsedMbEnd, liveSlopeKbPerMin = r.LiveSlopeKbPerMin, totalUsedSlopeKbPerMin = r.TotalUsedSlopeKbPerMin, netAllocLogicBytes = r.NetAllocLogic, netAllocPhysBytes = r.NetAllocPhys,
                    physStepMs = D(r.PhysStepMs), simulateMs = D(r.SimulateMs), logicMs = D(r.LogicMs), physicsSimulateInternalMs = D(r.PhysSimulateInternalMs), physicsProcessingInternalMs = D(r.PhysProcessingInternalMs), mainThreadMs = D(r.MainThreadMs), frameWallMs = D(r.FrameWallMs), gcBytesFrame = D(r.GcBytesFrame), gcAllocCountFrame = D(r.GcCountFrame), drawCalls = D(r.DrawCalls), setPassCalls = D(r.SetPass), triangles = D(r.Tris), ftCpuMainMs = D(r.FtMain), ftCpuRenderMs = D(r.FtRender), ftGpuMs = D(r.FtGpu) };
                foreach (var c in r.Checkpoints) d.checkpoints.Add(new CP { minute = c.minute, managedLiveMb = c.managedLiveMb, managedRawMb = c.managedRawMb, totalUsedMb = c.totalUsedMb, monoMb = c.monoMb });
                File.WriteAllText(Path.Combine(B01.ProfilerDir(), "b01_" + r.Spec.Id + ".json"), JsonUtility.ToJson(d, true));
                if (r.Checkpoints.Count > 0) { var sb = new StringBuilder("minute,live_managed_mb,managed_mb_before_gc,total_used_mb,mono_used_mb\n"); foreach (var c in r.Checkpoints) sb.Append(System.FormattableString.Invariant($"{c.minute},{c.managedLiveMb},{c.managedRawMb},{c.totalUsedMb},{c.monoMb}\n")); File.WriteAllText(Path.Combine(B01.ProfilerDir(), "b01_" + r.Spec.Id + "_memory.csv"), sb.ToString()); }
            }
            var n = new Notes(); n.lines.AddRange(Extra); File.WriteAllText(Path.Combine(B01.ProfilerDir(), "b01_notes.json"), JsonUtility.ToJson(n, true));
        }
    }
}
