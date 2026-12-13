using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TerribleTransit.WN
{
    /// <summary>
    /// Deterministic Toybox-styled 3D urban geography builder shared by TT_Benchmarks and Demo.unity:
    /// sculpted multi-elevation terrain, canalised river with arched bridges, multi-arch railway viaduct,
    /// terraced retaining walls and stairs, mid-distance European urban blocks, 360-degree metropolitan
    /// skyscraper skyline, and wooded hillside boundaries. Every surface maps through TerribleTransit/Toybox
    /// using the approved muted European palette (never using the bus's reserved teal+amber combination).
    /// </summary>
    public static class MegacityGeography
    {
        public sealed class MeshBuilder
        {
            public readonly List<Vector3> Verts = new List<Vector3>(16384);
            public readonly List<Vector3> Norms = new List<Vector3>(16384);
            public readonly List<Vector2> Uvs = new List<Vector2>(16384);
            public readonly List<Vector2> Uv2 = new List<Vector2>(16384);
            public readonly List<int> Tris = new List<int>(32768);

            public int Count => Verts.Count;

            static Vector2 PalUv(int idx) => new Vector2((Mathf.Clamp(idx, 0, 31) + 0.5f) / 32f, 0.5f);

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, int colorIdx, int family)
            {
                int i = Verts.Count;
                Verts.Add(a); Verts.Add(b); Verts.Add(c); Verts.Add(d);
                Norms.Add(n); Norms.Add(n); Norms.Add(n); Norms.Add(n);
                var uv = PalUv(colorIdx);
                var fam = new Vector2(family, 0f);
                Uvs.Add(uv); Uvs.Add(uv); Uvs.Add(uv); Uvs.Add(uv);
                Uv2.Add(fam); Uv2.Add(fam); Uv2.Add(fam); Uv2.Add(fam);
                Tris.Add(i); Tris.Add(i + 1); Tris.Add(i + 2);
                Tris.Add(i); Tris.Add(i + 2); Tris.Add(i + 3);
            }

            public void QuadAuto(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int colorIdx, int family)
            {
                var n = Vector3.Cross(b - a, c - a).normalized;
                if (n.sqrMagnitude < 1e-6f) n = Vector3.up;
                Quad(a, b, c, d, n, colorIdx, family);
            }

            public void Tri(Vector3 a, Vector3 b, Vector3 c, int colorIdx, int family)
            {
                var n = Vector3.Cross(b - a, c - a).normalized;
                if (n.sqrMagnitude < 1e-6f) n = Vector3.up;
                int i = Verts.Count;
                Verts.Add(a); Verts.Add(b); Verts.Add(c);
                Norms.Add(n); Norms.Add(n); Norms.Add(n);
                var uv = PalUv(colorIdx);
                var fam = new Vector2(family, 0f);
                Uvs.Add(uv); Uvs.Add(uv); Uvs.Add(uv);
                Uv2.Add(fam); Uv2.Add(fam); Uv2.Add(fam);
                Tris.Add(i); Tris.Add(i + 1); Tris.Add(i + 2);
            }

            public void Box(Vector3 center, Vector3 size, float yawDeg, int colorIdx, int family, bool bottom = false)
            {
                Vector3 h = size * 0.5f;
                Quaternion r = Mathf.Abs(yawDeg) < 0.01f ? Quaternion.identity : Quaternion.Euler(0f, yawDeg, 0f);
                Vector3 P(float x, float y, float z) => center + r * new Vector3(x * h.x, y * h.y, z * h.z);
                Vector3 v000 = P(-1, -1, -1), v100 = P(1, -1, -1), v101 = P(1, -1, 1), v001 = P(-1, -1, 1);
                Vector3 v010 = P(-1, 1, -1), v110 = P(1, 1, -1), v111 = P(1, 1, 1), v011 = P(-1, 1, 1);
                QuadAuto(v010, v011, v111, v110, colorIdx, family); // top
                QuadAuto(v000, v010, v110, v100, colorIdx, family); // -Z
                QuadAuto(v101, v111, v011, v001, colorIdx, family); // +Z
                QuadAuto(v001, v011, v010, v000, colorIdx, family); // -X
                QuadAuto(v100, v110, v111, v101, colorIdx, family); // +X
                if (bottom) QuadAuto(v000, v100, v101, v001, colorIdx, family);
            }

            public void GableRoof(Vector3 baseCenter, float w, float d, float roofH, float yawDeg, int roofColor, int wallColor, int roofFam, int wallFam)
            {
                Quaternion r = Quaternion.Euler(0f, yawDeg, 0f);
                Vector3 L(float x, float y, float z) => baseCenter + r * new Vector3(x, y, z);
                float hw = w * 0.5f, hd = d * 0.5f;
                Vector3 bl = L(-hw, 0, -hd), br = L(hw, 0, -hd), fr = L(hw, 0, hd), fl = L(-hw, 0, hd);
                Vector3 rl = L(0, roofH, -hd), rr = L(0, roofH, hd);
                QuadAuto(bl, rl, rr, fl, roofColor, roofFam);
                QuadAuto(fr, rr, rl, br, roofColor, roofFam);
                Tri(bl, br, rl, wallColor, wallFam);
                Tri(fr, fl, rr, wallColor, wallFam);
            }

            public void HippedRoof(Vector3 baseCenter, float w, float d, float roofH, float yawDeg, int roofColor, int roofFam)
            {
                Quaternion r = Quaternion.Euler(0f, yawDeg, 0f);
                Vector3 L(float x, float y, float z) => baseCenter + r * new Vector3(x, y, z);
                float hw = w * 0.5f, hd = d * 0.5f;
                float rh = Mathf.Max(0.4f, (d - w * 0.7f) * 0.5f);
                Vector3 bl = L(-hw, 0, -hd), br = L(hw, 0, -hd), fr = L(hw, 0, hd), fl = L(-hw, 0, hd);
                if (d >= w)
                {
                    Vector3 rl = L(0, roofH, -rh), rr = L(0, roofH, rh);
                    QuadAuto(bl, rl, rr, fl, roofColor, roofFam);
                    QuadAuto(fr, rr, rl, br, roofColor, roofFam);
                    Tri(bl, br, rl, roofColor, roofFam);
                    Tri(fl, rr, fr, roofColor, roofFam);
                }
                else
                {
                    float rw = Mathf.Max(0.4f, (w - d * 0.7f) * 0.5f);
                    Vector3 rl = L(-rw, roofH, 0), rr = L(rw, roofH, 0);
                    QuadAuto(bl, br, rr, rl, roofColor, roofFam);
                    QuadAuto(fr, fl, rl, rr, roofColor, roofFam);
                    Tri(bl, rl, fl, roofColor, roofFam);
                    Tri(br, fr, rr, roofColor, roofFam);
                }
            }

            public void Pyramid(Vector3 baseCenter, float w, float d, float h, float yawDeg, int colorIdx, int family)
            {
                Quaternion r = Quaternion.Euler(0f, yawDeg, 0f);
                Vector3 L(float x, float y, float z) => baseCenter + r * new Vector3(x, y, z);
                float hw = w * 0.5f, hd = d * 0.5f;
                Vector3 bl = L(-hw, 0, -hd), br = L(hw, 0, -hd), fr = L(hw, 0, hd), fl = L(-hw, 0, hd), apex = L(0, h, 0);
                Tri(bl, br, apex, colorIdx, family);
                Tri(br, fr, apex, colorIdx, family);
                Tri(fr, fl, apex, colorIdx, family);
                Tri(fl, bl, apex, colorIdx, family);
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name };
                if (Verts.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(Verts);
                mesh.SetNormals(Norms);
                mesh.SetUVs(0, Uvs);
                mesh.SetUVs(1, Uv2);
                mesh.SetTriangles(Tris, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        // Palette indices (0..31): zero bus-teal + bus-amber + hold-yellow + trouble-red
        public const int C_Cream = 0, C_Butter = 1, C_Terracotta = 2, C_Ochre = 3;
        public const int C_Sage = 4, C_DustyBlue = 5, C_Limestone = 6, C_Peach = 7;
        public const int C_BrickRed = 8, C_BrickBrown = 9, C_Ashlar = 10, C_DarkStone = 11;
        public const int C_SlateRoof = 12, C_Charcoal = 13, C_CopperPatina = 14, C_Asphalt = 15;
        public const int C_Paving = 16, C_Meadow = 17, C_HillGrass = 18, C_ForestDark = 19;
        public const int C_CanopyBright = 20, C_HedgeGreen = 21, C_Bark = 22, C_Steel = 23;
        public const int C_GlassSky = 24, C_GlassDeep = 25, C_TowerStone = 26, C_TowerConcrete = 27;
        public const int C_ClayRoof = 28, C_Bronze = 29, C_WarmGlow = 30, C_DarkTimber = 31;

        static readonly Color32[] Palette =
        {
            H(0xF2E7CF), H(0xEED9A4), H(0xC9684B), H(0xD4A152),
            H(0xA3B899), H(0x7D9BB5), H(0xDFD6C5), H(0xE2A98E),
            H(0xA6513E), H(0x7F4A3C), H(0xC9C1B2), H(0x7A7772),
            H(0x4D5868), H(0x2F343D), H(0x5C9188), H(0x4A4E54),
            H(0xAAA498), H(0x69944B), H(0x568041), H(0x3C6635),
            H(0x7CAD52), H(0x5E8444), H(0x6B4E35), H(0x5D6875),
            H(0x88AFC8), H(0x466178), H(0xD8D3C8), H(0xB4B0A8),
            H(0xB55B3D), H(0x9E6340), H(0xF3DC9E), H(0x523B2A),
        };

        static Color32 H(int hex) => new Color32((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex, 255);

        public static Texture2D CreatePaletteTexture()
        {
            var tex = new Texture2D(32, 1, TextureFormat.RGBA32, false)
            {
                name = "Megacity_Palette",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            tex.SetPixels32(Palette);
            tex.Apply();
            return tex;
        }

        public static Material CreateMegacityMaterial(Texture2D palette)
        {
            var shader = Shader.Find("TerribleTransit/Toybox") ?? Shader.Find("Universal Render Pipeline/Lit");
            var m = new Material(shader) { name = "Megacity_Toybox_Mat", enableInstancing = true };
            m.SetTexture("_BaseMap", palette);
            m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Rim")) m.SetFloat("_Rim", 0.22f);
            return m;
        }

        public static Material CreateWaterMaterial()
        {
            var shader = Shader.Find("TerribleTransit/Toybox") ?? Shader.Find("Universal Render Pipeline/Lit");
            var m = new Material(shader) { name = "Megacity_Water_Mat", enableInstancing = true };
            m.SetColor("_BaseColor", new Color(0.29f, 0.53f, 0.67f, 1f));
            if (m.HasProperty("_Family")) m.SetFloat("_Family", 1f);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.28f);
            if (m.HasProperty("_Rim")) m.SetFloat("_Rim", 0.1f);
            return m;
        }

        public static GameObject CommitMesh(string name, MeshBuilder mb, Material mat, Transform parent, bool castShadows = true)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mb.ToMesh(name + "_Mesh");
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }

        // ------------------------------------------------------------ Topography & River

        /// <summary>X coordinate of the canalised city river centreline at world Z.</summary>
        public static float RiverCenterX(float z, Vector3 origin) =>
            origin.x + 178f + Mathf.Sin((z - origin.z) * 0.0075f) * 28f;

        /// <summary>
        /// Continuous 3D terrain elevation over a 2.5 km world centered at origin.
        /// corridorClearanceFn(x, z): returns signed distance in metres outside flat playable corridors (&lt;= 0 means strictly flat at Y=0).
        /// includeShowcaseTerraces: adds flat suburban hillside benches at X=-98 (+4.5m) and X=-132 (+9.5m) in ShowcaseScene.
        /// </summary>
        public static float EvaluateHeight(float x, float z, Vector3 origin, Func<float, float, float> corridorClearanceFn, bool includeShowcaseTerraces = true)
        {
            float lx = x - origin.x, lz = z - origin.z;
            float rx = RiverCenterX(z, origin);
            float riverDist = Mathf.Abs(x - rx);

            // Outer 360-degree rolling forested hills beyond city ring
            float radial = Mathf.Sqrt(lx * lx + lz * lz);
            float rimT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((radial - 560f) / 520f));
            float hillNoise = 0.55f + 0.30f * Mathf.Sin(lx * 0.0062f + lz * 0.0041f)
                            + 0.15f * Mathf.Cos(lx * 0.011f - lz * 0.009f);
            float outerHills = rimT * (48f + 92f * hillNoise);

            // Internal hillside relief (West terraced residential ridge + East trans-river ridge + North-West knolls)
            float westHill = 0f;
            if (includeShowcaseTerraces)
            {
                if (lx < -84f)
                {
                    float t1 = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((-84f - lx) / 10f));
                    float t2 = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((-114f - lx) / 10f));
                    float t3 = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((-148f - lx) / 30f));
                    westHill = t1 * 4.5f + t2 * 5.0f + t3 * (14f + 8f * Mathf.Sin(lz * 0.012f));
                }
            }
            else if (lx < -140f)
            {
                float tw = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((-140f - lx) / 140f));
                westHill = tw * (14f + 6f * Mathf.Sin(lz * 0.009f));
            }

            // East trans-river heights rising cleanly past x = +205 m
            float eastHill = 0f;
            float pastRiver = x - (rx + 30f);
            if (pastRiver > 0f)
            {
                float te = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(pastRiver / 95f));
                eastHill = te * (11f + 9f * Mathf.Cos(lz * 0.008f + 0.5f));
            }

            // North & South gentle metropolitan slopes outside central basin
            float nsRise = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Mathf.Abs(lz) - 210f) / 190f))
                         * (9f + 5f * Mathf.Sin(lx * 0.008f));

            float terrainH = outerHills + westHill + eastHill + nsRise;

            // Canalised river trough: always carved below water level even under bridge spans
            if (riverDist < 26f && (!includeShowcaseTerraces || Mathf.Abs(lz) < 950f))
                return -4.4f;
            float riverCut = 0f;
            if (riverDist < 42f && (!includeShowcaseTerraces || Mathf.Abs(lz) < 950f))
            {
                float rMask = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((riverDist - 26f) / 16f));
                terrainH = Mathf.Lerp(terrainH, -4.2f, rMask * 0.45f);
                riverCut = rMask;
            }

            // Smoothly flatten along drivable corridors
            if (corridorClearanceFn != null)
            {
                float clear = corridorClearanceFn(x, z);
                if (clear <= 0f) return 0f;
                float blend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(clear / 22f));
                if (riverCut > 0.25f && clear > 12f) return terrainH;
                return Mathf.Lerp(0f, terrainH, blend);
            }

            return terrainH;
        }

        /// <summary>Builds the 2,500x2,500 m 3D terrain surface plus canalised river water and quay banks.</summary>
        public static void BuildTerrainAndRiver(Transform parent, Material toyMat, Material waterMat, Vector3 origin,
            Func<float, float, float> corridorClearanceFn, bool includeShowcaseTerraces = true, float spanMeters = 2400f, int grid = 128)
        {
            var mb = new MeshBuilder();
            float half = spanMeters * 0.5f, step = spanMeters / grid;

            var h = new float[grid + 1, grid + 1];
            for (int iz = 0; iz <= grid; iz++)
            {
                float wz = origin.z - half + iz * step;
                for (int ix = 0; ix <= grid; ix++)
                {
                    float wx = origin.x - half + ix * step;
                    h[ix, iz] = EvaluateHeight(wx, wz, origin, corridorClearanceFn, includeShowcaseTerraces);
                }
            }

            for (int iz = 0; iz < grid; iz++)
            {
                float z0 = origin.z - half + iz * step, z1 = z0 + step;
                float zMid = (z0 + z1) * 0.5f;
                for (int ix = 0; ix < grid; ix++)
                {
                    float x0 = origin.x - half + ix * step, x1 = x0 + step;
                    float xMid = (x0 + x1) * 0.5f;
                    float y00 = h[ix, iz], y10 = h[ix + 1, iz], y11 = h[ix + 1, iz + 1], y01 = h[ix, iz + 1];
                    float yAvg = (y00 + y10 + y11 + y01) * 0.25f;
                    float maxDiff = Mathf.Max(Mathf.Abs(y10 - y00), Mathf.Abs(y01 - y00));

                    int col = C_Meadow, fam = 12;
                    float radial = Vector2.Distance(new Vector2(xMid - origin.x, zMid - origin.z), Vector2.zero);
                    float riverDist = Mathf.Abs(xMid - RiverCenterX(zMid, origin));

                    if (riverDist < 26f && yAvg < -0.5f) { col = C_DarkStone; fam = 9; }
                    else if (maxDiff > step * 0.24f) { col = C_Ashlar; fam = 9; }
                    else if (radial < 460f)
                    {
                        // Urban plinths, mid-city asphalt boulevards, and green park zones
                        bool isWestPark = Mathf.Abs(xMid - (origin.x - 31.5f)) < 16f && Mathf.Abs(zMid - origin.z) < 42f;
                        bool isRiverBankPark = riverDist >= 26f && riverDist < 42f;
                        bool isMidBoulevard = radial > 125f && (Mathf.Abs(Mathf.Repeat(xMid - origin.x + 55f, 110f) - 55f) < 10f
                                                             || Mathf.Abs(Mathf.Repeat(zMid - origin.z + 55f, 110f) - 55f) < 10f);
                        if (isWestPark || isRiverBankPark) { col = C_Meadow; fam = 12; }
                        else if (isMidBoulevard) { col = C_Asphalt; fam = 11; }
                        else if (yAvg > 18f) { col = C_HillGrass; fam = 12; }
                        else { col = C_Paving; fam = 10; }
                    }
                    else if (yAvg > 68f) { col = C_ForestDark; fam = 12; }
                    else { col = C_HillGrass; fam = 12; }

                    // Sit slightly below street surfaces (-0.06 m) when height == 0 so road tiles always sit cleanly above
                    float bias = Mathf.Abs(yAvg) < 0.05f ? -0.06f : 0f;
                    mb.QuadAuto(
                        new Vector3(x0, y00 + bias, z0),
                        new Vector3(x0, y01 + bias, z1),
                        new Vector3(x1, y11 + bias, z1),
                        new Vector3(x1, y10 + bias, z0),
                        col, fam);
                }
            }

            CommitMesh("MC_Terrain_3D", mb, toyMat, parent, false);

            // Canalised river water ribbon + ashlar quay retaining embankments
            var wb = new MeshBuilder();
            var qb = new MeshBuilder();
            int rSegs = 90;
            float rMinZ = origin.z - 920f, rMaxZ = origin.z + 920f;
            float rStep = (rMaxZ - rMinZ) / rSegs;
            for (int i = 0; i < rSegs; i++)
            {
                float z0 = rMinZ + i * rStep, z1 = z0 + rStep;
                float cx0 = RiverCenterX(z0, origin), cx1 = RiverCenterX(z1, origin);
                wb.Quad(new Vector3(cx0 - 25f, -1.65f, z0), new Vector3(cx1 - 25f, -1.65f, z1),
                        new Vector3(cx1 + 25f, -1.65f, z1), new Vector3(cx0 + 25f, -1.65f, z0), Vector3.up, C_GlassDeep, 1);

                // West & East quay walls + coping ledge
                qb.QuadAuto(new Vector3(cx0 - 22f, -3.5f, z0), new Vector3(cx0 - 22f, 0.35f, z0),
                            new Vector3(cx1 - 22f, 0.35f, z1), new Vector3(cx1 - 22f, -3.5f, z1), C_Ashlar, 9);
                qb.QuadAuto(new Vector3(cx0 - 23.2f, 0.35f, z0), new Vector3(cx1 - 23.2f, 0.35f, z1),
                            new Vector3(cx1 - 21.8f, 0.35f, z1), new Vector3(cx0 - 21.8f, 0.35f, z0), C_DarkStone, 9);

                qb.QuadAuto(new Vector3(cx1 + 22f, -3.5f, z1), new Vector3(cx1 + 22f, 0.35f, z1),
                            new Vector3(cx0 + 22f, 0.35f, z0), new Vector3(cx0 + 22f, -3.5f, z0), C_Ashlar, 9);
                qb.QuadAuto(new Vector3(cx0 + 21.8f, 0.35f, z0), new Vector3(cx1 + 21.8f, 0.35f, z1),
                            new Vector3(cx1 + 23.2f, 0.35f, z1), new Vector3(cx0 + 23.2f, 0.35f, z0), C_DarkStone, 9);
            }
            CommitMesh("MC_River_Water", wb, waterMat, parent, false);
            CommitMesh("MC_River_Quays", qb, toyMat, parent, false);
        }

        // ------------------------------------------------------------ Bridges, Retaining Walls, Stairs & Railway Viaduct

        /// <summary>Builds terraced hillside retaining walls, stone stairs, 3 arched river bridges, and an elevated 18-arch viaduct.</summary>
        public static void BuildCivicInfrastructure(Transform parent, Material toyMat, Vector3 origin,
            bool buildShowcaseTerraceStairs, float[] bridgeZs, float viaductX, float viaductSpanZ = 420f)
        {
            var mb = new MeshBuilder();

            // 1. Showcase terraced hillside retaining walls & pedestrian stairways (West terraces at X=-83 and X=-114)
            if (buildShowcaseTerraceStairs)
            {
                BuildRetainingTerraceWithStairs(mb, origin.x - 84f, origin.z, 0f, 4.5f, 185f, new[] { -45.5f, 0f, 45.5f });
                BuildRetainingTerraceWithStairs(mb, origin.x - 115f, origin.z, 4.5f, 9.5f, 185f, new[] { -22f, 22f });
            }

            // 2. Arched river bridges connecting downtown/logistics across East River to East Heights
            if (bridgeZs != null)
            {
                foreach (var bz in bridgeZs)
                {
                    float cx = RiverCenterX(bz, origin);
                    // Bridge deck spanning x = cx - 44 .. cx + 44 (88 m bridge)
                    float len = 88f, roadW = 7.4f, sideW = 1.6f;
                    int segs = 12;
                    for (int i = 0; i < segs; i++)
                    {
                        float t0 = (float)i / segs, t1 = (float)(i + 1) / segs;
                        float x0 = cx - len * 0.5f + t0 * len, x1 = cx - len * 0.5f + t1 * len;
                        float y0 = Mathf.Sin(t0 * Mathf.PI) * 1.85f + 0.25f;
                        float y1 = Mathf.Sin(t1 * Mathf.PI) * 1.85f + 0.25f;
                        // Asphalt roadway
                        mb.QuadAuto(new Vector3(x0, y0, bz - roadW * 0.5f), new Vector3(x0, y0, bz + roadW * 0.5f),
                                    new Vector3(x1, y1, bz + roadW * 0.5f), new Vector3(x1, y1, bz - roadW * 0.5f), C_Asphalt, 11);
                        // Sidewalks + stone parapet curbs
                        foreach (int side in new[] { -1, 1 })
                        {
                            float sz0 = side < 0 ? bz - roadW * 0.5f - sideW : bz + roadW * 0.5f;
                            float sz1 = side < 0 ? bz - roadW * 0.5f : bz + roadW * 0.5f + sideW;
                            mb.QuadAuto(new Vector3(x0, y0 + 0.15f, sz0), new Vector3(x0, y0 + 0.15f, sz1),
                                        new Vector3(x1, y1 + 0.15f, sz1), new Vector3(x1, y1 + 0.15f, sz0), C_Paving, 10);
                            float pz = side < 0 ? sz0 - 0.15f : sz1 + 0.15f;
                            mb.QuadAuto(new Vector3(x0, y0 + 0.15f, pz), new Vector3(x0, y0 + 1.1f, pz),
                                        new Vector3(x1, y1 + 1.1f, pz), new Vector3(x1, y1 + 0.15f, pz), C_Ashlar, 9);
                            mb.QuadAuto(new Vector3(x1, y1 + 0.15f, pz), new Vector3(x1, y1 + 1.1f, pz),
                                        new Vector3(x0, y0 + 1.1f, pz), new Vector3(x0, y0 + 0.15f, pz), C_Ashlar, 9);
                        }
                    }
                    // Piers anchored into riverbed (-5 m) + arch ribs
                    foreach (float px in new[] { cx - 32f, cx - 12f, cx + 12f, cx + 32f })
                        mb.Box(new Vector3(px, -1.8f, bz), new Vector3(2.8f, 7.6f, roadW + sideW * 2.2f), 0f, C_Ashlar, 9);
                    foreach (float px in new[] { cx - 22f, cx, cx + 22f })
                        mb.Box(new Vector3(px, 1.35f, bz), new Vector3(17f, 0.9f, roadW + sideW * 2f), 0f, C_Steel, 5);
                }
            }

            // 3. Elevated Multi-Arch Stone Railway Viaduct (11.5 m tall along X = viaductX; 27.5 m spans clear +/-45.5 & +/-100.5 boulevards)
            float pierSpacing = 27.5f;
            int halfSpans = Math.Max(4, Mathf.RoundToInt(viaductSpanZ * 0.5f / pierSpacing));
            int spans = halfSpans * 2;
            float zStart = origin.z - halfSpans * pierSpacing;
            float deckY = origin.y + 11.5f;
            // Continuous viaduct deck & parapets & steel rails
            float totalVLen = spans * pierSpacing;
            float zMidV = origin.z;
            mb.Box(new Vector3(viaductX, deckY - 0.65f, zMidV), new Vector3(8.2f, 1.3f, totalVLen), 0f, C_Ashlar, 9);
            mb.Box(new Vector3(viaductX - 3.9f, deckY + 0.45f, zMidV), new Vector3(0.55f, 1.1f, totalVLen), 0f, C_DarkStone, 9);
            mb.Box(new Vector3(viaductX + 3.9f, deckY + 0.45f, zMidV), new Vector3(0.55f, 1.1f, totalVLen), 0f, C_DarkStone, 9);
            // Twin railway tracks
            foreach (float tx in new[] { -1.8f, 1.8f })
            {
                mb.Box(new Vector3(viaductX + tx - 0.65f, deckY + 0.08f, zMidV), new Vector3(0.14f, 0.16f, totalVLen), 0f, C_Steel, 5);
                mb.Box(new Vector3(viaductX + tx + 0.65f, deckY + 0.08f, zMidV), new Vector3(0.14f, 0.16f, totalVLen), 0f, C_Steel, 5);
            }
            // Piers + masonry arch haunches
            for (int i = 0; i <= spans; i++)
            {
                float pz = zStart + i * pierSpacing;
                mb.Box(new Vector3(viaductX, origin.y + 3.2f, pz), new Vector3(8.5f, 14.5f, 3.6f), 0f, C_Ashlar, 9);
                mb.Box(new Vector3(viaductX, origin.y + 10.2f, pz), new Vector3(9.0f, 0.7f, 4.2f), 0f, C_DarkStone, 9);
                if (i < spans)
                {
                    float az = pz + pierSpacing * 0.5f;
                    mb.Box(new Vector3(viaductX, deckY - 1.7f, az - 7.0f), new Vector3(7.6f, 1.6f, 7.6f), 0f, C_BrickRed, 8);
                    mb.Box(new Vector3(viaductX, deckY - 1.7f, az + 7.0f), new Vector3(7.6f, 1.6f, 7.6f), 0f, C_BrickRed, 8);
                }
            }

            CommitMesh("MC_Bridges_Viaduct_Stairs", mb, toyMat, parent, false);
        }

        static void BuildRetainingTerraceWithStairs(MeshBuilder mb, float xWall, float zCenter, float lowY, float highY, float lenZ, float[] stairZs)
        {
            float wallH = highY - lowY + 1.4f;
            mb.Box(new Vector3(xWall, (lowY + highY) * 0.5f - 0.3f, zCenter), new Vector3(1.4f, wallH, lenZ), 0f, C_Ashlar, 9);
            mb.Box(new Vector3(xWall, highY + 0.25f, zCenter), new Vector3(1.7f, 0.35f, lenZ), 0f, C_DarkStone, 9);

            // Stairflights stepping up (-X goes uphill)
            int steps = 14;
            float stairRun = 8.4f;
            foreach (float sz in stairZs)
            {
                for (int s = 0; s < steps; s++)
                {
                    float t = (float)s / steps;
                    float sx = xWall + 4.2f - t * stairRun;
                    float sy = Mathf.Lerp(lowY, highY, t + 0.04f);
                    mb.Box(new Vector3(sx, sy * 0.5f, sz), new Vector3(stairRun / steps + 0.08f, sy, 3.8f), 0f, C_Paving, 10);
                }
                mb.Box(new Vector3(xWall, (lowY + highY) * 0.5f + 0.45f, sz - 2.0f), new Vector3(stairRun + 0.5f, 0.9f, 0.35f), 0f, C_DarkStone, 9);
                mb.Box(new Vector3(xWall, (lowY + highY) * 0.5f + 0.45f, sz + 2.0f), new Vector3(stairRun + 0.5f, 0.9f, 0.35f), 0f, C_DarkStone, 9);
            }
        }

        // ------------------------------------------------------------ Layer B Mid-City & Layer C Metropolitan Skyline

        static readonly int[] HistoricWalls = { C_Cream, C_Butter, C_Terracotta, C_Ochre, C_Sage, C_BrickRed, C_Peach, C_Limestone };
        static readonly int[] ModernWalls = { C_Limestone, C_TowerStone, C_TowerConcrete, C_DustyBlue, C_GlassSky, C_GlassDeep };
        static readonly int[] RoofColors = { C_SlateRoof, C_ClayRoof, C_Charcoal, C_CopperPatina };

        /// <summary>
        /// Generates ~380 mid-distance stylized buildings (125 m - 390 m) in 4 quadrant meshes, plus ~280 far
        /// metropolitan skyscrapers & landmark towers (260 m - 720 m) and ~1,800 forested boundary trees.
        /// Every building extends a deep ashlar plinth below minimum ground height so zero buildings ever float.
        /// </summary>
        public static void BuildSurroundingMegacity(Transform parent, Material toyMat, Vector3 origin,
            Func<float, float, float> heightAt, Func<float, float, bool> excludedZone)
        {
            var mid = new[] { new MeshBuilder(), new MeshBuilder(), new MeshBuilder(), new MeshBuilder() };
            var sky = new[] { new MeshBuilder(), new MeshBuilder(), new MeshBuilder(), new MeshBuilder() };
            var forest = new MeshBuilder();
            var rng = new System.Random(20261213);

            int QuadIdx(float dx, float dz) => (dx >= 0 ? 1 : 0) + (dz >= 0 ? 2 : 0);

            // 1. Mid-Distance Continuous Urban Neighbourhoods (radii ~115..410 m around core)
            float spacing = 22f;
            for (float gx = -400f; gx <= 400f; gx += spacing)
            {
                for (float gz = -400f; gz <= 400f; gz += spacing)
                {
                    float wx = origin.x + gx + (float)(rng.NextDouble() - 0.5) * 4.5f;
                    float wz = origin.z + gz + (float)(rng.NextDouble() - 0.5) * 4.5f;
                    if (excludedZone != null && excludedZone(wx, wz)) continue;
                    float riverDist = Mathf.Abs(wx - RiverCenterX(wz, origin));
                    if (riverDist < 34f) continue;

                    // Leave clean boulevard avenues through the mid-city every 110 m so streets look coherent
                    if (Mathf.Abs(Mathf.Repeat(gx + 55f, 110f) - 55f) < 9f) continue;
                    if (Mathf.Abs(Mathf.Repeat(gz + 55f, 110f) - 55f) < 9f) continue;

                    float h0 = SampleMinHeight(wx, wz, 8f, heightAt);
                    float hMax = SampleMaxHeight(wx, wz, 8f, heightAt);
                    float yaw = rng.Next(4) * 90f;
                    float w = 8.5f + (float)rng.NextDouble() * 6.5f;
                    float d = 7.5f + (float)rng.NextDouble() * 5.5f;
                    bool isNorth = gz > 80f, isSouthEast = gx > 40f && gz < -40f, isWest = gx < -90f;

                    float bHeight = isNorth ? 14f + (float)rng.NextDouble() * 20f
                                  : isSouthEast ? 7f + (float)rng.NextDouble() * 8f
                                  : isWest ? 6.5f + (float)rng.NextDouble() * 9.5f
                                  : 9f + (float)rng.NextDouble() * 14f;

                    int wallCol = isNorth ? ModernWalls[rng.Next(ModernWalls.Length)]
                                : isSouthEast ? (rng.Next(2) == 0 ? C_BrickRed : C_TowerConcrete)
                                : HistoricWalls[rng.Next(HistoricWalls.Length)];
                    int roofCol = RoofColors[rng.Next(RoofColors.Length)];

                    var mb = mid[QuadIdx(gx, gz)];
                    AddDetailedBuilding(mb, wx, wz, h0, hMax, w, d, bHeight, yaw, wallCol, roofCol, isNorth, isSouthEast, rng);
                }
            }

            // 2. Distant Metropolitan High-Rise Skyline + Landmarks (radii ~260..710 m in all 360 deg)
            // High-rise Downtown North/NE cluster + secondary West-North, East Trans-River, and South hubs
            for (int i = 0; i < 320; i++)
            {
                double ang = (i / 320.0) * Math.PI * 2.0 + (rng.NextDouble() - 0.5) * 0.04;
                float r = 275f + (float)rng.NextDouble() * 410f;
                float gx = Mathf.Cos((float)ang) * r;
                float gz = Mathf.Sin((float)ang) * r;
                float wx = origin.x + gx, wz = origin.z + gz;
                if (excludedZone != null && excludedZone(wx, wz)) continue;
                float riverDist = Mathf.Abs(wx - RiverCenterX(wz, origin));
                if (riverDist < 36f) continue;

                float h0 = SampleMinHeight(wx, wz, 14f, heightAt);
                float hMax = SampleMaxHeight(wx, wz, 14f, heightAt);

                // Dramatic skyscraper clusters to the North & North-East, plus varied metropolitan towers around 360 deg
                bool metroHub = gz > 140f || (gx > 205f && Mathf.Abs(gz) < 280f) || (gx < -240f && gz > -120f);
                float towerH = metroHub
                    ? 36f + (float)rng.NextDouble() * 64f
                    : 20f + (float)rng.NextDouble() * 36f;
                float tw = 16f + (float)rng.NextDouble() * 16f;
                float td = 16f + (float)rng.NextDouble() * 14f;
                float yaw = rng.Next(4) * 90f;
                var mb = sky[QuadIdx(gx, gz)];
                AddSkyscraperTower(mb, wx, wz, h0, hMax, tw, td, towerH, yaw, rng);
            }

            // Signature Metropolitan Landmarks on the skyline (visible in aerial, chase, and skyline vistas)
            AddCathedralLandmark(sky[2], origin.x - 135f, origin.z + 295f, heightAt);
            AddObservationNeedle(sky[3], origin.x + 290f, origin.z + 360f, heightAt);
            AddSkyscraperClusterHero(sky[3], origin.x + 250f, origin.z + 240f, heightAt, rng);
            AddSkyscraperClusterHero(sky[2], origin.x - 30f, origin.z + 390f, heightAt, rng);
            AddPortCranesAndSilos(sky[1], origin.x + 225f, origin.z - 170f, heightAt);

            // 3. Natural Wooded Hills Perimeter & Ridge Forests (radii ~580..1,160 m + hillside groves)
            for (int i = 0; i < 950; i++)
            {
                double ang = rng.NextDouble() * Math.PI * 2.0;
                float r = (i < 750) ? 590f + (float)rng.NextDouble() * 540f : 145f + (float)rng.NextDouble() * 140f;
                float wx = origin.x + Mathf.Cos((float)ang) * r;
                float wz = origin.z + Mathf.Sin((float)ang) * r;
                if (r < 320f && wx > origin.x - 95f && Mathf.Abs(wx - RiverCenterX(wz, origin)) > 40f) continue;
                if (excludedZone != null && excludedZone(wx, wz)) continue;
                if (Mathf.Abs(wx - RiverCenterX(wz, origin)) < 29f) continue;

                float groundY = heightAt(wx, wz);
                if (groundY < -0.5f) continue;
                float scale = (r > 580f ? 2.2f : 1.0f) * (0.85f + (float)rng.NextDouble() * 0.55f);
                AddStylizedTree(forest, wx, groundY - 0.3f, wz, scale, i % 3);
            }

            for (int q = 0; q < 4; q++)
            {
                CommitMesh($"MC_MidCity_Q{q}", mid[q], toyMat, parent, false);
                CommitMesh($"MC_Skyline_Q{q}", sky[q], toyMat, parent, false);
            }
            CommitMesh("MC_Hillside_Forest", forest, toyMat, parent, false);
        }

        static float SampleMinHeight(float x, float z, float r, Func<float, float, float> heightAt) =>
            Mathf.Min(Mathf.Min(heightAt(x - r, z - r), heightAt(x + r, z - r)),
                      Mathf.Min(heightAt(x - r, z + r), heightAt(x + r, z + r)));

        static float SampleMaxHeight(float x, float z, float r, Func<float, float, float> heightAt) =>
            Mathf.Max(Mathf.Max(heightAt(x - r, z - r), heightAt(x + r, z - r)),
                      Mathf.Max(heightAt(x - r, z + r), heightAt(x + r, z + r)));

        static void AddDetailedBuilding(MeshBuilder mb, float x, float z, float hMin, float hMax,
            float w, float d, float h, float yaw, int wallCol, int roofCol, bool modern, bool industrial, System.Random rng)
        {
            float baseFloor = hMin - 4.0f;
            float plinthTop = hMax + 0.6f;
            float plinthH = plinthTop - baseFloor;
            // Solid ashlar stone foundation plinth anchored into hillside
            mb.Box(new Vector3(x, baseFloor + plinthH * 0.5f, z), new Vector3(w + 0.5f, plinthH, d + 0.5f), yaw, C_DarkStone, 9);
            // Main facade block (brick or plaster)
            int bodyFam = wallCol == C_BrickRed || wallCol == C_BrickBrown ? 8 : 2;
            mb.Box(new Vector3(x, plinthTop + h * 0.5f, z), new Vector3(w, h, d), yaw, wallCol, bodyFam);
            // Stylized exterior window band ribbons (1 mesh sleeve, zero interior overdraw)
            int floors = Mathf.Clamp(Mathf.FloorToInt(h / 3.8f), 2, 4);
            int winCol = modern ? C_GlassSky : C_GlassDeep;
            float hw = w * 0.5f + 0.05f, hd = d * 0.5f + 0.05f;
            float wy0 = plinthTop + 1.6f, wyStep = (h - 2.4f) / Mathf.Max(1, floors);
            Quaternion rYaw = Mathf.Abs(yaw) < 0.01f ? Quaternion.identity : Quaternion.Euler(0f, yaw, 0f);
            Vector3 Orig = new Vector3(x, 0f, z);
            for (int f = 0; f < floors; f++)
            {
                float wy = wy0 + f * wyStep, y0 = wy - 0.55f, y1 = wy + 0.55f;
                Vector3 W(float lx, float ly, float lz) => Orig + rYaw * new Vector3(lx, ly, lz);
                mb.QuadAuto(W(-hw * 0.72f, y0, -hd), W(-hw * 0.72f, y1, -hd), W(hw * 0.72f, y1, -hd), W(hw * 0.72f, y0, -hd), winCol, 15);
                mb.QuadAuto(W(hw * 0.72f, y0, hd), W(hw * 0.72f, y1, hd), W(-hw * 0.72f, y1, hd), W(-hw * 0.72f, y0, hd), winCol, 15);
                mb.QuadAuto(W(-hw, y0, hd * 0.72f), W(-hw, y1, hd * 0.72f), W(-hw, y1, -hd * 0.72f), W(-hw, y0, -hd * 0.72f), winCol, 15);
                mb.QuadAuto(W(hw, y0, -hd * 0.72f), W(hw, y1, -hd * 0.72f), W(hw, y1, hd * 0.72f), W(hw, y0, hd * 0.72f), winCol, 15);
            }
            float roofBase = plinthTop + h;
            if (industrial)
            {
                mb.Box(new Vector3(x, roofBase + 0.6f, z), new Vector3(w + 0.3f, 1.2f, d + 0.3f), yaw, C_Charcoal, 4);
                mb.Box(new Vector3(x + 2.2f, roofBase + 4.0f, z - 1.5f), new Vector3(1.1f, 6.5f, 1.1f), 0f, C_BrickRed, 8);
            }
            else if (modern)
            {
                mb.Box(new Vector3(x, roofBase + 0.45f, z), new Vector3(w + 0.4f, 0.9f, d + 0.4f), yaw, C_TowerConcrete, 10);
                mb.Box(new Vector3(x, roofBase + 1.8f, z), new Vector3(w * 0.45f, 1.8f, d * 0.45f), yaw, C_SlateRoof, 4);
            }
            else if (rng.Next(2) == 0)
            {
                mb.GableRoof(new Vector3(x, roofBase, z), w + 0.5f, d + 0.5f, 2.8f, yaw, roofCol, wallCol, 4, bodyFam);
                mb.Box(new Vector3(x + 1.5f, roofBase + 2.1f, z), new Vector3(0.9f, 2.4f, 0.9f), 0f, C_BrickRed, 8);
            }
            else
            {
                mb.HippedRoof(new Vector3(x, roofBase, z), w + 0.5f, d + 0.5f, 2.6f, yaw, roofCol, 4);
            }
        }

        static void AddSkyscraperTower(MeshBuilder mb, float x, float z, float hMin, float hMax,
            float w, float d, float h, float yaw, System.Random rng)
        {
            float baseFloor = hMin - 6.0f;
            float topPodium = hMax + 5.5f;
            int col = ModernWalls[rng.Next(ModernWalls.Length)];
            int accent = rng.Next(2) == 0 ? C_GlassDeep : C_GlassSky;
            // Podium grounded deep into hillside
            mb.Box(new Vector3(x, (baseFloor + topPodium) * 0.5f, z), new Vector3(w + 3f, topPodium - baseFloor, d + 3f), yaw, C_TowerConcrete, 10);
            // Tier 1 & Setback Tier 2 shafts (single crisp curtain-wall sleeves, no internal overlaps)
            float h1 = h * 0.65f;
            mb.Box(new Vector3(x, topPodium + h1 * 0.5f, z), new Vector3(w, h1, d), yaw, accent, 15);
            float t2Base = topPodium + h1;
            float h2 = h * 0.35f;
            mb.Box(new Vector3(x, t2Base + h2 * 0.5f, z), new Vector3(w * 0.74f, h2, d * 0.74f), yaw, col, 2);
            // Crown / spire
            float crownY = t2Base + h2;
            mb.Box(new Vector3(x, crownY + 1.2f, z), new Vector3(w * 0.45f, 2.4f, d * 0.45f), yaw, C_SlateRoof, 4);
            if (h > 62f)
                mb.Box(new Vector3(x, crownY + 8.5f, z), new Vector3(0.9f, 13f, 0.9f), yaw, C_Steel, 5);
        }

        static void AddCathedralLandmark(MeshBuilder mb, float x, float z, Func<float, float, float> heightAt)
        {
            float y = SampleMinHeight(x, z, 20f, heightAt) - 2f;
            mb.Box(new Vector3(x, y + 12f, z), new Vector3(24f, 24f, 44f), 0f, C_Limestone, 9);
            mb.GableRoof(new Vector3(x, y + 24f, z), 25f, 45f, 7f, 0f, C_CopperPatina, C_Limestone, 4, 9);
            foreach (float sx in new[] { -9f, 9f })
            {
                mb.Box(new Vector3(x + sx, y + 23f, z - 18f), new Vector3(8.5f, 46f, 8.5f), 0f, C_Ashlar, 9);
                mb.Pyramid(new Vector3(x + sx, y + 46f, z - 18f), 8.8f, 8.8f, 16f, 0f, C_CopperPatina, 4);
            }
        }

        static void AddObservationNeedle(MeshBuilder mb, float x, float z, Func<float, float, float> heightAt)
        {
            float y = heightAt(x, z) - 2f;
            mb.Box(new Vector3(x, y + 5f, z), new Vector3(14f, 12f, 14f), 0f, C_TowerStone, 9);
            mb.Box(new Vector3(x, y + 50f, z), new Vector3(5.2f, 84f, 5.2f), 0f, C_TowerConcrete, 10);
            mb.Box(new Vector3(x, y + 76f, z), new Vector3(18f, 6.5f, 18f), 0f, C_GlassSky, 15);
            mb.Box(new Vector3(x, y + 102f, z), new Vector3(1.2f, 26f, 1.2f), 0f, C_Steel, 5);
        }

        static void AddSkyscraperClusterHero(MeshBuilder mb, float x, float z, Func<float, float, float> heightAt, System.Random rng)
        {
            AddSkyscraperTower(mb, x, z, heightAt(x, z) - 2f, heightAt(x, z), 26f, 24f, 92f, 0f, rng);
            AddSkyscraperTower(mb, x + 34f, z + 18f, heightAt(x + 34f, z + 18f) - 2f, heightAt(x + 34f, z + 18f), 22f, 22f, 78f, 0f, rng);
            AddSkyscraperTower(mb, x - 32f, z + 24f, heightAt(x - 32f, z + 24f) - 2f, heightAt(x - 32f, z + 24f), 24f, 20f, 84f, 0f, rng);
        }

        static void AddPortCranesAndSilos(MeshBuilder mb, float x, float z, Func<float, float, float> heightAt)
        {
            float y = heightAt(x, z) - 2f;
            for (int i = 0; i < 4; i++)
                mb.Box(new Vector3(x + (i % 2) * 14f, y + 12f, z + (i / 2) * 14f), new Vector3(10f, 24f, 10f), 0f, C_TowerStone, 10);
            for (int c = 0; c < 2; c++)
            {
                float cz = z - 28f - c * 32f;
                mb.Box(new Vector3(x - 6f, y + 14f, cz), new Vector3(2.2f, 28f, 2.2f), 0f, C_Bronze, 5);
                mb.Box(new Vector3(x - 16f, y + 27f, cz), new Vector3(28f, 2.0f, 2.0f), 0f, C_Bronze, 5);
            }
        }

        static void AddStylizedTree(MeshBuilder mb, float x, float y, float z, float scale, int kind)
        {
            float th = 2.6f * scale;
            mb.Box(new Vector3(x, y + th * 0.5f, z), new Vector3(0.55f * scale, th, 0.55f * scale), 0f, C_Bark, 7);
            int col = kind == 0 ? C_CanopyBright : kind == 1 ? C_Meadow : C_ForestDark;
            if (kind == 2)
            {
                mb.Pyramid(new Vector3(x, y + th * 0.8f, z), 3.4f * scale, 3.4f * scale, 4.2f * scale, 0f, C_ForestDark, 12);
                mb.Pyramid(new Vector3(x, y + th * 0.8f + 2.2f * scale, z), 2.5f * scale, 2.5f * scale, 3.4f * scale, 0f, C_HillGrass, 12);
            }
            else
            {
                mb.Box(new Vector3(x, y + th + 1.3f * scale, z), new Vector3(3.2f * scale, 2.6f * scale, 3.2f * scale), 0f, col, 12);
                mb.Box(new Vector3(x + 0.5f * scale, y + th + 2.2f * scale, z - 0.3f * scale), new Vector3(2.1f * scale, 1.8f * scale, 2.1f * scale), 0f, C_CanopyBright, 12);
            }
        }
    }
}
