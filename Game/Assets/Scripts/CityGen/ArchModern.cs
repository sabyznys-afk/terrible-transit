using System;

namespace TerribleTransit.CityGen
{
    /// <summary>
    /// Post-war housing, modern flats, shops, offices, office towers, the department store and the three tall landmarks.
    /// Every shape choice is drawn before anything that depends on the lod, so both lods share one silhouette.
    /// Rings (chamfered and round masses) are built here rather than with MeshData.Prism so their faces point outwards.
    /// </summary>
    public static partial class Arch
    {
        static bool Modern(MeshData m, BuildingSpec s, float w, float d, int lod, ref CityRandom random)
        {
            switch (s.Family)
            {
                case Family.PostWarSlab: MdPostWar(m, s, w, d, lod, ref random); return true;
                case Family.ModernResidential: MdResidential(m, s, w, d, lod, ref random); return true;
                case Family.Commercial: MdCommercial(m, s, w, d, lod, ref random); return true;
                case Family.OfficeBlock: MdOfficeBlock(m, s, w, d, lod, ref random); return true;
                case Family.OfficeTower: MdOfficeTower(m, s, w, d, lod, ref random); return true;
                case Family.DepartmentStore: MdDepartmentStore(m, s, w, d, lod, ref random); return true;
                case Family.TowerNeedle: MdNeedle(m, s, w, d, lod, ref random); return true;
                case Family.TowerCrown: MdCrownTower(m, s, w, d, lod, ref random); return true;
                case Family.TowerTwin: MdTwin(m, s, w, d, lod, ref random); return true;
                default: return false;
            }
        }

        // ================================================================ post-war slab

        static void MdPostWar(MeshData m, BuildingSpec s, float w, float d, int lod, ref CityRandom random)
        {
            int style = random.Int(0, 3);
            int accent = random.Pick(new[] { Palette.Peach, Palette.Terracotta, Palette.Sage, Palette.DustyBlue, Palette.BrickRed, Palette.Butter });
            int stairs = w > 33f ? random.Int(2, 3) : w > 20f ? random.Int(1, 2) : 1;
            bool stairsDark = random.Chance(0.4);
            bool stepLeft = random.Chance(0.5);
            int drop = random.Int(2, 3);
            float phase = (float)random.Value();
            int wall = s.Wall, surface = MdSurface(wall), glass = MdGlassFor(wall);
            if (accent == wall) accent = Palette.BrickRed;
            int began = m.TriangleCount; // the ribs and fins are dropped on the very largest slabs
            int stairColor = stairsDark ? Palette.DarkStone : (wall == Palette.Cream ? Palette.Limestone : Palette.Cream);

            float H = (float)s.Height, top = Math.Max(5f, H - 1.6f);
            int floors = Math.Max(2, s.Floors);
            float fh = top / floors;
            if (style == 3) stairs = Math.Min(stairs, 2);
            float bw = w - 0.3f, bd = Math.Max(3f, d - 1.0f), cz = 0.3f;   // the front is set back for galleries and stair shafts
            float front = cz - bd * 0.5f;

            MdPlinth(m, w, d, Palette.DarkStone);
            // ground floor: a darker, recessed base under the flats
            m.Box(0f, 0f, cz + 0.2f, bw - 0.8f, fh, bd - 0.6f, Palette.DarkStone, Surface.Stone, false);
            if (lod == 0) MdSlab(m, 0f, fh - 0.25f, cz, bw, 0.25f, bd, Palette.Limestone, Surface.PaintArch);
            else m.Panel(MeshData.Wall(0, 0f, cz, bw, bd), 0f, fh - 0.3f, bw, fh, Palette.Limestone, Surface.PaintArch, 0.02f);

            // One segment, or for the stepped style two of different heights.
            int segments = style == 3 && w > 18f ? 2 : 1;
            for (int seg = 0; seg < segments; seg++)
            {
                float x0 = -bw * 0.5f, x1 = bw * 0.5f;
                int n = floors;
                if (segments == 2)
                {
                    float split = -bw * 0.5f + bw * (stepLeft ? 0.42f : 0.58f);
                    if (seg == 0) x1 = split; else x0 = split;
                    if ((seg == 0) == stepLeft) n = Math.Max(2, floors - drop);
                }
                float sw = x1 - x0, cx = (x0 + x1) * 0.5f, segTop = n * fh;
                m.Box(cx, fh, cz, sw, segTop - fh, bd, wall, surface);
                MdParapet(m, cx, segTop, cz, sw, bd, 0.55f, Palette.Limestone, lod);
                // lift house and tank on each roof
                m.Box(cx + (phase - 0.5f) * sw * 0.4f, segTop, cz + 0.3f, Math.Min(4f, sw * 0.3f), Math.Min(1.55f, H - segTop), Math.Min(3f, bd * 0.5f), Palette.TowerConcrete, Surface.PaintArch);

                var f = MeshData.Wall(0, cx, cz, sw, bd);
                var b = MeshData.Wall(2, cx, cz, sw, bd);
                if (lod == 1)
                {
                    int step = style == 1 ? 0 : Math.Max(2, (n + 2) / (segments == 2 ? 2 : 3));
                    for (int k = 1; step > 0 && k < n; k += step)
                    {
                        // broad glass strips keep the skyline version about as dark as the windowed one
                        float high = Math.Min(segTop - 0.4f, k * fh + step * fh * 0.8f);
                        m.Panel(f, 0.3f, k * fh + 0.1f, sw - 0.3f, k * fh + 1.1f, accent, Surface.PaintArch, 0.08f);
                        if (segments == 1) m.Panel(b, 0.3f, k * fh + 0.9f, sw - 0.3f, high, glass, Surface.Lamp, 0.08f);
                        m.Panel(f, 0.6f, k * fh + 1.4f, sw - 0.6f, high, glass, Surface.Lamp, 0.08f);
                    }
                    if (style == 1)
                    {
                        int cols = Math.Max(1, (int)(sw / 7f));
                        for (int c = 0; c < cols; c++)
                        {
                            float u = (c + 0.5f) * sw / cols;
                            m.Panel(f, u - 1.5f, fh, u + 1.5f, segTop - 0.3f, accent, Surface.PaintArch, 0.08f);
                            m.Panel(f, u - 0.9f, fh + 0.9f, u + 0.9f, segTop - 0.9f, glass, Surface.Lamp, 0.14f);
                        }
                    }
                    continue;
                }

                int upper = n - 1;
                switch (style)
                {
                    case 0:   // access galleries: deep continuous balcony bands
                    case 3:
                        for (int k = 1; k < n; k++)
                        {
                            float y = k * fh;
                            m.Ledge(f, 0.25f, y - 0.12f, sw - 0.25f, y + 0.95f, 0.65f, style == 0 || k % 2 == 0 ? accent : Palette.Cream, Surface.PaintArch);
                        }
                        MdRibbons(m, f, fh, upper, fh, 0.4f, 0.48f, glass, 0.5f, MdClamp((int)(sw / 9f), 1, 3), 0.6f);
                        int ribs = MdClamp((int)(sw / 6f), 1, 7);
                        for (int i = 0; i <= ribs && m.TriangleCount - began < 1900; i++)
                            m.Strip(f, 0.3f + (sw - 0.6f) * i / ribs, fh, segTop - 0.05f, 0.18f, 0.72f, Palette.Limestone, Surface.Stone);
                        MdGrid(m, b, fh, upper, fh, 3.0f, 0.55f, 0.5f, glass, 60 / segments, 0.7f);
                        break;
                    case 1:   // loggia stacks: full-height coloured bays with balconies
                    {
                        int cols = MdClamp((int)(sw / 7f), 1, 4);
                        float pitch = sw / cols;
                        for (int c = 0; c < cols; c++)
                        {
                            float u = (c + 0.5f) * pitch, half = Math.Min(1.6f, pitch * 0.3f);
                            m.Panel(f, u - half, fh, u + half, segTop - 0.3f, accent, Surface.PaintArch, 0.04f);
                            for (int k = 1; k < n; k++)
                            {
                                m.Panel(f, u - half * 0.7f, k * fh + 0.9f, u + half * 0.7f, k * fh + fh * 0.82f, glass, Surface.Lamp, 0.08f);
                                if (cols * upper <= 24 || ((c + k) & 1) == 0) m.Ledge(f, u - half, k * fh - 0.1f, u + half, k * fh + 0.95f, 0.7f, Palette.Cream, Surface.PaintArch);
                            }
                        }
                        for (int c = 0; c < cols; c++)
                        {
                            float u = (c + 0.5f) * pitch, half = Math.Min(1.6f, pitch * 0.3f);
                            for (int side = -1; side <= 1 && m.TriangleCount - began < 1900; side += 2)
                                m.Strip(f, u + side * half, fh, segTop - 0.3f, 0.16f, 0.76f, Palette.Cream, Surface.PaintArch);
                        }
                        for (int c = 0; c <= cols; c++)
                        {
                            float mid = c * pitch, a = Math.Max(0.2f, mid - pitch * 0.14f), z = Math.Min(sw - 0.2f, mid + pitch * 0.14f);
                            for (int k = 1; k < n; k++) m.Panel(f, a, k * fh + 0.9f, z, k * fh + fh * 0.8f, glass, Surface.Lamp, 0.08f);
                        }
                        MdGrid(m, b, fh, upper, fh, 3.0f, 0.55f, 0.5f, glass, 48, 0.7f);
                        break;
                    }
                    default:  // panel block: windows with a chequer of coloured spandrels
                    {
                        int cols = MdClamp((int)((sw - 1f) / 3.2f), 2, Math.Max(2, 80 / segments / Math.Max(1, upper)));
                        float bay = (sw - 1f) / cols;
                        for (int k = 1; k < n; k++)
                            for (int c = 0; c < cols; c++)
                            {
                                float u = 0.5f + c * bay, y = k * fh;
                                m.Panel(f, u + bay * 0.18f, y + 1.05f, u + bay * 0.82f, y + fh - 0.35f, glass, Surface.Lamp, 0.06f);
                                if (((c + k) & 1) == 0) m.Panel(f, u + 0.08f, y + 0.08f, u + bay - 0.08f, y + 0.95f, accent, Surface.PaintArch, 0.06f);
                            }
                        MdGrid(m, b, fh, upper, fh, 3.4f, 0.5f, 0.5f, glass, 48 / segments, 0.7f);
                        break;
                    }
                }
                // end walls: a painted gable stripe with a column of windows
                if (lod == 0) for (int side = 1; side <= 3; side += 2)
                {
                    if (segments == 2 && ((seg == 0 && side == 1) || (seg == 1 && side == 3))) continue;
                    var e = MeshData.Wall(side, cx, cz, sw, bd);
                    m.Panel(e, bd * 0.3f, fh + 0.2f, bd * 0.7f, segTop - 0.4f, accent, Surface.PaintArch, 0.04f);
                    for (int k = 1; k < n; k++) m.Panel(e, bd * 0.42f, k * fh + 0.9f, bd * 0.58f, k * fh + 2.2f, glass, Surface.Lamp, 0.08f);
                }
            }

            // stair shafts breaking the roofline, with entrances
            float shaft = Math.Min(3.2f, w * 0.2f);
            for (int i = 0; i < stairs; i++)
            {
                float x = -bw * 0.5f + bw * (i + 0.5f) / stairs + (stairs == 1 ? (phase - 0.5f) * bw * 0.4f : (i % 2 == 0 ? -1f : 1f));
                float height = H;
                if (segments == 2)
                {
                    float split = -bw * 0.5f + bw * (stepLeft ? 0.42f : 0.58f);
                    if ((x < split) == stepLeft) height = Math.Min(H, Math.Max(2, floors - drop) * fh + 1.6f);
                }
                float sz = -d * 0.5f + 0.05f, depth = front - sz + 0.6f;
                m.Box(x, 0f, sz + depth * 0.5f, shaft, height, depth, stairColor, Surface.PaintArch);
                var sf = MeshData.Wall(0, x, sz + depth * 0.5f, shaft, depth);
                if (lod == 0)
                {
                    for (int k = 1; k * fh + 2f < height; k += 2)
                        m.Panel(sf, shaft * 0.36f, k * fh + 0.4f, shaft * 0.64f, k * fh + 2.0f, glass, Surface.Lamp, 0.05f);
                    m.Panel(sf, shaft * 0.25f, 0f, shaft * 0.75f, Math.Min(2.3f, fh - 0.3f), Palette.DarkTimber, Surface.Wood, 0.06f);
                    m.Ledge(sf, 0f, Math.Min(2.4f, fh - 0.25f), shaft, Math.Min(2.65f, fh), 0.7f, accent, Surface.PaintArch);
                }
                else m.Panel(sf, shaft * 0.36f, fh, shaft * 0.64f, height - 1.5f, glass, Surface.Lamp, 0.08f);
            }
        }

        // ================================================================ modern residential

