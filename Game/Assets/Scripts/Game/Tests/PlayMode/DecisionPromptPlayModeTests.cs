using System.Collections;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Crew;
using TerribleTransit.Events;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TerribleTransit.Game.PlayModeTests
{
    /// <summary>The shift's decisions in the demo scene: asked on the card with their options, answered, and off unless asked for.</summary>
    public class DecisionPromptPlayModeTests
    {
        sealed class Idle : IInputService
        {
            public bool Pressed(string a, PlayerId p) => false; public string GlyphFor(string a) => a;
        }

        float _scale; Scene _previous, _isolated;
        DemoGame _game;

        [SetUp] public void SetUp()
        {
            GameKeys.Reset();
            _scale = Time.timeScale; Time.timeScale = 8f; _previous = SceneManager.GetActiveScene();
            _isolated = SceneManager.CreateScene("DecisionPromptTest", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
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

        IEnumerator Drive(bool decisions)
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Demo.unity", new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics3D));
#else
            yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
#endif
            yield return null; yield return null;
            _game = Object.FindFirstObjectByType<DemoGame>();
            _game.FreeRoam = true; _game.RoadEvents = true; _game.DirectorEvents = true; _game.DecisionsOn = decisions;
            _game.SpawnBus(new Idle()); _game.WalkControls = () => default(CrewInput);
            yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate();
        }

        [UnityTest] public IEnumerator Automated_Runs_Have_No_Decisions()
        {
            yield return Drive(false);
            Assert.IsNull(_game.Happenings);
            Assert.IsNull(_game.OpenCall);
        }

        [UnityTest] public IEnumerator A_Decision_Is_Asked_With_Its_Options_And_Answered()
        {
            yield return Drive(true);
            Assert.IsNotNull(_game.Happenings);
            float deadline = Time.time + 150f;
            while (_game.OpenCall == null) { Assert.Less(Time.time, deadline, "a decision is offered"); yield return new WaitForFixedUpdate(); }
            var call = _game.OpenCall;
            Assert.AreEqual(DecisionPhase.Offered, call.Phase);
            string text = _game.CallText();
            for (int i = 0; i < call.Spec.Options.Length; i++) StringAssert.Contains((i + 1) + ". ", text);
            StringAssert.DoesNotContain("decision.", text, "every line has its words");
            _game.NextCallChoice();
            Assert.AreEqual(1 % call.Spec.Options.Length, _game.CallChoice);
            var answer = _game.AnswerCall();
            Assert.IsTrue(answer.IsOk, answer.Detail);
            Assert.AreNotEqual(DecisionPhase.Offered, call.Phase);
            Assert.IsNotEmpty(_game.CallText(), "the card shows the work or the outcome");
        }
    }
}
