using System;

namespace TerribleTransit.CityGen
{
    /// <summary>The great halls: the old market, the central station and the exhibition palace.</summary>
    public static partial class Arch
    {
        /// <summary>Points of a half ellipse (power 2) or parabola over x = -half..half, left to right.</summary>
        static void MoArc(float half, float spring, float rise, int seg, bool parabola, out float[] x, out float[] y)
        {
            x = new float[seg + 1]; y = new float[seg + 1];
            for (int i = 0; i <= seg; i++)
            {
                double t = Math.PI * i / seg;
                x[i] = i == seg ? half : (float)(-half * Math.Cos(t));
                double u = x[i] / half;
                y[i] = i == 0 || i == seg ? spring : spring + rise * (float)(parabola ? 1.0 - u * u : Math.Sin(t));
            }
        }

        /// <summary>One segment of a vault whose axis runs along z, seen from above.</summary>
        static void MoVaultZ(MeshData m, float cx, float x0, float y0, float x1, float y1, float z0, float z1, int color, int surface) =>
            m.Quad(new P3(cx + x0, y0, z0), new P3(cx + x0, y0, z1), new P3(cx + x1, y1, z1), new P3(cx + x1, y1, z0), color, surface);

        /// <summary>The flat end of such a vault, facing -z when front.</summary>
        static void MoVaultEnd(MeshData m, float cx, float[] x, float[] y, float spring, float z, bool front, int color, int surface)
        {
            var c = new P3(cx, spring, z);
            for (int i = 0; i + 1 < x.Length; i++)
            {
                P3 a = new P3(cx + x[i], y[i], z), b = new P3(cx + x[i + 1], y[i + 1], z);
                if (front) m.Tri(c, a, b, color, surface); else m.Tri(c, b, a, color, surface);
            }
        }

        /// <summary>A free-standing arch rib of rectangular section between z0 and z1: both faces, its back and its soffit.</summary>
        static void MoArchRib(MeshData m, float cx, float half, float spring, float rise, float thick, float z0, float z1, int seg, bool parabola, int color, int surface)
        {
            MoArc(half, spring, rise, seg, parabola, out var ix, out var iy);
            MoArc(half + thick, spring, rise + thick, seg, parabola, out var ox, out var oy);
            for (int i = 0; i < seg; i++)
            {
                m.Quad(new P3(cx + ix[i], iy[i], z0), new P3(cx + ox[i], oy[i], z0), new P3(cx + ox[i + 1], oy[i + 1], z0), new P3(cx + ix[i + 1], iy[i + 1], z0), color, surface);
                m.Quad(new P3(cx + ix[i + 1], iy[i + 1], z1), new P3(cx + ox[i + 1], oy[i + 1], z1), new P3(cx + ox[i], oy[i], z1), new P3(cx + ix[i], iy[i], z1), color, surface);
                MoVaultZ(m, cx, ox[i], oy[i], ox[i + 1], oy[i + 1], z0, z1, color, surface);
                MoVaultZ(m, cx, ix[i + 1], iy[i + 1], ix[i], iy[i], z0, z1, color, surface);
            }
        }

        /// <summary>Radiating and concentric glazing bars on a half-round screen at z, facing -z or +z.</summary>
        static void MoFanlight(MeshData m, float cx, float half, float spring, float rise, float z, bool front, int rays, int color, bool parabola = false)
        {
            var f = front ? MoFront(cx - half, z, half * 2f) : MoBack(cx + half, z, half * 2f);
            for (int i = 1; i < rays; i++)
            {
                double t = Math.PI * i / rays;
                float u = half - (float)Math.Cos(t) * half * 0.97f;
                double n = (u - half) / half;
                float v = spring + rise * 0.97f * (float)(parabola ? 1.0 - n * n : Math.Sin(t));
                if (parabola) MoStroke(m, f, u, spring, u, v, 0.2f, color, 0.08f, Surface.Metal);
                else MoStroke(m, f, half, spring, u, v, 0.2f, color, 0.08f, Surface.Metal);
            }
            foreach (float k in new[] { 0.4f, 0.72f })
            {
                MoArc(half * k, spring, rise * k, 10, false, out var x, out var y);
                if (parabola) MoStroke(m, f, half * k * 0.6f, spring + rise * (k - 0.2f), half * 2f - half * k * 0.6f, spring + rise * (k - 0.2f), 0.18f, color, 0.1f, Surface.Metal);
                else
                    for (int i = 0; i < 10; i++)
                        MoStroke(m, f, half + x[i], y[i], half + x[i + 1], y[i + 1], 0.18f, color, 0.1f, Surface.Metal);
            }
            MoStroke(m, f, 0f, spring + 0.1f, half * 2f, spring + 0.1f, 0.32f, color, 0.12f, Surface.Metal);
        }

        // ================================================================ old market hall

