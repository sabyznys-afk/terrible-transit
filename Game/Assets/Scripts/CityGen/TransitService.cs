using System;
using System.Collections.Generic;

namespace TerribleTransit.CityGen
{
    /// <summary>
    /// When a bus of the line should be at each stop, seconds from its departure. Built from the line's assumed speeds, turn
    /// delays and boarding times; no crew has driven to it.
    /// </summary>
    public sealed class TransitTimetable
    {
        public readonly double[] ArriveSec, DepartSec;
        /// <summary>From departure to arrival at the last stop.</summary>
        public double JourneySec => ArriveSec[ArriveSec.Length - 1];

        TransitTimetable(int stops) { ArriveSec = new double[stops]; DepartSec = new double[stops]; }

        public static TransitTimetable Build(TransitLine line, PlannedRoute route)
        {
            var table = new TransitTimetable(route.Stops.Count);
            double clock = 0, from = 0;
            double starting = line.CruiseMps / (2 * line.AccelMps2) + line.CruiseMps / (2 * line.BrakeMps2);
            for (int i = 0; i < route.Stops.Count; i++)
            {
                double to = route.Stops[i].DistanceM;
                int turns = 0;
                foreach (var t in route.Turns)
                    if (t.Kind != TurnKind.Stop && t.DistanceM > from && t.DistanceM <= to) turns++;
                clock += (to - from) / line.CruiseMps + starting + turns * line.TurnDelaySec;
                table.ArriveSec[i] = Math.Round(clock);
                if (i < route.Stops.Count - 1) clock += line.DoorsSec + line.Stops[i].MeanWaiting * line.BoardSecPerPassenger;
                table.DepartSec[i] = Math.Round(clock);
                from = to;
            }
            return table;
        }
    }

    public struct ObjectiveResult
    {
        public ServiceObjective Objective;
        public double Value;
        public bool Met;
    }

    /// <summary>How one service went.</summary>
    public sealed class ServiceReport
    {
        public string LineId;
        /// <summary>The last stop was served and no more than a quarter of the stops were missed.</summary>
        public bool Completed;
        public int Stops, Served, Missed, OnTime, Early, Late, Boarded, Alighted, HarshBrakes;
        /// <summary>Of all the line's stops, so a missed stop is not on time.</summary>
        public double OnTimeShare;
        /// <summary>Positive is behind the timetable.</summary>
        public double MeanDelaySec, WorstDelaySec;
        public double DistanceM, DurationSec, AverageKph, TopKph;
        public List<ObjectiveResult> Objectives = new List<ObjectiveResult>();
        /// <summary>0 for a service that was not completed; else 1, 2 with at least half the objectives, 3 with all.</summary>
        public int Stars;
    }

    /// <summary>
    /// Counts one service as it is driven. It only listens: the host tells it where the bus is and who got on and off.
    /// Times are seconds since the departure from the start.
    /// </summary>
    public sealed class ServiceRun
    {
        /// <summary>Slowing harder than this counts as one harsh brake until the bus eases off again, m/s^2.</summary>
        public const double HarshMps2 = 3.0, EasedMps2 = 1.0;

        public TransitLine Line { get; }
        public TransitTimetable Timetable { get; }

        readonly bool[] _served;
        readonly double[] _arrived;
        int _boarded, _alighted, _harsh;
        double _top, _distance, _speed;
        bool _braking;

        public ServiceRun(TransitLine line, TransitTimetable timetable)
        {
            Line = line; Timetable = timetable;
            _served = new bool[timetable.ArriveSec.Length];
            _arrived = new double[_served.Length];
        }

        public int Served { get { int n = 0; foreach (var s in _served) if (s) n++; return n; } }

        /// <summary>The first arrival at a stop counts; a later one does not change it.</summary>
        public void Arrive(int stop, double atSec)
        {
            if (stop < 0 || stop >= _served.Length || _served[stop]) return;
            _served[stop] = true; _arrived[stop] = atSec;
        }

        /// <summary>Seconds behind the timetable at a served stop (negative: early), or null.</summary>
        public double? Delay(int stop) =>
            stop >= 0 && stop < _served.Length && _served[stop] ? _arrived[stop] - Timetable.ArriveSec[stop] : (double?)null;

        /// <summary>
        /// Seconds behind the timetable now (never negative): the delay at the furthest stop served, or how long the next one
        /// has been overdue, whichever is more.
        /// </summary>
        public double LatenessNow(double clockSec)
        {
            int last = -1;
            for (int i = 0; i < _served.Length; i++) if (_served[i]) last = i;
            double late = last >= 0 ? _arrived[last] - Timetable.ArriveSec[last] : 0;
            if (last + 1 < _served.Length) late = Math.Max(late, clockSec - Timetable.ArriveSec[last + 1]);
            return Math.Max(0, late);
        }

