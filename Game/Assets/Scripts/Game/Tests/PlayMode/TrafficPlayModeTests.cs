using System.Collections;
using System.IO;
using NUnit.Framework;
using TerribleTransit.Traffic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TerribleTransit.Game.PlayModeTests
{
    /// <summary>Civilian traffic on the demo scene, with pictures of it written to Game/Logs/traffic.</summary>
    public class TrafficPlayModeTests
    {
        Scene _previous, _isolated;
        DemoGame _game;

        [SetUp] public void SetUp()
        {
            _previous = SceneManager.GetActiveScene();
            _isolated = SceneManager.CreateScene("TrafficTest", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.SetActiveScene(_isolated);
        }

        [UnityTearDown] public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            SceneManager.SetActiveScene(_previous);
            var demo = SceneManager.GetSceneByPath("Assets/Scenes/Demo.unity");
            if (demo.isLoaded) yield return SceneManager.UnloadSceneAsync(demo);
            yield return SceneManager.UnloadSceneAsync(_isolated);
        }

        IEnumerator Load()
        {
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Demo.unity", new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics3D));
            yield return null; yield return null;
            _game = Object.FindFirstObjectByType<DemoGame>();
        }

        [UnityTest] public IEnumerator Automated_Runs_Have_No_Traffic()
        {
            yield return Load();
            Assert.IsFalse(_game.TrafficOn);
            yield return null;
            Assert.IsNull(_game.Traffic);
        }

        [UnityTest] public IEnumerator Traffic_Drives_Keeps_Apart_And_Is_Pictured()
        {
            yield return Load();
            _game.TrafficOn = true; _game.CityLifeOn = true; _game.TrafficWanted = TrafficDensity.Rush;
            yield return null; yield return null;
            var traffic = _game.Traffic;
            Assert.IsNotNull(traffic, "traffic is there");
            Assert.Greater(traffic.Sim.Vehicles.Count, 4);
            Assert.Greater(traffic.Shown, 0);
            Debug.Log($"TRAFFIC vehicles={traffic.Sim.Vehicles.Count} shown={traffic.Shown} stopLines={traffic.Sim.StopLines.Count}");
            Assert.AreEqual(0, _game.Life.CarsShown, "the old scenery cars make way");

            yield return Run(traffic, 3f);
            Picture("chase", null);
            Picture("above", _game.BusVisual);
            yield return Run(traffic, 40f);
            Picture("later_chase", null);
            Picture("later_above", _game.BusVisual);
            Assert.AreEqual(0, _game.TrafficHits, "nothing drives into a standing bus");

            _game.TrafficOn = false;
            yield return null;
            Assert.IsNull(_game.Traffic, "switched off, gone");
        }

        [UnityTest] public IEnumerator Free_Driving_Has_Traffic_Too()
        {
            yield return Load();
            _game.TrafficOn = true; _game.FreeRoam = true; _game.TrafficWanted = TrafficDensity.Rush;
            _game.Restart();                        // free driving takes effect with the next bus
            yield return null; yield return null;
            Assert.IsTrue(_game.Roaming);
            Assert.IsNotNull(_game.Traffic, "traffic is there");
            Assert.Greater(_game.Traffic.Sim.Vehicles.Count, 4);
            yield return Run(_game.Traffic, 30f);
            Assert.AreEqual(0, _game.TrafficHits, "nothing drives into a standing bus");
        }

        // game seconds at four times speed, looking for one vehicle inside another all the way
        static IEnumerator Run(TrafficView traffic, float seconds)
        {
            Time.timeScale = 4f;
            float end = Time.time + seconds;
            while (Time.time < end)
            {
                var all = traffic.Sim.Vehicles;
                for (int i = 0; i < all.Count; i++)
                    for (int j = i + 1; j < all.Count; j++)
                        Assert.IsFalse(Mathf.Abs(all[i].X - all[j].X) < (all[i].Spec.Width + all[j].Spec.Width) * 0.5f - 0.05f
                                       && Mathf.Abs(all[i].S - all[j].S) < (all[i].Spec.Length + all[j].Spec.Length) * 0.5f - 0.05f,
                                       $"{all[i].Kind} and {all[j].Kind} overlap at {all[i].S:0.0}");
                yield return null;
            }
            Time.timeScale = 1f;
        }

        // the game's camera as it is, or from above and behind the bus looking along the street
        void Picture(string name, Transform above)
        {
            var camera = _game.Camera;
            var position = camera.transform.position; var rotation = camera.transform.rotation; var target = camera.targetTexture;
            if (above != null)
            {
                camera.transform.position = above.position - above.forward * 28f + Vector3.up * 22f - above.right * 4f;
                camera.transform.LookAt(above.position + above.forward * 25f);
            }
            var rt = new RenderTexture(1600, 900, 24) { antiAliasing = 4 }; camera.targetTexture = rt; camera.Render();
            var old = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); tex.Apply();
            RenderTexture.active = old; camera.targetTexture = target;
            camera.transform.SetPositionAndRotation(position, rotation);
            string dir = Path.Combine(Application.dataPath, "../Logs/traffic");
            Directory.CreateDirectory(dir); File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            Object.Destroy(tex); rt.Release(); Object.Destroy(rt);
        }
    }
}
