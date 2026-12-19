using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using NUnit.Framework;
using TerribleTransit.TestSupport;

namespace TerribleTransit.Events.EditModeTests
{
    /// <summary>
    /// J02: the 36 events as data, pinned in Golden/event_catalog.txt. Shifts are replayed from a seed, so a changed number, order
    /// or window changes what every seed plays: it should be a deliberate edit of the golden file too.
    /// </summary>
    public sealed class EventCatalogGoldenTests
    {
        static string GoldenDir([CallerFilePath] string here = "") => Path.Combine(Path.GetDirectoryName(here), "Golden");

        static string Catalogue()
        {
            var text = new StringBuilder("number id goal onset station target hold count moodPerSec fail success jolt weight minChaos durMin durMax cost\n");
            foreach (var e in EventCatalog.All())
                text.Append(string.Format(CultureInfo.InvariantCulture, "{0} {1} {2} {3} {4} {5:0.###} {6:0.###} {7} {8:0.###} {9:0.###} {10:0.###} {11:0.###} {12} {13:0.###} {14:0.###} {15:0.###} {16:0.###}\n",
                    e.Number, e.Id, e.Goal, e.Onset, e.Station, e.Target, e.Hold, e.Count, e.MoodPerSec, e.MoodFail, e.MoodSuccess, e.FailJoltMps2,
                    e.Def.Weight, e.Def.MinChaos, e.Def.DurationMin, e.Def.DurationMax, e.Def.BudgetCost));
            return text.ToString();
        }

        [Test]
        public void The_Event_Catalogue_Matches_The_Golden_File()
        {
            var golden = new GoldenFile(GoldenDir()).Text("event_catalog.txt").Replace("\r\n", "\n").Split('\n');
            var now = Catalogue().Split('\n');
            for (int i = 0; i < golden.Length && i < now.Length; i++) Assert.AreEqual(golden[i], now[i], "event_catalog.txt line " + (i + 1));
            Assert.AreEqual(golden.Length, now.Length);
        }
    }
}
