using System;
using TerribleTransit.Contracts;

namespace TerribleTransit.Sim
{
    /// <summary>
    /// Pure kinematic bicycle model of the front-wheel steering (no route, no Unity): the unit-testable core of BusRouteFollower.
    /// Steer angle follows a command with a speed-sensitive limit and a rate limit; yaw rate = v * tan(steer) / wheelbase; the velocity
    /// vector is exactly the heading (zero lateral slip) until the lateral acceleration limit is exceeded, where the yaw rate is capped (understeer).
    /// </summary>
    public static class BicycleModel
    {
        /// <summary>Largest allowed front wheel angle (rad) at this speed: fades linearly from MaxSteerDeg (standstill) to HighSpeedSteerDeg (at fadeSpeed and above).</summary>
        public static float SteerLimitRad(float speedMps, float maxDeg, float highDeg, float fadeSpeedMps)
        {
            float f = fadeSpeedMps > 0f ? Math.Min(1f, Math.Max(0f, speedMps / fadeSpeedMps)) : 1f;
            return (maxDeg + (highDeg - maxDeg) * f) * (float)Math.PI / 180f;
        }

        /// <summary>Yaw rate (rad/s, positive = turning right) and whether the grip limit capped it.</summary>
        public static float YawRate(float speedMps, float steerRad, float wheelbaseM, float maxLatAccelMps2, out bool gripLimited)
        {
            gripLimited = false; if (!(speedMps > 1e-4f) || !(wheelbaseM > 0f)) return 0f;
            float w = speedMps * (float)Math.Tan(steerRad) / wheelbaseM;
            if (maxLatAccelMps2 > 0f) { float cap = maxLatAccelMps2 / speedMps; if (Math.Abs(w) > cap) { w = Math.Sign(w) * cap; gripLimited = true; } }
            return w;
        }

        /// <summary>Moves the wheel angle toward the target by at most rate*dt.</summary>
        public static float StepSteer(float steerRad, float targetRad, float rateRadPerSec, float dt)
        {
            float m = Math.Max(0f, rateRadPerSec) * dt, d = targetRad - steerRad; return steerRad + Math.Min(m, Math.Max(-m, d));
        }

        /// <summary>Wraps an angle to (-pi, pi].</summary>
        public static float Wrap(float a)
        {
            const float Pi = (float)Math.PI; if (float.IsNaN(a) || float.IsInfinity(a)) return 0f;
            while (a > Pi) a -= 2f * Pi; while (a <= -Pi) a += 2f * Pi; return a;
        }
    }

    /// <summary>
    /// Host-side bus: a kinematic bicycle model driven by steering, throttle (target speed) and brake, kept on the road by the route.
    /// The route centreline is the REFERENCE, not the pose: progress s along the centreline, the signed cross-track offset e (right positive, exposed as
    /// LateralOffsetM) and the heading error are integrated in the road (Frenet) frame, e' = v*sin(err), s' = v*cos(err). The published pose is centre(s) + right*e with
    /// yaw = the real heading, so the velocity vector always points where the bus faces (no sideways boat slide). Keeping the bus on the road:
    /// a corridor of +-CorridorHalfWidthM around the centreline that deflects (scrapes and slows) the bus instead of stopping it; an autopilot (Stanley controller
    /// with curvature feed-forward) drives Clunky Auto/unmanned buses along the centreline through the same steering model.
    /// Pure C#, fixed-step, no randomness: identical inputs give bit-identical state (B02 determinism check).
    /// </summary>
    public sealed partial class BusRouteFollower : IBusState
    {
        public const float FixedDt = 1f / 60f;
        readonly IRouteSource _route;
        float _distInChunk, _speed;               // metres along the centreline, m/s
        float _heading, _steer, _yawRate, _e, _prevSpeed;   // rad (atan2(x,z) convention), rad, rad/s, m
        float _kappa;                             // signed road curvature (1/m, right positive) estimated over the look-ahead
        bool _first = true;