        static void MoMarketHall(MeshData m, BuildingSpec s, float w, float d, float h, bool near)
        {
            int wall = s.Wall, roof = s.RoofColor, trim = Palette.Ashlar;
            float hw = w * 0.5f, hd = d * 0.5f;
            float zf = -hd + 1.4f, zb = hd - 0.8f, x0 = -hw + 0.8f, x1 = hw - 0.8f;
            float fy = 0.6f, eSide = h * 0.42f, eMid = h * 0.62f, cw = (x1 - x0) * 0.21f;
            float riseSide = h * 0.16f, riseMid = h * 0.18f, rec = MoMin(1.6f, d * 0.1f);
            float zc = (zf + zb) * 0.5f, len = zb - zf;
            int seg = near ? 12 : 5;

            if (near) MoStairs(m, 0f, -hd - 0.5f, w - 5f, 3, fy / 3f, 0.35f, trim);
            MoBox(m, x0 - 0.2f, -0.3f, near ? -hd + 0.55f : -hd + 0.2f, x1 + 0.2f, fy, zb + 0.2f, Palette.DarkStone);

            // bodies: the middle one set back behind its great arch
            MoBox(m, -cw, fy, zf + rec, cw, eMid, zb, wall, Surface.Brick, false);
            MoBox(m, x0, fy, zf + 0.45f, -cw, eSide, zb, wall, Surface.Brick);
            MoBox(m, cw, fy, zf + 0.45f, x1, eSide, zb, wall, Surface.Brick);

            float half = cw - 1.7f, spring = eMid - 0.5f - half;
            if (spring < fy + 1.5f) { spring = fy + 1.5f; half = MoMax(1f, eMid - 0.5f - spring); }
            var great = new[] { new MoHole(cw, half, fy, spring, half) };
            var middle = MoFront(-cw, zf, cw * 2f);
            if (near) MoFacade(m, middle, fy, eMid, rec, wall, Surface.Brick, trim, MoGlass, Surface.Lamp, great, seg);
            else
            {
                m.Panel(middle, 0f, fy, cw * 2f, eMid, wall, Surface.Brick, 0f);
                MoFill(m, middle, great[0], -0.08f, MoGlass, Surface.Lamp, 4);
                MoArchivolt(m, middle, great[0], 0.8f, 0.15f, trim, 4);
            }
            if (near)
            {
                MoFanlight(m, 0f, half, spring, half, zf + rec, true, 9, Palette.CopperPatina);
                var back = MoFront(-half, zf + rec, half * 2f);
                for (int i = 0; i <= 6; i++) MoStroke(m, back, i * half / 3f, fy, i * half / 3f, spring, 0.24f, Palette.CopperPatina, 0.09f, Surface.Metal);
                for (int i = 0; i < 4; i++) m.Panel(back, half * 0.35f + i * half * 0.34f, fy, half * 0.35f + i * half * 0.34f + half * 0.28f, fy + 2.6f, Palette.DarkTimber, Surface.Wood, 0.12f);
                // a second, outer order of brick and stone round the great arch
                MoArchivolt(m, middle, new MoHole(cw, half + 0.5f, fy, spring, half + 0.5f), 0.32f, 0.16f, Palette.BrickBrown, 12);
                m.Ledge(middle, cw - 0.5f, spring + half - 0.1f, cw + 0.5f, spring + half + 1.1f, 0.4f, trim, Surface.Stone);
            }

            // side bays: two arches a side between brick piers, striped awnings over the stalls
            for (int side = -1; side <= 1; side += 2)
            {
                float a = side < 0 ? x0 : cw, b = side < 0 ? -cw : x1, width = b - a;
                var f = MoFront(a, zf, width);
                var holes = MoRow(0.5f, width - 0.5f, 2, 0.7f, fy, fy + eSide * 0.38f, MoRound);
                if (near)
                {
                    MoFacade(m, f, fy, eSide, 0.45f, wall, Surface.Brick, trim, MoGlass, Surface.Lamp, holes, seg);
                    foreach (var o in holes)
                    {
                        var at = MoFront(a + o.U - o.Half, zf + 0.45f, o.Half * 2f);
                        MoStroke(m, at, o.Half, fy, o.Half, o.Spring + o.Rise * 0.95f, 0.14f, Palette.CopperPatina, 0.07f, Surface.Metal);
                        MoStroke(m, at, 0f, o.Spring, o.Half * 2f, o.Spring, 0.16f, Palette.CopperPatina, 0.08f, Surface.Metal);
                        int stripes = 6;
                        float sw = o.Half * 2f / stripes;
                        for (int k = 0; k < stripes; k++)
                        {
                            float u = o.U - o.Half + k * sw;
                            P3 p = f.At(u, o.Spring + 0.1f, -0.1f), q = f.At(u + sw, o.Spring + 0.1f, -0.1f);
                            P3 p2 = f.At(u, o.Spring - 0.55f, 0.8f), q2 = f.At(u + sw, o.Spring - 0.55f, 0.8f);
                            int colour = k % 2 == 0 ? Palette.Cream : (side < 0 ? Palette.Sage : Palette.Terracotta);
                            m.Quad(p2, p, q, q2, colour, Surface.Fabric);
                            m.Quad(p, p2, q2, q, colour, Surface.Fabric);
                        }
                    }
                    for (int k = 0; k <= 2; k++)
                    {
                        float u = MoClamp(0.5f + k * (width - 1f) / 2f, 0.4f, width - 0.4f);
                        m.Ledge(f, u - 0.32f, fy, u + 0.32f, eSide - 0.3f, 0.3f, wall, Surface.Brick);
                        m.Ledge(f, u - 0.42f, eSide - 1.1f, u + 0.42f, eSide - 0.7f, 0.42f, trim, Surface.Stone);
                    }
                    m.Ledge(f, 0f, eSide - 0.3f, width, eSide + 0.05f, 0.45f, trim, Surface.Stone);
                }
                else foreach (var o in holes) MoFill(m, f, o, -0.5f, MoGlass, Surface.Lamp, 3);
                // the pitched copper roof of the side nave
                float cx = (a + b) * 0.5f;
                m.Gable(cx, eSide, zc, width, len, riseSide, false, roof, wall, Surface.Brick);
                var gf = MoFront(a, zf, width);
                MoStroke(m, gf, 0f, eSide + 0.05f, width * 0.5f, eSide + riseSide + 0.1f, 0.34f, trim, 0.1f);
                MoStroke(m, gf, width * 0.5f, eSide + riseSide + 0.1f, width, eSide + 0.05f, 0.34f, trim, 0.1f);
                if (near)
                {
                    MoDisc(m, gf, width * 0.5f, eSide + riseSide * 0.42f, riseSide * 0.3f, 12, trim, Surface.Stone, 0.06f);
                    MoDisc(m, gf, width * 0.5f, eSide + riseSide * 0.42f, riseSide * 0.22f, 12, MoGlass, Surface.Lamp, 0.1f);
                    MoFinial(m, cx, eSide + riseSide - 0.1f, zf + 0.2f, eSide + riseSide + 1.4f, Palette.CopperPatina);
                }
            }

            // middle roof, its gable and the clerestory lantern along the ridge
            m.Gable(0f, eMid, zc, cw * 2f, len, riseMid, false, roof, wall, Surface.Brick);
            var gable = MoFront(-cw, zf, cw * 2f);
            MoStroke(m, gable, 0f, eMid + 0.05f, cw, eMid + riseMid + 0.1f, 0.42f, trim, 0.12f);
            MoStroke(m, gable, cw, eMid + riseMid + 0.1f, cw * 2f, eMid + 0.05f, 0.42f, trim, 0.12f);
            if (near)
            {
                m.Ledge(gable, 0f, eMid - 0.05f, cw * 2f, eMid + 0.3f, 0.3f, trim, Surface.Stone);
                MoClock(m, gable, cw, eMid + riseMid * 0.45f, riseMid * 0.32f, true);
            }
            float lw = cw * 0.24f, ly = eMid + riseMid * 0.62f, lh = h * 0.12f, l0 = zf + len * 0.14f, l1 = zb - len * 0.1f;
            MoBox(m, -lw, ly, l0, lw, ly + lh, l1, Palette.Cream, Surface.PaintArch, false);
            m.Gable(0f, ly + lh, (l0 + l1) * 0.5f, lw * 2f + 0.6f, l1 - l0 + 0.4f, h * 0.05f, false, roof, Palette.Cream);
            for (int side = 1; side <= 3; side += 2)
            {
                var f = MeshData.Wall(side, 0f, (l0 + l1) * 0.5f, lw * 2f, l1 - l0);
                int n = near ? MoCount(f.Length, 1.7f, 3, 16) : 1;
                for (int i = 0; i < n; i++)
                    m.Panel(f, f.Length * (i + 0.12f) / n, ly + lh * 0.42f, f.Length * (i + 0.88f) / n, ly + lh * 0.88f, MoGlass, Surface.Lamp, 0.06f);
            }
            MoFinial(m, 0f, ly + lh + h * 0.04f, l0 + 0.6f, h - 0.1f, Palette.Bronze);

            // twin turrets flanking the great arch
            float tt = MoMin(1.35f, cw * 0.16f), ty = h * 0.8f;
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * cw, tz = zf - 0.35f + tt;
                MoBox(m, x - tt, fy, tz - tt, x + tt, ty, tz + tt, wall, Surface.Brick);
                MoBox(m, x - tt - 0.2f, ty, tz - tt - 0.2f, x + tt + 0.2f, ty + 0.45f, tz + tt + 0.2f, trim);
                m.Prism(x, ty + 0.45f, tz, tt * 0.9f, tt * 0.9f, h * 0.035f, 8, Palette.Cream, Surface.Stone, false);
                MoDome(m, x, tz, ty + 0.45f + h * 0.035f, h * 0.94f, tt * 1.05f, 8, near ? 3 : 2, roof);
                MoFinial(m, x, h * 0.93f, tz, h - 0.05f, Palette.Bronze);
                var f = MoFront(x - tt, tz - tt, tt * 2f);
                if (near)
                {
                    for (int k = 1; k <= 3; k++) m.Ledge(f, 0f, ty * k * 0.25f, tt * 2f, ty * k * 0.25f + 0.2f, 0.12f, trim, Surface.Stone);
                    for (int k = 1; k <= 3; k++) MoWindow(m, f, tt, ty * k * 0.25f + 0.6f, ty * k * 0.25f + 2.4f, 0.4f, MoRound, trim, false);
                }
                else m.Panel(f, tt - 0.35f, ty * 0.55f, tt + 0.35f, ty * 0.9f, MoGlass, Surface.Lamp);
            }

