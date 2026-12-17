using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Passengers;
using TerribleTransit.Sim;
using TerribleTransit.Stations;

namespace TerribleTransit.Recovery.EditModeTests
{
    /// <summary>
    /// Every way found to wedge a shift, one test each: without the watchdog it never ends, with it the shift gets going
    /// again and reaches the end of the line without the depot tow.
    /// </summary>
    public sealed class StuckShiftTests
    {
        // the terminus is by the end of the road, so the bus cannot simply drive past it
        static readonly float[] Stops = { 60f, 180f, 295f };
        const float RouteM = 300f, Patience = 900f;

        static void BreakDoor(ShiftRig r) => r.Shift.Damage.Strain(BusSystem.Door, BusDamage.FailAt);

        static void Recovers(System.Action<ShiftRig> setUp, System.Func<ShiftRig, bool> when, System.Action<ShiftRig> fault)
        {
            foreach (bool watched in new[] { false, true })
            {
                var rig = new ShiftRig(Stops, RouteM, 7, watched);
                setUp(rig);
                bool done = false;
                bool ended = rig.Run(Patience, r => { if (!done && when(r)) { done = true; fault(r); } });
                Assert.IsTrue(done, "the fault was never injected");
                if (!watched) { Assert.IsFalse(ended, "this does not wedge a shift, so it proves nothing"); continue; }
                Assert.IsTrue(ended, "still stuck after " + Patience + " s at " + rig.Distance + " m");
                Assert.IsNotEmpty(rig.Orders, "ended without any recovery");
                Assert.IsFalse(rig.Watchdog.TowedToDepot, "only the depot tow ended it: the shift itself did not recover");
            }
        }

        [Test] public void Flat_Tyre_And_An_Idle_Mechanic() =>
            Recovers(r => r.Seat(StationId.Mechanic, true), r => r.Time > 2f, r => r.Shift.Mechanic.Fault(MechanicFault.Tyre));

        [Test] public void Empty_Tank_And_An_Idle_Mechanic() =>
            Recovers(r => r.Seat(StationId.Mechanic, true), r => r.Time > 2f, r => r.Shift.Mechanic.Update(3000f, 0f, 0f, 1f));

        [Test] public void Broken_Door_At_The_Terminus_And_An_Idle_Mechanic() =>
            Recovers(r => r.Seat(StationId.Mechanic, true), r => r.Distance > 200f, BreakDoor);

        [Test] public void Door_Broken_While_Open_And_An_Idle_Mechanic() =>
            Recovers(r => r.Seat(StationId.Mechanic, true), r => r.Time > 0f, r =>
            {
                r.Shift.Door.Open(0f);
                for (int i = 0; i < 20; i++) r.Shift.Door.Update(0.1f, false, 1f);
                BreakDoor(r);
            });

        [Test] public void Door_Left_Open_By_An_Idle_Operator() =>
            Recovers(r => r.Seat(StationId.DoorOperator, true), r => r.Time > 0f, r => r.Shift.Door.Open(0f));

        [Test] public void Idle_Door_Operator_Never_Opens_At_The_Terminus() =>
            Recovers(r => r.Seat(StationId.DoorOperator, true), r => r.Time > 0f, r => { });

        [Test] public void Ramp_Left_Out_Holds_The_Door_Open() =>
            Recovers(r => r.Seat(StationId.Driver), r => r.Shift.Door.State == DoorState.Open, r => Assert.IsTrue(r.Shift.Door.SetRamp(true, 0f).IsOk));

        [Test] public void Driver_Gets_Up_From_A_Standing_Bus() =>
            Recovers(r => r.Seat(StationId.Driver), r => r.Time > 8f && r.Speed < TerribleTransit.Game.DemoShift.DockSpeedMps, r => r.Leave(StationId.Driver));

        [Test] public void Driver_Who_Never_Touches_The_Pedals() => Recovers(r => r.Seat(StationId.Driver, true), r => r.Time > 0f, r => { });

