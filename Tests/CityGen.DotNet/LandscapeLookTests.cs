using System;
using System.Collections.Generic;
using NUnit.Framework;
using TerribleTransit.CityGen;
using TerribleTransit.Game;

/// <summary>The smooth distant land.</summary>
[TestFixture]
public class LandscapeLookTests
{
    static CityPlan _city;
    static CityPlan City => _city ??= CityFixture.Generate(10001);

    static (float, float, float) Colour(int index) => index == Palette.Cream ? (1f, 1f, 1f) : (0f, 0f, 0f);

    [Test]
    public void Smoothing_welds_shared_corners_and_blends_their_colour_and_normal()
    {
        var m = new MeshData();
        P3 a = new P3(0f, 0f, 0f), b = new P3(0f, 0f, 10f), c = new P3(10f, 0f, 0f), d = new P3(10f, 5f, 10f);
        m.Tri(a, b, c, Palette.Cream, Surface.Matte);
        m.Tri(c, b, d, Palette.DarkStone, Surface.Vegetation);

        var s = LandSmoothing.Of(m, Colour, 0);

        Assert.AreEqual(4, s.VertexCount, "the two shared corners are one vertex each");
        Assert.AreEqual(6, s.Triangles.Count);
        for (int v = 0; v < s.VertexCount; v++)
        {
            float x = s.Normals[v * 3], y = s.Normals[v * 3 + 1], z = s.Normals[v * 3 + 2];
            Assert.AreEqual(1.0, Math.Sqrt(x * x + y * y + z * z), 1e-4);
        }
        Assert.AreEqual(1f, s.Colours[s.Triangles[0] * 3], 1e-5, "a corner of the first triangle only keeps its colour");
        Assert.That(s.Colours[s.Triangles[1] * 3], Is.InRange(0.1f, 0.9f), "a shared corner is between the two");
        Assert.AreEqual(0f, s.Green[s.Triangles[0]], 1e-5);
        Assert.AreEqual(1f, s.Green[s.Triangles[5]], 1e-5);
    }

    [Test]
    public void An_upright_bank_does_not_tilt_the_ground_beside_it()
    {
        var m = new MeshData();
        P3 a = new P3(0f, 0f, 0f), b = new P3(0f, 0f, 10f), c = new P3(10f, 0f, 10f), d = new P3(10f, 0f, 0f);
        m.Quad(a, b, c, d, 0, Surface.Matte);
        m.Quad(new P3(0f, -5f, 0f), new P3(0f, -5f, 10f), b, a, 0, Surface.Matte);

        var s = LandSmoothing.Of(m, Colour, 2);

        int ground = 0;
        for (int v = 0; v < s.VertexCount; v++)
            if (s.Normals[v * 3 + 1] > 0.999f) ground++;
            else Assert.AreEqual(0f, s.Normals[v * 3 + 1], 1e-4, "the bank stays upright");
        Assert.AreEqual(4, ground);
        Assert.AreEqual(8, s.VertexCount);
    }

    [Test]
    public void Softening_lowers_a_spike_and_leaves_the_outer_edge()
    {
        var m = new MeshData();
        for (int i = 0; i < 2; i++)
            for (int k = 0; k < 2; k++)
            {
                P3 At(int x, int z) => new P3(x * 10f, x == 1 && z == 1 ? 8f : 0f, z * 10f);
                m.Tri(At(i, k), At(i, k + 1), At(i + 1, k + 1), 0, Surface.Matte);
                m.Tri(At(i, k), At(i + 1, k + 1), At(i + 1, k), 0, Surface.Matte);
            }

        var s = LandSmoothing.Of(m, Colour, 0, (x, z) => true);

        int raised = 0;
        for (int v = 0; v < s.VertexCount; v++)
        {
            bool middle = s.Positions[v * 3] == 10f && s.Positions[v * 3 + 2] == 10f;
            Assert.AreEqual(middle ? 4f : 0f, s.Positions[v * 3 + 1], 1e-5);
            if (middle) raised++;
        }
        Assert.AreEqual(1, raised);
    }

    [Test]
    public void The_horizon_stays_within_its_triangle_budget_and_welds_into_one_surface()
    {
        var land = new MeshData(); var water = new MeshData(); var woods = new MeshData();
        CityGround.Mountains(land, water, City.Masterplan, woods);
        var smooth = LandSmoothing.Of(land, Colour, 2);
        TestContext.Progress.WriteLine($"horizon: {land.TriangleCount} triangles, {land.VertexCount} flat vertices welded to {smooth.VertexCount}; woods {woods.TriangleCount} triangles");

        Assert.Greater(land.TriangleCount, 20000, "fine enough that the ridges are not a few big facets");
        Assert.Less(land.TriangleCount, 90000, "one static draw call, still a small one");
        Assert.Less(smooth.VertexCount, land.VertexCount / 4, "the triangles share their corners");
        for (int v = 0; v < smooth.VertexCount; v++) Assert.GreaterOrEqual(smooth.Normals[v * 3 + 1], -1e-4f, "none of the land faces down");
    }
}
