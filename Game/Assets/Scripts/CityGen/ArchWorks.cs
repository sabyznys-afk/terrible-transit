using System;

namespace TerribleTransit.CityGen
{
    /// <summary>
    /// The working and outer city: industry, suburban houses, the central station and the harbour landmarks.
    /// Every choice that shapes a silhouette is drawn before the lod is looked at, so lod 1 keeps lod 0's outline.
    /// Solids of revolution use <c>WkCyl</c> here rather than MeshData.Prism, so their winding faces outwards.
    /// </summary>
    public static partial class Arch
    {
        static bool Works(MeshData m, BuildingSpec s, float w, float d, int lod, ref CityRandom random)
        {
            switch (s.Family)
            {
                case Family.Warehouse: WkWarehouse(m, s, w, d, lod == 0, ref random); return true;
                case Family.Factory: WkFactory(m, s, w, d, lod == 0, ref random); return true;
                case Family.FreightShed: WkFreight(m, s, w, d, lod == 0, ref random); return true;
                case Family.DetachedHouse: WkDetached(m, s, w, d, lod == 0, ref random); return true;
                case Family.SemiDetached: WkSemi(m, s, w, d, lod == 0, ref random); return true;
                case Family.RailwayStation: WkStation(m, s, w, d, lod == 0, ref random); return true;
                case Family.GrainSilo: WkSilo(m, s, w, d, lod == 0, ref random); return true;
                case Family.PortCrane: WkCrane(m, s, w, d, lod == 0, ref random); return true;
                case Family.ChimneyStack: WkChimney(m, s, w, d, lod == 0, ref random); return true;
                default: return false;
            }
        }

        // ================================================================ industry

        static void WkWarehouse(MeshData m, BuildingSpec s, float w, float d, bool near, ref CityRandom random)
        {
            float top = (float)s.Height;
            int floors = Math.Max(1, s.Floors);
            int wall = s.Wall, mat = WkMat(wall), roof = s.RoofColor, trim = WkTrim(wall);
            bool twin = random.Chance(0.6);             // Shed roof: parallel gables, otherwise a monopitch
            bool mirror = random.Chance(0.5);
            bool hoist = random.Chance(0.75);
            int stepped = random.Int(0, 2);             // Flat roof parapet: plain, stepped gable, curved gable
            int teeth = random.Int(0, 1);
            double bayPick = random.Range(3.4, 4.6);
            int doorColour = random.Pick(new[] { Palette.DarkTimber, Palette.HedgeGreen, Palette.DustyBlue, Palette.Charcoal });

            float eaves = Math.Min((float)s.WallHeight, top - 1.4f);
            if (s.Roof == RoofType.Vault || s.Roof == RoofType.Shed) eaves = Math.Max(3.4f, Math.Min(eaves, top - Math.Max(2.4f, (top - (float)s.WallHeight))));
            if (s.Roof == RoofType.Flat) eaves = Math.Max(3.6f, Math.Min(eaves, top - 2.8f));
            float roofTop = top - 0.1f;

            WkPlinth(m, w, d);
            float hw = w * 0.5f, hd = d * 0.5f;
            WkWalls(m, -hw, -hd, hw, hd, 0f, eaves, wall, mat);

            // Cornice band under the roof.
            for (int i = 0; i < 4; i++)
            {
                if (!near && i != 0 && i != 2) continue;
                var f = MeshData.Wall(i, 0f, 0f, w, d);
                if (near) m.Ledge(f, -0.12f, eaves - 0.45f, f.Length + 0.12f, eaves - 0.1f, 0.18f, trim, Surface.Stone);
                else m.Panel(f, 0f, eaves - 0.5f, f.Length, eaves - 0.1f, trim, Surface.Stone);
            }

            int bays = WkClamp((int)(w / bayPick), 2, 8);
            float fh = eaves / floors;

            // ---- roof
            if (s.Roof == RoofType.Sawtooth)
            {
                int n = WkClamp((int)(w / 7f) + teeth, 2, 5);
                WkSawtooth(m, -hw, hw, -hd, hd, eaves, Math.Min(roofTop, eaves + 4f), n, mirror, roof, wall, mat, near);
            }
            else if (s.Roof == RoofType.Vault)
            {
                int n = WkClamp((int)Math.Round(w / 14f), 1, 3);
                float span = w / n;
                float rise = Math.Min(roofTop - eaves, span * 0.45f);
                for (int i = 0; i < n; i++)
                {
                    float cx = -hw + span * (i + 0.5f);
                    WkVault(m, cx, span * 0.5f, -hd, hd, eaves, rise, near ? 7 : 4, roof, wall, mat, 0.25f);
                    if (near)
                    {
                        var f = MeshData.Wall(0, 0f, 0f, w, d);
                        WkHalfDisc(m, f, cx + hw, eaves + 0.15f, span * 0.3f, rise * 0.62f, Palette.GlassDeep, Surface.Lamp, 0.06f, 6);
                        m.Panel(f, cx + hw - 0.08f, eaves + 0.15f, cx + hw + 0.08f, eaves + rise * 0.6f, trim, Surface.PaintArch, 0.1f);
                    }
                }
            }
            else if (s.Roof == RoofType.Shed)
            {
                if (twin)
                {
                    int n = WkClamp((int)Math.Round(w / 9f), 2, 4);
                    float span = w / n;
                    for (int i = 0; i < n; i++)
                    {
                        float cx = -hw + span * (i + 0.5f);
                        WkPitched(m, cx, 0f, span * 0.5f, hd, eaves, Math.Min(roofTop, eaves + span * 0.55f), 0f, 0.3f, false, roof, wall, mat, false);
                        if (near)
                        {
                            var f = MeshData.Wall(0, 0f, 0f, w, d);
                            float u = cx + hw, r = Math.Min(0.7f, span * 0.1f);
                            WkArched(m, f, u - r, u + r, eaves + 0.2f, eaves + 0.9f, Palette.GlassDeep, Surface.Lamp, 0.06f, 3);
                        }
                    }
                }
                else
                {
                    // Monopitch rising to the back with a clerestory under the high edge.
                    float low = eaves + 0.1f, high = roofTop;
                    WkProfile(m, new[] { -hd, hd }, new[] { low, high }, true, -hw - 0.3f, hw + 0.3f, roof);
                    WkProfileCaps(m, new[] { -hd, hd }, new[] { low, high }, true, -hw, hw, eaves, wall, mat);
                    var back = MeshData.Wall(2, 0f, 0f, w, d);
                    m.Panel(back, 0f, eaves, back.Length, high, wall, mat, 0f);
                    if (near) WkRooflights(m, -hw, hw, -hd, low, hd, high, bays);
                    if (near)
                    {
                        m.Panel(back, 0.6f, eaves + 0.3f, w - 0.6f, high - 0.5f, Palette.GlassDeep, Surface.Lamp, 0.05f);
                        for (int i = 1; i < bays; i++)
                        {
                            float u = w * i / bays;
                            m.Panel(back, u - 0.12f, eaves + 0.3f, u + 0.12f, high - 0.5f, trim, Surface.PaintArch, 0.1f);
                        }
                    }
                }
            }
            else
            {
                // Flat: a parapet, with a shaped gable over the front.
                float par = Math.Min(eaves + 0.8f, top - 0.4f);
                WkParapet(m, w, d, eaves, par, wall, mat, trim, roof, near);
                if (stepped == 1)
                {
                    float step = (top - par - 0.05f) / 3f;
                    for (int i = 0; i < 3; i++)
                    {
                        float half = w * (0.26f - 0.07f * i);
                        WkBox(m, -half, par + step * i, -hd + 0.02f, half, par + step * (i + 1), -hd + 0.45f, wall, mat);
                        if (near) WkBox(m, -half - 0.12f, par + step * (i + 1) - 0.14f, -hd - 0.08f, -half + 0.4f, par + step * (i + 1) + 0.04f, -hd + 0.55f, trim, Surface.Stone);
                        if (near) WkBox(m, half - 0.4f, par + step * (i + 1) - 0.14f, -hd - 0.08f, half + 0.12f, par + step * (i + 1) + 0.04f, -hd + 0.55f, trim, Surface.Stone);
                    }
                }
                else if (stepped == 2)
                {
                    var f = new Face(new P3(-hw, 0f, -hd + 0.02f), new P3(1f, 0f, 0f), new P3(0f, 0f, -1f), w);
                    WkHalfDisc(m, f, hw, par, w * 0.22f, top - par, wall, mat, 0f, near ? 8 : 4);
                    var b = new Face(new P3(hw, 0f, -hd + 0.03f), new P3(-1f, 0f, 0f), new P3(0f, 0f, 1f), w);
                    WkHalfDisc(m, b, hw, par, w * 0.22f, top - par, wall, mat, 0f, near ? 8 : 4);
                    if (near) WkHalfDisc(m, f, hw, par + 0.1f, Math.Min(1.1f, w * 0.08f), (top - par) * 0.6f, Palette.GlassDeep, Surface.Lamp, 0.06f, 6);
                }
                // Water tank and vents.
                float tx = (mirror ? -1f : 1f) * w * 0.25f, tr = Math.Min(1.6f, d * 0.14f);
                WkCyl(m, tx, eaves + 0.15f, d * 0.18f, tr, tr, top - eaves - 0.55f, near ? 8 : 5, Palette.DarkTimber, Surface.Wood, false);
                WkCyl(m, tx, top - 0.4f, d * 0.18f, tr * 1.12f, 0f, 0.4f, near ? 8 : 5, Palette.Charcoal, Surface.Metal, false);
                if (near) WkBox(m, -tx - 1.2f, eaves + 0.15f, -0.4f, -tx + 1.2f, eaves + 0.9f, 1f, Palette.Steel, Surface.Metal);
            }

            // Brick stacks standing up through the roof.
            if (near && s.Roof != RoofType.Flat)
                for (int i = 0; i < 2; i++)
                    WkStack(m, (i == 0 ? -1f : 1f) * w * 0.31f, d * (i == 0 ? 0.22f : -0.12f), 0.7f, 0.7f, eaves, top - 0.05f, Palette.BrickBrown, true);

            // ---- walls: bays, loading doors and the hoist column
            var front = MeshData.Wall(0, 0f, 0f, w, d);
            int hoistBay = hoist ? bays / 2 : -1;
            if (!near)
            {
                for (int floor = 0; floor < floors; floor++)
                {
                    float y = floor * fh + fh * 0.4f;
                    for (int side = 0; side < 4; side++)
                    {
                        var f = MeshData.Wall(side, 0f, 0f, w, d);
                        m.Panel(f, 0.8f, y, f.Length - 0.8f, y + fh * 0.3f, Palette.GlassDeep, Surface.Lamp);
                    }
                }
                if (hoist)
                {
                    float c = w * (hoistBay + 0.5f) / bays;
                    m.Panel(front, c - 1f, 0.4f, c + 1f, eaves - 0.6f, doorColour, Surface.Wood, 0.09f);
                }
                return;
            }

            float bay = w / bays;
            for (int i = 0; i <= bays; i++)
            {
                float u = i * bay;
                m.Ledge(front, WkMax(0f, u - 0.22f), 0.45f, Math.Min(w, u + 0.22f), eaves - 0.45f, 0.14f, wall, mat);
            }
            for (int i = 0; i < bays; i++)
            {
                float c = (i + 0.5f) * bay;
                if (i == hoistBay)
                {
                    float half = Math.Min(1.2f, bay * 0.36f);
                    m.Panel(front, c - half - 0.18f, 0.4f, c + half + 0.18f, eaves - 0.5f, trim, Surface.Stone, 0.03f);
                    for (int floor = 0; floor < floors; floor++)
                        WkArched(m, front, c - half, c + half, floor * fh + 0.45f, floor * fh + fh * 0.7f, doorColour, Surface.Wood, 0.08f, 3);
                    m.Ledge(front, c - 0.14f, eaves - 0.75f, c + 0.14f, eaves - 0.5f, 0.85f, Palette.DarkTimber, Surface.Wood);
                    m.Frame(front, c - half - 0.05f, 0.45f, c + half + 0.05f, eaves - 0.95f, 0.24f, 0.2f, 0.34f, Palette.Steel, Surface.Metal);
                    continue;
                }
                float wh = Math.Min(bay * 0.27f, 1.1f);
                if (i % 2 == (mirror ? 1 : 0) && fh >= 3.4f)
                {
                    float half = Math.Min(1.5f, bay * 0.36f);
                    m.Panel(front, c - half, 0.4f, c + half, 3.2f, doorColour, Surface.Wood, 0.05f);
                    m.Panel(front, c - 0.05f, 0.4f, c + 0.05f, 3.2f, Palette.Charcoal, Surface.Matte, 0.09f);
                    m.Ledge(front, c - half - 0.2f, 3.3f, c + half + 0.2f, 3.48f, 0.85f, roof, Surface.Metal);
                }
                else
                {
                    float spring = Math.Min(fh * 0.66f, 3f);
                    WkArched(m, front, c - wh, c + wh, 1.2f, spring, Palette.GlassDeep, Surface.Lamp, 0.06f, 3);
                    m.ArchRing(front, c, wh, spring, wh, 0.14f, 0.13f, 3, trim, Surface.Stone);
                }
                for (int floor = 1; floor < floors; floor++)
                {
                    float y = floor * fh;
                    WkArched(m, front, c - wh, c + wh, y + fh * 0.22f, y + fh * 0.66f, Palette.GlassDeep, Surface.Lamp, 0.06f, 3);
                    // an arch that would reach into the eaves does without: the cornice heads it
                    if (y + fh * 0.66f + wh + 0.14f < eaves - 0.45f) m.ArchRing(front, c, wh, y + fh * 0.66f, wh, 0.14f, 0.13f, 3, trim, Surface.Stone);
                    m.Panel(front, c - wh - 0.15f, y + fh * 0.16f, c + wh + 0.15f, y + fh * 0.22f, trim, Surface.Stone, 0.08f);
                }
            }
            for (int side = 1; side < 4; side++)
            {
                var f = MeshData.Wall(side, 0f, 0f, w, d);
                int n = WkClamp((int)(f.Length / bayPick), 2, side == 2 ? 7 : 5);
                float b = f.Length / n;
                for (int i = 0; i <= n; i++)
                    m.Strip(f, WkClamp(i * b, 0.2f, f.Length - 0.2f), 0.45f, eaves - 0.45f, 0.4f, 0.14f, trim, Surface.Stone);
                for (int floor = 0; floor < floors; floor++)
                    for (int i = 0; i < n; i++)
                    {
                        float c = (i + 0.5f) * b, wh = Math.Min(b * 0.27f, 1.1f), y = floor * fh;
                        m.Panel(f, c - wh, y + fh * 0.28f, c + wh, y + fh * 0.72f, Palette.GlassDeep, Surface.Lamp, 0.06f);
                    }
            }
        }

