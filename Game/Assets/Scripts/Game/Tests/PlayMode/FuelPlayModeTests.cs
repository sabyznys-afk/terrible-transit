using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Crew;
using TerribleTransit.Economy;
using TerribleTransit.Stations;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TerribleTransit.Game.PlayModeTests
{
    /// <summary>Refuelling by hand beside the real bus, in the game as it is played after the depot (DR-0033).</summary>
    public class FuelPlayModeTests
    {
        sealed class Pedals : IInputService, IAxisInputSource
        {
            public float Throttle;
            public bool Pressed(string a, PlayerId p) => false; public string GlyphFor(string a) => a;
            public float Axis(string a, PlayerId p) => a == "drive.throttle" ? Throttle : 0f;
        }
        readonly Pedals _pedals = new Pedals();

        float _scale; Scene _previous, _isolated;
        DemoGame _game;

        [SetUp] public void SetUp()
        {
            GameKeys.Reset(); _pedals.Throttle = 0f;
            _scale = Time.timeScale; Time.timeScale = 4f; _previous = SceneManager.GetActiveScene();
            _isolated = SceneManager.CreateScene("FuelTest", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.SetActiveScene(_isolated);
        }

        [UnityTearDown] public IEnumerator TearDown()
        {
            GameKeys.Reset();
            Time.timeScale = _scale;
            SceneManager.SetActiveScene(_previous);
            var demo = SceneManager.GetSceneByPath("Assets/Scenes/Demo.unity");
            if (demo.isLoaded) yield return SceneManager.UnloadSceneAsync(demo);
            yield return SceneManager.UnloadSceneAsync(_isolated);
        }

        IEnumerator Load(bool fromDepot, int cash)
        {
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Demo.unity", new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics3D));
            yield return null; yield return null;
            _game = UnityEngine.Object.FindFirstObjectByType<DemoGame>();
            _game.RecoveryOn = false; _game.RoadEvents = false; _game.DriverlessStops = true;
            _game.SpawnBus(_pedals); _game.WalkControls = () => default(CrewInput);
            if (cash > 0) _game.Economy.Award("test-cash", Currency.Cash, cash);
            yield return new WaitForFixedUpdate();
            if (!fromDepot) yield break;
            _game.BoardFromDepot();
            yield return Until(() => _game.Shift.Door.State == DoorState.Open && _game.Fuel.Point == 1, 10f, "standing at the first pump with the door open");
        }

        static IEnumerator Wait(float seconds) { float end = Time.time + seconds; while (Time.time < end) yield return null; }

        static IEnumerator Until(Func<bool> done, float seconds, string what)
        {
            float end = Time.time + seconds;
            while (!done()) { Assert.Less(Time.time, end, "timed out: " + what); yield return null; }
        }

        CrewState Where() { Assert.IsTrue(_game.Roster.TryGet(_game.Me, out var s)); return s; }

        IEnumerator Walk(float x, float z)
        {
            var path = new List<CrewWaypoint>();
            var all = new CrewState[1] { Where() };
            bool open = _game.Shift.Door.State == DoorState.Open;
            Assert.IsTrue(new CrewPathfinder(_game.CrewWorld).TryFindPath(all, 1, 0, CrewLevel.Cabin, x, z, 0.2f, CrewDoors.Stopped(open, open), false, path), "a way to " + x + ", " + z);
            var follower = new CrewPathFollower(); float end = Time.time + 30f;
            var input = default(CrewInput);
            _game.WalkControls = () => input;
            while (follower.TryGetInput(_game.CrewWorld, Where(), path, Time.fixedDeltaTime, out input))
            {
                Assert.Less(Time.time, end, "timed out walking to " + x + ", " + z + " from " + Where().X + ", " + Where().Z);
                yield return new WaitForFixedUpdate();
            }
            input = default;
            yield return new WaitForFixedUpdate();
        }

        float Kerb => _game.CrewWorld.Layout.halfWidth + 0.75f;
        IEnumerator ToPump() => Walk(Kerb, _game.FuelPumpLocal(1).z);
        IEnumerator ToInlet() => Walk(Kerb, _game.FuelInletLocal.z);

        IEnumerator Use(NozzleState expected, bool pumping = false)
        {
            _game.ToggleSeat();                       // the use key
            yield return new WaitForFixedUpdate(); yield return null;
            Assert.AreEqual(expected, _game.Fuel.Nozzle);
            Assert.AreEqual(pumping, _game.Fuel.Pumping);
        }

        int Cash => (int)_game.Economy.Get(Currency.Cash);

        [UnityTest] public IEnumerator The_Whole_Visit_To_The_Pump_Is_Done_By_Hand_And_Paid_As_It_Flows()
        {
            yield return Load(true, 100);
            Assert.IsTrue(_game.Fuel.Metered);
            Assert.AreEqual(FuelTable.StartPercent, _game.Shift.Mechanic.Fuel, 1f, "no free full tank");

            yield return ToPump();
            yield return Use(NozzleState.Held);
            yield return ToInlet();
            yield return Use(NozzleState.Inserted);
            Assert.AreEqual(100, Cash, "nothing is paid before the pump runs");
            yield return ToPump();
            float before = _game.Shift.Mechanic.Fuel;
            yield return Use(NozzleState.Inserted, true);
            yield return Wait(2f);
            yield return Use(NozzleState.Inserted);
            float tank = FuelTable.Of(DepotCatalog.Buses[_game.ShiftBus].Type).TankLitres;
            int paid = 100 - Cash;
            Assert.Greater(paid, 5); Assert.Less(paid, 40);
            Assert.AreEqual(paid, (_game.Shift.Mechanic.Fuel - before) / 100f * tank, 0.05f, "every unit paid is in the tank");
            Assert.AreEqual(-paid, _game.Ledger.Entries[_game.Ledger.Entries.Count - 1].Amount);
            Assert.AreEqual(paid, _game.Fuel.Cost);
            float full = _game.Shift.Mechanic.Fuel;
            yield return Wait(1f);
            Assert.AreEqual(full, _game.Shift.Mechanic.Fuel, "stopped means stopped");

            yield return ToInlet();
            yield return Use(NozzleState.Held);
            yield return ToPump();
            yield return Use(NozzleState.Holstered);

            // a restart keeps what is in the tank, and it is not free again
            _game.Restart(); yield return new WaitForFixedUpdate();
            Assert.IsTrue(_game.Shift.Mechanic.MeteredFuel);
            Assert.AreEqual(full, _game.Shift.Mechanic.Fuel, 0.5f);
            Assert.AreEqual(100 - paid, Cash);
        }

        [UnityTest] public IEnumerator The_Bus_Does_Not_Leave_With_The_Nozzle_In_It()
        {
            yield return Load(true, 100);
            yield return ToPump();
            yield return Use(NozzleState.Held);
            yield return ToInlet();
            yield return Use(NozzleState.Inserted);
            float door = _game.CrewWorld.Layout.doors[0].z;
            yield return Walk(0f, door);
            _game.TakeStationFor(_game.Me, StationId.Driver);
            yield return Until(() => _game.Shift.Door.State == DoorState.Open && _game.Shift.Pending.Count == 0 && !_game.Crowd.DoorwayOccupied, 60f, "the doorway is clear");
            Assert.IsTrue(_game.DoorButtonFor(_game.Me).Value.IsOk);
            yield return Until(() => _game.Shift.Door.State == DoorState.Closed, 10f, "door shut");
            float from = _game.BusDistance;
            _pedals.Throttle = 1f;
            yield return Wait(4f);
            Assert.AreEqual(from, _game.BusDistance, 0.05f);
            Assert.IsTrue(_game.Bus.Hold);
            Assert.AreEqual(FuelEvent.NozzleOut, _game.Fuel.Event);
        }

        [UnityTest] public IEnumerator Walking_Too_Far_Sends_The_Nozzle_Back()
        {
            yield return Load(true, 100);
            yield return ToPump();
            yield return Use(NozzleState.Held);
            yield return Walk(Kerb, _game.FuelPumpLocal(1).z + DemoGame.HoseMetres + 1.5f);
            Assert.AreEqual(NozzleState.Holstered, _game.Fuel.Nozzle);
            Assert.AreEqual(FuelEvent.HoseBack, _game.Fuel.Event);
        }

        [UnityTest] public IEnumerator An_Empty_Wallet_Stops_The_Pump_And_An_Empty_Tank_Is_Rescued()
        {
            yield return Load(true, 3);
            yield return ToPump();
            yield return Use(NozzleState.Held);
            yield return ToInlet();
            yield return Use(NozzleState.Inserted);
            yield return ToPump();
            _game.ToggleSeat();
            yield return Until(() => _game.Fuel.Event == FuelEvent.NoMoney, 10f, "the money runs out");
            Assert.AreEqual(0, Cash); Assert.IsFalse(_game.Fuel.Pumping);

            yield return ToInlet();
            yield return Use(NozzleState.Held);
            yield return ToPump();
            yield return Use(NozzleState.Holstered);
            _game.Shift.Mechanic.SetFuel(0f);
            yield return new WaitForFixedUpdate();
            Assert.IsTrue(_game.CallFuelDelivery()); Assert.IsFalse(_game.CallFuelDelivery(), "once");
            yield return Until(() => _game.Shift.Mechanic.Fuel > 0f, FuelTable.DeliverySeconds + 5f, "the van arrives");
            Assert.AreEqual(FuelTable.DeliveryShare * 100f, _game.Shift.Mechanic.Fuel, 0.5f);
            Assert.AreEqual(FuelEvent.DeliveredFree, _game.Fuel.Event); Assert.AreEqual(0, Cash, "free when broke, never below nothing");
        }

        [UnityTest] public IEnumerator A_Shift_That_Skips_The_Depot_Keeps_The_Free_Full_Tank()
        {
            yield return Load(false, 0);
            Assert.IsFalse(_game.Fuel.Metered); Assert.IsFalse(_game.Shift.Mechanic.MeteredFuel);
            Assert.Greater(_game.Shift.Mechanic.Fuel, 99f);
            foreach (var point in _game.ServicePoints) Assert.IsNull(point.Prompt(_game.Me), "nothing to do at a pump that is not there");
        }
    }
}
