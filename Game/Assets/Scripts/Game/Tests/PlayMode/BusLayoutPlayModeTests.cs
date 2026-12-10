using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Stations;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TerribleTransit.Game.PlayModeTests
{
    /// <summary>Checks the eight-station interior in real PhysX geometry: occupancy, reach, routes, roof access and sight lines.</summary>
    public class BusLayoutPlayModeTests
    {
        const float Cell = 0.05f;
        BusGreybox _bus; Scene _scene; PhysicsScene _physics; readonly Collider[] _hits = new Collider[32];

        [UnitySetUp] public IEnumerator SetUp()
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/BusLayoutGreybox.unity", new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics3D));
#else
            yield return null;
#endif
            _scene = SceneManager.GetSceneByPath("Assets/Scenes/BusLayoutGreybox.unity");
            _physics = _scene.GetPhysicsScene(); yield return null;
            foreach (var root in _scene.GetRootGameObjects()) { var b = root.GetComponentInChildren<BusGreybox>(); if (b != null) _bus = b; }
            Assert.IsNotNull(_bus, "greybox in scene"); Physics.SyncTransforms();
        }

        [UnityTearDown] public IEnumerator TearDown() { if (_scene.isLoaded) yield return SceneManager.UnloadSceneAsync(_scene); }

        BusLayout D => _bus.Data;
        Vector3 W(Vector3 local) => _bus.transform.TransformPoint(local);

        /// <summary>Names of everything an upright capsule standing on <paramref name="floor"/> would intersect.</summary>
        List<string> Touching(float x, float z, float floor, float radius, float height, Collider ignore = null)
        {
            var low = W(new Vector3(x, floor + radius + 0.03f, z)); var high = W(new Vector3(x, floor + height - radius, z));
            int n = _physics.OverlapCapsule(low, high, radius - 0.005f, _hits, ~0, QueryTriggerInteraction.Ignore);
            var names = new List<string>();
            for (int i = 0; i < n; i++) if (_hits[i] != ignore) names.Add(_hits[i].name);
            return names;
        }

        /// <summary>Grid search over the floor: can a capsule walk from one point to another?</summary>
        bool Walk(Vector2 from, Vector2 to, float floor, float radius, float height, Collider ignore = null)
        {
            var start = Key(from); var goal = Key(to);
            var queue = new Queue<Vector2Int>(); var seen = new HashSet<Vector2Int> { start }; queue.Enqueue(start);
            while (queue.Count > 0)
            {
                var c = queue.Dequeue();
                if ((c - goal).sqrMagnitude <= 1) return true;
                foreach (var step in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right })
                {
                    var n = c + step;
                    if (Mathf.Abs(n.x * Cell) > D.halfWidth || Mathf.Abs(n.y * Cell) > D.halfLength || !seen.Add(n)) continue;
                    if (Touching(n.x * Cell, n.y * Cell, floor, radius, height, ignore).Count == 0) queue.Enqueue(n);
                }
            }
            return false;
        }

        static Vector2Int Key(Vector2 p) => new Vector2Int(Mathf.RoundToInt(p.x / Cell), Mathf.RoundToInt(p.y / Cell));
        Vector2 Entry(BusLayout.Door door) => new Vector2(D.halfWidth - 0.45f, door.z);

        // Guards against checks that pass because the physics queries see nothing.
        [Test] public void The_Checks_Notice_Collisions_And_A_Blocked_Aisle()
        {
            var seat = D.seats[0]; CollectionAssert.IsNotEmpty(Touching(seat.x, seat.z, D.floorY, D.crewRadius, 1.80f), "standing in a seat");
            var nav = D.Of(StationId.Navigator); CollectionAssert.Contains(Touching(nav.x, nav.z, D.floorY, D.crewRadius, 1.80f), "Crew_Navigator");
            var mechanic = D.Of(StationId.Mechanic);
            var barrier = new GameObject("barrier").AddComponent<BoxCollider>(); barrier.transform.SetParent(_bus.transform, false);
            barrier.transform.localPosition = new Vector3(0f, D.floorY + 1f, -3f); barrier.size = new Vector3(2.4f, 2f, 0.1f); Physics.SyncTransforms();
            Assert.IsFalse(Walk(Entry(D.doors[0]), new Vector2(mechanic.x, mechanic.z), D.floorY, D.crewRadius, 1.80f, _bus.Crew[StationId.Mechanic]), "a barrier across the bus stops the walker");
            Object.DestroyImmediate(barrier.gameObject); Physics.SyncTransforms();
        }

        [Test] public void Eight_Crew_Stand_At_Their_Stations_Without_Touching_Anything()
        {
            Assert.AreEqual(8, D.stations.Length);
            foreach (var s in D.stations)
                CollectionAssert.IsEmpty(Touching(s.x, s.z, s.y, D.crewRadius, s.height, _bus.Crew[s.Id]), s.id + " overlaps");
        }

        [Test] public void Controls_Are_In_Reach_And_Seen_And_Interaction_Zones_Are_Separate()
        {
            foreach (var s in D.stations)
            {
                Assert.LessOrEqual(new Vector2(s.x - s.cx, s.z - s.cz).magnitude, D.maxReach, s.id + " reach");
                Assert.That(s.cy - s.y, Is.InRange(0.70f, 1.60f), s.id + " control height");
                var eye = W(new Vector3(s.x, s.y + s.eye, s.z)); var target = W(s.Control);
                _bus.Crew[s.Id].enabled = false; Physics.SyncTransforms();
                float length = Vector3.Distance(eye, target);
                bool hit = _physics.Raycast(eye, (target - eye) / length, out var h, length - 0.12f);
                Assert.IsFalse(hit, s.id + " control hidden behind " + (hit ? h.collider.name : ""));
                Assert.Less(s.y + s.eye + 0.1f, D.ceilingY, s.id + " camera under the ceiling");
                Assert.AreEqual(0, _physics.OverlapSphere(eye, 0.10f, _hits, ~0, QueryTriggerInteraction.Ignore), s.id + " camera inside geometry");
                _bus.Crew[s.Id].enabled = true; Physics.SyncTransforms();
                foreach (var other in D.stations)
                    if (other.id != s.id) Assert.GreaterOrEqual(Vector2.Distance(new Vector2(s.x, s.z), new Vector2(other.x, other.z)), 2f * D.zoneRadius, s.id + " zone overlaps " + other.id);
            }
        }

        [Test] public void Driver_And_Navigator_Both_See_The_Road()
        {
            foreach (var id in new[] { StationId.Driver, StationId.Navigator })
            {
                var s = D.Of(id); _bus.Crew[id].enabled = false; Physics.SyncTransforms();
                var eye = W(new Vector3(s.x, s.y + s.eye, s.z)); var road = W(new Vector3(0f, 0f, D.halfLength + 15f));
                bool hit = _physics.Raycast(eye, (road - eye).normalized, out var h, Vector3.Distance(eye, road));
                Assert.IsFalse(hit, id + " view blocked by " + (hit ? h.collider.name : ""));
                _bus.Crew[id].enabled = true; Physics.SyncTransforms();
            }
        }

        [Test] public void Everyone_Can_Walk_From_The_Front_Door_To_Their_Station_While_The_Other_Seven_Stand()
        {
            var door = Entry(D.doors[0]);
            foreach (var s in D.stations)
                Assert.IsTrue(Walk(door, new Vector2(s.x, s.z), D.floorY, D.crewRadius, 1.80f, _bus.Crew[s.Id]), s.id + " cannot be reached");
        }

        [Test] public void Passengers_Get_From_Both_Doors_To_Every_Seat_Past_A_Full_Crew()
        {
            Assert.AreEqual(24, D.seats.Length, "design capacity of the City Bus");
            foreach (var door in D.doors)
            {
                int i = 0;
                foreach (var seat in D.seats)
                {
                    i++;
                    // the aisle spot beside the seat's row: singles are entered from 0.49, the driver-side pairs from -0.06
                    float x = seat.x > 0f ? 0.49f : seat.z < -2.5f ? -0.06f : -0.49f;
                    Assert.IsTrue(Walk(Entry(door), new Vector2(x, seat.z), D.floorY, D.passengerRadius, 1.75f), "seat " + i + " from the " + door.id + " door");
                }
            }
            var all = new List<Vector2>(); foreach (var p in D.seats) all.Add(new Vector2(p.x, p.z)); foreach (var p in D.standing) all.Add(new Vector2(p.x, p.z));
            for (int a = 0; a < all.Count; a++)
            {
                for (int b = a + 1; b < all.Count; b++) Assert.GreaterOrEqual(Vector2.Distance(all[a], all[b]), 2f * D.passengerRadius - 0.005f, "passengers " + a + " and " + b);
                foreach (var s in D.stations) Assert.GreaterOrEqual(Vector2.Distance(all[a], new Vector2(s.x, s.z)), D.passengerRadius + D.crewRadius, "passenger " + a + " in " + s.id);
            }
            Assert.AreEqual(all.Count, _bus.PassengersShown, "24 seated and the standing passengers are in the scene");
        }

        [Test] public void Doorways_Stay_Free_Of_Crew_And_Furniture()
        {
            foreach (var door in D.doors)
                for (float z = door.z - door.width / 2f + D.crewRadius; z <= door.z + door.width / 2f - D.crewRadius + 0.001f; z += 0.1f)
                    CollectionAssert.IsEmpty(Touching(D.halfWidth - D.crewRadius, z, D.floorY, D.crewRadius, 1.80f), door.id + " doorway at z " + z);
        }

        [Test] public void The_Roof_Operator_Climbs_Through_The_Hatch_And_Works_On_The_Roof()
        {
            var op = D.Of(StationId.RoofOperator); var h = D.hatch;
            Assert.GreaterOrEqual(h.size, 2f * D.crewRadius + 0.05f, "hatch wide enough");
            Assert.AreEqual(op.x, h.x, 0.01f); Assert.AreEqual(op.z, h.z, 0.01f, "hatch is straight above the ladder stand");
            for (float feet = D.floorY; feet <= D.roofY; feet += 0.1f)
                CollectionAssert.IsEmpty(Touching(h.x, h.z, feet, D.crewRadius, 1.80f, _bus.Crew[StationId.RoofOperator]), "climbing, feet at " + feet);
            var work = D.roofWork;
            CollectionAssert.IsEmpty(Touching(work.x, work.z, D.roofY, D.crewRadius, 1.80f), "roof work spot");
            Assert.IsTrue(Walk(new Vector2(h.x, h.z), new Vector2(work.x, work.z), D.roofY, D.crewRadius, 1.80f), "hatch to luggage rack");
            Assert.LessOrEqual(new Vector2(work.x - work.cx, work.z - work.cz).magnitude, D.maxReach, "rack in reach");
            Assert.That(work.cy - D.roofY, Is.InRange(0.70f, 1.60f));
        }

        [Test] public void Station_Ownership_Works_At_Every_Crew_Size_With_Swaps_And_Disconnects()
        {
            foreach (int count in new[] { 2, 3, 4, 6, 8 })
            {
                for (int i = 0; i < count; i++)
                {
                    var s = D.stations[i];
                    Assert.IsTrue(_bus.TryInteract(s.Id, new PlayerId((ulong)(i + 1)), s.Stand).IsOk, count + " players: " + s.id);
                }
                for (int i = 0; i < D.stations.Length; i++)
                    Assert.AreEqual(i < count ? StationRules.ManualEfficiency : StationRules.ClunkyAutoEfficiency, _bus.Stations[D.stations[i].Id].Efficiency, count + " players, " + D.stations[i].id);
                foreach (var s in D.stations) _bus.Stations[s.Id].SetOperator(PlayerId.None);
            }

            var driver = D.Of(StationId.Driver); var nav = D.Of(StationId.Navigator);
            var one = new PlayerId(1); var two = new PlayerId(2);
            Assert.AreEqual(ErrorCode.Denied, _bus.TryInteract(StationId.Driver, one, nav.Stand).Code, "not from the navigator's spot");
            Assert.IsTrue(_bus.TryInteract(StationId.Driver, one, driver.Stand).IsOk);
            Assert.AreEqual(ErrorCode.Denied, _bus.TryInteract(StationId.Driver, two, driver.Stand).Code, "second claim loses");
            Assert.AreEqual(ErrorCode.Conflict, _bus.TryInteract(StationId.Navigator, one, nav.Stand).Code, "no double-hat unless allowed");
            _bus.Registry.AllowDoubleHat = true; Assert.IsTrue(_bus.TryInteract(StationId.Navigator, one, nav.Stand).IsOk); _bus.Registry.AllowDoubleHat = false;
            _bus.Stations[StationId.Driver].SetOperator(PlayerId.None);   // disconnect or swap
            Assert.IsTrue(_bus.TryInteract(StationId.Driver, two, driver.Stand).IsOk, "the free seat can be taken over");
        }

        [Test] public void The_Layout_Holds_In_A_Moving_Turned_Bus()
        {
            _bus.transform.SetPositionAndRotation(new Vector3(120f, 0f, -45f), Quaternion.Euler(0f, 137f, 0f)); Physics.SyncTransforms();
            Eight_Crew_Stand_At_Their_Stations_Without_Touching_Anything();
            Driver_And_Navigator_Both_See_The_Road();
        }

        [UnityTest] public IEnumerator Pictures_Of_The_Greybox_Are_Saved()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) Assert.Ignore("no graphics device");
            var active = SceneManager.GetActiveScene(); SceneManager.SetActiveScene(_scene);
            var cam = new GameObject("ShotCamera").AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.55f, 0.65f, 0.75f);
            yield return null;
            foreach (var r in _bus.RoofShell) r.enabled = false; foreach (var r in _bus.RoofEquipment) r.enabled = false;
            cam.orthographic = true; cam.orthographicSize = 2.2f; cam.transform.SetPositionAndRotation(new Vector3(0f, 20f, 0f), Quaternion.Euler(90f, -90f, 0f));
            Shot(cam, "greybox_top", 2000, 600);
            foreach (var r in _bus.KerbWall) r.enabled = false; foreach (var r in _bus.RoofEquipment) r.enabled = true;
            cam.orthographicSize = 3.0f; cam.transform.SetPositionAndRotation(new Vector3(20f, 2.2f, 0f), Quaternion.Euler(0f, -90f, 0f));
            Shot(cam, "greybox_side", 2000, 800);
            cam.orthographic = false; cam.fieldOfView = 55f; foreach (var r in _bus.RoofEquipment) r.enabled = false;
            cam.transform.position = new Vector3(7f, 7.5f, 9f); cam.transform.LookAt(new Vector3(0f, 0.8f, -0.5f));
            Shot(cam, "greybox_cutaway", 1600, 1000);
            foreach (var r in _bus.RoofShell) r.enabled = true; foreach (var r in _bus.RoofEquipment) r.enabled = true; foreach (var r in _bus.KerbWall) r.enabled = true;
            cam.fieldOfView = 80f; cam.transform.position = new Vector3(0.1f, 2.3f, 5.6f); cam.transform.LookAt(new Vector3(0f, 1.1f, -1f));
            Shot(cam, "greybox_inside", 1600, 1000);
            Object.Destroy(cam.gameObject); SceneManager.SetActiveScene(active);
        }

        static void Shot(Camera cam, string name, int w, int h)
        {
            var rt = new RenderTexture(w, h, 24); cam.targetTexture = rt; cam.Render();
            var old = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
            RenderTexture.active = old; cam.targetTexture = null;
            var dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "docs", "img", "layout"));
            Directory.CreateDirectory(dir); File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            Object.Destroy(tex); rt.Release(); Object.Destroy(rt);
        }
    }
}
