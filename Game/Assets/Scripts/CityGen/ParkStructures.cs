using System;

namespace TerribleTransit.CityGen
{
    // Everything built: furniture, gates, pavilions, sports gear. Local frame: front is -z, like a building.
    public static partial class Parks
    {
        /// <summary>lod 0 within 120 m (all detail), 1 up to 360 m (main forms), 2 beyond (silhouette or nothing).</summary>
        public static void Build(MeshData mesh, SiteItem item, int lod)
        {
            var random = new CityRandom((int)item.Variant, CityStream.Vegetation, item.Variant);
            switch (item.Kind)
            {
                case TreeCluster:
                    if (lod >= 2) Mass(mesh, item);
                    else
                        foreach (var p in item.Points)
                        {
                            var tree = new CityRandom((int)item.Variant, CityStream.Vegetation, CityRandom.Id(p, 3));
                            Tree(mesh, p, item.Color, ref tree, lod);
                        }
                    return;
                case Shrubs:
                    for (int i = 0; i < item.Points.Length; i += lod == 0 ? 1 : 3)
                        if (lod < 2) Bush(mesh, item.Points[i], ref random, item.Color);
                    return;
                case Flowers:
                    if (lod == 0) foreach (var p in item.Points) Flower(mesh, p, ref random, item.Color);
                    return;
                case Reeds:
                    if (lod == 0) foreach (var p in item.Points) Reed(mesh, p, ref random);
                    return;
                case Rocks:
                    if (lod < 2) for (int i = 0; i < item.Points.Length; i += lod == 0 ? 1 : 3) Rock(mesh, item.Points[i], ref random, item.Color);
                    return;
                case Ducks:
                    if (lod == 0) foreach (var p in item.Points) Duck(mesh, p, ref random);
                    return;
                case LilyPads:
                    if (lod == 0) foreach (var p in item.Points) LilyPad(mesh, p, ref random);
                    return;
                case Fence: FenceRun(mesh, item, lod); return;
                case Hedge: HedgeRun(mesh, item, lod); return;
                case Pergola: PergolaRun(mesh, item, lod); return;
            }

            mesh.SetFrame(item.At, item.Yaw, item.Y);
            float w = (float)item.W, d = (float)item.D, h = (float)item.H;
            switch (item.Kind)
            {
                case Lamp: LampPost(mesh, h, lod); break;
                case Bench: if (lod == 0) Seat(mesh); break;
                case Gate: GateArch(mesh, item, lod); break;
                case InfoBoard: if (lod == 0) Board(mesh, item); break;
                case Bandstand: Pavilion(mesh, w * 0.5f, lod); break;
                case Monument: Column(mesh, lod); break;
                case Sculpture: Statue(mesh, item.Color, lod); break;
                case Playground: PlayEquipment(mesh, lod); break;
                case Cafe: CafeHouse(mesh, lod); break;
                case Bridge: FootBridge(mesh, w, d, h, lod); break;
                case Fountain: Basin(mesh, w * 0.5f, h, item.Color, lod); break;
                case Boat: if (lod < 2) RowBoat(mesh, w, d, item.Color, lod); break;
                case Jetty: if (lod < 2) Pier(mesh, w, d, lod); break;
                case Table: if (lod == 0) PicnicTable(mesh, item.Color, ref random); break;
                case Goal: if (lod < 2) GoalFrame(mesh, w, d, h, lod); break;
                case Net: if (lod < 2) CourtNet(mesh, w, h, lod); break;
                case Hoop: if (lod == 0) BasketHoop(mesh); break;
                case Bleachers: Stand(mesh, w, d, item.Color, lod); break;
                case Floodlight: Pylon(mesh, h, lod); break;
                case Clubhouse: Club(mesh, w, d, lod); break;
                case RoseArch: if (lod == 0) Arch(mesh, w, d, h); break;
                case Deck: if (lod < 2) { if (item.Color == 1) Label(mesh, lod); else Lookout(mesh, w, d, lod); } break;
            }
            mesh.ResetFrame();
        }

        // ------------------------------------------------------------ paths' furniture

        static void LampPost(MeshData m, float h, int lod)
        {
            if (lod >= 2) return;
            if (lod == 1)
            {
                m.Box(0f, 0f, 0f, 0.16f, h, 0.16f, Palette.Charcoal, Surface.Metal, false);
                m.Box(0f, h - 0.1f, 0f, 0.42f, 0.42f, 0.42f, Palette.WarmGlow, Surface.Lamp);
                return;
            }
            m.Prism(0f, 0f, 0f, 0.2f, 0.12f, 0.45f, 6, Palette.Charcoal, Surface.Metal);
            m.Prism(0f, 0.45f, 0f, 0.075f, 0.06f, h - 0.55f, 5, Palette.Charcoal, Surface.Metal, false);
            m.Prism(0f, h - 0.1f, 0f, 0.14f, 0.24f, 0.42f, 6, Palette.WarmGlow, Surface.Lamp, false);
            m.Prism(0f, h + 0.32f, 0f, 0.34f, 0f, 0.24f, 6, Palette.Charcoal, Surface.Metal);
        }

        static void Seat(MeshData m)
        {
            m.Box(0f, 0.4f, 0f, 1.7f, 0.09f, 0.5f, Palette.Ochre, Surface.Wood);
            m.Box(0f, 0.6f, 0.27f, 1.7f, 0.36f, 0.08f, Palette.Ochre, Surface.Wood);
            foreach (float x in new[] { -0.68f, 0.68f })
            {
                m.Box(x, 0f, 0f, 0.09f, 0.4f, 0.46f, Palette.Charcoal, Surface.Metal, false);
                m.Box(x, 0.4f, 0.3f, 0.07f, 0.5f, 0.07f, Palette.Charcoal, Surface.Metal, false);
            }
        }

        static void FenceRun(MeshData m, SiteItem item, int lod)
        {
            if (lod >= 2) return;
            float h = (float)item.H, y = LawnY;
            int color = item.Color;
            bool wire = h > 2f;
            var p = item.Points;
            for (int i = 0; i + 1 < p.Length; i++)
            {
                var a = p[i]; var b = p[i + 1];
                Beam(m, At(a, y + h), At(b, y + h), 0.08f, color, Surface.Metal);
                if (lod > 0) continue;
                Beam(m, At(a, y + (wire ? h * 0.5f : 0.28f)), At(b, y + (wire ? h * 0.5f : 0.28f)), 0.06f, color, Surface.Metal);
                double length = P2.Distance(a, b);
                int posts = Math.Max(1, (int)Math.Round(length / (wire ? 3.0 : 2.0)));
                for (int k = i == 0 ? 0 : 1; k <= posts; k++)
                {
                    var at = a + (b - a) * ((double)k / posts);
                    Beam(m, At(at, y), At(at, y + h + 0.12f), wire ? 0.1f : 0.09f, color, Surface.Metal);
                }
            }
        }

