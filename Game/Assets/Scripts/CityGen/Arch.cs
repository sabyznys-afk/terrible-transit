using System;
using System.Collections.Generic;

namespace TerribleTransit.CityGen
{
    /// <summary>How high neighbours cover the left (-x), right (+x) and rear (+z) walls, in metres; zero is open.</summary>
    public readonly struct PartyWalls
    {
        public readonly float Left, Right, Back;
        public PartyWalls(float left, float right, float back) { Left = left; Right = right; Back = back; }
    }

    /// <summary>
    /// Turns a building spec into geometry. Local frame: x across the front, z into the building, y up from the ground;
    /// the front (street side) is -z. Everything stays inside the footprint apart from balconies, cornices and awnings
    /// (at most 0.9 m), and below <see cref="BuildingSpec.Height"/>.
    /// lod 0 is seen from the street (framed windows, doors, pipes, roof plant); lod 1 is the skyline (masses, roof
    /// shape and window rhythm). The family builders make the body and the street front; <c>Dresser</c> then finishes
    /// flanks, rear and roof from the geometry they left, and gives the facades their depth at lod 0: surrounds that
    /// set the glass back, door and shop portals, cornices, quoins and ribs.
    /// </summary>
    public static partial class Arch
    {
        public const float MaxOverhang = 0.9f;
        /// <summary>Plinth under every building, so none shows a gap on uneven ground.</summary>
        public const float Plinth = 0.6f;

        /// <summary>
        /// Triangle limits per building. Towers and landmarks are few, so they get more. <see cref="Budget"/> is the
        /// ceiling for an ordinary building seen from the street; the city's average must stay under
        /// <see cref="AverageBudget"/>.
        /// </summary>
        public const int Budget = 2600, AverageBudget = 1600, SkylineBudget = 180, LandmarkBudget = 3000, LandmarkSkylineBudget = 500;

        /// <summary>Builds a building with every wall open: no neighbour is assumed to abut.</summary>
        public static void Build(MeshData mesh, BuildingSpec spec, int lod) => Build(mesh, spec, lod, default(PartyWalls));

        /// <summary>
        /// As <see cref="Build(MeshData, BuildingSpec, int)"/>, leaving walls that a neighbour covers without new windows
        /// or fittings (see <see cref="PartyWallsOf"/>).
        /// </summary>
        public static void Build(MeshData mesh, BuildingSpec spec, int lod, in PartyWalls party)
        {
            mesh.SetFrame(spec.Footprint.Center, spec.Footprint.Yaw);
            float w = (float)spec.Footprint.Width, d = (float)spec.Footprint.Depth;
            var random = new CityRandom(unchecked((int)spec.Variant), CityStream.Detail, spec.Id);
            int triangle = mesh.TriangleCount;
            bool monument = Monuments(mesh, spec, w, d, lod, ref random);
            if (!monument && !(OldTown(mesh, spec, w, d, lod, ref random) || Modern(mesh, spec, w, d, lod, ref random) || Works(mesh, spec, w, d, lod, ref random)))
                Plain(mesh, spec, w, d);
            if (!monument) new Dresser(mesh, spec, lod, triangle, party).Run();
            mesh.ResetFrame();
        }

        /// <summary>
        /// Height up to which each flank and the rear of a building is covered by an abutting neighbour. Buildings in
        /// <paramref name="near"/> that do not touch, and the building itself, are ignored.
        /// </summary>
        public static PartyWalls PartyWallsOf(BuildingSpec spec, IEnumerable<BuildingSpec> near)
        {
            var box = spec.Footprint;
            float hw = (float)box.Width * 0.5f, hd = (float)box.Depth * 0.5f;
            float left = 0f, right = 0f, back = 0f;
            foreach (var other in near)
            {
                if (other == spec || (other.Footprint.Center.X == box.Center.X && other.Footprint.Center.Z == box.Center.Z)) continue;
                float reach = (float)(box.Width + box.Depth + other.Footprint.Width + other.Footprint.Depth) * 0.5f + 1f;
                if (P2.Distance(box.Center, other.Footprint.Center) > reach) continue;
                float wall = (float)Math.Min(other.WallHeight, other.Height);
                if (Covers(box, other.Footprint, box.AxisX, box.AxisZ, hw, hd)) right = Math.Max(right, wall);
                if (Covers(box, other.Footprint, box.AxisX * -1, box.AxisZ, hw, hd)) left = Math.Max(left, wall);
                if (Covers(box, other.Footprint, box.AxisZ, box.AxisX, hd, hw)) back = Math.Max(back, wall);
            }
            return new PartyWalls(left, right, back);
        }

        /// <summary>Whether the other footprint stands just outside one wall over at least four fifths of its length.</summary>
        static bool Covers(in OBB box, in OBB other, P2 outward, P2 along, float outHalf, float alongHalf)
        {
            const int samples = 10;
            var ox = other.AxisX; var oz = other.AxisZ;
            int inside = 0;
            for (int i = 0; i < samples; i++)
            {
                var p = box.Center + outward * (outHalf + 0.7) + along * (alongHalf * (2.0 * (i + 0.5) / samples - 1.0)) - other.Center;
                if (Math.Abs(P2.Dot(p, ox)) <= other.Width * 0.5 && Math.Abs(P2.Dot(p, oz)) <= other.Depth * 0.5) inside++;
            }
            return inside >= 8;
        }

        /// <summary>Fallback for a family with no builder. A test fails if any family reaches it.</summary>
        static void Plain(MeshData mesh, BuildingSpec spec, float w, float d) =>
            mesh.Box(0f, 0f, 0f, w, (float)spec.Height, d, spec.Wall, Surface.PaintArch);

        public static bool Handles(Family family)
        {
            var spec = new BuildingSpec
            {
                Family = family, Footprint = new OBB(new P2(0, 0), 20, 14, 0), Floors = 4, FloorHeight = 3.2, Height = 30,
                Roof = RoofType.Gable, Wall = Palette.Cream, RoofColor = Palette.ClayRoof, Trim = Palette.Ashlar, Variant = 1, Id = 1
            };
            var mesh = new MeshData();
            var random = new CityRandom(1, CityStream.Detail, 1);
            return Monuments(mesh, spec, 20f, 14f, 1, ref random) || OldTown(mesh, spec, 20f, 14f, 1, ref random) || Modern(mesh, spec, 20f, 14f, 1, ref random) || Works(mesh, spec, 20f, 14f, 1, ref random);
        }

        /// <summary>
        /// Finishes a building from the geometry its family builder left: windows on flanks and rear that would otherwise
        /// be blank, doors, pipes, gutters, balconies, stairs, roof plant, then sills, lintels and glazing bars. Each
        /// addition first checks that nothing already stands there, and stops at the triangle budget.
        /// </summary>
        sealed class Dresser
        {
            const int Front = 0, Right = 1, Back = 2, Left = 3, Up = 4;
            enum Kind { Historic, House, Flats, Commercial, Business, Works }

            /// <summary>Local bounds of one triangle and the way it faces.</summary>
            struct Rec { public float X0, X1, Y0, Y1, Z0, Z1; public int Facing, Surf; public bool Rect; }

            /// <summary>An upright rectangle facing <see cref="Side"/>, at distance P from the middle of the building.</summary>
            struct Slab { public int Side; public float P, U0, U1, V0, V1; }

            /// <summary>One triangle as a given side sees it.</summary>
            struct Hit { public float U0, U1, Y0, Y1, Reach; public bool Glass; }

            [ThreadStatic] static List<Rec> _shared;
            [ThreadStatic] static List<Hit>[] _sharedSides;

            /// <summary>Per side, only what stands within this distance of the outer wall plane: most tests look no deeper.</summary>
            const float Depth = 2f;

            readonly MeshData _m;
            readonly BuildingSpec _s;
            readonly PartyWalls _party;
            readonly List<Rec> _r;
            readonly List<Hit>[] _sides;
            readonly List<Slab> _walls = new List<Slab>();
            readonly int _lod, _first, _cap;
            readonly float _hw, _hd, _fh, _wallTop, _cos, _sin;
            readonly Kind _kind;
            readonly bool _tower;
            readonly int _trim, _glass;
            CityRandom _random;
            int _scanned;