        static void WkFactory(MeshData m, BuildingSpec s, float w, float d, bool near, ref CityRandom random)
        {
            float top = (float)s.Height;
            int floors = Math.Max(1, s.Floors);
            int wall = s.Wall, mat = WkMat(wall), roof = s.RoofColor, trim = WkTrim(wall);
            int brick = wall == Palette.BrickRed ? Palette.BrickBrown : Palette.BrickRed;
            bool left = random.Chance(0.5);                 // tower end
            int cap = random.Int(0, 2);                     // tower: pyramid, parapet with tank, clock gable
            bool roundChimney = random.Chance(0.7);
            int teeth = random.Int(0, 1);
            double bayPick = random.Range(2.8, 3.8);
            bool gallery = random.Chance(0.5);

            float wallH = Math.Max(4.2f, Math.Min((float)s.WallHeight, top - 0.6f) - 1.8f);
            float roofTop = Math.Max(wallH + 0.8f, Math.Min(top - 1.6f, wallH + 2f));
            float hw = w * 0.5f, hd = d * 0.5f;
            float tw = WkClamp(w * 0.2f, 3.2f, 6.5f), td = Math.Min(tw, d * 0.6f);
            float sign = left ? -1f : 1f;
            float inner = sign * (hw - tw);                 // where the hall meets the tower
            float x0 = left ? inner : -hw, x1 = left ? hw : inner;
            float hallFront = -hd + 0.35f;

            WkPlinth(m, w, d);
            float tx0 = left ? -hw : inner, tx1 = left ? inner : hw;
            WkWalls(m, x0, hallFront, x1, hd, 0f, wallH, wall, mat);
            // The hall's end inside the tower block, behind the tower.
            WkWalls(m, tx0, -hd + td, tx1, hd, 0f, wallH, wall, mat);

            // ---- tower
            float towerTop = cap == 0 ? top - 2.2f : top - 1.3f;
            towerTop = Math.Max(towerTop, wallH + 1.2f);
            WkWalls(m, tx0, -hd, tx1, -hd + td, 0f, towerTop, wall, mat);
            float tcx = (tx0 + tx1) * 0.5f, tcz = -hd + td * 0.5f;
            WkBox(m, tx0 - 0.2f, towerTop, -hd - 0.2f, tx1 + 0.2f, towerTop + 0.3f, -hd + td + 0.2f, trim, Surface.Stone);
            if (cap == 0) WkPyramid(m, tcx, towerTop + 0.3f, tcz, tw, td, top - towerTop - 0.3f, roof);
            else if (cap == 1)
            {
                float r = Math.Min(tw, td) * 0.36f;
                WkCyl(m, tcx, towerTop + 0.3f, tcz, r, r, top - towerTop - 0.8f, near ? 8 : 4, Palette.DarkTimber, Surface.Wood, false);
                WkCyl(m, tcx, top - 0.5f, tcz, r * 1.12f, 0f, 0.5f, near ? 8 : 4, Palette.Charcoal, Surface.Metal, false);
            }
            else WkPitched(m, tcx, tcz, tw * 0.5f, td * 0.5f, towerTop + 0.3f, top, 0f, 0.15f, false, roof, wall, mat, false);

            // ---- hall roof
            var profileRoof = s.Roof;
            float cx = (x0 + x1) * 0.5f, hallW = x1 - x0, cz = (hallFront + hd) * 0.5f, halfD = (hd - hallFront) * 0.5f;
            // The strip in front of the tower's back wall keeps a flat lead roof so nothing clips the tower.
            WkTop(m, x0, hallFront, x1, -hd + td, wallH + 0.02f, Palette.Charcoal, Surface.Metal);
            if (profileRoof == RoofType.Sawtooth)
                WkSawtooth(m, -hw, hw, -hd + td, hd, wallH, roofTop, WkClamp((int)(w / 6.5f) + teeth, 3, 5), left, roof, wall, mat, near);
            else
            {
                float zc = (-hd + td + hd) * 0.5f, zh = (hd - (-hd + td)) * 0.5f;
                if (profileRoof == RoofType.Vault)
                {
                    int n = WkClamp((int)Math.Round(w / 12f), 1, 3);
                    float span = w / n;
                    for (int i = 0; i < n; i++)
                        WkVault(m, -hw + span * (i + 0.5f), span * 0.5f, zc - zh, zc + zh, wallH,
                            Math.Min(roofTop - wallH, span * 0.45f), near ? 6 : 3, roof, wall, mat, 0.2f);
                }
                else if (profileRoof == RoofType.Shed)
                {
                    float ridge = Math.Min(roofTop, wallH + zh * 0.7f);
                    WkPitched(m, 0f, zc, zh, hw, wallH, ridge, 0.3f, 0.2f, true, roof, wall, mat, near);
                    // A raised lantern along the ridge.
                    float ly = ridge - 0.25f;
                    WkBox(m, -w * 0.3f, ly, zc - zh * 0.22f, w * 0.3f, ly + 0.9f, zc + zh * 0.22f, Palette.GlassDeep, Surface.Lamp, false);
                    WkPitched(m, 0f, zc, zh * 0.3f, w * 0.31f, ly + 0.9f, ly + 1.4f, 0f, 0f, true, roof, roof, Surface.Metal, false);
                }
                else
                {
                    WkTop(m, -hw, -hd + td, hw, hd, wallH + 0.02f, Palette.Charcoal, Surface.Metal);
                    int n = near ? 3 : 2;
                    for (int i = 0; i < n; i++)
                    {
                        float u = -hw + w * (i + 0.5f) / n;
                        WkPitched(m, u, zc, Math.Min(1.6f, w / n * 0.3f), zh * 0.6f, wallH + 0.04f,
                            Math.Min(roofTop, wallH + 1.6f), 0f, 0f, false, Palette.GlassSky, trim, Surface.PaintArch, false);
                    }
                }
            }

            // ---- chimney at the far back corner
            float cr = WkClamp(d * 0.06f, 0.55f, 1.15f);
            float chx = -sign * (hw - cr - 0.5f), chz = hd - cr - 0.5f;
            if (!near) m.Box(chx, wallH * 0.5f, chz, cr * 1.8f, top - wallH * 0.5f, cr * 1.8f, brick, Surface.Brick);
            else if (roundChimney)
            {
                WkCyl(m, chx, wallH * 0.5f, chz, cr * 1.15f, cr * 0.82f, top - wallH * 0.5f - 0.35f, 9, brick, Surface.Brick, false);
                WkCyl(m, chx, top - 0.35f, chz, cr * 1.05f, cr * 1.05f, 0.35f, 9, Palette.DarkStone, Surface.Stone, true);
                if (near) WkCyl(m, chx, top - 1.5f, chz, cr * 0.97f, cr * 0.95f, 0.3f, 9, trim, Surface.Stone, false);
            }
            else
            {
                m.Box(chx, wallH * 0.5f, chz, cr * 1.7f, top - wallH * 0.5f - 0.35f, cr * 1.7f, brick, Surface.Brick, false);
                m.Box(chx, top - 0.35f, chz, cr * 2.1f, 0.35f, cr * 2.1f, Palette.DarkStone, Surface.Stone);
            }

            // ---- walls
            var front = new Face(new P3(x0, 0f, hallFront), new P3(1f, 0f, 0f), new P3(0f, 0f, -1f), hallW);
            var tower = new Face(new P3(tx0, 0f, -hd), new P3(1f, 0f, 0f), new P3(0f, 0f, -1f), tw);
            float fh = wallH / floors;
            if (!near)
            {
                // One glazing band front and back.
                m.Panel(front, 0.6f, fh * 0.35f, hallW - 0.6f, wallH - fh * 0.35f, Palette.GlassDeep, Surface.Lamp);
                m.Panel(MeshData.Wall(2, 0f, 0f, w, d), 0.6f, fh * 0.35f, w - 0.6f, wallH - fh * 0.35f, Palette.GlassDeep, Surface.Lamp);
                m.Panel(tower, tw * 0.35f, 1f, tw * 0.65f, towerTop - 0.8f, Palette.GlassDeep, Surface.Lamp);
                return;
            }

            m.Ledge(front, 0f, wallH - 0.4f, hallW, wallH - 0.08f, 0.18f, trim, Surface.Stone);
            int bays = WkClamp((int)(hallW / bayPick), 2, 8);
            float b = hallW / bays;
            for (int i = 1; i < bays; i++) m.Ledge(front, i * b - 0.18f, 0.45f, i * b + 0.18f, wallH - 0.4f, 0.16f, wall, mat);
            for (int floor = 0; floor < floors; floor++)
                for (int i = 0; i < bays; i++)
                {
                    float c = (i + 0.5f) * b, half = b * 0.34f, y = floor * fh;
                    WkArched(m, front, c - half, c + half, y + fh * 0.24f, y + fh * 0.7f, Palette.GlassDeep, Surface.Lamp, 0.05f, 3);
                    if (y + fh * 0.7f + half + 0.14f < wallH - 0.4f) m.ArchRing(front, c, half, y + fh * 0.7f, half, 0.14f, 0.13f, 3, trim, Surface.Stone);
                    m.Panel(front, c - 0.05f, y + fh * 0.24f, c + 0.05f, y + fh * 0.7f, trim, Surface.PaintArch, 0.09f);
                }
            // Tower: door, stair windows, and a clock under the gable.
            WkArched(m, tower, tw * 0.3f, tw * 0.7f, 0.4f, 2.6f, Palette.DarkTimber, Surface.Wood, 0.06f, 4);
            for (float y = fh + 0.4f; y + 1.6f < towerTop - 1.6f; y += fh)
                WkArched(m, tower, tw * 0.38f, tw * 0.62f, y, y + 1.2f, Palette.GlassDeep, Surface.Lamp, 0.06f, 3);
            if (cap == 2) WkClock(m, tower, tw * 0.5f, towerTop - 0.9f, Math.Min(0.75f, tw * 0.16f), 8);
            else WkArched(m, tower, tw * 0.3f, tw * 0.7f, towerTop - 1.6f, towerTop - 0.8f, Palette.GlassDeep, Surface.Lamp, 0.06f, 3);
            if (gallery)
            {
                m.Ledge(front, hallW * 0.1f, fh - 0.05f, hallW * 0.9f, fh + 0.1f, 0.3f, Palette.Charcoal, Surface.Metal);
            }
            for (int side = 1; side < 4; side++)
            {
                var f = MeshData.Wall(side, 0f, 0f, w, d);
                float len = f.Length;
                int n = WkClamp((int)(len / bayPick), 2, side == 2 ? 7 : 4);
                float bb = len / n;
                for (int i = 0; i <= n; i++)
                {
                    float u = WkClamp(i * bb, 0.18f, len - 0.18f);
                    if ((side == 3 && left && u > len - td - 0.4f) || (side == 1 && !left && u < td + 0.4f)) continue;
                    m.Strip(f, u, 0.45f, wallH - 0.15f, 0.34f, 0.16f, wall, mat);
                }
                for (int floor = 0; floor < floors; floor++)
                    for (int i = 0; i < n; i++)
                    {
                        float c = (i + 0.5f) * bb, half = bb * 0.3f, y = floor * fh;
                        // Keep clear of the tower's footprint on the tower-end wall.
                        if (((side == 3 && left) && c + half > len - td - 0.4f) || ((side == 1 && !left) && c - half < td + 0.4f)) continue;
                        m.Panel(f, c - half, y + fh * 0.24f, c + half, y + fh * 0.76f, Palette.GlassDeep, Surface.Lamp, 0.05f);
                    }
            }
        }