        static void HedgeRun(MeshData m, SiteItem item, int lod)
        {
            if (lod >= 2) return;
            var p = item.Points;
            float half = (float)item.W * 0.5f, top = LawnY + (float)item.H;
            for (int i = 0; i + 1 < p.Length; i++)
            {
                var side = (p[i + 1] - p[i]).Normalized.Right * half;
                P2 al = p[i] - side, ar = p[i] + side, bl = p[i + 1] - side, br = p[i + 1] + side;
                m.Quad(At(al, LawnY), At(al, top), At(ar, top), At(ar, LawnY), Palette.HedgeGreen, Surface.Vegetation);   // start
                m.Quad(At(br, LawnY), At(br, top), At(bl, top), At(bl, LawnY), Palette.HedgeGreen, Surface.Vegetation);   // end
                m.Quad(At(bl, LawnY), At(bl, top), At(al, top), At(al, LawnY), Palette.HedgeGreen, Surface.Vegetation);   // left
                m.Quad(At(ar, LawnY), At(ar, top), At(br, top), At(br, LawnY), Palette.HedgeGreen, Surface.Vegetation);   // right
                m.Quad(At(al, top), At(bl, top), At(br, top), At(ar, top), Palette.HillGrass, Surface.Vegetation);
            }
        }

        static void PergolaRun(MeshData m, SiteItem item, int lod)
        {
            if (lod >= 2) return;
            var p = item.Points;
            var path = new Path2(p);
            double half = item.W * 0.5;
            float top = LawnY + (float)item.H;
            var random = new CityRandom((int)item.Variant, CityStream.Vegetation, item.Variant);
            P2 previousLeft = default, previousRight = default;
            int n = Math.Max(1, (int)Math.Round(path.Length / 3.0));
            for (int i = 0; i <= n; i++)
            {
                var at = path.At(path.Length * i / n, out var dir);
                P2 left = at - dir.Right * half, right = at + dir.Right * half;
                foreach (var post in new[] { left, right }) Beam(m, At(post, LawnY), At(post, top), 0.22f, Palette.Cream, Surface.Wood);
                Beam(m, At(left - dir.Right * 0.4, top + 0.12f), At(right + dir.Right * 0.4, top + 0.12f), 0.18f, Palette.DarkTimber, Surface.Wood);
                if (i > 0)
                {
                    Beam(m, At(previousLeft, top), At(left, top), 0.2f, Palette.DarkTimber, Surface.Wood);
                    Beam(m, At(previousRight, top), At(right, top), 0.2f, Palette.DarkTimber, Surface.Wood);
                }
                previousLeft = left; previousRight = right;
                if (lod > 0 && i % 2 == 1) continue;
                m.SetFrame(at + dir.Right * random.Range(-half, half), random.Range(0, 360), top);
                Blob(m, 0f, 0.3f, 0f, (float)random.Range(0.8, 1.4), 0.5f, 0.25f, 5, random.Chance(0.3) ? Palette.Peach : Palette.HedgeGreen, Surface.Vegetation);
                m.ResetFrame();
            }
        }

        // ------------------------------------------------------------ entrances

        static void GateArch(MeshData m, SiteItem item, int lod)
        {
            if (lod >= 2) return;
            float half = (float)item.W * 0.5f;
            bool big = item.Color == 1;
            float tall = big ? 3.5f : 2.2f;
            foreach (float x in new[] { -half - 0.45f, half + 0.45f })
            {
                m.Box(x, 0f, 0f, 0.9f, tall, 0.9f, Palette.Limestone, Surface.Stone);
                m.Box(x, tall, 0f, 1.14f, 0.24f, 1.14f, Palette.Ashlar, Surface.Stone);
                if (lod == 0) Blob(m, x, tall + 0.68f, 0f, 0.36f, 0.4f, 0.4f, 6, big ? Palette.WarmGlow : Palette.Ashlar, big ? Surface.Lamp : Surface.Stone);
            }
            if (big)
            {
                // A name band between the pillars, readable from both sides.
                m.Box(0f, tall - 0.62f, 0f, half * 2f, 0.72f, 0.16f, Palette.DarkTimber, Surface.Wood);
                if (lod == 0)
                {
                    var name = Names[(int)item.H];
                    foreach (float side in new[] { -1f, 1f })
                    {
                        var face = StrokeFont.FaceToward(new P3(0f, 0f, side * 0.085f), new P3(0f, 0f, side));
                        float cap = StrokeFont.Fit(name, 0.36f, half * 2f - 0.5f);
                        StrokeFont.DrawCentred(m, name, face, 0f, tall - 0.45f, cap, half * 2f - 0.4f, Palette.Butter, 0.02f);
                    }
                }
            }
            if (lod > 0) return;
            // The wrought iron leaves stand open into the park.
            foreach (float sign in new[] { -1f, 1f })
            {
                float x = sign * (half - 0.08f);
                for (int i = 0; i <= 5; i++)
                {
                    float z = 0.5f + i * (half - 0.6f) / 6f;
                    Beam(m, new P3(x, 0.1f, z), new P3(x, big ? 2.4f : 1.5f, z), 0.06f, Palette.Charcoal, Surface.Metal);
                }
                float end = 0.5f + 5 * (half - 0.6f) / 6f;
                foreach (float y in new[] { 0.3f, big ? 2.15f : 1.3f })
                    Beam(m, new P3(x, y, 0.45f), new P3(x, y, end), 0.08f, Palette.Charcoal, Surface.Metal);
            }
        }