        static void MdResidential(MeshData m, BuildingSpec s, float w, float d, int lod, ref CityRandom random)
        {
            int style = random.Int(0, 3);
            int accent = random.Pick(new[] { Palette.Cream, Palette.Terracotta, Palette.Limestone, Palette.BrickRed, Palette.DustyBlue, Palette.Sage, Palette.DarkTimber });
            int frame = random.Pick(new[] { Palette.Cream, Palette.Limestone, Palette.Ashlar });
            bool mirror = random.Chance(0.5);
            float phase = (float)random.Value();
            int chimneys = random.Int(1, 3);
            int wall = s.Wall, surface = MdSurface(wall), glass = MdGlassFor(wall), roof = MdRoofColor(s);
            if (accent == wall) accent = wall == Palette.Cream ? Palette.Terracotta : Palette.Cream;
            if (frame == wall) frame = Palette.Ashlar;

            float H = (float)s.Height;
            float top = Math.Max(3.2f, Math.Min(s.Floors * (float)s.FloorHeight, H - 1.2f));
            int floors = Math.Max(1, s.Floors);
            float fh = top / floors, rise = H - top;
            float bw = w - 0.3f, bd = d - 0.9f, cz = 0.3f;
            float front = cz - bd * 0.5f;
            bool pitched = s.Roof != RoofType.Flat;

            MdPlinth(m, w, d, Palette.DarkStone);

            // Stepped terraces: the top floors fall back in two steps on one side.
            bool stepped = style == 2 && floors >= 3 && bw > 9f;
            float mainW = bw, mainCx = 0f;
            if (stepped)
            {
                float wing = bw * 0.36f;
                mainW = bw - wing; mainCx = mirror ? wing * 0.5f : -wing * 0.5f;
                float wingCx = mirror ? -bw * 0.5f + wing * 0.5f : bw * 0.5f - wing * 0.5f;
                int low = Math.Max(1, floors - 2);
                m.Box(wingCx, 0f, cz, wing, low * fh, bd, accent, MdSurface(accent));
                MdParapet(m, wingCx, low * fh, cz, wing - 0.06f, bd - 0.06f, 0.5f, frame, lod);
                float midH = fh;
                m.Box(wingCx, low * fh, cz + bd * 0.2f - 0.03f, wing - 0.1f, midH, bd * 0.6f - 0.06f, wall, surface);
                if (lod == 0) MdParapet(m, wingCx, low * fh + midH, cz + bd * 0.2f, wing, bd * 0.6f, 0.4f, frame);
                var wf = MeshData.Wall(0, wingCx, cz, wing, bd);
                var wf2 = MeshData.Wall(0, wingCx, cz + bd * 0.2f, wing, bd * 0.6f);
                if (lod == 0)
                {
                    MdGrid(m, wf, 0f, low, fh, 2.8f, 0.55f, 0.55f, MdGlassFor(accent), 24, 0.4f);
                    MdGrid(m, wf2, low * fh, 1, fh, 2.4f, 0.65f, 0.7f, glass, 6, 0.4f);
                    var we = MeshData.Wall(mirror ? 3 : 1, wingCx, cz, wing, bd);
                    MdGrid(m, we, 0f, low, fh, 3.4f, 0.45f, 0.5f, MdGlassFor(accent), 18, 0.8f);
                }
                else m.Panel(wf, 0.5f, fh * 0.35f, wing - 0.5f, low * fh - fh * 0.3f, MdGlassFor(accent), Surface.Lamp, 0.08f);
            }

            // under a pitched roof the eaves slab hides the top of the body
            m.Box(mainCx, 0f, cz, mainW, top, bd, wall, surface, !pitched);
            var f = MeshData.Wall(0, mainCx, cz, mainW, bd);

            // cornice and roof
            if (pitched)
            {
                float over = 0.3f;
                float rw = mainW + (stepped ? 0.1f : over * 2f), rd = bd + over * 2f;
                MdSlab(m, mainCx, top - 0.3f, cz, rw, 0.3f, rd, frame, Surface.PaintArch, lod);
                float roofRise = rise * 0.86f;
                if (s.Roof == RoofType.Mansard)
                {
                    float inset = Math.Min(1.5f, Math.Min(rw, rd) * 0.22f);
                    m.Frustum(mainCx, top, cz, rw - 0.1f, rd - 0.1f, roofRise, inset, roof, roof);
                    int dormers = MdClamp((int)(mainW / 4f), 1, 5);
                    for (int i = 0; lod == 0 && i < dormers; i++)
                    {
                        float x = mainCx - mainW * 0.5f + mainW * (i + 0.5f) / dormers;
                        MdDormer(m, x, top + roofRise * 0.12f, front - over + inset * 0.2f, Math.Min(1.5f, mainW / dormers * 0.5f), roofRise * 0.55f, inset + 0.4f, frame, roof, lod);
                    }
                }
                else if (s.Roof == RoofType.Hip) m.Hip(mainCx, top, cz, rw, rd, roofRise, roof);
                else
                {
                    bool across = rw >= rd * 0.8f;
                    m.Gable(mainCx, top, cz, rw, rd, roofRise, across, roof, wall, surface);
                    if (lod == 0)
                        m.Ridge(across ? new P3(mainCx - rw * 0.5f, top + roofRise, cz) : new P3(mainCx, top + roofRise, cz - rd * 0.5f),
                                across ? new P3(mainCx + rw * 0.5f, top + roofRise, cz) : new P3(mainCx, top + roofRise, cz + rd * 0.5f),
                                0.16f, 0.09f, Palette.Charcoal, Surface.Metal);
                }
                for (int i = 0; i < chimneys; i++)
                {
                    float x = mainCx + mainW * ((i + 0.5f) / chimneys - 0.5f) * 0.8f + (phase - 0.5f);
                    if (lod == 0)
                    {
                        m.Box(x, top, cz + bd * 0.12f, 0.8f, rise - 0.2f, 0.6f, Palette.BrickRed, Surface.Brick);
                        m.Box(x, H - 0.2f, cz + bd * 0.12f, 0.95f, 0.2f, 0.75f, Palette.Ashlar, Surface.Stone);
                    }
                    else if (i == 0 && style != 3) m.Box(x, top, cz + bd * 0.12f, 0.8f, rise, 0.6f, Palette.BrickRed, Surface.Brick);
                }
            }
            else
            {
                MdSlab(m, mainCx, top - 0.27f, cz, mainW + (stepped ? 0.1f : 0.4f), 0.3f, bd + 0.4f, frame, Surface.PaintArch, lod);
                MdParapet(m, mainCx, top, cz, mainW - 0.1f, bd - 0.1f, 0.5f, wall, lod);
                // penthouse with a floating roof slab, set back from one end
                float pw = mainW * 0.55f, pd = bd * 0.65f, ph = Math.Max(0.6f, rise - 0.25f);
                float px = mainCx + (mirror ? 1f : -1f) * (mainW - pw) * 0.3f;
                m.Box(px, top, cz + bd * 0.1f, pw, ph, pd, accent, MdSurface(accent));
                MdSlab(m, px, top + ph, cz + bd * 0.1f - 0.2f, pw + 0.6f, rise - ph, pd + 0.5f, frame, Surface.PaintArch, lod);
                if (lod == 0) m.Panel(MeshData.Wall(0, px, cz + bd * 0.1f, pw, pd), 0.5f, 0f + top + 0.15f, pw - 0.5f, top + ph - 0.15f, glass, Surface.Lamp, 0.05f);
                m.Box(px + (mirror ? -1f : 1f) * (pw * 0.5f + 0.9f), top, cz + bd * 0.15f, 1.1f, rise * 0.9f, 1.1f, Palette.TowerConcrete, Surface.PaintArch);
            }

            float ground = fh;
            if (style == 0 || (style == 3 && !pitched))
            {
                // canted-bay houses: oriels climbing the front, each capped under the eaves
                int bays = MdClamp((int)(mainW / 6f), 1, 3);
                float pitch = mainW / bays, ow = Math.Min(3.2f, pitch * 0.55f);
                for (int i = 0; i < bays; i++)
                {
                    float x = mainCx - mainW * 0.5f + pitch * (i + 0.5f);
                    float y0 = floors > 1 ? ground - 0.2f : 0f, y1 = top - 0.35f;
                    var ring = MdBayRing(x, front, ow, 0.95f);
                    MdLoft(m, ring, y0, ring, y1, accent, MdSurface(accent));
                    if (lod == 0) MdCap(m, ring, y0, accent, MdSurface(accent), true);
                    MdLoft(m, ring, y1, MdScaleRing(ring, x, front + 0.2f, 0.3f), y1 + Math.Min(1.0f, rise * 0.7f) + 0.35f, roof, Surface.Plastic);
                    if (lod == 0)
                        for (int k = 1; k < floors; k++)
                        {
                            var oriel = new Face(new P3(x - ow * 0.28f, 0f, front - 0.95f), new P3(1f, 0f, 0f), new P3(0f, 0f, -1f), ow * 0.56f);
                            m.Panel(oriel, 0f, k * fh + fh * 0.28f, ow * 0.56f, k * fh + fh * 0.78f, MdGlassFor(accent), Surface.Lamp, 0.05f);
                        }
                    else if (bays < 3)
                        m.Panel(new Face(new P3(x - ow * 0.28f, 0f, front - 0.95f), new P3(1f, 0f, 0f), new P3(0f, 0f, -1f), ow * 0.56f),
                            0f, y0 + 0.8f, ow * 0.56f, y1 - 0.5f, MdGlassFor(accent), Surface.Lamp, 0.06f);
                }
                if (lod == 0)
                {
                    for (int i = 0; i <= bays; i++)
                    {
                        float mid = i * pitch, a = Math.Max(0.4f, mid - (pitch - ow) * 0.3f), z = Math.Min(mainW - 0.4f, mid + (pitch - ow) * 0.3f);
                        if (z - a < 0.7f) continue;
                        for (int k = 0; k < floors; k++) MdWindow(m, f, a, k * fh + fh * 0.3f, z, k * fh + fh * 0.78f, glass, frame);
                    }
                    for (int i = 0; i < bays; i++)
                    {
                        float u = pitch * (i + 0.5f);
                        MdWindow(m, f, u - 0.8f, 0.05f, u + 0.8f, Math.Min(2.5f, fh - 0.4f), Palette.DarkTimber, frame);
                    }
                }
            }
            else if (style == 3)
            {
                // a row of steep cross gables facing the street
                int gables = MdClamp((int)(mainW / 5.5f), 1, 4);
                float pitch = mainW / gables;
                for (int i = 0; i < gables; i++)
                {
                    float x = mainCx - mainW * 0.5f + pitch * (i + 0.5f), gw = pitch * 0.82f;
                    float gr = Math.Min(rise * 0.95f, gw * 0.6f), gd = Math.Min(bd * 0.5f, 4f);
                    float gz = front - 0.4f + gd * 0.5f;
                    int colour = (i & 1) == 0 ? wall : accent;
                    m.Box(x, 0f, gz, gw, top, gd, colour, MdSurface(colour), false);
                    m.Gable(x, top, gz, gw, gd, gr, false, roof, colour, MdSurface(colour));
                    var gf = MeshData.Wall(0, x, gz, gw, gd);
                    if (lod == 0)
                    {
                        MdGrid(m, gf, 0f, floors, fh, 1.9f, 0.55f, 0.52f, MdGlassFor(colour), 80 / gables, 0.35f);
                        if (gr > 1.3f) m.Panel(gf, gw * 0.42f, top + 0.15f, gw * 0.58f, top + gr * 0.5f, MdGlassFor(colour), Surface.Lamp, 0.05f);
                    }
                    else m.Panel(gf, gw * 0.2f, fh * 0.4f, gw * 0.8f, top - fh * 0.3f, MdGlassFor(colour), Surface.Lamp, 0.08f);
                }
            }
            else
            {
                // staggered balconies either side of a coloured stair panel
                float u0 = mainW * (mirror ? 0.62f : 0.22f), u1 = u0 + mainW * 0.16f;
                m.Panel(f, u0, 0f, u1, top - 0.3f, accent, Surface.PaintArch, 0.04f);
                int cols = Math.Max(2, (int)(mainW / 3.6f));
                float bay = (mainW - 0.4f) / cols;
                int balconies = 0;
                for (int k = 0; k < floors; k++)
                    for (int c = 0; c < cols; c++)
                    {
                        float a = 0.2f + c * bay, z = a + bay, y = k * fh;
                        if (z > u0 && a < u1) continue;
                        bool balcony = k > 1 && ((c + k) & 1) == 0 && balconies < 24;   // none right over a shop sign
                        if (lod == 0)
                            m.Panel(f, a + bay * 0.2f, y + (balcony ? 0.1f : fh * 0.3f), z - bay * 0.2f, y + fh * 0.8f, glass, Surface.Lamp, 0.07f);
                        if (balcony)
                        {
                            balconies++;
                            if (lod == 0) m.Ledge(f, a + 0.15f, y - 0.1f, z - 0.15f, y + 0.95f, 0.85f, frame, Surface.PaintArch);
                            // some stacks are closed in by cheek walls and a lid, so the balcony reads as a loggia
                            if (lod == 0 && ((s.Variant >> 11) & 1) == 0)
                            {
                                float lid = y + fh * 0.93f;
                                m.Strip(f, a + 0.21f, y + 0.95f, lid, 0.12f, 0.82f, frame, Surface.PaintArch);
                                m.Strip(f, z - 0.21f, y + 0.95f, lid, 0.12f, 0.82f, frame, Surface.PaintArch);
                                m.Ledge(f, a + 0.15f, lid, z - 0.15f, y + fh - 0.12f, 0.85f, frame, Surface.PaintArch);
                            }
                            else if (balconies <= 4) m.Panel(f, a + 0.15f, y, z - 0.15f, y + 1f, frame, Surface.PaintArch, 0.3f);
                        }
                    }
                if (lod == 1)
                {
                    // one broad strip of glass either side of the stair panel
                    if (u0 > 1.5f) m.Panel(f, 0.6f, fh * 0.3f, u0 - 0.4f, top - fh * 0.3f, glass, Surface.Lamp, 0.05f);
                    if (mainW - u1 > 1.5f) m.Panel(f, u1 + 0.4f, fh * 0.3f, mainW - 0.6f, top - fh * 0.3f, glass, Surface.Lamp, 0.05f);
                }
                else
                {
                    for (int k = 0; k < floors; k++)
                        m.Panel(f, (u0 + u1) * 0.5f - 0.45f, k * fh + 0.6f, (u0 + u1) * 0.5f + 0.45f, k * fh + fh - 0.3f, glass, Surface.Lamp, 0.09f);
                    m.Ledge(f, u0 - 0.2f, Math.Min(2.5f, fh - 0.3f), u1 + 0.2f, Math.Min(2.75f, fh - 0.05f), 0.8f, frame, Surface.PaintArch);
                }
            }

            if (lod == 0)
            {
                MdGrid(m, MeshData.Wall(2, mainCx, cz, mainW, bd), 0f, floors, fh, 3.0f, 0.45f, 0.5f, glass, 45, 0.7f);
                for (int side = 1; side <= 3; side += 2)
                {
                    if (stepped && (side == 3) == mirror) continue;
                    MdGrid(m, MeshData.Wall(side, mainCx, cz, mainW, bd), 0f, floors, fh, 4.2f, 0.35f, 0.5f, glass, 16, 1.2f);
                }
            }
            else m.Panel(MeshData.Wall(2, mainCx, cz, mainW, bd), 0.7f, fh * 0.4f, mainW - 0.7f, top - fh * 0.4f, glass, Surface.Lamp, 0.08f);
        }

        // ================================================================ commercial

