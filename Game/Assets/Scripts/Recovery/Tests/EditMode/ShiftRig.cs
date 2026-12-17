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

        public readonly bool[] Manned = new bool[8], Idle = new bool[8];
        public bool Parked, Night;
        public float Time, Distance, Steer, MaxEventOverrunSec;

        public bool Ended => Shift.Finished || (Level != null && Level.Status != LevelStatus.Running);
        public float Speed => Drive.Bus.SpeedKph / 3.6f;

        public ShiftRig(float[] stops, float routeM, int seed, bool watchdog = true, bool director = false, int level = 0)
        {
            _stops = stops;
            var route = new StraightRouteSource((int)Math.Ceiling(routeM / RouteConstants.ChunkLengthMeters));
            Drive = new DrivingController(new BusRouteFollower(route), HandlingProfiles.City);
            Shift = new DemoShift(stops, (ulong)seed, true) { AutoCools = level > 0 };
            Wear = new Breakdowns(Shift.Damage, (ulong)seed, routeM, level == 0);
            Road = director ? null : new ShiftEvents((ulong)seed, stops);
            if (level > 0) Level = new LevelRun(LevelRules.For(level, 4));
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

        public void Step()
        {
            Time += Dt;
            Operate();
            var bus = Drive.Bus;
            for (int i = 0; i < 8; i++) Shift.SetCrew((StationId)i, Manned[i] ? new PlayerId((ulong)i + 1) : PlayerId.None);
            Shift.MechanicManned = Manned[(int)StationId.Mechanic]; Shift.EntertainerManned = Manned[(int)StationId.Entertainer];
            Shift.RoofManned = Manned[(int)StationId.RoofOperator]; Shift.SupervisorManned = Manned[(int)StationId.Supervisor];
            Shift.NavigatorManned = Manned[(int)StationId.Navigator];
            Shift.Throttle01 = Drive.LastOutput.TargetSpeedMps / DriverLogic.MaxSpeedMps;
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
            Distance = (bus.RouteChunk + bus.RouteT) * RouteConstants.ChunkLengthMeters;

            Level?.Step(new LevelInput
            {
                Dt = Dt, BusHealth01 = 1f, LegCompleted = Shift.Finished,
                BrokenDown = Shift.Mechanic.FuseBlown || Shift.Mechanic.TyreFlat || Shift.Mechanic.OutOfFuel || Shift.Mechanic.Overheating,
                LegAngryLeavers = Shift.LeftAngry, LegMissedStops = Shift.Missed
            });
            Recover();
        }

        DriverCommand DriverCommandNow()
        {
            if (!Manned[0]) return default;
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
            if (Watchdog == null) return;
            float mood = 0f, tired = 0f; int aboard = Shift.Aboard;
            foreach (var a in Shift.Sim.Agents) if (a.State != Passengers.PassengerState.Alighted) mood += a.Mood;
            for (int i = 0; i < 8; i++) tired = Math.Max(tired, Shift.Fatigue((StationId)i));
            var input = new RecoveryInput
            {
                Dt = Dt, BusDistanceM = Distance, NextStop = Shift.NextStop, Boarded = aboard + Shift.Delivered + Shift.LeftAngry, Finished = Ended,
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
            if (order.Step == RecoveryStep.TowToDepot) Shift.Tick(Dt, _stops[_stops.Length - 1] + 10f * DemoShift.DockDistanceM, 0f, null);
        }

        /// <summary>Runs until the shift ends or the clock runs out; true when it ended.</summary>
        public bool Run(float maxSec, Action<ShiftRig> each = null)
        {
            while (!Ended && Time < maxSec) { each?.Invoke(this); Step(); }
            return Ended;
        }
    }
}