            // flanks and rear: the same arched bay, over and over
            foreach (var f in new[] { MoRight(x1, zf + 0.45f, zb - zf - 0.45f), MoLeft(x0, zb, zb - zf - 0.45f), MoBack(x1, zb, x1 - x0) })
            {
                int n = near ? MoCount(f.Length, 4.4f, 3, 9) : 3;
                float bay = f.Length / n;
                for (int i = 0; i < n; i++)
                {
                    float u = bay * (i + 0.5f);
                    MoWindow(m, f, u, fy + 1.2f, eSide - 0.9f, MoMin(1.4f, bay * 0.32f), MoRound, trim, near);
                    if (near) m.Ledge(f, MoMax(0f, bay * i - 0.25f), fy, bay * i + 0.25f, eSide - 0.3f, 0.2f, wall, Surface.Brick);
                }
                if (near) m.Ledge(f, 0f, eSide - 0.3f, f.Length, eSide + 0.05f, 0.35f, trim, Surface.Stone);
            }
            if (!near) return;
            for (int side = -1; side <= 1; side += 2)
                MoLampPost(m, side * (cw + 2.2f), fy, zf - 0.7f, 3.6f);
        }

        // ================================================================ central station

        static void MoStation(MeshData m, BuildingSpec s, float w, float d, float h, bool near)
        {
            int wall = s.Wall, roof = s.RoofColor, trim = wall == Palette.Ashlar ? Palette.Cream : Palette.Ashlar;
            int iron = Palette.CopperPatina;
            float hw = w * 0.5f, hd = d * 0.5f;
            float zf = -hd + 1.5f, zb = zf + MoMin(8f, d * 0.34f), zEnd = hd - 0.6f, fy = 0.45f;
            float cw = w * 0.22f, e0 = h * 0.3f, e1 = h * 0.39f;
            int seg = near ? 16 : 7;

            if (near) MoStairs(m, 0f, -hd - 0.4f, w - 8f, 3, fy / 3f, 0.3f, Palette.DarkStone);
            MoBox(m, -hw + 0.5f, -0.3f, near ? -hd + 0.5f : -hd + 0.2f, hw - 0.5f, fy, hd - 0.3f, Palette.DarkStone);

            // entrance storey: five deep arches under a plain frieze that carries the station's name
            float rec = 1.5f;
            MoBox(m, -cw, fy, zf + rec, cw, e0, zb, wall, Surface.Stone, false);
            MoBox(m, -cw, e0, zf, cw, e1, zb, wall);
            var front = MoFront(-cw, zf, cw * 2f);
            var doors = MoRow(0.4f, cw * 2f - 0.4f, 5, 0.72f, fy, e0 * 0.56f, MoRound);
            for (int i = 0; i < doors.Length; i++)
                if (doors[i].Spring + doors[i].Rise > e0 - 0.5f)
                    doors[i] = new MoHole(doors[i].U, doors[i].Half, fy, doors[i].Spring, MoMax(0.3f, e0 - 0.5f - doors[i].Spring));
            if (near)
            {
                MoFacade(m, front, fy, e0, rec, wall, Surface.Stone, trim, MoGlass, Surface.Lamp, doors, 10);
                foreach (var o in doors)
                {
                    var at = MoFront(-cw + o.U - o.Half, zf + rec, o.Half * 2f);
                    for (int k = 0; k < 2; k++) m.Panel(at, o.Half * 0.18f + k * o.Half * 0.9f, fy, o.Half * 0.92f + k * o.Half * 0.9f, fy + 2.7f, Palette.DarkTimber, Surface.Wood, 0.1f);
                    MoStroke(m, at, 0f, fy + 2.95f, o.Half * 2f, fy + 2.95f, 0.22f, iron, 0.08f, Surface.Metal);
                    MoStroke(m, at, o.Half, fy + 3f, o.Half, o.Spring + o.Rise * 0.95f, 0.14f, iron, 0.09f, Surface.Metal);
                }
                m.Ledge(front, 0f, e0 - 0.3f, cw * 2f, e0, 0.35f, trim, Surface.Stone);
                m.Ledge(front, 0f, e1 - 0.05f, cw * 2f, e1 + 0.4f, 0.5f, trim, Surface.Stone);
                for (int i = 0; i <= 5; i++)
                {
                    float u = MoClamp(0.4f + (cw * 2f - 0.8f) * i / 5f, 0.35f, cw * 2f - 0.35f);
                    m.Ledge(front, u - 0.3f, fy, u + 0.3f, e0 - 0.3f, 0.3f, trim, Surface.Stone);
                }
            }
            else
            {
                m.Panel(front, 0f, fy, cw * 2f, e0, wall, Surface.Stone, 0f);
                foreach (var o in doors) MoFill(m, front, o, -0.1f, MoGlass, Surface.Lamp, 3);
            }

            // the great arched train hall, its mouth facing the street
            float rx = cw - 0.7f, ry = h * 0.93f - e1;
            float zs = zf + 1.1f;
            MoBox(m, -cw - 0.4f, fy, zb, cw + 0.4f, e1, zEnd, wall);
            MoArchRib(m, 0f, rx, e1, ry, 1.2f, zf - 0.1f, zf + 1.4f, seg, false, trim, Surface.Stone);
            MoArc(rx, e1, ry, seg, false, out var gx, out var gy);
            MoVaultEnd(m, 0f, gx, gy, e1, zs, true, MoGlass, Surface.Lamp);
            if (near) MoFanlight(m, 0f, rx, e1, ry, zs, true, 12, iron);
            else MoStroke(m, MoFront(-rx, zs, rx * 2f), rx, e1, rx, e1 + ry, 0.5f, iron, 0.1f);
            MoArc(rx + 1f, e1, ry + 1f, seg, false, out var vx, out var vy);
            for (int i = 0; i < seg; i++)
            {
                bool glazed = i >= seg * 3 / 8 && i < seg - seg * 3 / 8;
                MoVaultZ(m, 0f, vx[i], vy[i], vx[i + 1], vy[i + 1], zf + 1.4f, zEnd - 0.6f, glazed ? MoSkyGlass : roof, glazed ? Surface.Lamp : Surface.Metal);
            }
            MoArchRib(m, 0f, rx, e1, ry, 1.2f, zEnd - 0.6f, zEnd, seg, false, trim, Surface.Stone);
            MoVaultEnd(m, 0f, gx, gy, e1, zEnd - 0.3f, false, MoGlass, Surface.Lamp);
            if (near)
            {
                MoFanlight(m, 0f, rx, e1, ry, zEnd - 0.3f, false, 8, iron);
                int ribs = MoCount(zEnd - zf, 3.4f, 2, 7);
                for (int r = 1; r < ribs; r++)
                {
                    float z = zf + 1.4f + (zEnd - zf - 2f) * r / ribs;
                    MoArchRib(m, 0f, rx + 1f, e1, ry + 1f, 0.28f, z - 0.18f, z + 0.18f, 12, false, iron, Surface.Metal);
                }
            }
            MoBox(m, -1.1f, e1 + ry + 0.6f, zf + 2.5f, 1.1f, h - 0.45f, zEnd - 1.5f, trim, Surface.Metal, false);
            m.Gable(0f, h - 0.45f, (zf + 2.5f + zEnd - 1.5f) * 0.5f, 2.6f, zEnd - zf - 3.7f, 0.4f, false, roof, trim);
            for (int side = 1; side <= 3; side += 2)
            {
                var f = MeshData.Wall(side, 0f, (zf + zEnd + 1f) * 0.5f, 2.2f, zEnd - zf - 4f);
                m.Panel(f, 0.3f, e1 + ry + 0.95f, f.Length - 0.3f, h - 0.65f, MoGlass, Surface.Lamp, 0.05f);
            }

            // the hall's flanks and back below the vault: tall arched windows between buttresses
            foreach (var f in new[] { MoRight(cw + 0.4f, zb + 2f, zEnd - zb - 2f), MoLeft(-cw - 0.4f, zEnd, zEnd - zb - 2f), MoBack(cw + 0.4f, zEnd, cw * 2f + 0.8f) })
            {
                if (f.Length < 2f) continue;
                int n = near ? MoCount(f.Length, 4f, 1, 7) : 2;
                for (int i = 0; i < n; i++)
                {
                    float u = f.Length * (i + 0.5f) / n;
                    MoWindow(m, f, u, fy + 1.2f, e1 - 1.2f, MoMin(1.3f, f.Length / n * 0.32f), MoRound, trim, near);
                    if (near) m.Ledge(f, MoMax(0f, u - f.Length / n * 0.5f - 0.2f), fy, u - f.Length / n * 0.5f + 0.2f, e1 - 0.2f, 0.25f, trim, Surface.Stone);
                }
                if (near) m.Ledge(f, 0f, e1 - 0.35f, f.Length, e1, 0.35f, trim, Surface.Stone);
            }

            // twin clock towers
            float tx = cw + 3.3f, tw = MoMin(5.4f, hw - cw - 3f), th = h * 0.72f;
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * tx, z0 = zf - 0.3f, z1 = z0 + tw, cz = (z0 + z1) * 0.5f;
                MoBox(m, x - tw * 0.5f, fy, z0, x + tw * 0.5f, th, z1, wall);
                MoCornice(m, x - tw * 0.5f, z0, x + tw * 0.5f, z1, th, 0.55f, 0.3f, trim);
                float drum = h * 0.08f;
                m.Prism(x, th + 0.55f, cz, tw * 0.46f, tw * 0.46f, drum, 8, wall, Surface.Stone, true);
                float dy = th + 0.55f + drum;
                MoDome(m, x, cz, dy, h * 0.93f, tw * 0.48f, 8, near ? 4 : 2, iron);
                MoFinial(m, x, h * 0.92f, cz, h - 0.05f, Palette.Bronze);
                var f = MoFront(x - tw * 0.5f, z0, tw);
                MoClock(m, f, tw * 0.5f, th - tw * 0.42f, tw * 0.3f, near);
                var outer = side > 0 ? MoRight(x + tw * 0.5f, z0, tw) : MoLeft(x - tw * 0.5f, z1, tw);
                MoClock(m, outer, tw * 0.5f, th - tw * 0.42f, tw * 0.3f, near);
                if (near)
                {
                    foreach (var face in new[] { f, outer })
                    {
                        m.Ledge(face, 0f, e1 - 0.2f, tw, e1 + 0.2f, 0.18f, trim, Surface.Stone);
                        MoWindow(m, face, tw * 0.5f, e1 + 0.8f, th - tw * 0.85f, tw * 0.16f, MoRound, trim, true);
                        for (int k = 0; k <= 1; k++) m.Ledge(face, k * (tw - 0.5f), fy, k * (tw - 0.5f) + 0.5f, th, 0.16f, trim, Surface.Stone);
                    }
                    MoWindow(m, f, tw * 0.5f, fy, e0 * 0.7f, tw * 0.22f, MoRound, trim, true);
                    MoDisc(m, f, tw * 0.5f, e0 * 0.86f, 0.55f, 10, Palette.Bronze, Surface.Metal, 0.12f);
                }
                else m.Panel(f, tw * 0.3f, e1 + 1f, tw * 0.7f, th * 0.7f, MoGlass, Surface.Lamp);
            }

