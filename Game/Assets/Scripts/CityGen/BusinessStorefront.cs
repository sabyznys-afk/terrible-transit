using System;
using System.Collections.Generic;

namespace TerribleTransit.CityGen
{
    public enum ShopPartKind { Hanging, Awning, Display, Lamps, MenuBoard, Posters, Pole }

    /// <summary>
    /// One piece of a storefront besides its fascia, in the fascia's local frame: U is its centre along the front, V its
    /// lower edge (the wall fixing for an awning), Z the depth of the surface that carries it (negative: toward the street).
    /// </summary>
    public struct ShopPart
    {
        public ShopPartKind Kind;
        public float U, V, W, H, Z;
    }

    public static partial class Signage
    {
        const float AwningDepth = 0.6f;
        const float BrandShare = 0.72f, TradeShare = 0.38f;
        /// <summary>How far a hanging blade keeps from its board: to the side, or above it.</summary>
        const float BladeClear = 0.3f, BladeAbove = 0.5f;

        static float HangingWidth(in ShopPart p) => p.H > p.W * 1.5f ? p.W : Math.Min(p.W, p.H);

        /// <summary>How far a part stands out from the surface that carries it.</summary>
        static float ReachOf(in ShopPart p)
        {
            switch (p.Kind)
            {
                case ShopPartKind.Hanging: return 0.16f + HangingWidth(p) + 0.02f;
                case ShopPartKind.Awning: return AwningDepth + 0.02f;
                case ShopPartKind.Display: return 0.26f;
                case ShopPartKind.Lamps: return 0.37f;
                case ShopPartKind.Pole: return 0.21f;
                default: return 0.09f;
            }
        }

        /// <summary>The span of x and z a part draws in the fascia's frame.</summary>
        internal static void Extent(in ShopPart p, out float x0, out float x1, out float z0, out float z1)
        {
            float half = p.Kind == ShopPartKind.Hanging ? 0.09f : p.Kind == ShopPartKind.Pole ? 0.13f : p.W * 0.5f + 0.03f;
            x0 = p.U - half; x1 = p.U + half;
            z0 = p.Z - ReachOf(p); z1 = p.Z;
        }

        // ============================================================ planning

        sealed partial class Planner
        {
            readonly Dictionary<string, List<P2>> _brands = new Dictionary<string, List<P2>>(StringComparer.Ordinal);
            readonly List<(P2 At, BusinessCategory Category)> _neighbours = new List<(P2, BusinessCategory)>();
            /// <summary>Storefront pieces waiting for room in their tile's triangle budget, per fascia.</summary>
            readonly Dictionary<SignSpec, List<ShopPart>> _wanted = new Dictionary<SignSpec, List<ShopPart>>();
            readonly List<(float U0, float U1, float V0, float V1, float Z)> _windows = new List<(float, float, float, float, float)>();

            int UsesOf(string key) => _brands.TryGetValue(key, out var places) ? places.Count : 0;

            bool BrandNear(string key, P2 at, double within)
            {
                if (_brands.TryGetValue(key, out var places))
                    foreach (var p in places) if (P2.Distance(p, at) < within) return true;
                return false;
            }

            void Opened(Business business, P2 at)
            {
                if (!_brands.TryGetValue(business.Key, out var places)) _brands[business.Key] = places = new List<P2>();
                places.Add(at);
                _neighbours.Add((at, business.Category));
            }

            /// <summary>
            /// A business for a front: a category by the district's mix but not the neighbour's, then the least used brand
            /// of it, or a family firm under a surname once the brands have been round.
            /// </summary>
            Business Choose(DistrictType district, BusinessCategory? only, P2 at, int floors, ref CityRandom random)
            {
                var taken = new bool[(int)BusinessCategory.Industry + 1];
                foreach (var n in _neighbours)
                    if (P2.Distance(n.At, at) < 16) taken[(int)n.Category] = true;

                BusinessCategory category = only ?? BusinessCategory.Services;
                if (only == null)
                {
                    double total = 0;
                    var weights = new double[(int)BusinessCategory.Office];
                    for (int c = 0; c < weights.Length; c++)
                    {
                        bool fits = !(c == (int)BusinessCategory.Hotel && floors < 3);
                        weights[c] = fits && !taken[c] ? Businesses.Weight(district, (BusinessCategory)c) : 0;
                        total += weights[c];
                    }
                    double roll = random.Value() * total;
                    for (int c = 0; c < weights.Length; c++)
                    {
                        if (weights[c] <= 0) continue;
                        category = (BusinessCategory)c;
                        if ((roll -= weights[c]) <= 0) break;
                    }
                }

                var rows = new List<Business>();
                foreach (var b in Businesses.All)
                    if (b.Category == category && (only != null || b.Suits(district))) rows.Add(b);
                if (rows.Count == 0)
                    foreach (var b in Businesses.All) if (b.Category == category) rows.Add(b);

                int least = int.MaxValue;
                var best = new List<Business>();
                foreach (var b in rows)
                {
                    if (BrandNear(b.Key, at, 120)) continue;
                    int uses = UsesOf(b.Key);
                    if (uses < least) { least = uses; best.Clear(); }
                    if (uses == least) best.Add(b);
                }
                // Family firms: one front in four, and whenever the brands of a trade have been round often enough.
                bool own = random.Chance(0.25) || best.Count == 0 || least >= BrandLimit(category);
                var row = best.Count > 0 ? best[random.Int(0, best.Count - 1)] : rows[random.Int(0, rows.Count - 1)];
                // A cinema is never a family firm.
                if (!own || category == BusinessCategory.Cinema) return row;

                Business firm = null;
                int start = random.Int(0, Businesses.SurnameCount - 1), fewest = int.MaxValue;
                for (int i = 0; i < Businesses.SurnameCount; i++)
                {
                    var candidate = Businesses.Independent(row, start + i);
                    int uses = UsesOf(candidate.Key);
                    if (uses >= fewest || BrandNear(candidate.Key, at, 200)) continue;
                    firm = candidate; fewest = uses;
                    if (uses == 0) break;
                }
                return firm ?? row;
            }

            /// <summary>How many fronts a brand takes before family firms fill in: chains open more often.</summary>
            static int BrandLimit(BusinessCategory c) =>
                c == BusinessCategory.Supermarket || c == BusinessCategory.Pharmacy ? 8 : 5;

