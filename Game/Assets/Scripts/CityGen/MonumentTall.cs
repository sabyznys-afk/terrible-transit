using System;

namespace TerribleTransit.CityGen
{
    /// <summary>The vertical monuments: cathedral, observation needle, water tower and the republic fountain.</summary>
    public static partial class Arch
    {
        // ================================================================ cathedral

        /// <summary>A pointed window with stone tracery: two lights and a rose in the head.</summary>
        static void MoLancet(MeshData m, in Face f, float u, float v0, float v1, float half, int trim, bool near)
        {
            float rise = MoMin(half * 1.7f, (v1 - v0) * 0.45f);
            var o = new MoHole(u, half, v0, v1 - rise, rise, MoPointedArch);
            MoFill(m, f, o, -0.06f, MoGlass, Surface.Lamp, near ? 4 : 2);
            if (!near) return;
            MoArchivolt(m, f, o, MoMin(0.28f, half * 0.28f), 0.16f, trim, 4);
            MoStroke(m, f, u, v0, u, o.Spring + rise * 0.35f, 0.12f, trim, 0.1f);
            MoDisc(m, f, u, o.Spring + rise * 0.42f, half * 0.34f, 6, trim, Surface.Stone, 0.11f);
            MoDisc(m, f, u, o.Spring + rise * 0.42f, half * 0.2f, 6, MoSkyGlass, Surface.Lamp, 0.13f);
            MoStroke(m, f, u - half - 0.25f, v0 - 0.1f, u + half + 0.25f, v0 - 0.1f, 0.2f, trim, 0.14f);
        }

        static void MoRose(MeshData m, in Face f, float u, float v, float r, int trim, bool near)
        {
            int n = near ? 16 : 8;
            MoDisc(m, f, u, v, r * 1.16f, n, trim, Surface.Stone, 0.05f);
            MoDisc(m, f, u, v, r, n, MoGlass, Surface.Lamp, 0.1f);
            if (!near) return;
            for (int i = 0; i < 12; i++)
            {
                double a = i * Math.PI / 6.0;
                float su = (float)Math.Cos(a), sv = (float)Math.Sin(a);
                MoStroke(m, f, u + su * r * 0.24f, v + sv * r * 0.24f, u + su * r, v + sv * r, r * 0.055f, trim, 0.14f);
                MoDisc(m, f, u + (float)Math.Cos(a + 0.26) * r * 0.77f, v + (float)Math.Sin(a + 0.26) * r * 0.77f, r * 0.13f, 6, Palette.DustyBlue, Surface.Lamp, 0.13f);
            }
            MoDisc(m, f, u, v, r * 0.26f, 10, trim, Surface.Stone, 0.16f);
            MoDisc(m, f, u, v, r * 0.14f, 8, Palette.WarmGlow, Surface.Lamp, 0.19f);
        }

        /// <summary>A flying buttress: a sloped stone bar from the outer pier in to the clerestory.</summary>
        static void MoFlyer(MeshData m, float xOut, float yOut, float xIn, float yIn, float z, int color)
        {
            const float t = 0.55f, k = 0.24f;
            float lo = MoMin(xOut, xIn), hi = MoMax(xOut, xIn), ylo = xOut < xIn ? yOut : yIn, yhi = xOut < xIn ? yIn : yOut;
            P3 a = new P3(lo, ylo, z - k), b = new P3(hi, yhi, z - k), c = new P3(hi, yhi + t, z - k), e = new P3(lo, ylo + t, z - k);
            var dz = new P3(0f, 0f, k * 2f);
            m.Quad(a, e, c, b, color, Surface.Stone);
            m.Quad(a + dz, b + dz, c + dz, e + dz, color, Surface.Stone);
            m.Quad(e, e + dz, c + dz, c, color, Surface.Stone);
            m.Quad(a, b, b + dz, a + dz, color, Surface.Stone);
        }

        static void MoPinnacle(MeshData m, float x, float y, float z, float half, float height, int stone, int cap)
        {
            float shaft = height * 0.42f;
            MoBox(m, x - half, y, z - half, x + half, y + shaft, z + half, stone, Surface.Stone, false);
            MoSpike(m, x, y + shaft, z, half * 1.25f, height - shaft, cap);
        }

