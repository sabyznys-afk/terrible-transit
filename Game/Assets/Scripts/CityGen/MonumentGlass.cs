using System;

namespace TerribleTransit.CityGen
{
    /// <summary>The palm house in the botanical garden and the city stadium.</summary>
    public static partial class Arch
    {
        // ================================================================ palm house

        static void MoConservatory(MeshData m, BuildingSpec s, float w, float d, float h, bool near)
        {
            int stone = s.Wall, rib = Palette.Cream, copper = s.RoofColor, glass = MoSkyGlass;
            float hw = w * 0.5f, hd = d * 0.5f, fy = MoMin(1.2f, h * 0.06f);
            float R = MoMin(d * 0.36f, w * 0.2f), cz = MoMin(0.8f, d * 0.03f);
            float rz = MoMin(d * 0.3f, R * 0.84f), spring = h * 0.2f, rise = h * 0.28f;
            float x1 = hw - 0.8f, ax = MoMin(6.5f, (x1 - R) * 0.42f), x0 = R * 0.9f, xa = x1 - ax;

            MoDrum(m, 0f, cz, -0.3f, fy, R + 0.7f, 16, stone, Surface.Stone);
            int seg = near ? 12 : 6;
            for (int side = -1; side <= 1; side += 2)
            {
                float a = side < 0 ? -xa : x0, b = side < 0 ? -x0 : xa;
                MoBox(m, a, -0.3f, -rz - 0.35f, b, fy, rz + 0.35f, stone);

                // the barrel vault of the wing, its glass walls and its ridge lantern
                var vz = new float[seg + 1]; var vy = new float[seg + 1];
                for (int i = 0; i <= seg; i++)
                {
                    double t = Math.PI * i / seg;
                    vz[i] = i == seg ? rz : (float)(-rz * Math.Cos(t));
                    vy[i] = i == 0 || i == seg ? spring : spring + rise * (float)Math.Sin(t);
                }
                for (int i = 0; i < seg; i++)
                    m.Quad(new P3(a, vy[i], vz[i]), new P3(a, vy[i + 1], vz[i + 1]), new P3(b, vy[i + 1], vz[i + 1]), new P3(b, vy[i], vz[i]), glass, Surface.Lamp);
                var front = MoFront(a, -rz, b - a);
                var back = MoBack(b, rz, b - a);
                int bays = MoCount(b - a, near ? 2.3f : 6f, 2, 10);
                foreach (var f in new[] { front, back })
                {
                    m.Panel(f, 0f, fy, f.Length, spring, glass, Surface.Lamp, 0f);
                    m.Ledge(f, 0f, spring - 0.2f, f.Length, spring + 0.15f, 0.3f, rib, Surface.Metal);
                    if (!near) continue;
                    m.Ledge(f, 0f, fy, f.Length, fy + 0.55f, 0.2f, stone, Surface.Stone);
                    for (int i = 0; i <= bays; i++)
                    {
                        float u = MoClamp(f.Length * i / bays, 0.14f, f.Length - 0.14f);
                        m.Ledge(f, u - 0.14f, fy, u + 0.14f, spring, 0.24f, rib, Surface.Metal);
                        if (i == bays) continue;
                        var o = new MoHole(f.Length * (i + 0.5f) / bays, f.Length / bays * 0.36f, fy + 0.6f, spring - 0.95f, MoMin(0.7f, f.Length / bays * 0.36f));
                        MoArchivolt(m, f, o, 0.11f, 0.08f, rib, 6);
                        MoStroke(m, f, o.U, fy + 0.6f, o.U, spring - 0.35f, 0.07f, rib, 0.06f, Surface.Metal);
                    }
                }
                if (near)
                {
                    // arched ribs over the vault and purlins along it
                    for (int k = 0; k <= bays; k++)
                    {
                        float x = MoClamp(a + (b - a) * k / bays, a + 0.1f, b - 0.1f);
                        for (int i = 0; i < seg; i++)
                        {
                            float z0 = vz[i] * 1.012f, z1 = vz[i + 1] * 1.012f, y0 = vy[i] + 0.09f, y1 = vy[i + 1] + 0.09f;
                            m.Quad(new P3(x - 0.09f, y0, z0), new P3(x - 0.09f, y1, z1), new P3(x + 0.09f, y1, z1), new P3(x + 0.09f, y0, z0), rib, Surface.Metal);
                        }
                    }
                    foreach (int i in new[] { seg / 6, seg / 3, seg - seg / 3, seg - seg / 6 })
                    {
                        float z = vz[i] * 1.015f, y = vy[i] + 0.1f, dz = vz[i] < 0f ? 0.14f : -0.14f;
                        float za = MoMin(z, z + dz), zb = MoMax(z, z + dz), ya = vz[i] < 0f ? y : y + 0.08f, yb = vz[i] < 0f ? y + 0.08f : y;
                        m.Quad(new P3(a, ya, za), new P3(a, yb, zb), new P3(b, yb, zb), new P3(b, ya, za), rib, Surface.Metal);
                    }
                }
                float ly = spring + rise - 0.35f, lw = rz * 0.22f, l0 = a + 1.2f, l1 = b - 0.4f;
                if (l1 - l0 > 1.5f)
                {
                    MoBox(m, l0, ly, -lw, l1, ly + h * 0.065f, lw, glass, Surface.Lamp, false);
                    MoCornice(m, l0, -lw, l1, lw, ly + h * 0.065f, 0.18f, 0.2f, rib);
                    m.Gable((l0 + l1) * 0.5f, ly + h * 0.065f + 0.18f, 0f, l1 - l0 + 0.3f, lw * 2f + 0.4f, h * 0.045f, true, copper, rib);
                    if (near)
                        for (float x = l0 + 0.3f; x < l1; x += 1.6f)
                            for (int k = -1; k <= 1; k += 2)
                                MoBox(m, x - 0.06f, ly, k * lw - 0.06f, x + 0.06f, ly + h * 0.065f, k * lw + 0.06f, rib, Surface.Metal, false);
                }

                // the rounded end: a glass half drum under a half dome
                int n = near ? 10 : 5, rings = near ? 4 : 2;
                P3 Around(int i, float scale, float y)
                {
                    double t = Math.PI * i / n;
                    return new P3(side * (xa + (float)Math.Sin(t) * ax * scale), y, -(float)Math.Cos(t) * rz * scale * side);
                }
                for (int i = 0; i < n; i++)
                {
                    int j = i + 1;
                    m.Quad(Around(i, 1f, fy), Around(i, 1f, spring), Around(j, 1f, spring), Around(j, 1f, fy), glass, Surface.Lamp);
                    m.Quad(Around(i, 1.06f, -0.3f), Around(i, 1.06f, fy), Around(j, 1.06f, fy), Around(j, 1.06f, -0.3f), stone, Surface.Stone);
                    m.Quad(Around(i, 1.06f, fy), Around(i, 0.94f, fy), Around(j, 0.94f, fy), Around(j, 1.06f, fy), stone, Surface.Stone);
                    for (int k = 0; k < rings; k++)
                    {
                        double t0 = Math.PI * 0.5 * k / rings, t1 = Math.PI * 0.5 * (k + 1) / rings;
                        float s0 = (float)Math.Cos(t0), s1 = (float)Math.Cos(t1);
                        float y0 = spring + rise * (float)Math.Sin(t0), y1 = spring + rise * (float)Math.Sin(t1);
                        if (k == rings - 1) m.Tri(Around(j, s0, y0), Around(i, s0, y0), new P3(side * xa, spring + rise, 0f), glass, Surface.Lamp);
                        else m.Quad(Around(i, s0, y0), Around(i, s1, y1), Around(j, s1, y1), Around(j, s0, y0), glass, Surface.Lamp);
                        if (!near) continue;
                        P3 p = Around(i, s0 * 1.012f, y0 + 0.08f), q = Around(i, s1 * 1.012f, y1 + 0.08f);
                        var out_ = new P3(p.X - side * xa, 0f, p.Z).Normalized;
                        var across = new P3(out_.Z, 0f, -out_.X) * 0.09f;
                        m.Quad(p - across, p + across, q + across, q - across, rib, Surface.Metal);
                    }
                    P3 lo = Around(i, 1.02f, spring - 0.12f), hi = Around(j, 1.02f, spring - 0.12f);
                    var up = new P3(0f, 0.3f, 0f);
                    m.Quad(lo, lo + up, hi + up, hi, rib, Surface.Metal);
                    if (near)
                    {
                        P3 foot = Around(i, 1.03f, fy);
                        m.Prism(foot.X, fy, foot.Z, 0.13f, 0.13f, spring - fy, 4, rib, Surface.Metal, false);
                    }
                }
                MoFinial(m, side * xa, spring + rise - 0.15f, 0f, spring + rise + 1.7f, Palette.Bronze);
            }

            // the palm dome: a tall glass drum, a ribbed glass dome and a lantern above it
            float wallTop = h * 0.45f, dr = R - 0.35f;
            int sides = near ? 16 : 8;
            MoDrum(m, 0f, cz, fy, fy + 0.6f, R + 0.15f, sides, stone, Surface.Stone);
            var ring = MoRing(0f, cz, R, R, sides);
            MoLoft(m, ring, fy + 0.6f, ring, wallTop, glass, Surface.Lamp);
            MoDrum(m, 0f, cz, wallTop, wallTop + 0.6f, R + 0.4f, sides, stone, Surface.Stone);
            for (int i = 0; i < sides; i++)
            {
                m.Prism(ring[i].X, fy, ring[i].Z, 0.34f, 0.28f, wallTop - fy, near ? 6 : 4, rib, Surface.Metal, false);
                if (!near) continue;
                MoSpike(m, ring[i].X, wallTop + 0.6f, ring[i].Z, 0.34f, 1.6f, copper);
                var f = MoRingFace(ring, i);
                float len = f.Length;
                MoArchivolt(m, f, new MoHole(len * 0.5f, len * 0.36f, fy + 0.6f, wallTop - 1.4f, MoMin(0.9f, len * 0.36f)), 0.13f, 0.09f, rib, 6);
                MoStroke(m, f, 0f, wallTop * 0.55f, len, wallTop * 0.55f, 0.14f, rib, 0.07f, Surface.Metal);
                MoStroke(m, f, len * 0.5f, fy + 0.6f, len * 0.5f, wallTop - 0.55f, 0.08f, rib, 0.06f, Surface.Metal);
            }
            float domeBase = wallTop + 0.6f, domeTop = h * 0.79f;
            MoDome(m, 0f, cz, domeBase, domeTop, dr, sides, near ? 6 : 3, glass, Surface.Lamp);
            MoRibs(m, 0f, cz, domeBase, domeTop, dr, sides / 2, near ? 6 : 3, 0.3f, rib);
            if (near)
                foreach (float t in new[] { 0.35f, 0.62f, 0.85f })
                {
                    float r = (float)Math.Cos(Math.Asin(t)) * dr, y = domeBase + (domeTop - domeBase) * t;
                    MoLoft(m, MoRing(0f, cz, r + 0.2f, r + 0.2f, sides), y, MoRing(0f, cz, r, r, sides), y + 0.22f, rib, Surface.Metal);
                }
            float lr = R * 0.27f, lt = h * 0.87f;
            var lantern = MoRing(0f, cz, lr, lr, 8);
            MoDrum(m, 0f, cz, domeTop - 0.6f, domeTop, lr + 0.35f, 8, rib, Surface.Metal);
            MoLoft(m, lantern, domeTop, lantern, lt, glass, Surface.Lamp);
            if (near) for (int i = 0; i < 8; i++) m.Prism(lantern[i].X, domeTop, lantern[i].Z, 0.14f, 0.14f, lt - domeTop, 4, rib, Surface.Metal, false);
            MoDrum(m, 0f, cz, lt, lt + 0.3f, lr + 0.3f, 8, rib, Surface.Metal);
            MoDome(m, 0f, cz, lt + 0.3f, h * 0.94f, lr + 0.1f, 8, near ? 3 : 2, copper);
            MoFinial(m, 0f, h * 0.93f, cz, h - 0.05f, Palette.Bronze);

            // the entrance: a stone frontispiece with a deep arch, steps and palms in tubs
            float pz = -hd + MoMin(2.4f, d * 0.1f), ph = MoMin(4.8f, R * 0.5f), pt = h * 0.42f, pb = cz - R * 0.9f;
            if (near) MoStairs(m, 0f, -hd - 0.4f, ph * 2f + 1f, 6, fy / 6f, 0.3f, stone);
            MoBox(m, -ph - 0.5f, -0.3f, -hd + (near ? 1.4f : 0.4f), ph + 0.5f, fy, pb, stone);
            MoBox(m, -ph, fy, pz + 1.8f, ph, pt, pb, stone);
            var porch = MoFront(-ph, pz, ph * 2f);
            var portal = new[] { new MoHole(ph, ph * 0.6f, fy, MoMin(pt - ph * 0.6f - 0.9f, h * 0.24f), ph * 0.6f) };
            if (near)
            {
                MoFacade(m, porch, fy, pt, 1.8f, stone, Surface.Stone, rib, glass, Surface.Lamp, portal, 12);
                var door = MoFront(-ph * 0.6f, pz + 1.8f, ph * 1.2f);
                MoStroke(m, door, ph * 0.6f, fy, ph * 0.6f, portal[0].Spring + ph * 0.55f, 0.18f, copper, 0.08f, Surface.Metal);
                MoStroke(m, door, 0f, portal[0].Spring, ph * 1.2f, portal[0].Spring, 0.24f, copper, 0.09f, Surface.Metal);
                for (int k = -1; k <= 1; k += 2) MoStroke(m, door, ph * 0.6f + k * ph * 0.3f, fy, ph * 0.6f + k * ph * 0.3f, portal[0].Spring, 0.1f, copper, 0.08f, Surface.Metal);
                for (int k = -1; k <= 1; k += 2)
                {
                    float u = ph + k * (ph - 0.6f);
                    m.Ledge(porch, u - 0.4f, fy, u + 0.4f, pt - 0.4f, 0.35f, stone, Surface.Stone);
                    MoFigure(m, k * (ph - 0.6f), pt + 0.4f, pz + 0.3f, 2f, Palette.CopperPatina);
                    // a palm in a tub
                    float x = k * (ph + 2.2f), z = -hd + 1.6f;
                    MoBox(m, x - 0.7f, -0.3f, z - 0.7f, x + 0.7f, 1.1f, z + 0.7f, Palette.Terracotta);
                    m.Prism(x, 1.1f, z, 0.17f, 0.12f, 2.4f, 6, Palette.Bark, Surface.Wood, false);
                    for (int j = 0; j < 6; j++)
                    {
                        double a = j * Math.PI / 3.0;
                        var o = new P3((float)Math.Sin(a), 0f, (float)Math.Cos(a));
                        var across = new P3(o.Z, 0f, -o.X) * 0.28f;
                        P3 p = new P3(x, 3.45f, z), tip = p + o * 1.3f + new P3(0f, -0.35f, 0f), mid = p + o * 0.7f + new P3(0f, 0.3f, 0f);
                        P3 left = mid - across, right = mid + across;
                        m.Tri(p, left, right, Palette.CanopyBright, Surface.Vegetation); m.Tri(left, tip, right, Palette.CanopyBright, Surface.Vegetation);
                        m.Tri(p, right, left, Palette.CanopyBright, Surface.Vegetation); m.Tri(left, right, tip, Palette.CanopyBright, Surface.Vegetation);
                    }
                }
            }
            else
            {
                MoBox(m, -ph, fy, pz, ph, pt, pz + 1.8f, stone);
                MoFill(m, porch, portal[0], -0.08f, glass, Surface.Lamp, 3);
            }
            MoCornice(m, -ph, pz, ph, pb, pt, 0.45f, 0.35f, rib);
            MoPediment(m, 0f, pz, pt + 0.45f, ph * 2f, h * 0.09f, pb - pz, stone, copper, rib);
            if (near) MoDisc(m, porch, ph, pt + 0.45f + h * 0.035f, h * 0.025f, 10, Palette.Bronze, Surface.Metal, 0.08f);
        }

