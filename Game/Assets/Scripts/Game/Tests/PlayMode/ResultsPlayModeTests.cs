using System.Collections;
using System.IO;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Stations;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TerribleTransit.Game.PlayModeTests
{
    /// <summary>The end of a route in the demo scene: the shift is judged, booked once, shown, and a new shift starts clean.</summary>
    public class ResultsPlayModeTests
    {
        sealed class Throttle : IInputService, IAxisInputSource
        {
            public bool Pressed(string a, PlayerId p) => false; public string GlyphFor(string a) => a;
            public float Axis(string a, PlayerId p) => a == DriverActions.Throttle ? 1f : 0f;
        }

        float _scale; Scene _previous, _isolated;

        [SetUp] public void SetUp()
        {
            _scale = Time.timeScale; _previous = SceneManager.GetActiveScene();
            _isolated = SceneManager.CreateScene("ResultsTest", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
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

        [UnityTest] public IEnumerator Finishing_The_Route_Judges_The_Shift_Once_And_Shows_It()
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Demo.unity", new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics3D));
#else
            yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
#endif
            yield return null; yield return null;
            var game = Object.FindFirstObjectByType<DemoGame>();
            Assert.IsFalse(game.KeepProgress, "tests must not touch the player's saved company");
            game.SpawnBus(new Throttle());
            Assert.AreEqual(0, game.ShiftStars); Assert.AreEqual("", game.Summary());

            Time.timeScale = 10f;
            float end = Time.time + 600f;
            while (!game.Shift.Finished) { Assert.Less(Time.time, end, "route finished (bus at " + game.BusDistance + " m)"); yield return null; }
            float settle = Time.time + 3f; while (Time.time < settle) yield return null;

            // driving straight past every stop is the worst shift there is
            Assert.AreEqual(1, game.ShiftStars);
            Assert.AreEqual(Progression.Cash(0, game.Stats()), game.ShiftCash);
            Assert.AreEqual(1, game.Company.Shifts, "booked exactly once");
            Assert.AreEqual(game.ShiftCash, game.Company.Cash);
            StringAssert.Contains("1", game.Summary());
            StringAssert.Contains(game.Text("game.result.cash").Replace("{0}", game.ShiftCash.ToString()), game.Summary());
            Assert.AreEqual(game.ShiftCash, game.Economy.Get(TerribleTransit.Contracts.Currency.Cash), "the wallet was paid once");
            Assert.AreEqual(game.ShiftStars, game.Economy.StarsRolling);
            StringAssert.Contains(game.Text("game.result.wallet").Replace("{0}", game.ShiftCash.ToString()).Replace("{1}", ((float)game.ShiftStars).ToString("0.0")), game.Summary());
            Progression.Parts(game.Stats(), out int ps, out int pk, out int pc, out int pq);
            StringAssert.Contains(game.Text("game.result.parts").Replace("{0}", ps.ToString()).Replace("{1}", pk.ToString()).Replace("{2}", pc.ToString()).Replace("{3}", pq.ToString()), game.Summary(), "the screen says why");
            Assert.AreEqual(0, ps, "nothing was served");
            Picture(game, "results");
            StringAssert.Contains(game.Text("game.summary.title"), game.Summary());
            game.ShiftHud.Networked = true;
            game.ShiftHud.Render(game.View, game.Me, game.Station, new System.Collections.Generic.Dictionary<ulong, string>(), DemoShift.Capacity, 0f, "");
            StringAssert.Contains(game.Text("game.summary.title_net"), game.Summary(), "nobody is told to press R in a network shift");

            game.Restart(); yield return null; yield return null;
            Assert.AreEqual(0, game.ShiftStars, "the new shift is not judged yet");
            Assert.AreEqual(1, game.Company.Shifts, "the company remembers the old one");
        }

        static void Picture(DemoGame game, string name)
        {
            var camera = game.Camera; var canvas = game.HelpCanvas;
            var rt = new RenderTexture(1280, 800, 24); camera.targetTexture = rt;
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 1f;
            Canvas.ForceUpdateCanvases(); camera.Render();
            var old = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(1280, 800, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1280, 800), 0, 0); tex.Apply();
            RenderTexture.active = old; camera.targetTexture = null; canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "docs", "img", "results"));
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), tex.EncodeToPNG());
            Object.Destroy(tex); rt.Release(); Object.Destroy(rt);
        }
    }
}
