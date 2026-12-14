using System;
using System.Collections.Generic;

namespace TerribleTransit.CityGen
{
    public readonly struct P3
    {
        public readonly float X, Y, Z;
        public P3(float x, float y, float z) { X = x; Y = y; Z = z; }
        public P3(double x, double y, double z) { X = (float)x; Y = (float)y; Z = (float)z; }
        public static P3 operator +(P3 a, P3 b) => new P3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static P3 operator -(P3 a, P3 b) => new P3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static P3 operator *(P3 a, float s) => new P3(a.X * s, a.Y * s, a.Z * s);
        public static P3 Cross(P3 a, P3 b) => new P3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
        public static float Dot(P3 a, P3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        public P3 Normalized { get { float l = (float)Math.Sqrt(Dot(this, this)); return l < 1e-8f ? new P3(0f, 1f, 0f) : this * (1f / l); } }
    }

    /// <summary>One wall of a building, in its own coordinates: u along the wall (left to right seen from outside), v up.</summary>
    public readonly struct Face
    {
        public readonly P3 Origin, Along, Out; public readonly float Length;
        public Face(P3 origin, P3 along, P3 outward, float length) { Origin = origin; Along = along; Out = outward; Length = length; }
        public P3 At(float u, float v, float outOffset = 0f) => Origin + Along * u + new P3(0f, v, 0f) + Out * outOffset;
    }

    /// <summary>
    /// Flat-shaded mesh buffers with the palette index in the first UV and the surface family in the second, as the
    /// TerribleTransit/Toybox shader expects. Winding follows Unity: a quad's normal is cross(b - a, c - a).
    /// Geometry is written in local coordinates and moved to the ground by <see cref="SetFrame"/>.
    /// </summary>
    public sealed class MeshData
    {
        public readonly List<float> Positions = new List<float>(4096);
        public readonly List<float> Normals = new List<float>(4096);
        /// <summary>Two floats per vertex: palette index, surface family.</summary>
        public readonly List<byte> Attributes = new List<byte>(2048);
        public readonly List<int> Triangles = new List<int>(4096);

        float _cx, _cz, _sin, _cos = 1f, _y;

        public int VertexCount => Positions.Count / 3;
        public int TriangleCount => Triangles.Count / 3;

        public void SetFrame(P2 centre, double yawDegrees, double y = 0)
        {
            double r = yawDegrees * Math.PI / 180.0;
            _cx = (float)centre.X; _cz = (float)centre.Z; _sin = (float)Math.Sin(r); _cos = (float)Math.Cos(r); _y = (float)y;
        }

        public void ResetFrame() { _cx = _cz = _sin = _y = 0f; _cos = 1f; }

        void Vertex(P3 p, P3 n, int color, int surface)
        {
            Positions.Add(_cx + p.X * _cos + p.Z * _sin); Positions.Add(_y + p.Y); Positions.Add(_cz - p.X * _sin + p.Z * _cos);
            Normals.Add(n.X * _cos + n.Z * _sin); Normals.Add(n.Y); Normals.Add(-n.X * _sin + n.Z * _cos);
            Attributes.Add((byte)color); Attributes.Add((byte)surface);
        }

        public void Quad(P3 a, P3 b, P3 c, P3 d, int color, int surface)
        {
            var n = P3.Cross(b - a, c - a).Normalized;
            int i = VertexCount;
            Vertex(a, n, color, surface); Vertex(b, n, color, surface); Vertex(c, n, color, surface); Vertex(d, n, color, surface);
            Triangles.Add(i); Triangles.Add(i + 1); Triangles.Add(i + 2);
            Triangles.Add(i); Triangles.Add(i + 2); Triangles.Add(i + 3);
        }

        public void Tri(P3 a, P3 b, P3 c, int color, int surface)
        {
            var n = P3.Cross(b - a, c - a).Normalized;
            int i = VertexCount;
            Vertex(a, n, color, surface); Vertex(b, n, color, surface); Vertex(c, n, color, surface);
            Triangles.Add(i); Triangles.Add(i + 1); Triangles.Add(i + 2);
        }

        // ------------------------------------------------------------ solids

        /// <summary>A box by its base centre: width along x, depth along z, rising from y0. No bottom face.</summary>
        public void Box(float cx, float y0, float cz, float w, float h, float d, int color, int surface, bool top = true)
        {
            float x0 = cx - w * 0.5f, x1 = cx + w * 0.5f, z0 = cz - d * 0.5f, z1 = cz + d * 0.5f, y1 = y0 + h;
            Quad(new P3(x0, y0, z0), new P3(x0, y1, z0), new P3(x1, y1, z0), new P3(x1, y0, z0), color, surface);
            Quad(new P3(x1, y0, z1), new P3(x1, y1, z1), new P3(x0, y1, z1), new P3(x0, y0, z1), color, surface);
            Quad(new P3(x0, y0, z1), new P3(x0, y1, z1), new P3(x0, y1, z0), new P3(x0, y0, z0), color, surface);
            Quad(new P3(x1, y0, z0), new P3(x1, y1, z0), new P3(x1, y1, z1), new P3(x1, y0, z1), color, surface);
            if (top) Quad(new P3(x0, y1, z0), new P3(x0, y1, z1), new P3(x1, y1, z1), new P3(x1, y1, z0), color, surface);
        }

        /// <summary>A pitched roof over a w x d footprint at height y. The ridge runs along x when alongX.</summary>
        public void Gable(float cx, float y, float cz, float w, float d, float rise, bool alongX, int roof, int wall, int wallSurface = CityGen.Surface.PaintArch)
        {
            float x0 = cx - w * 0.5f, x1 = cx + w * 0.5f, z0 = cz - d * 0.5f, z1 = cz + d * 0.5f;
            P3 a = new P3(x0, y, z0), b = new P3(x1, y, z0), c = new P3(x1, y, z1), e = new P3(x0, y, z1);
            if (alongX)
            {
                P3 l = new P3(x0, y + rise, cz), r = new P3(x1, y + rise, cz);
                Quad(a, l, r, b, roof, CityGen.Surface.Plastic);
                Quad(c, r, l, e, roof, CityGen.Surface.Plastic);
                Tri(e, l, a, wall, wallSurface); Tri(b, r, c, wall, wallSurface);
            }
            else
            {
                P3 f = new P3(cx, y + rise, z0), k = new P3(cx, y + rise, z1);
                Quad(e, k, f, a, roof, CityGen.Surface.Plastic);
                Quad(b, f, k, c, roof, CityGen.Surface.Plastic);
                Tri(a, f, b, wall, wallSurface); Tri(c, k, e, wall, wallSurface);
            }
        }

        /// <summary>A hipped roof; a short ridge along the longer side.</summary>
        public void Hip(float cx, float y, float cz, float w, float d, float rise, int roof)
        {
            float x0 = cx - w * 0.5f, x1 = cx + w * 0.5f, z0 = cz - d * 0.5f, z1 = cz + d * 0.5f;
            P3 a = new P3(x0, y, z0), b = new P3(x1, y, z0), c = new P3(x1, y, z1), e = new P3(x0, y, z1);
            if (w >= d)
            {
                float half = Math.Max(0.2f, (w - d) * 0.5f);
                P3 l = new P3(cx - half, y + rise, cz), r = new P3(cx + half, y + rise, cz);
                Quad(a, l, r, b, roof, CityGen.Surface.Plastic); Quad(c, r, l, e, roof, CityGen.Surface.Plastic);
                Tri(e, l, a, roof, CityGen.Surface.Plastic); Tri(b, r, c, roof, CityGen.Surface.Plastic);
            }
            else
            {
                float half = Math.Max(0.2f, (d - w) * 0.5f);
                P3 f = new P3(cx, y + rise, cz - half), k = new P3(cx, y + rise, cz + half);
                Quad(e, k, f, a, roof, CityGen.Surface.Plastic); Quad(b, f, k, c, roof, CityGen.Surface.Plastic);
                Tri(a, f, b, roof, CityGen.Surface.Plastic); Tri(c, k, e, roof, CityGen.Surface.Plastic);
            }
        }

        /// <summary>A mansard: steep sides pulled in by <paramref name="inset"/>, then a flat top.</summary>
        public void Frustum(float cx, float y, float cz, float w, float d, float rise, float inset, int sides, int top, int surface = CityGen.Surface.Plastic)
        {
            float x0 = cx - w * 0.5f, x1 = cx + w * 0.5f, z0 = cz - d * 0.5f, z1 = cz + d * 0.5f, y1 = y + rise;
            P3 a = new P3(x0, y, z0), b = new P3(x1, y, z0), c = new P3(x1, y, z1), e = new P3(x0, y, z1);
            P3 ta = new P3(x0 + inset, y1, z0 + inset), tb = new P3(x1 - inset, y1, z0 + inset),
               tc = new P3(x1 - inset, y1, z1 - inset), te = new P3(x0 + inset, y1, z1 - inset);
            Quad(a, ta, tb, b, sides, surface); Quad(c, tc, te, e, sides, surface);
            Quad(e, te, ta, a, sides, surface); Quad(b, tb, tc, c, sides, surface);
            Quad(ta, te, tc, tb, top, surface);
        }

        /// <summary>An n-sided prism (towers, chimneys, silos, columns); radius may taper to the top.</summary>
        public void Prism(float cx, float y0, float cz, float radius, float topRadius, float h, int sides, int color, int surface, bool cap = true)
        {
            var bottom = new P3[sides]; var upper = new P3[sides];
            for (int i = 0; i < sides; i++)
            {
                double a = (i + 0.5) * Math.PI * 2.0 / sides;
                float sx = (float)Math.Sin(a), sz = (float)Math.Cos(a);
                bottom[i] = new P3(cx + sx * radius, y0, cz + sz * radius);
                upper[i] = new P3(cx + sx * topRadius, y0 + h, cz + sz * topRadius);
            }
            var centre = new P3(cx, y0 + h, cz);
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                if (topRadius > 0.001f) Quad(bottom[i], bottom[j], upper[j], upper[i], color, surface);
                else Tri(bottom[i], bottom[j], new P3(cx, y0 + h, cz), color, surface);
                if (cap && topRadius > 0.001f) Tri(centre, upper[i], upper[j], color, surface);
            }
        }

        /// <summary>A low-poly dome: stacked frusta.</summary>
        public void Dome(float cx, float y, float cz, float radius, float height, int sides, int rings, int color, int surface = CityGen.Surface.Metal)
        {
            float r0 = radius, y0 = y;
            for (int i = 1; i <= rings; i++)
            {
                double a = i * Math.PI * 0.5 / rings;
                float r1 = (float)(radius * Math.Cos(a)), y1 = y + (float)(height * Math.Sin(a));
                Prism(cx, y0, cz, r0, i == rings ? 0f : r1, y1 - y0, sides, color, surface, false);
                r0 = r1; y0 = y1;
            }
        }

        // ------------------------------------------------------------ facades

        /// <summary>The four walls of a w x d body. 0 front (-z), 1 right (+x), 2 back (+z), 3 left (-x).</summary>
        public static Face Wall(int index, float cx, float cz, float w, float d, float y0 = 0f)
        {
            float x0 = cx - w * 0.5f, x1 = cx + w * 0.5f, z0 = cz - d * 0.5f, z1 = cz + d * 0.5f;
            switch (index)
            {
                case 0: return new Face(new P3(x0, y0, z0), new P3(1f, 0f, 0f), new P3(0f, 0f, -1f), w);
                case 1: return new Face(new P3(x1, y0, z0), new P3(0f, 0f, 1f), new P3(1f, 0f, 0f), d);
                case 2: return new Face(new P3(x1, y0, z1), new P3(-1f, 0f, 0f), new P3(0f, 0f, 1f), w);
                default: return new Face(new P3(x0, y0, z1), new P3(0f, 0f, -1f), new P3(-1f, 0f, 0f), d);
            }
        }

        /// <summary>A flat rectangle on a wall, pushed out a little: a window, door, band or sign.</summary>
        public void Panel(in Face f, float u0, float v0, float u1, float v1, int color, int surface, float proud = 0.04f)
        {
            Quad(f.At(u0, v0, proud), f.At(u0, v1, proud), f.At(u1, v1, proud), f.At(u1, v0, proud), color, surface);
        }

        /// <summary>A solid slab standing out from a wall (balcony, awning, sill, cornice piece).</summary>
        public void Ledge(in Face f, float u0, float v0, float u1, float v1, float depth, int color, int surface)
        {
            P3 a = f.At(u0, v0, 0f), b = f.At(u1, v0, 0f), c = f.At(u1, v1, 0f), d = f.At(u0, v1, 0f);
            P3 a2 = f.At(u0, v0, depth), b2 = f.At(u1, v0, depth), c2 = f.At(u1, v1, depth), d2 = f.At(u0, v1, depth);
            Quad(a2, d2, c2, b2, color, surface);       // front
            Quad(d, c, c2, d2, color, surface);         // top
            Quad(a, a2, b2, b, color, surface);         // underside
            Quad(a, d, d2, a2, color, surface);         // left end
            Quad(b2, c2, c, b, color, surface);         // right end
        }

        /// <summary>A shallow ledge seen from the street: front, top and underside only (sills, gutters, string courses).</summary>
        public void Sill(in Face f, float u0, float v0, float u1, float v1, float depth, int color, int surface)
        {
            P3 a = f.At(u0, v0, 0f), b = f.At(u1, v0, 0f), c = f.At(u1, v1, 0f), d = f.At(u0, v1, 0f);
            P3 a2 = f.At(u0, v0, depth), b2 = f.At(u1, v0, depth), c2 = f.At(u1, v1, depth), d2 = f.At(u0, v1, depth);
            Quad(a2, d2, c2, b2, color, surface);
            Quad(d, c, c2, d2, color, surface);
            Quad(a, a2, b2, b, color, surface);
        }

        /// <summary>An upright strip standing out from a wall: front and two sides (downpipes, ducts, fins).</summary>
        public void Strip(in Face f, float u, float v0, float v1, float width, float depth, int color, int surface)
        {
            float u0 = u - width * 0.5f, u1 = u + width * 0.5f;
            Quad(f.At(u0, v0, depth), f.At(u0, v1, depth), f.At(u1, v1, depth), f.At(u1, v0, depth), color, surface);
            Quad(f.At(u0, v0, 0f), f.At(u0, v1, 0f), f.At(u0, v1, depth), f.At(u0, v0, depth), color, surface);
            Quad(f.At(u1, v0, depth), f.At(u1, v1, depth), f.At(u1, v1, 0f), f.At(u1, v0, 0f), color, surface);
        }

        // ------------------------------------------------------------ relief

        /// <summary>
        /// A surround standing out from the wall round three sides of an opening, so that what is inside sits back:
        /// two jambs running up past the head, and the head between them. The opening is u0..u1 by v0..v1.
        /// </summary>
        public void Frame(in Face f, float u0, float v0, float u1, float v1, float jamb, float head, float depth, int color, int surface)
        {
            Strip(f, u0 - jamb * 0.5f, v0, v1 + head, jamb, depth, color, surface);
            Strip(f, u1 + jamb * 0.5f, v0, v1 + head, jamb, depth, color, surface);
            Sill(f, u0, v1, u1, v1 + head, depth, color, surface);
        }

        /// <summary>
        /// A moulded arch standing out from the wall: the face of the ring, its soffit and its top. The inner curve has
        /// radii half and rise and springs from height v at u = uc.
        /// </summary>
        public void ArchRing(in Face f, float uc, float half, float v, float rise, float width, float depth, int segments, int color, int surface)
        {
            float ou = half + width, ov = rise + width;
            float c0 = -1f, s0 = 0f;
            for (int i = 1; i <= segments; i++)
            {
                double a = Math.PI * (1.0 - (double)i / segments);
                float c1 = (float)Math.Cos(a), s1 = i == segments ? 0f : (float)Math.Sin(a);
                P3 in0 = f.At(uc + half * c0, v + rise * s0, depth), in1 = f.At(uc + half * c1, v + rise * s1, depth);
                P3 out0 = f.At(uc + ou * c0, v + ov * s0, depth), out1 = f.At(uc + ou * c1, v + ov * s1, depth);
                Quad(in0, out0, out1, in1, color, surface);
                Quad(f.At(uc + half * c0, v + rise * s0), in0, in1, f.At(uc + half * c1, v + rise * s1), color, surface);
                Quad(f.At(uc + ou * c0, v + ov * s0), f.At(uc + ou * c1, v + ov * s1), out1, out0, color, surface);
                c0 = c1; s0 = s1;
            }
        }

        /// <summary>A round-headed portal: jambs from v0 up to the springing and an <see cref="ArchRing"/> over them.</summary>
        public void Archway(in Face f, float uc, float half, float v0, float spring, float rise, float width, float depth, int segments, int color, int surface)
        {
            Strip(f, uc - half - width * 0.5f, v0, spring, width, depth, color, surface);
            Strip(f, uc + half + width * 0.5f, v0, spring, width, depth, color, surface);
            ArchRing(f, uc, half, spring, rise, width, depth, segments, color, surface);
        }

        /// <summary>A triangular corbel under something projecting: flat top at v, running down the wall by drop.</summary>
        public void Bracket(in Face f, float u, float v, float drop, float depth, float thick, int color, int surface)
        {
            float u0 = u - thick * 0.5f, u1 = u + thick * 0.5f;
            Quad(f.At(u0, v - drop), f.At(u0, v, depth), f.At(u1, v, depth), f.At(u1, v - drop), color, surface);
            Tri(f.At(u0, v - drop), f.At(u0, v), f.At(u0, v, depth), color, surface);
            Tri(f.At(u1, v - drop), f.At(u1, v, depth), f.At(u1, v), color, surface);
        }

        /// <summary>An iron railing standing at distance out from the wall: handrail, posts and the two returns.</summary>
        public void Railing(in Face f, float u0, float u1, float v, float height, float outAt, float spacing, int color)
        {
            float top = v + height;
            DoubleSided(f.At(u0, top - 0.09f, outAt), f.At(u0, top, outAt), f.At(u1, top, outAt), f.At(u1, top - 0.09f, outAt), color, CityGen.Surface.Metal);
            int posts = Math.Max(1, Math.Min(8, (int)Math.Round((u1 - u0) / spacing)));
            for (int i = 0; i <= posts; i++)
            {
                float u = u0 + (u1 - u0 - 0.06f) * i / posts;
                DoubleSided(f.At(u, v, outAt), f.At(u, top - 0.09f, outAt), f.At(u + 0.06f, top - 0.09f, outAt), f.At(u + 0.06f, v, outAt), color, CityGen.Surface.Metal);
            }
            for (int end = 0; end < 2; end++)
            {
                float u = end == 0 ? u0 : u1;
                DoubleSided(f.At(u, top - 0.09f), f.At(u, top), f.At(u, top, outAt), f.At(u, top - 0.09f, outAt), color, CityGen.Surface.Metal);
            }
        }

        /// <summary>A thin sheet seen from both sides.</summary>
        public void DoubleSided(P3 a, P3 b, P3 c, P3 d, int color, int surface)
        {
            Quad(a, b, c, d, color, surface);
            Quad(d, c, b, a, color, surface);
        }

        /// <summary>A little tent of tiles capping the level ridge from a to b.</summary>
        public void Ridge(P3 a, P3 b, float half, float up, int color, int surface)
        {
            var along = (b - a).Normalized;
            var side = new P3(along.Z, 0f, -along.X) * half;
            var down = new P3(0f, -up * 0.6f, 0f);
            var top = new P3(0f, up, 0f);
            P3 al = a - side + down, ar = a + side + down, bl = b - side + down, br = b + side + down;
            P3 at = a + top, bt = b + top;
            Quad(ar, at, bt, br, color, surface);
            Quad(bl, bt, at, al, color, surface);
            Tri(al, at, ar, color, surface);
            Tri(br, bt, bl, color, surface);
        }

        /// <summary>
        /// A regular grid of windows across a wall between v0 and v0 + floors x floorHeight. Returns the number drawn.
        /// bayWidth sets the rhythm, fill the share of each bay the glass takes.
        /// </summary>
        public int Windows(in Face f, float v0, int floors, float floorHeight, float bayWidth, float fill, float heightShare,
                           int glass, float margin = 0.6f)
        {
            float usable = f.Length - 2f * margin;
            if (usable < 0.8f || floors <= 0) return 0;
            int bays = Math.Max(1, (int)(usable / bayWidth));
            float bay = usable / bays, ww = bay * fill, wh = floorHeight * heightShare;
            for (int floor = 0; floor < floors; floor++)
            {
                float y = v0 + floor * floorHeight + (floorHeight - wh) * 0.55f;
                for (int i = 0; i < bays; i++)
                {
                    float u = margin + i * bay + (bay - ww) * 0.5f;
                    Panel(f, u, y, u + ww, y + wh, glass, CityGen.Surface.Lamp);
                }
            }
            return bays * floors;
        }
    }
}
