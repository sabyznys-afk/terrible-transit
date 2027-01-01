using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace TerribleTransit.Sim.Tests
{
    /// <summary>The pane places the game uses are the ones the bus models were built with.</summary>
    public class GlazingDataTests
    {
        static string Repo()
        {
            var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "ASSET_PIPELINE_RECIPES"))) dir = dir.Parent;
            Assert.IsNotNull(dir, "repository root");
            return dir.FullName;
        }

        static float[] Numbers(string text) =>
            Regex.Matches(text, @"-?\d+(\.\d+)?").Select(m => float.Parse(m.Value, CultureInfo.InvariantCulture)).ToArray();

        [TestCase("CITY", "CitY")] [TestCase("MINIBUS", "Minibus")] [TestCase("REGIONAL", "RegionalCoach")]
        [TestCase("HIGHWAY", "HighwayCoach")] [TestCase("PARTY", "PartyBus")]
        public void Side_Windows_Match_The_Recipe(string recipe, string art)
        {
            var text = File.ReadAllText(Path.Combine(Repo(), "ASSET_PIPELINE_RECIPES", "city_bus_14m5", "layout.py"));
            string block = text.Substring(text.IndexOf("\n" + recipe + " = dict(", StringComparison.Ordinal) + 1);
            block = block.Substring(0, block.IndexOf("\n)", StringComparison.Ordinal));
            var g = BusGlazing.For(art);
            foreach (var (side, spans) in new[] { ("right", g.Right), ("left", g.Left) })
            {
                // the dict form names the side; the coaches pass the lists in order, right first
                var named = Regex.Match(block, "\"" + side + "\": \\[([^\\]]*)\\]");
                string list = named.Success ? named.Groups[1].Value
                    : Regex.Matches(block.Substring(block.IndexOf("coach_windows(", StringComparison.Ordinal)), @"\[([^\]]*)\]")[side == "right" ? 0 : 1].Groups[1].Value;
                CollectionAssert.AreEqual(Numbers(list), spans.SelectMany(s => new[] { s.Z0, s.Z1 }).ToArray(), recipe + " " + side);
            }
        }

        [TestCase("city_bus_layout", "CitY")] [TestCase("minibus_layout", "Minibus")] [TestCase("regional_coach_layout", "RegionalCoach")]
        [TestCase("highway_coach_layout", "HighwayCoach")] [TestCase("party_bus_layout", "PartyBus")]
        public void Doors_Match_The_Layout(string layout, string art)
        {
            var text = File.ReadAllText(Path.Combine(Repo(), "Game", "Assets", "Layout", layout + ".json"));
            var g = BusGlazing.For(art);
            float Value(string from, string key) => Numbers(Regex.Match(from, "\"" + key + "\"\\s*:\\s*-?[\\d.]+").Value.Split(':')[1])[0];
            Assert.AreEqual(Value(text, "halfLength"), g.ContactHalfLength, 1e-3f);
            string doors = text.Substring(text.IndexOf("\"doors\"", StringComparison.Ordinal));
            doors = doors.Substring(0, doors.IndexOf(']'));
            var found = Regex.Matches(doors, @"\{[^}]*\}");
            Assert.AreEqual(2, found.Count);
            Assert.AreEqual(Value(found[0].Value, "z"), g.DoorFrontZ, 1e-3f);
            Assert.AreEqual(Value(found[0].Value, "width") / 2f, g.DoorHalfFront, 1e-3f);
            Assert.AreEqual(Value(found[1].Value, "z"), g.DoorMiddleZ, 1e-3f);
            Assert.AreEqual(Value(found[1].Value, "width") / 2f, g.DoorHalfMiddle, 1e-3f);
        }
    }
}
