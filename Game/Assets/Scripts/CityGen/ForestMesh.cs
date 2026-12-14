using System;

namespace TerribleTransit.CityGen
{
    public enum TreeSpecies { Spruce, Pine, Oak, Birch, Poplar, Sapling, Bush }

    /// <summary>
    /// The pieces the woods are made of, all in the mesh's current frame with the ground at y = 0. Real geometry with a
    /// silhouette per species; every face looks outward.
    /// </summary>
    public static class ForestMesh
    {
        const int Leaf = Surface.Vegetation;

        static P3 Around(float cx, float y, float cz, float r, int i, int sides, float phase)
        {
            double a = (i + phase) * Math.PI * 2.0 / sides;
            return new P3(cx + (float)Math.Sin(a) * r, y, cz + (float)Math.Cos(a) * r);
        }

        /// <summary>A pointed cone; with <paramref name="under"/> it has a base, seen by whoever stands below.</summary>
        public static void Cone(MeshData m, float cx, float y0, float y1, float cz, float r, int sides, float phase, int color, int surface, bool under)
        {
            var apex = new P3(cx, y1, cz);
            for (int i = 0; i < sides; i++)
                m.Tri(Around(cx, y0, cz, r, i, sides, phase), Around(cx, y0, cz, r, i + 1, sides, phase), apex, color, surface);
            if (!under) return;
            var first = Around(cx, y0, cz, r, 0, sides, phase);
            for (int i = 1; i + 1 < sides; i++)
                m.Tri(first, Around(cx, y0, cz, r, i + 1, sides, phase), Around(cx, y0, cz, r, i, sides, phase), color, surface);
        }

        /// <summary>A gem: two points and one ring. 2 x sides triangles.</summary>
        public static void Gem(MeshData m, float cx, float y0, float yRing, float y1, float cz, float r, int sides, float phase, int color, int surface)
        {
            var low = new P3(cx, y0, cz);
            var high = new P3(cx, y1, cz);
            for (int i = 0; i < sides; i++)
            {
                P3 a = Around(cx, yRing, cz, r, i, sides, phase), b = Around(cx, yRing, cz, r, i + 1, sides, phase);
                m.Tri(a, b, high, color, surface);
                m.Tri(b, a, low, color, surface);
            }
        }

        /// <summary>A rounder crown: two points and two twisted rings. 4 x sides triangles.</summary>
        public static void Crown(MeshData m, float cx, float y0, float y1, float cz, float r, int sides, float phase, int color, int surface)
        {
            float h = y1 - y0, lowY = y0 + h * 0.28f, highY = y0 + h * 0.68f, highR = r * 0.82f;
            var low = new P3(cx, y0, cz);
            var high = new P3(cx, y1, cz);
            for (int i = 0; i < sides; i++)
            {
                P3 a = Around(cx, lowY, cz, r, i, sides, phase), b = Around(cx, lowY, cz, r, i + 1, sides, phase);
                P3 c = Around(cx, highY, cz, highR, i, sides, phase + 0.5f), d = Around(cx, highY, cz, highR, i + 1, sides, phase + 0.5f);
                m.Tri(b, a, low, color, surface);
                m.Tri(a, b, c, color, surface);
                m.Tri(b, d, c, color, surface);
                m.Tri(c, d, high, color, surface);
            }
        }

        static void Trunk(MeshData m, float height, float radius, int color) =>
            m.Prism(0f, -0.6f, 0f, radius, radius * 0.6f, height + 0.6f, 3, color, Surface.Wood, false);

