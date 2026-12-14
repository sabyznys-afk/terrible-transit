using System;

namespace TerribleTransit.CityGen
{
    /// <summary>Process plant: furnaces, pipe racks, chimneys, tanks, cooling towers, the substation and its pylons.</summary>
    public static partial class Industry
    {
        static void BuildFurnace(MeshData m, SiteItem item, int lod)
        {
            // The shaft stands towards the back (+z); the skip incline climbs to it from a pit at the front.
            float h = (float)item.H, k = h / 36f, hd = (float)item.D * 0.5f;
            float cz = hd - 13f, r = 6f * k;
            int sides = lod == 0 ? 14 : lod == 1 ? 10 : 6, shell = item.Color;
            Cyl(m, 0, 0, cz, r, r, 7f * k, sides, Palette.DarkStone, CityGen.Surface.Concrete, false);
            Cyl(m, 0, 7f * k, cz, r, r * 1.18f, 4f * k, sides, shell, CityGen.Surface.Metal, false);
            Cyl(m, 0, 11f * k, cz, r * 1.18f, r * 0.62f, 18f * k, sides, shell, CityGen.Surface.Metal, false);
            Cyl(m, 0, 29f * k, cz, r * 0.62f, r * 0.62f, 3f * k, sides, Palette.Charcoal, CityGen.Surface.Metal);
            Cyl(m, 0, 32f * k, cz, r * 0.4f, r * 0.15f, 2.5f * k, sides, shell, CityGen.Surface.Metal);
            // Charging platform.
            Solid(m, -r, 32f * k, cz - r, r, 32f * k + 0.4f, cz + r, Palette.Charcoal, CityGen.Surface.Metal);
            // Skip incline.
            P3 pit = V(0, 0.4f, -hd + 2f), head = V(0, 34f * k, cz - r * 0.35f);
            if (lod == 2)
            {
                Beam(m, pit, head, 1.6f, Palette.Bronze);
                Bx(m, -1.8f, 32f * k, cz - 2f, 1.8f, h + 3f, cz + 2f, Palette.Charcoal, CityGen.Surface.Metal);
                return;
            }
            foreach (float x in new[] { -1.1f, 1.1f })
                Beam(m, pit + V(x, 0, 0), head + V(x, 0, 0), 0.45f, Palette.Bronze);
            int rungs = lod == 0 ? 12 : 4;
            for (int i = 1; i < rungs; i++)
            {
                var p = pit + (head - pit) * ((float)i / rungs);
                Beam(m, p + V(-1.1f, 0, 0), p + V(1.1f, 0, 0), 0.25f, Palette.Bronze);
            }
            var car = pit + (head - pit) * 0.55f;
            Solid(m, -0.9f, car.Y, car.Z - 1f, 0.9f, car.Y + 1.3f, car.Z + 1f, Palette.Charcoal, CityGen.Surface.Metal);
            var prop = pit + (head - pit) * 0.55f;
            Beam(m, V(-1.1f, 0, prop.Z), V(-1.1f, prop.Y, prop.Z), 0.4f, Palette.Charcoal);
            Beam(m, V(1.1f, 0, prop.Z), V(1.1f, prop.Y, prop.Z), 0.4f, Palette.Charcoal);
            Bx(m, -2.2f, 0, -hd + 0.5f, 2.2f, 2.4f, -hd + 4f, Palette.BrickRed, CityGen.Surface.Brick);
            // Headframe over the top with its sheaves.
            foreach (float x in new[] { -r * 0.7f, r * 0.7f })
                foreach (float z in new[] { cz - r * 0.7f, cz + r * 0.7f })
                    Beam(m, V(x, 32f * k, z), V(x * 0.5f, h + 3f, cz + (z - cz) * 0.5f), 0.35f, Palette.Charcoal);
            Solid(m, -r * 0.55f, h + 3f, cz - r * 0.55f, r * 0.55f, h + 3.4f, cz + r * 0.55f, Palette.Charcoal, CityGen.Surface.Metal);
            Wheel(m, -1.1f, h + 4.4f, cz - 1f, 1f, 0.3f, true);
            Wheel(m, 1.1f, h + 4.4f, cz - 1f, 1f, 0.3f, true);
            // Four uptakes join into the downcomer, which drops to the dust catcher on the +x side.
            P3 join = V(0, h + 6.5f, cz + 2f);
            foreach (float x in new[] { -r * 0.55f, r * 0.55f })
                foreach (float z in new[] { -r * 0.35f, r * 0.45f })
                {
                    var foot = V(x, 30f * k, cz + z);
                    var knee = V(x * 1.25f, h + 2f, cz + z * 1.2f);
                    Rod(m, foot, knee, 0.65f, lod == 0 ? 8 : 4, shell, CityGen.Surface.Metal);
                    Rod(m, knee, join, 0.65f, lod == 0 ? 8 : 4, shell, CityGen.Surface.Metal);
                }
            float dx = r + 6f;
            Rod(m, join, V(dx, 20f * k, cz), 1.1f, lod == 0 ? 10 : 6, shell, CityGen.Surface.Metal);
            Cyl(m, dx, 12f * k, cz, 2.8f, 2.8f, 7f * k, sides, shell, CityGen.Surface.Metal, false);
            Cyl(m, dx, 19f * k, cz, 2.8f, 0.8f, 2.4f, sides, shell, CityGen.Surface.Metal);
            Cyl(m, dx, 7f * k, cz, 0.6f, 2.8f, 5f * k, sides, Palette.Charcoal, CityGen.Surface.Metal, false);
            foreach (float z in new[] { -1.8f, 1.8f })
                foreach (float x in new[] { -1.8f, 1.8f })
                    Beam(m, V(dx + x, 0, cz + z), V(dx + x, 13f * k, cz + z), 0.35f, Palette.Charcoal);
            // Bustle pipe around the hearth, and the frame and galleries around the shaft.
            int ring = lod == 0 ? 14 : 8;
            for (int i = 0; i < ring; i++)
            {
                double a0 = i * Math.PI * 2 / ring, a1 = (i + 1) * Math.PI * 2 / ring;
                float br = r + 1.5f;
                P3 p = V(br * (float)Math.Sin(a0), 8.5f * k, cz + br * (float)Math.Cos(a0));
                P3 q = V(br * (float)Math.Sin(a1), 8.5f * k, cz + br * (float)Math.Cos(a1));
                Rod(m, p, q, 0.6f, lod == 0 ? 6 : 4, Palette.Ochre, CityGen.Surface.Metal);
                if (lod == 0) Rod(m, p, V(p.X * 0.78f, 6f * k, cz + (p.Z - cz) * 0.78f), 0.25f, 5, Palette.Charcoal, CityGen.Surface.Metal);
            }
            float c = r * 1.25f;
            foreach (float x in new[] { -c, c })
                foreach (float z in new[] { cz - c, cz + c })
                    Beam(m, V(x, 0, z), V(x, 32f * k, z), 0.55f, Palette.Charcoal);
            foreach (float level in new[] { 13f * k, 22f * k, 29f * k })
            {
                float rad = level < 14f * k ? r * 1.15f : level < 23f * k ? r * 0.85f : r * 0.62f;
                Ring(m, 0, level, cz, rad, rad + 1.7f, sides, Palette.Steel, CityGen.Surface.Metal);
                if (lod == 0) RailRing(m, 0, level + 0.18f, cz, rad + 1.65f, sides, Palette.Ochre);
                foreach (float z in new[] { cz - c, cz + c }) Beam(m, V(-c, level, z), V(c, level, z), 0.3f, Palette.Charcoal);
                foreach (float x in new[] { -c, c }) Beam(m, V(x, level, cz - c), V(x, level, cz + c), 0.3f, Palette.Charcoal);
            }
            if (lod > 0) return;
            foreach (float x in new[] { -c, c })
            {
                Beam(m, V(x, 0, cz - c), V(x, 13f * k, cz + c), 0.22f, Palette.Charcoal);
                Beam(m, V(x, 13f * k, cz + c), V(x, 22f * k, cz - c), 0.22f, Palette.Charcoal);
                Beam(m, V(x, 22f * k, cz - c), V(x, 29f * k, cz + c), 0.22f, Palette.Charcoal);
            }
        }

