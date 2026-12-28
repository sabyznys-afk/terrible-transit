using System.Collections;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Passengers;
using TerribleTransit.Stations;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using TerribleTransit.Crew;

namespace TerribleTransit.Game.PlayModeTests
{
    /// <summary>Trouble on board in the running game: walk up and deal with it, or pay for leaving it.</summary>
    public class IncidentPlayModeTests
    {
        static readonly PlayerId Mate = new PlayerId(2);
        const int Sick = 901, Other = 902;
        float _scale; Scene _previous, _isolated;
        DemoGame _game;

        [SetUp] public void SetUp()
        {
            GameKeys.Reset(); _away = 0.6f;              // NUnit keeps the fixture between tests
            _scale = Time.timeScale; Time.timeScale = 4f; _previous = SceneManager.GetActiveScene();
            _isolated = SceneManager.CreateScene("IncidentTest", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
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

        float _away;

        IEnumerator Load()
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Demo.unity", new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.None));
#endif
            yield return null; yield return null;
            _game = Object.FindFirstObjectByType<DemoGame>();
            _game.SpawnBus(new Idle()); _game.WalkControls = () => default(CrewInput);
            yield return new WaitForSeconds(0.3f);
            _game.IncidentHazard = 0f;                       // only what a test starts, unless it says otherwise
            foreach (var id in new[] { Sick, Other }) Assert.IsTrue(_game.Shift.Sim.Add(new PassengerAgent(id, "carl", ArchetypeRuleCards.Create("carl"))).IsOk);
            // where the passengers are is the test's to say: beside the local player, or out of reach
            _game.PassengerPlace = id => _game.Roster.TryGet(_game.Me, out var me) ? (true, me.X, me.Z + (id == Sick ? _away : 4f)) : (false, 0f, 0f);
        }

        float Mood(int id) => _game.Shift.Sim.Agents.First(a => a.Id == id).Mood;

        [UnityTest] public IEnumerator Walking_Up_And_Pressing_Action_Settles_It()
        {
            yield return Load();
            _game.TakeStationFor(_game.Me, StationId.Mechanic);
            Assert.IsTrue(_game.IncidentBoard.Start(IncidentKind.Sick, Sick));
            yield return new WaitForFixedUpdate();
            var line = _game.Incidents.Single();
            Assert.AreEqual("incident.name.sick", line.NameKey); Assert.AreEqual(StationId.Mechanic, line.Who); Assert.IsFalse(line.Urgent);
            int before = _game.Stats().Mistakes;

            _game.StationAction();
            yield return new WaitForSeconds(IncidentRules.For(IncidentKind.Sick).Work * 0.5f + 0.5f);      // the mechanic's own job: half the time
            Assert.IsEmpty(_game.Incidents, "settled");
            Assert.AreEqual(1, _game.IncidentsSettled);
            Assert.AreEqual(before, _game.Stats().Mistakes);
        }

        [UnityTest] public IEnumerator Out_Of_Reach_The_Button_Does_What_It_Always_Did()
        {
            yield return Load();
            _away = 3f;
            _game.TakeStationFor(_game.Me, StationId.Entertainer);
            _game.IncidentBoard.Start(IncidentKind.LoudTalker, Sick);
            yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate();
            var mode = _game.Shift.Entertainer.Mode;
            _game.StationAction();
            Assert.AreNotEqual(mode, _game.Shift.Entertainer.Mode);
            yield return new WaitForSeconds(4f);
            Assert.AreEqual(1, _game.Incidents.Count, "nobody went there");
        }

        [UnityTest] public IEnumerator Left_Alone_It_Is_A_Mistake_And_The_Bus_Sours()
        {
            yield return Load();
            _game.TakeStationFor(Mate, StationId.Conductor);                 // two aboard: no extra patience
            _game.IncidentBoard.Start(IncidentKind.Argument, Sick);
            yield return new WaitForFixedUpdate();
            int before = _game.Stats().Mistakes;
            yield return new WaitForSeconds(IncidentRules.For(IncidentKind.Argument).Patience - 2f);
            Assert.AreEqual(before, _game.Stats().Mistakes, "still time");
            float mood = Mood(Other);
            yield return new WaitForSeconds(3f);
            Assert.AreEqual(before + 1, _game.Stats().Mistakes);
            Assert.Less(Mood(Other), mood - 0.05f, "everybody else is fed up");
            Assert.IsTrue(_game.Incidents.Single().Urgent);
        }

        [UnityTest] public IEnumerator The_Driver_Cannot_Deal_With_It()
        {
            yield return Load();
            _game.TakeStationFor(_game.Me, StationId.Driver);
            _game.IncidentBoard.Start(IncidentKind.Sick, Sick);
            yield return new WaitForFixedUpdate();
            _game.StationAction();
            yield return new WaitForSeconds(IncidentRules.For(IncidentKind.Sick).Work + 1f);
            Assert.AreEqual(1, _game.Incidents.Count);
        }

        [UnityTest] public IEnumerator A_Hazardous_Shift_Starts_Them_And_A_Calm_One_Does_Not()
        {
            yield return Load();
            yield return new WaitForSeconds(50f);
            Assert.IsEmpty(_game.Incidents);
            _game.IncidentHazard = 1f;
            for (float t = 0f; t < 60f && _game.Incidents.Count == 0; t += Time.deltaTime) yield return null;
            Assert.IsNotEmpty(_game.Incidents);
        }

        [Test] public void Every_Incident_Has_Its_Words_In_All_Eight_Languages()
        {
            var keys = System.Enum.GetValues(typeof(IncidentKind)).Cast<IncidentKind>()
                .SelectMany(k => new[] { DemoGame.IncidentNameKey(k), DemoGame.IncidentActionKey(k) })
                .Concat(new[] { "incident.started", "incident.attending", "incident.settled", "incident.ignored" }).ToList();
            foreach (var language in new[] { "cs", "de", "en", "es", "fr", "pt-BR", "ru", "zh-Hans" })
            {
                var table = System.IO.File.ReadAllText($"Assets/UI/Localization/Tables/{language}.txt");
                foreach (var key in keys) StringAssert.Contains("\n" + key + " = ", table, language);
            }
        }

        sealed class Idle : IInputService, IAxisInputSource
        {
            public bool Pressed(string a, PlayerId p) => false; public string GlyphFor(string a) => a;
            public float Axis(string a, PlayerId p) => 0f;
        }
    }
}
