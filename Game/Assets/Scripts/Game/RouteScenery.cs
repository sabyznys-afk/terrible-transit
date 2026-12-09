using System.Collections.Generic;
using TerribleTransit.Contracts;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>Placeholder street built from the route centreline: road, kerbside blocks and stop posts. Visual only, no colliders.</summary>
    public static class RouteScenery
    {
        public const float RoadHalfWidthM = 4.5f;

        static Vector3 V(Float3 f) => new Vector3(f.X, f.Y, f.Z);

        public static GameObject Build(IRouteSource route, Material road, Material block, Material stop, Material ground)
        {
            var root = new GameObject("Street");
            var verts = new List<Vector3>(); var tris = new List<int>();
            var rnd = new System.Random(7);
            var min = new Vector3(float.MaxValue, 0, float.MaxValue); var max = new Vector3(float.MinValue, 0, float.MinValue);
            for (int c = 0; c < route.ChunkCount; c++)
            {
                const int steps = 30;
                for (int s = 0; s <= steps; s++)
                {
                    var p = route.Sample(c, s / (float)steps);
                    var pos = V(p.Position); var fwd = V(p.Tangent).normalized; var right = Vector3.Cross(Vector3.up, fwd);
                    verts.Add(pos - right * RoadHalfWidthM); verts.Add(pos + right * RoadHalfWidthM);
                    if (s > 0) { int n = verts.Count; tris.AddRange(new[] { n - 4, n - 2, n - 3, n - 3, n - 2, n - 1 }); }
                    min = Vector3.Min(min, pos); max = Vector3.Max(max, pos);
                    if (s % 5 == 0)
                        foreach (var side in new[] { -1f, 1f })
                        {
                            float h = 3f + (float)rnd.NextDouble() * 9f;
                            Box(root.transform, "Block", pos + right * side * 11f + Vector3.up * (h / 2f), Quaternion.LookRotation(fwd), new Vector3(5f, h, 5f), block);
                        }
                }
                foreach (var t in route.StopPositions(c))
                {
                    var p = route.Sample(c, t); var fwd = V(p.Tangent).normalized; var right = Vector3.Cross(Vector3.up, fwd); var at = V(p.Position) + right * (RoadHalfWidthM + 0.4f);
                    Box(root.transform, "StopPole", at + Vector3.up * 1.5f, Quaternion.LookRotation(fwd), new Vector3(0.2f, 3f, 0.2f), stop);
                    Box(root.transform, "StopSign", at + Vector3.up * 3.2f, Quaternion.LookRotation(fwd), new Vector3(1.2f, 0.8f, 0.15f), stop);
                }
            }
            var mesh = new Mesh { name = "Road" }; mesh.SetVertices(verts.ConvertAll(v => v + Vector3.up * 0.02f)); mesh.SetTriangles(tris, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var go = new GameObject("Road", typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(root.transform);
            go.GetComponent<MeshFilter>().sharedMesh = mesh; go.GetComponent<MeshRenderer>().sharedMaterial = road;
            var mid = (min + max) / 2f; var size = max - min;
            Box(root.transform, "Ground", mid + Vector3.down * 0.55f, Quaternion.identity, new Vector3(size.x + 200f, 1f, size.z + 200f), ground);
            return root;
        }

        public static GameObject Box(Transform parent, string name, Vector3 pos, Quaternion rot, Vector3 size, Material mat)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = name;
            Object.Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false); g.transform.localPosition = pos; g.transform.localRotation = rot; g.transform.localScale = size;
            g.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return g;
        }
    }
}
