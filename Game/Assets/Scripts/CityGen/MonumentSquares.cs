using System;
using System.Collections.Generic;

namespace TerribleTransit.CityGen
{
    /// <summary>The monuments' surroundings: the landmark squares and the superstructure of the route's river bridge.</summary>
    public static partial class Arch
    {
        const float MoPaving = 0.12f, MoInlay = 0.138f;
        /// <summary>Street furniture keeps this far from the bus route (nothing may stand within 10 m).</summary>
        const double MoRouteClear = 11;

        /// <summary>Flat surfaces of the landmark squares, built once: paving into ground, basins into water.</summary>
        public static void MonumentGround(MeshData ground, MeshData water, CityPlan city)
        {
            var config = city.Manifest.Config;
            int finish = config.DetailSeed != 0 ? config.DetailSeed : config.Seed;
            ground.ResetFrame(); water.ResetFrame();

            foreach (var building in city.Buildings)
            {
                if (!building.Landmark || building.Family != Family.Fountain) continue;
                var box = building.Footprint;
                MoBasin((float)box.Width, (float)box.Depth, out float radius, out float level);
                water.SetFrame(box.Center, box.Yaw);
                var ring = MoRing(0f, 0f, radius - 0.02f, radius - 0.02f, 8);
                for (int i = 0; i < ring.Length; i++)
                    water.Tri(new P3(0f, level, 0f), MoAt(ring[i], level), MoAt(ring[(i + 1) % ring.Length], level), Palette.GlassSky, Surface.Matte);
                water.ResetFrame();
            }

            foreach (var zone in city.Zones)
            {
                if (zone.Kind != ZoneKind.LandmarkPlaza || zone.Outline.Count < 3) continue;
                BuildingSpec monument = null;
                foreach (var building in city.Buildings)
                    if (building.Landmark && zone.Contains(building.Footprint.Center)) { monument = building; break; }
                var random = new CityRandom(finish, CityStream.Detail, CityRandom.Id(zone.Name));
                MoSquare(ground, city, zone, monument, ref random);
                ground.ResetFrame();
            }
        }

        /// <summary>A flat convex polygon facing up, whatever way round its points run.</summary>
        static void MoFlatPolygon(MeshData m, List<P2> poly, float y, int color, int surface = Surface.Stone)
        {
            for (int i = 1; i + 1 < poly.Count; i++)
            {
                P2 a = poly[0], b = poly[i], c = poly[i + 1];
                double up = (b.Z - a.Z) * (c.X - a.X) - (b.X - a.X) * (c.Z - a.Z);
                if (Math.Abs(up) < 0.02) continue;
                if (up < 0) { var t = b; b = c; c = t; }
                m.Tri(new P3((float)a.X, y, (float)a.Z), new P3((float)b.X, y, (float)b.Z), new P3((float)c.X, y, (float)c.Z), color, surface);
            }
        }

        static List<P2> MoInset(List<P2> poly, double by)
        {
            var result = poly;
            for (int i = 0; i < poly.Count && result.Count >= 3; i++)
            {
                var inward = Poly.InwardNormal(poly, i);
                result = Poly.Clip(result, poly[i] + inward * by, inward);
            }
            return result;
        }

        /// <summary>A rectangle given in the square's own axes, cut to the paved area.</summary>
        static void MoInlayRect(MeshData m, List<P2> area, P2 centre, P2 ax, P2 az, double x0, double z0, double x1, double z1, int color, float y)
        {
            var poly = new List<P2> { centre + ax * x0 + az * z0, centre + ax * x1 + az * z0, centre + ax * x1 + az * z1, centre + ax * x0 + az * z1 };
            for (int i = 0; i < area.Count && poly.Count >= 3; i++)
                poly = Poly.Clip(poly, area[i], Poly.InwardNormal(area, i));
            if (poly.Count >= 3) MoFlatPolygon(m, poly, y, color);
        }

