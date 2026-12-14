using System;

namespace TerribleTransit.CityGen
{
    /// <summary>Halls, distribution centres, sheds, offices and gatehouses.</summary>
    public static partial class Industry
    {
        /// <summary>Loading doors stand this far apart along a dock face; trucks are parked to the same rhythm.</summary>
        public const float DockPitch = 5f;
        public static int DockCount(double width) => Math.Max(1, (int)((width - 3) / DockPitch));
        public static float DockX(double width, int i) => (i - (DockCount(width) - 1) * 0.5f) * DockPitch;

        static int SurfaceOf(int wall) =>
            wall == Palette.BrickRed || wall == Palette.BrickBrown || wall == Palette.Terracotta ? CityGen.Surface.Brick
            : wall == Palette.Steel || wall == Palette.DustyBlue || wall == Palette.Sage || wall == Palette.CopperPatina || wall == Palette.Bronze ? CityGen.Surface.Metal
            : wall == Palette.TowerConcrete || wall == Palette.Limestone || wall == Palette.Ashlar ? CityGen.Surface.Concrete
            : CityGen.Surface.PaintArch;

        static int Contrast(int wall) => wall == Palette.Ashlar || wall == Palette.Cream || wall == Palette.Limestone || wall == Palette.TowerStone
            ? Palette.DarkStone : Palette.Ashlar;

        /// <summary>Four walls with no top; the ends can be left open where a hall carries on into the next item.</summary>
        static void Walls(MeshData m, float w, float d, float h, int color, int surface, bool left, bool right)
        {
            m.Panel(MeshData.Wall(0, 0, 0, w, d), 0, 0, w, h, color, surface, 0f);
            m.Panel(MeshData.Wall(2, 0, 0, w, d), 0, 0, w, h, color, surface, 0f);
            if (right) m.Panel(MeshData.Wall(1, 0, 0, w, d), 0, 0, d, h, color, surface, 0f);
            if (left) m.Panel(MeshData.Wall(3, 0, 0, w, d), 0, 0, d, h, color, surface, 0f);
        }

        /// <summary>A big roller door: frame, leaf with slats, a hood above it.</summary>
        static void Door(MeshData m, in Face f, float u, float width, float height, int color, int frame, int lod)
        {
            m.Panel(f, u - width * 0.5f, 0, u + width * 0.5f, height, color, CityGen.Surface.Metal, 0.07f);
            if (lod > 0) return;
            m.Strip(f, u - width * 0.5f - 0.12f, 0, height, 0.24f, 0.18f, frame, CityGen.Surface.Concrete);
            m.Strip(f, u + width * 0.5f + 0.12f, 0, height, 0.24f, 0.18f, frame, CityGen.Surface.Concrete);
            m.Ledge(f, u - width * 0.5f - 0.3f, height, u + width * 0.5f + 0.3f, height + 0.35f, 0.4f, frame, CityGen.Surface.Metal);
            for (float v = 0.7f; v < height - 0.3f; v += 0.7f)
                m.Panel(f, u - width * 0.5f, v, u + width * 0.5f, v + 0.08f, Palette.Charcoal, CityGen.Surface.Metal, 0.09f);
        }

        /// <summary>A vertical vent pipe with its hood, standing on the ground or a roof.</summary>
        static void VentStack(MeshData m, float x, float y0, float z, float radius, float height, int color, int lod)
        {
            Cyl(m, x, y0, z, radius, radius, height, lod == 0 ? 8 : 5, color, CityGen.Surface.Metal, lod > 0);
            if (lod > 0) return;
            Cyl(m, x, y0 + height, z, radius * 1.5f, radius * 0.3f, radius * 1.1f, 8, Palette.Charcoal, CityGen.Surface.Metal);
            Cyl(m, x, y0 + height * 0.55f, z, radius * 1.18f, radius * 1.18f, 0.18f, 8, Palette.Charcoal, CityGen.Surface.Metal, false);
        }

