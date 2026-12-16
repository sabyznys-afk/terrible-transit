using System.Collections.Generic;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Contracts.Reference;
using TerribleTransit.Game;
using TerribleTransit.Passengers;
using TerribleTransit.Stations;

namespace TerribleTransit.Events.EditModeTests
{
    /// <summary>All 36 events at 2..8 players: each is started by the director, finished by a crew that does its job, and lost by one that does not.</summary>
    public sealed class EventMatrixTests
    {
        const float Dt = 0.1f;

        public static IEnumerable<TestCaseData> Matrix()
        {
            foreach (var s in EventCatalog.All())
                for (int players = 2; players <= 8; players++)
                    yield return new TestCaseData(s.Id, players).SetName("Event " + s.Number + " " + s.Id + " at " + players + " players");
        }

        sealed class Rig
        {
            public readonly HashSet<StationId> Manned = new HashSet<StationId>();
            public readonly StationShiftWorld World; public readonly TransitEventDirector Director; public readonly EventRunner Runner;
            public readonly EventSpec Spec; public RunningEvent Event;
            bool _opened;

            public Rig(string id, int players)
            {
                foreach (var s in EventCatalog.All()) if (s.Id == id) Spec = s;
                var sim = new PassengerSimulation(new BodyBudget(), 1UL);
                for (int i = 1; i <= 4; i++) sim.Add(new PassengerAgent(i, "carl", new RuleCardData { CardId = "c" + i, ArchetypeId = "carl" }));
                World = new StationShiftWorld(new RoofLogic(), new MechanicLogic(), new DoorLogic(), new ConductorLogic(), new EntertainerLogic(), sim,
                    st => Manned.Contains(st), (n, rng) => n);
                Director = new TransitEventDirector();
                Director.RegisterDefinitions(new[] { Spec.Def });
                Runner = new EventRunner(Director, new[] { Spec }, World);
                Runner.Told += e => { if (Event == null) Event = e; };
                Assert.IsTrue(Director.BeginShift(new ShiftParams { ShiftSeed = 5, ChaosDial = 1f, PlayerCount = players, Stage = 1 }).IsOk);
                for (int i = 0; i < 600 && Event == null; i++) Runner.Tick(Dt);
                Assert.IsNotNull(Event, "the director never started " + id);
            }

            public void Play(bool goodCrew)
            {
                for (int i = 0; i < 2000 && Event.Phase != EventPhase.Ended; i++)
                {
                    if (goodCrew) Work(); else Neglect();
                    World.BusDistanceM += World.SpeedMps * Dt;
                    World.Door.Update(Dt, false, 1f); World.Entertainer.Update(Dt); World.Conductor.Update(Dt, 1f);
                    Runner.Tick(Dt);
                }
            }

            void Neglect() { World.SpeedMps = Spec.Goal == EventGoal.CoverDistance ? 0f : 20f; World.LurchMps2 = 6f; }

            void Work()
            {
                World.SpeedMps = 0f; World.LurchMps2 = 0f;
                if (Event.Phase != EventPhase.Active) return;
                switch (Spec.Goal)
                {
                    case EventGoal.SlowDown: World.SpeedMps = Spec.Target - 1f; break;
                    case EventGoal.Gentle: World.SpeedMps = 5f; break;
                    case EventGoal.CoverDistance: World.SpeedMps = 12f; break;
                    case EventGoal.FixFuse: World.Mechanic.ReplaceFuse(); break;
                    case EventGoal.FixTyre: World.Mechanic.ReplaceTyre(World.SpeedMps); break;
                    case EventGoal.CoolEngine: World.Mechanic.Cool(10f); break;
                    case EventGoal.StrapLuggage: foreach (var l in new List<Luggage>(World.Roof.Items)) World.Roof.Strap(l.Id); break;
                    case EventGoal.SettleFares:
                        World.Conductor.ServeNext();
                        foreach (var t in new List<FareTicket>(World.Conductor.Queue)) if (t.Dispute == DisputeState.Open) World.Conductor.Resolve(t.PassengerId, true);
                        break;
                    case EventGoal.ManStation: Manned.Add(Spec.Station); break;
                    case EventGoal.Radio: Manned.Add(StationId.Entertainer); World.Entertainer.SetMode(EntertainerMode.Radio); break;
                    case EventGoal.Karaoke: World.Entertainer.SetMode(EntertainerMode.Karaoke); break;
                    case EventGoal.Silence: World.Entertainer.SetMode(EntertainerMode.Off); break;
                    case EventGoal.Announce: World.Entertainer.SetMode(EntertainerMode.PA); break;
                    case EventGoal.DoorCycle:
                        if (World.Door.State == DoorState.Open) _opened = true;
                        if (_opened) World.Door.Close(); else World.Door.Open(0f);
                        break;
                    case EventGoal.DoorAir: World.Door.Open(0f); break;
                }
            }
        }