        static void MoSquare(MeshData m, CityPlan city, LandUseZone zone, BuildingSpec monument, ref CityRandom random)
        {
            var outline = zone.Outline;
            MoFlatPolygon(m, outline, MoPaving, Palette.Paving);
            var area = MoInset(outline, 1.6);
            if (area.Count < 3) return;

            // a dark granite border along every side
            for (int i = 0; i < outline.Count; i++)
            {
                var inward = Poly.InwardNormal(outline, i);
                var strip = Poly.Clip(outline, outline[i] + inward * 1.1, inward * -1);
                if (strip.Count >= 3) MoFlatPolygon(m, strip, MoInlay, Palette.DarkStone);
            }

            var centre = monument != null ? monument.Footprint.Center : Poly.Centroid(outline);
            P2 az = monument != null ? monument.Footprint.AxisZ : new P2(0, 1);
            P2 ax = az.Right;
            var family = monument != null ? monument.Family : Family.Fountain;
            var footprint = monument != null ? monument.Footprint : new OBB(centre, 1, 1, 0);
            double reach = 0;
            foreach (var p in outline) reach = Math.Max(reach, P2.Distance(p, centre));

            switch (family)
            {
                case Family.MarketHall:
                    {
                        // setts in a chequer of brick and stone
                        int n = (int)(reach / 3.2) + 1;
                        for (int i = -n; i < n; i++)
                            for (int k = -n; k < n; k++)
                            {
                                if (((i + k) & 1) != 0) continue;
                                if (Math.Abs(i * 3.2 + 1.6) < footprint.Width * 0.5 - 1.6 && Math.Abs(k * 3.2 + 1.6) < footprint.Depth * 0.5 - 1.6) continue;
                                MoInlayRect(m, area, centre, ax, az, i * 3.2, k * 3.2, (i + 1) * 3.2, (k + 1) * 3.2, Palette.Ashlar, MoInlay);
                            }
                        break;
                    }
                case Family.Fountain:
                    {
                        // a compass rose: rings of pale and dark stone and sixteen rays
                        double room = double.MaxValue;
                        for (int i = 0; i < outline.Count; i++) room = Math.Min(room, P2.Dot(centre - outline[i], Poly.InwardNormal(outline, i)));
                        float max = (float)(room - 2.4);
                        int rings = 0;
                        for (float r = (float)footprint.Width * 0.5f + 0.8f; r + 1.1f < max; r += 3.6f, rings++)
                            MoRingInlay(m, centre, r + 1.1f, r, MoInlay, rings % 2 == 0 ? Palette.DarkStone : Palette.Terracotta);
                        float inner = (float)footprint.Width * 0.5f + 1.9f;
                        for (int i = 0; i < 16 && max > inner + 2f; i++)
                        {
                            double a = i * Math.PI / 8.0;
                            var dir = new P2(Math.Sin(a), Math.Cos(a));
                            var side = dir.Right * (i % 2 == 0 ? 0.75 : 0.35);
                            MoFlatPolygon(m, new List<P2> { centre + dir * inner - side, centre + dir * max, centre + dir * inner + side }, MoInlay + 0.008f, Palette.Limestone);
                        }
                        break;
                    }
                case Family.Museum:
                    {
                        // a carpet of stripes leading to the stair, and a grid beyond it
                        for (int i = -3; i <= 3; i++)
                            MoInlayRect(m, area, centre, ax, az, i * 2.6 - 0.5, -reach, i * 2.6 + 0.5, -footprint.Depth * 0.5 - 0.5, i % 2 == 0 ? Palette.Terracotta : Palette.Limestone, MoInlay);
                        for (double u = footprint.Width * 0.5 + 2.5; u < reach; u += 6)
                            foreach (double side in new[] { -1.0, 1.0 })
                                MoInlayRect(m, area, centre, ax, az, side * u - 0.3, -reach, side * u + 0.3, reach, Palette.Ashlar, MoInlay);
                        break;
                    }
                case Family.ExhibitionCentre:
                    {
                        // broad bands running toward the palace
                        for (double u = -reach; u < reach; u += 11)
                        {
                            MoInlayRect(m, area, centre, ax, az, u, -reach, u + 3.2, -footprint.Depth * 0.5 - 0.3, Palette.Limestone, MoInlay);
                            MoInlayRect(m, area, centre, ax, az, u + 4.2, -reach, u + 4.9, -footprint.Depth * 0.5 - 0.3, Palette.BrickRed, MoInlay);
                        }
                        break;
                    }
                default:
                    {
                        // library and university: a fine grid with a dark square at each crossing
                        for (double u = -Math.Ceiling(reach / 6) * 6; u <= reach; u += 6)
                        {
                            MoInlayRect(m, area, centre, ax, az, u - 0.18, -reach, u + 0.18, reach, Palette.Ashlar, MoInlay);
                            MoInlayRect(m, area, centre, ax, az, -reach, u - 0.18, reach, u + 0.18, Palette.Ashlar, MoInlay);
                            for (double v = -Math.Ceiling(reach / 6) * 6; v <= reach; v += 6)
                                if (Math.Abs(u) > footprint.Width * 0.5 || Math.Abs(v) > footprint.Depth * 0.5)
                                    MoInlayRect(m, area, centre, ax, az, u - 0.6, v - 0.6, u + 0.6, v + 0.6, Palette.DarkStone, MoInlay + 0.008f);
                        }
                        break;
                    }
            }

            // furniture: bollards round the edge, lamps inside them, then planters and benches, sculptures at the corners
            bool Free(P2 p, double clear, bool keepApproach)
            {
                if (!zone.Contains(p, -0.4) || city.Route.Distance(p) < MoRouteClear + clear) return false;
                if (monument == null) return true;
                var rel = p - footprint.Center;
                double x = Math.Abs(P2.Dot(rel, ax)), z = P2.Dot(rel, az);
                if (x < footprint.Width * 0.5 + clear + 0.6 && Math.Abs(z) < footprint.Depth * 0.5 + clear + 0.6) return false;
                return !keepApproach || z > 0 || x > Math.Max(5.0, footprint.Width * 0.24) + clear;
            }

            void Along(double inset, double spacing, Action<P2, P2, int> place)
            {
                var line = MoInset(outline, inset);
                if (line.Count < 3) return;
                for (int i = 0; i < line.Count; i++)
                {
                    P2 a = line[i], b = line[(i + 1) % line.Count];
                    double length = P2.Distance(a, b);
                    int count = (int)(length / spacing);
                    var dir = (b - a).Normalized;
                    for (int k = 0; k < count; k++) place(a + dir * (length * (k + 0.5) / count), dir, k);
                }
            }

            var mesh = m;
            Along(1.35, 3.4, (p, dir, k) =>
            {
                if (!Free(p, 0.3, false)) return;
                mesh.ResetFrame();
                mesh.Prism((float)p.X, MoPaving, (float)p.Z, 0.17f, 0.13f, 0.75f, 6, Palette.Charcoal, Surface.Metal, true);
                mesh.Prism((float)p.X, MoPaving + 0.75f, (float)p.Z, 0.19f, 0f, 0.18f, 6, Palette.Bronze, Surface.Metal, false);
            });
            Along(3.2, 13, (p, dir, k) =>
            {
                if (!Free(p, 0.4, true)) return;
                mesh.ResetFrame();
                mesh.Prism((float)p.X, MoPaving, (float)p.Z, 0.34f, 0.18f, 0.5f, 8, Palette.DarkStone, Surface.Stone, true);
                MoLampPost(mesh, (float)p.X, MoPaving + 0.5f, (float)p.Z, 3.8f);
            });
            int shrub = random.Chance(0.5) ? Palette.CanopyBright : Palette.HedgeGreen;
            Along(5.6, 8.5, (p, dir, k) =>
            {
                if (!Free(p, 1.6, true)) return;
                mesh.SetFrame(p, Math.Atan2(dir.X, dir.Z) * 180 / Math.PI);
                if (k % 2 == 0)
                {
                    mesh.Box(0f, MoPaving, 0f, 1.6f, 0.62f, 1.6f, Palette.Ashlar, Surface.Stone);
                    mesh.Box(0f, MoPaving + 0.62f, 0f, 1.8f, 0.14f, 1.8f, Palette.DarkStone, Surface.Stone);
                    mesh.Prism(0f, MoPaving + 0.76f, 0f, 0.55f, 0.75f, 0.45f, 6, shrub, Surface.Vegetation, false);
                    mesh.Prism(0f, MoPaving + 1.21f, 0f, 0.75f, 0f, 0.7f, 6, shrub, Surface.Vegetation, false);
                }
                else
                {
                    for (int side = -1; side <= 1; side += 2) mesh.Box(0f, MoPaving, side * 0.85f, 0.55f, 0.42f, 0.16f, Palette.Charcoal, Surface.Metal);
                    mesh.Box(0f, MoPaving + 0.42f, 0f, 0.6f, 0.1f, 2.2f, Palette.DarkTimber, Surface.Wood);
                }
                mesh.ResetFrame();
            });

            // one sculpture on a stepped pedestal near each corner that has room for it
            var middle = Poly.Centroid(outline);
            for (int i = 0; i < outline.Count; i++)
            {
                double distance = P2.Distance(outline[i], middle);
                if (distance < 14) continue;
                var p = outline[i] + (middle - outline[i]).Normalized * 10.5;
                int kind = random.Int(0, 2);
                if (!Free(p, 2.4, true)) continue;
                MoSculpture(m, p, Math.Atan2(ax.X, ax.Z) * 180 / Math.PI, kind);
            }
            m.ResetFrame();
        }

