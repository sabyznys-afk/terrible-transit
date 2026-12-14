using System;

namespace TerribleTransit.CityGen
{
    /// <summary>What stands in the yards: vehicles, rolling stock, containers, cranes, fences, stores and equipment.</summary>
    public static partial class Industry
    {
        /// <summary>Height of the rail head that rolling stock stands on.</summary>
        public const float RailTop = 0.32f;

        /// <summary>Style 0 tractor and semitrailer, 1 trailer on its legs, 2 rigid lorry, 3 tractor and tank trailer. Cab at -z.</summary>
        static void BuildTruck(MeshData m, SiteItem item, int lod, ref CityRandom random)
        {
            if (lod == 2) return;
            float hd = (float)item.D * 0.5f;
            int style = Style(item), load = item.Color;
            int cab = Pick(ref random, Palette.Terracotta, Palette.DustyBlue, Palette.Cream, Palette.Sage, Palette.BrickRed, Palette.Ochre, Palette.Charcoal);
            float body = -hd + (style == 1 ? 0f : style == 2 ? 2.7f : 2.9f);
            if (style == 3)
            {
                Rod(m, V(0, 2.3f, body + 0.3f), V(0, 2.3f, hd - 0.3f), 1.2f, lod == 0 ? 12 : 6, load, CityGen.Surface.Metal, true);
                Bx(m, -1f, 0.9f, body, 1f, 1.3f, hd, Palette.Charcoal, CityGen.Surface.Metal);
            }
            else
            {
                Solid(m, -1.25f, 1.2f, body, 1.25f, style == 2 ? 3.6f : 3.95f, hd, load, CityGen.Surface.PaintVehicle);
                Bx(m, -0.9f, 0.85f, body + 0.3f, 0.9f, 1.2f, hd - 0.2f, Palette.Charcoal, CityGen.Surface.Metal);
            }
            if (style != 1)
            {
                Solid(m, -1.2f, 0.7f, -hd, 1.2f, 3.2f, -hd + 2.3f, cab, CityGen.Surface.PaintVehicle);
                var f = MeshData.Wall(0, 0, -hd + 1.15f, 2.4f, 2.3f);
                m.Panel(f, 0.2f, 2.05f, 2.2f, 2.95f, Palette.GlassDeep, CityGen.Surface.Lamp);
                if (lod == 0)
                {
                    m.Panel(f, 0.3f, 1f, 2.1f, 1.6f, Palette.Charcoal, CityGen.Surface.Metal);
                    m.Panel(f, 0.15f, 0.75f, 0.55f, 0.95f, Palette.WarmGlow, CityGen.Surface.Lamp);
                    m.Panel(f, 1.85f, 0.75f, 2.25f, 0.95f, Palette.WarmGlow, CityGen.Surface.Lamp);
                    foreach (int side in new[] { 1, 3 })
                    {
                        var s = MeshData.Wall(side, 0, -hd + 1.15f, 2.4f, 2.3f);
                        m.Panel(s, side == 1 ? 0.2f : 0.9f, 2.05f, side == 1 ? 1.4f : 2.1f, 2.85f, Palette.GlassDeep, CityGen.Surface.Lamp);
                    }
                    Solid(m, -1.05f, 3.2f, -hd + 0.7f, 1.05f, 3.6f, -hd + 2.2f, cab, CityGen.Surface.PaintVehicle);
                }
            }
            if (lod > 0) return;
            void Axle(float z)
            {
                Wheel(m, -0.98f, 0.55f, z, 0.55f, 0.4f, true);
                Wheel(m, 0.98f, 0.55f, z, 0.55f, 0.4f, true);
            }
            if (style != 1) { Axle(-hd + 0.9f); if (style != 2) Axle(-hd + 3.6f); }
            Axle(hd - 1.3f);
            if (style != 2) Axle(hd - 2.6f);
            if (style == 1)
                foreach (float x in new[] { -0.8f, 0.8f }) Bx(m, x - 0.1f, 0, -hd + 2.5f, x + 0.1f, 0.9f, -hd + 2.7f, Palette.Steel, CityGen.Surface.Metal);
            if (style != 3)
            {
                // Curtain straps and the rear doors.
                for (float z = body + 1f; z < hd - 0.5f; z += 1.8f)
                    foreach (float x in new[] { -1.27f, 1.27f }) Face4(m, V(x, 1.3f, z), V(x, 1.3f, z + 0.14f), V(x, 3.45f, z + 0.14f), V(x, 3.45f, z), V(x, 0, 0), Palette.Ashlar, CityGen.Surface.Fabric);
                m.Panel(MeshData.Wall(2, 0, 0, 2.5f, hd * 2), 1.21f, 1.3f, 1.29f, 3.45f, Palette.Charcoal, CityGen.Surface.Metal);
            }
        }

