using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace TerribleTransit.Cosmetics
{
    /// <summary>Engine-free low-poly mesh: vertex positions (metres, +Y up, +Z forward), per-vertex colour 0xRRGGBB and counter-clockwise triangles.</summary>
    public sealed class LowPolyMesh
    {
        public readonly List<float> Positions = new List<float>(); // x,y,z per vertex
        public readonly List<uint> Colors = new List<uint>();
        public readonly List<int> Triangles = new List<int>();
        public int VertexCount => Colors.Count;
        public int TriangleCount => Triangles.Count / 3;

        public int AddVertex(float x, float y, float z, uint rgb) { Positions.Add(x); Positions.Add(y); Positions.Add(z); Colors.Add(rgb); return Colors.Count - 1; }
        public void AddTriangle(int a, int b, int c) { Triangles.Add(a); Triangles.Add(b); Triangles.Add(c); }

        public void Bounds(out float minX, out float minY, out float minZ, out float maxX, out float maxY, out float maxZ)
        {
            minX = minY = minZ = float.MaxValue; maxX = maxY = maxZ = float.MinValue;
            for (int i = 0; i < Positions.Count; i += 3)
            {
                minX = Math.Min(minX, Positions[i]); maxX = Math.Max(maxX, Positions[i]);
                minY = Math.Min(minY, Positions[i + 1]); maxY = Math.Max(maxY, Positions[i + 1]);
                minZ = Math.Min(minZ, Positions[i + 2]); maxZ = Math.Max(maxZ, Positions[i + 2]);
            }
        }

        /// <summary>Wavefront OBJ text with vertex colours as "v x y z r g b" (0-1). Invariant culture, LF, so the output is byte-stable.</summary>
        public string ToObj(string name)
        {
            var ci = CultureInfo.InvariantCulture; var sb = new StringBuilder();
            sb.Append("# procedural candidate, awaiting owner approval\no ").Append(name).Append('\n');
            for (int i = 0; i < VertexCount; i++)
            {
                uint c = Colors[i];
                sb.Append("v ").Append(Positions[i * 3].ToString("0.####", ci)).Append(' ').Append(Positions[i * 3 + 1].ToString("0.####", ci)).Append(' ').Append(Positions[i * 3 + 2].ToString("0.####", ci))
                  .Append(' ').Append(((c >> 16 & 255) / 255f).ToString("0.###", ci)).Append(' ').Append(((c >> 8 & 255) / 255f).ToString("0.###", ci)).Append(' ').Append(((c & 255) / 255f).ToString("0.###", ci)).Append('\n');
            }
            for (int i = 0; i < Triangles.Count; i += 3)
                sb.Append("f ").Append(Triangles[i] + 1).Append(' ').Append(Triangles[i + 1] + 1).Append(' ').Append(Triangles[i + 2] + 1).Append('\n');
            return sb.ToString();
        }
    }

    /// <summary>Primitive shapes appended to a <see cref="LowPolyMesh"/>. Every shape is closed and has outward counter-clockwise faces.</summary>
    public sealed class MeshBuilder
    {
        public readonly LowPolyMesh Mesh = new LowPolyMesh();

        public MeshBuilder Box(float cx, float cy, float cz, float sx, float sy, float sz, uint rgb)
        {
            float x0 = cx - sx / 2, x1 = cx + sx / 2, y0 = cy - sy / 2, y1 = cy + sy / 2, z0 = cz - sz / 2, z1 = cz + sz / 2;
            int[] v = {
                Mesh.AddVertex(x0, y0, z0, rgb), Mesh.AddVertex(x1, y0, z0, rgb), Mesh.AddVertex(x1, y1, z0, rgb), Mesh.AddVertex(x0, y1, z0, rgb),
                Mesh.AddVertex(x0, y0, z1, rgb), Mesh.AddVertex(x1, y0, z1, rgb), Mesh.AddVertex(x1, y1, z1, rgb), Mesh.AddVertex(x0, y1, z1, rgb) };
            Quad(v[0], v[3], v[2], v[1]); Quad(v[4], v[5], v[6], v[7]); Quad(v[0], v[4], v[7], v[3]);
            Quad(v[1], v[2], v[6], v[5]); Quad(v[3], v[7], v[6], v[2]); Quad(v[0], v[1], v[5], v[4]);
            return this;
        }

        void Quad(int a, int b, int c, int d) { Mesh.AddTriangle(a, b, c); Mesh.AddTriangle(a, c, d); }

        /// <summary>Frustum (rBottom to rTop, rTop 0 = cone) along an axis ('x','y' or 'z'), centred on (cx,cy,cz), length h.</summary>
        public MeshBuilder Cyl(float cx, float cy, float cz, float rBottom, float rTop, float h, int segs, uint rgb, char axis = 'y')
        {
            var ring0 = new int[segs]; var ring1 = new int[segs]; bool cone = rTop <= 1e-6f;
            for (int i = 0; i < segs; i++)
            {
                double a = 2 * Math.PI * i / segs; float c = (float)Math.Cos(a), s = (float)Math.Sin(a);
                ring0[i] = P(cx, cy, cz, c * rBottom, -h / 2, s * rBottom, axis, rgb);
                if (!cone) ring1[i] = P(cx, cy, cz, c * rTop, h / 2, s * rTop, axis, rgb);
            }
            int apex = cone ? P(cx, cy, cz, 0, h / 2, 0, axis, rgb) : -1;
            int cb = P(cx, cy, cz, 0, -h / 2, 0, axis, rgb), ct = cone ? -1 : P(cx, cy, cz, 0, h / 2, 0, axis, rgb);
            bool flip = axis != 'y'; // the x and z mappings are mirror images of y
            void Tri(int a, int b, int c) { if (flip) Mesh.AddTriangle(a, c, b); else Mesh.AddTriangle(a, b, c); }
            for (int i = 0; i < segs; i++)
            {
                int j = (i + 1) % segs;
                Tri(cb, ring0[i], ring0[j]);
                if (cone) Tri(ring0[j], ring0[i], apex);
                else { Tri(ring0[j], ring0[i], ring1[i]); Tri(ring0[j], ring1[i], ring1[j]); Tri(ct, ring1[j], ring1[i]); }
            }
            return this;
        }

        // local (a, up, b) -> world offsets for the chosen axis; y keeps (x,y,z), x maps up to +X, z maps up to +Z.
        int P(float cx, float cy, float cz, float a, float up, float b, char axis, uint rgb)
        {
            switch (axis)
            {
                case 'x': return Mesh.AddVertex(cx + up, cy + a, cz + b, rgb);
                case 'z': return Mesh.AddVertex(cx + a, cy + b, cz + up, rgb);
                default: return Mesh.AddVertex(cx + a, cy + up, cz + b, rgb);
            }
        }

        /// <summary>Ellipsoid, segs around and rings from pole to pole (rings &gt;= 2).</summary>
        public MeshBuilder Ball(float cx, float cy, float cz, float rx, float ry, float rz, int segs, int rings, uint rgb)
        {
            int top = Mesh.AddVertex(cx, cy + ry, cz, rgb), bottom = Mesh.AddVertex(cx, cy - ry, cz, rgb);
            var ids = new int[rings - 1, segs];
            for (int r = 1; r < rings; r++)
            {
                double pol = Math.PI * r / rings; float y = (float)Math.Cos(pol), rr = (float)Math.Sin(pol);
                for (int i = 0; i < segs; i++)
                {
                    double a = 2 * Math.PI * i / segs;
                    ids[r - 1, i] = Mesh.AddVertex(cx + rx * rr * (float)Math.Cos(a), cy + ry * y, cz + rz * rr * (float)Math.Sin(a), rgb);
                }
            }
            for (int i = 0; i < segs; i++)
            {
                int j = (i + 1) % segs;
                Mesh.AddTriangle(top, ids[0, j], ids[0, i]);
                Mesh.AddTriangle(bottom, ids[rings - 2, i], ids[rings - 2, j]);
                for (int r = 0; r < rings - 2; r++) Quad(ids[r, i], ids[r, j], ids[r + 1, j], ids[r + 1, i]);
            }
            return this;
        }

        /// <summary>Torus in the XY plane facing +Z (ring radius R, tube radius r).</summary>
        public MeshBuilder Ring(float cx, float cy, float cz, float R, float r, int segs, int tube, uint rgb)
        {
            var ids = new int[segs, tube];
            for (int i = 0; i < segs; i++)
            {
                double a = 2 * Math.PI * i / segs; float ca = (float)Math.Cos(a), sa = (float)Math.Sin(a);
                for (int k = 0; k < tube; k++)
                {
                    double t = 2 * Math.PI * k / tube; float ct = (float)Math.Cos(t), st = (float)Math.Sin(t);
                    ids[i, k] = Mesh.AddVertex(cx + (R + r * ct) * ca, cy + (R + r * ct) * sa, cz + r * st, rgb);
                }
            }
            for (int i = 0; i < segs; i++)
                for (int k = 0; k < tube; k++)
                {
                    int i2 = (i + 1) % segs, k2 = (k + 1) % tube;
                    Quad(ids[i, k], ids[i2, k], ids[i2, k2], ids[i, k2]);
                }
            return this;
        }
    }
}
