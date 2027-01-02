// The passenger models doing what the simulation says: queueing at the stop, stepping aboard, finding a place, reacting, leaving.
// Presentation only: host and client run the same code on the same ShiftView. Falls alone are the host's to decide (DR-0036).
using System.Collections.Generic;
using System.Linq;
using TerribleTransit.Passengers;
using UnityEngine;

namespace TerribleTransit.Game
{
    public sealed partial class PassengerCrowd
    {
        public const float WalkSpeed = 1.6f, LurchMps2 = RiderBalance.StumbleAt, SleepAfter = 6f, FallCooldown = 4f;
        /// <summary>How far a standing rider sways: degrees per m/s2 and the most (RiderBalance).</summary>
        public const float LeanPerMps2 = RiderBalance.StandingDegrees, LeanMax = RiderBalance.StandingMax;
        /// <summary>How fast somebody turns: on the move, and while waiting at a stop (degrees per second).</summary>
        public const float TurnDegreesPerSec = 360f, WatchTurnDegreesPerSec = 150f;
        /// <summary>How near the bus's front door has to be for somebody at a stop to turn to it (m); some look up a few metres later.</summary>
        public const float NoticeBus = 35f;
        /// <summary>Somebody who gets up further than this from their place walks back to it (m).</summary>
        public const float BackWithin = 0.15f;
        /// <summary>Above this speed (km/h) the bus has driven off: somebody still outside its shut door is put inside, not towed along.</summary>
        public const float LeftBehindKph = 2f;
        /// <summary>Seconds a rider who stood at a stop and is no longer listed (boarding, or the bus drove off) is kept before the model is dropped.</summary>
        public const float PendingGrace = 20f;
        /// <summary>Leavers set off this far apart (s), nearest the door first; an angry leaver counts as AngryHeadStart metres closer and walks faster.</summary>
        public const float LeaveGap = 0.45f, LeaveDelayMax = 4f, AngryHeadStart = 3f, AngrySpeed = 1.35f, QueueGap = 0.55f;
        public int Falls { get; private set; }
        public float Lateral;
        public RagdollWorld Physics;
        /// <summary>B04: where tumbling figures are counted; null counts nothing.</summary>
        public TerribleTransit.Contracts.IBodyBudget Bodies;
        public const int RagdollRootIdBase = 3000000;
        public int Tumbles { get; private set; }
        public int TumblingNow { get { int n = 0; foreach (var r in _riders.Values) if (r.Tumble != null && r.Tumble.Current == SkeletonRagdoll.Phase.Ragdoll) n++; return n; } }
        Transform _bus, _world; bool _doorOpen; float _busKph; TerribleTransit.Stations.DoorState _door;
        public int WaitedAtDoor { get; private set; }

        public sealed class Rider
        {
            public int Id; public PassengerFigure Figure; public Transform Root;
            /// <summary>The simulation's archetype id (replicated as PassengerSight.Archetype).</summary>
            public string Archetype;
            internal PassengerCostume Costume;
            /// <summary>How this kind of passenger carries themselves.</summary>
            public PassengerGait Gait = PassengerGait.For(null);
            public bool Aboard, Leaving; public int Seat = -1, Standing = -1; public float Seated;
            internal readonly Queue<Vector3> Path = new Queue<Vector3>();
            public SkeletonRagdoll Tumble { get; internal set; } internal bool SatDown, WasAngry, WaitedForDoor; internal float Gesture, Cool, Brace = 1f, Delay;
            internal readonly RiderBalance Balance = new RiderBalance(); internal bool Holding, Hard; internal float Helped; internal Vector3 Grip;
            /// <summary>What this rider had hold of when they last fell, what their hands were doing and where they stood (bus-local).</summary>
            internal RiderSupport FellHolding; internal IdleAction FellDoing; internal Vector3 FellAt;
            /// <summary>What holds this rider up besides their legs, and how far they lean (degrees, x forward, y to the left).</summary>
            public RiderSupport Support { get; internal set; }
            public Vector2 Lean => Balance.Lean;
            // new
            internal bool HostDown;
            internal bool Deciding, LastAngry, LeaveQueued, Down; internal float Unseen, LeaveDelay;
            internal bool Placed, Stepping, Departing, Entering; internal float DoorSeconds; internal float StepTime, Blocked; internal Vector3 StepFrom, Heading;
            public bool Walking => Path.Count > 0;
            internal IdleSchedule Idle;
            /// <summary>This person's own way of moving, and where their eyes go.</summary>
            public PassengerManner Manner { get; internal set; }
            internal GazeSchedule Eyes;
            /// <summary>How fast they walk this moment (m/s); seconds they are still startled, shaken by a fall, and have had music.</summary>
            internal float Now, Jolt, JoltAge, Shaken, Music; internal bool Hailed, Thanked;
            /// <summary>Which way they went off along the pavement (their parent's space), and how far past the usual end they have gone.</summary>
            internal Vector3 Away; internal float WalkedOn;
            /// <summary>Aboard and without a seat or a standing place: the bus is over its places (waits just inside the door).</summary>
            public bool Unplaced => Aboard && !Leaving && Seat < 0 && Standing < 0;
        }

        readonly Dictionary<int, Rider> _riders = new Dictionary<int, Rider>();
        readonly GameObject[] _models; readonly BusSeats _seats; readonly CrowdPlaces _places;
        public IEnumerable<Rider> Riders => _riders.Values;
        /// <summary>False for a staged scene: people waiting at the next stop hold no standing place, so the staged riders get theirs.</summary>
        public bool QueueHoldsPlaces = true;
        public Rider Of(int id) => _riders.TryGetValue(id, out var r) ? r : null;
        /// <summary>Riders on their feet inside the bus, bus-local: what walking crew bump into (seated ones are behind the seat itself).</summary>
        public void InTheWay(List<(float x, float z)> into)
        {
            into.Clear();
            foreach (var r in _riders.Values)
                if (r.Aboard && r.Root != null && (r.Seat < 0 || r.Walking) && (r.Tumble == null || r.Tumble.Current != SkeletonRagdoll.Phase.Ragdoll))
                    into.Add((r.Root.localPosition.x, r.Root.localPosition.z));
        }
        /// <summary>The reservations (seats and standing places by passenger id).</summary>
        public CrowdPlaces Places => _places;
        /// <summary>Where this rider is meant to be (bus-local); the entry point when they have no place.</summary>
        public Vector3 PlaceOf(Rider r) => Spot(r);

        readonly HashSet<int> _seen = new HashSet<int>(); readonly List<int> _gone = new List<int>(); readonly List<Rider> _leavers = new List<Rider>();
        readonly System.Comparison<Rider> _byDoor;