        static void MoRingInlay(MeshData m, P2 centre, float outer, float inner, float y, int color)
        {
            var o = MoRing((float)centre.X, (float)centre.Z, outer, outer, 32);
            var i = MoRing((float)centre.X, (float)centre.Z, inner, inner, 32);
            MoLoft(m, o, y, i, y, color, Surface.Stone);
        }

        static void MoSculpture(MeshData m, P2 at, double yaw, int kind)
        {
            m.SetFrame(at, yaw);
            m.Prism(0f, MoPaving, 0f, 2.3f, 2.3f, 0.16f, 8, Palette.Ashlar, Surface.Stone, true);
            m.Prism(0f, MoPaving + 0.16f, 0f, 1.7f, 1.7f, 0.18f, 8, Palette.DarkStone, Surface.Stone, true);
            float y = MoPaving + 0.34f;
            switch (kind)
            {
                case 0: // an obelisk with a gilded tip
                    m.Box(0f, y, 0f, 1.3f, 0.9f, 1.3f, Palette.Ashlar, Surface.Stone);
                    m.Prism(0f, y + 0.9f, 0f, 0.62f, 0.34f, 5.4f, 4, Palette.Limestone, Surface.Stone, false);
                    m.Prism(0f, y + 6.3f, 0f, 0.34f, 0f, 0.8f, 4, Palette.Bronze, Surface.Metal, false);
                    break;
                case 1: // a figure on a tall plinth
                    m.Box(0f, y, 0f, 1.5f, 0.3f, 1.5f, Palette.DarkStone, Surface.Stone);
                    m.Box(0f, y + 0.3f, 0f, 1.1f, 2.1f, 1.1f, Palette.Ashlar, Surface.Stone);
                    m.Box(0f, y + 2.4f, 0f, 1.4f, 0.22f, 1.4f, Palette.DarkStone, Surface.Stone);
                    MoFigure(m, 0f, y + 2.62f, 0f, 2.8f, Palette.CopperPatina);
                    break;
                default: // a bronze ring sculpture
                    m.Box(0f, y, 0f, 1.6f, 1.1f, 1f, Palette.DarkStone, Surface.Stone);
                    var f = MoFront(-2f, 0f, 4f);
                    var back = MoBack(2f, 0f, 4f);
                    for (int i = 0; i < 14; i++)
                    {
                        double a = i * Math.PI / 7.0, b = (i + 1) * Math.PI / 7.0;
                        float u0 = 2f + (float)Math.Sin(a) * 1.5f, v0 = y + 2.55f - (float)Math.Cos(a) * 1.5f;
                        float u1 = 2f + (float)Math.Sin(b) * 1.5f, v1 = y + 2.55f - (float)Math.Cos(b) * 1.5f;
                        MoStroke(m, f, u0, v0, u1, v1, 0.34f, Palette.Bronze, 0.08f, Surface.Metal);
                        MoStroke(m, back, 4f - u1, v1, 4f - u0, v0, 0.34f, Palette.Bronze, 0.08f, Surface.Metal);
                    }
                    m.Prism(0f, y + 2.25f, 0f, 0.3f, 0.3f, 0.6f, 8, Palette.WarmGlow, Surface.Lamp, true);
                    break;
            }
            m.ResetFrame();
        }

