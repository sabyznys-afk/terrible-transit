using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;
using TerribleTransit.WN;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// Builds the 1.8 km playable 12-district 3D Megacity around an IRouteSource (e.g. RouteA_DowntownLoop)
    /// inside Demo.unity under the "Street" root. Strips all colliders so BusRouteFollower and RagdollWorld
    /// simulation remain untouched while surrounding the route with Toybox buildings, sculpted 3D hills,
    /// bridges, railway viaduct, and 360-degree metropolitan skyline.
    /// </summary>
    public static class MegacityRouteWorld
    {
        public const float LaneOffsetM = RouteScenery.LaneOffsetM;
        const float RoadHalfM = 3.8f, WalkWidthM = 4.5f, StopClearM = 11f;

        static readonly string[][] DistrictPrefixes =
        {
            new[] { "Ind_BusGarage", "Ind_DeliveryDepot", "Ind_Workshop", "Town_Commercial" },                // 0: Transport & Depot
            new[] { "BM_ShopHouse", "Town_Corner", "Town_Cafe", "Town_Grocery", "Town_HouseTall" },           // 1: Historic Centre
            new[] { "Civic_TownHall", "Civic_Library", "Civic_PostOffice", "Civic_Clinic", "Land_ClockTower" },// 2: Civic & Admin
            new[] { "Shop_Pizzeria", "Shop_RecordMusicShop", "Shop_ToyShop", "Shop_IceCreamParlour", "Shop_BistroTerrace" }, // 3: Shopping & Entertainment
            new[] { "Shop_DepartmentSmall", "Shop_Electronics", "Shop_MixedArcade", "Land_GrandHotelCorner", "Shop_BookshopTall" }, // 4: Modern Commercial
            new[] { "Res_AptBlockModern", "Civic_CommunityCentre", "Civic_PoliceStation", "Shop_Pharmacy", "Res_CornerModern" }, // 5: High-Rise Transition
            new[] { "Civic_SportsHall", "Land_BandstandPavilion", "Land_MarketHall", "Res_VillaDetached", "Town_HouseWide" }, // 6: Park & Riverfront
            new[] { "Res_AptBlockMid", "Res_AptSmallCourtyard", "Res_TerraceMid", "Res_TerraceModern", "Res_CornerHeritage" }, // 7: Dense Residential
            new[] { "Res_CottageDetached", "Res_BungalowGarden", "Res_VillaDetached", "Res_OldTimberHouse", "Res_SemiDetachedPair" }, // 8: Suburban Hillside
            new[] { "Ind_Workshop", "Ind_UtilitySubstation", "Ind_BakeryFactory", "Ind_WarehouseBrick", "Civic_FireStation" }, // 9: Industrial
            new[] { "Ind_WarehouseModern", "Ind_WarehouseBrick", "Ind_DeliveryDepot", "Shop_HardwareStore" }, // 10: Logistics & Warehouses
            new[] { "Res_SemiDetachedGable", "Res_TerraceNarrowA", "Shop_BakeryCorner", "Civic_School", "Shop_CornerMiniMart" }, // 11: Outskirts & Terminus
        };

        public static GameObject Build(IRouteSource route, IReadOnlyList<float> stops,
            GameObject[] townPrefabs, GameObject busStopPrefab, Material roadFallback, Material groundFallback)
        {
            var root = new GameObject("Street").transform;

            var byName = new Dictionary<string, GameObject>(StringComparer.Ordinal);
            foreach (var p in townPrefabs)
                if (p != null && !byName.ContainsKey(p.name))
                    byName[p.name] = p;

            // 1. Sample route spline for terrain clearance, curved road ribbon, and intersection avoidance
            float total = route.TotalLengthMeters;
            var samples = new List<Vector3>();
            var min = new Vector3(float.MaxValue, 0f, float.MaxValue);
            var max = new Vector3(float.MinValue, 0f, float.MinValue);
            for (float d = -40f; d <= total + 40f; d += 3.5f)
            {
                var pt = RouteScenery.Point(route, d, 0f, 0f, out _);
                samples.Add(pt);
                min = Vector3.Min(min, pt);
                max = Vector3.Max(max, pt);
            }
            Vector3 origin = (min + max) * 0.5f;
            origin.y = 0f;

            float RouteClearance(float x, float z)
            {
                float bestSq = float.MaxValue;
                for (int i = 0; i < samples.Count; i++)
                {
                    float dx = samples[i].x - x, dz = samples[i].z - z;
                    float sq = dx * dx + dz * dz;
                    if (sq < bestSq) bestSq = sq;
                }
                return Mathf.Sqrt(bestSq) - 24f;
            }

            bool ExcludeZone(float x, float z)
            {
                if (RouteClearance(x, z) < 20f) return true;
                if (Mathf.Abs(x - (origin.x + 122f)) < 14f && Mathf.Abs(z - origin.z) < 260f) return true;
                return false;
            }

            // 2. Sculpted 3D terrain, river, bridges, viaduct, mid-city & 360-deg metropolitan skyline
            var palette = MegacityGeography.CreatePaletteTexture();
            var toyMat = MegacityGeography.CreateMegacityMaterial(palette);
            var watMat = MegacityGeography.CreateWaterMaterial();
            float HeightAt(float x, float z) => MegacityGeography.EvaluateHeight(x, z, origin, RouteClearance, false);

            var geoRoot = new GameObject("MegacityGeography").transform;
            geoRoot.SetParent(root, false);
            MegacityGeography.BuildTerrainAndRiver(geoRoot, toyMat, watMat, origin, RouteClearance, false, 2400f, 128);
            MegacityGeography.BuildCivicInfrastructure(geoRoot, toyMat, origin, false,
                new[] { origin.z - 90f, origin.z + 90f }, origin.x + 122f, 440f);
            MegacityGeography.BuildSurroundingMegacity(geoRoot, toyMat, origin, HeightAt, ExcludeZone);

            // 3. Smooth Toybox asphalt & sidewalk ribbon following the 1.8 km driving spline
            BuildRoadAndSidewalkRibbon(root, route, -36f, total + 36f, toyMat);

            // 4. Streamed Layer-A Detailed District Prefabs along each of the 12 chunks
            var streamer = root.gameObject.AddComponent<MegacityDistrictStreamer>();
            var fallbackBuildings = CollectFallbacks(townPrefabs, p => p.StartsWith("Shop_") || p.StartsWith("Res_") || p.StartsWith("Town_") || p.StartsWith("Civic_") || p.StartsWith("Ind_") || p.StartsWith("BM_ShopHouse"));
            var trees = CollectFallbacks(townPrefabs, p => p.StartsWith("Veg_Tree"));
            var cars = CollectFallbacks(townPrefabs, p => p.StartsWith("Car_") || p.StartsWith("Van_"));
            byName.TryGetValue("Street_Lamp", out var lamp);
            byName.TryGetValue("Street_Bench", out var bench);
            byName.TryGetValue("Veg_Planter", out var planter);

            float chunkStart = 0f;
            var rng = new System.Random(1204);
            for (int c = 0; c < route.ChunkCount; c++)
            {
                float len = route.GetChunk(c).Value.LengthMeters;
                float chunkMid = chunkStart + len * 0.5f;
                var midPos = RouteScenery.Point(route, chunkMid, 0f, 0f, out _);

                var districtGo = new GameObject($"District_{c:00}");
                districtGo.transform.SetParent(root, false);
                var paletteNames = DistrictPrefixes[c % DistrictPrefixes.Length];

                // Step buildings along both sides of the route
                int bIdx = 0;
                for (float d = chunkStart + 5f; d < chunkStart + len - 2f; d += 10.5f)
                {
                    // Front row Left (-11.2 m) & Right (+11.2 m)
                    foreach (int side in new[] { -1, 1 })
                    {
                        if (side > 0 && NearStop(stops, d)) continue;
                        var pos = RouteScenery.Point(route, d, side * 11.2f, 0.12f, out var facing);
                        if (IsTooCloseToSpline(samples, pos, 8.8f)) continue;
                        var bPrefab = PickBuilding(byName, fallbackBuildings, paletteNames, bIdx++);
                        if (bPrefab != null)
                        {
                            float yawOffset = side > 0 ? -90f : 90f;
                            RouteScenery.Spawn(bPrefab, pos, facing * Quaternion.Euler(0f, yawOffset, 0f), districtGo.transform);
                        }

                        // Second depth row behind (±23 m) to give real urban block thickness
                        var posBack = RouteScenery.Point(route, d + 4.5f, side * 23.0f, 0.12f, out var backFace);
                        if (!IsTooCloseToSpline(samples, posBack, 11.0f))
                        {
                            var b2 = PickBuilding(byName, fallbackBuildings, paletteNames, bIdx + 3);
                            if (b2 != null)
                                RouteScenery.Spawn(b2, posBack, backFace * Quaternion.Euler(0f, side > 0 ? -90f : 90f, 0f), districtGo.transform);
                        }
                    }

                    // Street lamps, trees, planters, occasional oncoming/parked traffic
                    if (lamp != null && ((int)d % 18 < 11))
                    {
                        var lPos = RouteScenery.Point(route, d, -4.4f, 0.15f, out var lf);
                        if (!IsTooCloseToSpline(samples, lPos, 3.9f))
                            RouteScenery.Spawn(lamp, lPos, lf * Quaternion.Euler(0f, 90f, 0f), districtGo.transform);
                        var rPos = RouteScenery.Point(route, d + 5f, 4.4f, 0.15f, out var rf);
                        if (!NearStop(stops, d + 5f) && !IsTooCloseToSpline(samples, rPos, 3.9f))
                            RouteScenery.Spawn(lamp, rPos, rf * Quaternion.Euler(0f, -90f, 0f), districtGo.transform);
                    }
                    if (trees.Count > 0 && (bIdx % 2 == 0))
                    {
                        var tPos = RouteScenery.Point(route, d + 3f, -5.6f, 0.15f, out var tf);
                        if (!IsTooCloseToSpline(samples, tPos, 4.6f))
                            RouteScenery.Spawn(trees[rng.Next(trees.Count)], tPos, tf * Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f), districtGo.transform);
                    }
                    if (planter != null && (bIdx % 3 == 1) && !NearStop(stops, d + 1.5f))
                    {
                        var pPos = RouteScenery.Point(route, d + 1.5f, 5.4f, 0.15f, out var pf);
                        if (!IsTooCloseToSpline(samples, pPos, 4.4f))
                            RouteScenery.Spawn(planter, pPos, pf, districtGo.transform);
                    }
                    if (cars.Count > 0 && (bIdx % 4 == 2))
                    {
                        var cPos = RouteScenery.Point(route, d + 2f, -2.0f, 0.02f, out var cf);
                        RouteScenery.Spawn(cars[rng.Next(cars.Count)], cPos, cf * Quaternion.Euler(0f, 180f, 0f), districtGo.transform);
                    }
                }

                // Exact stops in this chunk get Toybox BM_BusStop shelters + waiting bench
                if (stops != null && busStopPrefab != null)
                {
                    foreach (var sDist in stops)
                    {
                        if (sDist < chunkStart || sDist >= chunkStart + len) continue;
                        var sPos = RouteScenery.Point(route, sDist, 5.4f, 0.15f, out var sf);
                        RouteScenery.Spawn(busStopPrefab, sPos, sf * Quaternion.Euler(0f, -90f, 0f), districtGo.transform);
                        if (bench != null)
                        {
                            var bPos = RouteScenery.Point(route, sDist - 4.2f, 6.2f, 0.15f, out _);
                            RouteScenery.Spawn(bench, bPos, sf * Quaternion.Euler(0f, -90f, 0f), districtGo.transform);
                        }
                    }
                }

                streamer.Register(districtGo.name, districtGo, midPos, 460f);
                chunkStart += len;
            }

            streamer.EvaluateNow();
            return root.gameObject;
        }

        static void BuildRoadAndSidewalkRibbon(Transform root, IRouteSource route, float from, float to, Material toyMat)
        {
            MegacityGeography.CommitMesh("MC_Route_Road_Ribbon", BuildCleanRibbon(route, from, to, 3.0f), toyMat, root, false);
        }

        static MegacityGeography.MeshBuilder BuildCleanRibbon(IRouteSource route, float from, float to, float step)
        {
            var mb = new MegacityGeography.MeshBuilder();
            Vector3 prevRL = default, prevRR = default, prevWL = default, prevWR = default, prevKL = default, prevKR = default;
            bool hasPrev = false;
            for (float d = from; d <= to; d += step)
            {
                var pRL = RouteScenery.Point(route, d, -RoadHalfM, 0.01f, out _);
                var pRR = RouteScenery.Point(route, d, RoadHalfM, 0.01f, out _);
                var pKL = RouteScenery.Point(route, d, -RoadHalfM, 0.15f, out _);
                var pKR = RouteScenery.Point(route, d, RoadHalfM, 0.15f, out _);
                var pWL = RouteScenery.Point(route, d, -(RoadHalfM + WalkWidthM), 0.15f, out _);
                var pWR = RouteScenery.Point(route, d, RoadHalfM + WalkWidthM, 0.15f, out _);
                if (hasPrev)
                {
                    mb.Quad(prevRL, pRL, pRR, prevRR, Vector3.up, MegacityGeography.C_Asphalt, 11);
                    mb.Quad(prevWL, pWL, pKL, prevKL, Vector3.up, MegacityGeography.C_Paving, 10);
                    mb.Quad(prevKR, pKR, pWR, prevWR, Vector3.up, MegacityGeography.C_Paving, 10);
                    mb.QuadAuto(prevKL, prevRL, pRL, pKL, MegacityGeography.C_Ashlar, 10);
                    mb.QuadAuto(prevRR, prevKR, pKR, pRR, MegacityGeography.C_Ashlar, 10);
                    if (Mathf.FloorToInt(d / 6f) % 2 == 0)
                    {
                        var dl = RouteScenery.Point(route, d - step, -0.09f, 0.025f, out _);
                        var dr = RouteScenery.Point(route, d - step, 0.09f, 0.025f, out _);
                        var nl = RouteScenery.Point(route, d, -0.09f, 0.025f, out _);
                        var nr = RouteScenery.Point(route, d, 0.09f, 0.025f, out _);
                        mb.Quad(dl, nl, nr, dr, Vector3.up, MegacityGeography.C_Cream, 3);
                    }
                }
                prevRL = pRL; prevRR = pRR; prevKL = pKL; prevKR = pKR; prevWL = pWL; prevWR = pWR;
                hasPrev = true;
            }
            return mb;
        }

        static List<GameObject> CollectFallbacks(GameObject[] prefabs, Func<string, bool> match)
        {
            var list = new List<GameObject>();
            foreach (var p in prefabs) if (p != null && match(p.name)) list.Add(p);
            return list;
        }

        static GameObject PickBuilding(Dictionary<string, GameObject> byName, List<GameObject> fallbacks, string[] preferred, int index)
        {
            string key = preferred[index % preferred.Length];
            if (byName.TryGetValue(key, out var found)) return found;
            return fallbacks.Count > 0 ? fallbacks[index % fallbacks.Count] : null;
        }

        static bool NearStop(IReadOnlyList<float> stops, float d)
        {
            if (stops == null) return false;
            for (int i = 0; i < stops.Count; i++)
                if (Mathf.Abs(d - stops[i]) < StopClearM) return true;
            return false;
        }

        static bool IsTooCloseToSpline(List<Vector3> samples, Vector3 pos, float minDist)
        {
            float sq = minDist * minDist;
            for (int i = 0; i < samples.Count; i++)
            {
                float dx = samples[i].x - pos.x, dz = samples[i].z - pos.z;
                if (dx * dx + dz * dz < sq) return true;
            }
            return false;
        }
    }
}