        public PassengerCrowd(GameObject[] models, BusSeats seats, int prioritySeats = DemoShift.PrioritySeats)
        { _models = models; _seats = seats; _places = new CrowdPlaces(seats, prioritySeats); _byDoor = ByDoor; }

        /// <summary>Archetypes whose behaviour asks for a priority seat (ArchetypeBehaviours.ChooseSpot => PrioritySeat: gertrude, chad, rita). The view carries only HoldsSeat, not HoldsPrioritySeat, and the wire format stays as it is.</summary>
        public static bool WantsPrioritySeat(string archetype) => archetype == "gertrude" || archetype == "chad" || archetype == "rita";

        public static string ModelFor(string archetype, IReadOnlyList<string> available)
        {
            if (available.Contains(archetype)) return archetype;
            var look = PassengerCostume.For(archetype);
            if (look != null && available.Contains(look.Model)) return look.Model;
            int hash = 0; foreach (var c in archetype) hash = (hash * 31 + c) & 0x7fffffff;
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
            string arch = ShiftView.ArchetypeName(a.Archetype);
            r.Archetype = arch;
            // the type's way of moving, and a little of this person's own
            var person = PassengerLook.For(a.Id, arch); var kind = PassengerGait.For(arch);
            r.Gait = r.Figure.Gait = new PassengerGait(kind.Pace * person.Pace, kind.Lean + person.Lean, kind.HeadTilt + person.HeadTilt, kind.ArmsOut + person.ArmsOut);
            r.Costume = PassengerCostume.Wear(r.Figure, arch);
            r.Figure.Individual(person);
            PassengerCostume.Extras(r.Figure, person);
            PassengerCostume.Props(r.Figure);
            r.Idle = new IdleSchedule(a.Id, arch);
            r.Manner = PassengerManner.For(a.Id, arch); r.Figure.Live(r.Manner, a.Id); r.Eyes = new GazeSchedule(a.Id, r.Manner);
            PassengerVariation.For(a.Id).Apply(r.Figure, arch);          // two of a type are not quite the same
            r.Brace = (arch == "carl" ? 1.35f : arch == "gertrude" ? 0.75f : 1f) * (0.95f + 0.1f * ((a.Id * 37) % 11) / 10f);
            r.Delay = 0.05f + 0.2f * ((a.Id * 53) % 7) / 6f;
            return _riders[a.Id] = r;
        }

        /// <summary>One frame. Draws whoever the view lists; a rider who is no longer listed walks out of the bus.</summary>
        public void Tick(float dt, ShiftView view, Transform bus, Transform world, System.Func<int, int, Pose> waitingSpot)
        {
            _motion = Motion ?? new BusMotion { Ax = Lateral, Az = view.Lurch }; _dt = dt; _crew = view.Crew; _bus = bus; _world = world; _doorOpen = view.Door == TerribleTransit.Stations.DoorState.Open;
            _door = view.Door; _busKph = view.SpeedKph;
            var seen = _seen; seen.Clear();
            var queue = _queue; queue.Clear();
            foreach (var a in view.Passengers)
            {
                if (a.State == PassengerState.Alighted) continue;
                var r = Get(a, a.Stop < 0 ? bus : world); seen.Add(a.Id); r.Unseen = 0f;
                if (r.Departing) { r.Departing = false; r.Stepping = false; r.Path.Clear(); }
                if (r.Entering && r.Root.parent == bus && r.Root.localPosition.x <= _seats.Door.x + 0.05f) r.Entering = false;   // in
                if (a.Stop >= 0)
                {
                    queue.TryGetValue(a.Stop, out int place); queue[a.Stop] = place + 1;
                    var p = waitingSpot(a.Stop, place);
                    r.Figure.Tick(dt); Queue(r, p, world, dt);
                    // the queue for the next stop already holds its places; a queue for a stop that is done (refused, waiting for the ramp) gives them
                    // back, but not while somebody is still on the way through the door: the stop counts as done before they are inside
                    if (QueueHoldsPlaces && a.Stop == view.NextStop) r.Standing = _places.ReserveStanding(a.Id);
                    else if (!view.Boarding) { _places.Release(a.Id); r.Standing = -1; }
                    continue;
                }
                if (!r.Aboard) Board(r, a, bus);
                Ride(r, a, dt, view.Music);
            }
            foreach (var r in _riders.Values) if (r.Root != null && UsingDoor(r)) r.DoorSeconds += dt; else r.DoorSeconds = 0f;
            foreach (var r in _riders.Values) if (r.Root != null) Attend(r, dt);
            MarkVip(view.VipId);
            _gone.Clear();
            foreach (var pair in _riders) if (!seen.Contains(pair.Key)) _gone.Add(pair.Key);
            QueueLeavers();
            foreach (var k in _gone)
            {
                var r = _riders[k];
                if (r.Root != null && r.Departing)          // off the bus and walking away along the pavement
                {
                    r.Figure.Tick(dt); Walk(r, dt);
                    if (r.Walking || WalkOn(r)) continue;
                }
                else if (r.Root != null && !r.Aboard)       // stood at a stop, not listed now: the sim has them in the door queue, or the bus drove off. Keep the model so they walk in from the kerb.
                {
                    r.Unseen += dt;
                    if (r.Unseen < PendingGrace) { r.Figure.Tick(dt); continue; }
                }
                if (r.Root != null && TickTumble(r)) continue;
                if (r.Root != null && r.Aboard)
                {
                    Leave(r, dt);
                    if (!r.Leaving || r.Walking) continue;
                    Depart(r, bus, world);                  // at once on touchdown: the step's clip plays out where they stand
                    continue;
                }
                if (r.Root != null) Object.Destroy(r.Root.gameObject);
                _places.Release(k);
                _riders.Remove(k);
            }
        }
        readonly Dictionary<int, int> _queue = new Dictionary<int, int>();

        /// <summary>A figure that has not made it through the door in this long no longer holds it.</summary>
        public const float DoorwayGiveUp = 30f;

        /// <summary>Somebody is still on the way through the door, walking in from the kerb or getting off: the door waits for them (DR-0022).</summary>
        public bool DoorwayOccupied
        {
            get
            {
                foreach (var r in _riders.Values) if (r.Root != null && r.DoorSeconds < DoorwayGiveUp && UsingDoor(r)) return true;
                return false;
            }
        }

        static bool UsingDoor(Rider r) => r.Aboard && (r.Tumble == null || r.Tumble.Current != SkeletonRagdoll.Phase.Ragdoll) && (r.Entering || r.Leaving || r.LeaveQueued);

