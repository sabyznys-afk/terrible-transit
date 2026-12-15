using System.Collections.Generic;
using NUnit.Framework;

namespace TerribleTransit.UI.Tests
{
    /// <summary>G07: the sprite maths behind the Toybox Transit style, plus the layout helpers that keep every page on the canvas.</summary>
    public class UiShapesTests
    {
        const int Size = 64;

        static float Total(int icon) { float sum = 0f; for (int y = 0; y < Size; y++) for (int x = 0; x < Size; x++) sum += UiShapes.GlyphCoverage(icon, x, y, Size); return sum; }

        [Test] public void RoundedBox_Is_Solid_In_The_Middle_Empty_In_The_Corner_And_Symmetric()
        {
            Assert.AreEqual(1f, UiShapes.RoundedBox(16f, 16f, 32, 32, 8f), 1e-4f);
            Assert.AreEqual(0f, UiShapes.RoundedBox(0.5f, 0.5f, 32, 32, 8f), 1e-4f, "the corner pixel is cut off by the radius");
            Assert.AreEqual(1f, UiShapes.RoundedBox(16f, 0.5f, 32, 32, 8f), 1e-4f, "the straight edge is full");
            Assert.AreEqual(UiShapes.RoundedBox(3.5f, 5.5f, 32, 32, 8f), UiShapes.RoundedBox(28.5f, 26.5f, 32, 32, 8f), 1e-4f);
        }

        [Test] public void SoftBox_Fades_From_The_Middle_To_Nothing_At_The_Edge()
        {
            float centre = UiShapes.SoftBox(32f, 32f, 64, 64, 8f, 16f), mid = UiShapes.SoftBox(12f, 32f, 64, 64, 8f, 16f), edge = UiShapes.SoftBox(0.5f, 32f, 64, 64, 8f, 16f);
            Assert.AreEqual(1f, centre, 1e-4f); Assert.Greater(centre, mid); Assert.Greater(mid, edge); Assert.Less(edge, 0.05f);
        }

        [Test] public void Every_Role_Glyph_Has_Ink_But_Leaves_Room_Round_It()
        {
            for (int i = 0; i < UiShapes.GlyphCount; i++)
            {
                float t = Total(i);
                Assert.Greater(t, Size * Size * 0.06f, "glyph " + i + " is not empty"); Assert.Less(t, Size * Size * 0.62f, "glyph " + i + " is not a filled block");
                Assert.AreEqual(0f, UiShapes.GlyphCoverage(i, 0, 0, Size), 1e-4f, "glyph " + i + " keeps its corner clear");
            }
        }

        [Test] public void The_Eight_Glyphs_Are_Different_Shapes()
        {
            var seen = new List<float[]>();
            for (int i = 0; i < UiShapes.GlyphCount; i++)
            {
                var px = new float[Size * Size];
                for (int y = 0; y < Size; y++) for (int x = 0; x < Size; x++) px[y * Size + x] = UiShapes.GlyphCoverage(i, x, y, Size);
                foreach (var other in seen)
                {
                    float diff = 0f; for (int k = 0; k < px.Length; k++) diff += System.Math.Abs(px[k] - other[k]);
                    Assert.Greater(diff, 150f, "glyph " + i + " must not look like an earlier one");
                }
                seen.Add(px);
            }
        }

        [Test] public void Glyph_Index_Outside_Range_Falls_Back_To_The_Last_One_Without_Throwing()
        {
            Assert.DoesNotThrow(() => UiShapes.GlyphDistance(99, 0f, 0f));
        }

        [Test] public void FitWidth_Keeps_The_Panel_Inside_The_Canvas()
        {
            Assert.AreEqual(860f, UiLayout.FitWidth(860f, 1349f, 16f));
            Assert.AreEqual(1124f - 32f, UiLayout.FitWidth(860f * 2f, 1124f, 16f));
            Assert.AreEqual(0f, UiLayout.FitWidth(860f, 10f, 16f));
        }

        [Test] public void RowStep_Shares_The_Height_And_Caps_At_The_Maximum()
        {
            Assert.AreEqual(58f, UiLayout.RowStep(5, 510f, 58f));
            Assert.AreEqual(510f / 11f, UiLayout.RowStep(11, 510f, 58f), 1e-4f);
            Assert.AreEqual(58f, UiLayout.RowStep(0, 510f, 58f));
        }
    }
}