        static void Board(MeshData m, SiteItem item)
        {
            foreach (float x in new[] { -0.95f, 0.95f }) m.Box(x, 0f, 0f, 0.11f, 2.35f, 0.11f, Palette.DarkTimber, Surface.Wood);
            m.Box(0f, 0.85f, 0f, 2f, 1.4f, 0.09f, Palette.Cream, Surface.Plastic);
            m.Gable(0f, 2.3f, 0f, 2.3f, 0.5f, 0.3f, true, Palette.CopperPatina, Palette.DarkTimber);
            var face = StrokeFont.FaceToward(new P3(0f, 0f, -0.05f), new P3(0f, 0f, -1f));
            StrokeFont.DrawCentred(m, Names[(int)item.H], face, 0f, 2.04f, 0.14f, 1.8f, Palette.ForestDark, 0.012f);
            // A little painted map: lawns, a lake, paths and the "you are here" dot.
            m.Panel(face, -0.85f, 0.98f, 0.85f, 1.94f, Palette.Meadow, Surface.Matte, 0.008f);
            m.Panel(face, 0.15f, 1.15f, 0.6f, 1.6f, Palette.GlassSky, Surface.Matte, 0.014f);
            m.Panel(face, -0.85f, 1.42f, 0.85f, 1.47f, Palette.Cream, Surface.Matte, 0.02f);
            m.Panel(face, -0.3f, 0.98f, -0.25f, 1.94f, Palette.Cream, Surface.Matte, 0.02f);
            m.Panel(face, -0.66f, 1.04f, -0.55f, 1.15f, Palette.BrickRed, Surface.Plastic, 0.026f);
        }

        // ------------------------------------------------------------ pavilions and monuments

        static void Pavilion(MeshData m, float r, int lod)
        {
            int sides = 8;
            m.Prism(0f, 0f, 0f, r, r, 0.75f, sides, Palette.Limestone, Surface.Stone);
            if (lod == 0)
            {
                m.Prism(0f, 0.75f, 0f, r * 0.94f, r * 0.94f, 0.06f, sides, Palette.Ochre, Surface.Wood);
                for (int i = 0; i < 3; i++) m.Box(0f, 0f, -r * 0.92f - 0.25f - i * 0.32f, 2.4f, 0.56f - i * 0.18f, 0.34f, Palette.Ashlar, Surface.Stone);
            }
            float column = r * 0.86f;
            for (int i = 0; i < sides; i++)
            {
                var p = Polar(0f, 0.75f, 0f, (i + 0.5f) * Tau / sides, column);
                var q = Polar(0f, 0.75f, 0f, (i + 1.5f) * Tau / sides, column);
                if (lod < 2) m.Prism(p.X, 0.75f, p.Z, 0.15f, 0.13f, 3.05f, lod == 0 ? 6 : 3, Palette.Cream, Surface.PaintArch, false);
                else if (i % 2 == 0) m.Box(p.X, 0.75f, p.Z, 0.4f, 3.05f, 0.4f, Palette.Cream, Surface.PaintArch, false);
                // Railing with a gap where the steps come up (the -z side).
                if (lod == 0 && p.Z + q.Z > -column * 1.6f)
                    foreach (float y in new[] { 1.25f, 1.7f }) Beam(m, new P3(p.X, y, p.Z), new P3(q.X, y, q.Z), 0.08f, Palette.CopperPatina, Surface.Metal);
            }
            m.Prism(0f, 3.8f, 0f, r * 1.08f, r * 1.08f, 0.35f, sides, Palette.Cream, Surface.PaintArch);
            for (int i = 0; i < sides; i++)   // the eave seen from below
                m.Tri(Polar(0f, 3.8f, 0f, (i + 1.5f) * Tau / sides, r * 1.08f), Polar(0f, 3.8f, 0f, (i + 0.5f) * Tau / sides, r * 1.08f),
                    new P3(0f, 3.8f, 0f), Palette.Ochre, Surface.Wood);
            m.Prism(0f, 4.15f, 0f, r * 1.14f, r * 0.45f, 1.5f, sides, Palette.CopperPatina, Surface.Metal, false);
            m.Prism(0f, 5.65f, 0f, r * 0.45f, 0f, 1.1f, sides, Palette.CopperPatina, Surface.Metal);
            if (lod < 2) Blob(m, 0f, 6.95f, 0f, 0.3f, 0.6f, 0.35f, 6, Palette.Bronze, Surface.Metal);
        }

        static void Column(MeshData m, int lod)
        {
            int sides = lod == 0 ? 10 : 6;
            m.Prism(0f, 0f, 0f, 4.3f, 4.3f, 0.4f, 8, Palette.Ashlar, Surface.Stone);
            m.Prism(0f, 0.4f, 0f, 3.4f, 3.4f, 0.4f, 8, Palette.Limestone, Surface.Stone);
            m.Box(0f, 0.8f, 0f, 3.2f, 2.4f, 3.2f, Palette.Limestone, Surface.Stone);
            m.Box(0f, 3.2f, 0f, 3.7f, 0.35f, 3.7f, Palette.Ashlar, Surface.Stone);
            m.Prism(0f, 3.55f, 0f, 0.95f, 0.72f, 8.4f, sides, Palette.Cream, Surface.Stone, false);
            m.Box(0f, 11.95f, 0f, 2.1f, 0.5f, 2.1f, Palette.Ashlar, Surface.Stone);
            // The figure on top with a raised torch.
            m.Prism(0f, 12.45f, 0f, 0.7f, 0.35f, 2.2f, 6, Palette.Bronze, Surface.Metal);
            Blob(m, 0f, 15.05f, 0f, 0.34f, 0.4f, 0.4f, 6, Palette.Bronze, Surface.Metal);
            if (lod >= 2) return;
            Beam(m, new P3(0.3f, 14.3f, 0f), new P3(1.15f, 16f, 0f), 0.22f, Palette.Bronze, Surface.Metal);
            Blob(m, 1.2f, 16.35f, 0f, 0.28f, 0.5f, 0.3f, 5, Palette.WarmGlow, Surface.Lamp);
            Beam(m, new P3(-0.3f, 14.3f, 0f), new P3(-0.9f, 13.2f, -0.3f), 0.2f, Palette.Bronze, Surface.Metal);
            if (lod > 0) return;
            var face = MeshData.Wall(0, 0f, 0f, 3.2f, 3.2f, 0.8f);
            m.Panel(face, 0.5f, 0.55f, 2.7f, 1.85f, Palette.Bronze, Surface.Metal, 0.05f);
            foreach (var (x, z) in new[] { (-2.3f, -2.3f), (2.3f, -2.3f), (2.3f, 2.3f), (-2.3f, 2.3f) })
            {
                m.Box(x, 0.8f, z, 0.9f, 0.3f, 0.9f, Palette.Ashlar, Surface.Stone);
                Blob(m, x, 1.65f, z, 0.42f, 0.55f, 0.55f, 6, Palette.Bronze, Surface.Metal);
            }
        }

