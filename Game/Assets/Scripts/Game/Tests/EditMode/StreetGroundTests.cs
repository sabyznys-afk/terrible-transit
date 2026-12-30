using System;
using System.Collections.Generic;
using NUnit.Framework;
using TerribleTransit.CityGen;

namespace TerribleTransit.Game.EditModeTests
{
    /// <summary>
    /// The ground under people's feet and the walkers' lanes, on a straight street with one cross street. Also built by
    /// Tests/CityGen.DotNet, so it needs nothing of Unity.
    /// </summary>
    public class StreetGroundTests
    {
        const double Middle = -1.75;        // the street's middle, left of the route line
        CityPlan _city;
        StreetGround _ground;

        [OneTimeSetUp] public void SetUp()
        {
            _city = new CityPlan { Masterplan = Masterplan.CreateDefault() };
            var street = new List<P2>();
            for (int z = 0; z <= 200; z += 4) street.Add(new P2(Middle, z));
            _city.Roads.Add(new Road { Class = RoadClass.Route, Name = "Line", Width = 7.6, Points = street });
            _city.Roads.Add(new Road { Class = RoadClass.Local, Name = "Cross", Width = 8, Points = new List<P2> { new P2(-40, 100), new P2(40, 100) } });
            _ground = new StreetGround(_city);
        }

        float At(double fromMiddle, double z) => _ground.Height(Middle + fromMiddle, z);

        [Test] public void Road_Gutter_Kerb_And_Pavement_Each_Have_Their_Height()
        {
            foreach (int side in new[] { -1, 1 })
            {
                Assert.AreEqual(0.03f, At(side * 0.5, 50), 1e-4f, "road");
                Assert.AreEqual(0.03f, At(side * 3.65, 50), 1e-4f, "gutter");
                Assert.AreEqual(0.158f, At(side * 3.9, 50), 1e-4f, "kerbstone");
                Assert.AreEqual(0.15f, At(side * 5.0, 50), 1e-4f, "pavement");
                Assert.AreEqual(0.15f, At(side * 8.2, 50), 1e-4f, "back of the pavement");
                Assert.AreEqual(-0.015f, At(side * 9.0, 50), 1e-4f, "beyond it");
            }
            Assert.AreEqual(-0.01f, At(60, 50), 1e-4f, "block ground");
        }

        [Test] public void Offsets_Are_Measured_From_The_Street_Middle_Not_The_Route_Line()
        {
            // 3 m right of the route line is 4.75 m from the middle of the street: on the pavement
            Assert.AreEqual(0.15f, _ground.Height(3.0, 50), 1e-4f);
            Assert.AreEqual(0.03f, _ground.Height(-3.0, 50), 1e-4f);
            Assert.IsTrue(_ground.Project(3.0, 50, out double along, out double right));
            Assert.AreEqual(50, along, 0.01); Assert.AreEqual(4.75, right, 0.01);
        }

        [Test] public void At_A_Junction_The_Road_Replaces_The_Pavement()
        {
            foreach (int side in new[] { -1, 1 })
            {
                Assert.IsTrue(_ground.InJunction(97.5, side));
                Assert.AreEqual(0.02f, At(side * 6.0, 97.5), 1e-4f);
                Assert.AreEqual(0.02f, At(side * 3.9, 97.5), 1e-4f, "no kerb either");
                Assert.AreEqual(0.03f, At(side * 2.0, 97.5), 1e-4f);
            }
            Assert.AreEqual(0.004f, At(15, 100), 1e-4f, "the side street beyond");
        }

        [Test] public void Outside_The_City_It_Follows_The_Land_And_Its_Slope()
        {
            var bounds = LandBounds.Of(_city.Masterplan);
            double x = _city.Masterplan.MaxX + 400, z = 1500;
            float surface = Landscape.Surface(bounds, x, z, (a, b) => Landscape.Height(bounds, a, b));
            Assert.That(_ground.Height(x, z) - surface, Is.InRange(-0.041f, 0.046f));
            _ground.Normal(x, z, out float nx, out float ny, out float nz);
            Assert.AreEqual(1.0, Math.Sqrt(nx * nx + ny * ny + nz * nz), 1e-4);
            Assert.Greater(ny, 0.5f);
            _ground.Normal(0, 50, out nx, out ny, out nz);
            Assert.AreEqual(1f, ny, "level in town");
        }