        // ================================================================ river bridge

        /// <summary>Half the width of the route's bridge deck (CityGround: road plus one walk).</summary>
        const float MoDeckHalf = 8.3f;
        const float MoBedY = -4.4f, MoWaterY = -1.65f;

        /// <summary>A square-sectioned beam between two points, seen from all four sides.</summary>
        static void MoBeam(MeshData m, P3 a, P3 b, float half, int color, int surface)
        {
            var along = (b - a).Normalized;
            var side = P3.Cross(new P3(0f, 1f, 0f), along);
            if (P3.Dot(side, side) < 1e-4f) side = new P3(1f, 0f, 0f);
            side = side.Normalized * half;
            var up = P3.Cross(along, side).Normalized * half;
            var profile = new[] { side + up, side - up, side * -1f - up, side * -1f + up };
            for (int i = 0; i < 4; i++)
            {
                P3 p = profile[i], q = profile[(i + 1) % 4];
                var outward = p + q;
                P3 v0 = a + p, v1 = a + q, v2 = b + q, v3 = b + p;
                if (P3.Dot(P3.Cross(v1 - v0, v2 - v0), outward) >= 0f) m.Quad(v0, v1, v2, v3, color, surface);
                else m.Quad(v0, v3, v2, v1, color, surface);
            }
        }