        static void MoCathedral(MeshData m, BuildingSpec s, float w, float d, float h, bool near)
        {
            int wall = s.Wall, roof = s.RoofColor, trim = Palette.Ashlar, dark = Palette.DarkStone;
            float hw = w * 0.5f, hd = d * 0.5f;
            float zf = -hd + 1.3f, zb = hd - 0.6f, fy = 0.7f;
            float tw = MoMin(w * 0.31f, d * 0.2f), tx = hw - tw * 0.5f - 0.35f, inner = tx - tw * 0.5f;
            float nave = w * 0.36f, aisle = w * 0.74f, eaA = h * 0.21f, eaN = h * 0.37f, ridge = h * 0.15f;
            float zApse = zb - aisle * 0.5f, zn = zf + tw;
            if (zApse < zn + 6f) zApse = zn + 6f;
            float apseA = MoMin(aisle * 0.5f, zb - zApse), apseN = MoMin(nave * 0.5f, apseA * 0.7f);
            float zc = (zn + zApse) * 0.5f, len = zApse - zn;
            float crossZ = zn + len * 0.52f, crossD = MoMin(nave * 0.95f, len * 0.34f);
            int seg = near ? 10 : 4;

            if (near) MoStairs(m, 0f, -hd - 0.4f, w - 3f, 4, fy / 4f, 0.32f, dark);
            MoBox(m, -hw + 0.3f, -0.3f, near ? -hd + 0.85f : -hd + 0.4f, hw - 0.3f, fy, zn + 0.3f, dark);
            MoBox(m, -aisle * 0.5f - 0.2f, -0.3f, zn + 0.3f, aisle * 0.5f + 0.2f, fy, zApse, dark);

            // the basilica: aisles under lean-to roofs, clerestory and a steep nave roof
            MoBox(m, -aisle * 0.5f, fy, zn, -nave * 0.5f, eaA, zApse, wall, Surface.Stone, false);
            MoBox(m, nave * 0.5f, fy, zn, aisle * 0.5f, eaA, zApse, wall, Surface.Stone, false);
            MoBox(m, -nave * 0.5f, fy, zn, nave * 0.5f, eaN, zApse, wall);
            float lean = h * 0.065f;
            for (int side = -1; side <= 1; side += 2)
            {
                float xo = side * (aisle * 0.5f + 0.2f), xi = side * nave * 0.5f;
                var a = new P3(xo, eaA, zn); var b = new P3(xo, eaA, zApse); var c = new P3(xi, eaA + lean, zApse); var e = new P3(xi, eaA + lean, zn);
                if (side < 0) m.Quad(a, b, c, e, roof, Surface.Metal); else m.Quad(a, e, c, b, roof, Surface.Metal);
                var p = new P3(xo, eaA, zn); var q = new P3(xi, eaA + lean, zn); var r = new P3(xi, eaA, zn);
                if (side < 0) m.Tri(p, q, r, wall, Surface.Stone); else m.Tri(p, r, q, wall, Surface.Stone);
            }
            MoCornice(m, -nave * 0.5f, zn, nave * 0.5f, zApse, eaN, 0.45f, 0.3f, trim);
            m.Gable(0f, eaN + 0.45f, zc, nave + 0.2f, len, ridge, false, roof, wall, Surface.Stone);
            if (near)
                for (float z = zn + 1.5f; z < zApse - 1f; z += 2.2f)
                    MoSpike(m, 0f, eaN + 0.4f + ridge, z, 0.18f, 0.8f, Palette.Bronze);

            // transept with a rose and a portal at each end
            float tsw = w - 1.4f;
            MoBox(m, -tsw * 0.5f, fy, crossZ - crossD * 0.5f, tsw * 0.5f, eaN, crossZ + crossD * 0.5f, wall);
            MoBox(m, -tsw * 0.5f - 0.2f, -0.3f, crossZ - crossD * 0.5f - 0.2f, tsw * 0.5f + 0.2f, fy, crossZ + crossD * 0.5f + 0.2f, dark);
            MoCornice(m, -tsw * 0.5f, crossZ - crossD * 0.5f, tsw * 0.5f, crossZ + crossD * 0.5f, eaN, 0.45f, 0.3f, trim);
            m.Gable(0f, eaN + 0.45f, crossZ, tsw, crossD + 0.2f, ridge * 0.96f, true, roof, wall, Surface.Stone);
            for (int side = -1; side <= 1; side += 2)
            {
                var f = side > 0 ? MoRight(tsw * 0.5f, crossZ - crossD * 0.5f, crossD) : MoLeft(-tsw * 0.5f, crossZ + crossD * 0.5f, crossD);
                MoRose(m, f, crossD * 0.5f, eaN * 0.72f, crossD * 0.27f, trim, near);
                var door = new MoHole(crossD * 0.5f, crossD * 0.17f, fy, h * 0.075f, crossD * 0.26f, MoPointedArch);
                MoFill(m, f, door, -0.05f, Palette.DarkTimber, Surface.Wood, near ? 6 : 2);
                if (near)
                {
                    MoArchivolt(m, f, door, 0.45f, 0.22f, trim, 8);
                    MoStroke(m, f, 0.2f, eaN + 0.5f, crossD * 0.5f, eaN + 0.45f + ridge * 0.96f, 0.4f, trim, 0.12f);
                    MoStroke(m, f, crossD * 0.5f, eaN + 0.45f + ridge * 0.96f, crossD - 0.2f, eaN + 0.5f, 0.4f, trim, 0.12f);
                    for (int k = -1; k <= 1; k += 2)
                        MoPinnacle(m, side * (tsw * 0.5f - 0.3f), eaN, crossZ + k * (crossD * 0.5f - 0.3f), 0.55f, h * 0.1f, wall, roof);
                }
                MoFinial(m, side * (tsw * 0.5f - 0.3f), eaN + ridge * 0.96f + 0.2f, crossZ, eaN + ridge * 0.96f + 2.6f, Palette.Bronze);
            }

            // apse: ambulatory with radiating chapels under the tall choir
            int apseSides = near ? 14 : 8;
            MoDrum(m, 0f, zApse, -0.3f, eaA, apseA - 0.2f, apseSides, wall, Surface.Stone);
            MoCone(m, MoRing(0f, zApse, apseA, apseA, apseSides), eaA, 0f, zApse, eaA + lean * 1.4f, roof, Surface.Metal);
            MoDrum(m, 0f, zApse, eaA, eaN, apseN, apseSides, wall, Surface.Stone);
            MoDrum(m, 0f, zApse, eaN, eaN + 0.45f, apseN + 0.3f, apseSides, trim, Surface.Stone);
            MoCone(m, MoRing(0f, zApse, apseN + 0.2f, apseN + 0.2f, apseSides), eaN + 0.45f, 0f, zApse, eaN + 0.45f + ridge, roof, Surface.Metal);
            MoFinial(m, 0f, eaN + ridge, zApse, eaN + ridge + 3f, Palette.Bronze);
            for (int i = -2; i <= 2; i++)
            {
                double a = i * Math.PI * 2.0 / apseSides;
                var o = new P3((float)Math.Sin(a), 0f, (float)Math.Cos(a));
                var along = new P3(-o.Z, 0f, o.X);
                float half = (float)Math.Cos(Math.PI / apseSides), side = (float)Math.Sin(Math.PI / apseSides) * 2f;
                var low = new Face(new P3(0f, 0f, zApse) + o * ((apseA - 0.2f) * half) - along * ((apseA - 0.2f) * side * 0.5f), along, o, (apseA - 0.2f) * side);
                var high = new Face(new P3(0f, 0f, zApse) + o * (apseN * half) - along * (apseN * side * 0.5f), along, o, apseN * side);
                MoLancet(m, low, low.Length * 0.5f, eaA * 0.22f, eaA - 1f, low.Length * 0.26f, trim, near);
                MoLancet(m, high, high.Length * 0.5f, eaA + lean * 1.4f, eaN - 0.9f, high.Length * 0.28f, trim, false);
                if (near)
                    MoPinnacle(m, (float)Math.Sin(a + Math.PI / apseSides) * (apseA - 0.1f), eaA - 0.5f,
                        zApse + (float)Math.Cos(a + Math.PI / apseSides) * (apseA - 0.1f), 0.4f, h * 0.075f, wall, roof);
            }

            // bays: aisle and clerestory lancets, piers, flyers and pinnacles
            int bays = near ? MoCount(len, 5f, 3, 7) : 3;
            float step = len / bays;
            for (int side = -1; side <= 1; side += 2)
            {
                var low = side > 0 ? MoRight(aisle * 0.5f, zn, len) : MoLeft(-aisle * 0.5f, zApse, len);
                var high = side > 0 ? MoRight(nave * 0.5f, zn, len) : MoLeft(-nave * 0.5f, zApse, len);
                for (int i = 0; i <= bays; i++)
                {
                    float u = (i + 0.5f) * step, z = side > 0 ? zn + u : zApse - u;
                    if (i < bays && Math.Abs(z - crossZ) > crossD * 0.5f + step * 0.2f)
                    {
                        float half = MoMin(1.15f, step * 0.23f);
                        MoLancet(m, low, u, fy + 2f, eaA - 0.8f, half, trim, near);
                        MoLancet(m, high, u, eaA + lean + 0.5f, eaN - 0.7f, half, trim, false);
                    }
                    float bz = zn + i * step;
                    if (i == 0 || Math.Abs(bz - crossZ) < crossD * 0.5f + 0.7f) continue;
                    if (i == bays) bz -= 0.5f;
                    float x = side * (aisle * 0.5f + 0.9f);
                    MoBox(m, x - 0.45f, -0.3f, bz - 0.45f, x + 0.45f, h * 0.25f, bz + 0.45f, wall);
                    MoFlyer(m, x, h * 0.235f, side * (nave * 0.5f), eaN - 2f, bz, trim);
                    MoPinnacle(m, x, h * 0.25f, bz, 0.5f, h * 0.115f, wall, roof);
                    if (near) MoBox(m, x - 0.6f, eaA * 0.55f, bz - 0.6f, x + 0.6f, eaA * 0.55f + 0.3f, bz + 0.6f, trim);
                }
            }

            // the west front: a deep central portal of three orders, the gallery of kings, the rose and the gable
            float door2 = MoMin(inner * 0.62f, 3.4f), rec = 2.2f, sp = h * 0.095f, ri = door2 * 1.35f;
            MoBox(m, -inner, fy, zf + rec, inner, eaN, zn + 0.1f, wall);
            var front = MoFront(-inner, zf, inner * 2f);
            var great = new[] { new MoHole(inner, door2, fy, sp, ri, MoPointedArch) };
            if (near)
            {
                MoFacade(m, front, fy, eaN, rec, wall, Surface.Stone, trim, Palette.DarkTimber, Surface.Wood, great, seg);
                for (int k = 1; k <= 3; k++)
                {
                    var order = MoFront(-inner, zf + rec * k / 3.4f, inner * 2f);
                    MoArchivolt(m, order, new MoHole(inner, door2 - k * 0.4f, fy, sp, ri - k * 0.45f, MoPointedArch), 0.34f, 0f, k % 2 == 0 ? dark : trim, 10);
                }
                var back = MoFront(-inner, zf + rec, inner * 2f);
                MoFill(m, back, new MoHole(inner, door2 - 1.3f, sp * 0.8f, sp, ri - 1.5f, MoPointedArch), -0.08f, MoGlass, Surface.Lamp, 6);
                MoStroke(m, back, inner, fy, inner, sp, 0.4f, trim, 0.12f);
                MoStroke(m, back, inner - door2 + 0.3f, sp * 0.78f, inner + door2 - 0.3f, sp * 0.78f, 0.35f, trim, 0.13f);
                MoFigure(m, 0f, fy, zf + rec - 0.35f, sp * 0.6f, trim);
                float apex = sp + ri + 3.2f;
                MoStroke(m, front, inner - door2 - 0.7f, sp + 0.6f, inner, apex, 0.42f, trim, 0.28f);
                MoStroke(m, front, inner, apex, inner + door2 + 0.7f, sp + 0.6f, 0.42f, trim, 0.28f);
                MoFinial(m, 0f, apex, zf - 0.3f, apex + 1.3f, Palette.Bronze);
                for (int k = -1; k <= 1; k += 2) MoPinnacle(m, k * (door2 + 0.95f), fy, zf - 0.35f, 0.4f, sp + 4f, trim, roof);
                float ky = h * 0.215f;
                m.Ledge(front, 0f, ky - 0.3f, inner * 2f, ky, 0.55f, trim, Surface.Stone);
                for (int i = 0; i < 7; i++) MoFigure(m, -inner + inner * 2f * (i + 0.5f) / 7f, ky, zf - 0.3f, 1.8f, trim);
                m.Ledge(front, 0f, ky + 2.1f, inner * 2f, ky + 2.4f, 0.5f, trim, Surface.Stone);
                for (int i = 0; i <= 7; i++) m.Ledge(front, MoClamp(inner * 2f * i / 7f - 0.14f, 0f, inner * 2f - 0.28f), ky, MoClamp(inner * 2f * i / 7f - 0.14f, 0f, inner * 2f - 0.28f) + 0.28f, ky + 2.1f, 0.35f, trim, Surface.Stone);
            }
            else
            {
                MoBox(m, -inner, fy, zf, inner, eaN, zf + rec, wall);
                MoFill(m, front, great[0], -0.1f, Palette.DarkTimber, Surface.Wood, 3);
            }
            MoRose(m, front, inner, h * 0.31f, MoMin(inner * 0.68f, h * 0.052f), trim, near);
            MoCornice(m, -inner, zf, inner, zn, eaN, 0.5f, 0.3f, trim);
            m.Gable(0f, eaN + 0.5f, (zf + zn) * 0.5f, inner * 2f, zn - zf, ridge * 1.04f, false, roof, wall, Surface.Stone);
            if (near)
            {
                var g = MoFront(-inner, zf, inner * 2f);
                MoStroke(m, g, 0f, eaN + 0.5f, inner, eaN + 0.5f + ridge * 1.04f, 0.45f, trim, 0.14f);
                MoStroke(m, g, inner, eaN + 0.5f + ridge * 1.04f, inner * 2f, eaN + 0.5f, 0.45f, trim, 0.14f);
                MoRose(m, g, inner, eaN + ridge * 0.4f + 0.5f, ridge * 0.17f, trim, false);
            }
            MoFinial(m, 0f, eaN + ridge + 0.3f, zf + 0.3f, eaN + ridge + 3.4f, Palette.Bronze);

            // twin west towers with their spires
            float shaft = h * 0.55f, oct = h * 0.65f, th = tw * 0.5f;
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * tx, cz = zf + th;
                MoBox(m, x - th, h * 0.17f, zf, x + th, shaft, zf + tw, wall, Surface.Stone, false);
                MoBox(m, x - th, fy, zf + 1.3f, x + th, h * 0.17f, zf + tw, wall, Surface.Stone, false);
                var tf = MoFront(x - th, zf, tw);
                var porch = new[] { new MoHole(th, tw * 0.17f, fy, h * 0.07f, tw * 0.25f, MoPointedArch) };
                if (near) MoFacade(m, tf, fy, h * 0.17f, 1.3f, wall, Surface.Stone, trim, Palette.DarkTimber, Surface.Wood, porch, 8);
                else
                {
                    MoBox(m, x - th, fy, zf, x + th, h * 0.17f, zf + 1.3f, wall);
                    MoFill(m, tf, porch[0], -0.1f, Palette.DarkTimber, Surface.Wood, 2);
                }
                var faces = new[] { tf, MoRight(x + th, zf, tw), MoLeft(x - th, zf + tw, tw), MoBack(x + th, zf + tw, tw) };
                for (int i = 0; i < 4; i++)
                {
                    var f = faces[i];
                    // belfry: paired louvred openings
                    for (int k = -1; k <= 1; k += 2)
                    {
                        var bell = new MoHole(th + k * tw * 0.17f, tw * 0.11f, h * 0.4f, h * 0.49f, tw * 0.2f, MoPointedArch);
                        MoFill(m, f, bell, -0.05f, Palette.Charcoal, Surface.Matte, near ? 4 : 2);
                        if (!near) continue;
                        MoArchivolt(m, f, bell, 0.26f, 0.16f, trim, 5);
                        for (int j = 1; j <= 4; j++) MoStroke(m, f, bell.U - bell.Half, h * 0.4f + j * h * 0.019f, bell.U + bell.Half, h * 0.4f + j * h * 0.019f, 0.18f, roof, 0.1f, Surface.Metal);
                    }
                    if (!near) continue;
                    if (i != 3) MoLancet(m, f, th, h * 0.2f, h * 0.35f, tw * 0.13f, trim, true);
                    m.Ledge(f, 0f, h * 0.17f, tw, h * 0.17f + 0.35f, 0.3f, trim, Surface.Stone);
                    m.Ledge(f, 0f, h * 0.375f, tw, h * 0.375f + 0.35f, 0.35f, trim, Surface.Stone);
                    MoStroke(m, f, th - tw * 0.32f, h * 0.505f, th, shaft + h * 0.03f, 0.32f, trim, 0.2f);
                    MoStroke(m, f, th, shaft + h * 0.03f, th + tw * 0.32f, h * 0.505f, 0.32f, trim, 0.2f);
                    MoClock(m, f, th, h * 0.365f - 1.6f, 1.1f, false, 0.14f);
                }
                // corner buttresses stepping in as they rise
                if (near)
                    for (int ix = -1; ix <= 1; ix += 2)
                        for (int iz = -1; iz <= 1; iz += 2)
                        {
                            float bx = x + ix * (th - 0.1f), bz = cz + iz * (th - 0.1f);
                            MoBox(m, bx - 0.6f, -0.3f, bz - 0.6f, bx + 0.6f, h * 0.22f, bz + 0.6f, wall);
                            MoBox(m, bx - 0.48f, h * 0.22f, bz - 0.48f, bx + 0.48f, h * 0.4f, bz + 0.48f, wall);
                            MoBox(m, bx - 0.36f, h * 0.4f, bz - 0.36f, bx + 0.36f, shaft, bz + 0.36f, wall, Surface.Stone, false);
                        }
                MoCornice(m, x - th, zf, x + th, zf + tw, shaft, 0.55f, 0.35f, trim);
                if (near)
                    foreach (var f in faces) MoBalustrade(m, f, 0.3f, tw - 0.3f, shaft + 0.55f, 0.9f, trim, true);
                for (int ix = -1; ix <= 1; ix += 2)
                    for (int iz = -1; iz <= 1; iz += 2)
                        MoPinnacle(m, x + ix * (th - 0.55f), shaft + 0.55f, cz + iz * (th - 0.55f), 0.55f, h * 0.17f, wall, roof);
                float r8 = th * 0.78f;
                MoDrum(m, x, cz, shaft + 0.55f, oct, r8, 8, wall, Surface.Stone);
                for (int i = 0; i < 4; i++)
                    MoLancet(m, MeshData.Wall(i, x, cz, r8 * 1.848f, r8 * 1.848f), r8 * 0.924f, shaft + 1.5f, oct - 0.7f, r8 * 0.24f, trim, false);
                MoDrum(m, x, cz, oct, oct + 0.45f, r8 + 0.3f, 8, trim, Surface.Stone);
                float tip = h * 0.95f, r0 = r8 * 0.98f;
                var ring = MoRing(x, cz, r0, r0, 8);
                MoCone(m, ring, oct + 0.45f, x, cz, tip, roof, Surface.Metal);
                if (near)
                {
                    for (int i = 0; i < 8; i++)
                    {
                        // ribs with crockets up the spire
                        P3 foot = MoAt(ring[i], oct + 0.45f), top = new P3(x, tip, cz);
                        var out_ = new P3(foot.X - x, 0f, foot.Z - cz).Normalized;
                        var across = new P3(out_.Z, 0f, -out_.X) * 0.14f;
                        var lift = out_ * 0.12f;
                        m.Quad(foot - across + lift, foot + across + lift, top + lift, top + lift - across * 0.15f, trim, Surface.Stone);
                        for (int k = 1; k <= 4; k++)
                        {
                            var p = foot + (top - foot) * (k / 5.4f) + lift;
                            MoSpike(m, p.X, p.Y, p.Z, 0.17f, 0.55f, trim);
                        }
                    }
                    for (int i = 0; i < 4; i++)
                    {
                        double a = i * Math.PI * 0.5;
                        MoPinnacle(m, x + (float)Math.Sin(a) * r8, oct, cz + (float)Math.Cos(a) * r8, 0.34f, h * 0.085f, trim, roof);
                    }
                }
                MoFinial(m, x, tip - 0.6f, cz, h - 0.05f, Palette.Bronze);
                MoBox(m, x - 0.55f, h - 1.1f, cz - 0.08f, x + 0.55f, h - 0.92f, cz + 0.08f, Palette.Bronze, Surface.Metal);
            }