        static void BuildHall(MeshData m, SiteItem item, int lod, ref CityRandom random)
        {
            float w = (float)item.W, d = (float)item.D, h = (float)item.H, hw = w * 0.5f, hd = d * 0.5f;
            int style = Style(item), wall = item.Color, mat = SurfaceOf(wall), trim = Contrast(wall);
            bool left = (Flags(item) & 1) == 0, right = (Flags(item) & 2) == 0;
            int roof = Pick(ref random, Palette.SlateRoof, Palette.Charcoal, Palette.DarkStone, Palette.Steel, Palette.CopperPatina, Palette.ClayRoof, Palette.Bronze);
            if (style == HallSawtooth && roof == Palette.ClayRoof) roof = Palette.SlateRoof;
            float bay = (float)random.Range(5.0, 7.5);
            int fitting = random.Int(0, 5), windows = random.Int(0, 2), doors = random.Int(1, 3);
            if (windows == 2 && h <= 7f) windows = 0;

            Walls(m, w, d, h, wall, mat, left, right);
            float rise = 0f;
            var s = new float[16]; var y = new float[16]; int n = 0;
            void Pt(float a, float b) { s[n] = a; y[n] = b; n++; }

            switch (style)
            {
                case HallMonitor:
                case HallGable:
                {
                    rise = Math.Min(d * 0.16f, 7f);
                    Pt(-hd, h); Pt(0, h + rise); Pt(hd, h);
                    Profile(m, s, y, n, true, -hw, hw, h, roof, wall, mat, left, right);
                    if (style == HallMonitor)
                    {
                        // A raised, glazed lantern along the ridge.
                        float half = d * 0.14f, lift = 2.2f, baseY = h + rise * (1f - half / hd), top = h + rise + lift;
                        float x0 = -hw + (left ? 3f : 0f), x1 = hw - (right ? 3f : 0f);
                        Bx(m, x0, baseY, -half, x1, top, half, wall, mat, false);
                        n = 0; Pt(-half - 0.5f, top); Pt(0, top + half * 0.4f); Pt(half + 0.5f, top);
                        Profile(m, s, y, n, true, x0, x1, top, roof, wall, mat, true, true);
                        if (lod < 2)
                            foreach (int side in new[] { 0, 2 })
                                m.Panel(MeshData.Wall(side, (x0 + x1) * 0.5f, 0, x1 - x0, half * 2), 0.6f, h + rise + 0.25f, x1 - x0 - 0.6f, top - 0.25f, Palette.GlassSky, CityGen.Surface.Lamp);
                    }
                    break;
                }
                case HallVault:
                {
                    rise = Math.Min(d * 0.3f, 10f);
                    int seg = lod == 0 ? 10 : lod == 1 ? 6 : 3;
                    for (int i = 0; i <= seg; i++)
                    {
                        double a = Math.PI - Math.PI * i / seg;
                        Pt(hd * (float)Math.Cos(a), i == 0 || i == seg ? h : h + rise * (float)Math.Sin(a));
                    }
                    Profile(m, s, y, n, true, -hw, hw, h, roof, wall, mat, left, right);
                    if (lod == 0)
                    {
                        // Arched roof ribs and a glazed strip along the crown.
                        for (float x = -hw + 0.3f; x <= hw - 0.2f; x += bay)
                            for (int i = 0; i + 1 < n; i++)
                                Beam(m, V(x, y[i] + 0.15f, s[i]), V(x, y[i + 1] + 0.15f, s[i + 1]), 0.35f, trim);
                        Bx(m, -hw + 2f, h + rise - 0.15f, -1.3f, hw - 2f, h + rise + 0.45f, 1.3f, Palette.GlassSky, CityGen.Surface.Lamp);
                    }
                    break;
                }
                case HallSawtooth:
                {
                    int teeth = Math.Max(2, Math.Min(6, (int)(w / 8f)));
                    rise = Math.Min(w / teeth * 0.4f, 3.8f);
                    float span = w / teeth;
                    Pt(-hw, h);
                    for (int i = 0; i < teeth; i++)
                    {
                        float a = -hw + span * i;
                        Pt(a + span * 0.88f, h + rise); Pt(a + span, h);
                    }
                    Profile(m, s, y, n, false, -hd, hd, h, roof, wall, mat, true, true, Palette.GlassSky);
                    if (lod == 0)
                        for (int i = 0; i < teeth; i++)
                        {
                            float peak = -hw + span * (i + 0.88f);
                            Beam(m, V(peak, h + rise, -hd - 0.1f), V(peak, h + rise, hd + 0.1f), 0.3f, trim);
                            for (float z = -hd + 3f; z < hd - 1f; z += 4f)
                                Beam(m, V(peak + 0.06f, h + rise, z), V(peak + span * 0.12f + 0.06f, h, z), 0.12f, Palette.Charcoal);
                        }
                    break;
                }
                case HallMultiGable:
                {
                    int bays = Math.Max(2, Math.Min(5, (int)(w / 13f)));
                    float span = w / bays;
                    rise = Math.Min(span * 0.28f, 4.5f);
                    Pt(-hw, h);
                    for (int i = 0; i < bays; i++)
                    {
                        float a = -hw + span * i;
                        Pt(a + span * 0.5f, h + rise); Pt(a + span, h);
                    }
                    Profile(m, s, y, n, false, -hd, hd, h, roof, wall, mat, true, true);
                    if (lod < 2)
                        for (int i = 0; i < bays; i++)
                        {
                            float cx = -hw + span * (i + 0.5f);
                            if (lod == 0) Bx(m, cx - 0.6f, h + rise - 0.3f, -hd + 2f, cx + 0.6f, h + rise + 0.6f, hd - 2f, trim, CityGen.Surface.Metal);
                            foreach (int side in new[] { 0, 2 })
                            {
                                var f = MeshData.Wall(side, 0, 0, w, d);
                                float u = span * (i + 0.5f);
                                m.Panel(f, u - 1.3f, h - 0.6f, u + 1.3f, h + rise * 0.45f, Palette.GlassSky, CityGen.Surface.Lamp, 0.06f);
                            }
                        }
                    break;
                }
                case HallShed:
                {
                    rise = Math.Min(d * 0.14f, 5f);
                    Pt(-hd, h); Pt(-hd, h + rise); Pt(hd, h);
                    Profile(m, s, y, n, true, -hw, hw, h, roof, wall, mat, left, right);
                    if (lod < 2)
                        m.Panel(MeshData.Wall(0, 0, 0, w, d), 1.2f, h + 0.4f, w - 1.2f, h + rise - 0.5f, Palette.GlassSky, CityGen.Surface.Lamp, 0.07f);
                    break;
                }
                case HallStepped:
                {
                    // A tall charging bay rises over the back half, with louvred ventilators on its ridge.
                    float low = Math.Min(d * 0.07f, 3f), tall = h * 0.55f, z0 = hd - d * 0.45f;
                    n = 0; Pt(-hd, h); Pt(z0, h + low); Pt(z0 + 0.01f, h);
                    Profile(m, s, y, n, true, -hw, hw, h, roof, wall, mat, left, right);
                    Bx(m, -hw, h, z0, hw, h + tall, hd, wall, mat, false);
                    rise = 3.2f;
                    n = 0; Pt(z0 - 0.4f, h + tall); Pt((z0 + hd) * 0.5f, h + tall + rise); Pt(hd + 0.4f, h + tall);
                    Profile(m, s, y, n, true, -hw, hw, h + tall, roof, wall, mat, true, true);
                    float zc = (z0 + hd) * 0.5f;
                    if (lod < 2)
                    {
                        int louvres = Math.Max(1, (int)(w / 11f));
                        for (int i = 0; i < louvres; i++)
                        {
                            float x = -hw + w * (i + 0.5f) / louvres;
                            Bx(m, x - 3f, h + tall + rise - 0.9f, zc - 1.6f, x + 3f, h + tall + rise + 1.4f, zc + 1.6f, Palette.Charcoal, CityGen.Surface.Metal, false);
                            Bx(m, x - 3.3f, h + tall + rise + 1.4f, zc - 2f, x + 3.3f, h + tall + rise + 1.7f, zc + 2f, trim, CityGen.Surface.Metal);
                        }
                        m.Panel(MeshData.Wall(0, 0, (z0 + hd) * 0.5f, w, hd - z0), 0.8f, h + low + 0.8f, w - 0.8f, h + tall - 1f, Palette.GlassDeep, CityGen.Surface.Lamp);
                        m.Panel(MeshData.Wall(2, 0, 0, w, d), 0.8f, h + tall - 3f, w - 0.8f, h + tall - 1f, Palette.GlassDeep, CityGen.Surface.Lamp);
                    }
                    rise += tall;
                    break;
                }
                default:
                {
                    // Flat roof with a parapet and plant on top.
                    Bx(m, -hw + 0.4f, h - 0.6f, -hd + 0.4f, hw - 0.4f, h - 0.3f, hd - 0.4f, Palette.DarkStone, CityGen.Surface.Concrete);
                    rise = 0.8f;
                    Walls(m, w - 0.8f, d - 0.8f, h, wall, mat, false, false);
                    foreach (float z in new[] { -hd, hd - 0.4f }) Bx(m, -hw, h, z, hw, h + 0.8f, z + 0.4f, trim, CityGen.Surface.Concrete);
                    if (left) Bx(m, -hw, h, -hd + 0.4f, -hw + 0.4f, h + 0.8f, hd - 0.4f, trim, CityGen.Surface.Concrete);
                    if (right) Bx(m, hw - 0.4f, h, -hd + 0.4f, hw, h + 0.8f, hd - 0.4f, trim, CityGen.Surface.Concrete);
                    int units = lod == 2 ? 1 : Math.Max(2, (int)(w * d / 260f));
                    var plant = new CityRandom((int)(item.Variant >> 8), CityStream.Detail, 77);
                    for (int i = 0; i < units; i++)
                    {
                        float x = (float)plant.Range(-hw + 4, hw - 4), z = (float)plant.Range(-hd + 3.5, hd - 3.5);
                        float uw = (float)plant.Range(2.5, 6), uh = (float)plant.Range(1.2, 3.2);
                        int kind = plant.Int(0, 2);
                        if (kind == 0 || lod == 2) Bx(m, x - uw * 0.5f, h - 0.3f, z - 1.6f, x + uw * 0.5f, h - 0.3f + uh, z + 1.6f, Palette.Steel, CityGen.Surface.Metal);
                        else if (kind == 1)
                        {
                            Cyl(m, x, h - 0.3f, z, 1.4f, 1.4f, uh + 1.5f, lod == 0 ? 10 : 6, Palette.TowerConcrete, CityGen.Surface.Metal, false);
                            Cyl(m, x, h - 0.3f + uh + 1.5f, z, 1.4f, 0.4f, 1.1f, lod == 0 ? 10 : 6, Palette.Charcoal, CityGen.Surface.Metal);
                        }
                        else VentStack(m, x, h - 0.3f, z, 0.6f, uh + 2.5f, Palette.Steel, lod);
                    }
                    break;
                }
            }

            if (lod == 2) return;

            var front = MeshData.Wall(0, 0, 0, w, d);
            var back = MeshData.Wall(2, 0, 0, w, d);
            // Big doors, spread along the front.
            float doorW = Math.Min(5.5f, w / (doors + 1) - 1f), doorH = Math.Min(5.2f, h - 1.2f);
            for (int i = 0; i < doors; i++)
                Door(m, front, w * (i + 1) / (doors + 1), doorW, doorH, Pick(ref random, Palette.Charcoal, Palette.DustyBlue, Palette.Bronze, Palette.Sage, Palette.Ochre), trim, lod);

            foreach (var f in new[] { front, back })
            {
                float glassTop = h - 0.9f, glassLow = f.Out.Z < 0 ? Math.Max(doorH + 0.8f, h - 3.4f) : h - 3.4f;
                if (lod == 1)
                {
                    if (glassTop - glassLow > 0.5f) m.Panel(f, 1f, glassLow, w - 1f, glassTop, Palette.GlassDeep, CityGen.Surface.Lamp);
                    continue;
                }
                int count = Math.Max(1, (int)(w / bay));
                float step = w / count;
                for (int i = 0; i < count; i++)
                {
                    float u = step * i;
                    if (glassTop - glassLow > 0.5f && windows != 2)
                        m.Panel(f, u + 0.6f, glassLow, u + step - 0.6f, glassTop, Palette.GlassSky, CityGen.Surface.Lamp);
                    if (windows == 2 && h > 7f)
                        // Tall slot windows between the ribs instead of a ribbon.
                        m.Panel(f, u + step * 0.5f - 0.7f, f.Out.Z < 0 ? doorH + 0.6f : 2f, u + step * 0.5f + 0.7f, glassTop, Palette.GlassDeep, CityGen.Surface.Lamp);
                    if (windows == 1 && f.Out.Z > 0)
                        m.Panel(f, u + 1f, 1.4f, u + step - 1f, 3f, Palette.GlassSky, CityGen.Surface.Lamp);
                }
                // Structural ribs, kept out of the doorways.
                for (int i = 0; i <= count; i++)
                {
                    float u = Math.Max(0.2f, Math.Min(w - 0.2f, step * i));
                    bool inDoor = false;
                    if (f.Out.Z < 0)
                        for (int k = 0; k < doors; k++) inDoor |= Math.Abs(u - w * (k + 1) / (doors + 1)) < doorW * 0.5f + 0.5f;
                    m.Strip(f, u, inDoor ? doorH + 0.5f : 0f, h, 0.4f, 0.3f, trim, SurfaceOf(trim));
                }
                m.Sill(f, 0, h - 0.25f, w, h, 0.45f, Palette.Charcoal, CityGen.Surface.Metal);
                m.Panel(f, 0, 0, w, 0.7f, Palette.DarkStone, CityGen.Surface.Concrete, 0.05f);
            }
            for (int side = 1; side <= 3; side += 2)
            {
                if (side == 1 ? !right : !left) continue;
                var f = MeshData.Wall(side, 0, 0, w, d);
                if (lod == 0)
                {
                    for (float u = bay; u < d - 2f; u += bay) m.Strip(f, u, 0, h, 0.4f, 0.3f, trim, SurfaceOf(trim));
                    m.Panel(f, 0, 0, d, 0.7f, Palette.DarkStone, CityGen.Surface.Concrete, 0.05f);
                }
                Door(m, f, d * 0.5f, Math.Min(4.5f, d * 0.3f), Math.Min(4.5f, h - 1.5f), Palette.Charcoal, trim, lod);
                m.Panel(f, 1.5f, h - 2.6f, d - 1.5f, h - 1f, Palette.GlassDeep, CityGen.Surface.Lamp, 0.06f);
            }

            // One distinctive outdoor fitting per hall, on the back or an open end.
            switch (fitting)
            {
                case 0:     // ventilation stacks up the back wall
                    for (int i = 0; i < 3; i++)
                    {
                        float x = -hw + w * (0.2f + 0.3f * i);
                        VentStack(m, x, 0, hd + 0.9f, 0.55f, h + Math.Max(rise, 2f) + 1.5f, Palette.Steel, lod);
                        if (lod == 0) Beam(m, V(x, h * 0.7f, hd), V(x, h * 0.7f, hd + 0.9f), 0.2f, Palette.Charcoal);
                    }
                    break;
                case 1:     // extraction duct: out of the wall, along it, up over the eaves
                    Solid(m, -hw + 2f, h * 0.55f, hd + 0.2f, hw * 0.4f, h * 0.55f + 1.4f, hd + 1.6f, Palette.TowerConcrete, CityGen.Surface.Metal);
                    Bx(m, hw * 0.4f, 0, hd + 0.2f, hw * 0.4f + 2.2f, h + 2.5f, hd + 2.4f, Palette.Steel, CityGen.Surface.Metal);
                    Cyl(m, hw * 0.4f + 1.1f, h + 2.5f, hd + 1.3f, 0.8f, 1.2f, 1.2f, 8, Palette.Charcoal, CityGen.Surface.Metal);
                    break;
                case 2:     // canopy over the doors on raked struts
                {
                    float cy = doorH + 0.6f;
                    Solid(m, -hw + 1f, cy, -hd - 3f, hw - 1f, cy + 0.25f, -hd - 0.3f, Palette.DarkStone, CityGen.Surface.Metal);
                    if (lod == 0)
                        for (float x = -hw + 1.2f; x <= hw - 1f; x += bay)
                            Beam(m, V(x, cy + 2.2f, -hd - 0.1f), V(x, cy + 0.2f, -hd - 2.8f), 0.14f, Palette.Charcoal);
                    break;
                }
                case 3:     // exposed roof supports: columns outside the long walls carrying brackets
                    for (float x = -hw + 0.6f; x <= hw - 0.4f; x += bay)
                    {
                        Bx(m, x - 0.25f, 0, hd + 1.1f, x + 0.25f, h + 0.4f, hd + 1.6f, Palette.Bronze, CityGen.Surface.Metal);
                        if (lod == 0)
                        {
                            Beam(m, V(x, h + 0.2f, hd + 1.35f), V(x, h + 0.2f, hd), 0.3f, Palette.Bronze);
                            Beam(m, V(x, h - 2f, hd + 1.35f), V(x, h + 0.2f, hd), 0.18f, Palette.Bronze);
                        }
                    }
                    break;
                case 4:     // lean-to annex with its own windows
                {
                    float aw = Math.Min(w * 0.55f, 26f), ah = Math.Min(4.2f, h - 1.5f);
                    Bx(m, -aw * 0.5f, 0, hd, aw * 0.5f, ah, hd + 4.5f, Pick(ref random, Palette.BrickRed, Palette.Ashlar, Palette.BrickBrown, Palette.DustyBlue), CityGen.Surface.Brick, false);
                    n = 0; Pt(hd - 0.05f, ah + 1.1f); Pt(hd + 4.9f, ah);
                    Face4(m, V(-aw * 0.5f - 0.2f, y[0], s[0]), V(aw * 0.5f + 0.2f, y[0], s[0]), V(aw * 0.5f + 0.2f, y[1], s[1]), V(-aw * 0.5f - 0.2f, y[1], s[1]), V(0, 1, 0.2f), roof, CityGen.Surface.Plastic);
                    var af = MeshData.Wall(2, 0, hd + 2.25f, aw, 4.5f);
                    if (lod == 0) m.Windows(af, 0.6f, 1, 3f, 3f, 0.6f, 0.6f, Palette.GlassSky);
                    else m.Panel(af, 1f, 1.4f, aw - 1f, 3f, Palette.GlassDeep, CityGen.Surface.Lamp);
                    break;
                }
                default:    // process pipes on brackets and a caged ladder
                    for (int i = 0; i < 3; i++)
                        Rod(m, V(-hw + 1f, 2.6f + i * 0.9f, hd + 0.5f + i * 0.1f), V(hw - 1f, 2.6f + i * 0.9f, hd + 0.5f + i * 0.1f), 0.28f, lod == 0 ? 6 : 4,
                            i == 0 ? Palette.Ochre : i == 1 ? Palette.CopperPatina : Palette.Steel, CityGen.Surface.Metal, true);
                    if (lod == 0)
                    {
                        float x = hw - 2.5f;
                        Beam(m, V(x - 0.4f, 0, hd + 1.1f), V(x - 0.4f, h + 1.2f, hd + 1.1f), 0.12f, Palette.Charcoal);
                        Beam(m, V(x + 0.4f, 0, hd + 1.1f), V(x + 0.4f, h + 1.2f, hd + 1.1f), 0.12f, Palette.Charcoal);
                        for (float v = 0.5f; v < h; v += 0.6f) Beam(m, V(x - 0.4f, v, hd + 1.1f), V(x + 0.4f, v, hd + 1.1f), 0.07f, Palette.Charcoal);
                    }
                    break;
            }

            // Turbine ventilators along the roof of the pitched kinds.
            if (lod == 0 && (style == HallGable || style == HallShed || (style == HallMultiGable && fitting != 0)))
            {
                float zr = style == HallShed ? -hd * 0.4f : 0f, yr = style == HallShed ? h + rise * 0.6f : h + rise - 0.3f;
                for (float x = -hw + bay; x < hw - 2f; x += bay * 1.6f)
                {
                    Cyl(m, x, yr, zr, 0.45f, 0.45f, 0.7f, 6, Palette.Steel, CityGen.Surface.Metal, false);
                    m.Dome(x, yr + 0.7f, zr, 0.75f, 0.6f, 8, 2, Palette.TowerConcrete);
                }
            }
        }

