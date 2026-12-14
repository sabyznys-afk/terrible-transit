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
            int budget = Arch.IsMonument(b.Family) ? (lod == 0 ? Arch.MonumentBudget : Arch.MonumentSkylineBudget)
                : Large(b) ? (lod == 0 ? Arch.LandmarkBudget : Arch.LandmarkSkylineBudget) : (lod == 0 ? Arch.Budget : Arch.SkylineBudget);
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

    static BuildingSpec Sample(Family family, ulong variant = 12345, double x = 0, double yaw = 0) => new BuildingSpec
    {
        Family = family, District = DistrictType.Residential, Footprint = new OBB(new P2(x, 0), 16, 12, yaw), Floors = 4, FloorHeight = 3.2,
        Height = 17, Roof = RoofType.Gable, Wall = Palette.Cream, RoofColor = Palette.ClayRoof, Trim = Palette.Ashlar, Variant = variant, Id = 7
    };

    [Test]
    public void Every_family_is_made_of_sound_triangles()
    {
        foreach (Family family in Enum.GetValues(typeof(Family)))
            foreach (RoofType roof in Enum.GetValues(typeof(RoofType)))
                for (int lod = 0; lod < 2; lod++)
                {
                    var spec = Sample(family, 977, 40, 33);
                    spec.Roof = roof;
                    var m = new MeshData();
                    Arch.Build(m, spec, lod);
                    for (int t = 0; t < m.TriangleCount; t++)
                    {
                        P3 At(int k) { int i = m.Triangles[t * 3 + k]; return new P3(m.Positions[i * 3], m.Positions[i * 3 + 1], m.Positions[i * 3 + 2]); }
                        var cross = P3.Cross(At(1) - At(0), At(2) - At(0));
                        string what = $"{family} {roof} lod{lod} triangle {t}";
                        Assert.Greater(P3.Dot(cross, cross), 1e-10f, "degenerate: " + what);
                        int n = m.Triangles[t * 3];
                        var stored = new P3(m.Normals[n * 3], m.Normals[n * 3 + 1], m.Normals[n * 3 + 2]);
                        // the two halves of a bent quad share the first half's normal
                        Assert.Greater(P3.Dot(cross.Normalized, stored), 0.3f, "winding: " + what);
                    }
                }
    }

    /// <summary>A tile bakes many buildings into one mesh: each must come out as it would alone.</summary>
    [Test]
    public void A_building_does_not_depend_on_what_was_built_before_it()
    {
        foreach (Family family in Enum.GetValues(typeof(Family)))
            for (int lod = 0; lod < 2; lod++)
            {
                var alone = new MeshData();
                Arch.Build(alone, Sample(family), lod);
                var shared = new MeshData();
                Arch.Build(shared, Sample(Family.PerimeterBlock, 3, 100), lod);
                Arch.Build(shared, Sample(Family.ArtNouveau, 4, 200), lod);
                int before = shared.TriangleCount;
                Arch.Build(shared, Sample(family), lod);
                Assert.AreEqual(alone.TriangleCount, shared.TriangleCount - before, $"{family} lod{lod}");
            }
    }

    /// <summary>Highest window glass count on one wall of an unturned building: 0 right, 1 rear, 2 left.</summary>
    static int[] Glazing(MeshData m, BuildingSpec s)
    {
        var count = new int[3];
        for (int t = 0; t < m.TriangleCount; t++)
        {
            int i = m.Triangles[t * 3];
            if (m.Attributes[i * 2 + 1] != Surface.Lamp) continue;
            if (m.Normals[i * 3] > 0.99f && m.Positions[i * 3] > s.Footprint.Width * 0.5 - 0.4) count[0]++;
            if (m.Normals[i * 3 + 2] > 0.99f && m.Positions[i * 3 + 2] > s.Footprint.Depth * 0.5 - 0.4) count[1]++;
            if (m.Normals[i * 3] < -0.99f && m.Positions[i * 3] < -s.Footprint.Width * 0.5 + 0.4) count[2]++;
        }
        return count;
    }

    [TestCase(Family.HistoricHouse)]
    [TestCase(Family.Townhouse)]
    [TestCase(Family.ArtNouveau)]
    [TestCase(Family.PerimeterBlock)]
    [TestCase(Family.ModernResidential)]
    [TestCase(Family.Commercial)]
    [TestCase(Family.OfficeBlock)]
    public void Flanks_and_rear_have_windows_at_both_levels(Family family)
    {
        for (int lod = 0; lod < 2; lod++)
        {
            var spec = Sample(family);
            var m = new MeshData();
            Arch.Build(m, spec, lod);
            var glass = Glazing(m, spec);
            for (int side = 0; side < 3; side++) Assert.Greater(glass[side], 0, $"{family} lod{lod} side {side}");
        }
    }

    [Test]
    public void A_wall_against_a_neighbour_is_left_alone()
    {
        var spec = Sample(Family.Townhouse);
        var right = Sample(Family.Townhouse, 8, 16.2);
        var apart = Sample(Family.Townhouse, 9, -25);
        var party = Arch.PartyWallsOf(spec, new[] { spec, right, apart });
        Assert.AreEqual((float)right.WallHeight, party.Right, 0.01f);
        Assert.AreEqual(0f, party.Left);
        Assert.AreEqual(0f, party.Back);

        var open = new MeshData(); Arch.Build(open, spec, 0);
        var closed = new MeshData(); Arch.Build(closed, spec, 0, party);
        Assert.Less(Glazing(closed, spec)[0], Glazing(open, spec)[0]);
        Assert.Greater(Glazing(closed, spec)[2], 0);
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

    // Averages before the depth pass (seed 10001, ordinary buildings): lod0 932 triangles, lod1 113.
    const double SkylineAverage = 124;

    [TestCase(10001)]
    [TestCase(57291)]
    public void Ordinary_buildings_average_within_budget(int seed)
    {
        var ordinary = CityFixture.Generate(seed).Buildings.Where(b => !Large(b) && !Arch.IsMonument(b.Family)).ToList();
        double near = 0, far = 0;
        foreach (var b in ordinary)
        {
            var m = new MeshData(); Arch.Build(m, b, 0); near += m.TriangleCount;
            var k = new MeshData(); Arch.Build(k, b, 1); far += k.TriangleCount;
        }
        Assert.LessOrEqual(near / ordinary.Count, Arch.AverageBudget, "lod0 average");
        Assert.LessOrEqual(far / ordinary.Count, SkylineAverage, "lod1 average: the whole far city is drawn with it");
    }

    /// <summary>The glass has to read as set back: most front windows have something standing well proud beside them.</summary>
    [TestCase(Family.HistoricHouse)]
    [TestCase(Family.Townhouse)]
    [TestCase(Family.ArtNouveau)]
    [TestCase(Family.PerimeterBlock)]
    [TestCase(Family.ModernResidential)]
    [TestCase(Family.PostWarSlab)]
    [TestCase(Family.Commercial)]
    [TestCase(Family.OfficeBlock)]
    [TestCase(Family.DetachedHouse)]
    [TestCase(Family.Warehouse)]
    public void Front_windows_sit_back_behind_their_surrounds(Family family)
    {
        var spec = Sample(family);
        var m = new MeshData();
        Arch.Build(m, spec, 0);
        var glass = new System.Collections.Generic.List<(float x0, float x1, float y0, float y1, float z)>();
        var solid = new System.Collections.Generic.List<(float x0, float x1, float y0, float y1, float z)>();
        for (int t = 0; t < m.TriangleCount; t++)
        {
            int i = m.Triangles[t * 3], j = m.Triangles[t * 3 + 1], k = m.Triangles[t * 3 + 2];
            if (m.Normals[i * 3 + 2] > -0.95f) continue;
            float Min(int o) => Math.Min(m.Positions[i * 3 + o], Math.Min(m.Positions[j * 3 + o], m.Positions[k * 3 + o]));
            float Max(int o) => Math.Max(m.Positions[i * 3 + o], Math.Max(m.Positions[j * 3 + o], m.Positions[k * 3 + o]));
            var face = (Min(0), Max(0), Min(1), Max(1), Min(2));
            if (m.Attributes[i * 2 + 1] != Surface.Lamp) solid.Add(face);
            else if (face.Item2 - face.Item1 > 0.4f && face.Item4 - face.Item3 > 0.5f) glass.Add(face);
        }
        Assert.Greater(glass.Count, 0, family.ToString());
        int framed = glass.Count(g => solid.Any(s => s.z <= g.z - 0.07f && s.x1 >= g.x0 - 0.3f && s.x0 <= g.x1 + 0.3f && s.y1 >= g.y0 - 0.2f && s.y0 <= g.y1 + 0.3f));
        Assert.Greater(framed / (float)glass.Count, 0.5f, $"{family}: {framed} of {glass.Count}");
    }

    static void EveryFaceLeaves(MeshData m, int from, int to, P3 inside, string what)
    {
        for (int t = from; t < to; t++)
        {
            var c = new P3(0f, 0f, 0f);
            for (int k = 0; k < 3; k++) { int i = m.Triangles[t * 3 + k]; c += new P3(m.Positions[i * 3], m.Positions[i * 3 + 1], m.Positions[i * 3 + 2]) * (1f / 3f); }
            int n = m.Triangles[t * 3];
            Assert.Greater(P3.Dot(new P3(m.Normals[n * 3], m.Normals[n * 3 + 1], m.Normals[n * 3 + 2]), c - inside), 0f, what + " triangle " + t);
        }
    }

    [Test]
    public void Relief_solids_face_outwards()
    {
        for (int side = 0; side < 4; side++)
        {
            var f = MeshData.Wall(side, 0f, 0f, 10f, 8f);
            var m = new MeshData();
            m.Frame(f, 2f, 1f, 4f, 3f, 0.2f, 0.2f, 0.15f, 0, 0);
            Assert.AreEqual(18, m.TriangleCount);
            EveryFaceLeaves(m, 0, 6, f.At(1.9f, 2.1f, 0.075f), "left jamb");
            EveryFaceLeaves(m, 6, 12, f.At(4.1f, 2.1f, 0.075f), "right jamb");
            EveryFaceLeaves(m, 12, 18, f.At(3f, 3.1f, 0.075f), "head");

            var b = new MeshData();
            b.Bracket(f, 3f, 3f, 0.4f, 0.3f, 0.1f, 0, 0);
            EveryFaceLeaves(b, 0, b.TriangleCount, f.At(3f, 2.87f, 0.1f), "bracket");

            var r = new MeshData();
            r.ArchRing(f, 3f, 1f, 2f, 1f, 0.3f, 0.2f, 6, 0, 0);
            var centre = f.At(3f, 2f, 0f);
            for (int t = 0; t < r.TriangleCount; t++)
            {
                var c = new P3(0f, 0f, 0f);
                for (int k = 0; k < 3; k++) { int i = r.Triangles[t * 3 + k]; c += new P3(r.Positions[i * 3], r.Positions[i * 3 + 1], r.Positions[i * 3 + 2]) * (1f / 3f); }
                int v = r.Triangles[t * 3];
                var n = new P3(r.Normals[v * 3], r.Normals[v * 3 + 1], r.Normals[v * 3 + 2]);
                float facing = P3.Dot(n, f.Out);
                if (facing > 0.9f) continue;
                var radial = c - centre - f.Out * P3.Dot(c - centre, f.Out);
                bool soffit = P3.Dot(radial, radial) < 1.15f * 1.15f;
                Assert.That(P3.Dot(n, radial), soffit ? Is.LessThan(0f) : Is.GreaterThan(0f), "arch triangle " + t);
                Assert.Greater(facing, -0.1f, "arch face turned into the wall");
            }
        }
        var ridge = new MeshData();
        ridge.Ridge(new P3(0f, 5f, 0f), new P3(4f, 5f, 0f), 0.2f, 0.1f, 0, 0);
        EveryFaceLeaves(ridge, 0, ridge.TriangleCount, new P3(2f, 4.98f, 0f), "ridge");
    }
}