            // the fleche over the crossing
            float fb = eaN + ridge * 0.75f;
            MoDrum(m, 0f, crossZ, fb, fb + h * 0.07f, 1.7f, 8, roof, Surface.Metal);
            MoDrum(m, 0f, crossZ, fb + h * 0.07f, fb + h * 0.12f, 1.2f, 8, Palette.WarmGlow, Surface.Lamp);
            if (near)
                for (int i = 0; i < 8; i++)
                {
                    double a = i * Math.PI / 4.0;
                    MoPinnacle(m, (float)Math.Sin(a) * 1.5f, fb + h * 0.07f, crossZ + (float)Math.Cos(a) * 1.5f, 0.18f, h * 0.07f, trim, roof);
                }
            MoCone(m, MoRing(0f, crossZ, 1.55f, 1.55f, 8), fb + h * 0.12f, 0f, crossZ, h * 0.8f, roof, Surface.Metal);
            MoFinial(m, 0f, h * 0.79f, crossZ, h * 0.835f, Palette.Bronze);
        }

        // ================================================================ observation needle

        /// <summary>A round platform with a fascia, a top and an underside.</summary>
        static void MoDeck(MeshData m, float y, float thick, float outer, float innerR, int sides, int color, int surface)
        {
            var o = MoRing(0f, 0f, outer, outer, sides); var i = MoRing(0f, 0f, innerR, innerR, sides);
            MoLoft(m, o, y, o, y + thick, color, surface);
            MoLoft(m, o, y + thick, i, y + thick, color, surface);
            MoLoft(m, i, y, o, y, color, surface);
        }