            public Dresser(MeshData m, BuildingSpec s, int lod, int firstTriangle, in PartyWalls party)
            {
                _m = m; _s = s; _lod = lod; _first = firstTriangle; _party = party; _scanned = firstTriangle;
                _r = _shared ?? (_shared = new List<Rec>(4096));
                _r.Clear();
                if (_sharedSides == null)
                    _sharedSides = new[] { new List<Hit>(1024), new List<Hit>(1024), new List<Hit>(1024), new List<Hit>(1024) };
                _sides = _sharedSides;
                foreach (var side in _sides) side.Clear();
                _hw = (float)s.Footprint.Width * 0.5f; _hd = (float)s.Footprint.Depth * 0.5f;
                double yaw = s.Footprint.Yaw * Math.PI / 180.0;
                _cos = (float)Math.Cos(yaw); _sin = (float)Math.Sin(yaw);
                _wallTop = (float)Math.Min(s.WallHeight, s.Height);
                _fh = Math.Max(2.4f, (float)Math.Min(s.WallHeight, s.Height - 1.4) / Math.Max(1, s.Floors));
                _tower = s.Family == Family.OfficeTower || s.Family == Family.TowerNeedle || s.Family == Family.TowerCrown || s.Family == Family.TowerTwin;
                bool large = s.Landmark || s.Family == Family.OfficeTower;
                _cap = lod == 0 ? (large ? LandmarkBudget : Budget) : (large ? LandmarkSkylineBudget : SkylineBudget);
                _kind = KindOf(s.Family);
                int trim = _kind == Kind.Flats ? Palette.TowerConcrete : _kind == Kind.Commercial ? Palette.Limestone
                    : _kind == Kind.Business ? Palette.Steel : _kind == Kind.Works ? Palette.Ashlar : s.Trim;
                _trim = trim != s.Wall ? trim : s.Wall == Palette.Limestone ? Palette.DarkStone : Palette.Limestone;
                _glass = s.Wall == Palette.GlassDeep || s.Wall == Palette.Charcoal ? Palette.GlassSky : Palette.GlassDeep;
                _random = new CityRandom(unchecked((int)s.Variant), CityStream.Detail, s.Id ^ 0xD4E55UL);
            }

            static Kind KindOf(Family f)
            {
                switch (f)
                {
                    case Family.DetachedHouse: case Family.SemiDetached: return Kind.House;
                    case Family.PostWarSlab: case Family.ModernResidential: return Kind.Flats;
                    case Family.Commercial: case Family.DepartmentStore: return Kind.Commercial;
                    case Family.OfficeBlock: case Family.OfficeTower: return Kind.Business;
                    case Family.Warehouse: case Family.Factory: case Family.FreightShed: return Kind.Works;
                    default: return Kind.Historic;
                }
            }

            public void Run()
            {
                Scan();
                FindWalls();
                if (_lod > 0) { Skyline(); return; }
                bool ordinary = !_s.Landmark && _s.Family != Family.OfficeTower;
                if (ordinary)
                {
                    Doors();
                    FillWalls();
                    // the street front first: it is what the passengers see
                    Portals();
                    Shopfronts();
                    Surrounds(Front, _cap - 500);
                    Fittings();
                    Masonry();
                }
                if (_s.Roof == RoofType.Flat && ordinary) RoofPlant();
                if (ordinary)
                {
                    int target = _kind == Kind.House ? HouseSideTarget : SideTarget;
                    Surrounds(Back, target);
                    Surrounds(Right, target);
                    Surrounds(Left, target);
                }
                Frames();
                GlazingBars();
            }

            bool Room(int triangles) => _m.TriangleCount - _first + triangles <= _cap;

            // ------------------------------------------------------------ reading the geometry

            /// <summary>Records every triangle added since the last call.</summary>
            void Scan()
            {
                var p = _m.Positions; var n = _m.Normals;
                float cx = (float)_s.Footprint.Center.X, cz = (float)_s.Footprint.Center.Z;
                for (; _scanned < _m.TriangleCount; _scanned++)
                {
                    int a = _m.Triangles[_scanned * 3], b = _m.Triangles[_scanned * 3 + 1], c = _m.Triangles[_scanned * 3 + 2];
                    float dx = p[a * 3] - cx, dz = p[a * 3 + 2] - cz;
                    float ax = dx * _cos - dz * _sin, az = dx * _sin + dz * _cos, ay = p[a * 3 + 1];
                    dx = p[b * 3] - cx; dz = p[b * 3 + 2] - cz;
                    float bx = dx * _cos - dz * _sin, bz = dx * _sin + dz * _cos, by = p[b * 3 + 1];
                    dx = p[c * 3] - cx; dz = p[c * 3 + 2] - cz;
                    float ex = dx * _cos - dz * _sin, ez = dx * _sin + dz * _cos, ey = p[c * 3 + 1];
                    var rec = new Rec
                    {
                        X0 = Math.Min(ax, Math.Min(bx, ex)), X1 = Math.Max(ax, Math.Max(bx, ex)),
                        Y0 = Math.Min(ay, Math.Min(by, ey)), Y1 = Math.Max(ay, Math.Max(by, ey)),
                        Z0 = Math.Min(az, Math.Min(bz, ez)), Z1 = Math.Max(az, Math.Max(bz, ez)),
                        Facing = -1, Surf = _m.Attributes[a * 2 + 1]
                    };
                    float nx = n[a * 3] * _cos - n[a * 3 + 2] * _sin, nz = n[a * 3] * _sin + n[a * 3 + 2] * _cos, ny = n[a * 3 + 1];
                    if (ny > 0.99f) rec.Facing = Up;
                    else if (nz < -0.99f) rec.Facing = Front;
                    else if (nx > 0.99f) rec.Facing = Right;
                    else if (nz > 0.99f) rec.Facing = Back;
                    else if (nx < -0.99f) rec.Facing = Left;
                    if (rec.Facing >= 0 && rec.Facing < Up)
                    {
                        bool endOn = rec.Facing == Right || rec.Facing == Left;
                        float au = endOn ? az : ax, bu = endOn ? bz : bx, eu = endOn ? ez : ex;
                        float lo = endOn ? rec.Z0 : rec.X0, hi = endOn ? rec.Z1 : rec.X1;
                        float wide = hi - lo, area = wide * (rec.Y1 - rec.Y0);
                        float twice = Math.Abs((bu - au) * (ey - ay) - (eu - au) * (by - ay));
                        // half a rectangle has all three corners on it; a gable or a slice of an arched head has not
                        bool Corner(float u, float y) => (u - lo < 0.01f || hi - u < 0.01f) && (y - rec.Y0 < 0.01f || rec.Y1 - y < 0.01f);
                        rec.Rect = area > 0.01f && twice >= area * 0.98f && Corner(au, ay) && Corner(bu, by) && Corner(eu, ey);
                    }
                    _r.Add(rec);
                    for (int k = 0; k < 4; k++)
                    {
                        View(rec, k, out float u0, out float u1, out float reach);
                        if (reach > Floor0(k)) _sides[k].Add(new Hit { U0 = u0, U1 = u1, Y0 = rec.Y0, Y1 = rec.Y1, Reach = reach, Glass = rec.Surf == Surface.Lamp });
                    }
                }
            }

            float Floor0(int k) => (k == Front || k == Back ? _hd : _hw) - Depth;

            /// <summary>Extent along a wall and the furthest reach outwards, seen from side <paramref name="k"/>.</summary>
            static void View(in Rec r, int k, out float u0, out float u1, out float reach)
            {
                switch (k)
                {
                    case Front: u0 = r.X0; u1 = r.X1; reach = -r.Z0; break;
                    case Right: u0 = r.Z0; u1 = r.Z1; reach = r.X1; break;
                    case Back: u0 = -r.X1; u1 = -r.X0; reach = r.Z1; break;
                    default: u0 = -r.Z1; u1 = -r.Z0; reach = -r.X0; break;
                }
            }

            /// <summary>Whether nothing on side k stands further out than p + slack within the rectangle.</summary>
            bool Free(int k, float p, float u0, float u1, float v0, float v1, float slack = 0.015f, bool glassOnly = false)
            {
                float limit = p + slack;
                v0 += 0.005f; v1 -= 0.005f; u0 += 0.005f; u1 -= 0.005f;
                if (limit >= Floor0(k))
                {
                    var side = _sides[k];
                    for (int i = 0; i < side.Count; i++)
                    {
                        var h = side[i];
                        if (h.Reach > limit && h.Y1 > v0 && h.Y0 < v1 && h.U1 > u0 && h.U0 < u1 && (h.Glass || !glassOnly)) return false;
                    }
                    return true;
                }
                // a deeply recessed plane: look through everything
                for (int i = 0; i < _r.Count; i++)
                {
                    var r = _r[i];
                    if (r.Y1 <= v0 || r.Y0 >= v1 || (glassOnly && r.Surf != Surface.Lamp)) continue;
                    View(r, k, out float a, out float b, out float reach);
                    if (reach > limit && b > u0 && a < u1) return false;
                }
                return true;
            }

