using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;
using TerribleTransit.Contracts.Reference;
using TerribleTransit.Events;
using TerribleTransit.Game;
using TerribleTransit.Levels;
using TerribleTransit.Sim;
using TerribleTransit.Stations;

namespace TerribleTransit.Recovery.EditModeTests
{
    /// <summary>
    /// One whole shift on the real logic (DemoShift, DrivingController, events, wear, LevelRun), stepped in the order of
    /// DemoGame.FixedUpdate. The crew is a set of seats; a seat is empty (Clunky Auto), worked, or manned by somebody idle.
    /// </summary>
    sealed class ShiftRig
    {
        public const float Dt = 0.1f, SpeedLimit = 13.9f;
        public readonly DemoShift Shift;
        public readonly DrivingController Drive;
        public readonly TransitEventDirector Director = new TransitEventDirector();
        public readonly EventRunner Runner;
        public readonly Breakdowns Wear;
        public readonly ShiftEvents Road;
        public readonly LevelRun Level;
        public readonly RecoveryWatchdog Watchdog;
        public readonly List<RecoveryOrder> Orders = new List<RecoveryOrder>();
        readonly StationShiftWorld _world;
        readonly float[] _stops;
        readonly float _routeM;
        float _progress;
        readonly List<PlannedBreakdown> _faults = new List<PlannedBreakdown>();

        /// <summary>The length of the next step; the game's is fixed, the J06 bot varies it.</summary>
        public float StepSec = Dt;
        /// <summary>J06: exactly what the manned driver's controls send, garbage included. Null: the built-in driver.</summary>
        public DriverCommand? Raw;
        /// <summary>Why the watchdog's clock stood this step (free driving only, as DemoGame.StandingByChoice).</summary>
        public bool StandingByChoice { get; private set; }
        public bool Roaming => Drive.Bus.FreeRoaming;

        public readonly bool[] Manned = new bool[8], Idle = new bool[8];
        public bool Parked, Night;
        public float Time, Distance, Steer, MaxEventOverrunSec;

        public bool Ended => Shift.Finished || (Level != null && Level.Status != LevelStatus.Running);
        public float Speed => Drive.Bus.SpeedKph / 3.6f;

        public ShiftRig(float[] stops, float routeM, int seed, bool watchdog = true, bool director = false, int level = 0, LevelRun run = null)
        {
            _stops = stops; _routeM = routeM;
            var route = new StraightRouteSource((int)Math.Ceiling(routeM / RouteConstants.ChunkLengthMeters));
            Drive = new DrivingController(new BusRouteFollower(route), HandlingProfiles.City);
            Shift = run == null ? new DemoShift(stops, (ulong)seed, true) { AutoCools = level > 0 }
                : new DemoShift(stops, (ulong)seed, true, run.Rules.MinWaiting, run.Rules.MaxWaiting) { AutoCools = true };
            Wear = new Breakdowns(Shift.Damage, (ulong)seed, routeM, level == 0 && run == null);
            Road = director ? null : new ShiftEvents((ulong)seed, stops);
            if (level > 0) Level = new LevelRun(LevelRules.For(level, 4));
            if (run != null) { Level = run; foreach (var f in run.Rules.PlanBreakdowns((ulong)seed)) if (f.Leg == run.Leg) _faults.Add(f); }
            Watchdog = watchdog ? new RecoveryWatchdog() : null;
            _world = new StationShiftWorld(Shift.Roof, Shift.Mechanic, Shift.Door, Shift.Conductor, Shift.Entertainer, Shift.Sim,
                id => Manned[(int)id], (n, rng) => Shift.AddCrowdAt(Shift.NextStop, n, rng));
            var specs = EventCatalog.All();
            Director.RegisterDefinitions(EventCatalog.Definitions(specs));
            Runner = new EventRunner(Director, specs, _world);
            if (director) Director.BeginShift(new ShiftParams { ShiftSeed = seed, ChaosDial = 1f, PlayerCount = 4, Stage = 4 });
        }

        public void Seat(StationId s, bool idle = false) { Manned[(int)s] = true; Idle[(int)s] = idle; }
        /// <summary>As DemoGame.Claim: a driver who gets up from a standing bus leaves it parked.</summary>
        public void Leave(StationId s) { if (s == StationId.Driver && Manned[0]) Parked = Speed < DemoShift.DockSpeedMps; Manned[(int)s] = false; Idle[(int)s] = false; }
        bool Works(StationId s) => Manned[(int)s] && !Idle[(int)s];