        /// <summary>A guard rail round a deck: top rail seen from both sides, on posts.</summary>
        static void MoRail(MeshData m, float y, float height, float r, int sides, int color)
        {
            var o = MoRing(0f, 0f, r, r, sides); var i = MoRing(0f, 0f, r - 0.16f, r - 0.16f, sides);
            MoLoft(m, o, y + height - 0.14f, o, y + height, color, Surface.Metal);
            MoLoft(m, i, y + height, i, y + height - 0.14f, color, Surface.Metal);
            MoLoft(m, o, y + height, i, y + height, color, Surface.Metal);
            for (int k = 0; k < sides; k++) m.Prism(o[k].X * 0.985f, y, o[k].Z * 0.985f, 0.07f, 0.07f, height - 0.1f, 4, color, Surface.Metal, false);
        }

        /// <summary>A glazed drum with mullions.</summary>
        static void MoGlazedDrum(MeshData m, float y0, float y1, float r0, float r1, int sides, int glass, int mullion, bool near)
        {
            var a = MoRing(0f, 0f, r0, r0, sides); var b = MoRing(0f, 0f, r1, r1, sides);
            MoLoft(m, a, y0, b, y1, glass, Surface.Lamp);
            if (!near) return;
            for (int i = 0; i < sides; i++)
            {
                var p = MoAt(a[i], y0); var q = MoAt(b[i], y1);
                var out_ = new P3(a[i].X, 0f, a[i].Z).Normalized;
                var side = new P3(out_.Z, 0f, -out_.X) * 0.09f;
                var lift = out_ * 0.05f;
                m.Quad(p - side + lift, p + side + lift, q + side + lift, q - side + lift, mullion, Surface.Metal);
            }
        }