        /// <summary>A palisade along local x.</summary>
        static void BuildFence(MeshData m, SiteItem item, int lod)
        {
            if (lod > 0) return;
            float w = (float)item.W, hw = w * 0.5f, h = (float)item.H;
            int bays = Math.Max(1, (int)Math.Ceiling(w / 3f));
            for (int i = 0; i <= bays; i++)
            {
                float x = -hw + w * i / bays;
                Bx(m, x - 0.09f, 0, -0.09f, x + 0.09f, h + 0.15f, 0.09f, Palette.DarkStone, CityGen.Surface.Concrete);
            }
            foreach (float y in new[] { 0.5f, h - 0.2f }) Beam(m, V(-hw, y, 0), V(hw, y, 0), 0.09f, item.Color);
            for (float x = -hw + 0.4f; x < hw; x += 0.75f)
                foreach (float side in new[] { -0.06f, 0.06f })
                    Face4(m, V(x, 0.2f, side), V(x + 0.09f, 0.2f, side), V(x + 0.09f, h, side), V(x, h, side), V(0, 0, side), item.Color, CityGen.Surface.Metal);
        }

        /// <summary>Gate piers either side of an opening W wide, with the sliding leaf run back and a barrier post.</summary>
        static void BuildGate(MeshData m, SiteItem item, int lod)
        {
            if (lod == 2) return;
            float hw = (float)item.W * 0.5f;
            foreach (float x in new[] { -hw, hw })
            {
                Bx(m, x - 0.45f, 0, -0.45f, x + 0.45f, 3.2f, 0.45f, Palette.BrickRed, CityGen.Surface.Brick);
                if (lod > 0) continue;
                Bx(m, x - 0.6f, 3.2f, -0.6f, x + 0.6f, 3.45f, 0.6f, Palette.Ashlar, CityGen.Surface.Stone);
                Cyl(m, x, 3.45f, 0, 0.22f, 0.14f, 0.45f, 6, Palette.WarmGlow, CityGen.Surface.Lamp);
            }
            if (lod > 0) return;
            float x0 = -hw * 2 + 1f, x1 = -hw - 0.6f;
            foreach (float y in new[] { 0.35f, 2f }) Beam(m, V(x0, y, 0.6f), V(x1, y, 0.6f), 0.14f, Palette.Charcoal);
            for (float x = x0; x <= x1; x += 0.6f) Beam(m, V(x, 0.2f, 0.6f), V(x, 2.2f, 0.6f), 0.09f, Palette.Charcoal);
        }