        /// <summary>Further than this from their place at the stop they are put there (first sight, or the world moved under them).</summary>
        public const float QueueSnap = 6f;

        /// <summary>Stand at the place in the queue, or walk up to it when the queue has moved.</summary>
        void Queue(Rider r, in Pose stopPlace, Transform world, float dt)
        {
            var place = OwnSpot(r, stopPlace);
            var target = world.InverseTransformPoint(place.position);
            var step = target - r.Root.localPosition;
            float speed = WalkSpeed * r.Gait.Pace;
            if (!r.Placed || step.magnitude > QueueSnap || step.magnitude <= speed * dt)
            {
                bool appearing = !r.Placed || step.magnitude > QueueSnap;
                bool arriving = !appearing && step.magnitude > 0.02f;
                bool watching = SeesBus(r, place, out var toBus);
                float round = WatchTurnDegreesPerSec * Mathf.Clamp(r.Manner.Tempo - 0.25f, 0.55f, 1f);      // not all at one speed
                var turned = appearing ? place.rotation : Quaternion.RotateTowards(r.Root.rotation, toBus, round * dt);
                r.Placed = true; r.Root.SetPositionAndRotation(place.position, turned);
                if (arriving) return;
                r.Now = 0f;
                r.Figure.Set(PassengerPose.idle);
                if (watching) { r.Figure.Act(IdleAction.None, 0f, 0f, 0f); Hail(r, place.position); }       // whatever they were doing, they look up
                else
                {
                    r.Hailed = false;
                    var beside = OwnManner ? Near(r, QueueTalkReach) : null;
                    Pastime(r, dt, false, beside != null, beside != null ? SideOf(r, beside) : Window(r));
                }
                return;
            }
            r.Figure.Act(IdleAction.None, 0f, 0f, 0f);
            speed = r.Now = Mathf.MoveTowards(r.Now, speed, WalkAccel * dt);
            r.Root.localPosition += step.normalized * (speed * dt);
            Face(r, step, dt);
            r.Figure.Set(PassengerPose.walk); r.Figure.Stride(speed);
        }

        // the way somebody at this place turns: to the front door of a bus that has come near, else the way the place has them
        bool SeesBus(Rider r, in Pose place, out Quaternion facing)
        {
            var to = _bus.TransformPoint(_seats.Door) - place.position; to.y = 0f;
            float reach = NoticeBus - 2f * (((r.Id % 5) + 5) % 5);      // not every head at the same moment
            bool sees = to.sqrMagnitude > 0.01f && to.sqrMagnitude <= reach * reach;
            facing = sees ? Quaternion.LookRotation(to) : place.rotation;
            return sees;
        }

        static void Face(Rider r, Vector3 step, float dt)
        {
            var flat = new Vector3(step.x, 0f, step.z);
            if (flat.sqrMagnitude > 1e-6f) r.Root.localRotation = Quaternion.RotateTowards(r.Root.localRotation, Quaternion.LookRotation(flat.normalized), TurnDegreesPerSec * dt);
        }

        public const float VipMarkerHeight = 2.3f;
        TextMesh _vip;

        /// <summary>DR-0016: a gold "VIP" over the passenger worth a tip, on every screen; it goes with them until their figure is gone.</summary>
        void MarkVip(int id)
        {
            var r = id >= 0 ? Of(id) : null;
            if (r == null || r.Root == null) { if (_vip != null) _vip.gameObject.SetActive(false); return; }
            if (_vip == null)
            {
                _vip = new GameObject("VipMarker").AddComponent<TextMesh>();
                _vip.transform.SetParent(_bus, false);              // goes when the bus does
                _vip.anchor = TextAnchor.LowerCenter; _vip.alignment = TextAlignment.Center; _vip.fontSize = 64; _vip.characterSize = 0.03f;
                _vip.color = new Color(1f, 0.82f, 0.2f); _vip.text = "VIP";
            }
            var font = UiFonts.Current;
            if (_vip.font != font) { _vip.font = font; _vip.GetComponent<MeshRenderer>().sharedMaterial = font.material; _vip.text = "VIP"; }
            _vip.gameObject.SetActive(true);
            // not a child of the figure: it would be destroyed with the figure and tumble with it
            var at = r.Root.position + Vector3.up * (VipMarkerHeight * r.Root.localScale.y);
            var eye = Camera.main;
            _vip.transform.SetPositionAndRotation(at, eye != null ? eye.transform.rotation : r.Root.rotation);
        }

        public const float InspectRange = 7f, InspectCone = 8f;
        TextMesh _tag; string _tagged;
        /// <summary>The rider the inspection tag is on, or null.</summary>
        public Rider Inspected { get; private set; }

        /// <summary>
        /// A name tag over the passenger the player is looking at (first person): name and type. Works on a client too, the archetype is replicated.
        /// Pass a null eye to hide it.
        /// </summary>
        public void Inspect(Camera eye, System.Func<string, string> text)
        {
            Inspected = null;
            if (eye != null)
            {
                float best = InspectCone;
                foreach (var r in _riders.Values)
                {
                    if (r.Root == null) continue;
                    var to = r.Root.position + Vector3.up * 1.1f - eye.transform.position;
                    float angle = Vector3.Angle(eye.transform.forward, to);
                    if (to.magnitude <= InspectRange && angle < best) { best = angle; Inspected = r; }
                }
            }
            if (Inspected == null) { if (_tag != null) _tag.gameObject.SetActive(false); return; }
            if (_tag == null)
            {
                _tag = new GameObject("PassengerTag").AddComponent<TextMesh>();
                _tag.transform.SetParent(_bus, false);
                _tag.anchor = TextAnchor.LowerCenter; _tag.alignment = TextAlignment.Center; _tag.fontSize = 64; _tag.characterSize = 0.018f; _tag.color = Color.white;
                _tagged = null;
            }
            _tag.gameObject.SetActive(true);
            var label = text("pax.name." + Inspected.Archetype) + "\n" + text("pax.type." + Inspected.Archetype);
            var font = UiFonts.Current;
            if (label != _tagged || _tag.font != font) { _tagged = label; _tag.font = font; _tag.text = label; _tag.GetComponent<MeshRenderer>().sharedMaterial = font.material; }
            _tag.transform.SetPositionAndRotation(Inspected.Root.position + Vector3.up * (2.02f * Inspected.Root.localScale.y), eye.transform.rotation);
        }