        // ================================================================ city stadium

        static void MoStadium(MeshData m, BuildingSpec s, float w, float d, float h, bool near)
        {
            int concrete = s.Wall, steel = s.RoofColor, trim = Palette.Cream;
            float hw = w * 0.5f, hd = d * 0.5f;
            float rx = hw * 0.91f, rz = hd * 0.885f;
            float depth = MoMin(rx, rz) * 0.4f, fx = rx - depth, fz = rz - depth;
            int n = near ? 48 : 24, tiers = near ? 9 : 3;
            const float power = 2.6f;
            float low = h * 0.05f, top = h * 0.43f, wallTop = h * 0.5f;

            var outer = MoRing(0f, 0f, rx, rz, n, power);
            var field = MoRing(0f, 0f, fx, fz, n, power);

            // the field: running track, mown pitch and its markings
            for (int i = 0; i < n; i++)
                m.Tri(new P3(0f, 0.12f, 0f), MoAt(field[i], 0.12f), MoAt(field[(i + 1) % n], 0.12f), Palette.Terracotta, Surface.Matte);
            float px = fx * 0.78f, pz = fz * 0.7f;
            void Flat(float x0, float z0, float x1, float z1, float y, int color, int surface) =>
                m.Quad(new P3(x0, y, z0), new P3(x0, y, z1), new P3(x1, y, z1), new P3(x1, y, z0), color, surface);
            int stripes = near ? 10 : 1;
            for (int i = 0; i < stripes; i++)
                Flat(-px + px * 2f * i / stripes, -pz, -px + px * 2f * (i + 1) / stripes, pz, 0.16f, i % 2 == 0 ? Palette.HedgeGreen : Palette.Meadow, Surface.Vegetation);
            if (near)
            {
                const float t = 0.2f, y = 0.19f;
                Flat(-px, -pz, px, -pz + t, y, trim, Surface.Matte); Flat(-px, pz - t, px, pz, y, trim, Surface.Matte);
                Flat(-px, -pz + t, -px + t, pz - t, y, trim, Surface.Matte); Flat(px - t, -pz + t, px, pz - t, y, trim, Surface.Matte);
                Flat(-t * 0.5f, -pz + t, t * 0.5f, pz - t, y, trim, Surface.Matte);
                MoLoft(m, MoRing(0f, 0f, pz * 0.28f + t, pz * 0.28f + t, 24), y + 0.01f, MoRing(0f, 0f, pz * 0.28f, pz * 0.28f, 24), y + 0.01f, trim, Surface.Matte);
                for (int end = -1; end <= 1; end += 2)
                {
                    float a = end * px, b = end * (px - px * 0.18f);
                    float x0 = MoMin(a, b), x1 = MoMax(a, b), half = pz * 0.52f;
                    Flat(x0, -half, x1, -half + t, y, trim, Surface.Matte); Flat(x0, half - t, x1, half, y, trim, Surface.Matte);
                    Flat(b - t * 0.5f, -half + t, b + t * 0.5f, half - t, y, trim, Surface.Matte);
                    // goal frame
                    for (int k = -1; k <= 1; k += 2) MoBox(m, a - 0.09f, 0.16f, k * 3.6f - 0.09f, a + 0.09f, 2.6f, k * 3.6f + 0.09f, trim, Surface.Metal);
                    MoSlab(m, a - 0.09f, 2.45f, -3.69f, a + 0.09f, 2.62f, 3.69f, trim, Surface.Metal);
                }
            }

            // the bowl: a front wall, tiers of seats in coloured blocks and the concourse rim
            MoLoft(m, field, low, field, 0.12f, Palette.Charcoal, Surface.Matte);
            var ring = field;
            float tread = low;
            for (int k = 1; k <= tiers; k++)
            {
                float t = k / (float)tiers;
                var next = MoRing(0f, 0f, fx + (rx - 2.2f - fx) * t, fz + (rz - 2.2f - fz) * t, n, power);
                float y = low + (top - low) * t;
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n, block = i * 24 / n;
                    int seat = block % 6 == 0 ? Palette.Paving : (block / 2) % 2 == 0 ? Palette.DustyBlue : Palette.Terracotta;
                    if (near && seat != Palette.Paving && k % 4 == 0) seat = trim;
                    m.Quad(MoAt(next[i], tread), MoAt(next[j], tread), MoAt(ring[j], tread), MoAt(ring[i], tread), seat, Surface.Plastic);
                    m.Quad(MoAt(next[i], y), MoAt(next[j], y), MoAt(next[j], tread), MoAt(next[i], tread), concrete, Surface.Concrete);
                }
                ring = next;
                tread = y;
            }
            var lip = MoRing(0f, 0f, rx - 1f, rz - 1f, n, power);
            MoLoft(m, lip, top, ring, top, Palette.Paving, Surface.Concrete);
            MoLoft(m, lip, wallTop, lip, top, concrete, Surface.Concrete);
            MoLoft(m, outer, wallTop, lip, wallTop, trim, Surface.Concrete);
            MoLoft(m, outer, -0.3f, outer, wallTop, concrete, Surface.Concrete);

