using System;

namespace TerribleTransit.CityGen
{
    public static partial class Signage
    {
        const float Layer = 0.012f;
        const float WayfinderPitch = 0.23f, WayfinderCap = 0.11f;
        /// <summary>Route board: each column's margin beside its rail and before the next column.</summary>
        const float BoardInset = 0.07f;

        /// <summary>
        /// Appends one sign to the mesh. lod 0 is everything; lod 1 keeps posts, plates and their colours without
        /// lettering or pictograms, and draws nothing for small signs (street names, timetables, small fascias).
        /// </summary>
        public static void Build(MeshData m, SignSpec s, int lod)
        {
            bool near = lod == 0;
            if (lod > 1) return;
            if (!near && (s.Kind == SignKind.StreetName || s.Kind == SignKind.Timetable || (s.Kind == SignKind.ShopFront && s.Width < 3f))) return;
            m.SetFrame(s.At, s.Yaw, s.BaseY);
            var t = TypeOf(s.Kind);
            float mid = s.Bottom + s.Height * 0.5f, r = s.Width * 0.5f, h = s.Height * 0.5f;
            var front = Side(0f, 0f, false);
            var back = Side(0f, 0f, true);

            switch (s.Kind)
            {
                case SignKind.SpeedLimit:
                    Post(m, 0f, mid);
                    Disc(m, front, 0f, mid, r, 12, t.Accent, Layer);
                    Disc(m, front, 0f, mid, r * 0.76f, 12, s.Background, Layer * 2);
                    Disc(m, back, 0f, mid, r, 12, Palette.Steel, Layer);
                    if (near) StrokeFont.DrawCentred(m, s.Value.ToString(System.Globalization.CultureInfo.InvariantCulture), front, 0f, mid, r * 0.72f, r * 1.15f, s.Ink, Layer * 3);
                    break;
                case SignKind.PriorityRoad:
                    Post(m, 0f, mid);
                    Diamond(m, front, mid, r, s.Background, Layer);
                    Diamond(m, front, mid, r * 0.68f, t.Accent, Layer * 2);
                    Diamond(m, back, mid, r, Palette.Steel, Layer);
                    break;
                case SignKind.Stop:
                    Post(m, 0f, mid);
                    Disc(m, front, 0f, mid, r * 1.06f, 8, t.Accent, Layer);
                    Disc(m, front, 0f, mid, r * 0.96f, 8, s.Background, Layer * 2);
                    Disc(m, back, 0f, mid, r * 1.06f, 8, Palette.Steel, Layer);
                    if (near) StrokeFont.DrawCentred(m, "STOP", front, 0f, mid, r * 0.62f, r * 1.6f, s.Ink, Layer * 3);
                    break;
                case SignKind.GiveWay:
                case SignKind.Warning:
                {
                    Post(m, 0f, s.Bottom + h);
                    bool down = s.Kind == SignKind.GiveWay;
                    Triangle(m, front, mid, r, h, down, t.Accent, Layer, 1f);
                    Triangle(m, front, mid, r, h, down, s.Background, Layer * 2, 0.68f);
                    Triangle(m, back, mid, r, h, down, Palette.Steel, Layer, 1f);
                    if (near && !down) Pictogram(m, front, s, mid - s.Height * 0.13f, s.Height * 0.4f);
                    if (near && !down && s.Text != null)
                    {
                        m.Panel(front, -0.3f, s.Bottom - 0.27f, 0.3f, s.Bottom - 0.03f, s.Background, Surface.Plastic, Layer);
                        StrokeFont.DrawCentred(m, s.Text, front, 0f, s.Bottom - 0.15f, 0.13f, 0.52f, s.Ink, Layer * 2);
                    }
                    break;
                }
                case SignKind.NoEntry:
                    Post(m, 0f, mid);
                    Disc(m, front, 0f, mid, r, 12, s.Background, Layer);
                    Disc(m, back, 0f, mid, r, 12, Palette.Steel, Layer);
                    m.Panel(front, -r * 0.62f, mid - r * 0.17f, r * 0.62f, mid + r * 0.17f, s.Ink, Surface.Plastic, Layer * 2);
                    break;
                case SignKind.OneWay:
                case SignKind.Parking:
                case SignKind.PedestrianCrossing:
                    Post(m, 0f, mid);
                    m.Panel(front, -r, s.Bottom, r, s.Bottom + s.Height, s.Background, Surface.Plastic, Layer);
                    m.Panel(back, -r, s.Bottom, r, s.Bottom + s.Height, Palette.Steel, Surface.Plastic, Layer);
                    if (!near) break;
                    if (s.Kind == SignKind.Parking) StrokeFont.DrawCentred(m, "P", front, 0f, mid, s.Height * 0.66f, s.Width, s.Ink, Layer * 2);
                    else if (s.Kind == SignKind.OneWay) ArrowUp(m, front, 0f, mid, r * 0.72f, s.Ink, Layer * 2);
                    else
                    {
                        Triangle(m, front, mid, r * 0.86f, h * 0.8f, false, t.Accent, Layer * 2, 1f);
                        Walker(m, front, 0f, mid - h * 0.5f, s.Height * 0.55f, s.Ink, Layer * 3);
                        for (int i = -1; i <= 1; i++)
                            m.Panel(front, i * r * 0.3f - r * 0.09f, mid - h * 0.66f, i * r * 0.3f + r * 0.09f, mid - h * 0.56f, s.Ink, Surface.Plastic, Layer * 3);
                    }
                    break;
                case SignKind.Direction: Direction(m, s, near); break;
                case SignKind.Roadworks: Barrier(m, s, near); break;
                case SignKind.StreetName:
                {
                    if ((s.Value & 1) != 0) Post(m, (s.Value & 2) != 0 ? r + 0.04f : -r - 0.04f, s.Bottom + s.Height * 2f, 0f);
                    foreach (var f in new[] { Side(0f, -0.045f, false), Side(0f, 0.045f, true) })
                    {
                        m.Panel(f, -r, s.Bottom, r, s.Bottom + s.Height, s.Background, Surface.Plastic, 0f);
                        StrokeFont.DrawCentred(m, s.Text, f, 0f, s.Bottom + s.Height * 0.46f, s.Height * 0.5f, s.Width - 0.1f, s.Ink, Layer);
                    }
                    break;
                }
                case SignKind.Wayfinder: Wayfinder(m, s, near); break;
                case SignKind.ShopFront when s.Business != null:
                    Fascia(m, s, near);
                    if (s.Parts == null) break;
                    for (int i = 0; i < s.Parts.Count; i++)
                    {
                        var p = s.Parts[i];
                        if (near) { DrawPart(m, s, p, i); m.SetFrame(s.At, s.Yaw, s.BaseY); }
                        else if (p.Kind == ShopPartKind.Awning)
                        {
                            // Far off an awning is one sloping sheet.
                            var f = Side(p.U, p.Z, false);
                            float r2 = p.W * 0.5f;
                            P3 a = f.At(-r2, p.V, 0.02f), b = f.At(r2, p.V, 0.02f), c = f.At(r2, p.V - p.H, AwningDepth), d = f.At(-r2, p.V - p.H, AwningDepth);
                            m.Quad(d, a, b, c, s.Business.Accent, Surface.Fabric);
                        }
                    }
                    break;
                case SignKind.ShopFront:
                    m.Panel(front, -r, s.Bottom, r, s.Bottom + s.Height, s.Background, Surface.PaintArch, 0.02f);
                    if (near) StrokeFont.DrawCentred(m, s.Text, front, 0f, s.Bottom + s.Height * 0.44f, s.Height / TallOverCap, s.Width - 0.08f, s.Ink, 0.034f);
                    break;
                case SignKind.StopFlag: Flag(m, s, near); break;
                case SignKind.Timetable: Timetable(m, s); break;
                case SignKind.RouteBoard: RouteBoard(m, s, near); break;
                case SignKind.AdPanel: AdPanel(m, s, near); break;
            }
            m.ResetFrame();
        }