        static void MdCommercial(MeshData m, BuildingSpec s, float w, float d, int lod, ref CityRandom random)
        {
            int style = random.Int(0, 3);
            bool turret = random.Chance(0.4);
            bool turretRight = random.Chance(0.5);
            int awning = random.Pick(new[] { Palette.BrickRed, Palette.HedgeGreen, Palette.SlateRoof, Palette.Terracotta, Palette.DustyBlue, Palette.Cream });
            int sign = random.Pick(new[] { Palette.Charcoal, Palette.DarkTimber, Palette.BrickBrown, Palette.SlateRoof });
            int gableShape = random.Int(0, 2);
            float phase = (float)random.Value();
            bool glassy = MdIsGlass(s.Wall);
            int wall = glassy ? Palette.TowerStone : s.Wall, surface = MdSurface(wall);
            int glass = glassy ? s.Wall : MdGlassFor(wall), roof = MdRoofColor(s);
            int frame = wall == Palette.Limestone || wall == Palette.TowerStone || wall == Palette.Cream ? Palette.Ashlar : Palette.Limestone;

            float H = (float)s.Height;
            float top = Math.Max(3.6f, Math.Min(s.Floors * (float)s.FloorHeight, H - 1.2f));
            int floors = Math.Max(1, s.Floors);
            float fh = top / floors, rise = H - top;
            float bw = w - 0.6f, bd = d - 1.0f, cz = 0.3f, front = cz - bd * 0.5f;
            float shop = Math.Min(top, fh * 1.15f);
            int upper = Math.Max(0, floors - 1);
            float ufh = upper > 0 ? (top - shop) / upper : 0f;

            MdPlinth(m, w, d, Palette.DarkStone);
            m.Box(0f, 0f, cz, bw, top, bd, wall, surface);
            var f = MeshData.Wall(0, 0f, cz, bw, bd);

            // shopfronts with fascia and awnings
            int shops = MdClamp((int)(bw / 4.5f), 1, 6);
            float unit = bw / shops;
            if (lod == 0)
            {
                for (int i = 0; i < shops; i++)
                {
                    float a = i * unit + 0.3f, z = (i + 1) * unit - 0.3f;
                    m.Panel(f, a, 0.45f, z, shop * 0.72f, glass, Surface.Lamp, 0.05f);
                    int colour = (i & 1) == 0 ? awning : frame;
                    MdAwning(m, f, a, z, shop * 0.72f, 0.55f, 0.9f, colour);
                }
                for (int side = 1; side <= 3; side += 2)
                    m.Panel(MeshData.Wall(side, 0f, cz, bw, bd), 0.6f, 0.45f, bd - 0.6f, shop * 0.72f, glass, Surface.Lamp, 0.05f);
            }
            else m.Panel(f, 0.3f, 0.45f, bw - 0.3f, shop * 0.72f, glass, Surface.Lamp, 0.08f);
            if (lod == 0) m.Ledge(f, 0f, shop - 0.75f, bw, shop, 0.3f, sign, Surface.PaintArch);
            else m.Panel(f, 0f, shop - 0.75f, bw, shop, sign, Surface.PaintArch, 0.3f);

            // upper floors
            if (lod == 0 && upper > 0)
            {
                var back = MeshData.Wall(2, 0f, cz, bw, bd);
                if (style == 1)
                {
                    // Moderne: long ribbon windows and deep sill lines wrapping the block
                    for (int k = 0; k < upper; k++)
                    {
                        float y = shop + k * ufh;
                        for (int side = 0; side < 4; side++)
                        {
                            var g = MeshData.Wall(side, 0f, cz, bw, bd);
                            m.Panel(g, 0.35f, y + ufh * 0.33f, g.Length - 0.35f, y + ufh * 0.82f, glass, Surface.Lamp, 0.06f);
                        }
                        m.Ledge(f, 0f, y + ufh * 0.2f, bw, y + ufh * 0.33f, 0.45f, frame, Surface.PaintArch);
                    }
                    int mullions = Math.Max(1, (int)(bw / 3.5f));
                    for (int i = 1; i < mullions; i++)
                        m.Panel(f, i * bw / mullions - 0.12f, shop + ufh * 0.34f, i * bw / mullions + 0.12f, top - ufh * 0.18f, frame, Surface.PaintArch, 0.1f);
                }
                else
                {
                    int bays = MdClamp((int)(bw / 3.0f), 2, Math.Max(2, 70 / upper));
                    float bay = bw / bays;
                    for (int k = 0; k < upper; k++)
                    {
                        float y = shop + k * ufh;
                        bool arched = style == 3 && k == upper - 1;
                        for (int i = 0; i < bays; i++)
                        {
                            float a = i * bay + bay * 0.24f, z = (i + 1) * bay - bay * 0.24f;
                            if (arched) MdArchWindow(m, f, a, y + ufh * 0.18f, z, y + ufh * 0.86f, glass, 3);
                            else MdWindow(m, f, a, y + ufh * 0.22f, z, y + ufh * 0.8f, glass, frame);
                        }
                    }
                    if (style == 0)   // giant pilasters
                        for (int i = 0; i <= bays; i += bays > 6 ? 2 : 1)
                        {
                            float u = MdClamp(i * bay - 0.22f, 0f, bw - 0.44f);
                            m.Ledge(f, u, shop, u + 0.44f, top - 0.4f, 0.28f, frame, Surface.Stone);
                        }
                    if (style == 2 || style == 3)
                    {
                        // string courses and a balcony on the piano nobile
                        m.Ledge(f, 0f, top - ufh - 0.1f, bw, top - ufh + 0.12f, 0.34f, frame, Surface.Stone);
                        // one storey up, so nothing hangs over the shop fascia
                        if (upper > 1)
                        {
                            float deck = shop + ufh;
                            m.Ledge(f, bw * 0.2f, deck + 0.02f, bw * 0.8f, deck + 0.22f, 0.85f, frame, Surface.Stone);
                            m.Railing(f, bw * 0.2f, bw * 0.8f, deck + 0.22f, 0.86f, 0.8f, 1.2f, Palette.Charcoal);
                            for (int b = 0; b < 3; b++) m.Bracket(f, bw * (0.25f + 0.25f * b), deck + 0.02f, 0.3f, 0.6f, 0.14f, frame, Surface.Stone);
                        }
                    }
                    MdGrid(m, back, shop, upper, ufh, 3.4f, 0.45f, 0.55f, glass, 40, 0.6f);
                    for (int side = 1; side <= 3; side += 2)
                        MdGrid(m, MeshData.Wall(side, 0f, cz, bw, bd), shop, upper, ufh, 3.6f, 0.45f, 0.55f, glass, 18, 0.8f);
                }
            }
            else if (upper > 0)
            {
                int bands = Math.Min(upper, 3);
                float band = (top - shop) / bands;
                for (int k = 0; k < bands; k++)
                    for (int side = 0; side < 4; side += 2)
                    {
                        var g = MeshData.Wall(side, 0f, cz, bw, bd);
                        m.Panel(g, 0.7f, shop + k * band + band * 0.3f, g.Length - 0.7f, shop + k * band + band * 0.74f, glass, Surface.Lamp, 0.08f);
                    }
            }

            // cornice and roof
            MdSlab(m, 0f, top - 0.32f, cz, bw + 0.7f, 0.35f, bd + 0.7f, frame, Surface.Stone, lod);
            if (s.Roof == RoofType.Mansard)
            {
                float inset = Math.Min(1.7f, bd * 0.22f);
                m.Frustum(0f, top, cz, bw + 0.3f, bd + 0.3f, rise * 0.85f, inset, roof, Palette.Charcoal);
                int dormers = MdClamp((int)(bw / 3.6f), 1, 6);
                for (int i = 0; lod == 0 && i < dormers; i++)
                    MdDormer(m, -bw * 0.5f + bw * (i + 0.5f) / dormers, top + rise * 0.1f, front + inset * 0.15f, 1.3f, rise * 0.45f, inset + 0.3f, frame, roof, lod);
                for (int i = -1; lod == 0 && i <= 1; i += 2)
                    m.Box(i * (bw * 0.5f - 0.7f), top, cz + 0.5f, 0.7f, rise, 1.6f, Palette.BrickRed, Surface.Brick);
            }
            else if (s.Roof == RoofType.Hip)
            {
                m.Hip(0f, top, cz, bw + 0.6f, bd + 0.6f, rise * 0.85f, roof);
                for (int i = -1; lod == 0 && i <= 1; i += 2)
                    m.Box(i * bw * 0.28f, top, cz + bd * 0.1f, 1.2f, rise, 0.6f, Palette.BrickRed, Surface.Brick);
            }
            else
            {
                MdParapet(m, 0f, top, cz, bw, bd, 0.6f, wall, lod);
                if (lod == 0) m.Box((phase - 0.5f) * bw * 0.5f, top, cz + bd * 0.15f, Math.Min(5f, bw * 0.35f), rise, bd * 0.35f, Palette.TowerConcrete, Surface.PaintArch);
                if (lod == 0) m.Box((0.5f - phase) * bw * 0.6f, top, cz - bd * 0.1f, 1.4f, rise * 0.6f, 1.4f, Palette.Steel, Surface.Metal);
            }

            // a central frontispiece: pediment, stepped gable or attic block
            if (upper > 0 && (style == 2 || (style == 0 && gableShape == 0)))
            {
                float gw = Math.Min(bw * 0.45f, 8f), z = front + 0.2f;
                m.Box(0f, shop, z, gw, top - shop, 1.0f, wall, surface, false);
                var g = MeshData.Wall(0, 0f, z, gw, 1.0f);
                if (lod == 0)
                    for (int k = 0; k < upper; k++)
                        MdWindow(m, g, gw * 0.28f, shop + k * ufh + ufh * 0.22f, gw * 0.72f, shop + k * ufh + ufh * 0.8f, glass, frame);
                else m.Panel(g, gw * 0.28f, shop + 0.5f, gw * 0.72f, top - 0.8f, glass, Surface.Lamp, 0.08f);
                float hr = rise * 0.92f;
                if (gableShape == 1)
                {
                    int steps = lod == 0 ? 3 : 2;
                    for (int step = 0; step < steps; step++)
                        m.Box(0f, top + hr * step / steps, z, gw * (1f - step * 0.56f / (steps - 1)), hr / steps, 1.0f, step == steps - 1 ? frame : wall, surface);
                }
                else
                {
                    MdSlab(m, 0f, top - 0.3f, z, gw + 0.4f, 0.32f, 1.4f, frame, Surface.Stone, lod);
                    m.Gable(0f, top, z, gw + 0.2f, 1.2f, Math.Min(hr, gw * 0.35f), false, roof, frame, Surface.Stone);
                }
            }

            if (turret && floors >= 3)
            {
                float r = MdClamp(Math.Min(w, d) * 0.17f, 1.4f, 2.6f);
                float x = (turretRight ? 1f : -1f) * (w * 0.5f - r * 0.75f), z = -d * 0.5f + r * 0.75f;
                var ring = MdCircle(x, z, r, 8);
                float eaves = top + rise * 0.25f;
                MdLoft(m, ring, shop - 0.4f, ring, eaves, wall, surface);
                if (lod == 0) MdCap(m, ring, shop - 0.4f, frame, Surface.Stone, true);
                if (lod == 0)
                    for (int k = 0; k < upper; k++)
                        MdRingPanels(m, ring, shop + k * ufh + ufh * 0.22f, shop + k * ufh + ufh * 0.8f, 0.45f, glass, Surface.Lamp, 0.05f);
                var lip = MdCircle(x, z, r * 1.15f, 8);
                if (lod == 0) MdCap(m, lip, eaves, frame, Surface.Stone, false);
                MdLoftPoint(m, lip, eaves, x, H, z, roof, Surface.Plastic);
            }
        }

        // ================================================================ office block

