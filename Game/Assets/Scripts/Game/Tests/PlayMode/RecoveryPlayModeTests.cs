using System.Collections;
using System.Reflection;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Crew;
using TerribleTransit.Levels;
using TerribleTransit.Recovery;
using TerribleTransit.Sim;
using TerribleTransit.Stations;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TerribleTransit.Game.PlayModeTests
{
    /// <summary>E09 in the demo scene (host/offline): each forced stuck state gets going again and the HUD says what happened.</summary>
    public class RecoveryPlayModeTests
    {
        sealed class Idle : IInputService, IAxisInputSource
        {
            public bool Pressed(string a, PlayerId p) => false; public string GlyphFor(string a) => a;
            public float Axis(string a, PlayerId p) => 0f;
        }

        static readonly RecoveryTuning Tuning = new RecoveryTuning();
        float _scale; Scene _previous, _isolated;
        DemoGame _game;

        [SetUp] public void SetUp()
        {
            GameKeys.Reset();
            _scale = Time.timeScale; Time.timeScale = 20f; _previous = SceneManager.GetActiveScene();
            _isolated = SceneManager.CreateScene("RecoveryTest", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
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

        IEnumerator Load(bool recovery = true)
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Demo.unity", new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics3D));
#else
            yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
#endif
            yield return null; yield return null;
            _game = Object.FindFirstObjectByType<DemoGame>();
            Assert.IsFalse(_game.RecoveryOn, "automated runs ask for recovery");
            _game.RecoveryOn = recovery; _game.RoadEvents = false;
            _game.SpawnBus(new Idle()); _game.WalkControls = () => default(CrewInput);
            yield return new WaitForFixedUpdate();
        }

        // game seconds; the callback runs before every frame
        static IEnumerator Until(System.Func<bool> done, float seconds, string what, System.Action each = null)
        {
            float end = Time.time + seconds;
            while (!done())
            {
                Assert.Less(Time.time, end, "timed out: " + what);
                each?.Invoke();
                yield return null;
            }
        }

        // the order arrived, was shown, and the bus drives on from where it stood
        IEnumerator DrivesOn(RecoveryStep step, float patience)
        {
            yield return Until(() => _game.LastRecovery.Step == step, patience, "the order " + step);
            StringAssert.Contains(string.Format(_game.Text(DemoGame.RecoveryKey(_game.LastRecovery)), _game.LastRecovery.Fine), _game.HudNotice, "the HUD says it");
            float from = _game.BusDistance;
            yield return Until(() => _game.BusDistance > from + Tuning.ProgressM, 60f, "the bus drives on after " + step);
            Assert.IsFalse(_game.Watchdog.TowedToDepot, "the shift itself recovered");
        }

        [UnityTest] public IEnumerator A_Driver_Who_Never_Touches_The_Pedals_Is_Relieved()
        {
            yield return Load();
            yield return DrivesOn(RecoveryStep.RestStop, Tuning.RestStopAfterSec + 20f);
            Assert.IsTrue(_game.Cockpit.Operator.IsNone, "Clunky Auto drives");
        }

        [UnityTest] public IEnumerator A_Driver_Who_Leaves_A_Standing_Bus_Is_Replaced_By_Clunky_Auto()
        {
            yield return Load();
            _game.TakeStationFor(_game.Me, null);
            Assert.IsTrue(_game.Parked);
            yield return DrivesOn(RecoveryStep.WalkOfShame, Tuning.ScooterAfterSec + 10f);
            Assert.IsFalse(_game.Parked);
        }

        IEnumerator MechanicAtWork()
        {
            yield return Load();
            _game.TakeStationFor(_game.Me, StationId.Mechanic);
            yield return DrivesOn(RecoveryStep.WalkOfShame, Tuning.ScooterAfterSec + 10f);
        }

        [UnityTest] public IEnumerator A_Flat_Tyre_With_An_Idle_Mechanic_Is_Recovered()
        {
            yield return MechanicAtWork();
            _game.Shift.Mechanic.Fault(MechanicFault.Tyre);
            yield return Until(() => _game.LastRecovery.Reason == RecoveryReason.Stalled, Tuning.TowAfterSec, "a stalled order");
            float from = _game.BusDistance;
            yield return Until(() => _game.BusDistance > from + Tuning.ProgressM, Tuning.TowAfterSec + 30f, "the bus drives on");
            Assert.IsFalse(_game.Watchdog.TowedToDepot);
        }

        [UnityTest] public IEnumerator A_Door_Broken_While_Open_Is_Recovered()
        {
            yield return Load();
            _game.TakeStationFor(_game.Me, StationId.Mechanic);
            Assert.IsTrue(_game.Shift.Door.Open(0f).IsOk);
            // an unmanned door is closed again by Clunky Auto as soon as no stop wants it, so the door is broken while it is open or opening
            yield return Until(() => _game.Shift.Door.State == DoorState.Open || _game.Shift.Door.State == DoorState.Opening, 10f, "the door opens");
            _game.Shift.Damage.Strain(BusSystem.Door, BusDamage.FailAt);
            float from = _game.BusDistance;
            yield return Until(() => _game.BusDistance > from + Tuning.ProgressM, Tuning.DepotAfterSec, "the bus drives on");
            Assert.Greater(_game.RecoveryOrders, 0);
            Assert.IsFalse(_game.Watchdog.TowedToDepot);
        }

        [UnityTest] public IEnumerator A_Door_Left_Open_By_An_Idle_Operator_Is_Recovered()
        {
            yield return Load();
            _game.TakeStationFor(_game.Me, StationId.DoorOperator);
            Assert.IsTrue(_game.Shift.Door.Open(0f).IsOk);
            float from = _game.BusDistance;
            yield return Until(() => _game.BusDistance > from + Tuning.ProgressM, Tuning.DepotAfterSec, "the bus drives on");
            Assert.Greater(_game.RecoveryOrders, 0);
            Assert.IsFalse(_game.Watchdog.TowedToDepot);
        }

        [UnityTest] public IEnumerator A_Fault_That_Comes_Straight_Back_Ends_At_The_Depot_With_A_Fine()
        {
            yield return Load();
            _game.Economy.AwardFare("test:recovery", 500, 0);
            double cash = _game.Economy.Get(Currency.Cash);
            _game.TakeStationFor(_game.Me, StationId.Mechanic);
            yield return Until(() => _game.Watchdog.TowedToDepot, Tuning.DepotAfterSec + 30f, "the depot tow",
                () => { _game.Shift.Mechanic.Fault(MechanicFault.Tyre); _game.TakeStationFor(_game.Me, StationId.Mechanic); });
            Assert.IsTrue(_game.Shift.Finished, "the shift is over");
            Assert.AreEqual(RecoveryStep.TowToDepot, _game.LastRecovery.Step);
            Assert.Less(_game.Economy.Get(Currency.Cash), cash, "the fine was paid");
            StringAssert.Contains(string.Format(_game.Text("recovery.depot"), Tuning.DepotFine), _game.HudNotice);
        }

        [UnityTest] public IEnumerator A_Tow_To_The_Depot_Never_Passes_A_Level()
        {
            yield return Load();
            _game.LevelsOn = true; Assert.IsTrue(_game.SelectLevel(1));
            _game.SpawnBus(new Idle());
            yield return new WaitForFixedUpdate();
            // the order itself, so that the level's own limits cannot end it first
            typeof(DemoGame).GetMethod("CarryOut", BindingFlags.NonPublic | BindingFlags.Instance)
                .Invoke(_game, new object[] { new RecoveryOrder { Step = RecoveryStep.TowToDepot, Reason = RecoveryReason.Stalled, Fine = Tuning.DepotFine }, 0.02f });
            Assert.AreEqual(LevelStatus.Failed, _game.Run.Status);
            Assert.AreEqual(0, _game.Progress.HighestPassed);
        }

        [UnityTest] public IEnumerator Without_Recovery_The_Same_Shift_Stays_Stuck()
        {
            yield return Load(recovery: false);
            _game.TakeStationFor(_game.Me, null);
            float from = _game.BusDistance, end = Time.time + Tuning.DepotAfterSec + 10f;
            while (Time.time < end) yield return null;
            Assert.AreEqual(0, _game.RecoveryOrders);
            Assert.Less(_game.BusDistance, from + Tuning.ProgressM, "nothing else would have moved it, so the tests above prove something");
        }
    }

    /// <summary>K06 in the demo scene: a finished campaign's free mode offers contracts, drives the chosen one and pays it.</summary>
    public class ContractPlayModeTests
    {
        sealed class Idle : IInputService, IAxisInputSource
        {
            public bool Pressed(string a, PlayerId p) => false; public string GlyphFor(string a) => a;
            public float Axis(string a, PlayerId p) => 0f;
        }

        float _scale; Scene _previous, _isolated;
        DemoGame _game;

        [SetUp] public void SetUp()
        {
            GameKeys.Reset();
            _scale = Time.timeScale; Time.timeScale = 4f; _previous = SceneManager.GetActiveScene();
            _isolated = SceneManager.CreateScene("ContractTest", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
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

        IEnumerator Load()
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Demo.unity", new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics3D));
#else
            yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
#endif
            yield return null; yield return null;
            _game = Object.FindFirstObjectByType<DemoGame>();
            _game.LevelsOn = true;
        }

        static IEnumerator Settle()
        {
            yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate();
            yield return new WaitForSecondsRealtime(0.25f);
        }

        void EndLeg()
        {
            var done = (bool[])typeof(DemoShift).GetField("_done", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(_game.Shift);
            for (int i = 0; i < done.Length; i++) done[i] = true;
        }

        [UnityTest] public IEnumerator Contracts_Are_Shut_Until_The_Campaign_Is_Done()
        {
            yield return Load();
            Assert.IsFalse(_game.ContractsOpen);
            Assert.IsFalse(_game.SelectContract(0));
        }

        [UnityTest] public IEnumerator A_Contract_Is_Driven_Paid_And_The_Board_Moves_On()
        {
            yield return Load();
            _game.Progress.HighestPassed = LevelTable.Count;
            var board = _game.ContractBoard();
            Assert.AreEqual(DemoGame.ContractOffers, board.Count);
            Assert.IsTrue(_game.SelectContract(0));
            var contract = _game.SelectedContract;
            _game.SpawnBus(new Idle());
            yield return Settle();
            Assert.AreSame(contract, _game.ActiveContract);
            Assert.AreEqual(_game.LineOf(contract.Rules.Legs[0]), _game.ShiftRoute);
            Assert.AreEqual(contract.Seed, _game.ShiftSeed);
            Assert.AreEqual(LevelTable.PresetName(contract.Rules.Spec.Sky), _game.Weather.CurrentName);
            for (int leg = 0; leg < contract.Rules.Legs.Count; leg++) { EndLeg(); yield return Settle(); yield return Settle(); }
            Assert.AreEqual(LevelStatus.Passed, _game.Run.Status, _game.Run.Reason.ToString());
            Assert.GreaterOrEqual(_game.ContractCash, contract.Reward);
            Assert.IsNull(_game.SelectedContract);
            Assert.AreEqual(LevelTable.Count, _game.Progress.HighestPassed, "a contract is not a level");
            Assert.AreNotEqual(board[0].Seed, _game.ContractBoard()[0].Seed, "new offers");
        }

        [UnityTest] public IEnumerator A_Failed_Contract_Stays_On_The_Board()
        {
            yield return Load();
            _game.Progress.HighestPassed = LevelTable.Count;
            Assert.IsTrue(_game.SelectContract(1));
            var contract = _game.SelectedContract; ulong seed = _game.ContractBoard()[1].Seed;
            _game.SpawnBus(new Idle());
            yield return Settle();
            _game.Run.Step(new LevelInput { Dt = _game.Run.Rules.TimeLimitSec, BusHealth01 = 1f });
            yield return Settle();
            Assert.AreEqual(LevelStatus.Failed, _game.Run.Status);
            Assert.AreSame(contract, _game.SelectedContract);
            Assert.AreEqual(seed, _game.ContractBoard()[1].Seed);
        }
    }
}