        /// <summary>A flat distribution centre: a long dock face at the front under a canopy, ribbed walls elsewhere.</summary>
        static void BuildWarehouse(MeshData m, SiteItem item, int lod, ref CityRandom random)
        {
            float w = (float)item.W, d = (float)item.D, h = (float)item.H, hw = w * 0.5f, hd = d * 0.5f;
            bool left = (Flags(item) & 1) == 0, right = (Flags(item) & 2) == 0;
            int wall = item.Color, mat = SurfaceOf(wall);
            int band = Pick(ref random, Palette.DustyBlue, Palette.Terracotta, Palette.Sage, Palette.Charcoal, Palette.Ochre, Palette.BrickRed);
            int door = Pick(ref random, Palette.Charcoal, Palette.DustyBlue, Palette.Steel);
            float par = h + 0.9f;
            int roof = Pick(ref random, Palette.TowerStone, Palette.Steel, Palette.Limestone, Palette.SlateRoof);
            Walls(m, w, d, par, wall, mat, left, right);
            Bx(m, -hw + 0.05f, h - 0.3f, -hd + 0.05f, hw - 0.05f, h, hd - 0.05f, roof, CityGen.Surface.Metal);
            // Coloured fascia on every open side.
            for (int side = 0; side < 4; side++)
            {
                if (side == 1 && !right || side == 3 && !left) continue;
                var f = MeshData.Wall(side, 0, 0, w, d);
                m.Panel(f, 0, par - 1.7f, f.Length, par, band, CityGen.Surface.Metal, 0.08f);
            }
            var front = MeshData.Wall(0, 0, 0, w, d);
            int docks = DockCount(w);
            float canopyY = 5.3f;
            if (lod < 2)
            {
                Solid(m, -hw + 0.3f, canopyY, -hd - 2.6f, hw - 0.3f, canopyY + 0.35f, -hd, Palette.DarkStone, CityGen.Surface.Metal);
                for (int i = 0; i < docks; i++)
                {
                    float x = DockX(w, i), u = x + hw;
                    m.Panel(front, u - 1.6f, 1.2f, u + 1.6f, 4.4f, door, CityGen.Surface.Metal, 0.07f);
                    if (lod > 0) continue;
                    m.Panel(front, u - 2f, 0, u + 2f, 1.2f, Palette.DarkStone, CityGen.Surface.Concrete, 0.06f);
                    m.Strip(front, u - 1.8f, 1.2f, 4.6f, 0.35f, 0.3f, Palette.Charcoal, CityGen.Surface.Rubber);
                    m.Strip(front, u + 1.8f, 1.2f, 4.6f, 0.35f, 0.3f, Palette.Charcoal, CityGen.Surface.Rubber);
                    m.Ledge(front, u - 2f, 4.4f, u + 2f, 4.8f, 0.55f, Palette.Charcoal, CityGen.Surface.Rubber);
                    m.Ledge(front, u - 1.5f, 1.05f, u + 1.5f, 1.2f, 0.6f, Palette.Steel, CityGen.Surface.Metal);
                    for (float v = 1.8f; v < 4.2f; v += 0.6f) m.Panel(front, u - 1.6f, v, u + 1.6f, v + 0.07f, Palette.Charcoal, CityGen.Surface.Metal, 0.09f);
                    m.Panel(front, u - 0.4f, 4.85f, u + 0.4f, 5.2f, Palette.Cream, CityGen.Surface.Plastic, 0.09f);
                }
                if (lod == 0)
                    // Tie rods hang the canopy from the wall between the doors.
                    for (float x = -docks * DockPitch * 0.5f; x <= docks * DockPitch * 0.5f + 0.1f; x += DockPitch * 2)
                    {
                        float cx = Math.Max(-hw + 0.4f, Math.Min(hw - 0.4f, x));
                        Beam(m, V(cx, h, -hd - 0.05f), V(cx, canopyY + 0.3f, -hd - 2.45f), 0.12f, Palette.Steel);
                    }
                // High office windows above the canopy.
                m.Panel(front, 1.5f, 6.4f, w - 1.5f, Math.Min(7.6f, par - 2f), Palette.GlassDeep, CityGen.Surface.Lamp);
            }
            else m.Panel(front, 0.5f, 1.2f, w - 0.5f, 4.4f, door, CityGen.Surface.Metal, 0.07f);

            if (lod == 2) return;
            // Ribs on the back and open ends.
            for (int side = 1; side < 4; side++)
            {
                if (side == 1 && !right || side == 3 && !left) continue;
                var f = MeshData.Wall(side, 0, 0, w, d);
                float pitch = lod == 0 ? 6f : 18f;
                for (float u = 0.4f; u < f.Length; u += pitch) m.Strip(f, u, 0, par - 1.7f, 0.45f, 0.35f, Palette.Ashlar, CityGen.Surface.Concrete);
                if (lod == 0)
                {
                    m.Panel(f, 0, 0, f.Length, 0.9f, Palette.DarkStone, CityGen.Surface.Concrete, 0.05f);
                    m.Panel(f, 2f, 1f, 3.2f, 3.2f, Palette.Charcoal, CityGen.Surface.Metal, 0.07f);
                    for (float u = 8f; u < f.Length - 4f; u += 12f) m.Strip(f, u, 0, h, 0.2f, 0.2f, Palette.Charcoal, CityGen.Surface.Metal);
                }
            }
            // Rooflights in rows and air handling plant.
            var roofRandom = new CityRandom((int)(item.Variant >> 8), CityStream.Detail, CityRandom.Id(item.At));
            if (lod == 0)
                for (float z = -hd + 6f; z < hd - 5f; z += 11f)
                    for (float x = -hw + 4f; x < hw - 6f; x += 10f)
                        Bx(m, x, h, z, x + 5f, h + 0.55f, z + 1.8f, Palette.GlassSky, CityGen.Surface.Lamp);
            else
                for (float z = -hd + 6f; z < hd - 5f; z += 11f)
                    Bx(m, -hw + 4f, h, z, hw - 4f, h + 0.5f, z + 1.8f, Palette.GlassSky, CityGen.Surface.Lamp);
            int plant = 3 + roofRandom.Int(0, 3);
            for (int i = 0; i < plant; i++)
            {
                float x = (float)roofRandom.Range(-hw + 4, hw - 4), z = (float)roofRandom.Range(-hd + 3, hd - 3);
                Bx(m, x - 1.8f, h + 0.5f, z - 1.3f, x + 1.8f, h + 2.1f, z + 1.3f, Palette.Steel, CityGen.Surface.Metal);
                if (lod == 0)
                {
                    Cyl(m, x - 0.7f, h + 2.1f, z, 0.55f, 0.55f, 0.25f, 8, Palette.Charcoal, CityGen.Surface.Metal);
                    Cyl(m, x + 0.7f, h + 2.1f, z, 0.55f, 0.55f, 0.25f, 8, Palette.Charcoal, CityGen.Surface.Metal);
                    Beam(m, V(x, h + 0.9f, z + 1.3f), V(x, h + 0.9f, z + 3.5f), 0.5f, Palette.TowerConcrete);
                }
            }
        }