            // the upper stand: raked seats rising behind the concourse, so the crowd shows above the rim
            int rows = near ? 6 : 1;
            float upperFoot = wallTop + 0.3f, upperTop = h * 0.72f;
            float ix0 = rx - 4.6f, iz0 = rz - 4.6f, ix1 = rx - 0.5f, iz1 = rz - 0.5f;
            var stand = MoRing(0f, 0f, ix0, iz0, n, power);
            MoLoft(m, stand, upperFoot, stand, top, Palette.Charcoal, Surface.Matte);   // its front wall, over the concourse
            var row = stand;
            float step = upperFoot;
            for (int k = 1; k <= rows; k++)
            {
                float t = k / (float)rows;
                var next = MoRing(0f, 0f, ix0 + (ix1 - ix0) * t, iz0 + (iz1 - iz0) * t, n, power);
                float y = upperFoot + (upperTop - upperFoot) * t;
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n, block = i * 24 / n;
                    int seat = block % 6 == 0 ? Palette.Paving : (block / 2) % 2 == 0 ? Palette.Terracotta : Palette.DustyBlue;
                    if (near && seat != Palette.Paving && k % 3 == 0) seat = trim;
                    m.Quad(MoAt(next[i], step), MoAt(next[j], step), MoAt(row[j], step), MoAt(row[i], step), seat, Surface.Plastic);
                    m.Quad(MoAt(next[i], y), MoAt(next[j], y), MoAt(next[j], step), MoAt(next[i], step), concrete, Surface.Concrete);
                }
                row = next;
                step = y;
            }
            var crown = MoRing(0f, 0f, rx, rz, n, power);
            MoLoft(m, crown, upperTop + 0.7f, row, upperTop + 0.7f, trim, Surface.Concrete);
            MoLoft(m, row, upperTop + 0.7f, row, upperTop, concrete, Surface.Concrete);
            MoLoft(m, outer, wallTop, crown, upperTop + 0.7f, concrete, Surface.Concrete);   // the back of the stand

