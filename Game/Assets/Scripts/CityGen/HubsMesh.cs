using System;
using System.Collections.Generic;

namespace TerribleTransit.CityGen
{
    // Meshes of the Hubs zones. Level 0 is close up, 1 in the middle distance, 2 far off: detail drops, masses stay put.
    public static partial class Hubs
    {
        /// <summary>The flat surfaces of all hub zones, built once.</summary>
        public static void Ground(MeshData ground, CityPlan city)
        {
            ground.ResetFrame();
            foreach (var f in Lay(city).Flats)
            {
                var centre = Poly.Centroid(f.Outline);
                for (int i = 0; i < f.Outline.Count; i++)
                    Up(ground, centre, f.Outline[i], f.Outline[(i + 1) % f.Outline.Count], f.Y, f.Color, f.Surface);
            }
        }

        static void Up(MeshData m, P2 a, P2 b, P2 c, float y, int color, int surface)
        {
            double turn = (b.Z - a.Z) * (c.X - a.X) - (b.X - a.X) * (c.Z - a.Z);
            if (Math.Abs(turn) < 1e-6) return;
            P3 pa = new P3((float)a.X, y, (float)a.Z), pb = new P3((float)b.X, y, (float)b.Z), pc = new P3((float)c.X, y, (float)c.Z);
            if (turn > 0) m.Tri(pa, pb, pc, color, surface);
            else m.Tri(pa, pc, pb, color, surface);
        }

