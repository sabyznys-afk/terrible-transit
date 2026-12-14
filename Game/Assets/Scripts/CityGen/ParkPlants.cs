using System;

namespace TerribleTransit.CityGen
{
    // Trees and everything else that grows, in the toybox style: a few chunky facets each.
    public static partial class Parks
    {
        const float Tau = (float)(Math.PI * 2);

        static P3 Polar(float x, float y, float z, float angle, float r) =>
            new P3(x + (float)Math.Sin(angle) * r, y, z + (float)Math.Cos(angle) * r);

        /// <summary>A faceted crown: a point below, two rings, a point above. 4 x sides triangles, closed.</summary>
        static void Blob(MeshData m, float x, float y, float z, float rx, float up, float down, int sides, int color, int surface, float phase = 0f)
        {
            var low = new P3(x, y - down, z); var top = new P3(x, y + up, z);
            for (int i = 0; i < sides; i++)
            {
                float a = phase + i * Tau / sides, b = phase + (i + 1) * Tau / sides;
                P3 a0 = Polar(x, y - down * 0.4f, z, a, rx), b0 = Polar(x, y - down * 0.4f, z, b, rx);
                P3 a1 = Polar(x, y + up * 0.45f, z, a, rx * 0.8f), b1 = Polar(x, y + up * 0.45f, z, b, rx * 0.8f);
                m.Tri(b0, a0, low, color, surface);
                m.Quad(a0, b0, b1, a1, color, surface);
                m.Tri(a1, b1, top, color, surface);
            }
        }

        /// <summary>A square bar between two points: rails, posts that lean, ropes, frames. 8 triangles, open ends.</summary>
        static void Beam(MeshData m, P3 a, P3 b, float thick, int color, int surface)
        {
            var d = (b - a).Normalized;
            var u = Math.Abs(d.Y) > 0.99f ? new P3(1f, 0f, 0f) : P3.Cross(new P3(0f, 1f, 0f), d).Normalized;
            var v = P3.Cross(d, u);
            float h = thick * 0.5f;
            P3 c0 = u * h, c1 = v * h, c2 = u * -h, c3 = v * -h;
            m.Quad(a + c0, a + c1, b + c1, b + c0, color, surface);
            m.Quad(a + c1, a + c2, b + c2, b + c1, color, surface);
            m.Quad(a + c2, a + c3, b + c3, b + c2, color, surface);
            m.Quad(a + c3, a + c0, b + c0, b + c3, color, surface);
        }

        /// <summary>Height and crown radius of a species at scale 1.</summary>
        static void TreeSize(int species, out float height, out float radius)
        {
            switch (species)
            {
                case Oak: height = 9.5f; radius = 4.1f; break;
                case Poplar: height = 13f; radius = 1.6f; break;
                case Conifer: height = 11f; radius = 2.4f; break;
                case Willow: height = 8f; radius = 3.8f; break;
                case Birch: height = 9f; radius = 2.2f; break;
                case Blossom: height = 5.5f; radius = 2.6f; break;
                default: height = 10.5f; radius = 3.1f; break;       // linden
            }
        }

        static int LeafColor(int species, ref CityRandom random)
        {
            switch (species)
            {
                case Oak: return random.Chance(0.5) ? Palette.HillGrass : Palette.ForestDark;
                case Poplar: return Palette.HedgeGreen;
                case Conifer: return random.Chance(0.6) ? Palette.ForestDark : Palette.HedgeGreen;
                case Willow: return Palette.Sage;
                case Birch: return random.Chance(0.9) ? Palette.CanopyBright : Palette.Butter;
                case Blossom: return random.Chance(0.65) ? Palette.Peach : Palette.Cream;
                default: return random.Chance(0.55) ? Palette.CanopyBright : Palette.Meadow;
            }
        }

