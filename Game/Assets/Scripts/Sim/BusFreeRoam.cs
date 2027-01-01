using System;
using TerribleTransit.Contracts;

namespace TerribleTransit.Sim
{
    /// <summary>
    /// Free driving: the same bicycle model in world x/z, without the road corridor. The pose only ever changes to one the
    /// <see cref="RoamWorld"/> calls free, so the bus never ends inside anything. Holding the brake at a standstill reverses
    /// slowly. The route is only a reference here: progress is projected onto it, the autopilot follows it while the bus is on
    /// the road, and <see cref="BackToRoad"/> puts the bus on it again.
    /// </summary>
    public sealed partial class BusRouteFollower
    {
        public const float ReverseSpeedMps = 3f, ReverseAccelMps2 = 1.5f, ReverseDelaySec = 0.4f, ReverseBrake = 0.5f;
        /// <summary>On the road: within this of the centreline, in metres (the oncoming lane included).</summary>
        public const float OnRoadM = 7f;
        /// <summary>How near the centreline and how well aligned the autopilot needs the bus to drive on by itself.</summary>
        public const float AutoPickUpM = 4f, AutoOffRoadWaitSec = 3f, WedgedSec = 12f, WedgedMoveM = 1.5f;

        public RoamWorld Roam { get; private set; }
        public bool FreeRoaming => Roam != null;
        /// <summary>Road speed with its direction: negative while backing up.</summary>
        public float SignedSpeedMps => Roam != null ? _v : _speed;
        public float BoxHalfLength { get; private set; } = 6f;
        public float BoxHalfWidth { get; private set; } = 1.275f;
        /// <summary>0..1 brake held by a player with the throttle released: at a standstill the bus backs up.</summary>
        public float ReverseInput { get; set; }
        /// <summary>The bus is moving backwards.</summary>
        public bool Reversing => _v < -1e-3f;
        /// <summary>Real metres driven while free, forwards or backwards.</summary>
        public float OdometerM { get; private set; }
        /// <summary>Metres along this line of the point nearest the bus.</summary>
        public float RouteDistanceM { get; private set; }
        /// <summary>Distance from the bus to the line, metres.</summary>
        public float OffRoadM { get; private set; }
        public bool OnRoad => OffRoadM <= OnRoadM;
        /// <summary>How many times the bus has been put back on the road, and how many of those by itself.</summary>
        public int Returns { get; private set; }
        public int AutoReturns { get; private set; }

        /// <summary>A scenario line: the nearest point is looked for only around where the bus last was on the line, so a line that
        /// crosses itself or runs beside itself cannot jump ahead and skip stops (DR-0029). Set before <see cref="EnableFreeRoam"/>.</summary>
        public bool Sequential { get; set; }
        /// <summary>Sequential only: how far along the line the bus may rejoin it after leaving (the game gives the stop after the next one).</summary>
        public float RejoinLimitM { get; set; } = float.MaxValue;
        /// <summary>Sequential only: the window around the last matched point, how near and how far driven a rejoin further on must be.</summary>
        public const float MatchBackM = 40f, MatchAheadM = 60f, RejoinBackM = 200f, RejoinM = 4f, RejoinDriveM = 20f;

        float[] _sx, _sz, _sh, _sd;                  // the line sampled: x, z, heading, distance
        int _near, _rejoin = -1;
        float _rejoinFrom;
        float _v, _x, _z, _brakeHeld, _offWait, _wedged, _anchorX, _anchorZ;

        /// <summary>Driving free, the point that does not slip sideways is the rear axle, this far behind the middle of the bus: the
        /// rear cuts inside a turn and the nose swings wide. The planner sweeps the same shape (<c>CityGen.BodyTrack</c>).</summary>
        public float RearAxleM { get; set; } = 3.0f;
        float PivotBehindCentreM => Roam != null ? Math.Max(0f, RearAxleM) : 0f;
        /// <summary>A glancing blow turns the bus off what it hit by at most this per tick, and loses this share of speed per degree.</summary>
        static readonly float[] GlanceDeg = { 0.25f, 0.5f, 1f, 2f };
        public const float GlanceLossPerDeg = 0.08f;