        public static void Build(MeshData m, SiteItem item, int lod)
        {
            var random = new CityRandom((int)(item.Variant & 0x7FFFFFFF), CityStream.Detail, (ulong)item.Kind);
            if (item.Kind == Grove) { BuildGrove(m, item, lod, ref random); return; }
            m.SetFrame(item.At, item.Yaw, item.Y);
            float w = (float)item.W, d = (float)item.D, h = (float)item.H;
            switch (item.Kind)
            {
                case Store: BuildStore(m, w, d, h, item.Color, lod, ref random); break;
                case Office: BuildOffice(m, w, d, h, item.Color, lod); break;
                case CarRow:
                    if (lod == 2) break;
                    for (float x = -w * 0.5f + 1.35f; x < w * 0.5f; x += (float)CarPitch)
                    {
                        if (!random.Chance(0.55)) continue;
                        Car(m, x, 0f, random.Pick(CarPaint), lod);
                    }
                    break;
                case PylonSign:
                    m.Box(-1.4f, 0f, 0f, 0.35f, h, 0.35f, Palette.Steel, Surface.Metal);
                    m.Box(1.4f, 0f, 0f, 0.35f, h, 0.35f, Palette.Steel, Surface.Metal);
                    for (int i = 0; i < 3; i++) m.Box(0f, h - 2.2f - i * 2.1f, 0f, w, 1.8f, d * 0.5f, i == 0 ? item.Color : StoreWalls[(i * 2 + 1) % StoreWalls.Length], Surface.Plastic);
                    break;
                case TrolleyBay:
                    if (lod == 2) break;
                    foreach (float x in new[] { -w * 0.5f, w * 0.5f }) m.Box(x, 0f, 0f, 0.1f, h, d, Palette.Steel, Surface.Metal);
                    m.Box(0f, h, 0f, w + 0.3f, 0.12f, d + 0.3f, Palette.GlassSky, Surface.Plastic);
                    for (float z = -1.6f; z < 2f; z += 0.8f) m.Box(0f, 0.35f, z, 1f, 0.6f, 0.55f, Palette.Steel, Surface.Metal);
                    break;
                case Bus: BuildBus(m, item.Color, lod); break;
                case Platform:
                    m.Box(0f, 0f, 0f, w, 0.24f, d, Palette.Paving, Surface.Concrete);
                    for (float x = -w * 0.5f + 1f; x <= w * 0.5f - 0.9f; x += (w - 2f) / 4f) m.Box(x, 0.24f, 0f, 0.16f, h - 0.24f, 0.16f, Palette.Steel, Surface.Metal);
                    m.Box(0f, h, 0f, w, 0.25f, d + 0.6f, item.Color, Surface.Metal);
                    if (lod == 0)
                        for (float x = -w * 0.5f + 4f; x < w * 0.5f - 3f; x += 7f)
                        {
                            m.Box(x, 0.7f, 0f, 2.2f, 0.1f, 0.5f, Palette.DarkTimber, Surface.Wood);
                            m.Box(x + 1.8f, 0.24f, 0f, 0.1f, 2.3f, 0.7f, Palette.Butter, Surface.Plastic);
                        }
                    break;
                case Terminal: BuildTerminal(m, w, d, h, item.Color, lod); break;
                case DepotShed: BuildDepotShed(m, w, d, h, item.Color, lod); break;
                case FuelCanopy:
                    foreach (float x in new[] { -w * 0.35f, w * 0.35f }) m.Box(x, 0f, 0f, 0.4f, h, 0.4f, Palette.Steel, Surface.Metal);
                    m.Box(0f, h, 0f, w, 0.7f, d, item.Color, Surface.Plastic);
                    if (lod < 2) foreach (float x in new[] { -w * 0.2f, w * 0.2f }) m.Box(x, 0f, 0f, 0.6f, 1.7f, 1.2f, Palette.BrickRed, Surface.Metal);
                    break;
                case Fence:
                    if (lod == 2) break;
                    m.Box(0f, h - 0.25f, 0f, w, 0.1f, 0.08f, Palette.Charcoal, Surface.Metal);
                    m.Box(0f, 0.5f, 0f, w, 0.1f, 0.08f, Palette.Charcoal, Surface.Metal);
                    for (float x = -w * 0.5f; x <= w * 0.5f; x += lod == 0 ? 1.5f : 6f) m.Box(x, 0f, 0f, 0.1f, h, 0.1f, Palette.Charcoal, Surface.Metal);
                    break;
                case Boulders:
                    for (int i = 0; i < 3; i++)
                    {
                        m.SetFrame(item.At + new P2(random.Range(-2, 2), random.Range(-2, 2)), random.Range(0, 360), item.Y);
                        ForestMesh.Boulder(m, (float)random.Range(0.5, 1.4), (float)random.Range(0.6, 1.6), random.Next(), Palette.Ashlar, lod == 0 ? 7 : 5);
                    }
                    break;
                case LogPile: if (lod < 2) ForestMesh.LogPile(m, w); break;
                case Stand: if (lod < 2) ForestMesh.HuntingStand(m); break;
                case LampPost:
                    if (lod == 2) break;
                    m.Box(0f, 0f, 0f, 0.18f, h, 0.18f, Palette.Charcoal, Surface.Metal);
                    m.Box(0f, h, 0f, 0.7f, 0.25f, 0.7f, Palette.WarmGlow, Surface.Lamp);
                    break;
                default: BuildRural(m, item, lod, ref random); break;
            }
            m.ResetFrame();
        }

        static void BuildGrove(MeshData m, SiteItem item, int lod, ref CityRandom random)
        {
            var lead = (TreeSpecies)item.Color;
            for (int i = 0; i < item.Points.Length; i++)
            {
                var species = random.Chance(0.85) ? lead : random.Chance(0.5) ? TreeSpecies.Birch : TreeSpecies.Bush;
                float height = species == TreeSpecies.Bush ? (float)random.Range(1.2, 2.4) : (float)(item.H * random.Range(0.55, 1.0));
                int tone = random.Int(0, 29);
                float phase = (float)random.Value();
                // Far off every second tree is enough to keep the canopy closed.
                if (lod == 2 && (i & 1) == 1) continue;
                m.SetFrame(item.Points[i], phase * 360f, item.Y);
                if (lod == 0) ForestMesh.Tree(m, species, height, tone, phase);
                else ForestMesh.Far(m, species, lod == 2 ? height * 1.1f : height, tone, phase);
            }
            m.ResetFrame();
        }