        /// <summary>Riders who just stopped being listed set off one after the other, the one nearest the door first; an angry one pushes ahead.</summary>
        void QueueLeavers()
        {
            _leavers.Clear();
            foreach (var k in _gone) { var r = _riders[k]; if (r.Root != null && r.Aboard && !r.Leaving && !r.LeaveQueued) _leavers.Add(r); }
            if (_leavers.Count == 0) return;
            _leavers.Sort(_byDoor);
            for (int i = 0; i < _leavers.Count; i++) { _leavers[i].LeaveQueued = true; _leavers[i].LeaveDelay = Mathf.Min(i * LeaveGap, LeaveDelayMax); }
        }

        int ByDoor(Rider a, Rider b)
        {
            float ka = Mathf.Abs(a.Root.localPosition.z - _seats.Door.z) - (a.LastAngry ? AngryHeadStart : 0f);
            float kb = Mathf.Abs(b.Root.localPosition.z - _seats.Door.z) - (b.LastAngry ? AngryHeadStart : 0f);
            int c = ka.CompareTo(kb); return c != 0 ? c : a.Id.CompareTo(b.Id);
        }

        Vector3 Entry(Rider r)    // just inside the door, three side-by-side spots so that several who wait for the sim to decide do not stand inside each other
        {
            int k = ((r.Id % 3) + 3) % 3; var d = _seats.Door;
            return new Vector3((k - 1) * 0.2f, d.y, d.z - 0.35f * k);
        }

        void Board(Rider r, in PassengerSight a, Transform bus)
        {
            bool fromStop = r.Root.parent != bus;
            r.Aboard = true; r.Leaving = false; r.LeaveQueued = false; r.Root.SetParent(bus, true);
            var door = _seats.Door;
            r.Stepping = false; r.Path.Clear();
            if (!fromStop) { r.Root.localPosition = new Vector3(door.x + 0.35f, door.y, door.z); r.Root.localRotation = Quaternion.Euler(0f, -90f, 0f); }
            var here = r.Root.localPosition;
            r.Entering = fromStop; r.DoorSeconds = 0f;
            if (here.x > door.x + 1.3f || Mathf.Abs(here.z - door.z) > 0.6f) r.Path.Enqueue(Kerb(door));
            r.Path.Enqueue(new Vector3(door.x + 0.35f, door.y, door.z));
            r.Path.Enqueue(Entry(r));
            // the sim settles a boarder after BoardingSeconds: until then HoldsSeat means nothing (RunQueue assumed an empty bus), so wait inside the door and choose after
            if (a.State == PassengerState.Boarding) r.Deciding = true; else Decide(r, a);
        }

        /// <summary>Pick the seat the sim granted, or the place reserved at the stop (or the next free one), and walk there along the aisle.</summary>
        void Decide(Rider r, in PassengerSight a)
        {
            if (a.HoldsSeat && TrySeat(r, a)) { AppendRoute(r, _seats.Seats[r.Seat]); return; }
            r.Standing = _places.ReserveStanding(r.Id);
            if (r.Standing >= 0) AppendRoute(r, _places.StandingSpot(r.Standing));
        }

        bool TrySeat(Rider r, in PassengerSight a)
        {
            int s = _places.ReserveSeat(r.Id, WantsPrioritySeat(ShiftView.ArchetypeName(a.Archetype)));
            if (s < 0) return false;
            r.Seat = s; r.Standing = -1; return true;
        }

        /// <summary>Every frame, cheap and allocation free: follows the sim when it changes its mind, and hands out a place that has become free to a rider who had none.</summary>
        void Reconcile(Rider r, in PassengerSight a)
        {
            if (a.State == PassengerState.Boarding) return;
            if (r.Deciding) { r.Deciding = false; Decide(r, a); return; }
            if (a.HoldsSeat && r.Seat < 0) { if (TrySeat(r, a)) { RouteTo(r, _seats.Seats[r.Seat]); return; } }
            else if (!a.HoldsSeat && r.Seat >= 0)
            {
                if (r.SatDown) r.Figure.Play(PassengerPose.stand_up, 0.8f);
                _places.ReleaseSeat(r.Id); r.Seat = -1; r.SatDown = false; r.Standing = _places.ReserveStanding(r.Id);
                if (r.Standing >= 0) RouteTo(r, _places.StandingSpot(r.Standing));
                return;
            }
            if (r.Seat < 0 && r.Standing < 0) { r.Standing = _places.ReserveStanding(r.Id); if (r.Standing >= 0) RouteTo(r, _places.StandingSpot(r.Standing)); }
        }

        Vector3 Spot(Rider r)
        {
            if (r.Seat >= 0) return _seats.Seats[r.Seat];
            if (r.Standing >= 0) return _places.StandingSpot(r.Standing);
            return Entry(r);
        }

        /// <summary>After the current leg (the rider is at, or on the way to, the point inside the door): along the aisle, then to the place.</summary>
        void AppendRoute(Rider r, Vector3 target)
        {
            r.Path.Enqueue(new Vector3(0f, _seats.Door.y, target.z));
            r.Path.Enqueue(target);
        }

        /// <summary>From wherever they are now (inside the bus): finish the leg in progress, then along the aisle to the new place.</summary>
        void RouteTo(Rider r, Vector3 target)
        {
            if (r.Path.Count == 0) r.Path.Enqueue(new Vector3(0f, _seats.Door.y, r.Root.localPosition.z));
            else { var next = r.Path.Peek(); r.Path.Clear(); r.Path.Enqueue(next); }
            AppendRoute(r, target);
        }

        /// <summary>A change of height this large between two points of a path is a step (in or out of the bus).</summary>
        public const float StepHeight = 0.2f, StepSeconds = 1f;
        /// <summary>A walker stops behind another one this close ahead. Somebody crossing or coming the other way is squeezed past
        /// after <see cref="Patience"/> seconds; a queue going the same way waits its turn (up to <see cref="QueuePatience"/>, against a knot).</summary>
        public const float WalkerGap = 0.55f, Beside = 0.35f, Patience = 1.5f, QueuePatience = 10f;
        public const float FallSeconds = 1.4f, GetUpSeconds = 1.33f;