        static void WkFreight(MeshData m, BuildingSpec s, float w, float d, bool near, ref CityRandom random)
        {
            float top = (float)s.Height;
            int wall = s.Wall, mat = WkMat(wall), roof = s.RoofColor, trim = WkTrim(wall);
            bool timber = random.Chance(0.3);
            if (timber) { wall = random.Chance(0.5) ? Palette.DarkTimber : Palette.Bronze; mat = Surface.Wood; trim = Palette.Ashlar; }
            bool monitor = random.Chance(0.6);
            bool monopitch = random.Chance(0.35);
            int teeth = random.Int(0, 2);
            double doorPitch = random.Range(4.6, 6.4);
            int colourA = random.Pick(new[] { Palette.HedgeGreen, Palette.DustyBlue, Palette.BrickRed, Palette.Ochre });
            int phase = random.Int(0, 2);
            bool office = random.Chance(0.5);
            bool mirror = random.Chance(0.5);

            float hw = w * 0.5f, hd = d * 0.5f;
            float dock = Math.Min(1.7f, d * 0.15f);
            float zf = -hd + dock;
            float eaves = Math.Max(3.6f, Math.Min((float)s.WallHeight, top - 1.3f));
            if (s.Roof == RoofType.Vault) eaves = Math.Max(3.6f, Math.Min(eaves, top - 3f));
            float roofTop = top - 0.1f;

            WkPlinth(m, w, d);
            // The raised loading dock in front of the recessed wall.
            WkBox(m, -hw, 0.4f, -hd, hw, 1.1f, zf, Palette.TowerConcrete, Surface.Concrete);
            WkWalls(m, -hw, zf, hw, hd, 0f, eaves, wall, mat);
            float cz = (zf + hd) * 0.5f, halfD = (hd - zf) * 0.5f;

            if (s.Roof == RoofType.Sawtooth)
                WkSawtooth(m, -hw, hw, zf, hd, eaves, Math.Min(roofTop, eaves + 3f), WkClamp((int)(w / 8f) + teeth, 2, 5), mirror, roof, wall, mat, near);
            else if (s.Roof == RoofType.Vault)
            {
                // One broad vault along the length, seen as an arch at each end.
                float rise = Math.Min(roofTop - eaves, halfD * 0.8f);
                var ys = WkArcHeights(halfD, eaves, rise, near ? 8 : 4, out var zs);
                for (int i = 0; i < zs.Length; i++) zs[i] += cz;
                WkProfile(m, zs, ys, true, -hw - 0.3f, hw + 0.3f, roof);
                WkProfileCaps(m, zs, ys, true, -hw, hw, eaves, wall, mat);
                if (near)
                    for (int side = 1; side <= 3; side += 2)
                    {
                        var f = MeshData.Wall(side, 0f, cz, w, halfD * 2f);
                        WkHalfDisc(m, f, halfD, eaves + 0.15f, halfD * 0.55f, rise * 0.65f, Palette.GlassDeep, Surface.Lamp, 0.05f, 6);
                    }
            }
            else if (s.Roof == RoofType.Shed)
            {
                if (monopitch)
                {
                    float low = eaves + 0.15f, high = Math.Min(roofTop, eaves + halfD * 0.55f);
                    float[] zs = { zf, hd }, ys = { low, high };
                    WkProfile(m, zs, ys, true, -hw - 0.3f, hw + 0.3f, roof);
                    WkProfileCaps(m, zs, ys, true, -hw, hw, eaves, wall, mat);
                    if (near) WkRooflights(m, -hw, hw, zf, low, hd, high, WkClamp((int)(w / 6f), 2, 6));
                    var back = MeshData.Wall(2, 0f, cz, w, halfD * 2f);
                    m.Panel(back, 0f, eaves, w, high, wall, mat, 0f);
                    if (near) m.Panel(back, 1f, eaves + 0.2f, w - 1f, high - 0.35f, Palette.GlassDeep, Surface.Lamp, 0.05f);
                }
                else
                {
                    float ridge = Math.Min(roofTop, eaves + halfD * 0.55f);
                    WkPitched(m, 0f, cz, halfD, hw, eaves, ridge, 0.5f, 0.35f, true, roof, wall, mat, near);
                    if (near) WkRooflights(m, -hw, hw, zf, eaves, cz, ridge, WkClamp((int)(w / 6f), 2, 6));
                    if (monitor)
                    {
                        float my = ridge - 0.35f, mt = Math.Min(my + 1.1f, top - 0.5f);
                        WkBox(m, -w * 0.32f, my - 0.3f, cz - halfD * 0.2f, w * 0.32f, mt, cz + halfD * 0.2f, Palette.GlassDeep, Surface.Lamp, false);
                        WkPitched(m, 0f, cz, halfD * 0.28f, w * 0.34f, mt, Math.Min(top, mt + 0.6f), 0f, 0f, true, roof, trim, Surface.PaintArch, false);
                    }
                }
            }
            else
            {
                float par = Math.Min(eaves + 0.7f, top - 0.7f);
                WkParapet(m, w, halfD * 2f, eaves, par, wall, mat, trim, roof, near, cz);
                // Glazed roof lanterns in a row.
                int n = WkClamp((int)(w / 8f), 2, 4);
                for (int i = 0; i < n; i++)
                {
                    float u = -hw + w * (i + 0.5f) / n;
                    WkPitched(m, u, cz, Math.Min(2f, w / n * 0.32f), halfD * 0.6f, eaves + 0.15f, top, 0f, 0f, false, Palette.GlassSky, trim, Surface.PaintArch, false);
                }
            }

            // ---- dock canopy, doors
            var front = new Face(new P3(-hw, 0f, zf), new P3(1f, 0f, 0f), new P3(0f, 0f, -1f), w);
            float canopy = Math.Min(4.4f, eaves - 0.7f);
            float reach = dock + 0.6f;
            // A sloping tin canopy over the whole dock.
            m.Quad(front.At(0f, canopy + 0.55f, 0f), front.At(w, canopy + 0.55f, 0f), front.At(w, canopy, reach), front.At(0f, canopy, reach), roof, Surface.Metal);
            m.Quad(front.At(0f, canopy + 0.55f, 0f), front.At(0f, canopy, reach), front.At(w, canopy, reach), front.At(w, canopy + 0.55f, 0f), Palette.DarkTimber, Surface.Wood);
            m.Panel(front, 0f, canopy - 0.22f, w, canopy, trim, Surface.Wood, reach);

            int doors = WkClamp((int)(w / doorPitch), 2, 7);
            float pitch = w / doors;
            float officeEnd = office && doors >= 3 ? (mirror ? 0 : doors - 1) : -1;
            float dh = Math.Min(canopy - 0.35f, 3.9f);
            for (int i = 0; i < doors; i++)
            {
                float c = (i + 0.5f) * pitch, half = Math.Min(1.7f, pitch * 0.36f);
                int colour = (i + phase) % 3 == 0 ? Palette.Charcoal : colourA;
                if (i == officeEnd)
                {
                    m.Panel(front, c - half, 1.1f, c + half, dh, Palette.Limestone, Surface.PaintArch, 0.04f);
                    if (near)
                    {
                        m.Panel(front, c - half * 0.7f, 1.1f, c - half * 0.15f, 3.1f, Palette.DarkTimber, Surface.Wood, 0.08f);
                        m.Panel(front, c + half * 0.1f, 2f, c + half * 0.8f, 3.1f, Palette.GlassDeep, Surface.Lamp, 0.08f);
                    }
                    continue;
                }
                if (near) m.Panel(front, c - half - 0.18f, 1.1f, c + half + 0.18f, dh + 0.15f, trim, Surface.Stone, 0.03f);
                m.Panel(front, c - half, 1.1f, c + half, dh, colour, Surface.Wood, 0.07f);
                if (!near) continue;
                m.Frame(front, c - half, 1.1f, c + half, dh, 0.18f, 0.16f, 0.3f, Palette.Steel, Surface.Metal);
                m.Panel(front, c - 0.06f, 1.1f, c + 0.06f, dh, trim, Surface.PaintArch, 0.1f);
                m.Panel(front, c - half, 2.3f, c + half, 2.42f, trim, Surface.PaintArch, 0.11f);
            }
            if (near)
            {
                int posts = WkClamp(doors, 2, 6);
                for (int i = 0; i <= posts; i++)
                {
                    float u = 0.15f + (w - 0.3f) * i / posts;
                    WkBox(m, -hw + u - 0.09f, 1.1f, -hd + 0.02f, -hw + u + 0.09f, canopy - 0.1f, -hd + 0.2f, Palette.Charcoal, Surface.Metal, false);
                }
            }
            // Clerestory above the canopy, and windows round the back and ends.
            if (eaves - canopy > 1.3f) m.Panel(front, 0.8f, canopy + 0.8f, w - 0.8f, eaves - 0.3f, Palette.GlassDeep, Surface.Lamp);
            for (int side = 1; side < 4; side++)
            {
                var f = MeshData.Wall(side, 0f, cz, w, halfD * 2f);
                if (!near)
                {
                    m.Panel(f, 0.8f, eaves - 1.7f, f.Length - 0.8f, eaves - 0.6f, Palette.GlassDeep, Surface.Lamp);
                    continue;
                }
                m.Ledge(f, 0f, eaves - 0.35f, f.Length, eaves - 0.1f, 0.15f, trim, Surface.Stone);
                int n = WkClamp((int)(f.Length / 4f), 2, side == 2 ? 9 : 5);
                float b = f.Length / n;
                for (int i = 0; i <= n; i++) m.Strip(f, WkClamp(i * b, 0.18f, f.Length - 0.18f), 0.45f, eaves - 0.35f, 0.36f, 0.13f, trim, Surface.Wood);
                for (int i = 0; i < n; i++)
                {
                    float c = (i + 0.5f) * b, half = Math.Min(1.1f, b * 0.3f);
                    if (side != 2 && i == n / 2) m.Panel(f, c - half, 0.4f, c + half, 3.4f, colourA, Surface.Wood, 0.06f);
                    else WkArched(m, f, c - half, c + half, 2.2f, Math.Min(3.4f, eaves - 1.6f), Palette.GlassDeep, Surface.Lamp, 0.06f, 3);
                }
            }
        }

        // ================================================================ suburban houses

        static void WkDetached(MeshData m, BuildingSpec s, float w, float d, bool near, ref CityRandom random)
        {
            float top = (float)s.Height;
            int wall = s.Wall, mat = WkMat(wall), roof = s.RoofColor, trim = wall == Palette.Cream || wall == Palette.Limestone ? Palette.Ashlar : Palette.Cream;
            bool hip = s.Roof == RoofType.Hip, flat = s.Roof == RoofType.Flat;
            int form = random.Int(0, 3);                    // 0 cottage, 1 front gable, 2 gabled wing, 3 side annex
            bool mirror = random.Chance(0.5);
            int dormers = random.Int(0, 2);
            bool bayWindow = random.Chance(0.45);
            bool timber = random.Chance(0.18);
            int shutter = random.Chance(0.55) ? random.Pick(new[] { Palette.HedgeGreen, Palette.DustyBlue, Palette.DarkTimber, Palette.BrickRed }) : -1;
            int door = random.Pick(new[] { Palette.DarkTimber, Palette.HedgeGreen, Palette.DustyBlue, Palette.BrickRed, Palette.BrickBrown });
            int porch = random.Int(0, 2);                   // hood, porch with posts, bare
            int chimneys = random.Int(1, 2);
            double wingShare = random.Range(0.46, 0.58);
            if (shutter == wall) shutter = Palette.DarkTimber;

            float hw = w * 0.5f, hd = d * 0.5f;
            float ridge = top - 0.55f;
            float eaves = Math.Max(3.2f, Math.Min((float)s.WallHeight, ridge - 1.6f));
            float sign = mirror ? -1f : 1f;
            WkPlinth(m, w, d);

            float x0 = -hw, x1 = hw, zf = -hd + 0.15f;
            if (form == 3)
            {
                // A lower annex (garage or kitchen wing) beside the house.
                float aw = WkClamp(w * 0.28f, 1.8f, 3.4f);
                if (mirror) x0 = -hw + aw; else x1 = hw - aw;
                float ax0 = mirror ? -hw : x1, ax1 = mirror ? x0 : hw, az = -hd + Math.Min(1.4f, d * 0.18f);
                float ah = Math.Min(3f, eaves - 0.6f);
                WkWalls(m, ax0, az, ax1, hd - 0.3f, 0f, ah, wall, mat);
                WkPitched(m, (ax0 + ax1) * 0.5f, (az + hd - 0.3f) * 0.5f, (ax1 - ax0) * 0.5f, (hd - 0.3f - az) * 0.5f, ah, ah + 1f, 0.2f, 0.2f, false, roof, wall, mat, near);
                var af = new Face(new P3(ax0, 0f, az), new P3(1f, 0f, 0f), new P3(0f, 0f, -1f), ax1 - ax0);
                m.Panel(af, 0.25f, 0.4f, ax1 - ax0 - 0.25f, Math.Min(2.5f, ah - 0.3f), door, Surface.Wood);
            }
            else if (form == 2) zf = -hd + Math.Min(1.8f, d * 0.2f);

            float cx = (x0 + x1) * 0.5f, bw = x1 - x0, cz = (zf + hd) * 0.5f, bd = hd - zf;
            WkWalls(m, x0, zf, x1, hd, 0f, eaves, wall, mat);
            bool frontGable = form == 1 && !hip && !flat;
            if (flat)
            {
                WkParapet(m, bw, bd, eaves, Math.Min(eaves + 0.6f, top - 0.6f), wall, mat, trim, roof, near, cz, cx);
                m.Box(cx + sign * bw * 0.18f, eaves + 0.1f, cz + bd * 0.1f, bw * 0.4f, ridge - eaves - 0.1f, bd * 0.45f, wall, mat);
            }
            else if (hip) WkHip(m, cx, eaves, cz, bw, bd, ridge - eaves, 0.4f, roof);
            else if (frontGable) WkPitched(m, cx, cz, bw * 0.5f, bd * 0.5f, eaves, ridge, 0.4f, 0.35f, false, roof, wall, mat, near);
            else WkPitched(m, cx, cz, bd * 0.5f, bw * 0.5f, eaves, ridge, 0.4f, 0.3f, true, roof, wall, mat, near);

            // ---- projecting gabled wing
            float wx0 = 0f, wx1 = 0f;
            if (form == 2)
            {
                float ww = bw * (float)wingShare;
                wx0 = mirror ? x0 + 0.05f : x1 - ww - 0.05f; wx1 = wx0 + ww;
                WkWalls(m, wx0, -hd, wx1, zf, 0f, eaves, wall, mat);
                WkWing(m, (wx0 + wx1) * 0.5f, ww, -hd, zf, bd, eaves, ridge, Math.Min(ridge - 0.15f, eaves + ww * 0.55f), hip, roof, wall, mat, near);
            }

            // ---- chimneys
            int brick = wall == Palette.BrickRed ? Palette.BrickBrown : Palette.BrickRed;
            for (int i = 0; i < chimneys; i++)
            {
                float px = i == 0 ? cx - sign * (bw * 0.5f - (hip ? bw * 0.24f : 0.55f)) : cx + sign * (bw * 0.5f - (hip ? bw * 0.24f : 0.55f));
                float pz = frontGable ? cz + bd * 0.2f : cz + (i == 0 ? 0.35f : -0.1f);
                m.Box(px, eaves, pz, 0.7f, top - eaves - 0.2f, 0.55f, brick, Surface.Brick, false);
                m.Box(px, top - 0.2f, pz, 0.86f, 0.2f, 0.7f, Palette.DarkStone, Surface.Stone);
            }

            // ---- dormers on a ridge that runs across
            if (!frontGable && !flat && dormers > 0 && ridge - eaves > 2f && (!hip || (form != 2 && bw > bd + 1f)))
            {
                int n = form == 2 || hip ? 1 : dormers;
                for (int i = 0; i < n; i++)
                {
                    float u;
                    if (form == 2) u = mirror ? (wx1 + x1) * 0.5f : (x0 + wx0) * 0.5f;
                    else u = cx + (n == 1 ? 0f : (i == 0 ? -1f : 1f) * bw * 0.22f);
                    WkDormer(m, u, zf, bd * 0.5f, eaves, ridge, Math.Min(1.5f, bw * 0.2f), trim, roof, near);
                }
            }

            // ---- front
            var front = new Face(new P3(x0, 0f, zf), new P3(1f, 0f, 0f), new P3(0f, 0f, -1f), bw);
            float fh = eaves * 0.5f;
            var wing = new Face(new P3(wx0, 0f, -hd), new P3(1f, 0f, 0f), new P3(0f, 0f, -1f), wx1 - wx0);
            float open0 = 0f, open1 = bw;                   // the part of the main front not hidden by the wing
            if (form == 2) { if (mirror) open0 = wx1 - x0; else open1 = wx0 - x0; }
            float run = open1 - open0;
            float doorU = open0 + run * (run > 5f ? 0.5f : (mirror ? 0.68f : 0.32f));
            int cols = run > 6.5f ? 3 : 2;

            if (near)
            {
                for (int floor = 0; floor < 2; floor++)
                    for (int i = 0; i < cols; i++)
                    {
                        float u = open0 + run * (i + 0.5f) / cols;
                        float half = Math.Min(0.65f, run / cols * 0.24f);
                        if (floor == 0 && Math.Abs(u - doorU) < half + 0.75f) continue;
                        bool clear = floor == 1 || Math.Abs(u - doorU) > half * 1.7f + 0.85f;
                        WkWindow(m, front, u, floor * fh + 0.95f, half, Math.Min(1.35f, fh - 1.35f), trim, clear ? shutter : -1);
                    }
                WkArched(m, front, doorU - 0.68f, doorU + 0.68f, 0.4f, 2.5f, trim, Surface.Stone, 0.04f, 4);
                m.Panel(front, doorU - 0.5f, 0.4f, doorU + 0.5f, 2.4f, door, Surface.Wood, 0.08f);
                if (porch == 0) m.Ledge(front, doorU - 0.9f, 2.95f, doorU + 0.9f, 3.1f, 0.65f, roof, Surface.Plastic);
                if (porch == 1)
                {
                    m.Ledge(front, doorU - 1.15f, 2.95f, doorU + 1.15f, 3.12f, 0.88f, roof, Surface.Plastic);
                    for (int i = -1; i <= 1; i += 2)
                        WkBox(m, x0 + doorU + i * 1f - 0.08f, 0.4f, zf - 0.82f, x0 + doorU + i * 1f + 0.08f, 2.95f, zf - 0.68f, trim, Surface.Wood, false);
                }
                if (form == 2)
                {
                    float ww = wx1 - wx0;
                    if (bayWindow) WkBay(m, wing, ww * 0.5f - Math.Min(1.4f, ww * 0.36f), ww * 0.5f + Math.Min(1.4f, ww * 0.36f), 0.4f, fh + 0.05f, 0.75f, wall, mat, trim, roof);
                    else WkWindow(m, wing, ww * 0.5f, 0.95f, Math.Min(1.1f, ww * 0.3f), fh - 1.35f, trim, shutter);
                    WkWindow(m, wing, ww * 0.5f, fh + 0.95f, Math.Min(0.7f, ww * 0.22f), Math.Min(1.35f, fh - 1.35f), trim, shutter);
                    WkArched(m, wing, ww * 0.5f - 0.3f, ww * 0.5f + 0.3f, eaves + 0.15f, eaves + 0.6f, Palette.GlassDeep, Surface.Lamp, 0.05f, 3);
                }
                if (frontGable)
                {
                    WkArched(m, front, bw * 0.5f - 0.45f, bw * 0.5f + 0.45f, eaves + 0.3f, eaves + 0.3f + Math.Min(0.8f, (ridge - eaves) * 0.3f), Palette.GlassDeep, Surface.Lamp, 0.05f, 4);
                }
                if (form != 2 && bayWindow && run * 0.5f - 0.75f > 2.2f)
                {
                    float c = doorU + (mirror ? -1f : 1f) * run * 0.31f;
                    WkBay(m, front, c - 1.05f, c + 1.05f, 0.4f, fh + 0.05f, 0.7f, wall, mat, trim, roof);
                }
                // String course, or half-timbering on the upper floor.
                if (timber)
                {
                    m.Panel(front, open0, fh + 0.05f, open1, fh + 0.22f, Palette.DarkTimber, Surface.Wood, 0.022f);
                    m.Panel(front, open0, eaves - 0.2f, open1, eaves - 0.04f, Palette.DarkTimber, Surface.Wood, 0.022f);
                    for (int i = 0; i <= cols; i++)
                    {
                        float u = WkClamp(open0 + run * i / cols, open0 + 0.08f, open1 - 0.08f);
                        m.Panel(front, u - 0.08f, fh + 0.22f, u + 0.08f, eaves - 0.2f, Palette.DarkTimber, Surface.Wood, 0.022f);
                    }
                }
                else m.Panel(front, open0, fh + 0.1f, open1, fh + 0.24f, trim, Surface.Stone, 0.03f);
                for (int side = 1; side < 4; side++)
                {
                    var f = MeshData.Wall(side, cx, cz, bw, bd);
                    bool annexWall = form == 3 && ((side == 3 && mirror) || (side == 1 && !mirror));
                    int n = side == 2 && bw > 7f ? 3 : 2;
                    for (int floor = annexWall ? 1 : 0; floor < 2; floor++)
                        for (int i = 0; i < n; i++)
                        {
                            float u = f.Length * (i + 0.5f) / n;
                            WkWindow(m, f, u, floor * fh + 0.95f, Math.Min(0.55f, f.Length / n * 0.22f), Math.Min(1.3f, fh - 1.35f), trim, -1);
                        }
                }
            }
            else
            {
                for (int floor = 0; floor < 2; floor++)
                    m.Panel(front, open0 + 0.6f, floor * fh + 1f, open1 - 0.6f, floor * fh + 2f, Palette.GlassDeep, Surface.Lamp);
                if (form == 2)
                    for (int floor = 0; floor < 2; floor++)
                        m.Panel(wing, 0.7f, floor * fh + 1f, wx1 - wx0 - 0.7f, floor * fh + 2f, Palette.GlassDeep, Surface.Lamp);
            }
        }

