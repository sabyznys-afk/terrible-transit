using System;
using System.Collections.Generic;

namespace TerribleTransit.CityGen
{
    /// <summary>
    /// Distant land as a smooth surface. <see cref="MeshData"/> is flat-shaded, with one palette colour to a triangle,
    /// which far mountains show as a mosaic of hard facets. This welds the shared corners of such a mesh and gives each
    /// one a normal and a colour blended from the triangles round it, so slopes, rock and snow run into each other.
    /// Upright faces (the river's banks) are welded among themselves only, so they do not tilt the ground beside them.
    /// </summary>
    public sealed class LandSmoothing
    {
        public readonly List<float> Positions = new List<float>(), Normals = new List<float>(), Colours = new List<float>();
        /// <summary>One per vertex: the share of the triangles round it that are grass or wood rather than rock or snow.</summary>
        public readonly List<float> Green = new List<float>();
        public readonly List<int> Triangles = new List<int>();

        public int VertexCount => Positions.Count / 3;

        /// <param name="colour">Red, green and blue of a palette index, in the space the shader blends in.</param>
        /// <param name="passes">How often each vertex's colour is then evened out with its neighbours'.</param>
        /// <param name="soften">Where this answers true for a vertex (x, z), its height moves halfway to its
        /// neighbours' mean, which rounds the one-triangle spikes off a ridgeline. Null: heights are kept.</param>
        public static LandSmoothing Of(MeshData source, Func<int, (float R, float G, float B)> colour, int passes,
                                       Func<float, float, bool> soften = null)
        {
            var result = new LandSmoothing();
            var welded = new Dictionary<(float, float, float, bool), int>();
            for (int t = 0; t < source.Triangles.Count; t += 3)
            {
                bool upright = Upright(source, t);
                for (int k = 0; k < 3; k++)
                {
                    int i = source.Triangles[t + k];
                    var key = (source.Positions[i * 3], source.Positions[i * 3 + 1], source.Positions[i * 3 + 2], upright);
                    if (!welded.TryGetValue(key, out int at))
                    {
                        welded.Add(key, at = result.VertexCount);
                        result.Positions.Add(key.Item1); result.Positions.Add(key.Item2); result.Positions.Add(key.Item3);
                    }
                    result.Triangles.Add(at);
                }
            }

            int n = result.VertexCount;
            var neighbours = new HashSet<int>[n];
            for (int i = 0; i < n; i++) neighbours[i] = new HashSet<int>();
            for (int t = 0; t < result.Triangles.Count; t += 3)
                for (int k = 0; k < 3; k++)
                {
                    int a = result.Triangles[t + k], b = result.Triangles[t + (k + 1) % 3];
                    neighbours[a].Add(b); neighbours[b].Add(a);
                }
            if (soften != null) Soften(result, neighbours, soften);

            var normal = new P3[n];
            var mixed = new float[n * 3];
            var green = new float[n];
            var weight = new float[n];
            for (int t = 0; t < result.Triangles.Count; t += 3)
            {
                P3 a = result.At(result.Triangles[t]), b = result.At(result.Triangles[t + 1]), c = result.At(result.Triangles[t + 2]);
                var cross = P3.Cross(b - a, c - a);                 // as long as twice the area, so large faces weigh more
                float area = (float)Math.Sqrt(P3.Dot(cross, cross));
                int corner = source.Triangles[t];
                var (r, g, bl) = colour(source.Attributes[corner * 2]);
                int surface = source.Attributes[corner * 2 + 1];
                for (int k = 0; k < 3; k++)
                {
                    int v = result.Triangles[t + k];
                    normal[v] += cross;
                    mixed[v * 3] += r * area; mixed[v * 3 + 1] += g * area; mixed[v * 3 + 2] += bl * area;
                    if (surface == Surface.Vegetation) green[v] += area;
                    weight[v] += area;
                }
            }
            for (int v = 0; v < n; v++)
            {
                float w = weight[v] > 0f ? 1f / weight[v] : 0f;
                mixed[v * 3] *= w; mixed[v * 3 + 1] *= w; mixed[v * 3 + 2] *= w;
                green[v] *= w;
            }
            for (int pass = 0; pass < passes; pass++)
            {
                var next = new float[n * 3];
                for (int v = 0; v < n; v++)
                    for (int c = 0; c < 3; c++)
                    {
                        float sum = 0f;
                        foreach (int other in neighbours[v]) sum += mixed[other * 3 + c];
                        next[v * 3 + c] = neighbours[v].Count == 0 ? mixed[v * 3 + c]
                                        : 0.5f * mixed[v * 3 + c] + 0.5f * sum / neighbours[v].Count;
                    }
                mixed = next;
            }
            for (int v = 0; v < n; v++)
            {
                var u = normal[v].Normalized;
                result.Normals.Add(u.X); result.Normals.Add(u.Y); result.Normals.Add(u.Z);
                result.Colours.Add(mixed[v * 3]); result.Colours.Add(mixed[v * 3 + 1]); result.Colours.Add(mixed[v * 3 + 2]);
                result.Green.Add(green[v]);
            }
            return result;
        }

        static bool Upright(MeshData m, int triangle)
        {
            P3 At(int k)
            {
                int i = m.Triangles[triangle + k] * 3;
                return new P3(m.Positions[i], m.Positions[i + 1], m.Positions[i + 2]);
            }
            var a = At(0);
            var cross = P3.Cross(At(1) - a, At(2) - a);
            return Math.Abs(cross.Y) < 0.05f * (float)Math.Sqrt(P3.Dot(cross, cross));
        }

        P3 At(int v) => new P3(Positions[v * 3], Positions[v * 3 + 1], Positions[v * 3 + 2]);

        // Only vertices inside the surface move: one on the mesh's outer edge has to stay where the next mesh meets it.
        static void Soften(LandSmoothing m, HashSet<int>[] neighbours, Func<float, float, bool> where)
        {
            var edges = new Dictionary<(int, int), int>();
            for (int t = 0; t < m.Triangles.Count; t += 3)
                for (int k = 0; k < 3; k++)
                {
                    int a = m.Triangles[t + k], b = m.Triangles[t + (k + 1) % 3];
                    var key = a < b ? (a, b) : (b, a);
                    edges.TryGetValue(key, out int count);
                    edges[key] = count + 1;
                }
            var border = new bool[m.VertexCount];
            foreach (var edge in edges)
                if (edge.Value == 1) { border[edge.Key.Item1] = true; border[edge.Key.Item2] = true; }
            var height = new float[m.VertexCount];
            for (int v = 0; v < m.VertexCount; v++)
            {
                height[v] = m.Positions[v * 3 + 1];
                if (border[v] || neighbours[v].Count == 0 || !where(m.Positions[v * 3], m.Positions[v * 3 + 2])) continue;
                float sum = 0f;
                foreach (int other in neighbours[v]) sum += m.Positions[other * 3 + 1];
                height[v] = 0.5f * height[v] + 0.5f * sum / neighbours[v].Count;
            }
            for (int v = 0; v < m.VertexCount; v++) m.Positions[v * 3 + 1] = height[v];
        }
    }
}