        /// <summary>One frame of the way they have left. True while there is a way left, whether or not they moved.</summary>
        bool Walk(Rider r, float dt, float speed = WalkSpeed)
        {
            if (r.Path.Count == 0) { r.Now = 0f; return false; }
            var f = r.Figure;
            f.Act(IdleAction.None, 0f, 0f, 0f);
            if (r.Stepping) { StepOn(r, dt); return true; }
            if (f.Busy) { r.Now = 0f; return true; }                   // getting up, sitting down, falling: stay where you are until it is over
            if (f.Pose == PassengerPose.fall) { f.Play(PassengerPose.get_up, GetUpSeconds); return true; }

            var to = r.Path.Peek(); var from = r.Root.localPosition; var step = to - from;
            speed *= r.Gait.Pace;
            if (Mathf.Abs(step.y) > StepHeight)
            {
                r.Stepping = true; r.StepTime = 0f; r.StepFrom = from; r.Now = 0f; Face(r, step, dt);
                f.Play(step.y > 0f ? PassengerPose.board_step : PassengerPose.exit_step, StepSeconds);
                return true;
            }
            var heading = new Vector3(step.x, 0f, step.z);
            r.Heading = heading.sqrMagnitude > 1e-6f ? heading.normalized : Vector3.zero;
            var ahead = r.Departing ? null : SomebodyAhead(r);   // on the pavement nobody shares their coordinates
            if (ahead != null)
            {
                r.Blocked += dt;
                float patience = Vector3.Dot(ahead.Heading, r.Heading) > 0.5f ? QueuePatience : Patience;
                if (r.Blocked < patience) { r.Now = 0f; f.Set(PassengerPose.idle_hold_rail); return true; }
            }
            else r.Blocked = 0f;
            speed = r.Now = Mathf.MoveTowards(r.Now, speed, WalkAccel * dt);        // a moment to get going
            if (step.magnitude <= speed * dt) { r.Root.localPosition = to; r.Path.Dequeue(); }
            else { r.Root.localPosition = from + step.normalized * (speed * dt); Face(r, step, dt); }
            f.Set(PassengerPose.walk); f.Stride(speed);
            return true;
        }

        void StepOn(Rider r, float dt)
        {
            r.StepTime += dt;
            float t = Mathf.Clamp01(r.StepTime / StepSeconds);
            Face(r, r.Path.Peek() - r.StepFrom, dt);
            r.Root.localPosition = Vector3.Lerp(r.StepFrom, r.Path.Peek(), Mathf.SmoothStep(0f, 1f, t));
            if (t >= 1f) { r.Stepping = false; r.Path.Dequeue(); }
        }

        /// <summary>The walker this one has to wait for, or null. When two would wait for each other, the lower number goes.</summary>
        Rider SomebodyAhead(Rider r)
        {
            if (r.Heading == Vector3.zero) return null;
            foreach (var o in _riders.Values)
            {
                if (o == r || !o.Aboard || o.Root == null || !o.Walking || o.Stepping) continue;
                if (InTheWayOf(r, o) && !(o.Id > r.Id && InTheWayOf(o, r))) return o;
            }
            return null;
        }

        /// <summary>Whether the other one is just ahead of this walker, or shoulder to shoulder with them.</summary>
        static bool InTheWayOf(Rider walker, Rider other)
        {
            var d = other.Root.localPosition - walker.Root.localPosition; d.y = 0f;
            float far = d.magnitude;
            if (far >= WalkerGap) return false;
            if (far < 0.05f) return other.Id < walker.Id;                       // on top of each other: the lower number goes first
            float inFront = Vector3.Dot(d / far, walker.Heading);
            return inFront > 0.5f || (far < Beside && inFront > -0.3f && other.Id < walker.Id);
        }

        void Ride(Rider r, in PassengerSight a, float dt, TerribleTransit.Stations.EntertainerMode music)
        {
            var f = r.Figure; f.Tick(dt);
            if (TickTumble(r)) return;
            bool angry = a.State == PassengerState.Agitated;
            r.LastAngry = angry;                                       // remembered for the walk out (WasAngry only follows frames that were not spent walking)
            Reconcile(r, a);
            if (!r.Down) r.Cool -= dt;
            // a client: this one went down on the host's screen just now
            bool fell = FollowFalls && a.Down && !r.HostDown; r.HostDown = a.Down;
            if (fell && !r.Down && r.Aboard) { Fall(r); return; }
            // down, or getting up: once that is over they go back to where they were
            if (f.Pose == PassengerPose.fall || f.Pose == PassengerPose.get_up) r.Down = true;
            if (r.Down)
            {
                LetGo(r); f.Act(IdleAction.None, 0f, 0f, 0f);
                if (f.Busy || f.Pose == PassengerPose.fall)
                {
                    if (!f.Busy) f.Play(PassengerPose.get_up, GetUpSeconds);
                    Sway(r, true, dt); Look(f, angry ? PassengerFace.Angry : PassengerFace.Calm); return;
                }
                r.Down = false; r.Cool = FallCooldown; BackToPlace(r);      // on their feet again: nobody goes straight back down
                Recovered(r);
            }
            if (ShutOut(r)) { LetGo(r); f.Act(IdleAction.None, 0f, 0f, 0f); f.Set(PassengerPose.idle); Look(f, angry ? PassengerFace.Angry : PassengerFace.Calm); return; }
            if (WalkingInside(r))
            {
                if (Balance(r, dt, RiderPosture.Walking) == BalanceOutcome.Fall && !FollowFalls && r.Cool <= 0f) { Fall(r); return; }
            }
            else if (r.Walking) LetGo(r);
            if (Walk(r, dt)) { Look(f, angry ? PassengerFace.Angry : PassengerFace.Calm); return; }
            bool seated = r.Seat >= 0;
            var outcome = Balance(r, dt, seated ? RiderPosture.Seated : RiderPosture.Standing);
            float felt = FeltBy(r).magnitude;
            Sway(r, seated, dt, OwnManner && !seated ? r.Manner.StandYaw : 0f);
            r.Gesture -= dt;
            r.Music = music == TerribleTransit.Stations.EntertainerMode.Karaoke ? r.Music + dt : 0f;
            if (seated)
            {
                // round first, then down: nobody sits while still spinning on the spot
                if (!r.SatDown && Quaternion.Angle(r.Root.localRotation, Quaternion.identity) > SitTurnWithin)
                {
                    Look(f, angry ? PassengerFace.Angry : PassengerFace.Calm); f.Set(PassengerPose.idle); f.Act(IdleAction.None, 0f, 0f, 0f); return;
                }
                if (!r.SatDown) { r.SatDown = true; f.Play(PassengerPose.sit_down, 0.8f); }
                r.Seated += dt;
                bool asleep = !angry && ShiftView.ArchetypeName(a.Archetype) == "sally" && r.Seated > SleepAfter && felt < LurchMps2;
                if (felt >= LurchMps2) r.Seated = 0f;
                Look(f, angry ? PassengerFace.Angry : asleep ? PassengerFace.Asleep : Startled(r) ? PassengerFace.Scared : PassengerFace.Calm);
                f.Set(asleep ? PassengerPose.sleep : PassengerPose.sit_idle);
            }
            else
            {
                Look(f, angry ? PassengerFace.Angry : Startled(r) ? PassengerFace.Scared : PassengerFace.Calm);
                if (outcome == BalanceOutcome.Fall && !FollowFalls && Interruptible(f) && r.Cool <= 0f) { Fall(r); return; }
                else if (!f.Busy && outcome == BalanceOutcome.Stumble && r.Gesture <= 0f) { f.Play(PassengerPose.react_lurch, 0.9f); r.Gesture = 2f; }
                else if (!f.Busy && angry && !r.WasAngry) f.Play(PassengerPose.react_complain, 1.6f);
                else if (!f.Busy && r.Gesture <= 0f && r.Music > (OwnManner ? r.Manner.CheerDelay : 0f) && a.Mood > 0.75f) { f.Play(PassengerPose.react_cheer, 1.2f); r.Gesture = 5f + (a.Id % 5); }
                else f.Set(angry ? PassengerPose.angry_idle : PassengerPose.idle_hold_rail);
            }
            r.WasAngry = angry;
            bool calm = !angry && !f.Busy && felt < LurchMps2 && (f.Pose == PassengerPose.sit_idle || f.Pose == PassengerPose.idle_hold_rail);
            if (!calm) { f.Act(IdleAction.None, 0f, 0f, 0f); return; }
            var beside = Neighbour(r);
            Pastime(r, dt, seated, beside != null, beside == null ? Window(r) : SideOf(r, beside));
        }