        // where the middle goes when the rear axle rolls 'along' metres while the bus turns from its heading to 'heading'
        void Travel(float heading, float along, out float dx, out float dz)
        {
            float a = PivotBehindCentreM;
            dx = (float)Math.Sin(heading) * (along + a) - (float)Math.Sin(_heading) * a;
            dz = (float)Math.Cos(heading) * (along + a) - (float)Math.Cos(_heading) * a;
        }

        RoamBox BoxAt(float x, float z, float heading) => new RoamBox(x, z, BoxHalfWidth, BoxHalfLength, heading);
        /// <summary>The bus footprint as it is now.</summary>
        public RoamBox Box => BoxAt(Position.X, Position.Z, _heading);

        /// <summary>Leave the corridor behind: from here the bus drives anywhere the world allows. Takes the current pose over.</summary>
        public void EnableFreeRoam(RoamWorld world, float halfLength, float halfWidth)
        {
            if (world == null) throw new ArgumentNullException(nameof(world));
            BoxHalfLength = halfLength; BoxHalfWidth = halfWidth;
            SampleLine();
            float x = Position.X, z = Position.Z;
            Roam = world; _x = x; _z = z; _v = _speed; _near = 0; Project(true);
            if (!world.Free(BoxAt(_x, _z, _heading))) Place(RouteDistanceM);
            _anchorX = _x; _anchorZ = _z;
            Publish(0f, 0f);
        }

        void SampleLine()
        {
            float total = 0f; for (int c = 0; c < _route.ChunkCount; c++) total += _route.GetChunk(c).Value.LengthMeters;
            int count = Math.Max(2, (int)Math.Ceiling(total / 2f) + 1);
            _sx = new float[count]; _sz = new float[count]; _sh = new float[count]; _sd = new float[count];
            for (int i = 0; i < count; i++)
            {
                _sd[i] = total * i / (count - 1);
                ChunkAt(_sd[i], out int chunk, out float t);
                var p = _route.Sample(chunk, t);
                _sx[i] = p.Position.X; _sz[i] = p.Position.Z; _sh[i] = (float)Math.Atan2(p.Tangent.X, p.Tangent.Z);
            }
            SampleTrack(total);
        }

        // how the body lies on the line with its middle on it and its rear axle trailing, and the wheel angle that takes
        const float TrackStepM = 0.5f;
        const float MaxTrailRad = 0.5f, SharpLookM = 6f, MaxTrailBendRad = 1.4f;
        const float AutoCornerLookM = 8f, AutoCornerSpareDeg = 0.5f, AutoCornerMinMps = 1f;
        float[] _th, _td;                            // body heading and front wheel angle every TrackStepM
        float _trackStep = TrackStepM;

        void SampleTrack(float total)
        {
            int count = Math.Max(2, (int)Math.Ceiling(total / TrackStepM) + 1);
            _trackStep = Math.Max(1e-3f, total / (count - 1));
            _th = new float[count]; _td = new float[count];
            float a = Math.Max(0.1f, RearAxleM);
            ChunkAt(0f, out int chunk, out float t);
            var first = _route.Sample(chunk, t);
            float heading = (float)Math.Atan2(first.Tangent.X, first.Tangent.Z);
            double rx = first.Position.X - Math.Sin(heading) * a, rz = first.Position.Z - Math.Cos(heading) * a;
            for (int i = 0; i < count; i++)
            {
                ChunkAt(total * i / (count - 1), out chunk, out t);
                var p = _route.Sample(chunk, t).Position;
                double dx = p.X - rx, dz = p.Z - rz;
                float next = dx * dx + dz * dz > 1e-6 ? (float)Math.Atan2(dx, dz) : heading;
                // a line with a corner no bus can steer would leave the body trailing for metres: never far off the line's own way
                var way = _route.Sample(chunk, t).Tangent;
                float along = (float)Math.Atan2(way.X, way.Z);
                next = BicycleModel.Wrap(along + Math.Max(-MaxTrailRad, Math.Min(MaxTrailRad, BicycleModel.Wrap(next - along))));
                double mx = p.X - Math.Sin(next) * a, mz = p.Z - Math.Cos(next) * a;
                float rolled = (float)Math.Sqrt((mx - rx) * (mx - rx) + (mz - rz) * (mz - rz));
                _th[i] = next;
                _td[i] = rolled > 1e-3f ? (float)Math.Atan(WheelbaseM * BicycleModel.Wrap(next - heading) / rolled) : 0f;
                heading = next; rx = mx; rz = mz;
            }
        }

