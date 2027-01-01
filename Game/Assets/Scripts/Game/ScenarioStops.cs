using System.Collections.Generic;
using TerribleTransit.CityGen;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// What marks the stops of a generated line on the streets it was given (DR-0029): the city's shelter and bench where there is
    /// room, else a flag on a post, and the painted bay. One object under the bus world, gone with it; the city itself is not changed.
    /// </summary>
    public static class ScenarioStops
    {
        public const string RootName = "ScenarioStops";
        const float PaintY = 0.042f, KerbY = 0.15f;
        static readonly Color Butter = new Color(0.98f, 0.82f, 0.42f);

        public static GameObject Build(Transform parent, IReadOnlyList<RoadScenarioDrive.ScenarioStop> stops, GameObject shelter, GameObject bench, Material material)
        {
            var root = new GameObject(RootName); root.transform.SetParent(parent, false);
            var vertices = new List<Vector3>(); var triangles = new List<int>();
            foreach (var stop in stops)
            {
                var turn = Quaternion.Euler(0f, (float)stop.Site.Yaw, 0f);
                var at = new Vector3((float)stop.Site.At.X, 0f, (float)stop.Site.At.Z);
                Vector3 Place(float along, float right, float y) => at + turn * new Vector3(right, y, along);
                var mark = new GameObject("Stop"); mark.transform.SetParent(root.transform, false);
                mark.transform.SetPositionAndRotation(Place(0f, (float)StreetDetail.ShelterOffset, KerbY), turn);
                if (stop.Shelter && shelter != null)
                {
                    // as the city puts its own: the shelter's front to the road
                    var facing = turn * Quaternion.Euler(0f, -90f, 0f);
                    RouteScenery.Spawn(shelter, Place(0f, (float)StreetDetail.ShelterOffset, KerbY), facing, mark.transform);
                    if (bench != null) RouteScenery.Spawn(bench, Place(-6.5f, (float)StreetDetail.BenchOffset, KerbY), facing, mark.transform);
                }
                else
                {
                    Block(mark.transform, material, Place(1f, 4.3f, KerbY + 1.3f), turn, new Vector3(0.09f, 2.6f, 0.09f), new Color(0.25f, 0.27f, 0.3f));
                    Block(mark.transform, material, Place(1f, 4.3f, KerbY + 2.4f), turn, new Vector3(0.62f, 0.42f, 0.06f), Butter);
                }

                // the bay, as StreetDetail paints the city's: a broken kerb line, a broken inner line, two end bars
                for (float t = -10f; t < 7f; t += 2f)
                {
                    Strip(Place(t + 0.95f, 3.5f, PaintY), turn, 0.14f, 1.9f);
                    Strip(Place(t + 0.6f, 0.38f, PaintY), turn, 0.14f, 1.2f);
                }
                Strip(Place(-10.4f, 1.95f, PaintY), turn, 3.0f, 0.18f);
                Strip(Place(7.3f, 1.95f, PaintY), turn, 3.0f, 0.18f);
            }

            var mesh = new Mesh { name = "ScenarioBays" };
            mesh.SetVertices(vertices); mesh.SetTriangles(triangles, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var paint = new GameObject("Bays", typeof(MeshFilter), typeof(MeshRenderer)); paint.transform.SetParent(root.transform, false);
            paint.GetComponent<MeshFilter>().sharedMesh = mesh;
            Colour(paint.GetComponent<MeshRenderer>(), material, Butter);
            return root;

            // a flat rectangle on the road: x across, z along
            void Strip(Vector3 centre, Quaternion turn, float across, float along)
            {
                Vector3 x = turn * new Vector3(across * 0.5f, 0f, 0f), z = turn * new Vector3(0f, 0f, along * 0.5f);
                int first = vertices.Count;
                vertices.Add(centre - x - z); vertices.Add(centre - x + z); vertices.Add(centre + x + z); vertices.Add(centre + x - z);
                triangles.Add(first); triangles.Add(first + 1); triangles.Add(first + 2);
                triangles.Add(first); triangles.Add(first + 2); triangles.Add(first + 3);
            }
        }

        static void Block(Transform parent, Material material, Vector3 at, Quaternion turn, Vector3 size, Color colour)
        {
            var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var collider = block.GetComponent<Collider>(); collider.enabled = false; Object.Destroy(collider);
            block.transform.SetParent(parent, false);
            block.transform.SetPositionAndRotation(at, turn); block.transform.localScale = size;
            Colour(block.GetComponent<Renderer>(), material, colour);
        }

        static void Colour(Renderer drawn, Material material, Color colour)
        {
            var tint = new MaterialPropertyBlock(); tint.SetColor("_BaseColor", colour);
            drawn.sharedMaterial = material; drawn.SetPropertyBlock(tint);
        }
    }
}