        static void WkSemi(MeshData m, BuildingSpec s, float w, float d, bool near, ref CityRandom random)
        {
            float top = (float)s.Height;
            int wall = s.Wall, mat = WkMat(wall), roof = s.RoofColor, trim = wall == Palette.Cream || wall == Palette.Limestone ? Palette.Ashlar : Palette.Cream;
            bool hip = s.Roof == RoofType.Hip, flat = s.Roof == RoofType.Flat;
            int form = random.Int(0, 2);                    // 0 gabled wings at the ends, 1 paired central gables, 2 dormers and bays
            bool twoTone = random.Chance(0.45);
            int other = random.Pick(new[] { Palette.Cream, Palette.Butter, Palette.Sage, Palette.Peach, Palette.DustyBlue, Palette.Limestone });
            int door = random.Pick(new[] { Palette.DarkTimber, Palette.HedgeGreen, Palette.DustyBlue, Palette.BrickRed });
            bool doorsOut = random.Chance(0.35);
            bool endChimneys = random.Chance(0.5);
            int shutter = random.Chance(0.4) ? random.Pick(new[] { Palette.HedgeGreen, Palette.DarkTimber, Palette.DustyBlue }) : -1;
            if (other == wall) other = wall == Palette.Cream ? Palette.Butter : Palette.Cream;
            int wall2 = twoTone ? other : wall;
            int mat2 = twoTone ? Surface.PaintArch : mat;

            float hw = w * 0.5f, hd = d * 0.5f;
            float ridge = top - 0.55f;
            float eaves = Math.Max(3.2f, Math.Min((float)s.WallHeight, ridge - 1.6f));
            WkPlinth(m, w, d);
            float zf = form == 2 || flat ? -hd + 0.6f : -hd + Math.Min(1.5f, d * 0.18f);
            float cz = (zf + hd) * 0.5f, bd = hd - zf;

            // Two halves of one house, each with its own paint.
            for (int h = 0; h < 2; h++)
            {
                float a = h == 0 ? -hw : 0f, b = h == 0 ? 0f : hw;
                int c = h == 0 ? wall : wall2, cm = h == 0 ? mat : mat2;
                var f = new Face(new P3(a, 0f, zf), new P3(1f, 0f, 0f), new P3(0f, 0f, -1f), hw);
                var bk = new Face(new P3(b, 0f, hd), new P3(-1f, 0f, 0f), new P3(0f, 0f, 1f), hw);
                var end = MeshData.Wall(h == 0 ? 3 : 1, 0f, cz, w, bd);
                m.Panel(f, 0f, 0f, hw, eaves, c, cm, 0f);
                m.Panel(bk, 0f, 0f, hw, eaves, c, cm, 0f);
                m.Panel(end, 0f, 0f, end.Length, eaves, c, cm, 0f);
                if (!hip && !flat)
                {
                    float x = h == 0 ? -hw : hw;
                    if (h == 0) m.Tri(new P3(x, eaves, hd), new P3(x, ridge, cz), new P3(x, eaves, zf), c, cm);
                    else m.Tri(new P3(x, eaves, zf), new P3(x, ridge, cz), new P3(x, eaves, hd), c, cm);
                }
            }
            if (flat)
            {
                WkParapet(m, w, bd, eaves, Math.Min(eaves + 0.6f, top - 0.6f), wall, mat, trim, roof, near, cz);
                for (int h = -1; h <= 1; h += 2) m.Box(h * w * 0.2f, eaves + 0.1f, cz + 0.5f, w * 0.22f, ridge - eaves - 0.1f, bd * 0.45f, h < 0 ? wall : wall2, mat2);
            }
            else if (hip) WkHip(m, 0f, eaves, cz, w, bd, ridge - eaves, 0.4f, roof);
            else WkPitched(m, 0f, cz, bd * 0.5f, hw, eaves, ridge, 0.4f, 0.3f, true, roof, wall, mat, near, caps: false);

            // Party-wall stack, and optionally one at each end.
            int brick = wall == Palette.BrickRed || wall2 == Palette.BrickRed ? Palette.BrickBrown : Palette.BrickRed;
            WkStack(m, 0f, cz, 1.3f, 0.7f, eaves, top, brick, near);
            if (endChimneys)
                for (int h = -1; h <= 1; h += 2)
                    WkStack(m, h * (hip ? hw * 0.55f : hw - 0.5f), cz + 0.3f, 0.6f, 0.55f, eaves, top - 0.3f, brick, near);

            float fh = eaves * 0.5f;
            float wingW = Math.Min(hw * 0.56f, 3.4f);
            for (int h = 0; h < 2; h++)
            {
                float dir = h == 0 ? -1f : 1f;              // outward from the party wall
                int c = h == 0 ? wall : wall2, cm = h == 0 ? mat : mat2;
                float wingX = 0f;
                var wing = default(Face);
                if (form < 2 && !flat)
                {
                    wingX = form == 0 ? dir * (hw - wingW * 0.5f - 0.1f) : dir * (wingW * 0.5f + 0.02f);
                    WkWalls(m, wingX - wingW * 0.5f, -hd, wingX + wingW * 0.5f, zf, 0f, eaves, c, cm);
                    WkWing(m, wingX, wingW, -hd, zf, bd, eaves, ridge, Math.Min(ridge - 0.2f, eaves + wingW * 0.6f), hip, roof, c, cm, near);
                    wing = new Face(new P3(wingX - wingW * 0.5f, 0f, -hd), new P3(1f, 0f, 0f), new P3(0f, 0f, -1f), wingW);
                }
                else if (!flat && ridge - eaves > 2f) WkDormer(m, dir * hw * (hip ? 0.34f : 0.5f), zf, bd * 0.5f, eaves, ridge, 1.4f, trim, roof, near);

                var f = new Face(new P3(h == 0 ? -hw : 0f, 0f, zf), new P3(1f, 0f, 0f), new P3(0f, 0f, -1f), hw);
                // Free stretch of this half's front, in face coordinates.
                float u0 = 0f, u1 = hw;
                if (form < 2 && !flat)
                {
                    bool wingAtLow = (form == 0) == (h == 0);
                    if (wingAtLow) u0 = wingW + 0.1f; else u1 = hw - wingW - 0.1f;
                }
                float run = u1 - u0;
                bool doorLow = (h == 1) != doorsOut;
                float doorU = doorLow ? u0 + Math.Min(0.9f, run * 0.4f) : u1 - Math.Min(0.9f, run * 0.4f);
                if (!near)
                {
                    m.Panel(f, u0 + 0.5f, fh + 1f, u1 - 0.5f, fh + 2f, Palette.GlassDeep, Surface.Lamp);
                    if (form < 2 && !flat) m.Panel(wing, 0.6f, 1f, wingW - 0.6f, fh + 2f, Palette.GlassDeep, Surface.Lamp);
                    continue;
                }
                m.Panel(f, doorU - 0.62f, 0.4f, doorU + 0.62f, 2.55f, trim, Surface.Stone, 0.04f);
                m.Panel(f, doorU - 0.46f, 0.4f, doorU + 0.46f, 2.42f, door, Surface.Wood, 0.08f);
                m.Ledge(f, doorU - 0.82f, 2.62f, doorU + 0.82f, 2.8f, 0.6f, roof, Surface.Plastic);
                float other0 = doorLow ? doorU + 0.75f : u0, other1 = doorLow ? u1 : doorU - 0.75f;
                if (other1 - other0 > 1.1f)
                {
                    float c0 = (other0 + other1) * 0.5f, half = Math.Min(0.75f, (other1 - other0) * 0.33f);
                    if (form == 2 && other1 - other0 > 2.2f) WkBay(m, f, c0 - 1f, c0 + 1f, 0.4f, fh + 0.05f, 0.55f, c, cm, trim, roof);
                    else WkWindow(m, f, c0, 0.95f, half, fh - 1.35f, trim, shutter);
                    WkWindow(m, f, c0, fh + 0.95f, half, Math.Min(1.3f, fh - 1.35f), trim, shutter);
                }
                WkWindow(m, f, doorU, fh + 0.95f, 0.4f, Math.Min(1.3f, fh - 1.35f), trim, -1);
                if (form < 2 && !flat)
                {
                    float half = Math.Min(0.8f, wingW * 0.28f);
                    WkWindow(m, wing, wingW * 0.5f, 0.95f, half, fh - 1.35f, trim, -1);
                    WkWindow(m, wing, wingW * 0.5f, fh + 0.95f, half, Math.Min(1.3f, fh - 1.35f), trim, -1);
                    m.Panel(wing, wingW * 0.5f - 0.25f, eaves + 0.15f, wingW * 0.5f + 0.25f, eaves + 0.65f, Palette.GlassDeep, Surface.Lamp, 0.05f);
                }
                var end = MeshData.Wall(h == 0 ? 3 : 1, 0f, cz, w, bd);
                var back = new Face(new P3(h == 0 ? 0f : hw, 0f, hd), new P3(-1f, 0f, 0f), new P3(0f, 0f, 1f), hw);
                for (int floor = 0; floor < 2; floor++)
                    for (int i = 0; i < 2; i++)
                    {
                        WkWindow(m, end, end.Length * (i + 0.5f) / 2f, floor * fh + 0.95f, 0.45f, Math.Min(1.25f, fh - 1.35f), trim, -1);
                        WkWindow(m, back, hw * (i + 0.5f) / 2f, floor * fh + 0.95f, Math.Min(0.55f, hw * 0.12f), Math.Min(1.25f, fh - 1.35f), trim, -1);
                    }
            }
            if (near)
            {
                var f = MeshData.Wall(0, 0f, cz, w, bd);
                if (form != 1 || flat) m.Ledge(f, hw - 0.14f, 0.4f, hw + 0.14f, eaves, 0.12f, trim, Surface.Stone);
            }
        }

        // ================================================================ railway station