        /// <summary>A row of three hot blast stoves with domed tops along local x, tied by a main pipe.</summary>
        static void BuildStoves(MeshData m, SiteItem item, int lod)
        {
            float h = (float)item.H, pitch = (float)item.W / 3f, r = Math.Min(pitch * 0.42f, (float)item.D * 0.4f);
            int sides = lod == 0 ? 12 : lod == 1 ? 8 : 6;
            for (int i = 0; i < 3; i++)
            {
                float x = (i - 1) * pitch;
                Cyl(m, x, 0, 0, r, r, h, sides, item.Color, CityGen.Surface.Metal, false);
                m.Dome(x, h, 0, r, r * 0.8f, sides, lod == 0 ? 3 : 1, Palette.Charcoal);
                if (lod > 0) continue;
                for (float y = 4f; y < h; y += 4.5f) Cyl(m, x, y, 0, r + 0.12f, r + 0.12f, 0.25f, sides, Palette.Charcoal, CityGen.Surface.Metal, false);
                Cyl(m, x, h + r * 0.8f - 0.1f, 0, 0.35f, 0.35f, 1.2f, 6, Palette.Steel, CityGen.Surface.Metal);
                Rod(m, V(x, 3f, -r - 1.6f), V(x, 3f, -r + 0.2f), 0.6f, 8, Palette.Ochre, CityGen.Surface.Metal);
            }
            if (lod == 2) return;
            Rod(m, V(-pitch - r, 3f, -r - 1.6f), V(pitch + r, 3f, -r - 1.6f), 0.8f, lod == 0 ? 8 : 4, Palette.Ochre, CityGen.Surface.Metal, true);
            Rod(m, V(-pitch, h * 0.8f, -r - 0.6f), V(pitch, h * 0.8f, -r - 0.6f), 0.35f, 4, Palette.Steel, CityGen.Surface.Metal, true);
            Solid(m, -pitch - r, h - 0.6f, -0.8f, pitch + r, h - 0.3f, 0.8f, Palette.Steel, CityGen.Surface.Metal);
        }

