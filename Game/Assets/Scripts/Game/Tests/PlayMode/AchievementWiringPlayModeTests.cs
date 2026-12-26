using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Crew;
using TerribleTransit.Stations;
using TerribleTransit.Recovery;
using TerribleTransit.Save;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TerribleTransit.Game.PlayModeTests
{
    /// <summary>E08: a booked shift unlocks an achievement once and the unlock is kept in the save; the later facts are off by default. The save is a temporary folder.</summary>
    public class AchievementWiringPlayModeTests
    {
        sealed class Idle : IInputService, IAxisInputSource
        {
            public bool Pressed(string a, PlayerId p) => false; public string GlyphFor(string a) => a;
            public float Axis(string a, PlayerId p) => 0f;
        }

        float _scale; Scene _previous, _isolated; DemoGame _game; string _folder;

        [SetUp] public void SetUp()
        {
            GameKeys.Reset();
            _scale = Time.timeScale; Time.timeScale = 1f; _previous = SceneManager.GetActiveScene();
            _isolated = SceneManager.CreateScene("AchievementWiringTest", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.SetActiveScene(_isolated);
            _folder = Path.Combine(Path.GetTempPath(), "tt_e08_game_" + Guid.NewGuid().ToString("N"));
        }

        [UnityTearDown] public IEnumerator TearDown()
        {
            GameKeys.Reset();
            Time.timeScale = _scale;
            SceneManager.SetActiveScene(_previous);
            var demo = SceneManager.GetSceneByPath("Assets/Scenes/Demo.unity");
            if (demo.isLoaded) yield return SceneManager.UnloadSceneAsync(demo);
            yield return SceneManager.UnloadSceneAsync(_isolated);
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        IEnumerator FinishShift()
        {
            _game.SpawnBus(new Idle()); _game.WalkControls = () => default(CrewInput);
            yield return new WaitForSeconds(0.2f);
            _game.Shift.EndShift();
            yield return new WaitForSeconds(0.2f);
        }

        IEnumerator LoadGame()
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Demo.unity", new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics3D));
#else
            yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
#endif
            yield return null; yield return null;
            _game = UnityEngine.Object.FindFirstObjectByType<DemoGame>();
            _game.Depot.Enabled = false;
            Assert.IsFalse(_game.ExtraAchievementFacts);
            _game.Storage = new CompanyStorage(new CompanySaveStore(_folder), () => ""); _game.KeepProgress = true; _game.LoadCompany();
        }

        [UnityTest] public IEnumerator A_Booked_Shift_Unlocks_Once_And_The_Unlock_Is_Saved()
        {
            yield return LoadGame();
            int fired = 0; _game.Achievements.Unlocked += d => { if (d.Id == "first_shift") fired++; };
            yield return FinishShift();
            Assert.IsTrue(_game.Achievements.IsUnlocked("first_shift"));
            yield return FinishShift();
            Assert.AreEqual(1, fired, "exactly once");

            _game.LoadCompany();
            Assert.IsTrue(_game.Achievements.IsUnlocked("first_shift"), "the unlock is in the save");
        }

        [UnityTest] public IEnumerator Stations_Really_Manned_And_Rejoins_Unlock_Once_And_Survive_A_Reload()
        {
            yield return LoadGame();
            var fired = new System.Collections.Generic.Dictionary<string, int>();
            System.Action<TerribleTransit.Achievements.AchievementDefinition> count = d => fired[d.Id] = fired.TryGetValue(d.Id, out int n) ? n + 1 : 1;
            _game.Achievements.Unlocked += count;
            _game.NoteRejoined(true);
            Assert.AreEqual(0, fired.Count, "nothing while the later facts are off");
            _game.ExtraAchievementFacts = true;

            _game.SpawnBus(new Idle()); _game.WalkControls = () => default(CrewInput);
            foreach (var station in new[] { StationId.Driver, StationId.Conductor, StationId.Mechanic })
            {
                _game.TakeStationFor(DemoGame.LocalPlayer, station);
                yield return new WaitForSeconds(DemoGame.StationUseSeconds + 0.5f);
            }
            _game.Shift.EndShift();
            yield return new WaitForSeconds(0.2f);
            for (int i = 0; i < 12; i++) _game.NoteRejoined(true);
            _game.LoadCompany();
            _game.Achievements.Unlocked += count;          // loading builds a new service: a second unlock must be seen too
            _game.NoteRejoined(true);
            yield return FinishShift();

            foreach (var id in new[] { "stations_3", "back_on_the_bus", "recoveries_10" })
                Assert.AreEqual(1, fired.TryGetValue(id, out int n) ? n : 0, id);
        }

        // E08: the two facts whose producers are a player's own actions count in a game started without any switch
        [UnityTest] public IEnumerator Buying_An_Upgrade_Unlocks_At_The_Purchase_And_Is_Saved()
        {
            yield return LoadGame();
            _game.ShopOpen = true;                 // as in every game that keeps progress
            _game.Economy.Rank = 10;
            Assert.IsTrue(_game.Economy.Award("test:upgrade-money", Currency.Cash, 100000).IsOk);
            Assert.IsFalse(_game.Achievements.IsUnlocked("first_upgrade"));

            Assert.IsNull(_game.TryBuyUpgrade(TerribleTransit.Meta.UpgradeKind.Tyres), "the purchase was not refused");
            Assert.AreEqual(1, TerribleTransit.Meta.BusUpgrades.Level(_game.Shop, TerribleTransit.Meta.UpgradeKind.Tyres), "the upgrade is fitted");
            Assert.IsTrue(_game.Achievements.IsUnlocked("first_upgrade"));
            Assert.IsFalse(_game.Achievements.IsUnlocked("upgrades_10"));

            _game.LoadCompany();
            Assert.IsTrue(_game.Achievements.IsUnlocked("first_upgrade"), "the unlock is in the save");
        }

        [UnityTest] public IEnumerator Delivering_The_Vip_Unlocks_Once_And_Is_Saved()
        {
            yield return LoadGame();
            int fired = 0; _game.Achievements.Unlocked += d => { if (d.Id == "vip_first") fired++; };
            _game.SpawnBus(new Idle()); _game.WalkControls = () => default(CrewInput);
            yield return new WaitForSeconds(0.2f);
            DeliverVip();
            _game.Shift.EndShift();
            yield return new WaitForSeconds(0.2f);
            Assert.IsTrue(_game.Achievements.IsUnlocked("vip_first"));
            Assert.AreEqual(1, fired, "exactly once");

            _game.LoadCompany();
            Assert.IsTrue(_game.Achievements.IsUnlocked("vip_first"), "the unlock is in the save");
        }

        const System.Reflection.BindingFlags Private = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;

        object Call(string method, params object[] args) => typeof(DemoGame).GetMethod(method, Private).Invoke(_game, args);

        // a former client that takes a lost shift over never counted the legs already driven: the checkpoint carries them
        [UnityTest] public IEnumerator A_Resumed_Shift_Counts_The_Vips_Of_The_Legs_Before_The_Host_Was_Lost()
        {
            yield return LoadGame();
            _game.SpawnBus(new Idle()); _game.WalkControls = () => default(CrewInput);
            yield return new WaitForSeconds(0.2f);
            var checkpoint = (ShiftCheckpoint)Call("CaptureCheckpoint");
            checkpoint.EarlierVips = 1;
            Call("Prepare", checkpoint);
            typeof(DemoGame).GetField("_resumeAlone", Private).SetValue(_game, true);
            _game.SpawnBus(new Idle());
            yield return new WaitForSeconds(0.2f);
            Assert.IsFalse(_game.ResumePending, "the checkpoint was applied");
            _game.Shift.EndShift();
            yield return new WaitForSeconds(0.2f);
            Assert.IsTrue(_game.Achievements.IsUnlocked("vip_first"));
        }

        [UnityTest] public IEnumerator A_Vip_Delivered_In_A_Failed_Level_Unlocks_At_Once()
        {
            yield return LoadGame();
            _game.SpawnBus(new Idle()); _game.WalkControls = () => default(CrewInput);
            yield return new WaitForSeconds(0.2f);
            DeliverVip();
            Call("TrackFailedShift");
            Assert.IsTrue(_game.Achievements.IsUnlocked("vip_first"));
        }

        // the shift itself boards and drops the passengers; the bus is only put at the VIP's stop and then at the end of the line,
        // so it has room for them however many were waiting earlier
        void DeliverVip()
        {
            var shift = _game.Shift; int at = -1;
            foreach (var p in _game.View.Passengers) if (p.Id == shift.VipId) at = p.Stop;
            Assert.GreaterOrEqual(at, 0, "the VIP waits at a stop");
            foreach (int stop in new[] { at, _game.Stops.Count - 1 })
                for (int i = 0; i < 2000; i++) shift.Tick(0.02f, shift.StopDistance(stop), 0f, null);
            Assert.AreEqual(1, shift.VipsDelivered, "the VIP reached the end of the line");
        }

        [UnityTest] public IEnumerator A_Blown_Fuse_Shows_Its_Effect_Only_When_Asked_For()
        {
            yield return LoadGame();
            var prefab = new GameObject("vfx_dmg_fuse_blow");
            _game.VfxPrefabs = new[] { prefab };
            _game.SpawnBus(new Idle()); _game.WalkControls = () => default(CrewInput);
            yield return new WaitForSeconds(0.2f);
            _game.Shift.Mechanic.Fault(MechanicFault.Fuse);
            yield return new WaitForSeconds(0.2f);
            Assert.IsNull(_game.LastMomentEffect, "off by default");

            _game.Shift.Mechanic.ReplaceFuse();
            _game.VfxPhases = true;
            yield return new WaitForSeconds(0.2f);
            _game.Shift.Mechanic.Fault(MechanicFault.Fuse);
            yield return new WaitForSeconds(0.2f);
            Assert.AreEqual(VfxMoments.FuseBlows, _game.LastMomentEffect);
        }
    }
}