            // arcaded wings with mansard roofs, and the platform canopies behind them
            float a0 = tx + tw * 0.5f, a1 = hw - 0.6f;
            for (int side = -1; side <= 1; side += 2)
            {
                float xa = side < 0 ? -a1 : a0, xb = side < 0 ? -a0 : a1;
                if (xb - xa < 2f) continue;
                float wz = zf + 0.3f, wb = zb + 2f, top = e1;
                MoBox(m, xa, fy, wz + 0.8f, xb, top, wb, wall, Surface.Stone, false);
                m.Frustum((xa + xb) * 0.5f, top, (wz + wb) * 0.5f, xb - xa, wb - wz, h * 0.11f, 1.4f, roof, Palette.Charcoal);
                var f = MoFront(xa, wz, xb - xa);
                int bays = MoCount(f.Length, 2.9f, 2, 4);
                var arcade = MoRow(0.3f, f.Length - 0.3f, bays, 0.68f, fy, e0 * 0.52f, MoRound);
                if (near)
                {
                    MoFacade(m, f, fy, e0 * 0.92f, 0.8f, wall, Surface.Stone, trim, MoGlass, Surface.Lamp, arcade, 8);
                    MoBox(m, xa, e0 * 0.92f, wz, xb, top, wz + 0.8f, wall);
                    MoWindows(m, f, 0.3f, f.Length - 0.3f, bays, e0 * 0.92f + 0.5f, top - 0.5f, 0.5f, MoFlat, trim, true);
                    m.Ledge(f, 0f, e0 * 0.92f, f.Length, e0 * 0.92f + 0.25f, 0.3f, trim, Surface.Stone);
                    m.Ledge(f, 0f, top - 0.15f, f.Length, top + 0.25f, 0.45f, trim, Surface.Stone);
                    for (int i = 0; i < bays; i++)
                    {
                        float x = xa + 0.3f + (f.Length - 0.6f) * (i + 0.5f) / bays;
                        MoBox(m, x - 0.55f, top + 0.5f, wz + 0.4f, x + 0.55f, top + 1.7f, wz + 1.6f, trim);
                        m.Panel(MoFront(x - 0.55f, wz + 0.4f, 1.1f), 0.22f, top + 0.7f, 0.88f, top + 1.45f, MoGlass, Surface.Lamp, 0.05f);
                        MoSpike(m, x, top + 1.7f, wz + 1f, 0.7f, 0.8f, roof);
                    }
                    var end = side < 0 ? MoLeft(xa, wb, wb - wz - 0.8f) : MoRight(xb, wz + 0.8f, wb - wz - 0.8f);
                    MoWindows(m, end, 0.3f, end.Length - 0.3f, 3, fy + 1f, e0 * 0.8f, 0.45f, MoRound, trim, true);
                    MoWindows(m, end, 0.3f, end.Length - 0.3f, 3, e0 + 0.5f, top - 0.5f, 0.45f, MoFlat, trim, true);
                }
                else
                {
                    MoBox(m, xa, fy, wz, xb, top, wz + 0.8f, wall);
                    foreach (var o in arcade) MoFill(m, f, o, -0.06f, MoGlass, Surface.Lamp, 2);
                    m.Panel(f, 0.6f, e0 + 0.5f, f.Length - 0.6f, top - 0.6f, MoGlass, Surface.Lamp);
                }
                // platform canopies: folded iron roofs on slim posts
                for (float z = wb + 2.2f; z < zEnd - 1f; z += 5f)
                {
                    MoSlab(m, xa, 4.6f, z - 1.8f, xb, 4.85f, z + 1.8f, iron, Surface.Metal);
                    if (!near) continue;
                    for (int i = 0; i < 3; i++)
                    {
                        float x = xa + 0.4f + (xb - xa - 0.8f) * i / 2f;
                        m.Prism(x, fy, z, 0.18f, 0.14f, 4.15f, 6, Palette.Charcoal, Surface.Metal, false);
                        MoBox(m, x - 0.2f, 4.3f, z - 0.2f, x + 0.2f, 4.6f, z + 0.2f, Palette.WarmGlow, Surface.Lamp, false);
                    }
                    var fascia = MoFront(xa, z - 1.8f, xb - xa);
                    for (float u = 0.3f; u < fascia.Length - 0.3f; u += 0.7f)
                        m.Tri(fascia.At(u - 0.25f, 4.6f, 0.02f), fascia.At(u + 0.25f, 4.6f, 0.02f), fascia.At(u, 4.2f, 0.02f), Palette.Cream, Surface.PaintArch);
                }
            }
            if (!near) return;
            for (int side = -1; side <= 1; side += 2)
                MoLampPost(m, side * (cw - 0.6f), fy, zf - 0.9f, 3.4f);
        }

        // ================================================================ exhibition palace

        static void MoExhibition(MeshData m, BuildingSpec s, float w, float d, float h, bool near)
        {
            int glass = s.Wall, stone = s.RoofColor, rib = Palette.Cream;
            float hw = w * 0.5f, hd = d * 0.5f, fy = h * 0.046f;
            float c = w * 0.19f, zf = -hd + MoMin(5f, d * 0.09f) + 0.4f, zEnd = hd - 1f;
            int seg = near ? 18 : 8;

            if (near) MoStairs(m, 0f, -hd - 0.4f, c * 2f, 6, fy / 6f, 0.4f, Palette.Ashlar);
            MoBox(m, -hw + 0.6f, -0.3f, near ? -hd + 2f : -hd + 0.4f, hw - 0.6f, fy, hd - 0.6f, Palette.DarkStone);

            // central hall: a parabolic vault carried between three great concrete arches that stand above it
            float inner = c - 0.8f, rise = h * 0.8f - fy;
            float[] ribs = { zf, (zf + zEnd) * 0.5f - 0.8f, zEnd - 1.6f };
            foreach (float z in ribs)
                MoArchRib(m, 0f, c - 0.2f, fy, h * 0.96f - 1.4f - fy, 1.4f, z, z + 1.6f, seg, true, rib, Surface.Concrete);
            MoArc(inner, fy, rise, seg, true, out var x, out var y);
            float z0 = zf + 1f, z1 = zEnd - 0.4f;
            int slices = near ? 6 : 1;
            for (int k = 0; k < slices; k++)
                for (int i = 0; i < seg; i++)
                {
                    bool glazed = near ? k % 2 == 1 && i >= seg / 6 && i < seg - seg / 6 : i >= seg * 3 / 8 && i < seg - seg * 3 / 8;
                    MoVaultZ(m, 0f, x[i], y[i], x[i + 1], y[i + 1], z0 + (z1 - z0) * k / slices, z0 + (z1 - z0) * (k + 1) / slices,
                        glazed ? MoSkyGlass : stone, glazed ? Surface.Lamp : Surface.Concrete);
                }
            MoVaultEnd(m, 0f, x, y, fy, z0 + 0.3f, true, glass, Surface.Lamp);
            MoVaultEnd(m, 0f, x, y, fy, z1, false, glass, Surface.Lamp);
            var screen = MoFront(-inner, z0 + 0.3f, inner * 2f);
            int mullions = near ? 14 : 4;
            for (int i = 1; i < mullions; i++)
            {
                float u = inner * 2f * i / mullions, n = (u - inner) / inner;
                MoStroke(m, screen, u, fy, u, fy + rise * (1f - n * n) - 0.1f, 0.22f, rib, 0.08f, Surface.Metal);
            }
            for (int k = 1; k <= 3; k++)
            {
                float v = fy + rise * k * 0.24f, t = (float)Math.Sqrt(Math.Max(0f, 1f - (v - fy) / rise));
                MoStroke(m, screen, inner - inner * t + 0.1f, v, inner + inner * t - 0.1f, v, k == 1 ? 0.5f : 0.22f, rib, 0.1f, Surface.Metal);
            }

            // entrance: a wide canopy on pilotis, red letters' band and a row of doors behind
            float cy = fy + h * 0.17f, cz = -hd + 1.6f, cx = c - 2.5f;
            MoSlab(m, -cx, cy, cz, cx, cy + 0.55f, z0 + 0.3f, rib, Surface.Concrete);
            m.Panel(MoFront(-cx, cz, cx * 2f), 0.3f, cy + 0.08f, cx * 2f - 0.3f, cy + 0.47f, Palette.BrickRed, Surface.PaintArch);
            if (near)
            {
                for (int i = 0; i <= 6; i++)
                {
                    float px = -cx + 0.5f + (cx * 2f - 1f) * i / 6f;
                    m.Prism(px, fy, cz + 0.5f, 0.24f, 0.18f, cy - fy, 8, Palette.Charcoal, Surface.Metal, false);
                    if (i < 6) m.Panel(screen, inner - cx + (cx * 2f) * (i + 0.2f) / 6f, fy, inner - cx + (cx * 2f) * (i + 0.8f) / 6f, fy + 2.9f, Palette.Bronze, Surface.Metal, 0.14f);
                    if (i < 6) MoBox(m, px + cx / 6f - 0.3f, cy - 0.16f, cz + 1.2f, px + cx / 6f + 0.3f, cy, cz + 1.8f, Palette.WarmGlow, Surface.Lamp, false);
                }
                // a crest wheel over the canopy
                MoDisc(m, screen, inner, cy + h * 0.22f, h * 0.085f, 20, Palette.Bronze, Surface.Metal, 0.2f);
                MoClock(m, screen, inner, cy + h * 0.22f, h * 0.068f, true, 0.24f);
            }

            // wings: a raised glass storey on pilotis under a folded concrete roof
            float wy = h * 0.36f, wf = -hd + MoMin(4.4f, d * 0.08f), wg = wf + 2.4f, wb = hd - 1f, ly = fy + h * 0.18f;
            for (int side = -1; side <= 1; side += 2)
            {
                float a = side < 0 ? -hw + 0.8f : c + 1.2f, b = side < 0 ? -c - 1.2f : hw - 0.8f;
                if (b - a < 3f) continue;
                MoBox(m, a, fy, wg, b, ly, wb, Palette.TowerConcrete, Surface.Concrete, false);
                MoSlab(m, a, ly, wf, b, wy, wb, glass, Surface.PaintArch);
                var f = MoFront(a, wf, b - a);
                var ground = MoFront(a, wg, b - a);
                m.Panel(f, 0f, ly, f.Length, ly + 0.6f, rib, Surface.Concrete, 0.06f);
                m.Panel(f, 0f, wy - 0.7f, f.Length, wy, rib, Surface.Concrete, 0.06f);
                m.Panel(f, 0.4f, ly + 0.6f, f.Length - 0.4f, wy - 0.7f, MoGlass, Surface.Lamp, 0.04f);
                m.Panel(ground, 0.4f, fy + 0.3f, f.Length - 0.4f, ly - 0.4f, MoGlass, Surface.Lamp, 0.05f);
                if (near)
                {
                    int bays = MoCount(f.Length, 2.2f, 4, 16);
                    for (int i = 0; i <= bays; i++)
                    {
                        float u = MoClamp(f.Length * i / bays, 0.2f, f.Length - 0.2f);
                        m.Ledge(f, u - 0.12f, ly + 0.6f, u + 0.12f, wy - 0.7f, 0.45f, rib, Surface.Concrete);
                        MoStroke(m, ground, u, fy, u, ly, 0.16f, Palette.Charcoal, 0.09f, Surface.Metal);
                        if (i % 2 == 0) m.Prism(a + u, fy, wf + 0.35f, 0.26f, 0.2f, ly - fy, 8, rib, Surface.Concrete, false);
                    }
                }
                var rear = MoBack(b, wb, b - a);
                var flank = side < 0 ? MoLeft(a, wb, wb - wf) : MoRight(b, wf, wb - wf);
                foreach (var face in new[] { rear, flank })
                {
                    int n = near ? MoCount(face.Length, 4f, 3, 13) : 1;
                    for (int i = 0; i < n; i++)
                    {
                        m.Panel(face, face.Length * (i + 0.15f) / n, ly + 0.8f, face.Length * (i + 0.85f) / n, wy - 0.9f, MoGlass, Surface.Lamp, 0.05f);
                        if (near) m.Panel(face, face.Length * (i + 0.3f) / n, fy + 0.4f, face.Length * (i + 0.7f) / n, ly - 0.6f, MoGlass, Surface.Lamp, 0.05f);
                    }
                }
                // folded roof: ridges running back, each fold showing its gable to the street
                int folds = MoCount(b - a, near ? 4.6f : 8f, 2, 7);
                float fw = (b - a) / folds, peak = h * 0.1f, r0 = wf - 0.6f, r1 = wb + 0.4f;
                for (int i = 0; i < folds; i++)
                {
                    float xa = a + fw * i, xm = xa + fw * 0.5f, xb = xa + fw;
                    MoVaultZ(m, 0f, xa, wy, xm, wy + peak, r0, r1, stone, Surface.Concrete);
                    MoVaultZ(m, 0f, xm, wy + peak, xb, wy, r0, r1, stone, Surface.Concrete);
                    m.Tri(new P3(xa, wy, wf), new P3(xm, wy + peak, wf), new P3(xb, wy, wf), MoGlass, Surface.Lamp);
                    m.Tri(new P3(xa, wy, wb), new P3(xb, wy, wb), new P3(xm, wy + peak, wb), rib, Surface.Concrete);
                    var gf = MoFront(xa, r0, fw);
                    MoStroke(m, gf, 0f, wy, fw * 0.5f, wy + peak, 0.3f, rib, 0f, Surface.Concrete);
                    MoStroke(m, gf, fw * 0.5f, wy + peak, fw, wy, 0.3f, rib, 0f, Surface.Concrete);
                }
            }

            // flags along both wings: nothing else stands in front of the glass
            if (!near) return;
            int[] flags = { Palette.BrickRed, Palette.DustyBlue, Palette.Cream, Palette.Ochre, Palette.Sage, Palette.Terracotta };
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < 6; i++)
                {
                    float fx = side * (c + 4f + i * 3.4f);
                    if (Math.Abs(fx) > hw - 3.5f) break;
                    m.Prism(fx, fy, -hd + 2.6f, 0.12f, 0.07f, h * 0.34f, 5, Palette.Steel, Surface.Metal, true);
                    MoSlab(m, fx + 0.1f, fy + h * 0.24f, -hd + 2.55f, fx + 1.8f, fy + h * 0.33f, -hd + 2.65f, flags[i], Surface.Fabric);
                }
        }
    }
}