        /// <summary>The goods shed beside the sidings: a raised platform and a deep canopy on the track side (-z).</summary>
        static void BuildFreightShed(MeshData m, SiteItem item, int lod, ref CityRandom random)
        {
            float w = (float)item.W, d = (float)item.D, h = (float)item.H, hw = w * 0.5f, hd = d * 0.5f;
            bool left = (Flags(item) & 1) == 0, right = (Flags(item) & 2) == 0;
            int wall = item.Color, mat = SurfaceOf(wall);
            float back = hd, face = -hd + 5f, rise = 4f, mid = (face + back) * 0.5f;
            var body = back - face;
            var f = MeshData.Wall(0, 0, mid, w, body);
            m.Panel(f, 0, 0, w, h, wall, mat, 0f);
            m.Panel(MeshData.Wall(2, 0, mid, w, body), 0, 0, w, h, wall, mat, 0f);
            if (right) m.Panel(MeshData.Wall(1, 0, mid, w, body), 0, 0, body, h, wall, mat, 0f);
            if (left) m.Panel(MeshData.Wall(3, 0, mid, w, body), 0, 0, body, h, wall, mat, 0f);
            var s = new[] { face, mid, back }; var y = new[] { h, h + rise, h };
            Profile(m, s, y, 3, true, -hw, hw, h, Palette.ClayRoof, wall, mat, left, right);
            // Platform and canopy.
            Bx(m, -hw, 0, -hd, hw, 1.15f, face, Palette.Ashlar, CityGen.Surface.Concrete);
            Solid(m, -hw, h - 1f, -hd - 0.4f, hw, h - 0.7f, face, Palette.SlateRoof, CityGen.Surface.Plastic);
            if (lod == 2) return;
            for (float x = -hw + 3f; x < hw - 2f; x += 7f)
            {
                if (lod == 0)
                {
                    Beam(m, V(x, 1.15f, -hd + 0.6f), V(x, h - 1f, -hd + 0.6f), 0.25f, Palette.Bronze);
                    Beam(m, V(x, h - 2.3f, -hd + 0.6f), V(x, h - 1f, -hd + 2f), 0.16f, Palette.Bronze);
                    m.Strip(f, x + hw + 3.5f, 0, h, 0.45f, 0.3f, Palette.Ashlar, CityGen.Surface.Stone);
                }
                if (x + 6f < hw) m.Panel(f, x + hw + 0.8f, 1.15f, x + hw + 3.6f, 4.3f, Palette.DarkTimber, CityGen.Surface.Wood, 0.07f);
            }
            m.Panel(f, 1f, 4.7f, w - 1f, Math.Max(5.2f, h - 1.4f), Palette.GlassDeep, CityGen.Surface.Lamp);
            var rear = MeshData.Wall(2, 0, mid, w, body);
            if (lod == 0) m.Windows(rear, 1.2f, 1, h - 2.4f, 4f, 0.45f, 0.65f, Palette.GlassSky);
            else m.Panel(rear, 1f, 2.4f, w - 1f, h - 1.6f, Palette.GlassDeep, CityGen.Surface.Lamp);
        }