        /// <summary>
        /// A rack along local x: portal trestles carrying two tiers of pipes. Style 1 is a span over a road, with
        /// trestles at its ends only.
        /// </summary>
        static void BuildPipeRack(MeshData m, SiteItem item, int lod, ref CityRandom random)
        {
            float w = (float)item.W, hw = w * 0.5f, top = (float)item.H, low = top - 1.9f, half = (float)item.D * 0.5f;
            if (lod == 2) { Solid(m, -hw, low, -half + 0.5f, hw, top + 0.5f, half - 0.5f, Palette.Bronze, CityGen.Surface.Metal); return; }
            int spans = Style(item) == 1 ? 1 : Math.Max(1, (int)Math.Ceiling(w / 8f));
            for (int i = 0; i <= spans; i += lod == 0 ? 1 : 2)
            {
                float x = -hw + 0.3f + (w - 0.6f) * i / spans;
                foreach (float z in new[] { -half + 0.2f, half - 0.2f }) Bx(m, x - 0.2f, 0, z - 0.2f, x + 0.2f, top, z + 0.2f, item.Color, CityGen.Surface.Metal, false);
                Solid(m, x - 0.2f, low - 0.35f, -half, x + 0.2f, low, half, item.Color, CityGen.Surface.Metal);
                Solid(m, x - 0.2f, top - 0.35f, -half, x + 0.2f, top, half, item.Color, CityGen.Surface.Metal);
                if (lod == 0 && i < spans && i % 2 == 0)
                {
                    float next = -hw + 0.3f + (w - 0.6f) * (i + 1) / spans;
                    Beam(m, V(x, 0.3f, half - 0.2f), V(next, low - 0.4f, half - 0.2f), 0.14f, item.Color);
                }
            }
            foreach (float z in new[] { -half + 0.2f, half - 0.2f })
            {
                Beam(m, V(-hw, low - 0.15f, z), V(hw, low - 0.15f, z), 0.22f, item.Color);
                if (lod == 0) Beam(m, V(-hw, top - 0.15f, z), V(hw, top - 0.15f, z), 0.22f, item.Color);
            }
            int pipes = lod == 0 ? 3 : 2;
            for (int tier = 0; tier < 2; tier++)
                for (int i = 0; i < pipes; i++)
                {
                    float r = (float)random.Range(0.22, tier == 1 ? 0.6 : 0.42);
                    int color = Pick(ref random, Palette.Ochre, Palette.CopperPatina, Palette.Steel, Palette.Terracotta, Palette.TowerStone, Palette.DustyBlue);
                    float z = -half + 0.8f + (half * 2 - 1.6f) * i / Math.Max(1, pipes - 1), y = (tier == 0 ? low : top) + r;
                    Rod(m, V(-hw, y, z), V(hw, y, z), r, lod == 0 ? 6 : 4, color, CityGen.Surface.Metal);
                    if (lod == 0)
                        for (float x = -hw + 4f; x < hw - 1f; x += 9f) Rod(m, V(x, y, z), V(x + 0.3f, y, z), r + 0.09f, 6, Palette.Charcoal, CityGen.Surface.Metal, true);
                }
            // An expansion loop over some spans, a riser down to the plant on others.
            if (lod == 0 && w > 14f)
            {
                float x = (float)random.Range(-hw + 4, hw - 7), z = -half + 0.8f;
                Rod(m, V(x, top + 0.5f, z), V(x, top + 2.4f, z), 0.3f, 6, Palette.Ochre, CityGen.Surface.Metal);
                Rod(m, V(x, top + 2.4f, z), V(x + 3f, top + 2.4f, z), 0.3f, 6, Palette.Ochre, CityGen.Surface.Metal, true);
                Rod(m, V(x + 3f, top + 2.4f, z), V(x + 3f, top + 0.5f, z), 0.3f, 6, Palette.Ochre, CityGen.Surface.Metal);
            }
        }

