using System;

namespace TerribleTransit.CityGen
{
    /// <summary>The civic palaces: museum, library, university, town hall and opera.</summary>
    public static partial class Arch
    {
        /// <summary>Rows of windows on the flanks and rear of a rectangular body.</summary>
        static void MoSidesAndRear(MeshData m, float x0, float z0, float x1, float z1, float v0, float v1, float spacing, float fill, int shape, int trim, bool near)
        {
            if (x1 - x0 < 1f || z1 - z0 < 1f) return;
            foreach (var f in new[] { MoRight(x1, z0, z1 - z0), MoLeft(x0, z1, z1 - z0), MoBack(x1, z1, x1 - x0) })
            {
                if (near) MoWindows(m, f, 0.4f, f.Length - 0.4f, MoCount(f.Length, spacing, 1, 16), v0, v1, fill, shape, trim, true);
                else m.Panel(f, 1f, v0 + 0.2f, f.Length - 1f, v1 - 0.2f, MoGlass, Surface.Lamp);
            }
        }

        // ================================================================ national museum

        static void MoMuseum(MeshData m, BuildingSpec s, float w, float d, float h, bool near)
        {
            int wall = s.Wall, roof = s.RoofColor, trim = Palette.Ashlar, gold = Palette.Bronze;
            float hw = w * 0.5f, hd = d * 0.5f;
            float zf = -hd + MoMin(6.5f, d * 0.2f), zb = hd - 0.8f, xe = hw - 0.8f;
            float fy = h * 0.17f, ew = h * 0.5f, ph = w * 0.19f, zc = zf - MoMin(2.6f, d * 0.08f);

            // rusticated basement, main storeys, the middle set back behind the portico
            MoBox(m, -xe, -0.3f, zf, xe, fy, zb, trim);
            MoBox(m, -xe, fy, zf, -ph, ew, zb, wall);
            MoBox(m, ph, fy, zf, xe, ew, zb, wall);
            MoBox(m, -ph, fy, zf + 1.2f, ph, ew, zb, wall);
            MoCornice(m, -xe, zf, xe, zb, fy - 0.35f, 0.35f, 0.3f, Palette.DarkStone);
            MoCornice(m, -xe, zf, xe, zb, ew, 0.55f, 0.45f, trim);

            var inner = MoFront(-ph, zf, ph * 2f);
            float doorTop = fy + (ew - fy) * 0.72f;
            var doors = MoRow(1f, ph * 2f - 1f, 3, 0.52f, fy, doorTop - ph * 0.15f, MoRound);
            if (near)
            {
                MoFacade(m, inner, fy, ew, 1.2f, wall, Surface.Stone, trim, Palette.DarkTimber, Surface.Wood, doors, 10);
                foreach (var o in doors)
                {
                    var at = MoFront(-ph + o.U - o.Half, zf + 1.2f, o.Half * 2f);
                    MoDisc(m, at, o.Half, o.Spring, o.Half * 0.85f, 10, MoGlass, Surface.Lamp, 0.07f);
                    MoStroke(m, at, o.Half, fy, o.Half, o.Spring, 0.14f, gold, 0.09f, Surface.Metal);
                }
            }
            else
            {
                m.Panel(inner, 0f, fy, ph * 2f, ew, wall, Surface.Stone, 0f);
                foreach (var o in doors) MoFill(m, inner, o, -0.1f, MoGlass, Surface.Lamp, 3);
            }

            // the grand stair, the portico of six giant columns and its pediment
            int steps = near ? 14 : 4;
            float run = MoMin(0.32f, (zc - 0.9f + hd + 0.4f) / 14f);
            float stairEnd = -hd - 0.4f + 14 * run;
            MoStairs(m, 0f, -hd - 0.4f, ph * 2f + 1.6f, steps, fy / steps, 14 * run / steps, trim);
            MoBox(m, -ph - 0.8f, -0.3f, stairEnd, ph + 0.8f, fy, zf, trim);
            float colTop = ew - 1.2f, r = MoMin(0.68f, ph * 0.08f);
            for (int i = 0; i < 6; i++)
            {
                float x = -ph + 0.9f + (ph * 2f - 1.8f) * i / 5f;
                if (near) MoColumn(m, x, zc, fy, colTop, r, Palette.Cream, 10);
                else MoBox(m, x - r * 0.8f, fy, zc - r * 0.8f, x + r * 0.8f, colTop, zc + r * 0.8f, Palette.Cream);
            }
            MoSlab(m, -ph - 0.5f, colTop, zc - 0.9f, ph + 0.5f, ew + 0.9f, zf + 0.3f, trim);
            float rise = h * 0.11f, pz = zc - 0.95f, top = ew + 0.9f;
            MoPediment(m, 0f, pz, top, ph * 2f + 1.3f, rise, zf - pz + 1.6f, trim, roof, Palette.Cream);
            if (near)
            {
                var tym = MoFront(-ph, pz, ph * 2f);
                for (int i = -4; i <= 4; i++)
                {
                    float height = rise * 0.56f * (1f - Math.Abs(i) / 5.2f);
                    m.Ledge(tym, ph + i * ph * 0.14f - 0.28f, top + 0.3f, ph + i * ph * 0.14f + 0.28f, top + 0.3f + height, 0.2f, gold, Surface.Metal);
                }
                m.Sill(tym, -0.3f, colTop + 0.55f, ph * 2f + 0.3f, colTop + 0.8f, 1.1f, Palette.Cream, Surface.Stone);
                MoFigure(m, 0f, top + rise - 0.1f, pz + 0.5f, 3.2f, gold);
                MoFigure(m, -ph, top, pz + 0.6f, 2.1f, Palette.CopperPatina);
                MoFigure(m, ph, top, pz + 0.6f, 2.1f, Palette.CopperPatina);
                for (int side = -1; side <= 1; side += 2)
                {
                    // guardian lions, very much simplified, on the cheek walls of the stair
                    float x = side * (ph + 1.7f);
                    MoBox(m, x - 0.8f, -0.3f, -hd + 0.2f, x + 0.8f, 2.1f, stairEnd, trim);
                    MoBox(m, x - 0.45f, 2.1f, -hd + 0.9f, x + 0.45f, 2.75f, -hd + 2.6f, gold, Surface.Metal);
                    MoBox(m, x - 0.4f, 2.75f, -hd + 0.8f, x + 0.4f, 3.55f, -hd + 1.5f, gold, Surface.Metal);
                    MoLampPost(m, side * (ph - 0.4f), fy, stairEnd + 0.4f, 3f);
                }
            }

            // wings: a rusticated base, a tall order with arched windows, a small attic storey
            float pw = MoMin(8.4f, (xe - ph) * 0.55f);
            for (int side = -1; side <= 1; side += 2)
            {
                float a = side < 0 ? -xe + pw : ph, b = side < 0 ? -ph : xe - pw;
                if (b - a < 2f) continue;
                var f = MoFront(a, zf, b - a);
                int n = MoCount(f.Length, 3.1f, 2, 5);
                if (near)
                {
                    MoWindows(m, f, 0.3f, f.Length - 0.3f, n, 1.2f, fy - 1f, 0.45f, MoRound, Palette.Cream, true);
                    MoWindows(m, f, 0.3f, f.Length - 0.3f, n, fy + 0.8f, fy + (ew - fy) * 0.62f, 0.5f, MoRound, trim, true);
                    MoWindows(m, f, 0.3f, f.Length - 0.3f, n, fy + (ew - fy) * 0.72f, ew - 0.5f, 0.45f, MoFlat, trim, true);
                    for (int i = 0; i <= n; i++)
                    {
                        float u = MoClamp(0.3f + (f.Length - 0.6f) * i / n, 0.3f, f.Length - 0.3f);
                        m.Ledge(f, u - 0.26f, fy, u + 0.26f, ew, 0.22f, Palette.Cream, Surface.Stone);
                    }
                    for (int k = 1; k <= 3; k++) MoStroke(m, f, 0f, fy * k * 0.24f, f.Length, fy * k * 0.24f, 0.1f, Palette.DarkStone, 0.03f);
                    MoBalustrade(m, MoFront(a, zf - 0.2f, b - a), 0f, b - a, ew + 0.55f, 1.1f, trim, true);
                }
                else m.Panel(f, 0.6f, fy + 0.8f, f.Length - 0.6f, ew - 1f, MoGlass, Surface.Lamp);
                m.Frustum((a + b) * 0.5f, ew + 0.55f, (zf + 1.6f + zb - 0.6f) * 0.5f, b - a, zb - zf - 2.2f, h * 0.08f, MoMin(2f, (b - a) * 0.35f), roof, roof);
            }
            MoSidesAndRear(m, -xe, zf, xe, zb, fy + 0.8f, ew - 0.8f, 3.6f, 0.45f, MoRound, trim, near);

            // four corner pavilions with tall curved caps
            for (int ix = -1; ix <= 1; ix += 2)
                for (int iz = 0; iz < 2; iz++)
                {
                    float x = ix * (xe - pw * 0.5f + 0.25f), z0 = iz == 0 ? zf - 0.6f : zb - pw, z1 = z0 + pw, cz = (z0 + z1) * 0.5f;
                    float x0 = x - pw * 0.5f, x1 = x + pw * 0.5f, top2 = h * 0.58f;
                    MoBox(m, x0, fy - 0.05f, z0, x1, top2, z1, wall);
                    if (iz == 0) MoBox(m, x0, -0.3f, z0, x1, fy - 0.05f, zf, trim);
                    MoCornice(m, x0, z0, x1, z1, top2, 0.5f, 0.3f, trim);
                    m.Frustum(x, top2 + 0.5f, cz, pw, pw, h * 0.12f, pw * 0.14f, roof, roof, Surface.Metal);
                    m.Frustum(x, top2 + 0.5f + h * 0.12f, cz, pw * 0.72f, pw * 0.72f, h * 0.06f, pw * 0.26f, roof, gold, Surface.Metal);
                    MoFinial(m, x, top2 + 0.5f + h * 0.18f, cz, top2 + 0.5f + h * 0.27f, gold);
                    var f = iz == 0 ? MoFront(x0, z0, pw) : MoBack(x1, z1, pw);
                    var flank = ix > 0 ? MoRight(x1, z0, pw) : MoLeft(x0, z1, pw);
                    foreach (var face in new[] { f, flank })
                    {
                        if (near)
                        {
                            MoWindows(m, face, 0.8f, pw - 0.8f, 2, fy + 0.8f, fy + (ew - fy) * 0.62f, 0.5f, MoRound, trim, true);
                            MoWindow(m, face, pw * 0.5f, ew - 2.2f, top2 - 0.5f, pw * 0.17f, MoRound, trim, true);
                            for (int k = 0; k <= 1; k++) m.Ledge(face, k * (pw - 0.6f), fy, k * (pw - 0.6f) + 0.6f, top2, 0.18f, Palette.Cream, Surface.Stone);
                        }
                        else m.Panel(face, 1.2f, fy + 1f, pw - 1.2f, top2 - 1.5f, MoGlass, Surface.Lamp);
                    }
                }

            // the great dome on its square attic and windowed drum
            float zm = (zf + zb) * 0.5f + 1f, half = MoMin(w * 0.15f, d * 0.27f), sq = h * 0.61f;
            MoBox(m, -half, ew, zm - half, half, sq, zm + half, wall);
            MoCornice(m, -half, zm - half, half, zm + half, sq, 0.5f, 0.35f, trim);
            float rd = half - 0.6f, drumTop = h * 0.72f;
            int sides = near ? 16 : 10;
            MoDrum(m, 0f, zm, sq + 0.5f, drumTop, rd, sides, wall, Surface.Stone);
            MoDrum(m, 0f, zm, drumTop, drumTop + 0.45f, rd + 0.35f, sides, trim, Surface.Stone);
            if (near)
                for (int i = 0; i < sides; i++)
                {
                    var ring = MoRing(0f, zm, rd, rd, sides);
                    var f = MoRingFace(ring, i);
                    float len = f.Length;
                    MoWindow(m, f, len * 0.5f, sq + 0.9f, drumTop - 0.35f, len * 0.22f, MoRound, Palette.Cream, false);
                    MoStroke(m, f, 0.14f, sq + 0.5f, 0.14f, drumTop, 0.26f, Palette.Cream, 0.1f);
                }
            else
                for (int i = 0; i < 4; i++)
                    m.Panel(MeshData.Wall(i, 0f, zm, rd * 1.97f, rd * 1.97f), rd * 0.75f, sq + 0.9f, rd * 1.22f, drumTop - 0.4f, MoGlass, Surface.Lamp);
            float domeTop = h * 0.885f;
            MoDome(m, 0f, zm, drumTop + 0.45f, domeTop, rd + 0.05f, sides, near ? 6 : 3, roof);
            MoRibs(m, 0f, zm, drumTop + 0.45f, domeTop, rd + 0.05f, 8, near ? 6 : 3, 0.42f, gold);
            MoDrum(m, 0f, zm, domeTop - 0.4f, h * 0.935f, rd * 0.2f, 8, Palette.WarmGlow, Surface.Lamp);
            if (near)
                for (int i = 0; i < 8; i++)
                {
                    double a = i * Math.PI / 4.0;
                    MoBox(m, (float)Math.Sin(a) * rd * 0.23f - 0.12f, domeTop - 0.4f, zm + (float)Math.Cos(a) * rd * 0.23f - 0.12f,
                        (float)Math.Sin(a) * rd * 0.23f + 0.12f, h * 0.935f, zm + (float)Math.Cos(a) * rd * 0.23f + 0.12f, gold, Surface.Metal);
                }
            MoDome(m, 0f, zm, h * 0.935f, h * 0.965f, rd * 0.27f, 8, 2, gold);
            MoFinial(m, 0f, h * 0.96f, zm, h - 0.05f, gold);
            if (!near) return;
            for (int ix = -1; ix <= 1; ix += 2)
                for (int iz = -1; iz <= 1; iz += 2)
                {
                    float x = ix * (half - 0.8f), z = zm + iz * (half - 0.8f);
                    MoDrum(m, x, z, sq + 0.5f, sq + 2f, 0.75f, 8, trim, Surface.Stone);
                    MoDome(m, x, z, sq + 2f, sq + 3.2f, 0.85f, 8, 2, roof);
                    MoFinial(m, x, sq + 3.1f, z, sq + 4.2f, gold);
                }
        }