        static void MdOfficeBlock(MeshData m, BuildingSpec s, float w, float d, int lod, ref CityRandom random)
        {
            int style = random.Int(0, 4);
            int frame = random.Pick(new[] { Palette.TowerStone, Palette.Limestone, Palette.Cream, Palette.Ashlar });
            int second = random.Pick(new[] { Palette.BrickRed, Palette.Terracotta, Palette.DustyBlue, Palette.SlateRoof, Palette.BrickBrown, Palette.Sage });
            bool mirror = random.Chance(0.5);
            float phase = (float)random.Value();
            int podium = random.Int(2, 3);
            bool glassy = MdIsGlass(s.Wall);
            int wall = glassy ? frame : s.Wall, surface = MdSurface(wall);
            int glass = glassy ? s.Wall : MdGlassFor(wall), roof = MdRoofColor(s);
            if (second == wall) second = Palette.BrickRed;

            float H = (float)s.Height, top = Math.Max(5f, H - 1.6f);
            int floors = Math.Max(2, s.Floors);
            float fh = top / floors;
            float bw = w - 0.6f, bd = d - 0.6f;

            MdPlinth(m, w, d, Palette.DarkStone);

            if (style == 0)
            {
                // stone frame: tall piers, spandrel rhythm, heavy cornice and a recessed attic storey
                float body = top - fh;
                m.Box(0f, 0f, 0f, bw, body, bd, wall, surface);
                MdSlab(m, 0f, body - 0.45f, 0f, bw + 1.0f, 0.55f, bd + 1.0f, Palette.Ashlar, Surface.Stone, lod);
                m.Box(0f, body + 0.1f, 0f, bw - 2.4f, fh - 0.1f, bd - 2.4f, wall, surface, false);
                m.Hip(0f, top, 0f, bw - 1.8f, bd - 1.8f, H - top, roof);
                for (int side = 0; side < 4; side++)
                {
                    var f = MeshData.Wall(side, 0f, 0f, bw, bd);
                    int bays = MdClamp((int)(f.Length / 3.4f), 2, 7);
                    float bay = f.Length / bays;
                    if (lod == 0)
                    {
                        MdRibbons(m, f, fh, floors - 2, fh, 0.3f, 0.55f, glass, 0.5f, 1, 0f);
                        for (int i = 0; i <= bays; i++)
                        {
                            float u = MdClamp(i * bay - 0.4f, 0f, f.Length - 0.8f);
                            m.Ledge(f, u, 0.3f, u + 0.8f, body - 0.45f, 0.3f, wall, surface);
                        }
                        m.Panel(f, 0.8f, 0.4f, f.Length - 0.8f, fh * 0.8f, glass, Surface.Lamp, 0.06f);
                        var attic = MeshData.Wall(side, 0f, 0f, bw - 2.4f, bd - 2.4f);
                        m.Panel(attic, 0.5f, body + 0.7f, attic.Length - 0.5f, top - 0.5f, glass, Surface.Lamp, 0.05f);
                    }
                    else
                    {
                        m.Panel(f, 0.6f, fh, f.Length - 0.6f, body - 0.9f, glass, Surface.Lamp, 0.06f);
                        for (int i = 2; i < bays; i += 2) m.Panel(f, i * bay - 0.45f, 0f, i * bay + 0.45f, body - 0.45f, wall, surface, 0.14f);
                    }
                }
            }
            else if (style == 1)
            {
                // curtain wall with rounded-off corners and projecting sun shades
                float c = Math.Min(bw, bd) * 0.22f;
                var ring = MdOct(0f, 0f, bw, bd, c);
                MdLoft(m, ring, 0f, ring, top, wall, surface);
                if (lod == 0) MdCap(m, ring, top, Palette.TowerConcrete, Surface.PaintArch, false);
                if (lod == 0)
                    for (int k = 1; k < floors; k++)
                        MdRingPanels(m, ring, k * fh + fh * 0.22f, k * fh + fh * 0.84f, 0.3f, glass, Surface.Lamp, 0.07f);
                else
                    for (int k = 0; k < 2; k++)
                        MdRingPanels(m, ring, fh + (top - fh) * (k * 0.5f + 0.08f), fh + (top - fh) * (k * 0.5f + 0.4f), 0.2f, glass, Surface.Lamp, 0.08f);
                if (lod == 0) MdRingPanels(m, ring, 0.3f, fh * 0.82f, 0.5f, glass, Surface.Lamp, 0.07f);
                var shade = MdOct(0f, 0f, bw + 0.9f, bd + 0.9f, c);
                if (lod == 0) for (int k = 1; k < floors; k += 3) MdRingSlab(m, shade, k * fh - 0.15f, k * fh + 0.15f, second, Surface.PaintArch);
                MdRingSlab(m, shade, top - 0.2f, top + 0.35f, frame, Surface.PaintArch, lod);
                var cr = MdCircle((mirror ? -1f : 1f) * bw * 0.14f, 0f, Math.Min(bw, bd) * 0.27f, 8);
                MdLoft(m, cr, top + 0.3f, cr, H - 0.35f, second, Surface.PaintArch);
                var lid = MdCircle((mirror ? -1f : 1f) * bw * 0.14f, 0f, Math.Min(bw, bd) * 0.34f, 8);
                MdRingSlab(m, lid, H - 0.35f, H, frame, Surface.PaintArch, lod);
            }
            else if (style == 2)
            {
                // podium with a narrower slab above, set towards one end
                podium = Math.Min(podium, floors - 1);
                float ph = podium * fh;
                m.Box(0f, 0f, 0f, bw, ph, bd, second, MdSurface(second));
                MdSlab(m, 0f, ph - 0.35f, 0f, bw + 0.5f, 0.45f, bd + 0.5f, frame, Surface.PaintArch, lod);
                float tw = bw * 0.68f, td = bd * 0.72f, tx = (mirror ? -1f : 1f) * (bw - tw) * 0.5f * 0.85f;
                m.Box(tx, ph, 0f, tw, top - ph, td, wall, surface);
                MdParapet(m, tx, top, 0f, tw, td, 0.5f, frame, lod);
                m.Box(tx, top, 0f, tw * 0.4f, H - top, td * 0.5f, second, MdSurface(second));
                for (int side = 0; side < 4; side++)
                {
                    var f = MeshData.Wall(side, tx, 0f, tw, td);
                    var p = MeshData.Wall(side, 0f, 0f, bw, bd);
                    if (lod == 0)
                    {
                        MdGrid(m, f, ph, floors - podium, fh, 2.6f, 0.68f, 0.62f, glass, side % 2 == 0 ? 60 : 36, 0.4f);
                        MdGrid(m, p, 0f, podium, fh, 3.8f, 0.72f, 0.6f, MdGlassFor(second), 18, 0.5f);
                    }
                    else if (side % 2 == 0)
                    {
                        float band = (top - ph) / 3f;
                        for (int k = 0; k < 3; k++) m.Panel(f, 0.4f, ph + k * band + band * 0.25f, f.Length - 0.4f, ph + k * band + band * 0.75f, glass, Surface.Lamp, 0.06f);
                        m.Panel(p, 0.6f, 0.6f, p.Length - 0.6f, ph - 0.8f, MdGlassFor(second), Surface.Lamp, 0.08f);
                    }
                }
                // roof garden on the podium
                if (bw - tw > 3f)
                    m.Box((mirror ? 1f : -1f) * (bw * 0.5f - (bw - tw) * 0.45f), ph, 0f, (bw - tw) * 0.6f, 1.0f, bd * 0.6f, Palette.HedgeGreen, Surface.Vegetation);
            }
            else if (style == 3)
            {
                // two interlocking volumes of different height and material
                float aw = bw * 0.56f, bwid = bw - aw;
                float ax = (mirror ? -1f : 1f) * (bw - aw) * 0.5f, bx = (mirror ? 1f : -1f) * (bw - bwid) * 0.5f;
                int low = Math.Max(1, floors - podium);
                float lowTop = low * fh;
                m.Box(ax, 0f, 0f, aw, top, bd, wall, surface);
                m.Box(bx, 0f, 0.5f, bwid, lowTop, bd - 1.0f, second, MdSurface(second));
                MdParapet(m, ax, top, 0f, aw, bd, 0.7f, frame, lod);
                MdParapet(m, bx, lowTop, 0.5f, bwid, bd - 1.0f, 0.5f, frame, lod);
                m.Box(ax, top, 0f, aw * 0.5f, H - top, bd * 0.4f, Palette.TowerConcrete, Surface.PaintArch);
                var fa = MeshData.Wall(0, ax, 0f, aw, bd);
                var fb = MeshData.Wall(0, bx, 0.5f, bwid, bd - 1.0f);
                if (lod == 0)
                {
                    int fins = Math.Max(2, (int)(aw / 2.2f));
                    MdRibbons(m, fa, 0f, floors, fh, 0.2f, 0.7f, glass, 0.4f, 1, 0f);
                    for (int i = 0; i <= fins; i++)
                    {
                        float u = 0.3f + i * (aw - 0.9f) / fins;
                        m.Ledge(fa, u, fh, u + 0.3f, top + 0.5f, 0.3f, frame, Surface.PaintArch);
                    }
                    MdGrid(m, fb, 0f, low, fh, 2.8f, 0.6f, 0.55f, MdGlassFor(second), 40, 0.5f);
                    MdGrid(m, MeshData.Wall(2, ax, 0f, aw, bd), 0f, floors, fh, 3.0f, 0.6f, 0.55f, glass, 50, 0.5f);
                    MdGrid(m, MeshData.Wall(2, bx, 0.5f, bwid, bd - 1.0f), 0f, low, fh, 3.0f, 0.5f, 0.55f, MdGlassFor(second), 30, 0.5f);
                    MdGrid(m, MeshData.Wall(mirror ? 3 : 1, ax, 0f, aw, bd), 0f, floors, fh, 3.6f, 0.45f, 0.55f, glass, 30, 0.8f);
                    MdGrid(m, MeshData.Wall(mirror ? 1 : 3, bx, 0.5f, bwid, bd - 1.0f), 0f, low, fh, 3.6f, 0.45f, 0.55f, MdGlassFor(second), 20, 0.8f);
                }
                else
                {
                    for (int k = 0; k < 3; k++)
                    {
                        m.Panel(fa, 0.4f, top * (k + 0.2f) / 3f, aw - 0.4f, top * (k + 0.85f) / 3f, glass, Surface.Lamp, 0.06f);
                        m.Panel(fb, 0.5f, lowTop * (k + 0.3f) / 3f, bwid - 0.5f, lowTop * (k + 0.75f) / 3f, MdGlassFor(second), Surface.Lamp, 0.06f);
                    }
                    m.Panel(fa, aw * 0.3f, fh, aw * 0.3f + 0.35f, top + 0.5f, frame, Surface.PaintArch, 0.14f);
                    m.Panel(fa, aw * 0.7f, fh, aw * 0.7f + 0.35f, top + 0.5f, frame, Surface.PaintArch, 0.14f);
                }
            }
            else
            {
                // pleated front: full-height angled bays in a masonry shell
                float inner = bd - 1.2f, cz = 0.6f, front = cz - inner * 0.5f;
                m.Box(0f, 0f, cz, bw, top, inner, wall, surface);
                int bays = MdClamp((int)(bw / 4.8f), 2, 5);
                float pitch = bw / bays;
                for (int i = 0; i < bays; i++)
                {
                    float x = -bw * 0.5f + pitch * (i + 0.5f);
                    var ring = MdBayRing(x, front, pitch * 0.82f, 1.1f);
                    MdLoft(m, ring, fh, ring, top + 0.4f, wall, surface);
                    MdCap(m, ring, top + 0.4f, frame, Surface.PaintArch, false);
                    if (lod == 0)
                    {
                        MdCap(m, ring, fh, frame, Surface.PaintArch, true);
                        for (int k = 1; k < floors; k++)
                            MdRingPanels(m, ring, k * fh + fh * 0.2f, k * fh + fh * 0.82f, 0.25f, glass, Surface.Lamp, 0.06f, 3);
                    }
                    else MdRingPanels(m, ring, fh + 0.8f, top - 0.6f, 0.3f, glass, Surface.Lamp, 0.08f, 1);
                }
                // reaches just past the rear wall, never flush with it
                MdSlab(m, 0f, fh - 0.3f, cz - 0.375f, bw + 0.4f, 0.4f, inner + 0.85f, frame, Surface.PaintArch, lod);
                MdParapet(m, 0f, top, cz, bw, inner, 0.7f, second, lod);
                m.Box((phase - 0.5f) * bw * 0.4f, top, cz, bw * 0.3f, H - top, inner * 0.45f, second, MdSurface(second));
                var shopFace = MeshData.Wall(0, 0f, cz, bw, inner);
                m.Panel(shopFace, 0.5f, 0.3f, bw - 0.5f, fh * 0.75f, glass, Surface.Lamp, 0.06f);
                if (lod == 0)
                {
                    for (int side = 1; side <= 3; side++)
                        MdGrid(m, MeshData.Wall(side, 0f, cz, bw, inner), 0f, floors, fh, 3.2f, 0.55f, 0.55f, glass, side == 2 ? 60 : 30, 0.6f);
                }
                else
                    for (int k = 1; k < floors; k += 4)
                        m.Panel(MeshData.Wall(2, 0f, cz, bw, inner), 0.6f, k * fh + fh * 0.3f, bw - 0.6f, k * fh + fh * 0.75f, glass, Surface.Lamp, 0.06f);
            }
        }

        // ================================================================ office towers

        /// <summary>How a tower mass is dressed: its ring, vertical extent and facade colours.</summary>
        static void MdShaft(MeshData m, P2[] ring, float y0, float y1, int wall, int glass, int pattern, int lod)
        {
            MdLoft(m, ring, y0, ring, y1, wall, MdSurface(wall));
            MdCap(m, ring, y1, Palette.TowerConcrete, Surface.PaintArch, false);
            float height = y1 - y0;
            if (height < (lod == 0 ? 3f : 8f)) return;
            if (lod == 1)
            {
                if (pattern == 1) { MdRingPanels(m, ring, y0 + 1f, y1 - 1.5f, 0.45f, glass, Surface.Lamp, 0.1f); return; }
                int bands = Math.Max(1, (int)(height / 24f));
                float band = height / bands;
                for (int i = 0; i < bands; i++)
                    MdRingPanels(m, ring, y0 + i * band + band * 0.14f, y0 + i * band + band * 0.82f, 0.18f, glass, Surface.Lamp, 0.1f);
                return;
            }
            if (pattern == 1)
            {
                // vertical ribbon windows between masonry piers, crossed by a few floor lines
                int columns = ring.Length > 8 ? 1 : 3;
                for (int i = 0; i < ring.Length; i++)
                {
                    var f = MdEdge(ring, i);
                    int n = f.Length > 7f ? columns : 1;
                    float cell = f.Length / n;
                    for (int c = 0; c < n; c++)
                        m.Panel(f, c * cell + cell * 0.22f, y0 + 1f, (c + 1) * cell - cell * 0.22f, y1 - 1.5f, glass, Surface.Lamp, 0.07f);
                }
                for (float y = y0 + 10.8f; y < y1 - 5f; y += 10.8f)
                    MdRingPanels(m, ring, y, y + 1.0f, 0.04f, wall, MdSurface(wall), 0.13f);
                return;
            }
            // one ribbon per floor (two floors to a band on round masses)
            float fh = ring.Length > 8 ? 4.5f : 3.6f;
            int floors = Math.Max(1, (int)(height / fh));
            fh = height / floors;
            for (int k = 0; k < floors; k++)
            {
                float y = y0 + k * fh;
                MdRingPanels(m, ring, y + fh * 0.24f, y + fh * 0.84f, pattern == 2 ? 0.06f : 0.14f, glass, Surface.Lamp, 0.07f);
            }
        }