        /// <summary>Free driving, as DemoGame.NewRoam: stops become places and the bus leaves the corridor.</summary>
        public void EnableRoam(RoamWorld world)
        {
            Drive.Bus.EnableFreeRoam(world, 6f, 1.275f);
            var spots = new Float3[_stops.Length];
            for (int i = 0; i < spots.Length; i++) spots[i] = new Float3(0f, 0f, _stops[i]);     // the test road runs straight up z
            Shift.StopSpots = spots;
        }

        // DemoGame.TickRoam: what the autopilot passes, and how far along the line the shift is
        void TickRoam()
        {
            if (!Roaming) return;
            var bus = Drive.Bus;
            Shift.AutoAtM = Drive.PlayerSteering || !bus.OnRoad ? float.NaN : bus.RouteDistanceM;
            if (bus.OnRoad) _progress = Math.Max(_progress, bus.RouteDistanceM);
            if (Shift.DockedStop >= 0 && Shift.Served(Shift.DockedStop)) _progress = Math.Max(_progress, Shift.StopDistance(Shift.DockedStop));
            Distance = _progress;
        }

        public void Step()
        {
            float Dt = StepSec;
            Time += Dt;
            Operate();
            var bus = Drive.Bus;
            for (int i = 0; i < 8; i++) Shift.SetCrew((StationId)i, Manned[i] ? new PlayerId((ulong)i + 1) : PlayerId.None);
            Shift.MechanicManned = Manned[(int)StationId.Mechanic]; Shift.EntertainerManned = Manned[(int)StationId.Entertainer];
            Shift.RoofManned = Manned[(int)StationId.RoofOperator]; Shift.SupervisorManned = Manned[(int)StationId.Supervisor];
            Shift.NavigatorManned = Manned[(int)StationId.Navigator];
            Shift.Throttle01 = Drive.LastOutput.TargetSpeedMps / DriverLogic.MaxSpeedMps;
            TickRoam();
            Shift.Tick(Dt, Distance, Speed, bus, Manned[(int)StationId.DoorOperator], Manned[(int)StationId.Conductor]);

            bool hold = Parked || Shift.Door.State != DoorState.Closed;
            Road?.Tick(Distance, Speed, Shift, Manned[(int)StationId.Navigator]);
            // on road-event shifts the director never starts anything, but events the monkey forces still play
            _world.SpeedMps = Speed; _world.BusDistanceM = Distance;
            Runner.Tick(Dt);
            foreach (var e in Runner.Running) MaxEventOverrunSec = Math.Max(MaxEventOverrunSec, e.Age - e.Window);
            Wear.Tick(Dt, Distance, bus.LocalAcceleration.Z, bus.EdgeContact, bus.LateralOffsetM < 0f ? -1 : 1, Shift.Door.State);
            Shift.Mechanic.FeedDamage(Shift.Damage, Dt, Drive.Drive);
            Drive.Power = Shift.Mechanic.CombinedPowerFactor(Shift.Damage);
            bus.MaxBrakeMps2 = Drive.Profile.MaxBrakeMps2 * Shift.Damage.Modifiers.BrakeFactor;
            Drive.SteerBias = Shift.Damage.Modifiers.SteeringBias;

            if (hold) Drive.Tick(Dt, default, 0f, StationRules.ClunkyAutoEfficiency);
            else Drive.Tick(Dt, DriverCommandNow(), SpeedLimit, Manned[0] ? StationRules.ManualEfficiency : StationRules.ClunkyAutoEfficiency);
            if (!Roaming) Distance = (bus.RouteChunk + bus.RouteT) * RouteConstants.ChunkLengthMeters;
            float progress = Math.Max(0f, Math.Min(1f, Distance / _routeM));
            for (int i = _faults.Count - 1; i >= 0; i--)        // DemoGame.StepLevel: the level's planned breakdowns
            {
                if (progress < _faults[i].At01) continue;
                Shift.Mechanic.Fault(_faults[i].Kind == BreakdownKind.Fuse ? MechanicFault.Fuse : _faults[i].Kind == BreakdownKind.Tyre ? MechanicFault.Tyre : MechanicFault.Overheat);
                _faults.RemoveAt(i);
            }

            Level?.Step(new LevelInput
            {
                Dt = Dt, BusHealth01 = 1f, LegCompleted = Shift.Finished,
                BrokenDown = Shift.Mechanic.FuseBlown || Shift.Mechanic.TyreFlat || Shift.Mechanic.OutOfFuel || Shift.Mechanic.Overheating,
                LegProgress01 = progress, LegAngryLeavers = Shift.LeftAngry + (Shift.Finished ? Shift.Aboard : 0), LegMissedStops = Shift.Missed
            });
            Recover();
        }

