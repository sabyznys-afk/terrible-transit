using System.Collections;
using System.IO;
using System.Linq;
using System.Net;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Stations;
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
        string _language;

        // the tests read English texts: whatever language an earlier or stopped run left in the preferences must not decide them
        [SetUp] public void UseEnglish() { var s = GameSettings.Load(); _language = s.Language; s.Language = ""; s.Save(); }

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

        /// <summary>The hall's jobs on the bus, taken as done: what they take to do is tested on its own.</summary>
        internal static void Prepare(DemoGame game)
        {
            foreach (var job in new[] { DepotTask.Supplies, DepotTask.Battery }) Assert.IsTrue(game.Depot.State.Prepare(game.Depot.Me, job), job.ToString());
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

        /// <summary>Directive 8: a day of a played game begins in the garage; free driving still begins at the wheel.</summary>
        [UnityTest] public IEnumerator A_Day_Starts_In_The_Depot_And_Free_Drive_At_The_Wheel()
        {
            yield return Load(1);
            var game = Object.FindFirstObjectByType<DemoGame>();
            game.Depot.Enabled = true; game.LevelsOn = true; game.AllLevelsOpen = true; game.DirectStart = true;
            game.Menu.Reshape();
            game.Menu.Flow.ShowFromSession(Screen.Day); yield return null;
            Choose(game, "day.start"); yield return null; yield return null;

            Assert.IsTrue(game.InDepot, "the day begins in the garage");
            Assert.AreEqual(game.LineOf(game.LegsOf(1)[0]), game.Depot.State.Route, "the boards show the day's line");
            Prepare(game);
            Assert.IsTrue(game.Depot.StartShift()); yield return null; yield return null;
            Assert.IsFalse(game.InDepot); Assert.AreEqual(1, game.Run.Rules.Spec.Number, "and it is the day that was picked");

            game.Menu.Flow.ShowFromSession(Screen.Levels); yield return null;
            Choose(game, "level.free"); yield return null; yield return null;
            Assert.IsFalse(game.InDepot, "free driving needs no preparation"); Assert.IsFalse(game.Menu.Open);

            // the next day, taken from the results card, begins in the garage as well
            game.Menu.Flow.ShowFromSession(Screen.Levels); yield return null;
            Choose(game, "level.1"); yield return null; yield return null;
            Assert.IsTrue(game.InDepot); Prepare(game);
            Assert.IsTrue(game.Depot.StartShift()); yield return null; yield return null;
            game.Menu.ShowResultsAfterShift = true;
            var done = (bool[])typeof(DemoShift).GetField("_done", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(game.Shift);
            for (int i = 0; i < done.Length; i++) done[i] = true;
            yield return Until(() => game.Menu.Flow.Current == Screen.Results, "the results card", 20f);
            yield return null;
            Choose(game, "next"); yield return null; yield return null;
            Assert.IsTrue(game.InDepot, "the next day begins in the garage");
        }

        [UnityTest] public IEnumerator Solo_Walks_The_Yard_Chooses_Bus_And_Line_And_Starts()
        {
            yield return Load(1);
            var game = Object.FindFirstObjectByType<DemoGame>();
            game.Depot.Enabled = true;
            game.Menu.Flow.ShowFromSession(Screen.Title); yield return null;
            Choose(game, "solo"); yield return null; yield return null;

            var depot = game.Depot;
            Assert.IsTrue(game.InDepot); Assert.IsFalse(game.Menu.Open, "no menu in the yard"); Assert.AreEqual(1, depot.State.Count); Assert.AreEqual(StartCheck.NotPrepared, depot.State.Check, "alone the ready check is trivial, the jobs on the bus are not");
            Assert.IsFalse(game.BusVisual.gameObject.activeInHierarchy, "the shift world waits behind the depot");
            Assert.IsFalse(game.ShiftHud.Canvas.enabled, "no shift HUD in the yard");
            Assert.AreEqual(3, game.Catalog.Count);

            // walking moves the body, and the camera follows it
            var before = depot.Local; depot.MoveSource = () => new Vector2(0.7f, 0.7f);
            yield return Until(() => depot.Local.Z > before.Z + 2f, "the body walks");
            depot.MoveSource = null; yield return null;
            Assert.IsTrue(game.Depot.World.IsFree(depot.Local.X, depot.Local.Z));
            // the hall camera: at the eyes in first person, a short chase behind in third; inside the hall either way
            var camAt = game.Camera.transform.position;
            Assert.Less(new Vector2(camAt.x - depot.Local.X, camAt.z - depot.Local.Z).magnitude, DepotController.ChaseBack + 3f, "the camera stays with the walker");
            Assert.IsTrue(depot.Hall.Bounds.Contains(camAt), "the camera is inside the hall");

            // the route board: the express (line 3), the bus bay: the minibus placeholder
            depot.StandAt(DepotSpotKind.RouteBoard); yield return null;
            Assert.IsTrue(depot.Near.HasValue && depot.Near.Value.Kind == DepotSpotKind.RouteBoard);
            Pick(game, DepotSpotKind.RouteBoard, 2); Assert.AreEqual(2, depot.State.Route);
            StringAssert.Contains("Express", depot.Screen.Items[2].Label); Assert.IsTrue(depot.Screen.Items[2].Chosen);
            depot.Screen.Close();
            Pick(game, DepotSpotKind.BusBay, 1); Assert.AreEqual(1, depot.State.Bus);
            StringAssert.DoesNotContain("*", depot.Screen.Items[1].Label, "the minibus is a real bus");
            foreach (var item in depot.Screen.Items) StringAssert.DoesNotContain("*", item.Label, "every bus has its own body");
            depot.Screen.Close();

            // the dispatcher starts the shift with what was chosen, once the chosen bus is ready for the road
            Prepare(game);
            depot.StandAt(DepotSpotKind.Dispatch); depot.Open(DepotSpotKind.Dispatch);
            depot.Screen.Move(0); Assert.IsTrue(depot.Screen.Items[0].Enabled); depot.Screen.Confirm();
            yield return null; yield return null;
            Assert.IsFalse(game.InDepot, "the shift began"); Assert.IsFalse(game.Menu.Open);
            Assert.AreEqual(2, game.ShiftRoute); Assert.AreEqual(BusType.Minibus, DepotCatalog.Buses[game.ShiftBus].Type);
            Assert.AreEqual(8, game.Stops.Count, "the express serves every second stop"); Assert.AreEqual(8, game.Shift.StopCount);
            Assert.AreEqual(1800f, game.Route.TotalLengthMeters, 1f);
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.IsTrue(game.BusVisual.gameObject.activeInHierarchy); Assert.IsTrue(game.ShiftHud.Canvas.enabled);

            // the chosen bus is the one on the road: its layout, its model and what fits aboard
            Assert.AreEqual(BusType.Minibus, game.OwnBody.Type, "the demo scene holds the minibus model and layout");
            foreach (var bus in DepotCatalog.Buses)
                if (!bus.Placeholder && bus.Type != BusType.CityBus) Assert.IsNotNull(game.BodyOf(bus.Type), bus.Id + " has its model and layout in the demo scene");
            Assert.AreEqual(3.96f, game.CrewWorld.Layout.halfLength, 0.001f);
            Assert.AreEqual(8, BusSeats.Read(game.BusVisual).Seats.Count);
            Assert.AreEqual(10, game.Shift.MaxAboard);
        }

        [UnityTest] public IEnumerator Solo_Short_Line_Is_Half_The_Road_And_The_Pause_Menu_Returns_To_The_Depot()
        {
            yield return Load(1);
            var game = Object.FindFirstObjectByType<DemoGame>();
            game.Depot.Enabled = true;
            game.Menu.Flow.ShowFromSession(Screen.Title); yield return null;
            Choose(game, "solo"); yield return null; yield return null;
            Pick(game, DepotSpotKind.RouteBoard, 1); game.Depot.Screen.Close();
            Prepare(game);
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

            // the host cannot start until the client says ready, though the bus is ready for the road
            Prepare(host);
            Assert.AreEqual(StartCheck.NotReady, host.Depot.State.Check); Assert.IsFalse(host.Depot.StartShift()); yield return null;
            Assert.IsTrue(host.InDepot, "no start before everybody is ready");
            client.Depot.Open(DepotSpotKind.Dispatch); client.Depot.Screen.Move(-client.Depot.Screen.Focus); client.Depot.Screen.Confirm(); client.Depot.Screen.Close();
            yield return Until(() => host.Depot.State.CanStart && client.Depot.State.IsReady(cid), "the client is ready");
            // a changed choice takes the ready back
            Pick(host, DepotSpotKind.BusBay, 2); host.Depot.Screen.Close();
            yield return Until(() => !host.Depot.State.CanStart && !client.Depot.State.IsReady(cid) && client.Depot.State.Bus == 2, "a new choice must be seen again");
            client.Depot.Link.AskReady(true);
            Assert.AreEqual(DepotTask.None, host.Depot.State.Prepared, "another bus has to be prepared afresh");
            Prepare(host);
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
            Prepare(host);
            yield return Until(() => host.Depot.State.Count == 1 && host.Depot.State.CanStart, "the host can go alone");
            Assert.IsFalse(client.InDepot, "the one who left is out of the depot");
            host.Net.Leave();
        }

        /// <summary>Walks up to a job and works at it until it is done, as a player does.</summary>
        static IEnumerator Work(DemoGame game, DepotSpotKind place, DepotState seenBy)
        {
            var job = DepotController.TaskOf(place);
            game.Depot.StandAt(place); game.Depot.Open(place);
            Assert.AreEqual(job, game.Depot.Job, "the work has begun at " + place);
            yield return Until(() => (seenBy.Prepared & job) != 0, job + " done", DepotController.JobSeconds + 5f);
        }

        [UnityTest] public IEnumerator Solo_Prepares_The_Bus_Before_The_Dispatcher_Lets_It_Go()
        {
            yield return Load(1);
            var game = Object.FindFirstObjectByType<DemoGame>();
            yield return Solo(game);
            var depot = game.Depot;
            Assert.AreEqual(StartCheck.NotPrepared, depot.State.Check);
            Assert.IsFalse(depot.StartShift(), "an unprepared bus goes nowhere"); Assert.IsTrue(game.InDepot);

            // walking off drops the job
            depot.StandAt(DepotSpotKind.Fuel); depot.Open(DepotSpotKind.Fuel);
            Assert.AreEqual(DepotTask.None, depot.Job, "the hall's pump is no job any more: fuel is pumped beside the bus");
            depot.StandAt(DepotSpotKind.Supplies); depot.Open(DepotSpotKind.Supplies);
            depot.StandAt(DepotSpotKind.Dispatch);
            float away = Time.realtimeSinceStartup + DepotController.JobSeconds + 1f;
            while (Time.realtimeSinceStartup < away) yield return null;
            Assert.AreEqual(DepotTask.None, depot.State.Prepared, "nobody loads supplies from across the hall");

            yield return Work(game, DepotSpotKind.Supplies, depot.State);
            Assert.IsFalse(depot.StartShift(), "the battery is still flat");
            yield return Work(game, DepotSpotKind.Charger, depot.State);
            Assert.AreEqual(StartCheck.Ok, depot.State.Check);
            Picture(game, "depot_prepared");
            Assert.IsTrue(depot.StartShift()); yield return null; yield return null;

            // nobody is beamed into a seat: the crew is at the open door, the bus waits
            Assert.IsTrue(game.Roster.TryGet(game.Me, out var me));
            Assert.IsTrue(game.CrewWorld.IsOutside(me), "on the pavement at x " + me.X + " z " + me.Z);
            Assert.IsNull(game.Station);
            yield return Until(() => game.Shift.Door.State == DoorState.Open, "the front door opens for the crew");
            Assert.IsTrue(game.CrewBoarding); Assert.IsTrue(game.ClockHeld, "the timetable waits for the crew");
        }

        [UnityTest] public IEnumerator The_Host_Believes_A_Client_Only_Standing_At_The_Job()
        {
            yield return Load(2);
            var games = Object.FindObjectsByType<DemoGame>(FindObjectsSortMode.None);
            var host = games[0]; var client = games[1];
            host.Depot.Enabled = true; client.Depot.Enabled = true;
            const int port = 47822;
            Assert.IsTrue(host.Net.Host(IPAddress.Loopback, port, "Anna"));
            Assert.IsTrue(client.Net.Join("127.0.0.1", port, "Ben")); client.Menu.Bridge.ExpectJoin();
            yield return Until(() => client.InDepot && host.Depot.State.Count == 2 && client.Depot.State.Count == 2, "two in the depot");

            client.Depot.StandAt(DepotSpotKind.Dispatch);
            yield return Until(() => host.Depot.Link.Others.Count == 1, "the host hears where the client is");
            client.Depot.Link.AskPrepare(DepotTask.Supplies);
            float wait = Time.realtimeSinceStartup + 1f;
            while (Time.realtimeSinceStartup < wait) yield return null;
            Assert.AreEqual(DepotTask.None, host.Depot.State.Prepared, "asked from across the hall");

            yield return Work(client, DepotSpotKind.Supplies, host.Depot.State);
            yield return Until(() => (client.Depot.State.Prepared & DepotTask.Supplies) != 0, "the client sees it too");
            client.Net.Leave(); host.Net.Leave();
        }

        static IEnumerator Solo(DemoGame game)
        {
            game.Depot.Enabled = true;
            game.Menu.Flow.ShowFromSession(Screen.Title); yield return null;
            Choose(game, "solo"); yield return null; yield return null;
            Assert.IsTrue(game.InDepot);
        }

        static bool Inside(Bounds outer, Bounds inner) => outer.Contains(inner.min) && outer.Contains(inner.max);

        [UnityTest] public IEnumerator The_Hall_Has_Bounds_A_Desk_And_Parked_Buses_Inside()
        {
            yield return Load(1);
            var game = Object.FindFirstObjectByType<DemoGame>();
            yield return Solo(game);
            var hall = game.Depot.Hall; var world = game.Depot.World;
            Assert.IsNotNull(hall); Assert.IsNotNull(hall.Root); Assert.IsTrue(hall.Root.gameObject.activeInHierarchy);
            Assert.AreEqual(DepotHall.Width, hall.Bounds.size.x, 0.01f); Assert.AreEqual(DepotHall.Depth, hall.Bounds.size.z, 0.01f);
            Assert.AreEqual(DepotHall.Ceiling, hall.Bounds.size.y, 0.01f);
            Assert.AreEqual(world.MinX, hall.Bounds.min.x, 0.01f); Assert.AreEqual(world.MaxZ, hall.Bounds.max.z, 0.01f);
            Assert.IsTrue(Inside(hall.Bounds, hall.Desk), "the desk stands inside");
            Assert.GreaterOrEqual(hall.Buses.Count, 3, "at least three parked buses");
            foreach (var bus in hall.Buses)
            {
                Assert.IsTrue(Inside(hall.Bounds, bus), "a parked bus stands inside");
                Assert.IsFalse(world.IsFree(bus.center.x, bus.center.z), "nobody stands in a bus");
            }
            Assert.IsFalse(world.IsFree(hall.Desk.center.x, hall.Desk.center.z), "nobody stands in the desk");
            foreach (var spot in world.Spots) Assert.IsTrue(world.IsFree(spot.X, spot.Z), spot.Kind + " can be reached");
            Assert.LessOrEqual(hall.DrawGroups, 24, "the static hall is combined per colour");
        }

        [UnityTest] public IEnumerator First_Person_Camera_Is_At_Eye_Height_Inside_The_Hall()
        {
            yield return Load(1);
            var game = Object.FindFirstObjectByType<DemoGame>();
            yield return Solo(game);
            bool was = game.FirstPerson;
            game.SetFirstPerson(true); yield return null; yield return null;
            var depot = game.Depot; var cam = game.Camera;
            Assert.AreEqual(DepotHall.Floor + DepotHall.EyeHeight, cam.transform.position.y, 0.01f);
            Assert.AreEqual(depot.Local.X, cam.transform.position.x, 0.01f); Assert.AreEqual(depot.Local.Z, cam.transform.position.z, 0.01f);
            Assert.IsTrue(depot.Hall.Bounds.Contains(cam.transform.position));
            Assert.AreEqual(DemoGame.FirstPersonNear, cam.nearClipPlane, 1e-4f); Assert.AreEqual(DemoGame.FirstPersonFov, cam.fieldOfView, 1e-3f);
            Assert.LessOrEqual(Mathf.Abs(depot.LookPitch), DemoGame.PitchLimit);
            var own = depot.transform.Find("Crew" + depot.Me);
            Assert.IsNotNull(own, "your own body is in the hall");
            Assert.IsTrue(own.GetComponentInChildren<FigureRig>().HeadHidden, "your own head is not in your eyes");
            Assert.IsFalse(own.Find("Name").gameObject.activeSelf, "nor your name tag");

            // standing at the desk faces it; walking forward then goes towards the desk (south), not north
            depot.StandAt(DepotSpotKind.RouteBoard); yield return null;
            Assert.AreEqual(180f, Mathf.Abs(depot.LookYaw), 0.01f);
            float z = depot.Local.Z; depot.MoveSource = () => new Vector2(0f, 1f);
            yield return new WaitForSeconds(0.3f);
            depot.MoveSource = null;
            Assert.Less(depot.Local.Z, z + 0.01f, "forward is where you look");

            game.SetFirstPerson(false); yield return null; yield return null;
            Assert.IsTrue(depot.Hall.Bounds.Contains(cam.transform.position), "the chase camera stays inside too");
            Assert.LessOrEqual(cam.transform.position.y, DepotHall.Floor + DepotHall.Ceiling - 0.5f, "under the roof");
            game.SetFirstPerson(was);
        }

        [UnityTest] public IEnumerator A_Walker_Cannot_Leave_The_Hall_Or_Enter_A_Bus()
        {
            yield return Load(1);
            var game = Object.FindFirstObjectByType<DemoGame>();
            yield return Solo(game);
            bool was = game.FirstPerson; game.SetFirstPerson(false); yield return null;      // world-relative keys
            var depot = game.Depot; var world = depot.World; var hall = depot.Hall;

            // straight at the nearest parked bus from the south
            var bus = hall.Buses[1];
            depot.Teleport(bus.center.x, bus.min.z - 3f);
            depot.MoveSource = () => new Vector2(0f, 1f);
            yield return new WaitForSeconds(1.5f);
            Assert.Less(depot.Local.Z, bus.min.z, "stopped at the bus");
            // into the south-west corner, then out through the north doors
            depot.MoveSource = () => new Vector2(-1f, -1f);
            yield return new WaitForSeconds(2f);
            Assert.Greater(depot.Local.X, world.MinX); Assert.Greater(depot.Local.Z, world.MinZ);
            depot.Teleport(world.CentreX - 2.5f, world.MinZ + 11f);          // the aisle between two bays
            depot.MoveSource = () => new Vector2(0f, 1f);
            yield return new WaitForSeconds(6f);
            depot.MoveSource = null;
            Assert.Less(depot.Local.Z, world.MaxZ, "the doors stay shut");
            Assert.IsTrue(hall.Bounds.Contains(new Vector3(depot.Local.X, 1f, depot.Local.Z)));

            // pure: a long walk in every direction never ends in a wall or a bus
            for (int dir = 0; dir < 8; dir++)
            {
                float a = dir * Mathf.PI / 4f; var body = new DepotBody { X = world.Spawn(0).x, Z = world.Spawn(0).z };
                for (int i = 0; i < 1500; i++)
                {
                    body = world.Step(body, Mathf.Sin(a), Mathf.Cos(a), 0.02f);
                    Assert.IsTrue(world.InsideWalls(body.X, body.Z, 0f), "inside the walls");
                    foreach (var b in hall.Buses) Assert.IsFalse(b.Contains(new Vector3(body.X, b.center.y, body.Z)), "not in a bus");
                }
            }
            game.SetFirstPerson(was);
        }

        [UnityTest] public IEnumerator Inside_The_Sun_And_Clouds_Are_Off_And_Back_After_The_Shift_Starts()
        {
            yield return Load(1);
            var game = Object.FindFirstObjectByType<DemoGame>();
            bool sunBefore = game.Weather != null && game.Weather.Sun != null && game.Weather.Sun.enabled;
            bool cloudsBefore = game.Clouds != null && game.Clouds.gameObject.activeSelf;
            bool cityBefore = game.City != null && game.City.gameObject.activeSelf;
            float far = game.Camera.farClipPlane;
            yield return Solo(game);
            yield return null;
            if (game.Weather != null && game.Weather.Sun != null) Assert.IsFalse(game.Weather.Sun.enabled, "no sun through the roof");
            if (game.Clouds != null) Assert.IsFalse(game.Clouds.gameObject.activeInHierarchy, "no clouds inside");
            if (game.City != null) Assert.IsFalse(game.City.gameObject.activeInHierarchy, "the city waits outside");
            Assert.AreEqual(DepotHall.IndoorFarPlane, game.Camera.farClipPlane, 0.01f);
            Assert.IsTrue(game.Depot.Hall.Inside);

            Prepare(game);
            Assert.IsTrue(game.Depot.StartShift()); yield return null; yield return null;
            Assert.IsFalse(game.InDepot); Assert.IsFalse(game.Depot.Hall.Inside);
            if (game.Weather != null && game.Weather.Sun != null) Assert.AreEqual(sunBefore, game.Weather.Sun.enabled, "the sun is back");
            if (game.Clouds != null) Assert.AreEqual(cloudsBefore, game.Clouds.gameObject.activeSelf, "the clouds are back");
            if (game.City != null) Assert.AreEqual(cityBefore, game.City.gameObject.activeSelf, "the city is back");
            Assert.AreEqual(far, game.Camera.farClipPlane, 0.01f);
        }

        [UnityTest] public IEnumerator The_Hall_Has_At_Most_Six_Lights_Without_Shadows()
        {
            yield return Load(1);
            var game = Object.FindFirstObjectByType<DemoGame>();
            yield return Solo(game);
            var lights = game.Depot.Hall.Root.GetComponentsInChildren<Light>();
            Assert.Greater(lights.Length, 0, "the hall is lit");
            Assert.LessOrEqual(lights.Length, DepotHall.MaxLights);
            Assert.AreEqual(lights.Length, game.Depot.Hall.LightCount);
            int shadowed = 0; foreach (var l in lights) if (l.shadows != LightShadows.None) shadowed++;
            Assert.LessOrEqual(shadowed, 1);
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

        [TearDown] public void RestoreLanguage() { var s = GameSettings.Load(); s.Language = _language; s.Save(); }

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
