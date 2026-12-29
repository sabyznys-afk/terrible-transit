using NUnit.Framework;
using TerribleTransit.CityGen;
using TerribleTransit.Game;

/// <summary>The edges of the streets.</summary>
[TestFixture]
public class StreetEdgeTests
{
    static CityPlan _city;
    static CityPlan City => _city ??= CityFixture.Generate(10001);

    [Test]
    public void Side_streets_are_one_continuous_ribbon_with_no_kerbstone_on_a_crossing()
    {
        var mesh = new MeshData();
        CityGround.Roads(mesh, City);
        var route = new Path2(City.Roads[0].Points);

        int kerbs = 0;
        for (int t = 0; t < mesh.TriangleCount; t++)
        {
            int v = mesh.Triangles[t * 3];
            if (mesh.Attributes[v * 2] != Palette.Ashlar || mesh.Attributes[v * 2 + 1] != Surface.Concrete) continue;
            double x = 0, y = 0, z = 0;
            for (int k = 0; k < 3; k++)
            {
                int i = mesh.Triangles[t * 3 + k];
                x += mesh.Positions[i * 3] / 3.0; y += mesh.Positions[i * 3 + 1] / 3.0; z += mesh.Positions[i * 3 + 2] / 3.0;
            }
            if (y > 0.02) continue;             // the country roads' verges are draped separately
            kerbs++;
            Assert.Greater(route.Distance(new P2(x, z)), CityGround.RoadHalfM, "no side-street kerb on the route's carriageway");
        }
        Assert.Greater(kerbs, 500);
    }
}
