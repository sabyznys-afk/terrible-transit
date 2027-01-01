// Riders against the moving bus (DR-0032): what each one feels at their own place, what they hold, when they go down, how long they
// stay there and where they get up. Presentation only, like the rest of the crowd.
using System.Collections.Generic;
using TerribleTransit.Crew;
using TerribleTransit.Passengers;
using UnityEngine;

namespace TerribleTransit.Game
{
    public sealed partial class PassengerCrowd
    {
        /// <summary>The bus as it is drawn (BusMotionTracker), set every frame by the game. Null: taken from view.Lurch and Lateral.</summary>
        public BusMotion? Motion;
        /// <summary>A client: nobody falls unless the host's view says so (DR-0036).</summary>
        public bool FollowFalls;
        /// <summary>Poles, rails and the floor one can stand on; without it the layout of <see cref="Physics"/> is used.</summary>
        public CrewLayout Layout;

        /// <summary>A fall at this acceleration (m/s2, over 0.5 + half the rider's brace) is a hard one: a crash, or a frail rider in an
        /// emergency stop. A hard-fallen rider waits for a crew member, or gets up alone much later (assumed).</summary>
        public const float HardFallMps2 = 7.5f;
        /// <summary>A body gets up only once the floor under it pulls at it less than this (m/s2).</summary>
        public const float CalmMps2 = 2f;
        /// <summary>A body that has come to rest stays down this long before it gets up (s): people do not spring back, and a fall
        /// over in a second is one nobody sees.</summary>
        public const float LieSeconds = 1.6f;
        /// <summary>How near a standing crew member has to be to a hard-fallen rider (m), and for how long (s).</summary>
        public const float HelpReach = 1.1f, HelpSeconds = 1f;
        /// <summary>Room a rider needs round them to get up: walls and furniture, another rider, a crew member (m).</summary>
        public const float BodyRadius = 0.2f, RiderClear = 0.45f, CrewClear = 0.55f;
        /// <summary>The height above the feet at which a falling body has its full slip speed (m).</summary>
        const float TipHeight = 0.8f;
        const float SearchStep = 0.15f; const int SearchCells = 20;

        BusMotion _motion; float _dt; List<CrewSight> _crew;
        CrewWorld _walk; CrewLayout _walkFor; List<BusShapePart> _shapes;

        CrewLayout LayoutNow => Layout ?? Physics?.Layout;

        /// <summary>The acceleration of the bus where this rider is (x right, y forward).</summary>
        public Vector2 FeltBy(Rider r) => _motion.At(r.Root.localPosition.x, r.Root.localPosition.z);

        // one frame of this rider's balance; also takes and keeps their handhold
        BalanceOutcome Balance(Rider r, float dt, RiderPosture posture)
        {
            var accel = FeltBy(r);
            var support = posture == RiderPosture.Seated ? RiderSupport.Seat : RiderSupport.None;
            if (posture == RiderPosture.Standing)
            {
                var found = BusInterior.Handhold(LayoutNow, r.Root.localPosition.x, r.Root.localPosition.z, out var grip);
                var doing = r.Figure.Acting;
                bool handFree = doing != IdleAction.Phone && doing != IdleAction.Watch && doing != IdleAction.Read && doing != IdleAction.AdjustClothes;
                float push = accel.magnitude;
                bool braced = r.Balance.Braces(dt, push, r.Brace), careless = RiderBalance.Careless(r.Id);
                if (!handFree || found == RiderSupport.None) r.Holding = false;
                else if (braced || (!careless && push < RiderBalance.StumbleAt * r.Brace)) r.Holding = true;      // one takes hold while it is quiet
                else if (careless && push < 0.5f * RiderBalance.BraceFrom) r.Holding = false;                     // and lets go again
                if (r.Holding) { support = found; r.Grip = grip; }
            }
            else r.Holding = false;
            if (r.Figure.Sitting) { support = RiderSupport.Seat; r.Holding = false; }       // a wheelchair keeps its rider as a seat does
            r.Support = support;
            r.Figure.HoldGrip = r.Holding && _bus != null ? _bus.TransformPoint(r.Grip) : (Vector3?)null;
            var outcome = r.Balance.Step(dt, accel, posture, support, r.Brace, r.Delay);
            r.Figure.UpperLean = posture == RiderPosture.Seated && _bus != null
                ? _bus.rotation * Quaternion.Euler(r.Balance.Lean.x, 0f, r.Balance.Lean.y) * Quaternion.Inverse(_bus.rotation) : Quaternion.identity;
            return outcome;
        }

