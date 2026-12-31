using System;

namespace TerribleTransit.CityGen
{
    public static partial class StreetDetail
    {
        /// <summary>Whether a spec draws anything at lod 1: crossings and the few large things.</summary>
        public static bool DrawsFar(DetailSpec d)
        {
            switch (d.Kind)
            {
                case DetailKind.Paint: return d.Far;
                case DetailKind.Fountain:
                case DetailKind.Sculpture:
                case DetailKind.Container:
                case DetailKind.LoadingDock:
                case DetailKind.PipeRack:
                case DetailKind.Terrace: return true;
                default: return false;
            }
        }

        /// <summary>Appends a spec's mesh. lod 0 is the near mesh; lod 1 draws only what <see cref="DrawsFar"/> names.</summary>
        public static void Build(MeshData m, DetailSpec d, int lod)
        {
            if (lod > 0 && !DrawsFar(d)) return;
            m.SetFrame(d.At, d.Yaw, d.Y);
            if (lod > 0) Distant(m, d); else Detailed(m, d);
            m.ResetFrame();
        }

        // A level rectangle seen from above.
        static void Deck(MeshData m, float x0, float z0, float x1, float z1, float y, int color, int surface) =>
            m.Quad(new P3(x0, y, z0), new P3(x0, y, z1), new P3(x1, y, z1), new P3(x1, y, z0), color, surface);

        // A cone both ways round, so a parasol has an underside.
        static void Canopy(MeshData m, float y, float radius, float rise, int sides, int color, bool under)
        {
            var top = new P3(0f, y + rise, 0f);
            for (int i = 0; i < sides; i++)
            {
                double a = i * Math.PI * 2 / sides, b = (i + 1) * Math.PI * 2 / sides;
                var p = new P3((float)Math.Sin(a) * radius, y, (float)Math.Cos(a) * radius);
                var q = new P3((float)Math.Sin(b) * radius, y, (float)Math.Cos(b) * radius);
                int stripe = i % 2 == 0 ? color : Palette.Cream;
                m.Tri(p, q, top, stripe, Surface.Fabric);
                if (under) m.Tri(q, p, top, stripe, Surface.Fabric);
            }
        }

        static void Distant(MeshData m, DetailSpec d)
        {
            float w = d.W, dp = d.D;
            switch (d.Kind)
            {
                case DetailKind.Paint:
                    Deck(m, -w * 0.5f, -dp * 0.5f, w * 0.5f, dp * 0.5f, 0f, d.Color, Surface.Plastic);
                    break;
                case DetailKind.Fountain:
                    m.Prism(0f, 0f, 0f, w * 0.48f, w * 0.48f, 0.55f, 6, d.Color, Surface.Stone);
                    m.Box(0f, 0.55f, 0f, 0.6f, 1.8f, 0.6f, d.Color, Surface.Stone);
                    break;
                case DetailKind.Sculpture:
                    m.Box(0f, 0f, 0f, 1.4f, 1.1f, 1.4f, Palette.Ashlar, Surface.Stone);
                    m.Box(0f, 1.1f, 0f, 0.8f, d.H - 1.4f, 0.6f, d.Color, Surface.Metal);
                    break;
                case DetailKind.Container:
                    m.Box(0f, 0f, 0f, w, d.H, dp, d.Color, Surface.Metal);
                    break;
                case DetailKind.LoadingDock:
                    m.Box(0f, 0f, 0f, w, 1.1f, dp, d.Color, Surface.Concrete);
                    break;
                case DetailKind.PipeRack:
                    m.Box(0f, d.H - 0.5f, 0f, w, 0.45f, dp * 0.8f, d.Color, Surface.Metal);
                    break;
                case DetailKind.Terrace:
                    Canopy(m, 2.1f, Math.Min(0.82f, w * 0.45f), 0.45f, 4, d.Color, false);
                    break;
            }
        }