        // ------------------------------------------------------------ kinds

        static void Direction(MeshData m, SignSpec s, bool near)
        {
            float r = s.Width * 0.5f, top = s.Bottom + s.Height;
            var front = Side(0f, 0f, false);
            var back = Side(0f, 0f, true);
            // One post at the kerb end; the panel cantilevers clear over the pavement.
            Post(m, -r + 0.15f, top, 0.07f, 0.12f);
            m.Panel(front, -r, s.Bottom, r, top, s.Ink, Surface.Plastic, Layer);
            m.Panel(front, -r + 0.03f, s.Bottom + 0.03f, r - 0.03f, top - 0.03f, s.Background, Surface.Plastic, Layer * 2);
            m.Panel(back, -r, s.Bottom, r, top, Palette.Steel, Surface.Plastic, Layer);
            if (!near || s.Text == null) return;
            var lines = CityText.Show(s.Text).Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                float v = top - 0.06f - 0.34f * i - 0.18f;
                float cap = StrokeFont.Fit(lines[i], 0.19f, s.Width - 0.2f);
                // A left or straight arrow leads the line; a right arrow ends it.
                if (lines[i].Length > 2 && lines[i][0] == '→')
                {
                    var name = lines[i].Substring(2) + " →";
                    StrokeFont.Draw(m, name, front, r - 0.1f - StrokeFont.Width(name, cap), v - cap * 0.5f, cap, s.Ink, Layer * 3);
                }
                else StrokeFont.Draw(m, lines[i], front, -r + 0.1f, v - cap * 0.5f, cap, s.Ink, Layer * 3);
            }
        }