            /// <summary>The lettering and size of a fascia that fits the bare wall of one slot.</summary>
            static bool Compose(FrontScan scan, float from, float to, float maxCap, Business business, bool single, SignSpec sign,
                                out float centre, out float low, out float z)
            {
                centre = low = z = 0f;
                string full = string.IsNullOrEmpty(business.Trade) ? business.Name : business.Trade + " " + business.Name;
                foreach (float share in new[] { 1f, 0.72f, 0.52f })
                {
                    float cap = maxCap * share;
                    if (cap < 0.22f) continue;
                    float tall = cap * TallOverCap;
                    for (int form = single ? 1 : 0; form < 4; form++)
                    {
                        // Trade over name with the icon; one line with the icon; name with the icon; name alone.
                        if (form == 0 && (string.IsNullOrEmpty(business.Trade) || cap < 0.36f)) continue;
                        // Too narrow for both words, a family firm shows its trade rather than a bare surname.
                        string bare = form == 3 && business.Independent && !string.IsNullOrEmpty(business.Trade) ? business.Trade : business.Name;
                        string text = form == 1 ? full : bare, over = form == 0 ? business.Trade : null;
                        bool icon = form < 3;
                        float wide = TextWidth(business, text, form == 0 ? cap * BrandShare : cap);
                        if (over != null) wide = Math.Max(wide, StrokeFont.Width(over, cap * TradeShare));
                        float pad = cap * 0.4f;
                        float sides = icon ? (business.Style == SignStyle.Twin ? 2 : 1) * (tall * 0.92f + tall * 0.12f) : 0f;
                        float need = wide + sides + pad * 2f;
                        if (!scan.Find(from, to, tall + 0.04f, need, out float v0, out float a, out float b, out z)) continue;
                        float width = Math.Min(b - a - 0.02f, need + cap * 1.1f);
                        centre = Math.Max(a + width * 0.5f, Math.Min(b - width * 0.5f, (from + to) * 0.5f));
                        low = v0 + 0.02f;
                        sign.Text = text; sign.Text2 = over; sign.Icon = icon; sign.Width = width; sign.Height = tall;
                        return true;
                    }
                }
                // A very narrow wall: just the trade.
                if (!single && !string.IsNullOrEmpty(business.Trade))
                {
                    float cap = Math.Max(0.22f, maxCap * 0.52f), tall = cap * TallOverCap;
                    float need = TextWidth(business, business.Trade, cap) + cap * 0.8f;
                    if (scan.Find(from, to, tall + 0.04f, need, out float v0, out float a, out float b, out z))
                    {
                        float width = Math.Min(b - a - 0.02f, need + cap);
                        centre = Math.Max(a + width * 0.5f, Math.Min(b - width * 0.5f, (from + to) * 0.5f));
                        low = v0 + 0.02f;
                        sign.Text = business.Trade; sign.Text2 = null; sign.Icon = false; sign.Width = width; sign.Height = tall;
                        return true;
                    }
                }
                return false;
            }

            /// <summary>Picks what else this front can carry, in order of importance, from the scan of the built wall.</summary>
            List<ShopPart> Furnish(FrontScan scan, SignSpec sign, float from, float to, float centre, float wallZ, ref CityRandom random)
            {
                var parts = new List<ShopPart>();
                var b = sign.Business;
                bool Has(StorefrontExtras e) => (b.Extras & e) != 0;
                float boardLeft = centre - sign.Width * 0.5f, boardRight = centre + sign.Width * 0.5f;
                float boardTop = sign.Bottom + sign.Height;
                // Part positions are taken along the building; they are made relative to the fascia at the end.
                void Add(ShopPartKind kind, float u, float v, float w, float h, float z) =>
                    parts.Add(new ShopPart { Kind = kind, U = u - centre, V = v, W = w, H = h, Z = z - wallZ });

                scan.Windows(from, to, 0.75f, _windows);
                // Nearest the fascia first.
                _windows.Sort((p, q) => Math.Abs((p.U0 + p.U1) * 0.5f - centre).CompareTo(Math.Abs((q.U0 + q.U1) * 0.5f - centre)));
                int windows = Math.Min(3, _windows.Count);

                void Show(int i)
                {
                    var w = _windows[i];
                    float wide = Math.Min(3.2f, w.U1 - w.U0 - 0.1f);
                    Add(ShopPartKind.Display, (w.U0 + w.U1) * 0.5f, w.V0, wide, Math.Min(1.9f, w.V1 - w.V0), w.Z);
                }

                if (Has(StorefrontExtras.Display) && windows > 0) Show(0);

                if (Has(StorefrontExtras.Hanging))
                {
                    bool tall = b.Category == BusinessCategory.Hotel || b.Category == BusinessCategory.Cinema;
                    float wide = tall ? 0.42f : 0.56f, high = tall ? 1.25f : 0.56f;
                    bool side = random.Chance(0.5);
                    // Beside the board if there is room; over it only well clear, for a blade stands out from the wall
                    // and seen at an angle would otherwise cross the lettering.
                    float near = BladeClear + 0.05f;
                    float[] tries = { side ? boardRight + near : boardLeft - near, side ? boardLeft - near : boardRight + near,
                                      from + 0.15f, to - 0.15f, side ? boardRight - 0.1f : boardLeft + 0.1f };
                    bool hung = false;
                    foreach (float u in tries)
                    {
                        if (hung || u < from + 0.08f || u > to - 0.08f) continue;
                        // Not through the board, and high enough to walk under.
                        bool overBoard = u > boardLeft - BladeClear && u < boardRight + BladeClear;
                        float lowest = overBoard ? Math.Max(2.45f, boardTop + BladeAbove) : 2.45f;
                        for (float v = lowest; v <= lowest + 0.9f && !hung; v += 0.2f)
                        {
                            if (!scan.Bare(u - 0.08f, u + 0.08f, v + high * 0.35f, v + high + 0.14f, false, out float z)) continue;
                            if (scan.Front(u - 0.08f, u + 0.08f, v, v + high) < z - 0.14f) continue;
                            Add(ShopPartKind.Hanging, u, v, wide, high, z);
                            hung = true;
                        }
                    }
                }

                if (Has(StorefrontExtras.Awning))
                    for (int i = 0; i < windows; i++)
                    {
                        var w = _windows[i];
                        float u0 = Math.Max(from, w.U0 - 0.12f), u1 = Math.Min(to, w.U1 + 0.12f);
                        // Fixed above the window head, and never so low that one would duck.
                        float top = Math.Max(2.56f, w.V1 + 0.22f);
                        // Under the fascia where the two would meet.
                        if (u1 > boardLeft && u0 < boardRight && top > sign.Bottom - 0.04f) top = sign.Bottom - 0.04f;
                        if (top < 2.53f || top < w.V1 - 0.45f) continue;
                        if (!scan.Bare(u0 + 0.05f, u1 - 0.05f, top - 0.06f, top + 0.02f, false, out float z))
                        {
                            // The head may run straight into a fascia band: fix it there, at about the glass's depth.
                            if (scan.Front(u0 + 0.05f, u1 - 0.05f, top - 0.06f, top + 0.02f) < w.Z - 0.14f) continue;
                            z = w.Z;
                        }
                        // Not where a canopy, awning or balcony already stands over the window.
                        if (scan.Front(u0, u1, Math.Max(2.1f, top - 0.5f), top + 0.3f) < z - 0.16f) continue;
                        Add(ShopPartKind.Awning, (u0 + u1) * 0.5f, top, u1 - u0, Math.Max(0.2f, Math.Min(0.36f, top - 2.33f)), z);
                    }

                if (Has(StorefrontExtras.Display))
                    for (int i = 1; i < windows; i++) Show(i);

                if (Has(StorefrontExtras.Lamps)
                    && scan.Bare(boardLeft + 0.12f, boardRight - 0.12f, boardTop + 0.02f, boardTop + 0.2f, false, out float lampZ)
                    && Math.Abs(lampZ - wallZ) < 0.04f)
                    Add(ShopPartKind.Lamps, centre, boardTop, sign.Width - 0.3f, 0.2f, lampZ);

                if (Has(StorefrontExtras.MenuBoard | StorefrontExtras.Posters | StorefrontExtras.Pole))
                {
                    var kind = Has(StorefrontExtras.MenuBoard) ? ShopPartKind.MenuBoard : Has(StorefrontExtras.Posters) ? ShopPartKind.Posters : ShopPartKind.Pole;
                    float wide = kind == ShopPartKind.MenuBoard ? 0.46f : kind == ShopPartKind.Posters ? 0.72f : 0.22f;
                    float high = kind == ShopPartKind.MenuBoard ? 0.74f : kind == ShopPartKind.Posters ? 1.05f : 0.8f;
                    int wanted = kind == ShopPartKind.Posters ? 2 : 1, placed = 0;
                    float low = kind == ShopPartKind.Pole ? 1.4f : 1.0f;
                    for (float u = from + wide * 0.5f + 0.02f; u <= to - wide * 0.5f && placed < wanted; u += 0.15f)
                    {
                        if (!scan.Bare(u - wide * 0.5f - 0.03f, u + wide * 0.5f + 0.03f, low, low + high, true, out float z)) continue;
                        Add(kind, u, low, wide, high, z);
                        placed++;
                        u += wide + 0.2f;
                    }
                }
                return parts;
            }