        /// <summary>A maintenance shed open to the front, with a vehicle on stands and benches inside.</summary>
        static void BuildOpenShed(MeshData m, SiteItem item, int lod, ref CityRandom random)
        {
            float w = (float)item.W, d = (float)item.D, h = (float)item.H, hw = w * 0.5f, hd = d * 0.5f;
            int wall = item.Color, mat = SurfaceOf(wall);
            int roof = Pick(ref random, Palette.SlateRoof, Palette.Steel, Palette.Charcoal, Palette.CopperPatina);
            Bx(m, -hw, 0, hd - 0.3f, hw, h, hd, wall, mat, false);
            Bx(m, -hw, 0, -hd, -hw + 0.3f, h, hd - 0.3f, wall, mat, false);
            Bx(m, hw - 0.3f, 0, -hd, hw, h, hd - 0.3f, wall, mat, false);
            var s = new float[3]; var y = new float[3];
            s[0] = -hd - 0.4f; y[0] = h; s[1] = 0; y[1] = h + 2.4f; s[2] = hd + 0.4f; y[2] = h;
            Profile(m, s, y, 3, true, -hw, hw, h, roof, wall, mat, true, true);
            if (lod == 2) { Bx(m, -hw, h - 0.7f, -hd, hw, h, -hd + 0.3f, Palette.Ochre, CityGen.Surface.Metal); return; }
            ProfileUnder(m, s, y, 3, true, -hw, hw, Palette.DarkTimber, CityGen.Surface.Wood);
            Solid(m, -hw, h - 0.7f, -hd, hw, h, -hd + 0.3f, Palette.Ochre, CityGen.Surface.Metal);
            int bays = Math.Max(2, (int)(w / 6.5f));
            float bay = w / bays;
            for (int i = 1; i < bays; i++)
                Bx(m, -hw + bay * i - 0.2f, 0, -hd, -hw + bay * i + 0.2f, h - 0.7f, -hd + 0.4f, Palette.Bronze, CityGen.Surface.Metal, false);
            for (int i = 0; i < bays; i++)
            {
                float cx = -hw + bay * (i + 0.5f);
                int what = random.Int(0, 2);
                if (what == 0)
                {
                    // A van or truck body raised for work.
                    int paint = Pick(ref random, Palette.Terracotta, Palette.DustyBlue, Palette.Cream, Palette.Sage);
                    Solid(m, cx - 1.2f, 1f, -hd * 0.5f, cx + 1.2f, 2.8f, hd * 0.55f, paint, CityGen.Surface.PaintVehicle);
                    if (lod == 0)
                        foreach (float z in new[] { -hd * 0.35f, hd * 0.4f })
                        {
                            Bx(m, cx - 1.5f, 0, z - 0.2f, cx - 1.2f, 1.2f, z + 0.2f, Palette.Ochre, CityGen.Surface.Metal);
                            Bx(m, cx + 1.2f, 0, z - 0.2f, cx + 1.5f, 1.2f, z + 0.2f, Palette.Ochre, CityGen.Surface.Metal);
                            Wheel(m, cx - 1.05f, 1.1f, z, 0.5f, 0.3f, true);
                            Wheel(m, cx + 1.05f, 1.1f, z, 0.5f, 0.3f, true);
                        }
                }
                else
                {
                    Bx(m, cx - 2f, 0, hd - 1.6f, cx + 2f, 1f, hd - 0.4f, Palette.DarkTimber, CityGen.Surface.Wood);
                    Bx(m, cx - 1.8f, 1f, hd - 1.3f, cx - 0.4f, 1.7f, hd - 0.6f, Palette.BrickRed, CityGen.Surface.Metal);
                    if (what == 2 && lod == 0)
                        for (int k = 0; k < 3; k++) Cyl(m, cx + 0.2f + k * 0.8f, 0, -hd * 0.3f + k * 0.5f, 0.35f, 0.35f, 0.95f, 8, Palette.DustyBlue, CityGen.Surface.Metal);
                }
                if (lod == 0) Bx(m, cx - 0.6f, h - 1f, -0.2f, cx + 0.6f, h - 0.8f, 0.2f, Palette.WarmGlow, CityGen.Surface.Lamp);
            }
            if (lod == 0)
                for (float x = -hw + 2f; x < hw - 1f; x += 5f) VentStack(m, x, h + 0.8f, hd * 0.5f, 0.35f, 2f, Palette.Steel, 0);
        }