            void FindWalls()
            {
                foreach (var r in _r)
                {
                    if (!r.Rect || r.Y1 - r.Y0 < 2.2f || r.Y0 > _wallTop - 1f) continue;
                    if (r.Surf != Surface.PaintArch && r.Surf != Surface.Brick && r.Surf != Surface.Stone && r.Surf != Surface.Concrete
                        && r.Surf != Surface.Metal && r.Surf != Surface.Wood) continue;
                    View(r, r.Facing, out float u0, out float u1, out float p);
                    if (u1 - u0 < 2.4f) continue;
                    Keep(_walls, new Slab { Side = r.Facing, P = p, U0 = u0, U1 = u1, V0 = r.Y0, V1 = r.Y1 });
                }
                // rear first: it is what shows blank from the next street
                _walls.Sort((a, b) => Order(a).CompareTo(Order(b)));
            }

            /// <summary>Adds a rectangle once: a quad is two triangles with the same bounds.</summary>
            static void Keep(List<Slab> list, in Slab s)
            {
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    var o = list[i];
                    // rounding differs between the two halves once the building is turned
                    if (o.Side == s.Side && Near(o.P, s.P) && Near(o.U0, s.U0) && Near(o.U1, s.U1) && Near(o.V0, s.V0) && Near(o.V1, s.V1)) return;
                }
                list.Add(s);
            }

            static bool Near(float a, float b) => Math.Abs(a - b) < 0.01f;

            static int Order(in Slab s) => (s.Side == Back ? 0 : s.Side == Right ? 1 : s.Side == Left ? 2 : 3) * 1000000 + (int)(s.V0 * 100f) * 100 + (int)(s.U0 * 2f + 100f);

            float Covered(int side) => side == Right ? _party.Right : side == Left ? _party.Left : side == Back ? _party.Back : 0f;

            /// <summary>The share of a wall's width that already has glass on it.</summary>
            float Glazed(in Slab wall)
            {
                const int cells = 32;
                long mask = 0;
                float step = (wall.U1 - wall.U0) / cells;
                foreach (var r in _r)
                {
                    if (r.Surf != Surface.Lamp || r.Facing != wall.Side || r.Y1 <= wall.V0 || r.Y0 >= wall.V1) continue;
                    View(r, wall.Side, out float a, out float b, out float reach);
                    if (reach < wall.P || reach > wall.P + 0.3f) continue;
                    for (int i = 0; i < cells; i++)
                    {
                        float u = wall.U0 + (i + 0.5f) * step;
                        if (u >= a && u <= b) mask |= 1L << i;
                    }
                }
                int count = 0;
                for (int i = 0; i < cells; i++) if ((mask & (1L << i)) != 0) count++;
                return count / (float)cells;
            }

            // ------------------------------------------------------------ drawing on a wall

            /// <summary>The plane at distance p on side k; u is measured from the middle of the building.</summary>
            static Face At(int k, float p)
            {
                switch (k)
                {
                    case Front: return new Face(new P3(0f, 0f, -p), new P3(1f, 0f, 0f), new P3(0f, 0f, -1f), 0f);
                    case Right: return new Face(new P3(p, 0f, 0f), new P3(0f, 0f, 1f), new P3(1f, 0f, 0f), 0f);
                    case Back: return new Face(new P3(0f, 0f, p), new P3(-1f, 0f, 0f), new P3(0f, 0f, 1f), 0f);
                    default: return new Face(new P3(-p, 0f, 0f), new P3(0f, 0f, -1f), new P3(-1f, 0f, 0f), 0f);
                }
            }

            /// <summary>How far something on this plane may stand out and stay inside the overhang limit.</summary>
            float Reach(int k, float p, float wanted) =>
                Math.Min(wanted, (k == Front || k == Back ? _hd : _hw) + MaxOverhang - 0.02f - p);

            void Panel(int k, float p, float u0, float v0, float u1, float v1, int color, int surface, float proud = 0.04f)
            {
                var f = At(k, p);
                _m.Panel(f, u0, v0, u1, v1, color, surface, Reach(k, p, proud));
                Scan();
            }

            void Sill(int k, float p, float u0, float v0, float u1, float v1, float depth, int color, int surface)
            {
                depth = Reach(k, p, depth);
                if (depth < 0.02f) return;
                var f = At(k, p);
                _m.Sill(f, u0, v0, u1, v1, depth, color, surface);
                Scan();
            }

            void Ledge(int k, float p, float u0, float v0, float u1, float v1, float depth, int color, int surface)
            {
                depth = Reach(k, p, depth);
                if (depth < 0.02f) return;
                var f = At(k, p);
                _m.Ledge(f, u0, v0, u1, v1, depth, color, surface);
                Scan();
            }

            void Strip(int k, float p, float u, float v0, float v1, float width, float depth, int color, int surface)
            {
                depth = Reach(k, p, depth);
                if (depth < 0.02f) return;
                var f = At(k, p);
                _m.Strip(f, u, v0, v1, width, depth, color, surface);
                Scan();
            }

            /// <summary>A thin bar seen from both sides (balcony and stair rails), rising from (u0, v0) to (u1, v1).</summary>
            void Rail(int k, float p, float u0, float v0, float u1, float v1, float stand, float thick)
            {
                var f = At(k, p);
                stand = Reach(k, p, stand);
                if (u1 < u0)
                {
                    float u = u0, v = v0;
                    u0 = u1; v0 = v1; u1 = u; v1 = v;
                }
                P3 a = f.At(u0, v0, stand), b = f.At(u0, v0 + thick, stand), c = f.At(u1, v1 + thick, stand), d = f.At(u1, v1, stand);
                _m.Quad(a, b, c, d, Palette.Charcoal, Surface.Metal);
                _m.Quad(d, c, b, a, Palette.Charcoal, Surface.Metal);
                Scan();
            }

            // ------------------------------------------------------------ doors

            /// <summary>A service or back door; works also get a loading door over a dock.</summary>
            void Doors()
            {
                if (_kind == Kind.Works) Door(true);
                Door(false);
            }

            void Door(bool dock)
            {
                bool works = _kind == Kind.Works;
                float wide = dock ? 3f : 1.1f, tall = dock ? Math.Min(3.4f, _fh * 0.72f) : 2.15f;
                foreach (var wall in _walls)
                {
                    if (wall.V0 > 0.8f || wall.Side == Front || Covered(wall.Side) > 0f || !Room(40)) continue;
                    float sill = dock ? 0.9f : Math.Max(wall.V0, 0.15f);
                    float top = sill + tall;
                    float room = wall.U1 - wall.U0 - wide - 0.8f;
                    if (top + 0.4f > wall.V1 || room < 0f) continue;
                    int steps = Math.Max(1, (int)(room / 0.4f));
                    int start = _random.Int(0, steps);
                    for (int i = 0; i <= steps; i++)
                    {
                        float u = wall.U0 + 0.4f + room * ((start + i) % (steps + 1)) / steps;
                        int k = wall.Side; float p = wall.P;
                        if (!Free(k, p, u - 0.15f, u + wide + 0.15f, sill, top + 0.35f)) continue;
                        Panel(k, p, u - 0.12f, sill, u + wide + 0.12f, top + 0.12f, _trim, Surface.Stone, 0.02f);
                        if (dock)
                        {
                            Panel(k, p, u, sill, u + wide, top, Palette.Steel, Surface.Metal, 0.045f);
                            for (int rib = 1; rib <= 5; rib++)
                                Panel(k, p, u, sill + tall * rib / 6f, u + wide, sill + tall * rib / 6f + 0.06f, Palette.Charcoal, Surface.Metal, 0.06f);
                            Ledge(k, p, u - 0.4f, 0f, u + wide + 0.4f, sill, 0.8f, Palette.TowerConcrete, Surface.Concrete);
                        }
                        else
                        {
                            int leaf = _random.Pick(new[] { Palette.DarkTimber, Palette.HedgeGreen, Palette.DustyBlue, Palette.BrickRed });
                            Panel(k, p, u, sill, u + wide, top, works || _kind == Kind.Business ? Palette.Steel : leaf, Surface.Wood, 0.045f);
                            Sill(k, p, u - 0.15f, 0f, u + wide + 0.15f, sill, 0.35f, Palette.DarkStone, Surface.Stone);
                        }
                        Ledge(k, p, u - 0.25f, top + 0.18f, u + wide + 0.25f, top + 0.3f, dock ? 0.85f : 0.6f,
                              works ? Palette.Steel : _s.RoofColor, works ? Surface.Metal : Surface.Plastic);
                        return;
                    }
                }
            }