        public void Passengers(int boarded, int alighted) { _boarded += Math.Max(0, boarded); _alighted += Math.Max(0, alighted); }

        /// <summary>Every physics step: the speed now and how far the bus has come along the route.</summary>
        public void Drive(double speedMps, double routeDistanceM, double dt)
        {
            double speed = Math.Abs(speedMps);
            _top = Math.Max(_top, speed);
            _distance = Math.Max(_distance, routeDistanceM);
            if (dt > 0)
            {
                double slowing = (_speed - speed) / dt;
                if (!_braking && slowing > HarshMps2) { _braking = true; _harsh++; }
                else if (_braking && slowing < EasedMps2) _braking = false;
            }
            _speed = speed;
        }

        public ServiceReport Finish(double atSec)
        {
            var r = new ServiceReport
            {
                LineId = Line.Id, Stops = _served.Length, Boarded = _boarded, Alighted = _alighted, HarshBrakes = _harsh,
                DistanceM = _distance, DurationSec = atSec, TopKph = _top * 3.6,
                AverageKph = atSec > 0 ? _distance / atSec * 3.6 : 0
            };
            double sum = 0;
            for (int i = 0; i < _served.Length; i++)
            {
                var delay = Delay(i);
                if (delay == null) { r.Missed++; continue; }
                r.Served++; sum += delay.Value;
                r.WorstDelaySec = Math.Max(r.WorstDelaySec, delay.Value);
                if (delay.Value > Line.LateAfterSec) r.Late++;
                else if (delay.Value < -Line.EarlyBeforeSec) r.Early++;
                else r.OnTime++;
            }
            r.MeanDelaySec = r.Served > 0 ? sum / r.Served : 0;
            r.OnTimeShare = r.Stops > 0 ? r.OnTime / (double)r.Stops : 0;
            r.Completed = r.Stops > 0 && _served[r.Stops - 1] && r.Missed * 4 <= r.Stops;

            int met = 0;
            foreach (var objective in Line.Objectives)
            {
                var result = new ObjectiveResult { Objective = objective };
                switch (objective.Kind)
                {
                    case ObjectiveKind.ServeAllStops: result.Value = r.Served; result.Met = r.Missed == 0; break;
                    case ObjectiveKind.OnTimeShare: result.Value = r.OnTimeShare; result.Met = r.OnTimeShare >= objective.Target; break;
                    case ObjectiveKind.PassengersCarried: result.Value = r.Alighted; result.Met = r.Alighted >= objective.Target; break;
                    case ObjectiveKind.HarshBrakesAtMost: result.Value = r.HarshBrakes; result.Met = r.HarshBrakes <= objective.Target; break;
                    default: result.Value = r.TopKph; result.Met = r.TopKph <= objective.Target; break;
                }
                // a service that was not finished meets nothing
                result.Met &= r.Completed;
                if (result.Met) met++;
                r.Objectives.Add(result);
            }
            r.Stars = !r.Completed ? 0 : met == Line.Objectives.Count ? 3 : met * 2 >= Line.Objectives.Count ? 2 : 1;
            return r;
        }
    }

    public struct LineStopInfo
    {
        public string Name;
        public double DistanceM, ArriveSec;
        public DemandLevel Demand;
        public bool Terminus;
    }

    /// <summary>What a screen, a sign or the navigator shows about a line. Plain data.</summary>
    public sealed class LineInfo
    {
        public string Id, Number, Name, Destination, NameKey, DestinationKey, Summary;
        public TransitLineKind Kind;
        public bool Night;
        public double LengthM, JourneySec, VisibilityM;
        public IReadOnlyList<string> Buses;
        public ServicePattern Service;
        public IReadOnlyList<ServiceObjective> Objectives;
        public List<LineStopInfo> Stops = new List<LineStopInfo>();
        /// <summary>The destination board: line number and where it is bound.</summary>
        public string Headsign => Number + "  " + Destination;

        public static LineInfo For(TransitLine line, PlannedRoute route)
        {
            var table = TransitTimetable.Build(line, route);
            var info = new LineInfo
            {
                Id = line.Id, Number = line.Number, Name = line.Name, Destination = line.Destination, Summary = line.Summary,
                NameKey = line.NameKey, DestinationKey = line.DestinationKey, Kind = line.Kind, Night = line.Night,
                LengthM = route.LengthM, JourneySec = table.JourneySec, VisibilityM = line.VisibilityM,
                Buses = line.Buses, Service = line.Service, Objectives = line.Objectives
            };
            for (int i = 0; i < route.Stops.Count; i++)
                info.Stops.Add(new LineStopInfo
                {
                    Name = route.Stops[i].Name, DistanceM = route.Stops[i].DistanceM, ArriveSec = table.ArriveSec[i],
                    Demand = line.Stops[i].Demand, Terminus = i == route.Stops.Count - 1
                });
            return info;
        }
    }
}