        static void MdOfficeTower(MeshData m, BuildingSpec s, float w, float d, int lod, ref CityRandom random)
        {
            int shape = random.Int(0, 7);
            int warm = random.Pick(new[] { Palette.Limestone, Palette.Cream, Palette.TowerStone, Palette.Peach, Palette.BrickRed, Palette.Terracotta });
            int accent = random.Pick(new[] { Palette.BrickRed, Palette.SlateRoof, Palette.Terracotta, Palette.DustyBlue, Palette.DarkStone });
            int cap = random.Pick(new[] { Palette.CopperPatina, Palette.SlateRoof, Palette.ClayRoof, Palette.Charcoal });
            bool piers = random.Chance(0.55);
            bool mirror = random.Chance(0.5);
            float a = (float)random.Value(), b = (float)random.Value();
            bool glassy = MdIsGlass(s.Wall);
            int wall = glassy ? (warm == Palette.BrickRed || warm == Palette.Terracotta ? Palette.TowerStone : warm) : s.Wall;
            if (!glassy && (shape == 0 || shape == 6)) wall = warm;   // the masonry towers carry the warm colours
            int glass = glassy ? s.Wall : MdGlassFor(wall);
            if (accent == wall) accent = Palette.DarkStone;

            float H = (float)s.Height;
            float bw = w - 0.8f, bd = d - 0.8f, side = Math.Min(bw, bd);
            MdPlinth(m, w, d, Palette.DarkStone);

            // lobby storey shared by all shapes
            const float lobby = 7.2f;
            m.Box(0f, 0f, 0f, bw, lobby, bd, Palette.DarkStone, Surface.Stone, false);
            for (int i = 0; i < 4; i++)
            {
                var f = MeshData.Wall(i, 0f, 0f, bw, bd);
                int bays = lod == 0 ? Math.Max(2, (int)(f.Length / 4f)) : 1;
                float bay = (f.Length - 1f) / bays;
                for (int c = 0; c < bays; c++)
                    m.Panel(f, 0.5f + c * bay + 0.35f, 0.3f, 0.5f + (c + 1) * bay - 0.35f, lobby - 1.4f, glass, Surface.Lamp, 0.08f);
            }
            MdSlab(m, 0f, lobby - 0.7f, 0f, bw + 0.5f, 0.7f, bd + 0.5f, wall, MdSurface(wall));
            int pattern = piers ? 1 : 0;

            switch (shape)
            {
                case 0:   // setback deco tower: three tiers, stepped lantern and spire
                {
                    float y1 = H * (0.42f + a * 0.08f), y2 = H * (0.66f + b * 0.06f), y3 = H - 13f;
                    float[] widths = { 0.96f, 0.76f, 0.54f };
                    float[] ys = { lobby, y1, y2, y3 };
                    for (int i = 0; i < 3; i++)
                    {
                        float tw = bw * widths[i], td = bd * widths[i];
                        var ring = MdRect(0f, 0f, tw, td);
                        MdShaft(m, ring, ys[i], ys[i + 1], wall, glass, 1, lod);
                        MdRingSlab(m, MdRect(0f, 0f, tw + 0.7f, td + 0.7f), ys[i + 1] - 1.0f, ys[i + 1] + 0.2f, Palette.Ashlar, Surface.Stone, lod);
                        // corner buttresses finishing in little pinnacles
                        for (int c = 0; c < 4; c++)
                        {
                            float x = ((c & 1) == 0 ? -1f : 1f) * (tw * 0.5f - 0.5f), z = ((c & 2) == 0 ? -1f : 1f) * (td * 0.5f - 0.5f);
                            float tip = ys[i + 1] + 2.4f;
                            var q = MdRect(x, z, 1.7f, 1.7f);
                            MdLoft(m, q, ys[i], q, tip, wall, MdSurface(wall));
                            MdLoftPoint(m, q, tip, x, tip + 1.8f, z, cap, Surface.Plastic);
                        }
                    }
                    var lantern = MdOct(0f, 0f, bw * 0.34f, bd * 0.34f, side * 0.09f);
                    MdShaft(m, lantern, y3, H - 9f, wall, glass, 1, lod);
                    MdLoftPoint(m, lantern, H - 9f, 0f, H - 3.5f, 0f, cap, Surface.Plastic);
                    MdSpike(m, 0f, H - 5f, 0f, 0.45f, H, Palette.Steel);
                    break;
                }
                case 1:   // chamfered glass prism with a faceted pyramid top
                {
                    float c = side * (0.2f + a * 0.08f);
                    float shaftTop = H - 14f - b * 6f;
                    var ring = MdOct(0f, 0f, bw * 0.94f, bd * 0.94f, c);
                    MdShaft(m, ring, lobby, shaftTop, wall, glass, pattern == 1 ? 1 : 2, lod);
                    MdRingSlab(m, MdOct(0f, 0f, bw, bd, c), shaftTop - 0.8f, shaftTop + 0.6f, accent, Surface.PaintArch, lod);
                    var neck = MdOct(0f, 0f, bw * 0.78f, bd * 0.78f, c * 0.8f);
                    MdShaft(m, neck, shaftTop + 0.6f, shaftTop + 6f, wall, glass, 0, lod);
                    var small = MdOct(0f, 0f, bw * 0.2f, bd * 0.2f, c * 0.2f);
                    MdLoft(m, neck, shaftTop + 6f, small, H - 3f, cap, Surface.Metal);
                    MdCap(m, small, H - 3f, cap, Surface.Metal, false);
                    MdSpike(m, 0f, H - 3f, 0f, 0.5f, H, Palette.Steel);
                    // corner piers
                    if (c > 2f)
                        for (int i = 0; i < 4; i++)
                        {
                            float x = ((i & 1) == 0 ? -1f : 1f) * (bw * 0.47f - c * 0.5f), z = ((i & 2) == 0 ? -1f : 1f) * (bd * 0.47f - c * 0.5f);
                            var q = MdOct(x, z, c * 0.45f, c * 0.45f, c * 0.14f);
                            MdLoft(m, q, lobby, q, shaftTop + 3f, wall, MdSurface(wall));
                            MdLoftPoint(m, q, shaftTop + 3f, x, shaftTop + 6.5f, z, cap, Surface.Plastic);
                        }
                    break;
                }
                case 2:   // round tower with floor rings and a dome
                {
                    float r = side * 0.5f;
                    float shaftTop = H - r * 0.75f - 7f;
                    int n = lod == 0 ? 12 : 8;
                    var ring = MdCircle(0f, 0f, r * 0.9f, n);
                    MdShaft(m, ring, lobby, shaftTop, wall, glass, 0, lod);
                    int every = 4 + (int)(a * 4f);
                    for (float y = lobby + every * 3.6f; y < shaftTop - 6f; y += every * 3.6f)
                        MdRingSlab(m, MdCircle(0f, 0f, r * 0.99f, n), y, y + 0.8f, accent, Surface.PaintArch, lod);
                    MdRingSlab(m, MdCircle(0f, 0f, r, n), shaftTop - 0.4f, shaftTop + 0.8f, wall, MdSurface(wall), lod);
                    var drum = MdCircle(0f, 0f, r * 0.68f, n);
                    MdShaft(m, drum, shaftTop + 0.8f, shaftTop + 4.5f, wall, glass, 1, lod);
                    MdRingSlab(m, MdCircle(0f, 0f, r * 0.76f, n), shaftTop + 4.2f, shaftTop + 4.9f, Palette.Ashlar, Surface.Stone, lod);
                    MdDome(m, 0f, shaftTop + 4.9f, 0f, r * 0.68f, r * 0.62f, n, lod == 0 ? 3 : 2, cap);
                    MdSpike(m, 0f, shaftTop + 4.7f + r * 0.62f, 0f, 0.4f, H, Palette.Steel);
                    break;
                }
                case 3:   // thin slab between two masonry service cores
                {
                    float coreW = bw * 0.14f, slabD = bd * (0.55f + a * 0.1f);
                    float shaftTop = H - 8f;
                    var ring = MdRect(0f, 0f, bw - coreW * 2f, slabD);
                    MdShaft(m, ring, lobby, shaftTop, wall, glass, 2, lod);
                    for (int i = -1; i <= 1; i += 2)
                    {
                        float x = i * (bw * 0.5f - coreW * 0.5f);
                        float coreTop = (i < 0) == mirror ? H - 1f : H - 4.5f;
                        var core = MdOct(x, 0f, coreW, slabD * 1.3f, coreW * 0.25f);
                        MdLoft(m, core, lobby, core, coreTop, accent, MdSurface(accent));
                        MdCap(m, core, coreTop, Palette.TowerConcrete, Surface.PaintArch, false);
                        MdRingSlab(m, MdOct(x, 0f, coreW + 0.5f, slabD * 1.3f + 0.5f, coreW * 0.25f), coreTop - 1.6f, coreTop - 0.6f, wall, MdSurface(wall), lod);
                        var slit = MeshData.Wall(0, x, 0f, coreW, slabD * 1.3f);
                        m.Panel(slit, coreW * 0.4f, lobby + 2f, coreW * 0.6f, coreTop - 3f, glass, Surface.Lamp, 0.1f);
                    }
                    MdSlab(m, 0f, shaftTop, 0f, bw - coreW * 1.6f, 0.8f, slabD + 0.8f, wall, MdSurface(wall));
                    // open roof frame and plant
                    for (int i = -2; i <= 2; i++)
                        m.Box(i * (bw - coreW * 2f) * 0.2f, shaftTop + 0.8f, 0f, 0.5f, 3.2f, slabD * 0.5f, Palette.Steel, Surface.Metal);
                    MdSlab(m, 0f, shaftTop + 4f, 0f, bw - coreW * 2f, 0.6f, slabD * 0.7f, wall, MdSurface(wall));
                    MdSpike(m, (mirror ? -1f : 1f) * (bw * 0.5f - coreW * 0.5f), H - 1f, 0f, 0.3f, H, Palette.Steel);
                    break;
                }
                case 4:   // ziggurat crown: a sheer shaft finishing in many small steps
                {
                    float shaftTop = H - 20f - a * 6f;
                    float c = side * 0.1f;
                    var ring = MdOct(0f, 0f, bw * 0.86f, bd * 0.86f, c);
                    MdShaft(m, ring, lobby, shaftTop, wall, glass, 1, lod);
                    float y = shaftTop, step = (H - 3f - shaftTop) / 5f, k = 0.86f;
                    for (int i = 0; i < 5; i++)
                    {
                        MdRingSlab(m, MdOct(0f, 0f, bw * k + 0.6f, bd * k + 0.6f, c), y - 0.5f, y + 0.4f, Palette.Ashlar, Surface.Stone, lod);
                        k -= 0.135f;
                        var tier = MdOct(0f, 0f, bw * k, bd * k, c * k);
                        MdLoft(m, tier, y + 0.4f, tier, y + step, i % 2 == 1 ? accent : wall, MdSurface(wall));
                        MdCap(m, tier, y + step, Palette.TowerConcrete, Surface.PaintArch, false);
                        MdRingPanels(m, tier, y + 1.0f, y + step - 0.7f, 0.3f, glass, Surface.Lamp, 0.07f);
                        y += step;
                    }
                    MdSpike(m, 0f, y, 0f, 0.55f, H, Palette.Steel);
                    break;
                }
                case 5:   // bundled shafts of three heights
                {
                    float x = bw * 0.24f * (mirror ? -1f : 1f);
                    float t1 = H - 6f, t2 = H * (0.74f + a * 0.08f), t3 = H * (0.52f + b * 0.1f);
                    var main = MdRect(-x * 0.55f, bd * 0.1f, bw * 0.52f, bd * 0.76f);
                    MdShaft(m, main, lobby, t1, wall, glass, pattern, lod);
                    var mid = MdRect(x * 1.15f, -bd * 0.08f, bw * 0.4f, bd * 0.68f);
                    MdShaft(m, mid, lobby, t2, accent, MdGlassFor(accent), pattern == 1 ? 0 : 1, lod);
                    var low = MdRect(-x * 0.3f, -bd * 0.3f, bw * 0.46f, bd * 0.36f);
                    MdShaft(m, low, lobby, t3, wall, glass, 0, lod);
                    MdRingSlab(m, MdRect(-x * 0.55f, bd * 0.1f, bw * 0.55f, bd * 0.8f), t1 - 0.6f, t1 + 0.8f, wall, MdSurface(wall), lod);
                    MdRingSlab(m, MdRect(x * 1.15f, -bd * 0.08f, bw * 0.43f, bd * 0.72f), t2 - 0.5f, t2 + 0.6f, wall, MdSurface(wall), lod);
                    m.Box(-x * 0.55f, t1 + 0.8f, bd * 0.1f, bw * 0.24f, 3.0f, bd * 0.34f, accent, MdSurface(accent));
                    MdSpike(m, -x * 0.55f, t1 + 3.8f, bd * 0.1f, 0.35f, H, Palette.Steel);
                    break;
                }
                case 6:   // European tower: masonry shaft, corner turrets and a steep pitched hat
                {
                    float roofRise = Math.Max(14f, H * 0.17f);
                    float shaftTop = H - roofRise - 4f;
                    var ring = MdRect(0f, 0f, bw * 0.8f, bd * 0.8f);
                    MdShaft(m, ring, lobby, shaftTop, wall, glass, pattern, lod);
                    MdRingSlab(m, MdRect(0f, 0f, bw * 0.9f, bd * 0.9f), shaftTop - 1.2f, shaftTop + 0.6f, Palette.Ashlar, Surface.Stone, lod);
                    MdRingSlab(m, MdRect(0f, 0f, bw * 0.86f, bd * 0.86f), lobby + (shaftTop - lobby) * 0.25f, lobby + (shaftTop - lobby) * 0.25f + 0.9f, Palette.Ashlar, Surface.Stone, lod);
                    float eaves = shaftTop + 4f;
                    var attic = MdRect(0f, 0f, bw * 0.66f, bd * 0.66f);
                    MdShaft(m, attic, shaftTop + 0.6f, eaves, wall, glass, 1, lod);
                    MdRingSlab(m, MdRect(0f, 0f, bw * 0.72f, bd * 0.72f), eaves - 0.5f, eaves, Palette.Ashlar, Surface.Stone, lod);
                    var ridge = MdRect(0f, 0f, bw * (bw >= bd ? 0.18f : 0.03f), bd * (bw >= bd ? 0.03f : 0.18f));
                    MdLoft(m, MdRect(0f, 0f, bw * 0.72f, bd * 0.72f), eaves, ridge, H - 2.5f, cap, Surface.Plastic);
                    MdCap(m, ridge, H - 2.5f, cap, Surface.Plastic, false);
                    MdSpike(m, 0f, H - 2.5f, 0f, 0.3f, H, Palette.Steel);
                    for (int c = 0; c < 4; c++)
                    {
                        float x = ((c & 1) == 0 ? -1f : 1f) * bw * 0.4f, z = ((c & 2) == 0 ? -1f : 1f) * bd * 0.4f;
                        var t = MdCircle(x, z, side * 0.09f, 8);
                        MdLoft(m, t, shaftTop - 8f, t, eaves + 1.5f, wall, MdSurface(wall));
                        if (lod == 0) MdCap(m, t, shaftTop - 8f, Palette.Ashlar, Surface.Stone, true);
                        MdLoftPoint(m, MdCircle(x, z, side * 0.11f, 8), eaves + 1.5f, x, eaves + 1.5f + side * 0.34f, z, cap, Surface.Plastic);
                        if (lod == 0) MdCap(m, MdCircle(x, z, side * 0.11f, 8), eaves + 1.5f, Palette.Ashlar, Surface.Stone, true);
                    }
                    break;
                }
                default:  // wedge: a glass shaft with a sloping crown, flanked by a lower fin
                {
                    float tw = bw * 0.7f, td = bd * 0.82f;
                    float x = (mirror ? 1f : -1f) * (bw - tw) * 0.5f * 0.9f;
                    float low = H - 18f - a * 8f;
                    var ring = MdRect(x, 0f, tw, td);
                    MdShaft(m, ring, lobby, low, wall, glass, pattern == 1 ? 1 : 2, lod);
                    MdWedge(m, x, low, 0f, tw, td, H - 3f - low, mirror, wall, cap);
                    MdSpike(m, x + (mirror ? 1f : -1f) * tw * 0.44f, H - 4f, 0f, 0.35f, H, Palette.Steel);
                    float fw = bw - tw;
                    float fx = (mirror ? -1f : 1f) * (bw - fw) * 0.5f;
                    var fin = MdRect(fx, 0f, fw * 0.94f, td * 0.6f);
                    float finTop = H * (0.55f + b * 0.15f);
                    MdShaft(m, fin, lobby, finTop, accent, MdGlassFor(accent), 0, lod);
                    MdWedge(m, fx, finTop, 0f, fw * 0.94f, td * 0.6f, 5f, mirror, accent, cap);
                    break;
                }
            }
        }