        [Test] public void Level_Clock_Ends_A_Wedged_Level_Without_Any_Recovery()
        {
            var rig = new ShiftRig(Stops, RouteM, 7, false, false, 1);
            rig.Seat(StationId.Driver, true);
            Assert.IsTrue(rig.Run(rig.Level.Rules.TimeLimitSec + 1f));
        }

        [Test]
        public void A_Fault_That_Comes_Straight_Back_Ends_At_The_Depot()
        {
            var rig = new ShiftRig(Stops, RouteM, 7);
            rig.Seat(StationId.Mechanic, true);
            // the idle mechanic keeps sitting down again and the tyre keeps going flat
            Assert.IsTrue(rig.Run(Patience, r => { r.Shift.Mechanic.Fault(MechanicFault.Tyre); r.Seat(StationId.Mechanic, true); }));
            Assert.IsTrue(rig.Watchdog.TowedToDepot);
            CollectionAssert.AreEqual(new[] { RecoveryStep.RestStop, RecoveryStep.TowAndFine, RecoveryStep.TowToDepot }, rig.Orders.Select(o => o.Step).ToArray());
            Assert.AreEqual(new RecoveryTuning().DepotFine, rig.Orders[rig.Orders.Count - 1].Fine);
        }

        [Test]
        public void A_Healthy_Shift_Is_Left_Alone()
        {
            var rig = new ShiftRig(Stops, RouteM, 7);
            Assert.IsTrue(rig.Run(Patience));
            Assert.IsEmpty(rig.Orders);
        }

        [Test]
        public void A_Tired_Crew_At_A_Stop_Gets_A_Rest_Stop_And_A_Busy_Night_Goes_Quiet()
        {
            var dog = new RecoveryWatchdog();
            var i = new RecoveryInput { Dt = 1f, NextStop = 1, Docked = true, MaxFatigue = 0.95f, DriverManned = true, AverageMood = 1f };
            Assert.IsTrue(dog.Tick(i, out var rest));
            Assert.AreEqual(RecoveryKind.RestStop, rest.Kind);
            Assert.IsFalse(RecoveryActions.ReleasesStation(rest, StationId.Driver), "a rest for tiredness takes nobody's seat");
            i.MaxFatigue = 0f; i.Night = true; i.ActiveEvents = 2; i.BusDistanceM = 50f;
            Assert.IsTrue(dog.Tick(i, out var quiet));
            Assert.AreEqual(RecoveryKind.NightQuietMode, quiet.Kind);
            var music = new EntertainerLogic(); music.SetMode(EntertainerMode.Karaoke, 2);
            RecoveryActions.Apply(quiet, new MechanicLogic(), new BusDamage(), new DoorLogic(), music);
            Assert.AreEqual(EntertainerMode.Radio, music.Mode);
            Assert.IsFalse(dog.Tick(i, out _), "once per cooldown");
        }

        [Test]
        public void Needs_Board_Puts_The_Angriest_First_With_Who_Can_Help()
        {
            var world = new Dictionary<string, float> { { "bus.noise", 55f }, { "bus.lurch", 3f }, { "bus.speed", 5f } };
            var agents = new[] { "gertrude", "carl" }.Select((c, n) => new PassengerAgent(n + 1, c, ArchetypeRuleCards.Create(c))).ToList();
            // gertrude dislikes this lurch, carl this noise; both start in the same mood, so upsetting one must put them first
            var sim = new PassengerSimulation(new TerribleTransit.Contracts.Reference.BodyBudget(), 1UL);
            foreach (var a in agents) sim.Add(a);
            sim.Upset(2, 0.6f);
            var list = NeedsTriage.Rank(PassengerNeeds.Board(sim.Agents, world));
            CollectionAssert.AreEqual(new[] { 2, 1 }, list.Select(e => e.PassengerId).ToArray());
            Assert.AreEqual(StationId.Entertainer, list[0].Helper);
            Assert.AreEqual(StationId.Driver, list[1].Helper);
            Assert.AreEqual("needs.key.bus_lurch", list[1].LabelKey);
        }
    }
}
