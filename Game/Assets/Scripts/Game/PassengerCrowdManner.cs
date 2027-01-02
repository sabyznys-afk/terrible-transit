// What a rider notices and does about it: where they look, what startles them, making room, hailing the bus, thanking the driver and
// pulling themselves together after a fall. Presentation only; host and client run it on the same view with the same ids.
using TerribleTransit.Passengers;
using UnityEngine;

namespace TerribleTransit.Game
{
    public sealed partial class PassengerCrowd
    {
        /// <summary>
        /// Everybody takes their own spot and stance: a little off their place in the queue at a stop, turned their own way when they stand
        /// in the bus, joining in with the music in their own time. The game turns this on; off, places and headings are exact.
        /// </summary>
        public bool OwnManner;

        /// <summary>Speeding up on foot (m/s2); how far off the front a rider still is when they begin to sit (degrees).</summary>
        public const float WalkAccel = 4f, SitTurnWithin = 30f;
        /// <summary>How near somebody has to be at a stop to be talked to, to be looked at, and to be made room for (m).</summary>
        public const float QueueTalkReach = 1f, NoticeReach = 1.15f, MakeRoomReach = 0.65f;
        /// <summary>How near the coming bus is when an arm goes out to it (m), and how long somebody stays startled and shaken (s).</summary>
        public const float HailReach = 24f, JoltSeconds = 1.3f, ShakenSeconds = 5f;

        Pose OwnSpot(Rider r, in Pose place)
        {
            if (!OwnManner) return place;
            var m = r.Manner;
            return new Pose(place.position + place.rotation * new Vector3(m.SpotRight, 0f, m.SpotAhead), place.rotation * Quaternion.Euler(0f, m.SpotYaw, 0f));
        }

        /// <summary>The nearest other person drawn in the same place (the bus or the street), within reach.</summary>
        Rider Near(Rider r, float reach)
        {
            Rider found = null; float best = reach * reach;
            foreach (var o in _riders.Values)
            {
                if (o == r || o.Root == null || o.Root.parent != r.Root.parent) continue;
                float d = (o.Root.localPosition - r.Root.localPosition).sqrMagnitude;
                if (d < best || (d == best && found != null && o.Id < found.Id)) { best = d; found = o; }
            }
            return found;
        }

        static float SideOf(Rider r, Rider other) => r.Root.InverseTransformPoint(other.Root.position).x < 0f ? -1f : 1f;

        // their own moment after it began, not the moment it did
        static bool Startled(Rider r) => r.Jolt > 0f && r.JoltAge >= r.Manner.Reaction;

        void Hail(Rider r, Vector3 at)
        {
            if (r.Hailed || !r.Manner.Hails || _busKph <= LeftBehindKph + 1f) return;
            if ((_bus.TransformPoint(_seats.Door) - at).sqrMagnitude > HailReach * HailReach) return;
            r.Hailed = true;
            r.Figure.Perform(Flourish.Hail, r.Manner.CheerDelay * 0.25f, 1.9f);
        }

        // a nod or a wave to the driver from the top of the step, from those who do that
        void Thank(Rider r)
        {
            if (r.Thanked || r.LastAngry || !r.Manner.Thanks || !_doorOpen) return;
            var d = r.Root.localPosition - _seats.Door; d.y = 0f;
            if (d.sqrMagnitude > 0.8f * 0.8f) return;
            r.Thanked = true;
            r.Figure.Perform((r.Id & 1) == 0 ? Flourish.Nod : Flourish.Wave, 0f, 1.1f);
        }

        // up again: a hand to the head, a brush down or a shake of the head, then a look round at who saw
        void Recovered(Rider r)
        {
            r.Shaken = ShakenSeconds; r.Jolt = 0f;
            var what = r.Manner.Temperament == Temperament.Restless ? Flourish.ShakeHead
                : r.Manner.Temperament == Temperament.Dreamy || (r.Id & 1) != 0 ? Flourish.RubHead : Flourish.BrushDown;
            r.Figure.Perform(what, r.Manner.Reaction, 2.2f + r.Manner.CheerDelay * 0.4f);
        }