        static void Car(MeshData m, float x, float z, int paint, int lod)
        {
            m.Box(x, 0.3f, z, 1.8f, 0.65f, 4.1f, paint, Surface.PaintVehicle);
            m.Box(x, 0.95f, z + 0.25f, 1.65f, 0.55f, 2.2f, Palette.GlassDeep, Surface.Plastic, false);
            m.Box(x, 1.5f, z + 0.3f, 1.55f, 0.08f, 1.8f, paint, Surface.PaintVehicle);
            if (lod != 0) return;
            foreach (float sx in new[] { -0.82f, 0.82f })
                foreach (float sz in new[] { -1.35f, 1.35f })
                    m.Box(x + sx, 0f, z + sz, 0.24f, 0.6f, 0.65f, Palette.Charcoal, Surface.Rubber);
        }

        static void BuildBus(MeshData m, int paint, int lod)
        {
            float w = (float)BusWidth, l = (float)BusLength;
            m.Box(0f, 0.45f, 0f, w, 1.05f, l, paint, Surface.PaintVehicle, false);
            m.Box(0f, 1.5f, 0f, w - 0.06f, 1.15f, l - 0.1f, Palette.GlassDeep, Surface.Plastic, false);
            m.Box(0f, 2.65f, 0f, w, 0.45f, l, Palette.Cream, Surface.PaintVehicle);
            if (lod == 2) return;
            for (float z = -l * 0.5f + 0.1f; z <= l * 0.5f; z += 2.36f) m.Box(0f, 1.5f, z, w, 1.15f, 0.14f, paint, Surface.PaintVehicle, false);
            foreach (float sx in new[] { -w * 0.5f + 0.15f, w * 0.5f - 0.15f })
                foreach (float sz in new[] { -l * 0.32f, l * 0.3f })
                    m.Box(sx, 0f, sz, 0.34f, 0.95f, 0.95f, Palette.Charcoal, Surface.Rubber);
        }

        static void BuildStore(MeshData m, float w, float d, float h, int wall, int lod, ref CityRandom random)
        {
            m.Box(0f, 0f, 0f, w, h, d, wall, Surface.PaintArch);
            if (lod == 2) return;
            m.Box(0f, h, 0f, w - 1.2f, 0.25f, d - 1.2f, Palette.SlateRoof, Surface.Matte);
            var front = MeshData.Wall(0, 0f, 0f, w, d);
            // Glazed entrance, a canopy over it and a sign band above.
            float door = Math.Min(w * 0.6f, 24f), left = (w - door) * 0.5f;
            m.Panel(front, left, 0.1f, left + door, Math.Min(3.4f, h - 1.2f), Palette.GlassSky, Surface.Plastic);
            int accent = StoreWalls[random.Int(0, StoreWalls.Length - 1)];
            if (accent == wall) accent = Palette.BrickRed;
            m.Box(0f, Math.Min(3.5f, h - 1.1f), -d * 0.5f - 1.2f, door + 2f, 0.3f, 2.4f, accent, Surface.Metal);
            if (h > 6f) m.Panel(front, w * 0.18f, h - 2.6f, w * 0.82f, h - 0.7f, accent, Surface.Plastic, 0.08f);
            if (lod != 0) return;
            for (float u = left; u <= left + door + 0.01f; u += 3f) m.Panel(front, u - 0.07f, 0.1f, u + 0.07f, Math.Min(3.4f, h - 1.2f), Palette.Charcoal, Surface.Metal, 0.07f);
            for (int i = 0; i < 5; i++) m.Box((float)random.Range(-w * 0.35, w * 0.35), h + 0.25f, (float)random.Range(-d * 0.3, d * 0.3), 2.2f, 1f, 1.6f, Palette.Steel, Surface.Metal);
        }

        static void BuildOffice(MeshData m, float w, float d, float h, int wall, int lod)
        {
            m.Box(0f, 0f, 0f, w, h, d, wall, Surface.PaintArch);
            if (lod == 2) return;
            m.Box(0f, h, 0f, w * 0.45f, 1.4f, d * 0.45f, Palette.TowerConcrete, Surface.Concrete);
            for (int side = 0; side < 4; side++)
            {
                var f = MeshData.Wall(side, 0f, 0f, w, d);
                for (float y = 1.1f; y + 1.9f < h; y += 3.6f)
                {
                    m.Panel(f, 0.8f, y, f.Length - 0.8f, y + 1.9f, Palette.GlassDeep, Surface.Plastic);
                    if (lod == 0) for (float u = 3.6f; u < f.Length - 1f; u += 2.8f) m.Panel(f, u - 0.06f, y, u + 0.06f, y + 1.9f, wall, Surface.PaintArch, 0.07f);
                }
            }
            m.Panel(MeshData.Wall(0, 0f, 0f, w, d), w * 0.5f - 2f, 0.05f, w * 0.5f + 2f, 2.9f, Palette.GlassSky, Surface.Plastic, 0.1f);
            m.Box(0f, 3f, -d * 0.5f - 0.9f, 6f, 0.25f, 1.8f, Palette.Charcoal, Surface.Metal);
        }