        // hands off, nothing leaning
        static void LetGo(Rider r)
        {
            r.Holding = false; r.Support = RiderSupport.None; r.Balance.Reset();
            r.Figure.HoldGrip = null; r.Figure.UpperLean = Quaternion.identity;
        }

        static bool Interruptible(PassengerFigure f) => !f.Busy || f.Pose == PassengerPose.react_lurch || f.Pose == PassengerPose.react_complain || f.Pose == PassengerPose.react_cheer;

        // on their own feet inside the bus, on the way somewhere (not on the steps or the pavement)
        bool WalkingInside(Rider r) => r.Walking && !r.Stepping && !r.Entering && !r.Figure.Busy
            && r.Root.localPosition.y >= _seats.Door.y - 0.05f && r.Root.localPosition.x <= _seats.Door.x;

        void Fall(Rider r)
        {
            var accel = FeltBy(r);
            r.FellHolding = r.Support; r.FellDoing = r.Figure.Acting; r.FellAt = r.Root.localPosition;
            r.Gesture = 2.6f; r.Cool = FallCooldown; Falls++; r.Down = true;
            r.Hard = accel.magnitude / (0.5f + 0.5f * r.Brace) >= HardFallMps2; r.Helped = 0f;
            if (Tumble(r)) { Tumbles++; r.Path.Clear(); r.Stepping = false; }
            else r.Figure.Play(PassengerPose.fall, FallSeconds);
            LetGo(r);
        }

        // the body keeps what it had: the velocity of the bus where each part of it is, the sway it was in and what the bus braked away under it
        bool Tumble(Rider r)
        {
            if (Physics == null || _bus == null || _world == null) return false;
            var feet = r.Root.position; var up = _bus.up;
            var slip = _bus.TransformDirection(new Vector3(r.Balance.Slip.x, 0f, r.Balance.Slip.y));
            var rate = r.Balance.Rate * Mathf.Deg2Rad;
            var spin = _bus.TransformDirection(new Vector3(rate.x, 0f, rate.y));
            var doll = Ragdoll(r); doll.Cabin = Physics;
            PlacePeople(r);
            r.Balance.Still = 0f;
            return doll.Knock(_world, p => Physics.PointVelocity(p) + Vector3.Cross(spin, p - feet) + slip * Mathf.Clamp(Vector3.Dot(p - feet, up) / TipHeight, 0f, 1.5f), Vector3.zero);
        }

        // everybody who stays where they are is in a falling body's way. Walkers are not: they would plough it along
        void PlacePeople(Rider except)
        {
            var layout = LayoutNow; if (Physics == null || layout == null) return;
            Physics.BeginPeople();
            foreach (var o in _riders.Values)
            {
                if (o == except || !o.Aboard || o.Root == null || o.Walking) continue;
                if (o.Tumble != null && o.Tumble.Current == SkeletonRagdoll.Phase.Ragdoll) continue;
                if (o.Root.parent != _bus) continue;
                bool sits = (o.Seat >= 0 && o.SatDown) || o.Figure.Sitting;
                Physics.Person(o.Id, o.Root.localPosition, sits ? 0.5f : 0.1f, sits ? 1.2f : 1.5f);
            }
            if (_crew != null)
                for (int i = 0; i < _crew.Count; i++)
                {
                    var c = _crew[i];
                    if (c.Level == CrewLevel.Cabin && !c.Moving) Physics.Person(-1 - i, new Vector3(c.X, layout.floorY, c.Z), 0.1f, 1.6f);
                }
            Physics.EndPeople();
        }