        float TrackAt(float[] values, float distance, bool angle)
        {
            float at = Math.Max(0f, Math.Min(values.Length - 1, distance / _trackStep));
            int i = Math.Min(values.Length - 2, (int)at);
            float step = values[i + 1] - values[i];
            return values[i] + (angle ? BicycleModel.Wrap(step) : step) * (at - i);
        }

        /// <summary>The wheel angle the autopilot wants, driving free: the one that carries the body along the line, set right for
        /// where the bus points and how far beside the line its middle is.</summary>
        float FreeAutopilotRad(float limit)
        {
            // a line that doubles round sharper than any planned street corner has no track to hold: aim along it instead
            float here = TangentHeading(RouteChunk, _distInChunk);
            // what counts as too sharp goes by the bus: a fifth more than it could turn through in that length at full lock
            float most = Math.Min(MaxTrailBendRad, 1.2f * SharpLookM * (float)Math.Tan(MaxSteerDeg * Math.PI / 180.0) / Math.Max(1f, WheelbaseM));
            if (Math.Abs(BicycleModel.Wrap(TangentHeadingAhead(SharpLookM) - here)) > most) return AutopilotTargetRad(here, limit);
            float v = Math.Abs(_v);
            float ahead = TrackAt(_td, RouteDistanceM + 0.3f + v * 0.25f, false);
            float err = BicycleModel.Wrap(_heading - TrackAt(_th, RouteDistanceM, true));
            float t = ahead - 1.2f * err - (float)Math.Atan(0.9f * _e / (v + 1f));
            return Math.Min(limit, Math.Max(-limit, t));
        }

        /// <summary>The wheel does not turn as far at speed, so the autopilot slows until it can give the bend just ahead the
        /// lock it needs.</summary>
        float AutoCornerSpeedMps()
        {
            float need = 0f;
            for (float d = 0f; d <= AutoCornerLookM; d += TrackStepM) need = Math.Max(need, Math.Abs(TrackAt(_td, RouteDistanceM + d, false)));
            float range = MaxSteerDeg - HighSpeedSteerDeg;
            if (range <= 0f) return float.MaxValue;
            float share = (MaxSteerDeg - need * 180f / (float)Math.PI - AutoCornerSpareDeg) / range;
            return Math.Max(AutoCornerMinMps, share * SteerFadeSpeedMps);
        }

        void ChunkAt(float distance, out int chunk, out float t)
        {
            float d = distance; chunk = 0;
            while (true)
            {
                float len = _route.GetChunk(chunk).Value.LengthMeters;
                if (d < len || chunk >= _route.ChunkCount - 1) { t = len > 0f ? Math.Min(1f, Math.Max(0f, d / len)) : 0f; return; }
                d -= len; chunk++;
            }
        }

        float Squared(int i) => (_sx[i] - _x) * (_sx[i] - _x) + (_sz[i] - _z) * (_sz[i] - _z);

        // the nearest point of the line: near the last one while the bus is by the road, anywhere once it has left it
        void Project(bool whole)
        {
            if (Sequential) { MatchInOrder(out int anchor, out int nearest); Settle(anchor, nearest); return; }
            int best = _near; float d = Squared(best);
            for (int i = Math.Max(0, _near - 20); i <= Math.Min(_sx.Length - 1, _near + 20); i++) { float e = Squared(i); if (e < d) { d = e; best = i; } }
            if (whole || d > OnRoadM * OnRoadM)
                for (int i = 0; i < _sx.Length; i++) { float e = Squared(i); if (e < d - 1f) { d = e; best = i; } }
            _near = best;
            Settle(best, best);
        }

        // how much of the bus's heading lies along the line at a sample
        float Along(int i) => (float)Math.Cos(_heading - _sh[i]);

        int Samples(float metres) => (int)Math.Ceiling(metres / Math.Max(0.1f, _sd[_sd.Length - 1] / (_sd.Length - 1)));

