using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using NUnit.Framework;
using TerribleTransit.TestSupport;

namespace TerribleTransit.Levels.EditModeTests
{
    /// <summary>
    /// J02: the limits every level is judged by, pinned in Golden/level_limits.txt for the smallest, standard and largest crew.
    /// A balance change is meant to show up here: change the golden file in the same commit, on purpose.
    /// </summary>
    public sealed class LevelGoldenTests
    {
        static string GoldenDir([CallerFilePath] string here = "") => Path.Combine(Path.GetDirectoryName(here), "Golden");

        static string Limits()
        {
            var text = new StringBuilder("level crew legs waiting maxAngry maxMissed timeLimitSec breakdowns graceSec\n");
            for (int level = 1; level <= LevelTable.Count; level++)
                foreach (int crew in new[] { 2, 4, 8 })
                {
                    var r = LevelRules.For(level, crew);
                    text.Append(string.Format(CultureInfo.InvariantCulture, "{0} {1} {2} {3}-{4} {5} {6} {7:0} {8} {9:0.0}\n",
                        level, crew, r.Legs.Count, r.MinWaiting, r.MaxWaiting, r.MaxAngry, r.MaxMissedStops, r.TimeLimitSec, r.Breakdowns, r.BreakdownGraceSec));
                }
            return text.ToString();
        }

        // the same table for the buses other than the city bus (their numbers: BusLoad); regenerate with Tests/Balance.DotNet -- --limits
        static string BusLimits()
        {
            var text = new StringBuilder("bus level crew legs waiting maxAngry maxMissed timeLimitSec breakdowns graceSec\n");
            foreach (var bus in new[] { ("minibus", BusLoad.Minibus), ("regional", BusLoad.RegionalCoach), ("highway", BusLoad.HighwayCoach), ("party", BusLoad.PartyBus) })
                for (int level = 1; level <= LevelTable.Count; level++)
                    foreach (int crew in new[] { 2, 4, 8 })
                    {
                        var r = LevelRules.For(level, crew, bus.Item2);
                        text.Append(string.Format(CultureInfo.InvariantCulture, "{0} {1} {2} {3} {4}-{5} {6} {7} {8:0} {9} {10:0.0}\n",
                            bus.Item1, level, crew, r.Legs.Count, r.MinWaiting, r.MaxWaiting, r.MaxAngry, r.MaxMissedStops, r.TimeLimitSec, r.Breakdowns, r.BreakdownGraceSec));
                    }
            return text.ToString();
        }

        [Test]
        public void Bus_Limits_Match_The_Golden_Table()
        {
            var golden = new GoldenFile(GoldenDir()).Text("level_limits_buses.txt").Replace("\r\n", "\n").Split('\n');
            var now = BusLimits().Split('\n');
            for (int i = 0; i < golden.Length && i < now.Length; i++) Assert.AreEqual(golden[i], now[i], "level_limits_buses.txt line " + (i + 1));
            Assert.AreEqual(golden.Length, now.Length);
        }

        [Test]
        public void Level_Limits_Match_The_Golden_Table()
        {
            var golden = new GoldenFile(GoldenDir()).Text("level_limits.txt").Replace("\r\n", "\n").Split('\n');
            var now = Limits().Split('\n');
            for (int i = 0; i < golden.Length && i < now.Length; i++) Assert.AreEqual(golden[i], now[i], "level_limits.txt line " + (i + 1));
            Assert.AreEqual(golden.Length, now.Length);
        }
    }
}