        // ================================================================ city library

        static void MoLibrary(MeshData m, BuildingSpec s, float w, float d, float h, bool near)
        {
            int wall = s.Wall, roof = s.RoofColor, trim = Palette.Limestone, copper = Palette.CopperPatina;
            float hw = w * 0.5f, hd = d * 0.5f;
            float zf = -hd + MoMin(4.4f, d * 0.15f), zb = hd - 0.8f, xe = hw - 0.8f, fy = MoMin(1.8f, h * 0.07f), ew = h * 0.54f;
            float pw = w * 0.16f, half = pw + 1.6f, zp = zf - 1.2f;

            int steps = near ? 9 : 3;
            MoStairs(m, 0f, -hd - 0.4f, half * 2f + 3f, steps, fy / steps, 3.2f / steps, Palette.DarkStone);
            MoBox(m, -half - 1.5f, -0.3f, -hd + 2.8f, half + 1.5f, fy, zf, Palette.DarkStone);
            MoBox(m, -xe, -0.3f, zf, xe, fy, zb, Palette.DarkStone);
            MoBox(m, -xe, fy, zf, -half, ew, zb, wall);
            MoBox(m, half, fy, zf, xe, ew, zb, wall);
            MoBox(m, -half, fy, zp + 2.6f, half, ew, zb, wall);
            MoCornice(m, -xe, zf, -half, zb, ew, 0.5f, 0.35f, trim);
            MoCornice(m, half, zf, xe, zb, ew, 0.5f, 0.35f, trim);

            // the portal: one tall square-headed opening with two giant columns standing in it
            float lintel = h * 0.47f, attic = h * 0.66f;
            var portal = MoFront(-half, zp, half * 2f);
            var hole = new[] { new MoHole(half, pw, fy, lintel, 0f, MoFlat) };
            MoFacade(m, portal, fy, attic, 2.6f, wall, Surface.Stone, trim, Palette.DarkTimber, Surface.Wood, hole, 1, near);
            MoBox(m, -half, ew, zp + 2.6f, half, attic, zp + 3f, wall);   // the frontispiece stands above the roof
            var back = MoFront(-pw, zp + 2.6f, pw * 2f);
            m.Panel(back, 0.5f, fy + 3.6f, pw * 2f - 0.5f, lintel - 0.5f, MoGlass, Surface.Lamp, 0.05f);
            for (int side = -1; side <= 1; side += 2)
                MoColumn(m, side * pw * 0.36f, zp + 0.95f, fy, lintel, MoMin(0.78f, pw * 0.13f), trim, near ? 12 : 4);
            MoSlab(m, -half - 0.4f, attic, zp - 0.4f, half + 0.4f, attic + 0.6f, zp + 3f, trim);
            if (near)
            {
                for (int i = 1; i < 8; i++) MoStroke(m, back, pw * i / 4f, fy + 3.6f, pw * i / 4f, lintel - 0.5f, 0.12f, copper, 0.09f, Surface.Metal);
                for (int i = 1; i < 4; i++) MoStroke(m, back, 0.5f, fy + 3.6f + (lintel - fy - 4.1f) * i / 4f, pw * 2f - 0.5f, fy + 3.6f + (lintel - fy - 4.1f) * i / 4f, 0.12f, copper, 0.1f, Surface.Metal);
                m.Panel(back, pw - 1.3f, fy, pw - 0.06f, fy + 3.2f, Palette.Bronze, Surface.Metal, 0.1f);
                m.Panel(back, pw + 0.06f, fy, pw + 1.3f, fy + 3.2f, Palette.Bronze, Surface.Metal, 0.1f);
                // inscription frieze: a row of bronze "letters"
                for (int i = 0; i < 11; i++)
                {
                    float u = half - pw * 0.8f + i * pw * 0.15f;
                    m.Panel(portal, u, lintel + 1.1f, u + pw * 0.09f, lintel + 2.2f, Palette.Bronze, Surface.Metal, 0.06f);
                }
                m.Ledge(portal, 0f, lintel + 0.45f, half * 2f, lintel + 0.75f, 0.2f, trim, Surface.Stone);
                m.Ledge(portal, 0f, lintel + 2.6f, half * 2f, lintel + 2.9f, 0.3f, trim, Surface.Stone);
                for (int k = 0; k <= 1; k++) m.Ledge(portal, k * (half * 2f - 1f), fy, k * (half * 2f - 1f) + 1f, attic, 0.3f, trim, Surface.Stone);
                for (int side = -1; side <= 1; side += 2) MoLampPost(m, side * (half + 0.7f), fy, -hd + 3.3f, 3.6f);
            }
            // an open book in stone and copper crowns the portal
            float by = attic + 0.6f, bz = zp + 0.6f;
            MoBox(m, -2.6f, by, bz - 0.5f, 2.6f, by + 0.5f, bz + 0.7f, trim);
            for (int side = -1; side <= 1; side += 2)
            {
                P3 a = new P3(0f, by + 0.7f, bz), b = new P3(side * 2.5f, by + 1.6f, bz), c = new P3(side * 2.5f, by + 2.9f, bz + 0.5f), e = new P3(0f, by + 2.1f, bz + 0.5f);
                if (side > 0) { m.Quad(a, e, c, b, Palette.Cream, Surface.Stone); m.Quad(a, b, c, e, copper, Surface.Metal); }
                else { m.Quad(a, b, c, e, Palette.Cream, Surface.Stone); m.Quad(a, e, c, b, copper, Surface.Metal); }
            }

            // wings: stone fins with slit windows between, like books on a shelf
            var faces = new[]
            {
                MoFront(-xe, zf, xe - half), MoFront(half, zf, xe - half),
                MoRight(xe, zf, zb - zf), MoLeft(-xe, zb, zb - zf), MoBack(xe, zb, xe * 2f)
            };
            foreach (var f in faces)
            {
                if (f.Length < 2f) continue;
                int n = MoCount(f.Length - 0.6f, near ? 1.85f : 5.5f, 1, 22);
                float bay = (f.Length - 0.6f) / n;
                for (int i = 0; i < n; i++)
                {
                    float u = 0.3f + bay * (i + 0.5f);
                    m.Panel(f, u - bay * 0.2f, fy + 1.1f, u + bay * 0.2f, ew - 1.3f, MoGlass, Surface.Lamp, 0.04f);
                    if (!near) continue;
                    for (int k = 1; k < 3; k++) MoStroke(m, f, u - bay * 0.2f, fy + 1.1f + (ew - fy - 2.4f) * k / 3f, u + bay * 0.2f, fy + 1.1f + (ew - fy - 2.4f) * k / 3f, 0.22f, trim, 0.08f);
                    m.Panel(f, u - bay * 0.28f, fy + 0.3f, u + bay * 0.28f, fy + 0.8f, trim, Surface.Stone, 0.05f);
                }
                if (!near) continue;
                for (int i = 0; i <= n; i++)
                {
                    float u = 0.3f + bay * i;
                    m.Ledge(f, u - 0.2f, fy, u + 0.2f, ew - 0.7f, 0.42f, trim, Surface.Stone);
                }
                m.Ledge(f, 0f, ew - 0.75f, f.Length, ew - 0.35f, 0.45f, trim, Surface.Stone);
                MoBalustrade(m, f, 0f, f.Length, ew + 0.5f, 0.9f, trim, false);
            }

            // the reading-room rotunda: buttressed drum, clerestory, a wide saucer dome and its lantern
            float zm = (zf + zb) * 0.5f + 1.2f, R = MoMin(d * 0.34f, w * 0.27f), drum = h * 0.74f;
            int sides = near ? 24 : 12;
            MoDrum(m, 0f, zm, ew - 0.1f, ew + 1.2f, R + 0.5f, sides, trim, Surface.Stone);
            MoDrum(m, 0f, zm, ew + 1.2f, drum, R, sides, wall, Surface.Stone);
            var ring = MoRing(0f, zm, R, R, sides);
            for (int i = 0; i < sides; i++)
            {
                var f = MoRingFace(ring, i);
                float len = f.Length;
                MoWindow(m, f, len * 0.5f, ew + 1.7f, drum - 0.45f, len * 0.27f, MoRound, trim, false);
                if (!near) continue;
                m.Ledge(f, -0.15f, ew + 1.2f, 0.15f, drum - 0.5f, 0.7f, trim, Surface.Stone);
                MoSpike(m, ring[i].X * 1.04f, drum - 0.5f, ring[i].Z + (ring[i].Z - zm) * 0.04f, 0.28f, 1.3f, copper);
            }
            MoDrum(m, 0f, zm, drum, drum + 0.55f, R + 0.45f, sides, trim, Surface.Stone);
            float domeTop = h * 0.875f;
            MoRevolve(m, 0f, zm, sides, roof, Surface.Metal, R - 0.1f, drum + 0.55f, R * 0.9f, h * 0.805f, R * 0.66f, h * 0.845f, R * 0.24f, domeTop);
            if (near)
                for (int i = 0; i < 12; i++)
                {
                    double a = (i + 0.5) * Math.PI / 6.0;
                    float sx = (float)Math.Sin(a), sz = (float)Math.Cos(a);
                    float[] rr = { R - 0.1f, R * 0.9f, R * 0.66f, R * 0.24f }, yy = { drum + 0.55f, h * 0.805f, h * 0.845f, domeTop };
                    var across = new P3(sz, 0f, -sx) * 0.2f;
                    for (int k = 0; k < 3; k++)
                    {
                        var p = new P3(sx * (rr[k] + 0.06f), yy[k] + 0.1f, zm + sz * (rr[k] + 0.06f));
                        var q = new P3(sx * (rr[k + 1] + 0.06f), yy[k + 1] + 0.1f, zm + sz * (rr[k + 1] + 0.06f));
                        m.Quad(p - across, p + across, q + across, q - across, copper, Surface.Metal);
                    }
                }
            float lr = R * 0.24f;
            MoDrum(m, 0f, zm, domeTop, h * 0.93f, lr, 8, Palette.WarmGlow, Surface.Lamp);
            if (near)
                for (int i = 0; i < 8; i++)
                {
                    double a = i * Math.PI / 4.0;
                    float x = (float)Math.Sin(a) * lr, z = zm + (float)Math.Cos(a) * lr;
                    MoBox(m, x - 0.16f, domeTop, z - 0.16f, x + 0.16f, h * 0.93f, z + 0.16f, copper, Surface.Metal);
                }
            MoDome(m, 0f, zm, h * 0.93f, h * 0.965f, lr + 0.3f, 8, 2, copper);
            MoFinial(m, 0f, h * 0.96f, zm, h - 0.05f, Palette.Bronze);
        }