            // ------------------------------------------------------------ windows

            /// <summary>A grid of windows on each flank and rear wall the family builder left mostly blank.</summary>
            void FillWalls()
            {
                float pitch, width, share, tallest = 1.8f;
                switch (_kind)
                {
                    case Kind.Historic: pitch = 2.7f; width = 1.05f; share = 0.54f; break;
                    case Kind.House: pitch = 3.1f; width = 1.0f; share = 0.46f; break;
                    case Kind.Flats: pitch = 2.9f; width = 1.35f; share = 0.48f; break;
                    case Kind.Commercial: pitch = 2.8f; width = 1.35f; share = 0.55f; break;
                    case Kind.Business: pitch = 2.7f; width = 1.9f; share = 0.62f; tallest = 2.3f; break;
                    default: pitch = 4.2f; width = 1.7f; share = 0.4f; tallest = 2.2f; break;
                }
                float tall = Math.Min(tallest, _fh * share);
                foreach (var wall in _walls)
                {
                    if (wall.Side == Front || Glazed(wall) > 0.3f) continue;
                    float span = wall.U1 - wall.U0 - 0.6f;
                    int columns = Math.Max(1, (int)(span / pitch));
                    float bay = span / columns, ww = Math.Min(width, bay * 0.6f);
                    // a stairwell on the rear breaks the grid with half-landing windows
                    int stair = wall.Side == Back && columns >= 3 && _kind != Kind.Works && _kind != Kind.Business ? _random.Int(0, columns - 1) : -1;
                    int rows = (int)Math.Ceiling(wall.V1 / _fh);
                    float open = Covered(wall.Side);
                    for (int row = 0; row < rows; row++)
                        for (int i = 0; i < columns; i++)
                        {
                            float u = wall.U0 + 0.3f + (i + 0.5f) * bay;
                            float half = (i == stair ? ww * 0.7f : ww) * 0.5f;
                            float v0 = row * _fh + _fh * (i == stair ? 0.68f : 0.3f), v1 = v0 + (i == stair ? tall * 0.75f : tall);
                            if (v0 < wall.V0 + 0.15f || v1 > wall.V1 - 0.2f || v0 < open + 0.1f) continue;
                            if (!Free(wall.Side, wall.P, u - half - 0.2f, u + half + 0.2f, v0 - 0.15f, v1 + 0.15f) || !Room(2)) continue;
                            Panel(wall.Side, wall.P, u - half, v0, u + half, v1, _glass, Surface.Lamp);
                        }
                }
            }

            /// <summary>The windows on one side, lowest first.</summary>
            List<Slab> Windows(int side)
            {
                var list = new List<Slab>();
                float outer = side == Front || side == Back ? _hd : _hw;
                foreach (var r in _r)
                {
                    if (!r.Rect || r.Surf != Surface.Lamp || r.Facing != side) continue;
                    View(r, side, out float u0, out float u1, out float p);
                    if (p < outer - 1.5f || u1 - u0 < 0.45f || r.Y1 - r.Y0 < 0.5f || r.Y1 - r.Y0 > 3.2f) continue;
                    Keep(list, new Slab { Side = side, P = p, U0 = u0, U1 = u1, V0 = r.Y0, V1 = r.Y1 });
                }
                list.Sort((a, b) => a.V0 != b.V0 ? a.V0.CompareTo(b.V0) : a.U0.CompareTo(b.U0));
                return list;
            }

            // ------------------------------------------------------------ pipes, stairs, balconies, units

            void Fittings()
            {
                Gutters();
                Pipes();
                ulong v = _s.Variant >> 7;
                if ((_kind == Kind.Flats && v % 3 == 0) || (_kind == Kind.Works && v % 2 == 0) || (_kind == Kind.Commercial && v % 3 == 0)) FireStairs();
                if (_kind == Kind.Flats || (_kind == Kind.Historic && v % 2 == 0 && (_s.District == DistrictType.Residential || _s.District == DistrictType.Waterfront)))
                    Balconies();
                if (_kind == Kind.Business) Fins();
                if (_kind == Kind.Works) Vents();
                if (_kind == Kind.Flats || _kind == Kind.Commercial || _kind == Kind.Business || (_kind == Kind.Historic && v % 3 == 1)) Units();
            }

            void Gutters()
            {
                bool course = _kind == Kind.Historic || _kind == Kind.Commercial;
                foreach (var wall in _walls)
                {
                    if (wall.Side == Front) continue;
                    float open = Covered(wall.Side);
                    int k = wall.Side; float p = wall.P;
                    if (_s.Roof != RoofType.Flat && wall.V1 > _wallTop - 1.2f && wall.V1 > open && Room(6) && Free(k, p, wall.U0, wall.U1, wall.V1 - 0.14f, wall.V1))
                        Sill(k, p, wall.U0, wall.V1 - 0.14f, wall.U1, wall.V1, 0.16f, Palette.Charcoal, Surface.Metal);
                    float line = _fh;
                    if (course && line > open && line > wall.V0 + 0.5f && line < wall.V1 - 0.5f && Room(6) && Free(k, p, wall.U0, wall.U1, line - 0.08f, line + 0.1f))
                        Sill(k, p, wall.U0, line - 0.08f, wall.U1, line + 0.1f, 0.1f, _trim, Surface.Stone);
                }
            }

            /// <summary>Downpipes with hoppers at the rear corners and the back of each flank.</summary>
            void Pipes()
            {
                if (_kind == Kind.Business) return;
                int color = _kind == Kind.Historic && (_s.Variant & 8) != 0 ? Palette.CopperPatina : _kind == Kind.Works ? Palette.Steel : Palette.Charcoal;
                foreach (var wall in _walls)
                {
                    if (wall.Side == Front) continue;
                    float bottom = Math.Max(Math.Max(wall.V0, 0.05f), Covered(wall.Side)), top = wall.V1 - 0.15f;
                    if (top - bottom < 2f) continue;
                    int ends = wall.Side == Back && _kind != Kind.House ? 2 : 1;
                    for (int e = 0; e < ends; e++)
                    {
                        // the rear end of a flank is u1 on the right wall and u0 on the left
                        float u = wall.Side == Right || e == 1 ? wall.U1 - 0.22f : wall.U0 + 0.22f;
                        if (!Room(12) || !Free(wall.Side, wall.P, u - 0.14f, u + 0.14f, bottom, top, 0.015f, true)) continue;
                        Strip(wall.Side, wall.P, u, bottom, top, 0.13f, 0.17f, color, Surface.Metal);
                        Sill(wall.Side, wall.P, u - 0.17f, top - 0.28f, u + 0.17f, top, 0.26f, color, Surface.Metal);
                    }
                }
            }

            /// <summary>The tallest rear wall at least <paramref name="width"/> wide.</summary>
            bool RearWall(float width, out Slab best)
            {
                best = default;
                foreach (var wall in _walls)
                    if (wall.Side == Back && wall.U1 - wall.U0 >= width && wall.V1 - wall.V0 > best.V1 - best.V0) best = wall;
                return best.V1 > best.V0;
            }

            /// <summary>A zig-zag escape stair down the rear wall.</summary>
            void FireStairs()
            {
                if (!RearWall(4.5f, out var wall)) return;
                const int k = Back; float p = wall.P;
                float u0 = (_s.Variant & 16) != 0 ? wall.U1 - 3.3f : wall.U0 + 0.6f, u1 = u0 + 2.7f;
                int floors = Math.Min(7, (int)((wall.V1 - 1.2f) / _fh));
                if (floors < 1 || Covered(k) > 0f || !Free(k, p, u0, u1, 0.3f, floors * _fh + 1.1f, 0.2f)) return;
                float below = Math.Max(wall.V0, 0.1f);
                float head = floors * _fh + 0.95f;
                // two uprights from the ground to the top rail carry every landing
                Rail(k, p, u0 + 0.02f, 0f, u0 + 0.12f, 0f, 0.78f, head);
                Rail(k, p, u1 - 0.12f, 0f, u1 - 0.02f, 0f, 0.78f, head);
                for (int i = 1; i <= floors && Room(30); i++)
                {
                    float level = i * _fh;
                    Ledge(k, p, u0, level - 0.08f, u1, level, 0.8f, Palette.Steel, Surface.Metal);
                    Rail(k, p, u0, level + 0.95f, u1, level + 0.95f, 0.78f, 0.08f);
                    bool forward = (i & 1) == 0;
                    float a = forward ? u0 + 0.35f : u1 - 0.35f, b = forward ? u1 - 0.35f : u0 + 0.35f;
                    // the flight: a sloping stringer and its handrail
                    Rail(k, p, a, below - 0.1f, b, level - 0.18f, 0.62f, 0.18f);
                    Rail(k, p, a, below + 0.85f, b, level + 0.77f, 0.64f, 0.06f);
                    below = level;
                }
            }

