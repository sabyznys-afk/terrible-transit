using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TerribleTransit.Game.PlayModeTests
{
    /// <summary>People on the pavements and oncoming cars (DR-0027): the plan on its own, then on the demo scene.</summary>
    public class PlayedCityLifePlayModeTests
    {
        Scene _previous, _isolated;
        DemoGame _game;

        [SetUp] public void SetUp()
        {
            _previous = SceneManager.GetActiveScene();
            _isolated = SceneManager.CreateScene("PlayedCityLifeTest", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.SetActiveScene(_isolated);
        }

        [UnityTearDown] public IEnumerator TearDown()
        {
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

        [Test] public void Walkers_Keep_To_The_Pavement_And_Cars_To_The_Other_Lane()
        {
            const float route = 1800f;
            for (int i = 0; i < CityLifePlan.Walkers(route); i++)
            {
                var m = CityLifePlan.Walker(i);
                Assert.GreaterOrEqual(Mathf.Abs(m.X), CityLifePlan.WalkInnerX); Assert.LessOrEqual(Mathf.Abs(m.X), CityGround.RoadHalfM + CityGround.WalkWidthM - 0.4f);
                Assert.That(CityLifePlan.Along(m, 1000f, route), Is.InRange(0f, route));
            }
            var sides = Enumerable.Range(0, 40).Select(i => CityLifePlan.Walker(i).Direction).Distinct().Count();
            Assert.AreEqual(2, sides, "they go both ways");
            for (int i = 1; i < CityLifePlan.Cars(route); i++)
            {
                float gap = Mathf.Repeat(CityLifePlan.Along(CityLifePlan.Car(i), 33f, route) - CityLifePlan.Along(CityLifePlan.Car(i - 1), 33f, route), route);
                Assert.Greater(gap, 10f, "no car inside the one ahead");
            }
        }

        [UnityTest] public IEnumerator Automated_Runs_Have_An_Empty_Street()
        {
            yield return Load();
            Assert.IsFalse(_game.CityLifeOn);
            yield return null;
            Assert.IsNull(_game.Life);
        }

        [UnityTest] public IEnumerator The_Street_Has_People_Walking_And_Cars_Coming_The_Other_Way()
        {
            yield return Load();
            _game.CityLifeOn = true;
            yield return null; yield return null;
            Assert.IsNotNull(_game.Life);
            Assert.Greater(_game.Life.WalkersShown, 5, "people about");
            Assert.LessOrEqual(_game.Life.WalkersShown, 30, "and not the whole town");
            Assert.Greater(_game.Life.CarsShown, 0, "traffic");
            var walker = _game.Life.Walkers.First(); var car = _game.Life.Cars.First();
            var before = walker.position; var carBefore = car.position;
            float end = Time.time + 1f;
            while (Time.time < end) yield return null;
            Assert.Greater(Vector3.Distance(before, walker.position), 0.5f, "the walker walks");
            Assert.Greater(Vector3.Distance(carBefore, car.position), 5f, "the car drives");
            Assert.Less(Vector3.Dot(car.forward, _game.BusVisual.forward), 0f, "towards us");
            foreach (var t in _game.Life.Walkers.Concat(_game.Life.Cars)) Assert.IsFalse(t.GetComponentsInChildren<Collider>().Any(c => c.enabled), "pictures only");

            _game.CityLifeOn = false;
            yield return null;
            Assert.IsNull(_game.Life, "switched off, gone");
        }
    }
}