        static void BuildTerminal(MeshData m, float w, float d, float h, int wall, int lod)
        {
            m.Box(0f, 0f, 0f, w, h - 1.5f, d, wall, Surface.PaintArch);
            m.Hip(0f, h - 1.5f, 0f, w + 1f, d + 1f, 1.8f, Palette.CopperPatina);
            // A clock tower, so the station reads from the road.
            float x = -w * 0.5f + 2f;
            m.Box(x, 0f, 0f, 3.2f, h + 5f, 3.2f, Palette.Terracotta, Surface.Brick);
            m.Hip(x, h + 5f, 0f, 3.8f, 3.8f, 2.2f, Palette.CopperPatina);
            if (lod == 2) return;
            foreach (int side in new[] { 0, 2 })
            {
                var f = MeshData.Wall(side, x, 0f, 3.2f, 3.2f);
                m.Panel(f, 0.6f, h + 2.4f, 2.6f, h + 4.4f, Palette.Cream, Surface.Lamp, 0.06f);
                m.Panel(f, 1.52f, h + 3.4f, 1.68f, h + 4.2f, Palette.Charcoal, Surface.Matte, 0.09f);
                m.Panel(f, 1.6f, h + 3.32f, 2.3f, h + 3.46f, Palette.Charcoal, Surface.Matte, 0.09f);
            }
            var front = MeshData.Wall(0, 0f, 0f, w, d);
            for (float u = 5f; u + 2.4f < w; u += 3.4f) m.Panel(front, u, 0.2f, u + 2.4f, 3.4f, Palette.GlassSky, Surface.Plastic);
            m.Box(1.5f, 3.6f, -d * 0.5f - 1f, w - 5f, 0.25f, 2f, Palette.DustyBlue, Surface.Metal);
        }

        static void BuildDepotShed(MeshData m, float w, float d, float h, int wall, int lod)
        {
            // Back and end walls, open to the yard, with one bay every five metres.
            m.Box(0f, 0f, d * 0.5f - 0.3f, w, h, 0.6f, wall, Surface.Brick);
            foreach (float x in new[] { -w * 0.5f + 0.3f, w * 0.5f - 0.3f }) m.Box(x, 0f, 0f, 0.6f, h, d, wall, Surface.Brick);
            float step = w / Math.Max(1, (int)(w / 10f));
            for (float x = -w * 0.5f + step; x < w * 0.5f - 1f; x += step) m.Box(x, 0f, -d * 0.5f + 0.3f, 0.5f, h, 0.5f, Palette.Steel, Surface.Metal);
            m.Box(0f, h, -d * 0.5f + 0.3f, w, 1.1f, 0.6f, wall, Surface.Brick);
            m.Gable(0f, h + 1.1f, 0f, w, d, 3f, true, Palette.SlateRoof, wall, Surface.Brick);
            if (lod == 2) return;
            var random = new CityRandom((int)w, CityStream.Detail, 9);
            for (float x = -w * 0.5f + step * 0.5f; x < w * 0.5f; x += step)
            {
                if (!random.Chance(0.6)) continue;
                m.Box(x, 0.45f, 4f, (float)BusWidth, 2.6f, (float)BusLength, random.Pick(CarPaint), Surface.PaintVehicle);
                m.Box(x, 1.5f, 4f - (float)BusLength * 0.5f - 0.02f, 2.3f, 1.1f, 0.06f, Palette.GlassDeep, Surface.Plastic);
            }
        }
    }
}
