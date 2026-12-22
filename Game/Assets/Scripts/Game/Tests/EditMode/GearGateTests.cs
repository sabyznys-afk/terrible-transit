using NUnit.Framework;

namespace TerribleTransit.Game.Tests
{
    /// <summary>The pure layout of the cab's gear lever gate (greybox view, see GearGate).</summary>
    public class GearGateTests
    {
        [Test] public void Neutral_Is_Upright_For_Any_Box() { foreach (int n in new[] { 1, 5, 6, 8 }) Assert.AreEqual((0f, 0f), GearGate.Angles(0, n)); }
        [Test] public void Negative_Gear_Or_No_Gears_Is_Neutral() { Assert.AreEqual((0f, 0f), GearGate.Angles(-3, 6)); Assert.AreEqual((0f, 0f), GearGate.Angles(2, 0)); Assert.AreEqual((0f, 0f), GearGate.Angles(2, -1)); }

        [Test] public void Odd_And_Even_Gears_Sit_On_Opposite_Sides_Mirrored()
        {
            foreach (int n in new[] { 5, 6, 8 })
                for (int g = 1; g + 1 <= n; g += 2)
                {
                    var a = GearGate.Angles(g, n); var b = GearGate.Angles(g + 1, n);
                    Assert.AreEqual(a.xDeg, b.xDeg, 1e-5f, "a pair shares a row (" + g + "," + (g + 1) + " of " + n + ")"); Assert.AreEqual(-a.zDeg, b.zDeg, 1e-5f); Assert.AreNotEqual(0f, a.zDeg);
                }
        }

        [Test] public void Rows_Run_Front_To_Back_And_Every_Gear_Has_Its_Own_Spot()
        {
            foreach (int n in new[] { 5, 6, 8 })
            {
                var seen = new System.Collections.Generic.HashSet<(float, float)> { GearGate.Angles(0, n) }; float lastX = float.NegativeInfinity;
                for (int g = 1; g <= n; g++) { var a = GearGate.Angles(g, n); Assert.IsTrue(seen.Add(a), "gear " + g + " of " + n + " collides"); Assert.GreaterOrEqual(a.xDeg, lastX, "rows never go back"); lastX = a.xDeg; }
            }
        }

        [Test] public void Angles_Stay_Within_The_Limit_For_5_6_And_8_Gear_Boxes()
        {
            foreach (int n in new[] { 1, 2, 5, 6, 8, 12 }) for (int g = -2; g <= n + 3; g++) { var a = GearGate.Angles(g, n); Assert.LessOrEqual(System.Math.Abs(a.xDeg), GearGate.MaxDeg, g + "/" + n); Assert.LessOrEqual(System.Math.Abs(a.zDeg), GearGate.MaxDeg, g + "/" + n); }
        }

        [Test] public void A_Gear_Above_The_Top_Is_The_Top_Gear() { Assert.AreEqual(GearGate.Angles(6, 6), GearGate.Angles(9, 6)); Assert.AreEqual(GearGate.Angles(5, 5), GearGate.Angles(50, 5)); }
        [Test] public void A_Single_Gear_Box_Has_One_Row() { Assert.AreEqual(0f, GearGate.Angles(1, 1).xDeg); Assert.AreEqual(0f, GearGate.Angles(2, 2).xDeg); }

        [Test] public void Approach_Moves_By_At_Most_The_Step_Never_Overshoots_And_Is_NaN_Safe()
        {
            Assert.AreEqual(1f, GearGate.Approach(0f, 5f, 1f)); Assert.AreEqual(5f, GearGate.Approach(4.5f, 5f, 1f)); Assert.AreEqual(-1f, GearGate.Approach(0f, -5f, 1f)); Assert.AreEqual(-5f, GearGate.Approach(-4.5f, -5f, 1f));
            Assert.AreEqual(3f, GearGate.Approach(3f, 3f, 1f)); Assert.AreEqual(2f, GearGate.Approach(2f, 9f, 0f), "no step, no move"); Assert.AreEqual(2f, GearGate.Approach(2f, 9f, float.NaN));
            Assert.AreEqual(0f, GearGate.Approach(float.NaN, 9f, 1f)); Assert.AreEqual(0f, GearGate.Approach(1f, float.NaN, 1f));
        }

        [Test] public void The_Knob_Reaches_Any_Gear_Within_A_Second_And_A_Half()
        {
            float x = 0f, z = 0f; var t = GearGate.Angles(6, 6); for (int i = 0; i < 90; i++) { x = GearGate.Approach(x, t.xDeg, GearGate.SpeedDegPerSec / 60f); z = GearGate.Approach(z, t.zDeg, GearGate.SpeedDegPerSec / 60f); }
            Assert.AreEqual(t.xDeg, x, 1e-4f); Assert.AreEqual(t.zDeg, z, 1e-4f);
        }
    }
}