        // somebody still outside does not walk through a shut door: true while they wait there
        bool ShutOut(Rider r)
        {
            if (!r.Entering || r.Stepping || r.Path.Count == 0) return false;
            var at = r.Root.localPosition; var door = _seats.Door;
            if (at.x <= door.x + 0.05f || r.Path.Peek().y < door.y - 0.05f) return false;      // in, or still on the way to the kerb
            // up on the step already, a door that is only closing lets them by: a client's figures trail the host's by a moment
            bool up = at.y >= door.y - 0.05f;
            if (up ? _door != TerribleTransit.Stations.DoorState.Closed : _doorOpen) return false;
            if (_busKph <= LeftBehindKph) return true;
            // the bus has gone and the simulation has them aboard
            r.Root.localPosition = Entry(r); r.Entering = false; r.Path.Clear();
            if (!r.Deciding) AppendRoute(r, Spot(r));
            return false;
        }

        // a body on its feet gives against the bus: forward when it brakes, out of a bend (RiderBalance); somebody sitting or down does not tip as a whole
        void Sway(Rider r, bool held, float dt, float stance = 0f)
        {
            var lean = held ? Vector2.zero : r.Balance.Lean;
            // they come round to face the front of the bus, or as they like to stand; the lean is the bus's, whichever way they face
            var ahead = r.Root.localRotation * Vector3.forward;
            float yaw = Mathf.MoveTowardsAngle(Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg, stance, TurnDegreesPerSec * dt);
            r.Root.localRotation = Quaternion.Euler(lean.x, 0f, lean.y) * Quaternion.Euler(0f, yaw, 0f);
        }

        /// <summary>
        /// Back on their feet somewhere else (a tumbling body lands where it lands), or thrown off a way they had not finished:
        /// into the aisle, along it, and to their seat or standing place.
        /// </summary>
        void BackToPlace(Rider r)
        {
            var off = r.Root.localPosition - Spot(r); off.y = 0f;
            bool near = !r.Walking && off.sqrMagnitude <= BackWithin * BackWithin;
            if (near && off.sqrMagnitude <= 0.03f * 0.03f) return;
            r.Path.Clear(); r.Stepping = false;
            if (near && !r.Deciding) { r.Path.Enqueue(Spot(r)); return; }     // a small step, not the long way round by the aisle
            if (r.Deciding) { r.Path.Enqueue(Entry(r)); return; }       // still waiting inside the door for a place
            r.Path.Enqueue(new Vector3(0f, _seats.Door.y, r.Root.localPosition.z));
            AppendRoute(r, Spot(r));
        }

        static void Pastime(Rider r, float dt, bool seated, bool neighbour, float side)
        {
            var doing = r.Idle.Tick(dt, seated, neighbour);
            r.Figure.Act(doing, r.Idle.Elapsed, r.Idle.Duration, side);
        }

        static float Window(Rider r) => r.Root.localPosition.x < 0f ? -1f : 1f;

        /// <summary>How close somebody has to be to be talked to (m).</summary>
        public const float TalkReach = 0.8f;
        Rider Neighbour(Rider r)
        {
            foreach (var o in _riders.Values)
                if (o != r && o.Aboard && o.Root != null && !o.Walking && (o.Root.localPosition - r.Root.localPosition).sqrMagnitude < TalkReach * TalkReach) return o;
            return null;
        }

        /// <summary>
        /// Something heavy came at this rider (bus-local velocity). Somebody on their feet goes down; somebody sitting only complains.
        /// False when there is nobody to hit: not aboard, walking out, or still reeling from the last one.
        /// </summary>
        public bool Knock(int id, Vector3 velocity)
        {
            if (!_riders.TryGetValue(id, out var r) || r.Root == null || !r.Aboard || r.Leaving || r.Cool > 0f) return false;
            if (r.Stepping || (r.Tumble != null && r.Tumble.Current == SkeletonRagdoll.Phase.Ragdoll)) return false;
            var f = r.Figure; r.Cool = FallCooldown; r.Gesture = 2.6f; r.Hard = false;
            if (r.SatDown && r.Seat >= 0) { f.Play(PassengerPose.react_complain, 1.6f); return true; }
            Falls++;
            var shove = _bus == null ? Vector3.zero : _bus.TransformDirection(velocity.normalized) * 50f;
            if (Physics != null && _world != null && _bus != null && Ragdoll(r).Knock(_world, Physics.PointVelocity, shove + Vector3.up * 12f)) { Tumbles++; r.Down = true; r.Path.Clear(); LetGo(r); }
            else f.Play(PassengerPose.fall, 1.4f);
            return true;
        }

        /// <summary>The first rider this bag runs into, knocked over and the bag bounced off them; null when it hits nobody.</summary>
        public Rider StrikeWith(LooseBags.Bag bag)
        {
            if (bag.Carrier != 0 || bag.VX * bag.VX + bag.VZ * bag.VZ < LooseBags.KnockSpeed * LooseBags.KnockSpeed) return null;
            foreach (var r in _riders.Values)
            {
                if (r.Root == null || !r.Aboard || !LooseBags.Strikes(bag, r.Root.localPosition.x, r.Root.localPosition.z)) continue;
                if (!Knock(r.Id, new Vector3(bag.VX, 0f, bag.VZ))) continue;
                LooseBags.Rebound(bag);
                return r;
            }
            return null;
        }

