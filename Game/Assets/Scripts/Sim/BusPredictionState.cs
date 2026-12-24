using System;

namespace TerribleTransit.Sim
{
    /// <summary>
    /// Everything that decides where a <see cref="BusRouteFollower"/> goes next, given the same inputs: what a network client needs
    /// to take over the host's bus and predict it (A04). Route mode uses chunk, distance and lateral offset; free driving the pose.
    /// </summary>
    public struct BusPredictionState
    {
        public bool Free, AtEnd;
        public int Chunk;
        public float DistInChunk, Speed, Heading, Steer, Lateral, X, Z, Velocity, BrakeHeld, RouteDistance;
    }

    public sealed partial class BusRouteFollower
    {
        public BusPredictionState Capture() => new BusPredictionState
        {
            Free = Roam != null, AtEnd = AtEnd, Chunk = RouteChunk, DistInChunk = _distInChunk, Speed = _speed, Heading = _heading, Steer = _steer,
            Lateral = _e, X = _x, Z = _z, Velocity = _v, BrakeHeld = _brakeHeld, RouteDistance = RouteDistanceM
        };

        /// <summary>
        /// Take over a captured state. False, and nothing changes, when it does not belong to this bus: another driving mode, a
        /// chunk the route does not have, or numbers that are not finite or plausible.
        /// </summary>
        public bool Restore(in BusPredictionState s)
        {
            if (s.Free != (Roam != null) || s.Chunk < 0 || s.Chunk >= _route.ChunkCount) return false;
            foreach (var v in new[] { s.DistInChunk, s.Speed, s.Heading, s.Steer, s.Lateral, s.X, s.Z, s.Velocity, s.BrakeHeld, s.RouteDistance })
                if (float.IsNaN(v) || float.IsInfinity(v) || Math.Abs(v) > 1e6f) return false;
            if (s.Speed < 0f || s.Speed > MaxSpeedMps || Math.Abs(s.Velocity) > MaxSpeedMps || Math.Abs(s.Steer) > 1.6f) return false;
            _heading = BicycleModel.Wrap(s.Heading); _steer = s.Steer; _speed = s.Speed; _prevSpeed = s.Speed; _yawRate = 0f; EdgeContact = false;
            if (Roam != null)
            {
                _x = s.X; _z = s.Z; _v = s.Velocity; _brakeHeld = s.BrakeHeld; _offWait = 0f; _wedged = 0f; _anchorX = s.X; _anchorZ = s.Z;
                float total = _sd[_sd.Length - 1];
                _near = total > 0f ? Math.Min(_sd.Length - 1, Math.Max(0, (int)Math.Round(Math.Max(0f, Math.Min(total, s.RouteDistance)) / total * (_sd.Length - 1)))) : 0;
                Project(false);
                _first = true; Publish(0f, 0f);
                return true;
            }
            var info = _route.GetChunk(s.Chunk);
            float len = info.IsOk ? info.Value.LengthMeters : 0f;
            RouteChunk = s.Chunk; _distInChunk = Math.Min(len, Math.Max(0f, s.DistInChunk)); _e = s.Lateral; AtEnd = s.AtEnd;
            _first = true; Refresh(0f);
            return true;
        }
    }
}
