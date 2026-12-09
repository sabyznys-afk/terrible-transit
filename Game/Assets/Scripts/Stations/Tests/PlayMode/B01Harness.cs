using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using TerribleTransit.Contracts;
using TerribleTransit.Contracts.Reference;
using TerribleTransit.Passengers;
using TerribleTransit.Routes;
using TerribleTransit.Sim;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Profiling;

namespace TerribleTransit.Stations.PlayModeTests
{
    /// <summary>B01 profiler harness. Every number is read from Unity.Profiling (ProfilerRecorder / ProfilerMarker), FrameTimingManager, or the .NET GC counters (labelled as such).</summary>
    public readonly struct Stat
    {
        public readonly int N; public readonly double Mean, Min, P50, P95, Max;
        public Stat(List<double> v)
        {
            N = v.Count; if (N == 0) { Mean = Min = P50 = P95 = Max = double.NaN; return; }
            var a = v.ToArray(); Array.Sort(a); double s = 0; foreach (var x in a) s += x;
            Mean = s / N; Min = a[0]; Max = a[N - 1]; P50 = a[Math.Max(0, (int)Math.Ceiling(N * 0.50) - 1)]; P95 = a[Math.Max(0, (int)Math.Ceiling(N * 0.95) - 1)];
        }
        public bool Has => N > 0;
    }

    public sealed class WorkloadSpec
    {
        public string Id, Title, Description;
        public int Passengers, Loose, Carry, Stations = 8;
        public bool Visuals, Throwing, ForceAgitated, StraightRoute, ContinuousCrates;
        public int WarmupSteps = 180, Steps = 3000, StepsPerFrame = 1, CheckpointEverySteps;
        public int Seed = 12345;
    }

    public sealed class WorkloadResult
    {
        public WorkloadSpec Spec; public int Frames, StepsMeasured; public double SimSeconds;
        public Stat PhysStepMs, SimulateMs, LogicMs, PhysSimulateInternalMs, PhysProcessingInternalMs, MainThreadMs, FrameWallMs, GcBytesFrame, GcCountFrame, DrawCalls, SetPass, Tris, FtMain, FtRender, FtGpu;
        public long NetAllocLogic, NetAllocPhys; public double ZeroGcFrameFraction;
        public double TotalUsedMbStart, TotalUsedMbEnd, GcUsedMbStart, GcUsedMbEnd, LiveManagedMbStart, LiveManagedMbEnd, MonoUsedMbStart, MonoUsedMbEnd;
        public double JitterCm = double.NaN, JitterAfter1sCm = double.NaN, JitterAfter5sCm = double.NaN, JitterOverShareAfter1s = double.NaN; public int JitterWindowSteps; public int MaxRoots, MaxActivePassengers, Throws, Escapes, ChunkReached; public bool BusAtEnd;
        public List<string> Notes = new List<string>(); public List<(double minute, double managedLiveMb, double managedRawMb, double totalUsedMb, double monoMb)> Checkpoints = new List<(double, double, double, double, double)>();
        public double LiveSlopeKbPerMin = double.NaN, TotalUsedSlopeKbPerMin = double.NaN; public double WallSeconds;
    }

    public sealed class BusWorld
    {
        public const float Dt = 1f / 60f;
        public static readonly ProfilerMarker MLogic = new ProfilerMarker(ProfilerCategory.Scripts, "B01.Logic");
        public static readonly ProfilerMarker MPhys = new ProfilerMarker(ProfilerCategory.Scripts, "B01.PhysicsStep");
        public static readonly ProfilerMarker MSim = new ProfilerMarker(ProfilerCategory.Scripts, "B01.Simulate");

        readonly WorkloadSpec _s; GameObject _root; Transform _bus; Rigidbody _busRb; Camera _cam; RenderTexture _rt;
        public DrivingController Drive; public PassengerSimulation Sim; public BodyBudget Budget;
        readonly List<Rigidbody> _pass = new List<Rigidbody>(); readonly List<Rigidbody> _crates = new List<Rigidbody>(); readonly List<Vector3> _seat = new List<Vector3>();
        StationCore[] _stations; DoorLogic _door = new DoorLogic(); ConductorLogic _cond = new ConductorLogic(); MechanicLogic _mech = new MechanicLogic();
        readonly Dictionary<string, float> _world = new Dictionary<string, float> { { "speed", 0f }, { "lurch", 0f }, { "noise", 0f } };
        readonly LurchForce _lurch = new LurchForce(); System.Random _rnd; int _ticketId;
        float _prevSpeed, _prevYaw; public float Speed, AccelMps2, YawRateRad; Vector3 _localAccel; DriverInput _lastIn;
        public int Step; public float Max1sM, Max5sM; public int Over1s, Samples1s; Vector3[] _prev, _prev2; List<Rigidbody> _tracked = new List<Rigidbody>(); int _qualRun; public float MaxJitterM; public int JitterSteps;
        public int Throws, Escapes; public int MaxRoots, MaxActive; readonly HashSet<Rigidbody> _escaped = new HashSet<Rigidbody>();
        public IReadOnlyList<Rigidbody> Crates => _crates;