        public BusRouteFollower(IRouteSource route, BusType type = BusType.CityBus, string handlingProfileId = "default")
        {
            _route = route ?? throw new ArgumentNullException(nameof(route));
            if (route.ChunkCount < 1) throw new ArgumentException("route has no chunks", nameof(route));
            Type = type; HandlingProfileId = handlingProfileId;
            _heading = TangentHeading(0, 0f);
            Refresh(0f);
        }

        // ---- control (host) ----
        public const float MaxSpeedMps = 50f;
        public float TopSpeedMps { get; set; } = MaxSpeedMps;
        public float TargetSpeedMps { get; set; }
        public float MaxAccelMps2 { get; set; } = 3f;
        public float MaxBrakeMps2 { get; set; } = 5f;
        public bool AtEnd { get; private set; }

        /// <summary>What damage has done to the way the bus drives. Sound unless the damage system says otherwise; the same value has
        /// to be set on the host and on a predicting client.</summary>
        public BusHandling Handling { get; set; } = BusHandling.Sound;
        static float Share(float v) => float.IsNaN(v) ? 1f : Math.Min(1f, Math.Max(0f, v));
        float BrakeNow => MaxBrakeMps2 * Math.Min(Share(Handling.Brakes), Share(Handling.Grip));
        float GripNow => MaxLatAccelMps2 * Math.Max(0.05f, Share(Handling.Grip));       // never 0: that would mean no limit at all
        float PullRad => float.IsNaN(Handling.SteerPullDeg) ? 0f : Math.Min(10f, Math.Max(-10f, Handling.SteerPullDeg)) * (float)Math.PI / 180f;

        /// <summary>The engine pulls in full up to this share of the top speed; beyond it the pull falls in a straight line to
        /// <see cref="PullAtTopSpeed"/> of it: a heavy bus gathers its last kilometres per hour slowly (assumed, tuned by feel).</summary>
        public const float FullPullUpTo = 0.3f, PullAtTopSpeed = 0.45f;
        public float PullShare(float speedMps)
        {
            float top = Math.Max(1f, Math.Min(MaxSpeedMps, TopSpeedMps)), knee = top * FullPullUpTo;
            return speedMps <= knee ? 1f : 1f - (1f - PullAtTopSpeed) * Math.Min(1f, (speedMps - knee) / (top - knee));
        }
        float AccelNow(float speedMps) =>
            MaxAccelMps2 * Share(AccelScale) * Share(Handling.Power) * PullShare(speedMps);

        /// <summary>The wheel moved one step toward what is asked for, inside the lock this speed allows; a pulling wheel sits off that.</summary>
        void StepWheel(float asked, float limit, float dt)
        {
            float rate = Math.Min(360f, Math.Max(0f, float.IsNaN(SteerRateDegPerSec) ? 0f : SteerRateDegPerSec)) * (float)Math.PI / 180f;
            float pull = PullRad, reach = limit + Math.Abs(pull);
            float target = Math.Min(limit, Math.Max(-limit, asked)) + pull;
            _steer = BicycleModel.StepSteer(_steer, target, rate, dt); _steer = Math.Min(reach, Math.Max(-reach, _steer));
        }

