using NUnit.Framework;

namespace TerribleTransit.UI.Tests
{
    /// <summary>F05 A15: colour-blind palette. Pure maths on 0xAARRGGBB values; MEASURED by these tests, not seen by a colour-blind person (MODEL: Machado 2009 simulation).</summary>
    public class ColorVisionPaletteTests
    {
        static readonly ColorVisionMode[] Modes = { ColorVisionMode.Deuteranopia, ColorVisionMode.Protanopia, ColorVisionMode.Tritanopia };

        [SetUp] public void Reset() { ColorVisionPalette.Mode = ColorVisionMode.Off; }
        [TearDown] public void Restore() { ColorVisionPalette.Mode = ColorVisionMode.Off; }

        [Test] public void Off_Is_The_Default_And_Changes_Nothing()
        {
            Assert.AreEqual(ColorVisionMode.Off, ColorVisionPalette.Mode);
            foreach (uint c in new uint[] { UiTokens.Danger, ColorVisionPalette.Good, UiTokens.Accent, UiTokens.Text, UiTokens.Background, 0x80123456u, 0u, 0xFFFFFFFFu })
            {
                Assert.AreEqual(c, ColorVisionPalette.Apply(c));
                Assert.AreEqual(c, ColorVisionPalette.Apply(c, ColorVisionMode.Off));
                Assert.AreEqual(c, ColorVisionPalette.Simulate(c, ColorVisionMode.Off));
            }
            Assert.IsFalse(ColorVisionPalette.WantsNonColourCues);
        }

        [Test] public void Only_The_Two_Status_Colours_Are_Remapped_And_Alpha_Is_Kept()
        {
            foreach (var m in Modes)
            {
                Assert.AreNotEqual(UiTokens.Danger, ColorVisionPalette.Apply(UiTokens.Danger, m), m + " danger");
                Assert.AreNotEqual(ColorVisionPalette.Good, ColorVisionPalette.Apply(ColorVisionPalette.Good, m), m + " good");
                Assert.AreEqual(ColorVisionPalette.DangerFor(m), ColorVisionPalette.Apply(UiTokens.Danger, m));
                Assert.AreEqual(ColorVisionPalette.GoodFor(m), ColorVisionPalette.Apply(ColorVisionPalette.Good, m));
                foreach (uint c in new uint[] { UiTokens.Accent, UiTokens.Text, UiTokens.TextMuted, UiTokens.Background, UiTokens.Surface }) Assert.AreEqual(c, ColorVisionPalette.Apply(c, m));
                uint half = (UiTokens.Danger & 0x00FFFFFFu) | 0x80000000u;
                Assert.AreEqual(0x80u, ColorVisionPalette.Apply(half, m) >> 24, "alpha kept");
            }
        }

        [Test] public void The_Mode_Property_Drives_The_Short_Overload()
        {
            ColorVisionPalette.Mode = ColorVisionMode.Deuteranopia;
            Assert.AreEqual(ColorVisionPalette.DangerFor(ColorVisionMode.Deuteranopia), ColorVisionPalette.Apply(UiTokens.Danger));
            Assert.IsTrue(ColorVisionPalette.WantsNonColourCues);
        }

        [Test] public void Danger_And_Good_Stay_Far_Apart_When_Simulated_For_Every_Mode_And_Never_Worse_Than_Before()
        {
            foreach (var m in Modes)
            {
                double before = ColorVisionPalette.Distance(ColorVisionPalette.Simulate(UiTokens.Danger, m), ColorVisionPalette.Simulate(ColorVisionPalette.Good, m));
                double after = ColorVisionPalette.Distance(ColorVisionPalette.Simulate(ColorVisionPalette.DangerFor(m), m), ColorVisionPalette.Simulate(ColorVisionPalette.GoodFor(m), m));
                Assert.GreaterOrEqual(after, 150.0, m + ": the pair must stay clearly apart as that person sees it");
                Assert.GreaterOrEqual(after, before, m + ": the remap must not make the pair harder to tell apart (before " + before + ")");
            }
        }

        [Test] public void Remapped_Colours_Are_Not_Dark_Enough_To_Lose_Text_Contrast_On_The_Dark_Background()
        {
            foreach (var m in Modes)
                foreach (uint c in new[] { ColorVisionPalette.DangerFor(m), ColorVisionPalette.GoodFor(m) })
                    Assert.GreaterOrEqual(Contrast(c, UiTokens.Background), 4.0, m + " " + c.ToString("X8"));
        }

        [Test] public void Simulation_Keeps_Greys_And_Stays_In_Range()
        {
            foreach (var m in Modes)
            {
                foreach (int g in new[] { 0, 64, 128, 200, 255 })
                {
                    uint grey = 0xFF000000u | (uint)(g << 16) | (uint)(g << 8) | (uint)g, s = ColorVisionPalette.Simulate(grey, m);
                    Assert.LessOrEqual(ColorVisionPalette.Distance(grey, s), 3.0, m + " grey " + g);
                    Assert.AreEqual(0xFFu, s >> 24);
                }
                foreach (uint c in new uint[] { 0xFFFF0000u, 0xFF00FF00u, 0xFF0000FFu, 0xFFFFFF00u, 0xFFFF00FFu, 0xFF00FFFFu }) Assert.AreEqual(0xFFu, ColorVisionPalette.Simulate(c, m) >> 24);
            }
        }

        [Test] public void Simulation_Confuses_Red_And_Green_For_Red_Green_Modes_Only()
        {
            uint red = 0xFFC83228, green = 0xFF5A9B2D;      // a red and a green of similar lightness
            double normal = ColorVisionPalette.Distance(red, green);
            Assert.Less(ColorVisionPalette.Distance(ColorVisionPalette.Simulate(red, ColorVisionMode.Deuteranopia), ColorVisionPalette.Simulate(green, ColorVisionMode.Deuteranopia)), normal * 0.6);
            Assert.Less(ColorVisionPalette.Distance(ColorVisionPalette.Simulate(red, ColorVisionMode.Protanopia), ColorVisionPalette.Simulate(green, ColorVisionMode.Protanopia)), normal * 0.8);
        }

        [Test] public void Urgent_Mark_Is_A_Non_Colour_Cue()
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(ColorVisionPalette.UrgentMark));
            StringAssert.StartsWith("!", ColorVisionPalette.UrgentMark);
        }

        static double Lum(uint c)
        {
            double Lin(int v) { double x = v / 255.0; return x <= 0.04045 ? x / 12.92 : System.Math.Pow((x + 0.055) / 1.055, 2.4); }
            return 0.2126 * Lin((int)((c >> 16) & 255)) + 0.7152 * Lin((int)((c >> 8) & 255)) + 0.0722 * Lin((int)(c & 255));
        }
        static double Contrast(uint a, uint b) { double x = Lum(a), y = Lum(b); return (System.Math.Max(x, y) + 0.05) / (System.Math.Min(x, y) + 0.05); }
    }
}
