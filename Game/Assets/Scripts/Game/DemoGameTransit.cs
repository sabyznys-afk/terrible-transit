using System;
using System.Collections.Generic;
using System.Linq;
using TerribleTransit.CityGen;
using TerribleTransit.Contracts;
using TerribleTransit.Passengers;
using TerribleTransit.Sim;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// The three fixed lines (X1, 24, N7) in the played game. They sit in <see cref="Lines"/> after the generated lines and use
    /// the generated lines' plumbing (free driving, stops in order, the navigator, the host/client route hash), with the line's
    /// own streets, demand, night look, road events, incidents, timetable and service report. The report is the host's
    /// (and offline play's): it is not replicated.
    /// </summary>
    public sealed partial class DemoGame
    {
        /// <summary>A bus slower than this has not left yet: the service clock starts when it first goes faster, m/s.</summary>
        const float DepartedMps = 0.5f;

        readonly Dictionary<string, TransitPlan> _transitPlans = new Dictionary<string, TransitPlan>();
        TransitOverlay _overlay;
        DemoShift _serviceShift;
        ServiceRun _service;
        bool[] _doneBefore;
        double[] _dockedAt;
        int _boardingSeq, _deliveredBefore, _departedAt;
        double _serviceClock;
        bool _departed, _servicePartial;
        List<LineIncident> _lineIncidents;

        /// <summary>The fixed line being driven, else null.</summary>
        public TransitLine FixedLine => Scenario?.Transit?.Line;
        /// <summary>Host and offline: how the service went, once the last stop is served (or the shift ended).</summary>
        public ServiceReport Service { get; private set; }
        /// <summary>Host and offline: seconds since the bus left on a fixed line.</summary>
        public double ServiceSeconds => _serviceClock;
        /// <summary>Host and offline: night incidents of the line still to happen.</summary>
        public IReadOnlyList<LineIncident> LineIncidentsLeft => _lineIncidents;

        // after the generated lines: a line's index goes over the wire
        void AddTransitLines(List<DepotRoute> lines)
        {
            foreach (var line in TransitLines.All)
                lines.Add(DepotCatalog.Generated(line.Id, line.Stops.Count, AboutM(line)));
        }

        // round figures for the list; the route page shows the planned length
        static float AboutM(TransitLine line) => line.Id == "x1" ? 4500f : line.Id == "s24" ? 3300f : 2300f;

        TransitBus TransitBusOf(string id)
        {
            for (int b = 0; b < DepotCatalog.AllBuses.Count; b++)
            {
                if (DepotCatalog.AllBuses[b].Id != id) continue;
                var size = SizeOf(b);
                return new TransitBus(id, DepotCatalog.AllBuses[b].Handling, size.HalfLength, size.HalfWidth);
            }
            return default;
        }

        /// <summary>A fixed line planned over the city: the same streets for every allowed bus, so once per line. Null without a city.</summary>
        public TransitPlan TransitPlanOf(TransitLine line)
        {
            if (line == null || _basePlan == null) return null;
            if (_transitPlans.TryGetValue(line.Id, out var known)) return known;
            if (_graph == null)
            {
                _graph = RoadGraph.Build(_basePlan.Roads);
                _fitWorld = FreeRoamCity.Build(_basePlan, BaseRoadLine(), stops: _baseSites, details: _baseDetails);
            }
            var plan = TransitNetwork.Plan(line, _basePlan, _graph, _fitWorld, TransitBusOf);
            _transitPlans[line.Id] = plan;
            return plan;
        }

        // PlanRun for a fixed line: the seed is ignored
        ScenarioRun PlanTransit(TransitLine line, int bus)
        {
            if (!line.Allows(DepotCatalog.AllBuses[bus].Id)) return null;
            var plan = TransitPlanOf(line);
            if (plan == null) return null;
            if (_overlay == null) _overlay = TransitOverlay.Create(this);        // host and client alike plan the line
            return new ScenarioRun
            {
                Transit = plan, Planned = plan.Route, Planner = plan.Planner, GraphHash = _graph.Hash,
                Stops = RoadScenarioDrive.Stops(_graph, plan.Route, _fitWorld, plan.HalfLength, plan.HalfWidth)
            };
        }

        string AllowedBuses(TransitLine line) =>
            string.Join(", ", DepotCatalog.AllBuses.Where(b => line.Allows(b.Id)).Select(b => _loc.T(b.NameKey)));

        /// <summary>The number a line goes by: a fixed line's own (X1, 24, N7), else its place in the list, as in its name.</summary>
        public string LineNumberOf(int line) => TransitLineAt(line)?.Number ?? (line + 1).ToString();

        /// <summary>The fixed line behind an index of <see cref="Lines"/>, else null.</summary>
        public TransitLine TransitLineAt(int line) => IsScenarioLine(line) ? TransitLines.ById(Lines[line].Scenario) : null;

        // PrepareRoute: false, and said, when the line does not allow the bus
        bool BusFitsLine(int bus, int line)
        {
            var fixedLine = TransitLineAt(line);
            var chosen = DepotCatalog.AllBuses[Mathf.Clamp(bus, 0, DepotCatalog.AllBuses.Count - 1)];
            // a later bus serves only the generated streets the company lets it
            if (fixedLine == null && chosen.Fleet != null && IsScenarioLine(line) && !chosen.Fleet.MayServe(Lines[line].Scenario))
            {
                RouteRefused = string.Format(_loc.T("garage.route_refused"), _loc.T(chosen.NameKey), _loc.T(Lines[line].NameKey));
                Notice = RouteRefused; _noticeFor = RecoveryNoticeSeconds;
                return false;
            }
            if (fixedLine == null || fixedLine.Allows(chosen.Id)) return true;
            RouteRefused = string.Format(_loc.T("transit.bus_not_allowed"), _loc.T(Lines[line].NameKey), AllowedBuses(fixedLine));
            Notice = RouteRefused; _noticeFor = RecoveryNoticeSeconds;
            return false;
        }

        /// <summary>The line to stay on when the bus is changed: a fixed line the new bus may not drive gives way to the first line.</summary>
        public int LineForBus(int bus, int line)
        {
            RouteRefused = "";
            if (BusFitsLine(bus, line)) return line;
            return 0;
        }

        // the night line is driven at night, with its own sight distance
        bool ApplyTransitWeather()
        {
            var line = FixedLine;
            if (line == null || !line.Night) return false;
            Weather.Apply("night"); _levelWeather = true;           // another line puts the usual sky back
            if (line.VisibilityM > 0)
            {
                RenderSettings.fogStartDistance = (float)line.VisibilityM * 0.2f;
                RenderSettings.fogEndDistance = (float)line.VisibilityM;
                Weather.SightM = (float)line.VisibilityM;
            }
            return true;
        }

        float TransitHazard(float otherwise) => FixedLine != null && FixedLine.HazardIntensity >= 0 ? (float)FixedLine.HazardIntensity : otherwise;

        // a fixed line's crowd is its own; null elsewhere
        DemoShift TransitShiftOrNull() => Scenario?.Transit == null ? null
            : TransitShift.Create(Scenario.Transit, ShiftSeed, ArchetypeCards, BusSeatCount, BusCapacity, BusPrioritySeats);

        // ------------------------------------------------------------ the service (host and offline)

        void StartService()
        {
            var plan = Scenario.Transit;
            _serviceShift = Shift;
            _service = new ServiceRun(plan.Line, TransitTimetable.Build(plan.Line, plan.Route));
            Service = null; _serviceClock = 0; _departed = false;
            _doneBefore = new bool[Shift.StopCount]; _dockedAt = new double[Shift.StopCount];
            for (int i = 0; i < _doneBefore.Length; i++) { _doneBefore[i] = Shift.Served(i); _dockedAt[i] = -1; }
            _servicePartial = Shift.DoneCount > 0;           // picked up from a checkpoint: what went before was not timed
            _boardingSeq = Shift.Boardings.Seq; _deliveredBefore = Shift.Delivered; _departedAt = 0;
            _lineIncidents = TransitShift.Incidents(plan, ShiftSeed);
            // a resumed shift has already had whatever lies behind the bus
            for (int i = _lineIncidents.Count - 1; i >= 0; i--) if (_lineIncidents[i].AtM <= BusDistance) _lineIncidents.RemoveAt(i);
        }

        // FixedUpdate of the host, after the shift's own step
        void TickTransit(float dt, float speed)
        {
            if (Scenario?.Transit == null || Shift == null) return;
            if (_serviceShift != Shift) StartService();
            if (Service != null) return;
            _departed |= speed > DepartedMps;
            if (_departed) _serviceClock += dt;
            _service.Drive(speed, BusDistance, dt);

            int docked = Shift.DockedStop;
            if (docked >= 0 && docked < _doneBefore.Length && !_doneBefore[docked])
            {
                if (_dockedAt[docked] < 0) _dockedAt[docked] = _serviceClock;
                if (Shift.Served(docked)) _service.Arrive(docked, _dockedAt[docked]);
            }
            for (int i = 0; i < _doneBefore.Length; i++) _doneBefore[i] = Shift.Served(i);
            if (!_servicePartial) Shift.LatenessSec = (float)_service.LatenessNow(_serviceClock);

            int boarded = 0;
            foreach (var move in Shift.Boardings.Since(_boardingSeq)) if (move.To == Berth.Aboard) boarded++;
            _boardingSeq = Shift.Boardings.Seq;
            _service.Passengers(boarded, Shift.Delivered - _deliveredBefore);
            _deliveredBefore = Shift.Delivered;

            StepLineIncidents();
            if (Shift.Finished) FinishService();
        }

        void StepLineIncidents()
        {
            if (_lineIncidents == null || _lineIncidents.Count == 0 || View.BusDistance < _lineIncidents[0].AtM) return;
            var next = _lineIncidents[0];
            foreach (var a in Shift.Sim.Agents)
            {
                if (a.State == PassengerState.Alighted || a.State == PassengerState.Boarding) continue;
                // refused while another one is going on: it waits
                if (StartNightIncident(next.Kind, next.Scenario, a.Id)) _lineIncidents.RemoveAt(0);
                return;
            }
        }

        void FinishService()
        {
            Service = _service.Finish(_serviceClock);
            if (_lineIncidents != null) _lineIncidents.Clear();
            var text = string.Join("\n", ReportLines(Service));
            ShiftHud.Extra = ShiftHud.Extra.Length > 0 ? ShiftHud.Extra + "\n" + text : text;
        }

        // ------------------------------------------------------------ words

        static string Signed(double sec) => (sec < -0.5 ? "-" : "+") + Clock((float)Math.Abs(Math.Round(sec)));

        /// <summary>The service report as the lines of the results.</summary>
        public List<string> ReportLines(ServiceReport r)
        {
            var lines = new List<string>();
            var line = TransitLines.ById(r.LineId);
            if (_servicePartial) { lines.Add(_loc.T("transit.report.resumed")); return lines; }
            lines.Add(string.Format(_loc.T(r.Completed ? "transit.report.completed" : "transit.report.incomplete"), line.Number, r.Stars));
            lines.Add(string.Format(_loc.T("transit.report.stops"), r.OnTime, r.Stops, r.Early, r.Late, r.Missed));
            lines.Add(string.Format(_loc.T("transit.report.delay"), Signed(r.MeanDelaySec), Signed(r.WorstDelaySec), Clock((float)r.DurationSec)));
            lines.Add(string.Format(_loc.T("transit.report.passengers"), r.Boarded, r.Alighted));
            lines.Add(string.Format(_loc.T("transit.report.drive"), (r.DistanceM / 1000).ToString("0.0"),
                Mathf.RoundToInt((float)r.AverageKph), Mathf.RoundToInt((float)r.TopKph), r.HarshBrakes));
            foreach (var o in r.Objectives) lines.Add((o.Met ? "\u221a " : "\u00d7 ") + ObjectiveText(o.Objective));
            return lines;
        }

        /// <summary>One objective of a line in words.</summary>
        public string ObjectiveText(in ServiceObjective o) =>
            string.Format(_loc.T(o.Key), Math.Round(o.Kind == ObjectiveKind.OnTimeShare ? o.Target * 100 : o.Target));

        /// <summary>The line being driven in one row: number, destination, the next stop and when it is due; else empty.</summary>
        public string TransitStrip()
        {
            var plan = Scenario?.Transit;
            if (plan == null) return "";
            var line = plan.Line;
            int next = View.NextStop;
            string head = string.Format(_loc.T("transit.hud.line"), line.Number, _loc.T(line.DestinationKey));
            if (next < 0 || next >= plan.Route.Stops.Count) return head;
            var table = _service != null && !Replica ? _service.Timetable : TransitTimetable.Build(line, plan.Route);
            double due = table.ArriveSec[next];
            string text = head + "  \u00b7  " + string.Format(_loc.T("transit.hud.next"), next + 1, plan.Route.Stops.Count, plan.Route.Stops[next].Name, Clock((float)due));
            // a client has no departure clock: it is told the due times only
            if (Replica || !_departed || _servicePartial) return text;
            double late = _serviceClock - due;
            return text + "\n" + string.Format(_loc.T(late > line.LateAfterSec ? "transit.hud.late" : "transit.hud.clock"), Clock((float)_serviceClock), Signed(late));
        }
    }
}