        /// <summary>A wagon along local x. Style 0 containers, 1 open wagon with a load, 2 tank, 3 covered van, 4 steel coils.</summary>
        static void BuildWagon(MeshData m, SiteItem item, int lod, ref CityRandom random)
        {
            float hw = (float)item.W * 0.5f, y = RailTop;
            int style = Style(item), color = item.Color;
            if (lod == 2)
            {
                Bx(m, -hw + 0.4f, y + 0.6f, -1.3f, hw - 0.4f, y + (style == 4 ? 1.8f : 3.2f), 1.3f, color, CityGen.Surface.PaintVehicle);
                return;
            }
            Solid(m, -hw + 0.3f, y + 0.85f, -1.35f, hw - 0.3f, y + 1.15f, 1.35f, Palette.Charcoal, CityGen.Surface.Metal);
            foreach (float end in new[] { -1f, 1f })
            {
                float bx = end * (hw - 2.4f);
                Solid(m, bx - 1.3f, y + 0.35f, -0.9f, bx + 1.3f, y + 0.85f, 0.9f, Palette.DarkStone, CityGen.Surface.Metal);
                if (lod > 0) continue;
                foreach (float ax in new[] { -0.85f, 0.85f })
                    foreach (float z in new[] { -0.75f, 0.75f })
                        Wheel(m, bx + ax, y + 0.45f, z, 0.45f, 0.14f, false);
                foreach (float z in new[] { -0.8f, 0.8f })
                    Rod(m, V(end * (hw - 0.3f), y + 1f, z), V(end * hw, y + 1f, z), 0.18f, 6, Palette.Steel, CityGen.Surface.Metal, true);
            }
            float deck = y + 1.15f;
            switch (style)
            {
                case 0:
                {
                    int second = Pick(ref random, Palette.BrickRed, Palette.DustyBlue, Palette.Sage, Palette.Ochre, Palette.Terracotta, Palette.Cream);
                    ContainerBox(m, -hw * 0.48f, deck, 0, color, lod);
                    if (random.Chance(0.8)) ContainerBox(m, hw * 0.48f, deck, 0, second, lod);
                    break;
                }
                case 1:
                {
                    foreach (float z in new[] { -1.35f, 1.15f }) Solid(m, -hw + 0.6f, deck, z, hw - 0.6f, deck + 1.4f, z + 0.2f, color, CityGen.Surface.Metal);
                    foreach (float x in new[] { -hw + 0.6f, hw - 0.8f }) Solid(m, x, deck, -1.15f, x + 0.2f, deck + 1.4f, 1.15f, color, CityGen.Surface.Metal);
                    int ore = Pick(ref random, Palette.Charcoal, Palette.BrickBrown, Palette.DarkStone, Palette.Ochre);
                    m.Frustum(0, deck + 1f, 0, hw * 2 - 1.8f, 2.3f, 1f, 0.9f, ore, ore, CityGen.Surface.Matte);
                    if (lod == 0)
                        for (float x = -hw + 2f; x < hw - 1f; x += 2f)
                            foreach (float z in new[] { -1.4f, 1.4f }) Beam(m, V(x, deck, z), V(x, deck + 1.4f, z), 0.12f, Palette.Charcoal);
                    break;
                }
                case 2:
                    Rod(m, V(-hw + 1.2f, deck + 1.35f, 0), V(hw - 1.2f, deck + 1.35f, 0), 1.35f, lod == 0 ? 12 : 6, color, CityGen.Surface.Metal, true);
                    if (lod > 0) break;
                    Cyl(m, 0, deck + 2.6f, 0, 0.45f, 0.45f, 0.5f, 8, Palette.Charcoal, CityGen.Surface.Metal);
                    foreach (float x in new[] { -hw * 0.55f, hw * 0.55f })
                        Rod(m, V(x - 0.1f, deck + 1.35f, 0), V(x + 0.1f, deck + 1.35f, 0), 1.45f, 12, Palette.Charcoal, CityGen.Surface.Metal);
                    break;
                case 3:
                {
                    Bx(m, -hw + 0.6f, deck, -1.4f, hw - 0.6f, deck + 2.1f, 1.4f, color, CityGen.Surface.PaintVehicle, false);
                    var s = new[] { -1.45f, -0.8f, 0.8f, 1.45f };
                    var v = new[] { deck + 2.1f, deck + 2.6f, deck + 2.6f, deck + 2.1f };
                    Profile(m, s, v, 4, true, -hw + 0.55f, hw - 0.55f, deck + 2.1f, Palette.SlateRoof, color, CityGen.Surface.PaintVehicle, true, true);
                    foreach (int side in new[] { 0, 2 })
                    {
                        var f = MeshData.Wall(side, 0, 0, hw * 2 - 1.2f, 2.8f);
                        m.Panel(f, hw - 2.1f, deck, hw + 0.9f, deck + 2f, Palette.DarkTimber, CityGen.Surface.Wood);
                        if (lod == 0)
                            for (float u = 1f; u < f.Length; u += 2f) m.Strip(f, u, deck, deck + 2.1f, 0.12f, 0.08f, Palette.Charcoal, CityGen.Surface.Metal);
                    }
                    break;
                }
                default:
                    for (float x = -hw + 2f; x < hw - 1f; x += 3f)
                    {
                        Rod(m, V(x, deck + 0.85f, -0.8f), V(x, deck + 0.85f, 0.8f), 0.9f, lod == 0 ? 10 : 6, Palette.Steel, CityGen.Surface.Metal, true);
                        if (lod == 0)
                        {
                            Rod(m, V(x, deck + 0.85f, -0.82f), V(x, deck + 0.85f, 0.82f), 0.3f, 6, Palette.Charcoal, CityGen.Surface.Matte, true);
                            Solid(m, x - 1f, deck, -1f, x + 1f, deck + 0.25f, 1f, Palette.DarkTimber, CityGen.Surface.Wood);
                        }
                    }
                    break;
            }
        }

        /// <summary>A twenty-foot container, long side along x.</summary>
        static void ContainerBox(MeshData m, float x, float y, float z, int color, int lod)
        {
            Bx(m, x - 3f, y, z - 1.22f, x + 3f, y + 2.59f, z + 1.22f, color, CityGen.Surface.Metal);
            if (lod > 0) return;
            for (float u = -2.4f; u <= 2.5f; u += 0.8f)
                foreach (float side in new[] { -1.25f, 1.25f })
                    Face4(m, V(x + u - 0.14f, y + 0.2f, z + side), V(x + u + 0.14f, y + 0.2f, z + side), V(x + u + 0.14f, y + 2.4f, z + side), V(x + u - 0.14f, y + 2.4f, z + side),
                          V(0, 0, side), color == Palette.Cream ? Palette.Ashlar : Palette.DarkStone, CityGen.Surface.Metal);
            Face4(m, V(x + 3.02f, y + 0.15f, z - 0.05f), V(x + 3.02f, y + 0.15f, z + 0.05f), V(x + 3.02f, y + 2.45f, z + 0.05f), V(x + 3.02f, y + 2.45f, z - 0.05f),
                  V(1, 0, 0), Palette.Charcoal, CityGen.Surface.Metal);
        }