        public BusWorld(WorkloadSpec s) { _s = s; }

        static RouteSource MakeRoute(bool straight)
        {
            int[] turns = { 0, 0, 30, -30, 0, 45, 0, -45, 0, 20, -20, 0 }; var specs = new List<string>(); int n = straight ? 90 : turns.Length * 12;
            for (int i = 0; i < n; i++)
            {
                int t = straight ? 0 : turns[i % turns.Length];
                specs.Add((i == 0 ? "id: p0\nstart: [0,0,0]\n" : "id: p" + i + "\n") + (t == 0 ? "generate:\n  kind: straight\n" : "generate:\n  kind: arc\n  turn_degrees: " + t + "\n"));
            }
            return new RouteSource("b01", RouteBaker.BakeSpecs(specs).Value);
        }

        static void AddBox(Transform parent, Vector3 c, Vector3 size) { var b = new GameObject("Wall").AddComponent<BoxCollider>(); b.transform.SetParent(parent, false); b.center = c; b.size = size; }
        static void StripRenderer(GameObject g) { var mr = g.GetComponent<MeshRenderer>(); if (mr) UnityEngine.Object.DestroyImmediate(mr); var mf = g.GetComponent<MeshFilter>(); if (mf) UnityEngine.Object.DestroyImmediate(mf); }