        SkeletonRagdoll Ragdoll(Rider r)
        {
            if (r.Tumble == null) { r.Tumble = r.Root.GetComponent<SkeletonRagdoll>(); if (r.Tumble == null) r.Tumble = r.Root.gameObject.AddComponent<SkeletonRagdoll>(); }
            r.Tumble.Budget = Bodies; r.Tumble.RootId = RagdollRootIdBase + r.Id;
            return r.Tumble;
        }

        static void Look(PassengerFigure f, PassengerFace face) { if (f.Face != face) f.SetFace(face); }

        void Leave(Rider r, float dt)
        {
            var f = r.Figure; f.Tick(dt);
            if (!r.Leaving)
            {
                if (r.LeaveDelay > 0f)                                    // somebody nearer the door goes first
                {
                    r.LeaveDelay -= dt;
                    if (r.LeaveDelay > 0f) { Look(f, r.LastAngry ? PassengerFace.Angry : PassengerFace.Calm); if (r.Seat < 0 && !f.Busy) f.Set(r.LastAngry ? PassengerPose.angry_idle : PassengerPose.idle_hold_rail); return; }
                }
                LetGo(r);
                r.Leaving = true; r.Deciding = false; r.Stepping = false; r.Path.Clear();   // a half-made step starts again from here
                var door = _seats.Door; var at = r.Root.localPosition;
                int slot = 0;                                              // how many are already on their way out ahead of this one: stand behind them while the door is shut
                foreach (var o in _riders.Values) if (o != r && o.Leaving && o.Aboard && o.Root != null && o.Root.localPosition.y >= door.y - 0.05f) slot++;
                float back = _seats.Rear < door.z ? -1f : 1f, qz = door.z + back * QueueGap * Mathf.Min(slot, 3);
                r.Path.Enqueue(new Vector3(0f, door.y, at.z));
                r.Path.Enqueue(new Vector3(0f, door.y, qz));               // the place in the queue
                r.Path.Enqueue(new Vector3(0f, door.y, door.z));
                r.Path.Enqueue(new Vector3(door.x + 0.2f, door.y, door.z));
                r.Path.Enqueue(Kerb(door));
                if (r.Seat >= 0 && r.SatDown) f.Play(PassengerPose.stand_up, 0.8f);
            }
            if (f.Busy && !r.Stepping) return;                       // a step moves while its clip plays
            FreePlace(r);
            if (!r.Stepping && r.Path.Count <= 3 && !_doorOpen && r.Root.localPosition.y >= _seats.Door.y - 0.05f)    // next target is the door itself, and it is shut
            {
                if (!r.WaitedForDoor) { r.WaitedForDoor = true; WaitedAtDoor++; }
                f.Set(PassengerPose.idle_hold_rail); return;
            }
            Look(f, r.LastAngry ? PassengerFace.Angry : PassengerFace.Calm);
            Thank(r);
            Walk(r, dt, r.LastAngry ? WalkSpeed * AngrySpeed : WalkSpeed);
        }

        /// <summary>How far out from the door and how far past it a passenger walks before going; the pavement's height.</summary>
        public const float WalkOffOut = 2.3f, WalkOffAlong = 4.5f, PavementHeight = 0.15f;

        /// <summary>Down on the road: they belong to the street now (the bus may drive off) and walk on along the pavement, past the stop's board.</summary>
        void Depart(Rider r, Transform bus, Transform world)
        {
            var door = _seats.Door;
            r.Root.SetParent(world, true);
            r.Aboard = false; r.Leaving = false; r.Departing = true; r.Blocked = 0f; r.Stepping = false;
            _places.Release(r.Id);
            r.Path.Clear();
            var past = world.InverseTransformPoint(OnStreet(bus, door.x + WalkOffOut, door.z + 0.8f));
            var end = world.InverseTransformPoint(OnStreet(bus, door.x + WalkOffOut, door.z + WalkOffAlong));
            r.Path.Enqueue(past); r.Path.Enqueue(end);
            r.Away = (end - past).normalized; r.WalkedOn = 0f;
        }

        /// <summary>Somebody still in view at the end of the stretch walks on instead of vanishing, this much at a time and no further than this.</summary>
        public const float WalkOnStep = 3f, WalkOnMost = 15f;

        bool WalkOn(Rider r)
        {
            if (r.WalkedOn >= WalkOnMost || !r.Figure.Seen()) return false;
            r.WalkedOn += WalkOnStep;
            r.Path.Enqueue(r.Root.localPosition + r.Away * WalkOnStep);
            return true;
        }

        /// <summary>World height of the street under a world point; null (no city) keeps the flat road and pavement.</summary>
        public System.Func<Vector3, float> GroundY;

        // a world point on the pavement beside the bus
        Vector3 OnStreet(Transform bus, float x, float z)
        {
            var at = bus.TransformPoint(new Vector3(x, PavementHeight, z));
            if (GroundY != null) at.y = GroundY(at);
            return at;
        }

        // where somebody steps between the street and the door, bus-local; always low enough under the door to be a step
        Vector3 Kerb(Vector3 door)
        {
            var at = new Vector3(door.x + 1.1f, 0f, door.z);
            if (GroundY == null || _bus == null) return at;
            var world = _bus.TransformPoint(at); world.y = GroundY(world);
            at.y = Mathf.Min(_bus.InverseTransformPoint(world).y, door.y - StepHeight - 0.01f);
            return at;
        }

        /// <summary>The seat or place of somebody who is walking out is given up once they have stepped away from it, not before (a newcomer would walk into them).</summary>
        void FreePlace(Rider r)
        {
            if (!_places.Holds(r.Id)) return;
            var d = r.Root.localPosition - Spot(r);
            if (d.sqrMagnitude > 0.6f * 0.6f) _places.Release(r.Id);
        }
    }

    /// <summary>
    /// Who has which seat and which standing place, by passenger id. A reservation is made as soon as somebody queues for the next stop and
    /// stays with the id (not with the model) until they walk out. A seat or place is never given to two ids.
    /// Seats: the nearest PrioritySeats seats to the door are priority seats; priority passengers try those first, everybody else the others first,
    /// and each falls back to the other group only when its own is full. Standing: the bus's marked places first, then BusSeats.Pockets().
    /// </summary>
    public sealed class CrowdPlaces
    {
        readonly BusSeats _bus; readonly int[] _prio, _normal; readonly bool[] _isPrio, _seatTaken, _standTaken; readonly List<Vector3> _standing = new List<Vector3>();
        readonly Dictionary<int, int> _seatOf = new Dictionary<int, int>(), _standOf = new Dictionary<int, int>();

