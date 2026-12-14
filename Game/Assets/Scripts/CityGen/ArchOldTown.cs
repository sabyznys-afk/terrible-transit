using System;

namespace TerribleTransit.CityGen
{
    /// <summary>
    /// The historic core and civic landmarks. Every choice that shapes a silhouette or a colour is drawn before anything
    /// depends on the lod, so both levels of one building describe the same building.
    /// </summary>
    public static partial class Arch
    {
        static bool OldTown(MeshData m, BuildingSpec s, float w, float d, int lod, ref CityRandom random)
        {
            switch (s.Family)
            {
                case Family.HistoricHouse: OtHistoricHouse(m, s, w, d, lod, ref random); return true;
                case Family.Townhouse: OtTownhouse(m, s, w, d, lod, ref random); return true;
                case Family.ArtNouveau: OtArtNouveau(m, s, w, d, lod, ref random); return true;
                case Family.PerimeterBlock: OtPerimeterBlock(m, s, w, d, lod, ref random); return true;
                case Family.ParishChurch: OtParishChurch(m, s, w, d, lod, ref random); return true;
                case Family.Cathedral: OtCathedral(m, s, w, d, lod, ref random); return true;
                case Family.TownHall: OtTownHall(m, s, w, d, lod, ref random); return true;
                case Family.ClockTower: OtClockTower(m, s, w, d, lod, ref random); return true;
                case Family.OperaHouse: OtOperaHouse(m, s, w, d, lod, ref random); return true;
                default: return false;
            }
        }

        const int OtGlass = Palette.GlassDeep;
        static readonly int[] OtHouseWalls = { Palette.Cream, Palette.Butter, Palette.Peach, Palette.Terracotta, Palette.Ochre, Palette.Sage, Palette.DustyBlue, Palette.BrickRed };

        // ================================================================ historic house

        static void OtHistoricHouse(MeshData m, BuildingSpec s, float w, float d, int lod, ref CityRandom random)
        {
            int roofPick = random.Int(0, 9);
            int stoneGround = random.Int(0, 2);
            bool timber = random.Chance(0.35);
            bool jetty = random.Chance(0.5);
            bool shutters = random.Chance(0.55);
            int dormers = random.Int(1, 3);
            int chimneys = random.Int(1, 2);
            float chimneySide = random.Chance(0.5) ? -1f : 1f;
            bool stepped = random.Chance(0.4);
            int shutterColor = random.Pick(new[] { Palette.HedgeGreen, Palette.DarkTimber, Palette.DustyBlue, Palette.BrickRed });
            int doorBay = random.Int(0, 5);
            int second = random.Pick(OtHouseWalls);

            float top = (float)s.Height;
            float wallH = OtWallHeight(s);
            float fh = wallH / Math.Max(1, s.Floors);
            int floors = Math.Max(1, s.Floors);
            float rise = Math.Min(top - wallH, Math.Min(w, d) * 0.7f + 1.5f);
            float ridge = Math.Max(1f, rise - 0.7f);
            int surf = OtSurface(s.Wall);
            int ground = stoneGround == 0 ? s.Wall : stoneGround == 1 ? Palette.Ashlar : Palette.Limestone;
            if (ground == s.Wall && s.Wall == Palette.Ashlar) ground = Palette.DarkStone;

            // Roof form: the spec's mansard and hip are honoured; gables turn either way.
            int form = s.Roof == RoofType.Mansard ? 3 : s.Roof == RoofType.Hip ? 2 : roofPick < 6 ? 1 : 0;
            if (s.Roof == RoofType.Gable && w < 11f && roofPick < 8) form = 1;
            int gables = form == 1 ? Math.Max(1, Math.Min(2, (int)Math.Round(w / 9f))) : 1;
            bool half = timber && form != 3 && s.Wall != Palette.BrickRed;
            float over = jetty && floors >= 2 && w >= 5f ? 0.3f : 0f;

            // Body: plinth, ground floor, upper floors (which may jetty forward).
            OtPlinth(m, 0f, 0f, w, d, Palette.DarkStone, lod == 0);
            float gh = Math.Min(fh, wallH - 0.8f);
            float zFrontGround = -d * 0.5f + over, dGround = d - over;
            m.Box(0f, 0.5f, over * 0.5f, w, gh - 0.5f, dGround, ground, OtSurface(ground), false);
            m.Box(0f, gh, 0f, w, wallH - gh, d, s.Wall, surf, false);
            if (over > 0f) OtUnderside(m, -w * 0.5f, w * 0.5f, -d * 0.5f, zFrontGround, gh, Palette.DarkTimber);

            var front = MeshData.Wall(0, 0f, 0f, w, d);
            var low = new Face(new P3(-w * 0.5f, 0f, zFrontGround), front.Along, front.Out, w);
            var back = MeshData.Wall(2, 0f, 0f, w, d);
            int bays = Math.Max(1, Math.Min(5, (int)(w / 2.5f)));
            float bay = w / bays, ww = Math.Min(1.25f, bay * 0.46f), wh = Math.Min(1.7f, fh * 0.55f);

            // Roof.
            float eave = wallH;
            if (form == 0) // eaves to the street, with dormers
            {
                OtGableRoof(m, 0f, eave, 0f, w, d, ridge, true, 0.4f, 0.08f, s.RoofColor, s.Wall, surf, lod == 0);
                int n = Math.Min(dormers, Math.Max(1, (int)(w / 3f)));
                for (int i = 0; i < n; i++)
                    OtDormer(m, -w * 0.5f + (i + 0.5f) * w / n, -d * 0.5f + d * 0.12f, eave + ridge * 0.2f, Math.Min(1.5f, w / n * 0.55f),
                             Math.Min(1.3f, ridge * 0.45f), d * 0.25f, s.Wall, s.RoofColor, lod);
            }
            else if (form == 1) // gable to the street
            {
                float uw = w / gables;
                for (int g = 0; g < gables; g++)
                {
                    float cx = -w * 0.5f + (g + 0.5f) * uw;
                    float rr = gables > 1 && g == 1 ? ridge * 0.86f : ridge;
                    OtGableRoof(m, cx, eave, 0f, uw, d, rr, false, gables > 1 ? 0f : 0.22f, 0.35f, s.RoofColor, s.Wall, surf, lod == 0);
                    if (stepped && !half) OtStepGable(m, cx, -d * 0.5f - 0.05f, eave, uw, rr + 0.35f, lod == 0 ? 4 : 2, s.Wall, surf, s.Trim);
                    var gf = new Face(new P3(cx - uw * 0.5f, 0f, -d * 0.5f - (stepped && !half ? 0.05f : 0f)), front.Along, front.Out, uw);
                    if (rr > 1.8f)
                        OtWindow(m, gf, uw * 0.5f, eave + rr * 0.12f, ww * 0.9f, Math.Min(1.2f, rr * 0.34f), s.Trim, lod);
                    if (half)
                    {
                        float zz = -d * 0.5f;
                        var tf = new Face(new P3(cx - uw * 0.5f, 0f, zz), front.Along, front.Out, uw);
                        m.Panel(tf, 0.05f, eave - 0.1f, uw - 0.05f, eave + 0.12f, Palette.DarkTimber, Surface.Wood, 0.06f);
                        if (lod == 0)
                        {
                            OtBeam(m, tf, 0.1f, eave + 0.1f, uw * 0.5f, eave + rr - 0.1f, 0.2f, 0.06f);
                            OtBeam(m, tf, uw * 0.5f, eave + rr - 0.1f, uw - 0.1f, eave + 0.1f, 0.2f, 0.06f);
                        }
                    }
                }
                if (lod == 0 && rise > 2.2f) OtDormer(m, -w * 0.2f, 0f, eave + ridge * 0.35f, 0.9f, 0.9f, 0.1f, s.Wall, s.RoofColor, 1);
            }
            else if (form == 2)
            {
                m.Box(0f, eave - 0.25f, 0f, w + 0.3f, 0.25f, d + 0.3f, s.Trim, Surface.Stone);
                m.Hip(0f, eave, 0f, w + 0.3f, d + 0.3f, ridge, s.RoofColor);
                if (lod == 0) OtHipRidge(m, 0f, eave, 0f, w + 0.3f, d + 0.3f, ridge);
                int n = Math.Min(dormers, Math.Max(1, (int)(w / 4f)));
                for (int i = 0; i < n; i++)
                    OtDormer(m, (i - (n - 1) * 0.5f) * Math.Min(3f, w * 0.25f), -d * 0.5f + d * 0.16f, eave + ridge * 0.22f, 1.1f,
                             Math.Min(1.1f, ridge * 0.4f), d * 0.2f, s.Wall, s.RoofColor, lod);
            }
            else
            {
                float mh = Math.Max(1.2f, rise - 0.8f);
                float inset = Math.Min(1.3f, Math.Min(w, d) * 0.18f);
                m.Box(0f, eave - 0.25f, 0f, w + 0.3f, 0.25f, d + 0.3f, s.Trim, Surface.Stone);
                m.Frustum(0f, eave, 0f, w, d, mh, inset, s.RoofColor, Palette.Charcoal);
                int n = Math.Max(1, Math.Min(lod == 0 ? dormers + 1 : 2, (int)(w / 2.8f)));
                for (int i = 0; i < n; i++)
                    OtDormer(m, -w * 0.5f + (i + 0.5f) * w / n, -d * 0.5f + 0.15f, eave + mh * 0.18f, Math.Min(1.3f, w / n * 0.5f),
                             mh * 0.5f, inset, s.Trim, s.RoofColor, lod);
            }

            // Chimneys.
            float cy = form == 3 ? wallH + Math.Max(1.2f, rise - 0.8f) - 0.3f : wallH + ridge * 0.35f;
            for (int i = 0; i < (lod == 0 ? chimneys : 1); i++)
                OtChimney(m, (i == 0 ? chimneySide : -chimneySide) * (w * 0.5f - 0.75f), cy, d * (i == 0 ? 0.12f : -0.02f), top, lod);

            if (lod > 0)
            {
                for (int f = 1; f < Math.Min(floors, 3); f++)
                    for (int i = 0; i < Math.Min(bays, 2); i++)
                    {
                        float u = (i + 0.5f) * w / Math.Min(bays, 2);
                        m.Panel(front, u - 0.5f, f * fh + 0.6f, u + 0.5f, f * fh + 0.6f + wh, OtGlass, Surface.Lamp);
                    }
                m.Panel(low, w * 0.3f, 0.5f, w * 0.7f, gh - 0.6f, OtGlass, Surface.Lamp);
                if (half) m.Panel(front, 0f, gh, w, gh + 0.22f, Palette.DarkTimber, Surface.Wood, 0.05f);
                return;
            }

            // Ground floor: a door and shop or parlour windows.
            int doorAt = doorBay % bays;
            for (int i = 0; i < bays; i++)
            {
                float u = (i + 0.5f) * bay;
                if (i == doorAt)
                {
                    OtArched(m, low, u, 0.52f, 0.5f, gh * 0.62f, 0.4f, 4, shutterColor, Surface.Wood, 0.04f);
                    m.Archway(low, u, 0.52f, 0.5f, gh * 0.62f, 0.4f, 0.18f, 0.24f, 4, s.Trim, Surface.Stone);
                }
                else OtWindow(m, low, u, 1.0f, Math.Min(1.8f, bay * 0.66f), Math.Max(0.6f, gh - 1.7f), s.Trim, 0);
            }

            // Upper floors.
            for (int f = 1; f < floors; f++)
            {
                float y = f * fh + (fh - wh) * 0.45f;
                for (int i = 0; i < bays; i++)
                {
                    float u = (i + 0.5f) * bay;
                    OtWindow(m, front, u, y, ww, wh, half ? Palette.DarkTimber : s.Trim, 0);
                    if (shutters && !half && bay > ww * 1.9f)
                    {
                        float sw = Math.Min(ww * 0.42f, (bay - ww) * 0.5f - 0.12f);
                        m.Panel(front, u - ww * 0.5f - 0.1f - sw, y, u - ww * 0.5f - 0.1f, y + wh, shutterColor, Surface.Wood, 0.06f);
                        m.Panel(front, u + ww * 0.5f + 0.1f, y, u + ww * 0.5f + 0.1f + sw, y + wh, shutterColor, Surface.Wood, 0.06f);
                    }
                }
                if (half)
                {
                    m.Panel(front, 0.02f, f * fh - 0.11f, w - 0.02f, f * fh + 0.11f, Palette.DarkTimber, Surface.Wood, 0.06f);
                    for (int i = 0; i <= bays; i++)
                    {
                        float u = Math.Max(0.12f, Math.Min(w - 0.12f, i * bay));
                        m.Panel(front, u - 0.1f, f * fh + 0.11f, u + 0.1f, (f + 1) * fh - 0.11f, Palette.DarkTimber, Surface.Wood, 0.06f);
                    }
                    if (bay - ww > 1.0f)
                    {
                        OtBeam(m, front, 0.15f, f * fh + 0.15f, bay * 0.5f - ww * 0.62f, (f + 1) * fh - 0.15f, 0.16f, 0.05f);
                        OtBeam(m, front, w - bay * 0.5f + ww * 0.62f, (f + 1) * fh - 0.15f, w - 0.15f, f * fh + 0.15f, 0.16f, 0.05f);
                    }
                }
            }
            if (half) m.Panel(front, 0.02f, wallH - 0.2f, w - 0.02f, wallH - 0.02f, Palette.DarkTimber, Surface.Wood, 0.06f);
            else m.Ledge(front, 0f, gh, w, gh + 0.2f, 0.12f, s.Trim, Surface.Stone);
            OtBackWindows(m, back, fh, floors, 3.2f, 24);
        }

        // ================================================================ townhouse