        // ---- steering ----
        /// <summary>Legacy name kept for the road model: the road corridor is +-CorridorHalfWidthM (a city bus 2.55 m wide on a 7.6 m road).</summary>
        public const float LaneHalfWidthM = 1.5f;
        /// <summary>Wheel input -1 (left) .. +1 (right); scaled by the speed-sensitive wheel lock. Ignored while AutoSteer is true.</summary>
        public float SteerCommand { get; set; }
        /// <summary>true = the autopilot steers along the centreline (unmanned, Clunky Auto, degraded input). false = the player steers.</summary>
        public bool AutoSteer { get; set; } = true;
        /// <summary>0..1 optional lane assist for a player: while the wheel input is small the autopilot's steering is blended in. 0 = pure manual steering (default).</summary>
        public float AssistLevel { get; set; }
        public float WheelbaseM { get; set; } = 7.4f;
        public float MaxSteerDeg { get; set; } = 32f;
        public float HighSpeedSteerDeg { get; set; } = 6f;
        public float SteerFadeSpeedMps { get; set; } = 25f;
        public float SteerRateDegPerSec { get; set; } = 60f;
        public float MaxLatAccelMps2 { get; set; } = 4.5f;
        /// <summary>Half width of the drivable corridor around the centreline. The bus cannot cross it: it scrapes along the edge and slows down.</summary>
        public float CorridorHalfWidthM { get; set; } = 2.5f;
        /// <summary>Deceleration at a full-angle hit of the corridor edge, and the rate the bus is turned back parallel to the road there (deg/s).</summary>
        public float EdgeScrubMps2 { get; set; } = 4f;
        public float EdgeDeflectDegPerSec { get; set; } = 120f;
        /// <summary>Front wheel angle, positive = right. The visual wheels should show exactly this.</summary>
        public float SteerAngleRad => _steer;
        public float SteerAngleDeg => _steer * 180f / (float)Math.PI;
        /// <summary>Yaw rate of the body (rad/s, positive = turning right).</summary>
        public float YawRateRadPerSec => _yawRate;
        /// <summary>Signed distance from the route centreline in metres (right positive). The bus can leave the centreline by up to CorridorHalfWidthM.</summary>
        public float LateralOffsetM => _e;
        /// <summary>Heading minus road direction (rad, right positive).</summary>
        public float HeadingErrorRad { get; private set; }
        /// <summary>True while the bus presses against the corridor edge (scraping) this tick.</summary>
        public bool EdgeContact { get; private set; }
        /// <summary>True while the lateral acceleration limit capped the yaw rate (understeer) this tick.</summary>
        public bool GripLimited { get; private set; }
        /// <summary>The wheel input (-1..+1) the autopilot would give right now; useful for lane assist and as a "perfect driver" in tests.</summary>
        public float AutopilotSteerCommand { get; private set; }
        /// <summary>Largest wheel angle (rad) allowed at the current speed.</summary>
        public float SteerLimitRadNow => BicycleModel.SteerLimitRad(_speed, MaxSteerDeg, HighSpeedSteerDeg, SteerFadeSpeedMps);
        /// <summary>Beyond this heading error the bus is turned back toward the road direction (fail-safe against a spin).</summary>
        public const float MaxHeadingErrorRad = 100f * (float)Math.PI / 180f;

        // ---- drivetrain hooks (DriveTrain / DrivingController) ----
        /// <summary>0..1 share of MaxAccelMps2 available (gearbox traction). 1 = unchanged behaviour.</summary>
        public float AccelScale { get; set; } = 1f;
        /// <summary>Slowdown (m/s^2) applied only while AccelScale is ~0 (engine off, clutch out) so the bus coasts to a stop. 0 = no drag.</summary>
        public float CoastDecelMps2 { get; set; }
        /// <summary>One-tick longitudinal jolt (m/s^2) added to LocalAcceleration.Z (clutch drop, stall).</summary>
        public float ExtraLocalAccelZ { get; set; }

        /// <summary>Applies accel/brake/top speed and the steering geometry of a handling profile (B05). Type/profile id on IBusState stay as constructed: use ForProfile to build.</summary>
        public void ApplyProfile(HandlingProfile p)
        {
            if (p == null) throw new ArgumentNullException(nameof(p));
            MaxAccelMps2 = p.MaxAccelMps2; MaxBrakeMps2 = p.MaxBrakeMps2; TopSpeedMps = p.MaxSpeedMps;
            WheelbaseM = p.WheelbaseM; MaxSteerDeg = p.MaxSteerDeg; HighSpeedSteerDeg = p.HighSpeedSteerDeg; SteerFadeSpeedMps = p.SteerFadeSpeedMps; SteerRateDegPerSec = p.SteerRateDegPerSec; MaxLatAccelMps2 = p.MaxLatAccelMps2;
        }
        public static BusRouteFollower ForProfile(IRouteSource route, HandlingProfile p) { var b = new BusRouteFollower(route, p.Type, p.Id); b.ApplyProfile(p); return b; }