            // the outside: two storeys of deep arcades, and great raked ribs that carry the roof
            float eaveY = h * 0.79f;
            for (int i = 0; i < n; i++)
            {
                var f = MoRingFace(outer, i);
                float len = f.Length;
                // the upper arcade on the back of the stand, lit from inside
                var light = new MoHole(len * 0.5f, len * 0.3f, wallTop + 1f, upperTop - 2.2f, MoMin(len * 0.3f, 1.6f));
                MoFill(m, f, light, -0.06f, MoGlass, Surface.Lamp, near ? 5 : 2);
                if (!near) { m.Panel(f, len * 0.12f, h * 0.24f, len * 0.88f, h * 0.34f, MoGlass, Surface.Lamp, 0.06f); continue; }
                MoArchivolt(m, f, light, 0.28f, 0.3f, trim, 5);
                // a pier between the bays, running up past the rim
                m.Strip(f, 0f, -0.3f, upperTop + 0.7f, 0.8f, 0.7f, trim, Surface.Concrete);
                var gate = new MoHole(len * 0.5f, len * 0.34f, 0f, h * 0.13f, len * 0.26f);
                MoFill(m, f, gate, -0.07f, i % 4 == 1 ? Palette.WarmGlow : Palette.Charcoal, i % 4 == 1 ? Surface.Lamp : Surface.Matte, 6);
                MoArchivolt(m, f, gate, 0.45f, 0.5f, trim, 6);
                m.Ledge(f, 0.3f, h * 0.25f, len - 0.3f, h * 0.285f, 0.9f, trim, Surface.Concrete);
                var window = new MoHole(len * 0.5f, len * 0.3f, h * 0.315f, h * 0.41f, len * 0.22f);
                MoFill(m, f, window, -0.05f, MoGlass, Surface.Lamp, 4);
                MoArchivolt(m, f, window, 0.25f, 0.3f, trim, 4);
                m.Ledge(f, 0.1f, wallTop - 0.3f, len - 0.1f, wallTop + 0.4f, 0.8f, trim, Surface.Concrete);
            }
            for (int i = 0; i < n; i += near ? 3 : 4)
            {
                var o = outer[i];
                var away = new P3(o.X / (rx * rx), 0f, o.Z / (rz * rz)).Normalized;
                P3 foot = new P3(o.X, -0.3f, o.Z) + away * 4.2f, head = new P3(o.X, eaveY, o.Z) + away * 1f;
                MoBeam(m, foot, head, 0.55f, trim, Surface.Concrete);
                MoBeam(m, new P3(o.X, -0.3f, o.Z), new P3(o.X, eaveY, o.Z), 0.45f, concrete, Surface.Concrete);
                if (!near) continue;
                MoBeam(m, new P3(o.X, h * 0.3f, o.Z), foot + (head - foot) * 0.4f, 0.3f, trim, Surface.Concrete);
                var lamp = foot + (head - foot) * 0.55f + away * 0.75f;
                MoSlab(m, lamp.X - 0.3f, lamp.Y, lamp.Z - 0.3f, lamp.X + 0.3f, lamp.Y + 0.7f, lamp.Z + 0.3f, Palette.WarmGlow, Surface.Lamp);
            }

