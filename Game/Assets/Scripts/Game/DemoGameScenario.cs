using System;
using System.Collections.Generic;
using System.Linq;
using TerribleTransit.CityGen;
using TerribleTransit.Contracts;
using TerribleTransit.Crew;
using TerribleTransit.Levels;
using TerribleTransit.Localization;
using TerribleTransit.Sim;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// The generated lines (DR-0029): a route planned over the city's road graph for the chosen bus, from a seed the host picks.
    /// Host and client plan it themselves from the same city, bus, scenario and seed, and compare the hashes. Free driving only:
    /// the stops are served in order, and the navigator shows the way without ever changing the route.
    /// </summary>
    public sealed partial class DemoGame
    {
        /// <summary>The round lengths shown for the generated lines, in the order of <see cref="RoadScenarios.All"/>.</summary>
        static readonly float[] ScenarioAboutM = { 4500f, 5500f, 6500f };

        /// <summary>A generated line as planned for one bus and seed.</summary>
        public sealed class ScenarioRun
        {
            public PlannedRoute Planned;
            public List<RoadScenarioDrive.ScenarioStop> Stops;
            public RoadPlanner Planner;
            public string GraphHash;
            /// <summary>A fixed line's plan; null on a generated scenario.</summary>
            public TransitPlan Transit;
        }

        /// <summary>The generated route being driven, or null on every other line.</summary>
        public ScenarioRun Scenario { get; private set; }
        public bool OnScenario => Scenario != null;
        /// <summary>The seed of the generated route. A new one for a new shift; a restart keeps it.</summary>
        public int RouteSeed { get; private set; } = 1;
        /// <summary>Tests set the seed every new shift gets.</summary>
        public int? FixedRouteSeed { get; set; }
        /// <summary>Why the last pick of a line was refused, or empty.</summary>
        public string RouteRefused { get; private set; } = "";
        /// <summary>The navigator of the route being driven.</summary>
        public RouteGuide Guide { get; private set; }

        // the city of the downtown road, which generated lines are planned over; kept because other lines rebuild the street
        CityPlan _basePlan; IReadOnlyList<StopSite> _baseSites; IReadOnlyList<DetailSpec> _baseDetails;
        RoadGraph _graph; RoamWorld _fitWorld;
        readonly Dictionary<int, RoadPlanner> _planners = new Dictionary<int, RoadPlanner>();
        readonly Dictionary<(int Bus, int Line, int Seed), ScenarioRun> _runs = new Dictionary<(int, int, int), ScenarioRun>();
        Float3[] _roamSpots;

        public bool IsScenarioLine(int line) => Lines != null && line >= 0 && line < Lines.Count && Lines[line].Scenario != null;

        // after BuildLines: appended after every other line, their indices go over the wire. Only a built city has a road graph
        void AddScenarioLines(List<DepotRoute> lines)
        {
            if (TownPrefabs == null || TownPrefabs.Length == 0) return;
            for (int i = 0; i < RoadScenarios.All.Count; i++)
            {
                var scenario = RoadScenarios.All[i];
                lines.Add(DepotCatalog.Generated(scenario.Id, scenario.Calls.Count, ScenarioAboutM[i % ScenarioAboutM.Length]));
            }
            AddTransitLines(lines);
        }

        // after a street is built
        void KeepBaseCity()
        {
            if (_city == null || _road != 0) return;
            _basePlan = _city.Plan; _baseSites = _city.Sites; _baseDetails = _city.Details;
        }

        List<(float X, float Z)> BaseRoadLine() =>
            CityWorld.RouteLine(new TerribleTransit.Routes.RouteSource("roam", _roads[0])).Select(p => ((float)p.X, (float)p.Z)).ToList();

        // the bus's cabin, and the half width it drives with: the same numbers EnableFreeRoam gets for it
        (float HalfLength, float HalfWidth) SizeOf(int bus)
        {
            var body = BodyOfBus(bus);
            var layout = CrewLayoutJson.Parse((body != null ? body.Layout : BusLayoutData).text);
            return (layout.halfLength, body != null ? RoadScenarioDrive.BodyHalfWidth(layout.halfWidth) : BusHalfWidthM);
        }

        /// <summary>The generated route of a line for a bus and seed, or null when no route of it fits that bus.</summary>
        public ScenarioRun PlanRun(int bus, int line, int seed)
        {
            if (!IsScenarioLine(line) || _basePlan == null) return null;
            bus = Mathf.Clamp(bus, 0, DepotCatalog.AllBuses.Count - 1);
            if (_runs.TryGetValue((bus, line, seed), out var known)) return known;
            if (_graph == null)
            {
                _graph = RoadGraph.Build(_basePlan.Roads);
                _fitWorld = FreeRoamCity.Build(_basePlan, BaseRoadLine(), stops: _baseSites, details: _baseDetails);
            }
            var fixedLine = TransitLines.ById(Lines[line].Scenario);
            if (fixedLine != null) return _runs[(bus, line, seed)] = PlanTransit(fixedLine, bus);
            var size = SizeOf(bus);
            if (!_planners.TryGetValue(bus, out var planner))
                _planners[bus] = planner = RoadScenarioDrive.Planner(_basePlan, _graph, _fitWorld, DepotCatalog.AllBuses[bus].Handling, size.HalfLength, size.HalfWidth);
            var planned = RoadScenarioDrive.PlanFitting(planner, RoadScenarios.All.First(s => s.Id == Lines[line].Scenario), seed);
            var run = planned == null ? null : new ScenarioRun
            {
                Planned = planned, Planner = planner, GraphHash = _graph.Hash,
                Stops = RoadScenarioDrive.Stops(_graph, planned, _fitWorld, size.HalfLength, size.HalfWidth,
                    DepotCatalog.AllBuses[bus].Handling.RearAxleM)
            };
            _runs[(bus, line, seed)] = run;
            return run;
        }

        int NewRouteSeed() => FixedRouteSeed ?? (Guid.NewGuid().GetHashCode() & int.MaxValue) | 1;

        string NoFit(int line) => string.Format(_loc.T("nav.no_fit"), _loc.T(Lines[line].NameKey));

        /// <summary>A new shift on a line: picks the route seed. False, with <see cref="RouteRefused"/> said, when no route fits the bus.</summary>
        public bool PrepareRoute(int bus, int line)
        {
            RouteRefused = "";
            if (!IsScenarioLine(line)) return true;
            if (!BusFitsLine(bus, line)) return false;
            int seed = NewRouteSeed();
            if (PlanRun(bus, line, seed) != null) { RouteSeed = seed; return true; }
            RouteRefused = NoFit(line);
            Notice = RouteRefused; _noticeFor = RecoveryNoticeSeconds;
            return false;
        }

        /// <summary>The host's last word before a shift is sent: the route seed of a generated line, and no night on one.</summary>
        public bool SealRoute(ref ShiftStartParams p)
        {
            if (!IsScenarioLine(p.RouteIndex) || p.Stage >= 1 && p.Stage <= LevelTable.Count) return true;
            if (p.Stage == NightStage) p.Stage = 0;
            if (_resume != null) return true;                    // the checkpoint's seed, already in p
            if (!PrepareRoute(DepotCatalog.BusIndexOfWire(p.Bus), p.RouteIndex)) return false;
            p.ShiftSeed = RouteSeed;
            return true;
        }

        // ApplySelection on a generated line: its route, stops and profile. False when it cannot be planned for this bus
        bool UseScenario(int line)
        {
            var run = PlanRun(ShiftBus, line, RouteSeed);
            if (run == null)
            {
                Debug.LogWarning("No route of " + Lines[line].Id + " fits bus " + DepotCatalog.AllBuses[ShiftBus].Id + " from seed " + RouteSeed);
                RouteRefused = NoFit(line);
                // a client that cannot plan what the host planned has a different game
                if (Net != null && Net.Session != null && !Net.Session.IsHost) Net.Fail(_loc.T("nav.mismatch"));
                return false;
            }
            Scenario = run;
            _route = RoadScenarioDrive.Source(run.Planned);
            FindStops();
            _profile = DepotCatalog.AllBuses[ShiftBus].Handling;
            return true;
        }

        void DropScenario() { Scenario = null; Guide = null; }

        // NewRoam: the stops' furniture on every screen
        void BuildScenarioStops()
        {
            Guide = null;
            if (!OnScenario || _city == null) return;
            Guide = new RouteGuide(Scenario.Planner, Scenario.Planned);
            var bench = TownPrefabs.FirstOrDefault(p => p != null && p.name == "Street_Bench");
            ScenarioStops.Build(_world.transform, Scenario.Stops, BusStopPrefab, bench, RoadMaterial);
        }

        // where a rider waits at a generated line's stop: on the pavement beside it, facing the road
        Pose ScenarioWaitingSpot(int stop, int place)
        {
            var at = Scenario.Stops[Mathf.Clamp(stop, 0, Scenario.Stops.Count - 1)].Site;
            var turn = Quaternion.Euler(0f, (float)at.Yaw, 0f);
            var spot = new Vector3((float)at.At.X, 0.15f, (float)at.At.Z) + turn * new Vector3(4.3f, 0f, 3f - place * 0.8f);
            if (Ground != null) spot.y = Ground.Height(spot.x, spot.z);
            return new Pose(spot, turn * Quaternion.Euler(0f, -90f, 0f));
        }

        // every physics step of the host: how far ahead the bus may rejoin its route
        void TickScenario(BusRouteFollower bus)
        {
            if (!OnScenario) return;
            int next = Shift.NextStop;
            bus.RejoinLimitM = next < 0 ? float.MaxValue : Shift.StopDistance(Mathf.Min(next + 1, Shift.StopCount - 1));
        }

        // every frame the navigation HUD is shown
        void UpdateGuide()
        {
            if (Guide == null || RoamHud == null || BusVisual == null) return;
            var at = BusVisual.position; var ahead = BusVisual.forward;
            Guide.Update(new P2(at.x, at.z), new P2(ahead.x, ahead.z).Normalized, View.BusDistance, Time.unscaledTime);
            RoamHud.Say(Guide.Off ? _loc.T("nav.off") : null, TurnWords(),
                Guide.Off && Guide.WayBack != null ? new Vector3((float)Guide.Toward.X, 0f, (float)Guide.Toward.Z) : (Vector3?)null);
            RoamHud.Lost = Guide.Off || Guide.Against;
            RoamHud.ShowWayBack(Guide.WayBack?.Line, Guide.WayBackVersion);
        }

        /// <summary>What the navigator says now, or null.</summary>
        public string TurnWords()
        {
            if (Guide == null) return null;
            if (Guide.Against) return _loc.T("nav.wrong_way");
            if (Guide.Next == null) return null;
            string what = _loc.T(TurnGuide.Key(Guide.Next.Value));
            return Guide.Metres == 0 ? string.Format(_loc.T("nav.now"), what) : string.Format(_loc.T("nav.in"), what, Guide.Metres);
        }

        /// <summary>A turn is said on the navigator's station from this far.</summary>
        const int StationTurnM = 200;
    }
}
