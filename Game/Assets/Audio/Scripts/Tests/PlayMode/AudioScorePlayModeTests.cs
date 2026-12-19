using System.Collections;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Crew;
using TerribleTransit.Game;
using TerribleTransit.Stations;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TerribleTransit.Audio.PlayModeTests
{
    /// <summary>
    /// H03: the game drives the music candidates: theme by place, layers by the chaos level. Nothing here waits for a fade or a bar, so
    /// the speed of the machine does not matter; the candidate switch is turned on by the test only and nothing is audible in automated runs.
    /// </summary>
    public class AudioScorePlayModeTests
    {
        sealed class Idle : IInputService, IAxisInputSource
        {
            public bool Pressed(string a, PlayerId p) => false; public string GlyphFor(string a) => a;
            public float Axis(string a, PlayerId p) => 0f;
        }

        float _scale; Scene _previous, _isolated; DemoGame _game;

        [SetUp] public void SetUp()
        {
            _scale = Time.timeScale; Time.timeScale = 1f; _previous = SceneManager.GetActiveScene();
            _isolated = SceneManager.CreateScene("AudioScoreTest", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.SetActiveScene(_isolated);
        }

        [UnityTearDown] public IEnumerator TearDown()
        {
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
            _game.Depot.Enabled = false;
            _game.SpawnBus(new Idle()); _game.WalkControls = () => default(CrewInput);
            yield return null;
        }

        [Test] public void Each_Theme_Layer_Is_Triggered_By_The_Chaos_Level()
        {
            var go = new GameObject("score-test");
            try
            {
                var music = CandidateMusic.Create(go.transform);
                Assume.That(CandidateAudio.Load(CandidateAudio.MusicFile(MusicTheme.Garage, 0)) != null, "the candidate files are not in this checkout (Git LFS)");
                void Run(float chaos, int layers)
                {
                    for (int i = 0; i < 180; i++) music.Tick(true, 1f / 60f, chaos, MusicTheme.Garage, 1f, false);
                    for (int l = 0; l < MusicDirector.LayerCount; l++) Assert.AreEqual(l < layers ? 1f : 0f, music.Director.StemGain(false, l, 1f), 1e-3f, "layer " + l + " at chaos " + chaos);
                }
                Run(0f, 1); Run(0.3f, 2); Run(0.55f, 3); Run(0.8f, 4); Run(0f, 1);
                music.ChaosFloor = 0.55f; Run(0f, 3);
                Assert.AreEqual(0, music.MissingThemes);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test] public void Route_Folders_And_Line_Ids_Pick_Their_Region()
        {
            Assert.AreEqual(MusicTheme.RegionUrban, CandidateAudio.ThemeOfRoute("Stage1/RouteA_DowntownLoop"));
            foreach (var hills in new[] { "Stage1/RouteB_HillRoad", "Stage2/RouteD_Ridge", "Stage3/RouteE_Quarry", "hill", "ridge", "quarry" }) Assert.AreEqual(MusicTheme.RegionHills, CandidateAudio.ThemeOfRoute(hills), hills);
            foreach (var coast in new[] { "Stage2/RouteC_Harbour", "Stage4/RouteF_Intercity", "harbour", "intercity" }) Assert.AreEqual(MusicTheme.RegionHighway, CandidateAudio.ThemeOfRoute(coast), coast);
        }

        [UnityTest] public IEnumerator The_Game_Picks_Garage_And_Results_And_Feeds_The_Chaos_Level()
        {
            yield return Load();
            Assert.IsNull(_game.CandidateMusicPlayer, "off by default");
            _game.MusicCandidates = true;
            yield return null; yield return null;
            var music = _game.CandidateMusicPlayer;
            Assert.IsNotNull(music);
            Assert.AreEqual(MusicTheme.RegionUrban, music.Requested);

            _game.Runner.ForceStart("fog_bank"); _game.Runner.ForceStart("ice_patch");
            yield return null; yield return null;
            Assert.Greater(_game.ChaosLevel, 0f);
            Assert.AreEqual(_game.ChaosLevel, music.Chaos, 1e-6f, "the director is given the game's chaos level");

            _game.Menu.Flow.ShowFromSession(TerribleTransit.UI.Screen.Results);
            yield return null; yield return null;
            Assert.AreEqual(MusicTheme.Results, music.Requested);
            Assert.IsTrue(music.KeepPlaying, "the results page does not pause its own music");
            _game.Menu.Flow.ShowFromSession(TerribleTransit.UI.Screen.InShift);
            yield return null; yield return null;

            _game.Depot.Enabled = true; _game.Depot.EnterSolo();
            yield return null; yield return null;
            Assert.IsTrue(_game.InDepot);
            Assert.AreEqual(MusicTheme.Garage, music.Requested);
            Assert.AreEqual(0f, music.Chaos, "the depot is calm");

            _game.MusicCandidates = false;
            yield return null;
            Assert.AreEqual(0, music.ActiveSources, "switching off in the depot stops every stem");
            Assert.IsFalse(_game.Audio.ScoreSounding);
        }
    }
}