        static void WkStation(MeshData m, BuildingSpec s, float w, float d, bool near, ref CityRandom random)
        {
            float top = (float)s.Height;
            int wall = s.Wall, mat = WkMat(wall), roof = s.RoofColor, trim = wall == Palette.Ashlar ? Palette.Cream : s.Trim;
            bool left = random.Chance(0.5);                 // clock tower end
            int entranceArches = random.Chance(0.5) ? 3 : 1;
            int dome = random.Chance(0.5) ? Palette.CopperPatina : roof;

            float hw = w * 0.5f, hd = d * 0.5f;
            float headD = WkClamp(d * 0.34f, 5f, 10f);
            float zf = -hd + 0.6f, zb = zf + headD;
            float wingH = top * 0.4f;
            WkPlinth(m, w, d);

            // ---- train hall: tall glazed vault behind the head house, with low side aisles
            float tw = w * 0.7f, spring = top * 0.3f, rise = top * 0.55f;
            float hz0 = zb - 0.5f, hz1 = hd - 0.3f;
            WkWalls(m, -tw * 0.5f, hz0, tw * 0.5f, hz1, 0f, spring, wall, mat);
            int seg = near ? 12 : 6;
            var vy = WkArcHeights(tw * 0.5f, spring, rise, seg, out var vx);
            for (int i = 0; i < seg; i++)
            {
                bool glazed = i >= seg / 3 && i < seg - seg / 3;
                WkStrip(m, vx[i], vy[i], vx[i + 1], vy[i + 1], false, hz0, hz1, glazed ? Palette.GlassSky : roof, glazed ? Surface.Lamp : Surface.Metal);
            }
            WkProfileCaps(m, vx, vy, false, hz0, hz1, spring, wall, mat);
            // Ribs standing proud of the vault.
            int ribs = WkClamp((int)((hz1 - hz0) / (near ? 3.2f : 8f)), 1, 5);
            for (int r = 0; r <= ribs; r++)
            {
                float z = WkClamp(hz0 + (hz1 - hz0) * r / ribs, hz0 + 0.2f, hz1 - 0.2f);
                for (int i = 0; i < seg; i++)
                    WkStrip(m, vx[i] * 1.012f, vy[i] + 0.18f, vx[i + 1] * 1.012f, vy[i + 1] + 0.18f, false, z - 0.2f, z + 0.2f, trim, Surface.Metal);
            }
            // Great end screens: a half-round of glass with radiating mullions.
            for (int end = 0; end < 2; end++)
            {
                var f = end == 0
                    ? new Face(new P3(-tw * 0.5f, 0f, hz0), new P3(1f, 0f, 0f), new P3(0f, 0f, -1f), tw)
                    : new Face(new P3(tw * 0.5f, 0f, hz1), new P3(-1f, 0f, 0f), new P3(0f, 0f, 1f), tw);
                float rx = tw * 0.5f - 1.2f, ry = rise - 1.2f;
                WkHalfDisc(m, f, tw * 0.5f, spring + 0.2f, rx, ry, Palette.GlassDeep, Surface.Lamp, 0.05f, near ? 12 : 6);
                if (!near) continue;
                for (int i = 1; i < 8; i++)
                {
                    double a = Math.PI * i / 8.0;
                    float u1 = tw * 0.5f + (float)Math.Cos(a) * rx, v1 = spring + 0.2f + (float)Math.Sin(a) * ry;
                    WkStroke(m, f, tw * 0.5f, spring + 0.25f, u1, v1, 0.22f, trim, 0.1f);
                }
                WkArcBand(m, f, tw * 0.5f, spring + 0.2f, rx, ry, 0.45f, trim, Surface.Stone, 0.12f, 12);
                if (end == 1)
                    for (int i = 0; i < 5; i++)
                        WkArched(m, f, tw * (i + 0.5f) / 5f - tw * 0.07f, tw * (i + 0.5f) / 5f + tw * 0.07f, 0.4f, spring * 0.6f, Palette.Charcoal, Surface.Matte, 0.06f, 4);
            }
            // Side aisles.
            for (int side = -1; side <= 1; side += 2)
            {
                float a0 = side < 0 ? -hw + 0.2f : tw * 0.5f, a1 = side < 0 ? -tw * 0.5f : hw - 0.2f;
                float ah = spring * 0.62f;
                WkWalls(m, a0, zb, a1, hz1 - 0.4f, 0f, ah, wall, mat);
                float outerX = side < 0 ? a0 : a1, innerX = side < 0 ? a1 : a0;
                float[] px = side < 0 ? new[] { outerX, innerX } : new[] { innerX, outerX };
                float[] py = side < 0 ? new[] { ah, spring } : new[] { spring, ah };
                WkProfile(m, px, py, false, zb, hz1 - 0.4f, roof);
                WkProfileCaps(m, px, py, false, zb, hz1 - 0.4f, ah, wall, mat);
                var f = side < 0
                    ? new Face(new P3(a0, 0f, hz1 - 0.4f), new P3(0f, 0f, -1f), new P3(-1f, 0f, 0f), hz1 - 0.4f - zb)
                    : new Face(new P3(a1, 0f, zb), new P3(0f, 0f, 1f), new P3(1f, 0f, 0f), hz1 - 0.4f - zb);
                if (near)
                {
                    int n = WkClamp((int)(f.Length / 3.2f), 2, 6);
                    for (int i = 0; i < n; i++)
                    {
                        float c = f.Length * (i + 0.5f) / n;
                        WkArched(m, f, c - 0.8f, c + 0.8f, 1.2f, Math.Max(2f, ah - 1.6f), Palette.GlassDeep, Surface.Lamp, 0.06f, 4);
                    }
                    m.Ledge(f, 0f, ah - 0.35f, f.Length, ah - 0.05f, 0.25f, trim, Surface.Stone);
                }
                else m.Panel(f, 0.8f, 1.5f, f.Length - 0.8f, ah - 1f, Palette.GlassDeep, Surface.Lamp);
            }

            // ---- head house wings
            float cw = w * 0.28f, pw = WkClamp(w * 0.11f, 3.5f, 7f);
            WkWalls(m, -hw + 0.1f, zf, hw - 0.1f, zb, 0f, wingH, wall, mat);
            m.Frustum(0f, wingH, (zf + zb) * 0.5f, w - 0.2f, headD, top * 0.11f, Math.Min(1.6f, headD * 0.25f), roof, Palette.Charcoal);
            var front = new Face(new P3(-hw, 0f, zf), new P3(1f, 0f, 0f), new P3(0f, 0f, -1f), w);
            var backFace = new Face(new P3(hw, 0f, zb), new P3(-1f, 0f, 0f), new P3(0f, 0f, 1f), w);
            m.Ledge(front, 0.1f, wingH - 0.45f, w - 0.1f, wingH, 0.4f, trim, Surface.Stone);
            m.Ledge(front, 0.1f, wingH * 0.5f, w - 0.1f, wingH * 0.5f + 0.25f, 0.2f, trim, Surface.Stone);

            // Arcade and upper windows along the wings.
            float wingLen = hw - cw * 0.5f - pw;
            for (int side = 0; side < 2; side++)
            {
                float start = side == 0 ? pw : hw + cw * 0.5f;
                if (!near)
                {
                    m.Panel(front, start + 0.6f, 0.8f, start + wingLen - 0.6f, wingH * 0.42f, Palette.Charcoal, Surface.Matte);
                    m.Panel(front, start + 0.6f, wingH * 0.62f, start + wingLen - 0.6f, wingH * 0.84f, Palette.GlassDeep, Surface.Lamp);
                    continue;
                }
                int n = WkClamp((int)(wingLen / 2.8f), 2, 7);
                for (int i = 0; i < n; i++)
                {
                    float c = start + wingLen * (i + 0.5f) / n, half = Math.Min(1f, wingLen / n * 0.34f);
                    WkArched(m, front, c - half - 0.22f, c + half + 0.22f, 0.4f, wingH * 0.3f, trim, Surface.Stone, 0.04f, 5);
                    WkArched(m, front, c - half, c + half, 0.4f, wingH * 0.3f, Palette.Charcoal, Surface.Matte, 0.1f, 5);
                    m.Panel(front, c - half * 0.8f - 0.15f, wingH * 0.6f, c + half * 0.8f + 0.15f, wingH * 0.86f, trim, Surface.Stone, 0.04f);
                    m.Panel(front, c - half * 0.8f, wingH * 0.62f, c + half * 0.8f, wingH * 0.84f, Palette.GlassDeep, Surface.Lamp, 0.09f);
                    if (side == 0 || i >= 0)
                        WkDormerBox(m, -hw + c, zf + 0.35f, wingH + top * 0.02f, Math.Min(1.1f, half * 1.4f), top * 0.055f, trim, roof);
                }
            }

            // ---- end pavilions, one of which carries the clock tower
            for (int side = -1; side <= 1; side += 2)
            {
                float x0 = side < 0 ? -hw : hw - pw, x1 = x0 + pw, cx = (x0 + x1) * 0.5f;
                bool tower = (side < 0) == left;
                float ph = tower ? top * 0.66f : top * 0.49f;
                float pz = -hd + 0.15f, pd = tower ? Math.Min(pw, headD) : headD - 0.2f;
                WkWalls(m, x0, pz, x1, pz + pd, 0f, ph, wall, mat);
                var f = new Face(new P3(x0, 0f, pz), new P3(1f, 0f, 0f), new P3(0f, 0f, -1f), pw);
                WkBox(m, x0 - 0.25f, ph, pz - 0.25f, x1 + 0.25f, ph + 0.4f, pz + pd + 0.25f, trim, Surface.Stone);
                if (tower)
                {
                    // Belfry stage, clock and copper spire.
                    float bh = top * 0.12f, inset = 0.45f;
                    WkWalls(m, x0 + inset, pz + inset, x1 - inset, pz + pd - inset, ph + 0.4f, ph + 0.4f + bh, wall, mat);
                    float by = ph + 0.4f + bh;
                    WkBox(m, x0 + inset - 0.2f, by, pz + inset - 0.2f, x1 - inset + 0.2f, by + 0.3f, pz + pd - inset + 0.2f, trim, Surface.Stone);
                    float sw = pw - inset * 2f, sd = pd - inset * 2f;
                    m.Frustum(cx, by + 0.3f, pz + pd * 0.5f, sw, sd, top * 0.07f, Math.Min(sw, sd) * 0.22f, dome, dome, Surface.Metal);
                    float sy = by + 0.3f + top * 0.07f;
                    WkPyramid(m, cx, sy, pz + pd * 0.5f, sw * 0.5f, sd * 0.5f, top - sy, dome);
                    for (int i = 0; i < 4; i++)
                    {
                        var tf = MeshData.Wall(i, cx, pz + pd * 0.5f, pw, pd);
                        float r = Math.Min(tf.Length * 0.3f, top * 0.07f);
                        WkClock(m, tf, tf.Length * 0.5f, ph - r - 0.6f, r, near ? 12 : 6);
                        if (near)
                        {
                            var bf = MeshData.Wall(i, cx, pz + pd * 0.5f, sw, sd);
                            for (int k = -1; k <= 1; k += 2)
                                WkArched(m, bf, bf.Length * 0.5f + k * bf.Length * 0.2f - 0.4f, bf.Length * 0.5f + k * bf.Length * 0.2f + 0.4f, ph + 0.8f, by - 0.9f, Palette.Charcoal, Surface.Matte, 0.05f, 4);
                        }
                    }
                }
                else
                {
                    m.Frustum(cx, ph + 0.4f, pz + pd * 0.5f, pw, pd, top * 0.16f, Math.Min(pw, pd) * 0.3f, roof, Palette.Charcoal);
                    if (near)
                    {
                        WkDormerBox(m, cx, pz + 0.35f, ph + 0.6f, pw * 0.32f, top * 0.07f, trim, roof);
                        WkArched(m, f, pw * 0.5f - 1f, pw * 0.5f + 1f, wingH * 0.62f, ph - 2f, Palette.GlassDeep, Surface.Lamp, 0.08f, 6);
                    }
                }
                if (near)
                {
                    WkArched(m, f, pw * 0.5f - 1.2f, pw * 0.5f + 1.2f, 0.4f, wingH * 0.3f, trim, Surface.Stone, 0.04f, 6);
                    WkArched(m, f, pw * 0.5f - 0.9f, pw * 0.5f + 0.9f, 0.4f, wingH * 0.3f, Palette.DarkTimber, Surface.Wood, 0.1f, 6);
                    for (int k = 0; k <= 1; k++) m.Ledge(f, k * (pw - 0.45f), 0.4f, k * (pw - 0.45f) + 0.45f, ph, 0.12f, trim, Surface.Stone);
                }
                else m.Panel(f, pw * 0.3f, 0.5f, pw * 0.7f, wingH * 0.45f, Palette.Charcoal, Surface.Matte);
            }

            // ---- entrance pavilion with the great arch and clock gable
            float eh = top * 0.56f, ez = -hd + 0.05f;
            float ex0 = -cw * 0.5f, ex1 = cw * 0.5f;
            WkWalls(m, ex0, ez, ex1, zf + 1.4f, 0f, eh, wall, mat);
            var entry = new Face(new P3(ex0, 0f, ez), new P3(1f, 0f, 0f), new P3(0f, 0f, -1f), cw);
            m.Ledge(entry, -0.2f, eh - 0.5f, cw + 0.2f, eh, 0.45f, trim, Surface.Stone);
            WkPitched(m, 0f, (ez + zf + 1.4f) * 0.5f, cw * 0.5f, (zf + 1.4f - ez) * 0.5f, eh, top * 0.78f, 0f, 0f, false, roof, wall, mat, false);
            float clockR = Math.Min(cw * 0.13f, top * 0.075f);
            WkClock(m, entry, cw * 0.5f, eh + clockR + top * 0.02f, clockR, near ? 14 : 8);
            float archR = entranceArches == 1 ? cw * 0.36f : cw * 0.14f;
            float archSpring = entranceArches == 1 ? eh - 0.9f - Math.Min(archR, eh * 0.42f) : eh * 0.55f;
            for (int i = 0; i < entranceArches; i++)
            {
                float c = entranceArches == 1 ? cw * 0.5f : cw * (0.2f + 0.3f * i);
                if (near)
                {
                    WkArched(m, entry, c - archR - 0.4f, c + archR + 0.4f, 0.4f, archSpring, trim, Surface.Stone, 0.04f, 10);
                    WkArched(m, entry, c - archR, c + archR, 0.4f, archSpring, Palette.GlassDeep, Surface.Lamp, 0.09f, 10);
                    for (int k = -1; k <= 1; k++)
                        m.Panel(entry, c + k * archR * 0.5f - 0.09f, 3.4f, c + k * archR * 0.5f + 0.09f, archSpring + archR * (k == 0 ? 0.95f : 0.8f), trim, Surface.Metal, 0.13f);
                    m.Panel(entry, c - archR, archSpring - 0.1f, c + archR, archSpring + 0.1f, trim, Surface.Metal, 0.14f);
                }
                else WkArched(m, entry, c - archR, c + archR, 0.4f, archSpring, Palette.GlassDeep, Surface.Lamp, 0.09f, 3);
            }
            if (near)
            {
                // Iron-and-glass canopy, doors and corner piers with finials.
                m.Ledge(entry, 0.4f, 3.2f, cw - 0.4f, 3.45f, 0.85f, Palette.CopperPatina, Surface.Metal);
                for (int i = 0; i < 4; i++) m.Panel(entry, cw * (0.16f + 0.19f * i), 0.4f, cw * (0.16f + 0.19f * i) + cw * 0.11f, 2.8f, Palette.DarkTimber, Surface.Wood, 0.15f);
                for (int k = 0; k <= 1; k++)
                {
                    float u = k * (cw - 0.7f);
                    m.Ledge(entry, u, 0.4f, u + 0.7f, eh - 0.5f, 0.2f, trim, Surface.Stone);
                }
                m.Ledge(backFace, 0.1f, wingH - 0.4f, w - 0.1f, wingH, 0.3f, trim, Surface.Stone);
                for (int side = 1; side <= 3; side += 2)
                {
                    var f = MeshData.Wall(side, 0f, (zf + zb) * 0.5f, w - 0.2f, headD);
                    for (int i = 0; i < 2; i++)
                        WkArched(m, f, headD * (0.3f + 0.4f * i) - 0.7f, headD * (0.3f + 0.4f * i) + 0.7f, wingH * 0.6f, wingH * 0.76f, Palette.GlassDeep, Surface.Lamp, 0.05f, 4);
                }
            }
            for (int k = -1; k <= 1; k += 2)
            {
                float x = k * (cw * 0.5f - 0.35f);
                WkBox(m, x - 0.45f, eh, ez - 0.05f, x + 0.45f, eh + top * 0.07f, ez + 0.85f, trim, Surface.Stone, false);
                WkPyramid(m, x, eh + top * 0.07f, ez + 0.4f, 1.1f, 1.1f, top * 0.06f, dome);
            }
        }

        // ================================================================ harbour landmarks