        [Test] public void A_Kerb_Takes_A_Moment_And_A_Teleport_None()
        {
            float y = StreetGround.Ease(0.03f, 0.15f, 0.05f);
            Assert.AreEqual(0.09f, y, 1e-4f);
            Assert.AreEqual(0.15f, StreetGround.Ease(y, 0.15f, 0.1f), 1e-4f);
            Assert.AreEqual(3f, StreetGround.Ease(0f, 3f, 0.01f));
        }

        [Test] public void The_Answer_Is_The_Height_Of_What_Is_Drawn()
        {
            var mesh = new MeshData();
            CityGround.RouteRoad(mesh, _city);
            for (double z = 5.25; z < 195; z += 2.5)
                foreach (double d in new[] { 0.5, 2.0, 3.65, 3.9, 5.0, 6.5, 8.0 })
                    foreach (int side in new[] { -1, 1 })
                        Assert.AreEqual(Drawn(mesh, Middle + side * d, z), At(side * d, z), 0.02f, $"z {z}, {side * d} m");
        }

        // the highest drawn surface under a point, looking down
        static float Drawn(MeshData m, double x, double z)
        {
            double best = double.MinValue;
            for (int t = 0; t + 2 < m.Triangles.Count; t += 3)
            {
                int a = m.Triangles[t] * 3, b = m.Triangles[t + 1] * 3, c = m.Triangles[t + 2] * 3;
                double ax = m.Positions[a], az = m.Positions[a + 2], bx = m.Positions[b], bz = m.Positions[b + 2], cx = m.Positions[c], cz = m.Positions[c + 2];
                double det = (bz - cz) * (ax - cx) + (cx - bx) * (az - cz);
                if (Math.Abs(det) < 1e-9) continue;                     // a wall
                double u = ((bz - cz) * (x - cx) + (cx - bx) * (z - cz)) / det, v = ((cz - az) * (x - cx) + (ax - cx) * (z - cz)) / det, w = 1 - u - v;
                if (u < -1e-6 || v < -1e-6 || w < -1e-6) continue;
                double y = u * m.Positions[a + 1] + v * m.Positions[b + 1] + w * m.Positions[c + 1];
                if (y < 0.5 && y > best) best = y;
            }
            return (float)best;
        }

        [Test] public void Walkers_Lanes_Go_Round_What_Stands_On_The_Pavement()
        {
            var shelter = new OBB(new P2(Middle + 5.9, 50), 1.05, 3.9, 0);
            var post = new OBB(new P2(Middle - 6.5, 150), 0.5, 0.5, 0);
            var lanes = new WalkLanes(new Path2(_city.Roads[0].Points), new[] { shelter, post });
            var was = new float[2, 3];
            for (double z = 0; z <= 200; z += WalkLanes.BinM)
                foreach (int side in new[] { -1, 1 })
                    for (int i = 0; i < 3; i++)
                    {
                        float x = lanes.Lateral(z, side, i * 0.5f);
                        Assert.That(x, Is.InRange((float)WalkLanes.Inner - 1e-3f, (float)WalkLanes.Outer + 1e-3f), "on the pavement");
                        var at = new P2(Middle + side * x, z);
                        foreach (var box in new[] { shelter, post }) Assert.IsFalse(Inside(box, at, WalkLanes.BodyRadius - 0.01), $"through something at z {z}, side {side}");
                        if (z > 0) Assert.LessOrEqual(Math.Abs(x - was[(side + 1) / 2, i]), WalkLanes.AsideMPerM * WalkLanes.BinM + 1e-3, "no sudden step aside");
                        was[(side + 1) / 2, i] = x;
                    }
            Assert.AreEqual((float)WalkLanes.ClearFrom, lanes.Lateral(100, 1, 0f), 1e-4f, "back on the line");
        }

        static bool Inside(in OBB box, P2 p, double grow)
        {
            var d = p - box.Center;
            return Math.Abs(P2.Dot(d, box.AxisX)) < box.Width * 0.5 + grow && Math.Abs(P2.Dot(d, box.AxisZ)) < box.Depth * 0.5 + grow;
        }
    }
}