        DriverCommand DriverCommandNow()
        {
            if (!Manned[0]) return default;
            if (Raw.HasValue) return Raw.Value;
            var input = default(DriverInput);
            if (!Idle[0])
            {
                // a working driver: up to 10 m/s, brakes into the next stop
                int next = Shift.NextStop; float to = next < 0 ? 1000f : _stops[next] - Distance;
                float want = Math.Min(10f, Math.Max(to > 1f ? 1f : 0f, to * 0.3f));
                input.Throttle = want / DriverLogic.MaxSpeedMps; input.Brake = want <= 0f ? 1f : 0f; input.Steer = Steer;
            }
            return new DriverCommand { Input = input, Valid = true };
        }

        void Operate()
        {
            if (Works(StationId.Mechanic)) Shift.MechanicAction(Speed);
            if (Works(StationId.DoorOperator) && Speed < DemoShift.DockSpeedMps)
            {
                bool wanted = Shift.DockedStop >= 0 && (!Shift.Served(Shift.DockedStop) || Shift.Boarding);
                if (wanted && Shift.Door.State == DoorState.Closed) Shift.Door.Open(Speed);
                else if (!wanted && Shift.Door.State == DoorState.Open) Shift.Door.Close();
            }
            if (Works(StationId.Conductor)) Shift.ConductorAction();
            if (Works(StationId.RoofOperator)) Shift.StrapLuggage();
        }

        /// <summary>The caller's half of an order, as the integration has to do it.</summary>
        void Recover()
        {
            StandingByChoice = Drive.StandsByChoice(Manned[0], Shift.Mechanic.FuseBlown || Shift.Mechanic.TyreFlat || Shift.Mechanic.OutOfFuel || Shift.Mechanic.Overheating || Shift.Damage.AnyFailed, Shift.Door);
            if (Watchdog == null || StandingByChoice) return;
            float mood = 0f, tired = 0f; int aboard = Shift.Aboard;
            foreach (var a in Shift.Sim.Agents) if (a.State != Passengers.PassengerState.Alighted) mood += a.Mood;
            for (int i = 0; i < 8; i++) tired = Math.Max(tired, Shift.Fatigue((StationId)i));
            var input = new RecoveryInput
            {
                Dt = StepSec, BusDistanceM = Roaming ? Drive.Bus.OdometerM : Distance, NextStop = Roaming && !Shift.Finished ? Shift.DoneCount : Shift.NextStop, Boarded = aboard + Shift.Delivered + Shift.LeftAngry, Finished = Ended,
                Parked = Parked, DriverManned = Manned[0], Docked = Shift.DockedStop >= 0, Night = Night,
                ActiveEvents = Runner.Running.Count, AverageMood = aboard > 0 ? mood / aboard : 1f, MaxFatigue = tired
            };
            if (!Watchdog.Tick(input, out var order)) return;
            Orders.Add(order);
            if (Director.ShiftActive) Director.ForceRecovery(order.Kind, order.Reason.ToString());
            RecoveryActions.Apply(order, Shift.Mechanic, Shift.Damage, Shift.Door, Shift.Entertainer);
            for (int i = 0; i < 8; i++) if (RecoveryActions.ReleasesStation(order, (StationId)i)) Leave((StationId)i);
            if (order.Step == RecoveryStep.WalkOfShame || order.Step == RecoveryStep.TowAndFine) Parked = false;
            if (order.Reason == RecoveryReason.Fatigue) Shift.RestCallAction();
            // towed home: every stop left counts as missed and the shift is over
            if (order.Step != RecoveryStep.TowToDepot) return;
            Level?.Abandon();        // a tow never passes a level or a contract
            if (Roaming) Shift.EndShift();
            Shift.Tick(StepSec, _stops[_stops.Length - 1] + 10f * DemoShift.DockDistanceM, 0f, null);
        }

        /// <summary>Runs until the shift ends or the clock runs out; true when it ended.</summary>
        public bool Run(float maxSec, Action<ShiftRig> each = null)
        {
            while (!Ended && Time < maxSec) { each?.Invoke(this); Step(); }
            return Ended;
        }
    }
}