        /// <summary>A block of containers: as many columns along x and rows along z as fit, stacked one to three high.</summary>
        static void BuildContainers(MeshData m, SiteItem item, int lod)
        {
            float w = (float)item.W, d = (float)item.D;
            int cols = Math.Max(1, (int)(w / 6.3f)), rows = Math.Max(1, (int)(d / 2.7f)), max = Math.Max(1, (int)(item.H / 2.6));
            var random = new CityRandom((int)(item.Variant >> 8), CityStream.Detail, 5);
            var colors = new[] { Palette.BrickRed, Palette.DustyBlue, Palette.Sage, Palette.Ochre, Palette.Terracotta, Palette.Cream, Palette.Steel, Palette.CopperPatina };
            float total = 0;
            for (int c = 0; c < cols; c++)
                for (int r = 0; r < rows; r++)
                {
                    int n = random.Int(Style(item) == 1 ? 1 : 0, max), color = random.Pick(colors), upper = random.Pick(colors);
                    total += n;
                    float x = -w * 0.5f + (c + 0.5f) * (w / cols), z = -d * 0.5f + (r + 0.5f) * (d / rows);
                    if (lod == 2 || n == 0) continue;
                    if (lod == 1)
                    {
                        Bx(m, x - 3f, 0, z - 1.22f, x + 3f, n * 2.6f, z + 1.22f, n > 1 ? upper : color, CityGen.Surface.Metal);
                        continue;
                    }
                    for (int k = 0; k < n; k++)
                        ContainerBox(m, x + (k == 2 ? 0.12f : 0f), k * 2.6f + 0.1f, z, k == 0 ? color : k == 1 ? upper : colors[(c + r) % colors.Length], lod);
                }
            if (lod == 2)
                Bx(m, -w * 0.5f, 0, -d * 0.5f, w * 0.5f, Math.Max(2.6f, total / (cols * rows) * 2.6f), d * 0.5f, item.Color, CityGen.Surface.Metal);
        }

        /// <summary>A travelling gantry crane: the bridge spans local z (across the tracks), rails run along x.</summary>
        static void BuildGantry(MeshData m, SiteItem item, int lod)
        {
            float half = (float)item.D * 0.5f - 0.8f, h = (float)item.H, hx = (float)item.W * 0.5f - 0.6f;
            int color = item.Color;
            foreach (float z in new[] { -half, half })
            {
                foreach (float x in new[] { -hx, hx }) Beam(m, V(x, 0.8f, z), V(x * 0.6f, h, z), 0.7f, color);
                Beam(m, V(-hx, 1.1f, z), V(hx, 1.1f, z), 0.8f, Palette.Charcoal);
                Beam(m, V(-hx * 0.75f, h * 0.55f, z), V(hx * 0.75f, h * 0.55f, z), 0.35f, color);
                if (lod > 0) continue;
                foreach (float x in new[] { -hx, hx }) Wheel(m, x, 0.55f, z, 0.55f, 0.5f, false);
            }
            foreach (float x in new[] { -hx * 0.6f, hx * 0.6f })
                Solid(m, x - 0.35f, h, -half - 4f, x + 0.35f, h + 1.4f, half + 4f, color, CityGen.Surface.Metal);
            foreach (float z in new[] { -half - 4f, half + 4f }) Beam(m, V(-hx * 0.6f, h + 0.7f, z), V(hx * 0.6f, h + 0.7f, z), 0.5f, color);
            if (lod == 2) return;
            var random = new CityRandom((int)(item.Variant >> 8), CityStream.Detail, 3);
            float tz = (float)random.Range(-half * 0.6, half * 0.6), drop = (float)random.Range(4.5, h - 3);
            Solid(m, -hx * 0.7f, h + 1.4f, tz - 2f, hx * 0.7f, h + 2.8f, tz + 2f, Palette.Charcoal, CityGen.Surface.Metal);
            Solid(m, -hx * 0.55f, h - 2.4f, tz + 0.4f, -hx * 0.55f + 2f, h, tz + 2.4f, Palette.Cream, CityGen.Surface.PaintArch);
            m.Panel(MeshData.Wall(3, -hx * 0.55f + 1f, tz + 1.4f, 2f, 2f), 0.2f, h - 1.6f, 1.8f, h - 0.5f, Palette.GlassDeep, CityGen.Surface.Lamp);
            foreach (float x in new[] { -2.4f, 2.4f }) Rod(m, V(x * 0.4f, drop + 0.5f, tz), V(x * 0.4f, h + 1.4f, tz), 0.06f, 3, Palette.Charcoal, CityGen.Surface.Metal);
            Solid(m, -3f, drop, tz - 1.2f, 3f, drop + 0.5f, tz + 1.2f, Palette.Ochre, CityGen.Surface.Metal);
            if (lod > 0) return;
            // Walkway rails on the girders, lattice on the legs and the stairs.
            foreach (float x in new[] { -hx * 0.6f - 0.35f, hx * 0.6f + 0.35f })
            {
                Beam(m, V(x, h + 2.4f, -half - 4f), V(x, h + 2.4f, half + 4f), 0.08f, Palette.Charcoal);
                for (float z = -half - 4f; z <= half + 4f; z += 3f) Beam(m, V(x, h + 1.4f, z), V(x, h + 2.4f, z), 0.08f, Palette.Charcoal);
            }
            foreach (float z in new[] { -half, half })
                Beam(m, V(-hx, 1.2f, z), V(hx * 0.75f, h * 0.55f, z), 0.2f, color);
            Beam(m, V(hx + 0.2f, 0, half), V(hx * 0.62f, h, half + 0.9f), 0.3f, Palette.Charcoal);
        }