            /// <summary>Balconies with railings on one or two columns of rear windows.</summary>
            void Balconies()
            {
                var windows = Windows(Back);
                if (windows.Count == 0) return;
                float first = windows[_random.Int(0, windows.Count - 1)].U0;
                float second = windows[_random.Int(0, windows.Count - 1)].U0;
                foreach (var w in windows)
                {
                    if (Math.Abs(w.U0 - first) > 0.1f && (Math.Abs(w.U0 - second) > 0.1f || Math.Abs(second - first) < 2f)) continue;
                    float floor = (float)Math.Floor(w.V0 / _fh) * _fh;
                    float centre = (w.U0 + w.U1) * 0.5f, half = Math.Min(1.05f, (w.U1 - w.U0) * 0.5f + 0.3f);
                    float a = centre - half, b = centre + half;
                    float wall = w.P - 0.04f;
                    if (floor < _fh * 0.9f || floor < Covered(Back) + 0.2f || w.U1 - w.U0 > 2.4f || !Room(30)) continue;
                    if (!Free(Back, wall, a, b, floor - 0.15f, floor + 1.15f, 0.15f)) continue;
                    // the door below the window is a solid leaf, so each storey reads as its own door
                    if (w.V0 - floor > 0.2f) Panel(Back, wall, w.U0, floor + 0.08f, w.U1, w.V0, Palette.DarkTimber, Surface.Wood);
                    Ledge(Back, wall, a, floor - 0.12f, b, floor + 0.06f, 0.75f, _trim, Surface.Concrete);
                    for (int end = 0; end < 2 && Room(4); end++)
                    {
                        float u = end == 0 ? a + 0.16f : b - 0.16f;
                        if (Free(Back, wall, u - 0.06f, u + 0.06f, floor - 0.5f, floor - 0.14f))
                            Bracket(Back, wall, u, floor - 0.12f, 0.36f, 0.55f, 0.1f, _trim, Surface.Concrete);
                    }
                    Rail(Back, wall, a, floor + 0.98f, b, floor + 0.98f, 0.72f, 0.08f);
                    for (int i = 0; i < 3; i++)
                    {
                        float u = a + (b - a - 0.06f) * i * 0.5f;
                        Panel(Back, wall, u, floor + 0.06f, u + 0.06f, floor + 0.98f, Palette.Charcoal, Surface.Metal, 0.72f);
                    }
                }
            }

            /// <summary>Metal fins between the glazing bays of the flanks and rear.</summary>
            void Fins()
            {
                foreach (var wall in _walls)
                {
                    if (wall.Side == Front) continue;
                    float bottom = Math.Max(Math.Max(wall.V0, _fh), Covered(wall.Side)), top = wall.V1 - 0.1f;
                    if (top - bottom < 3f) continue;
                    int columns = Math.Max(1, (int)((wall.U1 - wall.U0 - 0.6f) / 2.7f));
                    float bay = (wall.U1 - wall.U0 - 0.6f) / columns;
                    for (int i = 0; i <= columns && Room(6); i++)
                    {
                        float u = wall.U0 + 0.3f + i * bay;
                        if (!Free(wall.Side, wall.P, u - 0.07f, u + 0.07f, bottom, top)) continue;
                        Strip(wall.Side, wall.P, u, bottom, top, 0.12f, 0.22f, Palette.Steel, Surface.Metal);
                    }
                }
            }

            /// <summary>Louvred vents high on the walls and one duct up the back.</summary>
            void Vents()
            {
                bool duct = false;
                foreach (var wall in _walls)
                {
                    if (wall.Side == Front || wall.V1 < Covered(wall.Side) + 1.5f) continue;
                    float v = wall.V1 - 1.15f;
                    float u = (float)_random.Range(wall.U0 + 0.4f, Math.Max(wall.U0 + 0.5f, wall.U1 - 1.6f));
                    if (Room(8) && Free(wall.Side, wall.P, u - 0.1f, u + 1.3f, v - 0.1f, v + 0.85f))
                    {
                        Panel(wall.Side, wall.P, u, v, u + 1.2f, v + 0.75f, Palette.Charcoal, Surface.Metal, 0.03f);
                        for (int i = 0; i < 3; i++)
                            Panel(wall.Side, wall.P, u + 0.08f, v + 0.1f + i * 0.22f, u + 1.12f, v + 0.2f + i * 0.22f, Palette.Steel, Surface.Metal, 0.06f);
                    }
                    for (int attempt = 0; attempt < 5 && !duct && wall.Side == Back; attempt++)
                    {
                        float d = (float)_random.Range(wall.U0 + 0.8f, Math.Max(wall.U0 + 0.9f, wall.U1 - 0.8f));
                        float bottom = Math.Max(0.4f, Covered(Back)), top = wall.V1 - 0.3f;
                        if (top - bottom < 2f || !Room(16) || !Free(Back, wall.P, d - 0.35f, d + 0.35f, bottom, top)) continue;
                        Strip(Back, wall.P, d, bottom, top, 0.45f, 0.35f, Palette.Steel, Surface.Metal);
                        Ledge(Back, wall.P, d - 0.3f, top, d + 0.3f, top + 0.18f, 0.45f, Palette.Charcoal, Surface.Metal);
                        duct = true;
                    }
                }
            }

            /// <summary>Air conditioning units under a few rear and flank windows.</summary>
            void Units()
            {
                int want = _random.Int(2, _kind == Kind.Historic ? 3 : 5);
                for (int side = Back; side != Front && want > 0; side = side == Back ? Right : side == Right ? Left : Front)
                {
                    var windows = Windows(side);
                    for (int attempt = 0; attempt < windows.Count && want > 0 && Room(12); attempt++)
                    {
                        var w = windows[_random.Int(0, windows.Count - 1)];
                        float u = w.U0 + 0.05f, wall = w.P - 0.04f, v = w.V0 - 0.66f;
                        if (v < Math.Max(_fh, Covered(side)) || !Free(side, wall, u, u + 0.8f, v, w.V0 - 0.12f)) continue;
                        Ledge(side, wall, u, v, u + 0.8f, v + 0.5f, 0.3f, Palette.TowerConcrete, Surface.Metal);
                        Panel(side, wall, u + 0.1f, v + 0.07f, u + 0.55f, v + 0.43f, Palette.Charcoal, Surface.Metal, 0.31f);
                        want--;
                    }
                }
            }

            // ------------------------------------------------------------ roof