        static void MoNeedle(MeshData m, BuildingSpec s, float w, float d, float h, bool near)
        {
            int wall = s.Wall, cap = s.RoofColor, steel = Palette.Steel, stone = Palette.Ashlar;
            float R = MoMin(w, d) * 0.5f;
            int sides = near ? 24 : 10;

            // entrance hall under a broad brim, its doorway a deep arched porch on a flight of steps
            if (near) MoStairs(m, 0f, -d * 0.5f - 0.4f, R * 0.9f, 4, 0.2f, 0.34f, stone);
            MoDrum(m, 0f, 0f, -0.3f, 0.8f, R - 0.1f, sides, Palette.DarkStone, Surface.Stone);
            MoGlazedDrum(m, 0.8f, 6.6f, R - 1.4f, R - 1.4f, sides, MoGlass, stone, near);
            MoDeck(m, 6.6f, 1f, R + 0.3f, R * 0.6f, sides, stone, Surface.Stone);
            MoLoft(m, MoRing(0f, 0f, R * 0.82f, R * 0.82f, sides), 7.6f, MoRing(0f, 0f, R * 0.42f, R * 0.42f, sides), 12.5f, cap, Surface.Metal);
            if (near)
            {
                MoRail(m, 7.6f, 1.1f, R + 0.1f, 24, steel);
                float pz = -R + 0.1f, ph = R * 0.34f;
                MoBox(m, -ph, 0.8f, pz + 1.6f, ph, 7.8f, pz + 3f, wall);
                var porch = MoFront(-ph, pz, ph * 2f);
                MoFacade(m, porch, 0.8f, 7.8f, 1.6f, wall, Surface.Stone, stone, MoGlass, Surface.Lamp, new[] { new MoHole(ph, ph * 0.68f, 0.8f, 4.3f, ph * 0.68f) }, 12);
                var door = MoFront(-ph * 0.68f, pz + 1.6f, ph * 1.36f);
                for (int i = 1; i < 4; i++) MoStroke(m, door, ph * 0.34f * i, 0.8f, ph * 0.34f * i, 4.4f + ph * 0.55f, 0.14f, steel, 0.07f, Surface.Metal);
                MoStroke(m, door, 0f, 3.8f, ph * 1.36f, 3.8f, 0.3f, Palette.Bronze, 0.09f, Surface.Metal);
                MoCornice(m, -ph, pz, ph, pz + 3f, 7.8f, 0.3f, 0.2f, stone);
                for (int k = -1; k <= 1; k += 2) MoLampPost(m, k * (ph + 1.1f), 0.8f, pz + 0.6f, 3.4f);
            }

            // three swept legs gripping the shaft
            float legTop = h * 0.27f, r0 = R * 0.4f, r1 = R * 0.2f, shaftTop = h * 0.79f;
            float Radius(float y) => r0 + (r1 - r0) * (y - 0.8f) / (shaftTop - 0.8f);
            for (int leg = 0; leg < 3; leg++)
            {
                double a = leg * Math.PI * 2.0 / 3.0 + Math.PI / 3.0;
                float sx = (float)Math.Sin(a), sz = (float)Math.Cos(a);
                var side = new P3(sz, 0f, -sx) * 0.85f;
                int steps = near ? 8 : 3;
                P3 Outer(int i)
                {
                    float t = i / (float)steps, rr = Radius(legTop * t) + (R * 0.94f - r0) * (1f - t) * (1f - t);
                    return new P3(sx * rr, legTop * t, sz * rr);
                }
                P3 Inner(int i)
                {
                    float t = i / (float)steps, rr = Radius(legTop * t) * 0.7f;
                    return new P3(sx * rr, legTop * t, sz * rr);
                }
                for (int i = 0; i < steps; i++)
                {
                    P3 o0 = Outer(i), o1 = Outer(i + 1), i0 = Inner(i), i1 = Inner(i + 1);
                    m.Quad(o0 - side, o0 + side, o1 + side, o1 - side, stone, Surface.Concrete);
                    m.Quad(i0 - side, i1 - side, o1 - side, o0 - side, wall, Surface.Concrete);
                    m.Quad(o0 + side, o1 + side, i1 + side, i0 + side, wall, Surface.Concrete);
                }
            }

            // the shaft, with its glass lift slots
            var low = MoRing(0f, 0f, r0, r0, sides); var high = MoRing(0f, 0f, r1, r1, sides);
            MoLoft(m, low, 0.8f, high, shaftTop, wall, Surface.Concrete);
            for (int k = 0; k < 3; k++)
            {
                double a = k * Math.PI * 2.0 / 3.0;
                float sx = (float)Math.Sin(a), sz = (float)Math.Cos(a);
                var across = new P3(sz, 0f, -sx) * 0.45f;
                P3 p = new P3(sx * (r0 + 0.04f), 10f, sz * (r0 + 0.04f)), q = new P3(sx * (Radius(h * 0.6f) + 0.04f), h * 0.6f, sz * (Radius(h * 0.6f) + 0.04f));
                m.Quad(p - across, p + across, q + across, q - across, MoSkyGlass, Surface.Lamp);
            }

            // first observation deck
            float a1 = h * 0.42f, big1 = R * 0.66f;
            MoLoft(m, MoRing(0f, 0f, Radius(a1 - 3f), Radius(a1 - 3f), sides), a1 - 3f, MoRing(0f, 0f, big1, big1, sides), a1, stone, Surface.Concrete);
            MoDeck(m, a1, 0.7f, big1 + 0.5f, Radius(a1), sides, stone, Surface.Concrete);
            MoGlazedDrum(m, a1 + 0.7f, a1 + 3.6f, big1 * 0.72f, big1 * 0.72f, sides, MoGlass, steel, near);
            MoDeck(m, a1 + 3.6f, 0.5f, big1 * 0.84f, Radius(a1), sides, cap, Surface.Metal);
            if (near) MoRail(m, a1 + 0.7f, 1.2f, big1 + 0.35f, 24, steel);

            // main pod: bowl, restaurant floor, open gallery, café floor and crown of lamps
            float y = h * 0.615f, big = R * 0.96f;
            MoLoft(m, MoRing(0f, 0f, Radius(y - 7f), Radius(y - 7f), sides), y - 7f, MoRing(0f, 0f, big * 0.62f, big * 0.62f, sides), y - 3f, wall, Surface.Concrete);
            MoLoft(m, MoRing(0f, 0f, big * 0.62f, big * 0.62f, sides), y - 3f, MoRing(0f, 0f, big, big, sides), y, cap, Surface.Metal);
            MoDeck(m, y, 0.9f, big + 0.3f, big * 0.8f, sides, stone, Surface.Concrete);
            MoGlazedDrum(m, y + 0.9f, y + 5.2f, big * 0.9f, big * 0.98f, sides, MoGlass, steel, near);
            MoDeck(m, y + 5.2f, 0.9f, big + 0.5f, Radius(y + 5.2f), sides, stone, Surface.Concrete);
            MoGlazedDrum(m, y + 6.1f, y + 9.4f, big * 0.66f, big * 0.66f, sides, MoSkyGlass, steel, near);
            if (near) MoRail(m, y + 6.1f, 1.3f, big + 0.35f, 24, steel);
            MoDeck(m, y + 9.4f, 0.6f, big * 0.82f, Radius(y + 9.4f), sides, stone, Surface.Concrete);
            var crown = MoRing(0f, 0f, big * 0.82f, big * 0.82f, sides);
            MoLoft(m, crown, y + 10f, MoRing(0f, 0f, r1 * 1.4f, r1 * 1.4f, sides), y + 14f, cap, Surface.Metal);
            if (near)
                for (int i = 0; i < sides; i++)
                    MoBox(m, crown[i].X - 0.18f, y + 10f, crown[i].Z - 0.18f, crown[i].X + 0.18f, y + 10.45f, crown[i].Z + 0.18f, Palette.WarmGlow, Surface.Lamp);
            var halo = MoRing(0f, 0f, R + 0.45f, R + 0.45f, sides);
            var halo2 = MoRing(0f, 0f, R + 0.05f, R + 0.05f, sides);
            MoLoft(m, halo, y + 2.8f, halo, y + 3.25f, Palette.WarmGlow, Surface.Lamp);
            MoLoft(m, halo, y + 3.25f, halo2, y + 3.25f, steel, Surface.Metal);
            MoLoft(m, halo2, y + 2.8f, halo, y + 2.8f, steel, Surface.Metal);
            MoLoft(m, halo2, y + 3.25f, halo2, y + 2.8f, steel, Surface.Metal);
            if (near)
                for (int i = 0; i < 6; i++)
                {
                    double a = i * Math.PI / 3.0;
                    var p = new P3((float)Math.Sin(a) * big * 0.9f, 0f, (float)Math.Cos(a) * big * 0.9f);
                    var q = new P3((float)Math.Sin(a) * (R + 0.2f), 0f, (float)Math.Cos(a) * (R + 0.2f));
                    var side = new P3(p.Z, 0f, -p.X).Normalized * 0.12f;
                    m.Quad(MoAt(p - side, y + 3.2f), MoAt(q - side, y + 3.2f), MoAt(q + side, y + 3.2f), MoAt(p + side, y + 3.2f), steel, Surface.Metal);
                    m.Quad(MoAt(p + side, y + 3.05f), MoAt(q + side, y + 3.05f), MoAt(q - side, y + 3.05f), MoAt(p - side, y + 3.05f), steel, Surface.Metal);
                }

            // sky deck and mast
            float sky = h * 0.755f;
            MoLoft(m, MoRing(0f, 0f, Radius(sky - 2.5f), Radius(sky - 2.5f), sides), sky - 2.5f, MoRing(0f, 0f, R * 0.56f, R * 0.56f, sides), sky, stone, Surface.Concrete);
            MoDeck(m, sky, 0.5f, R * 0.6f, Radius(sky), sides, stone, Surface.Concrete);
            MoGlazedDrum(m, sky + 0.5f, sky + 3.8f, R * 0.44f, R * 0.44f, sides, MoGlass, steel, near);
            MoCone(m, MoRing(0f, 0f, R * 0.52f, R * 0.52f, sides), sky + 3.8f, 0f, 0f, sky + 9.5f, cap, Surface.Metal);
            if (near) MoRail(m, sky + 0.5f, 1.1f, R * 0.58f, 16, steel);
            float mast = h * 0.795f, span = h - 0.6f - mast;
            float[] radius = { r1 * 0.55f, r1 * 0.4f, r1 * 0.3f, r1 * 0.2f, r1 * 0.14f, r1 * 0.08f };
            for (int i = 0; i < 5; i++)
                m.Prism(0f, mast + span * i / 5f, 0f, radius[i], radius[i + 1], span / 5f, near ? 8 : 5, i % 2 == 0 ? Palette.BrickRed : Palette.Cream, Surface.Metal, false);
            MoBox(m, -0.3f, h - 0.6f, -0.3f, 0.3f, h - 0.05f, 0.3f, Palette.WarmGlow, Surface.Lamp);
            if (near)
                for (int i = 1; i <= 3; i++)
                    MoDeck(m, mast + span * i / 5f, 0.3f, radius[i] + 0.9f - i * 0.15f, radius[i] * 0.7f, 10, steel, Surface.Metal);
        }