        static void Statue(MeshData m, int style, int lod)
        {
            if (lod >= 2) return;
            m.Box(0f, 0f, 0f, 1.7f, 0.25f, 1.7f, Palette.Ashlar, Surface.Stone);
            m.Box(0f, 0.25f, 0f, 1.15f, 1.0f, 1.15f, Palette.Limestone, Surface.Stone);
            switch (style % 4)
            {
                case 0:     // a standing bronze ring
                    {
                        int n = lod == 0 ? 14 : 8;
                        P3 Ring(int i, int j)
                        {
                            float a = i * Tau / n, b = j * Tau / 4 + Tau / 8, r = 1.35f + 0.3f * (float)Math.Cos(b);
                            return new P3((float)Math.Cos(a) * r, 2.85f + (float)Math.Sin(a) * r, 0.3f * (float)Math.Sin(b));
                        }
                        for (int i = 0; i < n; i++)
                            for (int j = 0; j < 4; j++)
                                m.Quad(Ring(i, j), Ring(i + 1, j), Ring(i + 1, j + 1), Ring(i, j + 1), Palette.Bronze, Surface.Metal);
                        break;
                    }
                case 1:     // stacked cubes, each turned
                    {
                        float y = 1.25f;
                        for (int i = 0; i < 4; i++)
                        {
                            float s = 1.0f - i * 0.17f, a = i * 0.55f;
                            Turned(m, y, s, s, a, i % 2 == 0 ? Palette.BrickRed : Palette.Ochre);
                            y += s;
                        }
                        break;
                    }
                case 2:     // a sphere balanced on a needle
                    m.Prism(0f, 1.25f, 0f, 0.24f, 0.07f, 1.5f, 6, Palette.Steel, Surface.Metal, false);
                    Blob(m, 0f, 3.5f, 0f, 0.9f, 0.9f, 0.9f, lod == 0 ? 10 : 6, Palette.DustyBlue, Surface.Metal);
                    break;
                default:    // a figure
                    m.Prism(0f, 1.25f, 0f, 0.52f, 0.28f, 1.5f, 6, Palette.Bronze, Surface.Metal);
                    Blob(m, 0f, 3.05f, 0f, 0.27f, 0.32f, 0.32f, 6, Palette.Bronze, Surface.Metal);
                    Beam(m, new P3(0.25f, 2.5f, 0f), new P3(0.75f, 2.0f, -0.4f), 0.17f, Palette.Bronze, Surface.Metal);
                    Beam(m, new P3(-0.25f, 2.5f, 0f), new P3(-0.55f, 3.2f, -0.25f), 0.17f, Palette.Bronze, Surface.Metal);
                    break;
            }
        }

        static void Turned(MeshData m, float y, float size, float h, float angle, int color)
        {
            float r = size * 0.707f;
            for (int i = 0; i < 4; i++)
            {
                float a = angle + i * Tau / 4, b = angle + (i + 1) * Tau / 4;
                m.Quad(Polar(0f, y, 0f, a, r), Polar(0f, y, 0f, b, r), Polar(0f, y + h, 0f, b, r), Polar(0f, y + h, 0f, a, r), color, Surface.Metal);
                m.Tri(Polar(0f, y + h, 0f, a, r), Polar(0f, y + h, 0f, b, r), new P3(0f, y + h, 0f), color, Surface.Metal);
                m.Tri(Polar(0f, y, 0f, b, r), Polar(0f, y, 0f, a, r), new P3(0f, y, 0f), color, Surface.Metal);
            }
        }

        static void Basin(MeshData m, float r, float h, int style, int lod)
        {
            if (lod >= 2) return;
            if (style == 0)
            {
                // A ring wall with water in it.
                int sides = lod == 0 ? 12 : 8;
                for (int i = 0; i < sides; i++)
                {
                    float a = i * Tau / sides, b = (i + 1) * Tau / sides, inner = r - 0.45f;
                    m.Quad(Polar(0f, 0f, 0f, a, r), Polar(0f, 0f, 0f, b, r), Polar(0f, 0.6f, 0f, b, r), Polar(0f, 0.6f, 0f, a, r), Palette.Limestone, Surface.Stone);
                    m.Quad(Polar(0f, 0.6f, 0f, a, r), Polar(0f, 0.6f, 0f, b, r), Polar(0f, 0.6f, 0f, b, inner), Polar(0f, 0.6f, 0f, a, inner), Palette.Ashlar, Surface.Stone);
                    m.Quad(Polar(0f, 0.35f, 0f, b, inner), Polar(0f, 0.35f, 0f, a, inner), Polar(0f, 0.6f, 0f, a, inner), Polar(0f, 0.6f, 0f, b, inner), Palette.Ashlar, Surface.Stone);
                    m.Tri(Polar(0f, 0.45f, 0f, a, inner), Polar(0f, 0.45f, 0f, b, inner), new P3(0f, 0.45f, 0f), Palette.GlassSky, Surface.Matte);
                }
            }
            m.Prism(0f, 0f, 0f, r * 0.14f, r * 0.11f, h * 0.7f, 6, Palette.Limestone, Surface.Stone, false);
            m.Prism(0f, h * 0.7f, 0f, r * 0.12f, r * 0.4f, h * 0.14f, lod == 0 ? 10 : 6, Palette.Limestone, Surface.Stone);
            // The jet and the falling water, as solid toy water.
            m.Prism(0f, h * 0.84f, 0f, r * 0.07f, 0f, h * 0.85f, 6, Palette.Cream, Surface.Plastic);
            if (lod > 0) return;
            for (int i = 0; i < 6; i++)
            {
                var from = Polar(0f, h * 1.25f, 0f, i * Tau / 6, r * 0.08f);
                var mid = Polar(0f, h * 1.2f, 0f, i * Tau / 6, r * 0.34f);
                var end = Polar(0f, 0.5f, 0f, i * Tau / 6, r * 0.52f);
                Beam(m, from, mid, 0.07f, Palette.GlassSky, Surface.Plastic);
                Beam(m, mid, end, 0.07f, Palette.GlassSky, Surface.Plastic);
            }
        }