        /// <summary>Full detail: trunk and a crown of the species' shape, <paramref name="h"/> metres tall.</summary>
        public static void Tree(MeshData m, TreeSpecies species, float h, int tone, float phase)
        {
            switch (species)
            {
                case TreeSpecies.Spruce:
                {
                    int color = tone % 5 == 0 ? Palette.HedgeGreen : Palette.ForestDark;
                    Trunk(m, h * 0.2f, h * 0.025f, Palette.Bark);
                    Cone(m, 0f, h * 0.13f, h * 0.55f, 0f, h * 0.23f, 6, phase, color, Leaf, true);
                    Cone(m, 0f, h * 0.36f, h * 0.78f, 0f, h * 0.18f, 6, phase + 0.5f, color, Leaf, true);
                    Cone(m, 0f, h * 0.60f, h, 0f, h * 0.125f, 6, phase, color, Leaf, true);
                    break;
                }
                case TreeSpecies.Pine:
                {
                    int color = tone % 3 == 0 ? Palette.ForestDark : Palette.HedgeGreen;
                    Trunk(m, h * 0.76f, h * 0.024f, Palette.BrickBrown);
                    Crown(m, 0f, h * 0.58f, h * 0.86f, 0f, h * 0.21f, 5, phase, color, Leaf);
                    Gem(m, h * 0.04f, h * 0.78f, h * 0.87f, h, -h * 0.02f, h * 0.13f, 5, phase + 0.3f, color, Leaf);
                    break;
                }
                case TreeSpecies.Oak:
                {
                    int color = tone % 3 == 0 ? Palette.HedgeGreen : tone % 3 == 1 ? Palette.HillGrass : Palette.Meadow;
                    Trunk(m, h * 0.4f, h * 0.045f, Palette.Bark);
                    Crown(m, 0f, h * 0.22f, h, 0f, h * 0.36f, 5, phase, color, Leaf);
                    Gem(m, h * 0.22f, h * 0.3f, h * 0.5f, h * 0.74f, h * 0.08f, h * 0.22f, 5, phase + 0.2f, color, Leaf);
                    break;
                }
                case TreeSpecies.Birch:
                {
                    int color = tone % 3 == 0 ? Palette.Meadow : Palette.CanopyBright;
                    Trunk(m, h * 0.55f, h * 0.022f, Palette.Cream);
                    Crown(m, 0f, h * 0.34f, h, 0f, h * 0.19f, 4, phase, color, Leaf);
                    break;
                }
                case TreeSpecies.Poplar:
                {
                    Trunk(m, h * 0.2f, h * 0.02f, Palette.Bark);
                    Crown(m, 0f, h * 0.1f, h, 0f, h * 0.12f, 5, phase, tone % 2 == 0 ? Palette.HedgeGreen : Palette.HillGrass, Leaf);
                    break;
                }
                case TreeSpecies.Sapling:
                    Cone(m, 0f, -0.3f, h, 0f, h * 0.3f, 6, phase, tone % 2 == 0 ? Palette.HedgeGreen : Palette.HillGrass, Leaf, false);
                    break;
                default:
                    Gem(m, 0f, -0.4f, h * 0.4f, h, 0f, h * 0.85f, 5, phase,
                        tone % 3 == 0 ? Palette.Sage : tone % 3 == 1 ? Palette.HedgeGreen : Palette.HillGrass, Leaf);
                    break;
            }
        }

        public static bool Conifer(TreeSpecies s) => s == TreeSpecies.Spruce || s == TreeSpecies.Sapling;

        /// <summary>Triangles <see cref="Far"/> spends on a tree.</summary>
        public static int FarCost(TreeSpecies s) => Conifer(s) || s == TreeSpecies.Bush ? 4 : 8;

        /// <summary>The main form only: a spire for conifers, a solid crown down to the ground for the rest.</summary>
        public static void Far(MeshData m, TreeSpecies species, float h, int tone, float phase)
        {
            if (Conifer(species))
            {
                Cone(m, 0f, -0.3f, h, 0f, h * 0.24f, 4, phase, species == TreeSpecies.Sapling ? Palette.HedgeGreen : tone % 5 == 0 ? Palette.HedgeGreen : Palette.ForestDark, Leaf, false);
                return;
            }
            switch (species)
            {
                case TreeSpecies.Pine: Gem(m, 0f, -0.3f, h * 0.73f, h, 0f, h * 0.21f, 4, phase, tone % 3 == 0 ? Palette.ForestDark : Palette.HedgeGreen, Leaf); break;
                case TreeSpecies.Oak: Gem(m, 0f, -0.3f, h * 0.55f, h, 0f, h * 0.39f, 4, phase, tone % 3 == 0 ? Palette.HedgeGreen : tone % 3 == 1 ? Palette.HillGrass : Palette.Meadow, Leaf); break;
                case TreeSpecies.Birch: Gem(m, 0f, -0.3f, h * 0.62f, h, 0f, h * 0.2f, 4, phase, tone % 3 == 0 ? Palette.Meadow : Palette.CanopyBright, Leaf); break;
                case TreeSpecies.Poplar: Gem(m, 0f, -0.3f, h * 0.45f, h, 0f, h * 0.13f, 4, phase, tone % 2 == 0 ? Palette.HedgeGreen : Palette.HillGrass, Leaf); break;
                default: Cone(m, 0f, -0.3f, h, 0f, h * 0.9f, 4, phase, Palette.HedgeGreen, Leaf, false); break;
            }
        }

        /// <summary>A boulder sunk into the ground: an uneven ring and a skew top.</summary>
        public static void Boulder(MeshData m, float r, float h, ulong shape, int color, int sides)
        {
            var random = new CityRandom((int)(shape & 0x7FFFFFFF), CityStream.Detail, shape);
            var low = new P3[sides]; var high = new P3[sides];
            for (int i = 0; i < sides; i++)
            {
                low[i] = Around(0f, -0.3f * h, 0f, r * (float)random.Range(0.85, 1.25), i, sides, 0f);
                high[i] = Around(0f, h * (float)random.Range(0.45, 0.85), 0f, r * (float)random.Range(0.55, 0.95), i, sides, (float)random.Range(-0.2, 0.2));
            }
            var top = new P3(r * (float)random.Range(-0.3, 0.3), h, r * (float)random.Range(-0.3, 0.3));
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                m.Tri(low[i], low[j], high[i], color, Surface.Stone);
                m.Tri(low[j], high[j], high[i], color, Surface.Stone);
                m.Tri(high[i], high[j], top, color, Surface.Stone);
            }
        }