        // where on the line the bus is (anchor), and the nearest sample of the stretch around it (nearest)
        void MatchInOrder(out int anchor, out int nearest)
        {
            int lo = Math.Max(0, _near - Samples(MatchBackM)), hi = Math.Min(_sx.Length - 1, _near + Samples(MatchAheadM));
            int best = -1; float d = float.MaxValue, any = float.MaxValue; nearest = _near;
            for (int i = lo; i <= hi; i++)
            {
                float e = Squared(i);
                if (e < any) { any = e; nearest = i; }
                if (e < d && Along(i) > 0.3f) { d = e; best = i; }
            }
            if (best >= 0 && d <= OnRoadM * OnRoadM) { _near = best; _rejoin = -1; anchor = best; return; }
            // left the line: it is joined again further on only by driving along it for a stretch, and never past the limit
            int from = Math.Max(0, _near - Samples(RejoinBackM)), join = -1;
            float close = RejoinM * RejoinM;
            for (int i = from; i < _sx.Length && _sd[i] <= Math.Max(RejoinLimitM, _sd[hi]); i++)
            {
                if (i >= lo && i <= hi) continue;
                float e = Squared(i);
                if (e <= close && Along(i) > 0.8f) { close = e; join = i; }
            }
            if (join >= 0)
            {
                if (_rejoin < 0 || Math.Abs(join - _rejoin) > Samples(6f)) _rejoinFrom = OdometerM;
                _rejoin = join;
                if (OdometerM - _rejoinFrom >= RejoinDriveM) { _near = join; _rejoin = -1; nearest = join; }
            }
            else _rejoin = -1;
            anchor = _near;
        }

        // the progress comes from the anchor, the distance off the line from the nearest sample
        void Settle(int best, int nearest)
        {
            // between the samples
            float tx = (float)Math.Sin(_sh[best]), tz = (float)Math.Cos(_sh[best]);
            float along = Math.Min(1f, Math.Max(-1f, (_x - _sx[best]) * tx + (_z - _sz[best]) * tz));
            RouteDistanceM = Math.Min(_sd[_sd.Length - 1], Math.Max(0f, _sd[best] + along));
            float ax = _x - (_sx[best] + tx * along), az = _z - (_sz[best] + tz * along);
            OffRoadM = (float)Math.Sqrt(ax * ax + az * az);
            _e = ax * tz - az * tx;                                   // right positive
            if (nearest != best) OffRoadM = (float)Math.Sqrt(Squared(nearest));
            ChunkAt(RouteDistanceM, out int chunk, out float t);
            RouteChunk = chunk; RouteT = t;
            _distInChunk = t * _route.GetChunk(chunk).Value.LengthMeters;
            HeadingErrorRad = BicycleModel.Wrap(_heading - _sh[best]);
        }

        void Place(float distance)
        {
            float total = _sd[_sd.Length - 1];
            // the point itself, else the nearest free one along the line, both ways
            for (float off = 0f; off <= total; off += 4f)
                foreach (float at in new[] { distance - off, distance + off })
                {
                    if (at < 0f || at > total) continue;
                    ChunkAt(at, out int chunk, out float t);
                    var p = _route.Sample(chunk, t);
                    float heading = TrackAt(_th, at, true);
                    if (!Roam.Free(BoxAt(p.Position.X, p.Position.Z, heading))) continue;
                    Stand(p.Position.X, p.Position.Z, heading, at);
                    return;
                }
            // nothing is free (cannot happen with a world that keeps its road line clear): stand on the line anyway
            ChunkAt(distance, out int c, out float u);
            var q = _route.Sample(c, u);
            Stand(q.Position.X, q.Position.Z, TrackAt(_th, distance, true), distance);
        }

        void Stand(float x, float z, float heading, float distance)
        {
            _x = x; _z = z; _heading = BicycleModel.Wrap(heading); _v = 0f; _speed = 0f; _prevSpeed = 0f; _steer = 0f; _yawRate = 0f;
            _brakeHeld = 0f; _offWait = 0f; _wedged = 0f; _anchorX = x; _anchorZ = z;
            _near = Math.Min(_sd.Length - 1, Math.Max(0, (int)Math.Round(distance / _sd[_sd.Length - 1] * (_sd.Length - 1))));
            Project(false);
        }

        /// <summary>Sequential only: take the match to this distance along the line (a resumed shift).</summary>
        public void Anchor(float distance)
        {
            if (!FreeRoaming) return;
            float total = _sd[_sd.Length - 1];
            _near = total > 0f ? Math.Min(_sd.Length - 1, Math.Max(0, (int)Math.Round(Math.Max(0f, Math.Min(total, distance)) / total * (_sd.Length - 1)))) : 0;
            _rejoin = -1;
        }