            /// <summary>Access hut, plant and vents on the largest flat roof.</summary>
            void RoofPlant()
            {
                Rec roof = default; float best = 0f;
                foreach (var r in _r)
                {
                    float w = r.X1 - r.X0, d = r.Z1 - r.Z0;
                    if (r.Facing != Up || w < 4f || d < 4f || r.Y0 < _wallTop * 0.55f || r.Surf == Surface.Lamp || r.Surf == Surface.Vegetation) continue;
                    if (w * d > best) { best = w * d; roof = r; }
                }
                float head = Math.Min(2.4f, (float)_s.Height - roof.Y1);
                if (best <= 0f || head < 0.35f) return;
                int items = _kind == Kind.Business || _kind == Kind.Works ? 7 : 5;
                for (int i = 0; i < items; i++)
                {
                    bool hut = i == 0 && head >= 1.4f, plant = i == 1 || i == 2;
                    float w = hut ? 2.4f : plant ? 1.8f : 0.6f, d = hut ? 2.2f : plant ? 1.1f : 0.6f;
                    float h = hut ? head : Math.Min(head - 0.05f, plant ? 0.9f : 0.7f);
                    for (int attempt = 0; attempt < 6; attempt++)
                    {
                        float ax = roof.X0 + 0.7f, bx = roof.X1 - 0.7f - w, az = roof.Z0 + 0.7f, bz = roof.Z1 - 0.7f - d;
                        if (bx <= ax || bz <= az || !Room(24)) break;
                        float x = (float)_random.Range(ax, bx), z = (float)_random.Range(az, bz);
                        if (!Clear(x - 0.2f, x + w + 0.2f, z - 0.2f, z + d + 0.2f, roof.Y1)) continue;
                        _m.Box(x + w * 0.5f, roof.Y1, z + d * 0.5f, w, h, d, hut ? _s.Wall : plant ? Palette.Steel : Palette.TowerConcrete,
                               hut ? Surface.PaintArch : Surface.Metal);
                        if (hut)
                            _m.Panel(MeshData.Wall(0, x + w * 0.5f, z + d * 0.5f, w, d, roof.Y1), 0.4f, 0f, 1.3f, Math.Min(h - 0.1f, 2f),
                                     Palette.DarkTimber, Surface.Wood, 0.03f);
                        else if (plant)
                        {
                            float y = roof.Y1 + h + 0.02f;
                            _m.Quad(new P3(x + 0.25f, y, z + 0.2f), new P3(x + 0.25f, y, z + d - 0.2f), new P3(x + 0.95f, y, z + d - 0.2f),
                                    new P3(x + 0.95f, y, z + 0.2f), Palette.Charcoal, Surface.Metal);
                        }
                        Scan();
                        break;
                    }
                }
            }

            bool Clear(float x0, float x1, float z0, float z1, float y)
            {
                foreach (var r in _r)
                    if (r.Y1 > y + 0.05f && r.X1 > x0 && r.X0 < x1 && r.Z1 > z0 && r.Z0 < z1) return false;
                return true;
            }

            // ------------------------------------------------------------ depth

            /// <summary>Past this many triangles the flanks and rear keep their plain sills and lintels.</summary>
            const int SideTarget = 1500, HouseSideTarget = 700;

            /// <summary>Whether a new piece may stand on this rectangle of the plane: nothing proud of it, no glass on it.</summary>
            bool Open(int k, float p, float u0, float u1, float v0, float v1) =>
                Free(k, p, u0, u1, v0, v1) && Free(k, p, u0, u1, v0, v1, -0.02f, true);

            void Bracket(int k, float p, float u, float v, float drop, float depth, float thick, int color, int surface)
            {
                depth = Reach(k, p, depth);
                if (depth < 0.02f) return;
                var f = At(k, p);
                _m.Bracket(f, u, v, drop, depth, thick, color, surface);
                Scan();
            }

            /// <summary>
            /// Jambs, head and sill round the windows of one side, standing far enough out that the glass reads as
            /// set back in the wall. Lowest windows first, while the building is under <paramref name="limit"/>.
            /// </summary>
            void Surrounds(int side, int limit)
            {
                float jamb, head, depth;
                bool raised = false;
                switch (_kind)
                {
                    case Kind.Historic: jamb = 0.11f; head = 0.16f; depth = 0.12f; raised = true; break;
                    case Kind.House: jamb = 0.09f; head = 0.12f; depth = 0.1f; break;
                    case Kind.Flats: jamb = 0.07f; head = 0.09f; depth = 0.15f; break;
                    case Kind.Commercial: jamb = 0.1f; head = 0.12f; depth = 0.13f; break;
                    case Kind.Business: jamb = 0.07f; head = 0.08f; depth = 0.17f; break;
                    default: jamb = 0.13f; head = 0.2f; depth = 0.11f; raised = true; break;
                }
                bool keystones = _kind == Kind.Historic && _s.Variant % 3 == 2;
                foreach (var w in Windows(side))
                {
                    if (_m.TriangleCount - _first + 36 > limit) return;
                    float wide = w.U1 - w.U0, tall = w.V1 - w.V0;
                    if (wide < 0.6f || wide > 3.4f || tall < 0.55f || tall > 3.1f || w.V0 > _wallTop + 0.2f) continue;
                    // the piece's back face sits just inside the wall, its front clear of the glass
                    float q = w.P - 0.1f, out_ = depth + 0.1f, top = w.V1 + head;
                    // only the lower floors get the heavier lintel
                    bool lintel = raised && w.V0 < _fh * 2f && side == Front
                        && Open(side, w.P, w.U0 - jamb - 0.05f, w.U1 + jamb + 0.05f, w.V1 + 0.005f, top + 0.02f);
                    float up = lintel ? w.V1 : top;
                    bool left = Open(side, w.P, w.U0 - jamb, w.U0, w.V0, up), right = Open(side, w.P, w.U1, w.U1 + jamb, w.V0, up);
                    bool over = !lintel && Open(side, w.P, w.U0, w.U1, w.V1 + 0.005f, top);
                    if (left) Strip(side, q, w.U0 - jamb * 0.5f, w.V0, up, jamb, out_, _trim, Surface.Stone);
                    if (right) Strip(side, q, w.U1 + jamb * 0.5f, w.V0, up, jamb, out_, _trim, Surface.Stone);
                    if (lintel) Ledge(side, q, w.U0 - jamb - 0.05f, w.V1, w.U1 + jamb + 0.05f, top, out_ + 0.05f, _trim, Surface.Stone);
                    else if (over) Sill(side, q, w.U0, w.V1, w.U1, top, out_, _trim, Surface.Stone);
                    if (w.V0 > 0.4f && Open(side, w.P, w.U0 - jamb, w.U1 + jamb, w.V0 - 0.12f, w.V0))
                        Sill(side, q, w.U0 - jamb - 0.04f, w.V0 - 0.12f, w.U1 + jamb + 0.04f, w.V0, out_ + 0.07f, _trim, Surface.Stone);
                    if (keystones && lintel && w.V0 > 2.5f && Room(6)
                        && Free(side, w.P + depth + 0.05f, (w.U0 + w.U1) * 0.5f - 0.1f, (w.U0 + w.U1) * 0.5f + 0.1f, top - 0.2f, top + 0.08f))
                        Strip(side, q, (w.U0 + w.U1) * 0.5f, w.V1 - 0.04f, top + 0.07f, 0.2f, out_ + 0.09f, _trim, Surface.Stone);
                }
            }

            /// <summary>Upright rectangles of one material on the front, within a size range: doors and shop windows.</summary>
            List<Slab> Openings(bool glass, float maxSill, float minTall, float maxTall, float minWide, float maxWide)
            {
                var list = new List<Slab>();
                foreach (var r in _r)
                {
                    if (!r.Rect || r.Facing != Front) continue;
                    if (glass ? r.Surf != Surface.Lamp : r.Surf != Surface.Wood && !(_kind == Kind.Works && r.Surf == Surface.Metal)) continue;
                    View(r, Front, out float u0, out float u1, out float p);
                    float tall = r.Y1 - r.Y0;
                    if (p < _hd - 2.4f || r.Y0 > maxSill || tall < minTall || tall > maxTall || u1 - u0 < minWide || u1 - u0 > maxWide) continue;
                    Keep(list, new Slab { Side = Front, P = p, U0 = u0, U1 = u1, V0 = r.Y0, V1 = r.Y1 });
                }
                list.Sort((a, b) => a.U0 != b.U0 ? a.U0.CompareTo(b.U0) : a.V0.CompareTo(b.V0));
                return list;
            }

