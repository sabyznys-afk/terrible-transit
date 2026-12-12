using System.Collections.Generic;
using System.Linq;
using TerribleTransit.Passengers;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// Shows the passengers the simulation knows about: waiting at stops, walking from the door to a seat, sitting, standing,
    /// reacting to the driving and walking out. Presentation only: it reads the shift and never changes it.
    /// </summary>
    public sealed class PassengerCrowd
    {
        public const float WalkSpeed = 1.6f, LurchMps2 = 2.5f, FallMps2 = 4.2f, SleepAfter = 6f, FallCooldown = 4f;
        /// <summary>Standing riders who fell so far (the shift can tell the sim and the audio).</summary>
        public int Falls { get; private set; }
        /// <summary>Sideways acceleration of the bus (right turn positive), set by the game before each Tick: a sharp corner throws standing riders like a brake does.</summary>
        public float Lateral;
        /// <summary>Where a fall becomes real physics on the visible skeleton (set by the game; null = the animated fall only, as in tests without a physics scene).</summary>
        public RagdollWorld Physics;
        /// <summary>Falls that were played as a ragdoll, and how many of the riders are tumbling right now.</summary>
        public int Tumbles { get; private set; }
        public int TumblingNow { get { int n = 0; foreach (var r in _riders.Values) if (r.Tumble != null && r.Tumble.Current == SkeletonRagdoll.Phase.Ragdoll) n++; return n; } }
        Transform _bus, _world; bool _doorOpen; float _viewLurch;
        /// <summary>Riders that stood waiting at a closed door while leaving (for tests and audio).</summary>
        public int WaitedAtDoor { get; private set; }

        public sealed class Rider
        {
            public int Id; public PassengerFigure Figure; public Transform Root;
            public bool Aboard, Leaving; public int Seat = -1, Standing = -1; public float Seated;
            internal readonly Queue<Vector3> Path = new Queue<Vector3>();
            public SkeletonRagdoll Tumble { get; internal set; } internal bool SatDown, WasAngry, WaitedForDoor; internal float Gesture, Cool, Brace = 1f, Delay, Pending;
            public bool Walking => Path.Count > 0;
        }

        readonly Dictionary<int, Rider> _riders = new Dictionary<int, Rider>();
        readonly GameObject[] _models; readonly BusSeats _seats;
        public IEnumerable<Rider> Riders => _riders.Values;
        public Rider Of(int id) => _riders.TryGetValue(id, out var r) ? r : null;

        // reused every frame so that drawing forty people allocates nothing
        readonly HashSet<int> _seen = new HashSet<int>(); readonly Dictionary<int, int> _queue = new Dictionary<int, int>(); readonly List<int> _gone = new List<int>();

        public PassengerCrowd(GameObject[] models, BusSeats seats) { _models = models; _seats = seats; }

        public static string ModelFor(string archetype, IReadOnlyList<string> available)
        {
            if (available.Contains(archetype)) return archetype;
            int hash = 0; foreach (var c in archetype) hash = (hash * 31 + c) & 0x7fffffff;   // archetypes without a model of their own borrow one
            return available[hash % available.Count];
        }

        Rider Get(in PassengerSight a, Transform parent)
        {
            if (_riders.TryGetValue(a.Id, out var r) && r.Root != null) return r;
            var names = _models.Select(m => m.GetComponent<PassengerFigure>().Archetype).ToList();
            var prefab = _models[names.IndexOf(ModelFor(ShiftView.ArchetypeName(a.Archetype), names))];
            var g = RouteScenery.Spawn(prefab, Vector3.zero, Quaternion.identity, parent); g.name = "Passenger" + a.Id;
            r = new Rider { Id = a.Id, Root = g.transform, Figure = g.GetComponent<PassengerFigure>() };
            r.Figure.Dress(a.Id);
            // how well this person keeps their feet: thick-skinned Carl ignores a brake that throws terrified Gertrude, everyone else varies a little
            string arch = ShiftView.ArchetypeName(a.Archetype);
            r.Brace = (arch == "carl" ? 1.35f : arch == "gertrude" ? 0.75f : 1f) * (0.95f + 0.1f * ((a.Id * 37) % 11) / 10f);
            r.Delay = 0.05f + 0.2f * ((a.Id * 53) % 7) / 6f;
            return _riders[a.Id] = r;
        }

        /// <summary>One frame. Draws whoever the view lists; a rider who is no longer listed walks out of the bus.</summary>
        public void Tick(float dt, ShiftView view, Transform bus, Transform world, System.Func<int, int, Pose> waitingSpot)
        {
            _viewLurch = view.Lurch; _bus = bus; _world = world; _doorOpen = view.Door == TerribleTransit.Stations.DoorState.Open;
            var seen = _seen; seen.Clear();
            var queue = _queue; queue.Clear();
            foreach (var a in view.Passengers)
            {
                if (a.State == PassengerState.Alighted) continue;
                var r = Get(a, a.Stop < 0 ? bus : world); seen.Add(a.Id);
                if (a.Stop >= 0)
                {
                    queue.TryGetValue(a.Stop, out int place); queue[a.Stop] = place + 1;
                    var p = waitingSpot(a.Stop, place);
                    r.Root.SetPositionAndRotation(p.position, p.rotation); r.Figure.Tick(dt); r.Figure.Set(PassengerPose.idle);
                    continue;
                }
                if (!r.Aboard) Board(r, a, bus);
                Ride(r, a, dt, Mathf.Abs(Lateral) > Mathf.Abs(view.Lurch) ? Lateral : view.Lurch, view.Music);
            }
            _gone.Clear();
            foreach (var pair in _riders) if (!seen.Contains(pair.Key)) _gone.Add(pair.Key);
            foreach (var k in _gone)
            {
                var r = _riders[k];
                if (r.Root != null && TickTumble(r)) continue;          // a rider who is on the floor gets up before walking out
                if (r.Root != null && r.Aboard)
                {
                    Leave(r, dt);
                    if (r.Walking || r.Figure.Busy) continue;
                }
                if (r.Root != null) Object.Destroy(r.Root.gameObject);
                _riders.Remove(k);
            }
        }

        void Board(Rider r, in PassengerSight a, Transform bus)
        {
            bool fromStop = r.Root.parent != bus;                                    // false: appeared aboard (joined late), no stop to walk from
            r.Aboard = true; r.Leaving = false; r.Root.SetParent(bus, true);      // keeps where they stand: they walk to the door from the stop
            Claim(r, a);
            var door = _seats.Door; var target = Spot(r);
            r.Path.Clear();
            if (!fromStop) { r.Root.localPosition = new Vector3(door.x + 0.35f, door.y, door.z); r.Root.localRotation = Quaternion.Euler(0f, -90f, 0f); }
            var here = r.Root.localPosition;
            if (here.x > door.x + 1.3f || Mathf.Abs(here.z - door.z) > 0.6f) r.Path.Enqueue(new Vector3(door.x + 1.1f, 0f, door.z));   // across the kerb to the door
            r.Path.Enqueue(new Vector3(door.x + 0.35f, door.y, door.z));
            r.Path.Enqueue(new Vector3(0f, door.y, door.z));
            r.Path.Enqueue(new Vector3(0f, door.y, target.z));
            r.Path.Enqueue(target);
        }

        void Claim(Rider r, in PassengerSight a)
        {
            if (a.HoldsSeat)
            {
                var taken = new HashSet<int>(_riders.Values.Where(o => o != r && o.Aboard && !o.Leaving).Select(o => o.Seat));
                for (int i = 0; i < _seats.Seats.Count; i++) if (!taken.Contains(i)) { r.Seat = i; return; }
            }
            var used = new HashSet<int>(_riders.Values.Where(o => o != r && o.Aboard && !o.Leaving).Select(o => o.Standing));
            int n = 0; while (used.Contains(n)) n++;
            r.Standing = n;
        }

        Vector3 Spot(Rider r)
        {
            if (r.Seat >= 0) return _seats.Seats[r.Seat];
            // the marked standing places first, then along the aisle
            if (r.Standing < _seats.Standing.Count) return _seats.Standing[r.Standing];
            // then two files down the aisle, between the first and the last row of seats, never beyond the bus
            int k = r.Standing - _seats.Standing.Count, rows = Mathf.Max(1, Mathf.FloorToInt((_seats.Front - _seats.Rear) / 0.55f) + 1);
            return new Vector3(k % 2 == 0 ? -0.18f : 0.18f, _seats.Door.y, _seats.Front - (k / 2 % rows) * 0.55f);
        }

        bool Walk(Rider r, float dt)
        {
            if (r.Path.Count == 0) return false;
            var to = r.Path.Peek(); var from = r.Root.localPosition; var step = to - from;
            if (step.magnitude <= WalkSpeed * dt) { r.Root.localPosition = to; r.Path.Dequeue(); }
            else { r.Root.localPosition = from + step.normalized * (WalkSpeed * dt); r.Root.localRotation = Quaternion.LookRotation(new Vector3(step.x, 0f, step.z).normalized + Vector3.forward * 1e-4f); }
            r.Figure.Set(PassengerPose.walk);
            return true;
        }

        void Ride(Rider r, in PassengerSight a, float dt, float lurch, TerribleTransit.Stations.EntertainerMode music)
        {
            var f = r.Figure; f.Tick(dt);
            if (TickTumble(r)) return;
            bool angry = a.State == PassengerState.Agitated;
            if (a.HoldsSeat && r.Seat < 0) MoveToSeat(r, a);          // the seat was given out after they got on
            if (Walk(r, dt)) { Look(f, angry ? PassengerFace.Angry : PassengerFace.Calm); return; }
            r.Root.localRotation = Quaternion.identity;
            bool seated = r.Seat >= 0;
            r.Gesture -= dt;
            if (seated)
            {
                if (!r.SatDown) { r.SatDown = true; f.Play(PassengerPose.sit_down, 0.8f); }
                r.Seated += dt;
                bool asleep = !angry && ShiftView.ArchetypeName(a.Archetype) == "sally" && r.Seated > SleepAfter && Mathf.Abs(lurch) < LurchMps2;
                if (Mathf.Abs(lurch) >= LurchMps2) r.Seated = 0f;
                Look(f, angry ? PassengerFace.Angry : asleep ? PassengerFace.Asleep : PassengerFace.Calm);
                f.Set(asleep ? PassengerPose.sleep : PassengerPose.sit_idle);
            }
            else
            {
                Look(f, angry ? PassengerFace.Angry : PassengerFace.Calm);
                // each rider answers a jolt a moment later and at their own strength; the same person does not fall again straight after getting up
                r.Cool -= dt; float hard = Mathf.Abs(lurch) / r.Brace;
                r.Pending = hard >= LurchMps2 ? r.Pending + dt : 0f;
                bool jolt = r.Pending >= r.Delay;
                if (!f.Busy && jolt && hard >= FallMps2 && r.Cool <= 0f) { r.Gesture = 2.6f; r.Cool = FallCooldown; Falls++; if (Tumble(r, lurch)) Tumbles++; else f.Play(PassengerPose.fall, 1.4f); }
                else if (!f.Busy && f.Pose == PassengerPose.fall) f.Play(PassengerPose.get_up, 1.3f);
                else if (!f.Busy && jolt && hard >= LurchMps2 && r.Gesture <= 0f) { f.Play(PassengerPose.react_lurch, 0.9f); r.Gesture = 2f; }
                else if (!f.Busy && angry && !r.WasAngry) f.Play(PassengerPose.react_complain, 1.6f);
                else if (!f.Busy && r.Gesture <= 0f && music == TerribleTransit.Stations.EntertainerMode.Karaoke && a.Mood > 0.75f) { f.Play(PassengerPose.react_cheer, 1.2f); r.Gesture = 5f + (a.Id % 5); }
                else f.Set(angry ? PassengerPose.angry_idle : PassengerPose.idle_hold_rail);
            }
            r.WasAngry = angry;
        }

        /// <summary>Throw the visible skeleton into the physics world, shoved the way the bus was accelerating. False = no physics available (the animated fall plays instead).</summary>
        bool Tumble(Rider r, float lurch)
        {
            if (Physics == null || _bus == null || _world == null) return false;
            if (r.Tumble == null) { r.Tumble = r.Root.GetComponent<SkeletonRagdoll>(); if (r.Tumble == null) r.Tumble = r.Root.gameObject.AddComponent<SkeletonRagdoll>(); }
            var a = _bus.forward * _viewLurch + _bus.right * Lateral;                     // the push the rider feels the other way round: they keep going
            var shove = a.sqrMagnitude > 1e-4f ? -a.normalized * Mathf.Min(a.magnitude, 8f) * 8f : Vector3.zero;
            return r.Tumble.Knock(_world, Physics.Velocity, shove + Vector3.up * 12f);
        }

        /// <summary>True while the rider's skeleton is on the floor; gets them up when they have settled.</summary>
        bool TickTumble(Rider r)
        {
            var t = r.Tumble; if (t == null || t.Current != SkeletonRagdoll.Phase.Ragdoll) return false;
            if (t.IsReadyToRecover(Physics.Velocity)) { var f = r.Figure; t.Recover(_bus, Physics.HalfWidth, Physics.HalfLength, _ => f.Play(PassengerPose.get_up, 1.3f)); return false; }
            return true;
        }

        void MoveToSeat(Rider r, in PassengerSight a)
        {
            Claim(r, a);
            if (r.Seat < 0) return;
            r.Standing = -1;
            var target = _seats.Seats[r.Seat];
            if (r.Path.Count == 0) r.Path.Enqueue(new Vector3(0f, _seats.Door.y, r.Root.localPosition.z));
            else { var next = r.Path.Peek(); r.Path.Clear(); r.Path.Enqueue(next); }
            r.Path.Enqueue(new Vector3(0f, _seats.Door.y, target.z));
            r.Path.Enqueue(target);
        }

        static void Look(PassengerFigure f, PassengerFace face) { if (f.Face != face) f.SetFace(face); }

        void Leave(Rider r, float dt)
        {
            var f = r.Figure; f.Tick(dt);
            if (!r.Leaving)
            {
                r.Leaving = true; r.Path.Clear();
                var door = _seats.Door; var at = r.Root.localPosition;
                r.Path.Enqueue(new Vector3(0f, door.y, at.z));
                r.Path.Enqueue(new Vector3(0f, door.y, door.z));
                r.Path.Enqueue(new Vector3(door.x + 0.2f, door.y, door.z));
                r.Path.Enqueue(new Vector3(door.x + 1.1f, 0f, door.z));
                if (r.Seat >= 0 && r.SatDown) f.Play(PassengerPose.stand_up, 0.8f);
            }
            if (f.Busy) return;
            // the last two steps go through the door: nobody walks through it while it is shut
            if (r.Path.Count <= 2 && !_doorOpen && r.Root.localPosition.y >= _seats.Door.y - 0.05f)
            {
                if (!r.WaitedForDoor) { r.WaitedForDoor = true; WaitedAtDoor++; }
                f.Set(PassengerPose.idle_hold_rail); return;
            }
            Walk(r, dt);
        }
    }

    /// <summary>Where passengers can be inside the bus, read from the bus model's anchors (bus-local).</summary>
    public sealed class BusSeats
    {
        public readonly List<Vector3> Seats = new List<Vector3>(), Standing = new List<Vector3>();
        public Vector3 Door;
        /// <summary>Forward and rear ends of the seated area.</summary>
        public float Front => Seats.Count == 0 ? 0f : Seats.Max(p => p.z);
        public float Rear => Seats.Count == 0 ? 0f : Seats.Min(p => p.z);

        public static BusSeats Read(Transform bus)
        {
            var s = new BusSeats();
            var anchors = bus.Find("Anchors");
            if (anchors == null) throw new System.InvalidOperationException("the bus model has no anchors: " + bus.name);
            foreach (Transform t in anchors)
            {
                if (t.name.StartsWith("Seat_")) s.Seats.Add(t.localPosition);
                else if (t.name.StartsWith("Standing_")) s.Standing.Add(t.localPosition);
                else if (t.name == "Door_front") s.Door = t.localPosition;
            }
            return s;
        }
    }
}