            /// <summary>No piece of a storefront reaches over a carriageway: the whole front's ground box stays off it.</summary>
            bool OffTheRoad(SignSpec sign, in ShopPart part)
            {
                if (sign.Parts == null) sign.Parts = new List<ShopPart>();
                sign.Parts.Add(part);
                var box = sign.Footprint;
                sign.Parts.RemoveAt(sign.Parts.Count - 1);
                if (sign.Parts.Count == 0) sign.Parts = null;
                P2 x = box.AxisX * box.Width, z = box.AxisZ * box.Depth;
                int across = Math.Max(4, (int)Math.Ceiling(box.Width / 0.5));
                for (int i = 0; i <= across; i++)
                    for (int j = 0; j <= 2; j++)
                        if (Edge(box.Center + x * (i / (double)across - 0.5) + z * (j / 2.0 - 0.5)) < KerbClearance) return false;
                return true;
            }

            /// <summary>Gives fronts their extra pieces while their tile has room, the route's own shops first.</summary>
            void Dress(Dictionary<long, int> spent, IEnumerable<SignSpec> kept)
            {
                var order = new List<(double D, int Index, SignSpec Sign)>();
                int index = 0;
                foreach (var s in kept)
                    if (s.Kind == SignKind.ShopFront && _wanted.ContainsKey(s)) order.Add((_street.Distance(s.At), index++, s));
                order.Sort((a, b) => a.D != b.D ? a.D.CompareTo(b.D) : a.Index.CompareTo(b.Index));
                var scratch = new MeshData();
                // One piece each per round, so every shop on a tile gets its first before any gets its second.
                for (int round = 0, more = 1; more > 0; round++)
                {
                    more = 0;
                    foreach (var (_, _, sign) in order)
                    {
                        var parts = _wanted[sign];
                        if (round >= parts.Count) continue;
                        more++;
                        var part = parts[round];
                        if (!OffTheRoad(sign, part)) continue;
                        scratch.Positions.Clear(); scratch.Normals.Clear(); scratch.Attributes.Clear(); scratch.Triangles.Clear();
                        DrawPart(scratch, sign, part, round);
                        long key = Cell(sign.At.X, sign.At.Z, TileM);
                        spent.TryGetValue(key, out int used);
                        if (used + scratch.TriangleCount > TileTriangleBudget) continue;
                        spent[key] = used + scratch.TriangleCount;
                        if (sign.Parts == null) sign.Parts = new List<ShopPart>();
                        sign.Parts.Add(part);
                    }
                }
            }
        }

        // ============================================================ drawing

        static StrokeFont.LetterStyle StyleOf(Business b)
        {
            switch (b.Lettering)
            {
                case Lettering.Bold: return new StrokeFont.LetterStyle { Bold = 0.45f, Tracking = 0.3f };
                case Lettering.Light: return new StrokeFont.LetterStyle { Bold = -0.15f, Tracking = 0.5f };
                case Lettering.Slanted: return new StrokeFont.LetterStyle { Slant = 0.22f };
                case Lettering.Wide: return new StrokeFont.LetterStyle { Tracking = 1.3f };
                case Lettering.Raised: return new StrokeFont.LetterStyle { Depth = 0.01f };
                default: return default;
            }
        }

        static float TextWidth(Business b, string text, float cap) =>
            StrokeFont.Width(text, cap, StyleOf(b)) + (b.Lettering == Lettering.Shadowed ? cap * 0.14f : 0f);