            /// <summary>Deep jambs and a canopy round the front doors, so the door sits in a recess.</summary>
            void Portals()
            {
                bool works = _kind == Kind.Works;
                var doors = Openings(false, 1.25f, 1.7f, works ? 4.6f : 3.6f, 0.75f, works ? 6f : 3.2f);
                int color = works ? Palette.Steel : _trim;
                int surface = works ? Surface.Metal : Surface.Stone;
                const float jamb = 0.2f;
                int made = 0;
                foreach (var d in doors)
                {
                    if (made >= (works ? 5 : 3) || !Room(48)) break;
                    float q = d.P - 0.1f, top = d.V1 + 0.17f;
                    // nothing already on the door's own plane or proud of it, above the door
                    bool head = Free(Front, d.P, d.U0 - jamb - 0.1f, d.U1 + jamb + 0.1f, d.V1 + 0.005f, d.V1 + 0.22f, -0.02f);
                    float up = head ? top : d.V1;
                    bool left = Open(Front, d.P, d.U0 - jamb, d.U0, Math.Max(d.V0, 0.52f), up);
                    bool right = Open(Front, d.P, d.U1, d.U1 + jamb, Math.Max(d.V0, 0.52f), up);
                    if (!left && !right && !head) continue;
                    made++;
                    if (left) Strip(Front, q, d.U0 - jamb * 0.5f, d.V0, up, jamb, 0.38f, color, surface);
                    if (right) Strip(Front, q, d.U1 + jamb * 0.5f, d.V0, up, jamb, 0.38f, color, surface);
                    if (!head) continue;
                    Ledge(Front, q, d.U0 - jamb - 0.1f, d.V1 + 0.01f, d.U1 + jamb + 0.1f, top, works ? 0.5f : 0.62f, color, surface);
                    if (works) continue;
                    for (int end = 0; end < 2; end++)
                    {
                        float u = end == 0 ? d.U0 - jamb * 0.5f : d.U1 + jamb * 0.5f;
                        if ((end == 0 ? left : right) && Room(4))
                            Bracket(Front, q + 0.38f, u, d.V1 + 0.01f, 0.34f, 0.2f, 0.12f, color, surface);
                    }
                }
            }

            /// <summary>Piers between shop windows, a head over them and a stall riser under them.</summary>
            void Shopfronts()
            {
                if (_kind == Kind.Works || _kind == Kind.House) return;
                bool stone = _kind == Kind.Historic || _kind == Kind.Business;
                int color = stone ? _trim : _s.Wall == Palette.Charcoal ? Palette.Limestone : Palette.Charcoal;
                if (_s.Variant % 4 == 1) color = Palette.DarkTimber;
                int made = 0;
                foreach (var w in Openings(true, 1.6f, 1.3f, 4.2f, 1.6f, 14f))
                {
                    if (made >= 8 || !Room(30)) break;
                    float q = w.P - 0.1f;
                    // under an awning the piers stop short of its valance
                    float top = w.V1 + 0.1f;
                    if (!Free(Front, w.P, w.U0 - 0.2f, w.U1 + 0.2f, w.V1 - 0.3f, w.V1 + 0.1f)) top = w.V1 - 0.32f;
                    float foot = Math.Min(w.V0, 0.52f);
                    bool left = Open(Front, w.P, w.U0 - 0.2f, w.U0, 0.52f, top), right = Open(Front, w.P, w.U1, w.U1 + 0.2f, 0.52f, top);
                    if (left) Strip(Front, q, w.U0 - 0.1f, foot, top, 0.2f, 0.36f, color, Surface.Stone);
                    if (right) Strip(Front, q, w.U1 + 0.1f, foot, top, 0.2f, 0.36f, color, Surface.Stone);
                    if (top > w.V1 && Open(Front, w.P, w.U0, w.U1, w.V1 + 0.005f, top))
                        Sill(Front, q, w.U0, w.V1, w.U1, top, 0.36f, color, Surface.Stone);
                    if (w.V0 > 0.6f && Open(Front, w.P, w.U0, w.U1, 0.52f, w.V0 - 0.005f))
                        Sill(Front, q, w.U0, 0.5f, w.U1, w.V0, 0.2f, color, Surface.Stone);
                    made++;
                }
            }

            /// <summary>The trim of a masonry or industrial wall: cornice, quoins or pilasters, ribs.</summary>
            void Masonry()
            {
                if (_kind == Kind.Works) { Ribs(); return; }
                if (_kind == Kind.Business || _kind == Kind.Flats) return;
                bool historic = _kind == Kind.Historic;
                bool brackets = historic && (_s.Variant & 4) != 0;
                foreach (var wall in _walls)
                {
                    int k = wall.Side; float p = wall.P;
                    if (wall.V1 < _wallTop - 0.7f || wall.V1 < Covered(k) + 0.5f || !Room(12)) continue;
                    float u0 = wall.U0, u1 = wall.U1, v = wall.V1 - 0.28f;
                    if (!Open(k, p, u0, u1, v, v + 0.18f)) continue;
                    if (k == Front)
                    {
                        Ledge(k, p, u0, v, u1, v + 0.18f, 0.24f, _trim, Surface.Stone);
                        if (!brackets) continue;
                        int n = Math.Min(10, (int)((u1 - u0) / 0.9f));
                        for (int i = 0; i < n && Room(4); i++)
                        {
                            float u = u0 + (u1 - u0) * (i + 0.5f) / n;
                            if (Free(k, p, u - 0.07f, u + 0.07f, v - 0.22f, v - 0.005f))
                                Bracket(k, p, u, v, 0.2f, 0.18f, 0.12f, _trim, Surface.Stone);
                        }
                    }
                    else Sill(k, p, u0, v, u1, v + 0.18f, 0.16f, _trim, Surface.Stone);
                }
                // a gutter along the front eaves of pitched houses
                if (_kind == Kind.House && _s.Roof != RoofType.Flat)
                    foreach (var wall in _walls)
                        if (wall.Side == Front && Room(6) && Free(Front, wall.P, wall.U0, wall.U1, wall.V1 - 0.09f, wall.V1))
                            Sill(Front, wall.P, wall.U0, wall.V1 - 0.09f, wall.U1, wall.V1, 0.17f, Palette.Charcoal, Surface.Metal);

                int pick = (int)((_s.Variant >> 3) % 3);
                if (pick == 0) Quoins();
                else if (pick == 1) Pilasters();
                // a string course over the ground floor where the builder left none
                if (historic || _kind == Kind.House)
                    foreach (var wall in _walls)
                    {
                        float v = _fh - 0.06f;
                        if (wall.Side != Front || wall.V0 > v - 0.3f || wall.V1 < v + 0.5f || !Room(6)) continue;
                        if (Open(Front, wall.P, wall.U0, wall.U1, v, v + 0.14f))
                            Sill(Front, wall.P, wall.U0, v, wall.U1, v + 0.14f, 0.13f, _trim, Surface.Stone);
                    }
            }

            /// <summary>Whether a front wall reaches the left (-1) or right corner of the building.</summary>
            bool AtCorner(in Slab wall, int end) => wall.Side == Front && wall.P > _hd - 0.5f && (end < 0 ? wall.U0 < -_hw + 0.1f : wall.U1 > _hw - 0.1f);

            /// <summary>Alternating long and short stones up the two street corners, showing on front and flank.</summary>
            void Quoins()
            {
                for (int end = -1; end <= 1; end += 2)
                    foreach (var wall in _walls)
                    {
                        if (!AtCorner(wall, end)) continue;
                        float p = wall.P, corner = end < 0 ? wall.U0 : wall.U1;
                        int i = 0;
                        for (float v = Math.Max(wall.V0, 0.62f); v + 0.34f < wall.V1 - 0.32f && Room(10); v += 0.66f, i++)
                        {
                            float len = (i & 1) == 0 ? 0.52f : 0.32f, turn = 0.84f - len;
                            float a = end < 0 ? corner : corner - len, b = a + len;
                            if (!Open(Front, p, a, b, v, v + 0.34f)) continue;
                            int side = end < 0 ? Left : Right;
                            // u runs toward +z on the right and toward -z on the left
                            float s0 = end < 0 ? p - turn : -p, s1 = s0 + turn;
                            if (!Open(side, Math.Abs(corner), s0, s1, v, v + 0.34f)) continue;
                            float x = corner + end * 0.06f - end * (len + 0.06f) * 0.5f;
                            _m.Box(x, v, -p - 0.06f + (turn + 0.06f) * 0.5f, len + 0.06f, 0.34f, turn + 0.06f, _trim, Surface.Stone);
                            Scan();
                        }
                    }
            }

            /// <summary>A flat pilaster with a cap at each street corner.</summary>
            void Pilasters()
            {
                for (int end = -1; end <= 1; end += 2)
                    foreach (var wall in _walls)
                    {
                        if (!AtCorner(wall, end) || !Room(16)) continue;
                        float u = end < 0 ? wall.U0 + 0.22f : wall.U1 - 0.22f;
                        float bottom = Math.Max(wall.V0, 0.52f), top = wall.V1 - 0.3f;
                        if (top - bottom < 2f || !Open(Front, wall.P, u - 0.2f, u + 0.2f, bottom, top)) continue;
                        Strip(Front, wall.P, u, bottom, top - 0.22f, 0.34f, 0.11f, _trim, Surface.Stone);
                        Ledge(Front, wall.P, u - 0.22f, top - 0.22f, u + 0.22f, top, 0.18f, _trim, Surface.Stone);
                    }
            }