        // ================================================================ department store

        static void MdDepartmentStore(MeshData m, BuildingSpec s, float w, float d, int lod, ref CityRandom random)
        {
            int awning = random.Pick(new[] { Palette.BrickRed, Palette.HedgeGreen, Palette.DustyBlue });
            bool domes = random.Chance(0.75);
            int bayBias = random.Int(0, 1);
            int wall = s.Wall, surface = MdSurface(wall), glass = MdGlassFor(wall);
            int frame = wall == Palette.Limestone || wall == Palette.Cream ? Palette.Ashlar : Palette.Cream;
            int roof = s.RoofColor, domeColor = roof == Palette.Charcoal ? Palette.SlateRoof : roof;

            float H = (float)s.Height;
            float bw = w - 0.8f, bd = d - 1.4f, cz = 0.4f, front = cz - bd * 0.5f;
            float top = H * 0.7f, shop = Math.Min(5f, top * 0.3f), attic = top - 2.6f;

            MdPlinth(m, w, d, Palette.DarkStone);
            m.Box(0f, 0f, cz, bw, top, bd, wall, surface);
            MdSlab(m, 0f, shop - 0.5f, cz, bw + 0.6f, 0.6f, bd + 0.6f, frame, Surface.Stone, lod);
            MdSlab(m, 0f, attic - 0.6f, cz, bw + 1.0f, 0.7f, bd + 1.0f, frame, Surface.Stone, lod);
            MdSlab(m, 0f, top - 0.3f, cz, bw + 0.6f, 0.45f, bd + 0.6f, frame, Surface.Stone, lod);
            MdParapet(m, 0f, top + 0.15f, cz, bw, bd, 0.7f, wall, lod);
            m.Frustum(0f, top + 0.1f, cz, bw - 1.2f, bd - 1.2f, H * 0.1f, Math.Min(3f, bd * 0.18f), roof, Palette.TowerConcrete);

            for (int side = 0; side < 4; side++)
            {
                var f = MeshData.Wall(side, 0f, cz, bw, bd);
                int bays = Math.Max(3, (int)(f.Length / 5f) + (side % 2 == 0 ? bayBias : 0));
                float bay = f.Length / bays;
                if (lod == 1)
                {
                    m.Panel(f, 0.6f, 0.4f, f.Length - 0.6f, shop * 0.72f, glass, Surface.Lamp, 0.1f);
                    int groups = side % 2 == 0 ? bays : Math.Max(2, bays / 2);
                    for (int i = 0; i < groups; i++)
                        m.Panel(f, (i + 0.2f) * f.Length / groups, shop + 0.8f, (i + 0.8f) * f.Length / groups, attic - 1.4f, glass, Surface.Lamp, 0.1f);
                    m.Panel(f, 0.8f, attic + 0.5f, f.Length - 0.8f, top - 0.8f, glass, Surface.Lamp, 0.1f);
                    continue;
                }
                for (int i = 0; i < bays; i++)
                {
                    float a = i * bay + 0.55f, z = (i + 1) * bay - 0.55f;
                    // display window with a striped awning
                    m.Panel(f, a, 0.4f, z, shop * 0.68f, glass, Surface.Lamp, 0.06f);
                    if (side != 2) MdAwning(m, f, a, z, shop * 0.7f, 0.6f, 1.0f, (i & 1) == 0 ? awning : Palette.Cream);
                    // one great arched window through the selling floors, with floor bars across it
                    MdArchWindow(m, f, a + 0.15f, shop + 0.5f, z - 0.15f, attic - 1.1f, glass, side == 2 ? 3 : 5);
                    float span = attic - 1.6f - (shop + 0.5f);
                    for (int k = 1; k <= 2; k++)
                        m.Panel(f, a + 0.15f, shop + 0.5f + span * k / 3f, z - 0.15f, shop + 0.9f + span * k / 3f, frame, Surface.Stone, 0.1f);
                    m.Panel(f, (a + z) * 0.5f - 0.1f, shop + 0.5f, (a + z) * 0.5f + 0.1f, attic - 2.2f, frame, Surface.Stone, 0.12f);
                    // paired attic windows
                    for (int k = 0; k < 2; k++)
                        m.Panel(f, a + k * (z - a) * 0.55f, attic + 0.5f, a + k * (z - a) * 0.55f + (z - a) * 0.45f, top - 0.7f, glass, Surface.Lamp, 0.05f);
                }
                for (int i = 0; i <= bays; i++)
                {
                    float u = MdClamp(i * bay - 0.35f, 0f, f.Length - 0.7f);
                    m.Ledge(f, u, 0f, u + 0.7f, attic - 0.6f, 0.35f, frame, Surface.Stone);
                }
            }

            // central entrance pavilion: a tall arch under a pediment with a clock
            float pw = Math.Min(11f, bw * 0.3f), pz = front + 0.3f, pd = 1.5f;
            float pTop = top + 1.2f;
            m.Box(0f, 0f, pz, pw, pTop, pd, wall, surface);
            var p = MeshData.Wall(0, 0f, pz, pw, pd);
            MdSlab(m, 0f, pTop - 0.2f, pz, pw + 0.6f, 0.5f, pd + 0.4f, frame, Surface.Stone, lod);
            float gable = Math.Min(H - pTop - 0.5f, pw * 0.34f);
            m.Gable(0f, pTop + 0.3f, pz, pw + 0.4f, pd + 0.2f, gable, false, roof, frame, Surface.Stone);
            MdArchWindow(m, p, pw * 0.16f, shop + 0.4f, pw * 0.84f, attic + 0.6f, glass, lod == 0 ? 8 : 4);
            m.Panel(p, pw * 0.2f, 0f, pw * 0.8f, shop * 0.76f, Palette.DarkTimber, Surface.Wood, 0.08f);
            MdDisc(m, p, pw * 0.5f, pTop - 1.4f, Math.Min(1.3f, pw * 0.13f), Palette.Cream, Surface.PaintArch, 0.1f, lod == 0 ? 10 : 6);
            if (lod == 0)
            {
                m.Ledge(p, 0.5f, shop * 0.8f, pw - 0.5f, shop * 0.8f + 0.3f, 0.95f, awning, Surface.Metal);
                m.Panel(p, pw * 0.5f - 0.08f, pTop - 1.45f, pw * 0.5f + 0.08f, pTop - 0.5f, Palette.Charcoal, Surface.Metal, 0.14f);
                m.Panel(p, pw * 0.5f, pTop - 1.48f, pw * 0.5f + 0.7f, pTop - 1.32f, Palette.Charcoal, Surface.Metal, 0.15f);
                m.Panel(p, pw * 0.5f - 0.1f, shop + 0.4f, pw * 0.5f + 0.1f, attic - 0.6f, frame, Surface.Stone, 0.11f);
                for (int i = 0; i < 2; i++) m.Panel(p, pw * 0.16f, shop + 3f + i * 3f, pw * 0.84f, shop + 3.3f + i * 3f, frame, Surface.Stone, 0.11f);
            }

            // corner turrets with domes
            float r = MdClamp(Math.Min(w, d) * 0.12f, 1.8f, 3.6f);
            for (int c = 0; c < (domes ? 4 : 2); c++)
            {
                float x = ((c & 1) == 0 ? -1f : 1f) * (w * 0.5f - r * 0.85f);
                float z = (c < 2 ? -1f : 1f) * (d * 0.5f - r * 0.85f);
                var ring = MdCircle(x, z, r, 8);
                float eaves = top + 2.0f;
                MdLoft(m, ring, shop - 0.5f, ring, eaves, wall, surface);
                if (lod == 0)
                {
                    MdCap(m, ring, shop - 0.5f, frame, Surface.Stone, true);
                    MdRingSlab(m, MdCircle(x, z, r * 1.12f, 8), eaves - 0.3f, eaves + 0.2f, frame, Surface.Stone);
                }
                if (lod == 0)
                {
                    MdRingPanels(m, ring, shop + 0.8f, attic - 1.4f, 0.5f, glass, Surface.Lamp, 0.06f);
                    MdRingPanels(m, ring, attic + 0.5f, top - 0.6f, 0.4f, glass, Surface.Lamp, 0.06f);
                }
                float dh = Math.Min(r * 1.15f, H - eaves - 1.6f);
                if (domes)
                {
                    MdDome(m, x, eaves + 0.2f, z, r * 0.95f, dh, 8, lod == 0 ? 3 : 2, domeColor);
                    MdSpike(m, x, eaves + dh, z, 0.25f, H - 0.3f, Palette.Bronze);
                }
                else
                {
                    MdLoftPoint(m, MdCircle(x, z, r, 8), eaves + 0.2f, x, H - 1f, z, domeColor, Surface.Metal);
                    MdSpike(m, x, H - 1.6f, z, 0.2f, H, Palette.Bronze);
                }
            }

            // glazed roof lantern over the atrium
            float gr = Math.Min(bw, bd) * 0.24f, gy = top + H * 0.1f;
            var drum = MdCircle(0f, cz + 1f, gr, lod == 0 ? 10 : 8);
            MdLoft(m, drum, gy - 0.2f, drum, gy + 1.4f, frame, Surface.Stone);
            if (lod == 0) MdRingPanels(m, drum, gy + 0.2f, gy + 1.2f, 0.2f, glass, Surface.Lamp, 0.05f);
            MdLoftPoint(m, MdCircle(0f, cz + 1f, gr * 1.05f, lod == 0 ? 10 : 8), gy + 1.4f, 0f, H - 0.8f, cz + 1f, Palette.GlassSky, Surface.Lamp);
            MdSpike(m, 0f, H - 1.3f, cz + 1f, 0.25f, H, Palette.Bronze);
        }

        // ================================================================ landmark towers

        static void MdNeedle(MeshData m, BuildingSpec s, float w, float d, int lod, ref CityRandom random)
        {
            int legs = random.Chance(0.5) ? 3 : 4;
            float podAt = 0.68f + (float)random.Value() * 0.05f;
            int wall = s.Wall, surface = MdSurface(wall), cap = s.RoofColor, glass = Palette.GlassDeep;
            float H = (float)s.Height, half = Math.Min(w, d) * 0.5f;
            int sides = lod == 0 ? 16 : 10;

            MdPlinth(m, w, d, Palette.DarkStone);
            // entrance pavilion
            var hall = MdCircle(0f, 0f, half * 0.92f, sides);
            MdLoft(m, hall, 0f, hall, 7f, wall, surface);
            MdRingPanels(m, hall, 0.6f, 5.6f, 0.12f, glass, Surface.Lamp, 0.07f);
            var brim = MdCircle(0f, 0f, half + 0.3f, sides);
            MdRingSlab(m, brim, 7f, 8f, Palette.Ashlar, Surface.Stone, lod);
            MdLoft(m, MdCircle(0f, 0f, half * 0.86f, sides), 8f, MdCircle(0f, 0f, half * 0.42f, sides), 12f, cap, Surface.Metal);

            // tapering shaft
            float podY = H * podAt, r0 = half * 0.42f, r1 = half * 0.2f;
            var low = MdCircle(0f, 0f, r0, sides);
            var high = MdCircle(0f, 0f, r1, sides);
            MdLoft(m, low, 8f, high, podY, wall, surface);

            // flying buttresses
            float legTop = H * 0.34f;
            for (int i = 0; i < legs; i++)
            {
                double a = i * Math.PI * 2.0 / legs + Math.PI / legs;
                float sx = (float)Math.Sin(a), sz = (float)Math.Cos(a);
                MdFin(m, sx, sz, half * 0.98f, 0f, r0 * 0.6f, legTop, half * 0.22f, wall, surface);
            }

            // observation pod: flared underside, glazed drum, deck and roof
            float big = half * 0.96f;
            var neck = MdCircle(0f, 0f, r1 * 1.1f, sides);
            var belly = MdCircle(0f, 0f, big, sides);
            var inner = MdCircle(0f, 0f, big * 0.92f, sides);
            MdLoft(m, neck, podY - 5f, belly, podY, wall, surface);
            MdRingSlab(m, belly, podY, podY + 1.2f, Palette.Ashlar, Surface.Stone, lod);
            MdLoft(m, inner, podY + 1.2f, belly, podY + 6.5f, glass, Surface.Lamp);
            if (lod == 0)
                for (int i = 0; i < sides; i += 2)
                {
                    var f = MdEdge(MdCircle(0f, 0f, big * 1.0f, sides), i);
                    m.Panel(f, 0f, podY + 1.2f, 0.22f, podY + 6.5f, Palette.Steel, Surface.Metal, 0.03f);
                }
            MdRingSlab(m, MdCircle(0f, 0f, half * 1.04f, sides), podY + 6.5f, podY + 7.5f, Palette.Ashlar, Surface.Stone, lod);
            var collar = MdCircle(0f, 0f, r1 * 1.5f, sides);
            MdLoft(m, belly, podY + 7.5f, collar, podY + 12.5f, cap, Surface.Metal);
            MdCap(m, collar, podY + 12.5f, cap, Surface.Metal, false);
            var core = MdCircle(0f, 0f, r1, sides);
            MdLoft(m, core, podY + 11f, core, podY + 18f, wall, surface);
            // upper lounge
            var lounge = MdCircle(0f, 0f, half * 0.52f, sides);
            MdLoft(m, core, podY + 17f, lounge, podY + 19.5f, wall, surface);
            MdLoft(m, lounge, podY + 19.5f, lounge, podY + 22.5f, glass, Surface.Lamp);
            MdLoftPoint(m, lounge, podY + 22.5f, 0f, podY + 27f, 0f, cap, Surface.Metal);

            // banded mast
            float y = podY + 25f, span = H - y;
            float[] radius = { half * 0.1f, half * 0.075f, half * 0.055f, half * 0.035f, half * 0.02f };
            for (int i = 0; i < 4; i++)
            {
                float a = y + span * i / 4f, b = y + span * (i + 1) / 4f;
                var ra = MdCircle(0f, 0f, radius[i], 6);
                var rb = MdCircle(0f, 0f, radius[i + 1], 6);
                int colour = (i & 1) == 0 ? Palette.BrickRed : Palette.Cream;
                MdLoft(m, ra, a, rb, b, colour, Surface.Metal);
                MdCap(m, rb, b, colour, Surface.Metal, false);
            }
        }