        /// <summary>
        /// One continuous arch rib of rectangular section: neighbouring lengths share their joint, so it has no steps or
        /// notches. <paramref name="at"/> maps a distance along the route, an offset across it and a height to the world.
        /// </summary>
        static void MoRib(MeshData m, Func<double, double, float, P3> at, double[] s, float[] y, double lateral, float halfWide, float halfDeep, int color)
        {
            int n = s.Length;
            var ring = new P3[n][];
            for (int i = 0; i < n; i++)
            {
                double run = s[Math.Min(n - 1, i + 1)] - s[Math.Max(0, i - 1)];
                float climb = y[Math.Min(n - 1, i + 1)] - y[Math.Max(0, i - 1)];
                // offset square to the slope, in the upright plane of the arch
                float length = (float)Math.Sqrt(run * run + climb * climb);
                double ds = -climb / length * halfDeep; float dy = (float)(run / length) * halfDeep;
                ring[i] = new[]
                {
                    at(s[i] + ds, lateral - halfWide, y[i] + dy), at(s[i] + ds, lateral + halfWide, y[i] + dy),
                    at(s[i] - ds, lateral + halfWide, y[i] - dy), at(s[i] - ds, lateral - halfWide, y[i] - dy)
                };
            }
            for (int i = 0; i + 1 < n; i++)
                for (int k = 0; k < 4; k++)
                {
                    P3 a = ring[i][k], b = ring[i + 1][k], c = ring[i + 1][(k + 1) % 4], d = ring[i][(k + 1) % 4];
                    m.Quad(a, b, c, d, color, Surface.Metal);
                }
        }

        /// <summary>A length of box girder between two offsets across the route, all faces but the ends.</summary>
        static void MoGirder(MeshData m, Func<double, double, float, P3> at, double s0, double s1, double inner, double outer, float y0, float y1, int color)
        {
            double l = Math.Min(inner, outer), r = Math.Max(inner, outer);
            P3 a = at(s0, l, y0), b = at(s0, r, y0), c = at(s0, r, y1), d = at(s0, l, y1);
            P3 e = at(s1, l, y0), f = at(s1, r, y0), g = at(s1, r, y1), h = at(s1, l, y1);
            m.Quad(d, h, g, c, color, Surface.Metal);   // top
            m.Quad(a, b, f, e, color, Surface.Metal);   // underside
            m.Quad(a, e, h, d, color, Surface.Metal);   // left
            m.Quad(b, c, g, f, color, Surface.Metal);   // right
        }

        /// <summary>The towers, arches and lamps of the monumental river bridge the route crosses.</summary>
        public static void RiverBridge(MeshData mesh, CityPlan city)
        {
            Road route = null;
            foreach (var road in city.Roads) if (road.Class == RoadClass.Route) { route = road; break; }
            if (route == null) return;
            var path = new Path2(route.Points);
            double half = city.Masterplan.RiverHalfWidth + 2, from = -1, to = -1;
            for (double s = 0; s <= path.Length; s += 1)
            {
                var p = path.At(s, out _);
                bool over = Math.Abs(p.Z - Masterplan.RiverZ(p.X)) < half;
                if (over && from < 0) from = s;
                if (over) to = s;
                else if (from >= 0) break;
            }
            if (from < 0 || to - from < 10) return;
            from -= 1.5; to += 1.5;

            P3 At(double s, double lateral, float y)
            {
                var p = path.At(s, out var dir);
                var q = p + dir.Right * lateral;
                return new P3((float)q.X, y, (float)q.Z);
            }

            void Frame(double s, double lateral)
            {
                var p = path.At(s, out var dir);
                mesh.SetFrame(p + dir.Right * lateral, Math.Atan2(dir.X, dir.Z) * 180 / Math.PI);
            }

            // ---- a gate of two towers and a pointed arch at each bank
            foreach (double s in new[] { from, to })
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    Frame(s, side * (MoDeckHalf + 1.9));
                    MoBridgeTower(mesh, side);
                }
                Frame(s, 0);
                MoBridgeGate(mesh);
                mesh.ResetFrame();
            }