        /// <summary>Style 0 is a tapered brick stack, style 1 a banded steel one.</summary>
        static void BuildChimney(MeshData m, SiteItem item, int lod)
        {
            float h = (float)item.H, r = (float)item.W * 0.5f - 0.4f;
            int sides = lod == 0 ? 14 : lod == 1 ? 8 : 6;
            bool steel = Style(item) == 1;
            float top = steel ? r * 0.92f : r * 0.62f;
            float At(float t) => r + (top - r) * t;
            int surface = steel ? CityGen.Surface.Metal : CityGen.Surface.Brick;
            if (lod < 2) Bx(m, -r - 0.4f, 0, -r - 0.4f, r + 0.4f, 3f, r + 0.4f, Palette.DarkStone, CityGen.Surface.Concrete);
            Cyl(m, 0, 0, 0, r, At(0.84f), h * 0.84f, sides, item.Color, surface, false);
            // Warning band and rim.
            Cyl(m, 0, h * 0.84f, 0, At(0.84f) + 0.08f, At(0.93f) + 0.08f, h * 0.09f, sides, steel ? Palette.BrickRed : Palette.Cream, surface, false);
            Cyl(m, 0, h * 0.93f, 0, At(0.93f), At(1f), h * 0.07f, sides, item.Color, surface, false);
            if (lod == 2) { Cyl(m, 0, h - 0.4f, 0, top, top, 0.4f, sides, Palette.Charcoal, CityGen.Surface.Matte); return; }
            Cyl(m, 0, h - 0.5f, 0, top + 0.3f, top + 0.3f, 0.8f, sides, Palette.Charcoal, surface, false);
            Cyl(m, 0, h - 0.2f, 0, top * 0.9f, top * 0.9f, 0.15f, sides, Palette.Charcoal, CityGen.Surface.Matte);
            foreach (float t in new[] { 0.45f, 0.82f })
                Ring(m, 0, h * t, 0, At(t) - 0.05f, At(t) + 0.9f, sides, Palette.Charcoal, CityGen.Surface.Metal);
            if (lod > 0) return;
            foreach (float t in new[] { 0.45f, 0.82f }) RailRing(m, 0, h * t + 0.18f, 0, At(t) + 0.85f, sides, Palette.Ochre);
            for (float t = 0.12f; t < 0.8f; t += 0.14f)
                Cyl(m, 0, h * t, 0, At(t) + 0.12f, At(t) + 0.12f, 0.25f, sides, Palette.Charcoal, CityGen.Surface.Metal, false);
            Beam(m, V(0, 3f, -r - 0.1f), V(0, h, -top - 0.35f), 0.25f, Palette.Charcoal);
        }

        /// <summary>A gas holder: a drum with a shallow crown inside a guide frame of columns.</summary>
        static void BuildGasholder(MeshData m, SiteItem item, int lod)
        {
            float r = (float)item.W * 0.5f - 1.2f, h = (float)item.H;
            int sides = lod == 0 ? 20 : lod == 1 ? 14 : 8;
            Cyl(m, 0, 0, 0, r, r, h * 0.68f, sides, item.Color, CityGen.Surface.Metal, false);
            m.Dome(0, h * 0.68f, 0, r, r * 0.22f, sides, lod == 0 ? 3 : 1, Palette.Steel);
            int posts = lod == 2 ? 6 : 12;
            for (int i = 0; i < posts; i++)
            {
                double a = i * Math.PI * 2 / posts, b = (i + 1) * Math.PI * 2 / posts;
                P3 p = V((r + 0.9f) * (float)Math.Sin(a), 0, (r + 0.9f) * (float)Math.Cos(a));
                P3 q = V((r + 0.9f) * (float)Math.Sin(b), 0, (r + 0.9f) * (float)Math.Cos(b));
                Beam(m, p, p + V(0, h, 0), 0.55f, Palette.Charcoal);
                if (lod == 2) continue;
                Beam(m, p + V(0, h, 0), q + V(0, h, 0), 0.3f, Palette.Charcoal);
                Beam(m, p + V(0, h * 0.55f, 0), q + V(0, h * 0.55f, 0), 0.3f, Palette.Charcoal);
                if (lod == 0)
                {
                    Beam(m, p + V(0, h * 0.55f, 0), q + V(0, h, 0), 0.14f, Palette.Charcoal);
                    Cyl(m, p.X * r / (r + 0.9f), 0, p.Z * r / (r + 0.9f), 0.25f, 0.25f, h * 0.68f, 4, Palette.DarkStone, CityGen.Surface.Metal, false);
                }
            }
            if (lod == 0)
                foreach (float y in new[] { h * 0.23f, h * 0.45f, h * 0.68f - 0.3f }) Cyl(m, 0, y, 0, r + 0.15f, r + 0.15f, 0.3f, sides, Palette.Charcoal, CityGen.Surface.Metal, false);
        }

        /// <summary>A belt gallery along local x, climbing from 1 m at -x to H at +x on trestles.</summary>
        static void BuildConveyor(MeshData m, SiteItem item, int lod)
        {
            float w = (float)item.W, hw = w * 0.5f, h = (float)item.H;
            P3 a = V(-hw, 1f, 0), b = V(hw, h, 0);
            Rod(m, a, b, 1.5f, 4, item.Color, CityGen.Surface.Metal, true);
            float At(float x) => 1f + (h - 1f) * (x + hw) / w;
            for (float x = -hw + 12f; x < hw - 4f; x += lod == 0 ? 11f : 22f)
            {
                float y = At(x) - 1f;
                if (y < 2f) continue;
                Beam(m, V(x - 1.2f, 0, -1.1f), V(x, y, -0.9f), 0.35f, Palette.Charcoal);
                Beam(m, V(x - 1.2f, 0, 1.1f), V(x, y, 0.9f), 0.35f, Palette.Charcoal);
                if (lod == 0) Beam(m, V(x - 0.6f, y * 0.5f, -1f), V(x - 0.6f, y * 0.5f, 1f), 0.2f, Palette.Charcoal);
            }
            if (lod == 2) return;
            Solid(m, hw - 2.5f, h - 1.2f, -1.8f, hw + 1.5f, h + 2.2f, 1.8f, Palette.Charcoal, CityGen.Surface.Metal);
            Bx(m, -hw - 1.5f, 0, -1.8f, -hw + 2f, 2.4f, 1.8f, Palette.DarkStone, CityGen.Surface.Concrete);
            if (lod > 0) return;
            for (float x = -hw + 4f; x < hw - 3f; x += 4f)
                foreach (float z in new[] { -1.53f, 1.53f })
                    Face4(m, V(x, At(x) - 0.1f, z), V(x + 2f, At(x + 2f) - 0.1f, z), V(x + 2f, At(x + 2f) + 0.55f, z), V(x, At(x) + 0.55f, z),
                          V(0, 0, z), Palette.GlassDeep, CityGen.Surface.Lamp);
        }

