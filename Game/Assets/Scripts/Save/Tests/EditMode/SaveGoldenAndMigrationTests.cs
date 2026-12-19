using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using TerribleTransit.TestSupport;

namespace TerribleTransit.Save.Tests
{
    /// <summary>
    /// J02 / J09: committed golden save files (Fixtures/*.ttsave, written once for format v1) must keep loading, must
    /// re-serialize byte for byte, unknown fields survive a load/save, older versions go through the migration entry
    /// point, and a future-version file is never overwritten. Only format v1 exists so far, so the older-version path is
    /// exercised with a test-only migration chain, not with a real released v0 file.
    /// </summary>
    public class SaveGoldenAndMigrationTests
    {
        static string FixtureDir => Path.Combine(UnityEngine.Application.dataPath, "Scripts", "Save", "Tests", "EditMode", "Fixtures");

        static byte[] Fixture(string name) { return new GoldenFile(FixtureDir).Bytes(name); }

        TempDirFixture _temp;
        string _dir => _temp.Path;
        [SetUp] public void SetUp() { _temp = TempDirFixture.Create("tt_save_golden_"); }
        [TearDown] public void TearDown() { _temp.Dispose(); }

        [Test] public void Golden_V1_Loads_With_Expected_Fields()
        {
            Assert.AreEqual(SaveFormat.ParseResult.Ok, SaveFormat.TryParse(Fixture("company_v1.ttsave"), out var d));
            Assert.AreEqual(1, d.Version);
            Assert.AreEqual("1|1|3|450|2,3,4", d.Get("company"));
        }

        [Test] public void Golden_V1_Reserializes_Byte_For_Byte()
        {
            foreach (var name in new[] { "company_v1.ttsave", "company_v1_unknown_fields.ttsave" })
            {
                var bytes = Fixture(name);
                Assert.AreEqual(SaveFormat.ParseResult.Ok, SaveFormat.TryParse(bytes, out var d), name);
                AssertEx.BytesEqual(bytes, SaveFormat.Serialize(d), name);
            }
        }

        [Test] public void Every_Released_Version_Has_A_Golden_Fixture_That_Loads_Through_The_Store()
        {
            for (int v = 1; v <= SaveFormat.CurrentVersion; v++)
            {
                var name = "company_v" + v + ".ttsave";
                var s = new CompanySaveStore(Path.Combine(_dir, "v" + v));
                Directory.CreateDirectory(Path.Combine(_dir, "v" + v));
                File.WriteAllBytes(s.PrimaryPath, Fixture(name));
                Assert.AreEqual(CompanySaveStore.LoadStatus.Loaded, s.Load(out var d), name);
                Assert.AreEqual(SaveFormat.CurrentVersion, d.Version, name);
            }
        }

        // J09: one row per golden file: how a current build must take it. A new format version adds rows, never edits them.
        static readonly object[] GoldenTable =
        {
            new object[] { "company_v1.ttsave", CompanySaveStore.LoadStatus.Loaded, 1 },
            new object[] { "company_v1_unknown_fields.ttsave", CompanySaveStore.LoadStatus.Loaded, 3 },
            new object[] { "company_v1_all_fields.ttsave", CompanySaveStore.LoadStatus.Loaded, 10 },
            new object[] { "company_v99_future.ttsave", CompanySaveStore.LoadStatus.FutureVersion, 1 },
        };

        [TestCaseSource(nameof(GoldenTable))]
        public void Golden_Table(string name, CompanySaveStore.LoadStatus status, int fields)
        {
            var s = new CompanySaveStore(_dir);
            var bytes = Fixture(name);
            File.WriteAllBytes(s.PrimaryPath, bytes);
            Assert.AreEqual(status, s.Load(out var d), name);
            Assert.AreEqual(fields, d.Fields.Count, name);
            CollectionAssert.AreEqual(bytes, File.ReadAllBytes(s.PrimaryPath), name + ": loading must not write");
            var saved = s.Save(d.Version == SaveFormat.CurrentVersion ? d : new SaveDocument(SaveFormat.CurrentVersion));
            if (status == CompanySaveStore.LoadStatus.FutureVersion) Assert.AreEqual(CompanySaveStore.SaveStatus.RefusedFutureVersion, saved, name);
            else Assert.AreEqual(CompanySaveStore.SaveStatus.Saved, saved, name);
            AssertEx.BytesEqual(bytes, File.ReadAllBytes(s.PrimaryPath), name);
        }

        [Test] public void Every_Golden_File_Is_In_The_Table()
        {
            var listed = new List<string>();
            foreach (object[] row in GoldenTable) listed.Add((string)row[0]);
            var files = new List<string>();
            foreach (var path in Directory.GetFiles(FixtureDir, "*.ttsave")) files.Add(Path.GetFileName(path));
            CollectionAssert.AreEquivalent(listed, files);
        }

        [Test] public void Newer_File_With_Lines_This_Build_Cannot_Read_Is_Not_Overwritten()
        {
            var body = System.Text.Encoding.UTF8.GetBytes("TTSAVE 2\nDepot-Skin=red\n");
            var text = "TTSAVE 2\nDepot-Skin=red\ncrc32=" + Crc32.Compute(body, 0, body.Length).ToString("X8") + "\n";
            var bytes = System.Text.Encoding.UTF8.GetBytes(text);
            var s = new CompanySaveStore(_dir);
            File.WriteAllBytes(s.PrimaryPath, bytes);
            Assert.AreEqual(CompanySaveStore.LoadStatus.FutureVersion, s.Load(out var d));
            Assert.AreEqual(2, d.Version);
            var mine = new SaveDocument(SaveFormat.CurrentVersion); mine.Set("company", "x");
            Assert.AreEqual(CompanySaveStore.SaveStatus.RefusedFutureVersion, s.Save(mine));
            CollectionAssert.AreEqual(bytes, File.ReadAllBytes(s.PrimaryPath));
        }