            // the roofs: cantilevers over the two long stands, the ends left open to the sky
            var eave = MoRing(0f, 0f, rx + 1.4f, rz + 1.4f, n, power);
            var edge = MoRing(0f, 0f, rx - depth * 0.45f, rz - depth * 0.45f, n, power);
            float iy = h * 0.85f;
            bool Roofed(int i) => Math.Abs(Math.Cos(((i + n) % n + 1) * Math.PI * 2.0 / n)) > 0.62;
            for (int i = 0; i < n; i++)
            {
                if (!Roofed(i)) continue;
                int j = (i + 1) % n;
                P3 a0 = MoAt(eave[i], eaveY), a1 = MoAt(eave[j], eaveY), b0 = MoAt(edge[i], iy), b1 = MoAt(edge[j], iy);
                P3 drop = new P3(0f, -0.7f, 0f);
                m.Quad(a0, b0, b1, a1, trim, Surface.Metal);                                     // the top
                m.Quad(a1 + drop, b1 + drop, b0 + drop, a0 + drop, steel, Surface.Metal);         // the soffit
                m.Quad(a0 + drop, a0, a1, a1 + drop, steel, Surface.Metal);                       // the eave
                m.Quad(b1 + drop, b1, b0, b0 + drop, Palette.WarmGlow, Surface.Lamp);             // the lit inner edge
                if (!Roofed(i - 1)) m.DoubleSided(a0 + drop, b0 + drop, b0, a0, trim, Surface.Metal);
                if (!Roofed(i + 1)) m.DoubleSided(a1 + drop, b1 + drop, b1, a1, trim, Surface.Metal);
                // a truss over every other bay, seen against the sky
                if (near && i % 2 == 0)
                {
                    var mast = MoAt(crown[i], h * 0.92f);
                    MoBeam(m, MoAt(crown[i], upperTop + 0.7f), mast, 0.22f, steel, Surface.Metal);
                    MoBeam(m, mast, b0, 0.1f, steel, Surface.Metal);
                }
            }

