using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;
using TerribleTransit.Game;
using TerribleTransit.Passengers;
using TerribleTransit.Sim;
using TerribleTransit.Stations;

namespace TerribleTransit.Levels.Simulation
{
    /// <summary>How one simulated attempt ended.</summary>
    public struct AttemptResult
    {
        public bool Passed; public LevelFailReason Reason; public float ElapsedSec; public int Angry, Missed;
        /// <summary>What the finished shift is judged on for stars (Progression), summed over the legs; Stars is 0 for a failed attempt.</summary>
        public int Delivered, Stars; public float Quality;
        public int IncidentsSettled, IncidentsIgnored;
    }

    /// <summary>
    /// One attempt at one level on a one-dimensional bus. The rules (<see cref="LevelRules"/>, <see cref="LevelRun"/>), stops, passengers,
    /// boarding, stations, road events (the network-shift kind), incidents on board and bus wear are the game's own code; the driving, the walking and the
    /// players are stand-ins (<see cref="SkillModel"/>). Not modelled: curves, traffic, weather grip, loose bags in the aisle, walking
    /// between stations (apart from the time it takes to reach an incident; the way back is free), the solo event director. Stops are spread evenly along a route. The results are model output, not measurements.
    /// </summary>
    public static class CampaignSim
    {
        const float Dt = 0.1f, FirstStopM = 40f, EndMarginM = 5f, CreepMps = 4f;

        sealed class Bus : IBusState
        {
            public Float3 Position => default; public Float3 Velocity => default; public Float3 LocalVelocity => default; public Float3 LocalAcceleration { get; set; }
            public float YawDegrees => 0f; public float SpeedKph { get; set; } public BusType Type => BusType.CityBus; public string HandlingProfileId => "city";
            public uint Tick => 0; public int RouteChunk => 0; public float RouteT => 0f;
        }

        /// <summary>Counts down once a condition holds; true when the person has got round to it.</summary>
        struct Delay
        {
            float _t;
            public bool Ready(bool wanted, float seconds) { if (!wanted) { _t = 0f; return false; } if ((_t += Dt) < seconds) return false; _t = 0f; return true; }
        }

        public static AttemptResult Run(int level, int crew, Cohort cohort, int attempt) => Run(LevelRules.For(level, crew), cohort, attempt);

        /// <summary>The same attempt in another bus: the level's numbers come from <see cref="LevelRules.For(int, int, BusLoad, System.Collections.Generic.IReadOnlyList{LegFacts})"/>, the passengers meet that bus's seats.</summary>
        public static AttemptResult Run(int level, int crew, Cohort cohort, int attempt, BusLoad load) => Run(LevelRules.For(level, crew, load), cohort, attempt, load);

        public static AttemptResult Run(LevelRules rules, Cohort cohort, int attempt) => Run(rules, cohort, attempt, BusLoad.City);

        public static AttemptResult Run(LevelRules rules, Cohort cohort, int attempt, BusLoad load)
        {
            int level = rules.Spec.Number, crew = rules.Crew;
            var skill = SkillModel.For(cohort);
            var run = new LevelRun(rules);
            // the game's level seed (DemoGameLevels.LevelSeed); the crew's own luck is a separate stream
            ulong seed = 1UL + (ulong)level * 104729UL + (ulong)attempt * 7919UL;
            var luck = new DeterministicRng(seed ^ ((ulong)crew << 40) ^ ((ulong)cohort << 48) ^ 0xC0FFEEUL);
            float form = 1f + SkillModel.FormSpread * (2f * luck.NextFloat() - 1f);        // above 1 = a worse evening
            var manned = Stations(crew, skill, luck);
            var faults = rules.PlanBreakdowns(seed);
            var faultsDone = new bool[faults.Count];
            var stats = new ShiftStats();
            var incidents = new int[2];                                                     // settled, ignored
            while (run.Status == LevelStatus.Running) DriveLeg(run, skill, form, manned, luck, seed + (ulong)run.Leg * 31UL, faults, faultsDone, load, ref stats, incidents);
            bool passed = run.Status == LevelStatus.Passed;
            return new AttemptResult
            {
                Passed = passed, Reason = run.Reason, ElapsedSec = run.ElapsedSec, Angry = run.Angry, Missed = run.MissedStops,
                IncidentsSettled = incidents[0], IncidentsIgnored = incidents[1],
                Delivered = stats.Delivered, Quality = Progression.Quality(stats), Stars = passed ? Progression.Stars(stats) : 0
            };
        }