        [Test] public void Unknown_Fields_Are_Kept_Through_Load_And_Save()
        {
            var s = new CompanySaveStore(_dir);
            File.WriteAllBytes(s.PrimaryPath, Fixture("company_v1_unknown_fields.ttsave"));
            Assert.AreEqual(CompanySaveStore.LoadStatus.Loaded, s.Load(out var d));
            d.Set("company", "1|2|1|100|3");
            Assert.AreEqual(CompanySaveStore.SaveStatus.Saved, s.Save(d));
            s.Load(out var again);
            Assert.AreEqual("toybox_red", again.Get("future.depot_skin"));
            Assert.AreEqual("7", again.Get("future_counter"));
            Assert.AreEqual("1|2|1|100|3", again.Get("company"));
        }

        [Test] public void Future_Version_Golden_Is_Reported_And_Never_Overwritten()
        {
            var s = new CompanySaveStore(_dir);
            var bytes = Fixture("company_v99_future.ttsave");
            File.WriteAllBytes(s.PrimaryPath, bytes);
            Assert.AreEqual(CompanySaveStore.LoadStatus.FutureVersion, s.Load(out var d));
            Assert.AreEqual(99, d.Version);
            var mine = new SaveDocument(SaveFormat.CurrentVersion); mine.Set("company", "x");
            Assert.AreEqual(CompanySaveStore.SaveStatus.RefusedFutureVersion, s.Save(mine));
            CollectionAssert.AreEqual(bytes, File.ReadAllBytes(s.PrimaryPath));
        }

        [Test] public void Default_Migration_Chain_Leaves_V1_Untouched()
        {
            Assert.AreEqual(1, SaveFormat.CurrentVersion, "a new format version needs a migration step and a new golden fixture");
            var d = new SaveDocument(1); d.Set("company", "a");
            Assert.AreEqual(SaveMigrations.Outcome.AlreadyCurrent, SaveMigrations.Migrate(d));
            Assert.AreEqual("a", d.Get("company"));
        }

        [Test] public void Older_Version_Migrates_Step_By_Step_Keeping_Unknown_Fields()
        {
            // Test-only chain v0 -> v1 -> v2: proves the entry point, not a real released older format.
            var steps = new Dictionary<int, Action<SaveDocument>>
            {
                { 0, doc => { doc.Set("company", "migrated:" + doc.Get("old_company")); doc.Remove("old_company"); } },
                { 1, doc => doc.Set("added_in_v2", "yes") },
            };
            var d = new SaveDocument(0); d.Set("old_company", "c"); d.Set("mystery", "keep");
            Assert.AreEqual(SaveMigrations.Outcome.Migrated, SaveMigrations.Migrate(d, 2, steps));
            Assert.AreEqual(2, d.Version);
            Assert.AreEqual("migrated:c", d.Get("company"));
            Assert.AreEqual("yes", d.Get("added_in_v2"));
            Assert.IsNull(d.Get("old_company"));
            Assert.AreEqual("keep", d.Get("mystery"));
        }

        [Test] public void Store_Runs_Migration_On_Load_Of_An_Older_File()
        {
            var s = new CompanySaveStore(_dir)
            {
                Migrations = new Dictionary<int, Action<SaveDocument>> { { 0, doc => doc.Set("company", "from-v0") } }
            };
            var old = new SaveDocument(0); old.Set("legacy", "1");
            File.WriteAllBytes(s.PrimaryPath, SaveFormat.Serialize(old));
            Assert.AreEqual(CompanySaveStore.LoadStatus.Loaded, s.Load(out var d));
            Assert.AreEqual(SaveFormat.CurrentVersion, d.Version);
            Assert.AreEqual("from-v0", d.Get("company"));
            Assert.AreEqual("1", d.Get("legacy"));
        }

        [Test] public void Missing_Migration_Step_Is_Reported_Not_Guessed()
        {
            var d = new SaveDocument(0);
            Assert.AreEqual(SaveMigrations.Outcome.NoPath, SaveMigrations.Migrate(d));
            var s = new CompanySaveStore(_dir);
            File.WriteAllBytes(s.PrimaryPath, SaveFormat.Serialize(new SaveDocument(0)));
            Assert.AreEqual(CompanySaveStore.LoadStatus.MigrationFailed, s.Load(out _));
        }

        [Test] public void Parser_Rejects_Tampering_And_Invalid_Keys()
        {
            var ok = new SaveDocument(1); ok.Set("a", "1");
            var text = System.Text.Encoding.UTF8.GetString(SaveFormat.Serialize(ok));
            Assert.AreEqual(SaveFormat.ParseResult.BadChecksum, SaveFormat.TryParse(System.Text.Encoding.UTF8.GetBytes(text.Replace("a=1", "a=2")), out _));
            Assert.Throws<ArgumentException>(() => ok.Set("Bad Key", "x"));
            Assert.Throws<ArgumentException>(() => ok.Set("crc32", "x"));
            Assert.Throws<ArgumentException>(() => ok.Set("a", "two\nlines"));
        }
    }
}