        /// <summary>A stockpile of ore, coal or gravel.</summary>
        static void BuildHeap(MeshData m, SiteItem item, int lod, ref CityRandom random)
        {
            float w = (float)item.W, d = (float)item.D, h = (float)item.H;
            int cones = lod == 2 ? 1 : Math.Max(1, (int)(w / d + 0.5f));
            float step = w / cones;
            for (int i = 0; i < cones; i++)
            {
                float x = -w * 0.5f + step * (i + 0.5f), r = Math.Min(step * 0.66f, d * 0.5f), top = h * (float)random.Range(0.72, 1.0);
                if (cones == 1 && w > d * 1.3f) { m.Frustum(0, 0, 0, w, d, top, d * 0.45f, item.Color, item.Color, CityGen.Surface.Matte); continue; }
                Cyl(m, x, 0, 0, r, r * 0.08f, top, lod == 0 ? 11 : 6, item.Color, CityGen.Surface.Matte);
                if (lod == 0) Cyl(m, x + r * 0.35f, 0, r * 0.3f * (i % 2 == 0 ? 1 : -1), r * 0.6f, 0.1f, top * 0.55f, 7, item.Color, CityGen.Surface.Matte, false);
            }
        }

        /// <summary>A slewing stacker: a travelling base, a mast and a boom with a bucket wheel along local x.</summary>
        static void BuildStacker(MeshData m, SiteItem item, int lod)
        {
            float reach = (float)item.W * 0.5f, h = (float)item.H;
            Solid(m, -reach, 0.6f, -2f, -reach + 5f, 1.8f, 2f, item.Color, CityGen.Surface.Metal);
            Cyl(m, -reach + 2.5f, 1.8f, 0, 1.2f, 0.9f, h - 1.8f, lod == 0 ? 8 : 4, Palette.Charcoal, CityGen.Surface.Metal);
            P3 pivot = V(-reach + 2.5f, h - 1f, 0), tip = V(reach - 1.5f, h * 0.55f, 0);
            Beam(m, pivot, tip, 1f, item.Color);
            if (lod == 2) return;
            Beam(m, V(-reach + 2.5f, h + 3f, 0), tip, 0.18f, Palette.Charcoal);
            Beam(m, V(-reach + 2.5f, h, 0), V(-reach + 2.5f, h + 3f, 0), 0.5f, item.Color);
            Solid(m, -reach - 1f, h - 1.6f, -1f, -reach + 1.5f, h - 0.2f, 1f, Palette.DarkStone, CityGen.Surface.Concrete);
            Rod(m, tip + V(0, 0, -0.6f), tip + V(0, 0, 0.6f), 1.6f, 10, Palette.Charcoal, CityGen.Surface.Metal, true);
            foreach (float x in new[] { -reach + 0.8f, -reach + 4.2f })
            {
                Wheel(m, x, 0.6f, -1.6f, 0.55f, 0.4f, false);
                Wheel(m, x, 0.6f, 1.6f, 0.55f, 0.4f, false);
            }
        }