        static bool Riding(DemoShift shift, int passengerId)
        {
            var agents = shift.Sim.Agents;
            for (int i = 0; i < agents.Count; i++) if (agents[i].Id == passengerId) return agents[i].State != PassengerState.Alighted;
            return false;
        }

        /// <summary>
        /// The crew apart from the driver as people who can be sent to an incident: one each, the role that is quickest at it
        /// first. While sent, that person does not do their station's work.
        /// </summary>
        sealed class Attendants
        {
            struct Hand { public StationId Station; public int Target; public float Walk; }
            readonly Hand[] _hands;

            public Attendants(HashSet<StationId> manned)
            {
                var list = new List<Hand>();
                foreach (var station in SkillModel.StationOrder) if (manned.Contains(station)) list.Add(new Hand { Station = station, Target = -1 });
                _hands = list.ToArray();
            }

            public bool Away(StationId station) { foreach (var h in _hands) if (h.Station == station) return h.Target >= 0; return false; }

            public void Step(IncidentBoard board, float walkSeconds, List<IncidentNews> news)
            {
                for (int i = 0; i < _hands.Length; i++) if (_hands[i].Target >= 0 && !Open(board, _hands[i].Target)) _hands[i].Target = -1;
                foreach (var incident in board.Open)
                {
                    if (Sent(incident.PassengerId)) continue;
                    var best = IncidentRules.For(incident.Kind).Best;
                    int pick = -1;
                    for (int i = 0; i < _hands.Length; i++)
                        if (_hands[i].Target < 0 && (pick < 0 || _hands[i].Station == best)) pick = i;
                    if (pick < 0) continue;
                    _hands[pick].Target = incident.PassengerId; _hands[pick].Walk = walkSeconds;
                }
                for (int i = 0; i < _hands.Length; i++)
                {
                    if (_hands[i].Target < 0) continue;
                    if (_hands[i].Walk > 0f) _hands[i].Walk -= Dt;
                    else board.Work(_hands[i].Target, _hands[i].Station, Dt, news);
                }
            }

            bool Sent(int passengerId) { foreach (var h in _hands) if (h.Target == passengerId) return true; return false; }
            static bool Open(IncidentBoard board, int passengerId) { foreach (var i in board.Open) if (i.PassengerId == passengerId) return true; return false; }
        }

        static HashSet<StationId> Stations(int crew, SkillModel skill, DeterministicRng luck)
        {
            var open = new List<StationId>(SkillModel.StationOrder);
            var taken = new HashSet<StationId>();
            for (int i = 1; i < crew && open.Count > 0; i++)            // one of the crew drives
            {
                int k = skill.RandomStations ? Math.Min(open.Count - 1, (int)(luck.NextFloat() * open.Count)) : 0;
                taken.Add(open[k]); open.RemoveAt(k);
            }
            return taken;
        }