        static void CafeHouse(MeshData m, int lod)
        {
            const float w = 12f, d = 8f, h = 3.6f;
            m.Box(-1.8f, 0f, 0f, w, h, d, Palette.Cream, Surface.PaintArch, false);
            m.Hip(-1.8f, h, 0f, w + 1.2f, d + 1.2f, 2.3f, Palette.CopperPatina);
            // The toilets in a flat-roofed wing.
            m.Box(6.2f, 0f, 0.8f, 4f, 3f, 6f, Palette.Butter, Surface.PaintArch);
            if (lod < 2) m.Box(6.2f, 3f, 0.8f, 4.3f, 0.2f, 6.3f, Palette.DarkStone, Surface.Concrete);
            if (lod >= 2) return;
            var front = MeshData.Wall(0, -1.8f, 0f, w, d);
            for (int i = 0; i < 4; i++)
            {
                float u = 0.6f + i * 2.8f;
                if (i == 1) m.Panel(front, u + 0.5f, 0f, u + 1.7f, 2.4f, Palette.DarkTimber, Surface.Wood);
                else m.Panel(front, u, 0.8f, u + 2.2f, 2.6f, Palette.GlassDeep, Surface.Lamp);
            }
            // A striped awning over the terrace side.
            for (int i = 0; i < 12; i++) m.Ledge(front, i, 2.75f, i + 1f, 2.9f, 1.3f, i % 2 == 0 ? Palette.BrickRed : Palette.Cream, Surface.Fabric);
            if (lod > 0) return;
            m.Windows(MeshData.Wall(2, -1.8f, 0f, w, d), 0.6f, 1, 2.6f, 2.6f, 0.6f, 0.65f, Palette.GlassDeep);
            m.Windows(MeshData.Wall(3, -1.8f, 0f, w, d), 0.6f, 1, 2.6f, 2.6f, 0.6f, 0.65f, Palette.GlassDeep);
            m.Box(-4f, h + 0.6f, 1.2f, 0.7f, 2f, 0.7f, Palette.BrickRed, Surface.Brick);
            var fascia = StrokeFont.FaceToward(new P3(-1.8f, 0f, -d * 0.5f), new P3(0f, 0f, -1f));
            StrokeFont.DrawCentred(m, "KAVÁRNA", fascia, 0f, 3.05f, 0.34f, 5f, Palette.DarkTimber, 0.06f);
            var wing = MeshData.Wall(0, 6.2f, 0.8f, 4f, 6f);
            m.Panel(wing, 0.5f, 0f, 1.4f, 2.1f, Palette.DustyBlue, Surface.Wood);
            m.Panel(wing, 2.6f, 0f, 3.5f, 2.1f, Palette.Terracotta, Surface.Wood);
            var sign = StrokeFont.FaceToward(new P3(6.2f, 0f, -2.2f), new P3(0f, 0f, -1f));
            StrokeFont.DrawCentred(m, "WC", sign, 0f, 2.35f, 0.34f, 2f, Palette.DarkTimber, 0.03f);
        }

        static void Arch(MeshData m, float w, float d, float h)
        {
            float r = w * 0.5f;
            foreach (float z in new[] { -d * 0.5f, d * 0.5f })
            {
                P3 previous = new P3(-r, 0f, z);
                for (int i = 0; i <= 6; i++)
                {
                    float a = (float)Math.PI * (1f - i / 6f);
                    var next = new P3((float)Math.Cos(a) * r, h - r + (float)Math.Sin(a) * r, z);
                    Beam(m, previous, next, 0.14f, Palette.Cream, Surface.Wood);
                    previous = next;
                }
                Beam(m, previous, new P3(r, 0f, z), 0.14f, Palette.Cream, Surface.Wood);
            }
            for (int i = 0; i <= 6; i++)
            {
                float a = (float)Math.PI * i / 6f;
                Blob(m, (float)Math.Cos(a) * r, h - r + (float)Math.Sin(a) * r, (i % 3 - 1) * d * 0.3f, 0.34f, 0.3f, 0.26f, 5,
                    i % 2 == 0 ? Palette.BrickRed : Palette.HedgeGreen, Surface.Vegetation);
            }
        }

        static void Label(MeshData m, int lod)
        {
            if (lod > 0) return;
            m.Box(0f, 0f, 0f, 0.06f, 0.55f, 0.06f, Palette.DarkTimber, Surface.Wood, false);
            m.Box(0f, 0.55f, 0f, 0.7f, 0.3f, 0.05f, Palette.Cream, Surface.Plastic);
            var face = StrokeFont.FaceToward(new P3(0f, 0f, -0.026f), new P3(0f, 0f, -1f));
            m.Panel(face, -0.26f, 0.71f, 0.26f, 0.76f, Palette.ForestDark, Surface.Plastic, 0.008f);
            m.Panel(face, -0.2f, 0.61f, 0.2f, 0.65f, Palette.DarkStone, Surface.Plastic, 0.008f);
        }

        // ------------------------------------------------------------ water

        static void FootBridge(MeshData m, float w, float length, float rise, int lod)
        {
            int n = lod == 0 ? 14 : lod == 1 ? 8 : 4;
            float x = w * 0.5f;
            float Y(float t) => 0.05f + rise * 4f * t * (1f - t);
            for (int i = 0; i < n; i++)
            {
                float t0 = (float)i / n, t1 = (float)(i + 1) / n;
                float z0 = -length * 0.5f + length * t0, z1 = -length * 0.5f + length * t1, y0 = Y(t0), y1 = Y(t1), thick = 0.3f;
                m.Quad(new P3(-x, y0, z0), new P3(-x, y1, z1), new P3(x, y1, z1), new P3(x, y0, z0), Palette.Ochre, Surface.Wood);
                m.Quad(new P3(-x, y0 - thick, z0), new P3(x, y0 - thick, z0), new P3(x, y1 - thick, z1), new P3(-x, y1 - thick, z1), Palette.DarkTimber, Surface.Wood);
                m.Quad(new P3(-x, y1 - thick, z1), new P3(-x, y1, z1), new P3(-x, y0, z0), new P3(-x, y0 - thick, z0), Palette.BrickRed, Surface.PaintArch);
                m.Quad(new P3(x, y0 - thick, z0), new P3(x, y0, z0), new P3(x, y1, z1), new P3(x, y1 - thick, z1), Palette.BrickRed, Surface.PaintArch);
                foreach (float side in new[] { -x + 0.08f, x - 0.08f })
                {
                    Beam(m, new P3(side, y0 + 1f, z0), new P3(side, y1 + 1f, z1), 0.12f, Palette.BrickRed, Surface.PaintArch);
                    if (lod < 2) Beam(m, new P3(side, y0, z0), new P3(side, y0 + 1f, z0), 0.1f, Palette.BrickRed, Surface.PaintArch);
                    if (lod == 0) Beam(m, new P3(side, y0 + 0.5f, z0), new P3(side, y1 + 0.5f, z1), 0.06f, Palette.Cream, Surface.PaintArch);
                }
            }
        }