        static void Tree(MeshData m, P2 at, int species, ref CityRandom random, int lod)
        {
            float s = (float)random.Range(0.8, 1.2);
            float yaw = (float)random.Range(0, 360);
            int leaf = LeafColor(species, ref random);
            TreeSize(species, out float height, out float radius);
            height *= s; radius *= s;
            m.SetFrame(at, yaw, 0);
            int sides = lod == 0 ? 6 : 5;
            float trunk = species == Birch ? 0.3f : species == Oak || species == Willow ? 0.7f : 0.45f;
            int bark = species == Birch ? Palette.Cream : Palette.Bark;
            if (lod == 0) m.Prism(0f, 0f, 0f, trunk * s * 0.75f, trunk * s * 0.45f, height * 0.45f, 5, bark, Surface.Wood, false);
            else if (species != Conifer) m.Prism(0f, 0f, 0f, trunk * s * 0.7f, trunk * s * 0.5f, height * 0.4f, 3, bark, Surface.Wood, false);

            switch (species)
            {
                case Conifer:
                    if (lod == 0)
                        for (int i = 0; i < 3; i++)
                        {
                            float y = height * (0.16f + i * 0.24f), r = radius * (1f - i * 0.22f);
                            m.Prism(0f, y, 0f, r, 0f, height * (i == 2 ? 0.36f : 0.38f), 7, leaf, Surface.Vegetation);
                            // the underside of each skirt
                            for (int k = 0; k < 7; k++)
                                m.Tri(Polar(0f, y, 0f, (k + 1.5f) * Tau / 7, r), Polar(0f, y, 0f, (k + 0.5f) * Tau / 7, r), new P3(0f, y + 0.4f, 0f), Palette.ForestDark, Surface.Vegetation);
                        }
                    else Blob(m, 0f, height * 0.36f, 0f, radius, height * 0.64f, height * 0.24f, sides, leaf, Surface.Vegetation);
                    break;
                case Poplar:
                    Blob(m, 0f, height * 0.52f, 0f, radius, height * 0.48f, height * 0.36f, sides, leaf, Surface.Vegetation);
                    break;
                case Willow:
                    Blob(m, 0f, height * 0.7f, 0f, radius * 0.86f, height * 0.3f, height * 0.16f, lod == 0 ? 8 : 6, leaf, Surface.Vegetation);
                    if (lod == 0)
                    {
                        // Hanging curtains of twigs, longer here and shorter there.
                        const int strands = 14;
                        for (int k = 0; k < strands; k++)
                        {
                            float a = k * Tau / strands, hang = height * (float)random.Range(0.14, 0.36);
                            float top = height * 0.68f, r1 = radius * 0.84f, r0 = radius * (float)random.Range(0.93, 1.08);
                            m.Quad(Polar(0f, hang, 0f, a - 0.09f, r0), Polar(0f, hang, 0f, a + 0.09f, r0),
                                   Polar(0f, top, 0f, a + 0.23f, r1), Polar(0f, top, 0f, a - 0.23f, r1),
                                   k % 3 == 0 ? Palette.HillGrass : Palette.Sage, Surface.Vegetation);
                        }
                    }
                    else m.Prism(0f, height * 0.25f, 0f, radius, radius * 0.82f, height * 0.43f, 6, Palette.Sage, Surface.Vegetation, false);
                    break;
                case Birch:
                    Blob(m, 0f, height * 0.7f, 0f, radius, height * 0.3f, height * 0.28f, sides, leaf, Surface.Vegetation);
                    if (lod == 0) Blob(m, radius * 0.55f, height * 0.47f, 0.2f, radius * 0.62f, radius * 0.75f, radius * 0.6f, 5, leaf, Surface.Vegetation);
                    break;
                case Oak:
                    Blob(m, 0f, height * 0.66f, 0f, radius * 0.82f, height * 0.34f, height * 0.26f, lod == 0 ? 7 : 6, leaf, Surface.Vegetation);
                    if (lod == 0)
                        for (int k = 0; k < 3; k++)
                        {
                            var p = Polar(0f, height * (0.52f + 0.05f * k), 0f, k * Tau / 3 + 0.5f, radius * 0.56f);
                            Blob(m, p.X, p.Y, p.Z, radius * 0.5f, radius * 0.46f, radius * 0.34f, 6, leaf, Surface.Vegetation, k);
                        }
                    break;
                case Blossom:
                    Blob(m, 0f, height * 0.68f, 0f, radius, height * 0.32f, height * 0.24f, sides + 1, leaf, Surface.Vegetation);
                    if (lod == 0) Blob(m, -radius * 0.5f, height * 0.56f, radius * 0.3f, radius * 0.55f, radius * 0.45f, radius * 0.35f, 5, leaf, Surface.Vegetation);
                    break;
                default:
                    // Linden: a tall dense egg on a clean stem.
                    Blob(m, 0f, height * 0.6f, 0f, radius, height * 0.4f, height * 0.3f, lod == 0 ? 8 : 5, leaf, Surface.Vegetation);
                    if (lod == 0)
                    {
                        Blob(m, radius * 0.45f, height * 0.53f, 0.3f, radius * 0.66f, radius * 0.75f, radius * 0.5f, 6, leaf, Surface.Vegetation, 0.4f);
                        Blob(m, -radius * 0.3f, height * 0.73f, -0.3f, radius * 0.64f, radius * 0.8f, radius * 0.5f, 6, leaf, Surface.Vegetation, 1.1f);
                    }
                    break;
            }
            m.ResetFrame();
        }