        /// <summary>Materials: 0 steel racks, 1 sawn timber, 2 pipe bundles, 3 aggregate bins, 4 drums and pallets, 5 coils.</summary>
        static void BuildStorage(MeshData m, SiteItem item, int lod, ref CityRandom random)
        {
            if (lod == 2) return;
            float w = (float)item.W, d = (float)item.D, hw = w * 0.5f, hd = d * 0.5f;
            int style = Style(item);
            if (lod == 1)
            {
                if (style == 3)
                    for (float x = -hw; x < hw - 4f; x += 6f) Cyl(m, x + 3f, 0, 0, 2.5f, 0.3f, 2.2f, 5, item.Color, CityGen.Surface.Matte);
                else Bx(m, -hw + 0.5f, 0, -hd + 0.5f, hw - 0.5f, style == 0 ? 3.5f : 1.6f, hd - 0.5f, item.Color, CityGen.Surface.Metal);
                return;
            }
            switch (style)
            {
                case 0:
                    for (float z = -hd + 0.8f; z < hd - 0.5f; z += 3f)
                    {
                        for (float x = -hw; x <= hw + 0.1f; x += w / Math.Max(1, (int)(w / 3.5f)))
                            Beam(m, V(x, 0, z), V(x, 4f, z), 0.18f, Palette.Ochre);
                        foreach (float y in new[] { 0.4f, 1.8f, 3.2f })
                        {
                            Beam(m, V(-hw, y, z), V(hw, y, z), 0.14f, Palette.Ochre);
                            for (float x = -hw + 0.4f; x < hw - 1.6f; x += 2.2f)
                                if (random.Chance(0.7))
                                    Solid(m, x, y, z - 0.6f, x + 1.6f, y + (float)random.Range(0.35, 1.1), z + 0.6f, Pick(ref random, Palette.Steel, Palette.DarkTimber, Palette.Bronze, Palette.DustyBlue), CityGen.Surface.Metal);
                        }
                    }
                    break;
                case 1:
                    for (float x = -hw; x < hw - 3f; x += 3.6f)
                        for (float z = -hd; z < hd - 1.4f; z += 1.8f)
                        {
                            int layers = random.Int(1, 4);
                            for (int k = 0; k < layers; k++)
                            {
                                Solid(m, x, k * 0.55f + 0.14f, z, x + 3.2f, k * 0.55f + 0.55f, z + 1.4f, k % 2 == 0 ? Palette.Ochre : Palette.Butter, CityGen.Surface.Wood);
                                Bx(m, x + 0.4f, k * 0.55f, z, x + 0.6f, k * 0.55f + 0.14f, z + 1.4f, Palette.DarkTimber, CityGen.Surface.Wood, false);
                            }
                        }
                    break;
                case 2:
                    for (float z = -hd + 1.5f; z < hd - 1f; z += 3f)
                    {
                        int color = Pick(ref random, Palette.Steel, Palette.Bronze, Palette.TowerStone, Palette.CopperPatina);
                        float r = (float)random.Range(0.25, 0.55);
                        for (int layer = 0; layer < 3; layer++)
                            for (int i = 0; i < 4 - layer; i++)
                            {
                                float oz = (i - (3 - layer) * 0.5f) * r * 2f, y = r + layer * r * 1.75f;
                                Rod(m, V(-hw + 0.5f, y, z + oz), V(hw - 0.5f, y, z + oz), r, 6, color, CityGen.Surface.Metal, true);
                            }
                    }
                    break;
                case 3:
                {
                    int bins = Math.Max(1, (int)(w / 5f));
                    float bw = w / bins;
                    Bx(m, -hw, 0, hd - 0.4f, hw, 2.2f, hd, Palette.TowerConcrete, CityGen.Surface.Concrete);
                    for (int i = 0; i <= bins; i++)
                    {
                        float x = -hw + bw * i;
                        Bx(m, x - 0.2f, 0, -hd, x + 0.2f, 2.2f, hd - 0.4f, Palette.TowerConcrete, CityGen.Surface.Concrete);
                        if (i == bins) continue;
                        int stuff = Pick(ref random, Palette.Ochre, Palette.DarkStone, Palette.Limestone, Palette.BrickBrown, Palette.Charcoal);
                        Cyl(m, x + bw * 0.5f, 0, hd * 0.2f, Math.Min(bw, d) * 0.46f, 0.15f, (float)random.Range(1.2, 2.6), 9, stuff, CityGen.Surface.Matte, false);
                    }
                    break;
                }
                case 4:
                    for (float x = -hw + 0.7f; x < hw - 0.6f; x += 1.5f)
                        for (float z = -hd + 0.7f; z < hd - 0.6f; z += 1.5f)
                        {
                            double pick = random.Value();
                            if (pick < 0.35)
                                Cyl(m, x, 0, z, 0.45f, 0.45f, 1.1f, 8, Pick(ref random, Palette.DustyBlue, Palette.BrickRed, Palette.Sage, Palette.Charcoal), CityGen.Surface.Metal);
                            else if (pick < 0.65)
                            {
                                Bx(m, x - 0.6f, 0, z - 0.6f, x + 0.6f, 0.18f, z + 0.6f, Palette.DarkTimber, CityGen.Surface.Wood);
                                Bx(m, x - 0.55f, 0.18f, z - 0.55f, x + 0.55f, (float)random.Range(0.7, 1.7), z + 0.55f, Pick(ref random, Palette.Ochre, Palette.Butter, Palette.Cream), CityGen.Surface.Wood);
                            }
                        }
                    break;
                default:
                    for (float x = -hw + 1.2f; x < hw - 1f; x += 2.6f)
                        for (float z = -hd + 1f; z < hd - 0.8f; z += 2.4f)
                        {
                            float r = (float)random.Range(0.55, 0.95);
                            Rod(m, V(x, r, z - 0.6f), V(x, r, z + 0.6f), r, 10, Pick(ref random, Palette.Steel, Palette.Bronze, Palette.TowerConcrete), CityGen.Surface.Metal, true);
                            Rod(m, V(x, r, z - 0.62f), V(x, r, z + 0.62f), r * 0.32f, 6, Palette.Charcoal, CityGen.Surface.Matte, true);
                        }
                    break;
            }
        }