        static void WkSilo(MeshData m, BuildingSpec s, float w, float d, bool near, ref CityRandom random)
        {
            float top = (float)s.Height;
            int wall = s.Wall, mat = Surface.Concrete, roof = s.RoofColor;
            bool left = random.Chance(0.5);
            bool domed = random.Chance(0.4);
            int extra = random.Int(0, 1);
            int band = random.Pick(new[] { Palette.BrickRed, Palette.Ashlar, Palette.DarkStone });
            int towerWall = random.Chance(0.6) ? Palette.BrickRed : Palette.TowerConcrete;
            if (towerWall == wall) towerWall = Palette.BrickBrown;

            float hw = w * 0.5f, hd = d * 0.5f, sign = left ? -1f : 1f;
            float tw = WkClamp(w * 0.2f, 3.5f, 8f), td = Math.Min(d - 0.6f, tw * 1.25f);
            float run = w - tw - 0.4f;
            int rows = d > run / 3f ? 2 : 1;
            int n = WkClamp((int)Math.Round(run / (d / rows)) + extra, 2, 6);
            float r = Math.Min(run / (2f * n), d / (2f * rows));
            float x0 = left ? -hw + tw + 0.4f : -hw;
            float pitch = run / n;
            float siloTop = top * 0.68f, capTop = siloTop + Math.Min(domed ? r * 0.7f : r * 0.5f, top * 0.09f);
            int sides = near ? 12 : 7;

            WkPlinth(m, w, d);
            // Loading base under the bins.
            WkBox(m, x0, 0.4f, -hd + 0.1f, x0 + run, 3.6f, hd - 0.1f, Palette.DarkStone, Surface.Stone);
            for (int row = 0; row < rows; row++)
            {
                float z = rows == 1 ? 0f : (row == 0 ? -1f : 1f) * (hd - r - 0.05f);
                for (int i = 0; i < n; i++)
                {
                    float x = x0 + pitch * (i + 0.5f);
                    WkCyl(m, x, 3.6f, z, r, r, siloTop - 3.6f, sides, wall, mat, false);
                    if (domed)
                    {
                        WkCyl(m, x, siloTop, z, r, r * 0.72f, (capTop - siloTop) * 0.65f, sides, roof, Surface.Metal, false);
                        WkCyl(m, x, siloTop + (capTop - siloTop) * 0.65f, z, r * 0.72f, 0f, (capTop - siloTop) * 0.35f, sides, roof, Surface.Metal, false);
                    }
                    else WkCyl(m, x, siloTop, z, r, 0f, capTop - siloTop, sides, roof, Surface.Metal, false);
                    WkCyl(m, x, siloTop - 0.7f, z, r * 1.035f, r * 1.035f, 0.55f, sides, band, Surface.Concrete, false);
                    if (near)
                    {
                        WkCyl(m, x, 3.6f, z, r * 1.035f, r * 1.035f, 0.5f, sides, band, Surface.Concrete, false);
                        WkCyl(m, x, top * 0.36f, z, r * 1.02f, r * 1.02f, 0.25f, sides, Palette.Steel, Surface.Metal, false);
                        WkCyl(m, x, top * 0.52f, z, r * 1.02f, r * 1.02f, 0.25f, sides, Palette.Steel, Surface.Metal, false);
                    }
                }
            }
            // Conveyor gallery over the bins, on short trestles.
            float gy = capTop + 0.2f, gh = top * 0.09f;
            float gx0 = x0 + pitch * 0.4f, gx1 = x0 + run - pitch * 0.4f;
            if (left) gx0 = -hw + tw; else gx1 = hw - tw;
            WkWalls(m, gx0, -1.6f, gx1, 1.6f, gy, gy + gh, towerWall, WkMat(towerWall));
            WkPitched(m, (gx0 + gx1) * 0.5f, 0f, 1.6f, (gx1 - gx0) * 0.5f, gy + gh, gy + gh + 1.1f, 0.25f, 0f, true, roof, towerWall, WkMat(towerWall), false);
            for (int i = 0; i < n; i++)
            {
                float x = x0 + pitch * (i + 0.5f);
                WkBox(m, x - 0.25f, siloTop, -1.2f, x + 0.25f, gy, 1.2f, Palette.Steel, Surface.Metal, false);
            }
            for (int side = 0; side <= 2; side += 2)
            {
                var f = MeshData.Wall(side, (gx0 + gx1) * 0.5f, 0f, gx1 - gx0, 3.2f);
                if (near) m.Windows(f, gy, 1, gh, 2.4f, 0.5f, 0.45f, Palette.GlassDeep, 0.5f);
                else m.Panel(f, 0.8f, gy + gh * 0.3f, f.Length - 0.8f, gy + gh * 0.7f, Palette.GlassDeep, Surface.Lamp);
            }

            // ---- elevator house
            float tx0 = left ? -hw : hw - tw, tx1 = tx0 + tw, cx = (tx0 + tx1) * 0.5f, tz = -hd + 0.1f;
            float th = top - tw * 0.32f - 1.2f;
            WkWalls(m, tx0, tz, tx1, tz + td, 0f, th, towerWall, WkMat(towerWall));
            WkBox(m, tx0 - 0.3f, th, tz - 0.3f, tx1 + 0.3f, th + 0.5f, tz + td + 0.3f, Palette.Ashlar, Surface.Stone);
            WkPitched(m, cx, tz + td * 0.5f, tw * 0.5f, td * 0.5f, th + 0.5f, top, 0.25f, 0.25f, false, roof, towerWall, WkMat(towerWall), false);
            var tf = new Face(new P3(tx0, 0f, tz), new P3(1f, 0f, 0f), new P3(0f, 0f, -1f), tw);
            if (near)
            {
                for (int i = 0; i < 4; i++)
                {
                    var f = MeshData.Wall(i, cx, tz + td * 0.5f, tw, td);
                    m.Ledge(f, 0f, th * 0.82f, f.Length, th * 0.82f + 0.35f, 0.18f, Palette.Ashlar, Surface.Stone);
                    for (int k = 0; k < 3; k++)
                    {
                        float c = f.Length * (k + 0.5f) / 3f;
                        WkArched(m, f, c - f.Length * 0.09f, c + f.Length * 0.09f, th * 0.87f, th * 0.93f, Palette.GlassDeep, Surface.Lamp, 0.06f, 4);
                        m.Panel(f, c - 0.09f, 4.5f, c + 0.09f, th * 0.8f, Palette.Ashlar, Surface.Stone, 0.05f);
                    }
                }
                for (float y = 5f; y < th * 0.78f; y += 4f)
                    m.Panel(tf, tw * 0.28f, y, tw * 0.72f, y + 1.5f, Palette.GlassDeep, Surface.Lamp, 0.09f);
                WkArched(m, tf, tw * 0.25f, tw * 0.75f, 0.4f, 2.8f, Palette.DarkTimber, Surface.Wood, 0.06f, 5);
                // Name board and dock doors along the base.
                m.Panel(tf, tw * 0.08f, th * 0.82f - 2.4f, tw * 0.92f, th * 0.82f - 0.6f, Palette.Cream, Surface.PaintArch, 0.12f);
                var baseFace = new Face(new P3(x0, 0f, -hd + 0.1f), new P3(1f, 0f, 0f), new P3(0f, 0f, -1f), run);
                for (int i = 0; i < n; i++)
                {
                    float c = run * (i + 0.5f) / n;
                    m.Panel(baseFace, c - Math.Min(1.2f, pitch * 0.3f), 0.4f, c + Math.Min(1.2f, pitch * 0.3f), 2.9f, Palette.DarkTimber, Surface.Wood, 0.05f);
                }
                m.Ledge(baseFace, 0f, 3.15f, run, 3.4f, 0.7f, roof, Surface.Metal);
            }
            else m.Panel(tf, tw * 0.3f, 4f, tw * 0.7f, th * 0.8f, Palette.GlassDeep, Surface.Lamp);
        }

        static void WkCrane(MeshData m, BuildingSpec s, float w, float d, bool near, ref CityRandom random)
        {
            float top = (float)s.Height;
            int steel = s.Wall, house = random.Pick(new[] { Palette.Cream, Palette.BrickRed, Palette.DustyBlue, Palette.Sage });
            if (house == steel) house = Palette.Cream;
            bool gantry = random.Chance(0.35);
            float sign = random.Chance(0.5) ? -1f : 1f;
            double luff = random.Range(0.82, 1.0);

            float hw = w * 0.5f, hd = d * 0.5f;
            float a = Math.Min(w * 0.24f, 5f), b = d * 0.4f;
            float deck = top * 0.34f;
            float leg = WkClamp(w * 0.045f, 0.5f, 1.1f);
            const int Sm = Surface.Metal;

            // Rail footings (the plinth) and the splayed portal legs.
            for (int side = -1; side <= 1; side += 2)
            {
                WkBox(m, -a - 1.4f, -Plinth, side * b - 0.8f, a + 1.4f, 0.5f, side * b + 0.8f, Palette.DarkStone, Surface.Stone);
                if (near) WkBox(m, -a - 1.2f, 0.5f, side * b - 0.35f, a + 1.2f, 1.2f, side * b + 0.35f, Palette.Charcoal, Sm);
            }
            for (int i = -1; i <= 1; i += 2)
                for (int k = -1; k <= 1; k += 2)
                    WkBeam(m, new P3(i * a, 0.5f, k * b), new P3(i * a * 0.7f, deck, k * b * 0.6f), leg, steel, Sm);
            float mid = deck * 0.52f;
            for (int k = -1; k <= 1; k += 2)
            {
                WkBeam(m, new P3(-a * 0.85f, mid, k * b * 0.8f), new P3(a * 0.85f, mid, k * b * 0.8f), leg * 0.55f, steel, Sm);
                if (!near) continue;
                WkBeam(m, new P3(-a, 1f, k * b), new P3(a * 0.85f, mid, k * b * 0.8f), leg * 0.3f, steel, Sm);
                WkBeam(m, new P3(a, 1f, k * b), new P3(-a * 0.85f, mid, k * b * 0.8f), leg * 0.3f, steel, Sm);
                WkBeam(m, new P3(-a * 0.85f, mid, k * b * 0.8f), new P3(a * 0.7f, deck, k * b * 0.6f), leg * 0.3f, steel, Sm);
                WkBeam(m, new P3(a * 0.85f, mid, k * b * 0.8f), new P3(-a * 0.7f, deck, k * b * 0.6f), leg * 0.3f, steel, Sm);
            }
            for (int i = -1; i <= 1; i += 2)
                WkBeam(m, new P3(i * a * 0.85f, mid, -b * 0.8f), new P3(i * a * 0.85f, mid, b * 0.8f), leg * 0.55f, steel, Sm);
            WkBox(m, -a * 0.85f, deck, -b * 0.75f, a * 0.85f, deck + 0.9f, b * 0.75f, Palette.Charcoal, Sm);
            if (near)
            {
                WkRail(m, -a * 0.85f, deck + 0.9f, -b * 0.75f, a * 0.85f, b * 0.75f, Palette.Ashlar);
                // Stair up one leg.
                WkBeam(m, new P3(-sign * a * 1.02f, 1f, -b * 0.9f), new P3(-sign * a * 0.72f, deck, -b * 0.3f), 0.3f, Palette.Ashlar, Sm);
            }
            WkCyl(m, 0f, deck + 0.9f, 0f, b * 0.45f, b * 0.45f, 1.2f, near ? 12 : 6, Palette.DarkStone, Sm, true);

            // ---- slewing house, cab and counterweight
            float hy = deck + 2.1f, hh = top * 0.13f;
            float back = -sign * Math.Min(a + 2.2f, hw - 0.6f), nose = sign * a * 0.55f;
            float hx0 = Math.Min(back, nose), hx1 = Math.Max(back, nose), hz = Math.Min(b * 0.7f, 3f);
            WkBox(m, hx0, hy, -hz, hx1, hy + hh, hz, house, Surface.PaintArch);
            WkPitched(m, (hx0 + hx1) * 0.5f, 0f, hz, (hx1 - hx0) * 0.5f, hy + hh, hy + hh + 1f, 0.2f, 0.15f, true, s.RoofColor, house, Surface.PaintArch, false);
            float cbx = -sign * (hw - 1f);
            WkBox(m, cbx - 0.9f, hy + 0.3f, -hz * 0.8f, cbx + 0.9f, hy + hh * 0.75f, hz * 0.8f, Palette.DarkStone, Surface.Concrete);
            WkBox(m, Math.Min(back, cbx), hy - 0.1f, -hz * 0.6f, Math.Max(back, cbx), hy + 0.35f, hz * 0.6f, Palette.Charcoal, Sm);
            float cab0 = nose - sign * 0.2f, cab1 = nose + sign * 1.7f;
            WkBox(m, Math.Min(cab0, cab1), hy - 0.4f, -hz - 0.2f, Math.Max(cab0, cab1), hy + 1.8f, -hz + 1.7f, house, Surface.PaintArch);
            var cabFace = new Face(new P3(Math.Min(cab0, cab1), 0f, -hz - 0.2f), new P3(1f, 0f, 0f), new P3(0f, 0f, -1f), 1.9f);
            m.Panel(cabFace, 0.2f, hy + 0.5f, 1.7f, hy + 1.5f, Palette.GlassDeep, Surface.Lamp);
            for (int side = 0; side <= 2; side += 2)
            {
                var f = MeshData.Wall(side, (hx0 + hx1) * 0.5f, 0f, hx1 - hx0, hz * 2f);
                if (near)
                {
                    m.Windows(f, hy + 0.2f, 1, hh - 0.4f, 1.8f, 0.55f, 0.4f, Palette.GlassDeep, 0.5f);
                    m.Panel(f, 0f, hy + 0.25f, f.Length, hy + 0.55f, Palette.Charcoal, Sm, 0.06f);
                }
                else m.Panel(f, 0.5f, hy + hh * 0.35f, f.Length - 0.5f, hy + hh * 0.65f, Palette.GlassDeep, Surface.Lamp);
            }

            // ---- mast and jib
            var apex = new P3(-sign * a * 0.35f, top * (gantry ? 0.93f : 0.82f), 0f);
            float mastY = hy + hh + 0.5f;
            for (int k = -1; k <= 1; k += 2)
            {
                WkBeam(m, new P3(sign * a * 0.25f, mastY, k * hz * 0.7f), apex + new P3(0f, 0f, k * 0.25f), 0.4f, steel, Sm);
                WkBeam(m, new P3(-sign * a * 1.1f, mastY, k * hz * 0.7f), apex + new P3(0f, 0f, k * 0.25f), 0.32f, steel, Sm);
            }
            P3 root, tip;
            float depthOfJib;
            if (gantry)
            {
                // A level boom carried by stays, with a running trolley.
                float by = hy + hh + 2.2f;
                root = new P3(-sign * (hw - 1.2f), by, 0f); tip = new P3(sign * (hw - 0.1f), by, 0f);
                depthOfJib = 1.4f;
                WkBeam(m, new P3(0f, mastY, 0f), new P3(0f, by, 0f), 1.1f, steel, Sm);
            }
            else
            {
                root = new P3(sign * a * 0.6f, hy + hh * 0.6f, 0f);
                tip = new P3(sign * (hw - 0.3f), (float)(top * luff) - 0.4f, 0f);
                depthOfJib = 1.5f;
            }
            var up = new P3(0f, depthOfJib, 0f);
            float half = 0.55f;
            var lift = gantry ? up : new P3(-sign * 0.5f, 0.4f, 0f);
            for (int k = -1; k <= 1; k += 2)
            {
                var z = new P3(0f, 0f, k * half);
                WkBeam(m, root + z, tip + z * 0.4f, 0.36f, steel, Sm);
                if (near || k < 0)
                    WkBeam(m, root + z + lift, tip + z * 0.4f + lift * 0.4f, 0.28f, steel, Sm);
                if (!near) continue;
                const int Steps = 7;
                for (int i = 0; i < Steps; i++)
                {
                    float t0 = i / (float)Steps, t1 = (i + 0.5f) / Steps, t2 = (i + 1f) / Steps;
                    var p0 = root + (tip - root) * t0 + z * (1f - 0.6f * t0);
                    var p1 = root + (tip - root) * t1 + z * (1f - 0.6f * t1) + lift * (1f - 0.6f * t1);
                    var p2 = root + (tip - root) * t2 + z * (1f - 0.6f * t2);
                    WkBeam(m, p0, p1, 0.16f, steel, Sm);
                    WkBeam(m, p1, p2, 0.16f, steel, Sm);
                }
            }
            var head = tip + lift * 0.4f;
            WkBeam(m, apex, head, 0.16f, Palette.Charcoal, Sm);
            WkBeam(m, apex, new P3(-sign * (hw - 1f), hy + hh * 0.75f, 0f), 0.16f, Palette.Charcoal, Sm);
            if (gantry) WkBeam(m, apex, root + up, 0.16f, Palette.Charcoal, Sm);
            // Trolley or sheave, falls and hook block.
            var hang = gantry ? new P3(sign * hw * 0.72f, tip.Y - 0.2f, 0f) : new P3(tip.X - sign * 0.2f, tip.Y - 0.1f, 0f);
            float hookY = top * (gantry ? 0.22f : 0.5f);
            float hookX = hang.X;
            if (gantry) WkBox(m, hang.X - 0.8f, hang.Y - 0.4f, -0.9f, hang.X + 0.8f, hang.Y + 0.1f, 0.9f, Palette.Charcoal, Sm);
            WkBeam(m, new P3(hookX, hang.Y, 0f), new P3(hookX, hookY, 0f), 0.12f, Palette.Charcoal, Sm);
            WkBox(m, hookX - 0.45f, hookY - 0.8f, -0.35f, hookX + 0.45f, hookY, 0.35f, Palette.BrickRed, Sm);
            if (near)
            {
                // A crate on the hook.
                WkBeam(m, new P3(hookX, hookY - 0.8f, 0f), new P3(hookX - 1f, hookY - 1.8f, 0f), 0.08f, Palette.Charcoal, Sm);
                WkBeam(m, new P3(hookX, hookY - 0.8f, 0f), new P3(hookX + 1f, hookY - 1.8f, 0f), 0.08f, Palette.Charcoal, Sm);
                WkBox(m, hookX - 1.1f, hookY - 3.2f, -0.9f, hookX + 1.1f, hookY - 1.8f, 0.9f, Palette.DarkTimber, Surface.Wood);
                WkBox(m, hookX - 1.15f, hookY - 2.65f, -0.95f, hookX + 1.15f, hookY - 2.35f, 0.95f, Palette.Ochre, Surface.Wood);
            }
            WkBox(m, apex.X - 0.45f, apex.Y - 0.2f, -0.45f, apex.X + 0.45f, apex.Y + 0.4f, 0.45f, Palette.Charcoal, Sm);
        }

