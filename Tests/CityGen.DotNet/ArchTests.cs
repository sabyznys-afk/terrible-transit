using System;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.CityGen;

public class ArchTests
{
    static bool Large(BuildingSpec b) => b.Landmark || b.Family == Family.OfficeTower;

    [Test]
    public void Every_family_has_a_builder()
    {
        foreach (Family f in Enum.GetValues(typeof(Family))) Assert.IsTrue(Arch.Handles(f), f.ToString());
    }

    // Ordinary buildings are drawn by the thousand; towers and landmarks are few (MEGACITY_ARCHITECTURAL_GUIDELINES.md).
    [TestCase(10001, 0)]
    [TestCase(10001, 1)]
    [TestCase(57291, 0)]
    [TestCase(57291, 1)]
    public void Buildings_stay_within_their_bounds_and_budgets(int seed, int lod)
    {
        var mesh = new MeshData();
        foreach (var b in CityFixture.Generate(seed).Buildings)
        {
            int before = mesh.TriangleCount, first = mesh.VertexCount;
            Arch.Build(mesh, b, lod);
            int triangles = mesh.TriangleCount - before;
            int budget = Large(b) ? (lod == 0 ? 3000 : 500) : (lod == 0 ? 900 : 120);
            Assert.LessOrEqual(triangles, budget, $"{b.Family} lod{lod}");
            Assert.Greater(triangles, 0, b.Family.ToString());

            var box = b.Footprint.Grow(Arch.MaxOverhang + 0.06);
            var x = box.AxisX; var z = box.AxisZ;
            for (int v = first; v < mesh.VertexCount; v++)
            {
                var p = new P2(mesh.Positions[v * 3], mesh.Positions[v * 3 + 2]) - box.Center;
                float y = mesh.Positions[v * 3 + 1];
                Assert.LessOrEqual(Math.Abs(P2.Dot(p, x)), box.Width * 0.5, b.Family + " sticks out sideways");
                Assert.LessOrEqual(Math.Abs(P2.Dot(p, z)), box.Depth * 0.5, b.Family + " sticks out in depth");
                Assert.That(y, Is.InRange(-Arch.Plinth - 0.01f, (float)b.Height + 0.05f), b.Family + " height");
            }
            if (mesh.VertexCount > 200000) mesh = new MeshData();
        }
    }

    [Test]
    public void Prisms_and_domes_face_outwards()
    {
        var mesh = new MeshData();
        mesh.Prism(0f, 0f, 0f, 2f, 1.5f, 3f, 8, 0, 0);
        mesh.Prism(10f, 0f, 0f, 2f, 0f, 3f, 8, 0, 0);
        mesh.Dome(20f, 0f, 0f, 3f, 2f, 8, 3, 0);
        for (int t = 0; t < mesh.TriangleCount; t++)
        {
            float cx = 0, cy = 0, cz = 0;
            for (int k = 0; k < 3; k++) { int i = mesh.Triangles[t * 3 + k]; cx += mesh.Positions[i * 3] / 3; cy += mesh.Positions[i * 3 + 1] / 3; cz += mesh.Positions[i * 3 + 2] / 3; }
            int n = mesh.Triangles[t * 3];
            float axis = cx < 5 ? 0 : cx < 15 ? 10 : 20;
            float outward = mesh.Normals[n * 3] * (cx - axis) + mesh.Normals[n * 3 + 1] * (cy - 0.5f) + mesh.Normals[n * 3 + 2] * cz;
            Assert.Greater(outward, 0f, "triangle " + t);
        }
    }
}