        static void MdCrownTower(MeshData m, BuildingSpec s, float w, float d, int lod, ref CityRandom random)
        {
            int points = random.Chance(0.5) ? 8 : 12;
            float twist = (float)random.Value();
            int wall = s.Wall, surface = MdSurface(wall), cap = s.RoofColor, glass = Palette.GlassDeep;
            int stone = Palette.Limestone;
            float H = (float)s.Height, bw = w - 0.6f, bd = d - 0.6f, side = Math.Min(bw, bd);

            MdPlinth(m, w, d, Palette.DarkStone);
            m.Box(0f, 0f, 0f, bw, 10f, bd, stone, Surface.Stone);
            for (int i = 0; i < 4; i++)
            {
                var f = MeshData.Wall(i, 0f, 0f, bw, bd);
                if (lod == 1) m.Panel(f, 1.5f, 0.4f, f.Length - 1.5f, 7.4f, glass, Surface.Lamp, 0.1f);
                else
                    for (int c = 0; c < 3; c++)
                    {
                        float cell = f.Length / 3f, a = c * cell + cell * 0.22f, z = (c + 1) * cell - cell * 0.22f;
                        MdArchWindow(m, f, a, 0.4f, z, 8.4f, glass, 6);
                    }
            }
            MdSlab(m, 0f, 10f, 0f, bw + 1.0f, 0.9f, bd + 1.0f, Palette.Ashlar, Surface.Stone);

            float t1 = H * 0.52f, t2 = H * 0.68f, t3 = H * 0.78f;
            float c1 = side * 0.22f;
            var ring1 = MdOct(0f, 0f, bw * 0.86f, bd * 0.86f, c1);
            var ring2 = MdOct(0f, 0f, bw * 0.72f, bd * 0.72f, c1 * 0.85f);
            var ring3 = MdOct(0f, 0f, bw * 0.6f, bd * 0.6f, c1 * 0.7f);
            MdShaft(m, ring1, 10.9f, t1, wall, glass, 1, lod);
            MdShaft(m, ring2, t1, t2, wall, glass, 1, lod);
            MdShaft(m, ring3, t2, t3, wall, glass, 1, lod);
            MdRingSlab(m, MdOct(0f, 0f, bw * 0.91f, bd * 0.91f, c1), t1 - 1.4f, t1 + 0.5f, stone, Surface.Stone, lod);
            MdRingSlab(m, MdOct(0f, 0f, bw * 0.77f, bd * 0.77f, c1 * 0.85f), t2 - 1.2f, t2 + 0.5f, stone, Surface.Stone, lod);
            MdRingSlab(m, MdOct(0f, 0f, bw * 0.68f, bd * 0.68f, c1 * 0.75f), t3 - 1.4f, t3 + 0.6f, stone, Surface.Stone, lod);
            // buttresses on the four faces rising past the setbacks
            for (int i = 0; i < 4; i++)
            {
                float x = i == 0 ? 0f : i == 2 ? 0f : i == 1 ? bw * 0.43f : -bw * 0.43f;
                float z = i == 1 || i == 3 ? 0f : i == 0 ? -bd * 0.43f : bd * 0.43f;
                var q = MdRect(x, z, i % 2 == 0 ? 2.4f : 1.4f, i % 2 == 0 ? 1.4f : 2.4f);
                MdLoft(m, q, 10.9f, q, t1 + 4f, stone, Surface.Stone);
                MdLoftPoint(m, q, t1 + 4f, x, t1 + 10f, z, cap, Surface.Metal);
            }

            // the crown: a ring of tall blades around a lantern and spire
            float cr = side * 0.33f;
            var lantern = MdCircle(0f, 0f, cr * 0.72f, lod == 0 ? points : 8);
            MdShaft(m, lantern, t3 + 0.6f, H * 0.86f, stone, glass, 1, lod);
            MdRingSlab(m, MdCircle(0f, 0f, cr * 0.84f, lod == 0 ? points : 8), H * 0.86f, H * 0.86f + 0.8f, Palette.Ashlar, Surface.Stone, lod);
            MdLoftPoint(m, MdCircle(0f, 0f, cr * 0.72f, lod == 0 ? points : 8), H * 0.86f + 0.8f, 0f, H * 0.95f, 0f, cap, Surface.Metal);
            MdSpike(m, 0f, H * 0.93f, 0f, 0.6f, H, Palette.Steel);
            for (int i = 0; i < points; i++)
            {
                double a = (i + twist * 0.001f) * Math.PI * 2.0 / points;
                float x = (float)Math.Sin(a) * cr, z = (float)Math.Cos(a) * cr;
                var q = MdCircle(x, z, points == 8 ? 1.5f : 1.1f, lod == 0 ? 4 : 3);
                float tip = H * ((i & 1) == 0 ? 0.91f : 0.87f);
                MdLoft(m, q, t3 + 0.6f, q, H * 0.82f, stone, Surface.Stone);
                MdLoftPoint(m, q, H * 0.82f, x * 1.06f, tip, z * 1.06f, cap, Surface.Metal);
            }
        }

        static void MdTwin(MeshData m, BuildingSpec s, float w, float d, int lod, ref CityRandom random)
        {
            bool spires = random.Chance(0.5);
            float bridgeAt = 0.55f + (float)random.Value() * 0.1f;
            int wall = s.Wall, surface = MdSurface(wall), cap = s.RoofColor, glass = Palette.GlassDeep;
            int stone = Palette.Limestone;
            float H = (float)s.Height, bw = w - 0.6f, bd = d - 0.6f;
            float tw = bw * 0.36f, offset = bw * 0.5f - tw * 0.5f - 0.4f;

            MdPlinth(m, w, d, Palette.DarkStone);
            // gatehouse podium: two wings and a lintel leaving an open gateway between the towers
            float gate = bw - tw * 2f - 0.8f, podium = 14f;
            for (int i = -1; i <= 1; i += 2)
            {
                m.Box(i * (gate * 0.5f + (bw - gate) * 0.25f), 0f, 0f, (bw - gate) * 0.5f, podium, bd, stone, Surface.Stone);
                var f = MeshData.Wall(0, i * (gate * 0.5f + (bw - gate) * 0.25f), 0f, (bw - gate) * 0.5f, bd);
                var k = MeshData.Wall(2, i * (gate * 0.5f + (bw - gate) * 0.25f), 0f, (bw - gate) * 0.5f, bd);
                if (lod == 1)
                {
                    m.Panel(f, 0.8f, 0.4f, f.Length - 0.8f, podium - 4f, glass, Surface.Lamp, 0.1f);
                    m.Panel(k, 0.8f, 0.4f, k.Length - 0.8f, podium - 4f, glass, Surface.Lamp, 0.1f);
                }
                else
                    for (int c = 0; c < 3; c++)
                    {
                        float cell = f.Length / 3f;
                        MdArchWindow(m, f, c * cell + cell * 0.2f, 0.4f, (c + 1) * cell - cell * 0.2f, podium - 3f, glass, 5);
                        MdArchWindow(m, k, c * cell + cell * 0.2f, 0.4f, (c + 1) * cell - cell * 0.2f, podium - 3f, glass, 5);
                    }
            }
            MdSlab(m, 0f, podium - 3.5f, 0f, gate + 0.2f, 3.5f, bd - 0.8f, stone, Surface.Stone);
            MdSlab(m, 0f, podium, 0f, bw + 0.8f, 0.9f, bd + 0.8f, Palette.Ashlar, Surface.Stone);

            float shaftTop = H - 24f;
            for (int i = -1; i <= 1; i += 2)
            {
                float x = i * offset;
                var ring = MdOct(x, 0f, tw, bd * 0.86f, tw * 0.2f);
                MdShaft(m, ring, podium + 0.9f, shaftTop, wall, glass, 0, lod);
                MdRingSlab(m, MdOct(x, 0f, tw + 0.8f, bd * 0.86f + 0.8f, tw * 0.2f), shaftTop - 1f, shaftTop + 0.6f, stone, Surface.Stone, lod);
                // outer masonry fin running the full height
                var fin = MdRect(x + i * (tw * 0.5f - 0.3f), 0f, 1.2f, bd * 0.34f);
                MdLoft(m, fin, podium, fin, shaftTop + 6f, stone, Surface.Stone);
                MdLoftPoint(m, fin, shaftTop + 6f, x + i * (tw * 0.5f - 0.3f), shaftTop + 11f, 0f, cap, Surface.Metal);
                var mid = MdOct(x, 0f, tw * 0.76f, bd * 0.66f, tw * 0.16f);
                MdShaft(m, mid, shaftTop + 0.6f, shaftTop + 7f, wall, glass, 1, lod);
                MdRingSlab(m, MdOct(x, 0f, tw * 0.84f, bd * 0.72f, tw * 0.17f), shaftTop + 7f, shaftTop + 7.8f, stone, Surface.Stone, lod);
                var small = MdOct(x, 0f, tw * 0.5f, bd * 0.44f, tw * 0.11f);
                MdShaft(m, small, shaftTop + 7.8f, shaftTop + 12f, wall, glass, 1, lod);
                if (spires)
                {
                    MdLoftPoint(m, MdOct(x, 0f, tw * 0.58f, bd * 0.5f, tw * 0.12f), shaftTop + 12f, x, H - 4f, 0f, cap, Surface.Metal);
                    MdSpike(m, x, H - 7f, 0f, 0.4f, H, Palette.Steel);
                }
                else
                {
                    MdDome(m, x, shaftTop + 12f, 0f, Math.Min(tw * 0.25f, bd * 0.22f), 6f, lod == 0 ? 8 : 6, lod == 0 ? 3 : 2, cap);
                    MdSpike(m, x, shaftTop + 17.6f, 0f, 0.4f, H, Palette.Steel);
                }
            }

            // double-deck skybridge with a shallow arched strut
            float by = podium + (shaftTop - podium) * bridgeAt;
            float span = offset * 2f - tw + 0.6f, depth = Math.Min(5f, bd * 0.3f);
            MdSlab(m, 0f, by, 0f, span, 5.4f, depth, stone, Surface.Stone);
            for (int side = 0; side < 3; side += 2)
            {
                var f = MeshData.Wall(side, 0f, 0f, span, depth);
                m.Panel(f, 0.3f, by + 0.7f, span - 0.3f, by + 2.4f, glass, Surface.Lamp, 0.06f);
                m.Panel(f, 0.3f, by + 3.1f, span - 0.3f, by + 4.8f, glass, Surface.Lamp, 0.06f);
            }
            for (int i = -1; i <= 1; i += 2)
            {
                var foot = new P3(i * span * 0.5f, by - 9f, 0f);
                var head = new P3(i * 0.4f, by, 0f);
                MdBrace(m, foot, head, 0.9f, 1.4f, Palette.Steel);
            }
        }

        // ================================================================ helpers

        static int MdClamp(int v, int min, int max) => v < min ? min : v > max ? max : v;
        static float MdClamp(float v, float min, float max) => v < min ? min : v > max ? max : v;

        static bool MdIsGlass(int color) => color == Palette.GlassSky || color == Palette.GlassDeep;

        static bool MdIsDark(int color) =>
            color == Palette.BrickRed || color == Palette.BrickBrown || color == Palette.DarkStone || color == Palette.SlateRoof
            || color == Palette.Charcoal || color == Palette.DarkTimber || color == Palette.Terracotta || color == Palette.DustyBlue;

        static int MdGlassFor(int wall) => MdIsDark(wall) ? Palette.GlassSky : Palette.GlassDeep;

        static int MdSurface(int color)
        {
            if (color == Palette.BrickRed || color == Palette.BrickBrown) return Surface.Brick;
            if (color == Palette.Limestone || color == Palette.Ashlar || color == Palette.TowerStone || color == Palette.DarkStone) return Surface.Stone;
            return Surface.PaintArch;
        }

        /// <summary>The spec's roof colour, but never patina next to a yellow wall.</summary>
        static int MdRoofColor(BuildingSpec s) =>
            s.RoofColor == Palette.CopperPatina && (s.Wall == Palette.Butter || s.Wall == Palette.Ochre) ? Palette.SlateRoof : s.RoofColor;

        static void MdPlinth(MeshData m, float w, float d, int color) =>
            m.Box(0f, -Plinth, 0f, w, Plinth + 0.3f, d, color, Surface.Stone);

        /// <summary>A box that also has an underside, for anything that overhangs what is below it.</summary>
        static void MdSlab(MeshData m, float cx, float y0, float cz, float w, float h, float d, int color, int surface, int lod = 0)
        {
            m.Box(cx, y0, cz, w, h, d, color, surface);
            if (lod == 1) return;
            float x0 = cx - w * 0.5f, x1 = cx + w * 0.5f, z0 = cz - d * 0.5f, z1 = cz + d * 0.5f;
            m.Quad(new P3(x0, y0, z0), new P3(x1, y0, z0), new P3(x1, y0, z1), new P3(x0, y0, z1), color, surface);
        }

        /// <summary>A low wall around a flat roof, with a darker deck inside.</summary>
        static void MdParapet(MeshData m, float cx, float y, float cz, float w, float d, float h, int color, int lod = 0)
        {
            if (lod == 1) { m.Box(cx, y, cz, w, h * 0.7f, d, color, Surface.PaintArch); return; }
            float t = 0.3f;
            m.Box(cx, y, cz - d * 0.5f + t * 0.5f, w, h, t, color, Surface.PaintArch);
            m.Box(cx, y, cz + d * 0.5f - t * 0.5f, w, h, t, color, Surface.PaintArch);
            m.Box(cx - w * 0.5f + t * 0.5f, y, cz, t, h, d - t * 2f, color, Surface.PaintArch);
            m.Box(cx + w * 0.5f - t * 0.5f, y, cz, t, h, d - t * 2f, color, Surface.PaintArch);
        }

        /// <summary>Glass with a pale surround.</summary>
        static void MdWindow(MeshData m, in Face f, float u0, float v0, float u1, float v1, int glass, int frame)
        {
            m.Panel(f, u0 - 0.14f, v0 - 0.18f, u1 + 0.14f, v1 + 0.14f, frame, Surface.PaintArch, 0.04f);
            m.Panel(f, u0, v0, u1, v1, glass, Surface.Lamp, 0.08f);
        }