        public CrowdPlaces(BusSeats bus, int prioritySeats)
        {
            _bus = bus; int n = bus.Seats.Count;
            var order = new List<int>(n); for (int i = 0; i < n; i++) order.Add(i);
            var door = bus.Door;
            order.Sort((x, y) =>
            {
                int c = Mathf.Abs(bus.Seats[x].z - door.z).CompareTo(Mathf.Abs(bus.Seats[y].z - door.z));
                if (c != 0) return c; c = bus.Seats[x].x.CompareTo(bus.Seats[y].x); return c != 0 ? c : x.CompareTo(y);
            });
            int p = Mathf.Clamp(prioritySeats, 0, n);
            _prio = order.Take(p).ToArray(); _normal = order.Skip(p).ToArray();
            _isPrio = new bool[n]; foreach (var i in _prio) _isPrio[i] = true;
            _seatTaken = new bool[n];
            _standing.AddRange(bus.Standing); _standing.AddRange(bus.Pockets());
            _standTaken = new bool[_standing.Count];
        }

        public int SeatCount => _bus.Seats.Count;
        public int StandingCount => _standing.Count;
        /// <summary>Seats plus standing places: the most riders the bus can show without anybody sharing a spot.</summary>
        public int Capacity => SeatCount + StandingCount;
        public bool IsPrioritySeat(int seat) => seat >= 0 && seat < _isPrio.Length && _isPrio[seat];
        public Vector3 StandingSpot(int i) => _standing[i];
        public int SeatOf(int id) => _seatOf.TryGetValue(id, out var s) ? s : -1;
        public int StandOf(int id) => _standOf.TryGetValue(id, out var s) ? s : -1;
        public bool Holds(int id) => _seatOf.ContainsKey(id) || _standOf.ContainsKey(id);

        /// <summary>A standing place for this id: the one they already hold, else the first free. -1 = none free.</summary>
        public int ReserveStanding(int id)
        {
            if (_standOf.TryGetValue(id, out var have)) return have;
            if (_seatOf.ContainsKey(id)) return -1;                       // seated people do not also hold a standing place
            for (int i = 0; i < _standTaken.Length; i++) if (!_standTaken[i]) { _standTaken[i] = true; _standOf[id] = i; return i; }
            return -1;
        }

        /// <summary>A seat for this id (their standing reservation is given back): the one they already hold, else the first free of their group, else of the other group. -1 = none free.</summary>
        public int ReserveSeat(int id, bool priority)
        {
            if (_seatOf.TryGetValue(id, out var have)) return have;
            int s = First(priority ? _prio : _normal); if (s < 0) s = First(priority ? _normal : _prio);
            if (s < 0) return -1;
            _seatTaken[s] = true; _seatOf[id] = s; ReleaseStanding(id); return s;
        }

        int First(int[] list) { foreach (var s in list) if (!_seatTaken[s]) return s; return -1; }

        public void ReleaseSeat(int id) { if (_seatOf.TryGetValue(id, out var s)) { _seatTaken[s] = false; _seatOf.Remove(id); } }
        public void ReleaseStanding(int id) { if (_standOf.TryGetValue(id, out var s)) { _standTaken[s] = false; _standOf.Remove(id); } }
        public void Release(int id) { ReleaseSeat(id); ReleaseStanding(id); }
    }

    /// <summary>Where passengers can be inside the bus, read from the bus model's anchors (bus-local).</summary>
    public sealed class BusSeats
    {
        public readonly List<Vector3> Seats = new List<Vector3>(), Standing = new List<Vector3>(), Doors = new List<Vector3>();
        public Vector3 Door;
        public float Front => Seats.Count == 0 ? 0f : Seats.Max(p => p.z);
        public float Rear => Seats.Count == 0 ? 0f : Seats.Min(p => p.z);
        public const float PocketStep = 0.5f, PocketFile = 0.4f, SeatClear = 0.55f, DoorClear = 0.8f, LaneHalf = 0.2f;

        public static BusSeats Read(Transform bus)
        {
            var s = new BusSeats();
            var anchors = bus.Find("Anchors");
            if (anchors == null) throw new System.InvalidOperationException("the bus model has no anchors: " + bus.name);
            foreach (Transform t in anchors)
            {
                if (t.name.StartsWith("Seat_")) s.Seats.Add(t.localPosition);
                else if (t.name.StartsWith("Standing_")) s.Standing.Add(t.localPosition);
                else if (t.name.StartsWith("Door_")) { s.Doors.Add(t.localPosition); if (t.name == "Door_front") s.Door = t.localPosition; }
            }
            return s;
        }

        /// <summary>
        /// More standing places than the marked ones: a grid in the free floor, kept clear of the seats (a rider sitting there), of every door,
        /// and of the walking lane down the middle (so that walkers do not go through standing riders). Nearest the front door first.
        /// Computed from the anchors, so it adapts to another bus model. For TT_CityBus14 this gives about 50 places (computed offline from the prefab anchors, not measured in Unity).
        /// </summary>
        public List<Vector3> Pockets()
        {
            var list = new List<Vector3>(); if (Seats.Count == 0) return list;
            float xMax = 0f; foreach (var p in Seats) xMax = Mathf.Max(xMax, Mathf.Abs(p.x));
            int files = Mathf.FloorToInt((xMax + 0.1f) / PocketFile);
            float zFront = Door.z - 0.55f, zRear = Rear - 0.4f;
            for (float z = zFront; z >= zRear - 1e-4f; z -= PocketStep)
                for (int k = -files; k <= files; k++)
                {
                    float x = k * PocketFile; if (Mathf.Abs(x) < LaneHalf) continue;
                    var c = new Vector3(x, Door.y, z); bool free = true;
                    foreach (var p in Seats) if (Mathf.Sqrt((p.x - x) * (p.x - x) + (p.z - z) * (p.z - z)) < SeatClear) { free = false; break; }
                    if (free) foreach (var d in Doors) if (Mathf.Sqrt((d.x - x) * (d.x - x) + (d.z - z) * (d.z - z)) < DoorClear) { free = false; break; }
                    if (free && Doors.Count == 0 && Mathf.Sqrt((Door.x - x) * (Door.x - x) + (Door.z - z) * (Door.z - z)) < DoorClear) free = false;
                    if (free) list.Add(c);
                }
            var door = Door;
            list.Sort((p, q) => { int c = (p - door).sqrMagnitude.CompareTo((q - door).sqrMagnitude); if (c != 0) return c; c = p.x.CompareTo(q.x); return c != 0 ? c : p.z.CompareTo(q.z); });
            return list;
        }
    }
}
