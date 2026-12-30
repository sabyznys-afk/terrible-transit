using TerribleTransit.Contracts;

namespace TerribleTransit.Game
{
    /// <summary>
    /// A scenario line's stops (DR-0029): served strictly in route order. A stop is given up as missed when the bus has driven on
    /// along the route past it; the last one is never skipped, the route ends there. Day shifts only.
    /// </summary>
    public sealed partial class DemoShift
    {
        /// <summary>Driven this far past a stop along the route, it is missed.</summary>
        public const float MissedPastM = 60f;
        /// <summary>A stop can be served from this far short of its place along the route: not on an earlier leg that passes it.</summary>
        public const float EarlyDockM = 40f;

        /// <summary>Stops are served in route order only.</summary>
        public bool InOrder { get; set; }

        // the next stop, or one already served that the bus still stands at
        int StopInOrderAt(Float3 at, float progressM)
        {
            if (DockedStop >= 0 && Metres(at, DockedStop) <= DockRadiusM) return DockedStop;
            int next = NextStop;
            if (next >= 0 && progressM >= _stops[next] - EarlyDockM && Metres(at, next) <= DockRadiusM) return next;
            for (int i = 0; i < _stops.Length; i++) if (_done[i] && Metres(at, i) <= DockRadiusM) return i;
            return -1;
        }

        void SkipPassed(float progressM)
        {
            for (int next = NextStop; next >= 0 && next < _stops.Length - 1 && progressM > _stops[next] + MissedPastM; next = NextStop)
            { _done[next] = true; Missed++; }
        }
    }
}
