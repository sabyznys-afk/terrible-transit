using System.Collections.Generic;
using TerribleTransit.Contracts;
using TerribleTransit.Crew;
using TerribleTransit.Passengers;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// Draws the crew from the ShiftView: a figure in the colour of their station, with the station number over the head and a
    /// ring on the floor (bigger for yourself), so colour is never the only cue. Presentation only. Each player keeps one of the
    /// crew models (candidates) wherever they walk; without crew models the passenger rig stands in, tinted in the station colour.
    /// In first person your own figure stays, without its head.
    /// </summary>
    public sealed class CrewFigures
    {
        public sealed class Body
        {
            public Transform Root; public PassengerFigure Figure; public TextMesh Tag; public Transform Ring;
            public FigureRig Rig; public StationId? Station; internal Renderer RingRenderer;
            internal Vector3 Travel; internal float Turn;      // smoothed bus-local velocity of the drawn body, and how far it has turned to face it
            internal GazeSchedule Eyes;
            /// <summary>Off the bus, on the street.</summary>
            public bool Outside { get; internal set; }
        }

        static readonly Color Nobody = new Color(0.55f, 0.55f, 0.58f);

        readonly Dictionary<ulong, Body> _bodies = new Dictionary<ulong, Body>();
        readonly List<ulong> _gone = new List<ulong>();
        readonly GameObject _model; readonly GameObject[] _crew; readonly CrewWorld _world; readonly Material _ringMaterial;
        readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();

        public CrewFigures(GameObject model, CrewWorld world, Material ringMaterial, GameObject[] crew = null) { _model = model; _crew = crew; _world = world; _ringMaterial = ringMaterial; }

        /// <summary>The crew model a player keeps in the bus and in the depot, or null without crew models.</summary>
        public static GameObject ModelOf(GameObject[] crew, ulong player) =>
            crew != null && crew.Length > 0 ? crew[(int)((player + (ulong)crew.Length - 1) % (ulong)crew.Length)] : null;

        /// <summary>The driver's hands: world positions on the wheel, or null. Set before <see cref="Tick"/>.</summary>
        public Vector3? LeftGrip, RightGrip;
        /// <summary>The city's ground, for crew who are off the bus; null leaves them at the height the bus gives.</summary>
        public StreetGround Ground;

        public Body Of(PlayerId player) => _bodies.TryGetValue(player.Value, out var b) ? b : null;
        public int Count => _bodies.Count;

        public static Color ColourOf(StationId? station)
        {
            if (!station.HasValue) return Nobody;
            uint c = ShiftHud.RoleColours[System.Array.IndexOf(ShiftHud.Order, station.Value)];
            return new Color32((byte)(c >> 16), (byte)(c >> 8), (byte)c, 255);
        }

        static string NumberOf(StationId? station) => station.HasValue ? (System.Array.IndexOf(ShiftHud.Order, station.Value) + 1).ToString() : "-";

        readonly BusMotionTracker _motion = new BusMotionTracker();

        /// <param name="numbers">Off on the title: the numbers are drawn over everything, also over a house in front of the bus.</param>
        public void Tick(float dt, ShiftView view, Transform bus, PlayerId me, bool hideMine, Camera camera, float? eyesYaw = null, bool numbers = true)
        {
            var motion = _motion.Step(bus.position, bus.rotation, dt);
            foreach (var s in view.Crew)
            {
                if (!_bodies.TryGetValue(s.Player, out var b) || b.Root == null) _bodies[s.Player] = b = Make(s, bus);
                Move(b, s, bus, dt);
                StationId? station = null;
                for (int i = 0; i < view.Operators.Length; i++) if (view.Operators[i] == s.Player) station = (StationId)i;
                if (station != b.Station || b.Tag.text.Length == 0) Wear(b, station);
                b.Figure.Tick(dt);
                b.Figure.Set(s.Moving ? PassengerPose.walk : station == StationId.Driver ? PassengerPose.sit_idle : station.HasValue ? PassengerPose.idle_hold_rail : PassengerPose.idle);
                bool mine = s.Player == me.Value;
                b.Ring.localScale = mine ? new Vector3(0.62f, 0.012f, 0.62f) : new Vector3(0.44f, 0.01f, 0.44f);
                bool ownEyes = mine && hideMine;
                bool numbered = numbers && !ownEyes;
                if (b.Tag.gameObject.activeSelf != numbered) b.Tag.gameObject.SetActive(numbered);
                b.Rig.HeadHidden = ownEyes;
                bool wheel = station == StationId.Driver && !s.Moving;
                if (s.Moving) b.Figure.Stride(Mathf.Clamp(b.Travel.magnitude, _world.Tuning.WalkSpeed * 0.35f, _world.Tuning.SprintSpeed));
                Face(b, s, ownEyes, wheel, eyesYaw, dt);
                // behind the eyes, along the way the body faces
                b.Figure.transform.localPosition = !ownEyes ? Vector3.zero : b.Figure.transform.localRotation
                    * (wheel ? new Vector3(0f, -FigureRig.SeatedEyesDrop, -FigureRig.SeatedEyesBack) : new Vector3(0f, 0f, -FigureRig.EyesBack));
                b.Rig.LeftGrip = wheel ? LeftGrip : null; b.Rig.RightGrip = wheel ? RightGrip : null;
                b.Rig.FootLift = wheel && ownEyes ? FigureRig.SeatedEyesDrop : 0f;
                Attend(b, s, motion, dt, ownEyes, wheel);
                if (camera != null) b.Tag.transform.rotation = camera.transform.rotation;
            }
            _gone.Clear();
            foreach (var pair in _bodies) { bool here = false; foreach (var s in view.Crew) if (s.Player == pair.Key) here = true; if (!here) _gone.Add(pair.Key); }
            foreach (var key in _gone) { if (_bodies[key].Root != null) Object.Destroy(_bodies[key].Root.gameObject); _bodies.Remove(key); }
        }

        Body Make(in CrewSight s, Transform bus)
        {
            var root = new GameObject("Crew" + s.Player).transform; root.SetParent(bus, false);
            var own = ModelOf(_crew, s.Player);
            var figure = RouteScenery.Spawn(own != null ? own : _model, Vector3.zero, Quaternion.identity, root).GetComponent<PassengerFigure>();
            figure.transform.localPosition = Vector3.zero; figure.transform.localRotation = Quaternion.identity;
            figure.Dress((int)(s.Player % 4));

            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder); ring.name = "Ring";
            var collider = ring.GetComponent<Collider>(); collider.enabled = false; Object.Destroy(collider);
            ring.transform.SetParent(root, false); ring.transform.localPosition = new Vector3(0f, 0.012f, 0f);
            var renderer = ring.GetComponent<Renderer>(); if (_ringMaterial != null) renderer.sharedMaterial = _ringMaterial;

            var tag = new GameObject("Number").AddComponent<TextMesh>(); tag.transform.SetParent(root, false);
            tag.transform.localPosition = new Vector3(0f, 2.05f, 0f);
            tag.anchor = TextAnchor.MiddleCenter; tag.alignment = TextAlignment.Center; tag.fontSize = 64; tag.characterSize = 0.06f; tag.fontStyle = FontStyle.Bold;
            var font = UiFonts.Current; tag.font = font; tag.GetComponent<MeshRenderer>().sharedMaterial = font.material;

            bool outside = IsOutside(s);
            root.localPosition = new Vector3(s.X, Height(s, bus), s.Z); root.localRotation = Quaternion.Euler(0f, s.Yaw, 0f);
            var rig = figure.gameObject.AddComponent<FigureRig>();
            // the same person on every screen: from the player's number. One step length for the whole crew
            int id = (int)(s.Player & 0x7fffffff);
            var manner = PassengerManner.For(id, null);
            figure.Live(manner, id, ofTheCrew: true);
            var body = new Body { Root = root, Figure = figure, Rig = rig, Tag = tag, Ring = ring.transform, RingRenderer = renderer, Outside = outside, Eyes = new GazeSchedule(id, manner) };
            FootPlanter.On(figure.gameObject, at => body.Outside && Ground != null ? Ground.Height(at.x, at.z) : (float?)null);
            return body;
        }

        // eyes about them (mirrors, at the wheel) and the body against the bus; your own body seen through its eyes is left alone
        void Attend(Body b, in CrewSight s, in BusMotion motion, float dt, bool ownEyes, bool wheel)
        {
            b.Figure.Posed = !ownEyes;
            var felt = b.Outside || s.Level != CrewLevel.Cabin ? Vector2.zero : motion.At(s.X, s.Z);
            var facing = b.Root.localRotation * b.Figure.transform.localRotation;
            var own = Quaternion.Inverse(facing) * new Vector3(felt.x, 0f, felt.y);
            b.Figure.Feel(new Vector2(own.x, own.z));
            var gaze = b.Eyes.Tick(dt, new GazeContext { AtWheel = wheel, Walking = s.Moving, Startled = felt.magnitude >= RiderBalance.StumbleAt });
            if (gaze == Gaze.Aside) b.Figure.LookToward(b.Eyes.Yaw, b.Eyes.Pitch);
            else b.Figure.LookToward(0f, gaze == Gaze.Down ? 14f : 0f);
        }

        bool IsOutside(in CrewSight s) => _world.IsOutside(new CrewState { Level = s.Level, X = s.X, Z = s.Z });

        // Feet in bus-local y. Off the bus the crew world says 0, but the street under that point may be higher (the pavement), and
        // the foot of the steps must not dip under it either.
        float Height(in CrewSight s, Transform bus)
        {
            float floor = _world.FeetY(new CrewState { Level = s.Level, X = s.X, Z = s.Z });
            if (Ground == null || s.Level == CrewLevel.Roof) return floor;
            var at = bus.TransformPoint(new Vector3(s.X, 0f, s.Z));
            at.y = Ground.Height(at.x, at.z);
            float street = bus.InverseTransformPoint(at).y;
            return IsOutside(s) ? street : Mathf.Max(floor, street);
        }

        void Move(Body b, in CrewSight s, Transform bus, float dt)
        {
            b.Outside = IsOutside(s);
            var want = new Vector3(s.X, Height(s, bus), s.Z);
            var now = b.Root.localPosition;
            // a climb or a recovery is a jump, walking is eased between messages
            bool jump = (want - now).sqrMagnitude > 1f;
            var next = jump ? want : Vector3.Lerp(now, want, 1f - Mathf.Exp(-20f * dt));
            if (!jump && b.Outside && Ground != null) next.y = StreetGround.Ease(now.y, want.y, dt);     // a kerb takes a moment
            b.Root.localPosition = next;
            var step = b.Root.localPosition - now; step.y = 0f;
            b.Travel = jump || dt <= 0f ? Vector3.zero : Vector3.Lerp(b.Travel, step / dt, 1f - Mathf.Exp(-10f * dt));
            b.Root.localRotation = Quaternion.Slerp(b.Root.localRotation, Quaternion.Euler(0f, s.Yaw, 0f), 1f - Mathf.Exp(-12f * dt));
        }

        /// <summary>Which way the drawn body faces. At the wheel it faces the road. Your own body in first person faces where you look, so it
        /// stays under the eyes even walking backwards. There is one walk clip and it goes forward, so a body that others see turns to the way
        /// it travels when that is far from the way the player is heading.</summary>
        static void Face(Body b, in CrewSight s, bool ownEyes, bool wheel, float? eyesYaw, float dt)
        {
            float root = b.Root.localEulerAngles.y;
            if (wheel) b.Turn = Mathf.DeltaAngle(root, 0f);
            else if (ownEyes) b.Turn = Mathf.DeltaAngle(root, eyesYaw ?? s.Yaw);
            else
            {
                float want = 0f;
                if (s.Moving && b.Travel.sqrMagnitude > 0.09f)
                {
                    float off = Mathf.DeltaAngle(s.Yaw, Mathf.Atan2(b.Travel.x, b.Travel.z) * Mathf.Rad2Deg);
                    if (Mathf.Abs(off) > 45f) want = off;
                }
                b.Turn = Mathf.LerpAngle(b.Turn, want, 1f - Mathf.Exp(-12f * dt));
            }
            b.Figure.transform.localRotation = Quaternion.Euler(0f, b.Turn, 0f);
        }

        void Wear(Body b, StationId? station)
        {
            b.Station = station;
            var colour = ColourOf(station);
            _block.Clear(); _block.SetColor("_BaseColor", colour);
            if ((_crew == null || _crew.Length == 0) && b.Figure.Body != null) foreach (var r in b.Figure.Body) if (r != null) r.SetPropertyBlock(_block);
            b.RingRenderer.SetPropertyBlock(_block);
            b.Tag.text = NumberOf(station); b.Tag.color = colour;
        }
    }
}