        // ---- IBusState ----
        public Float3 Position { get; private set; }
        public Float3 Velocity { get; private set; }
        public Float3 LocalAcceleration { get; private set; }
        public Float3 LocalVelocity { get; private set; }
        public float YawDegrees { get; private set; }
        public float SpeedKph => _speed * 3.6f;
        public BusType Type { get; }
        public string HandlingProfileId { get; }
        public uint Tick { get; private set; }
        public int RouteChunk { get; private set; }
        public float RouteT { get; private set; }

        public void Step(float dt = FixedDt)
        {
            if (!(dt > 0f)) return;
            if (Roam != null) { StepFree(dt); Tick++; return; }
            float want = float.IsNaN(TargetSpeedMps) ? 0f : Math.Min(Math.Min(MaxSpeedMps, TopSpeedMps), Math.Max(0f, TargetSpeedMps));   // NaN/inf/negative commands are sanitised (found by the chaos monkey)
            float accel = AccelNow(_speed);
            _prevSpeed = _speed;
            if (want > _speed) { _speed = Math.Min(want, _speed + accel * dt); if (accel <= 1e-4f && CoastDecelMps2 > 0f) _speed = Math.Max(0f, _speed - CoastDecelMps2 * dt); }
            else _speed = Math.Max(want, _speed - BrakeNow * dt);

            // ---- steering: wheel angle toward the target (player or autopilot), rate and speed-sensitive lock limited
            float limit = SteerLimitRadNow;
            float thetaRoad = TangentHeading(RouteChunk, _distInChunk);
            float auto = AutopilotTargetRad(thetaRoad, limit);
            AutopilotSteerCommand = limit > 1e-5f ? Math.Min(1f, Math.Max(-1f, auto / limit)) : 0f;
            float cmd = float.IsNaN(SteerCommand) ? 0f : Math.Min(1f, Math.Max(-1f, SteerCommand));
            float target;
            if (AutoSteer) target = auto;
            else { float assist = Math.Min(1f, Math.Max(0f, float.IsNaN(AssistLevel) ? 0f : AssistLevel)); target = cmd * limit + (1f - Math.Abs(cmd)) * assist * auto; }
            StepWheel(target, limit, dt);

            // ---- heading from the bicycle model (grip loss only beyond the lateral acceleration limit)
            _yawRate = BicycleModel.YawRate(_speed, _steer, WheelbaseM, GripNow, out bool grip); GripLimited = grip;
            _heading = BicycleModel.Wrap(_heading + _yawRate * dt);

            // ---- road frame: cross-track offset and progress
            float err = BicycleModel.Wrap(_heading - thetaRoad);
            float prog = _speed * dt * Math.Max(0f, (float)Math.Cos(err)) / Math.Max(0.2f, 1f - _kappa * _e);   // Frenet: the inside of a bend is shorter, so the pose moves at exactly the bus speed
            _e += _speed * dt * (float)Math.Sin(err);
            EdgeContact = false; float deflect = EdgeDeflectDegPerSec * (float)Math.PI / 180f * dt;
            if (CorridorHalfWidthM > 0f && Math.Abs(_e) > CorridorHalfWidthM)
            {
                bool outward = (_e > 0f) == (err > 0f);
                _e = Math.Sign(_e) * CorridorHalfWidthM; EdgeContact = true;
                if (outward) { _heading = BicycleModel.Wrap(_heading - Math.Min(deflect, Math.Abs(err)) * Math.Sign(err)); }
                if (outward) _speed = Math.Max(0f, _speed - EdgeScrubMps2 * Math.Min(1f, 3f * Math.Abs((float)Math.Sin(err))) * dt);   // scraping scrubs speed in proportion to how hard the bus hits the edge
            }
            else if (Math.Abs(err) > MaxHeadingErrorRad) _heading = BicycleModel.Wrap(_heading - Math.Min(deflect, Math.Abs(err) - MaxHeadingErrorRad) * Math.Sign(err));
            HeadingErrorRad = BicycleModel.Wrap(_heading - thetaRoad);

            _distInChunk += prog;
            while (true)
            {
                var info = _route.GetChunk(RouteChunk); float len = info.IsOk ? info.Value.LengthMeters : 0f;
                if (_distInChunk < len) break;
                if (RouteChunk >= _route.ChunkCount - 1) { _distInChunk = len; _speed = 0f; AtEnd = true; break; }
                _distInChunk -= len; RouteChunk++;
            }
            Tick++;
            Refresh(dt);
        }

