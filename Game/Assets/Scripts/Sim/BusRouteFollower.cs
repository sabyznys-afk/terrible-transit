using System;
using TerribleTransit.Contracts;

namespace TerribleTransit.Sim
{
    /// <summary>
    /// Host-side bus that follows an IRouteSource centerline at a controlled speed and publishes IBusState.
    /// Pure C#, fixed-step, no randomness: identical inputs give bit-identical state (B02 determinism check).
    /// </summary>
    public sealed class BusRouteFollower : IBusState
    {
        public const float FixedDt = 1f / 60f;
        readonly IRouteSource _route;
        float _distInChunk, _speed;               // metres, m/s
        Float3 _prevVelocity;
        bool _first = true;

        public BusRouteFollower(IRouteSource route, BusType type = BusType.CityBus, string handlingProfileId = "default")
        {
            _route = route ?? throw new ArgumentNullException(nameof(route));
            if (route.ChunkCount < 1) throw new ArgumentException("route has no chunks", nameof(route));
            Type = type; HandlingProfileId = handlingProfileId;
            Refresh(0f);
        }

        // ---- control (host) ----
        public const float MaxSpeedMps = 50f;
        public float TopSpeedMps { get; set; } = MaxSpeedMps;
        public float TargetSpeedMps { get; set; }
        public float MaxAccelMps2 { get; set; } = 3f;
        public float MaxBrakeMps2 { get; set; } = 5f;
        public bool AtEnd { get; private set; }
        /// <summary>Steering (-1 left .. +1 right) moves the bus laterally inside the lane around the route centreline (rails stay authoritative; the bus can never leave +-LaneHalfWidthM).</summary>
        public const float LaneHalfWidthM = 1.5f; public float SteerCommand { get; set; } public float SteerRateMps { get; set; } = 1.2f; public float LateralOffsetM { get; private set; } float _latVel;

        /// <summary>Applies accel/brake/top speed of a handling profile (B05). Type/profile id on IBusState stay as constructed: use ForProfile to build.</summary>
        public void ApplyProfile(HandlingProfile p) { if (p == null) throw new ArgumentNullException(nameof(p)); MaxAccelMps2 = p.MaxAccelMps2; MaxBrakeMps2 = p.MaxBrakeMps2; TopSpeedMps = p.MaxSpeedMps; SteerRateMps = p.SteerRateMps; }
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
            float want = float.IsNaN(TargetSpeedMps) ? 0f : Math.Min(Math.Min(MaxSpeedMps, TopSpeedMps), Math.Max(0f, TargetSpeedMps));   // NaN/inf/negative commands are sanitised (found by the chaos monkey)
            _speed = want > _speed ? Math.Min(want, _speed + MaxAccelMps2 * dt) : Math.Max(want, _speed - MaxBrakeMps2 * dt);
            _distInChunk += _speed * dt;
            while (true)
            {
                var info = _route.GetChunk(RouteChunk); float len = info.IsOk ? info.Value.LengthMeters : 0f;
                if (_distInChunk < len) break;
                if (RouteChunk >= _route.ChunkCount - 1) { _distInChunk = len; _speed = 0f; AtEnd = true; break; }
                _distInChunk -= len; RouteChunk++;
            }
            float steerWant = float.IsNaN(SteerCommand) ? 0f : Math.Min(1f, Math.Max(-1f, SteerCommand)) * LaneHalfWidthM; float rate = float.IsNaN(SteerRateMps) ? 0f : Math.Min(5f, Math.Max(0f, SteerRateMps));
            float prevOff = LateralOffsetM, dOff = steerWant - LateralOffsetM, maxMove = rate * dt; LateralOffsetM += Math.Min(maxMove, Math.Max(-maxMove, dOff)); _latVel = (LateralOffsetM - prevOff) / dt;
            Tick++;
            Refresh(dt);
        }

        void Refresh(float dt)
        {
            var info = _route.GetChunk(RouteChunk); float len = info.IsOk && info.Value.LengthMeters > 0f ? info.Value.LengthMeters : 1f;
            RouteT = Math.Min(1f, _distInChunk / len);
            var p = _route.Sample(RouteChunk, RouteT);
            var fwd = p.Tangent; var rightV = new Float3(fwd.Z, 0f, -fwd.X); Position = p.Position + rightV * LateralOffsetM;
            Velocity = fwd * _speed + rightV * _latVel;
            YawDegrees = MathF.Atan2(fwd.X, fwd.Z) * 180f / MathF.PI;
            // bus frame: forward = tangent, up = world up, right = up x forward
            var right = new Float3(fwd.Z, 0f, -fwd.X);
            var worldAcc = (!_first && dt > 0f) ? (Velocity - _prevVelocity) * (1f / dt) : Float3.Zero;
            LocalAcceleration = new Float3(Dot(worldAcc, right), worldAcc.Y, Dot(worldAcc, fwd));
            LocalVelocity = new Float3(0f, 0f, _speed);
            _prevVelocity = Velocity; _first = false;
        }

        static float Dot(Float3 a, Float3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
    }
}