        static void RowBoat(MeshData m, float w, float d, int color, int lod)
        {
            float x = w * 0.5f, z = d * 0.5f, y0 = -0.09f, y1 = 0.3f;
            // Six-sided hull seen from outside, with a floor set just above the water.
            var rim = new[] { new P3(0f, y1, -z), new P3(-x, y1, -z * 0.35f), new P3(-x * 0.85f, y1, z), new P3(x * 0.85f, y1, z), new P3(x, y1, -z * 0.35f) };
            var keel = new P3[rim.Length];
            for (int i = 0; i < rim.Length; i++) keel[i] = new P3(rim[i].X * 0.66f, y0, rim[i].Z * 0.82f);
            for (int i = 0; i < rim.Length; i++)
            {
                int j = (i + 1) % rim.Length;
                m.Quad(keel[i], rim[i], rim[j], keel[j], color, Surface.Wood);      // outside
                m.Quad(keel[j], rim[j], rim[i], keel[i], Palette.Ochre, Surface.Wood);   // inside
            }
            for (int i = 1; i + 1 < rim.Length; i++)
                m.Tri(Low(keel[0]), Low(keel[i]), Low(keel[i + 1]), Palette.DarkTimber, Surface.Wood);
            P3 Low(P3 p) => new P3(p.X, y0 + 0.07f, p.Z);
            if (lod > 0) return;
            foreach (float s in new[] { -0.1f, 0.55f }) m.Box(0f, 0.15f, s * z, w * 0.82f, 0.06f, 0.3f, Palette.Cream, Surface.Wood);
        }

        static void Pier(MeshData m, float w, float d, int lod)
        {
            // Runs out from the bank at -z over the water.
            m.Box(0f, 0.05f, 0f, w, 0.14f, d, Palette.Ochre, Surface.Wood);
            if (lod > 0) return;
            for (float z = -d * 0.5f + 1f; z <= d * 0.5f; z += 2f)
                foreach (float x in new[] { -w * 0.5f, w * 0.5f })
                    m.Box(x, -0.09f, z - 0.15f, 0.2f, 0.62f, 0.2f, Palette.DarkTimber, Surface.Wood);
        }

        static void Lookout(MeshData m, float w, float d, int lod)
        {
            m.Box(0f, 0f, 0f, w, 0.45f, d, Palette.Ochre, Surface.Wood);
            float x = w * 0.5f - 0.15f, z = d * 0.5f - 0.15f;
            for (float u = -x; u <= x + 0.01f; u += lod == 0 ? x / 3f : x) m.Box(u, 0.45f, -z, 0.12f, 1f, 0.12f, Palette.DarkTimber, Surface.Wood);
            Beam(m, new P3(-x, 1.45f, -z), new P3(x, 1.45f, -z), 0.14f, Palette.DarkTimber, Surface.Wood);
            foreach (float s in new[] { -x, x })
            {
                m.Box(s, 0.45f, z, 0.12f, 1f, 0.12f, Palette.DarkTimber, Surface.Wood);
                Beam(m, new P3(s, 1.45f, -z), new P3(s, 1.45f, z), 0.14f, Palette.DarkTimber, Surface.Wood);
            }
        }

        static void Duck(MeshData m, P2 at, ref CityRandom random)
        {
            bool white = random.Chance(0.3);
            m.SetFrame(at, random.Range(0, 360), 0.035);
            Blob(m, 0f, 0.12f, 0f, 0.26f, 0.16f, 0.12f, 5, white ? Palette.Cream : Palette.BrickBrown, Surface.Matte);
            m.Box(0f, 0.2f, 0.22f, 0.17f, 0.2f, 0.17f, white ? Palette.Cream : Palette.ForestDark, Surface.Matte);
            m.Box(0f, 0.27f, 0.37f, 0.08f, 0.05f, 0.13f, Palette.Ochre, Surface.Plastic);
            m.ResetFrame();
        }

        static void LilyPad(MeshData m, P2 at, ref CityRandom random)
        {
            float r = (float)random.Range(0.35, 0.65);
            m.SetFrame(at, random.Range(0, 360), 0.05);
            for (int i = 0; i < 6; i++)   // one wedge is left out, as in a real pad
                m.Tri(Polar(0f, 0f, 0f, i * Tau / 7, r), Polar(0f, 0f, 0f, (i + 1) * Tau / 7, r), new P3(0f, 0f, 0f), Palette.HedgeGreen, Surface.Vegetation);
            if (random.Chance(0.3)) m.Prism(0f, 0f, 0f, 0.05f, 0.17f, 0.16f, 5, random.Chance(0.5) ? Palette.Peach : Palette.Cream, Surface.Vegetation);
            m.ResetFrame();
        }

        // ------------------------------------------------------------ play and picnic