        /// <summary>A window grid that widens its bays rather than exceed <paramref name="maxQuads"/>.</summary>
        static void MdGrid(MeshData m, in Face f, float v0, int floors, float fh, float bayWidth, float fill, float heightShare,
                           int glass, int maxQuads, float margin)
        {
            float usable = f.Length - 2f * margin;
            if (usable < 0.8f || floors <= 0) return;
            int bays = MdClamp((int)(usable / bayWidth), 1, Math.Max(1, maxQuads / floors));
            float bay = usable / bays, ww = Math.Min(bay * fill, 3.2f), wh = fh * heightShare;
            for (int k = 0; k < floors; k++)
            {
                float y = v0 + k * fh + (fh - wh) * 0.55f;
                for (int i = 0; i < bays; i++)
                {
                    float u = margin + i * bay + (bay - ww) * 0.5f;
                    m.Panel(f, u, y, u + ww, y + wh, glass, Surface.Lamp, 0.06f);
                }
            }
        }

        /// <summary>Window strips, one per floor, optionally cut into <paramref name="pieces"/>.</summary>
        static void MdRibbons(MeshData m, in Face f, float v0, int floors, float fh, float sill, float share, int glass,
                              float margin, int pieces, float gap)
        {
            float piece = (f.Length - 2f * margin) / pieces;
            for (int k = 0; k < floors; k++)
            {
                float y = v0 + k * fh + fh * sill;
                for (int i = 0; i < pieces; i++)
                    m.Panel(f, margin + i * piece + gap * 0.5f, y, margin + (i + 1) * piece - gap * 0.5f, y + fh * share, glass, Surface.Lamp, 0.06f);
            }
        }

        /// <summary>A sloping canvas over a shopfront, with a valance.</summary>
        static void MdAwning(MeshData m, in Face f, float u0, float u1, float v, float drop, float depth, int color)
        {
            P3 a = f.At(u0, v + drop, 0.05f), b = f.At(u1, v + drop, 0.05f), c = f.At(u1, v, depth), e = f.At(u0, v, depth);
            m.Quad(e, a, b, c, color, Surface.Fabric);
            m.Quad(e, c, b, a, color, Surface.Fabric);
            m.Quad(f.At(u0, v - 0.28f, depth), e, c, f.At(u1, v - 0.28f, depth), color, Surface.Fabric);
        }

        /// <summary>A small gabled dormer whose front face stands at z.</summary>
        static void MdDormer(MeshData m, float x, float y, float z, float w, float h, float depth, int frame, int roof, int lod)
        {
            float cz = z + depth * 0.5f;
            m.Box(x, y, cz, w, h, depth, frame, Surface.PaintArch, false);
            m.Gable(x, y + h, cz, w + 0.25f, depth, h * 0.45f, false, roof, frame);
            if (lod == 0)
                m.Panel(MeshData.Wall(0, x, cz, w, depth), w * 0.18f, y + h * 0.18f, w * 0.82f, y + h * 0.9f, Palette.GlassDeep, Surface.Lamp, 0.05f);
        }

        /// <summary>A rectangle of glass with a half-round head; <paramref name="segments"/> facets in the arc.</summary>
        static void MdArchWindow(MeshData m, in Face f, float u0, float v0, float u1, float v1, int glass, int segments)
        {
            float r = Math.Min((u1 - u0) * 0.5f, (v1 - v0) * 0.6f), cu = (u0 + u1) * 0.5f, spring = v1 - r, half = (u1 - u0) * 0.5f;
            m.Panel(f, u0, v0, u1, spring, glass, Surface.Lamp, 0.07f);
            P3 centre = f.At(cu, spring, 0.07f);
            for (int i = 0; i < segments; i++)
            {
                double a = Math.PI - i * Math.PI / segments, b = Math.PI - (i + 1) * Math.PI / segments;
                m.Tri(centre, f.At(cu + half * (float)Math.Cos(a), spring + r * (float)Math.Sin(a), 0.07f),
                    f.At(cu + half * (float)Math.Cos(b), spring + r * (float)Math.Sin(b), 0.07f), glass, Surface.Lamp);
            }
        }

        /// <summary>A round panel on a wall (clock face).</summary>
        static void MdDisc(MeshData m, in Face f, float u, float v, float r, int color, int surface, float proud, int sides)
        {
            P3 centre = f.At(u, v, proud);
            for (int i = 0; i < sides; i++)
            {
                double a = -i * Math.PI * 2.0 / sides, b = -(i + 1) * Math.PI * 2.0 / sides;
                m.Tri(centre, f.At(u + r * (float)Math.Cos(a), v + r * (float)Math.Sin(a), proud),
                    f.At(u + r * (float)Math.Cos(b), v + r * (float)Math.Sin(b), proud), color, surface);
            }
        }

        // ------------------------------------------------------------ rings: plan outlines, clockwise seen from above

        static P2[] MdRect(float cx, float cz, float w, float d)
        {
            float hw = w * 0.5f, hd = d * 0.5f;
            return new[] { new P2(cx - hw, cz + hd), new P2(cx + hw, cz + hd), new P2(cx + hw, cz - hd), new P2(cx - hw, cz - hd) };
        }

        static P2[] MdOct(float cx, float cz, float w, float d, float chamfer)
        {
            float hw = w * 0.5f, hd = d * 0.5f, c = Math.Min(chamfer, Math.Min(hw, hd) * 0.8f);
            return new[]
            {
                new P2(cx - hw + c, cz + hd), new P2(cx + hw - c, cz + hd), new P2(cx + hw, cz + hd - c), new P2(cx + hw, cz - hd + c),
                new P2(cx + hw - c, cz - hd), new P2(cx - hw + c, cz - hd), new P2(cx - hw, cz - hd + c), new P2(cx - hw, cz + hd - c)
            };
        }

        static P2[] MdCircle(float cx, float cz, float radius, int sides)
        {
            var ring = new P2[sides];
            for (int i = 0; i < sides; i++)
            {
                double a = (i - 0.5) * Math.PI * 2.0 / sides;
                ring[i] = new P2(cx + Math.Sin(a) * radius, cz + Math.Cos(a) * radius);
            }
            return ring;
        }

        /// <summary>A canted bay standing <paramref name="depth"/> in front of the plane z (its back sits just inside it).</summary>
        static P2[] MdBayRing(float x, float z, float w, float depth) => new[]
        {
            new P2(x - w * 0.5f, z + 0.1f), new P2(x + w * 0.5f, z + 0.1f), new P2(x + w * 0.3f, z - depth), new P2(x - w * 0.3f, z - depth)
        };

        static P2[] MdScaleRing(P2[] ring, float cx, float cz, float k)
        {
            var result = new P2[ring.Length];
            for (int i = 0; i < ring.Length; i++) result[i] = new P2(cx + (ring[i].X - cx) * k, cz + (ring[i].Z - cz) * k);
            return result;
        }

        static P3 MdAt(P2 p, float y) => new P3((float)p.X, y, (float)p.Z);

        static void MdLoft(MeshData m, P2[] a, float y0, P2[] b, float y1, int color, int surface)
        {
            for (int i = 0; i < a.Length; i++)
            {
                int j = (i + 1) % a.Length;
                m.Quad(MdAt(a[j], y0), MdAt(b[j], y1), MdAt(b[i], y1), MdAt(a[i], y0), color, surface);
            }
        }

        static void MdLoftPoint(MeshData m, P2[] ring, float y, float x, float tip, float z, int color, int surface)
        {
            var apex = new P3(x, tip, z);
            for (int i = 0; i < ring.Length; i++)
            {
                int j = (i + 1) % ring.Length;
                m.Tri(MdAt(ring[j], y), apex, MdAt(ring[i], y), color, surface);
            }
        }

        /// <summary>Closes a convex ring, facing up, or down for an underside.</summary>
        static void MdCap(MeshData m, P2[] ring, float y, int color, int surface, bool down)
        {
            for (int i = 1; i + 1 < ring.Length; i++)
            {
                if (down) m.Tri(MdAt(ring[0], y), MdAt(ring[i + 1], y), MdAt(ring[i], y), color, surface);
                else m.Tri(MdAt(ring[0], y), MdAt(ring[i], y), MdAt(ring[i + 1], y), color, surface);
            }
        }

        static void MdRingSlab(MeshData m, P2[] ring, float y0, float y1, int color, int surface, int lod = 0)
        {
            MdLoft(m, ring, y0, ring, y1, color, surface);
            MdCap(m, ring, y1, color, surface, false);
            if (lod == 0) MdCap(m, ring, y0, color, surface, true);
        }

        /// <summary>The wall on edge i of a ring, as a facade.</summary>
        static Face MdEdge(P2[] ring, int i)
        {
            P2 a = ring[(i + 1) % ring.Length], b = ring[i], along = b - a;
            float length = (float)along.Length;
            var u = along.Normalized;
            return new Face(MdAt(a, 0f), new P3((float)u.X, 0f, (float)u.Z), new P3((float)u.Z, 0f, (float)-u.X), length);
        }

        /// <summary>A panel on every edge of a ring (or only the last <paramref name="edges"/>), inset by a share of its length.</summary>
        static void MdRingPanels(MeshData m, P2[] ring, float v0, float v1, float inset, int color, int surface, float proud, int edges = 0)
        {
            if (v1 - v0 < 0.3f) return;
            // A bay ring's first edge is buried in the wall, so bays pass the number of visible edges.
            int first = edges > 0 ? ring.Length - edges : 0;
            for (int i = first; i < ring.Length; i++)
            {
                var f = MdEdge(ring, i);
                if (f.Length < 0.7f) continue;
                m.Panel(f, f.Length * inset * 0.5f, v0, f.Length * (1f - inset * 0.5f), v1, color, surface, proud);
            }
        }

        static void MdDome(MeshData m, float x, float y, float z, float radius, float height, int sides, int rings, int color)
        {
            var below = MdCircle(x, z, radius, sides);
            float y0 = y;
            for (int i = 1; i <= rings; i++)
            {
                double a = i * Math.PI * 0.5 / rings;
                float y1 = y + (float)(height * Math.Sin(a));
                if (i == rings) { MdLoftPoint(m, below, y0, x, y1, z, color, Surface.Metal); break; }
                var above = MdCircle(x, z, (float)(radius * Math.Cos(a)), sides);
                MdLoft(m, below, y0, above, y1, color, Surface.Metal);
                below = above; y0 = y1;
            }
        }

        /// <summary>A thin four-sided mast from y to a point at <paramref name="tip"/>.</summary>
        static void MdSpike(MeshData m, float x, float y, float z, float radius, float tip, int color)
        {
            if (tip - y < 0.2f) return;
            MdLoftPoint(m, MdCircle(x, z, radius, 4), y, x, tip, z, color, Surface.Metal);
        }

        /// <summary>A sloping top over a w x d shaft: high on the left when <paramref name="highRight"/> is false.</summary>
        static void MdWedge(MeshData m, float cx, float y, float cz, float w, float d, float rise, bool highRight, int wall, int roof)
        {
            float x0 = cx - w * 0.5f, x1 = cx + w * 0.5f, z0 = cz - d * 0.5f, z1 = cz + d * 0.5f;
            float l = highRight ? y + 0.6f : y + rise, r = highRight ? y + rise : y + 0.6f;
            P3 a = new P3(x0, y, z0), b = new P3(x1, y, z0), c = new P3(x1, y, z1), e = new P3(x0, y, z1);
            P3 ta = new P3(x0, l, z0), tb = new P3(x1, r, z0), tc = new P3(x1, r, z1), te = new P3(x0, l, z1);
            int surface = MdSurface(wall);
            m.Quad(a, ta, tb, b, wall, surface);
            m.Quad(c, tc, te, e, wall, surface);
            m.Quad(e, te, ta, a, wall, surface);
            m.Quad(b, tb, tc, c, wall, surface);
            m.Quad(ta, te, tc, tb, roof, Surface.Metal);
        }

        /// <summary>A buttress blade: a sloped fin in the vertical plane through the centre, facing the direction (sx, sz).</summary>
        static void MdFin(MeshData m, float sx, float sz, float outer, float y0, float inner, float y1, float thickness, int color, int surface)
        {
            float tx = sz * thickness * 0.5f, tz = -sx * thickness * 0.5f;
            P3 foot = new P3(sx * outer, y0, sz * outer), head = new P3(sx * inner, y1, sz * inner);
            P3 root = new P3(sx * inner * 0.3f, y0, sz * inner * 0.3f), neck = new P3(sx * inner * 0.3f, y1, sz * inner * 0.3f);
            var side = new P3(tx, 0f, tz);
            MdFacing(m, foot + side, head + side, head - side, foot - side, new P3(sx, 0.3f, sz), color, surface);
            MdFacing(m, head + side, neck + side, neck - side, head - side, new P3(0f, 1f, 0f), color, surface);
            MdFacing(m, foot + side, root + side, neck + side, head + side, side, color, surface);
            MdFacing(m, foot - side, root - side, neck - side, head - side, side * -1f, color, surface);
        }

        /// <summary>A sloping square strut in the x-y plane.</summary>
        static void MdBrace(MeshData m, P3 foot, P3 head, float thickness, float depth, int color)
        {
            var dir = (head - foot).Normalized;
            var up = new P3(-dir.Y, dir.X, 0f) * (thickness * 0.5f);
            var z = new P3(0f, 0f, depth * 0.5f);
            MdFacing(m, foot + up - z, head + up - z, head + up + z, foot + up + z, up, color, Surface.Metal);
            MdFacing(m, foot - up - z, head - up - z, head - up + z, foot - up + z, up * -1f, color, Surface.Metal);
            MdFacing(m, foot - up - z, head - up - z, head + up - z, foot + up - z, new P3(0f, 0f, -1f), color, Surface.Metal);
            MdFacing(m, foot - up + z, head - up + z, head + up + z, foot + up + z, new P3(0f, 0f, 1f), color, Surface.Metal);
        }

        /// <summary>A quad wound so that it faces towards <paramref name="towards"/>.</summary>
        static void MdFacing(MeshData m, P3 a, P3 b, P3 c, P3 d, P3 towards, int color, int surface)
        {
            if (P3.Dot(P3.Cross(c - a, d - b), towards) >= 0f) m.Quad(a, b, c, d, color, surface);
            else m.Quad(a, d, c, b, color, surface);
        }
    }
}
