using System.Collections.Generic;
using NUnit.Framework;

namespace TerribleTransit.Stations.Tests
{
    public class NavigatorMapTests
    {
        static NavigatorMap Map()
        {
            var m = new NavigatorMap();
            Assert.IsTrue(m.SetNodes(new[]
            {
                new MapNode { Key = "c", DistanceM = 300f, X = 100f, Z = 200f },
                new MapNode { Key = "a", DistanceM = 0f, X = 0f, Z = 0f },
                new MapNode { Key = "b", DistanceM = 100f, X = 100f, Z = 0f },
                new MapNode { Key = null, DistanceM = 50f },
                new MapNode { Key = "nan", DistanceM = float.NaN },
            }).IsOk);
            return m;
        }

        [Test] public void Nodes_Are_Sorted_By_Distance_And_Invalid_Ones_Skipped()
        {
            var m = Map(); Assert.AreEqual(3, m.Nodes.Count);
            Assert.AreEqual("a", m.Nodes[0].Key); Assert.AreEqual("b", m.Nodes[1].Key); Assert.AreEqual("c", m.Nodes[2].Key);
            Assert.AreEqual(300f, m.LengthM, 1e-4f);
        }

        [Test] public void Bus_Is_Projected_Onto_The_Right_Segment()
        {
            var m = Map();
            var p = m.Project(50f); Assert.AreEqual(0, p.Segment); Assert.AreEqual(0.5f, p.T, 1e-4f); Assert.AreEqual(50f, p.X, 1e-4f); Assert.AreEqual(0f, p.Z, 1e-4f); Assert.AreEqual(1, p.NextNode); Assert.AreEqual(50f, p.DistanceToNextM, 1e-4f);
            p = m.Project(200f); Assert.AreEqual(1, p.Segment); Assert.AreEqual(0.5f, p.T, 1e-4f); Assert.AreEqual(100f, p.X, 1e-4f); Assert.AreEqual(100f, p.Z, 1e-4f); Assert.AreEqual(2, p.NextNode);
            p = m.Project(100f); Assert.AreEqual(1, p.Segment); Assert.AreEqual(0f, p.T, 1e-4f); Assert.AreEqual(2, p.NextNode);
        }

        [Test] public void Before_Start_And_Past_End_Clamp_And_Bad_Input_Is_Safe()
        {
            var m = Map();
            var p = m.Project(-20f); Assert.AreEqual(0, p.Segment); Assert.AreEqual(0, p.NextNode); Assert.AreEqual(20f, p.DistanceToNextM, 1e-4f); Assert.IsFalse(p.PastEnd);
            p = m.Project(999f); Assert.IsTrue(p.PastEnd); Assert.AreEqual(-1, p.NextNode); Assert.AreEqual(100f, p.X, 1e-4f); Assert.AreEqual(200f, p.Z, 1e-4f);
            p = m.Project(300f); Assert.IsFalse(p.PastEnd); Assert.AreEqual(2, p.NextNode);
            foreach (var v in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity }) { p = m.Project(v); Assert.IsFalse(float.IsNaN(p.X)); Assert.IsFalse(float.IsNaN(p.T)); }
            var empty = new NavigatorMap(); Assert.IsFalse(empty.SetNodes(null).IsOk); Assert.AreEqual(-1, empty.Project(10f).Segment);
        }

        [Test] public void Projection_Is_Monotonic_And_Deterministic()
        {
            var a = NavigatorMap.FromDistances(new List<float> { 500f, 100f, 300f }); var b = NavigatorMap.FromDistances(new List<float> { 500f, 100f, 300f });
            float prev = float.NegativeInfinity;
            for (float d = 0f; d <= 600f; d += 7f)
            {
                var pa = a.Project(d); var pb = b.Project(d);
                Assert.AreEqual(pa.X, pb.X); Assert.AreEqual(pa.Segment, pb.Segment); Assert.AreEqual(pa.NextNode, pb.NextNode);
                Assert.GreaterOrEqual(pa.X, prev); prev = pa.X;
            }
        }

        [Test] public void Map_Does_Not_Change_Existing_Navigator_CallOuts()
        {
            var n = new NavigatorLogic(); n.SetEvents(new[] { new CallOut { Key = "0", DistanceMeters = 100f } });
            Assert.AreEqual(1, n.ActiveCallOuts(0f, 1f).Count);
        }
    }
}
