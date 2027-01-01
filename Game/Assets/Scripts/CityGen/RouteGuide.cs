using System;
using System.Collections.Generic;

namespace TerribleTransit.CityGen
{
    /// <summary>
    /// The navigator of a generated route (DR-0029): what to do next, whether the bus has left the route, and the way back.
    /// It only reads the pose and the progress, which host and client both have, and it never changes the route. Pure.
    /// </summary>
    public sealed class RouteGuide
    {
        public const double OffRouteM = 9, BehindM = 40, AheadM = 60;
        /// <summary>The route is rejoined this far past where the bus has got to.</summary>
        public const double RejoinAheadM = 25;
        const double AgainSec = 2, AgainM = 25;

        readonly RoadPlanner _planner;
        readonly PlannedRoute _route;
        readonly Path2 _path;
        double _againAt;
        P2 _backFrom;
        Path2 _back;

        public RouteGuide(RoadPlanner planner, PlannedRoute route)
        {
            _planner = planner; _route = route;
            _path = new Path2(route.Line);
        }

        /// <summary>The bus is away from the route.</summary>
        public bool Off { get; private set; }
        /// <summary>The bus faces against the route, on it or off it.</summary>
        public bool Against { get; private set; }
        /// <summary>The next thing to say: its kind, and the metres to it (0 is now). Null when there is nothing left to say.</summary>
        public TurnKind? Next { get; private set; }
        public int Metres { get; private set; }
        /// <summary>While off the route: the way back to it, or null when there is none to show.</summary>
        public PlannedRoute WayBack { get; private set; }
        /// <summary>Counts every change of <see cref="WayBack"/>, so a map is drawn again only then.</summary>
        public int WayBackVersion { get; private set; }
        /// <summary>While off the route: a point of the way back a little ahead of the bus.</summary>
        public P2 Toward { get; private set; }

        public void Update(P2 at, P2 heading, double progressM, double timeSec)
        {
            double off = Distance(_path, at, progressM, out var direction);
            Off = off > OffRouteM;
            Against = P2.Dot(direction, heading) < -0.5;
            if (!Off)
            {
                Forget();
                Say(TurnGuide.Next(_route.Turns, progressM, out double metres), metres);
                return;
            }
            // a search that found no way back is not tried again every frame either
            if (timeSec >= _againAt && (WayBack == null || P2.Distance(at, _backFrom) > AgainM))
            {
                var rejoin = _path.At(Math.Max(0, Math.Min(_path.Length, progressM + RejoinAheadM)), out var way);
                var back = _planner.WayBack(at, heading, _route.Arcs, rejoin, way);
                _againAt = timeSec + AgainSec; _backFrom = at;
                if (back != null) { WayBack = back; _back = new Path2(back.Line); WayBackVersion++; }
            }
            if (WayBack == null) { Say(null, 0); return; }
            _back.Nearest(at, out _, out _, out double along);
            Toward = _back.At(Math.Min(_back.Length, along + 35), out _);
            Say(TurnGuide.Next(WayBack.Turns, along, out double left), left);
        }

        void Forget()
        {
            _againAt = 0;
            if (WayBack == null) return;
            WayBack = null; _back = null; WayBackVersion++;
        }

        void Say(Maneuver? next, double metres)
        {
            // the stops of the line are said by the stop arrow; here only the corners
            if (next == null || next.Value.Kind == TurnKind.Stop) { Next = null; Metres = 0; return; }
            Next = next.Value.Kind; Metres = TurnGuide.Spoken(metres);
        }

        /// <summary>Metres from a point to the route near <paramref name="progressM"/>, and the way the route runs there.</summary>
        public static double Distance(Path2 route, P2 at, double progressM, out P2 direction)
        {
            double from = Math.Max(0, Math.Min(route.Length, progressM - BehindM)), to = Math.Min(route.Length, progressM + AheadM);
            double best = double.MaxValue;
            direction = new P2(0, 1);
            for (double s = from; ; s += 2)
            {
                double here = Math.Min(s, to);
                double d = P2.Distance(route.At(here, out var way), at);
                if (d < best) { best = d; direction = way; }
                if (here >= to) return best;
            }
        }
    }
}
