using System.Collections;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Crew;
using TerribleTransit.Stations;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TerribleTransit.Game.PlayModeTests
{
    /// <summary>The extra station buttons in the demo scene: crew is reported to the shift, Q/B work the entertainer's PA and genre, K the supervisor's rest call, and the host shows the Needs Board.</summary>
    public class StationWiringPlayModeTests
    {
        sealed class Idle : IInputService, IAxisInputSource
        {
            public bool Pressed(string a, PlayerId p) => false; public string GlyphFor(string a) => a;
            public float Axis(string a, PlayerId p) => 0f;
        }

        static readonly PlayerId Mate = new PlayerId(2);
        float _scale; Scene _previous, _isolated;
        DemoGame _game;

        [SetUp] public void SetUp()
        {
            GameKeys.Reset();
            _scale = Time.timeScale; Time.timeScale = 4f; _previous = SceneManager.GetActiveScene();
            _isolated = SceneManager.CreateScene("StationWiringTest", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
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
            _game.SpawnBus(new Idle()); _game.WalkControls = () => default(CrewInput);
            yield return new WaitForSeconds(0.3f);
            Assert.IsFalse(_game.Menu != null && _game.Menu.Blocking, "a menu would swallow the keys");
        }

        static IEnumerator Press(KeyCode key) { GameKeys.Press(key); yield return null; yield return null; }

        [UnityTest] public IEnumerator Entertainer_PA_And_Genre_Keys_Reach_The_Shift()
        {
            yield return Load();
            _game.TakeStationFor(_game.Me, StationId.Entertainer);
            Assert.AreEqual(StationId.Entertainer, _game.Station);
            yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate();
            Assert.AreEqual(_game.Me, _game.Shift.CrewAt(StationId.Entertainer), "the manned station is reported to the shift");

            // The shift starts with the radio already on, so one press cycles Radio -> Karaoke. Either is a music mode, which is what keeps the genre.
            var start = _game.Shift.Entertainer.Mode;
            _game.StationAction();
            Assert.AreNotEqual(start, _game.Shift.Entertainer.Mode, "the action cycles the music mode");
            Assert.AreNotEqual(EntertainerMode.Off, _game.Shift.Entertainer.Mode, "and stays in a music mode");
            int genre = _game.Shift.Entertainer.Genre;
            yield return Press(KeyCode.B);
            Assert.AreEqual((genre + 1) % 5, _game.Shift.Entertainer.Genre, "B: next genre");

            var moods = new float[_game.Shift.Sim.Agents.Count];
            for (int i = 0; i < moods.Length; i++) moods[i] = _game.Shift.Sim.Agents[i].Mood;
            yield return Press(KeyCode.Q);
            Assert.AreEqual(EntertainerMode.PA, _game.Shift.Entertainer.Mode, "Q: PA on air");
            for (int i = 0; i < moods.Length && i < _game.Shift.Sim.Agents.Count; i++)
                Assert.GreaterOrEqual(_game.Shift.Sim.Agents[i].Mood, moods[i], "the PA does not lower anyone's mood");
            Assert.IsFalse(_game.Shift.PaAction().IsOk, "the PA is cooling down after the key");
            yield return new WaitForSecondsRealtime(0.25f);          // the HUD text is rebuilt ten times a second
            StringAssert.Contains(_game.Text("game.help.entertainer_extra"), _game.ShiftHud.BoardText, "the keys are shown on the host");
        }

        [UnityTest] public IEnumerator Supervisor_Rest_Key_Rests_The_Most_Tired_And_Shows_The_Needs_Board()
        {
            yield return Load();
            _game.TakeStationFor(Mate, StationId.Mechanic);
            _game.TakeStationFor(_game.Me, StationId.Supervisor);
            Assert.AreEqual(StationId.Supervisor, _game.Station);
            yield return new WaitForSeconds(4f);
            Assert.AreEqual(Mate, _game.Shift.CrewAt(StationId.Mechanic));
            Assert.Greater(_game.Shift.Fatigue(StationId.Mechanic), 0f, "manning tires the crew");
            Assert.LessOrEqual(_game.Shift.Supervisor.RestCooldown, 0f, "rest call ready before the key");

            yield return Press(KeyCode.K);
            Assert.Greater(_game.Shift.Supervisor.RestCooldown, 0f, "K: the rest call went out and is cooling down");
            Assert.IsFalse(_game.Shift.RestCallAction().IsOk, "rest call cooldown");

            yield return new WaitForSecondsRealtime(0.25f);          // the HUD text is rebuilt ten times a second
            StringAssert.Contains(_game.Text("hud.needs.title"), _game.ShiftHud.BoardText, "the Needs Board is on the host's supervisor panel");
        }
    }
}