            // ---- bowstring arches along both sides, in two spans met by a lantern pylon
            // Each springs from a girder bolted to the deck edge, so no arch or hanger ends over the water.
            double mid = (from + to) * 0.5, lat = MoDeckHalf + 0.4;
            const float chord = 0.35f;   // top of the girder
            for (int side = -1; side <= 1; side += 2)
            {
                foreach (var span in new[] { new[] { from + 1.8, mid - 0.6 }, new[] { mid + 0.6, to - 1.8 } })
                {
                    mesh.ResetFrame();
                    const int segments = 16;
                    double a = span[0], length = span[1] - span[0];
                    float Height(int i) => chord + 6.3f * (float)Math.Sin(Math.PI * i / segments);
                    var ribX = new double[segments + 1]; var ribY = new float[segments + 1];
                    for (int i = 0; i <= segments; i++) { ribX[i] = a + length * i / segments; ribY[i] = Height(i); }
                    MoRib(mesh, At, ribX, ribY, side * lat, 0.3f, 0.34f, Palette.CopperPatina);
                    for (int i = 0; i < segments; i++)
                    {
                        double s0 = ribX[i], s1 = ribX[i + 1];
                        // the girder: from the deck edge out under the arch
                        MoGirder(mesh, At, s0, s1, side * (MoDeckHalf - 0.05), side * (MoDeckHalf + 0.75), -0.75f, chord, Palette.CopperPatina);
                        if (i == 0) continue;
                        if (ribY[i] - chord > 0.8f) MoBeam(mesh, At(s0, side * lat, chord), At(s0, side * lat, ribY[i]), 0.08f, Palette.Charcoal, Surface.Metal);
                        if (i % 4 == 0)
                        {
                            Frame(s0, side * lat);
                            mesh.Box(0f, ribY[i] + 0.25f, 0f, 0.34f, 0.47f, 0.34f, Palette.WarmGlow, Surface.Lamp);
                            MoSpike(mesh, 0f, ribY[i] + 0.72f, 0f, 0.26f, 0.45f, Palette.Bronze);
                            mesh.ResetFrame();
                        }
                    }
                    // stone springing blocks take the thrust at both ends
                    foreach (double at in new[] { a, a + length })
                    {
                        Frame(at, side * lat);
                        MoSlab(mesh, -0.5f, -0.9f, -0.5f, 0.5f, 0.95f, 0.5f, Palette.Ashlar);
                        mesh.ResetFrame();
                    }
                }
                Frame(mid, side * (MoDeckHalf + 0.65));
                MoSlab(mesh, -0.75f, -0.75f, -0.8f, 0.75f, 2.25f, 0.8f, Palette.Ashlar);
                MoSlab(mesh, -0.85f, 2.25f, -0.95f, 0.85f, 2.55f, 0.95f, Palette.DarkStone);
                mesh.Box(0f, 2.55f, 0f, 0.8f, 3.2f, 0.8f, Palette.Ashlar, Surface.Stone);
                MoSlab(mesh, -0.55f, 5.75f, -0.55f, 0.55f, 6f, 0.55f, Palette.DarkStone);
                mesh.Box(0f, 6f, 0f, 0.75f, 1f, 0.75f, Palette.WarmGlow, Surface.Lamp);
                MoSpike(mesh, 0f, 7f, 0f, 0.6f, 1.6f, Palette.CopperPatina);
                mesh.ResetFrame();
            }

