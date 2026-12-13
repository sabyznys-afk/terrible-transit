using System;
using System.Collections.Generic;
using System.Globalization;
using TerribleTransit.CityGen;
using TerribleTransit.Contracts;
using TerribleTransit.WN;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace TerribleTransit.Game
{
    /// <summary>
    /// The generated city in the scene. The plan comes from <see cref="CityGenerator"/> with the seed of the committed
    /// manifest (Resources/city_manifest.json, or -citySeed N), so every load builds the same city. It is drawn in tiles:
    /// authored prefabs close by, generated architecture with windows in the middle distance, plain masses beyond.
    /// Scenery only: no colliders.
    /// </summary>
    public sealed class CityWorld : MonoBehaviour
    {
        const float TileM = 128f, NearM = 120f, MidM = 360f, KeepM = 620f, HysteresisM = 30f, Every = 0.2f;

        public CityPlan Plan { get; private set; }
        public float GenerateMs { get; private set; }
        public float BuildMs { get; private set; }
        public int TotalTiles => _tiles.Count;
        public int ActiveNearTiles { get; private set; }
        public int ActiveMidTiles { get; private set; }
        public int ActiveFarTiles { get; private set; }
        /// <summary>The camera detail follows; when unset, the main or first active camera.</summary>
        public Camera Target;

        sealed class Tile
        {
            public Rect Area;
            public GameObject Root, Near;
            public readonly List<BuildingSpec> Generated = new List<BuildingSpec>(), Stands = new List<BuildingSpec>();
            public readonly List<Prop> Trees = new List<Prop>();
            public GameObject Gen0, Gen1, Stand0, Stand1, Woods;
            public float Distance;
            public int Level = -1;
        }

        readonly Dictionary<(int, int), Tile> _tiles = new Dictionary<(int, int), Tile>();
        readonly List<Tile> _order = new List<Tile>();
        readonly HashSet<Mesh> _meshes = new HashSet<Mesh>();
        Material _material, _water;
        Texture2D _palette;
        float _wait;

        // ------------------------------------------------------------ what the plan is built from

        /// <summary>The route sampled every 4 m, chunk by chunk (the generator tests sample it the same way).</summary>
        public static List<P2> RouteLine(IRouteSource route)
        {
            var line = new List<P2>();
            for (int c = 0; c < route.ChunkCount; c++)
            {
                float length = route.GetChunk(c).Value.LengthMeters;
                for (float d = 0f; d < length; d += 4f) { var p = route.Sample(c, d / length).Position; line.Add(new P2(p.X, p.Z)); }
            }
            var end = route.Sample(route.ChunkCount - 1, 1f).Position;
            line.Add(new P2(end.X, end.Z));
            return line;
        }

        public static AssetCatalog LoadCatalog()
        {
            var text = Resources.Load<TextAsset>("city_catalog");
            return text != null ? AssetCatalog.Parse(text.text) : AssetCatalog.Empty;
        }

        public static CityGenerationConfig LoadConfig()
        {
            var text = Resources.Load<TextAsset>("city_manifest");
            var config = text != null ? CityManifest.FromJson(text.text).Config : new CityGenerationConfig();
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-citySeed");
            if (i >= 0 && i + 1 < args.Length && int.TryParse(args[i + 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var seed)) config.Seed = seed;
            return config;
        }

        // ------------------------------------------------------------ building

        public static CityWorld Build(IRouteSource route, IReadOnlyList<float> stops, GameObject[] prefabs, GameObject busStop)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var plan = CityGenerator.Generate(LoadConfig(), RouteLine(route), stops, LoadCatalog());
            var root = new GameObject("Street");
            var world = root.AddComponent<CityWorld>();
            world.Plan = plan;
            world.GenerateMs = clock.ElapsedMilliseconds;
            world.Assemble(route, stops, prefabs, busStop);
            world.BuildMs = clock.ElapsedMilliseconds - world.GenerateMs;
            Debug.Log($"city seed {plan.Manifest.Config.Seed} v{CityManifest.GeneratorVersion}: {plan.Buildings.Count} buildings, plan {plan.Manifest.PlanHash}, generate {world.GenerateMs:0} ms, build {world.BuildMs:0} ms");
            return world;
        }

        void Assemble(IRouteSource route, IReadOnlyList<float> stops, GameObject[] prefabs, GameObject busStop)
        {
            _palette = MegacityGeography.CreatePaletteTexture();
            _material = MegacityGeography.CreateMegacityMaterial(_palette);
            _water = MegacityGeography.CreateWaterMaterial();
            // A glossy river mirrors the pale sky and reads as white from the bus.
            _water.SetFloat("_Smoothness", 0f);
            _water.SetFloat("_Rim", 0f);

            var byName = new Dictionary<string, GameObject>(StringComparer.Ordinal);
            foreach (var p in prefabs) if (p != null) byName[p.name] = p;
            var entries = new Dictionary<string, CatalogEntry>(StringComparer.Ordinal);
            foreach (var e in LoadCatalog().Entries) entries[e.Name] = e;

            var ground = new MeshData(); var water = new MeshData();
            CityGround.Terrain(ground, water, Plan.Masterplan);
            Commit("Terrain", ground, _material, transform, false);
            Commit("River", water, _water, transform, false);
            var surface = new MeshData();
            CityGround.Blocks(surface, Plan);
            CityGround.Roads(surface, Plan);
            CityGround.RouteRoad(surface, Plan);
            Commit("Streets", surface, _material, transform, false);
            var structures = new MeshData();
            CityGround.Bridges(structures, Plan);
            CityGround.Railway(structures, Plan);
            CityGround.Quays(structures, Plan);
            Commit("Bridges and railway", structures, _material, transform, true);

            foreach (var building in Plan.Buildings)
            {
                var tile = TileAt(building.Footprint.Center);
                if (building.Prefab != null && byName.TryGetValue(building.Prefab, out var prefab))
                {
                    tile.Stands.Add(building);
                    var rotation = Quaternion.Euler(0f, (float)building.Footprint.Yaw + 180f, 0f);   // authored fronts face +z
                    var pivot = entries.TryGetValue(building.Prefab, out var e) ? new Vector3((float)e.PivotX, 0f, (float)e.PivotZ) : Vector3.zero;
                    var centre = new Vector3((float)building.Footprint.Center.X, 0.12f, (float)building.Footprint.Center.Z);
                    RouteScenery.Spawn(prefab, centre - rotation * pivot, rotation, tile.Near.transform);
                }
                else tile.Generated.Add(building);
            }

            var forest = new MeshData();
            foreach (var prop in Plan.Props)
            {
                if (prop.Kind == PropKind.ForestTree)
                {
                    Tree(forest, prop, CityGround.Height(Plan.Masterplan, prop.At.X, prop.At.Z) - 0.3f);
                    continue;
                }
                var tile = TileAt(prop.At);
                if (prop.Kind == PropKind.TreeRound || prop.Kind == PropKind.TreeTall || prop.Kind == PropKind.TreeSmall) tile.Trees.Add(prop);
                if (byName.TryGetValue(PrefabFor(prop), out var prefab))
                {
                    var spawned = RouteScenery.Spawn(prefab, new Vector3((float)prop.At.X, prop.Kind == PropKind.Car ? 0.02f : 0.14f, (float)prop.At.Z),
                        Quaternion.Euler(0f, (float)prop.Yaw, 0f), tile.Near.transform);
                    spawned.transform.localScale *= (float)prop.Scale;
                }
            }
            Commit("Forest", forest, _material, transform, false);

            // Trees stand at every distance: close by as the authored prefabs, farther out as these.
            foreach (var tile in _tiles.Values)
                if (tile.Trees.Count > 0) tile.Woods = Mesh(tile, "Trees far", new List<BuildingSpec>(), tile.Trees, 1);

            PlaceStops(route, stops, byName, busStop);
            Refresh(new Vector3(0f, 8f, -20f), int.MaxValue);
        }

        static string PrefabFor(Prop prop)
        {
            switch (prop.Kind)
            {
                case PropKind.TreeRound: return "Veg_TreeRound";
                case PropKind.TreeTall: return "Veg_TreeTall";
                case PropKind.TreeSmall: return "Veg_TreeSmall";
                case PropKind.Lamp: return "Street_Lamp";
                case PropKind.Bench: return "Street_Bench";
                case PropKind.Planter: return "Veg_Planter";
                case PropKind.Bush: return "Veg_Bush";
                case PropKind.Car:
                    int pick = (int)(CityRandom.Id(prop.At) % 4);
                    return pick == 0 ? "Car_Classic" : pick == 1 ? "Car_Hatch" : pick == 2 ? "Car_Saloon" : "Van_Delivery";
                default: return "";
            }
        }

        void PlaceStops(IRouteSource route, IReadOnlyList<float> stops, Dictionary<string, GameObject> byName, GameObject busStop)
        {
            if (stops == null || busStop == null) return;
            byName.TryGetValue("Street_Bench", out var bench);
            foreach (var s in stops)
            {
                var at = RouteScenery.Point(route, s, 5.4f, 0.15f, out var facing);
                var turn = facing * Quaternion.Euler(0f, -90f, 0f);
                RouteScenery.Spawn(busStop, at, turn, transform);
                if (bench != null) RouteScenery.Spawn(bench, RouteScenery.Point(route, s - 4.2f, 6.2f, 0.15f, out _), turn, transform);
            }
        }

        static void Tree(MeshData m, Prop p, float y)
        {
            float s = (float)p.Scale;
            m.SetFrame(p.At, p.Yaw, y);
            m.Box(0f, 0f, 0f, 0.4f * s, 1.8f * s, 0.4f * s, Palette.Bark, Surface.Wood, false);
            bool fir = p.Kind == PropKind.TreeTall || CityRandom.Id(p.At) % 3 == 0;
            if (fir) m.Prism(0f, 1.2f * s, 0f, 1.7f * s, 0f, 5f * s, 6, Palette.ForestDark, Surface.Vegetation);
            else
            {
                m.Prism(0f, 1.6f * s, 0f, 1.1f * s, 1.8f * s, 1.3f * s, 6, Palette.CanopyBright, Surface.Vegetation, false);
                m.Prism(0f, 2.9f * s, 0f, 1.8f * s, 0f, 1.7f * s, 6, Palette.Meadow, Surface.Vegetation);
            }
            m.ResetFrame();
        }

        Tile TileAt(P2 p)
        {
            var key = ((int)Math.Floor(p.X / TileM), (int)Math.Floor(p.Z / TileM));
            if (_tiles.TryGetValue(key, out var tile)) return tile;
            tile = new Tile { Area = new Rect(key.Item1 * TileM, key.Item2 * TileM, TileM, TileM), Root = new GameObject($"Tile {key.Item1} {key.Item2}") };
            tile.Root.transform.SetParent(transform, false);
            tile.Near = new GameObject("Near");
            tile.Near.transform.SetParent(tile.Root.transform, false);
            tile.Near.SetActive(false);
            _tiles.Add(key, tile);
            return tile;
        }

        GameObject Commit(string name, MeshData data, Material material, Transform parent, bool shadows)
        {
            if (data.VertexCount == 0) return null;
            int n = data.VertexCount;
            var positions = new Vector3[n]; var normals = new Vector3[n]; var uv = new Vector2[n]; var family = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                positions[i] = new Vector3(data.Positions[i * 3], data.Positions[i * 3 + 1], data.Positions[i * 3 + 2]);
                normals[i] = new Vector3(data.Normals[i * 3], data.Normals[i * 3 + 1], data.Normals[i * 3 + 2]);
                uv[i] = new Vector2((data.Attributes[i * 2] + 0.5f) / 32f, 0.5f);
                family[i] = new Vector2(data.Attributes[i * 2 + 1], 0f);
            }
            var mesh = new Mesh { name = name, indexFormat = n > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.vertices = positions; mesh.normals = normals; mesh.uv = uv; mesh.uv2 = family;
            mesh.SetTriangles(data.Triangles, 0);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            _meshes.Add(mesh);
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }

        // ------------------------------------------------------------ level of detail

        GameObject Mesh(Tile tile, string name, List<BuildingSpec> buildings, List<Prop> trees, int lod)
        {
            if (buildings.Count == 0 && (trees == null || trees.Count == 0)) return null;
            var data = new MeshData();
            foreach (var b in buildings) Arch.Build(data, b, lod);
            if (trees != null) foreach (var t in trees) Tree(data, t, 0f);
            var go = Commit(name, data, _material, tile.Root.transform, lod == 0);
            if (go != null) go.SetActive(false);
            return go;
        }

        static void Show(GameObject go, bool on) { if (go != null && go.activeSelf != on) go.SetActive(on); }

        void Drop(ref GameObject go)
        {
            if (go == null) return;
            var mesh = go.GetComponent<MeshFilter>().sharedMesh;
            _meshes.Remove(mesh);
            Destroy(mesh);
            Destroy(go);
            go = null;
        }

        public int TileLevelAt(Vector3 worldPos) =>
            _tiles.TryGetValue(((int)Math.Floor(worldPos.x / TileM), (int)Math.Floor(worldPos.z / TileM)), out var t) ? t.Level : -1;

        /// <summary>Sets every tile's detail for a viewpoint, building at most <paramref name="budget"/> detailed meshes.</summary>
        public void Refresh(Vector3 view, int budget)
        {
            int nearCount = 0, midCount = 0, farCount = 0;
            // Nearest first, so the budget goes to what the camera sees best.
            _order.Clear();
            foreach (var tile in _tiles.Values)
            {
                float dx = Mathf.Max(0f, Mathf.Max(tile.Area.xMin - view.x, view.x - tile.Area.xMax));
                float dz = Mathf.Max(0f, Mathf.Max(tile.Area.yMin - view.z, view.z - tile.Area.yMax));
                tile.Distance = Mathf.Sqrt(dx * dx + dz * dz);
                _order.Add(tile);
            }
            _order.Sort((a, b) => a.Distance.CompareTo(b.Distance));
            foreach (var tile in _order)
            {
                float d = tile.Distance;
                float near = tile.Level == 0 ? NearM + HysteresisM : NearM, mid = tile.Level >= 0 && tile.Level <= 1 ? MidM + HysteresisM : MidM;
                int level = d <= near ? 0 : d <= mid ? 1 : 2;

                if (level < 2)
                {
                    bool missing = (tile.Gen0 == null && tile.Generated.Count > 0) || (level == 1 && tile.Stand0 == null && tile.Stands.Count > 0);
                    if (missing && budget > 0)
                    {
                        budget--;
                        if (tile.Gen0 == null) tile.Gen0 = Mesh(tile, "Buildings", tile.Generated, null, 0);
                        if (level == 1 && tile.Stand0 == null) tile.Stand0 = Mesh(tile, "Stand-ins", tile.Stands, null, 0);
                    }
                }
                else if (d > KeepM) { Drop(ref tile.Gen0); Drop(ref tile.Stand0); }

                bool far = level == 2 || (tile.Gen0 == null && tile.Generated.Count > 0);
                if (far && tile.Gen1 == null) tile.Gen1 = Mesh(tile, "Buildings far", tile.Generated, null, 1);
                bool standFar = level == 2 || (level == 1 && tile.Stand0 == null);
                if (standFar && tile.Stand1 == null) tile.Stand1 = Mesh(tile, "Stand-ins far", tile.Stands, null, 1);

                Show(tile.Gen0, !far); Show(tile.Gen1, far);
                Show(tile.Near, level == 0);
                Show(tile.Woods, level != 0);
                Show(tile.Stand0, level == 1 && !standFar); Show(tile.Stand1, level != 0 && standFar);
                tile.Level = level;
                if (level == 0) nearCount++;
                else if (level == 1) midCount++;
                else farCount++;
            }
            ActiveNearTiles = nearCount;
            ActiveMidTiles = midCount;
            ActiveFarTiles = farCount;
        }

        void OnDestroy()
        {
            foreach (var mesh in _meshes) Destroy(mesh);
            _meshes.Clear();
            Destroy(_material); Destroy(_water); Destroy(_palette);
        }

        void Update()
        {
            _wait -= Time.unscaledDeltaTime;
            if (_wait > 0f) return;
            _wait = Every;
            var camera = Target != null && Target.isActiveAndEnabled ? Target : Camera.main;
            if (camera == null && Camera.allCamerasCount > 0) camera = Camera.allCameras[0];
            if (camera != null) Refresh(camera.transform.position, 1);
        }
    }
}