        // ================================================================ old water tower

        static void MoWaterTower(MeshData m, BuildingSpec s, float w, float d, float h, bool near)
        {
            int brick = s.Wall, roof = s.RoofColor, stone = Palette.Ashlar, dark = Palette.DarkStone;
            float R = MoMin(w, d) * 0.5f - 0.2f;
            int sides = near ? 16 : 8;
            float r0 = R * 0.56f, r1 = R * 0.46f, neck = h * 0.55f, tank = h * 0.62f, top = h * 0.79f, tr = R * 0.9f;

            MoDrum(m, 0f, 0f, -0.3f, 0.8f, R * 0.86f, 8, dark, Surface.Stone);
            MoDrum(m, 0f, 0f, 0.8f, 2.6f, R * 0.66f, 8, stone, Surface.Stone);
            var foot = MoRing(0f, 0f, r0, r0, 8); var head = MoRing(0f, 0f, r1, r1, 8);
            MoLoft(m, foot, 2.6f, head, neck, brick, Surface.Brick);

            // eight stepped buttresses at the corners
            for (int i = 0; i < 8; i++)
            {
                double a = (i + 0.5) * Math.PI / 4.0;
                float sx = (float)Math.Sin(a), sz = (float)Math.Cos(a);
                var side = new P3(sz, 0f, -sx) * 0.45f;
                P3 o0 = new P3(sx * R * 0.8f, 0.8f, sz * R * 0.8f), o1 = new P3(sx * (r0 + 0.35f), h * 0.3f, sz * (r0 + 0.35f));
                P3 i0 = new P3(sx * r0 * 0.9f, 0.8f, sz * r0 * 0.9f), i1 = new P3(sx * r0 * 0.9f, h * 0.3f, sz * r0 * 0.9f);
                m.Quad(o0 - side, o0 + side, o1 + side, o1 - side, stone, Surface.Stone);
                m.Quad(i0 - side, i1 - side, o1 - side, o0 - side, brick, Surface.Brick);
                m.Quad(o0 + side, o1 + side, i1 + side, i0 + side, brick, Surface.Brick);
                m.Tri(i1 - side, i1 + side, o1 + side, stone, Surface.Stone);
                m.Tri(i1 - side, o1 + side, o1 - side, stone, Surface.Stone);
            }

            // stone bands and the slit windows that climb with the stair inside
            float Radius(float y) => (r0 + (r1 - r0) * (y - 2.6f) / (neck - 2.6f)) * 0.924f;
            if (near)
            {
                foreach (float y in new[] { h * 0.3f, h * 0.43f })
                    MoLoft(m, MoRing(0f, 0f, Radius(y) / 0.924f + 0.2f, Radius(y) / 0.924f + 0.2f, 8), y, MoRing(0f, 0f, Radius(y + 0.4f) / 0.924f + 0.05f, Radius(y + 0.4f) / 0.924f + 0.05f, 8), y + 0.4f, stone, Surface.Stone);
                for (int i = 0; i < 12; i++)
                {
                    int face = (i * 3) % 4;
                    float y = h * 0.13f + i * h * 0.033f, r = Radius(y) + 0.1f;
                    var f = MeshData.Wall(face, 0f, 0f, r * 2f, r * 2f);
                    MoWindow(m, f, r, y, y + 1.9f, 0.38f, MoRound, stone, true);
                }
            }
            else
                for (int i = 0; i < 4; i++)
                {
                    float r = Radius(h * 0.35f) + 0.1f;
                    m.Panel(MeshData.Wall(i, 0f, 0f, r * 2f, r * 2f), r - 0.4f, h * 0.3f, r + 0.4f, h * 0.45f, MoGlass, Surface.Lamp);
                }

            // corbelled collar out to the tank
            MoLoft(m, MoRing(0f, 0f, r1, r1, sides), neck, MoRing(0f, 0f, r1 + (tr - r1) * 0.35f, r1 + (tr - r1) * 0.35f, sides), neck + (tank - neck) * 0.5f, stone, Surface.Stone);
            MoLoft(m, MoRing(0f, 0f, r1 + (tr - r1) * 0.35f, r1 + (tr - r1) * 0.35f, sides), neck + (tank - neck) * 0.5f, MoRing(0f, 0f, tr + 0.15f, tr + 0.15f, sides), tank, brick, Surface.Brick);
            if (near)
                for (int i = 0; i < 16; i++)
                {
                    double a = (i + 0.5) * Math.PI / 8.0;
                    float sx = (float)Math.Sin(a), sz = (float)Math.Cos(a);
                    var side = new P3(sz, 0f, -sx) * 0.2f;
                    P3 p = new P3(sx * r1, neck - 0.6f, sz * r1), q = new P3(sx * (tr + 0.1f), tank - 0.15f, sz * (tr + 0.1f));
                    var drop = new P3(0f, -0.55f, 0f);
                    m.Quad(p + side, p - side, q - side + drop, q + side + drop, stone, Surface.Stone);
                    m.Quad(q + side + drop, q - side + drop, q - side, q + side, stone, Surface.Stone);
                }

            // the tank house: brick bays with arched windows between timber posts
            MoDrum(m, 0f, 0f, tank, tank + 0.5f, tr + 0.3f, sides, stone, Surface.Stone);
            MoDrum(m, 0f, 0f, tank + 0.5f, top, tr - 0.1f, sides, brick, Surface.Brick);
            var ring = MoRing(0f, 0f, tr - 0.1f, tr - 0.1f, sides);
            for (int i = 0; i < sides; i++)
            {
                var f = MoRingFace(ring, i);
                float len = f.Length;
                MoWindow(m, f, len * 0.5f, tank + (top - tank) * 0.235f, top - (top - tank) * 0.205f, len * 0.27f, MoRound, stone, near);
                if (!near) continue;
                m.Ledge(f, -0.16f, tank + 0.5f, 0.16f, top - 0.4f, 0.22f, Palette.DarkTimber, Surface.Wood);
                MoStroke(m, f, 0.2f, top - 1.2f, len - 0.2f, top - 0.5f, 0.2f, Palette.DarkTimber, 0.07f, Surface.Wood);
            }
            MoDrum(m, 0f, 0f, top - 0.4f, top, tr + 0.25f, sides, stone, Surface.Stone);
            if (near) MoRail(m, top, 1f, tr + 0.15f, 16, Palette.Charcoal);

            // the copper hat: bell-cast cone, dormers, lantern and weathervane
            float eave = tr + 0.1f;
            MoRevolve(m, 0f, 0f, sides, roof, Surface.Metal, eave, top, eave * 0.76f, h * 0.82f, eave * 0.42f, h * 0.87f, eave * 0.24f, h * 0.905f);
            MoDrum(m, 0f, 0f, h * 0.9f, h * 0.905f, eave * 0.32f, 8, stone, Surface.Stone);
            MoDrum(m, 0f, 0f, h * 0.905f, h * 0.937f, eave * 0.22f, 8, Palette.WarmGlow, Surface.Lamp);
            MoCone(m, MoRing(0f, 0f, eave * 0.32f, eave * 0.32f, 8), h * 0.937f, 0f, 0f, h * 0.975f, roof, Surface.Metal);
            MoFinial(m, 0f, h * 0.965f, 0f, h - 0.05f, Palette.Bronze);
            if (!near) return;
            for (int i = 0; i < 4; i++)
            {
                var f = MeshData.Wall(i, 0f, 0f, eave * 1.5f, eave * 1.5f);
                float u = eave * 0.75f;
                m.Ledge(f, u - 0.6f, h * 0.812f, u + 0.6f, h * 0.84f, 0.15f, stone, Surface.Stone);
                MoDisc(m, f, u, h * 0.826f, 0.34f, 8, MoGlass, Surface.Lamp, 0.18f);
                m.Tri(f.At(u - 0.75f, h * 0.84f, 0.2f), f.At(u, h * 0.865f, 0.2f), f.At(u + 0.75f, h * 0.84f, 0.2f), roof, Surface.Metal);
            }

            // the door: a gabled porch with a deep arch and steps
            float pz = -R * 0.92f, ph = R * 0.26f;
            MoStairs(m, 0f, -d * 0.5f - 0.4f, ph * 2.2f, 4, 0.2f, 0.28f, stone);
            MoBox(m, -ph, 0.8f, pz + 1f, ph, 5f, -r0 * 0.8f, brick, Surface.Brick);
            var porch = MoFront(-ph, pz, ph * 2f);
            MoFacade(m, porch, 0.8f, 5f, 1f, brick, Surface.Brick, stone, Palette.DarkTimber, Surface.Wood, new[] { new MoHole(ph, ph * 0.62f, 0.8f, 3.2f, ph * 0.62f) }, 10);
            MoPediment(m, 0f, pz, 5f, ph * 2f + 0.3f, 1.4f, -pz - r0 * 0.8f, brick, roof, stone);
            MoClock(m, MoFront(-1f, -Radius(h * 0.52f) - 0.12f, 2f), 1f, h * 0.515f, 1.2f, true);
            for (int k = -1; k <= 1; k += 2) MoLampPost(m, k * (ph + 0.9f), 0.8f, pz + 0.8f, 3f);
        }