        /// <summary>A cluster as seen from far off: a few cheap masses that keep its colour, spread and skyline.</summary>
        static void Mass(MeshData m, SiteItem item)
        {
            var p = item.Points;
            int masses = p.Length > 4 ? 2 : 1;
            var random = new CityRandom((int)item.Variant, CityStream.Vegetation, item.Variant);
            int leaf = LeafColor(item.Color, ref random);
            TreeSize(item.Color, out float height, out float radius);
            for (int i = 0; i < masses; i++)
            {
                int from = i * p.Length / masses, to = (i + 1) * p.Length / masses;
                double x = 0, z = 0;
                for (int k = from; k < to; k++) { x += p[k].X; z += p[k].Z; }
                var c = new P2(x / (to - from), z / (to - from));
                double spread = 0;
                for (int k = from; k < to; k++) spread = Math.Max(spread, P2.Distance(c, p[k]));
                m.SetFrame(c, i * 53, 0);
                float r = radius + (float)Math.Min(spread * 0.7, 4.5);
                Blob(m, 0f, height * 0.5f, 0f, r, height * 0.5f, height * 0.45f, 4, leaf, Surface.Vegetation);
                m.ResetFrame();
            }
        }

        static void Bush(MeshData m, P2 at, ref CityRandom random, int style)
        {
            float r = (float)random.Range(0.55, 1.15);
            int color = random.Chance(0.5) ? Palette.HedgeGreen : Palette.HillGrass;
            if (style == 1 && random.Chance(0.35)) color = random.Chance(0.5) ? Palette.Sage : Palette.Peach;
            m.SetFrame(at, random.Range(0, 360), LawnY);
            Blob(m, 0f, r * 0.55f, 0f, r, r * 0.75f, r * 0.55f, 5, color, Surface.Vegetation);
            m.ResetFrame();
        }

        static void Flower(MeshData m, P2 at, ref CityRandom random, int color)
        {
            float r = (float)random.Range(0.16, 0.3), h = (float)random.Range(0.22, 0.45);
            m.SetFrame(at, random.Range(0, 360), LawnY);
            m.Prism(0f, 0f, 0f, r * 0.35f, r, h, 3, color, Surface.Vegetation, false);
            m.Tri(Polar(0f, h, 0f, Tau * 5 / 6, r), Polar(0f, h, 0f, Tau / 6, r), Polar(0f, h, 0f, Tau / 2, r), color, Surface.Vegetation);
            m.ResetFrame();
        }

        static void Reed(MeshData m, P2 at, ref CityRandom random)
        {
            m.SetFrame(at, random.Range(0, 360), 0.03);
            for (int i = 0; i < 3; i++)
            {
                float x = (float)random.Range(-0.4, 0.4), z = (float)random.Range(-0.4, 0.4), h = (float)random.Range(0.7, 1.5);
                m.Prism(x, 0f, z, 0.09f, 0f, h, 3, i == 0 ? Palette.Ochre : Palette.HillGrass, Surface.Vegetation);
            }
            m.ResetFrame();
        }

        static void Rock(MeshData m, P2 at, ref CityRandom random, int color)
        {
            float r = (float)random.Range(0.35, 1.2);
            m.SetFrame(at, random.Range(0, 360), LawnY);
            Blob(m, 0f, r * 0.2f, 0f, r, r * (float)random.Range(0.45, 0.8), r * 0.25f, 5, color, Surface.Stone);
            m.ResetFrame();
        }
    }
}