        static void PlayEquipment(MeshData m, int lod)
        {
            if (lod >= 2) return;
            // Climbing tower with a roof and a slide.
            foreach (var (x, z) in new[] { (-9f, 2f), (-6f, 2f), (-9f, 5f), (-6f, 5f) })
                m.Box(x, 0f, z, 0.22f, 3.6f, 0.22f, Palette.DustyBlue, Surface.PaintArch, false);
            m.Box(-7.5f, 1.6f, 3.5f, 3.4f, 0.22f, 3.4f, Palette.Ochre, Surface.Wood);
            m.Gable(-7.5f, 3.6f, 3.5f, 3.8f, 3.8f, 1.2f, true, Palette.BrickRed, Palette.Butter);
            m.Quad(new P3(-8.2f, 0.25f, -2.2f), new P3(-8.2f, 1.8f, 1.8f), new P3(-6.8f, 1.8f, 1.8f), new P3(-6.8f, 0.25f, -2.2f), Palette.Butter, Surface.Plastic);
            foreach (float x in new[] { -8.25f, -6.75f }) Beam(m, new P3(x, 0.45f, -2.2f), new P3(x, 2.1f, 1.8f), 0.14f, Palette.BrickRed, Surface.Plastic);
            // Swings.
            foreach (float x in new[] { 2.5f, 10f })
            {
                Beam(m, new P3(x, 0f, 2.4f), new P3(x, 2.9f, 4f), 0.18f, Palette.BrickRed, Surface.Metal);
                Beam(m, new P3(x, 0f, 5.6f), new P3(x, 2.9f, 4f), 0.18f, Palette.BrickRed, Surface.Metal);
            }
            Beam(m, new P3(2.5f, 2.9f, 4f), new P3(10f, 2.9f, 4f), 0.18f, Palette.BrickRed, Surface.Metal);
            foreach (float x in new[] { 4.4f, 6.25f, 8.1f })
            {
                m.Box(x, 0.55f, 4f, 0.65f, 0.08f, 0.32f, Palette.Charcoal, Surface.Rubber);
                if (lod > 0) continue;
                foreach (float s in new[] { -0.28f, 0.28f }) Beam(m, new P3(x + s, 0.63f, 4f), new P3(x + s, 2.85f, 4f), 0.035f, Palette.Steel, Surface.Metal);
            }
            // Sand pit.
            m.Box(5f, 0.02f, -5.5f, 6f, 0.14f, 5f, Palette.Butter, Surface.Matte);
            foreach (float x in new[] { 1.85f, 8.15f }) m.Box(x, 0f, -5.5f, 0.3f, 0.36f, 5.6f, Palette.Ochre, Surface.Wood);
            foreach (float z in new[] { -8.15f, -2.85f }) m.Box(5f, 0f, z, 6f, 0.36f, 0.3f, Palette.Ochre, Surface.Wood);
            if (lod > 0) return;
            m.Box(4f, 0.16f, -5f, 0.7f, 0.45f, 0.7f, Palette.Ochre, Surface.Matte);
            m.Prism(6.4f, 0.16f, -6.3f, 0.25f, 0.32f, 0.35f, 6, Palette.BrickRed, Surface.Plastic);
            // Seesaw.
            m.Prism(-4f, 0f, -6f, 0.45f, 0.1f, 0.55f, 5, Palette.Charcoal, Surface.Metal);
            Beam(m, new P3(-6.6f, 0.2f, -6f), new P3(-1.4f, 0.95f, -6f), 0.24f, Palette.Ochre, Surface.Wood);
            // Spring riders.
            foreach (var (x, c) in new[] { (-1.5f, Palette.Terracotta), (1.2f, Palette.Sage) })
            {
                m.Prism(x, 0f, -0.6f, 0.12f, 0.12f, 0.5f, 5, Palette.Steel, Surface.Metal, false);
                Blob(m, x, 0.75f, -0.6f, 0.45f, 0.35f, 0.3f, 6, c, Surface.Plastic);
                Blob(m, x, 1.15f, -0.9f, 0.2f, 0.25f, 0.2f, 5, c, Surface.Plastic);
            }
            // Hoop dome to climb on.
            for (int i = 0; i < 6; i++)
            {
                float a = i * Tau / 6;
                var foot = Polar(10.5f, 0f, -4.5f, a, 2f);
                var knee = Polar(10.5f, 1.35f, -4.5f, a, 1.35f);
                Beam(m, foot, knee, 0.09f, Palette.DustyBlue, Surface.Metal);
                Beam(m, knee, new P3(10.5f, 2f, -4.5f), 0.09f, Palette.DustyBlue, Surface.Metal);
                Beam(m, knee, Polar(10.5f, 1.35f, -4.5f, a + Tau / 6, 1.35f), 0.07f, Palette.DustyBlue, Surface.Metal);
            }
        }

        static void PicnicTable(MeshData m, int style, ref CityRandom random)
        {
            if (style == 1)
            {
                // A café table under a parasol.
                m.Prism(0f, 0f, 0f, 0.06f, 0.06f, 2.3f, 5, Palette.Steel, Surface.Metal, false);
                m.Prism(0f, 0.72f, 0f, 0.6f, 0.6f, 0.07f, 8, Palette.Cream, Surface.Plastic);
                int cloth = random.Chance(0.5) ? Palette.BrickRed : Palette.Sage;
                m.Prism(0f, 2.1f, 0f, 1.45f, 0f, 0.6f, 8, cloth, Surface.Fabric);
                for (int i = 0; i < 8; i++)
                    m.Tri(Polar(0f, 2.1f, 0f, (i + 1.5f) * Tau / 8, 1.45f), Polar(0f, 2.1f, 0f, (i + 0.5f) * Tau / 8, 1.45f), new P3(0f, 2.55f, 0f), Palette.Cream, Surface.Fabric);
                foreach (float x in new[] { -0.95f, 0.95f })
                {
                    m.Box(x, 0.45f, 0f, 0.42f, 0.07f, 0.42f, Palette.DarkTimber, Surface.Wood);
                    m.Box(x, 0f, 0f, 0.07f, 0.45f, 0.07f, Palette.Charcoal, Surface.Metal, false);
                    m.Box(x * 1.2f, 0.52f, 0f, 0.06f, 0.45f, 0.4f, Palette.DarkTimber, Surface.Wood);
                }
                return;
            }
            m.Box(0f, 0.72f, 0f, 1.9f, 0.08f, 0.85f, Palette.Ochre, Surface.Wood);
            foreach (float z in new[] { -0.75f, 0.75f }) m.Box(0f, 0.42f, z, 1.9f, 0.07f, 0.28f, Palette.Ochre, Surface.Wood);
            foreach (float x in new[] { -0.7f, 0.7f })
            {
                m.Box(x, 0f, 0f, 0.1f, 0.72f, 0.1f, Palette.DarkTimber, Surface.Wood, false);
                Beam(m, new P3(x, 0.38f, -0.85f), new P3(x, 0.38f, 0.85f), 0.09f, Palette.DarkTimber, Surface.Wood);
            }
        }

        // ------------------------------------------------------------ sport

        static void GoalFrame(MeshData m, float w, float d, float h, int lod)
        {
            float x = w * 0.5f;
            foreach (float s in new[] { -x, x })
            {
                Beam(m, new P3(s, 0f, 0f), new P3(s, h, 0f), 0.13f, Palette.Cream, Surface.PaintArch);
                Beam(m, new P3(s, h, 0f), new P3(s, 0f, d), 0.08f, Palette.Cream, Surface.PaintArch);
            }
            Beam(m, new P3(-x, h, 0f), new P3(x, h, 0f), 0.13f, Palette.Cream, Surface.PaintArch);
            if (lod > 0) return;
            Beam(m, new P3(-x, 0.05f, d), new P3(x, 0.05f, d), 0.08f, Palette.Cream, Surface.PaintArch);
            for (float u = -x + 0.6f; u < x; u += 0.6f) Beam(m, new P3(u, h, 0f), new P3(u, 0f, d), 0.025f, Palette.Ashlar, Surface.Fabric);
            for (int i = 1; i < 4; i++)
            {
                float t = i / 4f;
                Beam(m, new P3(-x, h * (1 - t), d * t), new P3(x, h * (1 - t), d * t), 0.025f, Palette.Ashlar, Surface.Fabric);
            }
        }