            // four floodlight towers outside the corners: stout masts carrying wide racks of lamps
            for (int ix = -1; ix <= 1; ix += 2)
                for (int iz = -1; iz <= 1; iz += 2)
                {
                    float x = ix * (hw - 6.5f), z = iz * (hd - 6.5f), head = h - 6f;
                    m.Prism(x, -0.3f, z, 1.5f, 0.85f, head + 0.6f, near ? 8 : 4, concrete, Surface.Concrete, true);
                    var to = new P3(-x, 0f, -z).Normalized;
                    var along = new P3(to.Z, 0f, -to.X);
                    if (P3.Dot(P3.Cross(new P3(0f, 1f, 0f), along), to) < 0f) along = along * -1f;
                    var f = new Face(new P3(x, 0f, z) - along * 5f + to * 0.9f, along, to, 10f);
                    var rear = new Face(new P3(x, 0f, z) + along * 5f + to * 0.3f, along * -1f, to * -1f, 10f);
                    m.Panel(f, 0f, head, 10f, h - 0.3f, Palette.Charcoal, Surface.Metal, 0f);
                    m.Panel(rear, 0f, head, 10f, h - 0.3f, steel, Surface.Metal, 0f);
                    int cols = near ? 5 : 2, lines = near ? 3 : 1;
                    float cell = 10f / cols, tall = (h - 0.3f - head) / lines;
                    for (int c = 0; c < cols; c++)
                        for (int r = 0; r < lines; r++)
                        {
                            float u = c * cell, v = head + r * tall;
                            m.Panel(f, u + cell * 0.12f, v + tall * 0.14f, u + cell * 0.88f, v + tall * 0.86f, Palette.WarmGlow, Surface.Lamp, 0.12f);
                            // the backs of the lamp housings glow too, so the racks read from the street at night
                            m.Panel(rear, u + cell * 0.3f, v + tall * 0.3f, u + cell * 0.7f, v + tall * 0.7f, Palette.WarmGlow, Surface.Lamp, 0.12f);
                        }
                    if (!near) continue;
                    for (int c = 0; c <= cols; c++)
                        MoStroke(m, rear, c * cell, head, c * cell, h - 0.3f, 0.18f, trim, 0.2f, Surface.Metal);
                    for (int r = 0; r <= lines; r++)
                        MoStroke(m, rear, 0f, head + r * tall, 10f, head + r * tall, 0.18f, trim, 0.22f, Surface.Metal);
                    foreach (float u in new[] { 1.2f, 8.8f })
                        MoBeam(m, new P3(x, head - 3.5f, z), rear.At(10f - u, head + 0.1f, 0.1f), 0.18f, steel, Surface.Metal);
                }

