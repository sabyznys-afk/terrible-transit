using System.Collections;
using System.IO;
using System.Linq;
using System.Net;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Passengers;
using TerribleTransit.Stations;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TerribleTransit.Game.PlayModeTests
{
#if UNITY_EDITOR
    /// <summary>D06 in the game: riders ask, the screen shows it, the crew answers, and a client sees the same.</summary>
    public class PassengerNeedsPlayModeTests
    {
        const float Step = 0.1f;
        static readonly float[] Stops = { 100f, 300f, 500f };

        static System.Collections.Generic.List<RuleCardData> Cards() =>
            RuleCardParser.Parse(File.ReadAllText(Path.Combine(Application.dataPath, "Scripts", "Passengers", "Cards", "archetypes.rulecards.txt"))).Value;

        static void Add(DemoShift s, string archetype, int id) =>
            Assert.IsTrue(s.Sim.Add(new PassengerAgent(id, archetype, new RuleCardData { CardId = "n" + id, ArchetypeId = archetype })).IsOk);

        static void Tick(DemoShift s, float seconds, bool entertainer = false)
        {
            s.EntertainerManned = entertainer;
            for (int i = 0; i < seconds / Step; i++) s.Tick(Step, 200f, 0f, null);
        }

        [Test] public void Karaoke_From_The_Entertainer_Answers_A_Bored_Rider_And_Bothers_A_Quiet_One()
        {
            var s = new DemoShift(Stops); s.Needs.Load(Cards());
            Add(s, "brad", 901); Add(s, "zed", 902);
            Tick(s, 25f, entertainer: true);
            Assert.AreEqual(NeedKind.Music, s.Needs.Of(901)); Assert.AreEqual(NeedKind.None, s.Needs.Of(902));
            while (s.Entertainer.Mode != EntertainerMode.Karaoke) Assert.IsTrue(s.EntertainerAction().IsOk);
            Tick(s, 0.5f, entertainer: true);
            Assert.AreEqual(NeedKind.Thanks, s.Needs.Of(901), "brad has what he asked for");
            Tick(s, 1f, entertainer: true);
            Assert.AreEqual(NeedKind.Quiet, s.Needs.Of(902), "and zed now wants it quiet");
        }

        [Test] public void The_Need_Travels_With_The_Passenger_And_Fills_The_Board()
        {
            var s = new DemoShift(Stops); s.Needs.Load(Cards());
            Add(s, "cathy", 901); Add(s, "cathy", 902);
            Tick(s, 25f);
            var a = new ShiftView(); a.Read(s, 0f);
            Assert.AreEqual(2, a.Asking(NeedKind.Chat));
            var bytes = a.EncodePassengers();
            Assert.AreEqual(1 + a.Passengers.Count * ShiftView.BytesPerPassenger, bytes.Length, "no bigger than before");
            var b = new ShiftView(); Assert.IsTrue(b.DecodePassengers(bytes));
            Assert.AreEqual(2, b.Asking(NeedKind.Chat));
            for (int i = 0; i < a.Passengers.Count; i++)
            {
                Assert.AreEqual(a.Passengers[i].State, b.Passengers[i].State); Assert.AreEqual(a.Passengers[i].HoldsSeat, b.Passengers[i].HoldsSeat); Assert.AreEqual(a.Passengers[i].Need, b.Passengers[i].Need);
            }
            bytes[6] = (byte)((int)PassengerState.Seated | (7 << 3));        // the first passenger's state byte with a need that does not exist
            Assert.IsFalse(b.DecodePassengers(bytes));
        }

        Scene _previous, _isolated;

        static IEnumerator Until(System.Func<bool> done, System.Func<string> what, float seconds = 15f)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!done()) { Assert.Less(Time.realtimeSinceStartup, end, "timed out: " + what()); yield return null; }
        }

        IEnumerator Load(int copies)
        {
            _previous = SceneManager.GetActiveScene();
            _isolated = SceneManager.CreateScene("NeedsTest", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.SetActiveScene(_isolated);
            for (int i = 0; i < copies; i++)
                yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Demo.unity", new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics3D));
            yield return null; yield return null;
        }

        [UnityTearDown] public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            if (!_isolated.IsValid()) yield break;
            foreach (var net in Object.FindObjectsByType<NetPlay>(FindObjectsSortMode.None)) net.Leave();
            SceneManager.SetActiveScene(_previous);
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
                if (SceneManager.GetSceneAt(i).path == "Assets/Scenes/Demo.unity") yield return SceneManager.UnloadSceneAsync(SceneManager.GetSceneAt(i));
            yield return SceneManager.UnloadSceneAsync(_isolated);
            _isolated = default;
        }

        /// <summary>The first rider who is asking and is standing or sitting still in the bus.</summary>
        static PassengerCrowd.Rider Asker(DemoGame game) =>
            game.Crowd.Riders.FirstOrDefault(r => r.Aboard && !r.Walking && r.Need != NeedKind.None && r.Need != NeedKind.Thanks);

        [UnityTest] public IEnumerator A_Walking_Player_Sees_The_Request_Steps_Up_And_Helps()
        {
            yield return Load(1);
            var game = Object.FindFirstObjectByType<DemoGame>();
            game.RoadEvents = false;
            Assert.IsNotNull(game.RuleCards, "the scene carries the rule cards");
            for (int i = 0; i < 3; i++) Add(game.Shift, "cathy", 901 + i);
            Time.timeScale = 6f;
            yield return Until(() => Asker(game) != null, () => "a rider asks; needs raised " + game.Shift.Needs.Raised);
            Time.timeScale = 1f;
            var rider = Asker(game);
            Assert.IsNotNull(rider.Bubble); Assert.AreEqual(NeedKind.Chat, rider.Bubble.Kind); Assert.AreEqual("?", rider.Bubble.Mark);
            yield return new WaitForSecondsRealtime(0.3f);
            StringAssert.Contains(game.Text("hud.needs.title"), game.ShiftHud.NeedsText);
            Picture(game, "needs_board");

            game.HelpPassengerFor(game.Me, rider.Id);
            Assert.AreEqual(NeedKind.Chat, game.Shift.Needs.Of(rider.Id), "not from a station");
            game.TakeStation(null);                                       // out of the driver's seat
            yield return null;
            var at = rider.Root.localPosition;
            Assert.IsTrue(game.Roster.PlaceAt(game.Me, 0f, game.Crowd.Riders.Where(r => r.Aboard).Min(r => r.Root.localPosition.z) - 3f), "a spot well behind everybody");
            yield return null; yield return null;
            game.StationSecondAction();
            Assert.AreEqual(NeedKind.Chat, game.Shift.Needs.Of(rider.Id), "too far away to help from there");
            Assert.AreEqual(game.Text("hud.need.nobody"), game.Notice);

            Assert.IsTrue(game.Roster.PlaceAt(game.Me, 0f, at.z), "a spot in the aisle beside them");
            yield return null; yield return null;
            int target = game.Crowd.Focus;
            Assert.GreaterOrEqual(target, 0, "somebody within reach is marked");
            yield return new WaitForSecondsRealtime(0.2f);
            Assert.AreEqual(game.Text("hud.need.help"), game.ShiftHud.PromptText);
            game.SetFirstPerson(true); yield return null; yield return null;
            Picture(game, "needs_first_person");
            game.StationSecondAction();
            Assert.AreEqual(NeedKind.Thanks, game.Shift.Needs.Of(target));
            Assert.AreEqual(game.Text("hud.need.helped"), game.Notice);
            yield return null; yield return null;
            Assert.AreEqual(NeedKind.Thanks, game.Crowd.Of(target).Bubble.Kind, "a heart over their head");

            game.Restart(); yield return null;
            Assert.AreEqual(0, game.Shift.Needs.Raised, "a new shift starts without old requests");
            Assert.IsEmpty(game.BusVisual.GetComponentsInChildren<NeedBubble>(true));
        }

        [UnityTest] public IEnumerator A_Client_Sees_The_Request_And_Helps_Through_The_Host()
        {
            yield return Load(2);
            var games = Object.FindObjectsByType<DemoGame>(FindObjectsSortMode.None); var host = games[0]; var client = games[1];
            const int port = 47816;
            Assert.IsTrue(host.Net.Host(IPAddress.Loopback, port, "Anna")); Assert.IsTrue(client.Net.Join("127.0.0.1", port, "Ben"));
            yield return Until(() => host.Net.Session.PlayerCount == 2 && client.Net.Session.State == SessionState.Lobby, () => "client joins");
            Assert.IsTrue(client.Net.Session.SetReady(true).IsOk);
            yield return Until(() => host.Net.Session.Players.All(p => p.IsHost || p.Ready), () => "client is ready");
            Assert.IsTrue(host.Net.StartShift());
            host.RoadEvents = false;
            yield return Until(() => client.Link != null && host.Link != null && client.Link.StatesReceived > 3 && client.View.TryCrew(client.Me.Value, out _) && host.Roster.Has(client.Me), () => "the client is aboard");
            Add(host.Shift, "cathy", 901);
            Time.timeScale = 6f;
            yield return Until(() => Asker(client) != null, () => "the client sees the request; host raised " + host.Shift.Needs.Raised);
            Time.timeScale = 1f;
            var rider = Asker(client);
            Assert.AreEqual(901, rider.Id);
            Assert.IsTrue(host.Roster.PlaceAt(client.Me, 0f, rider.Root.localPosition.z));
            yield return Until(() => client.Crowd.Focus == 901, () => "the client stands beside them");
            // Screens seat riders themselves, so make them disagree: on the host that body is now far from the rider.
            float z = rider.Root.localPosition.z;
            Assert.IsTrue(host.Roster.PlaceAt(client.Me, 0f, z > 0f ? z - 3f : z + 3f), "somewhere out of reach");
            client.StationSecondAction();
            yield return Until(() => host.Shift.Needs.Of(901) == NeedKind.Thanks, () => "the host lets the client help");
            yield return Until(() => client.Crowd.Of(901).Need == NeedKind.Thanks, () => "and the client sees the heart");
            yield return Until(() => client.Notice == client.Text("hud.need.helped"), () => "and is told so: " + client.Notice);
        }

        [Test] public void A_Thankful_Rider_Chimes_Once_And_Again_Only_For_A_New_Thanks()
        {
            var cues = new AudioCues(); var view = new ShiftView(); var heard = new System.Collections.Generic.List<GameSound>();
            void Read(NeedKind need)
            {
                view.Passengers.Clear(); view.Passengers.Add(new PassengerSight { Id = 7, Need = need });
                heard.Clear(); cues.Read(view, heard);
            }
            Read(NeedKind.Thanks); CollectionAssert.DoesNotContain(heard, GameSound.Thanks, "the first view only sets the baseline");
            Read(NeedKind.Chat); CollectionAssert.DoesNotContain(heard, GameSound.Thanks);
            Read(NeedKind.Thanks); CollectionAssert.Contains(heard, GameSound.Thanks);
            Read(NeedKind.Thanks); CollectionAssert.DoesNotContain(heard, GameSound.Thanks, "one chime, however long the heart shows");
            Read(NeedKind.None); Read(NeedKind.Thanks); CollectionAssert.Contains(heard, GameSound.Thanks);
        }

        [Test] public void Every_Seat_And_Standing_Place_Can_Be_Helped_From_Somewhere_A_Crew_Member_Can_Stand()
        {
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/WN/Prefabs/TT_CityBus14.prefab");
            var seats = BusSeats.Read(prefab.transform);
            var world = new TerribleTransit.Crew.CrewWorld(TerribleTransit.Crew.CrewLayoutJson.Parse(UnityEditor.AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Layout/city_bus_layout.json").text));
            var places = new CrowdPlaces(seats, DemoShift.PrioritySeats);
            var spots = seats.Seats.Concat(Enumerable.Range(0, places.StandingCount).Select(places.StandingSpot)).ToList();
            var doors = TerribleTransit.Crew.CrewDoors.Moving;
            foreach (var spot in spots)
            {
                bool reachable = false;
                for (float x = -1.2f; x <= 1.2f && !reachable; x += 0.1f)
                    for (float z = spot.z - PassengerCrowd.Reach; z <= spot.z + PassengerCrowd.Reach && !reachable; z += 0.1f)
                        reachable = (x - spot.x) * (x - spot.x) + (z - spot.z) * (z - spot.z) < PassengerCrowd.Reach * PassengerCrowd.Reach && world.IsWalkable(TerribleTransit.Crew.CrewLevel.Cabin, x, z, doors);
                Assert.IsTrue(reachable, "no way to help somebody at " + spot);
            }
        }

        static void Picture(DemoGame game, string name)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            var active = SceneManager.GetActiveScene(); SceneManager.SetActiveScene(game.gameObject.scene);
            var canvases = new[] { game.Hud.Canvas, game.HelpCanvas };
            var rt = new RenderTexture(1280, 800, 24); var cam = game.Camera; cam.targetTexture = rt;
            foreach (var c in canvases) { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = cam; c.planeDistance = cam.nearClipPlane + 0.02f; }
            Canvas.ForceUpdateCanvases(); game.Crowd.FaceBubbles(cam); cam.Render();
            var old = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(1280, 800, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1280, 800), 0, 0); tex.Apply();
            RenderTexture.active = old; cam.targetTexture = null;
            foreach (var c in canvases) c.renderMode = RenderMode.ScreenSpaceOverlay;
            var dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "docs", "img", "needs"));
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            Object.Destroy(tex); rt.Release(); Object.Destroy(rt);
            SceneManager.SetActiveScene(active);
        }
    }
#endif
}