        static void OtTownhouse(MeshData m, BuildingSpec s, float w, float d, int lod, ref CityRandom random)
        {
            int units = Math.Max(1, Math.Min(3, (int)Math.Round(w / 6.8f)));
            var style = new int[3]; var wall = new int[3]; var drop = new float[3];
            int first = random.Int(0, 4);
            int tint = random.Int(0, OtHouseWalls.Length - 1);
            for (int i = 0; i < 3; i++)
            {
                style[i] = (first + i * (1 + random.Int(0, 1) * 2)) % 5;
                wall[i] = i == 0 ? s.Wall : OtHouseWalls[(tint + i * 3) % OtHouseWalls.Length];
                if (i > 0 && wall[i] == wall[i - 1]) wall[i] = wall[i] == Palette.Cream ? Palette.Terracotta : Palette.Cream;
                drop[i] = (float)random.Range(0, 0.9);
            }
            bool awning = random.Chance(0.45);
            int awningColor = random.Pick(new[] { Palette.BrickRed, Palette.HedgeGreen, Palette.DustyBlue, Palette.Butter });
            int balconyFloor = Math.Max(2, random.Int(1, 3));   // never right over the shop sign
            bool balconies = random.Chance(0.4);
            float chimneyAt = (float)random.Range(-0.1, 0.25);

            float top = (float)s.Height;
            float wallH = OtWallHeight(s);
            int floors = Math.Max(1, s.Floors);
            float uw = w / units;
            OtPlinth(m, 0f, 0f, w, d, Palette.DarkStone, lod == 0);

            for (int i = 0; i < units; i++)
            {
                float cx = -w * 0.5f + (i + 0.5f) * uw;
                float eave = Math.Max(3f, wallH - drop[i]);
                float fh = eave / floors;
                float rise = Math.Min(top - eave, uw * 0.62f + 1.2f);
                float ridge = Math.Max(0.8f, rise - 0.9f);
                int surf = OtSurface(wall[i]);
                m.Box(cx, 0.5f, 0f, uw, eave - 0.5f, d, wall[i], surf, false);
                var f = new Face(new P3(cx - uw * 0.5f, 0f, -d * 0.5f), new P3(1f, 0f, 0f), new P3(0f, 0f, -1f), uw);
                var gf = new Face(new P3(cx - uw * 0.5f, 0f, -d * 0.5f - 0.06f), f.Along, f.Out, uw);
                float z0 = -d * 0.5f - 0.06f, z1 = -d * 0.5f + 0.4f;

                if (style[i] == 4) // cornice and hipped attic with a dormer
                {
                    m.Box(cx, eave - 0.3f, 0f, uw - 0.05f, 0.45f, d + 0.5f, s.Trim, Surface.Stone);
                    m.Hip(cx, eave + 0.15f, 0f, uw, d, Math.Max(0.8f, ridge - 0.15f), s.RoofColor);
                    if (lod == 0) OtHipRidge(m, cx, eave + 0.15f, 0f, uw, d, Math.Max(0.8f, ridge - 0.15f));
                    OtDormer(m, cx, -d * 0.5f + d * 0.1f, eave + 0.3f, Math.Min(1.8f, uw * 0.35f), Math.Min(1.5f, ridge * 0.6f), d * 0.22f, wall[i], s.RoofColor, lod);
                }
                else
                {
                    OtGableRoof(m, cx, eave, 0.2f, uw, d - 0.4f, ridge, false, 0f, 0f, s.RoofColor, wall[i], surf, false, false);
                    if (style[i] == 0) // bell gable
                    {
                        float peak = eave + Math.Min(rise, ridge + 0.8f);
                        float a = peak - eave;
                        float hw = uw * 0.5f - 0.02f;
                        if (lod == 0)
                            OtProfile(m, cx, z0, z1, new[] { eave, eave + a * 0.18f, eave + a * 0.45f, eave + a * 0.72f, eave + a * 0.82f, peak },
                                      new[] { hw, hw * 0.66f, hw * 0.54f, hw * 0.4f, hw * 0.46f, 0f }, wall[i], surf, s.Trim);
                        else
                            OtProfile(m, cx, z0, z1, new[] { eave, eave + a * 0.45f, peak }, new[] { hw, hw * 0.54f, 0f }, wall[i], surf, s.Trim);
                    }
                    else if (style[i] == 1) OtStepGable(m, cx, z0, eave, uw, Math.Min(rise, ridge + 0.7f), lod == 0 ? 4 : 2, wall[i], surf, s.Trim);
                    else if (style[i] == 2 && lod > 0)
                        OtProfile(m, cx, z0, z1, new[] { eave, eave + Math.Min(rise, ridge + 0.7f) * 0.7f, eave + Math.Min(rise, ridge + 0.7f) },
                                  new[] { uw * 0.24f, uw * 0.24f, 0f }, wall[i], surf, s.Trim);
                    else if (style[i] == 2) // neck gable: straight neck under a pediment
                    {
                        float a = Math.Min(rise, ridge + 0.7f);
                        float neck = uw * 0.24f;
                        m.Box(cx, eave, (z0 + z1) * 0.5f, neck * 2f, a * 0.7f, z1 - z0, wall[i], surf, false);
                        OtProfile(m, cx, z0 - 0.08f, z1 + 0.02f, new[] { eave + a * 0.7f, eave + a * 0.7f + 0.18f, eave + a },
                                  new[] { neck + 0.25f, neck + 0.25f, 0f }, s.Trim, Surface.Stone, s.Trim);
                        if (lod == 0)
                        {
                            OtShoulder(m, cx - neck, z0 + 0.03f, eave, -Math.Min(uw * 0.22f, 1.4f), a * 0.42f, s.Trim);
                            OtShoulder(m, cx + neck, z0 + 0.03f, eave, Math.Min(uw * 0.22f, 1.4f), a * 0.42f, s.Trim);
                        }
                    }
                    else // steep open gable with trimmed verges
                    {
                        OtProfile(m, cx, z0, z1, new[] { eave, eave + Math.Min(rise, ridge + 0.5f) }, new[] { uw * 0.5f - 0.02f, 0f }, wall[i], surf, s.Trim);
                        if (lod == 0)
                        {
                            float a = Math.Min(rise, ridge + 0.5f);
                            OtBeam(m, gf, 0.04f, eave + 0.02f, uw * 0.5f, eave + a - 0.1f, 0.28f, 0.05f, s.Trim, Surface.Stone);
                            OtBeam(m, gf, uw * 0.5f, eave + a - 0.1f, uw - 0.04f, eave + 0.02f, 0.28f, 0.05f, s.Trim, Surface.Stone);
                        }
                    }
                    // Attic window in the gable.
                    float atticW = Math.Min(1.3f, uw * 0.24f), atticH = Math.Min(1.4f, ridge * 0.36f);
                    if (atticH > 0.4f && lod == 0) OtWindow(m, gf, uw * 0.5f, eave + 0.3f, atticW, atticH, s.Trim, lod);
                }

                if (lod > 0)
                {
                    if (units < 3) m.Panel(f, uw * 0.2f, 0.6f, uw * 0.8f, fh * 0.75f, OtGlass, Surface.Lamp);
                    int tall = units == 1 && floors > 2 ? 2 : 1;
                    float run = (eave - fh - 0.4f) / tall;
                    for (int k = 0; k < tall && floors > 1; k++)
                    {
                        m.Panel(f, uw * 0.22f, fh + 0.4f + k * run, uw * 0.42f, fh + k * run + run * 0.8f, OtGlass, Surface.Lamp);
                        m.Panel(f, uw * 0.58f, fh + 0.4f + k * run, uw * 0.78f, fh + k * run + run * 0.8f, OtGlass, Surface.Lamp);
                    }
                    continue;
                }

                // Ground floor shopfront with a sign band.
                float gh = Math.Min(fh, eave - 0.5f);
                m.Panel(f, 0.25f, 0.5f, uw - 0.25f, gh - 0.55f, s.Trim, Surface.Wood, 0.05f);
                m.Panel(f, 0.45f, 0.75f, uw * 0.62f, gh - 0.75f, OtGlass, Surface.Lamp, 0.1f);
                m.Panel(f, uw * 0.68f, 0.5f, uw - 0.45f, gh - 0.75f, Palette.DarkTimber, Surface.Wood, 0.1f);
                if (awning && (i & 1) == 0) OtAwning(m, f, 0.3f, uw - 0.3f, gh - 0.55f, 0.8f, 0.45f, awningColor);
                else m.Ledge(f, 0.1f, gh - 0.4f, uw - 0.1f, gh, 0.15f, awningColor, Surface.Wood);

                // Tall narrow windows with white surrounds and hood mouldings.
                int bays = uw > 8.5f ? 4 : uw > 5.4f ? 3 : 2;
                float margin = 0.3f, bay = (uw - 2f * margin) / bays;
                float ww = Math.Min(1.2f, bay * 0.54f), wh = Math.Min(2.0f, fh * 0.62f);
                int framed = 0;
                for (int k = 1; k < floors; k++)
                {
                    float y = k * fh + (fh - wh) * 0.4f;
                    for (int b = 0; b < bays; b++)
                    {
                        float u = margin + (b + 0.5f) * bay;
                        OtWindow(m, f, u, y, ww, wh, s.Trim, framed++ < 16 ? 0 : 1);
                        if (units < 3 && k < 4) m.Panel(f, u - ww * 0.5f - 0.18f, y + wh + 0.1f, u + ww * 0.5f + 0.18f, y + wh + 0.28f, s.Trim, Surface.Stone, 0.07f);
                    }
                    if (balconies && k == balconyFloor && (i + k) % 2 == 0)
                        OtBalcony(m, f, margin, uw - margin, k * fh + 0.05f, 0.6f);
                }
                if (style[i] != 4) m.Ledge(f, 0f, eave - 0.22f, uw, eave + 0.04f, 0.18f, s.Trim, Surface.Stone);
                var back = new Face(new P3(cx + uw * 0.5f, 0f, d * 0.5f), new P3(-1f, 0f, 0f), new P3(0f, 0f, 1f), uw);
                OtBackWindows(m, back, fh, floors, 3.2f, 8);
                if (lod == 0 && uw > 3f) OtChimney(m, cx + uw * 0.5f - 0.45f, eave + ridge * 0.2f, d * chimneyAt, Math.Min(top, eave + ridge + 0.7f), 0);
            }
            if (lod > 0 && units < 3) OtChimney(m, w * 0.5f - 0.45f, wallH - drop[units - 1], d * chimneyAt, top - 0.3f, 1);
        }

        // ================================================================ art nouveau

        static void OtArtNouveau(MeshData m, BuildingSpec s, float w, float d, int lod, ref CityRandom random)
        {
            int began = m.TriangleCount; // limits below are per building; a tile shares one mesh
            int layout = random.Int(0, 2); // 0 centre bow, 1 corner turret, 2 twin bays
            float corner = random.Chance(0.5) ? -1f : 1f;
            int crest = random.Int(0, 1);
            int frieze = random.Pick(new[] { Palette.Ochre, Palette.Sage, Palette.DustyBlue, Palette.Terracotta, Palette.BrickRed });
            int balconyStep = random.Int(1, 2);
            bool stoneBase = random.Chance(0.6);
            int roofMetal = random.Chance(0.5) ? Palette.CopperPatina : s.RoofColor;
            int domeMetal = roofMetal == Palette.CopperPatina ? Palette.SlateRoof : Palette.CopperPatina;
            if (frieze == s.Wall) frieze = Palette.HedgeGreen;
            if (w < 9f && layout == 2) layout = 0;

            float top = (float)s.Height;
            float wallH = OtWallHeight(s);
            int floors = Math.Max(2, s.Floors);
            float fh = wallH / floors;
            float rise = Math.Min(top - wallH, 5.5f);
            int surf = OtSurface(s.Wall);
            int baseColor = stoneBase ? Palette.Limestone : s.Wall;
            if (baseColor == s.Wall) baseColor = Palette.Ashlar;

            OtPlinth(m, 0f, 0f, w, d, Palette.DarkStone, lod == 0);
            m.Box(0f, 0.5f, 0f, w, fh - 0.5f, d, baseColor, OtSurface(baseColor), false);
            m.Box(0f, fh, 0f, w, wallH - fh, d, s.Wall, surf, false);
            m.Box(0f, wallH - 0.2f, 0f, w + 0.3f, 0.45f, d + 0.6f, s.Trim, Surface.Stone);
            var front = MeshData.Wall(0, 0f, 0f, w, d);

            // Roof: a curved mansard in two breaks.
            float mh = Math.Max(1f, rise - 0.9f);
            if (layout == 1) mh = Math.Max(1f, mh * 0.55f);
            float in1 = Math.Min(0.8f, Math.Min(w, d) * 0.1f), in2 = Math.Min(2.4f, Math.Min(w, d) * 0.3f);
            float ry = wallH + 0.25f, h1 = mh * 0.65f;
            if (lod == 0)
            {
                m.Frustum(0f, ry, 0f, w, d, h1, in1, roofMetal, roofMetal);
                m.Frustum(0f, ry + h1, 0f, w - 2f * in1, d - 2f * in1, mh - h1, in2 - in1, roofMetal, Palette.Charcoal);
            }
            else m.Frustum(0f, ry, 0f, w, d, mh, in2, roofMetal, Palette.Charcoal);

            // The feature that makes the silhouette.
            float bayBottom = fh;
            float bayDepth = 0.65f;
            int features = layout == 2 ? 2 : 1;
            float fw = layout == 0 ? Math.Min(w * 0.42f, 6f) : layout == 2 ? Math.Min(w * 0.24f, 4f) : Math.Min(Math.Min(w, d) * 0.3f, 2.6f);
            for (int i = 0; i < features; i++)
            {
                if (layout == 1)
                {
                    float r = Math.Min(2.3f, fw * 0.45f + 1.1f);
                    float cx = corner * (w * 0.5f - r + 0.7f), cz = -d * 0.5f + r - 0.7f;
                    float turretTop = Math.Min(top - 1.2f, wallH + rise * 0.3f);
                    if (lod > 0)
                    {
                        float dome = Math.Max(0.4f, top - turretTop);
                        OtPrism(m, cx, fh, cz, r, r, turretTop - fh, 8, s.Wall, surf, false);
                        OtPrism(m, cx, turretTop, cz, r + 0.1f, r * 0.55f, dome * 0.55f, 8, domeMetal, Surface.Metal, false);
                        OtPrism(m, cx, turretTop + dome * 0.55f, cz, r * 0.55f, 0f, dome * 0.45f, 8, domeMetal, Surface.Metal, false);
                        var lf = new Face(new P3(cx - r * 0.38f, 0f, cz - r * 0.924f), new P3(1f, 0f, 0f), new P3(0f, 0f, -1f), r * 0.76f);
                        m.Panel(lf, r * 0.14f, fh + 0.8f, r * 0.62f, wallH - 0.6f, OtGlass, Surface.Lamp);
                        continue;
                    }
                    OtPrism(m, cx, fh - 0.2f, cz, r * 0.7f, r, 0.7f, 8, s.Trim, Surface.Stone, false);
                    OtPrism(m, cx, fh + 0.5f, cz, r, r, turretTop - fh - 0.5f, 8, s.Wall, surf, false);
                    OtPrism(m, cx, turretTop, cz, r + 0.12f, r + 0.12f, 0.35f, 8, s.Trim, Surface.Stone);
                    float dh = Math.Max(0.4f, top - turretTop - 0.35f);
                    OtPrism(m, cx, turretTop + 0.35f, cz, r, r * 0.95f, dh * 0.25f, 8, domeMetal, Surface.Metal, false);
                    OtPrism(m, cx, turretTop + 0.35f + dh * 0.25f, cz, r * 0.95f, r * 0.55f, dh * 0.3f, 8, domeMetal, Surface.Metal, false);
                    OtPrism(m, cx, turretTop + 0.35f + dh * 0.55f, cz, r * 0.55f, 0.12f, dh * 0.2f, 8, domeMetal, Surface.Metal, false);
                    OtPrism(m, cx, turretTop + 0.35f + dh * 0.75f, cz, 0.12f, 0f, dh * 0.25f, 4, Palette.Bronze, Surface.Metal, false);
                    // Glazing on the eight turret faces that look outward.
                    float apo = r * 0.9239f;
                    for (int k = 1; k < floors; k++)
                        for (int side = 0; side < 3; side++)
                        {
                            double a = side == 0 ? Math.PI : side == 1 ? Math.PI + corner * -Math.PI / 4 : Math.PI + corner * -Math.PI / 2;
                            var o = new P3((float)Math.Sin(a), 0f, (float)Math.Cos(a));
                            var along = new P3(-o.Z, 0f, o.X);
                            float len = r * 0.7654f;
                            var tf = new Face(new P3(cx, 0f, cz) + o * apo - along * (len * 0.5f), along, o, len);
                            m.Panel(tf, len * 0.18f, k * fh + fh * 0.22f, len * 0.82f, k * fh + fh * 0.82f, OtGlass, Surface.Lamp);
                        }
                    continue;
                }

                float uc = layout == 0 ? w * 0.5f : i == 0 ? fw * 0.5f + 0.6f : w - fw * 0.5f - 0.6f;
                float bayTop = wallH + 0.25f;
                Face bf = default;
                if (lod == 0) OtCurvedBow(m, front, uc, fw, bayDepth, bayBottom, bayTop, fh, floors, s.Wall, surf, s.Trim);
                else bf = OtBow(m, front, uc, fw, fw * 0.62f, bayDepth, bayBottom, bayTop, s.Wall, surf, s.Trim, false);
                // Sweeping gable above the bay, breaking through the eaves.
                float cxg = uc - w * 0.5f, z0 = -d * 0.5f - 0.12f, z1 = -d * 0.5f + 0.5f;
                float a2 = Math.Min(top - bayTop, rise + 0.3f);
                float hw = fw * 0.5f + 0.15f;
                var ys = lod > 0 ? new[] { bayTop, bayTop + a2 * 0.55f, bayTop + a2 } : crest == 0
                    ? new[] { bayTop, bayTop + a2 * 0.4f, bayTop + a2 * 0.75f, bayTop + a2 }
                    : new[] { bayTop, bayTop + a2 * 0.2f, bayTop + a2 * 0.55f, bayTop + a2 * 0.85f, bayTop + a2 };
                var hs = lod > 0 ? new[] { hw, hw * 0.65f, 0f } : crest == 0
                    ? new[] { hw, hw * 0.82f, hw * 0.48f, 0f }
                    : new[] { hw, hw * 0.55f, hw * 0.72f, hw * 0.45f, 0f };
                OtProfile(m, cxg, z0, z1, ys, hs, s.Wall, surf, s.Trim);
                var gf = new Face(new P3(cxg - fw * 0.5f, 0f, z0), front.Along, front.Out, fw);
                float or = Math.Min(a2 * 0.24f, fw * 0.22f);
                if (lod == 0)
                {
                    OtDisc(m, gf, fw * 0.5f, bayTop + a2 * 0.4f, or + 0.18f, 10, s.Trim, Surface.Stone, 0.05f);
                    OtDisc(m, gf, fw * 0.5f, bayTop + a2 * 0.4f, or, 10, OtGlass, Surface.Lamp, 0.1f);
                    OtFinial(m, cxg, bayTop + a2 - 0.15f, z0 + 0.3f, Math.Min(1.1f, top - bayTop - a2 + 0.15f), Palette.Bronze);
                }
                else OtDisc(m, gf, fw * 0.5f, bayTop + a2 * 0.4f, or, 4, OtGlass, Surface.Lamp, 0.05f);
                if (lod > 0) if (wallH - fh > 2f) m.Panel(bf, bf.Length * 0.2f, fh + 0.8f, bf.Length * 0.8f, wallH - 0.7f, OtGlass, Surface.Lamp);
            }

            OtChimney(m, -w * 0.5f + 0.7f, ry + h1 * 0.5f, d * 0.18f, Math.Min(top, ry + mh + 1.2f), lod);
            if (lod == 0) OtChimney(m, w * 0.5f - 0.7f, ry + h1 * 0.5f, d * 0.18f, Math.Min(top, ry + mh + 1.2f), lod);

            // Where the plain wall remains, either side of the features.
            float lo = 0.35f, hi = w - 0.35f;
            float[] from = new float[3], to = new float[3];
            int spans = 0;
            if (layout == 0) { from[0] = lo; to[0] = w * 0.5f - fw * 0.5f - 0.2f; from[1] = w * 0.5f + fw * 0.5f + 0.2f; to[1] = hi; spans = 2; }
            else if (layout == 2) { from[0] = fw + 0.9f; to[0] = w - fw - 0.9f; spans = 1; }
            else
            {
                float take = fw * 0.9f + 1.3f;
                from[0] = corner < 0 ? take : lo; to[0] = corner < 0 ? hi : w - take; spans = 1;
            }
            for (int p = 0; p < spans; p++)
            {
                float len = to[p] - from[p];
                if (len < 0.9f) continue;
                if (lod > 0)
                {
                    for (int k = 1; k < Math.Min(floors, 3); k++) m.Panel(front, from[p] + len * 0.2f, k * fh + 0.7f, to[p] - len * 0.2f, k * fh + fh * 0.75f, OtGlass, Surface.Lamp);
                    continue;
                }
                int bays = Math.Max(1, Math.Min(4, (int)(len / 2.2f)));
                float bay = len / bays, ww = Math.Min(1.4f, bay * 0.62f);
                for (int k = 1; k < floors; k++)
                {
                    float y = k * fh + fh * 0.18f, wh = fh * 0.62f;
                    for (int b = 0; b < bays; b++)
                    {
                        float u = from[p] + (b + 0.5f) * bay;
                        if (m.TriangleCount - began > 1300)
                        {
                            m.Panel(front, u - ww * 0.5f, y, u + ww * 0.5f, y + wh, OtGlass, Surface.Lamp);
                            continue;
                        }
                        OtArched(m, front, u, ww * 0.5f, y, y + wh * 0.72f, wh * 0.28f, 3, OtGlass, Surface.Lamp, 0.04f);
                        m.Archway(front, u, ww * 0.5f, y, y + wh * 0.72f, wh * 0.28f, 0.11f, 0.17f, 3, s.Trim, Surface.Stone);
                        m.Sill(front, u - ww * 0.5f - 0.17f, y - 0.14f, u + ww * 0.5f + 0.17f, y, 0.22f, s.Trim, Surface.Stone);
                        // a painted medallion on the pier between two windows
                        if (b > 0 && bay - ww > 0.55f)
                        {
                            float r = Math.Min(0.24f, (bay - ww) * 0.5f - 0.14f);
                            if (r > 0.1f)
                            {
                                OtDisc(m, front, u - bay * 0.5f, y + wh * 0.55f, r, 7, s.Trim, Surface.Stone, 0.07f);
                                OtDisc(m, front, u - bay * 0.5f, y + wh * 0.55f, r * 0.55f, 5, frieze, Surface.PaintArch, 0.11f);
                            }
                        }
                    }
                    if (k > 2 && (k - 3) % (balconyStep + 1) == 0 && m.TriangleCount - began < 1500) OtBalcony(m, front, from[p], to[p], k * fh, 0.55f);
                }
            }

            // A painted frieze under the cornice, arched entrance and shop arches.
            if (lod == 0)
            {
                m.Panel(front, 0.05f, wallH - 0.75f, w - 0.05f, wallH - 0.2f, frieze, Surface.PaintArch, 0.075f);
                m.Ledge(front, 0f, fh - 0.1f, w, fh + 0.18f, 0.18f, s.Trim, Surface.Stone);
                int arches = Math.Max(1, Math.Min(6, (int)(w / 3f)));
                float span = w / arches;
                for (int i = 0; i < arches; i++)
                {
                    float u = (i + 0.5f) * span, r = Math.Min(1.3f, span * 0.4f);
                    bool door = i == arches / 2;
                    OtArched(m, front, u, r, 0.5f, fh - 0.55f - r, r, 6, door ? Palette.DarkTimber : OtGlass, door ? Surface.Wood : Surface.Lamp, 0.05f);
                    m.Archway(front, u, r, 0.5f, fh - 0.55f - r, r, 0.18f, 0.28f, 6, frieze, Surface.PaintArch);
                }
                OtBackWindows(m, MeshData.Wall(2, 0f, 0f, w, d), fh, floors, 3f, Math.Max(0, Math.Min(30, (1700 - (m.TriangleCount - began)) / 2)));
            }
            else
            {
                m.Panel(front, 0.05f, wallH - 0.9f, w - 0.05f, wallH - 0.2f, frieze, Surface.PaintArch, 0.05f);
                m.Panel(front, w * 0.1f, 0.6f, w * 0.9f, fh * 0.75f, OtGlass, Surface.Lamp);
            }
        }