        static void DriveLeg(LevelRun run, SkillModel s, float form, HashSet<StationId> manned, DeterministicRng luck, ulong seed,
                             List<PlannedBreakdown> faults, bool[] faultsDone, BusLoad load, ref ShiftStats stats, int[] incidents)
        {
            var rules = run.Rules;
            int legIndex = run.Leg;
            var leg = rules.Legs[legIndex];
            var stops = new float[leg.Stops];
            for (int i = 0; i < stops.Length; i++) stops[i] = FirstStopM + i * (leg.LengthM - FirstStopM - EndMarginM) / Math.Max(1, stops.Length - 1);

            var shift = new DemoShift(stops, seed, true, rules.MinWaiting, rules.MaxWaiting, load.Seats, load.Capacity, load.PrioritySeats) { AutoCools = true };
            bool door = manned.Contains(StationId.DoorOperator), conductor = manned.Contains(StationId.Conductor), mechanic = manned.Contains(StationId.Mechanic),
                 entertainer = manned.Contains(StationId.Entertainer), supervisor = manned.Contains(StationId.Supervisor), roof = manned.Contains(StationId.RoofOperator);
            shift.MechanicManned = mechanic; shift.EntertainerManned = entertainer; shift.SupervisorManned = supervisor; shift.RoofManned = roof;
            shift.NavigatorManned = manned.Contains(StationId.Navigator);
            var events = new ShiftEvents(seed, stops, rules.Spec.HazardIntensity);
            float pothole = -1f;                                        // where a warned pothole the driver slows for is
            events.Warned += e => { if (e.Kind == ShiftEventKind.Pothole && luck.NextFloat() < s.PotholeSlowChance / form) pothole = e.At; };
            var wear = new Breakdowns(shift.Damage, seed, leg.LengthM, false);
            var trouble = new IncidentBoard(seed);
            var hands = new Attendants(manned);
            var aboard = new List<IncidentCandidate>();
            var news = new List<IncidentNews>();
            var bus = new Bus();
            if (entertainer && s.PaEverySec >= 0f) shift.Entertainer.SetMode(EntertainerMode.Radio);

            float d = 0f, v = 0f, wait = s.StartSec * form, idle = 0f, fiddle = 0f, pa = s.PaEverySec * luck.NextFloat();
            var open = new Delay(); var close = new Delay(); var fare = new Delay(); var dispute = new Delay(); var repair = new Delay(); var rule = new Delay(); var strap = new Delay();
            int aim = -1; bool overshoot = false, jamming = false, wasDocked = false; float shortBy = 0f, creepWait = 0f;

            while (run.Status == LevelStatus.Running && run.Leg == legIndex)
            {
                var m = shift.Mechanic;
                float progress = d / leg.LengthM;
                for (int i = 0; i < faults.Count; i++)
                {
                    if (faultsDone[i] || faults[i].Leg != legIndex || progress < faults[i].At01) continue;
                    faultsDone[i] = true;
                    m.Fault(faults[i].Kind == BreakdownKind.Fuse ? MechanicFault.Fuse : faults[i].Kind == BreakdownKind.Tyre ? MechanicFault.Tyre : MechanicFault.Overheat);
                }

                // ---- the driver
                int next = shift.NextStop;
                if (next != aim)
                {
                    aim = next;
                    overshoot = next >= 0 && next < stops.Length - 1 && luck.NextFloat() < s.OvershootChance * form;
                    shortBy = luck.NextFloat() < s.StopShortChance * form ? DemoShift.DockDistanceM + 3f + 10f * luck.NextFloat() : 0f;
                    creepWait = 2f * form;
                }
                float target = 0f, cruise = s.CruiseMps * (1f - 0.5f * (form - 1f));
                if (next >= 0)
                {
                    float ahead = stops[next] - d - 2f - shortBy;
                    target = overshoot ? cruise : ahead > 0f ? Math.Min(cruise, (float)Math.Sqrt(2f * s.BrakeMps2 * ahead) + 0.6f) : 0f;
                    // stopped short of the stop: notice it, then creep up
                    if (shortBy > 0f && ahead <= 0f && v <= DemoShift.DockSpeedMps && (creepWait -= Dt) <= 0f) shortBy = 0f;
                    if (pothole >= d) target = Math.Min(target, Math.Max(s.PotholeMps, (float)Math.Sqrt(2f * s.BrakeMps2 * Math.Max(0f, pothole - d - 1f))));
                }
                // a failed door is repaired standing still, so the driver waits for it
                if (mechanic && shift.Damage.IsFailed(BusSystem.Door) && shift.DockedStop >= 0) target = 0f;
                if (wait > 0f) { wait -= Dt; target = 0f; }
                float power = m.CombinedPowerFactor(shift.Damage);
                target *= power;
                bool held = shift.Door.State != DoorState.Closed;
                float prev = v, brake = Math.Min(s.BrakeMps2, 5f * shift.Damage.Modifiers.BrakeFactor);
                if (held) target = 0f;
                v = target > v ? Math.Min(target, v + s.AccelMps2 * Dt) : Math.Max(target, v - brake * Dt);
                d += v * Dt;
                float accel = (v - prev) / Dt;
                bus.LocalAcceleration = new Float3(0f, 0f, accel); bus.SpeedKph = v * 3.6f;
                shift.Throttle01 = target / DriverLogic.MaxSpeedMps;

                // ---- the door
                if (door && !hands.Away(StationId.DoorOperator))
                {
                    bool here = shift.DockedStop >= 0 && !shift.Served(shift.DockedStop);
                    if (here && !wasDocked) jamming = luck.NextFloat() < s.DoorJamChance * form;
                    wasDocked = shift.DockedStop >= 0;
                    bool wantOpen = shift.DockedStop >= 0 && (!shift.Served(shift.DockedStop) || shift.Boarding);
                    var state = shift.Door.State;
                    if (open.Ready(wantOpen && state == DoorState.Closed, s.DoorSec * form)) shift.DoorAction(v);
                    if (jamming && state == DoorState.Open && shift.Boarding) { jamming = false; shift.DoorAction(v); }          // closed on somebody
                    else if (close.Ready(!wantOpen && state == DoorState.Open, s.DoorSec * form)) shift.DoorAction(v);
                }

                // ---- conductor, supervisor, roof
                if (conductor && !hands.Away(StationId.Conductor))
                {
                    bool arguing = shift.OpenDispute >= 0;
                    if (arguing) { if (dispute.Ready(true, s.DisputeSec * form)) shift.ConductorAction(); }
                    else if (fare.Ready(shift.Conductor.Next() != null, s.FareSec * form)) shift.ConductorAction();
                }
                if (supervisor && !hands.Away(StationId.Supervisor) && rule.Ready(shift.Complaints.Count > 0, s.RuleSec * form))
                {
                    bool genuine = shift.Complaints[0].Genuine;
                    shift.Rule(luck.NextFloat() < s.RuleCorrect ? genuine : !genuine);
                }
                if (roof && !hands.Away(StationId.RoofOperator) && strap.Ready(shift.Unstrapped > 0, s.StrapSec * form)) shift.StrapLuggage();

                // ---- mechanic
                if (mechanic && !hands.Away(StationId.Mechanic))
                {
                    bool damaged = shift.Damage.AnyFailed && v <= BusDamage.RepairMaxSpeedMps;
                    bool wanted = m.FuseBlown || damaged || m.Heat > DemoShift.CoolAbove || (v <= DemoShift.DockSpeedMps && (m.TyreFlat || m.OutOfFuel || m.TyreHealth < DemoShift.ServiceBelow || m.Fuel < DemoShift.ServiceBelow));
                    if (repair.Ready(wanted, s.RepairSec * form)) shift.MechanicAction(v);
                }

                // ---- entertainer
                if (entertainer && !hands.Away(StationId.Entertainer))
                {
                    if (s.FiddleSec > 0f && (fiddle += Dt) >= s.FiddleSec) { fiddle = 0f; shift.EntertainerAction(); }
                    if (s.PaEverySec > 0f && (pa += Dt) >= s.PaEverySec * form) { pa = 0f; shift.PaAction(); }
                    else if (s.FiddleSec <= 0f && shift.Entertainer.Mode == EntertainerMode.Off) shift.Entertainer.SetMode(EntertainerMode.Radio);
                }

                // ---- the world
                shift.Tick(Dt, d, v, bus, door, conductor);
                events.Tick(d, v, shift, shift.NavigatorManned);
                if (pothole >= 0f && d > pothole) pothole = -1f;
                bool scraping = v > 1f && luck.NextFloat() < s.ScrapesPerKm * form * v * Dt / 1000f;
                wear.Tick(Dt, d, accel, scraping, luck.NextFloat() < 0.5f ? -1 : 1, shift.Door.State);
                shift.Damage.EngineStress(Dt, m.Overheating, false);

                // ---- trouble on board: the same board, patience and consequences as the host runs
                news.Clear();
                foreach (var i in trouble.Open)
                    if (!Riding(shift, i.PassengerId)) { trouble.Gone(i.PassengerId, news); break; }     // one a tick is enough
                shift.FillIncidentCandidates(aboard);
                trouble.Plan(Dt, rules.Spec.HazardIntensity, aboard);
                hands.Step(trouble, s.IncidentSec * form, news);
                trouble.Step(Dt, news);
                foreach (var n in news)
                {
                    shift.ApplyIncident(n);
                    if (n.Outcome == IncidentOutcome.Settled) incidents[0]++;
                }

                bool done = shift.Finished;
                run.Step(new LevelInput
                {
                    Dt = Dt, BusHealth01 = 1f, BrokenDown = m.FuseBlown || m.TyreFlat || m.OutOfFuel || m.Overheating, LegProgress01 = d / leg.LengthM,
                    LegCompleted = done, LegAngryLeavers = shift.LeftAngry + (done ? shift.Aboard : 0), LegMissedStops = shift.Missed
                });
                // a bus that cannot move and nobody repairs would sit until the clock runs out: the clock is the judge
                idle = v > 0.01f ? 0f : idle + Dt;
                if (idle > rules.TimeLimitSec + 1f) throw new InvalidOperationException("the simulated bus stood for the whole level");
            }
            // what the game's Stats() reports for the leg: whoever is still aboard did not get where they were going
            stats.Stops += shift.StopCount; stats.Missed += shift.Missed; stats.Delivered += shift.Delivered;
            stats.LeftAngry += shift.LeftAngry + shift.Aboard;
            incidents[1] += shift.IncidentsIgnored;
            stats.Mistakes += shift.DisputesLost + shift.Roof.Lost + shift.Supervisor.Overruled + shift.IncidentsIgnored;
        }
    }
}
