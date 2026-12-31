using System;
using System.Collections.Generic;

namespace TerribleTransit.CityGen
{
    /// <summary>
    /// Cuts one triangle mesh into pieces on a ground grid, so that a camera or a shadow cascade draws only the pieces it can
    /// see. A mesh that covers the whole city is otherwise drawn in full by every camera, every frame. A triangle goes whole to
    /// the cell its centre lies in: nothing is clipped, nothing is added, and the picture does not change.
    /// </summary>
    public static class MeshSplit
    {
        public sealed class Piece
        {
            public int CellX, CellZ;
            /// <summary>For each vertex of the piece, its number in the mesh that was split.</summary>
            public readonly List<int> Vertices = new List<int>();
            /// <summary>Three numbers into <see cref="Vertices"/> for each triangle, wound as before.</summary>
            public readonly List<int> Triangles = new List<int>();
        }

        /// <summary>
        /// <paramref name="positions"/> holds three floats per vertex. Pieces come out in the order their first triangle appears,
        /// so the same mesh always splits the same way.
        /// </summary>
        public static List<Piece> ByCell(IReadOnlyList<float> positions, IReadOnlyList<int> triangles, float cellM)
        {
            if (!(cellM > 0f)) throw new ArgumentOutOfRangeException(nameof(cellM));
            var pieces = new List<Piece>();
            var cells = new Dictionary<(int, int), int>();

            var of = new int[triangles.Count / 3];
            for (int t = 0; t < of.Length; t++)
            {
                int a = triangles[t * 3], b = triangles[t * 3 + 1], c = triangles[t * 3 + 2];
                double x = ((double)positions[a * 3] + positions[b * 3] + positions[c * 3]) / 3.0;
                double z = ((double)positions[a * 3 + 2] + positions[b * 3 + 2] + positions[c * 3 + 2]) / 3.0;
                var key = ((int)Math.Floor(x / cellM), (int)Math.Floor(z / cellM));
                if (!cells.TryGetValue(key, out int i))
                {
                    cells.Add(key, i = pieces.Count);
                    pieces.Add(new Piece { CellX = key.Item1, CellZ = key.Item2 });
                }
                of[t] = i;
            }
            // one pass per piece over its own triangles; a vertex two pieces share is given to both
            var chosen = new List<int>[pieces.Count];
            for (int i = 0; i < chosen.Length; i++) chosen[i] = new List<int>();
            for (int t = 0; t < of.Length; t++) chosen[of[t]].Add(t);
            var seen = new int[positions.Count / 3];
            var stamp = new int[positions.Count / 3];
            for (int i = 0; i < pieces.Count; i++)
            {
                var piece = pieces[i];
                foreach (int t in chosen[i])
                    for (int k = 0; k < 3; k++)
                    {
                        int v = triangles[t * 3 + k];
                        if (stamp[v] != i + 1) { stamp[v] = i + 1; seen[v] = piece.Vertices.Count; piece.Vertices.Add(v); }
                        piece.Triangles.Add(seen[v]);
                    }
            }
            return pieces;
        }
    }
}