        /// <summary>Style 0 cone roof, 1 dome, 2 floating roof seen from above, 3 sphere on legs.</summary>
        static void BuildTank(MeshData m, SiteItem item, int lod, ref CityRandom random)
        {
            float r = (float)item.W * 0.5f - 1f, h = (float)item.H;
            int sides = lod == 0 ? 20 : lod == 1 ? 12 : 8, style = Style(item);
            if (style == 3)
            {
                float cy = h - r;
                int rings = lod == 0 ? 4 : lod == 1 ? 3 : 2;
                for (int i = -rings; i < rings; i++)
                {
                    double a0 = i * Math.PI * 0.5 / rings, a1 = (i + 1) * Math.PI * 0.5 / rings;
                    float r0 = r * (float)Math.Cos(a0), r1 = r * (float)Math.Cos(a1);
                    Cyl(m, 0, cy + r * (float)Math.Sin(a0), 0, Math.Max(0.02f, r0), Math.Max(0.02f, r1), r * (float)(Math.Sin(a1) - Math.Sin(a0)), sides, item.Color, CityGen.Surface.Metal, i == rings - 1);
                }
                int legs = lod == 2 ? 4 : 8;
                for (int i = 0; i < legs; i++)
                {
                    double a = i * Math.PI * 2 / legs;
                    float x = r * 0.92f * (float)Math.Sin(a), z = r * 0.92f * (float)Math.Cos(a);
                    Beam(m, V(x, 0, z), V(x, cy, z), 0.45f, Palette.Charcoal);
                }
                if (lod > 0) return;
                Ring(m, 0, cy, 0, r - 0.05f, r + 0.8f, sides, Palette.Charcoal, CityGen.Surface.Metal);
                RailRing(m, 0, cy + 0.18f, 0, r + 0.75f, sides, Palette.Ochre);
                Beam(m, V(r + 0.9f, 0, -3f), V(r + 0.8f, cy, 0), 0.3f, Palette.Ochre);
                return;
            }
            Cyl(m, 0, 0, 0, r, r, h, sides, item.Color, CityGen.Surface.Metal, false);
            int cap = item.Color == Palette.Cream || item.Color == Palette.Limestone ? Palette.TowerStone : Palette.TowerConcrete;
            if (style == 0) Cyl(m, 0, h, 0, r + 0.1f, 0.3f, r * 0.18f, sides, cap, CityGen.Surface.Metal);
            else if (style == 1) m.Dome(0, h, 0, r, r * 0.3f, sides, lod == 0 ? 3 : 2, cap);
            else Cyl(m, 0, h - 1.1f, 0, r - 0.02f, r - 0.02f, 0.1f, sides, Palette.DarkStone, CityGen.Surface.Metal);
            if (style == 2)
                // The inside of the shell above the floating deck.
                for (int i = 0; i < sides; i++)
                {
                    double a0 = (i + 0.5) * Math.PI * 2 / sides, a1 = (i + 1.5) * Math.PI * 2 / sides;
                    P3 p = V(r * (float)Math.Sin(a0), h - 1.1f, r * (float)Math.Cos(a0)), q = V(r * (float)Math.Sin(a1), h - 1.1f, r * (float)Math.Cos(a1));
                    Face4(m, p, q, q + V(0, 1.1f, 0), p + V(0, 1.1f, 0), V(-p.X - q.X, 0, -p.Z - q.Z), Palette.DarkStone, CityGen.Surface.Metal);
                }
            if (lod == 2) return;
            foreach (float t in new[] { 0.33f, 0.66f, 0.98f })
                Cyl(m, 0, h * t, 0, r + 0.12f, r + 0.12f, 0.25f, sides, Palette.Charcoal, CityGen.Surface.Metal, false);
            if (lod > 0) return;
            RailRing(m, 0, h + 0.1f, 0, r, sides, Palette.Ochre);
            // Spiral stair.
            double start = random.Range(0, Math.PI * 2);
            int steps = (int)(h / 0.45f);
            for (int i = 0; i < steps; i++)
            {
                double a = start + i * 0.75 / (r + 0.4);
                float x = (r + 0.5f) * (float)Math.Sin(a), z = (r + 0.5f) * (float)Math.Cos(a), y = i * 0.45f;
                Solid(m, x - 0.35f, y, z - 0.35f, x + 0.35f, y + 0.12f, z + 0.35f, Palette.Charcoal, CityGen.Surface.Metal);
            }
            Rod(m, V(r - 0.2f, 1.1f, 0), V(r + 2f, 1.1f, 0), 0.45f, 8, Palette.Ochre, CityGen.Surface.Metal, true);
            Bx(m, -0.6f, 0, -r - 0.3f, 0.6f, 1.6f, -r + 0.2f, Palette.Charcoal, CityGen.Surface.Metal);
            Cyl(m, r * 0.4f, h + (style == 2 ? -1f : r * 0.1f), 0, 0.5f, 0.5f, 0.9f, 8, Palette.Steel, CityGen.Surface.Metal);
        }