        [TestCaseSource(nameof(Matrix))]
        public void StartsAndAGoodCrewEndsIt(string id, int players)
        {
            var rig = new Rig(id, players);
            rig.Play(true);
            Assert.AreEqual(EventResult.Resolved, rig.Event.Result);
            Assert.AreEqual(0, rig.World.Roof.Items.Count, "event luggage leaves with the event");
        }

        [TestCaseSource(nameof(Matrix))]
        public void EndsInFailureWhenTheCrewDoesNothing(string id, int players)
        {
            var rig = new Rig(id, players);
            rig.Play(false);
            Assert.AreEqual(EventResult.Failed, rig.Event.Result);
            Assert.LessOrEqual(rig.Event.Age, rig.Event.Window + 2f * Dt);
        }

        [TestCaseSource(nameof(Matrix))]
        public void RecoveryEndsItAndUndoesTheDamage(string id, int players)
        {
            var rig = new Rig(id, players);
            for (int i = 0; i < 1000 && rig.Event.Phase == EventPhase.Tell; i++) { rig.World.SpeedMps = 20f; rig.World.LurchMps2 = 6f; rig.Runner.Tick(Dt); }
            Assert.IsTrue(rig.Director.ForceRecovery(RecoveryKind.TowAndFine, "test").IsOk);
            Assert.AreEqual(EventResult.Aborted, rig.Event.Result);
            Assert.AreEqual(0, rig.Runner.Running.Count);
            Assert.IsFalse(rig.World.Mechanic.FuseBlown); Assert.IsFalse(rig.World.Mechanic.TyreFlat); Assert.IsFalse(rig.World.Mechanic.Overheating);
            Assert.AreEqual(0, rig.World.Roof.Items.Count);
        }

        [Test] public void CatalogueHasThirtySixWinnableEventsWithTells()
        {
            var all = EventCatalog.All(); var ids = new HashSet<string>();
            Assert.AreEqual(EventCatalog.Count, all.Count);
            foreach (var s in all)
            {
                Assert.IsTrue(ids.Add(s.Id), s.Id);
                Assert.Greater(s.TellSeconds, 0f, s.Id); Assert.IsNotEmpty(s.TellVfxId, s.Id);
                Assert.GreaterOrEqual(s.Def.DurationMin, s.TellSeconds + s.Hold + 8f, s.Id);
                Assert.LessOrEqual(s.Def.RequiredStations.Length, 2, s.Id);
            }
        }

        [Test] public void AWholeShiftOnTheDemoLogicStartsAndEndsEveryEvent()
        {
            var shift = new DemoShift(new float[] { 100f, 300f, 500f, 700f, 900f }, 3UL);
            var world = new StationShiftWorld(shift.Roof, shift.Mechanic, shift.Door, shift.Conductor, shift.Entertainer, shift.Sim,
                st => false, (n, rng) => shift.AddCrowdAt(shift.NextStop, n, rng));
            var specs = EventCatalog.All();
            var director = new TransitEventDirector(); director.RegisterDefinitions(EventCatalog.Definitions(specs));
            var runner = new EventRunner(director, specs, world);
            int told = 0, ended = 0; runner.Told += e => told++; runner.Ended += e => ended++;
            director.BeginShift(new ShiftParams { ShiftSeed = 3, ChaosDial = 1f, PlayerCount = 8, Stage = 1 });
            for (int i = 0; i < 6000; i++)
            {
                world.SpeedMps = (i / 200) % 2 == 0 ? 8f : 0f; world.BusDistanceM += world.SpeedMps * Dt;
                shift.Tick(Dt, world.BusDistanceM, world.SpeedMps, null);
                runner.Tick(Dt);
            }
            director.EndShift();
            Assert.Greater(told, 5); Assert.AreEqual(told, ended); Assert.AreEqual(0, runner.Running.Count);
        }
    }
}