        // ================================================================ perimeter block

        static void OtPerimeterBlock(MeshData m, BuildingSpec s, float w, float d, int lod, ref CityRandom random)
        {
            int began = m.TriangleCount; // limits below are per building; a tile shares one mesh
            int layout = random.Int(0, 2); // 0 corner pavilions, 1 centre pediment, 2 oriel columns
            // too narrow for two pavilions: oriels instead, and no balcony running through them
            if (layout == 0 && w < 10f) layout = 2;
            int balconyMode = random.Int(0, 2);
            float bayWidth = (float)random.Range(2.4, 3.2);
            int baseColor = random.Pick(new[] { Palette.Limestone, Palette.Ashlar, Palette.DarkStone, Palette.Limestone });
            int roofPick = random.Int(0, 2);
            bool pilasters = random.Chance(0.5);
            int chimneyCount = random.Int(2, 3);
            if (baseColor == s.Wall) baseColor = Palette.Ashlar;

            float top = (float)s.Height;
            float wallH = OtWallHeight(s);
            int floors = Math.Max(2, s.Floors);
            float fh = wallH / floors;
            float rise = Math.Min(top - wallH, 6f);
            int surf = OtSurface(s.Wall);
            var roof = s.Roof;
            if (roof == RoofType.Flat && roofPick == 0 && rise > 2.5f) roof = RoofType.Mansard;

            // At the skyline the stone ground floor runs into the ground and serves as the plinth.
            if (lod == 0) OtPlinth(m, 0f, 0f, w, d, Palette.DarkStone);
            float foot = lod == 0 ? 0.5f : -Plinth;
            m.Box(0f, foot, 0f, w, fh - foot, d, baseColor, Surface.Stone, false);
            m.Box(0f, fh, 0f, w, wallH - fh, d, s.Wall, surf, false);
            if (lod == 0) m.Box(0f, fh - 0.15f, 0f, w + 0.25f, 0.35f, d + 0.25f, s.Trim, Surface.Stone);
            else m.Panel(MeshData.Wall(0, 0f, 0f, w, d), 0f, fh - 0.15f, w, fh + 0.2f, s.Trim, Surface.Stone);
            m.Box(0f, wallH - 0.3f, 0f, w + 0.5f, 0.4f, d + 0.7f, s.Trim, Surface.Stone);
            float ry = wallH + 0.1f;

            float roofTop;
            float inset = Math.Min(1.4f, Math.Min(w, d) * 0.16f);
            float mh = Math.Max(0.9f, rise - 1f);
            if (roof == RoofType.Mansard)
            {
                m.Frustum(0f, ry, 0f, w, d, mh, inset, s.RoofColor, s.RoofColor == Palette.Charcoal ? Palette.SlateRoof : Palette.Charcoal);
                roofTop = ry + mh;
            }
            else if (roof == RoofType.Hip || roof == RoofType.Gable)
            {
                mh = Math.Max(0.8f, rise - 0.8f);
                if (roof == RoofType.Hip)
                {
                    m.Hip(0f, ry, 0f, w, d, mh, s.RoofColor);
                    if (lod == 0) OtHipRidge(m, 0f, ry, 0f, w, d, mh);
                }
                else OtGableRoof(m, 0f, ry, 0f, w, d, mh, true, 0f, 0f, s.RoofColor, s.Wall, surf);
                roofTop = ry + mh * 0.5f;
            }
            else
            {
                // Flat: a set-back attic storey in place of a roof.
                float ah = Math.Max(0.7f, rise - 0.4f);
                m.Box(0f, ry, 0.2f, w - 1.4f, ah, d - 1.6f, s.Wall, surf, false);
                m.Box(0f, ry + ah, 0.2f, w - 1.1f, 0.25f, d - 1.3f, s.Trim, Surface.Stone);
                roofTop = ry + ah + 0.25f;
                if (lod == 0)
                {
                    var af = MeshData.Wall(0, 0f, 0.2f, w - 1.4f, d - 1.6f);
                    int n = Math.Max(1, Math.Min(8, (int)((w - 2f) / bayWidth)));
                    for (int i = 0; i < n; i++)
                    {
                        float u = (i + 0.5f) * af.Length / n;
                        m.Panel(af, u - 0.55f, ry + 0.15f, u + 0.55f, ry + ah * 0.85f, OtGlass, Surface.Lamp);
                    }
                }
            }

            var front = MeshData.Wall(0, 0f, 0f, w, d);
            float pw = Math.Min(w * 0.24f, 4.5f);

            if (layout == 0 && w >= 10f) // corner pavilions with tall roofs
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float cx = side * (w * 0.5f - pw * 0.5f);
                    float z = -d * 0.5f - 0.3f, pd = Math.Min(d * 0.6f, 6f);
                    m.Box(cx, fh + 0.2f, z + pd * 0.5f, pw, wallH - fh - 0.2f, pd, s.Wall, surf, false);
                    if (lod == 0) m.Box(cx, wallH - 0.05f, z + pd * 0.5f, pw + 0.3f, 0.45f, pd + 0.4f, s.Trim, Surface.Stone);
                    float tip = Math.Min(top - 0.4f, ry + Math.Max(rise * 0.95f, 2f));
                    m.Frustum(cx, wallH + 0.4f, z + pd * 0.5f, pw, pd, tip - wallH - 0.4f, Math.Min(pw, pd) * 0.34f, s.RoofColor, Palette.Charcoal);
                    if (lod == 0) OtFinial(m, cx, tip, z + pd * 0.5f, Math.Min(1f, top - tip), Palette.Bronze);
                    if (lod == 0) OtDormer(m, cx, z + 0.1f, wallH + 0.5f, Math.Min(1.4f, pw * 0.4f), Math.Min(1.5f, (tip - wallH) * 0.55f), Math.Min(pw, pd) * 0.3f, s.Trim, s.RoofColor, lod);
                }
            }
            else if (layout == 1) // centre risalit with a pediment
            {
                float cw = Math.Min(w * 0.36f, 8f);
                float z = -d * 0.5f - 0.3f;
                m.Box(0f, fh + 0.2f, z + 0.6f, cw, wallH - fh - 0.2f, 1.2f, s.Wall, surf, false);
                m.Box(0f, wallH - 0.05f, z + 0.6f, cw + 0.3f, 0.45f, 1.5f, s.Trim, Surface.Stone);
                float ph = Math.Min(top - wallH - 0.4f, cw * 0.28f + 0.4f);
                OtProfile(m, 0f, z, z + 0.6f, new[] { wallH + 0.4f, wallH + 0.4f + ph }, new[] { cw * 0.5f + 0.1f, 0f }, s.Trim, Surface.Stone, s.Trim);
                if (lod == 0)
                {
                    var pf = new Face(new P3(-cw * 0.5f, 0f, z), front.Along, front.Out, cw);
                    OtDisc(m, pf, cw * 0.5f, wallH + 0.4f + ph * 0.34f, ph * 0.22f, 8, OtGlass, Surface.Lamp, 0.05f);
                }
            }
            else // oriel columns running up the front
            {
                int n = w > 16f ? 3 : 2;
                float ow = Math.Min(w / n * 0.45f, 3f);
                for (int i = 0; i < n; i++)
                {
                    float uc = (i + 0.5f) * w / n;
                    var bf = OtBow(m, front, uc, ow, ow * 0.7f, 0.55f, fh + 0.2f, wallH - 0.3f, s.Wall, surf, s.Trim, lod == 0);
                    float tip = Math.Min(top - 0.3f, wallH + Math.Max(1.6f, rise * 0.7f));
                    OtProfile(m, uc - w * 0.5f, -d * 0.5f - 0.2f, -d * 0.5f + 0.5f, new[] { wallH + 0.1f, tip }, new[] { ow * 0.5f + 0.1f, 0f }, s.Wall, surf, s.Trim);
                    if (lod == 0)
                        for (int k = 1; k < floors; k++)
                            m.Panel(bf, bf.Length * 0.15f, k * fh + fh * 0.25f, bf.Length * 0.85f, k * fh + fh * 0.8f, OtGlass, Surface.Lamp);
                    else if (wallH - fh > 2f) m.Panel(bf, bf.Length * 0.2f, fh + 0.8f, bf.Length * 0.8f, wallH - 0.8f, OtGlass, Surface.Lamp);
                }
            }

            // Dormer row on the main roof.
            if (roof != RoofType.Flat && lod == 0)
            {
                float zd = roof == RoofType.Mansard ? -d * 0.5f + 0.15f : -d * 0.5f + d * 0.12f;
                int n = Math.Max(1, Math.Min(8, (int)(w / bayWidth)));
                for (int i = 0; i < n; i++)
                {
                    float x = -w * 0.5f + (i + 0.5f) * w / n;
                    if (layout == 0 && w >= 10f && Math.Abs(x) > w * 0.5f - pw - 0.6f) continue;
                    if (layout == 1 && Math.Abs(x) < Math.Min(w * 0.36f, 8f) * 0.5f + 0.7f) continue;
                    OtDormer(m, x, zd, ry + mh * 0.15f, 1.15f, Math.Min(1.4f, mh * 0.5f), inset, s.Trim, s.RoofColor, lod);
                }
            }

            // Party-wall chimney stacks with pots.
            if (lod > 0) chimneyCount = 2;
            for (int i = 0; i < chimneyCount; i++)
            {
                float x = -w * 0.5f + 0.5f + i * (w - 1f) / (chimneyCount - 1);
                float ch = Math.Min(top, roofTop + 1.1f);
                m.Box(x, wallH, 0.6f, 0.7f, ch - 0.35f - wallH, Math.Min(2.6f, d * 0.25f), s.Wall, surf, lod == 0);
                if (lod == 0) m.Box(x, ch - 0.35f, 0.6f, 0.4f, 0.35f, Math.Min(1.8f, d * 0.18f), Palette.ClayRoof, Surface.Matte);
            }

            if (lod > 0)
            {
                m.Panel(front, w * 0.08f, 0.7f, w * 0.92f, fh * 0.7f, OtGlass, Surface.Lamp);
                // Separate windows, as many as the skyline budget still allows: stripes read as an office block.
                int cols = w > 14f ? 4 : 3, rows = Math.Min(3, floors - 1);
                int room = (118 - (m.TriangleCount - began)) / 2;
                while (rows > 1 && rows * cols > room) rows--;
                if (rows * cols > room) cols = Math.Max(0, room);
                float z = layout == 0 && w >= 10f ? pw : w * 0.08f;
                for (int k = 0; k < rows; k++)
                    for (int i = 0; i < cols; i++)
                    {
                        float u = z + (i + 0.5f) * (w - 2f * z) / cols, half = Math.Min(0.7f, (w - 2f * z) / cols * 0.25f);
                        float y = fh * (1 + k * (floors - 1f) / rows) + fh * 0.25f;
                        var f = layout == 1 && Math.Abs(u - w * 0.5f) < Math.Min(w * 0.36f, 8f) * 0.5f
                            ? new Face(front.At(0f, 0f, 0.3f), front.Along, front.Out, w) : front;
                        m.Panel(f, u - half, y, u + half, y + fh * 0.55f, OtGlass, Surface.Lamp);
                    }
                return;
            }

            // Ground floor: a row of shop arches with an entrance.
            int shops = Math.Max(1, Math.Min(7, (int)(w / 3.2f)));
            float sw = w / shops;
            for (int i = 0; i < shops; i++)
            {
                float u = (i + 0.5f) * sw, r = Math.Min(1.25f, sw * 0.4f);
                bool door = i == shops / 2;
                float spring = fh * 0.6f - 0.14f, arch = Math.Min(r * 0.55f, fh * 0.2f);
                OtArched(m, front, u, r, 0.5f, spring, arch, 4, door ? Palette.DarkTimber : OtGlass, door ? Surface.Wood : Surface.Lamp, 0.05f);
                m.Archway(front, u, r, 0.5f, spring, arch, 0.14f, 0.3f, 4, s.Trim, Surface.Stone);
            }