        static void BuildOffice(MeshData m, SiteItem item, int lod, ref CityRandom random)
        {
            float w = (float)item.W, d = (float)item.D, h = (float)item.H, hw = w * 0.5f, hd = d * 0.5f;
            int wall = item.Color, trim = Contrast(wall), floors = Math.Max(1, (int)((h - 0.6f) / 3.3f));
            Walls(m, w, d, h, wall, SurfaceOf(wall), true, true);
            Bx(m, -hw + 0.05f, h - 0.4f, -hd + 0.05f, hw - 0.05f, h - 0.2f, hd - 0.05f, Palette.DarkStone, CityGen.Surface.Concrete);
            if (lod == 2) return;
            for (int side = 0; side < 4; side++)
            {
                var f = MeshData.Wall(side, 0, 0, w, d);
                m.Sill(f, -0.1f, h - 0.1f, f.Length + 0.1f, h + 0.25f, 0.25f, trim, CityGen.Surface.Concrete);
                for (int k = 0; k < floors; k++)
                {
                    float v = 1.2f + k * 3.3f;
                    if (lod == 1) { m.Panel(f, 0.8f, v, f.Length - 0.8f, v + 1.5f, Palette.GlassDeep, CityGen.Surface.Lamp); continue; }
                    m.Sill(f, 0, v - 0.25f, f.Length, v - 0.1f, 0.15f, trim, CityGen.Surface.Concrete);
                }
                if (lod == 0) m.Windows(f, 0.4f, floors, 3.3f, 2.6f, 0.62f, 0.52f, Palette.GlassSky);
            }
            var front = MeshData.Wall(0, 0, 0, w, d);
            m.Panel(front, w * 0.5f - 1.2f, 0, w * 0.5f + 1.2f, 2.6f, Palette.Charcoal, CityGen.Surface.Metal, 0.09f);
            m.Ledge(front, w * 0.5f - 2f, 2.8f, w * 0.5f + 2f, 3f, 1.6f, Palette.Ochre, CityGen.Surface.Metal);
            Bx(m, hw * 0.3f, h - 0.2f, -hd * 0.3f, hw * 0.3f + 3.5f, h + 1.4f, hd * 0.3f, Palette.Steel, CityGen.Surface.Metal);
            if (lod == 0) Beam(m, V(-hw * 0.6f, h - 0.2f, 0), V(-hw * 0.6f, h + 4.5f, 0), 0.12f, Palette.Charcoal);
        }

