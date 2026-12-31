using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Levels;
using TerribleTransit.Save;
using TerribleTransit.Stations;
using TerribleTransit.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Screen = TerribleTransit.UI.Screen;

namespace TerribleTransit.Game.PlayModeTests
{
    /// <summary>DR-0009 in the demo scene: a level starts, is passed or failed, opens the next one, is saved, and free mode follows level 20.</summary>
    public class LevelPlayModeTests
    {
        sealed class Idle : IInputService, IAxisInputSource
        {
            public bool Pressed(string a, PlayerId p) => false; public string GlyphFor(string a) => a;
            public float Axis(string a, PlayerId p) => 0f;
        }

        /// <summary>A careful driver: slows to every next stop and drives on once the doors have shut.</summary>
        sealed class Courteous : IInputService, IAxisInputSource
        {
            public DemoGame Game;
            public bool Pressed(string a, PlayerId p) => false; public string GlyphFor(string a) => a;
            float Target()
            {
                int next = Game.Shift.NextStop;
                if (next < 0) return 0f;
                float ahead = Mathf.Max(0f, Game.Shift.StopDistance(next) - Game.BusDistance - 2f);
                return Mathf.Min(13f, Mathf.Sqrt(2f * 1.2f * ahead) + (ahead > 0f ? 0.3f : 0f));
            }
            public float Axis(string a, PlayerId p)
            {
                if (Game.Shift == null) return 0f;
                float speed = Game.Bus.Controller.Bus.SpeedKph / 3.6f, target = Target();
                // the driver input ignores the first part of an axis (dead zone), so ask for that much more
                float dead = new DriverInputSettings().Deadzone;
                if (a == DriverActions.Throttle) return target > 0f ? dead + (1f - dead) * target / DriverLogic.MaxSpeedMps : 0f;
                if (a == DriverActions.Brake) return speed > target + 1f || target <= 0f ? 1f : 0f;
                return 0f;
            }
        }

        float _scale; Scene _previous, _isolated; string _language, _folder;
        DemoGame _game;