        static void CourtNet(MeshData m, float w, float h, int lod)
        {
            float x = w * 0.5f;
            foreach (float s in new[] { -x, x }) Beam(m, new P3(s, 0f, 0f), new P3(s, h + 0.1f, 0f), 0.1f, Palette.Charcoal, Surface.Metal);
            Beam(m, new P3(-x, h, 0f), new P3(x, h, 0f), 0.07f, Palette.Cream, Surface.Fabric);
            if (lod > 0) return;
            float low = h > 1.5f ? h - 1f : 0.1f;
            Beam(m, new P3(-x, low, 0f), new P3(x, low, 0f), 0.03f, Palette.Charcoal, Surface.Fabric);
            for (float u = -x + 0.4f; u < x; u += 0.4f) Beam(m, new P3(u, low, 0f), new P3(u, h, 0f), 0.02f, Palette.Charcoal, Surface.Fabric);
        }

        static void BasketHoop(MeshData m)
        {
            // The post stands at the back; the ring reaches over the court toward +z.
            Beam(m, new P3(0f, 0f, -0.6f), new P3(0f, 3.1f, -0.6f), 0.16f, Palette.Charcoal, Surface.Metal);
            Beam(m, new P3(0f, 3.1f, -0.6f), new P3(0f, 3.3f, 0f), 0.12f, Palette.Charcoal, Surface.Metal);
            m.Box(0f, 2.95f, 0.02f, 1.8f, 1.05f, 0.06f, Palette.Cream, Surface.Plastic);
            var previous = new P3(0f, 3.05f, 0.05f);
            for (int i = 1; i <= 8; i++)
            {
                var next = Polar(0f, 3.05f, 0.28f, (float)Math.PI + i * Tau / 8, 0.23f);
                Beam(m, previous, next, 0.04f, Palette.Terracotta, Surface.Metal);
                previous = next;
            }
        }

        static void Stand(MeshData m, float w, float d, int color, int lod)
        {
            int rows = lod == 0 ? 6 : lod == 1 ? 3 : 1;
            float depth = d * 0.82f / rows, rise = 2.7f / rows;
            for (int i = 0; i < rows; i++)
            {
                float z = -d * 0.5f + depth * (i + 0.5f), top = rise * (i + 1);
                m.Box(0f, 0f, z, w, top, depth, Palette.TowerConcrete, Surface.Concrete);
                if (lod < 2) m.Box(0f, top, z + depth * 0.18f, w - 1.2f, 0.16f, depth * 0.5f, color, Surface.Plastic);
            }
            m.Box(0f, 0f, d * 0.5f - 0.15f, w, 4.2f, 0.3f, color, Surface.PaintArch);
            // A flat roof over the upper rows.
            m.Box(0f, 4.9f, d * 0.18f, w + 0.6f, 0.22f, d * 0.72f, Palette.Steel, Surface.Metal);
            if (lod >= 2) return;
            m.Quad(new P3(-w * 0.5f - 0.3f, 4.9f, -d * 0.18f), new P3(w * 0.5f + 0.3f, 4.9f, -d * 0.18f),
                   new P3(w * 0.5f + 0.3f, 4.9f, d * 0.54f), new P3(-w * 0.5f - 0.3f, 4.9f, d * 0.54f), Palette.Ashlar, Surface.Metal);
            for (int i = 0; i <= 4; i++)
                m.Box(-w * 0.5f + 0.2f + i * (w - 0.4f) / 4f, 0f, d * 0.5f - 0.4f, 0.18f, 4.9f, 0.18f, Palette.Charcoal, Surface.Metal, false);
        }

        static void Pylon(MeshData m, float h, int lod)
        {
            if (lod >= 2) m.Box(0f, 0f, 0f, 0.5f, h, 0.5f, Palette.Steel, Surface.Metal, false);
            else m.Prism(0f, 0f, 0f, 0.32f, 0.16f, h, lod == 0 ? 7 : 4, Palette.Steel, Surface.Metal, false);
            m.Box(0f, h - 0.2f, 0f, 2.6f, 1.2f, 0.45f, Palette.Charcoal, Surface.Metal);
            var face = MeshData.Wall(0, 0f, 0f, 2.6f, 0.45f, h - 0.2f);
            if (lod == 0)
                for (int i = 0; i < 4; i++)
                    for (int k = 0; k < 2; k++)
                        m.Panel(face, 0.16f + i * 0.6f, 0.12f + k * 0.52f, 0.62f + i * 0.6f, 0.56f + k * 0.52f, Palette.WarmGlow, Surface.Lamp);
            else m.Panel(face, 0.15f, 0.12f, 2.45f, 1.08f, Palette.WarmGlow, Surface.Lamp);
        }

        static void Club(MeshData m, float w, float d, int lod)
        {
            m.Box(0f, 0f, 0f, w, 4f, d, Palette.Cream, Surface.PaintArch, false);
            m.Gable(0f, 4f, 0f, w + 0.8f, d + 0.8f, 2.6f, true, Palette.ClayRoof, Palette.Cream);
            if (lod >= 2) return;
            var front = MeshData.Wall(0, 0f, 0f, w, d);
            m.Panel(front, 0f, 0f, w, 0.7f, Palette.BrickRed, Surface.Brick, 0.02f);
            m.Panel(front, w * 0.5f - 1.3f, 0f, w * 0.5f + 1.3f, 2.6f, Palette.DarkTimber, Surface.Wood);
            foreach (float u in new[] { 1.4f, 5.4f, w - 8.4f, w - 4.4f }) m.Panel(front, u, 1.1f, u + 3f, 2.8f, Palette.GlassDeep, Surface.Lamp);
            if (lod > 0) return;
            m.Windows(MeshData.Wall(2, 0f, 0f, w, d), 0.9f, 1, 2.8f, 3f, 0.55f, 0.6f, Palette.GlassDeep);
            var sign = StrokeFont.FaceToward(new P3(0f, 0f, -d * 0.5f), new P3(0f, 0f, -1f));
            StrokeFont.DrawCentred(m, "SK SPORTOVNÍ PARK", sign, 0f, 3.1f, 0.5f, 12f, Palette.DarkTimber, 0.05f);
            // Flags beside the door.
            foreach (var (x, c) in new[] { (-9f, Palette.BrickRed), (9f, Palette.DustyBlue) })
            {
                m.Box(x, 0f, -d * 0.5f - 1.5f, 0.12f, 6.5f, 0.12f, Palette.Steel, Surface.Metal);
                m.Box(x + 0.75f, 5.4f, -d * 0.5f - 1.5f, 1.4f, 0.9f, 0.05f, c, Surface.Fabric);
            }
        }
    }
}
