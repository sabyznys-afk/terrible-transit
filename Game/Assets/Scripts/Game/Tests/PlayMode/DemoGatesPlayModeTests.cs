using System.Collections;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Levels;
using TerribleTransit.Meta;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Screen = TerribleTransit.UI.Screen;

namespace TerribleTransit.Game.PlayModeTests
{
    /// <summary>K08: what a demo does not have is not offered by the menus and cannot be taken through the game either.</summary>
    public class DemoGatesPlayModeTests
    {
        Scene _previous, _isolated;

        [SetUp] public void SetUp()
        {
            _previous = SceneManager.GetActiveScene();
            _isolated = SceneManager.CreateScene("DemoGatesTest", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.SetActiveScene(_isolated);
        }

        [UnityTearDown] public IEnumerator TearDown()
        {
            SceneManager.SetActiveScene(_previous);
            var demo = SceneManager.GetSceneByPath("Assets/Scenes/Demo.unity");
            if (demo.isLoaded) yield return SceneManager.UnloadSceneAsync(demo);
            yield return SceneManager.UnloadSceneAsync(_isolated);
        }

        [UnityTest] public IEnumerator A_Demo_Offers_The_City_Bus_Only_And_No_Upgrades_Routes_Or_Multiplayer()
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Demo.unity", new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics3D));
#else
            yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
#endif
            yield return null; yield return null;
            var game = Object.FindFirstObjectByType<DemoGame>(); var menu = game.Menu;
            game.ShopOpen = true;
            game.DemoMode = true;

            var title = menu.Flow.ItemsOf(Screen.Title).Select(i => i.Id).ToArray();
            CollectionAssert.DoesNotContain(title, "routes");
            CollectionAssert.DoesNotContain(title, "host");
            CollectionAssert.DoesNotContain(title, "join");
            int city = DepotCatalog.BusIndexOf(Garage.StarterBus);
            CollectionAssert.AreEqual(new[] { "bus." + city, "back" }, menu.Flow.ItemsOf(Screen.Garage).Select(i => i.Id).ToArray());
            CollectionAssert.AreEqual(new[] { "back" }, menu.Flow.ItemsOf(Screen.Upgrades).Select(i => i.Id).ToArray());

            Assert.IsFalse(game.ContractsOpen);
            Assert.IsFalse(game.SelectContract(0));
            int other = (city + 1) % DepotCatalog.Buses.Count;
            Assert.IsNotNull(game.TryTakeBus(other), "refused");
            game.ApplySelection(other, 0);
            Assert.AreEqual(city, game.ShiftBus);
            string before = game.Shop.Write();
            game.TryBuyUpgrade(default(UpgradeKind));
            Assert.AreEqual(before, game.Shop.Write(), "nothing bought");
        }
    }
}