        // ================================================================ university

        static void MoUniversity(MeshData m, BuildingSpec s, float w, float d, float h, bool near)
        {
            int wall = s.Wall, roof = s.RoofColor, trim = Palette.Limestone, gold = Palette.Bronze;
            float hw = w * 0.5f, hd = d * 0.5f;
            float zf = -hd + 1.5f, zb = hd - 0.7f, xe = hw - 0.7f;
            float rd = MoMin(w, d) * 0.22f, eave = h * 0.36f, rise = h * 0.19f, pav = rd + 0.8f;

            // four ranges round an open court, each under a steep tiled roof
            float fz = zf + 0.4f;
            MoBox(m, -xe + 0.4f, -0.3f, fz, xe - 0.4f, eave, fz + rd, wall);
            MoBox(m, -xe + 0.4f, -0.3f, zb - 0.4f - rd, xe - 0.4f, eave, zb - 0.4f, wall);
            MoBox(m, -xe + 0.4f, -0.3f, fz + rd, -xe + 0.4f + rd, eave, zb - 0.4f - rd, wall);
            MoBox(m, xe - 0.4f - rd, -0.3f, fz + rd, xe - 0.4f, eave, zb - 0.4f - rd, wall);
            m.Gable(0f, eave, fz + rd * 0.5f, xe * 2f - pav, rd + 0.5f, rise, true, roof, wall);
            m.Gable(0f, eave, zb - 0.4f - rd * 0.5f, xe * 2f - pav, rd + 0.5f, rise, true, roof, wall);
            float sz = (fz + zb - 0.4f) * 0.5f, slen = zb - 0.4f - fz - rd;
            m.Gable(-xe + 0.4f + rd * 0.5f, eave, sz, rd + 0.5f, slen, rise, false, roof, wall);
            m.Gable(xe - 0.4f - rd * 0.5f, eave, sz, rd + 0.5f, slen, rise, false, roof, wall);

            // corner pavilions with tall wedge roofs
            for (int ix = -1; ix <= 1; ix += 2)
                for (int iz = 0; iz < 2; iz++)
                {
                    float x0 = ix < 0 ? -xe : xe - pav, z0 = iz == 0 ? zf : zb - pav, x1 = x0 + pav, z1 = z0 + pav;
                    float cx = (x0 + x1) * 0.5f, cz = (z0 + z1) * 0.5f, ph = h * 0.45f, ridge = h * 0.71f;
                    MoBox(m, x0, -0.3f, z0, x1, ph, z1, wall);
                    MoCornice(m, x0, z0, x1, z1, ph, 0.45f, 0.35f, trim);
                    m.Frustum(cx, ph + 0.45f, cz, pav + 0.3f, pav + 0.3f, ridge - ph - 0.45f, pav * 0.38f, roof, Palette.CopperPatina);
                    MoBox(m, cx - 0.55f, ridge, cz - 0.55f, cx + 0.55f, ridge + 1.3f, cz + 0.55f, Palette.WarmGlow, Surface.Lamp, false);
                    MoSpike(m, cx, ridge + 1.3f, cz, 0.85f, h * 0.08f, Palette.CopperPatina);
                    var f = iz == 0 ? MoFront(x0, z0, pav) : MoBack(x1, z1, pav);
                    var g = ix > 0 ? MoRight(x1, z0, pav) : MoLeft(x0, z1, pav);
                    foreach (var face in new[] { f, g })
                    {
                        if (near)
                        {
                            for (int k = 0; k < 3; k++)
                                MoWindows(m, face, 0.7f, pav - 0.7f, 3, 1f + k * (ph - 1f) / 3f, 1f + k * (ph - 1f) / 3f + ph * 0.19f, 0.45f, k == 1 ? MoRound : MoFlat, trim, true);
                            for (int k = 0; k <= 1; k++) m.Ledge(face, k * (pav - 0.55f), 0f, k * (pav - 0.55f) + 0.55f, ph, 0.18f, trim, Surface.Stone);
                        }
                        else m.Panel(face, 1f, 1.5f, pav - 1f, ph - 1.2f, MoGlass, Surface.Lamp);
                    }
                }

            // gatehouse: the arched passage, the old oriel window, the clock stage and the onion-domed tower
            float tw = rd * 1.06f, th = tw * 0.5f, tz = zf - 0.7f, tb = h * 0.6f, tzb = tz + tw;
            float arch = tw * 0.25f, spring = h * 0.11f, depth = 2.8f;
            MoBox(m, -th, -0.3f, tz + depth, th, tb, tzb, wall);
            var gate = MoFront(-th, tz, tw);
            var passage = new[] { new MoHole(th, arch, 0.45f, spring, arch) };
            if (near)
            {
                MoStairs(m, 0f, -hd - 0.4f, tw * 0.8f, 3, 0.15f, 0.3f, trim);
                MoBox(m, -arch, -0.3f, -hd + 0.5f, arch, 0.45f, tz + depth, trim);
                MoBox(m, -th, -0.3f, tz, -arch, 0.45f, tz + depth, Palette.DarkStone);
                MoBox(m, arch, -0.3f, tz, th, 0.45f, tz + depth, Palette.DarkStone);
                MoFacade(m, gate, 0.45f, tb, depth, wall, Surface.Stone, trim, Palette.DarkTimber, Surface.Wood, passage, 10);
                MoArchivolt(m, gate, new MoHole(th, arch + 0.55f, 0.45f, spring, arch + 0.55f), 0.35f, 0.16f, Palette.DarkStone, 12);
                var door = MoFront(-arch, tz + depth, arch * 2f);
                MoStroke(m, door, arch, 0.45f, arch, spring + arch, 0.12f, gold, 0.06f, Surface.Metal);
                for (int k = -1; k <= 1; k += 2) MoDisc(m, door, arch + k * 0.35f, 2.2f, 0.18f, 8, gold, Surface.Metal, 0.08f);
                MoLampPost(m, -arch - 0.9f, 0.45f, tz - 0.3f, 3.2f);
                MoLampPost(m, arch + 0.9f, 0.45f, tz - 0.3f, 3.2f);
            }
            else
            {
                MoBox(m, -th, -0.3f, tz, th, tb, tz + depth, wall);
                MoFill(m, gate, passage[0], -0.1f, Palette.DarkTimber, Surface.Wood, 3);
            }
            // the oriel
            float o0 = spring + arch + 1.1f, o1 = o0 + h * 0.15f, ow = tw * 0.19f, oz = tz - 0.85f;
            P3[] bay = { new P3(-ow * 1.5f, 0f, tz + 0.05f), new P3(-ow * 0.7f, 0f, oz), new P3(ow * 0.7f, 0f, oz), new P3(ow * 1.5f, 0f, tz + 0.05f) };
            for (int i = 0; i < 3; i++)
            {
                P3 a = bay[i], b = bay[i + 1];
                m.Quad(MoAt(a, o0), MoAt(a, o1), MoAt(b, o1), MoAt(b, o0), trim, Surface.Stone);
                float len = (float)Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Z - a.Z) * (b.Z - a.Z));
                var along = new P3((b.X - a.X) / len, 0f, (b.Z - a.Z) / len);
                var f = new Face(a, along, new P3(along.Z, 0f, -along.X), len);
                MoWindow(m, f, len * 0.5f, o0 + 0.6f, o1 - 0.5f, len * 0.3f, MoPointedArch, gold, near);
                m.Tri(MoAt(a, o0), MoAt(b, o0), new P3(0f, o0 - 1.5f, tz + 0.05f), trim, Surface.Stone);
                m.Tri(MoAt(a, o1), new P3(0f, o1 + h * 0.08f, tz + 0.05f), MoAt(b, o1), Palette.CopperPatina, Surface.Metal);
            }
            MoCornice(m, -th, tz, th, tzb, tb, 0.55f, 0.35f, trim);
            float tcz = (tz + tzb) * 0.5f;
            var clocks = new[] { MoFront(-th, tz, tw), MoRight(th, tz, tw), MoLeft(-th, tzb, tw), MoBack(th, tzb, tw) };
            foreach (var f in clocks)
            {
                MoClock(m, f, th, tb - h * 0.065f, h * 0.048f, near);
                if (!near) continue;
                for (int k = 0; k <= 1; k++) m.Ledge(f, k * (tw - 0.6f), eave, k * (tw - 0.6f) + 0.6f, tb, 0.2f, trim, Surface.Stone);
            }
            for (int ix = -1; ix <= 1; ix += 2)
                for (int iz = -1; iz <= 1; iz += 2)
                {
                    float x = ix * (th - 0.55f), z = tcz + iz * (th - 0.55f);
                    MoDrum(m, x, z, tb + 0.55f, tb + 2.2f, 0.55f, 6, trim, Surface.Stone);
                    MoCone(m, MoRing(x, z, 0.7f, 0.7f, 6), tb + 2.2f, x, z, tb + 4.6f, Palette.CopperPatina, Surface.Metal);
                }
            float belf = h * 0.73f, br = th * 0.72f;
            MoDrum(m, 0f, tcz, tb + 0.55f, belf, br, 8, wall, Surface.Stone);
            for (int i = 0; i < 4; i++)
                MoWindow(m, MeshData.Wall(i, 0f, tcz, br * 1.85f, br * 1.85f), br * 0.925f, tb + 1.2f, belf - 0.6f, br * 0.24f, MoRound, trim, near, Palette.Charcoal);
            MoDrum(m, 0f, tcz, belf, belf + 0.4f, br + 0.4f, 8, trim, Surface.Stone);
            int sides = near ? 12 : 8;
            MoRevolve(m, 0f, tcz, sides, Palette.CopperPatina, Surface.Metal,
                br * 0.9f, belf + 0.4f, br * 1.12f, h * 0.775f, br * 1.02f, h * 0.805f, br * 0.6f, h * 0.838f, br * 0.3f, h * 0.855f);
            MoDrum(m, 0f, tcz, h * 0.855f, h * 0.895f, br * 0.3f, 8, Palette.WarmGlow, Surface.Lamp);
            MoRevolve(m, 0f, tcz, 8, Palette.CopperPatina, Surface.Metal, br * 0.42f, h * 0.895f, br * 0.48f, h * 0.912f, br * 0.2f, h * 0.935f, 0.12f, h * 0.95f);
            MoFinial(m, 0f, h * 0.945f, tcz, h - 0.05f, gold);