        static void BuildGatehouse(MeshData m, SiteItem item, int lod)
        {
            float hw = (float)item.W * 0.5f, hd = (float)item.D * 0.5f;
            Bx(m, -hw, 0, -hd, hw, 3.2f, hd, item.Color, SurfaceOf(item.Color), false);
            Solid(m, -hw - 0.7f, 3.2f, -hd - 0.7f, hw + 0.7f, 3.55f, hd + 0.7f, Palette.Charcoal, CityGen.Surface.Metal);
            if (lod == 2) return;
            for (int side = 0; side < 4; side++)
            {
                var f = MeshData.Wall(side, 0, 0, hw * 2, hd * 2);
                m.Panel(f, 0.4f, 1.3f, f.Length - 0.4f, 2.6f, Palette.GlassSky, CityGen.Surface.Lamp);
                if (lod == 0) m.Sill(f, 0.3f, 1.15f, f.Length - 0.3f, 1.3f, 0.2f, Palette.Ashlar, CityGen.Surface.Concrete);
            }
            // The barrier arm over the lane beside the hut (+x).
            Bx(m, hw + 1f, 0, -0.3f, hw + 1.6f, 1.2f, 0.3f, Palette.Charcoal, CityGen.Surface.Metal);
            for (int i = 0; i < 6; i++)
                Solid(m, hw + 1.6f + i, 0.95f, -0.08f, hw + 2.6f + i, 1.15f, 0.08f, i % 2 == 0 ? Palette.BrickRed : Palette.Cream, CityGen.Surface.Plastic);
        }

