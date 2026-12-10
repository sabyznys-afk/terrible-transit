using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TerribleTransit.Game
{
    /// <summary>
    /// The street along the route: the 60 m WN01 street tile (Assets/Art/WN/Street/layout.json) repeated and bent along the
    /// centreline, with a shelter, bench, sign and bin at every stop. Visual only: all colliders are removed.
    /// </summary>
    public static class RouteScenery
    {
        /// <summary>The route is the right-hand lane, so the street's middle lies this far to its left.</summary>
        public const float LaneOffsetM = 1.75f;
        const float RoadHalfWidthM = 3.5f, TileM = 60f, StopClearM = 9f;

        [Serializable] sealed class Placement { public string asset; public Vector3 position; public float yaw; }
        [Serializable] sealed class Layout { public Placement[] placements; }

        static Vector3 V(Float3 f) => new Vector3(f.X, f.Y, f.Z);

        /// <summary>Point of the route at a distance in metres, with its direction; straight on beyond either end.</summary>
        public static void At(IRouteSource route, float distance, out Vector3 position, out Vector3 forward)
        {
            float before = 0f; int last = route.ChunkCount - 1;
            for (int c = 0; c <= last; c++)
            {
                float length = route.GetChunk(c).Value.LengthMeters;
                if (distance <= before + length || c == last)
                {
                    float t = (distance - before) / length;
                    var p = route.Sample(c, Mathf.Clamp01(t));
                    forward = V(p.Tangent).normalized;
                    position = V(p.Position) + forward * ((t - Mathf.Clamp01(t)) * length);
                    return;
                }
                before += length;
            }
            position = Vector3.zero; forward = Vector3.forward;
        }

        /// <summary>World pose of something <paramref name="x"/> metres right of the street's middle at a route distance.</summary>
        public static Vector3 Point(IRouteSource route, float distance, float x, float y, out Quaternion facing)
        {
            At(route, distance, out var p, out var fwd);
            facing = Quaternion.LookRotation(fwd);
            return p + Vector3.Cross(Vector3.up, fwd) * (x - LaneOffsetM) + Vector3.up * y;
        }

        public static GameObject Build(IRouteSource route, IReadOnlyList<float> stops, string layoutJson, GameObject[] modules, Material road, Material ground)
        {
            var root = new GameObject("Street").transform;
            var byName = new Dictionary<string, GameObject>(); foreach (var m in modules) byName[m.name] = m;
            var layout = JsonUtility.FromJson<Layout>(layoutJson);

            float total = 0f; for (int c = 0; c < route.ChunkCount; c++) total += route.GetChunk(c).Value.LengthMeters;
            var middle = new List<Vector3>(); for (float d = -TileM; d <= total + TileM; d += 3f) middle.Add(Point(route, d, 0f, 0f, out _));
            Underlay(root, route, -TileM, total + TileM, road, ground);

            for (float start = -TileM; start < total + TileM; start += TileM)
                foreach (var p in layout.placements)
                {
                    var name = p.asset.Replace(".fbx", "");
                    float d = start + p.position.z;
                    if (name == "bus_shelter" || name == "bus_stop_sign") continue;   // only at real stops, below
                    if (p.position.x > 0f && IsFurniture(name) && NearStop(stops, d)) continue;
                    var at = Point(route, d, p.position.x, p.position.y, out var facing);
                    if (name.StartsWith("building_") && Crowded(middle, at)) continue;   // the route folds back: no house on the road
                    Spawn(byName[name], at, facing * Quaternion.Euler(0f, p.yaw, 0f), root);
                }

            foreach (var stop in stops)
                foreach (var p in layout.placements)
                {
                    // the layout's own stop is the group on the right pavement between z 26 and 32, its sign at z 30.2
                    if (p.position.x <= 0f || p.position.z < 26f || p.position.z > 32f) continue;
                    var at = Point(route, stop + (p.position.z - 24.6f), p.position.x, p.position.y, out var facing);
                    Spawn(byName[p.asset.Replace(".fbx", "")], at, facing * Quaternion.Euler(0f, p.yaw, 0f), root);
                }
            return root.gameObject;
        }

        static bool IsFurniture(string name) => name == "tree" || name == "street_lamp" || name == "bench" || name == "litter_bin" || name == "road_sign" || name == "bollard";
        static bool NearStop(IReadOnlyList<float> stops, float d) { foreach (var s in stops) if (Mathf.Abs(d - s) < StopClearM) return true; return false; }
        static bool Crowded(List<Vector3> middle, Vector3 at) { foreach (var m in middle) if ((new Vector2(m.x - at.x, m.z - at.z)).sqrMagnitude < 8.5f * 8.5f) return true; return false; }

        /// <summary>Instantiates art as scenery only: its colliders would fight the bus simulation.</summary>
        public static GameObject Spawn(GameObject prefab, Vector3 position, Quaternion rotation, Transform parent)
        {
            var g = Object.Instantiate(prefab, position, rotation, parent); g.name = prefab.name;
            foreach (var c in g.GetComponentsInChildren<Collider>(true)) { c.enabled = false; Object.Destroy(c); }
            return g;
        }

        // A continuous strip under the road modules closes the wedges on bends; one big slab of grass lies under everything.
        static void Underlay(Transform root, IRouteSource route, float from, float to, Material road, Material ground)
        {
            var verts = new List<Vector3>(); var tris = new List<int>();
            var min = new Vector3(float.MaxValue, 0, float.MaxValue); var max = new Vector3(float.MinValue, 0, float.MinValue);
            for (float d = from; d <= to; d += 3f)
            {
                var left = Point(route, d, -RoadHalfWidthM, -0.02f, out _); var right = Point(route, d, RoadHalfWidthM, -0.02f, out _);
                verts.Add(left); verts.Add(right);
                if (verts.Count > 2) { int n = verts.Count; tris.AddRange(new[] { n - 4, n - 2, n - 3, n - 3, n - 2, n - 1 }); }
                min = Vector3.Min(min, left); max = Vector3.Max(max, left);
            }
            var mesh = new Mesh { name = "Road" }; mesh.SetVertices(verts); mesh.SetTriangles(tris, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var go = new GameObject("Road", typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(root);
            go.GetComponent<MeshFilter>().sharedMesh = mesh; go.GetComponent<MeshRenderer>().sharedMaterial = road;

            var slab = GameObject.CreatePrimitive(PrimitiveType.Cube); slab.name = "Ground"; Object.Destroy(slab.GetComponent<Collider>());
            var mid = (min + max) / 2f; var size = max - min;
            slab.transform.SetParent(root); slab.transform.position = mid + Vector3.down * 0.8f; slab.transform.localScale = new Vector3(size.x + 200f, 1f, size.z + 200f);
            slab.GetComponent<MeshRenderer>().sharedMaterial = ground;
        }
    }
}