            // ---- balustrades, lanterns and the statues of the bridge
            double start = from - 4, end = to + 4;
            for (int side = -1; side <= 1; side += 2)
            {
                double edge = side * (MoDeckHalf - 0.05);
                mesh.ResetFrame();
                int rails = Math.Max(1, (int)((end - start) / 4));
                for (int i = 0; i < rails; i++)
                {
                    double s0 = start + (end - start) * i / rails, s1 = start + (end - start) * (i + 1) / rails;
                    MoBeam(mesh, At(s0, edge, 0.14f), At(s1, edge, 0.14f), 0.17f, Palette.Ashlar, Surface.Stone);
                    MoBeam(mesh, At(s0, edge, 1.02f), At(s1, edge, 1.02f), 0.13f, Palette.Ashlar, Surface.Stone);
                }
                for (double s = start + 0.5; s < end; s += 1.0)
                {
                    Frame(s, edge);
                    mesh.Box(0f, 0.3f, 0f, 0.14f, 0.6f, 0.14f, Palette.Cream, Surface.Stone, false);
                }
                int lamps = Math.Max(2, (int)((end - start) / 8));
                for (int i = 0; i <= lamps; i++)
                {
                    Frame(start + (end - start) * i / lamps, edge);
                    mesh.Box(0f, 0f, 0f, 0.5f, 1.2f, 0.5f, Palette.DarkStone, Surface.Stone);
                    MoLampPost(mesh, 0f, 1.2f, 0f, 3f);
                }
                foreach (double at in new[] { from + (to - from) * 0.25, from + (to - from) * 0.75 })
                {
                    Frame(at, side * (MoDeckHalf + 0.45));
                    MoSlab(mesh, -0.55f, -0.75f, -0.6f, 0.55f, 1.55f, 0.6f, Palette.Ashlar);
                    MoSlab(mesh, -0.65f, 1.55f, -0.7f, 0.65f, 1.75f, 0.7f, Palette.DarkStone);
                    MoFigure(mesh, 0f, 1.75f, 0f, 2.4f, Palette.DarkStone);
                    mesh.Box(0f, 3.95f, 0f, 0.12f, 0.12f, 0.12f, Palette.WarmGlow, Surface.Lamp);
                }
                mesh.ResetFrame();

                // stone spandrel arches under the deck and a pointed cutwater at mid-river
                double face = side * (MoDeckHalf + 0.06);
                foreach (var span in new[] { new[] { from + 2, mid - 1.5 }, new[] { mid + 1.5, to - 2 } })
                    for (int i = 0; i < 8; i++)
                    {
                        double s0 = span[0] + (span[1] - span[0]) * i / 8, s1 = span[0] + (span[1] - span[0]) * (i + 1) / 8;
                        float y0 = MoWaterY - 0.1f + 0.85f * (float)Math.Sin(Math.PI * i / 8.0), y1 = MoWaterY - 0.1f + 0.85f * (float)Math.Sin(Math.PI * (i + 1) / 8.0);
                        P3 a = At(s0, face, y0), b = At(s0, face, -0.05f), c = At(s1, face, -0.05f), e = At(s1, face, y1);
                        if (side < 0) mesh.Quad(a, b, c, e, Palette.Ashlar, Surface.Stone); else mesh.Quad(a, e, c, b, Palette.Ashlar, Surface.Stone);
                    }
                Frame(mid, side * MoDeckHalf);
                float tip = side * 3.4f;
                P3 p0 = new P3(0f, MoBedY, -1.6f), p1 = new P3(tip, MoBedY, 0f), p2 = new P3(0f, MoBedY, 1.6f);
                var rise = new P3(0f, -MoBedY - 0.75f, 0f);
                if (side > 0)
                {
                    mesh.Quad(p0, p0 + rise, p1 + rise, p1, Palette.DarkStone, Surface.Stone);
                    mesh.Quad(p1, p1 + rise, p2 + rise, p2, Palette.DarkStone, Surface.Stone);
                    mesh.Tri(p0 + rise, p2 + rise, p1 + rise, Palette.Ashlar, Surface.Stone);
                }
                else
                {
                    mesh.Quad(p1, p1 + rise, p0 + rise, p0, Palette.DarkStone, Surface.Stone);
                    mesh.Quad(p2, p2 + rise, p1 + rise, p1, Palette.DarkStone, Surface.Stone);
                    mesh.Tri(p0 + rise, p1 + rise, p2 + rise, Palette.Ashlar, Surface.Stone);
                }
                mesh.ResetFrame();
            }
        }

        /// <summary>One gate tower, in its own frame: 3.2 m wide, so it stays outside the deck.</summary>
        static void MoBridgeTower(MeshData m, int side)
        {
            const float a = 1.6f, b = 1.9f;
            int stone = Palette.Ashlar, dark = Palette.DarkStone, roof = Palette.CopperPatina;
            m.Box(0f, MoBedY, 0f, a * 2f + 0.5f, -MoBedY - 0.1f, b * 2f + 1f, dark, Surface.Stone);
            m.Box(0f, -0.1f, 0f, a * 2f + 0.3f, 1.2f, b * 2f + 0.3f, dark, Surface.Stone);
            m.Box(0f, 1.1f, 0f, a * 2f, 11.9f, b * 2f, stone, Surface.Stone, false);
            foreach (float y in new[] { 5.4f, 9.4f }) m.Box(0f, y, 0f, a * 2f + 0.3f, 0.3f, b * 2f + 0.3f, dark, Surface.Stone);
            MoSlab(m, -a - 0.3f, 13f, -b - 0.3f, a + 0.3f, 13.6f, b + 0.3f, dark);
            m.Box(0f, 13.6f, 0f, a * 1.7f, 2.9f, b * 1.7f, stone, Surface.Stone, false);
            MoSlab(m, -a, 16.5f, -b, a, 16.9f, b, dark);
            var faces = new[]
            {
                MoFront(-a, -b, a * 2f), MoBack(a, b, a * 2f),
                side > 0 ? MoRight(a, -b, b * 2f) : MoLeft(-a, b, b * 2f)
            };
            foreach (var f in faces)
            {
                float u = f.Length * 0.5f;
                var door = new MoHole(u, 0.55f, 1.4f, 3.5f, 1.1f, MoPointedArch);
                MoFill(m, f, door, -0.05f, Palette.Charcoal, Surface.Matte, 4);
                MoArchivolt(m, f, door, 0.22f, 0.12f, dark, 5);
                MoWindow(m, f, u - 0.6f, 6.3f, 8.8f, 0.3f, MoPointedArch, dark, false);
                MoWindow(m, f, u + 0.6f, 6.3f, 8.8f, 0.3f, MoPointedArch, dark, false);
                MoClock(m, f, u, 11.2f, 0.95f, false);
                var high = new Face(f.At(f.Length * 0.075f, 0f, -a * 0.15f), f.Along, f.Out, f.Length * 0.85f);
                for (int k = -1; k <= 1; k += 2)
                    MoWindow(m, high, high.Length * 0.5f + k * 0.55f, 14f, 16f, 0.32f, MoPointedArch, dark, false, Palette.GlassSky);
            }
            m.Frustum(0f, 16.9f, 0f, a * 2f, b * 2f, 4.4f, 1.15f, roof, roof, Surface.Metal);
            MoSpike(m, 0f, 21.3f, 0f, 0.55f, 1.8f, roof);
            for (int ix = -1; ix <= 1; ix += 2)
                for (int iz = -1; iz <= 1; iz += 2)
                {
                    float x = ix * (a - 0.2f), z = iz * (b - 0.2f);
                    m.Box(x, 13.6f, z, 0.5f, 3.9f, 0.5f, stone, Surface.Stone, false);
                    MoSpike(m, x, 17.5f, z, 0.42f, 2.2f, roof);
                }
            MoFinial(m, 0f, 22.8f, 0f, 24.6f, Palette.Bronze);
        }

        /// <summary>The high pointed arch joining a pair of towers; its springing is well above the bus.</summary>
        static void MoBridgeGate(MeshData m)
        {
            const float half = MoDeckHalf + 0.3f, spring = 7.6f, rise = 4.4f, top = 13f, z = 0.8f;
            var hole = new MoHole(0f, half, spring, spring, rise, MoPointedArch);
            const int seg = 14;
            var front = MoFront(-half, -z, half * 2f);
            var back = MoBack(half, z, half * 2f);
            for (int i = 0; i < seg; i++)
            {
                float t0 = i / (float)seg, t1 = (i + 1) / (float)seg;
                float u0 = half * 2f * t0, u1 = half * 2f * t1, v0 = MoCurve(hole, t0), v1 = MoCurve(hole, t1);
                foreach (var f in new[] { front, back })
                {
                    m.Quad(f.At(u0, v0), f.At(u0, top), f.At(u1, top), f.At(u1, v1), Palette.Ashlar, Surface.Stone);
                    MoStroke(m, f, u0, v0 + 0.2f, u1, v1 + 0.2f, 0.4f, Palette.DarkStone, 0.1f);
                }
                m.Quad(new P3(u0 - half, v0, z), new P3(u0 - half, v0, -z), new P3(u1 - half, v1, -z), new P3(u1 - half, v1, z), Palette.DarkStone, Surface.Stone);
            }
            MoSlab(m, -half, top, -z - 0.25f, half, top + 0.6f, z + 0.25f, Palette.DarkStone);
            for (float x = -half + 1f; x <= half - 0.9f; x += 2.04f)
            {
                m.Box(x, top + 0.6f, 0f, 0.6f, 0.8f, 0.6f, Palette.Ashlar, Surface.Stone, false);
                MoSpike(m, x, top + 1.4f, 0f, 0.42f, 0.9f, Palette.CopperPatina);
            }
            m.Box(0f, top + 0.6f, 0f, 2.6f, 2.2f, 0.9f, Palette.Ashlar, Surface.Stone);
            foreach (var f in new[] { MoFront(-1.3f, -0.45f, 2.6f), MoBack(1.3f, 0.45f, 2.6f) })
            {
                MoDisc(m, f, 1.3f, top + 1.75f, 0.85f, 10, Palette.Bronze, Surface.Metal, 0.08f);
                MoDisc(m, f, 1.3f, top + 1.75f, 0.55f, 10, Palette.BrickRed, Surface.Stone, 0.14f);
            }
            m.Gable(0f, top + 2.8f, 0f, 2.8f, 1.1f, 1.2f, false, Palette.CopperPatina, Palette.Ashlar, Surface.Stone);
            // lanterns hanging from the crown, high over the lanes
            for (int k = -1; k <= 1; k += 2)
            {
                float x = k * 3.2f, under = MoCurve(hole, (x + half) / (half * 2f));
                m.Box(x, under - 1.1f, 0f, 0.1f, 1.1f, 0.1f, Palette.Charcoal, Surface.Metal, false);
                MoSlab(m, x - 0.32f, under - 1.8f, -0.32f, x + 0.32f, under - 1.1f, 0.32f, Palette.WarmGlow, Surface.Lamp);
            }
        }
    }
}
