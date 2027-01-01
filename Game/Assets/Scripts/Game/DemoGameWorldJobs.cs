using System;
using System.Collections.Generic;
using System.IO;
using TerribleTransit.Contracts;
using TerribleTransit.Jobs;
using TerribleTransit.Jobs.World;
using TerribleTransit.Stations;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// The jobs done on foot: a service point at every place a job can use, the host's effects on the bus (ramp and doors), what
    /// clients are told, and the objects everybody sees. Started from the job menu; Backspace (pad B) gives the job up.
    /// </summary>
    public sealed partial class DemoGame
    {
        public const byte WorldJobCode = 100, NoWorldJob = 255;
        const float RampRate = 0.8f, FigureSpeed = 1.6f;

        ulong _wjCarrier;
        bool _wjRamp;
        List<Job> _wjNet;
        WorldJob _wjMirror;
        int _wjHeard = -1;

        /// <summary>The job being done on foot, as this screen knows it, or null.</summary>
        public WorldJob WorldJobNow
        {
            get
            {
                var job = Replica ? _wjMirror : _jbPanel == JobsPanel.Walking ? _jbJob as WorldJob : null;
                return job != null && job.State == JobState.Active ? job : null;
            }
        }

        // RegisterServicePoints, with every bus
        void AddWorldJobPoints()
        {
            for (int i = 1; i < (int)JobSpot.Count; i++)
            {
                var spot = (JobSpot)i;
                var point = new ServicePoint { Code = (byte)(WorldJobCode + i), Reach = 0.9f, At = () => JobSpotLocal(spot) };
                point.Prompt = who => WorldJobPrompt(point, spot, who);
                point.Complete = who => DoWorldJob(spot, who);
                AddServicePoint(point);
            }
        }

        /// <summary>Where a job's place is, bus-local. Places beside the bus are on the walkable strip round it.</summary>
        public Vector3 JobSpotLocal(JobSpot spot)
        {
            var shape = CrewWorld.Layout;
            float l = shape.halfLength, floor = shape.floorY, side = FuelWallX + 0.45f, end = l + CrewWorld.Tuning.WallThickness + 0.45f;
            float front = shape.doors != null && shape.doors.Length > 0 ? shape.doors[0].z : 0.8f * l;
            float middle = shape.doors != null && shape.doors.Length > 1 ? shape.doors[1].z : 0.1f * l;
            Vector3 In(float x, float z) => new Vector3(x, floor, z);
            Vector3 Out(float z) => new Vector3(side, 0f, z);
            switch (spot)
            {
                case JobSpot.KitRack: return In(0f, front - 1.6f);
                case JobSpot.RampDoor: return In(0.55f, middle);
                case JobSpot.RampFoot: return Out(middle);
                case JobSpot.Bay: return In(0f, middle - 1.2f);
                case JobSpot.FrontDoor: return In(0.4f, front);
                case JobSpot.Kerb: return Out(front);
                case JobSpot.PrioritySeat: return In(0f, front - 2.6f);
                case JobSpot.BackSeat: return In(0f, -0.45f * l);
                case JobSpot.LuggageRack: return In(0f, -0.25f * l);
                case JobSpot.Cab: return In(0f, l - 1.1f);
                case JobSpot.Assembly: return Out(-0.7f * l);
                case JobSpot.AisleFront: return In(0f, 0.35f * l);
                case JobSpot.AisleMiddle: return In(0f, -0.12f * l);
                case JobSpot.AisleRear: return In(0f, -0.65f * l);
                case JobSpot.Stores: return Out(0.6f * l);
                case JobSpot.SupplyRack: return In(0f, 0.12f * l);
                case JobSpot.BagPile: return Out(0.55f * l);
                case JobSpot.HoldFront: return Out(0.25f * l);
                case JobSpot.HoldMiddle: return Out(-0.08f * l);
                case JobSpot.HoldRear: return Out(-0.42f * l);
                case JobSpot.Bin: return Out(-0.9f * l);
                case JobSpot.Tyres: return Out(0.42f * l);
                case JobSpot.DoorCheck: return Out(0.82f * l);
                case JobSpot.Lamps: return new Vector3(0f, 0f, end);
                case JobSpot.Engine: return new Vector3(0f, 0f, -end);
                case JobSpot.Boot: return Out(-0.35f * l);
                case JobSpot.Inlet: return Out(-0.62f * l);
                case JobSpot.Triangle: return Out(-0.95f * l);
                default: return Vector3.zero;
            }
        }

        bool WorldDoorsShut(JobAct act) => act.NeedsDoors && (Replica ? View.Door : Shift.Door.State) != DoorState.Open;

        string WorldJobPrompt(ServicePoint point, JobSpot spot, PlayerId who)
        {
            var act = WorldJobNow?.ActAt(spot);
            if (act == null) return null;
            // whoever carries something puts it down; anybody may when the carrier has left
            if (act.Drop != JobItem.None && _wjCarrier != 0 && _wjCarrier != who.Value && TryServiceBody(new PlayerId(_wjCarrier), out _, out _, out _)) return null;
            bool shut = WorldDoorsShut(act);
            point.HoldSeconds = shut ? 0f : act.Hold;
            return shut ? "job.world.open_doors" : act.Prompt;
        }

        // host: the point's work is done
        void DoWorldJob(JobSpot spot, PlayerId who)
        {
            var job = WorldJobNow;
            var act = job?.ActAt(spot);
            if (act == null) return;
            if (WorldDoorsShut(act)) { Say("job.world.open_doors"); return; }
            if (!job.Do(spot)) Say("job.world.wrong");
            else if (act.Take != JobItem.None) _wjCarrier = who.Value;
            else if (act.Drop != JobItem.None) _wjCarrier = 0;
            PlayJobCues();
        }

        void Say(string key) { Notice = _loc.T(key); _noticeFor = NoticeSeconds; }

        // from the job menu: the panel closes and the player goes to work
        void BeginWalking()
        {
            _wjCarrier = 0;
            _jbPanel = JobsPanel.Walking; _jbClosedFrame = Time.frameCount;
            _jbHud?.Hide(); _jbRedraw = 0f;
        }

        // every frame of a job done on foot, host and offline
        void WalkJob(float dt, in JobWorld world)
        {
            // pad B is the bag button too: with a case in hand or within reach it means the case (Backspace still gives up)
            bool padMeansBag = GameKeys.Down(KeyCode.JoystickButton1) && BagHands(Me, out var hands, out _) && Bags.AnyFor(Me.Value, hands);
            if (!padMeansBag && JobPressed(JobInput.Cancel, 0, 0)) { GiveUpJob(); CloseJobs(); Say("job.world.cancelled"); return; }
            _jbJob.Step(dt, world);
            PlayJobCues();
            if (_jbJob.State == JobState.Active) { SyncWorldJobEffects((WorldJob)_jbJob); return; }
            _jbPanel = JobsPanel.Result;
            ApplyJobOutcome(_jbJob);
            // the bus drove off: a result panel would take the keys from whoever is driving it
            if (_jbJob.Interrupted) { CloseJobs(); Say("job.result.failed"); return; }
            DrawJobs(world);
        }

        /// <summary>The ramp and the exits follow the job; with no job the ramp goes back in, so the door can close again.</summary>
        void SyncWorldJobEffects(WorldJob job)
        {
            if (Bus == null) _wjRamp = false;
            if (Replica || Shift == null || Bus == null) return;
            var marks = job != null && job.State == JobState.Active ? job.Marks : JobMarks.None;
            float speed = Mathf.Abs(Bus.Controller.Bus.SpeedKph / 3.6f);
            if ((marks & JobMarks.Exits) != 0 && Shift.Door.State != DoorState.Open) Shift.Door.Open(speed);
            bool ramp = (marks & JobMarks.Ramp) != 0;
            if (ramp != _wjRamp && Shift.Door.SetRamp(ramp, speed).IsOk) _wjRamp = ramp;
        }

        // ------------------------------------------------------------ net

        /// <summary>Host: which job is done on foot, its seed and place in the plan, and who carries.</summary>
        public byte[] EncodeWorldJob()
        {
            var job = WorldJobNow;
            if (job == null) return new[] { NoWorldJob };
            using (var bytes = new MemoryStream())
            using (var w = new BinaryWriter(bytes))
            {
                w.Write((byte)_jbAll.IndexOf(job)); w.Write(job.Seed); w.Write((byte)job.Stage); w.Write((ushort)job.DoneMask); w.Write(_wjCarrier);
                w.Flush();
                return bytes.ToArray();
            }
        }

        /// <summary>Client: the host's job.</summary>
        public bool OnNetWorldJob(byte[] body)
        {
            if (body == null || body.Length == 0) return false;
            if (body[0] == NoWorldJob) { _wjMirror = null; _wjHeard = -1; _wjCarrier = 0; return true; }
            if (body.Length != 16) return false;
            if (_wjNet == null) _wjNet = Activities.All();
            using (var r = new BinaryReader(new MemoryStream(body)))
            {
                int at = r.ReadByte(), seed = r.ReadInt32(), stage = r.ReadByte(), mask = r.ReadUInt16();
                ulong carrier = r.ReadUInt64();
                if (at >= _wjNet.Count || !(_wjNet[at] is WorldJob job)) return false;
                if (_wjMirror != job) _wjMirror?.Abandon();
                _wjMirror = job; _wjCarrier = carrier;
                job.Mirror(seed, stage, mask);
                int heard = stage << 16 | mask;
                if (_wjHeard >= 0 && heard != _wjHeard) JobSound(JobCue.Work);
                _wjHeard = heard;
            }
            return true;
        }

        // ------------------------------------------------------------ what every screen draws

        Transform _wjRoot;
        readonly Dictionary<string, Transform> _wjProps = new Dictionary<string, Transform>();
        readonly Dictionary<string, float> _wjLeft = new Dictionary<string, float>();
        readonly List<string> _wjKeys = new List<string>();
        float _wjRampOut;
        bool _wjCardUp;

        void TickWorldJobView(float dt)
        {
            var job = WorldJobNow;
            DrawWorldJobCard(job);
            _wjRampOut = Mathf.MoveTowards(_wjRampOut, job != null && (job.Marks & JobMarks.Ramp) != 0 ? 1f : 0f, RampRate * dt);
            if (_wjRoot == null)
            {
                if (job == null || BusVisual == null || _world == null) return;
                _wjRoot = new GameObject("WorldJobProps").transform; _wjRoot.SetParent(_world.transform, false);
                _wjProps.Clear(); _wjLeft.Clear(); _wjRampOut = 0f;
            }
            foreach (var prop in _wjProps.Values) prop.gameObject.SetActive(false);
            if (_wjRampOut > 0f) DrawRamp();
            if (job == null) { _wjLeft.Clear(); return; }
            DrawJobThings(job);
        }

        // the small card with what to do next; the host's menu and result panels draw over it
        void DrawWorldJobCard(WorldJob job)
        {
            if (job == null || HandsOff || Menu != null && Menu.Open)
            {
                if (_wjCardUp && (Replica || _jbPanel == JobsPanel.Closed)) _jbHud?.Hide();
                _wjCardUp = false;
                return;
            }
            if (_jbHud == null) _jbHud = JobsHud.Create(transform);
            _jbText.Clear();
            _jbLines.Clear();
            job.Describe(_jbLines);
            foreach (var line in _jbLines) JobRow(line.Key, false, line.Args);
            if (!Replica) JobRow("job.world.keys");
            _jbHud.Show(_loc.T(job.NameKey), job.Progress, _jbText.ToString(), true);
            _wjCardUp = true;
        }

        void DrawRamp()
        {
            var shape = CrewWorld.Layout;
            var door = JobSpotLocal(JobSpot.RampDoor);
            float run = 0.1f + 1.0f * _wjRampOut, drop = shape.floorY;
            var plate = Prop("ramp", JobItem.None);
            Place(plate, new Vector3(shape.halfWidth + run * 0.5f, drop * 0.5f, door.z), Quaternion.Euler(0f, 0f, -Mathf.Atan2(drop, run) * Mathf.Rad2Deg));
            plate.localScale = new Vector3(Mathf.Sqrt(run * run + drop * drop), 0.05f, 1f);
        }

        void DrawJobThings(WorldJob job)
        {
            // what the plan picks up and puts down, in order: where each thing is now
            _wjKeys.Clear();
            var things = new List<(JobItem kind, Vector3 at, bool held, bool taken)>();
            for (int s = 0; s < job.Stages.Count; s++)
            {
                var acts = job.Stages[s].Acts;
                for (int i = 0; i < acts.Length; i++)
                {
                    var act = acts[i];
                    bool done = s < job.Stage || s == job.Stage && job.IsDone(i);
                    var at = JobSpotLocal(act.Spot);
                    if (s == job.Stage && !done) DrawMarker(act.Spot);      // choices are all marked: the marker gives nothing away
                    if (act.Lies != JobItem.None && !done) Place(Prop("lies" + s + "." + i, act.Lies), at + new Vector3(0.15f, 0f, 0f), Quaternion.identity);
                    if (act.Crowd) DrawCrowd("crowd" + s + "." + i, at, done);
                    if (act.Wrong) continue;
                    if (act.Take != JobItem.None) things.Add((act.Take, at, done, done));
                    else if (act.Drop != JobItem.None)
                        for (int t = things.Count - 1; t >= 0; t--)
                            if (things[t].kind == act.Drop) { if (done) things[t] = (act.Drop, at, false, true); break; }
                }
            }
            for (int t = 0; t < things.Count; t++)
            {
                var thing = things[t];
                var at = thing.at;
                if (thing.held)
                {
                    if (!TryServiceBody(new PlayerId(_wjCarrier), out float x, out float z, out _)) x = z = 0f;
                    bool pushed = thing.kind == JobItem.Person || thing.kind == JobItem.Wheelchair || thing.kind == JobItem.Stroller;
                    float ground = Mathf.Abs(x) > CrewWorld.Layout.halfWidth ? 0f : CrewWorld.Layout.floorY;
                    at = new Vector3(x, ground + (pushed ? 0f : 0.8f), z + (pushed ? 0.55f : 0.35f));
                }
                else if (!thing.taken) at += new Vector3(0.25f, 0f, 0.28f * (t % 3));
                else at += new Vector3(-0.3f, 0f, 0.2f * (t % 3));
                Place(Prop("thing" + t, thing.kind), at, Quaternion.identity);
            }
            if ((job.Marks & JobMarks.Hazards) != 0 && Mathf.Repeat(Time.time, 0.8f) < 0.4f)
            {
                var shape = CrewWorld.Layout;
                for (int i = 0; i < 4; i++)
                    Place(Prop("hazard" + i, JobItem.None, new Color32(0xFF, 0x9A, 0x10, 255), new Vector3(0.14f, 0.14f, 0.14f)),
                        new Vector3((i % 2 == 0 ? 1f : -1f) * (shape.halfWidth + 0.1f), 1.1f, (i < 2 ? 1f : -1f) * (shape.halfLength + 0.1f)), Quaternion.identity);
            }
        }

        void DrawMarker(JobSpot spot) =>
            Place(Prop("mark" + (int)spot, JobItem.None, new Color32(0xFF, 0xC8, 0x57, 255), new Vector3(0.13f, 0.13f, 0.13f)),
                JobSpotLocal(spot) + new Vector3(0f, 1.95f + 0.07f * Mathf.Sin(Time.time * 4f), 0f), Quaternion.Euler(45f, Time.time * 90f, 45f));

        // two riders who stand in the aisle, then walk out by the middle door to the assembly point
        void DrawCrowd(string key, Vector3 from, bool leaving)
        {
            var door = JobSpotLocal(JobSpot.RampDoor);
            var way = new[] { from, new Vector3(0f, from.y, door.z), JobSpotLocal(JobSpot.RampFoot), JobSpotLocal(JobSpot.Assembly) };
            if (!leaving) _wjLeft.Remove(key);
            else if (!_wjLeft.ContainsKey(key)) _wjLeft[key] = Time.time;
            for (int n = 0; n < 2; n++)
            {
                var at = from + new Vector3(n == 0 ? -0.22f : 0.22f, 0f, n * 0.3f);
                if (leaving)
                {
                    float walked = Mathf.Max(0f, (Time.time - _wjLeft[key]) * FigureSpeed - n * 0.6f);
                    at = way[way.Length - 1] + new Vector3(0.2f * n, 0f, key.Length % 3 * 0.35f - 0.35f);
                    for (int i = 1; i < way.Length; i++)
                    {
                        float length = Vector3.Distance(way[i - 1], way[i]);
                        if (walked < length) { at = Vector3.Lerp(way[i - 1], way[i], walked / length); break; }
                        walked -= length;
                    }
                }
                Place(Prop(key + "." + n, JobItem.Person), at, Quaternion.identity);
            }
        }

        void Place(Transform prop, Vector3 local, Quaternion turn)
        {
            var frame = BusVisual;
            if (frame == null) return;
            prop.gameObject.SetActive(true);
            prop.SetPositionAndRotation(frame.TransformPoint(local), frame.rotation * turn);
        }

        // built once from cubes; a plain block when a colour and size are given
        Transform Prop(string key, JobItem kind, Color32 colour = default, Vector3 size = default)
        {
            if (_wjProps.TryGetValue(key, out var found)) return found;
            Transform made;
            if (kind == JobItem.None)
                made = FuelPumpView.Box(_wjRoot, key, Vector3.zero, size == default ? Vector3.one : size, RoadMaterial, size == default ? new Color32(0x8A, 0x8F, 0x96, 255) : colour);
            else
            {
                made = new GameObject(key).transform; made.SetParent(_wjRoot, false);
                void B(float x, float y, float z, float w, float h, float d, uint rgb) =>
                    FuelPumpView.Box(made, "part", new Vector3(x, y, z), new Vector3(w, h, d), RoadMaterial, new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255));
                void Body(float y) { B(0f, y + 0.72f, 0f, 0.36f, 0.6f, 0.22f, 0x3F6E8C); B(0f, y + 1.15f, 0f, 0.22f, 0.22f, 0.22f, 0xD8A882); B(0f, y + 0.22f, 0f, 0.26f, 0.44f, 0.2f, 0x2E3138); }
                switch (kind)
                {
                    case JobItem.Person: Body(0f); break;
                    case JobItem.Wheelchair:
                        B(0f, 0.72f, -0.04f, 0.36f, 0.55f, 0.22f, 0x7A4A8C); B(0f, 1.12f, -0.04f, 0.22f, 0.22f, 0.22f, 0xD8A882); B(0f, 0.5f, 0.14f, 0.32f, 0.16f, 0.4f, 0x2E3138);
                        B(0f, 0.42f, 0f, 0.5f, 0.06f, 0.48f, 0x202226); B(0f, 0.72f, -0.24f, 0.48f, 0.55f, 0.05f, 0x202226);
                        B(-0.28f, 0.3f, -0.05f, 0.05f, 0.58f, 0.58f, 0x9AA0A8); B(0.28f, 0.3f, -0.05f, 0.05f, 0.58f, 0.58f, 0x9AA0A8);
                        break;
                    case JobItem.Stroller:
                        B(0f, 0.6f, 0.1f, 0.4f, 0.3f, 0.65f, 0x8C3F4F); B(0f, 0.95f, -0.3f, 0.42f, 0.05f, 0.05f, 0x202226);
                        B(-0.22f, 0.15f, 0f, 0.05f, 0.28f, 0.6f, 0x202226); B(0.22f, 0.15f, 0f, 0.05f, 0.28f, 0.6f, 0x202226);
                        break;
                    case JobItem.Suitcase: B(0f, 0.25f, 0f, 0.42f, 0.5f, 0.2f, 0x8C6A3F); B(0f, 0.56f, 0f, 0.16f, 0.12f, 0.04f, 0x202226); break;
                    case JobItem.Bag: B(0f, 0.18f, 0f, 0.4f, 0.34f, 0.25f, 0x3F5C8C); B(0f, 0.38f, 0f, 0.18f, 0.08f, 0.05f, 0x202226); break;
                    case JobItem.Crate: B(0f, 0.16f, 0f, 0.45f, 0.3f, 0.35f, 0xC28A2E); B(0f, 0.33f, 0f, 0.47f, 0.04f, 0.37f, 0x6E4A16); break;
                    case JobItem.BinBag: B(0f, 0.22f, 0f, 0.34f, 0.44f, 0.34f, 0x1C1E22); B(0f, 0.48f, 0f, 0.1f, 0.1f, 0.1f, 0x1C1E22); break;
                    case JobItem.Straps: B(-0.15f, 0.75f, 0f, 0.07f, 0.04f, 0.6f, 0xE0B020); B(0.15f, 0.75f, 0f, 0.07f, 0.04f, 0.6f, 0xE0B020); break;
                    case JobItem.Can: B(0f, 0.2f, 0f, 0.3f, 0.4f, 0.16f, 0xB0261E); B(0.1f, 0.46f, 0f, 0.06f, 0.14f, 0.06f, 0x202226); break;
                    case JobItem.Triangle: B(0f, 0.05f, 0f, 0.5f, 0.07f, 0.04f, 0xD02020); B(-0.13f, 0.25f, 0f, 0.07f, 0.48f, 0.04f, 0xD02020); B(0.13f, 0.25f, 0f, 0.07f, 0.48f, 0.04f, 0xD02020); break;
                    default: B(0f, 0.04f, 0f, 0.17f, 0.07f, 0.13f, 0xD9D4C3); B(0.14f, 0.03f, 0.1f, 0.1f, 0.05f, 0.08f, 0xB54A2E); break;
                }
            }
            _wjProps[key] = made;
            return made;
        }
    }
}
