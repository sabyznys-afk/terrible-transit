using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.CityGen;

public class MeshSplitTests
{
    // a flat strip of unit squares along x, two triangles each, sharing their edges
    static void Strip(int squares, out List<float> positions, out List<int> triangles)
    {
        positions = new List<float>(); triangles = new List<int>();
        for (int i = 0; i <= squares; i++) positions.AddRange(new[] { i, 0f, 0f, i, 0f, 1f });
        for (int i = 0; i < squares; i++)
        {
            int a = i * 2;
            triangles.AddRange(new[] { a, a + 1, a + 2, a + 2, a + 1, a + 3 });
        }
    }

    static List<(int, int, int)> Faces(IEnumerable<int> t) { var l = t.ToList(); return Enumerable.Range(0, l.Count / 3).Select(i => (l[i * 3], l[i * 3 + 1], l[i * 3 + 2])).OrderBy(f => f).ToList(); }

    [Test]
    public void Every_Triangle_Comes_Out_Once_With_Its_Own_Corners_In_Order()
    {
        Strip(100, out var positions, out var triangles);
        var pieces = MeshSplit.ByCell(positions, triangles, 16f);
        Assert.AreEqual(7, pieces.Count, "100 m on a 16 m grid");
        CollectionAssert.AreEqual(Faces(triangles), Faces(pieces.SelectMany(p => p.Triangles.Select(v => p.Vertices[v]))));
        foreach (var p in pieces)
        {
            Assert.AreEqual(p.Vertices.Count, p.Vertices.Distinct().Count(), "no vertex twice in one piece");
            Assert.IsTrue(p.Triangles.All(v => v >= 0 && v < p.Vertices.Count));
        }
    }

    [Test]
    public void A_Piece_Reaches_No_Farther_Than_Its_Cell_And_One_Triangle()
    {
        Strip(200, out var positions, out var triangles);
        foreach (var p in MeshSplit.ByCell(positions, triangles, 32f))
        {
            var xs = p.Vertices.Select(v => positions[v * 3]).ToList();
            Assert.GreaterOrEqual(xs.Min(), p.CellX * 32f - 1f);
            Assert.LessOrEqual(xs.Max(), (p.CellX + 1) * 32f + 1f);
        }
    }

    [Test]
    public void Negative_Places_Have_Their_Own_Cells_And_The_Split_Repeats()
    {
        var positions = new List<float> { -3, 0, -3, -2, 0, -3, -3, 0, -2, 3, 0, 3, 4, 0, 3, 3, 0, 4 };
        var triangles = new List<int> { 0, 1, 2, 3, 4, 5 };
        var a = MeshSplit.ByCell(positions, triangles, 10f);
        var b = MeshSplit.ByCell(positions, triangles, 10f);
        CollectionAssert.AreEqual(new[] { (-1, -1), (0, 0) }, a.Select(p => (p.CellX, p.CellZ)));
        CollectionAssert.AreEqual(a.SelectMany(p => p.Vertices), b.SelectMany(p => p.Vertices));
    }

    [Test]
    public void Nothing_In_Gives_Nothing_Out_And_A_Cell_Needs_A_Size()
    {
        Assert.IsEmpty(MeshSplit.ByCell(new List<float>(), new List<int>(), 8f));
        Assert.Throws<ArgumentOutOfRangeException>(() => MeshSplit.ByCell(new List<float>(), new List<int>(), 0f));
    }

    [Test]
    public void A_Generated_Citys_Buildings_Split_Without_Losing_A_Triangle()
    {
        var plan = CityFixture.Generate(1);
        var data = new MeshData();
        foreach (var building in plan.Buildings.Take(300)) Arch.Build(data, building, 0);
        var pieces = MeshSplit.ByCell(data.Positions, data.Triangles, 64f);
        Assert.Greater(pieces.Count, 1);
        Assert.AreEqual(data.TriangleCount, pieces.Sum(p => p.Triangles.Count / 3));
    }
}