        /// <summary>Yard equipment: 0 forklift, 1 skip, 2 compressor set, 3 cable drums, 4 portable cabins.</summary>
        static void BuildEquipment(MeshData m, SiteItem item, int lod, ref CityRandom random)
        {
            if (lod == 2) return;
            float hw = (float)item.W * 0.5f, hd = (float)item.D * 0.5f;
            int color = item.Color;
            switch (Style(item))
            {
                case 0:
                    Solid(m, -0.7f, 0.35f, -0.4f, 0.7f, 1.3f, 1.5f, color, CityGen.Surface.PaintVehicle);
                    foreach (float x in new[] { -0.6f, 0.6f })
                    {
                        Beam(m, V(x, 1.3f, 0f), V(x, 2.4f, 0f), 0.1f, Palette.Charcoal);
                        Beam(m, V(x, 1.3f, 1.2f), V(x, 2.4f, 1.2f), 0.1f, Palette.Charcoal);
                        Beam(m, V(x * 0.6f, 0.1f, -0.55f), V(x * 0.6f, 3f, -0.55f), 0.14f, Palette.Charcoal);
                        Solid(m, x * 0.6f - 0.08f, 0.15f, -1.7f, x * 0.6f + 0.08f, 0.25f, -0.5f, Palette.Steel, CityGen.Surface.Metal);
                        if (lod == 0) { Wheel(m, x, 0.38f, -0.2f, 0.38f, 0.3f, true); Wheel(m, x, 0.3f, 1.15f, 0.3f, 0.26f, true); }
                    }
                    Solid(m, -0.7f, 2.4f, -0.1f, 0.7f, 2.5f, 1.3f, Palette.Charcoal, CityGen.Surface.Metal);
                    break;
                case 1:
                    m.Box(0, 0.15f, 0, hw * 2 - 1.2f, 0.5f, hd * 2 - 0.6f, Palette.DarkStone, CityGen.Surface.Metal);
                    foreach (float z in new[] { -hd + 0.2f, hd - 0.35f }) Solid(m, -hw + 0.4f, 0.65f, z, hw - 0.4f, 1.7f, z + 0.15f, color, CityGen.Surface.Metal);
                    foreach (float x in new[] { -hw + 0.4f, hw - 0.55f }) Solid(m, x, 0.65f, -hd + 0.35f, x + 0.15f, 1.7f, hd - 0.35f, color, CityGen.Surface.Metal);
                    if (lod == 0)
                        for (int i = 0; i < 7; i++)
                        {
                            float x = (float)random.Range(-hw + 0.8, hw - 1.4), z = (float)random.Range(-hd + 0.5, hd - 1.2);
                            Solid(m, x, 0.65f, z, x + 0.7f, (float)random.Range(1.1, 2.1), z + 0.6f, Pick(ref random, Palette.Bronze, Palette.Steel, Palette.DarkTimber), CityGen.Surface.Metal);
                        }
                    break;
                case 2:
                    Bx(m, -hw, 0, -hd, hw, 0.3f, hd, Palette.Ashlar, CityGen.Surface.Concrete);
                    Bx(m, -hw + 0.4f, 0.3f, -hd + 0.4f, 0.2f, 1.9f, hd - 0.4f, color, CityGen.Surface.Metal);
                    Rod(m, V(0.5f, 1f, 0), V(hw - 0.4f, 1f, 0), 0.7f, lod == 0 ? 10 : 6, Palette.Steel, CityGen.Surface.Metal, true);
                    Cyl(m, -hw * 0.45f, 1.9f, 0, 0.18f, 0.18f, 1.4f, 6, Palette.Charcoal, CityGen.Surface.Metal);
                    break;
                case 3:
                    for (float x = -hw + 0.9f; x < hw - 0.5f; x += 2f)
                    {
                        float r = (float)random.Range(0.6, 0.95);
                        foreach (float z in new[] { -0.55f, 0.55f }) Rod(m, V(x, r, z - 0.06f), V(x, r, z + 0.06f), r, lod == 0 ? 10 : 6, Palette.Ochre, CityGen.Surface.Wood, true);
                        Rod(m, V(x, r, -0.5f), V(x, r, 0.5f), r * 0.55f, lod == 0 ? 8 : 4, color, CityGen.Surface.Rubber);
                    }
                    break;
                default:
                    for (int k = 0; k < 2; k++)
                    {
                        Solid(m, -hw, k * 2.6f, -hd + k * 0.2f, hw - k * 1.4f, k * 2.6f + 2.5f, hd - 0.2f + k * 0.2f, k == 0 ? color : Palette.TowerStone, CityGen.Surface.Metal);
                        var f = MeshData.Wall(0, -k * 0.7f, k * 0.2f - 0.1f, hw * 2 - k * 1.4f, hd * 2 - 0.2f);
                        if (lod == 0) m.Windows(f, k * 2.6f, 1, 2.5f, 1.9f, 0.55f, 0.4f, Palette.GlassSky);
                        else m.Panel(f, 0.5f, k * 2.6f + 1f, f.Length - 0.5f, k * 2.6f + 1.9f, Palette.GlassDeep, CityGen.Surface.Lamp);
                    }
                    if (lod == 0)
                        for (int i = 0; i < 8; i++) Solid(m, hw - 1.4f + i * 0.17f, 2.6f - (i + 1) * 0.32f, -hd, hw - 1.2f + i * 0.17f, 2.7f - (i + 1) * 0.32f, -hd + 1f, Palette.Charcoal, CityGen.Surface.Metal);
                    break;
            }
        }