        /// <summary>The Czech hunting stand: four raked legs, a boarded cabin with a slot window, a tin roof and a ladder.</summary>
        public static void HuntingStand(MeshData m)
        {
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                    m.Prism(sx * 0.85f, -0.4f, sz * 0.85f, 0.11f, 0.09f, 3.7f, 4, Palette.DarkTimber, Surface.Wood, false);
            m.Box(0f, 3.3f, 0f, 2.2f, 0.16f, 2.2f, Palette.Bark, Surface.Wood);
            m.Box(0f, 3.46f, 0f, 1.8f, 0.9f, 1.8f, Palette.Bark, Surface.Wood, false);
            m.Box(0f, 4.36f, 0f, 1.7f, 0.35f, 1.7f, Palette.Charcoal, Surface.Matte, false);
            m.Box(0f, 4.71f, 0f, 1.8f, 0.45f, 1.8f, Palette.Bark, Surface.Wood, false);
            m.Hip(0f, 5.16f, 0f, 2.3f, 2.3f, 0.6f, Palette.SlateRoof);
            // the soffit, seen from the ground
            m.Quad(new P3(-1.15f, 3.3f, -1.15f), new P3(1.15f, 3.3f, -1.15f), new P3(1.15f, 3.3f, 1.15f), new P3(-1.15f, 3.3f, 1.15f), Palette.DarkTimber, Surface.Wood);
            foreach (float sx in new[] { -0.35f, 0.35f }) m.Box(sx, -0.3f, -1.35f, 0.09f, 3.7f, 0.09f, Palette.DarkTimber, Surface.Wood, false);
            for (int i = 0; i < 6; i++) m.Box(0f, 0.35f + i * 0.52f, -1.35f, 0.7f, 0.07f, 0.07f, Palette.DarkTimber, Surface.Wood);
        }

        /// <summary>A round log lying along x, its centre at height y.</summary>
        public static void Log(MeshData m, float y, float z, float radius, float length, int bark, int cut)
        {
            const int Sides = 6;
            float x0 = -length * 0.5f, x1 = length * 0.5f;
            for (int i = 0; i < Sides; i++)
            {
                double a = i * Math.PI * 2 / Sides, b = (i + 1) * Math.PI * 2 / Sides;
                P3 p = new P3(x0, y + (float)Math.Cos(a) * radius, z + (float)Math.Sin(a) * radius), q = new P3(x0, y + (float)Math.Cos(b) * radius, z + (float)Math.Sin(b) * radius);
                P3 r = new P3(x1, q.Y, q.Z), s = new P3(x1, p.Y, p.Z);
                m.Quad(p, q, r, s, bark, Surface.Wood);
                if (i > 0 && i < Sides - 1)
                {
                    double c = 0;
                    P3 e0 = new P3(x0, y + (float)Math.Cos(c) * radius, z), e1 = new P3(x1, e0.Y, e0.Z);
                    m.Tri(e0, q, p, cut, Surface.Wood);
                    m.Tri(e1, s, r, cut, Surface.Wood);
                }
            }
        }

        /// <summary>Stacked timber by a forest road: three, two, one.</summary>
        public static void LogPile(MeshData m, float length)
        {
            for (int row = 0; row < 3; row++)
                for (int i = 0; i < 3 - row; i++)
                    Log(m, 0.32f + row * 0.52f, (i - (2 - row) * 0.5f) * 0.64f, 0.32f, length, Palette.Bark, Palette.Ochre);
        }

        /// <summary>A rolled bale lying in the stubble.</summary>
        public static void Bale(MeshData m) => Log(m, 0.7f, 0f, 0.75f, 1.3f, Palette.Butter, Palette.Ochre);

        /// <summary>A wayside shrine: a white pillar with a niche, a little tiled roof and an iron cross.</summary>
        public static void Shrine(MeshData m)
        {
            m.Box(0f, -0.3f, 0f, 1.3f, 0.6f, 1.3f, Palette.Ashlar, Surface.Stone);
            m.Box(0f, 0.3f, 0f, 0.8f, 2.1f, 0.8f, Palette.Cream, Surface.PaintArch);
            m.Box(0f, 1.6f, -0.41f, 0.45f, 0.6f, 0.03f, Palette.DarkTimber, Surface.Matte);
            m.Hip(0f, 2.4f, 0f, 1.15f, 1.15f, 0.65f, Palette.ClayRoof);
            m.Box(0f, 3.0f, 0f, 0.07f, 0.75f, 0.07f, Palette.Charcoal, Surface.Metal);
            m.Box(0f, 3.45f, 0f, 0.45f, 0.07f, 0.07f, Palette.Charcoal, Surface.Metal);
        }
    }
}
