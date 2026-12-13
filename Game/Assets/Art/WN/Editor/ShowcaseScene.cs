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

        const float RoadCentre = -1.5f, WestRoad = -56.5f, EastRoad = 53.5f, HillsideRoad = -98.5f;
        const float SouthBlvd = -45.5f, NorthBlvd = 45.5f, FarSouthRing = -100.5f, FarNorthRing = 100.5f;
        const float KerbTop = 0.20f, FrontEast = 10.2f, FrontWest = -12.2f;
        const string MegacityAssets = WNProofBuilder.Root + "/Megacity";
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

        /// <summary>Buildings side by side along a N-S street, fronts on one line, facing the road.</summary>
        static void Row(IEnumerable<string> names, float frontX, float startZ, bool east, Transform parent, float gap = 0.04f, float baseY = KerbTop)
        {
            var z = startZ;
            foreach (var name in names)
            {
                var building = Place(name, new Vector3(0f, baseY, 0f), east ? -90f : 90f, parent);
                if (building == null) continue;
                var b = BoundsOf(building);
                // the collider, not the awning or sign, marks the wall line
                var wall = building.GetComponentsInChildren<BoxCollider>().OrderByDescending(c => c.bounds.size.x * c.bounds.size.y * c.bounds.size.z).FirstOrDefault();
                var face = wall != null ? wall.bounds : b;
                building.transform.position += new Vector3(east ? frontX - face.min.x : frontX - face.max.x, 0f, z - face.min.z);
                z += face.size.z + gap;
                Dress(building, name);
            }
        }

        /// <summary>Buildings side by side along an E-W street, fronts on one line, facing the road.</summary>
        static void RowX(IEnumerable<string> names, float startX, float frontZ, bool northSide, Transform parent, float gap = 0.08f)
        {
            var x = startX;
            foreach (var name in names)
            {
                var building = Place(name, new Vector3(0f, KerbTop, 0f), northSide ? 180f : 0f, parent);
                if (building == null) continue;
                var b = BoundsOf(building);
                var wall = building.GetComponentsInChildren<BoxCollider>().OrderByDescending(c => c.bounds.size.x * c.bounds.size.y * c.bounds.size.z).FirstOrDefault();
                var face = wall != null ? wall.bounds : b;
                building.transform.position += new Vector3(x - face.min.x, 0f, northSide ? frontZ - face.min.z : frontZ - face.max.z);
                x += face.size.x + gap;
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

        static float ShowcaseClearance(float x, float z)
        {
            // Keep West terraces (>= 22 past x=-84) at full hillside relief (+4.5 m / +9.5 m)
            if (x < -84f) return Mathf.Max(22f, -84f - x);
            // Main flat city basin (-84..+146, -124..+124)
            float dxCore = x < -84f ? -84f - x : (x > 146f ? x - 146f : 0f);
            float dzCore = Mathf.Max(0f, Mathf.Abs(z) - 124f);
            float coreDist = Mathf.Sqrt(dxCore * dxCore + dzCore * dzCore);
            // Extended North & South Main Commercial arteries up to Z = -185..+205
            float mainStem = Mathf.Max(Mathf.Abs(x - RoadCentre) - 14f, z > 205f ? z - 205f : (z < -185f ? -185f - z : 0f));
            // East bridge approaches at Z = -45.5, +45.5, +100.5 leading to River bridges
            float bDist = Mathf.Min(Mathf.Abs(z - SouthBlvd), Mathf.Min(Mathf.Abs(z - NorthBlvd), Mathf.Abs(z - FarNorthRing)));
            float bridgeApp = (x >= 50f && x <= 235f) ? Mathf.Max(0f, bDist - 8f) : 999f;
            return Mathf.Min(coreDist, Mathf.Min(mainStem, bridgeApp));
        }

        static bool ShowcaseExcludeSurrounding(float x, float z)
        {
            if (Mathf.Abs(x) < 148f && Mathf.Abs(z) < 126f) return true;
            if (Mathf.Abs(x - RoadCentre) < 22f && z > -195f && z < 215f) return true;
            if (Mathf.Abs(x - 122f) < 12f && Mathf.Abs(z) < 230f) return true;
            float bDist = Mathf.Min(Mathf.Abs(z - SouthBlvd), Mathf.Min(Mathf.Abs(z - NorthBlvd), Mathf.Abs(z - FarNorthRing)));
            if (x >= 50f && x <= 245f && bDist < 18f) return true;
            return false;
        }

        static void PersistMegacityAssets(Transform root, Texture2D palette, Material toyMat, Material waterMat)
        {
            WNProofBuilder.EnsureFolder(MegacityAssets);
            var texPath = MegacityAssets + "/Megacity_Palette.png";
            File.WriteAllBytes(texPath, palette.EncodeToPNG());
            AssetDatabase.ImportAsset(texPath);
            var imp = (TextureImporter)AssetImporter.GetAtPath(texPath);
            imp.filterMode = FilterMode.Point;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.sRGBTexture = true;
            imp.SaveAndReimport();
            var savedTex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);

            var toyPath = MegacityAssets + "/Megacity_Toybox_Mat.mat";
            AssetDatabase.DeleteAsset(toyPath);
            toyMat.SetTexture("_BaseMap", savedTex);
            AssetDatabase.CreateAsset(toyMat, toyPath);

            var watPath = MegacityAssets + "/Megacity_Water_Mat.mat";
            AssetDatabase.DeleteAsset(watPath);
            AssetDatabase.CreateAsset(waterMat, watPath);

            var libPath = MegacityAssets + "/Megacity_Meshes.asset";
            AssetDatabase.DeleteAsset(libPath);
            var holder = new Mesh { name = "Megacity_MeshLibrary" };
            AssetDatabase.CreateAsset(holder, libPath);

            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                AssetDatabase.AddObjectToAsset(mf.sharedMesh, libPath);
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr != null && mr.sharedMaterial != null)
                    mr.sharedMaterial = mr.sharedMaterial.name.Contains("Water") ? waterMat : toyMat;
            }
            AssetDatabase.SaveAssets();
        }

        static void BuildMegacityLayer(Transform parent)
        {
            var pal = MegacityGeography.CreatePaletteTexture();
            var toyMat = MegacityGeography.CreateMegacityMaterial(pal);
            var watMat = MegacityGeography.CreateWaterMaterial();
            Vector3 origin = Vector3.zero;
            float HeightAt(float x, float z) => MegacityGeography.EvaluateHeight(x, z, origin, ShowcaseClearance, true);

            MegacityGeography.BuildTerrainAndRiver(parent, toyMat, watMat, origin, ShowcaseClearance, true, 2400f, 128);
            MegacityGeography.BuildCivicInfrastructure(parent, toyMat, origin, true, new[] { SouthBlvd, NorthBlvd, FarNorthRing }, 122f, 440f);
            MegacityGeography.BuildSurroundingMegacity(parent, toyMat, origin, HeightAt, ShowcaseExcludeSurrounding);

            PersistMegacityAssets(parent, pal, toyMat, watMat);
        }

        static void Ground(Transform parent)
        {
            // Core paved street & block pads; family numbers as in surfaces.py
            // Road under-slabs (N-S & E-W corridors)
            foreach (var rx in new[] { WestRoad, RoadCentre, EastRoad })
                Slab($"bm_asphalt_ns_{rx:F0}", new Vector3(rx, -0.13f, 0f), new Vector3(8.4f, 0.2f, 270f), new Color(0.29f, 0.31f, 0.34f), 11, parent);
            Slab("bm_asphalt_hillside", new Vector3(HillsideRoad, 4.37f, 0f), new Vector3(8.4f, 0.25f, 175f), new Color(0.29f, 0.31f, 0.34f), 11, parent);
            foreach (var rz in new[] { FarSouthRing, SouthBlvd, NorthBlvd, FarNorthRing })
                Slab($"bm_asphalt_ew_{rz:F0}", new Vector3(0f, -0.13f, rz), new Vector3(240f, 0.2f, 8.4f), new Color(0.29f, 0.31f, 0.34f), 11, parent);

            // Split city-block pavement aprons per N-S band so cross streets stay flush (-42..42, 49..97, -97..-49)
            var bands = new[] { (-73f, 48f), (0f, 84f), (73f, 48f) };
            foreach (var (bz, blen) in bands)
            {
                Slab($"bm_pave_main_w_{bz:F0}", new Vector3(-11.5f, 0.07f, bz), new Vector3(13f, 0.25f, blen), new Color(0.66f, 0.64f, 0.60f), 10, parent);
                Slab($"bm_pave_west_lane_w_{bz:F0}", new Vector3(-69.5f, 0.07f, bz), new Vector3(19f, 0.25f, blen), new Color(0.66f, 0.64f, 0.60f), 10, parent);
                Slab($"bm_pave_west_lane_e_{bz:F0}", new Vector3(-49f, 0.07f, bz), new Vector3(8f, 0.25f, blen), new Color(0.66f, 0.64f, 0.60f), 10, parent);
                Slab($"bm_park_west_{bz:F0}", new Vector3(-31.5f, 0.06f, bz), new Vector3(27f, 0.24f, blen), new Color(0.41f, 0.54f, 0.32f), 12, parent);
                Slab($"bm_pave_east_block_{bz:F0}", new Vector3(26f, 0.07f, bz), new Vector3(48f, 0.25f, blen), new Color(0.66f, 0.64f, 0.60f), 10, parent);
                Slab($"bm_pave_east_outer_{bz:F0}", new Vector3(78f, 0.07f, bz), new Vector3(42f, 0.25f, blen), new Color(0.66f, 0.64f, 0.60f), 10, parent);
            }
            // Central West Park footpaths + Central East green pocket park + Civic plaza stone
            Slab("bm_park_path_ew", new Vector3(-31.5f, 0.072f, 0f), new Vector3(27f, 0.25f, 3.6f), new Color(0.70f, 0.67f, 0.61f), 9, parent);
            Slab("bm_park_path_ns", new Vector3(-31.5f, 0.072f, 0f), new Vector3(3.6f, 0.25f, 82f), new Color(0.70f, 0.67f, 0.61f), 9, parent);
            Slab("bm_pocket_park_east", new Vector3(28.5f, 0.075f, -6f), new Vector3(16f, 0.24f, 52f), new Color(0.41f, 0.54f, 0.32f), 12, parent);
            Slab("bm_civic_plaza_stone", new Vector3(31.5f, 0.076f, 71f), new Vector3(28f, 0.25f, 44f), new Color(0.73f, 0.69f, 0.63f), 9, parent);
            // West Hillside terraced street sidewalk slabs (Y=4.5 m and Y=9.5 m)
            Slab("bm_pave_hillside_1", new Vector3(-106f, 4.55f, 0f), new Vector3(14f, 0.3f, 175f), new Color(0.66f, 0.64f, 0.60f), 10, parent);
            Slab("bm_pave_hillside_2", new Vector3(-130f, 9.55f, 0f), new Vector3(18f, 0.3f, 175f), new Color(0.66f, 0.64f, 0.60f), 10, parent);

            // Three N-S avenues stitched cleanly between intersections at +/-45.5 and +/-100.5, plus North/South artery stems
            void PlaceNS(float rx, float z)
            {
                if (Mathf.Abs(rx - RoadCentre) < 0.1f && (Mathf.Abs(z + 18f) < 0.1f || Mathf.Abs(z - 30f) < 0.1f || Mathf.Abs(z - 67f) < 0.1f))
                    Place("Street_Crossing", new Vector3(rx, 0f, z), 0f, parent);
                else
                    Place("Street_Road", new Vector3(rx, 0f, z), 0f, parent);
            }
            foreach (var rx in new[] { WestRoad, RoadCentre, EastRoad })
            {
                for (var z = -36f; z <= 36f; z += 6f) PlaceNS(rx, z);
                for (var z = 55f; z <= 91f; z += 6f) PlaceNS(rx, z);
                for (var z = -91f; z <= -55f; z += 6f) PlaceNS(rx, z);
                for (var z = 110f; z <= 128f; z += 6f) PlaceNS(rx, z);
                for (var z = -128f; z <= -110f; z += 6f) PlaceNS(rx, z);
            }
            for (var z = 134f; z <= 194f; z += 6f) Place("Street_Road", new Vector3(RoadCentre, 0f, z), 0f, parent);
            for (var z = -176f; z <= -134f; z += 6f) Place("Street_Road", new Vector3(RoadCentre, 0f, z), 0f, parent);

            // West Suburban Hillside Terrace Road (Y = +4.5 m)
            for (var z = -84f; z <= 84f; z += 6f) Place("Street_Road", new Vector3(HillsideRoad, 4.5f, z), 0f, parent);

            // Four E-W boulevards stitched cleanly between intersections + approaches to East River Bridges
            foreach (var rz in new[] { FarSouthRing, SouthBlvd, NorthBlvd, FarNorthRing })
            {
                foreach (var rx in new[] { WestRoad, RoadCentre, EastRoad })
                {
                    if (Mathf.Abs(rx - RoadCentre) < 0.1f && Mathf.Abs(Mathf.Abs(rz) - 100.5f) < 0.1f)
                        Place("Street_TJunction", new Vector3(rx, 0f, rz), rz > 0f ? -90f : 90f, parent);
                    else
                        Place("Street_Intersection", new Vector3(rx, 0f, rz), 0f, parent);
                }
                for (var x = -47f; x <= -11f; x += 6f)
                    Place(Mathf.Abs(x + 29f) < 0.1f && Mathf.Abs(Mathf.Abs(rz) - 45.5f) < 0.1f ? "Street_Crossing" : "Street_Road", new Vector3(x, 0f, rz), 90f, parent);
                for (var x = 8f; x <= 44f; x += 6f)
                    Place(Mathf.Abs(x - 26f) < 0.1f && Mathf.Abs(rz - NorthBlvd) < 0.1f ? "Street_Crossing" : "Street_Road", new Vector3(x, 0f, rz), 90f, parent);
                for (var x = -84f; x <= -66f; x += 6f) Place("Street_Road", new Vector3(x, 0f, rz), 90f, parent);
                float cxR = MegacityGeography.RiverCenterX(rz, Vector3.zero);
                float maxEastApproach = rz == FarSouthRing ? 99f : cxR - 38f;
                for (var x = 63f; x <= maxEastApproach; x += 6f) Place("Street_Road", new Vector3(x, 0f, rz), 90f, parent);
                if (rz != FarSouthRing)
                    for (var x = cxR + 46f; x <= cxR + 94f; x += 6f) Place("Street_Road", new Vector3(x, 0f, rz), 90f, parent);
            }

            // Kerbside parking bays along East Ave & North/South boulevards
            foreach (var z in new[] { -21f, -15f, 15f, 21f }) Place("Street_ParkingBay", new Vector3(EastRoad - 5.0f, 0f, z), 0f, parent);
            Place("Street_ParkingBay", new Vector3(17f, 0f, NorthBlvd - 5.0f), 90f, parent);
            Place("Street_ParkingBay", new Vector3(23f, 0f, SouthBlvd + 5.0f), -90f, parent);
        }

        static void Town(Transform parent)
        {
            // 1. Central Commercial High Street (preserves core 01..09 benchmark framing)
            var east = new[] { "Town_Corner", "Town_HouseTall", "Town_Cafe", "BM_ShopHouse", "Town_Grocery", "Town_HouseWide", "BM_ShopHouse_Books", "Town_Commercial" };
            var west = new[] { "Town_Commercial", "Town_HouseWide", "BM_ShopHouse_Flowers", "Town_HouseTall", "Town_Grocery", "Town_Cafe", "Town_HouseWide", "Town_Corner" };
            Row(east, FrontEast, -34f, true, parent);
            Row(west, FrontWest, -36f, false, parent);

            // 2. Extended Commercial High Street (all 15 new Shop_* archetypes)
            Row(new[] { "Shop_BakeryCorner", "Shop_BistroTerrace", "Shop_ClothingBoutique", "Shop_BookshopTall", "Shop_CornerMiniMart" }, FrontEast, 53.5f, true, parent, 0.12f);
            Row(new[] { "Shop_Pharmacy", "Shop_Electronics", "Shop_HardwareStore", "Shop_IceCreamParlour", "Shop_BarberShop" }, FrontWest, 53.5f, false, parent, 0.12f);
            Row(new[] { "Shop_Pizzeria", "Shop_RecordMusicShop", "Shop_ToyShop", "Shop_DepartmentSmall", "Shop_MixedArcade" }, FrontEast, -92f, true, parent, 0.12f);

            // 3. West Residential Neighbourhood (all 16 new Res_* archetypes)
            Row(new[] { "Res_CottageDetached", "Res_BungalowGarden", "Res_VillaDetached", "Res_SemiDetachedPair", "Res_SemiDetachedGable", "Res_OldTimberHouse" }, -63.5f, -37f, false, parent, 2.0f);
            Row(new[] { "Res_CornerHeritage", "Res_AptBlockMid", "Res_AptBlockModern" }, -63.5f, 54f, false, parent, 1.4f);
            Row(new[] { "Res_CornerModern", "Res_AptSmallWalkup", "Res_AptSmallCourtyard" }, -63.5f, -91.5f, false, parent, 1.4f);
            Row(new[] { "Res_TerraceNarrowA", "Res_TerraceMid", "Res_TerraceNarrowB", "Res_TerraceModern" }, FrontWest, -91f, false, parent, 0.04f);

            // 4. North-East Civic Town Square & Landmarks (all 5 Land_* + Town Hall + 2nd Bus Stop)
            Place("Civic_TownHall", new Vector3(32f, KerbTop, 83f), 180f, parent);
            Place("Land_FountainSquare", new Vector3(32f, KerbTop, 67f), 0f, parent);
            Place("Land_ClockTower", new Vector3(23.5f, KerbTop, 58f), 180f, parent);
            Place("Land_BandstandPavilion", new Vector3(42f, KerbTop, 65f), 0f, parent);
            Place("Land_MarketHall", new Vector3(32f, KerbTop, 33.5f), 0f, parent);

            // 5. East Civic Avenue & Central-East Facing Frontage
            Row(new[] { "Civic_Library", "Civic_PostOffice", "Civic_Clinic", "Civic_CommunityCentre" }, 60.5f, 53.5f, true, parent, 0.9f);
            Row(new[] { "Land_GrandHotelCorner", "Civic_PoliceStation", "Civic_School", "Civic_SportsHall", "Civic_FireStation" }, 60.5f, -36f, true, parent, 0.9f);
            Row(new[] { "Shop_ClothingBoutique", "Res_AptSmallCourtyard", "Shop_BookshopTall", "Town_HouseWide", "Shop_BistroTerrace", "Res_TerraceModern", "Town_Cafe" }, 46.0f, -35f, false, parent, 0.6f);

            // 6. Central-West Park Street Front + North-West & South-West Block Infill
            Row(new[] { "Res_CottageDetached", "Res_OldTimberHouse", "Res_BungalowGarden", "Res_SemiDetachedGable" }, -48.5f, -35f, true, parent, 2.2f);
            RowX(new[] { "Res_VillaDetached", "Res_CottageDetached", "Res_SemiDetachedPair", "Res_BungalowGarden" }, -47f, 53.5f, true, parent, 1.6f);
            RowX(new[] { "Res_OldTimberHouse", "Res_SemiDetachedGable", "Res_AptSmallWalkup", "Res_CornerHeritage" }, -47f, 91.5f, false, parent, 1.6f);
            RowX(new[] { "Res_TerraceMid", "Res_TerraceNarrowA", "Res_TerraceNarrowB", "Res_TerraceModern", "Res_CornerModern" }, -47f, -53.5f, false, parent, 0.1f);

            // 7. South-East Industrial, Bus Depot & Logistics Riverfront Quarter (all 7 Ind_* + logistics depth)
            Row(new[] { "Ind_BusGarage", "Ind_DeliveryDepot", "Ind_UtilitySubstation", "Ind_Workshop" }, 60.5f, -92f, true, parent, 1.0f);
            Row(new[] { "Ind_BakeryFactory", "Ind_WarehouseBrick", "Ind_WarehouseModern" }, 46.5f, -91.5f, false, parent, 1.2f);
            Row(new[] { "Ind_WarehouseBrick", "Ind_WarehouseModern", "Ind_DeliveryDepot", "Ind_Workshop", "Ind_BakeryFactory" }, 76.5f, -92f, true, parent, 1.5f);
            Row(new[] { "Ind_WarehouseModern", "Ind_DeliveryDepot", "Ind_WarehouseBrick", "Ind_Workshop" }, 96.0f, -88f, false, parent, 1.6f);

            // 8. West Terraced Hillside Suburban Districts (Y = +4.5 m and Y = +9.5 m)
            Row(new[] { "Res_CottageDetached", "Res_BungalowGarden", "Res_VillaDetached", "Res_OldTimberHouse", "Res_SemiDetachedPair", "Res_SemiDetachedGable", "Res_CottageDetached", "Res_VillaDetached" }, -104.5f, -72f, false, parent, 3.0f, 4.70f);
            Row(new[] { "Res_VillaDetached", "Res_AptSmallCourtyard", "Res_SemiDetachedPair", "Res_AptBlockMid", "Res_CottageDetached", "Res_AptSmallWalkup", "Res_VillaDetached" }, -127.0f, -76f, false, parent, 3.2f, 9.70f);

            // 9. Outer Perimeter Skyline & Park-facing Townhouses + North Commercial Transition Corridor
            Row(new[] { "Town_HouseTall", "Town_HouseWide", "Town_Commercial", "Town_HouseTall", "Town_HouseWide", "Town_HouseTall" }, -76.5f, -40f, false, parent, 0.6f);
            Row(new[] { "Town_HouseWide", "Town_Commercial", "Town_HouseTall", "Town_HouseWide", "Town_Commercial", "Town_HouseWide" }, 76.5f, -38f, true, parent, 0.6f);
            Row(new[] { "Res_AptBlockModern", "Town_HouseTall", "Res_AptBlockMid", "Town_Commercial" }, 76.5f, 54f, true, parent, 1.2f);
            Row(new[] { "Shop_DepartmentSmall", "Res_AptBlockModern", "Shop_BookshopTall", "Land_GrandHotelCorner", "Shop_Electronics" }, FrontEast, 114f, true, parent, 1.2f);
            Row(new[] { "Res_AptBlockMid", "Shop_MixedArcade", "Res_CornerModern", "Civic_Library", "Shop_BistroTerrace" }, FrontWest, 114f, false, parent, 1.2f);
            RowX(new[] { "Res_VillaDetached", "Res_CottageDetached", "Town_HouseWide", "Shop_BakeryCorner", "Town_HouseTall", "Civic_Library", "Res_AptBlockMid" }, -50f, 108.5f, true, parent, 2.5f);
            RowX(new[] { "Town_Commercial", "Res_TerraceMid", "Town_HouseWide", "Shop_Pizzeria", "Ind_WarehouseBrick", "Ind_Workshop" }, -48f, -108.5f, false, parent, 2.5f);
        }

        static void Furniture(Transform parent)
        {
            Place("BM_BusStop", new Vector3(5.2f, KerbTop, 6f), -90f, parent);
            Place("BM_BusStop", new Vector3(25f, KerbTop, 52.8f), 180f, parent);

            foreach (var z in new[] { -40f, -26f, -12f, 16f, 30f, 56f, 70f, 84f, -62f, -78f })
            {
                Place("Street_Lamp", new Vector3(3.9f, KerbTop, z), -90f, parent);
                Place("Street_Lamp", new Vector3(-7f, KerbTop, z + 7f), 90f, parent);
            }
            foreach (var z in new[] { -75f, -25f, 10f, 30f, 62f, 80f })
            {
                Place("Street_Lamp", new Vector3(WestRoad + 4.5f, KerbTop, z), -90f, parent);
                Place("Street_Lamp", new Vector3(EastRoad - 4.5f, KerbTop, z), 90f, parent);
            }
            foreach (var z in new[] { -44f, -34.5f, -25f, -15.5f, -6f, 3.5f, 13f, 22.5f, 32f, 55f, 66f, 77f, 88f, -60f, -72f, -84f })
            {
                Place(Mathf.RoundToInt(z) % 2 == 0 ? "Veg_TreeRound" : "Veg_TreeTall", new Vector3(-7.6f, KerbTop, z), z * 13f, parent);
                Place("Veg_Planter", new Vector3(-7.4f, KerbTop, z + 4.5f), 0f, parent);
            }
            // Trees, benches & greenery across the West Park greenbelt, East Pocket Park, NW/SW Yards, and West Ave
            for (var z = -34f; z <= 34f; z += 11f)
            {
                Place(Mathf.RoundToInt(z) % 3 == 0 ? "Veg_TreeSmall" : "Veg_TreeRound", new Vector3(WestRoad - 4.6f, KerbTop, z), z * 19f, parent);
                Place("Veg_TreeTall", new Vector3(-26f, KerbTop, z + 3f), z * 7f, parent);
                Place("Veg_TreeRound", new Vector3(-37f, KerbTop, z + 1f), z * 23f, parent);
                Place("Veg_Bush", new Vector3(-34f, KerbTop, z - 2f), z * 11f, parent);
                if (Mathf.RoundToInt(z) % 2 == 0)
                    Place("Street_Bench", new Vector3(-29f, KerbTop, z + 2f), -90f, parent);
            }
            for (var z = -26f; z <= 14f; z += 10f)
            {
                Place("Veg_TreeRound", new Vector3(28.5f, KerbTop, z), z * 17f, parent);
                Place("Veg_FlowerBed", new Vector3(25.5f, KerbTop, z + 3f), 0f, parent);
                Place("Street_Bench", new Vector3(31.5f, KerbTop, z + 3f), -90f, parent);
            }
            foreach (var z in new[] { 66f, 79f, -66f, -79f })
            {
                Place("Veg_TreeSmall", new Vector3(-28f, KerbTop, z), z * 13f, parent);
                Place("Veg_Bush", new Vector3(-36f, KerbTop, z + 3f), z * 7f, parent);
            }
            for (var i = 0; i < 4; i++)
            {
                Place("Street_Bench", new Vector3(24f + i * 5f, KerbTop, 56.5f), 0f, parent);
                Place("Veg_Planter", new Vector3(22f + i * 6f, KerbTop, 76f), 0f, parent);
                Place("Veg_TreeRound", new Vector3(20f + i * 7.5f, KerbTop, 79f), i * 35f, parent);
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
            // Intersection traffic signals at North Blvd & South Blvd on Main Ave
            Place("Street_TrafficLight", new Vector3(4.0f, KerbTop, NorthBlvd - 5.5f), 180f, parent);
            Place("Street_TrafficLight", new Vector3(-7.0f, KerbTop, NorthBlvd + 5.5f), 0f, parent);
            Place("Street_TrafficLight", new Vector3(4.0f, KerbTop, SouthBlvd - 5.5f), 180f, parent);
            Place("Street_Sign_Stop", new Vector3(-6.8f, KerbTop, 13f), 180f, parent);
            Place("Street_Sign_Direction", new Vector3(4f, KerbTop, -22f), 180f, parent);
            Place("Street_Manhole", new Vector3(-3.4f, 0.005f, -7f), 0f, parent);
            Place("Street_Drain", new Vector3(2.85f, 0.005f, 11f), 0f, parent);
            for (var z = 20f; z <= 26f; z += 2f) Place("Street_Bollard", new Vector3(3.7f, KerbTop, z), 0f, parent);
            Place("Street_Fence", new Vector3(-9.5f, KerbTop, -30f), 90f, parent);
            Place("Street_Barrier", new Vector3(-5.4f, 0f, 27f), 75f, parent);

            // West Terraced Hillside street lamps & garden trees (Y = +4.5 m and +9.5 m)
            for (var z = -76f; z <= 76f; z += 16f)
            {
                Place("Street_Lamp", new Vector3(HillsideRoad - 4.0f, 4.70f, z), 90f, parent);
                Place(Mathf.RoundToInt(z) % 2 == 0 ? "Veg_TreeSmall" : "Veg_TreeRound", new Vector3(-92f, 4.70f, z + 5f), z * 11f, parent);
                Place("Veg_Bush", new Vector3(-121f, 9.70f, z - 4f), z * 7f, parent);
                Place("Veg_TreeTall", new Vector3(-139f, 9.70f, z + 6f), z * 13f, parent);
            }
            // Third bus stop outside Bus Depot & Industrial Quarter
            Place("BM_BusStop", new Vector3(EastRoad + 5.0f, KerbTop, -56f), -90f, parent);
        }

        static void TrafficAndProps(Transform parent)
        {
            Place("Car_Hatch", new Vector3(-4f, 0f, 15f), 180f, parent);
            Place("Car_Saloon", new Vector3(-4f, 0f, -27f), 180f, parent);
            Place("Van_Delivery", new Vector3(-4f, 0f, 34f), 180f, parent);
            Place("Car_Classic", new Vector3(1.4f, 0f, 21f), 0f, parent);
            Place("Truck_Service", new Vector3(1.4f, 0f, -33f), 0f, parent);
            // Parked vehicles along East Ave & Boulevards
            Place("Car_Hatch", new Vector3(EastRoad - 5.0f, 0f, -21f), 0f, parent);
            Place("Car_Saloon", new Vector3(EastRoad - 5.0f, 0f, 15f), 180f, parent);
            Place("Car_Classic", new Vector3(17f, 0f, NorthBlvd - 5.0f), 90f, parent);
            Place("Truck_Service", new Vector3(EastRoad + 1.7f, 0f, -72f), 180f, parent);
            Place("Van_Delivery", new Vector3(28f, 0f, SouthBlvd - 2.0f), -90f, parent);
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
            camera.tag = "MainCamera"; camera.farClipPlane = 1550f; camera.nearClipPlane = 0.05f;
            ToyboxSetup.Grade(camera);

            var megacity = Group("MegacityGeography");
            BuildMegacityLayer(megacity);
            var ground = Group("Ground");
            var town = Group("Town");
            var furniture = Group("Street furniture");
            var traffic = Group("Traffic and props");
            Ground(ground);
            Town(town);
            Furniture(furniture);
            TrafficAndProps(traffic);

            // Disable shadow casting on far outer perimeter buildings & hills to save cascade tris
            foreach (Transform child in town)
            {
                var p = child.position;
                if (Mathf.Abs(p.x) > 82f || Mathf.Abs(p.z) > 105f)
                    foreach (var r in child.GetComponentsInChildren<Renderer>(true))
                        r.shadowCastingMode = ShadowCastingMode.Off;
            }

            foreach (var root in new[] { megacity, ground, town, furniture })
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ContributeGI);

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
                View("town_square", new Vector3(12f, 10f, 44f), new Vector3(32f, 3f, 70f), 58f, "sunny"),
                View("residential_street", new Vector3(-56.5f, 5f, -42f), new Vector3(-62f, 2.5f, 10f), 60f, "sunny"),
                View("megacity_aerial", new Vector3(-135f, 88f, -155f), new Vector3(45f, 8f, 65f), 55f, "sunny"),
                View("skyline_vista", new Vector3(-118f, 16f, -42f), new Vector3(60f, 28f, 280f), 54f, "sunny"),
            };
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), Scene);
            try
            {
                if (StaticOcclusionCulling.Compute())
                    EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), Scene);
            }
            catch (Exception ex) { Debug.LogWarning("StaticOcclusionCulling.Compute skipped: " + ex.Message); }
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
                Shot(weather, "showcase/town_overview_aerial", new Vector3(-62f, 48f, -68f), new Vector3(12f, 3f, 8f), 52f);
                Shot(weather, "showcase/town_square_civic", new Vector3(30f, 10f, 38f), new Vector3(32f, 4.5f, 75f), 58f);
                Shot(weather, "showcase/residential_neighbourhood", new Vector3(-53f, 5.5f, -40f), new Vector3(-63f, 2.8f, 10f), 58f);
                Shot(weather, "showcase/industrial_depot", new Vector3(44f, 9f, -48f), new Vector3(60f, 2.5f, -76f), 55f);
                Shot(weather, "showcase/commercial_highstreet", new Vector3(-4f, 6.5f, 44f), new Vector3(2f, 3f, 82f), 58f);
                Shot(weather, "showcase/intersection_corner", new Vector3(12f, 8f, 32f), new Vector3(-1.5f, 1.5f, 45.5f), 55f);

                // Megacity World Expansion lossless 1920x1080 showcase captures
                Shot(weather, "megacity/01_aerial_full", new Vector3(-155f, 105f, -175f), new Vector3(40f, 10f, 75f), 56f);
                Shot(weather, "megacity/02_skyline_distant", new Vector3(-124f, 20f, -55f), new Vector3(45f, 34f, 290f), 54f);
                Shot(weather, "megacity/03_historic_centre", new Vector3(-3.6f, 2.4f, -30f), new Vector3(2f, 3.0f, 40f), 60f);
                Shot(weather, "megacity/04_commercial_district", new Vector3(-1.5f, 11f, 30f), new Vector3(2f, 9f, 170f), 58f);
                Shot(weather, "megacity/05_residential_hillside", new Vector3(-62f, 22f, -92f), new Vector3(-115f, 6f, 10f), 56f);
                Shot(weather, "megacity/06_highrise_district", new Vector3(-28f, 38f, 68f), new Vector3(70f, 26f, 310f), 54f);
                Shot(weather, "megacity/07_industrial_logistics", new Vector3(42f, 26f, -132f), new Vector3(115f, 5f, -15f), 54f);
                Shot(weather, "megacity/08_river_outskirts", new Vector3(75f, 36f, -88f), new Vector3(195f, 8f, 75f), 56f);
                Shot(weather, "megacity/09_street_level_vista", new Vector3(RoadCentre, 2.2f, -38f), new Vector3(0f, 12f, 220f), 60f);

                foreach (var sky in new[] { "sunny", "overcast", "rain", "fog", "golden_hour" })
                {
                    weather.Apply(sky);
                    Shot(weather, $"weather/{sky}_chase", Bus + new Vector3(0f, 7f, -15f), Bus + new Vector3(0f, 1.6f, 4f), 60f);
                    Shot(weather, $"weather/{sky}_street", new Vector3(-3.6f, 2.2f, 17f), new Vector3(4f, 1.6f, -2f), 58f);
                }
                weather.Apply("rain");
                Shot(weather, "weather/rain_cabin", Bus + new Vector3(0.1f, 2.0f, 3.6f), Bus + new Vector3(-0.1f, 1.4f, -3f), 75f);
                Shot(weather, "weather/rain_window_close", new Vector3(4.4f, 2f, 2.5f), Bus + new Vector3(1.4f, 1.9f, 0.5f), 45f);
                Shot(weather, "weather/rain_puddles_close", new Vector3(-3.8f, 1.4f, -16f), new Vector3(-0.5f, 0.3f, 4f), 52f);
                weather.Apply("sunny");
            }
            finally { ShaderUtil.allowAsyncCompilation = async; }
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        static void Shot(ToyboxWeather weather, string name, Vector3 from, Vector3 to, float fov)
        {
            var camera = Camera.main;
            ToyboxSetup.Grade(camera);
            camera.transform.position = from;
            camera.transform.LookAt(to);
            camera.fieldOfView = fov;
            weather.PushGlobals();
            weather.Prewarm(camera);
            VolumeManager.instance.Update(camera.transform, camera.cullingMask);
            var target = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
            target.Create();
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
            RenderPipeline.SubmitRenderRequest(camera, request);      // the first request warms up shaders
            RenderPipeline.SubmitRenderRequest(camera, request);
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            var image = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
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