        /// <summary>Put the bus on the nearest point of the route, facing along it, standing still.</summary>
        public void BackToRoad()
        {
            if (!FreeRoaming) return;
            Project(true); Place(RouteDistanceM); Returns++; EdgeContact = false;
            _first = true; Publish(0f, 0f);
        }

        /// <summary>Stand the bus somewhere else (tests and tools). False, and nothing changes, when that spot is not free.</summary>
        public bool PlaceAt(float x, float z, float yawDegrees)
        {
            float heading = yawDegrees * (float)Math.PI / 180f;
            if (!FreeRoaming || !Roam.Free(BoxAt(x, z, heading))) return false;
            _x = x; _z = z; _heading = BicycleModel.Wrap(heading); _v = 0f; _speed = 0f; _steer = 0f; _yawRate = 0f;
            _brakeHeld = 0f; _offWait = 0f; _wedged = 0f; _anchorX = x; _anchorZ = z; EdgeContact = false;
            Project(true); _first = true; Publish(0f, 0f);
            return true;
        }

        /// <summary>Can the bus move at all, forwards or backwards, with some wheel angle.</summary>
        public bool CanMove()
        {
            float max = MaxSteerDeg * (float)Math.PI / 180f;
            foreach (float way in new[] { 0.3f, -0.3f })
                foreach (float steer in new[] { 0f, max, -max })
                {
                    float h = _heading + way * (float)Math.Tan(steer) / Math.Max(1f, WheelbaseM);
                    Travel(h, way, out float dx, out float dz);
                    if (Roam.Free(BoxAt(_x + dx, _z + dz, h))) return true;
                }
            return false;
        }

        void StepFree(float dt)
        {
            float want = float.IsNaN(TargetSpeedMps) ? 0f : Math.Min(Math.Min(MaxSpeedMps, TopSpeedMps), Math.Max(0f, TargetSpeedMps));
            float accel = AccelNow(Math.Abs(_v)), braking = BrakeNow;
            _prevSpeed = _speed;
            Project(false);

            // ---- the autopilot drives only along the road
            if (AutoSteer && want > 0f)
            {
                bool pickedUp = OffRoadM <= AutoPickUpM && Math.Abs(HeadingErrorRad) <= MaxHeadingErrorRad;
                bool ended = RouteDistanceM >= _sd[_sd.Length - 1] - 1f;
                _offWait = pickedUp && !(EdgeContact && _speed < 0.2f) ? 0f : _offWait + dt;
                if (!pickedUp || ended) want = 0f;
                else want = Math.Min(want, AutoCornerSpeedMps());
                if (_offWait >= AutoOffRoadWaitSec) { AutoReturns++; BackToRoad(); return; }
            }
            else _offWait = 0f;

            // ---- reverse: the brake held at a standstill
            float brake = float.IsNaN(ReverseInput) ? 0f : Math.Min(1f, Math.Max(0f, ReverseInput));
            bool asked = !AutoSteer && brake >= ReverseBrake && want <= 0.01f;
            _brakeHeld = asked && _v <= 0.05f ? _brakeHeld + dt : asked ? _brakeHeld : 0f;
            float target = asked && _brakeHeld >= ReverseDelaySec ? -ReverseSpeedMps * brake : want;

            if (_v < 0f && target > _v) _v = Math.Min(Math.Min(0f, target), _v + braking * dt);             // stop going backwards first
            else if (target > _v)
            {
                _v = Math.Min(target, _v + accel * dt);
                if (accel <= 1e-4f && CoastDecelMps2 > 0f) _v = Math.Max(0f, _v - CoastDecelMps2 * dt);
            }
            else if (_v > 0f) _v = Math.Max(Math.Max(0f, target), _v - braking * dt);
            else _v = Math.Max(target, _v - ReverseAccelMps2 * Share(Handling.Power) * dt);

            // ---- wheel
            float speed = Math.Abs(_v);
            _speed = speed;
            float limit = SteerLimitRadNow;
            float auto = FreeAutopilotRad(limit);
            AutopilotSteerCommand = limit > 1e-5f ? Math.Min(1f, Math.Max(-1f, auto / limit)) : 0f;
            float cmd = float.IsNaN(SteerCommand) ? 0f : Math.Min(1f, Math.Max(-1f, SteerCommand));
            // the lane assist only helps along the road: off it, or going backwards, the wheel is the player's alone
            float assist = OffRoadM <= AutoPickUpM && Math.Abs(HeadingErrorRad) < 0.6f && _v >= 0f ? Math.Min(1f, Math.Max(0f, float.IsNaN(AssistLevel) ? 0f : AssistLevel)) : 0f;
            float wheel = AutoSteer ? auto : cmd * limit + (1f - Math.Abs(cmd)) * assist * auto;
            StepWheel(wheel, limit, dt);

            // ---- move, in pieces no longer than half a metre, onto free ground only
            EdgeContact = false; GripLimited = false; _yawRate = 0f;
            int pieces = Math.Max(1, (int)Math.Ceiling(speed * dt / 0.5f));
            float h = dt / pieces, turned = 0f;
            for (int i = 0; i < pieces && !EdgeContact; i++)
            {
                float yaw = BicycleModel.YawRate(Math.Abs(_v), _steer, WheelbaseM, GripNow, out bool grip) * Math.Sign(_v);
                GripLimited |= grip;
                if (Math.Abs(_v) <= 1e-5f) break;
                float heading = BicycleModel.Wrap(_heading + yaw * h), along = _v * h;
                Travel(heading, along, out float dx, out float dz);
                if (Roam.Free(BoxAt(_x + dx, _z + dz, heading))) { Move(dx, dz); _heading = heading; turned += yaw * h; continue; }
                Collide(heading, along);
            }
            _speed = Math.Abs(_v);
            _yawRate = turned / dt;
            Project(false);
            WatchWedged(dt, want > 0f || asked);
            Publish(dt, turned);
        }