        static void WkChimney(MeshData m, BuildingSpec s, float w, float d, bool near, ref CityRandom random)
        {
            float top = (float)s.Height;
            int wall = s.Wall, mat = WkMat(wall), trim = Palette.Ashlar, dark = s.RoofColor;
            if (wall == Palette.Ashlar) trim = Palette.Cream;
            int sides = random.Chance(0.5) ? 8 : 12;
            int bands = random.Int(1, 3);
            int style = random.Int(0, 2);                   // stone crown, striped head, corbelled gallery
            bool pyramidBase = random.Chance(0.4);

            float side = Math.Min(w, d);
            float r = side * 0.29f, r1 = r * 0.66f;
            float baseH = Math.Min(top * 0.16f, side * 1.05f);
            WkPlinth(m, w, d);
            float bw = w * 0.9f, bd = d * 0.9f;
            WkWalls(m, -bw * 0.5f, -bd * 0.5f, bw * 0.5f, bd * 0.5f, 0f, baseH, wall, mat);
            WkBox(m, -bw * 0.5f - 0.25f, baseH, -bd * 0.5f - 0.25f, bw * 0.5f + 0.25f, baseH + 0.45f, bd * 0.5f + 0.25f, trim, Surface.Stone);
            float y = baseH + 0.45f;
            if (pyramidBase)
            {
                m.Frustum(0f, y, 0f, bw * 0.85f, bd * 0.85f, baseH * 0.45f, Math.Min(bw, bd) * 0.14f, dark, dark);
                y += baseH * 0.45f - 0.05f;
            }
            else
            {
                m.Box(0f, y, 0f, r * 2.35f, baseH * 0.4f, r * 2.35f, wall, mat, false);
                m.Box(0f, y + baseH * 0.4f, 0f, r * 2.6f, 0.35f, r * 2.6f, trim, Surface.Stone);
                y += baseH * 0.4f + 0.35f;
            }
            float shaftTop = top - 2.6f, len = shaftTop - y;
            WkCyl(m, 0f, y, 0f, r, r1, len, sides, wall, mat, false);
            float Radius(float t) => r + (r1 - r) * t;
            void Ring(float t, float h, float grow, int colour, int surface)
            {
                float yy = y + len * t, t1 = t + h / len;
                WkCyl(m, 0f, yy, 0f, Radius(t) + grow, Radius(t1) + grow, h, sides, colour, surface, true);
            }
            for (int i = 0; i < bands; i++) Ring((i + 1f) / (bands + 1f) * 0.8f, 0.5f, 0.14f, trim, Surface.Stone);
            if (style == 1)
                for (int i = 0; i < 3; i++) Ring(0.82f + i * 0.055f, len * 0.028f, 0.05f, Palette.Cream, Surface.PaintArch);
            if (style == 2)
            {
                WkCyl(m, 0f, shaftTop - 2.2f, 0f, r1, r1 + 0.75f, 0.7f, sides, dark, Surface.Stone, false);
                WkCyl(m, 0f, shaftTop - 1.5f, 0f, r1 + 0.75f, r1 + 0.75f, 0.25f, sides, dark, Surface.Metal, true);
                if (near) WkCyl(m, 0f, shaftTop - 0.65f, 0f, r1 + 0.72f, r1 + 0.72f, 0.12f, sides, Palette.Charcoal, Surface.Metal, false);
            }
            // Flared crown.
            WkCyl(m, 0f, shaftTop, 0f, r1, r1 * 1.38f, 0.9f, sides, wall, mat, false);
            WkCyl(m, 0f, shaftTop + 0.9f, 0f, r1 * 1.38f, r1 * 1.38f, 0.7f, sides, trim, Surface.Stone, true);
            WkCyl(m, 0f, shaftTop + 1.6f, 0f, r1 * 1.12f, r1 * 1.05f, 1f, sides, dark, Surface.Stone, false);
            WkCyl(m, 0f, shaftTop + 1.6f, 0f, r1 * 0.85f, r1 * 0.85f, 0.7f, sides, Palette.Charcoal, Surface.Matte, true);
            for (int i = 0; i < 4; i++)
            {
                var f = MeshData.Wall(i, 0f, 0f, bw, bd);
                float u = f.Length * 0.5f;
                if (near)
                {
                    for (int k = -1; k <= 1; k += 2)
                    {
                        float c = u + k * f.Length * 0.22f;
                        WkArched(m, f, c - 0.85f, c + 0.85f, 0.9f, baseH * 0.55f, trim, Surface.Stone, 0.04f, 5);
                        WkArched(m, f, c - 0.62f, c + 0.62f, 1f, baseH * 0.55f, Palette.GlassDeep, Surface.Lamp, 0.09f, 5);
                    }
                    for (int k = 0; k <= 2; k++)
                    {
                        float c = WkClamp(f.Length * k * 0.5f, 0.3f, f.Length - 0.3f);
                        m.Ledge(f, c - 0.3f, 0.4f, c + 0.3f, baseH, 0.14f, wall, mat);
                    }
                }
                else m.Panel(f, 1f, 1f, f.Length - 1f, baseH * 0.6f, Palette.GlassDeep, Surface.Lamp);
            }
            if (near) WkBox(m, -0.08f, baseH + 2f, -Radius(0f) - 0.12f, 0.08f, shaftTop, -r1 * 0.9f, Palette.Charcoal, Surface.Metal, false);
        }

        // ================================================================ helpers

        static int WkClamp(int v, int lo, int hi) => v < lo ? lo : v > hi ? hi : v;
        static float WkClamp(float v, float lo, float hi) => v < lo ? lo : v > hi ? hi : v;
        static float WkMax(float a, float b) => a > b ? a : b;

        static int WkMat(int colour) =>
            colour == Palette.BrickRed || colour == Palette.BrickBrown ? Surface.Brick
            : colour == Palette.Ashlar || colour == Palette.DarkStone || colour == Palette.Limestone ? Surface.Stone
            : colour == Palette.TowerConcrete ? Surface.Concrete : Surface.PaintArch;

        static int WkTrim(int wall) => wall == Palette.Ashlar || wall == Palette.TowerConcrete ? Palette.Cream : Palette.Ashlar;

        static void WkPlinth(MeshData m, float w, float d) =>
            m.Box(0f, -Plinth, 0f, w + 0.24f, Plinth + 0.4f, d + 0.24f, Palette.DarkStone, Surface.Stone);

        static void WkBox(MeshData m, float x0, float y0, float z0, float x1, float y1, float z1, int colour, int surface, bool top = true) =>
            m.Box((x0 + x1) * 0.5f, y0, (z0 + z1) * 0.5f, x1 - x0, y1 - y0, z1 - z0, colour, surface, top);

        /// <summary>Four walls, no lid: the roof covers them.</summary>
        static void WkWalls(MeshData m, float x0, float z0, float x1, float z1, float y0, float y1, int colour, int surface) =>
            WkBox(m, x0, y0, z0, x1, y1, z1, colour, surface, false);

        static void WkTop(MeshData m, float x0, float z0, float x1, float z1, float y, int colour, int surface) =>
            m.Quad(new P3(x0, y, z0), new P3(x0, y, z1), new P3(x1, y, z1), new P3(x1, y, z0), colour, surface);

        static void WkParapet(MeshData m, float w, float d, float eaves, float par, int wall, int mat, int trim, int roof, bool near,
                              float cz = 0f, float cx = 0f)
        {
            WkTop(m, cx - w * 0.5f, cz - d * 0.5f, cx + w * 0.5f, cz + d * 0.5f, eaves + 0.15f, roof, Surface.Metal);
            const float T = 0.3f;
            for (int i = 0; i < 4; i++)
            {
                var f = MeshData.Wall(i, cx, cz, w, d);
                m.Panel(f, 0f, eaves, f.Length, par, wall, mat, 0f);
                if (!near) continue;
                // Inner face and coping.
                m.Quad(f.At(T, eaves, -T), f.At(f.Length - T, eaves, -T), f.At(f.Length - T, par, -T), f.At(T, par, -T), wall, mat);
                m.Quad(f.At(T, par, -T), f.At(f.Length - T, par, -T), f.At(f.Length, par, 0f), f.At(0f, par, 0f), trim, Surface.Stone);
                m.Panel(f, 0f, par - 0.22f, f.Length, par, trim, Surface.Stone, 0.08f);
            }
        }

        /// <summary>A quad that is mirrored when the profile runs in z and is swept along x.</summary>
        static void WkQuadFlip(MeshData m, bool flip, P3 a, P3 b, P3 c, P3 d, int colour, int surface)
        {
            if (flip) m.Quad(d, c, b, a, colour, surface); else m.Quad(a, b, c, d, colour, surface);
        }

        static P3 WkAt(bool alongX, float s, float y, float t) => alongX ? new P3(t, y, s) : new P3(s, y, t);

        /// <summary>
        /// One roof plane from profile point (s0,y0) to (s1,y1), swept from t0 to t1. The profile is read with s rising;
        /// alongX sweeps along x (profile in z), otherwise along z (profile in x).
        /// </summary>
        static void WkStrip(MeshData m, float s0, float y0, float s1, float y1, bool alongX, float t0, float t1, int colour, int surface) =>
            WkQuadFlip(m, alongX, WkAt(alongX, s0, y0, t0), WkAt(alongX, s0, y0, t1), WkAt(alongX, s1, y1, t1), WkAt(alongX, s1, y1, t0), colour, surface);

        static void WkProfile(MeshData m, float[] s, float[] y, bool alongX, float t0, float t1, int roof)
        {
            for (int i = 0; i + 1 < s.Length; i++) WkStrip(m, s[i], y[i], s[i + 1], y[i + 1], alongX, t0, t1, roof, Surface.Plastic);
        }

        /// <summary>Fills between a roof profile and the eaves line at both ends of the sweep.</summary>
        static void WkProfileCaps(MeshData m, float[] s, float[] y, bool alongX, float t0, float t1, float eaves, int wall, int surface)
        {
            for (int i = 0; i + 1 < s.Length; i++)
            {
                if (s[i + 1] - s[i] < 0.001f) continue;
                for (int end = 0; end < 2; end++)
                {
                    float t = end == 0 ? t0 : t1;
                    P3 a = WkAt(alongX, s[i], eaves, t), b = WkAt(alongX, s[i], y[i], t), c = WkAt(alongX, s[i + 1], y[i + 1], t), e = WkAt(alongX, s[i + 1], eaves, t);
                    bool flip = alongX != (end == 1);
                    bool low0 = y[i] - eaves < 0.001f, low1 = y[i + 1] - eaves < 0.001f;
                    if (low0 && low1) continue;
                    if (low0) { if (flip) m.Tri(e, c, a, wall, surface); else m.Tri(a, c, e, wall, surface); }
                    else if (low1) { if (flip) m.Tri(e, b, a, wall, surface); else m.Tri(a, b, e, wall, surface); }
                    else WkQuadFlip(m, flip, a, b, c, e, wall, surface);
                }
            }
        }

        /// <summary>
        /// A two-slope roof: span is half the width across the ridge, length half the ridge. eave and rake are the
        /// overhangs; underside adds the soffit that shows from the street.
        /// </summary>
        static void WkPitched(MeshData m, float cx, float cz, float span, float length, float eaves, float ridge, float eave, float rake,
                              bool alongX, int roof, int wall, int wallSurface, bool underside, bool caps = true)
        {
            float c = alongX ? cz : cx, t = alongX ? cx : cz;
            float drop = eave * (ridge - eaves) / span;
            float t0 = t - length - rake, t1 = t + length + rake;
            float s0 = c - span - eave, s1 = c + span + eave, y0 = eaves - drop;
            WkStrip(m, s0, y0, c, ridge, alongX, t0, t1, roof, Surface.Plastic);
            WkStrip(m, c, ridge, s1, y0, alongX, t0, t1, roof, Surface.Plastic);
            if (underside && (eave > 0f || rake > 0f))
            {
                // The same planes seen from below.
                WkQuadFlip(m, !alongX, WkAt(alongX, s0, y0, t0), WkAt(alongX, s0, y0, t1), WkAt(alongX, c, ridge, t1), WkAt(alongX, c, ridge, t0), Palette.DarkTimber, Surface.Wood);
                WkQuadFlip(m, !alongX, WkAt(alongX, c, ridge, t0), WkAt(alongX, c, ridge, t1), WkAt(alongX, s1, y0, t1), WkAt(alongX, s1, y0, t0), Palette.DarkTimber, Surface.Wood);
            }
            if (caps) WkProfileCaps(m, new[] { c - span, c, c + span }, new[] { eaves, ridge, eaves }, alongX, t - length, t + length, eaves, wall, wallSurface);
            if (underside) m.Ridge(WkAt(alongX, c, ridge, t0), WkAt(alongX, c, ridge, t1), 0.15f, 0.08f, Palette.BrickBrown, Surface.Matte);
        }

        /// <summary>A hipped roof with its eaves dropped just outside the walls.</summary>
        static void WkHip(MeshData m, float cx, float eaves, float cz, float w, float d, float rise, float over, int roof)
        {
            float drop = Math.Min(0.3f, over * rise / (Math.Min(w, d) * 0.5f));
            m.Hip(cx, eaves - drop, cz, w + over * 2f, d + over * 2f, rise + drop, roof);
            // Soffit.
            float x0 = cx - w * 0.5f - over, x1 = cx + w * 0.5f + over, z0 = cz - d * 0.5f - over, z1 = cz + d * 0.5f + over, y = eaves - drop;
            m.Quad(new P3(x0, y, z0), new P3(x1, y, z0), new P3(x1, y, z1), new P3(x0, y, z1), Palette.DarkTimber, Surface.Wood);
        }

        static void WkPyramid(MeshData m, float cx, float y, float cz, float w, float d, float h, int colour)
        {
            float x0 = cx - w * 0.5f, x1 = cx + w * 0.5f, z0 = cz - d * 0.5f, z1 = cz + d * 0.5f;
            P3 a = new P3(x0, y, z0), b = new P3(x1, y, z0), c = new P3(x1, y, z1), e = new P3(x0, y, z1), t = new P3(cx, y + h, cz);
            m.Tri(a, t, b, colour, Surface.Metal); m.Tri(b, t, c, colour, Surface.Metal);
            m.Tri(c, t, e, colour, Surface.Metal); m.Tri(e, t, a, colour, Surface.Metal);
        }

        /// <summary>Glazed strips lying on a slope that rises from (z0,y0) to (z1,y1).</summary>
        static void WkRooflights(MeshData m, float x0, float x1, float z0, float y0, float z1, float y1, int count)
        {
            float pitch = (x1 - x0) / count, half = Math.Min(0.8f, pitch * 0.2f);
            float za = z0 + (z1 - z0) * 0.22f, zb = z0 + (z1 - z0) * 0.78f;
            float ya = y0 + (y1 - y0) * 0.22f + 0.07f, yb = y0 + (y1 - y0) * 0.78f + 0.07f;
            for (int i = 0; i < count; i++)
            {
                float c = x0 + pitch * (i + 0.5f);
                m.Quad(new P3(c - half, ya, za), new P3(c - half, yb, zb), new P3(c + half, yb, zb), new P3(c + half, ya, za), Palette.GlassSky, Surface.Lamp);
            }
        }

