using System.Collections;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Meta;
using TerribleTransit.Stations;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Screen = TerribleTransit.UI.Screen;

namespace TerribleTransit.Game.PlayModeTests
{
    /// <summary>The night shift in the demo scene: its own entry, a night sky that stays, and a shift that ends only by hand.</summary>
    public class NightShiftPlayModeTests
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
            _isolated = SceneManager.CreateScene("NightShiftTest", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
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
            _game.FreeRoam = true; _game.RoadEvents = false; _game.LevelsOn = true; _game.AllLevelsOpen = true;
            _game.Menu.Reshape();
        }

        IEnumerator Spawn()
        {
            _game.SpawnBus(new Idle()); _game.WalkControls = () => default;
            yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate();
        }

        IEnumerator StartNight()
        {
            yield return Load();
            Assert.IsTrue(_game.SelectNightShift(), "offered to a player alone");
            yield return Spawn();
        }

        // stand the bus at the first stop with somebody waiting until somebody is aboard
        IEnumerator Serve()
        {
            var shift = _game.Shift;
            int stop = Enumerable.Range(0, shift.StopCount - 1).First(i => shift.Waiting(i).Count > 0);
            var spot = shift.StopSpots[stop];
            var bus = _game.Bus.Controller.Bus;
            Assert.IsTrue(bus.PlaceAt(spot.X, spot.Z, bus.YawDegrees), "the bus fits at the stop");
            float deadline = Time.time + 60f;
            while (shift.Calls == 0) { Assert.Less(Time.time, deadline, "somebody got on"); yield return new WaitForFixedUpdate(); }
        }

        string[] Rows(Screen screen) => _game.Menu.Flow.ItemsOf(screen).Select(i => i.Id).ToArray();

        [UnityTest] public IEnumerator It_Has_Its_Own_Entry_Starts_At_Night_And_Stays_There()
        {
            yield return Load();
            CollectionAssert.Contains(Rows(Screen.Levels), "level.night");
            Assert.IsTrue(_game.SelectNightShift());
            yield return Spawn();
            Assert.IsNotNull(_game.Shift.Night);
            Assert.IsTrue(_game.Roaming);
            Assert.Greater(_game.Weather.Look.Night, 0.5f);
            Assert.AreEqual(0f, _game.Weather.DayLengthSeconds, "the sun does not move");
            CollectionAssert.Contains(Rows(Screen.InShift), "endnight");
        }

        [UnityTest] public IEnumerator Choosing_Free_Drive_Afterwards_Is_An_Ordinary_Day_Again()
        {
            yield return StartNight();
            Assert.IsTrue(_game.SelectLevel(0));
            yield return Spawn();
            Assert.IsFalse(_game.NightShift);
            Assert.IsNull(_game.Shift.Night);
            Assert.Less(_game.Weather.Look.Night, 0.5f);
            CollectionAssert.DoesNotContain(Rows(Screen.InShift), "endnight");
        }

        [UnityTest] public IEnumerator The_Demo_Does_Not_Have_It()
        {
            yield return Load();
            _game.DemoMode = true;
            CollectionAssert.DoesNotContain(Rows(Screen.Levels), "level.night");
            Assert.IsFalse(_game.SelectNightShift());
        }

        [UnityTest] public IEnumerator A_Short_Night_Pays_Cash_Once_And_Books_No_Shift()
        {
            yield return StartNight();
            yield return Serve();
            int shifts = _game.Company.Shifts;
            double reputation = _game.Economy.Get(Currency.Reputation), wallet = _game.Economy.Get(Currency.Cash);
            _game.EndNightShift();
            Assert.IsTrue(_game.Shift.Finished);
            Assert.Greater(_game.ShiftCash, 0);
            double paid = _game.Economy.Get(Currency.Cash);
            Assert.Greater(paid, wallet);
            _game.EndNightShift();
            for (int i = 0; i < 10; i++) yield return new WaitForFixedUpdate();
            Assert.AreEqual(paid, _game.Economy.Get(Currency.Cash), "paid once");
            Assert.AreEqual(shifts, _game.Company.Shifts, "one call is not a shift");
            Assert.AreEqual(reputation, _game.Economy.Get(Currency.Reputation));
            CollectionAssert.DoesNotContain(Rows(Screen.InShift), "endnight");
        }

        sealed class Stopped : IBusState
        {
            public Float3 Position { get; set; }
            public Float3 Velocity => default; public Float3 LocalAcceleration => default; public Float3 LocalVelocity => default;
            public float YawDegrees => 0f; public float SpeedKph => 0f;
            public BusType Type => BusType.CityBus; public string HandlingProfileId => "default";
            public uint Tick => 0; public int RouteChunk => 0; public float RouteT => 0f;
        }

        [UnityTest] public IEnumerator A_Routes_Worth_Of_Calls_Books_A_Shift_Once()
        {
            yield return StartNight();
            var shift = _game.Shift;
            shift.Night.QuietMinSec = shift.Night.QuietMaxSec = 5f;
            // the shift alone is stepped here, stop after stop: driving there is not what is under test
            var bus = new Stopped();
            for (int visit = 0; visit < 200 && shift.Calls < shift.StopCount; visit++)
            {
                bus.Position = shift.StopSpots[visit % shift.StopCount];
                for (float t = 0f; t < 30f; t += 0.02f) shift.Tick(0.02f, 0f, 0f, bus);
            }
            Assert.GreaterOrEqual(shift.Calls, shift.StopCount);
            int shifts = _game.Company.Shifts;
            _game.EndNightShift();
            for (int i = 0; i < 10; i++) yield return new WaitForFixedUpdate();
            Assert.AreEqual(shifts + 1, _game.Company.Shifts);
        }

        [UnityTest] public IEnumerator The_Next_Night_Shift_Can_Be_Ended_Too()
        {
            yield return StartNight();
            _game.EndNightShift();
            _game.Restart();
            yield return new WaitForFixedUpdate();
            Assert.IsNotNull(_game.Shift.Night);
            CollectionAssert.Contains(Rows(Screen.InShift), "endnight");
        }

        [UnityTest] public IEnumerator A_New_Game_Forgets_The_Night_Choice()
        {
            yield return Load();
            Assert.IsTrue(_game.SelectNightShift());
            Assert.IsTrue(_game.NewGame());
            Assert.IsFalse(_game.NightShift);
        }

        [UnityTest] public IEnumerator Ending_It_At_Once_Pays_Nothing()
        {
            yield return StartNight();
            int shifts = _game.Company.Shifts;
            _game.EndNightShift();
            for (int i = 0; i < 10; i++) yield return new WaitForFixedUpdate();
            Assert.IsTrue(_game.Shift.Finished);
            Assert.AreEqual(0, _game.ShiftCash);
            Assert.AreEqual(shifts, _game.Company.Shifts);
        }
    }
}