        void Move(float dx, float dz) { _x += dx; _z += dz; OdometerM += (float)Math.Sqrt(dx * dx + dz * dz); }

        // No penetration, and never sideways: a glancing blow turns the body a little off what it touched and it keeps rolling the
        // way it faces, losing speed with the angle; anything squarer stops it.
        void Collide(float heading, float along)
        {
            EdgeContact = true;
            foreach (float degrees in GlanceDeg)
                foreach (float side in new[] { 1f, -1f })
                {
                    float turned = BicycleModel.Wrap(heading + side * degrees * (float)Math.PI / 180f);
                    Travel(turned, along, out float dx, out float dz);
                    if (!Roam.Free(BoxAt(_x + dx, _z + dz, turned))) continue;
                    Move(dx, dz); _heading = turned;
                    _v *= Math.Max(0f, 1f - GlanceLossPerDeg * degrees);
                    return;
                }
            _v = 0f;
        }

        // never stuck: no possible move at all, or a long time of pushing without getting anywhere
        void WatchWedged(float dt, bool pushing)
        {
            if (!pushing) { _wedged = 0f; _anchorX = _x; _anchorZ = _z; return; }
            if (EdgeContact && !CanMove()) { AutoReturns++; BackToRoad(); return; }
            float ax = _x - _anchorX, az = _z - _anchorZ;
            if (ax * ax + az * az > WedgedMoveM * WedgedMoveM) { _wedged = 0f; _anchorX = _x; _anchorZ = _z; return; }
            _wedged = EdgeContact || _wedged > 0f ? _wedged + dt : 0f;
            if (_wedged >= WedgedSec) { AutoReturns++; BackToRoad(); }
        }

        void Publish(float dt, float turned)
        {
            ChunkAt(RouteDistanceM, out int chunk, out float t);
            float y = _route.Sample(chunk, t).Position.Y;
            Position = new Float3(_x, y, _z);
            float sh = (float)Math.Sin(_heading), ch = (float)Math.Cos(_heading);
            Velocity = new Float3(sh * _v, 0f, ch * _v);
            YawDegrees = _heading * 180f / (float)Math.PI;
            LocalAcceleration = (!_first && dt > 0f) ? new Float3(_v * _yawRate, 0f, (_v < 0f ? -1f : 1f) * (_speed - _prevSpeed) / dt + ExtraLocalAccelZ) : Float3.Zero;
            LocalVelocity = new Float3(0f, 0f, _v);
            AtEnd = RouteDistanceM >= _sd[_sd.Length - 1] - 2f && OnRoad;
            _first = false;
        }
    }
}