        // ================================================================ republic fountain

        /// <summary>The main basin: the radius of the water (to the corners of the octagon) and its height.</summary>
        static void MoBasin(float w, float d, out float radius, out float water)
        {
            radius = MoMin(w, d) * 0.5f - 2.3f;
            water = 0.82f;
        }

        static void MoFountain(MeshData m, BuildingSpec s, float w, float d, float h, bool near)
        {
            int stone = s.Wall, bronze = s.RoofColor, dark = Palette.DarkStone, patina = Palette.CopperPatina;
            float R = MoMin(w, d) * 0.5f - 0.2f;
            MoBasin(w, d, out float basin, out float water);

            // two steps up and the octagonal basin wall
            MoDrum(m, 0f, 0f, -0.3f, 0.2f, R, 8, dark, Surface.Stone);
            MoDrum(m, 0f, 0f, 0.2f, 0.38f, R - 0.7f, 8, stone, Surface.Stone);
            var outer = MoRing(0f, 0f, basin + 0.6f, basin + 0.6f, 8);
            var lip = MoRing(0f, 0f, basin + 0.75f, basin + 0.75f, 8);
            var inner = MoRing(0f, 0f, basin, basin, 8);
            MoLoft(m, outer, 0.38f, outer, 0.95f, stone, Surface.Stone);
            MoLoft(m, outer, 0.95f, lip, 1.02f, stone, Surface.Stone);
            MoLoft(m, lip, 1.02f, lip, 1.15f, stone, Surface.Stone);
            MoLoft(m, lip, 1.15f, inner, 1.15f, stone, Surface.Stone);
            MoLoft(m, inner, 1.15f, inner, 0.38f, dark, Surface.Stone);

            // the stem: plinth, great bowl, upper bowl and the figure of the Republic
            int sides = near ? 16 : 8;
            MoDrum(m, 0f, 0f, 0.38f, 1.5f, basin * 0.3f, 8, dark, Surface.Stone);
            MoDrum(m, 0f, 0f, 1.5f, 2.9f, basin * 0.19f, 8, stone, Surface.Stone);
            float bowl = basin * 0.47f, bowl2 = basin * 0.27f;
            MoRevolve(m, 0f, 0f, sides, stone, Surface.Stone, basin * 0.13f, 2.9f, bowl * 0.7f, 3.35f, bowl, 3.95f, bowl + 0.14f, 4.05f, bowl + 0.14f, 4.2f);
            MoLoft(m, MoRing(0f, 0f, bowl + 0.14f, bowl + 0.14f, sides), 4.2f, MoRing(0f, 0f, bowl - 0.2f, bowl - 0.2f, sides), 4.2f, stone, Surface.Stone);
            MoCone(m, MoRing(0f, 0f, bowl - 0.2f, bowl - 0.2f, sides), 4.2f, 0f, 0f, 4.05f, MoSkyGlass, Surface.Matte);
            MoDrum(m, 0f, 0f, 4f, 5.8f, basin * 0.09f, 8, stone, Surface.Stone);
            MoRevolve(m, 0f, 0f, sides, bronze, Surface.Metal, basin * 0.07f, 5.8f, bowl2 * 0.75f, 6.1f, bowl2, 6.5f, bowl2, 6.65f);
            MoCone(m, MoRing(0f, 0f, bowl2, bowl2, sides), 6.65f, 0f, 0f, 6.55f, MoSkyGlass, Surface.Matte);
            float plinth = 7.4f;
            MoDrum(m, 0f, 0f, 6.5f, plinth, basin * 0.085f, 8, stone, Surface.Stone);
            MoFigure(m, 0f, plinth, 0f, (h - 0.15f - plinth) * 0.99f, patina);
            if (near)
            {
                // the laurel ring at the figure's feet and masks on the stem
                for (int i = 0; i < 8; i++)
                {
                    double a = i * Math.PI / 4.0;
                    float sx = (float)Math.Sin(a), sz = (float)Math.Cos(a);
                    MoBox(m, sx * basin * 0.19f - 0.22f, 2.1f, sz * basin * 0.19f - 0.22f, sx * basin * 0.19f + 0.22f, 2.6f, sz * basin * 0.19f + 0.22f, bronze, Surface.Metal);
                }
            }

            // four attendant figures on their pedestals, each throwing water in toward the middle
            float q = basin * 0.66f;
            for (int i = 0; i < 4; i++)
            {
                double a = i * Math.PI * 0.5 + Math.PI * 0.25;
                float sx = (float)Math.Sin(a), sz = (float)Math.Cos(a), x = sx * q, z = sz * q;
                MoDrum(m, x, z, 0.38f, 1.7f, 0.75f, 6, stone, Surface.Stone);
                MoFigure(m, x, 1.7f, z, 2.3f, patina);
                Jet(new P3(sx * (q - 0.7f), 1.8f, sz * (q - 0.7f)), new P3(sx * basin * 0.28f, water, sz * basin * 0.28f), 1.7f, near ? 8 : 3, 0.14f);
            }

            // falling water from both bowls and a ring of jets at the rim
            int falls = near ? 8 : 4;
            for (int i = 0; i < falls; i++)
            {
                double a = (i + 0.5) * Math.PI * 2.0 / falls;
                float sx = (float)Math.Sin(a), sz = (float)Math.Cos(a);
                Jet(new P3(sx * (bowl + 0.1f), 4.15f, sz * (bowl + 0.1f)), new P3(sx * (bowl + 1.1f), water, sz * (bowl + 1.1f)), 0.25f, near ? 5 : 2, 0.2f);
                if (!near) continue;
                Jet(new P3(sx * bowl2, 6.6f, sz * bowl2), new P3(sx * bowl * 0.8f, 4.15f, sz * bowl * 0.8f), 0.3f, 4, 0.14f);
                var o = new P3((float)Math.Sin(i * Math.PI / 4.0), 0f, (float)Math.Cos(i * Math.PI / 4.0));
                Jet(o * (basin - 0.3f) + new P3(0f, 1.05f, 0f), o * (basin * 0.82f) + new P3(0f, water, 0f), 1.1f, 6, 0.09f);
            }

            // lamps at the four corners of the square the fountain stands in
            for (int ix = -1; ix <= 1; ix += 2)
                for (int iz = -1; iz <= 1; iz += 2)
                    MoLampPost(m, ix * (w * 0.5f - 0.9f), 0f, iz * (d * 0.5f - 0.9f), MoMin(4.2f, h * 0.45f));

            void Jet(P3 from, P3 to, float lift, int segments, float thick)
            {
                var flat = new P3(to.X - from.X, 0f, to.Z - from.Z).Normalized;
                var across = new P3(flat.Z, 0f, -flat.X);
                P3 At(int i)
                {
                    float t = i / (float)segments;
                    return from + (to - from) * t + new P3(0f, lift * 4f * t * (1f - t), 0f);
                }
                for (int i = 0; i < segments; i++)
                {
                    P3 p = At(i), n = At(i + 1);
                    float wp = thick * (0.5f + 0.7f * i / segments), wn = thick * (0.5f + 0.7f * (i + 1) / segments);
                    m.Quad(p - across * wp, p + across * wp, n + across * wn, n - across * wn, MoSkyGlass, Surface.Matte);
                    m.Quad(p + across * wp, p - across * wp, n - across * wn, n + across * wn, MoSkyGlass, Surface.Matte);
                }
            }
        }
    }
}