            // the front: two storeys of baroque windows either side of the gate, dormers above
            for (int side = -1; side <= 1; side += 2)
            {
                float a = side < 0 ? -xe + pav : th, b = side < 0 ? -th : xe - pav;
                if (b - a < 2f) continue;
                var f = MoFront(a, fz, b - a);
                int n = MoCount(f.Length, 3f, 2, 8);
                if (near)
                {
                    MoWindows(m, f, 0.4f, f.Length - 0.4f, n, 1.3f, eave * 0.4f, 0.45f, MoRound, trim, true);
                    MoWindows(m, f, 0.4f, f.Length - 0.4f, n, eave * 0.54f, eave - 1f, 0.5f, MoFlat, trim, true);
                    for (int i = 0; i < n; i++)
                    {
                        float u = 0.4f + (f.Length - 0.8f) * (i + 0.5f) / n;
                        MoPediment(m, a + u, fz - 0.16f, eave - 0.85f, 1.7f, 0.5f, 0.2f, trim, trim, Palette.Cream);
                        // a dormer in the tiles
                        float dy = eave + rise * 0.22f, dz = fz + rd * 0.1f;
                        MoBox(m, a + u - 0.55f, dy, dz, a + u + 0.55f, dy + 1.1f, dz + rd * 0.2f, wall);
                        m.Gable(a + u, dy + 1.1f, dz + rd * 0.1f, 1.35f, rd * 0.22f, 0.7f, false, roof, wall);
                        m.Panel(MoFront(a + u - 0.55f, dz, 1.1f), 0.22f, dy + 0.2f, 0.88f, dy + 0.95f, MoGlass, Surface.Lamp, 0.05f);
                    }
                    m.Ledge(f, 0f, eave * 0.47f, f.Length, eave * 0.47f + 0.25f, 0.18f, trim, Surface.Stone);
                    m.Ledge(f, 0f, eave - 0.35f, f.Length, eave + 0.1f, 0.4f, trim, Surface.Stone);
                }
                else m.Panel(f, 0.8f, 1.5f, f.Length - 0.8f, eave - 1.2f, MoGlass, Surface.Lamp);
            }
            var outer = new[] { MoRight(xe - 0.4f, zf + pav, zb - zf - pav * 2f), MoLeft(-xe + 0.4f, zb - pav, zb - zf - pav * 2f), MoBack(xe - pav, zb - 0.4f, (xe - pav) * 2f) };
            var court = new[]
            {
                MoBack(xe - 0.4f - rd, fz + rd, (xe - 0.4f - rd) * 2f), MoFront(-xe + 0.4f + rd, zb - 0.4f - rd, (xe - 0.4f - rd) * 2f),
                MoRight(-xe + 0.4f + rd, fz + rd, zb - 0.4f - fz - rd * 2f), MoLeft(xe - 0.4f - rd, zb - 0.4f - rd, zb - 0.4f - fz - rd * 2f)
            };
            foreach (var set in new[] { outer, court })
                foreach (var f in set)
                {
                    if (f.Length < 2f) continue;
                    if (near)
                    {
                        int n = MoCount(f.Length, 3.6f, 1, 12);
                        for (int i = 0; i < n; i++)
                        {
                            float u = f.Length * (i + 0.5f) / n;
                            MoWindow(m, f, u, 1.3f, eave * 0.4f, 0.65f, MoRound, trim, false);
                            MoWindow(m, f, u, eave * 0.54f, eave - 1f, 0.65f, MoFlat, trim, false);
                        }
                        m.Sill(f, 0f, eave - 0.3f, f.Length, eave + 0.05f, 0.3f, trim, Surface.Stone);
                    }
                    else m.Panel(f, 0.6f, 1.5f, f.Length - 0.6f, eave - 1.2f, MoGlass, Surface.Lamp);
                }