            int bays = Math.Max(1, Math.Min(8, (int)((w - 0.6f) / bayWidth)));
            float bay = (w - 0.6f) / bays, ww = Math.Min(1.25f, bay * 0.5f), wh = Math.Min(1.9f, fh * 0.64f);
            float zOut = -d * 0.5f;
            for (int k = 1; k < floors; k++)
            {
                float y = k * fh + (fh - wh) * 0.45f;
                for (int b = 0; b < bays; b++)
                {
                    float u = 0.3f + (b + 0.5f) * bay, x = u - w * 0.5f;
                    float proud = 0f;
                    if (layout == 0 && w >= 10f && Math.Abs(x) > w * 0.5f - pw) proud = 0.3f;
                    else if (layout == 1 && Math.Abs(x) < Math.Min(w * 0.36f, 8f) * 0.5f) proud = 0.3f;
                    else if (layout == 2)
                    {
                        int n = w > 16f ? 3 : 2;
                        float ow = Math.Min(w / n * 0.45f, 3f);
                        bool hidden = false;
                        for (int i = 0; i < n; i++) hidden |= Math.Abs(u - (i + 0.5f) * w / n) < ow * 0.5f + ww * 0.5f + 0.1f;
                        if (hidden) continue;
                    }
                    var f = new Face(new P3(-w * 0.5f, 0f, zOut - proud), front.Along, front.Out, w);
                    OtWindow(m, f, u, y, ww, wh, s.Trim, m.TriangleCount - began < 900 ? 0 : 1);
                    if (k == 2 && m.TriangleCount - began < 900) OtProfileFlat(m, f, u, y + wh + 0.1f, ww * 0.5f + 0.2f, 0.3f, s.Trim);
                }
            }
            if (pilasters && layout != 2)
                for (int i = 0; i <= bays; i += 2)
                {
                    float u = Math.Max(0.3f, Math.Min(w - 0.3f, 0.3f + i * bay));
                    float x = u - w * 0.5f;
                    if (layout == 1 ? Math.Abs(x) < Math.Min(w * 0.36f, 8f) * 0.5f + 0.3f : Math.Abs(x) > w * 0.5f - pw - 0.3f) continue;
                    if (m.TriangleCount - began < 700) m.Panel(front, u - 0.16f, fh + 0.2f, u + 0.16f, wallH - 0.3f, s.Trim, Surface.Stone, 0.05f);
                }
            // Continuous balcony on the noble floor, or scattered ones.
            float bu0 = layout == 0 && w >= 10f ? pw + 0.1f : 0.2f, bu1 = w - bu0;
            if (balconyMode == 0 && layout != 2 && floors > 2)
            {
                if (layout == 1) // across the projecting centre only
                {
                    var f = new Face(front.At(0f, 0f, 0.3f), front.Along, front.Out, w);
                    float half = Math.Min(w * 0.36f, 8f) * 0.5f - 0.1f;
                    OtBalcony(m, f, w * 0.5f - half, w * 0.5f + half, 2 * fh, 0.55f);
                }
                else OtBalcony(m, front, bu0, bu1, 2 * fh, 0.55f);
                if (floors > 4) OtBalcony(m, front, bu0, layout == 1 ? w * 0.28f : bu1, (floors - 1) * fh, 0.45f);
            }
            else if (layout != 2)
                for (int k = 2; k < floors && k < 6; k += balconyMode)
                    for (int b = k & 1; b < Math.Min(bays, 6); b += 3)
                    {
                        float u = 0.3f + (b + 0.5f) * bay;
                        if (u - ww < bu0 || u + ww > bu1 || (layout == 1 && Math.Abs(u - w * 0.5f) < Math.Min(w * 0.36f, 8f) * 0.5f)) continue;
                        if (m.TriangleCount - began < 760) OtBalcony(m, front, u - ww * 0.8f, u + ww * 0.8f, k * fh, 0.5f);
                    }
            OtBackWindows(m, MeshData.Wall(2, 0f, 0f, w, d), fh, floors, 3f, (880 - (m.TriangleCount - began)) / 2);
        }

        // ================================================================ parish church

        static void OtParishChurch(MeshData m, BuildingSpec s, float w, float d, int lod, ref CityRandom random)
        {
            int towerPlace = random.Int(0, 2) - 1;
            int spire = random.Int(0, 3); // 0 needle, 1 onion, 2 saddleback, 3 broach pyramid
            bool transept = random.Chance(0.55);
            int bays = random.Int(3, 5);
            bool roundArch = random.Chance(0.4);

            float top = (float)s.Height;
            int wall = s.Wall, surf = OtSurface(s.Wall);
            if (surf == Surface.PaintArch && wall == Palette.Limestone) surf = Surface.Stone;

            float tw = Math.Min(Math.Min(w * 0.4f, d * 0.24f), 7f);
            float naveW = Math.Min(w * (towerPlace == 0 ? 0.68f : 0.64f), w - 1.2f);
            float naveX = towerPlace * -(w - naveW) * 0.5f * 0.6f;
            float towerX = towerPlace == 0 ? 0f : towerPlace * (w * 0.5f - tw * 0.5f - 0.1f);
            float zFront = -d * 0.5f, towerZ = zFront + tw * 0.5f + 0.15f;
            float naveZ0 = zFront + (towerPlace == 0 ? tw * 0.75f : 0.5f);
            float apseR = naveW * 0.34f;
            float naveZ1 = d * 0.5f - apseR - 0.1f;
            float naveD = naveZ1 - naveZ0, naveZ = (naveZ0 + naveZ1) * 0.5f;
            float eave = Math.Min(top * 0.3f, naveW * 0.75f);
            float ridge = Math.Min(top * 0.26f, naveW * 0.58f);

            // Nave.
            OtPlinth(m, naveX, naveZ, naveW, naveD, Palette.DarkStone);
            m.Box(naveX, 0.5f, naveZ, naveW, eave - 0.5f, naveD, wall, surf, false);
            OtGableRoof(m, naveX, eave, naveZ, naveW, naveD, ridge, false, 0.3f, 0.2f, s.RoofColor, wall, surf);

            // Apse: a half octagon with its own cone roof.
            float ah = eave * 0.82f;
            OtPrism(m, naveX, -Plinth, naveZ1, apseR, apseR, ah + Plinth, 8, wall, surf, false);
            OtPrism(m, naveX, ah, naveZ1, apseR + 0.1f, 0f, ridge * 0.75f, 8, s.RoofColor, Surface.Plastic, false);

            if (transept && naveD > 12f)
            {
                float tz = naveZ0 + naveD * 0.68f, td = Math.Min(naveW * 0.62f, naveD * 0.34f);
                float tww = Math.Min(w, 2f * (w * 0.5f - Math.Abs(naveX)));
                OtPlinth(m, naveX, tz, tww, td, Palette.DarkStone);
                m.Box(naveX, 0.5f, tz, tww, eave * 0.94f - 0.5f, td, wall, surf, false);
                OtGableRoof(m, naveX, eave * 0.94f, tz, tww, td, ridge * 0.85f, true, 0.2f, 0.05f, s.RoofColor, wall, surf);
                for (int side = -1; side <= 1; side += 2)
                {
                    var tf = side > 0 ? MeshData.Wall(1, naveX, tz, tww, td) : MeshData.Wall(3, naveX, tz, tww, td);
                    OtArched(m, tf, td * 0.5f, td * 0.18f, eave * 0.25f, eave * 0.68f, td * 0.26f, lod == 0 ? 4 : 2, OtGlass, Surface.Lamp, 0.07f);
                }
            }

            // Buttresses and lancets down both sides.
            for (int side = -1; side <= 1; side += 2)
            {
                var f = side > 0 ? MeshData.Wall(1, naveX, naveZ, naveW, naveD) : MeshData.Wall(3, naveX, naveZ, naveW, naveD);
                float step = naveD / bays;
                for (int i = 0; i < bays; i++)
                {
                    float u = (i + 0.5f) * step;
                    float z = side > 0 ? naveZ0 + u : naveZ1 - u;
                    if (transept && naveD > 12f && Math.Abs(z - (naveZ0 + naveD * 0.68f)) < Math.Min(naveW * 0.62f, naveD * 0.34f) * 0.5f + 0.6f) continue;
                    float hw = Math.Min(0.75f, step * 0.18f);
                    OtArched(m, f, u, hw, eave * 0.25f, eave * 0.66f, roundArch ? hw : hw * 2f, lod == 0 ? 4 : 2, OtGlass, Surface.Lamp, 0.06f);
                    if (lod == 0 && i < bays - 1) OtButtress(m, f, (i + 1) * step, eave * 0.82f, Math.Min(0.7f, (w - naveW) * 0.3f + 0.3f), 0.55f, s.Trim);
                }
                if (lod == 0) OtButtress(m, f, side > 0 ? 0.3f : naveD - 0.3f, eave * 0.82f, 0.6f, 0.55f, s.Trim);
            }

            // Tower.
            float shaft = top * (spire == 2 ? 0.7f : spire == 1 ? 0.56f : 0.52f);
            OtPlinth(m, towerX, towerZ, tw, tw, Palette.DarkStone);
            m.Box(towerX, 0.5f, towerZ, tw, shaft - 0.5f, tw, wall, surf, false);
            m.Box(towerX, shaft, towerZ, tw + 0.3f, 0.35f, tw + 0.3f, s.Trim, Surface.Stone);
            m.Box(towerX, shaft * 0.62f, towerZ, tw + 0.2f, 0.22f, tw + 0.2f, s.Trim, Surface.Stone);
            for (int i = 0; i < 4; i++)
            {
                if (lod > 0 && (i == 2)) continue;
                var f = MeshData.Wall(i, towerX, towerZ, tw, tw);
                OtArched(m, f, tw * 0.5f, tw * 0.17f, shaft * 0.72f, shaft - tw * 0.36f, tw * 0.22f, lod == 0 ? 4 : 2, Palette.Charcoal, Surface.Matte, 0.05f);
                if (lod == 0 && i != 2)
                {
                    float cy = shaft * 0.54f;
                    OtDisc(m, f, tw * 0.5f, cy, tw * 0.2f, 10, s.Trim, Surface.Stone, 0.05f);
                    OtDisc(m, f, tw * 0.5f, cy, tw * 0.15f, 10, Palette.Cream, Surface.PaintArch, 0.1f);
                    OtHands(m, f, tw * 0.5f, cy, tw * 0.14f, 0.14f);
                }
            }
            var tf0 = MeshData.Wall(0, towerX, towerZ, tw, tw);
            OtArched(m, tf0, tw * 0.5f, tw * 0.26f, 0.5f, Math.Min(shaft * 0.2f, 3.4f), tw * 0.34f, lod == 0 ? 6 : 2, s.Trim, Surface.Stone, 0.05f);
            if (lod == 0) OtArched(m, tf0, tw * 0.5f, tw * 0.18f, 0.5f, Math.Min(shaft * 0.2f, 3.4f), tw * 0.24f, 6, Palette.DarkTimber, Surface.Wood, 0.11f);

            OtSpire(m, towerX, towerZ, shaft + 0.35f, top, tw, spire, wall, surf, s.RoofColor, s.Trim, lod, true);

            // West front gable window when the tower stands to one side.
            if (towerPlace != 0)
            {
                var f = MeshData.Wall(0, naveX, naveZ, naveW, naveD);
                float cu = naveW * 0.5f - towerPlace * naveW * 0.08f;
                OtDisc(m, f, cu, eave * 0.82f, naveW * 0.13f, lod == 0 ? 12 : 4, OtGlass, Surface.Lamp, 0.07f);
                OtArched(m, f, cu, naveW * 0.1f, 0.5f, eave * 0.3f, naveW * 0.13f, lod == 0 ? 5 : 2, Palette.DarkTimber, Surface.Wood, 0.06f);
                if (lod == 0) OtFinial(m, naveX, eave + ridge - 0.1f, naveZ0 + 0.1f, 1.6f, s.Trim, true);
            }
        }

        // ================================================================ cathedral

        static void OtCathedral(MeshData m, BuildingSpec s, float w, float d, int lod, ref CityRandom random)
        {
            int west = random.Int(0, 2); // 0 twin spires, 1 twin square towers with pinnacles, 2 twin spires of unequal height
            int crossing = random.Int(0, 2); // 0 fleche, 1 lantern tower, 2 dome
            int bays = random.Int(4, 6);
            float shortSide = random.Chance(0.5) ? -1f : 1f;

            float top = (float)s.Height;
            int wall = s.Wall, surf = Surface.Stone, roof = s.RoofColor, trim = s.Trim;
            float tw = Math.Min(w * 0.3f, d * 0.19f);
            float zFront = -d * 0.5f + 0.35f;
            float naveW = Math.Min(w * 0.42f, w - 2f * tw + 1.2f);
            float aisleW = Math.Min(Math.Min(w * 0.74f, w - 2.4f), d * 0.5f);
            naveW = Math.Min(naveW, aisleW * 0.62f);
            float apseR = naveW * 0.5f;
            float z0 = zFront + tw * 0.55f, z1 = d * 0.5f - (aisleW * 0.5f) - 0.2f;
            if (z1 < z0 + d * 0.35f) z1 = z0 + d * 0.35f;
            float len = z1 - z0, zc = (z0 + z1) * 0.5f;
            float aisleH = top * 0.19f, naveH = top * 0.36f, ridge = top * 0.13f;

            // Aisles, clerestory and nave roof: the basilica section.
            OtPlinth(m, 0f, zc, aisleW, len, Palette.DarkStone, lod == 0);
            m.Box(0f, 0.5f, zc, aisleW, aisleH - 0.5f, len, wall, surf, false);
            float sideW = (aisleW - naveW) * 0.5f;
            for (int side = -1; side <= 1; side += 2)
                OtShedX(m, side * aisleW * 0.5f, side * naveW * 0.5f, aisleH, aisleH + sideW * 0.65f, z0, z1, roof, wall, surf);
            m.Box(0f, aisleH, zc, naveW, naveH - aisleH, len, wall, surf, false);
            m.Box(0f, naveH - 0.35f, zc, naveW + 0.5f, 0.45f, len, trim, Surface.Stone);
            OtGableRoof(m, 0f, naveH + 0.1f, zc, naveW, len, ridge, false, 0f, 0f, roof, wall, surf);

            // Transept.
            float crossZ = z0 + len * 0.66f, td = Math.Min(naveW * 0.9f, len * 0.3f);
            float tsw = w - 0.4f;
            OtPlinth(m, 0f, crossZ, tsw, td, Palette.DarkStone, lod == 0);
            m.Box(0f, 0.5f, crossZ, tsw, naveH * 0.97f - 0.5f, td, wall, surf, false);
            OtGableRoof(m, 0f, naveH * 0.97f, crossZ, tsw, td, ridge * 0.95f, true, 0.2f, 0f, roof, wall, surf);
            for (int side = -1; side <= 1; side += 2)
            {
                var tf = side > 0 ? MeshData.Wall(1, 0f, crossZ, tsw, td) : MeshData.Wall(3, 0f, crossZ, tsw, td);
                OtDisc(m, tf, td * 0.5f, naveH * 0.68f, td * 0.25f, lod == 0 ? 12 : 5, OtGlass, Surface.Lamp, 0.07f);
                OtArched(m, tf, td * 0.5f, td * 0.16f, 0.5f, naveH * 0.2f, td * 0.22f, lod == 0 ? 5 : 2, Palette.DarkTimber, Surface.Wood, 0.06f);
                if (lod == 0)
                    for (int k = -1; k <= 1; k += 2)
                        OtPinnacle(m, side * (tsw * 0.5f - 0.35f), naveH * 0.97f - 1f, crossZ + k * (td * 0.5f - 0.35f), 0.55f, top * 0.09f, wall, trim);
            }

            int apseSides = lod == 0 ? 10 : 6;
            // Apse with a ring of chapels.
            OtPrism(m, 0f, -Plinth, z1, aisleW * 0.5f, aisleW * 0.5f, aisleH * 0.9f + Plinth, apseSides, wall, surf, false);
            OtPrism(m, 0f, aisleH * 0.9f, z1, aisleW * 0.5f + 0.1f, apseR, sideW * 0.55f, apseSides, roof, Surface.Plastic, false);
            OtPrism(m, 0f, aisleH, z1, apseR, apseR, naveH - aisleH, apseSides, wall, surf, false);
            OtPrism(m, 0f, naveH, z1, apseR + 0.2f, 0f, ridge * 1.02f, apseSides, roof, Surface.Plastic, false);
            for (int i = -2; i <= 2 && lod == 0; i++)
            {
                double a = i * Math.PI * 2 / 10;
                var o = new P3((float)Math.Sin(a), 0f, (float)Math.Cos(a));
                var along = new P3(-o.Z, 0f, o.X);
                float rad = apseR * 0.951f, fl = apseR * 0.618f;
                var af = new Face(new P3(0f, 0f, z1) + o * rad - along * (fl * 0.5f), along, o, fl);
                OtArched(m, af, fl * 0.5f, fl * 0.2f, aisleH + sideW * 0.6f, naveH - fl * 0.6f, fl * 0.4f, lod == 0 ? 4 : 2, OtGlass, Surface.Lamp, 0.07f);
                if (lod == 0)
                {
                    float rad2 = aisleW * 0.5f * 0.951f, fl2 = aisleW * 0.5f * 0.618f;
                    var lf = new Face(new P3(0f, 0f, z1) + o * rad2 - along * (fl2 * 0.5f), along, o, fl2);
                    OtArched(m, lf, fl2 * 0.5f, fl2 * 0.18f, aisleH * 0.25f, aisleH * 0.6f, fl2 * 0.28f, 4, OtGlass, Surface.Lamp, 0.07f);
                }
            }

            // Side windows, buttresses with flyers and pinnacles.
            float step = len / bays;
            for (int side = -1; side <= 1; side += 2)
            {
                var low = side > 0 ? MeshData.Wall(1, 0f, zc, aisleW, len) : MeshData.Wall(3, 0f, zc, aisleW, len);
                var high = side > 0 ? MeshData.Wall(1, 0f, zc, naveW, len) : MeshData.Wall(3, 0f, zc, naveW, len);
                for (int i = 0; i <= bays; i++)
                {
                    float u = (i + 0.5f) * step, z = side > 0 ? z0 + u : z1 - u;
                    bool cross = Math.Abs(z - crossZ) < td * 0.5f + step * 0.25f;
                    if (!cross && i < bays)
                    {
                        float hw = Math.Min(1.1f, step * 0.24f);
                        if (lod == 0) OtArched(m, low, u, hw, aisleH * 0.25f, aisleH * 0.64f, hw * 1.6f, lod == 0 ? 4 : 2, OtGlass, Surface.Lamp, 0.07f);
                        if (lod == 0 || i % 2 == 0) OtArched(m, high, u, hw, aisleH + sideW * 0.65f + 0.4f, naveH - hw * 2.2f, hw * 1.4f, lod == 0 ? 4 : 2, OtGlass, Surface.Lamp, 0.07f);
                    }
                    float bz = z0 + i * step + step * 0.04f;
                    if (lod > 0 || i == 0 || Math.Abs(bz - crossZ) < td * 0.5f + 0.6f) continue;
                    float x = side * (aisleW * 0.5f + 0.35f);
                    {
                        if (i == bays) bz = z1 - 0.4f;
                        m.Box(x, -Plinth, bz, 0.9f, aisleH * 1.25f + Plinth, 0.8f, wall, surf, false);
                        OtPinnacle(m, x, aisleH * 1.25f, bz, 0.75f, top * 0.085f, wall, trim);
                        OtFlyer(m, x, aisleH * 1.22f, side * naveW * 0.5f, naveH - 1.4f, bz, 0.45f, trim);
                    }
                }
            }

            // West front: twin towers, portals, rose window and gable.
            float shaft = top * (west == 1 ? 0.76f : 0.56f);
            float towerX = w * 0.5f - tw * 0.5f - 0.25f;
            float towerZ = zFront + tw * 0.5f;
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * towerX;
                float sh = shaft, tip = top;
                if (west == 2 && side == shortSide) { sh = shaft * 0.86f; tip = top * 0.84f; }
                OtPlinth(m, x, towerZ, tw, tw, Palette.DarkStone, lod == 0);
                m.Box(x, 0.5f, towerZ, tw, sh - 0.5f, tw, wall, surf, false);
                m.Box(x, sh, towerZ, tw + 0.4f, 0.5f, tw + 0.4f, trim, Surface.Stone);
                if (lod == 0) m.Box(x, sh * 0.62f, towerZ, tw + 0.3f, 0.35f, tw + 0.3f, trim, Surface.Stone);
                for (int i = 0; i < 4; i++)
                {
                    if (lod > 0 && (i == 2)) continue;
                    var f = MeshData.Wall(i, x, towerZ, tw, tw);
                    if (lod > 0)
                    {
                        OtArched(m, f, tw * 0.5f, tw * 0.2f, sh * 0.68f, sh - tw * 0.42f, tw * 0.3f, 2, Palette.Charcoal, Surface.Matte, 0.07f);
                        continue;
                    }
                    for (int k = -1; k <= 1; k += 2)
                        OtArched(m, f, tw * (0.5f + k * 0.18f), tw * 0.11f, sh * 0.66f, sh - tw * 0.34f, tw * 0.2f, 4, Palette.Charcoal, Surface.Matte, 0.07f);
                    OtArched(m, f, tw * 0.5f, tw * 0.14f, sh * 0.36f, sh * 0.54f, tw * 0.2f, 4, OtGlass, Surface.Lamp, 0.07f);
                }
                var ff = MeshData.Wall(0, x, towerZ, tw, tw);
                OtPortal(m, ff, tw * 0.5f, tw * 0.28f, aisleH * 0.42f, trim, lod);
                if (lod == 0)
                    for (int k = -1; k <= 1; k += 2)
                        m.Ledge(ff, k < 0 ? 0f : tw - 0.6f, 0.5f, k < 0 ? 0.6f : tw, sh * 0.62f, 0.3f, trim, Surface.Stone);

                float cy = sh + 0.5f;
                if (west == 1)
                {
                    for (int a = -1; a <= 1; a += 2)
                        for (int b = -1; b <= (lod == 0 ? 1 : -1); b += 2)
                            OtPinnacle(m, x + a * (tw * 0.5f - 0.4f), cy, towerZ + b * (tw * 0.5f - 0.4f), 0.75f, top - cy, wall, trim);
                    if (lod == 0) m.Box(x, cy, towerZ, tw * 0.72f, 1f, tw * 0.72f, wall, surf);
                    OtPrism(m, x, cy + 1f, towerZ, tw * 0.5f, 0f, (top - cy) * 0.5f, 4, roof, Surface.Plastic, false);
                }
                else
                {
                    float drum = (tip - cy) * 0.14f;
                    OtPrism(m, x, cy, towerZ, tw * 0.52f, tw * 0.52f, drum, 8, wall, surf, lod == 0);
                    OtPrism(m, x, cy + drum, towerZ, tw * 0.5f, 0f, tip - cy - drum - 1.6f, 8, roof, Surface.Metal, false);
                    for (int a = -1; a <= 1; a += 2)
                        for (int b = -1; b <= (lod == 0 ? 1 : -1); b += 2)
                            OtPinnacle(m, x + a * (tw * 0.5f - 0.35f), cy, towerZ + b * (tw * 0.5f - 0.35f), 0.7f, (tip - cy) * 0.3f, wall, trim);
                    if (lod == 0) OtFinial(m, x, tip - 1.9f, towerZ, 1.9f, Palette.Bronze, true);
                }
            }

            // Centre of the west front.
            float cw = w - 2f * tw - 0.3f;
            if (cw > 2f)
            {
                float fz = zFront + 0.3f;
                m.Box(0f, -Plinth, fz + tw * 0.25f, cw, naveH + 0.1f + Plinth, tw * 0.5f, wall, surf, false);
                OtProfile(m, 0f, fz, fz + 0.8f, new[] { naveH + 0.1f, naveH + 0.1f + ridge * 1.18f }, new[] { cw * 0.5f, 0f }, wall, surf, trim);
                var cf = new Face(new P3(-cw * 0.5f, 0f, fz), new P3(1f, 0f, 0f), new P3(0f, 0f, -1f), cw);
                float rr = Math.Min(cw * 0.36f, naveH * 0.17f);
                float ry = naveH * 0.68f;
                OtDisc(m, cf, cw * 0.5f, ry, rr + 0.45f, lod == 0 ? 16 : 6, trim, Surface.Stone, 0.07f);
                OtDisc(m, cf, cw * 0.5f, ry, rr, lod == 0 ? 16 : 6, OtGlass, Surface.Lamp, 0.13f);
                OtPortal(m, cf, cw * 0.5f, Math.Min(cw * 0.3f, 3f), aisleH * 0.55f, trim, lod);
                m.Ledge(cf, 0f, naveH * 0.44f, cw, naveH * 0.44f + 0.45f, 0.3f, trim, Surface.Stone);
                if (lod == 0)
                {
                    int niches = Math.Max(3, (int)(cw / 1.3f));
                    for (int i = 0; i < niches; i++)
                    {
                        float u = (i + 0.5f) * cw / niches;
                        OtArched(m, cf, u, cw / niches * 0.28f, naveH * 0.45f + 0.5f, naveH * 0.45f + 1.6f, cw / niches * 0.3f, 2, Palette.DarkStone, Surface.Stone, 0.07f);
                    }
                    OtFinial(m, 0f, naveH + ridge * 1.15f, fz + 0.3f, 2.2f, trim, true);
                }
            }

            // Crossing feature.
            float cyy = naveH + ridge * 0.55f;
            float cr = naveW * 0.34f;
            if (crossing == 0)
            {
                OtPrism(m, 0f, cyy, crossZ, cr * 0.5f, cr * 0.5f, top * 0.1f, 8, wall, surf);
                OtPrism(m, 0f, cyy + top * 0.1f, crossZ, cr * 0.55f, 0f, top * 0.3f, 8, roof, Surface.Metal, false);
            }
            else if (crossing == 1)
            {
                float hh = top * 0.66f - cyy + 3f;
                hh = Math.Max(3f, hh);
                m.Box(0f, cyy - 2f, crossZ, naveW * 0.82f, hh + 2f, naveW * 0.82f, wall, surf, false);
                m.Box(0f, cyy + hh, crossZ, naveW * 0.82f + 0.4f, 0.45f, naveW * 0.82f + 0.4f, trim, Surface.Stone);
                for (int i = 0; i < 4; i++)
                {
                    var f = MeshData.Wall(i, 0f, crossZ, naveW * 0.82f, naveW * 0.82f);
                    OtArched(m, f, f.Length * 0.5f, f.Length * 0.18f, cyy + hh * 0.35f, cyy + hh * 0.66f, f.Length * 0.2f, lod == 0 ? 4 : 2, OtGlass, Surface.Lamp, 0.07f);
                }
                OtPrism(m, 0f, cyy + hh + 0.45f, crossZ, naveW * 0.56f, 0f, top * 0.13f, 4, roof, Surface.Plastic, false);
            }
            else
            {
                float dr = naveW * 0.46f;
                OtPrism(m, 0f, cyy - 2f, crossZ, dr, dr, top * 0.1f + 2f, 10, wall, surf);
                OtPrism(m, 0f, cyy + top * 0.1f, crossZ, dr + 0.2f, dr + 0.2f, 0.4f, 10, trim, Surface.Stone);
                OtDome(m, 0f, cyy + top * 0.1f + 0.4f, crossZ, dr, top * 0.13f, lod == 0 ? 10 : 8, lod == 0 ? 4 : 2, roof);
                OtPrism(m, 0f, cyy + top * 0.23f, crossZ, dr * 0.2f, dr * 0.2f, top * 0.05f, 6, wall, surf);
                OtPrism(m, 0f, cyy + top * 0.28f, crossZ, dr * 0.25f, 0f, top * 0.05f, 6, roof, Surface.Metal, false);
            }
        }

        // ================================================================ town hall

        static void OtTownHall(MeshData m, BuildingSpec s, float w, float d, int lod, ref CityRandom random)
        {
            int towerTop = random.Int(0, 2); // 0 copper dome with lantern, 1 spire with corner turrets, 2 tall pyramid belfry
            int gable = random.Int(0, 2);    // 0 pediment, 1 stepped, 2 curved
            int turrets = random.Int(0, 1);
            int bayPick = random.Int(0, 1);

            float top = (float)s.Height;
            int wall = s.Wall, surf = OtSurface(s.Wall), roof = s.RoofColor, trim = s.Trim;
            float eave = top * 0.36f;
            float roofH = Math.Min(top * 0.18f, d * 0.34f);
            float bodyD = d - 1.4f, bz = 0.3f;
            float ground = eave * 0.36f;
            int baseColor = Palette.Limestone == wall ? Palette.Ashlar : Palette.Limestone;

            OtPlinth(m, 0f, bz, w - 0.4f, bodyD, Palette.DarkStone);
            m.Box(0f, 0.5f, bz, w - 0.4f, ground - 0.5f, bodyD, baseColor, Surface.Stone, false);
            m.Box(0f, ground, bz, w - 0.4f, eave - ground, bodyD, wall, surf, false);
            m.Box(0f, ground - 0.2f, bz, w - 0.1f, 0.4f, bodyD + 0.3f, trim, Surface.Stone);
            m.Box(0f, eave - 0.3f, bz, w, 0.55f, bodyD + 0.45f, trim, Surface.Stone);
            m.Hip(0f, eave + 0.25f, bz, w - 0.4f, bodyD, roofH, roof);

            // Central risalit and its gable.
            float cw = Math.Min(w * 0.34f, 12f);
            float cz0 = -d * 0.5f + 0.1f;
            float ceave = eave + top * 0.06f;
            m.Box(0f, -Plinth, cz0 + 1.2f, cw, ceave + Plinth, 2.4f, wall, surf, false);
            m.Box(0f, ceave - 0.2f, cz0 + 1.2f, cw + 0.3f, 0.45f, 2.6f, trim, Surface.Stone);
            float gh = Math.Min(top * 0.15f, cw * 0.55f);
            float gy = ceave + 0.25f;
            OtGableRoof(m, 0f, gy, (cz0 + bz) * 0.5f + 0.4f, cw, bz - cz0, gh * 0.82f, false, 0f, 0f, roof, wall, surf);
            if (gable == 0) OtProfile(m, 0f, cz0 - 0.1f, cz0 + 0.55f, new[] { gy, gy + gh }, new[] { cw * 0.5f + 0.2f, 0f }, trim, Surface.Stone, trim);
            else if (gable == 1) OtStepGable(m, 0f, cz0 - 0.05f, gy, cw, gh, lod == 0 ? 4 : 2, wall, surf, trim);
            else OtProfile(m, 0f, cz0 - 0.1f, cz0 + 0.55f, new[] { gy, gy + gh * 0.3f, gy + gh * 0.72f, gy + gh * 0.82f, gy + gh },
                           new[] { cw * 0.5f, cw * 0.33f, cw * 0.2f, cw * 0.23f, 0f }, wall, surf, trim);
            var cf = new Face(new P3(-cw * 0.5f, 0f, cz0), new P3(1f, 0f, 0f), new P3(0f, 0f, -1f), cw);

            // Main tower rising through the roof behind the gable.
            float tw = Math.Min(Math.Min(w * 0.2f, d * 0.34f), 7f);
            float tz = -d * 0.5f + tw * 0.5f + 2.2f;
            float shaft = top * 0.68f;
            m.Box(0f, eave, tz, tw, shaft - eave, tw, wall, surf, false);
            m.Box(0f, shaft, tz, tw + 0.6f, 0.5f, tw + 0.6f, trim, Surface.Stone);
            for (int i = 0; i < 4; i++)
            {
                var f = MeshData.Wall(i, 0f, tz, tw, tw);
                float cy = shaft - tw * 0.42f;
                OtDisc(m, f, tw * 0.5f, cy, tw * 0.33f, lod == 0 ? 12 : 6, trim, Surface.Stone, 0.07f);
                OtDisc(m, f, tw * 0.5f, cy, tw * 0.26f, lod == 0 ? 12 : 6, Palette.Cream, Surface.PaintArch, 0.13f);
                if (lod == 0)
                {
                    OtHands(m, f, tw * 0.5f, cy, tw * 0.24f, 0.17f);
                    OtArched(m, f, tw * 0.3f, tw * 0.1f, shaft - tw * 1.55f, shaft - tw * 0.95f, tw * 0.1f, 3, OtGlass, Surface.Lamp, 0.07f);
                    OtArched(m, f, tw * 0.7f, tw * 0.1f, shaft - tw * 1.55f, shaft - tw * 0.95f, tw * 0.1f, 3, OtGlass, Surface.Lamp, 0.07f);
                }
            }
            float cap = shaft + 0.5f, room = top - cap;
            if (towerTop == 0)
            {
                float r = tw * 0.46f;
                OtPrism(m, 0f, cap, tz, r, r, room * 0.18f, 8, wall, surf);
                OtPrism(m, 0f, cap + room * 0.18f, tz, r + 0.25f, r + 0.25f, 0.3f, 8, trim, Surface.Stone);
                OtDome(m, 0f, cap + room * 0.18f + 0.3f, tz, r, room * 0.38f, 8, lod == 0 ? 4 : 2, roof);
                OtPrism(m, 0f, cap + room * 0.52f, tz, r * 0.3f, r * 0.3f, room * 0.18f, 6, wall, surf);
                OtPrism(m, 0f, cap + room * 0.7f, tz, r * 0.4f, 0f, room * 0.2f, 6, roof, Surface.Metal, false);
                OtFinial(m, 0f, top - room * 0.14f, tz, room * 0.14f, Palette.Bronze);
            }
            else if (towerTop == 1)
            {
                OtPrism(m, 0f, cap, tz, tw * 0.48f, tw * 0.3f, room * 0.3f, 8, roof, Surface.Metal);
                OtPrism(m, 0f, cap + room * 0.3f, tz, tw * 0.22f, tw * 0.22f, room * 0.2f, 8, wall, surf);
                OtPrism(m, 0f, cap + room * 0.5f, tz, tw * 0.34f, 0f, room * 0.45f, 8, roof, Surface.Metal, false);
                for (int a = -1; a <= 1; a += 2)
                    for (int b = -1; b <= 1; b += 2)
                        OtPinnacle(m, a * tw * 0.5f, cap, tz + b * tw * 0.5f, 0.8f, room * 0.45f, wall, roof);
                OtFinial(m, 0f, top - room * 0.1f, tz, room * 0.1f, Palette.Bronze);
            }
            else
            {
                float bw = tw * 0.82f;
                m.Box(0f, cap, tz, bw, room * 0.25f, bw, wall, surf, false);
                for (int i = 0; i < 4; i++)
                    OtArched(m, MeshData.Wall(i, 0f, tz, bw, bw), bw * 0.5f, bw * 0.24f, cap + 0.3f, cap + room * 0.14f, bw * 0.24f, lod == 0 ? 4 : 2, Palette.Charcoal, Surface.Matte, 0.07f);
                m.Box(0f, cap + room * 0.25f, tz, bw + 0.5f, 0.35f, bw + 0.5f, trim, Surface.Stone);
                OtPrism(m, 0f, cap + room * 0.25f + 0.35f, tz, bw * 0.75f, 0f, room * 0.62f, 4, roof, Surface.Plastic, false);
                OtFinial(m, 0f, top - room * 0.18f, tz, room * 0.18f, Palette.Bronze);
            }

            // Corner turrets.
            float tr = Math.Min(1.7f, w * 0.06f);
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * (w * 0.5f - tr * 0.85f), z = -d * 0.5f + tr * 0.85f;
                float th = eave + top * (turrets == 0 ? 0.08f : 0.03f);
                OtPrism(m, x, -Plinth, z, tr, tr, th + Plinth, 8, wall, surf, false);
                OtPrism(m, x, th, z, tr + 0.2f, tr + 0.2f, 0.35f, 8, trim, Surface.Stone);
                if (turrets == 0) OtPrism(m, x, th + 0.35f, z, tr + 0.1f, 0f, top * 0.17f, 8, roof, Surface.Metal, false);
                else OtDome(m, x, th + 0.35f, z, tr, tr * 1.5f, 8, lod == 0 ? 3 : 2, roof);
                if (lod == 0)
                {
                    var tf = new Face(new P3(x - tr * 0.38f, 0f, z - tr * 0.924f), new P3(1f, 0f, 0f), new P3(0f, 0f, -1f), tr * 0.76f);
                    for (int k = 0; k < 3; k++)
                        m.Panel(tf, tr * 0.18f, ground + 0.8f + k * (eave - ground) * 0.31f, tr * 0.58f, ground + 0.8f + k * (eave - ground) * 0.31f + (eave - ground) * 0.2f, OtGlass, Surface.Lamp);
                }
            }

            // Arcaded ground floor and tall windows above, in the wings and the centre.
            var front = new Face(new P3(-w * 0.5f, 0f, -d * 0.5f + 1f), new P3(1f, 0f, 0f), new P3(0f, 0f, -1f), w);
            float wing0 = tr * 1.8f, wing1 = w * 0.5f - cw * 0.5f - 0.2f;
            int n = Math.Max(1, Math.Min(5, (int)((wing1 - wing0) / (bayPick == 0 ? 2.4f : 3f))));
            float step = (wing1 - wing0) / n;
            float wy0 = ground + (eave - ground) * 0.14f, wys = ground + (eave - ground) * 0.56f, wr = Math.Min(0.8f, step * 0.3f);
            for (int side = 0; side < 2; side++)
                for (int i = 0; i < n && step > 0.6f; i++)
                {
                    float u = wing0 + (i + 0.5f) * step;
                    if (side == 1) u = w - u;
                    if (lod > 0)
                    {
                        if (i % 2 == 0) m.Panel(front, u - wr, wy0, u + wr, eave - 1.2f, OtGlass, Surface.Lamp);
                        continue;
                    }
                    OtArched(m, front, u, step * 0.38f, 0.5f, ground * 0.62f, step * 0.34f, 5, Palette.Charcoal, Surface.Matte, 0.05f);
                    OtArched(m, front, u, wr + 0.18f, wy0 - 0.15f, wys, wr + 0.18f, 5, trim, Surface.Stone, 0.05f);
                    OtArched(m, front, u, wr, wy0, wys, wr, 5, OtGlass, Surface.Lamp, 0.11f);
                    m.Panel(front, u - wr, eave - (eave - ground) * 0.2f, u + wr, eave - 0.55f, OtGlass, Surface.Lamp, 0.05f);
                }
            float cr = Math.Min(1.25f, cw / 3f * 0.34f);
            for (int i = 0; i < 3; i++)
            {
                float u = (i + 0.5f) * cw / 3f;
                OtArched(m, cf, u, cw / 3f * 0.36f, 0.5f, ground * 0.62f, cw / 3f * 0.34f, lod == 0 ? 6 : 2, Palette.Charcoal, Surface.Matte, 0.05f);
                if (lod == 0)
                {
                    OtArched(m, cf, u, cr + 0.2f, wy0 - 0.2f, wys + 0.5f, cr + 0.2f, 6, trim, Surface.Stone, 0.05f);
                }
                OtArched(m, cf, u, cr, wy0, wys + 0.5f, cr, lod == 0 ? 6 : 2, OtGlass, Surface.Lamp, 0.11f);
            }
            if (lod == 0)
            {
                OtBalcony(m, cf, 0.2f, cw - 0.2f, ground + 0.15f, 0.55f);
                for (int i = 0; i <= 3; i++)
                {
                    float u = Math.Max(0.25f, Math.Min(cw - 0.25f, i * cw / 3f));
                    m.Ledge(cf, u - 0.22f, ground + 0.2f, u + 0.22f, ceave - 0.2f, 0.18f, trim, Surface.Stone);
                }
                OtDisc(m, cf, cw * 0.5f, gy + gh * 0.3f, gh * 0.14f, 10, OtGlass, Surface.Lamp, 0.16f);
                // Dormers on the main roof.
                int nd = Math.Max(1, (int)((wing1 - wing0) / 3.5f));
                for (int side = -1; side <= 1; side += 2)
                    for (int i = 0; i < nd; i++)
                    {
                        float x = side * (cw * 0.5f + 1.2f + i * 3f);
                        if (Math.Abs(x) > w * 0.5f - tr * 2f - 0.8f) continue;
                        OtDormer(m, x, -d * 0.5f + 1.7f, eave + 0.5f, 1.2f, Math.Min(1.6f, roofH * 0.35f), bodyD * 0.18f, wall, roof, 0);
                    }
                var back = MeshData.Wall(2, 0f, bz, w - 0.4f, bodyD);
                int nb = Math.Max(2, Math.Min(10, (int)(w / 3f)));
                for (int k = 0; k < 2; k++)
                    for (int i = 0; i < nb; i++)
                    {
                        float u = (i + 0.5f) * back.Length / nb;
                        m.Panel(back, u - 0.6f, ground + 0.7f + k * (eave - ground) * 0.45f, u + 0.6f, ground + 0.7f + k * (eave - ground) * 0.45f + (eave - ground) * 0.3f, OtGlass, Surface.Lamp);
                    }
                for (int side = 1; side <= 3; side += 2)
                {
                    var f = MeshData.Wall(side, 0f, bz, w - 0.4f, bodyD);
                    for (int i = 0; i < 3; i++)
                    {
                        float u = (i + 0.5f) * f.Length / 3f;
                        OtArched(m, f, u, 0.75f, wy0, wys, 0.75f, 4, OtGlass, Surface.Lamp, 0.06f);
                    }
                }
            }
        }

        // ================================================================ clock tower

        static void OtClockTower(MeshData m, BuildingSpec s, float w, float d, int lod, ref CityRandom random)
        {
            int crown = random.Int(0, 3); // 0 needle with turrets, 1 onion, 2 saddleback gable, 3 pyramid
            int belfryStyle = random.Int(0, 1);
            bool quoins = random.Chance(0.6);

            float top = (float)s.Height;
            float side = Math.Min(Math.Min(w, d), top * 0.3f);
            int wall = s.Wall, surf = OtSurface(s.Wall), roof = s.RoofColor, trim = s.Trim;
            float tw = side * 0.8f;
            float baseH = top * 0.14f;
            float shaftTop = top * 0.52f;
            float clockTop = shaftTop + tw * 0.88f;
            float belfryTop = Math.Min(top * 0.76f, clockTop + Math.Max(2f, top * 0.12f));

            OtPlinth(m, 0f, 0f, side * 0.98f, side * 0.98f, Palette.DarkStone);
            m.Box(0f, 0.5f, 0f, side * 0.95f, baseH - 0.5f, side * 0.95f, Palette.Limestone, Surface.Stone, false);
            m.Box(0f, baseH, 0f, side, 0.4f, side, trim, Surface.Stone);
            m.Box(0f, baseH + 0.4f, 0f, tw, shaftTop - baseH - 0.4f, tw, wall, surf, false);
            m.Box(0f, shaftTop, 0f, side * 0.96f, 0.35f, side * 0.96f, trim, Surface.Stone);
            float cw = side * 0.86f;
            m.Box(0f, shaftTop + 0.35f, 0f, cw, clockTop - shaftTop - 0.35f, cw, wall, surf, false);
            m.Box(0f, clockTop, 0f, side, 0.35f, side, trim, Surface.Stone);
            float bw = tw * 0.9f;
            m.Box(0f, clockTop + 0.35f, 0f, bw, belfryTop - clockTop - 0.35f, bw, wall, surf, false);
            m.Box(0f, belfryTop, 0f, side * 0.98f, 0.4f, side * 0.98f, trim, Surface.Stone);

            float cy = (shaftTop + 0.35f + clockTop) * 0.5f;
            float r = Math.Min(cw * 0.4f, (clockTop - shaftTop) * 0.44f);
            for (int i = 0; i < 4; i++)
            {
                var cf = MeshData.Wall(i, 0f, 0f, cw, cw);
                OtDisc(m, cf, cw * 0.5f, cy, r, lod == 0 ? 16 : 6, Palette.DarkStone, Surface.Stone, 0.07f);
                OtDisc(m, cf, cw * 0.5f, cy, r * 0.82f, lod == 0 ? 16 : 6, Palette.Cream, Surface.PaintArch, 0.13f);
                if (lod == 0 || i == 0) OtHands(m, cf, cw * 0.5f, cy, r * 0.78f, 0.18f);

                var bf = MeshData.Wall(i, 0f, 0f, bw, bw);
                float by0 = clockTop + 0.8f, bh = belfryTop - by0 - 0.3f;
                if (lod > 0) m.Panel(bf, bw * 0.2f, by0, bw * 0.8f, by0 + bh * 0.8f, Palette.Charcoal, Surface.Matte);
                else if (belfryStyle == 0)
                    for (int k = -1; k <= 1; k += 2)
                        OtArched(m, bf, bw * (0.5f + k * 0.2f), bw * 0.13f, by0, by0 + bh - bw * 0.2f, bw * 0.16f, 4, Palette.Charcoal, Surface.Matte, 0.06f);
                else OtArched(m, bf, bw * 0.5f, bw * 0.28f, by0, by0 + bh - bw * 0.3f, bw * 0.28f, 7, Palette.Charcoal, Surface.Matte, 0.06f);

                if (lod == 0)
                {
                    var sf = MeshData.Wall(i, 0f, 0f, tw, tw);
                    for (int k = 0; k < 3; k++)
                    {
                        float y = baseH + 0.4f + (shaftTop - baseH - 0.4f) * (k + 0.3f) / 3f;
                        OtArched(m, sf, tw * 0.5f, tw * 0.07f, y, y + (shaftTop - baseH) * 0.12f, tw * 0.09f, 3, OtGlass, Surface.Lamp, 0.06f);
                    }
                    if (quoins)
                    {
                        m.Panel(sf, 0.02f, baseH + 0.4f, tw * 0.12f, shaftTop, trim, Surface.Stone, 0.05f);
                        m.Panel(sf, tw * 0.88f, baseH + 0.4f, tw - 0.02f, shaftTop, trim, Surface.Stone, 0.05f);
                    }
                }
            }
            var door = MeshData.Wall(0, 0f, 0f, side * 0.95f, side * 0.95f);
            OtPortal(m, door, side * 0.475f, side * 0.22f, baseH * 0.5f, trim, lod);

            OtSpire(m, 0f, 0f, belfryTop + 0.4f, top, side * 0.92f, crown == 3 ? 3 : crown, wall, surf, roof, trim, lod);
        }

        // ================================================================ opera house

        static void OtOperaHouse(MeshData m, BuildingSpec s, float w, float d, int lod, ref CityRandom random)
        {
            int crown = random.Int(0, 1);   // 0 dome over the auditorium, 1 barrel vault
            int columns = random.Int(3, 4) * 2;
            bool pavilions = random.Chance(0.65);
            int statues = random.Int(0, 1);

            float top = (float)s.Height;
            int wall = s.Wall, surf = OtSurface(s.Wall), roof = s.RoofColor, trim = s.Trim;
            float eave = top * 0.44f;
            float ground = eave * 0.34f;
            float porch = Math.Min(2.6f, d * 0.1f);
            float zf = -d * 0.5f + porch;          // face of the main body
            float flyD = d * 0.26f, flyZ = d * 0.5f - flyD * 0.5f - 0.2f;
            float bodyZ1 = d * 0.5f - 0.2f;
            float bodyD = bodyZ1 - zf, bodyZ = (zf + bodyZ1) * 0.5f;
            float bodyW = w - 2.4f;
            int baseColor = wall == Palette.Ashlar ? Palette.Limestone : Palette.Ashlar;

            OtPlinth(m, 0f, bodyZ, bodyW, bodyD, Palette.DarkStone);
            m.Box(0f, 0.5f, bodyZ, bodyW, ground - 0.5f, bodyD, baseColor, Surface.Stone, false);
            m.Box(0f, ground, bodyZ, bodyW, eave - ground, bodyD, wall, surf, false);
            m.Box(0f, eave - 0.3f, bodyZ, bodyW + 0.6f, 0.6f, bodyD + 0.5f, trim, Surface.Stone);
            m.Box(0f, eave + 0.3f, bodyZ, bodyW - 0.6f, 1.1f, bodyD - 0.6f, wall, surf);

            // Fly tower: the tall stage house at the back.
            float flyW = w * 0.62f, flyTop = top * 0.74f;
            m.Box(0f, eave, flyZ, flyW, flyTop - eave, flyD, wall, surf, false);
            m.Box(0f, flyTop - 0.25f, flyZ, flyW + 0.5f, 0.45f, flyD + 0.3f, trim, Surface.Stone);
            OtGableRoof(m, 0f, flyTop + 0.2f, flyZ, flyW, flyD, Math.Min(top * 0.14f, flyD * 0.45f), true, 0.1f, 0f, roof, wall, surf);

            // Auditorium crown.
            float az = zf + (flyZ - flyD * 0.5f - zf) * 0.55f;
            float space = flyZ - flyD * 0.5f - zf;
            float ar = Math.Max(2f, Math.Min(w * 0.3f, space * 0.5f));
            float drumTop = eave + 1.4f + top * 0.1f;
            if (crown == 0)
            {
                OtPrism(m, 0f, eave + 1.4f, az, ar, ar, drumTop - eave - 1.4f, 12, wall, surf);
                OtPrism(m, 0f, drumTop, az, ar + 0.3f, ar + 0.3f, 0.45f, 12, trim, Surface.Stone);
                float dh = Math.Min(top - drumTop - 3.4f, ar * 0.95f);
                OtDome(m, 0f, drumTop + 0.45f, az, ar, dh, 12, lod == 0 ? 4 : 2, roof);
                float ly = drumTop + 0.45f + dh - 0.4f;
                OtPrism(m, 0f, ly, az, ar * 0.18f, ar * 0.18f, 1.6f, 8, trim, Surface.Stone);
                OtPrism(m, 0f, ly + 1.6f, az, ar * 0.24f, 0f, Math.Min(1.8f, top - ly - 1.6f), 8, roof, Surface.Metal, false);
                if (lod == 0)
                    for (int i = 0; i < 12; i++)
                    {
                        double a = i * Math.PI * 2 / 12;
                        var o = new P3((float)Math.Sin(a), 0f, (float)Math.Cos(a));
                        var along = new P3(-o.Z, 0f, o.X);
                        float fl = ar * 0.5176f;
                        var f = new Face(new P3(0f, 0f, az) + o * (ar * 0.9659f) - along * (fl * 0.5f), along, o, fl);
                        OtDisc(m, f, fl * 0.5f, (eave + 1.4f + drumTop) * 0.5f, Math.Min(fl * 0.3f, top * 0.03f), 8, OtGlass, Surface.Lamp, 0.06f);
                    }
            }
            else
            {
                float vw = ar * 1.9f, vl = Math.Max(4f, space - 0.6f);
                float vy = eave + 1.4f, vh = Math.Min(top - vy - 2.2f, vw * 0.42f);
                float vz = zf + 0.3f + vl * 0.5f;
                OtVault(m, 0f, vy, vz, vw, vl, vh, lod == 0 ? 8 : 4, roof, wall, surf);
                m.Box(0f, vy + vh - 0.15f, vz, 0.8f, 0.5f, vl * 0.7f, trim, Surface.Stone);
                if (lod == 0)
                {
                    var f = new Face(new P3(-vw * 0.5f, 0f, vz - vl * 0.5f), new P3(1f, 0f, 0f), new P3(0f, 0f, -1f), vw);
                    OtArched(m, f, vw * 0.5f, vw * 0.3f, vy + 0.2f, vy + 0.3f, vh * 0.62f, 8, OtGlass, Surface.Lamp, 0.06f);
                }
            }

            // Side pavilions with their own domed caps.
            if (pavilions)
            {
                float pw = Math.Min(w * 0.14f, 4.5f);
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = side * (w * 0.5f - pw * 0.5f - 0.1f), z = zf - 0.6f + pw * 0.5f;
                    float ph = eave + 1.8f;
                    m.Box(x, -Plinth, z, pw, ph + Plinth, pw, wall, surf, false);
                    m.Box(x, eave - 0.35f, z, pw + 0.4f, 0.7f, pw + 0.4f, trim, Surface.Stone);
                    m.Box(x, ph, z, pw + 0.3f, 0.35f, pw + 0.3f, trim, Surface.Stone);
                    m.Frustum(x, ph + 0.35f, z, pw, pw, top * 0.11f, pw * 0.3f, roof, roof);
                    OtFinial(m, x, ph + 0.35f + top * 0.11f, z, top * 0.07f, Palette.Bronze);
                    var f = MeshData.Wall(0, x, z, pw, pw);
                    OtArched(m, f, pw * 0.5f, pw * 0.22f, ground + 0.8f, eave - pw * 0.6f, pw * 0.22f, lod == 0 ? 6 : 2, OtGlass, Surface.Lamp, 0.06f);
                    OtArched(m, f, pw * 0.5f, pw * 0.22f, 0.5f, ground * 0.6f, pw * 0.22f, lod == 0 ? 6 : 2, Palette.DarkTimber, Surface.Wood, 0.06f);
                }
            }

            // Portico: steps, arcaded base, colonnade, entablature and pediment.
            float cw = Math.Min(w * 0.58f, 22f);
            float colZ = -d * 0.5f + 0.55f;
            float pd = zf - (-d * 0.5f + 0.1f);
            float pz = -d * 0.5f + 0.1f + pd * 0.5f;
            m.Box(0f, -Plinth, pz - 0.35f, cw + 1.6f, Plinth + 0.45f, pd + 0.7f, Palette.Ashlar, Surface.Stone);
            m.Box(0f, -Plinth, pz, cw + 0.8f, Plinth + 0.9f, pd, Palette.Limestone, Surface.Stone);
            m.Box(0f, ground - 0.1f, pz, cw, 0.55f, pd, trim, Surface.Stone);
            float colBase = ground + 0.45f, colTop = eave - 1.4f;
            int nc = lod == 0 ? columns : 4;
            for (int i = 0; i < nc; i++)
            {
                float x = -cw * 0.5f + 0.6f + i * (cw - 1.2f) / (nc - 1);
                m.Box(x, 0.9f, colZ, 0.85f, ground - 1f, 0.7f, baseColor, Surface.Stone, false);
                OtPrism(m, x, colBase, colZ, 0.42f, 0.34f, colTop - colBase, lod == 0 ? 7 : 4, trim, Surface.Stone, false);
                if (lod == 0) m.Box(x, colTop - 0.3f, colZ, 0.9f, 0.3f, 0.9f, trim, Surface.Stone, false);
            }
            m.Box(0f, colTop, pz, cw + 0.2f, 1.4f, pd, wall, surf, false);
            m.Box(0f, eave, pz, cw + 0.6f, 0.4f, pd + 0.2f, trim, Surface.Stone);
            float ph2 = Math.Min(top * 0.15f, cw * 0.17f);
            OtProfile(m, 0f, -d * 0.5f, zf + 0.2f, new[] { eave + 0.4f, eave + 0.4f + ph2 }, new[] { cw * 0.5f + 0.3f, 0f }, wall, surf, roof);
            var pf = new Face(new P3(-cw * 0.5f, 0f, -d * 0.5f), new P3(1f, 0f, 0f), new P3(0f, 0f, -1f), cw);
            OtDisc(m, pf, cw * 0.5f, eave + 0.4f + ph2 * 0.36f, ph2 * 0.24f, lod == 0 ? 10 : 4, Palette.Bronze, Surface.Metal, 0.06f);
            if (lod == 0)
            {
                OtBeam(m, pf, -0.25f, eave + 0.42f, cw * 0.5f, eave + 0.36f + ph2, 0.3f, 0.07f, trim, Surface.Stone);
                OtBeam(m, pf, cw * 0.5f, eave + 0.36f + ph2, cw + 0.25f, eave + 0.42f, 0.3f, 0.07f, trim, Surface.Stone);
                for (int i = -1; i <= 1; i++)
                {
                    float x = i * (cw * 0.5f - 0.1f);
                    float y = i == 0 ? eave + 0.3f + ph2 : eave + 0.4f;
                    OtStatue(m, x, y, -d * 0.5f + 0.5f, i == 0 ? 2.4f : 1.8f);
                }
            }

            // Windows and doors behind the columns and on the flanks.
            var body = new Face(new P3(-bodyW * 0.5f, 0f, zf), new P3(1f, 0f, 0f), new P3(0f, 0f, -1f), bodyW);
            float span = (cw - 1.2f) / (columns - 1);
            for (int i = 0; i < columns - 1; i++)
            {
                float u = bodyW * 0.5f - cw * 0.5f + 0.6f + (i + 0.5f) * span;
                float r = Math.Min(1.2f, span * 0.3f);
                if (lod > 0 && i % 2 != 0) continue;
                OtArched(m, body, u, r, colBase + 0.2f, colTop - r - 0.5f, r, lod == 0 ? 5 : 2, OtGlass, Surface.Lamp, 0.07f);
                if (lod == 0) OtArched(m, body, u, r, 0.9f, ground - r - 0.2f, r * 0.7f, 5, Palette.DarkTimber, Surface.Wood, 0.07f);
            }
            float wing = bodyW * 0.5f - cw * 0.5f;
            if (lod == 0)
            {
                int nw = Math.Max(1, (int)(wing / 3f));
                float ws = wing / nw;
                for (int side = 0; side < 2; side++)
                    for (int i = 0; i < nw && ws > 1.2f; i++)
                    {
                        float u = (i + 0.5f) * ws;
                        if (side == 1) u = bodyW - u;
                        float r = Math.Min(0.8f, ws * 0.28f);
                        OtArched(m, body, u, r, ground + 1f, eave - 1.4f - r, r, 5, OtGlass, Surface.Lamp, 0.06f);
                        OtArched(m, body, u, r, 0.7f, ground - r - 0.5f, r, 5, OtGlass, Surface.Lamp, 0.06f);
                    }
                for (int side = 1; side <= 3; side += 2)
                {
                    var f = MeshData.Wall(side, 0f, bodyZ, bodyW, bodyD);
                    int ns = Math.Max(2, Math.Min(7, (int)(f.Length / 3.6f)));
                    for (int i = 0; i < ns; i++)
                    {
                        float u = (i + 0.5f) * f.Length / ns;
                        OtArched(m, f, u, 0.8f, ground + 1f, eave - 2.2f, 0.8f, 5, OtGlass, Surface.Lamp, 0.06f);
                        m.Panel(f, u - 0.6f, 1f, u + 0.6f, ground - 0.8f, OtGlass, Surface.Lamp);
                        m.Ledge(f, u - f.Length / ns * 0.5f, ground + 0.2f, u - f.Length / ns * 0.5f + 0.4f, eave - 0.3f, 0.2f, trim, Surface.Stone);
                    }
                }
                if (statues == 0)
                    for (int side = -1; side <= 1; side += 2)
                        for (int i = 1; i <= 2; i++)
                            OtStatue(m, side * (bodyW * 0.5f - (i - 1) * wing * 0.6f - 0.5f), eave + 1.4f, zf + 0.6f, 1.6f);
            }
            else
            {
                for (int side = 1; side <= 3; side += 2)
                    m.Panel(MeshData.Wall(side, 0f, bodyZ, bodyW, bodyD), bodyD * 0.1f, ground + 1f, bodyD * 0.9f, eave - 1.6f, OtGlass, Surface.Lamp);
            }
        }

        // ================================================================ helpers

        static int OtSurface(int color) =>
            color == Palette.BrickRed || color == Palette.BrickBrown ? Surface.Brick
            : color == Palette.Limestone || color == Palette.Ashlar || color == Palette.DarkStone ? Surface.Stone : Surface.PaintArch;

        static float OtWallHeight(BuildingSpec s) => Math.Max(2.6f, (float)Math.Min(s.WallHeight, s.Height - 1.4));

        static void OtPlinth(MeshData m, float cx, float cz, float w, float d, int color, bool top = true) =>
            m.Box(cx, -Plinth, cz, w + 0.14f, Plinth + 0.5f, d + 0.14f, color, Surface.Stone, top);

        /// <summary>A horizontal face looking down, under a jettied storey.</summary>
        static void OtUnderside(MeshData m, float x0, float x1, float z0, float z1, float y, int color) =>
            m.Quad(new P3(x0, y, z0), new P3(x1, y, z0), new P3(x1, y, z1), new P3(x0, y, z1), color, Surface.Wood);

        /// <summary>A framed window centred at u with its sill at v. lod above 0 draws the glass only.</summary>
        static void OtWindow(MeshData m, in Face f, float u, float v, float ww, float wh, int frame, int lod)
        {
            if (lod == 0) m.Panel(f, u - ww * 0.5f - 0.12f, v - 0.14f, u + ww * 0.5f + 0.12f, v + wh + 0.1f, frame, Surface.Stone, 0.05f);
            m.Panel(f, u - ww * 0.5f, v, u + ww * 0.5f, v + wh, OtGlass, Surface.Lamp, lod == 0 ? 0.1f : 0.05f);
        }

        static void OtBackWindows(MeshData m, in Face f, float fh, int floors, float bayWidth, int limit)
        {
            int bays = Math.Max(1, (int)((f.Length - 0.6f) / bayWidth));
            float bay = (f.Length - 0.6f) / bays, ww = Math.Min(1.1f, bay * 0.5f);
            int count = 0;
            for (int k = floors - 1; k >= 0; k--)
                for (int i = 0; i < bays && count < limit; i++, count++)
                {
                    float u = 0.3f + (i + 0.5f) * bay;
                    m.Panel(f, u - ww * 0.5f, k * fh + fh * 0.3f, u + ww * 0.5f, k * fh + fh * 0.78f, OtGlass, Surface.Lamp);
                }
        }

        /// <summary>A door or window with an arched head: a rectangle to vSpring and a curve rising above it.</summary>
        static void OtArched(MeshData m, in Face f, float uc, float half, float v0, float vSpring, float rise, int segments,
                             int color, int surface, float proud)
        {
            if (half <= 0.02f) return;
            if (vSpring < v0 + 0.05f) vSpring = v0 + 0.05f;
            m.Panel(f, uc - half, v0, uc + half, vSpring, color, surface, proud);
            if (segments < 3)
            {
                m.Tri(f.At(uc - half, vSpring, proud), f.At(uc, vSpring + rise, proud), f.At(uc + half, vSpring, proud), color, surface);
                return;
            }
            var hub = f.At(uc, vSpring, proud);
            bool pointed = rise > half * 1.2f;
            var previous = f.At(uc - half, vSpring, proud);
            for (int i = 1; i <= segments; i++)
            {
                float t = (float)i / segments;
                float x, y;
                if (pointed)
                {
                    float q = t <= 0.5f ? t * 2f : (1f - t) * 2f; // 0 at the springing, 1 at the point
                    x = (t <= 0.5f ? -1f : 1f) * half * (1f - q * q * 0.55f - q * 0.45f);
                    y = rise * (float)Math.Sin(q * Math.PI * 0.5);
                }
                else
                {
                    x = -half * (float)Math.Cos(t * Math.PI);
                    y = rise * (float)Math.Sin(t * Math.PI);
                }
                var p = f.At(uc + x, vSpring + y, proud);
                m.Tri(hub, previous, p, color, surface);
                previous = p;
            }
        }

        static void OtDisc(MeshData m, in Face f, float uc, float vc, float r, int sides, int color, int surface, float proud)
        {
            if (r <= 0.02f) return;
            var previous = f.At(uc, vc + r, proud);
            var first = previous;
            for (int i = 1; i < sides - 0; i++)
            {
                double a = i * Math.PI * 2 / sides;
                var p = f.At(uc + r * (float)Math.Sin(a), vc + r * (float)Math.Cos(a), proud);
                if (i > 1) m.Tri(first, previous, p, color, surface);
                previous = p;
            }
        }

        static void OtHands(MeshData m, in Face f, float uc, float vc, float r, float proud)
        {
            float t = Math.Max(0.07f, r * 0.12f);
            m.Panel(f, uc - t * 0.5f, vc - t * 0.5f, uc + t * 0.5f, vc + r * 0.92f, Palette.Charcoal, Surface.Metal, proud);
            m.Panel(f, uc + t * 0.5f, vc - t * 0.5f, uc + r * 0.62f, vc + t * 0.5f, Palette.Charcoal, Surface.Metal, proud);
        }

        /// <summary>A flat diagonal strip on a wall, from (u0,v0) to (u1,v1).</summary>
        static void OtBeam(MeshData m, in Face f, float u0, float v0, float u1, float v1, float thick, float proud,
                           int color = Palette.DarkTimber, int surface = Surface.Wood)
        {
            if (u1 < u0) { float t = u0; u0 = u1; u1 = t; t = v0; v0 = v1; v1 = t; }
            float du = u1 - u0, dv = v1 - v0, l = (float)Math.Sqrt(du * du + dv * dv);
            if (l < 0.2f) return;
            float nu = -dv / l * thick * 0.5f, nv = du / l * thick * 0.5f;
            m.Quad(f.At(u0 - nu, v0 - nv, proud), f.At(u0 + nu, v0 + nv, proud), f.At(u1 + nu, v1 + nv, proud), f.At(u1 - nu, v1 - nv, proud), color, surface);
        }

        /// <summary>A small flat pediment over a window.</summary>
        static void OtProfileFlat(MeshData m, in Face f, float uc, float v, float half, float rise, int color) =>
            m.Tri(f.At(uc - half, v, 0.08f), f.At(uc, v + rise, 0.08f), f.At(uc + half, v, 0.08f), color, Surface.Stone);

        /// <summary>A balcony slab with a dark iron railing.</summary>
        static void OtBalcony(MeshData m, in Face f, float u0, float u1, float v, float depth)
        {
            if (u1 - u0 < 0.5f) return;
            m.Ledge(f, u0, v - 0.08f, u1, v + 0.12f, depth, Palette.Ashlar, Surface.Stone);
            int corbels = Math.Max(2, Math.Min(5, (int)((u1 - u0) / 1.8f) + 1));
            for (int i = 0; i < corbels; i++)
                m.Bracket(f, u0 + 0.14f + (u1 - u0 - 0.28f) * i / (corbels - 1), v - 0.08f, 0.34f, depth * 0.75f, 0.12f, Palette.Ashlar, Surface.Stone);
            m.Railing(f, u0 + 0.03f, u1 - 0.03f, v + 0.12f, 0.85f, depth - 0.07f, 0.5f, Palette.Charcoal);
        }

        static void OtAwning(MeshData m, in Face f, float u0, float u1, float v, float depth, float drop, int color)
        {
            P3 a = f.At(u0, v - drop, depth), b = f.At(u0, v, 0.06f), c = f.At(u1, v, 0.06f), e = f.At(u1, v - drop, depth);
            m.Quad(a, b, c, e, color, Surface.Fabric);
            m.Quad(e, c, b, a, color, Surface.Fabric);
            m.Quad(f.At(u0, v - drop - 0.22f, depth), a, e, f.At(u1, v - drop - 0.22f, depth), Palette.Cream, Surface.Fabric);
        }

        /// <summary>A bay standing out from a wall with canted sides. Returns its front face.</summary>
        static Face OtBow(MeshData m, in Face f, float uc, float wide, float narrow, float depth, float y0, float y1, int color, int surface, int trim, bool mouldings)
        {
            float a = uc - wide * 0.5f, b = uc - narrow * 0.5f, c = uc + narrow * 0.5f, e = uc + wide * 0.5f;
            m.Quad(f.At(b, y0, depth), f.At(b, y1, depth), f.At(c, y1, depth), f.At(c, y0, depth), color, surface);
            m.Quad(f.At(a, y0), f.At(a, y1), f.At(b, y1, depth), f.At(b, y0, depth), color, surface);
            m.Quad(f.At(c, y0, depth), f.At(c, y1, depth), f.At(e, y1), f.At(e, y0), color, surface);
            if (!mouldings) return new Face(f.At(b, 0f, depth), f.Along, f.Out, narrow);
            // Corbel below and cap above.
            m.Quad(f.At(a, y0 - 0.5f), f.At(a, y0), f.At(b, y0, depth), f.At(b, y0 - 0.5f), trim, Surface.Stone);
            m.Quad(f.At(b, y0 - 0.5f), f.At(b, y0, depth), f.At(c, y0, depth), f.At(c, y0 - 0.5f), trim, Surface.Stone);
            m.Tri(f.At(c, y0 - 0.5f), f.At(c, y0, depth), f.At(e, y0), trim, Surface.Stone);
            m.Quad(f.At(a, y1), f.At(e, y1), f.At(c, y1, depth), f.At(b, y1, depth), trim, Surface.Stone);
            return new Face(f.At(b, 0f, depth), f.Along, f.Out, narrow);
        }

        /// <summary>
        /// An oriel swelling out from the wall in a curve, with a window in each inner facet on every floor, moulded
        /// courses between the floors, a corbelled foot and a flat lead top. Facets are uneven in number so that the
        /// middle one faces the street squarely.
        /// </summary>
        static void OtCurvedBow(MeshData m, in Face f, float uc, float wide, float depth, float y0, float y1, float fh, int floors,
                                int color, int surface, int trim)
        {
            const int facets = 5;
            var u = new float[facets + 1]; var o = new float[facets + 1];
            for (int i = 0; i <= facets; i++)
            {
                u[i] = uc - wide * 0.5f + wide * i / facets;
                o[i] = i == 0 || i == facets ? 0f : depth * (float)Math.Pow(Math.Sin(Math.PI * i / facets), 0.6);
            }
            var hubTop = f.At(uc, y1);
            for (int i = 0; i < facets; i++)
            {
                P3 a = f.At(u[i], y0, o[i]), b = f.At(u[i + 1], y0, o[i + 1]);
                var up = new P3(0f, y1 - y0, 0f);
                m.Quad(a, a + up, b + up, b, color, surface);
                // at the far end the second half of the corbel would lie flat in the wall
                if (i == facets - 1) m.Tri(f.At(u[i], y0 - 0.55f), a, b, trim, Surface.Stone);
                else m.Quad(f.At(u[i], y0 - 0.55f), a, b, f.At(u[i + 1], y0 - 0.55f), trim, Surface.Stone);
                m.Tri(hubTop, b + up, a + up, trim, Surface.Stone);
                var along = (b - a).Normalized;
                var face = new Face(f.At(u[i], 0f, o[i]), along, P3.Cross(new P3(0f, 1f, 0f), along).Normalized, (float)Math.Sqrt(P3.Dot(b - a, b - a)));
                float len = face.Length;
                m.Sill(face, 0f, y1 - 0.16f, len, y1 - 0.01f, 0.12f, trim, Surface.Stone);
                if (len < 0.4f) continue;
                for (int k = 1; k < floors; k++)
                {
                    float y = k * fh + fh * 0.2f, wh = fh * 0.6f;
                    if (y + wh + 0.2f > y1 - 0.16f) wh = y1 - 0.36f - y;
                    if (wh < 0.5f) continue;
                    m.Panel(face, 0.08f, y, len - 0.08f, y + wh, OtGlass, Surface.Lamp, 0.03f);
                    m.Sill(face, 0f, y - 0.14f, len, y, 0.13f, trim, Surface.Stone);
                    m.Sill(face, 0f, y + wh, len, y + wh + 0.14f, 0.1f, trim, Surface.Stone);
                    m.Strip(face, 0.04f, y, y + wh, 0.08f, 0.1f, trim, Surface.Stone);
                }
            }
        }

        /// <summary>
        /// A wall slab between z0 (front) and z1 whose symmetrical outline is given as heights and half widths, bottom up.
        /// Gables of every kind. A final half width of zero closes to a point.
        /// </summary>
        static void OtProfile(MeshData m, float cx, float z0, float z1, float[] ys, float[] half, int color, int surface, int edge)
        {
            for (int i = 0; i + 1 < ys.Length; i++)
            {
                float y0 = ys[i], y1 = ys[i + 1], a = half[i], b = half[i + 1];
                if (b < 0.01f)
                {
                    var tip0 = new P3(cx, y1, z0); var tip1 = new P3(cx, y1, z1);
                    m.Tri(new P3(cx - a, y0, z0), tip0, new P3(cx + a, y0, z0), color, surface);
                    m.Tri(new P3(cx + a, y0, z1), tip1, new P3(cx - a, y0, z1), color, surface);
                    m.Quad(new P3(cx - a, y0, z1), tip1, tip0, new P3(cx - a, y0, z0), edge, Surface.Stone);
                    m.Quad(new P3(cx + a, y0, z0), tip0, tip1, new P3(cx + a, y0, z1), edge, Surface.Stone);
                    continue;
                }
                m.Quad(new P3(cx - a, y0, z0), new P3(cx - b, y1, z0), new P3(cx + b, y1, z0), new P3(cx + a, y0, z0), color, surface);
                m.Quad(new P3(cx + a, y0, z1), new P3(cx + b, y1, z1), new P3(cx - b, y1, z1), new P3(cx - a, y0, z1), color, surface);
                m.Quad(new P3(cx - a, y0, z1), new P3(cx - b, y1, z1), new P3(cx - b, y1, z0), new P3(cx - a, y0, z0), edge, Surface.Stone);
                m.Quad(new P3(cx + a, y0, z0), new P3(cx + b, y1, z0), new P3(cx + b, y1, z1), new P3(cx + a, y0, z1), edge, Surface.Stone);
                if (i + 2 == ys.Length)
                    m.Quad(new P3(cx - b, y1, z0), new P3(cx - b, y1, z1), new P3(cx + b, y1, z1), new P3(cx + b, y1, z0), edge, Surface.Stone);
            }
        }

        /// <summary>Crow steps above the eaves, each with a pale coping.</summary>
        static void OtStepGable(MeshData m, float cx, float z0, float eave, float width, float height, int steps, int color, int surface, int trim)
        {
            bool coping = steps > 2;
            float z = z0 + 0.22f, sh = height / steps;
            for (int i = 0; i < steps; i++)
            {
                float ww = width * (1f - (float)i / steps) - 0.04f;
                if (i == steps - 1) ww = Math.Max(ww, 0.7f);
                if (!coping) { m.Box(cx, eave + i * sh, z, ww, sh, 0.44f, color, surface); continue; }
                m.Box(cx, eave + i * sh, z, ww, sh - 0.14f, 0.44f, color, surface, false);
                m.Box(cx, eave + (i + 1) * sh - 0.14f, z, ww + 0.04f, 0.14f, 0.52f, trim, Surface.Stone);
            }
        }

        /// <summary>The scroll shoulder beside a neck gable: a concave sweep from the neck down to the eaves.</summary>
        static void OtShoulder(MeshData m, float x, float z, float y, float reach, float height, int color)
        {
            var corner = new P3(x, y, z);
            var mid = new P3(x + reach * 0.3f, y + height * 0.3f, z);
            var high = new P3(x, y + height, z);
            var far = new P3(x + reach, y, z);
            if (reach < 0) { m.Tri(corner, far, mid, color, Surface.Stone); m.Tri(corner, mid, high, color, Surface.Stone); }
            else { m.Tri(corner, mid, far, color, Surface.Stone); m.Tri(corner, high, mid, color, Surface.Stone); }
        }

        /// <summary>A pitched roof with overhanging eaves (side) and verges (end). alongX puts the ridge along x.</summary>
        static void OtGableRoof(MeshData m, float cx, float y, float cz, float w, float d, float rise, bool alongX, float eave,
                                float verge, int roof, int wall, int wallSurface, bool fascia = true, bool frontGable = true)
        {
            float span = (alongX ? d : w) * 0.5f, length = (alongX ? w : d) * 0.5f;
            float drop = eave * rise / Math.Max(0.5f, span);
            // Local frame: a runs along the ridge, b across it.
            P3 At(float a, float yy, float b) => alongX ? new P3(cx + a, yy, cz + b) : new P3(cx - b, yy, cz + a);
            for (int side = -1; side <= 1; side += 2)
            {
                float e = length + verge;
                P3 lowA = At(side * e, y - drop, side * (span + eave)), highA = At(side * e, y + rise, 0f);
                P3 highB = At(-side * e, y + rise, 0f), lowB = At(-side * e, y - drop, side * (span + eave));
                m.Quad(lowA, highA, highB, lowB, roof, Surface.Plastic);
                if (fascia && (eave > 0.05f || verge > 0.05f))
                {
                    var down = new P3(0f, -0.1f, 0f);
                    m.Quad(lowB + down, highB + down, highA + down, lowA + down, Palette.DarkTimber, Surface.Wood);
                    m.Quad(lowA + down, lowA, lowB, lowB + down, roof, Surface.Plastic);
                }
            }
            for (int end = frontGable ? -1 : 1; end <= 1; end += 2)
                m.Tri(At(end * length, y, end * span), At(end * length, y, -end * span), At(end * length, y + rise, 0f), wall, wallSurface);
            if (fascia) m.Ridge(At(-length - verge, y + rise, 0f), At(length + verge, y + rise, 0f), 0.16f, 0.09f, Palette.BrickBrown, Surface.Matte);
        }

        /// <summary>A lean-to roof rising in x from (xLow, yLow) to (xHigh, yHigh), with its end walls.</summary>
        static void OtShedX(MeshData m, float xLow, float xHigh, float yLow, float yHigh, float z0, float z1, int roof, int wall, int surface)
        {
            P3 a = new P3(xLow, yLow, z0), b = new P3(xLow, yLow, z1), c = new P3(xHigh, yHigh, z1), e = new P3(xHigh, yHigh, z0);
            P3 f = new P3(xHigh, yLow, z0), g = new P3(xHigh, yLow, z1);
            if (xLow < xHigh)
            {
                m.Quad(b, c, e, a, roof, Surface.Plastic);
                m.Tri(a, e, f, wall, surface); m.Tri(b, g, c, wall, surface);
            }
            else
            {
                m.Quad(a, e, c, b, roof, Surface.Plastic);
                m.Tri(a, f, e, wall, surface); m.Tri(b, c, g, wall, surface);
            }
        }

        /// <summary>A barrel vault running along z, with semicircular ends.</summary>
        static void OtVault(MeshData m, float cx, float y, float cz, float w, float length, float rise, int segments, int roof, int wall, int surface)
        {
            float z0 = cz - length * 0.5f, z1 = cz + length * 0.5f;
            float px = cx - w * 0.5f, py = y;
            for (int i = 1; i <= segments; i++)
            {
                double a = i * Math.PI / segments;
                float x = cx - w * 0.5f * (float)Math.Cos(a), yy = y + rise * (float)Math.Sin(a);
                m.Quad(new P3(px, py, z0), new P3(px, py, z1), new P3(x, yy, z1), new P3(x, yy, z0), roof, Surface.Metal);
                m.Tri(new P3(cx, y, z0), new P3(px, py, z0), new P3(x, yy, z0), wall, surface);
                m.Tri(new P3(cx, y, z1), new P3(x, yy, z1), new P3(px, py, z1), wall, surface);
                px = x; py = yy;
            }
        }

        /// <summary>Ridge tiles for the roof <see cref="MeshData.Hip"/> makes with the same arguments.</summary>
        static void OtHipRidge(MeshData m, float cx, float y, float cz, float w, float d, float rise)
        {
            float half = Math.Max(0.2f, Math.Abs(w - d) * 0.5f);
            P3 a = w >= d ? new P3(cx - half, y + rise, cz) : new P3(cx, y + rise, cz - half);
            P3 b = w >= d ? new P3(cx + half, y + rise, cz) : new P3(cx, y + rise, cz + half);
            m.Ridge(a, b, 0.16f, 0.09f, Palette.BrickBrown, Surface.Matte);
        }

        static void OtDormer(MeshData m, float cx, float zFront, float y, float w, float h, float depth, int wall, int roof, int lod)
        {
            if (h < 0.3f || w < 0.3f) return;
            float cz = zFront + depth * 0.5f;
            m.Box(cx, y, cz, w, h, depth, wall, Surface.PaintArch, false);
            m.Gable(cx, y + h, cz, w + 0.2f, depth, Math.Min(h * 0.45f, w * 0.4f), false, roof, wall);
            if (lod == 0)
            {
                var f = MeshData.Wall(0, cx, cz, w, depth);
                m.Panel(f, w * 0.18f, y + h * 0.18f, w * 0.82f, y + h * 0.88f, OtGlass, Surface.Lamp);
            }
        }

        static void OtChimney(MeshData m, float cx, float y0, float cz, float yTop, int lod)
        {
            float h = yTop - y0;
            if (h < 0.5f) return;
            m.Box(cx, y0, cz, 0.6f, h - 0.3f, 0.8f, Palette.BrickRed, Surface.Brick);
            if (lod == 0) m.Box(cx, yTop - 0.3f, cz, 0.74f, 0.3f, 0.94f, Palette.Ashlar, Surface.Stone);
        }

        static void OtFinial(MeshData m, float cx, float y, float cz, float h, int color, bool cross = false)
        {
            if (h < 0.4f) return;
            m.Box(cx, y, cz, 0.16f, h, 0.16f, color, Surface.Metal);
            if (cross) m.Box(cx, y + Math.Min(h * 0.55f, h - 0.16f), cz, Math.Min(0.8f, h * 0.45f), 0.16f, 0.2f, color, Surface.Metal);
            else m.Box(cx, y + h * 0.3f, cz, 0.42f, 0.3f * Math.Min(1f, h), 0.42f, color, Surface.Metal);
        }

        // MeshData.Prism winds its faces inwards (and Dome is built from it), so the round solids are wound here.
        static void OtPrism(MeshData m, float cx, float y0, float cz, float radius, float topRadius, float h, int sides, int color,
                            int surface, bool cap = true)
        {
            var centre = new P3(cx, y0 + h, cz);
            P3 previous = default, previousTop = default;
            for (int i = 0; i <= sides; i++)
            {
                double a = (i + 0.5) * Math.PI * 2.0 / sides;
                float sx = (float)Math.Sin(a), sz = (float)Math.Cos(a);
                var low = new P3(cx + sx * radius, y0, cz + sz * radius);
                var high = new P3(cx + sx * topRadius, y0 + h, cz + sz * topRadius);
                if (i > 0)
                {
                    if (topRadius > 0.001f)
                    {
                        m.Quad(low, high, previousTop, previous, color, surface);
                        if (cap) m.Tri(centre, previousTop, high, color, surface);
                    }
                    else m.Tri(low, centre, previous, color, surface);
                }
                previous = low; previousTop = high;
            }
        }

        static void OtDome(MeshData m, float cx, float y, float cz, float radius, float height, int sides, int rings, int color)
        {
            float r0 = radius, y0 = y;
            for (int i = 1; i <= rings; i++)
            {
                double a = i * Math.PI * 0.5 / rings;
                float r1 = (float)(radius * Math.Cos(a)), y1 = y + (float)(height * Math.Sin(a));
                OtPrism(m, cx, y0, cz, r0, i == rings ? 0f : r1, y1 - y0, sides, color, Surface.Metal, false);
                r0 = r1; y0 = y1;
            }
        }

        static void OtPinnacle(MeshData m, float cx, float y, float cz, float side, float h, int wall, int cap)
        {
            if (h < 0.6f) return;
            m.Box(cx, y, cz, side, h * 0.5f, side, wall, Surface.Stone, false);
            OtPrism(m, cx, y + h * 0.5f, cz, side * 0.82f, 0f, h * 0.5f, 4, cap, Surface.Stone, false);
        }

        static void OtStatue(MeshData m, float cx, float y, float cz, float h)
        {
            m.Box(cx, y, cz, 0.7f, h * 0.22f, 0.7f, Palette.Ashlar, Surface.Stone);
            OtPrism(m, cx, y + h * 0.22f, cz, 0.36f, 0.14f, h * 0.55f, 5, Palette.Bronze, Surface.Metal, false);
            OtPrism(m, cx, y + h * 0.74f, cz, 0.18f, 0f, h * 0.26f, 4, Palette.Bronze, Surface.Metal, false);
        }

        /// <summary>A stepped buttress against a wall at u.</summary>
        static void OtButtress(MeshData m, in Face f, float u, float height, float depth, float width, int color)
        {
            float a = u - width * 0.5f, b = u + width * 0.5f, h = height * 0.62f;
            m.Ledge(f, a, -0.4f, b, h, depth, color, Surface.Stone);
            m.Ledge(f, a + 0.05f, h, b - 0.05f, height, depth * 0.5f, color, Surface.Stone);
        }

        /// <summary>A flying buttress: a sloping bar from the outer pier up to the clerestory.</summary>
        static void OtFlyer(MeshData m, float xOuter, float yOuter, float xWall, float yWall, float z, float thick, int color)
        {
            float h = thick, a = z - thick * 0.5f, b = z + thick * 0.5f;
            float x0 = Math.Min(xOuter, xWall), x1 = Math.Max(xOuter, xWall);
            float y0 = xOuter < xWall ? yOuter : yWall, y1 = xOuter < xWall ? yWall : yOuter;
            P3 p0 = new P3(x0, y0, a), p1 = new P3(x1, y1, a), q0 = new P3(x0, y0, b), q1 = new P3(x1, y1, b);
            var up = new P3(0f, h, 0f);
            m.Quad(p0, p0 + up, p1 + up, p1, color, Surface.Stone);
            m.Quad(q1, q1 + up, q0 + up, q0, color, Surface.Stone);
            m.Quad(p0 + up, q0 + up, q1 + up, p1 + up, color, Surface.Stone);
            m.Quad(p0, p1, q1, q0, color, Surface.Stone);
        }

        /// <summary>A pointed stone doorway with a timber door.</summary>
        static void OtPortal(MeshData m, in Face f, float uc, float half, float spring, int trim, int lod)
        {
            int n = lod == 0 ? 6 : 2;
            OtArched(m, f, uc, half, 0.5f, spring, half * 1.4f, n, trim, Surface.Stone, 0.08f);
            if (lod == 0) OtArched(m, f, uc, half * 0.8f, 0.5f, spring, half * 1.15f, n, Palette.DarkStone, Surface.Stone, 0.14f);
            OtArched(m, f, uc, half * 0.6f, 0.5f, spring * 0.85f, half * 0.8f, n, Palette.DarkTimber, Surface.Wood, 0.2f);
        }

        /// <summary>
        /// Tower crowns from y up to exactly top: 0 needle with corner pinnacles, 1 onion, 2 saddleback, 3 broach pyramid.
        /// </summary>
        static void OtSpire(MeshData m, float cx, float cz, float y, float top, float tw, int style, int wall, int surface,
                            int roof, int trim, int lod, bool cross = false)
        {
            float room = top - y;
            float finial = Math.Min(2.2f, room * 0.16f);
            float h = room - finial;
            if (style == 0)
            {
                OtPrism(m, cx, y, cz, tw * 0.52f, 0f, h + finial * 0.3f, 8, roof, Surface.Metal, false);
                for (int a = -1; a <= 1; a += 2)
                    for (int b = -1; b <= 1; b += 2)
                        OtPinnacle(m, cx + a * (tw * 0.5f - 0.3f), y, cz + b * (tw * 0.5f - 0.3f), Math.Min(0.8f, tw * 0.16f), h * 0.34f, wall, roof);
                if (lod == 0)
                    for (int i = 0; i < 4; i++)
                    {
                        var f = MeshData.Wall(i, cx, cz, tw * 0.62f, tw * 0.62f);
                        OtProfileFlat(m, f, f.Length * 0.5f, y, f.Length * 0.36f, h * 0.22f, trim);
                    }
            }
            else if (style == 1)
            {
                float r = tw * 0.5f;
                OtPrism(m, cx, y, cz, r * 0.9f, r * 0.55f, h * 0.12f, 8, roof, Surface.Metal, false);
                OtPrism(m, cx, y + h * 0.12f, cz, r * 0.55f, r * 0.55f, h * 0.1f, 8, trim, Surface.Stone, false);
                OtPrism(m, cx, y + h * 0.22f, cz, r * 0.55f, r * 0.92f, h * 0.14f, 8, roof, Surface.Metal, false);
                OtPrism(m, cx, y + h * 0.36f, cz, r * 0.92f, r * 0.82f, h * 0.14f, 8, roof, Surface.Metal, false);
                OtPrism(m, cx, y + h * 0.5f, cz, r * 0.82f, r * 0.34f, h * 0.18f, 8, roof, Surface.Metal, false);
                OtPrism(m, cx, y + h * 0.68f, cz, r * 0.34f, r * 0.14f, h * 0.14f, 8, roof, Surface.Metal, false);
                OtPrism(m, cx, y + h * 0.82f, cz, r * 0.14f, 0f, h * 0.18f + finial * 0.3f, 8, roof, Surface.Metal, false);
            }
            else if (style == 2)
            {
                float rise = h * 0.85f;
                OtGableRoof(m, cx, y, cz, tw, tw, rise, true, 0.25f, 0.05f, roof, wall, surface);
                if (lod == 0)
                    for (int side = 1; side <= 3; side += 2)
                    {
                        var f = MeshData.Wall(side, cx, cz, tw, tw);
                        OtDisc(m, f, tw * 0.5f, y + rise * 0.34f, Math.Min(tw * 0.14f, rise * 0.2f), 8, OtGlass, Surface.Lamp, 0.06f);
                    }
                float ridge = y + rise;
                for (int side = -1; side <= 1; side += 2)
                    OtFinial(m, cx + side * (tw * 0.5f - 0.15f), ridge - 0.1f, cz, Math.Min(top - ridge + 0.1f, finial + h * 0.15f), Palette.Bronze, cross);
                return;
            }
            else
            {
                OtPrism(m, cx, y, cz, tw * 0.72f, tw * 0.34f, h * 0.36f, 4, roof, Surface.Plastic);
                m.Box(cx, y + h * 0.36f, cz, tw * 0.34f, h * 0.18f, tw * 0.34f, trim, Surface.Stone, false);
                for (int i = 0; i < 4; i++)
                {
                    var f = MeshData.Wall(i, cx, cz, tw * 0.34f, tw * 0.34f);
                    m.Panel(f, f.Length * 0.25f, y + h * 0.38f, f.Length * 0.75f, y + h * 0.5f, Palette.Charcoal, Surface.Matte);
                }
                OtPrism(m, cx, y + h * 0.54f, cz, tw * 0.36f, 0f, h * 0.46f + finial * 0.3f, 4, roof, Surface.Plastic, false);
            }
            OtFinial(m, cx, top - finial, cz, finial, Palette.Bronze, cross);
        }
    }
}