        public void Build()
        {
            _rnd = new System.Random(_s.Seed); _root = new GameObject("B01World"); _bus = new GameObject("Bus").transform; _bus.SetParent(_root.transform);
            _busRb = _bus.gameObject.AddComponent<Rigidbody>(); _busRb.isKinematic = true; _busRb.interpolation = RigidbodyInterpolation.None;
            AddBox(_bus, new Vector3(0, -0.1f, 0), new Vector3(3f, 0.2f, 12f)); AddBox(_bus, new Vector3(-1.6f, 1f, 0), new Vector3(0.2f, 2f, 12f)); AddBox(_bus, new Vector3(1.6f, 1f, 0), new Vector3(0.2f, 2f, 12f));
            AddBox(_bus, new Vector3(0, 1f, -6.1f), new Vector3(3f, 2f, 0.2f)); AddBox(_bus, new Vector3(0, 1f, 6.1f), new Vector3(3f, 2f, 0.2f)); AddBox(_bus, new Vector3(0, 2.1f, 0), new Vector3(3f, 0.2f, 12f));
            if (_s.Visuals)
            {
                var body = GameObject.CreatePrimitive(PrimitiveType.Cube); UnityEngine.Object.DestroyImmediate(body.GetComponent<Collider>()); body.transform.SetParent(_bus, false); body.transform.localPosition = new Vector3(0, 1f, 0); body.transform.localScale = new Vector3(3.3f, 2.4f, 12.3f);
                var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); UnityEngine.Object.DestroyImmediate(floor.GetComponent<Collider>()); floor.transform.SetParent(_root.transform); floor.transform.position = new Vector3(0, -2f, 0); floor.transform.localScale = new Vector3(4000, 0.1f, 4000);
                _cam = new GameObject("B01Cam").AddComponent<Camera>(); _cam.transform.SetParent(_root.transform); _rt = new RenderTexture(1280, 720, 24); _cam.targetTexture = _rt; _cam.clearFlags = CameraClearFlags.SolidColor; _cam.farClipPlane = 500f;
                var l = new GameObject("B01Light").AddComponent<Light>(); l.type = LightType.Directional; l.transform.SetParent(_root.transform); l.transform.rotation = Quaternion.Euler(50, 30, 0);
            }
            var route = MakeRoute(_s.StraightRoute); var prof = HandlingProfiles.City; Drive = new DrivingController(new BusRouteFollower(route, prof.Type, prof.Id), prof);
            Budget = new BodyBudget(); Sim = new PassengerSimulation(Budget); Sim.TierChanged += OnTier;
            int rows = Math.Max(1, (_s.Passengers + 1) / 2); float spacing = Math.Min(0.9f, 10.4f / rows);
            for (int i = 0; i < _s.Passengers; i++)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Capsule); g.name = "pax" + i; if (!_s.Visuals) StripRenderer(g); g.transform.SetParent(_bus, false); g.transform.localScale = new Vector3(0.5f, 0.8f, 0.5f);
                var seat = new Vector3((i % 2 == 0 ? -1.15f : 1.15f), 0.85f, -5.2f + spacing * (i / 2)); _seat.Add(seat); g.transform.localPosition = seat;
                var rb = g.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.mass = 70f; rb.linearDamping = 0.05f; rb.angularDamping = 0.2f; rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ; _pass.Add(rb);
                var card = new RuleCardData { CardId = "c" + i, ArchetypeId = "a" + (i % 6) };
                card.WantAll.Add(new Condition("speed", CompareOp.Le, _s.ForceAgitated ? -1f : 8f + (i % 8) * 2.5f));   // forced: never satisfiable -> Agitated soon after boarding
                Sim.Add(new PassengerAgent(i, card.ArchetypeId, card));
            }
            for (int i = 0; i < _s.Loose + _s.Carry; i++)
            {
                bool carry = i >= _s.Loose; var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = (carry ? "carry" : "loose") + i; if (!_s.Visuals) StripRenderer(g);
                g.transform.SetParent(_root.transform); g.transform.localScale = Vector3.one * (carry ? 0.3f : 0.4f); g.transform.position = _bus.TransformPoint(new Vector3(-0.55f + 1.1f * (float)_rnd.NextDouble(), 0.6f + 0.35f * (i % 4), -5.4f + 10.8f * (float)_rnd.NextDouble()));
                var rb = g.AddComponent<Rigidbody>(); rb.mass = carry ? 3f : 5f; rb.linearDamping = 0.05f; rb.angularDamping = 0.2f; rb.interpolation = RigidbodyInterpolation.None;
                if (_s.ContinuousCrates) rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                if (!Budget.TryAcquire(carry ? BodyKind.CarryProxy : BodyKind.LooseObject, 1000 + i, 50, out _)) throw new Exception("body budget refused crate " + i);
                _crates.Add(rb);
            }
            var reg = new StationRegistry(); _stations = new StationCore[8]; for (int i = 0; i < 8; i++) { _stations[i] = new StationCore((StationId)i, reg); if (i < 5) _stations[i].SetOperator(new PlayerId((ulong)(i + 1))); }
            foreach (var c in _crates) _tracked.Add(c); foreach (var p in _pass) _tracked.Add(p);
            _prev = new Vector3[_tracked.Count]; _prev2 = new Vector3[_tracked.Count];
            if (_s.Visuals) MoveCamera();
        }

        void OnTier(int id, SimTier t)
        {
            var rb = _pass[id]; if (t == SimTier.Active) { rb.transform.SetParent(_root.transform, true); rb.isKinematic = false; rb.linearVelocity = Quaternion.Euler(0, Drive.Bus.YawDegrees, 0) * Vector3.forward * Speed; }   // a body leaving its seat keeps the bus velocity
            else { rb.isKinematic = true; rb.transform.SetParent(_bus, false); rb.transform.localPosition = _seat[id]; rb.transform.localRotation = Quaternion.identity; }
        }

        public DriverInput InputAt(float t)
        {
            if (_s.StraightRoute) { float th = 0.8f; if (t > 40f) return new DriverInput { Brake = 1f }; return new DriverInput { Throttle = th }; }     // accelerate, long constant-speed straight cruise, brake
            float c = t % 60f; var i = new DriverInput { Steer = Mathf.Sin(t * 0.5f) * 0.6f }; if (c < 35f) i.Throttle = 0.8f; else if (c < 45f) i.Brake = 1f; else i.Throttle = 0.5f; return i;
        }

        public void Logic()
        {
            long a0 = GC.GetAllocatedBytesForCurrentThread(); float t = Step * Dt;
            using (MLogic.Auto())
            {
                _lastIn = InputAt(t); var cmd = new DriverCommand { Input = _lastIn, AgeSec = 0f, Valid = true }; float eff = _stations[0].Efficiency;
                Drive.Tick(Dt, cmd, 30f, eff);
                var b = Drive.Bus; Speed = b.SpeedKph / 3.6f; AccelMps2 = (Speed - _prevSpeed) / Dt; float dy = Mathf.DeltaAngle(_prevYaw, b.YawDegrees) * Mathf.Deg2Rad; YawRateRad = dy / Dt; _prevSpeed = Speed; _prevYaw = b.YawDegrees;
                _localAccel = new Vector3(-Speed * YawRateRad, 0f, AccelMps2);
                _world["speed"] = Speed; _world["lurch"] = Mathf.Abs(AccelMps2); _world["noise"] = 40f + Speed;
                Sim.Step(Dt, _world);
                for (int i = 0; i < _stations.Length; i++) { var e = _stations[i].Efficiency; if (e < 0f) throw new Exception("x"); }
                _door.Update(Dt, false, _stations[3].Efficiency); _cond.Update(Dt, _stations[2].Efficiency, null); _mech.Update(Dt, Speed, _lastIn.Throttle, _stations[4].Efficiency);
                if (Step % 120 == 0 && _cond.Queue.Count < 50) _cond.Enqueue(new FareTicket { PassengerId = _ticketId++, Fare = 2, HasPass = (_ticketId & 1) == 0 });
                if (Step % 60 == 30) _cond.ServeNext();
                if (Step % 600 == 0) { _door.Open(0f); } else if (Step % 600 == 300) { _door.SetRamp(false, 0f); _door.Close(); }
                if (Budget.DynamicRoots > MaxRoots) MaxRoots = Budget.DynamicRoots;
                if (Step % 60 == 0) { int act = Sim.ActiveCount; if (act > MaxActive) MaxActive = act; }
            }
            NetLogic += GC.GetAllocatedBytesForCurrentThread() - a0;
        }
        public long NetLogic, NetPhys;

        public void Physics()
        {
            long a0 = GC.GetAllocatedBytesForCurrentThread(); var b = Drive.Bus;
            using (MPhys.Auto())
            {
                var rot = Quaternion.Euler(0, b.YawDegrees, 0); _busRb.MovePosition(new Vector3(b.Position.X, b.Position.Y, b.Position.Z)); _busRb.MoveRotation(rot);
                var la = _lurch.AccelerationOn(new Float3(_localAccel.x, _localAccel.y, _localAccel.z)); var wa = rot * new Vector3(la.X, la.Y, la.Z);
                for (int i = 0; i < _pass.Count; i++) if (!_pass[i].isKinematic) _pass[i].AddForce(wa, ForceMode.Acceleration);
                for (int i = 0; i < _crates.Count; i++) _crates[i].AddForce(wa, ForceMode.Acceleration);
                using (MSim.Auto()) UnityEngine.Physics.Simulate(Dt);
            }
            NetPhys += GC.GetAllocatedBytesForCurrentThread() - a0; Step++;
        }

        public void ThrowOne()
        {
            if (_crates.Count == 0) return; var rb = _crates[Throws % _crates.Count]; Throws++; _escaped.Remove(rb);
            var rot = Quaternion.Euler(0, Drive.Bus.YawDegrees, 0); float n() => (float)_rnd.NextDouble() * 2f - 1f;
            var aim = new Float3(n(), 0.15f, n()); var v = GrabState.ThrowVelocity(aim, 0.6f + 0.4f * (float)_rnd.NextDouble(), rb.mass);
            rb.position = _bus.TransformPoint(new Vector3(0.5f * n(), 1.0f, 3f * n())); rb.linearVelocity = rot * (new Vector3(v.X, v.Y, v.Z)) + rot * Vector3.forward * Speed; rb.angularVelocity = Vector3.zero;
        }

        public void CheckEscapes()
        {
            for (int i = 0; i < _crates.Count; i++)
            {
                var l = _bus.InverseTransformPoint(_crates[i].position);
                if ((Mathf.Abs(l.x) > 1.75f || Mathf.Abs(l.z) > 6.25f || l.y > 2.35f || l.y < -0.4f) && _escaped.Add(_crates[i])) { Escapes++; _crates[i].position = _bus.TransformPoint(new Vector3(0, 1f, 0)); _crates[i].linearVelocity = Vector3.zero; }
            }
        }

        public void SampleJitter()
        {
            bool q = Mathf.Abs(AccelMps2) < 0.02f && Mathf.Abs(YawRateRad) < 0.005f && Speed > 3f && Mathf.Abs(Drive.Bus.LateralOffsetM) < 1.6f && !(_lastIn.Steer != 0f); _qualRun = q ? _qualRun + 1 : 0; if (q) JitterSteps++;
            for (int i = 0; i < _tracked.Count; i++)
            {
                var l = _bus.InverseTransformPoint(_tracked[i].position);
                if (_qualRun >= 3 && !_tracked[i].isKinematic)
                {
                    float j = (l - 2f * _prev[i] + _prev2[i]).magnitude;
                    if (_qualRun > 60) Max1sM = Mathf.Max(Max1sM, j); if (_qualRun > 300) Max5sM = Mathf.Max(Max5sM, j); if (_qualRun > 60 && j > 0.02f) Over1s++; if (_qualRun > 60) Samples1s++;
                    MaxJitterM = Mathf.Max(MaxJitterM, j);
                }
                _prev2[i] = _prev[i]; _prev[i] = l;
            }
        }

        public void MoveCamera() { if (!_cam) return; _cam.transform.position = _bus.position + new Vector3(0, 14f, -16f); _cam.transform.LookAt(_bus.position); }
        public void Render() { if (_cam) { MoveCamera(); } }
        public int Chunk => Drive.Bus.RouteChunk; public bool AtEnd => Drive.Bus.AtEnd;

        public void Dispose() { if (_rt) { if (_cam) _cam.targetTexture = null; _rt.Release(); UnityEngine.Object.DestroyImmediate(_rt); } if (_root) UnityEngine.Object.DestroyImmediate(_root); }
    }

    public static class B01
    {
        public static string ReportsDir() { var d = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Reports")); Directory.CreateDirectory(d); return d; }
        public static string ProfilerDir() { var d = Path.Combine(ReportsDir(), "profiler"); Directory.CreateDirectory(d); return d; }

        static ProfilerRecorder Start(ProfilerCategory c, string n, int cap) => ProfilerRecorder.StartNew(c, n, cap);
        static List<double> Samples(ProfilerRecorder r, double scale)
        {
            var l = new List<double>(); if (!r.Valid || r.Count == 0) return l; var tmp = new List<ProfilerRecorderSample>(r.Count); r.CopyTo(tmp); foreach (var s in tmp) l.Add(s.Value * scale); return l;
        }
        const double NsToMs = 1e-6, BToMb = 1.0 / (1024.0 * 1024.0);

        public static IEnumerator Run(WorkloadSpec s, WorkloadResult res)
        {
            res.Spec = s; var oldMode = Physics.simulationMode; Physics.simulationMode = SimulationMode.Script; int oldV = QualitySettings.vSyncCount; int oldFps = Application.targetFrameRate; QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
            var w = new BusWorld(s); w.Build(); int stepCap = Math.Max(4096, s.Steps + 16);
            ProfilerRecorder rPhys = Start(ProfilerCategory.Scripts, "B01.PhysicsStep", stepCap), rSim = Start(ProfilerCategory.Scripts, "B01.Simulate", stepCap), rLogic = Start(ProfilerCategory.Scripts, "B01.Logic", stepCap),
                rPhysSim = Start(ProfilerCategory.Physics, "Physics.Simulate", stepCap), rPhysProc = Start(ProfilerCategory.Physics, "Physics.Processing", stepCap),
                rMain = Start(ProfilerCategory.Internal, "Main Thread", 1), rGc = Start(ProfilerCategory.Memory, "GC Allocated In Frame", 1), rGcN = Start(ProfilerCategory.Memory, "GC Allocation In Frame Count", 1),
                rTotal = Start(ProfilerCategory.Memory, "Total Used Memory", 1), rGcUsed = Start(ProfilerCategory.Memory, "GC Used Memory", 1),
                rDraw = Start(ProfilerCategory.Render, "Draw Calls Count", 1), rSet = Start(ProfilerCategory.Render, "SetPass Calls Count", 1), rTri = Start(ProfilerCategory.Render, "Triangles Count", 1);
            var main = new List<double>(); var gc = new List<double>(); var gcN = new List<double>(); var wall = new List<double>(); var dc = new List<double>(); var sp = new List<double>(); var tri = new List<double>();
            var ftM = new List<double>(); var ftR = new List<double>(); var ftG = new List<double>(); var ft = new FrameTiming[1]; int zero = 0;
            int total = s.WarmupSteps + s.Steps; bool measuring = false; bool skip = false; double last = Time.realtimeSinceStartupAsDouble; var wallSw = Stopwatch.StartNew(); long nextCp = 0; int framesMeasured = 0;
            yield return null;
            while (w.Step < total)
            {
                for (int k = 0; k < s.StepsPerFrame && w.Step < total; k++)
                {
                    if (!measuring && w.Step >= s.WarmupSteps)
                    {
                        measuring = true; rPhys.Reset(); rSim.Reset(); rLogic.Reset(); rPhysSim.Reset(); rPhysProc.Reset(); rPhys.Start(); rSim.Start(); rLogic.Start(); rPhysSim.Start(); rPhysProc.Start();   // Reset() also stops a recorder w.NetLogic = 0; w.NetPhys = 0; w.MaxJitterM = 0; w.Max1sM = 0; w.Max5sM = 0; w.Over1s = 0; w.Samples1s = 0; w.JitterSteps = 0; w.Throws = 0; w.Escapes = 0; w.MaxRoots = 0; w.MaxActive = 0;
                        Collect(); res.LiveManagedMbStart = GC.GetTotalMemory(true) * BToMb; res.MonoUsedMbStart = Profiler.GetMonoUsedSizeLong() * BToMb; res.TotalUsedMbStart = rTotal.Valid ? rTotal.LastValue * BToMb : double.NaN; res.GcUsedMbStart = rGcUsed.Valid ? rGcUsed.LastValue * BToMb : double.NaN; skip = true;
                    }
                    w.Logic(); if (s.Throwing && w.Step % 6 == 0) w.ThrowOne(); w.Physics(); if (measuring) { w.SampleJitter(); if (s.Throwing && w.Step % 6 == 0) w.CheckEscapes(); }
                }
                if (s.Visuals) w.Render();
                yield return null;
                double now = Time.realtimeSinceStartupAsDouble;
                if (measuring && !skip)
                {
                    framesMeasured++; wall.Add((now - last) * 1000.0);
                    if (rMain.Valid) main.Add(rMain.LastValue * NsToMs); if (rGc.Valid) { gc.Add(rGc.LastValue); if (rGc.LastValue == 0) zero++; } if (rGcN.Valid) gcN.Add(rGcN.LastValue);
                    if (rDraw.Valid) dc.Add(rDraw.LastValue); if (rSet.Valid) sp.Add(rSet.LastValue); if (rTri.Valid) tri.Add(rTri.LastValue);
                    if (s.Visuals && FrameTimingManager.IsFeatureEnabled()) { FrameTimingManager.CaptureFrameTimings(); if (FrameTimingManager.GetLatestTimings(1, ft) > 0) { ftM.Add(ft[0].cpuMainThreadFrameTime); ftR.Add(ft[0].cpuRenderThreadFrameTime); ftG.Add(ft[0].gpuFrameTime); } }
                }
                last = now; skip = false;
                if (measuring && s.CheckpointEverySteps > 0 && w.Step - s.WarmupSteps >= nextCp)
                {
                    double raw = GC.GetTotalMemory(false) * BToMb; Collect(); double live = GC.GetTotalMemory(true) * BToMb; double tot = rTotal.Valid ? rTotal.LastValue * BToMb : double.NaN; double mono = Profiler.GetMonoUsedSizeLong() * BToMb;
                    res.Checkpoints.Add(((w.Step - s.WarmupSteps) * (double)BusWorld.Dt / 60.0, live, raw, tot, mono)); nextCp += s.CheckpointEverySteps; skip = true;
                }
            }
            res.WallSeconds = wallSw.Elapsed.TotalSeconds; res.Frames = framesMeasured; res.StepsMeasured = s.Steps; res.SimSeconds = s.Steps * (double)BusWorld.Dt;
            double perStep = NsToMs / s.StepsPerFrame;   // one recorder sample = sum over one frame
            res.PhysStepMs = new Stat(Samples(rPhys, perStep)); res.SimulateMs = new Stat(Samples(rSim, perStep)); res.LogicMs = new Stat(Samples(rLogic, perStep)); res.PhysSimulateInternalMs = new Stat(Samples(rPhysSim, perStep)); res.PhysProcessingInternalMs = new Stat(Samples(rPhysProc, perStep));
            res.MainThreadMs = new Stat(main); res.FrameWallMs = new Stat(wall); res.GcBytesFrame = new Stat(gc); res.GcCountFrame = new Stat(gcN); res.DrawCalls = new Stat(dc); res.SetPass = new Stat(sp); res.Tris = new Stat(tri); res.FtMain = new Stat(ftM); res.FtRender = new Stat(ftR); res.FtGpu = new Stat(ftG);
            res.ZeroGcFrameFraction = gc.Count > 0 ? zero / (double)gc.Count : double.NaN; res.NetAllocLogic = w.NetLogic; res.NetAllocPhys = w.NetPhys;
            Collect(); res.LiveManagedMbEnd = GC.GetTotalMemory(true) * BToMb; res.MonoUsedMbEnd = Profiler.GetMonoUsedSizeLong() * BToMb; res.TotalUsedMbEnd = rTotal.Valid ? rTotal.LastValue * BToMb : double.NaN; res.GcUsedMbEnd = rGcUsed.Valid ? rGcUsed.LastValue * BToMb : double.NaN;
            res.JitterCm = w.JitterSteps >= 10 ? w.MaxJitterM * 100.0 : double.NaN; res.JitterWindowSteps = w.JitterSteps; bool jm = w.JitterSteps >= 10; res.JitterAfter1sCm = jm && w.Samples1s > 0 ? w.Max1sM * 100.0 : double.NaN; res.JitterAfter5sCm = jm && w.JitterSteps > 300 ? w.Max5sM * 100.0 : double.NaN; res.JitterOverShareAfter1s = w.Samples1s > 0 ? w.Over1s / (double)w.Samples1s : double.NaN; res.MaxRoots = w.MaxRoots; res.MaxActivePassengers = w.MaxActive; res.Throws = w.Throws; res.Escapes = w.Escapes; res.ChunkReached = w.Chunk; res.BusAtEnd = w.AtEnd;
            if (res.Checkpoints.Count >= 3) { res.LiveSlopeKbPerMin = Slope(res.Checkpoints, c => c.managedLiveMb) * 1024.0; res.TotalUsedSlopeKbPerMin = Slope(res.Checkpoints, c => c.totalUsedMb) * 1024.0; }
            foreach (var r in new[] { rPhys, rSim, rLogic, rPhysSim, rPhysProc, rMain, rGc, rGcN, rTotal, rGcUsed, rDraw, rSet, rTri }) r.Dispose();
            w.Dispose(); Physics.simulationMode = oldMode; QualitySettings.vSyncCount = oldV; Application.targetFrameRate = oldFps;
        }

        static void Collect() { GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); }
        static double Slope(List<(double minute, double managedLiveMb, double managedRawMb, double totalUsedMb, double monoMb)> p, Func<(double minute, double managedLiveMb, double managedRawMb, double totalUsedMb, double monoMb), double> y)
        {
            double n = p.Count, sx = 0, sy = 0, sxy = 0, sxx = 0; foreach (var c in p) { double x = c.minute, v = y(c); if (double.IsNaN(v)) return double.NaN; sx += x; sy += v; sxy += x * v; sxx += x * x; }
            double d = n * sxx - sx * sx; return Math.Abs(d) < 1e-12 ? double.NaN : (n * sxy - sx * sy) / d;
        }

        // ---------- report ----------
        static string F(double v, string f = "0.000") => double.IsNaN(v) ? "NOT MEASURED" : v.ToString(f, CultureInfo.InvariantCulture);
        static string Row(string name, Stat st, string unit, string method, string f = "0.000") => st.Has ? $"| {name} | {F(st.Mean, f)} | {F(st.P50, f)} | {F(st.P95, f)} | {F(st.Max, f)} | {unit} | {method} | {st.N} |\n" : $"| {name} | NOT MEASURED | | | | {unit} | {method} (recorder invalid / no samples) | 0 |\n";

        public static string Hardware()
        {
            string cfg = Application.isEditor ? "Unity Editor PlayMode, Mono JIT" : "Player"; string opt = "";
#if UNITY_EDITOR
            opt = ", code optimization = " + UnityEditor.Compilation.CompilationPipeline.codeOptimization + ", batchmode=" + Application.isBatchMode;
#endif
            return $"{SystemInfo.processorType}, {SystemInfo.processorCount} logical cores, {SystemInfo.systemMemorySize} MB RAM; GPU {SystemInfo.graphicsDeviceName} ({SystemInfo.graphicsDeviceType}); {SystemInfo.operatingSystem}; Unity {Application.unityVersion}; {cfg}{opt}";
        }

        public static string Section(WorkloadResult r)
        {
            var s = r.Spec; var sb = new StringBuilder();
            sb.Append($"### {s.Title}\n\n{s.Description}\n\n- Measured window: {r.StepsMeasured} fixed steps ({r.SimSeconds:0.0} simulated s at dt=1/60), {r.Frames} frames after {s.WarmupSteps} warm-up steps, {s.StepsPerFrame} step(s)/frame, wall time {r.WallSeconds:0.0} s\n");
            sb.Append($"- Bodies: {s.Passengers} passengers, {s.Loose} loose + {s.Carry} carry-proxy crates, 8 stations ticking (5 manned, 3 Clunky Auto); max BodyBudget dynamic roots seen {r.MaxRoots} (cap 60), max active passengers {r.MaxActivePassengers} (cap 12); route chunk reached {r.ChunkReached}{(r.BusAtEnd ? " (bus reached route end)" : "")}\n\n");
            sb.Append("| metric | mean | p50 | p95 | max | unit | method | samples |\n|---|---|---|---|---|---|---|---|\n");
            sb.Append(Row("host physics step (MovePosition + lurch + Simulate)", r.PhysStepMs, "ms", "ProfilerRecorder on ProfilerMarker B01.PhysicsStep, 1 sample per step"));
            sb.Append(Row("Physics.Simulate call only", r.SimulateMs, "ms", "ProfilerRecorder on ProfilerMarker B01.Simulate"));
            sb.Append(Row("Unity internal marker Physics.Simulate", r.PhysSimulateInternalMs, "ms", "ProfilerRecorder(ProfilerCategory.Physics, \"Physics.Simulate\")"));
            sb.Append(Row("Unity internal marker Physics.Processing", r.PhysProcessingInternalMs, "ms", "ProfilerRecorder(ProfilerCategory.Physics, \"Physics.Processing\")"));
            sb.Append(Row("game logic step (driver, passengers, stations)", r.LogicMs, "ms", "ProfilerRecorder on ProfilerMarker B01.Logic"));
            sb.Append(Row("Main Thread frame time", r.MainThreadMs, "ms/frame", "ProfilerRecorder(Internal, \"Main Thread\")", "0.000"));
            sb.Append(Row("wall-clock frame time", r.FrameWallMs, "ms/frame", "Time.realtimeSinceStartup delta (includes test-runner + editor overhead)"));
            sb.Append(Row("GC Allocated In Frame", r.GcBytesFrame, "bytes/frame", "ProfilerRecorder(Memory, \"GC Allocated In Frame\")", "0"));
            sb.Append(Row("GC allocation count", r.GcCountFrame, "allocs/frame", "ProfilerRecorder(Memory, \"GC Allocation In Frame Count\")", "0.0"));
            if (s.Visuals)
            {
                sb.Append(Row("Draw calls", r.DrawCalls, "count", "ProfilerRecorder(Render, \"Draw Calls Count\")", "0"));
                sb.Append(Row("SetPass calls", r.SetPass, "count", "ProfilerRecorder(Render, \"SetPass Calls Count\")", "0"));
                sb.Append(Row("Triangles", r.Tris, "count", "ProfilerRecorder(Render, \"Triangles Count\")", "0"));
                sb.Append(Row("FrameTimingManager CPU main", r.FtMain, "ms", "FrameTimingManager.GetLatestTimings"));
                sb.Append(Row("FrameTimingManager CPU render thread", r.FtRender, "ms", "FrameTimingManager.GetLatestTimings"));
                sb.Append(Row("FrameTimingManager GPU", r.FtGpu, "ms", "FrameTimingManager.GetLatestTimings"));
            }
            sb.Append($"\n- Frames with zero GC alloc: {F(r.ZeroGcFrameFraction * 100, "0.0")} percent. .NET cross-check (GC.GetAllocatedBytesForCurrentThread): logic {r.NetAllocLogic} B total ({F(r.NetAllocLogic / (double)r.StepsMeasured, "0.00")} B/step), physics section {r.NetAllocPhys} B total ({F(r.NetAllocPhys / (double)r.StepsMeasured, "0.00")} B/step)\n");
            sb.Append($"- Memory (start -> end of window): live managed after forced GC {F(r.LiveManagedMbStart, "0.00")} -> {F(r.LiveManagedMbEnd, "0.00")} MB; Mono used size {F(r.MonoUsedMbStart, "0.00")} -> {F(r.MonoUsedMbEnd, "0.00")} MB; Profiler 'Total Used Memory' {F(r.TotalUsedMbStart, "0.0")} -> {F(r.TotalUsedMbEnd, "0.0")} MB; 'GC Used Memory' {F(r.GcUsedMbStart, "0.00")} -> {F(r.GcUsedMbEnd, "0.00")} MB\n");
            sb.Append($"- Jitter (max second difference of bus-local position of any dynamic body, constant-velocity straight cruise only): {(double.IsNaN(r.JitterCm) ? "NOT MEASURED (cruise window " + r.JitterWindowSteps + " steps < 10)" : F(r.JitterCm, "0.00") + " cm over " + r.JitterWindowSteps + " cruise steps")}\n");
            if (s.Throwing) sb.Append($"- Thrown crates: {r.Throws} throws (GrabState.ThrowVelocity, up to 14 m/s, ContinuousDynamic), crates that left the bus-local volume: {r.Escapes}\n");
            if (r.Checkpoints.Count > 0)
            {
                sb.Append("\n| sim minute | live managed MB (after forced GC) | managed MB before GC | Profiler Total Used Memory MB | Mono used MB |\n|---|---|---|---|---|\n");
                foreach (var c in r.Checkpoints) sb.Append($"| {c.minute:0.0} | {F(c.managedLiveMb, "0.000")} | {F(c.managedRawMb, "0.000")} | {F(c.totalUsedMb, "0.0")} | {F(c.monoMb, "0.000")} |\n");
                sb.Append($"\nLeast-squares slope: live managed {F(r.LiveSlopeKbPerMin, "0.0")} KB/min; Profiler Total Used Memory {F(r.TotalUsedSlopeKbPerMin, "0.0")} KB/min\n");
            }
            foreach (var n in r.Notes) sb.Append("- NOTE: " + n + "\n");
            return sb.ToString() + "\n";
        }
    }
}