        static void Detailed(MeshData m, DetailSpec d)
        {
            float w = d.W, dp = d.D, h = d.H, hx = w * 0.5f, hz = dp * 0.5f;
            int c = d.Color;
            ulong v = d.Variant;
            switch (d.Kind)
            {
                case DetailKind.Paint:
                    Deck(m, -hx, -hz, hx, hz, 0f, c, Surface.Plastic);
                    break;

                case DetailKind.Patch:
                    // A cut in the road that has been filled again: the same asphalt, sealed round its edge with tar. (A whole
                    // rectangle of the darker colour read as a hole.)
                    Deck(m, -hx, -hz, hx, hz, 0f, Palette.Asphalt, Surface.Asphalt);
                    Deck(m, -hx, -hz, -hx + 0.035f, hz, 0.001f, c, Surface.Rubber);
                    Deck(m, hx - 0.035f, -hz, hx, hz, 0.001f, c, Surface.Rubber);
                    Deck(m, -hx + 0.035f, -hz, hx - 0.035f, -hz + 0.035f, 0.001f, c, Surface.Rubber);
                    Deck(m, -hx + 0.035f, hz - 0.035f, hx - 0.035f, hz, 0.001f, c, Surface.Rubber);
                    break;

                case DetailKind.Arrow:
                {
                    // Stem and head; a branch with its own small head to the right (1) or left (2).
                    Deck(m, -0.09f, -hz, 0.09f, hz - 1.1f, 0f, c, Surface.Plastic);
                    m.Tri(new P3(-0.38f, 0f, hz - 1.1f), new P3(0f, 0f, hz), new P3(0.38f, 0f, hz - 1.1f), c, Surface.Plastic);
                    if (v == 0) break;
                    float s = v == 1 ? 1f : -1f, z = -0.35f;
                    Deck(m, Math.Min(s * 0.09f, s * 0.45f), z - 0.1f, Math.Max(s * 0.09f, s * 0.45f), z + 0.1f, 0f, c, Surface.Plastic);
                    P3 a = new P3(s * 0.45f, 0f, z + 0.33f), b = new P3(s * 0.82f, 0f, z), e = new P3(s * 0.45f, 0f, z - 0.33f);
                    if (s > 0) m.Tri(a, b, e, c, Surface.Plastic); else m.Tri(e, b, a, c, Surface.Plastic);
                    break;
                }

                case DetailKind.Manhole:
                    for (int i = 0; i < 8; i++)
                    {
                        double a = i * Math.PI / 4, b = (i + 1) * Math.PI / 4;
                        m.Tri(new P3(0f, 0f, 0f), new P3((float)Math.Sin(a) * hx, 0f, (float)Math.Cos(a) * hz),
                              new P3((float)Math.Sin(b) * hx, 0f, (float)Math.Cos(b) * hz), c, Surface.Metal);
                    }
                    break;

                case DetailKind.Drain:
                    Deck(m, -hx, -hz, hx, hz, 0f, c, Surface.Metal);
                    for (int i = -2; i <= 2; i++) Deck(m, -hx * 0.75f, i * 0.12f - 0.02f, hx * 0.75f, i * 0.12f + 0.02f, 0.001f, Palette.Steel, Surface.Metal);
                    break;

                case DetailKind.Tactile:
                    Deck(m, -hx, -hz, hx, hz, 0f, c, Surface.Concrete);
                    for (float z = -hz + 0.2f; z < hz - 0.1f; z += 0.3f)
                        Deck(m, -hx + 0.08f, z - 0.04f, hx - 0.08f, z + 0.04f, 0.002f, Palette.Ochre, Surface.Concrete);
                    break;

                case DetailKind.Bollard:
                    m.Prism(0f, 0f, 0f, hx * 0.75f, hx * 0.6f, h - 0.12f, 6, c, Surface.Metal, false);
                    m.Prism(0f, h - 0.12f, 0f, hx * 0.9f, hx * 0.35f, 0.12f, 6, c, Surface.Metal);
                    break;

                case DetailKind.LitterBin:
                    m.Prism(0f, 0f, 0f, hx * 0.72f, hx * 0.85f, h - 0.16f, 6, c, Surface.Metal);
                    m.Prism(0f, h - 0.08f, 0f, hx * 0.95f, hx * 0.5f, 0.08f, 6, Palette.Charcoal, Surface.Metal);
                    m.Box(0f, h - 0.16f, 0f, 0.07f, 0.08f, 0.07f, Palette.Charcoal, Surface.Metal, false);
                    break;

                case DetailKind.Recycling:
                {
                    int bins = 3;
                    float each = w / bins;
                    for (int i = 0; i < bins; i++)
                    {
                        float x = -hx + (i + 0.5f) * each;
                        int tone = i == 0 ? c : i == 1 ? Palette.HedgeGreen : Palette.Ochre;
                        m.Box(x, 0f, 0f, each - 0.08f, h - 0.1f, dp - 0.06f, tone, Surface.Plastic, false);
                        m.Box(x, h - 0.1f, 0f, each - 0.04f, 0.1f, dp, Palette.Charcoal, Surface.Plastic);
                    }
                    break;
                }

                case DetailKind.BikeRack:
                {
                    for (int i = 0; i < 4; i++)
                    {
                        float x = -hx + 0.25f + i * (w - 0.5f) / 3f;
                        m.Box(x, 0f, -hz * 0.55f, 0.06f, h, 0.06f, c, Surface.Metal, false);
                        m.Box(x, 0f, hz * 0.55f, 0.06f, h, 0.06f, c, Surface.Metal, false);
                        m.Box(x, h - 0.06f, 0f, 0.06f, 0.06f, dp * 0.55f + 0.06f, c, Surface.Metal);
                        // A bicycle at some of the stands: two wheels and a frame.
                        if (((v >> (i * 3)) & 7) > 2) continue;
                        float bx = x + 0.13f;
                        int tone = Parasols[(int)((v >> (i * 4 + 12)) % (ulong)Parasols.Length)];
                        m.Box(bx, 0f, -hz * 0.6f, 0.05f, 0.6f, dp * 0.36f, Palette.Charcoal, Surface.Rubber);
                        m.Box(bx, 0f, hz * 0.6f, 0.05f, 0.6f, dp * 0.36f, Palette.Charcoal, Surface.Rubber);
                        m.Box(bx, 0.38f, 0f, 0.05f, 0.08f, dp * 0.62f, tone, Surface.PaintVehicle);
                        m.Box(bx, 0.46f, -hz * 0.25f, 0.05f, 0.42f, 0.05f, tone, Surface.PaintVehicle);
                    }
                    break;
                }

                case DetailKind.UtilityBox:
                    m.Box(0f, 0f, 0f, w, 0.12f, dp, Palette.Ashlar, Surface.Concrete);
                    m.Box(0f, 0.12f, 0f, w - 0.1f, h - 0.18f, dp - 0.08f, c, Surface.Metal, false);
                    m.Box(0f, h - 0.06f, 0f, w - 0.04f, 0.06f, dp - 0.02f, Palette.DarkStone, Surface.Metal);
                    m.Box(0f, 0.2f, -hz + 0.035f, 0.03f, h - 0.4f, 0.02f, Palette.Charcoal, Surface.Metal, false);
                    break;

                case DetailKind.GuardRail:
                    for (float x = -hx + 0.04f; x < hx; x += (w - 0.08f) / 2f) m.Box(x, 0f, 0f, 0.08f, h, 0.08f, c, Surface.Metal);
                    m.Box(0f, h - 0.08f, 0f, w, 0.07f, 0.06f, c, Surface.Metal);
                    m.Box(0f, 0.35f, 0f, w, 0.05f, 0.04f, c, Surface.Metal);
                    for (float x = -hx + 0.3f; x < hx - 0.1f; x += 0.3f) m.Box(x, 0.4f, 0f, 0.03f, h - 0.48f, 0.03f, c, Surface.Metal, false);
                    break;

                case DetailKind.ParkingMeter:
                    m.Box(0f, 0f, 0f, 0.09f, h - 0.4f, 0.09f, c, Surface.Metal, false);
                    m.Box(0f, h - 0.4f, 0f, w - 0.02f, 0.36f, dp - 0.08f, c, Surface.Metal);
                    m.Box(0f, h - 0.3f, -(dp - 0.08f) * 0.5f, 0.18f, 0.14f, 0.02f, Palette.GlassSky, Surface.Lamp);
                    m.Box(0f, h - 0.04f, 0f, w, 0.04f, dp - 0.06f, Palette.DustyBlue, Surface.Plastic);
                    break;

                case DetailKind.StreetClock:
                {
                    m.Prism(0f, 0f, 0f, 0.24f, 0.18f, 0.35f, 6, c, Surface.Metal);
                    m.Box(0f, 0.35f, 0f, 0.14f, h - 1.15f, 0.14f, c, Surface.Metal, false);
                    m.Box(0f, h - 0.8f, 0f, 0.72f, 0.66f, 0.3f, c, Surface.Metal);
                    m.Hip(0f, h - 0.14f, 0f, 0.78f, 0.36f, 0.16f, Palette.CopperPatina);
                    for (int face = -1; face <= 1; face += 2)
                    {
                        m.Box(0f, h - 0.74f, face * 0.16f, 0.54f, 0.54f, 0.02f, Palette.Cream, Surface.Lamp);
                        m.Box(0f, h - 0.48f, face * 0.175f, 0.04f, 0.22f, 0.012f, Palette.Charcoal, Surface.Matte);
                        m.Box(face * 0.08f, h - 0.49f, face * 0.175f, 0.16f, 0.04f, 0.012f, Palette.Charcoal, Surface.Matte);
                    }
                    break;
                }

                case DetailKind.TrafficLight:
                {
                    // The lenses face local -z, towards the traffic it stops.
                    m.Box(0f, 0f, 0f, 0.14f, h - 1.05f, 0.14f, c, Surface.Metal, false);
                    m.Box(0f, h - 1.05f, 0f, 0.34f, 1.05f, 0.26f, c, Surface.Metal);
                    bool go = (v & 1) == 0;
                    m.Box(0f, h - 0.33f, -0.14f, 0.2f, 0.2f, 0.03f, go ? Palette.DarkTimber : Palette.BrickRed, Surface.Lamp);
                    m.Box(0f, h - 0.63f, -0.14f, 0.2f, 0.2f, 0.03f, Palette.BrickBrown, Surface.Lamp);
                    m.Box(0f, h - 0.93f, -0.14f, 0.2f, 0.2f, 0.03f, go ? Palette.CanopyBright : Palette.ForestDark, Surface.Lamp);
                    for (float y = h - 0.12f; y > h - 0.9f; y -= 0.3f) m.Box(0f, y, -0.18f, 0.24f, 0.03f, 0.08f, c, Surface.Metal);
                    break;
                }

                case DetailKind.PedestrianLight:
                    m.Box(0f, 0f, 0f, 0.11f, h - 0.6f, 0.11f, c, Surface.Metal, false);
                    m.Box(0f, h - 0.6f, 0f, 0.3f, 0.6f, 0.2f, c, Surface.Metal);
                    m.Box(0f, h - 0.27f, -0.11f, 0.17f, 0.18f, 0.02f, Palette.BrickRed, Surface.Lamp);
                    m.Box(0f, h - 0.53f, -0.11f, 0.17f, 0.18f, 0.02f, Palette.CanopyBright, Surface.Lamp);
                    m.Box(0f, 1.05f, -0.08f, 0.14f, 0.18f, 0.06f, Palette.Ochre, Surface.Plastic);
                    break;

                case DetailKind.Fountain:
                {
                    float r = hx * 0.96f;
                    m.Prism(0f, 0f, 0f, r, r, 0.5f, 12, c, Surface.Stone, false);
                    // Coping ring, inner wall and water.
                    for (int i = 0; i < 12; i++)
                    {
                        double a = (i + 0.5) * Math.PI / 6, b = (i + 1.5) * Math.PI / 6;
                        float sa = (float)Math.Sin(a), ca = (float)Math.Cos(a), sb = (float)Math.Sin(b), cb = (float)Math.Cos(b), ri = r - 0.35f;
                        P3 o0 = new P3(sa * r, 0.5f, ca * r), o1 = new P3(sb * r, 0.5f, cb * r), i0 = new P3(sa * ri, 0.5f, ca * ri), i1 = new P3(sb * ri, 0.5f, cb * ri);
                        m.Quad(i0, o0, o1, i1, Palette.Ashlar, Surface.Stone);
                        m.Quad(new P3(sb * ri, 0.3f, cb * ri), i1, i0, new P3(sa * ri, 0.3f, ca * ri), c, Surface.Stone);
                        m.Tri(new P3(0f, 0.38f, 0f), new P3(sa * ri, 0.38f, ca * ri), new P3(sb * ri, 0.38f, cb * ri), Palette.GlassSky, Surface.Matte);
                    }
                    m.Prism(0f, 0.38f, 0f, 0.45f, 0.3f, 1.3f, 8, c, Surface.Stone, false);
                    m.Prism(0f, 1.68f, 0f, 0.45f, 1.15f, 0.28f, 8, c, Surface.Stone, false);
                    m.Prism(0f, 1.9f, 0f, 1.05f, 1.05f, 0.02f, 8, Palette.GlassSky, Surface.Matte);
                    m.Prism(0f, 1.92f, 0f, 0.2f, 0.12f, 0.6f, 6, c, Surface.Stone);
                    m.Prism(0f, 2.52f, 0f, 0.16f, 0f, h - 2.52f, 6, Palette.GlassSky, Surface.Matte);
                    for (int i = 0; i < 6; i++)
                    {
                        double a = i * Math.PI / 3;
                        float sx = (float)Math.Sin(a), sz = (float)Math.Cos(a);
                        m.Prism(sx * 1.2f, 0.38f, sz * 1.2f, 0.06f, 0f, 0.9f, 4, Palette.GlassSky, Surface.Matte);
                    }
                    break;
                }

                case DetailKind.Sculpture:
                {
                    m.Box(0f, 0f, 0f, 2.0f, 0.25f, 2.0f, Palette.DarkStone, Surface.Stone);
                    m.Box(0f, 0.25f, 0f, 1.3f, 0.9f, 1.3f, Palette.Ashlar, Surface.Stone);
                    float top = h - 1.15f;
                    switch ((int)(v % 3))
                    {
                        case 0:   // stacked blocks, each shifted
                            for (int i = 0; i < 4; i++)
                            {
                                float size = 0.95f - i * 0.15f;
                                m.Box((i % 2 == 0 ? -0.14f : 0.16f), 1.15f + i * top / 4f, i % 3 == 0 ? 0.1f : -0.1f, size, top / 4f, size * 0.7f, c, Surface.Metal);
                            }
                            break;
                        case 1:   // an obelisk with a ball
                            m.Prism(0f, 1.15f, 0f, 0.45f, 0.18f, top - 0.6f, 4, Palette.Limestone, Surface.Stone);
                            m.Prism(0f, 1.15f + top - 0.6f, 0f, 0.12f, 0.34f, 0.3f, 8, c, Surface.Metal, false);
                            m.Prism(0f, 1.15f + top - 0.3f, 0f, 0.34f, 0f, 0.3f, 8, c, Surface.Metal);
                            break;
                        default:  // a ring on two legs
                            m.Box(-0.55f, 1.15f, 0f, 0.24f, top - 0.3f, 0.3f, c, Surface.Metal);
                            m.Box(0.55f, 1.15f, 0f, 0.24f, top - 0.3f, 0.3f, c, Surface.Metal);
                            m.Box(0f, 1.15f + top - 0.3f, 0f, 1.6f, 0.3f, 0.32f, c, Surface.Metal);
                            m.Box(0f, 1.15f + top * 0.35f, 0f, 1.34f, 0.2f, 0.26f, c, Surface.Metal);
                            break;
                    }
                    break;
                }

                case DetailKind.FlowerBed:
                {
                    m.Box(0f, 0f, -hz + 0.09f, w, 0.3f, 0.18f, c, Surface.Stone);
                    m.Box(0f, 0f, hz - 0.09f, w, 0.3f, 0.18f, c, Surface.Stone);
                    m.Box(-hx + 0.09f, 0f, 0f, 0.18f, 0.3f, dp - 0.36f, c, Surface.Stone);
                    m.Box(hx - 0.09f, 0f, 0f, 0.18f, 0.3f, dp - 0.36f, c, Surface.Stone);
                    Deck(m, -hx + 0.18f, -hz + 0.18f, hx - 0.18f, hz - 0.18f, 0.22f, Palette.DarkTimber, Surface.Vegetation);
                    var random = new CityRandom(0, CityStream.Detail, v);
                    int main = random.Pick(Flowers), other = random.Pick(Flowers);
                    for (float x = -hx + 0.5f; x < hx - 0.3f; x += 0.65f)
                        for (float z = -hz + 0.45f; z < hz - 0.3f; z += 0.55f)
                        {
                            float y = (float)random.Range(0.14, 0.3);
                            m.Box(x, 0.22f, z, 0.36f, y * 0.55f, 0.32f, Palette.HedgeGreen, Surface.Vegetation, false);
                            m.Box(x, 0.22f + y * 0.55f, z, 0.28f, y * 0.45f, 0.26f, random.Chance(0.7) ? main : other, Surface.Vegetation);
                        }
                    break;
                }

                case DetailKind.InfoBoard:
                    m.Box(-hx + 0.08f, 0f, 0f, 0.1f, h - 0.1f, 0.1f, c, Surface.Wood);
                    m.Box(hx - 0.08f, 0f, 0f, 0.1f, h - 0.1f, 0.1f, c, Surface.Wood);
                    m.Box(0f, 0.9f, 0f, w - 0.14f, 1.05f, 0.08f, c, Surface.Wood);
                    m.Box(0f, 1.0f, -0.045f, w - 0.32f, 0.85f, 0.02f, Palette.Cream, Surface.Matte);
                    m.Box(-0.2f, 1.2f, -0.06f, 0.45f, 0.42f, 0.012f, Palette.Sage, Surface.Matte);
                    m.Box(0.25f, 1.45f, -0.06f, 0.3f, 0.08f, 0.012f, Palette.DarkStone, Surface.Matte);
                    m.Box(0.25f, 1.28f, -0.06f, 0.3f, 0.08f, 0.012f, Palette.DarkStone, Surface.Matte);
                    m.Gable(0f, h - 0.14f, 0f, w, dp, 0.14f, true, Palette.ClayRoof, c);
                    break;

                case DetailKind.Terrace:
                {
                    m.Box(0f, 0f, 0f, 0.07f, 0.72f, 0.07f, Palette.Charcoal, Surface.Metal, false);
                    m.Prism(0f, 0.72f, 0f, 0.38f, 0.38f, 0.04f, 6, Palette.Cream, Surface.Metal);
                    // Chairs either side along local x, their backs outwards.
                    for (int s = -1; s <= 1; s += 2)
                    {
                        float x = s * Math.Min(0.6f, hx - 0.24f);
                        m.Box(x, 0.42f, 0f, 0.4f, 0.06f, 0.4f, Palette.DarkTimber, Surface.Wood);
                        m.Box(x, 0f, 0f, 0.3f, 0.42f, 0.3f, Palette.Charcoal, Surface.Metal, false);
                        m.Box(x + s * 0.18f, 0.48f, 0f, 0.05f, 0.42f, 0.38f, Palette.DarkTimber, Surface.Wood);
                    }
                    if (v % 4 == 0) break;   // some tables have no parasol
                    float r = Math.Min(0.82f, hx * 0.9f);   // above head height it may reach past the footprint
                    m.Box(0f, 0.76f, 0f, 0.05f, 1.75f, 0.05f, Palette.Steel, Surface.Metal, false);
                    Canopy(m, 2.1f, r, 0.45f, 8, c, true);
                    break;
                }

                case DetailKind.PottedPlant:
                {
                    m.Prism(0f, 0f, 0f, hx * 0.6f, hx * 0.82f, 0.42f, 6, c, Surface.Stone);
                    int shape = (int)(v % 3);
                    if (shape == 0) m.Prism(0f, 0.42f, 0f, hx * 0.75f, 0f, h - 0.42f, 6, Palette.ForestDark, Surface.Vegetation);
                    else
                    {
                        m.Prism(0f, 0.42f, 0f, hx * 0.45f, hx * 0.85f, 0.22f, 6, Palette.HedgeGreen, Surface.Vegetation, false);
                        m.Prism(0f, 0.64f, 0f, hx * 0.85f, 0f, 0.3f, 6, shape == 1 ? Palette.CanopyBright : Flowers[(int)((v >> 8) % (ulong)Flowers.Length)], Surface.Vegetation);
                    }
                    break;
                }

                case DetailKind.Bench:
                    for (int s = -1; s <= 1; s += 2) m.Box(s * (hx - 0.2f), 0f, 0f, 0.09f, 0.42f, dp - 0.2f, Palette.Charcoal, Surface.Metal, false);
                    m.Box(0f, 0.42f, -0.04f, w, 0.07f, dp - 0.22f, c, Surface.Wood);
                    m.Box(0f, 0.55f, hz - 0.1f, w, 0.34f, 0.07f, c, Surface.Wood);
                    break;

                case DetailKind.Pallets:
                {
                    int layers = 2 + (int)(v % 5);
                    for (int i = 0; i < layers; i++)
                    {
                        float y = i * 0.17f;
                        m.Box(0f, y, 0f, w - 0.3f, 0.11f, dp - 0.25f, Palette.DarkTimber, Surface.Wood, false);
                        m.Box(0f, y + 0.11f, 0f, w - 0.1f - (i % 2) * 0.08f, 0.05f, dp - 0.05f, c, Surface.Wood);
                    }
                    break;
                }

                case DetailKind.Container:
                {
                    int levels = h > 4f ? 2 : 1;
                    float tall = h / levels;
                    for (int level = 0; level < levels; level++)
                    {
                        float y = level * tall;
                        int tone = level == 0 ? c : Boxes[(int)((v >> 8) % (ulong)Boxes.Length)];
                        m.Box(0f, y + 0.08f, 0f, w - 0.1f, tall - 0.16f, dp - 0.1f, tone, Surface.Metal, false);
                        m.Box(0f, y, 0f, w, 0.08f, dp, Palette.Charcoal, Surface.Metal, false);
                        m.Box(0f, y + tall - 0.08f, 0f, w, 0.08f, dp, tone, Surface.Metal);
                        for (float x = -hx + 0.45f; x < hx - 0.2f; x += 0.55f)
                        {
                            m.Panel(MeshData.Wall(0, 0f, 0f, w - 0.1f, dp - 0.1f, y), x + hx - 0.15f, 0.14f, x + hx - 0.02f, tall - 0.14f, tone, Surface.Metal, 0.035f);
                            m.Panel(MeshData.Wall(2, 0f, 0f, w - 0.1f, dp - 0.1f, y), x + hx - 0.15f, 0.14f, x + hx - 0.02f, tall - 0.14f, tone, Surface.Metal, 0.035f);
                        }
                        for (int bar = -1; bar <= 1; bar += 2)
                            m.Panel(MeshData.Wall(1, 0f, 0f, w - 0.1f, dp - 0.1f, y), dp * 0.5f + bar * 0.4f - 0.08f, 0.14f, dp * 0.5f + bar * 0.4f - 0.02f, tall - 0.14f, Palette.Charcoal, Surface.Metal, 0.035f);
                    }
                    break;
                }

                case DetailKind.Barrels:
                {
                    int count = 3 + (int)(v % 2);
                    for (int i = 0; i < count; i++)
                    {
                        float x = (i % 2 == 0 ? -0.34f : 0.34f), z = (i < 2 ? -0.34f : 0.34f);
                        int tone = i % 3 == 0 ? c : i % 3 == 1 ? Palette.DustyBlue : Palette.DarkStone;
                        m.Prism(x, 0f, z, 0.31f, 0.31f, h - 0.1f, 8, tone, Surface.Metal);
                        m.Prism(x, h * 0.3f, z, 0.325f, 0.325f, 0.05f, 8, Palette.Charcoal, Surface.Metal, false);
                        m.Prism(x, h * 0.62f, z, 0.325f, 0.325f, 0.05f, 8, Palette.Charcoal, Surface.Metal, false);
                    }
                    break;
                }

                case DetailKind.PipeRack:
                    for (float x = -hx + 0.1f; x < hx; x += (w - 0.2f) / 3f)
                    {
                        m.Box(x, 0f, -hz + 0.1f, 0.14f, h - 0.5f, 0.14f, Palette.DarkStone, Surface.Metal, false);
                        m.Box(x, 0f, hz - 0.1f, 0.14f, h - 0.5f, 0.14f, Palette.DarkStone, Surface.Metal, false);
                        m.Box(x, h - 0.5f, 0f, 0.14f, 0.12f, dp, Palette.DarkStone, Surface.Metal);
                    }
                    m.Box(0f, h - 0.38f, -hz * 0.55f, w, 0.34f, 0.34f, c, Surface.Metal);
                    m.Box(0f, h - 0.38f, 0f, w, 0.24f, 0.24f, Palette.BrickRed, Surface.Metal);
                    m.Box(0f, h - 0.38f, hz * 0.55f, w, 0.3f, 0.3f, Palette.Ochre, Surface.Metal);
                    break;

                case DetailKind.Fence:
                    m.Box(-hx + 0.05f, 0f, 0f, 0.1f, h, 0.1f, Palette.DarkStone, Surface.Metal);
                    m.Box(0f, h - 0.18f, 0f, w, 0.06f, 0.05f, c, Surface.Metal);
                    m.Box(0f, 0.25f, 0f, w, 0.06f, 0.05f, c, Surface.Metal);
                    for (float x = -hx + 0.65f; x < hx - 0.2f; x += 0.65f) m.Box(x, 0.15f, 0f, 0.035f, h - 0.25f, 0.035f, c, Surface.Metal, false);
                    break;

                case DetailKind.LoadingDock:
                {
                    m.Box(0f, 0f, 0.1f, w, 1.1f, dp - 0.2f, c, Surface.Concrete);
                    for (float x = -hx + 0.6f; x < hx - 0.3f; x += 1.6f) m.Box(x, 0.55f, -hz + 0.14f, 0.3f, 0.45f, 0.08f, Palette.Charcoal, Surface.Rubber);
                    m.Box(0f, 1.0f, -hz + 0.12f, w, 0.1f, 0.06f, Palette.Ochre, Surface.PaintArch);
                    // Roller door on the wall and a flat canopy over the dock.
                    m.Box(0f, 1.1f, hz - 0.06f, w * 0.55f, 2.1f, 0.06f, Palette.DustyBlue, Surface.Metal);
                    for (float y = 1.4f; y < 3.1f; y += 0.35f) m.Box(0f, y, hz - 0.1f, w * 0.55f, 0.04f, 0.02f, Palette.DarkStone, Surface.Metal);
                    m.Box(0f, h - 0.14f, 0f, w, 0.14f, dp, Palette.Charcoal, Surface.Metal);
                    Deck(m, -hx, -hz, hx, hz, h - 0.15f, Palette.DarkStone, Surface.Metal);
                    break;
                }

                case DetailKind.MooringPost:
                    m.Prism(0f, 0f, 0f, hx * 0.75f, hx * 0.55f, h - 0.14f, 8, c, Surface.Metal, false);
                    m.Prism(0f, h - 0.14f, 0f, hx * 0.95f, hx * 0.7f, 0.14f, 8, c, Surface.Metal);
                    break;

                case DetailKind.WaterStairs:
                {
                    // Steps down beside the quay wall, along local x, to just under the water.
                    const int steps = 9;
                    float run = w / (steps + 1), rise = h / steps;
                    for (int i = 0; i < steps; i++)
                        m.Box(-hx + (i + 0.5f) * run, -2.3f, 0f, run, 2.3f - i * rise, dp, i % 2 == 0 ? c : Palette.Limestone, Surface.Stone);
                    m.Box(hx - run * 0.5f, -2.3f, 0f, run, 2.3f - (steps - 1) * rise - 0.1f, dp, Palette.DarkStone, Surface.Stone);
                    break;
                }

                case DetailKind.RiverLight:
                    m.Prism(0f, 0f, 0f, 0.16f, 0.11f, 0.4f, 6, c, Surface.Metal, false);
                    m.Box(0f, 0.4f, 0f, 0.09f, h - 0.95f, 0.09f, c, Surface.Metal, false);
                    m.Box(0f, h - 0.55f, 0f, 0.26f, 0.34f, 0.26f, Palette.WarmGlow, Surface.Lamp);
                    m.Hip(0f, h - 0.21f, 0f, 0.34f, 0.34f, 0.21f, Palette.CopperPatina);
                    break;
            }
        }

        static readonly int[] Flowers = { Palette.BrickRed, Palette.Butter, Palette.Peach, Palette.Terracotta, Palette.Cream, Palette.DustyBlue };
    }
}