            // the main gate: a gatehouse between two pylons, a great lit arch with a lesser one either side
            float gw = w * 0.14f, gz = -hd + 2.2f, gb = -rz + 3.5f, gt = h * 0.64f, fy = 0.8f;
            if (near) MoStairs(m, 0f, -hd - 0.4f, gw * 2f, 4, fy / 4f, 0.4f, Palette.Ashlar);
            MoBox(m, -gw - 5f, -0.3f, near ? -hd + 1.2f : -hd + 0.4f, gw + 5f, fy, gb, Palette.DarkStone);
            MoBox(m, -gw, fy, gz + 2.4f, gw, gt, gb, concrete, Surface.Concrete);
            var gate2 = MoFront(-gw, gz, gw * 2f);
            var arches = new[]
            {
                new MoHole(gw * 0.32f, gw * 0.2f, fy, h * 0.24f, gw * 0.2f),
                new MoHole(gw, gw * 0.4f, fy, h * 0.3f, gw * 0.4f),
                new MoHole(gw * 1.68f, gw * 0.2f, fy, h * 0.24f, gw * 0.2f)
            };
            if (near) MoFacade(m, gate2, fy, gt, 2.4f, trim, Surface.Stone, concrete, MoGlass, Surface.Lamp, arches, 12);
            else
            {
                MoBox(m, -gw, fy, gz, gw, gt, gz + 2.4f, trim, Surface.Stone);
                foreach (var o in arches) MoFill(m, gate2, o, -0.1f, MoGlass, Surface.Lamp, 2);
            }
            MoCornice(m, -gw, gz, gw, gb, gt, 0.8f, 0.55f, concrete);
            // the attic over the gate, with the clock
            MoSlab(m, -gw * 0.45f, gt + 0.8f, gz + 0.2f, gw * 0.45f, h * 0.8f, gz + 1.8f, trim);
            MoSlab(m, -gw * 0.52f, h * 0.8f, gz, gw * 0.52f, h * 0.8f + 0.6f, gz + 2f, concrete);
            MoClock(m, MoFront(-gw * 0.45f, gz + 0.2f, gw * 0.9f), gw * 0.45f, h * 0.73f, h * 0.05f, near);
            for (int k = -1; k <= 1; k += 2)
            {
                float x = k * (gw + 2.4f);
                MoBox(m, x - 2.4f, -0.3f, gz - 0.7f, x + 2.4f, h * 0.82f, gz + 4f, trim);
                MoSlab(m, x - 2.8f, h * 0.82f, gz - 1.1f, x + 2.8f, h * 0.82f + 0.7f, gz + 4.4f, concrete);
                MoSlab(m, x - 1.7f, h * 0.82f + 0.7f, gz - 0.1f, x + 1.7f, h * 0.9f, gz + 3.4f, trim);
                m.Hip(x, h * 0.9f, gz + 1.65f, 3.8f, 3.9f, 2.4f, Palette.CopperPatina);
                var tower = MoFront(x - 2.4f, gz - 0.7f, 4.8f);
                for (int slit = -1; slit <= 1; slit++)
                    m.Panel(tower, 2.15f + slit * 1.25f, h * 0.3f, 2.65f + slit * 1.25f, h * 0.72f, MoGlass, Surface.Lamp, 0.07f);
                if (!near) continue;
                foreach (float u in new[] { 0.35f, 4.45f }) m.Ledge(tower, u - 0.35f, -0.3f, u + 0.35f, h * 0.8f, 0.45f, concrete, Surface.Concrete);
                m.Ledge(tower, 0f, h * 0.22f, 4.8f, h * 0.245f, 0.6f, concrete, Surface.Concrete);
                MoFigure(m, k * (gw - 1.4f), gt + 0.8f, gz + 1f, 3.4f, Palette.Bronze);
                for (int i = 1; i <= 2; i++)
                {
                    float pole = k * (gw * 0.45f + i * gw * 0.16f);
                    m.Prism(pole, gt + 0.8f, gz + 2.6f, 0.12f, 0.08f, h * 0.17f, 5, Palette.Steel, Surface.Metal, true);
                    MoSlab(m, pole + 0.1f, gt + 0.8f + h * 0.11f, gz + 2.57f, pole + 1.6f, gt + 0.8f + h * 0.165f, gz + 2.63f, i == 1 ? Palette.BrickRed : Palette.DustyBlue, Surface.Fabric);
                }
                MoLampPost(m, k * (gw + 2.4f), -0.1f, gz - 1.4f, 5f);
            }
        }
    }
}