        /// <summary>The composed fascia of a business, board back on the wall at z = 0.</summary>
        static void Fascia(MeshData m, SignSpec s, bool near)
        {
            var b = s.Business;
            float r = s.Width * 0.5f, bottom = s.Bottom, top = s.Bottom + s.Height;
            var f = Side(0f, 0f, false);
            if (!near) { m.Panel(f, -r, bottom, r, top, s.Background, Surface.PaintArch, 0.04f); return; }

            const float Board = 0.03f;
            m.Ledge(f, -r, bottom, r, top, Board, s.Background, Surface.PaintArch);

            float rim = Math.Min(0.05f, s.Height * 0.08f);
            switch (b.Style)
            {
                case SignStyle.Framed:
                    m.Sill(f, -r, top - rim, r, top, 0.055f, b.Accent, Surface.Wood);
                    m.Sill(f, -r, bottom, r, bottom + rim, 0.055f, b.Accent, Surface.Wood);
                    m.Strip(f, -r + rim * 0.5f, bottom + rim, top - rim, rim, 0.055f, b.Accent, Surface.Wood);
                    m.Strip(f, r - rim * 0.5f, bottom + rim, top - rim, rim, 0.055f, b.Accent, Surface.Wood);
                    break;
                case SignStyle.Cornice:
                    m.Ledge(f, -r, top - rim * 1.3f, r, top, 0.1f, b.Accent, Surface.PaintArch);
                    m.Sill(f, -r, bottom, r, bottom + rim * 0.8f, 0.05f, b.Accent, Surface.PaintArch);
                    break;
                case SignStyle.Stripe:
                    m.Sill(f, -r, bottom, r, bottom + rim * 1.6f, 0.045f, b.Accent, Surface.Plastic);
                    m.Panel(f, -r, bottom + rim * 2.2f, r, bottom + rim * 2.7f, b.Accent, Surface.Plastic, Board + 0.004f);
                    break;
                case SignStyle.Marquee:
                {
                    int bulbs = Math.Max(4, Math.Min(18, (int)(s.Width / 0.28f)));
                    for (int i = 0; i < bulbs; i++)
                    {
                        float u = -r + (i + 0.5f) * s.Width / bulbs;
                        for (int edge = 0; edge < 2; edge++)
                        {
                            float v = edge == 0 ? bottom + 0.045f : top - 0.045f;
                            BusinessArt.Slab(m, f, Board, Board + 0.035f, Palette.WarmGlow, Surface.Lamp,
                                u - 0.028f, v, u, v + 0.028f, u + 0.028f, v, u, v - 0.028f);
                        }
                    }
                    break;
                }
                case SignStyle.Outline:
                {
                    float i = rim * 1.4f, t = rim * 0.45f, p = Board + 0.012f;
                    m.Panel(f, -r + i, top - i - t, r - i, top - i, b.Accent, Surface.Plastic, p);
                    m.Panel(f, -r + i, bottom + i, r - i, bottom + i + t, b.Accent, Surface.Plastic, p);
                    m.Panel(f, -r + i, bottom + i + t, -r + i + t, top - i - t, b.Accent, Surface.Plastic, p);
                    m.Panel(f, r - i - t, bottom + i + t, r - i, top - i - t, b.Accent, Surface.Plastic, p);
                    break;
                }
            }

            // The icon at the left (both ends for twins); the words take the rest.
            float left = -r, right = r;
            float mid = bottom + s.Height * 0.5f;
            if (s.Icon)
            {
                float cell = s.Height * 0.92f, pad = s.Height * 0.12f;
                if (b.Style == SignStyle.IconBlock)
                {
                    m.Ledge(f, -r + 0.02f, bottom + 0.02f, -r + cell + pad, top - 0.02f, 0.05f, b.Accent, Surface.Plastic);
                    BusinessArt.Icon(m, f, b.Icon, -r + (cell + pad) * 0.5f, mid, cell * 0.82f, 0.05f, 0.022f, s.Background, s.Ink);
                }
                else
                {
                    BusinessArt.Icon(m, f, b.Icon, -r + pad + cell * 0.5f, mid, cell * 0.8f, Board, 0.024f, s.Ink, b.Accent);
                    if (b.Style == SignStyle.Twin) BusinessArt.Icon(m, f, b.Icon, r - pad - cell * 0.5f, mid, cell * 0.8f, Board, 0.024f, s.Ink, b.Accent);
                }
                left += cell + pad;
                if (b.Style == SignStyle.Twin) right -= cell + pad;
            }

            float centre = (left + right) * 0.5f, room = right - left - s.Height * 0.14f, cap = s.Height / TallOverCap;
            var style = StyleOf(b);
            float size = cap, at = bottom + s.Height * 0.44f;
            if (s.Text2 != null)
            {
                size = cap * BrandShare;
                at = bottom + s.Height * 0.3f;
                StrokeFont.DrawCentred(m, s.Text2, f, centre, bottom + s.Height * 0.765f, cap * TradeShare, room, s.Ink, Board + 0.008f);
            }
            if (b.Lettering == Lettering.Shadowed)
            {
                float off = size * 0.07f;
                StrokeFont.DrawCentred(m, s.Text, f, centre + off, at - off, size, room - off * 2f, b.Accent, Board + 0.006f, style);
                StrokeFont.DrawCentred(m, s.Text, f, centre, at, size, room - off * 2f, s.Ink, Board + 0.016f, style);
            }
            else StrokeFont.DrawCentred(m, s.Text, f, centre, at, size, room, s.Ink, Board + 0.008f, style);
        }

        /// <summary>One storefront piece; the frame is the fascia's.</summary>
        static void DrawPart(MeshData m, SignSpec s, in ShopPart p, int index)
        {
            m.SetFrame(s.At, s.Yaw, s.BaseY);
            switch (p.Kind)
            {
                case ShopPartKind.Hanging: HangingSign(m, s, p); break;
                case ShopPartKind.Awning: Awning(m, s, p); break;
                case ShopPartKind.Display: Display(m, s, p); break;
                case ShopPartKind.Lamps: Lamps(m, p); break;
                case ShopPartKind.MenuBoard: MenuBoard(m, s, p); break;
                case ShopPartKind.Posters: Poster(m, s, p, index); break;
                case ShopPartKind.Pole: BarberPole(m, p); break;
            }
            m.ResetFrame();
        }