        /// <summary>The gabled roof of a front wing, run back only as far as the main roof needs to swallow it.</summary>
        static void WkWing(MeshData m, float x, float width, float front, float zf, float mainDepth, float eaves, float ridge, float wingRidge,
                           bool hip, int roof, int wall, int mat, bool near)
        {
            float run = mainDepth * 0.5f, rise = ridge - eaves;
            if (hip) wingRidge = Math.Min(wingRidge, eaves + rise * Math.Min(1f, width * 0.6f / run));
            float back = zf + run * Math.Min(1f, (wingRidge - eaves) / rise) + 0.1f;
            WkPitched(m, x, (front + back) * 0.5f, width * 0.5f, (back - front) * 0.5f, eaves, wingRidge, 0.25f, 0.3f, false, roof, wall, mat, near);
        }

        /// <summary>North-light teeth running front to back; the steep faces are glass.</summary>
        static void WkSawtooth(MeshData m, float x0, float x1, float z0, float z1, float eaves, float ridge, int teeth, bool mirror,
                               int roof, int wall, int mat, bool near)
        {
            float span = (x1 - x0) / teeth;
            for (int i = 0; i < teeth; i++)
            {
                float a = x0 + span * i, b = a + span;
                // Slope from the low side to the ridge, then a near-vertical glazed drop.
                float peak = mirror ? a + span * 0.1f : b - span * 0.1f;
                float[] s = { a, peak, b };
                float[] y = { eaves, ridge, eaves };
                WkStrip(m, s[0], y[0], s[1], y[1], false, z0, z1, mirror ? Palette.GlassSky : roof, mirror ? Surface.Lamp : Surface.Plastic);
                WkStrip(m, s[1], y[1], s[2], y[2], false, z0, z1, mirror ? roof : Palette.GlassSky, mirror ? Surface.Plastic : Surface.Lamp);
                WkProfileCaps(m, s, y, false, z0, z1, eaves, wall, mat);
                if (near) WkBox(m, peak - 0.14f, ridge - 0.14f, z0 - 0.08f, peak + 0.14f, ridge + 0.08f, z1 + 0.08f, WkTrim(wall), Surface.Stone);
            }
        }

        /// <summary>Heights and positions of a half-ellipse profile from -half to +half.</summary>
        static float[] WkArcHeights(float half, float eaves, float rise, int segments, out float[] s)
        {
            s = new float[segments + 1];
            var y = new float[segments + 1];
            for (int i = 0; i <= segments; i++)
            {
                double a = Math.PI - Math.PI * i / segments;
                s[i] = half * (float)Math.Cos(a);
                y[i] = i == 0 || i == segments ? eaves : eaves + rise * (float)Math.Sin(a);
            }
            return y;
        }

        /// <summary>A barrel vault running front to back, centred on cx.</summary>
        static void WkVault(MeshData m, float cx, float half, float z0, float z1, float eaves, float rise, int segments,
                            int roof, int wall, int mat, float rake)
        {
            var y = WkArcHeights(half, eaves, rise, segments, out var s);
            for (int i = 0; i < s.Length; i++) s[i] += cx;
            WkProfile(m, s, y, false, z0 - rake, z1 + rake, roof);
            WkProfileCaps(m, s, y, false, z0, z1, eaves, wall, mat);
        }

        /// <summary>A half ellipse standing on v on a wall.</summary>
        static void WkHalfDisc(MeshData m, in Face f, float uc, float v, float rx, float ry, int colour, int surface, float proud, int segments)
        {
            var centre = f.At(uc, v, proud);
            for (int i = 0; i < segments; i++)
            {
                double a0 = Math.PI * i / segments, a1 = Math.PI * (i + 1) / segments;
                m.Tri(centre, f.At(uc + rx * (float)Math.Cos(a1), v + ry * (float)Math.Sin(a1), proud),
                      f.At(uc + rx * (float)Math.Cos(a0), v + ry * (float)Math.Sin(a0), proud), colour, surface);
            }
        }

        /// <summary>A round-headed opening: a rectangle up to the springing line and a half circle above.</summary>
        static void WkArched(MeshData m, in Face f, float u0, float u1, float v0, float spring, int colour, int surface, float proud, int segments)
        {
            float r = (u1 - u0) * 0.5f;
            if (r < 0.05f || spring <= v0) return;
            m.Panel(f, u0, v0, u1, spring, colour, surface, proud);
            WkHalfDisc(m, f, u0 + r, spring, r, r, colour, surface, proud, segments);
        }

        /// <summary>A half-ring following a half ellipse.</summary>
        static void WkArcBand(MeshData m, in Face f, float uc, float v, float rx, float ry, float width, int colour, int surface, float proud, int segments)
        {
            for (int i = 0; i < segments; i++)
            {
                double a0 = Math.PI * i / segments, a1 = Math.PI * (i + 1) / segments;
                float c0 = (float)Math.Cos(a0), s0 = (float)Math.Sin(a0), c1 = (float)Math.Cos(a1), s1 = (float)Math.Sin(a1);
                m.Quad(f.At(uc + rx * c1, v + ry * s1, proud), f.At(uc + (rx + width) * c1, v + (ry + width) * s1, proud),
                       f.At(uc + (rx + width) * c0, v + (ry + width) * s0, proud), f.At(uc + rx * c0, v + ry * s0, proud), colour, surface);
            }
        }

        /// <summary>A flat stroke between two points on a wall (mullions, clock hands).</summary>
        static void WkStroke(MeshData m, in Face f, float u0, float v0, float u1, float v1, float width, int colour, float proud)
        {
            float du = u1 - u0, dv = v1 - v0, l = (float)Math.Sqrt(du * du + dv * dv);
            if (l < 0.01f) return;
            float pu = -dv / l * width * 0.5f, pv = du / l * width * 0.5f;
            m.Quad(f.At(u0 - pu, v0 - pv, proud), f.At(u0 + pu, v0 + pv, proud), f.At(u1 + pu, v1 + pv, proud), f.At(u1 - pu, v1 - pv, proud), colour, Surface.Metal);
        }

        /// <summary>Stone surround, cream dial and two hands.</summary>
        static void WkClock(MeshData m, in Face f, float u, float v, float r, int sides)
        {
            WkDisc(m, f, u, v, r * 1.25f, Palette.Charcoal, Surface.Metal, 0.12f, sides);
            WkDisc(m, f, u, v, r, Palette.Cream, Surface.Lamp, 0.18f, sides);
            WkStroke(m, f, u, v - r * 0.08f, u, v + r * 0.8f, r * 0.14f, Palette.Charcoal, 0.23f);
            WkStroke(m, f, u - r * 0.06f, v, u + r * 0.55f, v - r * 0.2f, r * 0.18f, Palette.Charcoal, 0.27f);
        }

        static void WkDisc(MeshData m, in Face f, float u, float v, float r, int colour, int surface, float proud, int sides)
        {
            var centre = f.At(u, v, proud);
            for (int i = 0; i < sides; i++)
            {
                double a0 = Math.PI * 2 * i / sides, a1 = Math.PI * 2 * (i + 1) / sides;
                m.Tri(centre, f.At(u + r * (float)Math.Cos(a1), v + r * (float)Math.Sin(a1), proud),
                      f.At(u + r * (float)Math.Cos(a0), v + r * (float)Math.Sin(a0), proud), colour, surface);
            }
        }

        /// <summary>An outward-facing n-sided drum, tapering from r0 to r1; r1 = 0 makes a cone.</summary>
        static void WkCyl(MeshData m, float cx, float y0, float cz, float r0, float r1, float h, int sides, int colour, int surface, bool cap)
        {
            var lid = new P3(cx, y0 + h, cz);
            for (int i = 0; i < sides; i++)
            {
                double a = (i + 0.5) * Math.PI * 2.0 / sides, b = (i + 1.5) * Math.PI * 2.0 / sides;
                float sa = (float)Math.Sin(a), ca = (float)Math.Cos(a), sb = (float)Math.Sin(b), cb = (float)Math.Cos(b);
                P3 p = new P3(cx + sa * r0, y0, cz + ca * r0), q = new P3(cx + sb * r0, y0, cz + cb * r0);
                if (r1 < 0.001f) { m.Tri(q, lid, p, colour, surface); continue; }
                P3 pt = new P3(cx + sa * r1, y0 + h, cz + ca * r1), qt = new P3(cx + sb * r1, y0 + h, cz + cb * r1);
                m.Quad(q, qt, pt, p, colour, surface);
                if (cap) m.Tri(lid, pt, qt, colour, surface);
            }
        }

        /// <summary>A square-section strut between two points; open ends.</summary>
        static void WkBeam(MeshData m, P3 a, P3 b, float thickness, int colour, int surface)
        {
            var axis = (b - a).Normalized;
            var side = P3.Cross(axis, Math.Abs(axis.Z) < 0.9f ? new P3(0f, 0f, 1f) : new P3(1f, 0f, 0f)).Normalized * (thickness * 0.5f);
            var other = P3.Cross(axis, side).Normalized * (thickness * 0.5f);
            P3[] o = { side + other, other - side, side * -1f - other, side - other };
            for (int i = 0; i < 4; i++)
            {
                P3 p = o[i], q = o[(i + 1) % 4];
                m.Quad(a + p, a + q, b + q, b + p, colour, surface);
            }
        }

        /// <summary>A handrail round a deck.</summary>
        static void WkRail(MeshData m, float x0, float y, float z0, float x1, float z1, int colour)
        {
            P3[] c = { new P3(x0, y + 1f, z0), new P3(x1, y + 1f, z0), new P3(x1, y + 1f, z1), new P3(x0, y + 1f, z1) };
            for (int i = 0; i < 4; i++)
            {
                WkBeam(m, c[i], c[(i + 1) % 4], 0.14f, colour, Surface.Metal);
                WkBeam(m, c[i] - new P3(0f, 1f, 0f), c[i], 0.14f, colour, Surface.Metal);
            }
        }

        /// <summary>Framed window with a sill and, optionally, shutters.</summary>
        static void WkWindow(MeshData m, in Face f, float u, float v, float half, float height, int trim, int shutter)
        {
            if (half < 0.15f || height < 0.3f) return;
            m.Panel(f, u - half - 0.12f, v - 0.14f, u + half + 0.12f, v + height + 0.12f, trim, Surface.PaintArch, 0.035f);
            m.Panel(f, u - half, v, u + half, v + height, Palette.GlassDeep, Surface.Lamp, 0.07f);
            m.Panel(f, u - 0.04f, v, u + 0.04f, v + height, trim, Surface.PaintArch, 0.1f);
            if (shutter < 0) return;
            float sw = half * 0.7f;
            m.Panel(f, u - half - 0.14f - sw, v, u - half - 0.14f, v + height, shutter, Surface.Wood, 0.055f);
            m.Panel(f, u + half + 0.14f, v, u + half + 0.14f + sw, v + height, shutter, Surface.Wood, 0.055f);
        }

        /// <summary>A canted bay window with its own little lead roof.</summary>
        static void WkBay(MeshData m, in Face f, float u0, float u1, float v0, float v1, float depth, int wall, int mat, int trim, int roof)
        {
            float cant = Math.Min(depth * 0.8f, (u1 - u0) * 0.25f);
            P3[] low = { f.At(u0, v0), f.At(u0 + cant, v0, depth), f.At(u1 - cant, v0, depth), f.At(u1, v0) };
            var up = new P3(0f, v1 - v0, 0f);
            for (int i = 0; i < 3; i++)
            {
                P3 a = low[i], b = low[i + 1];
                m.Quad(a, a + up, b + up, b, wall, mat);
                var along = (b - a).Normalized;
                var face = new Face(a, along, P3.Cross(new P3(0f, 1f, 0f), along).Normalized, (float)Math.Sqrt(P3.Dot(b - a, b - a)));
                float len = face.Length;
                if (len > 0.45f)
                {
                    m.Panel(face, 0.1f, 0.65f, len - 0.1f, v1 - v0 - 0.4f, trim, Surface.PaintArch, 0.025f);
                    m.Panel(face, 0.18f, 0.73f, len - 0.18f, v1 - v0 - 0.48f, Palette.GlassDeep, Surface.Lamp, 0.05f);
                }
            }
            // Roof back to the wall.
            var cap = new P3(0f, v1 - v0 + 0.45f, 0f);
            P3 w0 = f.At(u0 + cant * 0.6f, v0) + cap, w1 = f.At(u1 - cant * 0.6f, v0) + cap;
            m.Tri(low[0] + up, w0, low[1] + up, roof, Surface.Metal);
            m.Quad(low[1] + up, w0, w1, low[2] + up, roof, Surface.Metal);
            m.Tri(low[2] + up, w1, low[3] + up, roof, Surface.Metal);
        }

        /// <summary>A dormer on the front slope of a ridge running along x.</summary>
        static void WkDormer(MeshData m, float x, float zf, float span, float eaves, float ridge, float width, int trim, int roof, bool near)
        {
            float slope = (ridge - eaves) / span;
            float front = zf + span * 0.2f;
            float y0 = eaves + slope * (front - zf) - 0.15f;
            float height = Math.Min(1.15f, (ridge - y0) * 0.6f);
            float peak = Math.Min(ridge - 0.05f, y0 + height + width * 0.35f);
            float back = zf + (peak - eaves) / slope;
            WkWalls(m, x - width * 0.5f, front, x + width * 0.5f, back, y0, y0 + height, trim, Surface.PaintArch);
            WkPitched(m, x, (front + back) * 0.5f, width * 0.5f, (back - front) * 0.5f, y0 + height, peak, 0.15f, 0.1f, false, roof, trim, Surface.PaintArch, false);
            if (!near) return;
            var f = new Face(new P3(x - width * 0.5f, 0f, front), new P3(1f, 0f, 0f), new P3(0f, 0f, -1f), width);
            m.Panel(f, width * 0.16f, y0 + 0.28f, width * 0.84f, y0 + height - 0.08f, Palette.GlassDeep, Surface.Lamp);
        }

        /// <summary>A shallow dormer face for steep mansards.</summary>
        static void WkDormerBox(MeshData m, float x, float z, float y, float width, float height, int trim, int roof)
        {
            WkBox(m, x - width * 0.5f, y, z, x + width * 0.5f, y + height, z + 1.1f, trim, Surface.PaintArch, false);
            WkPitched(m, x, z + 0.55f, width * 0.5f, 0.55f, y + height, y + height + width * 0.35f, 0.12f, 0.1f, false, roof, trim, Surface.PaintArch, false);
            var f = new Face(new P3(x - width * 0.5f, 0f, z), new P3(1f, 0f, 0f), new P3(0f, 0f, -1f), width);
            m.Panel(f, width * 0.18f, y + height * 0.25f, width * 0.82f, y + height * 0.85f, Palette.GlassDeep, Surface.Lamp);
        }

        static void WkStack(MeshData m, float x, float z, float w, float d, float y0, float top, int brick, bool near)
        {
            if (!near) { m.Box(x, y0, z, w, top - y0, d, brick, Surface.Brick); return; }
            m.Box(x, y0, z, w, top - y0 - 0.22f, d, brick, Surface.Brick, false);
            m.Box(x, top - 0.22f, z, w + 0.18f, 0.22f, d + 0.18f, Palette.DarkStone, Surface.Stone);
        }
    }
}
