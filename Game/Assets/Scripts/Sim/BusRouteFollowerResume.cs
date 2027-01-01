using System;
using TerribleTransit.Contracts;

namespace TerribleTransit.Sim
{
    /// <summary>A08: stand the bus where a checkpoint left it.</summary>
    public sealed partial class BusRouteFollower
    {
        /// <summary>
        /// Standing still, <paramref name="routeDistanceM"/> along the line. Free driving: at the given pose when that spot is
        /// free, else on the line at that distance.
        /// </summary>
        public void ResumeAt(float routeDistanceM, float x, float z, float yawDegrees)
        {
            float distance = float.IsNaN(routeDistanceM) ? 0f : Math.Max(0f, routeDistanceM);
            if (FreeRoaming)
            {
                if (Sequential) Anchor(distance);
                if (!PlaceAt(x, z, yawDegrees)) { Place(distance); _first = true; Publish(0f, 0f); }
                return;
            }
            int chunk = 0;
            for (; chunk < _route.ChunkCount - 1; chunk++)
            {
                float length = _route.GetChunk(chunk).Value.LengthMeters;
                if (distance <= length) break;
                distance -= length;
            }
            RouteChunk = chunk;
            float last = _route.GetChunk(chunk).Value.LengthMeters;
            _distInChunk = Math.Min(distance, last);
            _speed = 0f; _prevSpeed = 0f; _steer = 0f; _yawRate = 0f; _e = 0f; _first = true;
            _heading = TangentHeading(chunk, last > 0f ? _distInChunk / last : 0f);
            Refresh(0f);
        }
    }
}