            /// <summary>Upright ribs standing out from the walls of halls and sheds.</summary>
            void Ribs()
            {
                int color = (_s.Variant & 2) != 0 ? Palette.Steel : _trim;
                foreach (var wall in _walls)
                {
                    float bottom = Math.Max(Math.Max(wall.V0, 0.5f), Covered(wall.Side)), top = wall.V1 - 0.45f;
                    if (top - bottom < 2.4f) continue;
                    int columns = Math.Max(1, (int)((wall.U1 - wall.U0 - 0.4f) / 3.2f));
                    float bay = (wall.U1 - wall.U0 - 0.4f) / columns;
                    for (int i = 0; i <= columns && Room(6); i++)
                    {
                        float u = wall.U0 + 0.2f + i * bay;
                        if (Open(wall.Side, wall.P, u - 0.11f, u + 0.11f, bottom, top))
                            Strip(wall.Side, wall.P, u, bottom, top, 0.2f, 0.14f, color, color == Palette.Steel ? Surface.Metal : Surface.Stone);
                    }
                }
            }

            // ------------------------------------------------------------ window surrounds

            /// <summary>A sill under and a lintel over every window that has neither.</summary>
            void Frames()
            {
                bool lintels = _kind != Kind.Business && _kind != Kind.Flats;
                foreach (int side in new[] { Front, Back, Right, Left })
                    foreach (var w in Windows(side))
                    {
                        if (!Room(6)) return;
                        // a wide window under a sunshade on offices and ribbon fronts
                        if (_kind == Kind.Business && w.U1 - w.U0 > 3.4f && w.V1 - w.V0 > 0.8f && Room(6)
                            && Open(side, w.P, w.U0, w.U1, w.V1 + 0.01f, w.V1 + 0.14f))
                            Sill(side, w.P - 0.08f, w.U0, w.V1 + 0.01f, w.U1, w.V1 + 0.13f, 0.34f, Palette.Steel, Surface.Metal);
                        if (w.V0 > 0.4f && Free(side, w.P, w.U0, w.U1, w.V0 - 0.12f, w.V0) && Free(side, w.P, w.U0, w.U1, w.V0 - 0.12f, w.V0, -0.02f, true))
                            Sill(side, w.P - 0.1f, w.U0 - 0.08f, w.V0 - 0.11f, w.U1 + 0.08f, w.V0, 0.18f, _trim, Surface.Stone);
                        if (lintels && w.U1 - w.U0 <= 2.8f && Room(2) && Open(side, w.P, w.U0 - 0.07f, w.U1 + 0.07f, w.V1 + 0.01f, w.V1 + 0.15f))
                            Panel(side, w.P, w.U0 - 0.07f, w.V1 + 0.02f, w.U1 + 0.07f, w.V1 + 0.15f, _trim, Surface.Stone, 0f);
                    }
            }

            /// <summary>Mullions and transoms; shop windows get lights a shopfront's width apart.</summary>
            void GlazingBars()
            {
                if (_kind == Kind.Business) return;
                int bar = _s.Wall == Palette.Cream || _s.Wall == Palette.Limestone ? Palette.DarkTimber : Palette.Cream;
                bool crossed = _kind == Kind.Historic || _kind == Kind.House;
                foreach (int side in new[] { Front, Back, Right, Left })
                    foreach (var w in Windows(side))
                    {
                        float wide = w.U1 - w.U0, tall = w.V1 - w.V0;
                        bool shop = (side == Front || _kind == Kind.Commercial) && w.V0 < 1.6f && tall >= 1.6f && wide >= 1.6f;
                        if (wide < 0.7f || tall < 0.85f || (!shop && wide > 2.2f) || wide > 22f) continue;
                        if (!Room(2)) return;
                        int panes = shop ? Math.Max(2, (int)Math.Round(wide / 1.3f)) : 2;
                        for (int i = 1; i < panes && Room(2); i++)
                        {
                            float u = w.U0 + wide * i / panes;
                            if (Free(side, w.P, u - 0.03f, u + 0.03f, w.V0 + 0.05f, w.V1 - 0.05f, 0.005f))
                                Panel(side, w.P, u - 0.03f, w.V0, u + 0.03f, w.V1, bar, Surface.Wood, 0.012f);
                        }
                        float transom = w.V0 + tall * (shop ? 0.76f : 0.66f);
                        if ((crossed || shop) && Room(2) && Free(side, w.P, w.U0, w.U1, transom, transom + 0.06f, 0.02f))
                            Panel(side, w.P, w.U0, transom, w.U1, transom + 0.06f, bar, Surface.Wood, 0.016f);
                    }
            }

            // ------------------------------------------------------------ skyline

            /// <summary>Window rhythm only: openings on blank walls, then floor lines across large sheets of glass.</summary>
            void Skyline()
            {
                if (!_s.Landmark && _s.Family != Family.OfficeTower)
                {
                    var blank = new List<Slab>();
                    foreach (var wall in _walls)
                        if (wall.Side != Front && wall.V1 > _fh + 1.5f && Glazed(wall) < 0.15f) blank.Add(wall);
                    for (int n = 0; n < blank.Count; n++)
                    {
                        var wall = blank[n];
                        int share = (_cap - (_m.TriangleCount - _first)) / (blank.Count - n) / 2;
                        float from = Math.Max(Math.Max(wall.V0 + 0.3f, _fh * 0.9f), Covered(wall.Side));
                        int rows = (int)((wall.V1 - from - 0.2f) / _fh);
                        float len = wall.U1 - wall.U0;
                        int columns = len >= 7f ? 2 : 1;
                        int step = 1;
                        while (step < 4 && ((rows + step - 1) / step) * columns > share) step++;
                        float bay = len / columns, ww = Math.Min(2f, bay * 0.45f);
                        for (int row = 0; row < rows; row += step)
                            for (int i = 0; i < columns; i++)
                            {
                                float u = wall.U0 + (i + 0.5f) * bay, v0 = from + row * _fh + _fh * 0.25f;
                                float v1 = Math.Min(wall.V1 - 0.15f, v0 + _fh * 0.5f);
                                if (v1 - v0 > 0.4f && Room(2) && Free(wall.Side, wall.P, u - ww * 0.5f, u + ww * 0.5f, v0, v1))
                                    Panel(wall.Side, wall.P, u - ww * 0.5f, v0, u + ww * 0.5f, v1, _glass, Surface.Lamp);
                            }
                    }
                }
                if (_s.Landmark && !_tower) return;

                var sheets = new List<Slab>();
                foreach (var r in _r)
                {
                    if (!r.Rect || r.Surf != Surface.Lamp || r.Y1 - r.Y0 < _fh * 1.7f) continue;
                    View(r, r.Facing, out float u0, out float u1, out float p);
                    if (u1 - u0 < 1.4f) continue;
                    Keep(sheets, new Slab { Side = r.Facing, P = p, U0 = u0, U1 = u1, V0 = r.Y0, V1 = r.Y1 });
                }
                sheets.Sort((a, b) => ((b.U1 - b.U0) * (b.V1 - b.V0)).CompareTo((a.U1 - a.U0) * (a.V1 - a.V0)));
                int band = _s.Wall == Palette.GlassDeep || _s.Wall == Palette.GlassSky ? Palette.TowerStone : _s.Wall;
                for (int n = 0; n < sheets.Count; n++)
                {
                    var g = sheets[n];
                    int share = (_cap - (_m.TriangleCount - _first)) / Math.Max(1, Math.Min(4, sheets.Count - n)) / 2;
                    int first = (int)Math.Floor((g.V0 + 0.6f) / _fh) + 1, last = (int)Math.Floor((g.V1 - 0.6f) / _fh);
                    int count = last - first + 1;
                    if (count <= 0 || share <= 0) continue;
                    int step = Math.Max(1, (count + share - 1) / share);
                    for (int k = first; k <= last && Room(2); k += step)
                        Panel(g.Side, g.P, g.U0, k * _fh - 0.22f, g.U1, k * _fh + 0.22f, band, Surface.PaintArch, 0.015f);
                    float wide = g.U1 - g.U0;
                    int bays = Math.Min(5, (int)(wide / 3f));
                    for (int i = 1; i < bays && Room(2); i++)
                    {
                        float u = g.U0 + wide * i / bays;
                        Panel(g.Side, g.P, u - 0.2f, g.V0, u + 0.2f, g.V1, band, Surface.PaintArch, 0.018f);
                    }
                }
            }
        }
    }
}