        /// <summary>Stanley controller with curvature feed-forward, expressed as a front wheel angle (rad). Pure function of the state.</summary>
        float AutopilotTargetRad(float thetaRoad, float limit)
        {
            float v = _speed, look = Math.Max(4f, v * 0.6f);
            float thetaAhead = TangentHeadingAhead(look), kappa = BicycleModel.Wrap(thetaAhead - thetaRoad) / look;
            _kappa = kappa; float ff = (float)Math.Atan(WheelbaseM * kappa);
            // driving free, the middle of the bus travels a little to the inside of where it points (it pivots about the rear axle)
            float slip = (float)Math.Atan(PivotBehindCentreM * Math.Tan(_steer) / Math.Max(1f, WheelbaseM));
            float err = BicycleModel.Wrap(_heading + slip - thetaRoad);
            float t = ff - err - (float)Math.Atan(0.5f * _e / (v + 1f));
            return Math.Min(limit, Math.Max(-limit, t));
        }

        float TangentHeadingAhead(float ahead)
        {
            int chunk = RouteChunk; float d = _distInChunk + ahead;
            while (true)
            {
                var info = _route.GetChunk(chunk); float len = info.IsOk ? info.Value.LengthMeters : 0f;
                if (d < len || chunk >= _route.ChunkCount - 1) { if (d > len) d = len; break; }
                d -= len; chunk++;
            }
            return TangentHeading(chunk, d);
        }

        float TangentHeading(int chunk, float dist)
        {
            var info = _route.GetChunk(chunk); float len = info.IsOk && info.Value.LengthMeters > 0f ? info.Value.LengthMeters : 1f;
            var t = _route.Sample(chunk, Math.Min(1f, Math.Max(0f, dist / len))).Tangent; return (float)Math.Atan2(t.X, t.Z);
        }

        void Refresh(float dt)
        {
            var info = _route.GetChunk(RouteChunk); float len = info.IsOk && info.Value.LengthMeters > 0f ? info.Value.LengthMeters : 1f;
            RouteT = Math.Min(1f, _distInChunk / len);
            var p = _route.Sample(RouteChunk, RouteT);
            var t = p.Tangent; float hl = (float)Math.Sqrt(t.X * t.X + t.Z * t.Z); if (hl < 1e-6f) hl = 1f;
            var rightRoad = new Float3(t.Z / hl, 0f, -t.X / hl);
            Position = p.Position + rightRoad * _e;
            float sh = (float)Math.Sin(_heading), ch = (float)Math.Cos(_heading), cp = (float)Math.Sqrt(Math.Max(0f, 1f - t.Y * t.Y));
            Velocity = new Float3(sh * cp * _speed, t.Y * _speed, ch * cp * _speed);
            YawDegrees = _heading * 180f / (float)Math.PI;
            // bus frame: forward = heading, right = up x forward. Acceleration is analytic: centripetal v*yawRate sideways, dv/dt along.
            LocalAcceleration = (!_first && dt > 0f) ? new Float3(_speed * _yawRate, 0f, (_speed - _prevSpeed) / dt + ExtraLocalAccelZ) : Float3.Zero;
            LocalVelocity = new Float3(0f, 0f, _speed);
            _first = false;
        }
    }
}