        static void HangingSign(MeshData m, SignSpec s, in ShopPart p)
        {
            var b = s.Business;
            float u = p.U, wide = HangingWidth(p), top = p.V + p.H;
            float near = p.Z - 0.16f, far = near - wide, mid = (near + far) * 0.5f;
            // Bracket: a wall plate, the arm and two hangers.
            BusinessArt.Solid(m, u - 0.05f, top - 0.1f, p.Z - 0.03f, u + 0.05f, top + 0.13f, p.Z, Palette.Charcoal, Surface.Metal);
            BusinessArt.Solid(m, u - 0.018f, top + 0.06f, far - 0.02f, u + 0.018f, top + 0.095f, p.Z, Palette.Charcoal, Surface.Metal);
            for (int end = 0; end < 2; end++)
            {
                float z = end == 0 ? near - 0.06f : far + 0.06f;
                BusinessArt.Solid(m, u - 0.01f, top, z - 0.01f, u + 0.01f, top + 0.06f, z + 0.01f, Palette.Charcoal, Surface.Metal);
            }
            bool tall = p.H > p.W * 1.5f;
            bool round = !tall && (b.Style == SignStyle.Twin || b.Style == SignStyle.Stripe || b.Style == SignStyle.IconBlock);
            for (int side = -1; side <= 1; side += 2)
            {
                var f = StrokeFont.FaceToward(new P3(u, 0f, mid), new P3(side, 0f, 0f));
                float r = wide * 0.5f, v = p.V + p.H * 0.5f;
                if (round)
                {
                    var disc = new float[20];
                    for (int i = 0; i < 10; i++)
                    {
                        double a = (i + 0.5) * Math.PI * 2 / 10;
                        disc[i * 2] = r * (float)Math.Sin(a); disc[i * 2 + 1] = v + r * (float)Math.Cos(a);
                    }
                    BusinessArt.Slab(m, f, 0f, 0.028f, s.Background, Surface.Plastic, disc);
                }
                else
                {
                    BusinessArt.Slab(m, f, 0f, 0.028f, s.Background, Surface.Plastic, -r, p.V, -r, top, r, top, r, p.V);
                    BusinessArt.Slab(m, f, 0.028f, 0.034f, b.Accent, Surface.Plastic,
                        -r + 0.03f, p.V + 0.03f, -r + 0.03f, p.V + 0.055f, r - 0.03f, p.V + 0.055f, r - 0.03f, p.V + 0.03f);
                }
                if (tall)
                {
                    // A tall blade spells the trade downwards under its icon.
                    BusinessArt.Icon(m, f, b.Icon, 0f, top - wide * 0.42f, wide * 0.66f, 0.028f, 0.012f, s.Ink, b.Accent);
                    var word = CityText.Show(b.Category == BusinessCategory.Cinema ? "KINO" : "HOTEL");
                    float room = p.H - wide * 0.9f, step = room / word.Length, cap = Math.Min(step * 0.66f, wide * 0.4f);
                    for (int i = 0; i < word.Length; i++)
                        StrokeFont.DrawCentred(m, word[i].ToString(), f, 0f, top - wide * 0.8f - step * (i + 0.5f), cap, wide, s.Ink, 0.032f);
                }
                else BusinessArt.Icon(m, f, b.Icon, 0f, v, wide * 0.68f, 0.028f, 0.014f, s.Ink, b.Accent);
            }
        }

        static void Awning(MeshData m, SignSpec s, in ShopPart p)
        {
            var b = s.Business;
            var f = Side(0f, p.Z, false);
            float u0 = p.U - p.W * 0.5f, u1 = p.U + p.W * 0.5f, top = p.V, edge = p.V - p.H, hang = 0.15f;
            int colour = b.Accent == Palette.Cream || b.Accent == Palette.Butter ? s.Background : b.Accent;
            if (colour == Palette.Cream || colour == Palette.Butter) colour = Palette.BrickRed;
            int other = b.Style == SignStyle.Framed || b.Style == SignStyle.Cornice ? colour : Palette.Cream;
            int stripes = Math.Max(2, Math.Min(10, (int)Math.Round(p.W / 0.3f)));
            float step = p.W / stripes;
            for (int i = 0; i < stripes; i++)
            {
                float a = u0 + i * step, c = i + 1 == stripes ? u1 : a + step;
                int paint = (i & 1) == 0 ? colour : other;
                P3 wa = f.At(a, top, 0.02f), wc = f.At(c, top, 0.02f), ea = f.At(a, edge, AwningDepth), ec = f.At(c, edge, AwningDepth);
                m.Quad(ea, wa, wc, ec, paint, Surface.Fabric);
                m.Quad(ec, wc, wa, ea, paint, Surface.Fabric);
                // Valance, scalloped by cutting every other piece shorter.
                float low = edge - ((i & 1) == 0 ? hang : hang * 0.7f);
                m.Quad(f.At(a, low, AwningDepth), ea, ec, f.At(c, low, AwningDepth), paint, Surface.Fabric);
                m.Quad(f.At(c, low, AwningDepth), ec, ea, f.At(a, low, AwningDepth), paint, Surface.Fabric);
            }
            for (int side = 0; side < 2; side++)
            {
                float u = side == 0 ? u0 : u1;
                P3 w = f.At(u, top, 0.02f), e = f.At(u, edge, AwningDepth), foot = f.At(u, edge - 0.02f, 0.02f);
                m.Tri(w, e, foot, colour, Surface.Fabric);
                m.Tri(w, foot, e, colour, Surface.Fabric);
            }
        }

        static void Lamps(MeshData m, in ShopPart p)
        {
            int n = p.W > 3.4f ? 3 : p.W > 1.4f ? 2 : 1;
            for (int i = 0; i < n; i++)
            {
                float u = p.U - p.W * 0.5f + (i + 0.5f) * p.W / n, v = p.V;
                float z = p.Z - 0.27f;
                BusinessArt.Solid(m, u - 0.02f, v + 0.13f, z, u + 0.02f, v + 0.165f, p.Z, Palette.Charcoal, Surface.Metal);
                BusinessArt.Solid(m, u - 0.04f, v + 0.09f, p.Z - 0.025f, u + 0.04f, v + 0.19f, p.Z, Palette.Charcoal, Surface.Metal);
                m.Prism(u, v + 0.07f, z, 0.085f, 0.035f, 0.08f, 6, Palette.Charcoal, Surface.Metal);
                // The lit mouth of the shade, facing down.
                var c = new P3(u, v + 0.069f, z);
                for (int k = 0; k < 6; k++)
                {
                    double a = (k + 0.5) * Math.PI / 3, a1 = (k + 1.5) * Math.PI / 3;
                    var r0 = new P3(u + 0.085f * (float)Math.Sin(a), v + 0.07f, z + 0.085f * (float)Math.Cos(a));
                    var r1 = new P3(u + 0.085f * (float)Math.Sin(a1), v + 0.07f, z + 0.085f * (float)Math.Cos(a1));
                    m.Tri(c, r1, r0, Palette.WarmGlow, Surface.Lamp);
                }
            }
        }