        static void BuildLightMast(MeshData m, SiteItem item, int lod)
        {
            if (lod == 2) return;
            float h = (float)item.H;
            Cyl(m, 0, 0, 0, 0.28f, 0.14f, h, lod == 0 ? 6 : 4, Palette.Steel, CityGen.Surface.Metal, false);
            Solid(m, -1.3f, h, -0.12f, 1.3f, h + 0.18f, 0.12f, Palette.Charcoal, CityGen.Surface.Metal);
            if (lod > 0) return;
            foreach (float x in new[] { -1.05f, -0.35f, 0.35f, 1.05f })
                Solid(m, x - 0.27f, h - 0.3f, -0.32f, x + 0.27f, h, 0.02f, Palette.WarmGlow, CityGen.Surface.Lamp);
            Bx(m, -0.45f, 0, -0.45f, 0.45f, 0.5f, 0.45f, Palette.Ashlar, CityGen.Surface.Concrete);
        }

        static void BuildLoco(MeshData m, SiteItem item, int lod)
        {
            float hw = (float)item.W * 0.5f, y = RailTop;
            int color = item.Color;
            if (lod == 2)
            {
                Bx(m, -hw + 0.4f, y + 0.6f, -1.3f, hw - 0.4f, y + 3.4f, 1.3f, color, CityGen.Surface.PaintVehicle);
                return;
            }
            Solid(m, -hw + 0.2f, y + 0.9f, -1.45f, hw - 0.2f, y + 1.35f, 1.45f, Palette.Charcoal, CityGen.Surface.Metal);
            Solid(m, -hw + 0.6f, y + 1.35f, -1f, hw - 4.6f, y + 3f, 1f, color, CityGen.Surface.PaintVehicle);
            Solid(m, hw - 4.6f, y + 1.35f, -1.4f, hw - 1.4f, y + 4f, 1.4f, color, CityGen.Surface.PaintVehicle);
            Solid(m, hw - 4.9f, y + 4f, -1.55f, hw - 1.1f, y + 4.25f, 1.55f, Palette.SlateRoof, CityGen.Surface.Metal);
            Solid(m, hw - 1.4f, y + 1.35f, -1f, hw - 0.6f, y + 2.4f, 1f, color, CityGen.Surface.PaintVehicle);
            foreach (int side in new[] { 0, 1, 2, 3 })
            {
                var f = MeshData.Wall(side, hw - 3f, 0, 3.2f, 2.8f);
                m.Panel(f, 0.35f, y + 2.9f, f.Length - 0.35f, y + 3.65f, Palette.GlassDeep, CityGen.Surface.Lamp);
            }
            foreach (float z in new[] { -1.47f, 1.47f })
                Face4(m, V(-hw + 0.2f, y + 1f, z), V(hw - 0.2f, y + 1f, z), V(hw - 0.2f, y + 1.2f, z), V(-hw + 0.2f, y + 1.2f, z), V(0, 0, z), Palette.Butter, CityGen.Surface.PaintVehicle);
            foreach (float end in new[] { -1f, 1f })
            {
                float bx = end * (hw - 2.6f);
                Solid(m, bx - 1.5f, y + 0.35f, -0.9f, bx + 1.5f, y + 0.9f, 0.9f, Palette.DarkStone, CityGen.Surface.Metal);
                if (lod > 0) continue;
                foreach (float ax in new[] { -1f, 1f })
                    foreach (float z in new[] { -0.75f, 0.75f }) Wheel(m, bx + ax, y + 0.5f, z, 0.5f, 0.14f, false);
                foreach (float z in new[] { -0.8f, 0.8f })
                    Rod(m, V(end * (hw - 0.25f), y + 1.1f, z), V(end * (hw + 0.05f), y + 1.1f, z), 0.2f, 8, Palette.Steel, CityGen.Surface.Metal, true);
            }
            if (lod > 0) return;
            Cyl(m, -hw + 2.4f, y + 3f, 0, 0.32f, 0.26f, 0.8f, 8, Palette.Charcoal, CityGen.Surface.Metal);
            for (float x = -hw + 1.5f; x < hw - 5.5f; x += 1.3f)
                foreach (float z in new[] { -1.02f, 1.02f })
                    Face4(m, V(x, y + 1.7f, z), V(x + 0.7f, y + 1.7f, z), V(x + 0.7f, y + 2.7f, z), V(x, y + 2.7f, z), V(0, 0, z), Palette.Charcoal, CityGen.Surface.Metal);
            foreach (float z in new[] { -1.4f, 1.4f })
            {
                Beam(m, V(-hw + 0.4f, y + 2.3f, z), V(hw - 4.6f, y + 2.3f, z), 0.07f, Palette.Butter);
                for (float x = -hw + 0.4f; x < hw - 4.6f; x += 2f) Beam(m, V(x, y + 1.35f, z), V(x, y + 2.3f, z), 0.07f, Palette.Butter);
            }
        }

        static void BuildBufferStop(MeshData m, SiteItem item, int lod)
        {
            if (lod == 2) return;
            Solid(m, -0.25f, RailTop + 0.7f, -1.4f, 0.25f, RailTop + 1.2f, 1.4f, Palette.BrickRed, CityGen.Surface.Metal);
            foreach (float z in new[] { -0.75f, 0.75f })
            {
                Beam(m, V(0, RailTop, z), V(0, RailTop + 0.8f, z), 0.25f, Palette.Charcoal);
                Beam(m, V(1.6f, RailTop, z), V(0, RailTop + 0.8f, z), 0.2f, Palette.Charcoal);
            }
        }
    }
}
