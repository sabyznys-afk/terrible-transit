using System.Collections;
using System.IO;
using System.Linq;
using System.Net;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Screen = TerribleTransit.UI.Screen;

namespace TerribleTransit.Game.PlayModeTests
{
    /// <summary>The depot on the demo scene: alone, and as a host with a client over loopback UDP (G08 prototype).</summary>
    public class DepotPlayModeTests
    {
        Scene _previous, _isolated;

        static IEnumerator Until(System.Func<bool> done, string what, float seconds = 10f)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!done()) { Assert.Less(Time.realtimeSinceStartup, end, "timed out: " + what); yield return null; }
        }

        IEnumerator Load(int copies)
        {
            _previous = SceneManager.GetActiveScene();
            _isolated = SceneManager.CreateScene("DepotTest", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.SetActiveScene(_isolated);
            for (int i = 0; i < copies; i++)
            {
#if UNITY_EDITOR
                yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Demo.unity", new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics3D));
#else
                yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
#endif
            }
            yield return null; yield return null;
        }

        static void Choose(DemoGame game, string item)
        {
            Assert.IsTrue(game.Menu.Flow.Navigator.SetFocus(item).IsOk, "no button '" + item + "' on " + game.Menu.Flow.Current);
            game.Menu.Handle(UiAction.Confirm);
        }

        /// <summary>Stand at a place, open its list, press the row with this label index.</summary>
        static void Pick(DemoGame game, DepotSpotKind place, int row)
        {
            var depot = game.Depot;
            depot.StandAt(place);
            depot.Open(place);
            Assert.IsTrue(depot.Screen.Modal, place + " opens a list");
            depot.Screen.Move(row - depot.Screen.Focus);
            Assert.AreEqual(row, depot.Screen.Focus);
            depot.Screen.Confirm();
        }

        [UnityTest] public IEnumerator Automated_Runs_Skip_The_Depot_So_Older_Tests_Still_Start_In_The_Shift()
        {
            yield return Load(1);
            var game = Object.FindFirstObjectByType<DemoGame>();
            Assert.IsFalse(game.Depot.Enabled, "batch mode and -tt runs go straight into the shift");
            game.Menu.Flow.ShowFromSession(Screen.Title); yield return null;
            Choose(game, "solo"); yield return null; yield return null;
            Assert.IsFalse(game.InDepot); Assert.IsFalse(game.Menu.Open);
            Assert.AreEqual(16, game.Stops.Count, "the default shift is the full line");
        }

        [UnityTest] public IEnumerator Solo_Walks_The_Yard_Chooses_Bus_And_Line_And_Starts()
        {
            yield return Load(1);
            var game = Object.FindFirstObjectByType<DemoGame>();
            game.Depot.Enabled = true;
            game.Menu.Flow.ShowFromSession(Screen.Title); yield return null;
            Choose(game, "solo"); yield return null; yield return null;

            var depot = game.Depot;
            Assert.IsTrue(game.InDepot); Assert.IsFalse(game.Menu.Open, "no menu in the yard"); Assert.AreEqual(1, depot.State.Count); Assert.IsTrue(depot.State.CanStart, "alone the ready check is trivial");
            Assert.IsFalse(game.BusVisual.gameObject.activeInHierarchy, "the shift world waits behind the depot");
            Assert.IsFalse(game.ShiftHud.Canvas.enabled, "no shift HUD in the yard");
            Assert.AreEqual(3, game.Catalog.Count);

            // walking moves the body, and the camera follows it
            var before = depot.Local; depot.MoveSource = () => new Vector2(0.7f, 0.7f);
            yield return Until(() => depot.Local.Z > before.Z + 2f, "the body walks");
            depot.MoveSource = null; yield return null;
            Assert.IsTrue(game.Depot.World.IsFree(depot.Local.X, depot.Local.Z));
            Assert.Less(Vector3.Distance(game.Camera.transform.position, new Vector3(depot.Local.X, 9.5f, depot.Local.Z - 12f)), 20f);

            // the route board: the express (line 3), the bus bay: the minibus placeholder
            depot.StandAt(DepotSpotKind.RouteBoard); yield return null;
            Assert.IsTrue(depot.Near.HasValue && depot.Near.Value.Kind == DepotSpotKind.RouteBoard);
            Pick(game, DepotSpotKind.RouteBoard, 2); Assert.AreEqual(2, depot.State.Route);
            StringAssert.Contains("Express", depot.Screen.Items[2].Label); Assert.IsTrue(depot.Screen.Items[2].Chosen);
            depot.Screen.Close();
            Pick(game, DepotSpotKind.BusBay, 1); Assert.AreEqual(1, depot.State.Bus);
            StringAssert.Contains("*", depot.Screen.Items[1].Label, "a placeholder is marked in the list");
            depot.Screen.Close();

            // the dispatcher starts the shift with what was chosen
            depot.StandAt(DepotSpotKind.Dispatch); depot.Open(DepotSpotKind.Dispatch);
            depot.Screen.Move(0); Assert.IsTrue(depot.Screen.Items[0].Enabled); depot.Screen.Confirm();
            yield return null; yield return null;
            Assert.IsFalse(game.InDepot, "the shift began"); Assert.IsFalse(game.Menu.Open);
            Assert.AreEqual(2, game.ShiftRoute); Assert.AreEqual(BusType.Minibus, DepotCatalog.Buses[game.ShiftBus].Type);
            Assert.AreEqual(8, game.Stops.Count, "the express serves every second stop"); Assert.AreEqual(8, game.Shift.StopCount);
            Assert.AreEqual(1800f, game.Route.TotalLengthMeters, 1f);
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.IsTrue(game.BusVisual.gameObject.activeInHierarchy); Assert.IsTrue(game.ShiftHud.Canvas.enabled);
        }

        [UnityTest] public IEnumerator Solo_Short_Line_Is_Half_The_Road_And_The_Pause_Menu_Returns_To_The_Depot()
        {
            yield return Load(1);
            var game = Object.FindFirstObjectByType<DemoGame>();
            game.Depot.Enabled = true;
            game.Menu.Flow.ShowFromSession(Screen.Title); yield return null;
            Choose(game, "solo"); yield return null; yield return null;
            Pick(game, DepotSpotKind.RouteBoard, 1); game.Depot.Screen.Close();
            Assert.IsTrue(game.Depot.StartShift()); yield return null; yield return null;
            Assert.IsFalse(game.InDepot);
            Assert.AreEqual(900f, game.Route.TotalLengthMeters, 1f); Assert.AreEqual(game.Catalog[1].Stops, game.Stops.Count);

            game.Menu.Pause(); yield return null; yield return null;
            Choose(game, "depot"); yield return null; yield return null;
            Assert.IsTrue(game.InDepot, "the pause menu leads back to the depot"); Assert.IsFalse(game.Menu.Open);
            Assert.AreEqual(1, game.Depot.State.Count, "a fresh depot, one person");

            // Esc over the yard opens the menu; Resume goes back to walking
            game.Depot.StandAt(DepotSpotKind.CrewBoard); game.Depot.Open(DepotSpotKind.CrewBoard);
            StringAssert.Contains("alone", game.Depot.Screen.NoticeText.ToLowerInvariant(), "alone there is nobody to share stations with");
            game.Menu.OpenOverDepot(); yield return null; yield return null;
            Assert.IsTrue(game.Menu.Open); Assert.IsFalse(game.Menu.DepotWalking);
            Choose(game, "resume"); yield return null; yield return null;
            Assert.IsFalse(game.Menu.Open); Assert.IsTrue(game.Menu.DepotWalking);
        }

        [UnityTest] public IEnumerator Host_And_Client_Share_The_Yard_The_Host_Chooses_Everybody_Readies_The_Host_Starts()
        {
            yield return Load(2);
            var games = Object.FindObjectsByType<DemoGame>(FindObjectsSortMode.None);
            var host = games[0]; var client = games[1];
            host.Depot.Enabled = true; client.Depot.Enabled = true;
            const int port = 47816;
            Assert.IsTrue(host.Net.Host(IPAddress.Loopback, port, "Anna"));
            yield return null; yield return null;
            Assert.IsTrue(host.InDepot, "the lobby is the depot"); Assert.IsFalse(host.Menu.Open);
            Assert.IsTrue(client.Net.Join("127.0.0.1", port, "Ben")); client.Menu.Bridge.ExpectJoin();
            yield return Until(() => client.InDepot && host.Net.Session.PlayerCount == 2, "the client reaches the depot");
            var hid = host.Net.Session.LocalPlayer.Value; var cid = client.Net.Session.LocalPlayer.Value;
            yield return Until(() => client.Depot.State.Count == 2 && host.Depot.State.Count == 2 && client.Depot.State.Host == hid, "both know who is in the depot");
            Assert.AreNotEqual(hid, cid);

            // positions: each sees the other where they stand
            host.Depot.Teleport(host.Depot.World.CentreX - 10f, host.Depot.World.MinZ + 8f);
            client.Depot.Teleport(client.Depot.World.CentreX + 10f, client.Depot.World.MinZ + 8f);
            yield return Until(() => client.Depot.Link.Others.TryGetValue(hid, out var s) && Mathf.Abs(s.X - (host.Depot.World.CentreX - 10f)) < 0.5f
                && host.Depot.Link.Others.TryGetValue(cid, out var c) && Mathf.Abs(c.X - (client.Depot.World.CentreX + 10f)) < 0.5f, "each sees where the other stands");

            // a client looks at the board but cannot choose; the host chooses and the client sees it
            Pick(client, DepotSpotKind.RouteBoard, 2); yield return new WaitForSecondsRealtime(0.4f);
            Assert.AreEqual(0, client.Depot.State.Route); Assert.AreEqual(0, host.Depot.State.Route, "only the host chooses");
            client.Depot.Screen.Close();
            Pick(host, DepotSpotKind.RouteBoard, 2); host.Depot.Screen.Close();
            yield return Until(() => client.Depot.State.Route == 2, "the client sees the host's line");

            // the host cannot start until the client says ready
            Assert.IsFalse(host.Depot.State.CanStart); Assert.IsFalse(host.Depot.StartShift()); yield return null;
            Assert.IsTrue(host.InDepot, "no start before everybody is ready");
            client.Depot.Open(DepotSpotKind.Dispatch); client.Depot.Screen.Move(-client.Depot.Screen.Focus); client.Depot.Screen.Confirm(); client.Depot.Screen.Close();
            yield return Until(() => host.Depot.State.CanStart && client.Depot.State.IsReady(cid), "the client is ready");
            // a changed choice takes the ready back
            Pick(host, DepotSpotKind.BusBay, 2); host.Depot.Screen.Close();
            yield return Until(() => !host.Depot.State.CanStart && !client.Depot.State.IsReady(cid) && client.Depot.State.Bus == 2, "a new choice must be seen again");
            client.Depot.Link.AskReady(true);
            yield return Until(() => host.Depot.State.CanStart, "ready again");

            Picture(host, "depot_host");
            Assert.IsTrue(host.Depot.StartShift());
            yield return Until(() => client.Link != null && !client.InDepot && !host.InDepot, "the shift begins on both screens");
            Assert.AreEqual(2, host.ShiftRoute); Assert.AreEqual(2, client.ShiftRoute, "the client drives the host's line");
            Assert.AreEqual(BusType.PartyBus, DepotCatalog.Buses[client.ShiftBus].Type);
            Assert.AreEqual(host.Stops.Count, client.Stops.Count); Assert.AreEqual(8, client.Stops.Count);
            Assert.IsFalse(host.Menu.Open); Assert.IsFalse(client.Menu.Open);
            host.Net.Leave();
        }

        [UnityTest] public IEnumerator A_Player_Leaving_The_Depot_Does_Not_Block_The_Start()
        {
            yield return Load(2);
            var games = Object.FindObjectsByType<DemoGame>(FindObjectsSortMode.None);
            var host = games[0]; var client = games[1];
            host.Depot.Enabled = true; client.Depot.Enabled = true;
            const int port = 47817;
            Assert.IsTrue(host.Net.Host(IPAddress.Loopback, port, "Anna"));
            Assert.IsTrue(client.Net.Join("127.0.0.1", port, "Ben")); client.Menu.Bridge.ExpectJoin();
            yield return Until(() => host.Depot.State.Count == 2, "two in the depot");
            Assert.IsFalse(host.Depot.State.CanStart);
            client.Net.Leave();
            yield return Until(() => host.Depot.State.Count == 1 && host.Depot.State.CanStart, "the host can go alone");
            Assert.IsFalse(client.InDepot, "the one who left is out of the depot");
            host.Net.Leave();
        }

        // screenshot of the yard with its overlay (the depot canvas is drawn by the camera for the shot)
        static void Picture(DemoGame game, string name)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            var canvas = game.Depot.Screen.Canvas; var cam = game.Camera;
            var active = SceneManager.GetActiveScene(); SceneManager.SetActiveScene(game.gameObject.scene);
            var rt = new RenderTexture(1280, 800, 24); cam.targetTexture = rt;
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = 1f;
            Canvas.ForceUpdateCanvases(); cam.Render();
            var old = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(1280, 800, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1280, 800), 0, 0); tex.Apply();
            RenderTexture.active = old; cam.targetTexture = null; canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "docs", "img", "depot"));
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), tex.EncodeToPNG());
            Object.Destroy(tex); rt.Release(); Object.Destroy(rt);
            SceneManager.SetActiveScene(active);
        }

        [UnityTearDown] public IEnumerator TearDown()
        {
            if (!_isolated.IsValid()) yield break;
            foreach (var net in Object.FindObjectsByType<NetPlay>(FindObjectsSortMode.None)) net.Leave();
            SceneManager.SetActiveScene(_previous);
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
                if (SceneManager.GetSceneAt(i).path == "Assets/Scenes/Demo.unity") yield return SceneManager.UnloadSceneAsync(SceneManager.GetSceneAt(i));
            yield return SceneManager.UnloadSceneAsync(_isolated);
            _isolated = default;
            Time.timeScale = 1f;
        }
    }
}