        static void MenuBoard(MeshData m, SignSpec s, in ShopPart p)
        {
            var f = Side(0f, p.Z, false);
            float u0 = p.U - p.W * 0.5f, u1 = p.U + p.W * 0.5f, top = p.V + p.H;
            m.Ledge(f, u0, p.V, u1, top, 0.035f, Palette.DarkTimber, Surface.Wood);
            m.Panel(f, u0 + 0.04f, p.V + 0.04f, u1 - 0.04f, top - 0.04f, Palette.Charcoal, Surface.Plastic, 0.04f);
            BusinessArt.Icon(m, f, s.Business.Icon, p.U, top - 0.17f, 0.2f, 0.04f, 0.012f, Palette.Cream, Palette.Butter);
            // Chalk lines: a dish and its price.
            var random = new CityRandom(s.Value, CityStream.Detail, CityRandom.Id("menu"));
            for (int i = 0; i < 5; i++)
            {
                float v = top - 0.33f - i * 0.075f;
                float w = (float)random.Range(0.14, p.W - 0.24);
                m.Panel(f, u0 + 0.07f, v, u0 + 0.07f + w, v + 0.022f, Palette.Cream, Surface.Matte, 0.046f);
                m.Panel(f, u1 - 0.12f, v, u1 - 0.07f, v + 0.022f, Palette.Butter, Surface.Matte, 0.046f);
            }
        }

        static void Poster(MeshData m, SignSpec s, in ShopPart p, int index)
        {
            var f = Side(0f, p.Z, false);
            float u0 = p.U - p.W * 0.5f, u1 = p.U + p.W * 0.5f, top = p.V + p.H;
            m.Ledge(f, u0, p.V, u1, top, 0.04f, Palette.Bronze, Surface.Metal);
            var random = new CityRandom(s.Value + (int)Math.Round(p.U * 20), CityStream.Detail, CityRandom.Id("poster"));
            int sky = random.Pick(new[] { Palette.GlassDeep, Palette.BrickRed, Palette.Butter, Palette.DustyBlue, Palette.ForestDark });
            m.Panel(f, u0 + 0.045f, p.V + 0.045f, u1 - 0.045f, top - 0.045f, sky, Surface.Plastic, 0.046f);
            BusinessArt.Slab(m, f, 0.046f, 0.056f, Palette.Charcoal, Surface.Plastic,
                u0 + 0.08f, p.V + 0.25f, p.U - 0.1f, p.V + 0.6f, p.U + 0.08f, p.V + 0.25f);
            BusinessArt.Icon(m, f, random.Chance(0.5) ? BusinessIcon.Star : BusinessIcon.Moon, p.U + 0.08f, top - 0.32f, 0.26f, 0.046f, 0.012f, Palette.Cream, Palette.Ochre);
            m.Panel(f, u0 + 0.1f, p.V + 0.1f, u1 - 0.1f, p.V + 0.19f, Palette.Cream, Surface.Plastic, 0.06f);
        }

        static void BarberPole(MeshData m, in ShopPart p)
        {
            float u = p.U, z = p.Z - 0.11f, low = p.V + 0.08f, high = p.V + p.H - 0.08f;
            BusinessArt.Solid(m, u - 0.035f, low, p.Z - 0.11f, u + 0.035f, low + 0.04f, p.Z, Palette.Charcoal, Surface.Metal);
            BusinessArt.Solid(m, u - 0.035f, high - 0.04f, p.Z - 0.11f, u + 0.035f, high, p.Z, Palette.Charcoal, Surface.Metal);
            m.Prism(u, p.V, z, 0.085f, 0.085f, 0.08f, 8, Palette.Steel, Surface.Metal);
            m.Prism(u, high, z, 0.085f, 0.02f, 0.08f, 8, Palette.Steel, Surface.Metal);
            // Twisted stripes: each facet of each slice takes the colour of its place on the helix.
            const int Sides = 8, Slices = 8;
            float step = (high - low) / Slices;
            for (int k = 0; k < Slices; k++)
                for (int i = 0; i < Sides; i++)
                {
                    int turn = (i + k) % 4;
                    int colour = turn == 0 ? Palette.BrickRed : turn == 2 ? Palette.GlassDeep : Palette.Cream;
                    double a = i * Math.PI * 2 / Sides, b = (i + 1) * Math.PI * 2 / Sides;
                    var p0 = new P3(u + 0.065f * (float)Math.Sin(a), low + k * step, z + 0.065f * (float)Math.Cos(a));
                    var p1 = new P3(u + 0.065f * (float)Math.Sin(b), low + k * step, z + 0.065f * (float)Math.Cos(b));
                    var up = new P3(0f, step, 0f);
                    m.Quad(p0, p1, p1 + up, p0 + up, colour, Surface.Plastic);
                }
        }

        // ------------------------------------------------------------ window displays

        /// <summary>Sill, shelves and goods standing in a shop window, within 0.26 m in front of the glass.</summary>
        static void Display(MeshData m, SignSpec s, in ShopPart p)
        {
            var b = s.Business;
            var f = Side(0f, p.Z, false);
            float u0 = p.U - p.W * 0.5f, u1 = p.U + p.W * 0.5f;
            var random = new CityRandom(s.Value, CityStream.Detail, CityRandom.Id("window " + (int)Math.Round(p.U * 10)));
            // A deep sill carries the lower goods.
            float deck = p.V + 0.07f;
            m.Ledge(f, u0, p.V, u1, deck, 0.24f, Palette.DarkTimber, Surface.Wood);
            bool mannequins = b.Category == BusinessCategory.Clothing && p.H >= 1.15f;
            bool furniture = b.Category == BusinessCategory.Furniture;
            bool shelf = !mannequins && !furniture && p.H >= 1.1f;
            float upper = p.V + Math.Min(0.62f, p.H * 0.52f);
            if (shelf) m.Ledge(f, u0, upper - 0.035f, u1, upper, 0.2f, b.Accent, Surface.Wood);

            float pitch = mannequins ? 0.62f : furniture ? 0.8f : b.Category == BusinessCategory.Bookshop ? 0.42f : 0.46f;
            int across = Math.Max(1, Math.Min(4, (int)(p.W / pitch)));
            for (int level = 0; level < (shelf ? 2 : 1); level++)
            {
                float v = level == 0 ? deck : upper;
                float room = Math.Min(0.42f, (level == 0 && shelf ? upper - 0.05f : p.V + p.H) - v - 0.03f);
                if (mannequins) room = p.H - 0.12f;
                for (int i = 0; i < across; i++)
                {
                    float u = u0 + (i + 0.5f) * p.W / across;
                    int pick = random.Int(0, 5);
                    Goods(m, b, f, u, v, p.Z - 0.12f, Math.Min(room, 1.3f), pick, ref random);
                }
            }
        }

