using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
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
    /// authored prefabs, full architecture, signs and street detail close by; lighter architecture with windows beyond.
    /// Close-up meshes are built on a worker thread while playing. Scenery only: no colliders.
    /// </summary>
    public sealed class CityWorld : MonoBehaviour
    {
        const float TileM = 128f, NearM = 120f, MidM = 360f, KeepM = 620f, HysteresisM = 30f, Every = 0.2f;
        /// <summary>Close-up meshes of tiles this near are built before they are wanted, so they are there when the tile turns near.</summary>
        const float PrefetchM = 240f;
        /// <summary>Screen height below which a placed model is dropped altogether: inside the near ring, never.</summary>
        const float CullHeight = 0.005f;
        /// <summary>
        /// Ground grids (m) that large meshes are cut on, so cameras and shadow cascades draw only what they can see: the city's
        /// ground and structures, the hills round it, and the shadow-casting close-up meshes of a tile. Chosen from a triangle
        /// count of the generated city outside the engine, not tuned in the player.
        /// </summary>
        public const float LandCellM = 384f, HorizonCellM = 1024f, ShadowCellM = 64f;
        /// <summary>False (-ttPerfNoSplit) draws every mesh whole, as before, to compare the two in one build.</summary>
        public static bool SplitMeshes = true;

        public CityPlan Plan { get; private set; }
        public IReadOnlyList<SignSpec> Signs => _signs;
        List<SignSpec> _signs = new List<SignSpec>();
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
            public readonly List<SiteItem> Parks = new List<SiteItem>(), Industry = new List<SiteItem>(), Woodland = new List<SiteItem>(), Hubs = new List<SiteItem>();
            /// <summary>Parks, industry and forest of this tile, one mesh per level of detail.</summary>
            public readonly GameObject[] Site = new GameObject[3];
            public readonly bool[] SiteBuilt = new bool[3];
            public WoodsBlock WoodsBlock;
            public bool HasSites => Parks.Count > 0 || Industry.Count > 0 || Woodland.Count > 0 || Hubs.Count > 0;
            public readonly List<Prop> Trees = new List<Prop>();
            /// <summary>Lamps, benches, planters, bushes and parked cars: boxes stand in for them in the mid ring.</summary>
            public readonly List<Prop> Furniture = new List<Prop>();
            public GameObject Furniture1;
            public readonly List<SignSpec> Signs = new List<SignSpec>();
            public readonly List<DetailSpec> Details = new List<DetailSpec>();
            public (int, int) Key;
            public bool NearBuilt, Sign1Built, Detail1Built, PaintBuilt;     // a mesh may come out empty, so null cannot mean "not built"
            public GameObject Gen0, Gen1, Stand1, Woods, Sign0, Sign1, Detail0, Detail1, Paint;
            public float Distance;
            public int Level = -1;
        }

        readonly Dictionary<(int, int), Tile> _tiles = new Dictionary<(int, int), Tile>();
        readonly List<Tile> _order = new List<Tile>();
        readonly HashSet<Mesh> _meshes = new HashSet<Mesh>();
        Material _material, _water;
        Texture2D _palette, _lampMap;
        float _wait;
        Task<NearData> _pending;
        Tile _pendingTile;
        /// <summary>One mid or far mesh being built off the main thread, and what to do with it once it is.</summary>
        Task<MeshData> _siteJob;
        Action<MeshData> _siteDone;

        /// <summary>The close-up meshes of one tile, before they are uploaded.</summary>
        sealed class NearData { public MeshData Buildings, Signs, Details, Site; public List<byte> Finish; public List<MeshSplit.Piece> BuildingPieces, SignPieces, DetailPieces, SitePieces; }

        static List<MeshSplit.Piece> Cut(MeshData data, float cell) => SplitMeshes && data.VertexCount > 0 ? MeshSplit.ByCell(data.Positions, data.Triangles, cell) : null;

        /// <summary>
        /// One value per building for its wall finish and tone (Toybox family 2), written for the vertices added since the
        /// last call. It comes from where the building stands, so both levels of detail of a building agree.
        /// </summary>
        static void Finish(List<byte> finish, MeshData data, BuildingSpec building)
        {
            byte value = (byte)(CityRandom.Id(building.Footprint.Center, 190) >> 32);
            while (finish.Count < data.VertexCount) finish.Add(value);
        }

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
            SplitMeshes = Array.IndexOf(Environment.GetCommandLineArgs(), "-ttPerfNoSplit") < 0;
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

            var byName = new Dictionary<string, GameObject>(StringComparer.Ordinal);
            foreach (var p in prefabs) if (p != null) byName[p.name] = p;
            var entries = new Dictionary<string, CatalogEntry>(StringComparer.Ordinal);
            foreach (var e in LoadCatalog().Entries) entries[e.Name] = e;

            var ground = new MeshData(); var water = new MeshData(); var horizon = new MeshData();
            CityGround.Terrain(ground, water, Plan.Masterplan);
            CityGround.Mountains(horizon, water, Plan.Masterplan, ground);
            CommitHorizon(horizon);
            Parks.Ground(ground, water, Plan);
            Industry.Ground(ground, Plan);
            CityGen.Hubs.Ground(ground, Plan);
            Arch.MonumentGround(ground, water, Plan);
            Commit("Terrain", ground, _material, transform, false, cell: LandCellM);
            Commit("River", water, _water, transform, false, cell: LandCellM);
            var surface = new MeshData();
            CityGround.Blocks(surface, Plan);
            CityGround.Roads(surface, Plan);
            CityGround.RouteRoad(surface, Plan);
            Commit("Streets", surface, _material, transform, false, cell: LandCellM);
            var structures = new MeshData();
            CityGround.Bridges(structures, Plan);
            CityGround.Railway(structures, Plan);
            CityGround.Quays(structures, Plan);
            Arch.RiverBridge(structures, Plan);
            Commit("Bridges and railway", structures, _material, transform, true, cell: LandCellM);

            foreach (var building in Plan.Buildings)
            {
                var tile = TileAt(building.Footprint.Center);
                if (building.Prefab != null && byName.TryGetValue(building.Prefab, out var prefab))
                {
                    tile.Stands.Add(building);
                    var rotation = Quaternion.Euler(0f, (float)building.Footprint.Yaw + 180f, 0f);   // authored fronts face +z
                    var pivot = entries.TryGetValue(building.Prefab, out var e) ? new Vector3((float)e.PivotX, 0f, (float)e.PivotZ) : Vector3.zero;
                    var centre = new Vector3((float)building.Footprint.Center.X, 0.12f, (float)building.Footprint.Center.Z);
                    KeepVisible(RouteScenery.Spawn(prefab, centre - rotation * pivot, rotation, tile.Near.transform));
                }
                else tile.Generated.Add(building);
            }

            foreach (var item in Parks.Plan(Plan)) TileAt(item.At).Parks.Add(item);
            foreach (var item in Industry.Plan(Plan)) TileAt(item.At).Industry.Add(item);
            foreach (var item in Forest.Plan(Plan)) TileAt(item.At).Woodland.Add(item);
            foreach (var item in CityGen.Hubs.Plan(Plan)) TileAt(item.At).Hubs.Add(item);

            var carriage = Carriageway.For(Plan);
            foreach (var placed in Plan.Props)
            {
                var prop = carriage.Kerbside(placed);
                var tile = TileAt(prop.At);
                if (prop.Kind == PropKind.TreeRound || prop.Kind == PropKind.TreeTall || prop.Kind == PropKind.TreeSmall) tile.Trees.Add(prop);
                if (PropProxies.Has(prop.Kind)) tile.Furniture.Add(prop);
                if (byName.TryGetValue(PrefabFor(prop), out var prefab))
                {
                    var spawned = RouteScenery.Spawn(prefab, new Vector3((float)prop.At.X, prop.Kind == PropKind.Car ? 0.02f : 0.14f, (float)prop.At.Z),
                        Quaternion.Euler(0f, (float)prop.Yaw, 0f), tile.Near.transform);
                    spawned.transform.localScale *= (float)prop.Scale;
                    KeepVisible(spawned);
                }
            }

            var sites = new List<StopSite>();
            if (stops != null)
                foreach (var s in stops)
                {
                    var at = RouteScenery.Point(route, s, 0f, 0f, out var facing);
                    sites.Add(new StopSite(new P2(at.x, at.z), facing.eulerAngles.y));
                }
            var keep = new List<OBB>();
            var clock = System.Diagnostics.Stopwatch.StartNew();
            _signs = Signage.Plan(Plan, sites);
            long signsMs = clock.ElapsedMilliseconds;
            // The authored stop (BM_BusStop) already has its flag and timetable.
            _signs.RemoveAll(s => s.Kind == SignKind.StopFlag || s.Kind == SignKind.Timetable);
            foreach (var sign in _signs)
            {
                TileAt(sign.At).Signs.Add(sign);
                if (sign.Kind != SignKind.ShopFront) keep.Add(sign.Footprint);
            }
            Sites = sites; Details = StreetDetail.Plan(Plan, sites, keep);
            foreach (var detail in Details) TileAt(detail.At).Details.Add(detail);

            // Trees stand at every distance: close by as the authored prefabs, farther out as these.
            foreach (var tile in _tiles.Values)
                if (tile.Trees.Count > 0) tile.Woods = Mesh(tile, "Trees far", new List<BuildingSpec>(), tile.Trees, 1);

            long detailMs = clock.ElapsedMilliseconds - signsMs;

            PlaceStops(route, stops, byName, busStop);
            GroupWoods();
            BuildLampMap(stops, route);
            clock.Restart();
            Refresh(new Vector3(0f, 8f, -20f), true);
            Debug.Log($"city assembly: signs {signsMs} ms, street detail {detailMs} ms, first meshes {clock.ElapsedMilliseconds} ms");
        }

        /// <summary>The stops and street detail this city draws; free driving makes what stands there solid.</summary>
        public IReadOnlyList<StopSite> Sites { get; private set; }
        public IReadOnlyList<DetailSpec> Details { get; private set; }

        /// <summary>The height of the drawn ground anywhere in this city, and the walkers' way along its pavements.</summary>
        public StreetGround Ground => _ground ?? (_ground = new StreetGround(Plan));
        public WalkLanes Lanes => _lanes ?? (_lanes = new WalkLanes(Ground.Street, WalkLanes.Obstacles(Plan, Sites, Details, _signs)));
        StreetGround _ground;
        WalkLanes _lanes;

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
                case PropKind.Car: return PropProxies.CarModels[PropProxies.CarModel(prop)];
                default: return "";
            }
        }

        /// <summary>
        /// Lowers a model's last LOD threshold. The prefabs were built to vanish at under 1.8 % of the screen, which for a
        /// bench or a planter is well inside the near ring, in plain view.
        /// </summary>
        static void KeepVisible(GameObject model)
        {
            foreach (var group in model.GetComponentsInChildren<LODGroup>(true))
            {
                var levels = group.GetLODs();
                int last = levels.Length - 1;
                if (last < 0 || levels[last].screenRelativeTransitionHeight <= CullHeight) continue;
                if (last > 0 && levels[last - 1].screenRelativeTransitionHeight <= CullHeight) continue;     // thresholds must keep falling
                levels[last].screenRelativeTransitionHeight = CullHeight;
                group.SetLODs(levels);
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
                if (bench != null) RouteScenery.Spawn(bench, RouteScenery.Point(route, s - 6.5f, 6.2f, 0.15f, out _), turn, transform);
            }
        }

        /// <summary>
        /// The pools of light under the street lamps, painted once into a small map of the city that the Toybox shader
        /// reads at night: hundreds of lamps without a single extra light or draw call.
        /// </summary>
        void BuildLampMap(IReadOnlyList<float> stops, IRouteSource route)
        {
            const float Cell = 1.5f, Reach = 9f;
            var plan = Plan.Masterplan;
            float x0 = (float)plan.MinX - Reach, z0 = (float)plan.MinZ - Reach;
            int w = Mathf.CeilToInt(((float)plan.MaxX + Reach - x0) / Cell), h = Mathf.CeilToInt(((float)plan.MaxZ + Reach - z0) / Cell);
            var light = new byte[w * h];
            void Pool(float x, float z)
            {
                int cx = (int)((x - x0) / Cell), cz = (int)((z - z0) / Cell), r = Mathf.CeilToInt(Reach / Cell);
                for (int j = Math.Max(0, cz - r); j <= Math.Min(h - 1, cz + r); j++)
                    for (int i = Math.Max(0, cx - r); i <= Math.Min(w - 1, cx + r); i++)
                    {
                        float dx = x0 + (i + 0.5f) * Cell - x, dz = z0 + (j + 0.5f) * Cell - z;
                        float k = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dz * dz) / Reach);
                        light[j * w + i] = (byte)Math.Max(light[j * w + i], (int)(255f * k * k));
                    }
            }
            foreach (var prop in Plan.Props)
                if (prop.Kind == PropKind.Lamp) { var at = Carriageway.For(Plan).Kerbside(prop.At); Pool((float)at.X, (float)at.Z); }
            // Floodlights round the monuments, so they stand out at night.
            foreach (var mark in Plan.Landmarks)
                if (mark.Major)
                    for (int i = 0; i < 12; i++)
                    {
                        float a = i * Mathf.PI / 6f;
                        foreach (var reach in new[] { 14f, 26f }) Pool((float)mark.At.X + Mathf.Cos(a) * reach, (float)mark.At.Z + Mathf.Sin(a) * reach);
                    }
            foreach (var tile in _tiles.Values)
            {
                foreach (var item in tile.Parks)
                    if (item.Kind == Parks.Lamp) Pool((float)item.At.X, (float)item.At.Z);
                foreach (var item in tile.Hubs)
                    if (item.Kind == CityGen.Hubs.LampPost) Pool((float)item.At.X, (float)item.At.Z);
            }
            if (stops != null)
                foreach (var s in stops) { var at = RouteScenery.Point(route, s, 5.4f, 0f, out _); Pool(at.x, at.z); }
            _lampMap = new Texture2D(w, h, TextureFormat.R8, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            _lampMap.LoadRawTextureData(light);
            _lampMap.Apply(false, true);
            Shader.SetGlobalTexture("_TT_LampMap", _lampMap);
            Shader.SetGlobalVector("_TT_LampRect", new Vector4(x0, z0, 1f / (w * Cell), 1f / (h * Cell)));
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
            tile = new Tile { Key = key, Area = new Rect(key.Item1 * TileM, key.Item2 * TileM, TileM, TileM), Root = new GameObject($"Tile {key.Item1} {key.Item2}") };
            tile.Root.transform.SetParent(transform, false);
            tile.Near = new GameObject("Near");
            tile.Near.transform.SetParent(tile.Root.transform, false);
            tile.Near.SetActive(false);
            _tiles.Add(key, tile);
            return tile;
        }

        /// <summary>
        /// Uploads a mesh. With <paramref name="cell"/> (or <paramref name="pieces"/> cut beforehand) it becomes one object per grid
        /// cell under a parent of the given name; showing and dropping work on the parent as on a single mesh.
        /// </summary>
        GameObject Commit(string name, MeshData data, Material material, Transform parent, bool shadows, List<byte> finish = null,
                          float cell = 0f, List<MeshSplit.Piece> pieces = null)
        {
            if (data.VertexCount == 0) return null;
            int n = data.VertexCount;
            var positions = new Vector3[n]; var normals = new Vector3[n]; var uv = new Vector2[n]; var family = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                positions[i] = new Vector3(data.Positions[i * 3], data.Positions[i * 3 + 1], data.Positions[i * 3 + 2]);
                normals[i] = new Vector3(data.Normals[i * 3], data.Normals[i * 3 + 1], data.Normals[i * 3 + 2]);
                uv[i] = new Vector2((data.Attributes[i * 2] + 0.5f) / 32f, 0.5f);
                family[i] = new Vector2(data.Attributes[i * 2 + 1], finish != null && i < finish.Count ? finish[i] / 256f : 0f);
            }
            if (pieces == null && cell > 0f) pieces = Cut(data, cell);
            if (pieces == null || pieces.Count < 2) return Part(name, parent, material, shadows, positions, normals, uv, family, null, data.Triangles);
            var group = new GameObject(name);
            group.transform.SetParent(parent, false);
            foreach (var piece in pieces)
                Part(name, group.transform, material, shadows, Pick(positions, piece.Vertices), Pick(normals, piece.Vertices),
                     Pick(uv, piece.Vertices), Pick(family, piece.Vertices), null, piece.Triangles);
            return group;
        }

        static T[] Pick<T>(T[] all, List<int> which)
        {
            var some = new T[which.Count];
            for (int i = 0; i < some.Length; i++) some[i] = all[which[i]];
            return some;
        }

        GameObject Part(string name, Transform parent, Material material, bool shadows, Vector3[] positions, Vector3[] normals,
                        Vector2[] uv, Vector2[] family, Color[] colours, List<int> triangles)
        {
            var mesh = new Mesh { name = name, indexFormat = positions.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.vertices = positions; mesh.normals = normals; if (colours != null) mesh.colors = colours; mesh.uv = uv; mesh.uv2 = family;
            mesh.SetTriangles(triangles, 0);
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

        /// <summary>
        /// The distant hills and mountains, smooth: welded, with blended normals and colours (<see cref="LandSmoothing"/>).
        /// The Toybox shader takes their colour from the vertices (family 17) instead of the palette.
        /// </summary>
        void CommitHorizon(MeshData land)
        {
            if (land.VertexCount == 0) return;
            bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            var middle = new Vector2((float)(Plan.Masterplan.MinX + Plan.Masterplan.MaxX) * 0.5f, (float)(Plan.Masterplan.MinZ + Plan.Masterplan.MaxZ) * 0.5f);
            var smooth = LandSmoothing.Of(land, index =>
            {
                var c = _palette.GetPixel(index, 0);
                if (linear) c = c.linear;
                return (c.r, c.g, c.b);
            }, 2, (x, z) => (new Vector2(x, z) - middle).sqrMagnitude > 1900f * 1900f);
            int n = smooth.VertexCount;
            var positions = new Vector3[n]; var normals = new Vector3[n]; var colours = new Color[n]; var family = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                positions[i] = new Vector3(smooth.Positions[i * 3], smooth.Positions[i * 3 + 1], smooth.Positions[i * 3 + 2]);
                normals[i] = new Vector3(smooth.Normals[i * 3], smooth.Normals[i * 3 + 1], smooth.Normals[i * 3 + 2]);
                colours[i] = new Color(smooth.Colours[i * 3], smooth.Colours[i * 3 + 1], smooth.Colours[i * 3 + 2], 1f);
                family[i] = new Vector2(HorizonFamily, smooth.Green[i]);
            }
            var group = new GameObject("Horizon");
            group.transform.SetParent(transform, false);
            var pieces = SplitMeshes ? MeshSplit.ByCell(smooth.Positions, smooth.Triangles, HorizonCellM) : null;
            if (pieces == null) Part("Horizon", group.transform, _material, false, positions, normals, new Vector2[n], family, colours, new List<int>(smooth.Triangles));
            else foreach (var piece in pieces)
                Part("Horizon", group.transform, _material, false, Pick(positions, piece.Vertices), Pick(normals, piece.Vertices),
                     new Vector2[piece.Vertices.Count], Pick(family, piece.Vertices), Pick(colours, piece.Vertices), piece.Triangles);
        }

        /// <summary>The Toybox surface family of the smooth distant land.</summary>
        const int HorizonFamily = 17;

        // ------------------------------------------------------------ level of detail

        GameObject Upload(Tile tile, string name, MeshData data, bool shadows, List<byte> finish = null, List<MeshSplit.Piece> pieces = null)
        {
            var go = Commit(name, data, _material, tile.Root.transform, shadows, finish, pieces: pieces);
            if (go != null) go.SetActive(false);
            return go;
        }

        GameObject Mesh(Tile tile, string name, List<BuildingSpec> buildings, List<Prop> trees, int lod)
        {
            if (buildings.Count == 0 && (trees == null || trees.Count == 0)) return null;
            var data = new MeshData();
            var finish = new List<byte>();
            foreach (var b in buildings) { Arch.Build(data, b, lod); Finish(finish, data, b); }
            if (trees != null) foreach (var t in trees) Tree(data, t, 0f);
            return Upload(tile, name, data, false, finish);
        }

        static MeshData SignData(List<SignSpec> signs, int lod)
        {
            var data = new MeshData();
            foreach (var s in signs) Signage.Build(data, s, lod);
            return data;
        }

        static MeshData FurnitureData(List<Prop> props)
        {
            var data = new MeshData();
            foreach (var p in props) PropProxies.Build(data, p);
            return data;
        }

        static MeshData DetailData(List<DetailSpec> details, int lod, bool flat)
        {
            var data = new MeshData();
            foreach (var d in details) if (d.Flat == flat) StreetDetail.Build(data, d, lod);
            return data;
        }

        /// <summary>
        /// Tiles that hold nothing but forest, four by four: while all of them are far away one mesh draws them, and a
        /// block that has come closer goes back to a mesh for each tile.
        /// </summary>
        sealed class WoodsBlock
        {
            public readonly List<Tile> Tiles = new List<Tile>();
            public GameObject Far;
            public bool Built;
        }

        readonly Dictionary<(int, int), WoodsBlock> _woodBlocks = new Dictionary<(int, int), WoodsBlock>();

        void GroupWoods()
        {
            foreach (var tile in _tiles.Values)
            {
                if (tile.Woodland.Count == 0 || tile.Parks.Count > 0 || tile.Industry.Count > 0 || tile.Hubs.Count > 0 || tile.Generated.Count > 0 || tile.Stands.Count > 0) continue;
                var key = ((int)Math.Floor(tile.Key.Item1 / 4.0), (int)Math.Floor(tile.Key.Item2 / 4.0));
                if (!_woodBlocks.TryGetValue(key, out var block)) _woodBlocks.Add(key, block = new WoodsBlock());
                block.Tiles.Add(tile);
                tile.WoodsBlock = block;
            }
        }

        /// <summary>Builds a mid or far mesh: at once while loading, otherwise one at a time on a worker thread.</summary>
        void RequestSites(Tile tile, int lod, bool wait)
        {
            void Done(MeshData data)
            {
                if (tile.SiteBuilt[lod]) return;
                tile.Site[lod] = Upload(tile, lod == 1 ? "Sites mid" : "Sites far", data, false);
                tile.SiteBuilt[lod] = true;
            }
            if (wait) Done(SiteData(tile, lod));
            else if (_siteJob == null) { _siteDone = Done; _siteJob = Task.Run(() => SiteData(tile, lod)); }
        }

        MeshData BlockData(WoodsBlock block)
        {
            var data = new MeshData();
            foreach (var tile in block.Tiles)
                foreach (var item in tile.Woodland) Forest.Build(data, item, 2, TerrainHeight);
            return data;
        }

        void ShowWoods(WoodsBlock block, bool wait)
        {
            bool far = true;
            foreach (var tile in block.Tiles) if (tile.Level != 2) far = false;
            if (far && !block.Built)
            {
                void Done(MeshData data)
                {
                    if (block.Built) return;
                    block.Far = Commit("Woods far", data, _material, transform, false);
                    Show(block.Far, false);
                    block.Built = true;
                }
                if (wait) Done(BlockData(block));
                else if (_siteJob == null) { _siteDone = Done; _siteJob = Task.Run(() => BlockData(block)); }
            }
            Show(block.Far, far && block.Built);
            if (far && block.Built)
            {
                foreach (var tile in block.Tiles) Show(tile.Site[2], false);
                return;
            }
            // Partly near: the tiles still far off show their own far mesh.
            foreach (var tile in block.Tiles)
                if (tile.Level == 2)
                {
                    if (!tile.SiteBuilt[2]) RequestSites(tile, 2, wait);
                    Show(tile.Site[2], true);
                    Show(tile.Site[1], !tile.SiteBuilt[2]);      // the mid mesh stands in while the far one is built
                }
                else Show(tile.Site[2], false);
        }

        MeshData SiteData(Tile tile, int lod)
        {
            var data = new MeshData();
            foreach (var item in tile.Parks) Parks.Build(data, item, lod);
            foreach (var item in tile.Industry) Industry.Build(data, item, lod);
            foreach (var item in tile.Woodland) Forest.Build(data, item, lod, TerrainHeight);
            foreach (var item in tile.Hubs) CityGen.Hubs.Build(data, item, lod);
            return data;
        }

        float TerrainHeight(double x, double z) => CityGround.Height(Plan.Masterplan, x, z);

        /// <summary>Reads only what is fixed after assembly, so it may run off the main thread.</summary>
        NearData BuildNear(Tile tile)
        {
            var around = new List<BuildingSpec>();
            for (int i = -1; i <= 1; i++)
                for (int j = -1; j <= 1; j++)
                    if (_tiles.TryGetValue((tile.Key.Item1 + i, tile.Key.Item2 + j), out var t)) { around.AddRange(t.Generated); around.AddRange(t.Stands); }
            var buildings = new MeshData();
            var finish = new List<byte>();
            foreach (var b in tile.Generated) { Arch.Build(buildings, b, 0, Arch.PartyWallsOf(b, around)); Finish(finish, buildings, b); }
            var near = new NearData { Buildings = buildings, Finish = finish, Signs = SignData(tile.Signs, 0), Details = DetailData(tile.Details, 0, false), Site = SiteData(tile, 0) };
            near.BuildingPieces = Cut(near.Buildings, ShadowCellM); near.SignPieces = Cut(near.Signs, ShadowCellM);
            near.DetailPieces = Cut(near.Details, ShadowCellM); near.SitePieces = Cut(near.Site, ShadowCellM);
            return near;
        }

        static bool NeedsNear(Tile tile) => !tile.NearBuilt && (tile.Generated.Count > 0 || tile.Signs.Count > 0 || tile.Details.Count > 0 || tile.HasSites);

        void UploadNear(Tile tile, NearData data)
        {
            if (tile.Gen0 == null) tile.Gen0 = Upload(tile, "Buildings", data.Buildings, true, data.Finish, data.BuildingPieces);
            if (tile.Sign0 == null) tile.Sign0 = Upload(tile, "Signs", data.Signs, true, null, data.SignPieces);
            if (tile.Detail0 == null) tile.Detail0 = Upload(tile, "Street detail", data.Details, true, null, data.DetailPieces);
            if (tile.Site[0] == null) tile.Site[0] = Upload(tile, "Sites", data.Site, true, null, data.SitePieces);
            tile.NearBuilt = true;
        }

        static void Show(GameObject go, bool on) { if (go != null && go.activeSelf != on) go.SetActive(on); }

        void Drop(ref GameObject go)
        {
            if (go == null) return;
            foreach (var filter in go.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = filter.sharedMesh;
                _meshes.Remove(mesh);
                Destroy(mesh);
            }
            Destroy(go);
            go = null;
        }

        public int TileLevelAt(Vector3 worldPos) =>
            _tiles.TryGetValue(((int)Math.Floor(worldPos.x / TileM), (int)Math.Floor(worldPos.z / TileM)), out var t) ? t.Level : -1;

        /// <summary>
        /// Sets every tile's detail for a viewpoint. With <paramref name="wait"/> the close-up meshes are built before this
        /// returns; otherwise at most one tile at a time is built on a worker thread and appears a moment later.
        /// </summary>
        public void Refresh(Vector3 view, bool wait) => Refresh(view, null, wait);

        /// <summary>Tiles this far or more, and wholly behind the viewer (more than <see cref="BehindDegrees"/> off the view direction), are not drawn at all.</summary>
        public const float HideBehindM = 300f, BehindDegrees = 105f;
        /// <summary>Tiles whose drawn parts are switched off because the viewer looks away from them (for tests and the log).</summary>
        public int HiddenTiles { get; private set; }

        /// <summary>True when the whole tile lies behind a viewer who looks along <paramref name="forward"/> (flat), beyond <see cref="HideBehindM"/>.</summary>
        public static bool IsBehind(Rect area, Vector3 view, Vector3 forward)
        {
            var f = new Vector2(forward.x, forward.z);
            if (f.sqrMagnitude < 1e-6f) return false;           // looking straight up or down: no side is behind
            f.Normalize();
            var centre = new Vector2(area.center.x - view.x, area.center.y - view.z);
            float dist = centre.magnitude;
            float radius = 0.5f * Mathf.Sqrt(area.width * area.width + area.height * area.height);
            if (dist - radius < HideBehindM) return false;
            float angle = Mathf.Acos(Mathf.Clamp(Vector2.Dot(centre / dist, f), -1f, 1f)) * Mathf.Rad2Deg;
            float half = Mathf.Asin(Mathf.Clamp01(radius / dist)) * Mathf.Rad2Deg;
            return angle - half > BehindDegrees;
        }

        public void Refresh(Vector3 view, Vector3? forward, bool wait)
        {
            if (_pending != null && _pending.IsCompleted)
            {
                if (_pending.IsFaulted) { Debug.LogException(_pending.Exception); _pendingTile.NearBuilt = true; }     // do not retry for ever
                else UploadNear(_pendingTile, _pending.Result);
                _pending = null;
            }
            if (_siteJob != null && _siteJob.IsCompleted)
            {
                if (_siteJob.IsFaulted) Debug.LogException(_siteJob.Exception);
                _siteDone(_siteJob.IsFaulted ? new MeshData() : _siteJob.Result);
                _siteJob = null; _siteDone = null;
            }
            int nearCount = 0, midCount = 0, farCount = 0, hiddenCount = 0;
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

                // Nearest first: the tiles that are near now, and when the worker has nothing to do for those, the next ones.
                if (NeedsNear(tile) && (level == 0 || (!wait && d <= PrefetchM)))
                {
                    if (wait) UploadNear(tile, BuildNear(tile));
                    else if (_pending == null) { _pendingTile = tile; var job = tile; _pending = Task.Run(() => BuildNear(job)); }
                }
                if (d > KeepM) { Drop(ref tile.Gen0); Drop(ref tile.Sign0); Drop(ref tile.Detail0); Drop(ref tile.Site[0]); tile.NearBuilt = false; }

                // Until the close-up meshes are ready the lighter ones stand in.
                bool close = level == 0;
                bool buildings = close && tile.Gen0 != null, signs = close && tile.Sign0 != null, details = close && tile.Detail0 != null;
                if (!buildings && tile.Gen1 == null) tile.Gen1 = Mesh(tile, "Buildings far", tile.Generated, null, 1);
                if (!close && tile.Stand1 == null) tile.Stand1 = Mesh(tile, "Stand-ins far", tile.Stands, null, 1);
                if ((level == 1 || (close && !signs)) && !tile.Sign1Built) { tile.Sign1 = Upload(tile, "Signs far", SignData(tile.Signs, 1), false); tile.Sign1Built = true; }
                if ((level == 1 || (close && !details)) && !tile.Detail1Built) { tile.Detail1 = Upload(tile, "Street detail far", DetailData(tile.Details, 1, false), false); tile.Detail1Built = true; }
                if (level == 1 && tile.Furniture1 == null && tile.Furniture.Count > 0) tile.Furniture1 = Upload(tile, "Street furniture far", FurnitureData(tile.Furniture), false);
                if (level < 2 && !tile.PaintBuilt) { tile.Paint = Upload(tile, "Road paint", DetailData(tile.Details, 0, true), false); tile.PaintBuilt = true; }

                bool sites = close && tile.Site[0] != null;
                tile.Level = level;
                // out of sight behind the viewer: the renderers are switched off (they would only be culled one by one every frame)
                bool vis = !(level >= 1 && forward.HasValue && IsBehind(tile.Area, view, forward.Value));
                if (!vis) hiddenCount++;
                int siteLod = level == 2 ? 2 : 1;
                bool merged = tile.WoodsBlock != null && level == 2;      // drawn by its block, see ShowWoods
                if (!sites && !merged && tile.HasSites && !tile.SiteBuilt[siteLod]) RequestSites(tile, siteLod, wait);
                // Until the wanted level is there, the other light one stands in.
                int shown = tile.SiteBuilt[siteLod] ? siteLod : 3 - siteLod;
                Show(tile.Site[0], sites && vis); Show(tile.Site[1], !sites && !merged && shown == 1 && vis);
                if (tile.WoodsBlock == null) Show(tile.Site[2], !sites && shown == 2 && vis);      // a woods block shows its tiles itself
                Show(tile.Gen0, buildings && vis); Show(tile.Gen1, !buildings && vis);
                Show(tile.Sign0, signs && vis); Show(tile.Sign1, level < 2 && !signs && vis);
                Show(tile.Detail0, details && vis); Show(tile.Detail1, level < 2 && !details && vis);
                Show(tile.Paint, level < 2 && vis);
                Show(tile.Near, close);
                Show(tile.Woods, !close && vis);
                Show(tile.Furniture1, level == 1 && vis);
                Show(tile.Stand1, !close && vis);
                if (level == 0) nearCount++;
                else if (level == 1) midCount++;
                else farCount++;
            }
            foreach (var block in _woodBlocks.Values) ShowWoods(block, wait);
            ActiveNearTiles = nearCount;
            ActiveMidTiles = midCount;
            ActiveFarTiles = farCount;
            HiddenTiles = hiddenCount;
        }

        void OnDestroy()
        {
            foreach (var mesh in _meshes) Destroy(mesh);
            _meshes.Clear();
            Destroy(_material); Destroy(_water); Destroy(_palette); Destroy(_lampMap);
            Shader.SetGlobalVector("_TT_LampRect", Vector4.zero);
        }

        void Update()
        {
            _wait -= Time.unscaledDeltaTime;
            if (_wait > 0f) return;
            _wait = Every;
            var camera = Target != null && Target.isActiveAndEnabled ? Target : Camera.main;
            if (camera == null && Camera.allCamerasCount > 0) camera = Camera.allCameras[0];
            if (camera != null) Refresh(camera.transform.position, camera.transform.forward, false);
        }
    }
}