            // the court: paving, clipped hedges and the founder
            float cx0 = -xe + 0.4f + rd, cx1 = xe - 0.4f - rd, cz0 = fz + rd, cz1 = zb - 0.4f - rd, mz = (cz0 + cz1) * 0.5f;
            m.Quad(new P3(cx0, 0.16f, cz0), new P3(cx0, 0.16f, cz1), new P3(cx1, 0.16f, cz1), new P3(cx1, 0.16f, cz0), Palette.Paving, Surface.Stone);
            if (!near) return;
            MoDrum(m, 0f, mz, 0.16f, 0.6f, 2.4f, 8, trim, Surface.Stone);
            MoBox(m, -0.8f, 0.6f, mz - 0.8f, 0.8f, 2.4f, mz + 0.8f, Palette.DarkStone);
            MoFigure(m, 0f, 2.4f, mz, 3f, Palette.CopperPatina);
            for (int ix = -1; ix <= 1; ix += 2)
                for (int iz = -1; iz <= 1; iz += 2)
                {
                    float x = ix * (cx1 - 4f), z = mz + iz * (cz1 - cz0) * 0.27f;
                    MoBox(m, x - 2.5f, 0.16f, z - 0.6f, x + 2.5f, 0.85f, z + 0.6f, Palette.HedgeGreen, Surface.Vegetation);
                }
        }

        // ================================================================ town hall

        /// <summary>A renaissance stepped gable standing on the eaves, with obelisks on its shoulders.</summary>
        static void MoSteppedGable(MeshData m, float cx, float z0, float y, float width, float height, int wall, int trim, bool near)
        {
            int tiers = near ? 4 : 2;
            for (int i = 0; i < tiers; i++)
            {
                float half = width * 0.5f * (1f - i / (float)(tiers + 0.6f)), a = y + height * i / tiers, b = y + height * (i + 1) / tiers;
                MoBox(m, cx - half, a, z0, cx + half, b, z0 + 0.7f, wall);
                MoSlab(m, cx - half - 0.15f, b - 0.22f, z0 - 0.15f, cx + half + 0.15f, b, z0 + 0.85f, trim);
                if (!near || i == tiers - 1) continue;
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = cx + side * (half - 0.25f);
                    MoSpike(m, x, b, z0 + 0.35f, 0.22f, height * 0.2f, Palette.CopperPatina);
                }
            }
            if (near) MoWindow(m, MoFront(cx - width * 0.5f, z0, width), width * 0.5f, y + height * 0.12f, y + height * 0.48f, width * 0.09f, MoRound, trim, false);
            MoFinial(m, cx, y + height, z0 + 0.35f, y + height + 1.8f, Palette.Bronze);
        }

        static void MoTownHall(MeshData m, BuildingSpec s, float w, float d, float h, bool near)
        {
            int wall = s.Wall, roof = s.RoofColor, trim = Palette.Limestone, gold = Palette.Bronze;
            float hw = w * 0.5f, hd = d * 0.5f;
            float zf = -hd + 1.6f, zb = hd - 0.8f, xe = hw - 0.8f, fy = 0.6f;
            float arc = h * 0.15f, eave = h * 0.37f, rec = MoMin(2.4f, d * 0.12f);
            float tw = w * 0.24f, th = tw * 0.5f, tz = zf - 0.8f;

            if (near) MoStairs(m, 0f, -hd - 0.4f, w - 4f, 4, fy / 4f, 0.3f, Palette.DarkStone);
            MoBox(m, -xe, -0.3f, near ? -hd + 0.8f : -hd + 0.4f, xe, fy, zb, Palette.DarkStone);

            // the loggia under a two-storey hall
            MoBox(m, -xe, fy, zf + rec, xe, arc, zb, Palette.Ashlar, Surface.Stone, false);
            MoBox(m, -xe, arc, zf, xe, eave, zb, wall);
            for (int side = -1; side <= 1; side += 2)
            {
                float a = side < 0 ? -xe : th, b = side < 0 ? -th : xe;
                if (b - a < 2f) continue;
                var f = MoFront(a, zf, b - a);
                var holes = MoRow(0.3f, f.Length - 0.3f, 3, 0.76f, fy, arc * 0.56f, MoRound);
                for (int i = 0; i < holes.Length; i++)
                    if (holes[i].Spring + holes[i].Rise > arc - 0.5f)
                        holes[i] = new MoHole(holes[i].U, holes[i].Half, fy, holes[i].Spring, MoMax(0.3f, arc - 0.5f - holes[i].Spring));
                if (near)
                {
                    MoFacade(m, f, fy, arc, rec, wall, Surface.Stone, trim, Palette.DarkStone, Surface.Stone, holes, 8);
                    foreach (var o in holes)
                    {
                        var back = MoFront(a + o.U - o.Half, zf + rec, o.Half * 2f);
                        MoWindow(m, back, o.Half, fy + 0.8f, o.Spring + o.Rise * 0.4f, o.Half * 0.55f, MoRound, trim, false);
                        MoBox(m, a + o.U - 0.15f, o.Spring + o.Rise - 1.1f, zf + rec * 0.45f, a + o.U + 0.15f, o.Spring + o.Rise - 0.65f, zf + rec * 0.45f + 0.3f, Palette.WarmGlow, Surface.Lamp);
                    }
                    MoWindows(m, f, 0.4f, f.Length - 0.4f, 3, arc + 1f, arc + (eave - arc) * 0.46f, 0.45f, MoFlat, trim, true);
                    MoWindows(m, f, 0.4f, f.Length - 0.4f, 3, arc + (eave - arc) * 0.57f, eave - 0.9f, 0.45f, MoRound, trim, true);
                    for (int i = 0; i < 3; i++)
                    {
                        float x = a + 0.4f + (f.Length - 0.8f) * (i + 0.5f) / 3f;
                        MoPediment(m, x, zf - 0.18f, arc + (eave - arc) * 0.47f, 1.9f, 0.55f, 0.2f, trim, trim, Palette.Cream);
                    }
                    for (int i = 0; i <= 3; i++)
                    {
                        float u = MoClamp(0.3f + (f.Length - 0.6f) * i / 3f, 0.3f, f.Length - 0.3f);
                        m.Ledge(f, u - 0.28f, arc, u + 0.28f, eave, 0.2f, trim, Surface.Stone);
                    }
                }
                else
                {
                    m.Panel(f, 0f, fy, f.Length, arc, wall, Surface.Stone, 0f);
                    foreach (var o in holes) MoFill(m, f, o, -0.1f, Palette.DarkStone, Surface.Stone, 3);
                    m.Panel(f, 0.8f, arc + 1f, f.Length - 0.8f, eave - 1f, MoGlass, Surface.Lamp);
                }
            }
            MoCornice(m, -xe, zf, xe, zb, arc - 0.2f, 0.35f, 0.3f, trim);
            MoCornice(m, -xe, zf, xe, zb, eave, 0.55f, 0.55f, trim);
            MoSidesAndRear(m, -xe, zf, xe, zb, arc + 1f, eave - 1.2f, 3.4f, 0.45f, MoRound, trim, near);
            MoSidesAndRear(m, -xe, zf + rec, xe, zb, fy + 0.8f, arc - 1f, 3.4f, 0.45f, MoRound, trim, near);

            float ry = eave + 0.55f, rise = h * 0.17f, zm = (zf + 0.7f + zb) * 0.5f;
            m.Gable(0f, ry, zm, xe * 2f, zb - zf - 0.7f, rise, true, roof, wall, Surface.Stone);
            for (int side = -1; side <= 1; side += 2)
            {
                float cx = side * (th + (xe - th) * 0.52f);
                MoSteppedGable(m, cx, zf, ry, (xe - th) * 0.74f, h * 0.19f, wall, trim, near);
                m.Gable(cx, ry, zf + (zm - zf) * 0.5f + 0.35f, (xe - th) * 0.6f, zm - zf - 0.7f, h * 0.13f, false, roof, wall, Surface.Stone);
                if (near)
                    for (int k = -1; k <= 1; k += 2)
                        MoSpike(m, side * (xe - 0.4f), ry, zm + k * (zb - zm - 0.4f), 0.35f, h * 0.09f, Palette.CopperPatina);
            }

            // the tower with its astronomical clock and copper helm
            float shaft = h * 0.65f, tzb = tz + tw, tcz = (tz + tzb) * 0.5f, door = tw * 0.21f, dsp = h * 0.09f;
            MoBox(m, -th, fy, tz + 1.4f, th, shaft, tzb, wall);
            var tf = MoFront(-th, tz, tw);
            var portal = new[] { new MoHole(th, door, fy, dsp, door) };
            if (near)
            {
                MoFacade(m, tf, fy, shaft, 1.4f, wall, Surface.Stone, trim, Palette.DarkTimber, Surface.Wood, portal, 10);
                MoArchivolt(m, tf, new MoHole(th, door + 0.5f, fy, dsp, door + 0.5f), 0.3f, 0.16f, gold, 10);
                m.Ledge(tf, th - door - 1f, dsp + door + 0.9f, th + door + 1f, dsp + door + 1.2f, 0.7f, trim, Surface.Stone);
            }
            else
            {
                MoBox(m, -th, fy, tz, th, shaft, tz + 1.4f, wall);
                MoFill(m, tf, portal[0], -0.1f, Palette.DarkTimber, Surface.Wood, 3);
            }
            float oy = h * 0.3f, or_ = tw * 0.3f;
            MoDisc(m, tf, th, oy, or_ * 1.28f, near ? 16 : 8, Palette.DarkStone, Surface.Stone, 0.06f);
            MoClock(m, tf, th, oy, or_, near, 0.1f);
            MoDisc(m, tf, th, oy - or_ * 2.1f, or_ * 0.62f, near ? 14 : 6, Palette.DustyBlue, Surface.Metal, 0.08f);
            if (near)
            {
                MoDisc(m, tf, th, oy - or_ * 2.1f, or_ * 0.4f, 14, gold, Surface.Metal, 0.12f);
                MoDisc(m, tf, th + or_ * 0.12f, oy + or_ * 0.14f, or_ * 0.46f, 14, Palette.DustyBlue, Surface.Metal, 0.2f);
                MoDisc(m, tf, th + or_ * 0.12f, oy + or_ * 0.14f, or_ * 0.14f, 8, Palette.WarmGlow, Surface.Lamp, 0.24f);
                for (int k = -1; k <= 1; k += 2)
                {
                    // the two little windows the apostles look out of, and the figures that flank the dial
                    MoWindow(m, tf, th + k * tw * 0.16f, oy + or_ * 1.5f, oy + or_ * 2.2f, 0.4f, MoRound, gold, false);
                    MoFigure(m, k * or_ * 1.5f, oy - or_ * 0.7f, tz - 0.3f, or_ * 1.4f, gold);
                    m.Ledge(tf, th + k * (th - 0.3f) - 0.3f, fy, th + k * (th - 0.3f) + 0.3f, shaft, 0.25f, trim, Surface.Stone);
                }
            }
            MoCornice(m, -th, tz, th, tzb, shaft, 0.6f, 0.55f, trim);
            foreach (var f in new[] { tf, MoRight(th, tz, tw), MoLeft(-th, tzb, tw), MoBack(th, tzb, tw) })
            {
                MoClock(m, f, th, shaft - tw * 0.38f, tw * 0.27f, near);
                if (near) MoBalustrade(m, f, 0.1f, tw - 0.1f, shaft + 0.6f, 1.1f, trim, true);
            }
            float oct = h * 0.75f, or2 = th * 0.74f;
            MoDrum(m, 0f, tcz, shaft + 0.6f, oct, or2, 8, wall, Surface.Stone);
            for (int i = 0; i < 4; i++)
                MoWindow(m, MeshData.Wall(i, 0f, tcz, or2 * 1.85f, or2 * 1.85f), or2 * 0.925f, shaft + 1.8f, oct - 0.5f, or2 * 0.22f, MoRound, trim, near);
            MoDrum(m, 0f, tcz, oct, oct + 0.4f, or2 + 0.35f, 8, trim, Surface.Stone);
            int sides = near ? 12 : 8;
            MoRevolve(m, 0f, tcz, sides, roof, Surface.Metal,
                or2, oct + 0.4f, or2 * 1.15f, h * 0.79f, or2 * 0.95f, h * 0.825f, or2 * 0.48f, h * 0.855f, or2 * 0.34f, h * 0.87f);
            MoDrum(m, 0f, tcz, h * 0.87f, h * 0.9f, or2 * 0.34f, 8, Palette.WarmGlow, Surface.Lamp);
            MoRevolve(m, 0f, tcz, 8, roof, Surface.Metal, or2 * 0.45f, h * 0.9f, or2 * 0.5f, h * 0.915f, or2 * 0.16f, h * 0.94f, 0.07f, h * 0.965f);
            MoFinial(m, 0f, h * 0.955f, tcz, h - 0.05f, gold);
            if (!near) return;
            for (int ix = -1; ix <= 1; ix += 2)
                for (int iz = -1; iz <= 1; iz += 2)
                {
                    float x = ix * (th - 0.35f), z = tcz + iz * (th - 0.35f);
                    MoSpike(m, x, shaft + 0.6f, z, 0.4f, h * 0.085f, roof);
                }
        }

        // ================================================================ opera house

        static void MoHorse(MeshData m, float x, float y, float z, int color)
        {
            MoBox(m, x - 0.25f, y + 0.8f, z - 0.2f, x + 0.25f, y + 1.45f, z + 1.1f, color, Surface.Metal);
            MoBox(m, x - 0.18f, y + 1.35f, z - 0.45f, x + 0.18f, y + 2.2f, z + 0.05f, color, Surface.Metal);
            MoBox(m, x - 0.15f, y + 2f, z - 0.85f, x + 0.15f, y + 2.35f, z - 0.4f, color, Surface.Metal);
            MoBox(m, x - 0.2f, y, z, x + 0.2f, y + 0.8f, z + 0.2f, color, Surface.Metal);
            MoBox(m, x - 0.2f, y, z + 0.8f, x + 0.2f, y + 0.8f, z + 1f, color, Surface.Metal);
        }

        static void MoOpera(MeshData m, BuildingSpec s, float w, float d, float h, bool near)
        {
            int wall = s.Wall, roof = s.RoofColor, trim = Palette.Limestone, gold = Palette.Bronze;
            float hw = w * 0.5f, hd = d * 0.5f;
            float zf = -hd + MoMin(4.6f, d * 0.16f), zb = hd - 0.8f, c = w * 0.35f, fy = MoMin(1.5f, h * 0.06f);
            float e0 = h * 0.27f, e1 = h * 0.52f, attic = h * 0.59f;
            float zm = zf + (zb - zf) * 0.42f;

            int steps = near ? 8 : 3;
            MoStairs(m, 0f, -hd - 0.4f, c * 2f + 1f, steps, fy / steps, 3f / steps, trim);
            MoBox(m, -c - 0.5f, -0.3f, -hd + 2.6f, c + 0.5f, fy, zf, trim);
            MoBox(m, -c, -0.3f, zf, c, fy, zb, Palette.DarkStone);

            // foyer front: an arcade below, an open loggia above, the house behind
            MoBox(m, -c, fy, zf + 2.2f, c, attic, zb, wall);
            var front = MoFront(-c, zf, c * 2f);
            var arcade = MoRow(0.8f, c * 2f - 0.8f, 5, 0.66f, fy, e0 * 0.62f, MoRound);
            var loggia = MoRow(0.8f, c * 2f - 0.8f, 5, 0.66f, e0 + 0.7f, e0 + (e1 - e0) * 0.58f, MoRound);
            for (int i = 0; i < 5; i++)
            {
                arcade[i] = new MoHole(arcade[i].U, arcade[i].Half, fy, arcade[i].Spring, MoMin(arcade[i].Half, e0 - 0.45f - arcade[i].Spring));
                loggia[i] = new MoHole(loggia[i].U, loggia[i].Half, loggia[i].Sill, loggia[i].Spring, MoMin(loggia[i].Half, e1 - 0.45f - loggia[i].Spring));
            }
            if (near)
            {
                MoFacade(m, front, fy, e0, 2.2f, wall, Surface.Stone, trim, MoGlass, Surface.Lamp, arcade, 8);
                MoFacade(m, front, e0, e1, 2.2f, wall, Surface.Stone, trim, MoGlass, Surface.Lamp, loggia, 8);
                MoBox(m, -c, e1, zf, c, attic, zf + 2.2f, wall);
                foreach (var o in arcade)
                {
                    var door = MoFront(-c + o.U - o.Half, zf + 2.2f, o.Half * 2f);
                    m.Panel(door, o.Half * 0.3f, fy, o.Half * 1.7f, fy + 2.6f, Palette.DarkTimber, Surface.Wood, 0.08f);
                    MoStroke(m, door, o.Half, fy, o.Half, o.Spring + o.Rise * 0.9f, 0.14f, gold, 0.1f, Surface.Metal);
                }
                foreach (var o in loggia)
                {
                    var at = MoFront(-c + o.U - o.Half, zf + 2.2f, o.Half * 2f);
                    MoStroke(m, at, o.Half, o.Sill, o.Half, o.Spring + o.Rise * 0.9f, 0.12f, trim, 0.08f);
                    MoStroke(m, at, 0f, o.Spring, o.Half * 2f, o.Spring, 0.14f, trim, 0.09f);
                    MoBalustrade(m, MoFront(-c + o.U - o.Half, zf, o.Half * 2f), 0f, o.Half * 2f, e0 + 0.7f, 0.9f, trim, true);
                }
                for (int i = 0; i <= 5; i++)
                {
                    float x = -c + 0.8f + (c * 2f - 1.6f) * i / 5f;
                    MoColumn(m, x - 0.32f, zf - 0.42f, e0 + 0.45f, e1 - 0.3f, 0.2f, trim, 6);
                    MoColumn(m, x + 0.32f, zf - 0.42f, e0 + 0.45f, e1 - 0.3f, 0.2f, trim, 6);
                    m.Ledge(front, MoClamp(x + c - 0.5f, 0f, c * 2f - 1f), fy, MoClamp(x + c - 0.5f, 0f, c * 2f - 1f) + 1f, e0 - 0.3f, 0.22f, trim, Surface.Stone);
                    MoFigure(m, x, attic + 0.4f, zf + 0.2f, 2.2f, roof);
                }
            }
            else
            {
                MoBox(m, -c, fy, zf, c, attic, zf + 2.2f, wall);
                foreach (var o in arcade) MoFill(m, front, o, -0.1f, MoGlass, Surface.Lamp, 3);
                foreach (var o in loggia) MoFill(m, front, o, -0.1f, MoGlass, Surface.Lamp, 3);
            }
            MoCornice(m, -c, zf, c, zb, e0 - 0.05f, 0.45f, 0.6f, trim);
            MoCornice(m, -c, zf, c, zb, e1 - 0.2f, 0.5f, 0.7f, trim);
            MoCornice(m, -c, zf, c, zb, attic, 0.4f, 0.35f, trim);
            if (near)
                for (int i = 0; i < 6; i++)
                    MoDisc(m, front, 2f + (c * 2f - 4f) * i / 5f, (e1 + attic) * 0.5f + 0.2f, (attic - e1) * 0.26f, 10, gold, Surface.Metal, 0.06f);

            // the chariot over the entrance
            float qy = attic + 0.4f;
            MoBox(m, -3.2f, qy, zf + 0.6f, 3.2f, qy + 1.1f, zf + 3f, trim);
            for (int i = 0; i < 4; i++) MoHorse(m, -2.1f + i * 1.4f, qy + 1.1f, zf + 1.1f, roof);
            MoBox(m, -0.9f, qy + 1.1f, zf + 2.3f, 0.9f, qy + 2.2f, zf + 2.9f, gold, Surface.Metal);
            MoFigure(m, 0f, qy + 2.2f, zf + 2.6f, h * 0.11f, gold);

            // rounded stair halls on both flanks
            float br = hw - c - 0.3f, bz = zf + br + 1.2f;
            for (int side = -1; side <= 1; side += 2)
            {
                float cx = side * c;
                int sides = near ? 14 : 8;
                MoDrum(m, cx, bz, -0.3f, e1, br, sides, wall, Surface.Stone);
                MoDrum(m, cx, bz, e1, e1 + 0.45f, br + 0.3f, sides, trim, Surface.Stone);
                MoDome(m, cx, bz, e1 + 0.45f, h * 0.64f, br, sides, near ? 3 : 2, roof);
                MoFinial(m, cx, h * 0.635f, bz, h * 0.7f, gold);
                var ring = MoRing(cx, bz, br, br, sides);
                for (int i = 0; i < sides; i++)
                {
                    P3 a = ring[i], b = ring[(i + 1) % sides];
                    if ((a.X + b.X) * 0.5f * side < c + br * 0.3f) continue;
                    var f = MoRingFace(ring, i);
                    float len = f.Length;
                    MoWindow(m, f, len * 0.5f, fy + 0.9f, e0 - 0.9f, len * 0.28f, MoRound, trim, false);
                    MoWindow(m, f, len * 0.5f, e0 + 1f, e1 - 1f, len * 0.28f, MoRound, trim, false);
                }
                // the plain flanks behind the stair halls
                float back = bz + br;
                if (zb - back > 2f)
                {
                    var f = side > 0 ? MoRight(c, back, zb - back) : MoLeft(-c, zb, zb - back);
                    int n = near ? MoCount(f.Length, 3f, 1, 6) : 1;
                    for (int i = 0; i < n; i++)
                    {
                        float u = f.Length * (i + 0.5f) / n;
                        MoWindow(m, f, u, fy + 1f, e0 - 1f, MoMin(0.8f, f.Length / n * 0.28f), MoRound, trim, near);
                        MoWindow(m, f, u, e0 + 1f, e1 - 1.2f, MoMin(0.8f, f.Length / n * 0.28f), MoRound, trim, near);
                    }
                }
            }
            MoSidesAndRear(m, -c, zb - 0.01f - 3f, c, zb, fy + 1f, e1 - 1f, 3.2f, 0.45f, MoRound, trim, near);

            // the auditorium's dome
            float R = MoMin(c * 0.82f, (zb - zf) * 0.36f), drum = h * 0.67f, domeTop = h * 0.86f;
            int n2 = near ? 20 : 12;
            MoDrum(m, 0f, zm, attic, drum, R, n2, wall, Surface.Stone);
            MoDrum(m, 0f, zm, drum, drum + 0.45f, R + 0.35f, n2, trim, Surface.Stone);
            var dr = MoRing(0f, zm, R, R, n2);
            for (int i = 0; i < n2; i++)
            {
                var f = MoRingFace(dr, i);
                float len = f.Length;
                MoDisc(m, f, len * 0.5f, (attic + drum) * 0.5f + 0.1f, MoMin(len * 0.3f, (drum - attic) * 0.3f), near ? 10 : 4, MoGlass, Surface.Lamp, 0.07f);
            }
            MoDome(m, 0f, zm, drum + 0.45f, domeTop, R + 0.05f, n2, near ? 5 : 3, roof);
            MoRibs(m, 0f, zm, drum + 0.45f, domeTop, R + 0.05f, n2 / 2, near ? 5 : 3, 0.3f, gold);
            MoDrum(m, 0f, zm, domeTop - 0.4f, h * 0.905f, R * 0.18f, 8, Palette.WarmGlow, Surface.Lamp);
            MoDome(m, 0f, zm, h * 0.905f, h * 0.935f, R * 0.23f, 8, 2, gold);
            MoFinial(m, 0f, h * 0.93f, zm, h * 0.975f, gold);

            // the fly tower behind, with its pediment and a lyre
            float fw = c * 0.72f, f0 = zm + R * 0.75f, fe = h * 0.77f, fr = h * 0.13f;
            if (zb - f0 > 2f)
            {
                MoBox(m, -fw, attic, f0, fw, fe, zb, wall);
                MoCornice(m, -fw, f0, fw, zb, fe, 0.4f, 0.35f, trim);
                MoPediment(m, 0f, f0, fe + 0.4f, fw * 2f, fr, zb - f0, wall, roof, trim);
                float ay = fe + 0.4f + fr - 0.3f;
                var lyre = MoFront(-1.5f, f0 - 0.1f, 3f);
                MoStroke(m, lyre, 1.5f, ay, 0.5f, ay + 1.4f, 0.28f, gold, 0.02f, Surface.Metal);
                MoStroke(m, lyre, 0.5f, ay + 1.4f, 0.7f, h - 0.15f, 0.24f, gold, 0.02f, Surface.Metal);
                MoStroke(m, lyre, 1.5f, ay, 2.5f, ay + 1.4f, 0.28f, gold, 0.02f, Surface.Metal);
                MoStroke(m, lyre, 2.5f, ay + 1.4f, 2.3f, h - 0.15f, 0.24f, gold, 0.02f, Surface.Metal);
                MoStroke(m, lyre, 0.6f, ay + 1.9f, 2.4f, ay + 1.9f, 0.18f, gold, 0.04f, Surface.Metal);
            }
            if (!near) return;
            for (int side = -1; side <= 1; side += 2)
            {
                MoLampPost(m, side * (c - 0.5f), fy, -hd + 3.2f, 3.6f);
                MoLampPost(m, side * (c * 0.4f), fy, -hd + 3.2f, 3.6f);
            }
        }
    }
}