        /// <summary>Stacked finger blades on one post: brown-black for monuments, green for parks.</summary>
        static void Wayfinder(MeshData m, SignSpec s, bool near)
        {
            float r = s.Width * 0.5f, top = s.Bottom + s.Height;
            Post(m, 0f, top + 0.05f, 0.05f);
            var front = Side(0f, -0.03f, false);
            if (!near || s.Text == null)
            {
                BusinessArt.Solid(m, -r, s.Bottom, -0.03f, r, top, 0.01f, Palette.DarkTimber, Surface.Plastic);
                return;
            }
            var lines = CityText.Show(s.Text).Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                float high = top - i * WayfinderPitch, low = high - (WayfinderPitch - 0.03f);
                int back = (s.Value & (1 << i)) != 0 ? Palette.HedgeGreen : Palette.DarkTimber;
                BusinessArt.Solid(m, -r, low, -0.03f, r, high, 0.01f, back, Surface.Plastic);
                var line = lines[i];
                bool right = line.Length > 2 && line[0] == '→';
                if (right) line = line.Substring(2) + " →";
                float cap = StrokeFont.Fit(line, WayfinderCap, s.Width - 0.12f);
                float u = right ? r - 0.06f - StrokeFont.Width(line, cap) : -r + 0.06f;
                StrokeFont.Draw(m, line, front, u, (low + high) * 0.5f - cap * 0.55f, cap, Palette.Cream, Layer);
            }
        }

        static void Barrier(MeshData m, SignSpec s, bool near)
        {
            float r = s.Width * 0.5f;
            var front = Side(0f, -0.12f, false);
            var back = Side(0f, -0.08f, true);
            m.Box(-r + 0.1f, 0f, -0.1f, 0.1f, 0.95f, 0.36f, Palette.Charcoal, Surface.Metal);
            m.Box(r - 0.1f, 0f, -0.1f, 0.1f, 0.95f, 0.36f, Palette.Charcoal, Surface.Metal);
            foreach (var f in new[] { front, back })
            {
                m.Panel(f, -r, 0.55f, r, 0.85f, Palette.Cream, Surface.Plastic, 0f);
                if (!near) continue;
                for (int i = 0; i < 4; i++)
                {
                    float u = -r + 0.05f + i * s.Width / 4f;
                    Fan(m, f, Palette.BrickRed, Layer, u, 0.55f, u + 0.14f, 0.55f, u + 0.26f, 0.85f, u + 0.12f, 0.85f);
                }
            }
            var plate = Side(0f, 0.1f, false);
            Post(m, 0f, s.Bottom, 0.18f);
            Triangle(m, plate, s.Bottom + s.Height * 0.5f, 0.42f, s.Height * 0.5f, false, Palette.BrickRed, Layer, 1f);
            Triangle(m, plate, s.Bottom + s.Height * 0.5f, 0.42f, s.Height * 0.5f, false, s.Background, Layer * 2, 0.68f);
            Triangle(m, Side(0f, 0.1f, true), s.Bottom + s.Height * 0.5f, 0.42f, s.Height * 0.5f, false, Palette.Steel, Layer, 1f);
            if (near)
            {
                // A digger: a bent figure, a shovel and a heap.
                float v = s.Bottom + s.Height * 0.2f, k = s.Height * 0.055f;
                Line(m, plate, -2f, 0f, -1f, 2f, v, k, s.Ink); Line(m, plate, -1f, 2f, 0f, 0f, v, k, s.Ink);
                Line(m, plate, -1f, 2f, 0.6f, 3.6f, v, k, s.Ink); Line(m, plate, 1f, 4.6f, 1f, 4.6f, v, k * 1.5f, s.Ink);
                Line(m, plate, 0f, 3f, 2.4f, 0.8f, v, k * 0.7f, s.Ink);
                Fan(m, plate, s.Ink, Layer * 3, 1.6f * k * 1.6f, v, 3f * k * 1.6f, v + 1.4f * k * 1.6f, 4.2f * k * 1.6f, v);
            }
        }

        static void Line(MeshData m, in Face f, float u0, float y0, float u1, float y1, float v, float k, int color) =>
            StrokeFont.Stroke(m, f, u0 * k, v + y0 * k, u1 * k, v + y1 * k, k * 0.45f, color, Layer * 3);

        static void Pictogram(MeshData m, in Face f, SignSpec s, float v, float size)
        {
            float k = size / 8f;
            switch (s.Value)
            {
                case 1:     // children
                    Walker(m, f, -size * 0.18f, v, size * 0.95f, s.Ink, Layer * 3);
                    Walker(m, f, size * 0.22f, v, size * 0.7f, s.Ink, Layer * 3);
                    break;
                case 2:     // bend
                    StrokeFont.Stroke(m, f, -k, v, -k, v + 3 * k, k * 0.6f, s.Ink, Layer * 3);
                    StrokeFont.Stroke(m, f, -k, v + 3 * k, k, v + 5 * k, k * 0.6f, s.Ink, Layer * 3);
                    StrokeFont.Stroke(m, f, k, v + 5 * k, k, v + 7 * k, k * 0.6f, s.Ink, Layer * 3);
                    break;
                case 3:     // height limit: wedges from above and below
                    Fan(m, f, s.Ink, Layer * 3, -2 * k, v + 7 * k, 2 * k, v + 7 * k, 0f, v + 5 * k);
                    Fan(m, f, s.Ink, Layer * 3, -2 * k, v, 2 * k, v, 0f, v + 2 * k);
                    StrokeFont.Stroke(m, f, -2 * k, v + 3.5f * k, 2 * k, v + 3.5f * k, k * 0.5f, s.Ink, Layer * 3);
                    break;
                default:
                    StrokeFont.Stroke(m, f, 0f, v + 3 * k, 0f, v + 7 * k, k * 0.7f, s.Ink, Layer * 3);
                    StrokeFont.Stroke(m, f, 0f, v + 0.5f * k, 0f, v + 0.5f * k, k * 0.8f, s.Ink, Layer * 3);
                    break;
            }
        }

        static void Walker(MeshData m, in Face f, float u, float v, float height, int color, float proud)
        {
            float k = height / 8f, t = k * 0.55f;
            StrokeFont.Stroke(m, f, u + 0.3f * k, v + 7 * k, u + 0.3f * k, v + 7 * k, k * 0.85f, color, proud);
            StrokeFont.Stroke(m, f, u, v + 3 * k, u + 0.2f * k, v + 5.4f * k, t, color, proud);
            StrokeFont.Stroke(m, f, u, v + 3 * k, u - 1.3f * k, v + 0.3f * k, t, color, proud);
            StrokeFont.Stroke(m, f, u, v + 3 * k, u + 1.3f * k, v + 0.3f * k, t, color, proud);
            StrokeFont.Stroke(m, f, u - 1.3f * k, v + 3.6f * k, u + 0.2f * k, v + 5f * k, t * 0.8f, color, proud);
            StrokeFont.Stroke(m, f, u + 0.2f * k, v + 5f * k, u + 1.5f * k, v + 3.8f * k, t * 0.8f, color, proud);
        }

        static void Flag(MeshData m, SignSpec s, bool near)
        {
            float r = s.Width * 0.5f, top = s.Bottom + s.Height, post = -r + 0.06f;
            var type = TypeOf(SignKind.StopFlag);
            Post(m, post, top + 0.05f, 0f);
            var line = s.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
            foreach (var f in new[] { Side(0f, -0.045f, false), Side(0f, 0.045f, true) })
            {
                m.Panel(f, -r, s.Bottom, r, top, s.Background, Surface.Plastic, 0f);
                m.Panel(f, -r, s.Bottom, r, s.Bottom + 0.28f, s.Ink, Surface.Plastic, Layer);
                if (!near) continue;
                StrokeFont.DrawCentred(m, line, f, 0f, s.Bottom + 0.53f, 0.34f, s.Width - 0.1f, type.Accent, Layer);
                StrokeFont.DrawCentred(m, s.Text, f, 0f, s.Bottom + 0.14f, 0.13f, s.Width - 0.08f, s.Background, Layer * 2);
            }
        }

        static void Timetable(MeshData m, SignSpec s)
        {
            float r = s.Width * 0.5f, top = s.Bottom + s.Height;
            var type = TypeOf(SignKind.Timetable);
            var f = Side(0f, 0f, false);
            m.Panel(f, -r, s.Bottom, r, top, type.Accent, Surface.Plastic, Layer);
            m.Panel(f, -r + 0.025f, s.Bottom + 0.025f, r - 0.025f, top - 0.14f, s.Background, Surface.Plastic, Layer * 2);
            StrokeFont.DrawCentred(m, "ODJEZDY " + s.Value.ToString(System.Globalization.CultureInfo.InvariantCulture), f, 0f, top - 0.07f, 0.065f, s.Width - 0.06f, s.Background, Layer * 2);
            // An invented but steady timetable: the same stop always shows the same minutes.
            var random = new CityRandom(s.Value, CityStream.Detail, CityRandom.Id(s.Text ?? ""));
            int first = random.Int(1, 14), every = random.Int(3, 4) * 5;
            for (int row = 0; row < 7; row++)
            {
                int hour = 5 + row * 3;
                var line = Two(hour) + " ";
                for (int minute = (first + row) % every; minute < 60; minute += every) line += " " + Two(minute);
                StrokeFont.Draw(m, line, f, -r + 0.05f, top - 0.24f - row * 0.087f, StrokeFont.Fit(line, 0.047f, s.Width - 0.1f), s.Ink, Layer * 3);
            }
        }

        static string Two(int value) => value.ToString("00", System.Globalization.CultureInfo.InvariantCulture);

        static void RouteBoard(MeshData m, SignSpec s, bool near)
        {
            float r = s.Width * 0.5f, top = s.Bottom + s.Height;
            var type = TypeOf(SignKind.RouteBoard);
            var front = Side(0f, -0.04f, false);
            var back = Side(0f, 0.04f, true);
            Post(m, -r + 0.08f, s.Bottom, 0f);
            Post(m, r - 0.08f, s.Bottom, 0f);
            m.Panel(front, -r, s.Bottom, r, top, type.Accent, Surface.Plastic, 0f);
            m.Panel(front, -r + 0.04f, s.Bottom + 0.04f, r - 0.04f, top - 0.24f, s.Background, Surface.Plastic, Layer);
            m.Panel(back, -r, s.Bottom, r, top, type.Accent, Surface.Plastic, 0f);
            if (!near || s.Text == null) return;

            // The road side carries the stop's name, large.
            StrokeFont.DrawCentred(m, s.Text2, back, 0f, s.Bottom + s.Height * 0.62f, 0.24f, s.Width - 0.14f, s.Background, Layer);
            var lines = CityText.Show(s.Text).Split('\n');
            StrokeFont.DrawCentred(m, lines[0], back, 0f, s.Bottom + s.Height * 0.26f, 0.17f, s.Width - 0.14f, Palette.Butter, Layer);
            StrokeFont.DrawCentred(m, lines[0], front, 0f, top - 0.12f, 0.11f, s.Width - 0.1f, s.Background, Layer);

            // The line as a ladder of stops, this one marked.
            int stops = lines.Length - 1;
            if (stops <= 0) return;
            // two columns, so the names are large enough to read; every name keeps inside its own column, and all are
            // set at the size the longest one allows
            int rows = (stops + 1) / 2;
            float from = top - 0.34f, step = Math.Min(0.15f, (s.Height - 0.42f) / rows);
            float columnWidth = r - 0.04f, first = -r + 0.04f + BoardInset;
            float cap = Math.Min(0.09f, step * 0.66f);
            for (int i = 0; i < stops; i++) cap = StrokeFont.Fit(lines[i + 1], cap, columnWidth - BoardInset * 3f);
            for (int column = 0; column < 2; column++)
            {
                int count = column == 0 ? rows : stops - rows;
                float rail = first + column * columnWidth;
                if (count > 1) m.Panel(front, rail - 0.01f, from - step * (count - 1), rail + 0.01f, from, type.Accent, Surface.Plastic, Layer * 2);
            }
            for (int i = 0; i < stops; i++)
            {
                float v = from - step * (i % rows), x = first + (i / rows) * columnWidth;
                bool here = i == s.Value;
                Disc(m, front, x, v, Math.Min(here ? 0.04f : 0.028f, step * 0.4f), 6, here ? Palette.BrickRed : type.Accent, Layer * 3);
                StrokeFont.Draw(m, lines[i + 1], front, x + BoardInset, v - cap * 0.5f, cap, here ? Palette.BrickRed : s.Ink, Layer * 3);
            }
        }

        static void AdPanel(MeshData m, SignSpec s, bool near)
        {
            float r = s.Width * 0.5f, top = s.Bottom + s.Height;
            m.Box(0f, 0f, 0f, 0.3f, s.Bottom, 0.08f, Palette.Charcoal, Surface.Metal, false);
            m.Box(0f, s.Bottom, 0f, s.Width, s.Height, 0.1f, Palette.Charcoal, Surface.Metal);
            m.Box(0f, top, 0f, s.Width * 0.82f, 0.05f, 0.16f, Palette.Charcoal, Surface.Metal);     // the hood over its lamps
            for (int side = 0; side < 2; side++)
            {
                var f = Side(0f, side == 0 ? -0.05f : 0.05f, side == 1);
                var text = side == 0 ? s.Text : s.Text2;
                int scheme = (s.Value + side) & 3;
                int paper = scheme == 0 ? Palette.Butter : scheme == 1 ? Palette.Cream : scheme == 2 ? Palette.Sage : Palette.Peach;
                int ink = scheme == 0 ? Palette.BrickRed : scheme == 1 ? Palette.GlassDeep : scheme == 2 ? Palette.DarkTimber : Palette.Charcoal;
                m.Panel(f, -r + 0.06f, s.Bottom + 0.06f, r - 0.06f, top - 0.06f, paper, Surface.Plastic, Layer);
                if (!near || text == null) continue;
                m.Panel(f, -r + 0.14f, top - 0.05f, r - 0.14f, top - 0.025f, Palette.WarmGlow, Surface.Lamp, Layer * 2);
                Picture(m, f, scheme, -r + 0.1f, r - 0.1f, s.Bottom + 0.22f, s.Bottom + 0.9f);
                // the advertiser's strip along the foot
                m.Panel(f, -r + 0.1f, s.Bottom + 0.1f, r - 0.1f, s.Bottom + 0.18f, ink, Surface.Plastic, Layer * 2);
                for (int i = 0; i < 3; i++)
                    m.Panel(f, -r + 0.15f + i * 0.08f, s.Bottom + 0.12f, -r + 0.19f + i * 0.08f, s.Bottom + 0.16f, paper, Surface.Plastic, Layer * 3);
                var lines = CityText.Show(text).Split('\n');
                for (int i = 0; i < lines.Length; i++)
                    StrokeFont.DrawCentred(m, lines[i], f, 0f, top - 0.26f - i * 0.25f, i == 0 ? 0.17f : 0.13f, s.Width - 0.18f, ink, Layer * 4);
            }
        }

        /// <summary>The picture on a poster: the harbour, the old town, the hills or the bus itself, in flat shapes.</summary>
        static void Picture(MeshData m, in Face f, int scheme, float x0, float x1, float y0, float y1)
        {
            float w = x1 - x0, h = y1 - y0;
            float X(float k) => x0 + w * k;
            float Y(float k) => y0 + h * k;
            m.Panel(f, x0, y0, x1, y1, scheme == 2 ? Palette.Cream : scheme == 3 ? Palette.Butter : Palette.DustyBlue, Surface.Plastic, Layer * 2);
            switch (scheme)
            {
                case 0:     // a sail on the river under a low sun
                    Disc(m, f, X(0.76f), Y(0.74f), h * 0.16f, 10, Palette.WarmGlow, Layer * 3);
                    m.Panel(f, x0, y0, x1, Y(0.3f), Palette.GlassDeep, Surface.Plastic, Layer * 3);
                    Fan(m, f, Palette.Cream, Layer * 4, X(0.43f), Y(0.36f), X(0.43f), Y(0.92f), X(0.16f), Y(0.36f));
                    Fan(m, f, Palette.Terracotta, Layer * 4, X(0.47f), Y(0.36f), X(0.47f), Y(0.76f), X(0.66f), Y(0.36f));
                    Fan(m, f, Palette.BrickBrown, Layer * 4, X(0.12f), Y(0.32f), X(0.74f), Y(0.32f), X(0.64f), Y(0.16f), X(0.22f), Y(0.16f));
                    m.Panel(f, X(0.55f), Y(0.08f), X(0.9f), Y(0.11f), Palette.GlassSky, Surface.Plastic, Layer * 4);
                    break;
                case 1:     // the old town's roofs
                    Disc(m, f, X(0.18f), Y(0.8f), h * 0.11f, 10, Palette.Butter, Layer * 3);
                    for (int i = 0; i < 5; i++)
                    {
                        float a = X(0.04f + i * 0.19f), b = a + w * 0.17f, eave = Y(i % 2 == 0 ? 0.42f : 0.6f);
                        int wall = i % 3 == 0 ? Palette.Terracotta : i % 3 == 1 ? Palette.Ochre : Palette.Sage;
                        m.Panel(f, a, y0, b, eave, wall, Surface.Plastic, Layer * 3);
                        Fan(m, f, Palette.BrickBrown, Layer * 3, a, eave, b, eave, (a + b) * 0.5f, eave + h * 0.2f);
                        m.Panel(f, a + w * 0.055f, eave - h * 0.2f, b - w * 0.055f, eave - h * 0.08f, Palette.Cream, Surface.Plastic, Layer * 4);
                    }
                    break;
                case 2:     // hills and a road into them
                    Disc(m, f, X(0.7f), Y(0.7f), h * 0.15f, 10, Palette.Ochre, Layer * 3);
                    Fan(m, f, Palette.HedgeGreen, Layer * 3, x0, y0, x0, Y(0.45f), X(0.32f), Y(0.68f), X(0.78f), y0);
                    Fan(m, f, Palette.Meadow, Layer * 4, X(0.24f), y0, X(0.68f), Y(0.52f), x1, Y(0.3f), x1, y0);
                    Fan(m, f, Palette.Cream, Layer * 5, X(0.44f), y0, X(0.56f), Y(0.3f), X(0.6f), Y(0.3f), X(0.62f), y0);
                    break;
                default:    // the bus on the line
                    m.Panel(f, x0, y0, x1, Y(0.2f), Palette.Steel, Surface.Plastic, Layer * 3);
                    m.Panel(f, X(0.08f), Y(0.28f), X(0.92f), Y(0.78f), Palette.CopperPatina, Surface.Plastic, Layer * 3);
                    m.Panel(f, X(0.08f), Y(0.4f), X(0.92f), Y(0.45f), Palette.Ochre, Surface.Plastic, Layer * 4);
                    for (int i = 0; i < 4; i++)
                        m.Panel(f, X(0.13f + i * 0.195f), Y(0.53f), X(0.29f + i * 0.195f), Y(0.71f), Palette.GlassSky, Surface.Plastic, Layer * 4);
                    Disc(m, f, X(0.25f), Y(0.27f), h * 0.11f, 10, Palette.Charcoal, Layer * 5);
                    Disc(m, f, X(0.75f), Y(0.27f), h * 0.11f, 10, Palette.Charcoal, Layer * 5);
                    break;
            }
        }

        // ------------------------------------------------------------ shapes

        /// <summary>The front (-z) or back side of an upright plate through (x, z): u to that viewer's right.</summary>
        static Face Side(float x, float z, bool back) =>
            StrokeFont.FaceToward(new P3(x, 0f, z), new P3(0f, 0f, back ? 1f : -1f));

        static void Post(MeshData m, float x, float height, float z = 0.05f, float side = 0.08f) =>
            m.Box(x, 0f, z, side, height, side, Palette.Steel, Surface.Metal);

        /// <summary>A convex polygon from (u, v) pairs in either order.</summary>
        static void Fan(MeshData m, in Face f, int color, float proud, params float[] uv)
        {
            int n = uv.Length / 2;
            float area = 0f;
            for (int i = 0; i < n; i++) { int j = (i + 1) % n; area += uv[i * 2] * uv[j * 2 + 1] - uv[j * 2] * uv[i * 2 + 1]; }
            for (int i = 1; i + 1 < n; i++)
            {
                // Clockwise as the viewer sees it faces the viewer.
                int b = area > 0f ? i + 1 : i, c = area > 0f ? i : i + 1;
                m.Tri(f.At(uv[0], uv[1], proud), f.At(uv[b * 2], uv[b * 2 + 1], proud), f.At(uv[c * 2], uv[c * 2 + 1], proud), color, Surface.Plastic);
            }
        }

        static void Disc(MeshData m, in Face f, float u, float v, float radius, int sides, int color, float proud)
        {
            var uv = new float[sides * 2];
            for (int i = 0; i < sides; i++)
            {
                double a = (i + 0.5) * Math.PI * 2 / sides;
                uv[i * 2] = u + radius * (float)Math.Sin(a); uv[i * 2 + 1] = v + radius * (float)Math.Cos(a);
            }
            Fan(m, f, color, proud, uv);
        }

        static void Diamond(MeshData m, in Face f, float v, float r, int color, float proud) =>
            Fan(m, f, color, proud, -r, v, 0f, v + r, r, v, 0f, v - r);

        /// <summary>A sign triangle of half width r and half height h, shrunk about its centroid by scale.</summary>
        static void Triangle(MeshData m, in Face f, float v, float r, float h, bool down, int color, float proud, float scale)
        {
            float k = down ? -1f : 1f, centre = v - k * h / 3f;
            Fan(m, f, color, proud,
                -r * scale, centre - k * h * 2f / 3f * scale,
                0f, centre + k * h * 4f / 3f * scale,
                r * scale, centre - k * h * 2f / 3f * scale);
        }

        static void ArrowUp(MeshData m, in Face f, float u, float v, float r, int color, float proud)
        {
            Fan(m, f, color, proud, u - r * 0.65f, v + r * 0.1f, u, v + r, u + r * 0.65f, v + r * 0.1f);
            m.Panel(f, u - r * 0.2f, v - r, u + r * 0.2f, v + r * 0.1f, color, Surface.Plastic, proud);
        }
    }
}
