using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NUnit.Framework;

namespace TerribleTransit.Save.Tests
{
    /// <summary>E06: atomic write, checksum, rotating backups, fallback, mirror hook. Directory injected (temp folder).</summary>
    public class CompanySaveStoreTests
    {
        string _dir;

        [SetUp] public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "tt_save_tests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
        }

        [TearDown] public void TearDown()
        {
            try { Directory.Delete(_dir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }

        static SaveDocument Doc(string company)
        {
            var d = new SaveDocument(SaveFormat.CurrentVersion);
            d.Set("company", company);
            return d;
        }

        [Test] public void Crc32_Matches_Standard_Check_Value()
        {
            var b = Encoding.ASCII.GetBytes("123456789");
            Assert.AreEqual(0xCBF43926u, Crc32.Compute(b, 0, b.Length));
        }

        [Test] public void Save_Then_Load_RoundTrips()
        {
            var s = new CompanySaveStore(_dir);
            Assert.AreEqual(CompanySaveStore.SaveStatus.Saved, s.Save(Doc("1|0|2|300|3,4")));
            Assert.AreEqual(CompanySaveStore.LoadStatus.Loaded, s.Load(out var d));
            Assert.AreEqual("1|0|2|300|3,4", d.Get("company"));
            Assert.IsFalse(File.Exists(s.TempPath));
        }

        [Test] public void Missing_File_Is_NoSave()
        {
            var s = new CompanySaveStore(Path.Combine(_dir, "nothing_here"));
            Assert.AreEqual(CompanySaveStore.LoadStatus.NoSave, s.Load(out var d));
            Assert.IsNull(d);
        }

        [Test] public void Missing_Primary_Falls_Back_To_Newest_Backup()
        {
            var s = new CompanySaveStore(_dir);
            s.Save(Doc("a")); s.Save(Doc("b")); s.Save(Doc("c"));
            File.Delete(s.PrimaryPath);
            Assert.AreEqual(CompanySaveStore.LoadStatus.LoadedFromBackup, s.Load(out var d));
            Assert.AreEqual("b", d.Get("company"));
        }

        [Test] public void Keeps_Exactly_Three_Rotating_Backups_Newest_First()
        {
            var s = new CompanySaveStore(_dir);
            foreach (var v in new[] { "1", "2", "3", "4", "5", "6" }) s.Save(Doc(v));
            Assert.IsTrue(File.Exists(s.BackupPath(1)) && File.Exists(s.BackupPath(2)) && File.Exists(s.BackupPath(3)));
            Assert.IsFalse(File.Exists(s.BackupPath(4)));
            Assert.AreEqual("5", Read(s.BackupPath(1)).Get("company"));
            Assert.AreEqual("4", Read(s.BackupPath(2)).Get("company"));
            Assert.AreEqual("3", Read(s.BackupPath(3)).Get("company"));
        }

        [Test] public void Every_Single_Bit_Flip_In_Primary_Is_Detected_And_Falls_Back()
        {
            var s = new CompanySaveStore(_dir);
            s.Save(Doc("good-old")); s.Save(Doc("good-new"));
            var original = File.ReadAllBytes(s.PrimaryPath);
            for (int bit = 0; bit < original.Length * 8; bit++)
            {
                var bytes = (byte[])original.Clone();
                bytes[bit / 8] ^= (byte)(1 << (bit % 8));
                File.WriteAllBytes(s.PrimaryPath, bytes);
                var st = s.Load(out var d);
                // A flip may only turn a CR-free file into one with a CR the parser strips; any accepted result must be the real content.
                if (st == CompanySaveStore.LoadStatus.Loaded) Assert.AreEqual("good-new", d.Get("company"), "bit " + bit);
                else
                {
                    Assert.AreEqual(CompanySaveStore.LoadStatus.LoadedFromBackup, st, "bit " + bit);
                    Assert.AreEqual("good-old", d.Get("company"), "bit " + bit);
                }
            }
        }

        [Test] public void Corrupt_Primary_Does_Not_Push_Out_Good_Backups()
        {
            var s = new CompanySaveStore(_dir);
            s.Save(Doc("a")); s.Save(Doc("b"));
            File.WriteAllText(s.PrimaryPath, "garbage");
            s.Save(Doc("c"));
            Assert.AreEqual("a", Read(s.BackupPath(1)).Get("company"));
            Assert.AreEqual(CompanySaveStore.LoadStatus.Loaded, s.Load(out var d));
            Assert.AreEqual("c", d.Get("company"));
        }

        [Test] public void All_Files_Corrupt_Reports_AllCorrupt()
        {
            var s = new CompanySaveStore(_dir);
            s.Save(Doc("a")); s.Save(Doc("b"));
            File.WriteAllText(s.PrimaryPath, "x"); File.WriteAllText(s.BackupPath(1), "y");
            Assert.AreEqual(CompanySaveStore.LoadStatus.AllCorrupt, s.Load(out var d));
            Assert.IsNull(d);
        }

        [Test] public void Truncated_Primary_Falls_Back()
        {
            var s = new CompanySaveStore(_dir);
            s.Save(Doc("old")); s.Save(Doc("new"));
            var b = File.ReadAllBytes(s.PrimaryPath);
            for (int len = 0; len < b.Length; len++)
            {
                var cut = new byte[len]; Array.Copy(b, cut, len);
                File.WriteAllBytes(s.PrimaryPath, cut);
                Assert.AreEqual(CompanySaveStore.LoadStatus.LoadedFromBackup, s.Load(out var d), "length " + len);
                Assert.AreEqual("old", d.Get("company"));
            }
        }

        sealed class SimulatedKill : Exception { }

        [Test] public void Kill_At_Each_Step_Leaves_A_Loadable_Old_Or_New_Save()
        {
            foreach (SaveStep step in Enum.GetValues(typeof(SaveStep)))
            {
                var dir = Path.Combine(_dir, step.ToString());
                var s = new CompanySaveStore(dir);
                s.Save(Doc("before"));
                s.FaultInjector = at => { if (at == step) throw new SimulatedKill(); };
                Assert.Throws<SimulatedKill>(() => s.Save(Doc("after")));
                s.FaultInjector = null;
                var st = s.Load(out var d);
                Assert.AreEqual(CompanySaveStore.LoadStatus.Loaded, st, step.ToString());
                Assert.AreEqual(step == SaveStep.Committed ? "after" : "before", d.Get("company"), step.ToString());
                // The next save after a kill succeeds and wins.
                Assert.AreEqual(CompanySaveStore.SaveStatus.Saved, s.Save(Doc("next")));
                s.Load(out d); Assert.AreEqual("next", d.Get("company"));
            }
        }

        [Test] public void Two_Hundred_Simulated_Kills_Produce_Zero_Corrupt_Loads()
        {
            var rng = new Random(1);
            var steps = (SaveStep[])Enum.GetValues(typeof(SaveStep));
            var s = new CompanySaveStore(_dir);
            string lastCommitted = null;
            int corrupt = 0;
            for (int i = 0; i < 200; i++)
            {
                var step = steps[rng.Next(steps.Length)];
                var value = "v" + i;
                s.FaultInjector = at => { if (at == step) throw new SimulatedKill(); };
                try { s.Save(Doc(value)); } catch (SimulatedKill) { }
                if (step == SaveStep.Committed) lastCommitted = value;
                // Also leave a torn temp file behind sometimes, as a real kill would.
                if (rng.Next(3) == 0) File.WriteAllBytes(s.TempPath, new byte[] { 0x54, 0x54, 0x53 });
                s.FaultInjector = null;
                var st = s.Load(out var d);
                if (lastCommitted == null) { if (st != CompanySaveStore.LoadStatus.NoSave) corrupt++; continue; }
                if (st != CompanySaveStore.LoadStatus.Loaded || d.Get("company") != lastCommitted) corrupt++;
            }
            Assert.AreEqual(0, corrupt);
        }

        [Test] public void Future_Version_Primary_Is_Reported_And_Never_Overwritten()
        {
            var s = new CompanySaveStore(_dir);
            var future = SaveFormat.Serialize(new SaveDocument(SaveFormat.CurrentVersion + 1));
            File.WriteAllBytes(s.PrimaryPath, future);
            Assert.AreEqual(CompanySaveStore.LoadStatus.FutureVersion, s.Load(out var d));
            Assert.AreEqual(SaveFormat.CurrentVersion + 1, d.Version);
            Assert.AreEqual(CompanySaveStore.SaveStatus.RefusedFutureVersion, s.Save(Doc("x")));
            CollectionAssert.AreEqual(future, File.ReadAllBytes(s.PrimaryPath));
        }

        sealed class RecordingMirror : ISaveMirror
        {
            public readonly List<string> Names = new List<string>();
            public bool Throw;
            public void OnSaved(string fileName, byte[] bytes) { Names.Add(fileName); if (Throw) throw new InvalidOperationException(); }
        }

        [Test] public void Mirror_Hook_Is_Called_After_Commit_And_Cannot_Fail_The_Save()
        {
            var m = new RecordingMirror();
            var s = new CompanySaveStore(_dir) { Mirror = m };
            s.Save(Doc("a"));
            CollectionAssert.AreEqual(new[] { CompanySaveStore.FileName }, m.Names);
            m.Throw = true;
            Assert.AreEqual(CompanySaveStore.SaveStatus.Saved, s.Save(Doc("b")));
            s.Load(out var d); Assert.AreEqual("b", d.Get("company"));
        }

        [Test] public void Mirror_Not_Called_When_Killed_Before_Commit()
        {
            var m = new RecordingMirror();
            var s = new CompanySaveStore(_dir) { Mirror = m, FaultInjector = at => { if (at == SaveStep.BackupsRotated) throw new SimulatedKill(); } };
            Assert.Throws<SimulatedKill>(() => s.Save(Doc("a")));
            Assert.AreEqual(0, m.Names.Count);
        }

        static SaveDocument Read(string path)
        {
            Assert.AreEqual(SaveFormat.ParseResult.Ok, SaveFormat.TryParse(File.ReadAllBytes(path), out var d), path);
            return d;
        }
    }
}
