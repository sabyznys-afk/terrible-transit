using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Achievements;
using TerribleTransit.Cosmetics;
using TerribleTransit.Economy;
using TerribleTransit.Game;
using TerribleTransit.Levels;
using TerribleTransit.Meta;
using TerribleTransit.Save;
using TerribleTransit.Tutorial;

namespace TerribleTransit.Save.Tests
{
    /// <summary>
    /// J09: every field of the golden company save is read by the parser the game uses for it, and written back unchanged.
    /// Not in Unity: the parsers live in assemblies the Save tests do not reference there.
    /// </summary>
    public class CompanyFieldsTests
    {
        const char Break = '\u001f';   // DemoGame.SavedBreak: multi-line texts are stored on one line

        static SaveDocument Golden()
        {
            string assets = typeof(CompanyFieldsTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().First(a => a.Key == "GameAssetsPath").Value;
            var bytes = File.ReadAllBytes(Path.Combine(assets, "Scripts", "Save", "Tests", "EditMode", "Fixtures", "company_v1_all_fields.ttsave"));
            Assert.AreEqual(SaveFormat.ParseResult.Ok, SaveFormat.TryParse(bytes, out var doc));
            return doc;
        }

        [Test] public void Company_Economy_And_Garage()
        {
            var d = Golden();
            Assert.IsTrue(Company.TryParse(d.Get("company"), out var company));
            Assert.AreEqual(d.Get("company"), company.Write());
            Assert.IsTrue(CompanyEconomy.TryParse(d.Get("economy").Replace(Break, '\n'), out var economy));
            Assert.AreEqual(d.Get("economy"), economy.Write().Replace('\n', Break));
            Assert.IsTrue(Garage.TryParse(d.Get("garage").Replace(Break, '\n'), out var garage));
            Assert.AreEqual(d.Get("garage"), garage.Write().Replace('\n', Break));
        }

        [Test] public void Level_Campaign_And_Best_Results()
        {
            var d = Golden();
            Assert.IsTrue(LevelProgress.TryParse(d.Get("levels"), out var progress));
            Assert.IsTrue(progress.ReadBest(d.Get("levelbest")));
            Assert.AreEqual(5, progress.HighestPassed);
            Assert.AreEqual(322, progress.Best[1].TimeSec);
            Assert.AreEqual(5, progress.Best[1].Stars);
            Assert.AreEqual(d.Get("levels"), progress.Write());
            Assert.AreEqual(d.Get("levelbest"), progress.WriteBest());
        }

        [Test] public void Achievements_Tutorial_And_Cosmetics()
        {
            var d = Golden();
            Assert.IsTrue(AchievementProgress.TryParse(d.Get("achievements"), out var achievements));
            Assert.AreEqual(d.Get("achievements"), achievements.Write());
            var tutorial = new TutorialFlow(TutorialSteps.All);
            Assert.IsTrue(TutorialSave.Load(d, tutorial));
            Assert.AreEqual(d.Get(TutorialSave.Key), tutorial.Serialize());
            var loadout = CosmeticLoadout.Parse(CosmeticCatalog.Default, d.Get(CosmeticLoadout.SaveKey), out var status);
            Assert.AreEqual(LoadoutParseStatus.Ok, status);
            Assert.AreEqual(0, loadout.DroppedOnParse);
            Assert.AreEqual(d.Get(CosmeticLoadout.SaveKey), loadout.Write());
        }

        // the two fields the game itself reads by splitting (DemoGameAchievements, DemoGameLevels.LoadContracts)
        [Test] public void Shift_Count_And_Contract_Board()
        {
            var d = Golden();
            var stats = d.Get("achstats").Split('|');
            Assert.AreEqual("1", stats[0]);
            Assert.AreEqual(12, int.Parse(stats[1], CultureInfo.InvariantCulture));
            var board = d.Get("contracts").Split(' ');
            Assert.AreEqual(2, board.Length);
            Assert.IsTrue(ulong.TryParse(board[0], out _) && ulong.TryParse(board[1], out _));
        }
    }
}