        // every frame, everybody: what the bus does to them, who is in the way and where their eyes go
        void Attend(Rider r, float dt)
        {
            var f = r.Figure;
            if (r.Tumble != null && r.Tumble.Current == SkeletonRagdoll.Phase.Ragdoll) return;
            r.Shaken -= dt;
            bool inside = r.Aboard && r.Root.parent == _bus;
            var felt = inside ? FeltBy(r) : Vector2.zero;
            var own = Quaternion.Inverse(r.Root.localRotation) * new Vector3(felt.x, 0f, felt.y);
            f.Feel(new Vector2(own.x, own.z));
            if (inside && felt.magnitude >= RiderBalance.StumbleAt * r.Brace) r.Jolt = JoltSeconds; else r.Jolt -= dt;
            r.JoltAge = r.Jolt > 0f ? r.JoltAge + dt : 0f;

            bool walking = r.Walking;
            bool sat = r.SatDown && !walking;        // the flag stays set on somebody who got up to leave
            if (r.Costume != null) r.Costume.Aboard(inside);
            if (r.Costume != null) r.Costume.InSeat(inside && sat);
            var beside = Near(r, NoticeReach);
            float room = 0f;
            if (inside && !sat && beside != null && !(beside.SatDown && !beside.Walking) && (walking || beside.Walking)
                && (beside.Root.localPosition - r.Root.localPosition).sqrMagnitude < MakeRoomReach * MakeRoomReach)
                room = -SideOf(r, beside);
            f.GiveWay(room);

            var context = new GazeContext
            {
                Seated = sat, Walking = walking, AtStop = !r.Aboard && !r.Departing,
                Neighbour = beside != null, Startled = r.Jolt > 0f, Shaken = r.Shaken > 0f,
                SpokenTo = beside != null && beside.Figure.Acting == IdleAction.Talk,
                Boarding = r.Entering || r.Deciding, Leaving = r.Leaving
            };
            if (context.AtStop) context.BusInSight = (_bus.TransformPoint(_seats.Door) - r.Root.position).sqrMagnitude <= NoticeBus * NoticeBus;

            float tall = 1.45f * r.Root.localScale.y;
            switch (r.Eyes.Tick(dt, context))
            {
                case Gaze.Aside: f.LookToward(r.Eyes.Yaw, r.Eyes.Pitch); break;
                case Gaze.Down: f.LookToward(0f, 20f); break;
                case Gaze.Window:
                    if (inside) f.LookAt(_bus.TransformPoint(r.Root.localPosition + new Vector3(Window(r) * 3f, 1.25f, 0.8f)));
                    else f.LookToward(r.Eyes.Yaw, 0f);
                    break;
                case Gaze.Neighbour: if (beside != null) f.LookAt(beside.Root.position + _bus.up * tall); else f.LookToward(0f, 0f); break;
                case Gaze.Front:
                    if (inside) f.LookAt(_bus.TransformPoint(new Vector3(0f, _seats.Door.y + 1.35f, _seats.Front + 3f)));
                    else f.LookToward(0f, 0f);
                    break;
                case Gaze.Door: f.LookAt(_bus.TransformPoint(_seats.Door + Vector3.up * 1.4f)); break;
                case Gaze.Goal:
                    if (inside && !r.Leaving && !r.Entering && !r.Deciding) f.LookAt(_bus.TransformPoint(Spot(r) + Vector3.up * 0.9f));
                    else f.LookToward(0f, 6f);
                    break;
                case Gaze.Bus: f.LookAt(_bus.TransformPoint(_seats.Door + Vector3.up * 1.5f)); break;
                default: f.LookToward(0f, 0f); break;
            }
        }
    }
}