        bool TickTumble(Rider r)
        {
            var t = r.Tumble; if (t == null || t.Current != SkeletonRagdoll.Phase.Ragdoll) return false;
            PlacePeople(r);
            var pelvis = _bus.InverseTransformPoint(t.Pelvis.position);
            bool settled = t.Elapsed >= SkeletonRagdoll.MinSeconds && _motion.At(pelvis.x, pelvis.z).magnitude < CalmMps2 && t.Settled(Physics.PointVelocity);
            r.Balance.Still = settled ? r.Balance.Still + _dt : 0f;
            bool ready;
            if (r.Hard)
            {
                r.Helped = CrewBeside(pelvis) ? r.Helped + _dt : 0f;
                ready = (settled && r.Helped >= HelpSeconds) || t.Elapsed >= SkeletonRagdoll.HardSeconds;
            }
            else ready = r.Balance.Still >= LieSeconds || t.Elapsed >= SkeletonRagdoll.MaxSeconds;
            if (!ready) return true;
            var f = r.Figure; r.Hard = false;
            t.Recover(_bus, GetUpSpot(r, pelvis), _ => f.Play(PassengerPose.get_up, GetUpSeconds));
            return false;
        }

        bool CrewBeside(Vector3 at)
        {
            if (_crew == null) return false;
            foreach (var c in _crew)
                if (c.Level == CrewLevel.Cabin && !c.Moving && (c.X - at.x) * (c.X - at.x) + (c.Z - at.z) * (c.Z - at.z) <= HelpReach * HelpReach) return true;
            return false;
        }

        /// <summary>
        /// The free place to stand nearest to (x, z) of the bus: walkable for the crew, clear of seats, furniture, poles, other riders and crew.
        /// The aisle beside it when nothing is free.
        /// </summary>
        public Vector3 GetUpSpot(Rider r, Vector3 near)
        {
            var layout = LayoutNow; float floor = _seats.Door.y;
            if (layout == null) return new Vector3(0f, floor, Mathf.Clamp(near.z, _seats.Rear, _seats.Front));
            if (_walkFor != layout) { _walkFor = layout; _walk = new CrewWorld(layout); _shapes = BusInterior.Build(layout); }
            float cx = Mathf.Clamp(near.x, -layout.halfWidth, layout.halfWidth), cz = Mathf.Clamp(near.z, -layout.halfLength, layout.halfLength);
            float best = float.MaxValue; var spot = new Vector3(0f, floor, cz);
            for (int i = -SearchCells; i <= SearchCells; i++)
                for (int k = -SearchCells; k <= SearchCells; k++)
                {
                    float x = cx + i * SearchStep, z = cz + k * SearchStep;
                    float d = (x - near.x) * (x - near.x) + (z - near.z) * (z - near.z);
                    if (d >= best || !_walk.IsWalkable(CrewLevel.Cabin, x, z, CrewDoors.Moving) || !Free(r, x, z, floor)) continue;
                    best = d; spot = new Vector3(x, floor, z);
                }
            return spot;
        }

        bool Free(Rider self, float x, float z, float floor)
        {
            foreach (var s in _shapes)
            {
                var lo = s.Min; var hi = s.Max;
                if (hi.y <= floor + 0.05f || lo.y >= floor + 1.2f) continue;          // under the feet, or above the knees of somebody getting up
                float dx = Mathf.Max(lo.x - x, 0f, x - hi.x), dz = Mathf.Max(lo.z - z, 0f, z - hi.z);
                if (dx * dx + dz * dz < BodyRadius * BodyRadius) return false;
            }
            foreach (var o in _riders.Values)
            {
                if (o == self || !o.Aboard || o.Root == null) continue;
                var at = o.Tumble != null && o.Tumble.Current == SkeletonRagdoll.Phase.Ragdoll ? _bus.InverseTransformPoint(o.Tumble.Pelvis.position) : o.Root.localPosition;
                if ((at.x - x) * (at.x - x) + (at.z - z) * (at.z - z) < RiderClear * RiderClear) return false;
            }
            if (_crew != null)
                foreach (var c in _crew)
                    if (c.Level == CrewLevel.Cabin && (c.X - x) * (c.X - x) + (c.Z - z) * (c.Z - z) < CrewClear * CrewClear) return false;
            return true;
        }
    }
}