        static readonly int[] GoodsColours =
            { Palette.BrickRed, Palette.Ochre, Palette.DustyBlue, Palette.Sage, Palette.Peach, Palette.HedgeGreen, Palette.Butter, Palette.Terracotta };

        /// <summary>One article, or a small group, at (u, v) in a window; z is the middle of the sill.</summary>
        static void Goods(MeshData m, Business b, in Face f, float u, float v, float z, float room, int pick, ref CityRandom random)
        {
            if (room < 0.12f) return;
            // Toybox goods are a size up, so that they read from the bus; mannequins are already life size.
            float k = b.Category == BusinessCategory.Clothing && room >= 0.9f ? 1f : 1.3f;
            room /= k;
            float X(float x) => u + (x - u) * k;
            float Y(float y) => v + (y - v) * k;
            var face = f;
            void Icon(BusinessIcon icon, float above, float size, float from, float proud, int ink, int alt) =>
                BusinessArt.Icon(m, face, icon, u, Y(v + above), size * k, from, proud, ink, alt, true);
            int one = random.Pick(GoodsColours), two = random.Pick(GoodsColours);
            void Box(float x, float y, float w, float h, float d, int color, int surface = Surface.Plastic) =>
                m.Box(X(x), Y(y), z, w * k, h * k, d * k, color, surface);
            void Round(float x, float y, float r, float top, float h, int color, int surface = Surface.Plastic) =>
                m.Prism(X(x), Y(y), z, r * k, top * k, h * k, 6, color, surface);
            switch (b.Category)
            {
                case BusinessCategory.Bakery:
                    if (pick < 2)
                        for (int i = -1; i <= 0; i++)
                        {
                            Round(u + i * 0.13f + 0.065f, v, 0.062f, 0.05f, 0.05f, Palette.ClayRoof);
                            Round(u + i * 0.13f + 0.065f, v + 0.05f, 0.05f, 0f, 0.035f, Palette.Ochre);
                        }
                    else if (pick < 4)
                    {
                        Box(u, v, 0.26f, 0.04f, 0.13f, Palette.DarkTimber, Surface.Wood);
                        Round(u, v + 0.04f, 0.095f, 0.07f, 0.065f, Palette.BrickBrown); Round(u, v + 0.105f, 0.07f, 0f, 0.045f, Palette.Ochre);
                    }
                    else Icon(BusinessIcon.Pretzel, 0.14f, 0.27f, 0.1f, 0.025f, Palette.ClayRoof, Palette.Cream);
                    break;
                case BusinessCategory.Cafe:
                    if (pick < 4)
                    {
                        Round(u, v, 0.08f, 0.08f, 0.012f, Palette.Cream);
                        Round(u, v + 0.012f, 0.038f, 0.055f, 0.085f, one);
                        Box(u + 0.065f, v + 0.04f, 0.03f, 0.04f, 0.02f, one);
                    }
                    else { Round(u, v, 0.065f, 0.08f, 0.09f, Palette.Cream); Round(u, v + 0.09f, 0.08f, 0f, 0.06f, two); Box(u + 0.09f, v + 0.045f, 0.06f, 0.025f, 0.025f, Palette.Cream); }
                    break;
                case BusinessCategory.Restaurant:
                    if (pick < 3)
                    {
                        float h = Math.Min(0.2f, room - 0.09f);
                        Round(u, v, 0.045f, 0.045f, h, pick == 0 ? Palette.ForestDark : pick == 1 ? Palette.BrickBrown : Palette.GlassDeep);
                        Round(u, v + h, 0.02f, 0.016f, 0.08f, Palette.DarkStone);
                    }
                    else Icon(pick < 5 ? BusinessIcon.Cutlery : BusinessIcon.Wineglass, 0.14f, 0.26f, 0.11f, 0.02f, Palette.Cream, one);
                    break;
                case BusinessCategory.Supermarket:
                {
                    Box(u, v, 0.3f, 0.09f, 0.15f, Palette.Ochre, Surface.Wood);
                    int fruit = pick < 2 ? Palette.BrickRed : pick < 4 ? Palette.CanopyBright : Palette.Terracotta;
                    for (int i = -1; i <= 1; i++) Round(u + i * 0.09f, v + 0.09f, 0.045f, 0.022f, 0.06f, fruit);
                    break;
                }
                case BusinessCategory.Pharmacy:
                    if (pick == 0) Icon(BusinessIcon.Cross, 0.15f, 0.28f, 0.1f, 0.025f, Palette.HedgeGreen, Palette.Cream);
                    else
                    {
                        float h = Math.Min(room - 0.05f, 0.08f + pick * 0.02f);
                        Round(u, v, 0.055f, 0.055f, h, pick < 3 ? Palette.GlassSky : pick < 5 ? Palette.Cream : Palette.Sage);
                        Round(u, v + h, 0.03f, 0.03f, 0.035f, Palette.BrickBrown);
                    }
                    break;
                case BusinessCategory.Bookshop:
                {
                    float x = u - 0.13f;
                    for (int i = 0; i < 4; i++)
                    {
                        float w = (float)random.Range(0.04, 0.065), h = Math.Min(room, (float)random.Range(0.17, 0.29));
                        Box(x + w * 0.5f, v, w, h, 0.12f, GoodsColours[(pick + i * 3) % GoodsColours.Length]);
                        x += w + 0.006f;
                    }
                    break;
                }
                case BusinessCategory.Clothing:
                    if (room >= 0.9f)
                    {
                        // A mannequin: stand, skirt or hips, chest, shoulders and head.
                        float h = Math.Min(1.25f, room);
                        Round(u, v, 0.09f, 0.09f, 0.02f, Palette.Steel, Surface.Metal);
                        Box(u, v + 0.02f, 0.025f, h * 0.4f, 0.025f, Palette.Steel, Surface.Metal);
                        Round(u, v + h * 0.4f, pick < 3 ? 0.11f : 0.085f, 0.065f, h * 0.18f, two, Surface.Fabric);
                        Round(u, v + h * 0.58f, 0.065f, 0.105f, h * 0.2f, one, Surface.Fabric);
                        Round(u, v + h * 0.78f, 0.105f, 0.03f, h * 0.05f, one, Surface.Fabric);
                        Round(u, v + h * 0.83f, 0.03f, 0.055f, h * 0.08f, Palette.Peach);
                        Round(u, v + h * 0.91f, 0.055f, 0f, h * 0.08f, Palette.Peach);
                    }
                    else Icon(pick < 3 ? BusinessIcon.Shirt : pick < 5 ? BusinessIcon.Shoe : BusinessIcon.Hanger, 0.15f, 0.28f, 0.1f, 0.025f, one, Palette.Cream);
                    break;
                case BusinessCategory.Electronics:
                {
                    float w = 0.24f + 0.012f * pick, h = Math.Min(room - 0.07f, w * 0.65f);
                    Box(u, v, 0.11f, 0.015f, 0.09f, Palette.Charcoal, Surface.Metal);
                    Box(u, v + 0.015f, 0.03f, 0.04f, 0.03f, Palette.Charcoal, Surface.Metal);
                    Box(u, v + 0.055f, w, h, 0.035f, Palette.Charcoal, Surface.Metal);
                    // Just proud of the screen's body.
                    m.Panel(f, X(u - w * 0.5f + 0.02f), Y(v + 0.07f), X(u + w * 0.5f - 0.02f), Y(v + 0.04f + h), pick < 3 ? Palette.GlassSky : one, Surface.Lamp,
                        0.12f + 0.0175f * k + 0.002f);
                    break;
                }
                case BusinessCategory.Toys:
                    if (pick < 2)
                    {
                        Box(u - 0.06f, v, 0.11f, 0.11f, 0.11f, one); Box(u + 0.065f, v, 0.11f, 0.11f, 0.11f, two);
                        Box(u, v + 0.11f, 0.11f, Math.Min(0.11f, room - 0.11f), 0.11f, Palette.BrickRed);
                    }
                    else if (pick < 4) { Round(u, v, 0.05f, 0.095f, 0.07f, one); Round(u, v + 0.07f, 0.095f, 0f, 0.08f, two); }
                    else { Round(u, v, 0.085f, 0.03f, Math.Min(0.24f, room - 0.06f), two); Round(u, v + Math.Min(0.22f, room - 0.08f), 0.045f, 0.045f, 0.06f, Palette.Peach); }
                    break;
                case BusinessCategory.Barber:
                    if (pick < 4) { Round(u, v, 0.04f, 0.04f, Math.Min(0.14f, room - 0.05f), one); Box(u, v + Math.Min(0.14f, room - 0.05f), 0.025f, 0.04f, 0.025f, Palette.Charcoal); }
                    else Icon(pick == 4 ? BusinessIcon.Scissors : BusinessIcon.Comb, 0.14f, 0.24f, 0.1f, 0.02f, Palette.Steel, Palette.Cream);
                    break;
                case BusinessCategory.Music:
                    if (pick < 4)
                        Icon(BusinessIcon.Record, Math.Min(0.16f, room * 0.5f), Math.Min(0.32f, room), 0.1f, 0.018f, Palette.Charcoal, one);
                    else
                    {
                        // A little guitar on its stand.
                        Round(u, v, 0.085f, 0.07f, 0.11f, Palette.Ochre, Surface.Wood);
                        Round(u, v + 0.11f, 0.055f, 0.05f, 0.08f, Palette.Ochre, Surface.Wood);
                        Box(u, v + 0.19f, 0.03f, Math.Max(0.05f, Math.Min(0.2f, room - 0.2f)), 0.025f, Palette.DarkTimber, Surface.Wood);
                    }
                    break;
                case BusinessCategory.Furniture:
                    if (pick < 3)
                    {
                        // A chair: legs, seat, back.
                        Box(u - 0.11f, v, 0.035f, 0.18f, 0.12f, Palette.DarkTimber, Surface.Wood);
                        Box(u + 0.11f, v, 0.035f, 0.18f, 0.12f, Palette.DarkTimber, Surface.Wood);
                        Box(u, v + 0.18f, 0.27f, 0.06f, 0.14f, one, Surface.Fabric);
                        m.Box(u, Y(v + 0.24f), z + 0.045f * k, 0.26f * k, Math.Max(0.05f, Math.Min(0.24f, room - 0.24f)) * k, 0.05f * k, two, Surface.Fabric);
                    }
                    else
                    {
                        float h = Math.Max(0.3f, Math.Min(0.55f, room));
                        Round(u, v, 0.08f, 0.08f, 0.025f, Palette.Bronze, Surface.Metal);
                        Box(u, v + 0.02f, 0.02f, h - 0.15f, 0.02f, Palette.Bronze, Surface.Metal);
                        Round(u, v + h - 0.14f, 0.095f, 0.055f, 0.14f, pick == 3 ? Palette.Butter : one, Surface.Fabric);
                    }
                    break;
                case BusinessCategory.Hotel:
                    Round(u, v, 0.055f, 0.08f, 0.1f, Palette.Terracotta);
                    Round(u, v + 0.1f, 0.095f, 0f, Math.Max(0.05f, Math.Min(0.22f, room - 0.1f)), Palette.HedgeGreen, Surface.Vegetation);
                    break;
                default:
                    if (b.Icon == BusinessIcon.Flower || b.Icon == BusinessIcon.Leaf)
                    {
                        Round(u, v, 0.05f, 0.075f, 0.11f, Palette.Terracotta);
                        Round(u, v + 0.11f, 0.095f, 0.03f, 0.07f, Palette.HedgeGreen, Surface.Vegetation);
                        for (int i = -1; i <= 1; i++) Round(u + i * 0.06f, v + 0.16f + (i == 0 ? 0.04f : 0f), 0.035f, 0f, 0.055f, one, Surface.Vegetation);
                    }
                    else if (pick < 3) Icon(b.Icon, 0.15f, 0.26f, 0.1f, 0.025f, one, Palette.Cream);
                    else
                    {
                        Box(u, v, 0.2f, 0.13f, 0.13f, one, Surface.Matte);
                        Box(u, v + 0.13f, 0.14f, 0.08f, 0.11f, two, Surface.Matte);
                    }
                    break;
            }
        }
    }
}