        /// <summary>A natural draught tower: a waisted shell on raking legs, open at the top, with a drift of vapour.</summary>
        static void BuildCoolingTower(MeshData m, SiteItem item, int lod)
        {
            float r = (float)item.W * 0.5f - 1f, h = (float)item.H, foot = 4f;
            int sides = lod == 0 ? 24 : lod == 1 ? 14 : 8, rings = lod == 0 ? 10 : lod == 1 ? 6 : 3;
            float Radius(float t) { float u = (t - 0.74f) / 0.5f; return r * 0.56f * (float)Math.Sqrt(1f + u * u); }
            float k = r / Radius(0f);
            P3 At(int i, float t)
            {
                double a = (i + 0.5) * Math.PI * 2 / sides;
                float rr = Radius(t) * k;
                return V(rr * (float)Math.Sin(a), foot + (h - foot) * t, rr * (float)Math.Cos(a));
            }
            for (int ring = 0; ring < rings; ring++)
            {
                float t0 = (float)ring / rings, t1 = (float)(ring + 1) / rings;
                int color = ring == rings - 1 ? Palette.TowerStone : item.Color;
                for (int i = 0; i < sides; i++)
                {
                    P3 a = At(i, t0), b = At(i + 1, t0), c = At(i + 1, t1), d = At(i, t1);
                    Face4(m, a, b, c, d, V(a.X + b.X, 0, a.Z + b.Z), color, CityGen.Surface.Concrete);
                    // The inside of the upper shell, seen through the mouth.
                    if (ring >= rings - 3 && lod < 2) Face4(m, a, b, c, d, V(-a.X - b.X, 0, -a.Z - b.Z), Palette.DarkStone, CityGen.Surface.Concrete);
                }
            }
            if (lod == 2)
            {
                Cyl(m, 0, 0, 0, r * 0.9f, r * 0.9f, foot, sides, Palette.Charcoal, CityGen.Surface.Matte, false);
                return;
            }
            for (int i = 0; i < sides; i++)
            {
                P3 a = At(i, 0f), b = At(i + 1, 0f);
                var mid = (a + b) * 0.5f;
                Beam(m, V(mid.X * 1.05f, 0, mid.Z * 1.05f), a, 0.6f, Palette.Ashlar, CityGen.Surface.Concrete);
                Beam(m, V(mid.X * 1.05f, 0, mid.Z * 1.05f), b, 0.6f, Palette.Ashlar, CityGen.Surface.Concrete);
                if (lod == 0) Beam(m, At(i, 1f), At(i + 1, 1f), 0.6f, Palette.BrickRed, CityGen.Surface.Concrete);
            }
            Cyl(m, 0, 0, 0, r * 1.06f, r * 1.06f, 0.8f, sides, Palette.DarkStone, CityGen.Surface.Concrete, false);
            Cyl(m, 0, 0.45f, 0, r * 1.02f, r * 1.02f, 0.1f, sides, Palette.GlassDeep, CityGen.Surface.Matte);
            var puff = new CityRandom((int)(item.Variant >> 8), CityStream.Detail, 9);
            float mouth = Radius(1f) * k;
            for (int i = 0; i < 4; i++)
            {
                float s = mouth * (0.42f + 0.12f * i), x = i * mouth * 0.42f, y = h + 2f + i * 4.5f, z = (float)puff.Range(-2, 2);
                m.Dome(x, y, z, s, s * 0.7f, lod == 0 ? 9 : 6, lod == 0 ? 2 : 1, Palette.Cream, CityGen.Surface.Matte);
                Cyl(m, x, y - s * 0.3f, z, s * 0.6f, s, s * 0.3f, lod == 0 ? 9 : 6, Palette.Cream, CityGen.Surface.Matte, false);
            }
        }

        static void BuildTransformer(MeshData m, SiteItem item, int lod)
        {
            float hw = (float)item.W * 0.5f - 1f, hd = (float)item.D * 0.5f - 0.8f, h = (float)item.H;
            Bx(m, -hw - 0.6f, 0, -hd - 0.4f, hw + 0.6f, 0.4f, hd + 0.4f, Palette.Ashlar, CityGen.Surface.Concrete);
            Bx(m, -hw * 0.65f, 0.4f, -hd * 0.6f, hw * 0.65f, h, hd * 0.6f, item.Color, CityGen.Surface.Metal);
            if (lod == 2) return;
            for (float x = -hw * 0.55f; x <= hw * 0.56f; x += lod == 0 ? 0.55f : 2f)
                foreach (float z in new[] { -hd * 0.6f, hd * 0.6f })
                    Solid(m, x - 0.1f, 0.9f, Math.Min(z, z * 1.5f), x + 0.1f, h - 0.6f, Math.Max(z, z * 1.5f), Palette.Steel, CityGen.Surface.Metal);
            Rod(m, V(-hw * 0.6f, h + 0.7f, -hd * 0.3f), V(hw * 0.6f, h + 0.7f, -hd * 0.3f), 0.5f, lod == 0 ? 8 : 4, item.Color, CityGen.Surface.Metal, true);
            for (int i = -1; i <= 1; i++)
            {
                float x = i * hw * 0.42f;
                Cyl(m, x, h, hd * 0.25f, 0.28f, 0.14f, 1.8f, lod == 0 ? 8 : 4, Palette.Cream, CityGen.Surface.Plastic);
                if (lod == 0)
                    for (float y = h + 0.3f; y < h + 1.6f; y += 0.35f) Cyl(m, x, y, hd * 0.25f, 0.42f, 0.34f, 0.12f, 8, Palette.BrickBrown, CityGen.Surface.Plastic, false);
            }
            if (lod == 0)
                // Fire walls between the bays.
                foreach (float x in new[] { -hw - 0.9f, hw + 0.7f }) Bx(m, x, 0, -hd - 0.5f, x + 0.2f, h + 1f, hd + 0.5f, Palette.Ashlar, CityGen.Surface.Concrete);
        }

        /// <summary>A portal of the switchyard along local x with strings of insulators and bus bars.</summary>
        static void BuildBusGantry(MeshData m, SiteItem item, int lod)
        {
            float hw = (float)item.W * 0.5f, h = (float)item.H;
            int bays = Math.Max(1, (int)(item.W / 12));
            for (int i = 0; i <= bays; i++)
            {
                float x = -hw + 0.4f + (hw * 2 - 0.8f) * i / bays;
                Beam(m, V(x, 0, -0.8f), V(x, h, 0), 0.3f, Palette.Steel);
                Beam(m, V(x, 0, 0.8f), V(x, h, 0), 0.3f, Palette.Steel);
            }
            Beam(m, V(-hw, h, 0), V(hw, h, 0), 0.45f, Palette.Steel);
            if (lod == 2) return;
            float depth = (float)item.D * 0.5f;
            for (float x = -hw + 2.5f; x < hw - 1f; x += 4f)
            {
                Cyl(m, x, h - 1.4f, 0, 0.22f, 0.22f, 1.2f, lod == 0 ? 6 : 3, Palette.BrickBrown, CityGen.Surface.Plastic);
                Rod(m, V(x, h - 1.4f, -depth), V(x, h - 1.4f, depth), 0.07f, 3, Palette.Charcoal, CityGen.Surface.Metal);
                if (lod > 0) continue;
                // Post insulators and breakers below.
                foreach (float z in new[] { -depth, depth })
                {
                    Cyl(m, x, 0, z, 0.3f, 0.2f, 2.2f, 6, Palette.TowerConcrete, CityGen.Surface.Concrete);
                    Cyl(m, x, 2.2f, z, 0.22f, 0.16f, h - 3.6f, 6, Palette.BrickBrown, CityGen.Surface.Plastic);
                }
            }
        }

