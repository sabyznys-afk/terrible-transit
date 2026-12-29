using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace TerribleTransit.Localization.Tests
{
    /// <summary>A player of the English game sees no raw key and no Czech (DR-0014). Reads the sources, so it needs no Unity.</summary>
    public class EnglishTableTests
    {
        const string CzechLetters = "áčďéěíňóřšťúůýžÁČĎÉĚÍŇÓŘŠŤÚŮÝŽ";

        static string Assets()
        {
            for (var dir = new DirectoryInfo(Directory.GetCurrentDirectory()); dir != null; dir = dir.Parent)
                foreach (var at in new[] { Path.Combine(dir.FullName, "Assets"), Path.Combine(dir.FullName, "Game", "Assets") })
                    if (File.Exists(Path.Combine(at, "UI", "Localization", "Tables", "en.txt"))) return at;
            Assert.Fail("the string tables are not above " + Directory.GetCurrentDirectory());
            return null;
        }

        static StringTable English()
        {
            var table = StringTable.Parse("en", File.ReadAllText(Path.Combine(Assets(), "UI", "Localization", "Tables", "en.txt")));
            Assert.IsTrue(table.IsOk, table.Detail);
            return table.Value;
        }

        [Test] public void No_English_Text_Is_Czech_Or_A_Placeholder()
        {
            var bad = English().Entries.Where(e => e.Value.IndexOfAny(CzechLetters.ToCharArray()) >= 0 || e.Value == e.Key
                || Regex.IsMatch(e.Value, @"\b(TODO|TBD|FIXME|lorem|Vozovna)\b", RegexOptions.IgnoreCase)).Select(e => e.Key + " = " + e.Value).ToList();
            CollectionAssert.IsEmpty(bad, string.Join("\n", bad));
        }

        // ids written like keys that are not looked up as text: key bindings, menu rows and HUD slots
        static readonly HashSet<string> NotKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "hud.help", "hud.ping", "level.1", "level.contracts", "menu.back", "menu.confirm", "menu.down", "menu.move", "menu.open", "menu.up", "needs.empty", "station.doors", "drive.gears", "needs.more", "needs.row", "needs.row0.main", "needs.row0.sub", "needs.row1.main", "needs.row1.sub", "needs.row2.main", "needs.row2.sub", "needs.title", "station.action", "station.genre", "station.go", "station.go1", "station.go2", "station.go3", "station.go4", "station.go5", "station.go6", "station.go7", "station.go8", "station.next", "station.pa", "station.rest", "station.seat", "station.second", "tutorial.start"
        };

        [Test] public void Every_Key_Written_In_The_Code_Resolves()
        {
            var en = English();
            var areas = new HashSet<string>(en.Entries.Keys.Select(k => k.Substring(0, k.IndexOf('.'))));
            var literal = new Regex("\"([a-z0-9_]+(?:\\.[a-z0-9_]+)+)\"");
            var missing = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var file in Directory.GetFiles(Path.Combine(Assets(), "Scripts"), "*.cs", SearchOption.AllDirectories))
            {
                if (file.Replace('\\', '/').Contains("/Tests/")) continue;
                foreach (Match m in literal.Matches(File.ReadAllText(file)))
                {
                    string key = m.Groups[1].Value;
                    if (areas.Contains(key.Substring(0, key.IndexOf('.'))) && !en.TryGet(key, out _) && !NotKeys.Contains(key)) missing.Add(key + "  (" + Path.GetFileName(file) + ")");
                }
            }
            CollectionAssert.IsEmpty(missing, string.Join("\n", missing));
        }
    }
}