        [SetUp] public void SetUp()
        {
            GameKeys.Reset();
            _scale = Time.timeScale; Time.timeScale = 4f; _previous = SceneManager.GetActiveScene();
            _language = GameSettings.Load().Language;
            _isolated = SceneManager.CreateScene("LevelTest", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.SetActiveScene(_isolated);
            _folder = Path.Combine(Application.temporaryCachePath, "levels_" + System.Guid.NewGuid().ToString("N"));
        }

        [UnityTearDown] public IEnumerator TearDown()
        {
            GameKeys.Reset();
            Time.timeScale = _scale;
            var settings = GameSettings.Load(); settings.Language = _language; settings.Save();
            SceneManager.SetActiveScene(_previous);
            var demo = SceneManager.GetSceneByPath("Assets/Scenes/Demo.unity");
            if (demo.isLoaded) yield return SceneManager.UnloadSceneAsync(demo);
            yield return SceneManager.UnloadSceneAsync(_isolated);
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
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
            Assert.IsFalse(_game.LevelsOn, "automated runs ask for levels");
            Assert.IsFalse(_game.KeepProgress, "tests must not touch the player's save");
            _game.LevelsOn = true;
        }

        IEnumerator Play(int level, IInputService input = null)
        {
            Assert.IsTrue(_game.SelectLevel(level), "level " + level + " is open");
            _game.SpawnBus(input ?? new Idle());
            yield return Settle();
        }

        static IEnumerator Settle()
        {
            yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate();
            yield return new WaitForSecondsRealtime(0.25f);          // the HUD text is rebuilt ten times a second
        }

        // every stop of the road on screen counts as dealt with: the leg is over, with nobody left behind angry
        void EndLeg()
        {
            var field = typeof(DemoShift).GetField("_done", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var done = (bool[])field.GetValue(_game.Shift);
            for (int i = 0; i < done.Length; i++) done[i] = true;
        }

        [UnityTest] public IEnumerator Level_1_Starts_With_Its_Road_Crowd_Weather_And_Limits()
        {
            yield return Load();
            yield return Play(1);
            Assert.IsNotNull(_game.Run);
            Assert.AreEqual(1, _game.Run.Rules.Spec.Number);
            Assert.AreEqual(0, _game.ShiftRoute, "level 1 is the downtown road");
            Assert.AreEqual("sunny", _game.Weather.CurrentName);
            for (int s = 0; s < _game.Shift.StopCount - 1; s++) Assert.That(_game.Shift.Waiting(s).Count, Is.InRange(_game.Run.Rules.MinWaiting, _game.Run.Rules.MaxWaiting));
            Assert.AreEqual(0, _game.Events.All.Count, "level 1 has no hazards");
            Assert.AreEqual(LevelStatus.Running, _game.Run.Status);
            Assert.Greater(_game.Run.ElapsedSec, 0f, "the clock runs");
            StringAssert.Contains(DemoGame.Clock(_game.Run.RemainingSec).Substring(0, 2), _game.ShiftHud.LevelText);
            Assert.IsFalse(_game.SelectLevel(2), "level 2 is locked");
            Assert.IsFalse(_game.SelectLevel(0), "so is free mode");
        }

        // DR-0028: a sunny level is the morning rush, and every stop has a time to be there by
        [UnityTest] public IEnumerator The_Shift_Reads_As_A_Time_Of_Day_And_Says_When_It_Is_Late()
        {
            yield return Load();
            yield return Play(1);
            int start = Timetable.StartSecFor(LevelSky.Sunny);
            var due = Timetable.ForLeg(_game.Run.Rules, 0, _game.Stops, 0f);
            int next = _game.Shift.NextStop;
            string dueAt = Timetable.Clock(start, due[next]);
            StringAssert.Contains(Timetable.Clock(start, _game.Run.ElapsedSec) + " · " + string.Format(_game.Text("level.hud.schedule"), dueAt), _game.ShiftHud.LevelText);
            _game.Run.Step(new LevelInput { Dt = due[next] + Timetable.GraceSec + 5f - _game.Run.ElapsedSec, BusHealth01 = 1f });
            yield return Settle();
            StringAssert.Contains(Timetable.Clock(start, _game.Run.ElapsedSec) + " · " + string.Format(_game.Text("level.hud.schedule.late"), dueAt), _game.ShiftHud.LevelText);
        }

        [UnityTest] public IEnumerator The_Result_Counts_The_Stops_Reached_In_Time()
        {
            yield return Load();
            yield return Play(1);
            var due = Timetable.ForLeg(_game.Run.Rules, 0, _game.Stops, 0f);
            int stops = _game.Shift.StopCount;
            _game.Run.Step(new LevelInput { Dt = due[0] + Timetable.GraceSec + 5f, BusHealth01 = 1f });   // the first stop is now overdue
            var field = typeof(DemoShift).GetField("_done", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            ((bool[])field.GetValue(_game.Shift))[0] = true;
            yield return Settle();
            EndLeg();
            yield return Settle();
            Assert.AreEqual(LevelStatus.Passed, _game.Run.Status);
            StringAssert.Contains(string.Format(_game.Text("level.result.on_time"), stops - 1, stops), _game.Summary());
        }

        [UnityTest] public IEnumerator Level_1_Is_Passed_By_Driving_It_And_Opens_Level_2()
        {
            yield return Load();
            var driver = new Courteous { Game = _game };
            yield return Play(1, driver);
            Time.timeScale = 10f;
            float end = Time.time + _game.Run.Rules.TimeLimitSec + 60f;
            while (!_game.LevelOver) { Assert.Less(Time.time, end, "level over (bus at " + _game.BusDistance + " m)"); yield return null; }
            yield return Settle();
            Assert.AreEqual(LevelStatus.Passed, _game.Run.Status, _game.Run.Reason + ", missed " + _game.Run.MissedStops + ", angry " + _game.Run.Angry);
            Assert.AreEqual(1, _game.Progress.HighestPassed);
            Assert.IsTrue(_game.Progress.CanPlay(2));
            Assert.Greater(_game.Payout.Cash, 0);
            Assert.GreaterOrEqual(_game.ShiftStars, 1);
            StringAssert.Contains(string.Format(_game.Text("level.result.passed"), 1), _game.Summary());
            StringAssert.Contains(string.Format(_game.Text("level.result.unlocked"), 2), _game.Summary());
            Assert.AreEqual(0, _game.Company.Shifts, "a level does not move the old four stages");
        }

        [UnityTest] public IEnumerator Running_Out_Of_Time_Fails_The_Level_Once()
        {
            yield return Load();
            yield return Play(1);
            _game.Run.Step(new LevelInput { Dt = _game.Run.Rules.TimeLimitSec, BusHealth01 = 1f });     // the clock jumps to its end
            yield return Settle();
            Assert.AreEqual(LevelStatus.Failed, _game.Run.Status);
            Assert.AreEqual(LevelFailReason.TimeUp, _game.Run.Reason);
            Assert.AreEqual(1, _game.Progress.Attempts[0]);
            Assert.AreEqual(0, _game.Progress.HighestPassed);
            StringAssert.Contains(_game.Text("level.fail.timeup"), _game.Summary());
            yield return Settle();
            Assert.AreEqual(1, _game.Progress.Attempts[0], "booked exactly once");
        }

        [UnityTest] public IEnumerator Too_Many_Angry_Passengers_Fail_The_Level()
        {
            yield return Load();
            yield return Play(1);
            // the shift's own count of walk-outs, set directly: making that many passengers angry takes minutes
            typeof(DemoShift).GetProperty("LeftAngry").SetValue(_game.Shift, _game.Run.Rules.MaxAngry + 1);
            yield return Settle();
            Assert.AreEqual(LevelFailReason.TooManyAngry, _game.Run.Reason);
            Assert.AreEqual(0, _game.Progress.HighestPassed);
            StringAssert.Contains(_game.Text("level.fail.toomanyangry"), _game.Summary());
        }

        [UnityTest] public IEnumerator Restarting_A_Running_Level_Counts_As_A_Failed_Attempt()
        {
            yield return Load();
            yield return Play(1);
            float end = Time.time + DemoGame.FreeLookSeconds + 1f; while (Time.time < end) yield return null;
            _game.Restart();
            yield return Settle();
            Assert.AreEqual(1, _game.Progress.Attempts[0]);
            Assert.AreEqual(LevelStatus.Running, _game.Run.Status, "a fresh attempt");
        }

        [UnityTest] public IEnumerator A_Two_Leg_Level_Changes_Road_And_Keeps_Clock_And_Station()
        {
            yield return Load();
            _game.Progress.HighestPassed = 5;
            yield return Play(6);
            Assert.AreEqual(2, _game.Run.Rules.Legs.Count);
            _game.TakeStationFor(_game.Me, StationId.Conductor);
            var run = _game.Run; float elapsed = run.ElapsedSec;
            EndLeg();
            yield return Settle(); yield return Settle();
            Assert.AreSame(run, _game.Run);
            Assert.AreEqual(1, run.Leg);
            Assert.AreEqual(LevelStatus.Running, run.Status);
            Assert.Greater(run.ElapsedSec, elapsed);
            Assert.AreEqual(_game.LineOf(run.Rules.Legs[1]), _game.ShiftRoute);
            Assert.AreEqual(StationId.Conductor, _game.Station);
            Assert.AreEqual(0, _game.Progress.Attempts[5], "the change of legs is not a new attempt");
            EndLeg();
            yield return Settle();
            Assert.AreEqual(LevelStatus.Passed, run.Status);
            Assert.AreEqual(6, _game.Progress.HighestPassed);
        }

        [UnityTest] public IEnumerator Progress_Is_Saved_Beside_The_Existing_Company()
        {
            yield return Load();
            var store = new CompanySaveStore(_folder);
            var old = new SaveDocument(SaveFormat.CurrentVersion);
            old.Set(CompanyStorage.Field, "1|1|3|500|4,4"); old.Set("future.thing", "abc");
            Assert.AreEqual(CompanySaveStore.SaveStatus.Saved, store.Save(old));
            _game.Storage = new CompanyStorage(store, () => ""); _game.KeepProgress = true; _game.LoadCompany();
            Assert.AreEqual(1, _game.SelectedLevel, "an old company starts at level 1");

            yield return Play(1);
            EndLeg();
            yield return Settle();
            Assert.AreEqual(1, _game.Progress.HighestPassed);

            _game.Storage = new CompanyStorage(store, () => ""); _game.LoadCompany();
            Assert.AreEqual(1, _game.Progress.HighestPassed);
            Assert.AreEqual(2, _game.SelectedLevel);
            Assert.AreEqual(1, _game.Company.Stage); Assert.AreEqual(3, _game.Company.Shifts); Assert.AreEqual(500, _game.Company.Cash);
            Assert.AreEqual(CompanySaveStore.LoadStatus.Loaded, store.Load(out var doc));
            Assert.AreEqual("abc", doc.Get("future.thing"));
        }

        [UnityTest] public IEnumerator Level_20_Opens_Free_Mode_Without_Limits()
        {
            yield return Load();
            _game.Progress.HighestPassed = LevelTable.Count - 1;
            yield return Play(LevelTable.Count);
            for (int leg = 0; leg < 4; leg++) { EndLeg(); yield return Settle(); yield return Settle(); }
            Assert.AreEqual(LevelStatus.Passed, _game.Run.Status);
            Assert.IsTrue(_game.Progress.FreeModeUnlocked);
            StringAssert.Contains(_game.Text("level.result.free"), _game.Summary());

            yield return Play(0);
            Assert.IsNull(_game.Run);
            Assert.AreEqual("", _game.ShiftHud.LevelText.Trim());
            EndLeg();
            yield return Settle();
            Assert.GreaterOrEqual(_game.ShiftStars, 1, "a free shift is still judged");
            Assert.AreEqual(1, _game.Company.Shifts);
            StringAssert.DoesNotContain(string.Format(_game.Text("game.result.rule"), 2, 0, 3, 5).Substring(0, 8), _game.Summary(), "no stages any more");
        }

        [UnityTest] public IEnumerator The_Title_Leads_To_The_Levels_By_Pad_Keys_And_Locked_Ones_Do_Not_Start()
        {
            yield return Load();
            var menu = _game.Menu;
            menu.Flow.ShowFromSession(Screen.Title); yield return null; yield return null;
            Assert.AreEqual("newgame", menu.Flow.Navigator.FocusedId, "a fresh company has nothing to continue");
            yield return Press(KeyCode.JoystickButton0);
            Assert.AreEqual(Screen.Day, menu.Flow.Current, "New game opens day 1");
            Assert.AreEqual(1, _game.Day);
            yield return Press(KeyCode.DownArrow);
            Assert.AreEqual("day.levels", menu.Flow.Navigator.FocusedId);
            yield return Press(KeyCode.JoystickButton0);
            Assert.AreEqual(Screen.Levels, menu.Flow.Current, "the level list stays reachable");
            Assert.AreEqual("level.1", menu.Flow.Navigator.FocusedId);
            yield return Press(KeyCode.DownArrow);
            yield return Press(KeyCode.Return);
            Assert.AreEqual(Screen.Levels, menu.Flow.Current, "level 2 is locked");
            yield return Press(KeyCode.UpArrow);
            yield return Press(KeyCode.Return);
            Assert.AreEqual(Screen.InShift, menu.Flow.Current);
            Assert.IsFalse(menu.Open);
            Assert.AreEqual(1, _game.Run.Rules.Spec.Number);
        }

        [UnityTest] public IEnumerator Continue_Starts_The_Day_And_A_Pass_Moves_To_The_Next_Day()
        {
            yield return Load();
            var menu = _game.Menu;
            _game.Progress.HighestPassed = 3; menu.Reshape();
            Assert.AreEqual(4, _game.Day); Assert.IsTrue(_game.HasCampaign);
            menu.Flow.ShowFromSession(Screen.Title); yield return null; yield return null;
            Assert.AreEqual("continue", menu.Flow.Navigator.FocusedId);
            yield return Press(KeyCode.JoystickButton0);
            Assert.AreEqual(Screen.Day, menu.Flow.Current);
            yield return Press(KeyCode.JoystickButton0);          // Start day 4
            Assert.AreEqual(4, _game.Run.Rules.Spec.Number);
            Assert.AreEqual(4, _game.SelectedLevel);
            EndLeg();
            yield return Settle();
            for (int leg = 1; leg < _game.Run.Rules.Legs.Count && _game.Run.Status == LevelStatus.Running; leg++) { EndLeg(); yield return Settle(); yield return Settle(); }
            Assert.AreEqual(LevelStatus.Passed, _game.Run.Status);
            Assert.AreEqual(4, _game.Progress.HighestPassed);
            Assert.AreEqual(5, _game.Day, "the next day is offered");
            Assert.AreEqual(5, _game.SelectedLevel, "a pass alone moves the selection on");
        }

        [UnityTest] public IEnumerator New_Game_Asks_First_And_Starts_The_Campaign_Again_At_Day_1()
        {
            yield return Load();
            var menu = _game.Menu;
            _game.Progress.HighestPassed = 6; _game.Progress.Attempts[0] = 2; menu.Reshape();
            menu.Flow.ShowFromSession(Screen.Title); yield return null; yield return null;
            Assert.IsTrue(menu.Flow.Navigator.SetFocus("newgame").IsOk);
            yield return Press(KeyCode.JoystickButton0);
            Assert.AreEqual(Screen.NewGameConfirm, menu.Flow.Current);
            Assert.AreEqual(6, _game.Progress.HighestPassed, "nothing is erased before the yes");
            menu.Flow.GoBack(); yield return null; yield return null;
            Assert.AreEqual(Screen.Title, menu.Flow.Current);
            Assert.AreEqual(6, _game.Progress.HighestPassed);
            Assert.IsTrue(menu.Flow.Navigator.SetFocus("newgame").IsOk);
            yield return Press(KeyCode.JoystickButton0);
            yield return Press(KeyCode.JoystickButton0);          // Start over
            Assert.AreEqual(Screen.Day, menu.Flow.Current);
            Assert.AreEqual(0, _game.Progress.HighestPassed);
            Assert.AreEqual(1, _game.Day); Assert.AreEqual(1, _game.SelectedLevel);
            Assert.IsFalse(_game.HasCampaign);
        }

        static IEnumerator Press(KeyCode key) { GameKeys.Press(key); yield return null; yield return null; }

        [UnityTest] public IEnumerator Level_Page_And_Level_Hud_Fit_In_Every_Language()
        {
            yield return Load();
            var menu = _game.Menu;
            var problems = new List<string>();
            foreach (var language in GameSettings.Languages)
            {
                _game.Settings.Language = language; _game.Settings.Save();
                // the settings page applies the language; the menu's own row does that for a player
                yield return ApplyLanguage(menu, language);
                _game.Progress.HighestPassed = LevelTable.Count;
                _game.FreeRoam = true; menu.Reshape();      // the fullest page: free drive, night shift and the contract board
                menu.Flow.ShowFromSession(Screen.Levels); yield return null; yield return null;
                CheckRowsStayOnThePanel(problems, language, menu.Canvas);
                foreach (var id in new[] { "level.1", "level.20", "level.free", "level.night" })
                {
                    Assert.IsTrue(menu.Flow.Navigator.SetFocus(id).IsOk);
                    yield return new WaitForSecondsRealtime(0.15f);
                    Check(problems, language + "/" + id, menu.Canvas);
                }
                _game.Progress.HighestPassed = 0;
                menu.Flow.ShowFromSession(Screen.InShift); yield return null;
                yield return Play(1);
                Check(problems, language + "/hud", _game.ShiftHud.Canvas);
                _game.TidyHud = true; yield return Settle();          // a player's narrower cards hold the same words
                Check(problems, language + "/player hud", _game.ShiftHud.Canvas);
                _game.TidyHud = false; yield return Settle();
                _game.Run.Step(new LevelInput { Dt = _game.Run.Rules.TimeLimitSec, BusHealth01 = 1f });
                yield return Settle();
                Check(problems, language + "/result", _game.ShiftHud.Canvas);
            }
            CollectionAssert.IsEmpty(problems, string.Join("\n", problems));
        }

        // the language row cycles; press it until the wanted language is drawn
        IEnumerator ApplyLanguage(MenuController menu, string wanted)
        {
            int at = System.Array.IndexOf(GameSettings.Languages, wanted);
            _game.Settings.Language = GameSettings.Languages[(at + GameSettings.Languages.Length - 1) % GameSettings.Languages.Length]; _game.Settings.Save();
            menu.Flow.ShowFromSession(Screen.Settings); yield return null;
            Assert.IsTrue(menu.Flow.Navigator.SetFocus("language").IsOk);
            menu.Handle(UiAction.Confirm); yield return null;
            Assert.AreEqual(wanted, _game.Settings.EffectiveLanguage);
        }

        // every label wraps and truncates, so text that does not fit shows up as characters the generator left out
        static void CheckRowsStayOnThePanel(List<string> problems, string where, Canvas canvas)
        {
            Canvas.ForceUpdateCanvases();
            var back = canvas.GetComponentsInChildren<RectTransform>(false).FirstOrDefault(r => r.name == "back");
            if (back == null) { problems.Add(where + ": no back row"); return; }
            var row = new Vector3[4]; var panel = new Vector3[4];
            back.GetWorldCorners(row); ((RectTransform)back.parent).GetWorldCorners(panel);
            if (row[0].y < panel[0].y - 0.5f) problems.Add(where + ": Back hangs " + (panel[0].y - row[0].y) + " below the panel");
        }

        static void Check(List<string> problems, string where, Canvas canvas)
        {
            Canvas.ForceUpdateCanvases();
            foreach (var t in canvas.GetComponentsInChildren<Text>(false))
            {
                if (!t.isActiveAndEnabled || string.IsNullOrEmpty(t.text) || t.text.IndexOf('<') >= 0 || t.GetComponentInParent<InputField>() != null) continue;
                if (canvas.enabled && t.cachedTextGenerator.characterCountVisible < t.text.TrimEnd().Length)
                    problems.Add(where + " " + t.name + ": " + t.cachedTextGenerator.characterCountVisible + "/" + t.text.TrimEnd().Length + " \"" + t.text + "\"");
            }
        }
    }
}
