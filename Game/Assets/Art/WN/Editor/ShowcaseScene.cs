using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using TerribleTransit.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace TerribleTransit.WN.Editor
{
    /// <summary>
    /// The showcase: one believable street of the Terrible Transit town (road along +Z, bakery side on +X) with the
    /// bus, the stop, traffic, people and the weather system, plus the screenshots taken in it.
    /// </summary>
    public static class ShowcaseScene
    {
        public const string Scene = WNProofBuilder.Root + "/Scenes/TT_Benchmarks.unity";
        const string Passengers = WNProofBuilder.Root + "/Prefabs/Passengers";
        const string Crew = WNProofBuilder.Root + "/Prefabs/Crew";
        const string Dressing = TownBuilder.Town + "/dressing.json";
        static readonly string Docs = Path.GetFullPath(Path.Combine(Application.dataPath, "../../docs/img"));

        const float RoadCentre = -1.5f, KerbTop = 0.15f, FrontEast = 10.2f, FrontWest = -12.2f;
        static readonly Vector3 Bus = new Vector3(1.55f, 0f, 0f);
        static readonly HashSet<string> Missing = new HashSet<string>();

        static string PrefabPath(string name)
        {
            foreach (var dir in new[] { TownBuilder.Prefabs, WNProofBuilder.Root + "/Prefabs/Benchmarks", Passengers, Crew, WNProofBuilder.Root + "/Prefabs" })
                if (File.Exists($"{dir}/{name}.prefab")) return $"{dir}/{name}.prefab";
            return null;
        }

        /// <summary>A missing asset is an error, not an empty spot nobody notices.</summary>
        static GameObject Place(string name, Vector3 position, float yaw, Transform parent = null)
        {
            var path = PrefabPath(name);
            if (path == null)
            {
                if (Missing.Add(name)) Debug.LogError("showcase: no prefab for " + name);
                return null;
            }
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            instance.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            if (parent != null) instance.transform.SetParent(parent, true);
            return instance;
        }

        static Bounds BoundsOf(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>().Where(r => !(r is ParticleSystemRenderer)).ToArray();
            var b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            return b;
        }

        /// <summary>Buildings side by side along the street, fronts on one line, facing the road.</summary>
        static void Row(IEnumerable<string> names, float frontX, float startZ, bool east, Transform parent)
        {
            var z = startZ;
            foreach (var name in names)
            {
                var building = Place(name, new Vector3(0f, KerbTop, 0f), east ? -90f : 90f, parent);
                if (building == null) continue;
                var b = BoundsOf(building);
                // the collider, not the awning or sign, marks the wall line
                var wall = building.GetComponentsInChildren<BoxCollider>().OrderByDescending(c => c.bounds.size.x * c.bounds.size.y * c.bounds.size.z).FirstOrDefault();
                var face = wall != null ? wall.bounds : b;
                building.transform.position += new Vector3(east ? frontX - face.min.x : frontX - face.max.x, 0f, z - face.min.z);
                z += face.size.z + 0.02f;
                Dress(building, name);
            }
        }

        static void Dress(GameObject building, string name)
        {
            if (!File.Exists(Dressing)) return;
            var all = JObject.Parse(File.ReadAllText(Dressing));
            if (!(all[name] is JArray list)) return;
            foreach (var item in list)
            {
                var prop = Place((string)item["prop"], Vector3.zero, 0f);
                if (prop == null) continue;
                prop.transform.SetParent(building.transform, false);
                prop.transform.localPosition = new Vector3((float)item["x"], (float)item["y"], (float)item["z"]);
                prop.transform.localRotation = Quaternion.Euler(0f, (float?)item["yaw"] ?? 0f, 0f);
            }
        }

        static Material Flat(string name, Color colour, int family)
        {
            var folder = WNProofBuilder.Root + "/Benchmarks/Materials";
            WNProofBuilder.EnsureFolder(folder);
            var m = WNProofBuilder.GetOrCreateMaterial(folder, name, new WNProofBuilder.MatSpec { Toybox = true, Srgb = colour, Emission = Color.black });
            m.SetFloat("_Family", family);
            EditorUtility.SetDirty(m);
            return m;
        }

        static void Slab(string name, Vector3 centre, Vector3 size, Color colour, int family, Transform parent)
        {
            var slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            slab.name = name; slab.transform.SetParent(parent, false);
            slab.transform.position = centre; slab.transform.localScale = size;
            slab.GetComponent<Renderer>().sharedMaterial = Flat(name, colour, family);
        }

        static void Ground(Transform parent)
        {
            // under the kit pieces, so gaps never show the void; family numbers as in surfaces.py
            Slab("bm_ground", new Vector3(0f, -0.32f, 0f), new Vector3(200f, 0.2f, 220f), new Color(0.40f, 0.52f, 0.31f), 12, parent);
            Slab("bm_asphalt", new Vector3(RoadCentre, -0.13f, 0f), new Vector3(9f, 0.2f, 160f), new Color(0.29f, 0.31f, 0.34f), 11, parent);
            Slab("bm_pavement_east", new Vector3(10f, 0.02f, 0f), new Vector3(14f, 0.25f, 160f), new Color(0.66f, 0.64f, 0.60f), 10, parent);
            Slab("bm_pavement_west", new Vector3(-13f, 0.02f, 0f), new Vector3(14f, 0.25f, 160f), new Color(0.66f, 0.64f, 0.60f), 10, parent);
            for (var z = -72f; z <= 72f; z += 6f)
            {
                var road = Place("Street_Road", new Vector3(RoadCentre, 0f, z), 0f, parent);
                if (road == null) break;
                if (Mathf.Abs(z + 18f) < 0.1f) { Object.DestroyImmediate(road); Place("Street_Crossing", new Vector3(RoadCentre, 0f, z), 0f, parent); }
            }
        }

        static void Town(Transform parent)
        {
            var east = new[] { "Town_Corner", "Town_HouseTall", "Town_Cafe", "BM_ShopHouse", "Town_Grocery", "Town_HouseWide", "BM_ShopHouse_Books", "Town_Commercial" };
            var west = new[] { "Town_Commercial", "Town_HouseWide", "BM_ShopHouse_Flowers", "Town_HouseTall", "Town_Grocery", "Town_Cafe", "Town_HouseWide", "Town_Corner" };
            Row(east, FrontEast, -34f, true, parent);
            Row(west, FrontWest, -36f, false, parent);
            // a second line of roofs behind, so the street does not end at its own walls
            Row(new[] { "Town_HouseTall", "Town_HouseWide", "Town_Commercial", "Town_HouseTall", "Town_HouseWide", "Town_HouseTall" }, FrontEast + 14f, -40f, true, parent);
            Row(new[] { "Town_HouseWide", "Town_HouseTall", "Town_HouseWide", "Town_Commercial", "Town_HouseTall", "Town_HouseWide" }, FrontWest - 14f, -40f, false, parent);
        }

        static void Furniture(Transform parent)
        {
            Place("BM_BusStop", new Vector3(5.2f, KerbTop, 6f), -90f, parent);
            foreach (var z in new[] { -40f, -26f, -12f, 16f, 30f, 44f })
            {
                Place("Street_Lamp", new Vector3(3.9f, KerbTop, z), -90f, parent);
                Place("Street_Lamp", new Vector3(-7f, KerbTop, z + 7f), 90f, parent);
            }
            for (var z = -44f; z <= 50f; z += 9.5f)
            {
                Place(Mathf.RoundToInt(z) % 2 == 0 ? "Veg_TreeRound" : "Veg_TreeTall", new Vector3(-7.6f, KerbTop, z + 2f), z * 13f, parent);
                Place("Veg_Planter", new Vector3(-7.4f, KerbTop, z + 6.5f), 0f, parent);
            }
            Place("Veg_TreeSmall", new Vector3(9.2f, KerbTop, 13f), 0f, parent);
            Place("Veg_TreeRound", new Vector3(8.8f, KerbTop, -24f), 40f, parent);
            Place("Veg_Bush", new Vector3(9.6f, KerbTop, -6.5f), 0f, parent);
            Place("Veg_FlowerBed", new Vector3(8.9f, KerbTop, 16.5f), 90f, parent);
            Place("Veg_Hedge", new Vector3(9.6f, KerbTop, 24f), 90f, parent);
            Place("Street_Bench", new Vector3(8.8f, KerbTop, -9f), -90f, parent);
            Place("Street_Bin", new Vector3(4.2f, KerbTop, -10.5f), -90f, parent);
            Place("Street_Mailbox", new Vector3(4.3f, KerbTop, 12.6f), -90f, parent);
            Place("Street_UtilityBox", new Vector3(9.8f, KerbTop, 20f), -90f, parent);
            Place("Street_TrafficLight", new Vector3(3.8f, KerbTop, -15.2f), 180f, parent);
            Place("Street_TrafficLight", new Vector3(-6.8f, KerbTop, -20.8f), 0f, parent);
            Place("Street_Sign_Stop", new Vector3(-6.8f, KerbTop, 13f), 180f, parent);
            Place("Street_Sign_Direction", new Vector3(4f, KerbTop, -22f), 180f, parent);
            Place("Street_Manhole", new Vector3(-3.4f, 0.005f, -7f), 0f, parent);
            Place("Street_Drain", new Vector3(2.85f, 0.005f, 11f), 0f, parent);
            for (var z = 20f; z <= 26f; z += 2f) Place("Street_Bollard", new Vector3(3.7f, KerbTop, z), 0f, parent);
            Place("Street_Fence", new Vector3(-9.5f, KerbTop, -30f), 90f, parent);
            Place("Street_Barrier", new Vector3(-5.4f, 0f, 27f), 75f, parent);
        }

        static void TrafficAndProps(Transform parent)
        {
            Place("Car_Hatch", new Vector3(-4f, 0f, 15f), 180f, parent);
            Place("Car_Saloon", new Vector3(-4f, 0f, -27f), 180f, parent);
            Place("Van_Delivery", new Vector3(-4f, 0f, 34f), 180f, parent);
            Place("Car_Classic", new Vector3(1.4f, 0f, 21f), 0f, parent);
            Place("Truck_Service", new Vector3(1.4f, 0f, -33f), 0f, parent);
            var props = new[] { "Prop_Suitcase", "Prop_SuitcaseOld", "Prop_Backpack", "Prop_ShoppingBag", "Prop_Umbrella", "Prop_Toolbox", "Prop_Wrench",
                "Prop_CleaningCart", "Prop_Mop", "Prop_Broom", "Prop_ExtinguisherRack", "Prop_Radio", "Prop_CrateOfApples", "Prop_FoldingSeat" };
            for (var i = 0; i < props.Length; i++)
                Place(props[i], new Vector3(5.2f + (i / 7) * 1.1f, KerbTop, -2.2f - (i % 7) * 0.75f), -90f, parent);
        }

        static void People(Transform parent, List<GameObject> posed)
        {
            var idle = AssetDatabase.LoadAllAssetsAtPath(WNProofBuilder.Root + "/Passengers/passenger_anims.fbx").OfType<AnimationClip>()
                .FirstOrDefault(c => c.name.EndsWith("idle", StringComparison.Ordinal));
            void Person(string name, Vector3 at, float yaw, int dress)
            {
                var go = Place(name, at, yaw, parent);
                if (go == null) return;
                var figure = go.GetComponent<PassengerFigure>();
                if (figure != null) figure.Dress(dress);
                if (idle != null) idle.SampleAnimation(go, 0.4f + posed.Count * 0.13f);
                posed.Add(go);
            }
            var names = PassengerBuilder.Names;
            for (var i = 0; i < 4; i++) Person(names[i], new Vector3(4.1f + (i % 2) * 0.35f, KerbTop, 8.4f - i * 0.75f), -90f + i * 9f, i % 2);
            // line-ups for inspection: passengers, then the crew in station order
            for (var i = 0; i < names.Length; i++) Person(names[i], new Vector3(5.2f + i * 0.0f, KerbTop, -12.5f - i * 0.85f), -90f, 0);
            var crew = new[] { "crew_driver", "crew_navigator", "crew_conductor", "crew_door", "crew_mechanic", "crew_roof", "crew_entertainer", "crew_supervisor" };
            for (var i = 0; i < crew.Length; i++) Person(crew[i], new Vector3(6.6f, KerbTop, -12.5f - i * 0.85f), -90f, 0);
        }

        public static void Build()
        {
            Missing.Clear();
            WNProofBuilder.EnsureFolder(WNProofBuilder.Root + "/Scenes");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Transform Group(string name) => new GameObject(name).transform;

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            var camera = new GameObject("Main Camera", typeof(Camera)).GetComponent<Camera>();
            camera.tag = "MainCamera"; camera.farClipPlane = 600f; camera.nearClipPlane = 0.05f;
            ToyboxSetup.Grade(camera);

            Ground(Group("Ground"));
            Town(Group("Town"));
            Furniture(Group("Street furniture"));
            TrafficAndProps(Group("Traffic and props"));
            var posed = new List<GameObject>();
            People(Group("People"), posed);
            var bus = Place("TT_CityBus14", Bus, 0f);

            // dry insides: the bus cabin and the space under the stop's canopy
            Transform Shelter(string name, Vector3 centre, Vector3 size)
            {
                var t = new GameObject(name).transform;
                t.position = centre; t.localScale = size;
                return t;
            }
            var shelters = new List<Transform> { Shelter("dry_cabin", Bus + new Vector3(0f, 1.78f, 0f), new Vector3(2.8f, 2.75f, 14.3f)) };
            var stop = GameObject.Find("BM_BusStop");
            var canopy = stop == null ? null : stop.GetComponentsInChildren<Renderer>().FirstOrDefault(r => r.name == "BM_BusStop_Shelter");
            if (canopy != null)
            {
                var b = canopy.bounds;
                shelters.Add(Shelter("dry_stop", new Vector3(b.center.x, (b.max.y - 0.12f) * 0.5f, b.center.z), new Vector3(b.size.x - 0.2f, b.max.y - 0.12f, b.size.z - 0.2f)));
            }
            var spray = new List<Transform>();
            if (bus != null)
                foreach (var wheel in bus.GetComponentsInChildren<Renderer>().Where(r => r.name.StartsWith("wheel_") && r.name.EndsWith("_tyre")))
                {
                    var point = new GameObject("spray_" + wheel.name).transform;
                    point.position = new Vector3(wheel.bounds.center.x, 0.12f, wheel.bounds.min.z);
                    spray.Add(point);
                }
            var weather = ToyboxSetup.CreateWeather(sun, new Vector3(0f, 3f, 0f), new Vector3(34f, 16f, 90f), 0f,
                shelters.ToArray(), spray.ToArray(), 9f);
            weather.Apply("sunny");

            var perf = new GameObject("Performance").AddComponent<BenchmarkPerf>();
            perf.Weather = weather;
            perf.CrowdPrefabs = PassengerBuilder.Names.Select(n => PrefabPath(n)).Where(p => p != null).Select(AssetDatabase.LoadAssetAtPath<GameObject>).ToArray();
            perf.CrewPrefabs = new[] { "crew_driver", "crew_navigator", "crew_conductor", "crew_door", "crew_mechanic", "crew_roof", "crew_entertainer", "crew_supervisor" }
                .Select(PrefabPath).Where(p => p != null).Select(AssetDatabase.LoadAssetAtPath<GameObject>).ToArray();
            perf.CrowdOrigin = new Vector3(3.6f, KerbTop, -8f);
            BenchmarkPerf.View View(string name, Vector3 from, Vector3 to, float fov, string sky) =>
                new BenchmarkPerf.View { Name = name, From = from, To = to, Fov = fov, Weather = sky };
            var chaseFrom = Bus + new Vector3(0f, 7f, -15f);
            var chaseTo = Bus + new Vector3(0f, 1.6f, 4f);
            perf.Views = new[]
            {
                View("gameplay_chase", chaseFrom, chaseTo, 60f, "sunny"),
                View("cabin_first_person", Bus + new Vector3(0.1f, 2f, 3.6f), Bus + new Vector3(-0.1f, 1.4f, -3f), 75f, "sunny"),
                View("stop_with_crowd", new Vector3(-3.2f, 2.4f, 2f), new Vector3(5.2f, 1.2f, -4f), 55f, "sunny"),
                View("street_long", new Vector3(-1.5f, 4f, -46f), new Vector3(0f, 2f, 10f), 60f, "sunny"),
                View("gameplay_chase_rain", chaseFrom, chaseTo, 60f, "rain"),
                View("street_long_rain", new Vector3(-1.5f, 4f, -46f), new Vector3(0f, 2f, 10f), 60f, "rain"),
                View("gameplay_chase_fog", chaseFrom, chaseTo, 60f, "fog"),
            };
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), Scene);
            AssetDatabase.SaveAssets();
        }

        // ---------------------------------------------------------------- screenshots

        public static void Capture()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                throw new InvalidOperationException("screenshots need a graphics device: run without -nographics");
            var async = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false;
            try
            {
                EditorSceneManager.OpenScene(Scene);
                var weather = Object.FindFirstObjectByType<ToyboxWeather>();
                foreach (var skin in Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None)) skin.forceMatrixRecalculationPerRender = true;
                weather.Apply("sunny");
                var p = new Vector3(4.1f, KerbTop, 8.4f);
                // the four benchmark views keep their names, so before and after can be compared
                Shot(weather, "benchmarks/01_overview", new Vector3(-11f, 7f, 22f), new Vector3(4f, 2f, 3f), 45f);
                Shot(weather, "benchmarks/02_gameplay_chase", Bus + new Vector3(0f, 7f, -15f), Bus + new Vector3(0f, 1.6f, 4f), 60f);
                Shot(weather, "benchmarks/03_cabin_first_person", Bus + new Vector3(0.1f, 2.0f, 3.6f), Bus + new Vector3(-0.1f, 1.4f, -3f), 75f);
                Shot(weather, "benchmarks/04_cockpit", Bus + new Vector3(0.1f, 2.0f, 3.4f), Bus + new Vector3(-0.5f, 1.3f, 7f), 75f);
                Shot(weather, "benchmarks/05_passenger_close", p + new Vector3(-2.3f, 1.35f, 0.7f), p + new Vector3(0f, 0.9f, 0f), 35f);
                Shot(weather, "benchmarks/06_stop_from_road", new Vector3(-3.2f, 1.9f, 14f), new Vector3(5.2f, 1.5f, 5.5f), 50f);
                Shot(weather, "benchmarks/07_stop_at_80m", new Vector3(1.55f, 2.6f, -74f), new Vector3(3f, 2.2f, 6f), 60f);
                var bakery = GameObject.Find("BM_ShopHouse");
                var front = bakery == null ? new Vector3(FrontEast, 0f, 0f) : new Vector3(FrontEast, 0f, BoundsOf(bakery).center.z);
                Shot(weather, "benchmarks/08_building_front", front + new Vector3(-8.5f, 3.2f, -1f), front + new Vector3(0f, 3.2f, 0f), 62f);
                Shot(weather, "benchmarks/09_building_corner", front + new Vector3(-9f, 5.5f, 14f), front + new Vector3(0f, 3f, 0f), 50f);

                Shot(weather, "showcase/street_road_level", new Vector3(-3.6f, 1.7f, -26f), new Vector3(0.5f, 2.2f, 4f), 62f);
                Shot(weather, "showcase/street_aerial", new Vector3(-20f, 22f, -34f), new Vector3(2f, 0f, 2f), 48f);
                Shot(weather, "showcase/storefront_close", front + new Vector3(-3.4f, 1.7f, -1.8f), front + new Vector3(0.5f, 1.4f, 0.3f), 55f);
                Shot(weather, "showcase/passengers_lineup", new Vector3(-0.2f, 2.2f, -15.5f), new Vector3(5.6f, 0.9f, -15.5f), 50f);
                Shot(weather, "showcase/crew_lineup", new Vector3(3.2f, 2.6f, -20.8f), new Vector3(6.6f, 0.9f, -15f), 55f);
                Shot(weather, "showcase/props", new Vector3(2.6f, 2.4f, -2.5f), new Vector3(5.8f, 0.4f, -4.6f), 50f);
                Shot(weather, "showcase/traffic", new Vector3(2.5f, 3f, 25f), new Vector3(-3.5f, 0.8f, 13f), 55f);
                Shot(weather, "showcase/bus_close", new Vector3(-6f, 3f, 11f), new Vector3(1.55f, 1.8f, 4f), 45f);
                Shot(weather, "showcase/materials_close", new Vector3(4.6f, 1.5f, -3.4f), new Vector3(1.55f, 1.2f, -1f), 45f);

                foreach (var sky in new[] { "sunny", "overcast", "rain", "fog", "golden_hour" })
                {
                    weather.Apply(sky);
                    Shot(weather, $"weather/{sky}_chase", Bus + new Vector3(0f, 7f, -15f), Bus + new Vector3(0f, 1.6f, 4f), 60f);
                    Shot(weather, $"weather/{sky}_street", new Vector3(-3.6f, 2.2f, 17f), new Vector3(4f, 1.6f, -2f), 58f);
                }
                weather.Apply("rain");
                Shot(weather, "weather/rain_cabin", Bus + new Vector3(0.1f, 2.0f, 3.6f), Bus + new Vector3(-0.1f, 1.4f, -3f), 75f);
                Shot(weather, "weather/rain_window_close", new Vector3(4.4f, 2f, 2.5f), Bus + new Vector3(1.4f, 1.9f, 0.5f), 45f);
                weather.Apply("sunny");
            }
            finally { ShaderUtil.allowAsyncCompilation = async; }
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        static void Shot(ToyboxWeather weather, string name, Vector3 from, Vector3 to, float fov)
        {
            var camera = Camera.main;
            camera.transform.position = from;
            camera.transform.LookAt(to);
            camera.fieldOfView = fov;
            weather.PushGlobals();
            weather.Prewarm(camera);
            var target = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32);
            target.Create();
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
            RenderPipeline.SubmitRenderRequest(camera, request);      // the first request warms up shaders
            RenderPipeline.SubmitRenderRequest(camera, request);
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            var image = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
            image.Apply();
            RenderTexture.active = previous;
            var path = Path.Combine(Docs, name + ".png");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, image.EncodeToPNG());
            Object.DestroyImmediate(image);
            target.Release();
            Object.DestroyImmediate(target);
        }
    }
}