        static void BuildPylon(MeshData m, SiteItem item, int lod)
        {
            float h = (float)item.H, b = 4f, t = 0.8f;
            if (lod == 2)
            {
                Cyl(m, 0, 0, 0, 2.6f, 0.5f, h, 4, Palette.Steel, CityGen.Surface.Metal, false);
                Beam(m, V(-6f, h * 0.78f, 0), V(6f, h * 0.78f, 0), 0.7f, Palette.Steel);
                return;
            }
            float Half(float y) => b + (t - b) * y / h;
            P3 Corner(int i, float y) { float s = Half(y); return V(i == 0 || i == 3 ? -s : s, y, i < 2 ? -s : s); }
            for (int i = 0; i < 4; i++) Beam(m, Corner(i, 0), Corner(i, h), 0.28f, Palette.Steel);
            int levels = lod == 0 ? 6 : 3;
            for (int l = 0; l < levels; l++)
            {
                float y0 = h * l / levels, y1 = h * (l + 1) / levels;
                for (int i = 0; i < 4; i++)
                {
                    int j = (i + 1) % 4;
                    Beam(m, Corner(i, y1), Corner(j, y1), 0.14f, Palette.Steel);
                    Beam(m, Corner(i, y0), Corner(j, y1), 0.12f, Palette.Steel);
                    if (lod == 0) Beam(m, Corner(j, y0), Corner(i, y1), 0.12f, Palette.Steel);
                }
            }
            for (int a = 0; a < 3; a++)
            {
                float y = h * (0.66f + 0.14f * a), reach = 7f - a * 1.1f;
                Beam(m, V(-reach, y, 0), V(reach, y, 0), 0.3f, Palette.Steel);
                foreach (int side in new[] { -1, 1 })
                {
                    Beam(m, V(side * reach, y, 0), V(side * Half(y + 2.2f), y + 2.2f, 0), 0.14f, Palette.Steel);
                    Cyl(m, side * reach, y - 1.5f, 0, 0.18f, 0.18f, 1.5f, lod == 0 ? 6 : 3, Palette.BrickBrown, CityGen.Surface.Plastic, false);
                }
            }
        }

        /// <summary>Six conductors between two pylons, sagging, along local x.</summary>
        static void BuildWires(MeshData m, SiteItem item, int lod)
        {
            if (lod == 2) return;
            float w = (float)item.W, h = (float)item.H;
            int parts = lod == 0 ? 6 : 3;
            for (int a = 0; a < 3; a++)
            {
                float y = h * (0.66f + 0.14f * a) - 1.5f, reach = 7f - a * 1.1f;
                foreach (int side in new[] { -1, 1 })
                    for (int i = 0; i < parts; i++)
                    {
                        float t0 = (float)i / parts, t1 = (float)(i + 1) / parts;
                        Rod(m, V(-w * 0.5f + w * t0, y - 8f * t0 * (1 - t0), side * reach), V(-w * 0.5f + w * t1, y - 8f * t1 * (1 - t1), side * reach),
                            0.06f, 3, Palette.Charcoal, CityGen.Surface.Metal);
                    }
            }
        }

        /// <summary>The low wall around a tank, with a stile over it.</summary>
        static void BuildBund(MeshData m, SiteItem item, int lod)
        {
            if (lod == 2) return;
            float hw = (float)item.W * 0.5f, hd = (float)item.D * 0.5f, h = (float)item.H;
            foreach (float z in new[] { -hd, hd - 0.4f }) Bx(m, -hw, 0, z, hw, h, z + 0.4f, item.Color, CityGen.Surface.Concrete);
            foreach (float x in new[] { -hw, hw - 0.4f }) Bx(m, x, 0, -hd + 0.4f, x + 0.4f, h, hd - 0.4f, item.Color, CityGen.Surface.Concrete);
            if (lod > 0) return;
            for (int i = 0; i < 4; i++)
            {
                Solid(m, -1f, 0.35f * i, -hd - 1.4f + 0.35f * i, 1f, 0.35f * i + 0.1f, -hd - 1.05f + 0.35f * i, Palette.Ochre, CityGen.Surface.Metal);
            }
            Beam(m, V(-1f, 1f, -hd - 1.3f), V(-1f, 2.4f, -hd), 0.1f, Palette.Ochre);
            Beam(m, V(1f, 1f, -hd - 1.3f), V(1f, 2.4f, -hd), 0.1f, Palette.Ochre);
        }
    }
}