        /// <summary>A free-standing roof on columns: fuel island, loading point, lorry wash.</summary>
        static void BuildCanopy(MeshData m, SiteItem item, int lod)
        {
            float hw = (float)item.W * 0.5f, hd = (float)item.D * 0.5f, h = (float)item.H;
            Solid(m, -hw, h, -hd, hw, h + 0.7f, hd, item.Color, CityGen.Surface.Metal);
            foreach (float x in new[] { -hw + 0.8f, hw - 0.8f })
                foreach (float z in new[] { -hd + 0.8f, hd - 0.8f })
                    Bx(m, x - 0.2f, 0, z - 0.2f, x + 0.2f, h, z + 0.2f, Palette.Steel, CityGen.Surface.Metal, false);
            if (lod > 0) return;
            for (float x = -hw + 3f; x < hw - 2f; x += 4f)
            {
                Bx(m, x - 0.4f, 0, -0.3f, x + 0.4f, 1.6f, 0.3f, Palette.Terracotta, CityGen.Surface.Metal);
                Bx(m, x - 1f, 0, -0.9f, x + 1f, 0.3f, 0.9f, Palette.Ashlar, CityGen.Surface.Concrete);
                Solid(m, x - 0.8f, h - 0.12f, -0.4f, x + 0.8f, h - 0.02f, 0.4f, Palette.WarmGlow, CityGen.Surface.Lamp);
            }
        }
    }
}
