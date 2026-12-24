using System;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using TerribleTransit.Save;

namespace TerribleTransit.Save.Tests
{
    /// <summary>E07: Steam Cloud conflict logic, engine-free. Two simulated machines share one fake cloud.</summary>
    public class SaveConflictTests
    {
        string _root;
        [SetUp] public void Up() { _root = Path.Combine(Path.GetTempPath(), "tt_conflict_" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(_root); }
        [TearDown] public void Down() { try { Directory.Delete(_root, true); } catch (IOException) { } }

        sealed class Machine
        {
            public readonly string Dir; public readonly CompanySaveStore Store; public readonly SyncCoordinator Sync;
            public Machine(string root, string name, ICloudBackend cloud)
            {
                Dir = Path.Combine(root, name); Store = new CompanySaveStore(Dir); Sync = new SyncCoordinator(Store, Dir, cloud, name);
            }
            public void Play(string cash)
            {
                var doc = new SaveDocument(SaveFormat.CurrentVersion);
                if (Store.Load(out var cur) != CompanySaveStore.LoadStatus.NoSave) foreach (var f in cur.Fields) if (f.Key != SaveStamp.FieldKey) doc.Set(f.Key, f.Value);
                doc.Set("cash", cash);
                Assert.AreEqual(CompanySaveStore.SaveStatus.Saved, Sync.SaveLocal(doc));
            }
            public string Cash() { Store.Load(out var d); return d?.Get("cash"); }
            public SaveStamp Stamp() { Store.Load(out var d); return SaveStamp.Read(d); }
        }

        // ---------- pure Resolve ----------
        static SaveStamp S(string dev, long n, string b = null) => new SaveStamp(dev, n, b);

        [Test] public void Resolve_Table()
        {
            Assert.AreEqual(SaveRelation.Same, SaveConflict.Resolve(S("a", 3), S("a", 3), null));
            Assert.AreEqual(SaveRelation.FastForwardLocal, SaveConflict.Resolve(S("a", 1), S("b", 2, "a:1"), "a:1"));
            Assert.AreEqual(SaveRelation.FastForwardRemote, SaveConflict.Resolve(S("a", 2, "a:1"), S("a", 1), "a:1"));
            Assert.AreEqual(SaveRelation.Conflict, SaveConflict.Resolve(S("a", 2, "a:1"), S("b", 2, "a:1"), "a:1"));
            // never synced: ancestry only from the base ids
            Assert.AreEqual(SaveRelation.FastForwardLocal, SaveConflict.Resolve(S("a", 1), S("b", 2, "a:1"), null));
            Assert.AreEqual(SaveRelation.FastForwardRemote, SaveConflict.Resolve(S("b", 2, "a:1"), S("a", 1), null));
            Assert.AreEqual(SaveRelation.Conflict, SaveConflict.Resolve(S("a", 1), S("b", 1), null));
            // unstamped is never provable
            Assert.AreEqual(SaveRelation.Conflict, SaveConflict.Resolve(null, S("b", 1), "b:1"));
            Assert.AreEqual(SaveRelation.Conflict, SaveConflict.Resolve(S("a", 1), null, "a:1"));
            Assert.AreEqual(SaveRelation.Conflict, SaveConflict.Resolve(null, null, null));
        }

        [Test] public void Stamp_RoundTrips_And_Bad_Text_Is_Refused_Without_Throwing()
        {
            var s = S("pc-1", 7, "pc-2:5");
            Assert.IsTrue(SaveStamp.TryParse(s.Write(), out var back));
            Assert.AreEqual("pc-1:7", back.Id); Assert.AreEqual("pc-2:5", back.BaseId);
            foreach (var bad in new[] { null, "", "1|a|0|-", "1|a|-3|-", "1|a|99999999999999999999|-", "2|a|1|-", "1||1|-", "1|a b|1|-", "1|a|1|zzz", "1|../x|1|-", "1|a|1", "1|a|1|-|x", "1|a|1|b:0" })
                Assert.IsFalse(SaveStamp.TryParse(bad, out _), bad ?? "null");
        }

        [Test] public void Stamp_Is_Backward_Compatible_With_Format_V1()
        {
            // the stamp is an ordinary optional field: format version unchanged, a stamped file still parses, old fixtures have none
            var doc = new SaveDocument(SaveFormat.CurrentVersion); doc.Set("cash", "5"); S("a", 1).WriteTo(doc);
            Assert.AreEqual(SaveFormat.ParseResult.Ok, SaveFormat.TryParse(SaveFormat.Serialize(doc), out var back));
            Assert.AreEqual(1, back.Version);
            Assert.AreEqual("5", back.Get("cash"));
            Assert.IsNull(SaveStamp.Read(new SaveDocument(1)));
        }

        // ---------- coordinator ----------
        [Test] public void Fast_Forward_Both_Ways()
        {
            var cloud = new InMemoryCloudBackend();
            var a = new Machine(_root, "pcA", cloud); var b = new Machine(_root, "pcB", cloud);
            Assert.AreEqual(SyncOutcome.InSync, a.Sync.Sync().Outcome);               // nothing anywhere
            a.Play("100");
            Assert.AreEqual(SyncOutcome.PushedLocal, a.Sync.Sync().Outcome);          // local ahead -> cloud
            Assert.AreEqual(SyncOutcome.PulledRemote, b.Sync.Sync().Outcome);         // B had nothing -> takes cloud
            Assert.AreEqual("100", b.Cash());
            b.Play("250");
            Assert.AreEqual(SyncOutcome.PushedLocal, b.Sync.Sync().Outcome);
            Assert.AreEqual(SyncOutcome.PulledRemote, a.Sync.Sync().Outcome);         // A untouched since its sync -> takes B's
            Assert.AreEqual("250", a.Cash());
            Assert.AreEqual(SyncOutcome.InSync, a.Sync.Sync().Outcome);
            Assert.AreEqual(SyncOutcome.InSync, b.Sync.Sync().Outcome);
            Assert.AreEqual(a.Stamp().Id, b.Stamp().Id);
            // several local saves before one sync still fast-forward
            a.Play("300"); a.Play("400"); a.Play("500");
            Assert.AreEqual(SyncOutcome.PushedLocal, a.Sync.Sync().Outcome);
            Assert.AreEqual(SyncOutcome.PulledRemote, b.Sync.Sync().Outcome);
            Assert.AreEqual("500", b.Cash());
        }

        [Test] public void Two_Diverging_Machines_Conflict_And_Nothing_Is_Overwritten()
        {
            var cloud = new InMemoryCloudBackend();
            var a = new Machine(_root, "pcA", cloud); var b = new Machine(_root, "pcB", cloud);
            a.Play("100"); a.Sync.Sync(); b.Sync.Sync();
            a.Play("111");                                // offline edits on both
            b.Play("222");
            Assert.AreEqual(SyncOutcome.PushedLocal, a.Sync.Sync().Outcome);   // A got to the cloud first
            var cloudBefore = cloud.Files[SyncCoordinator.CloudFileName].ToArray();
            var localBefore = File.ReadAllBytes(b.Store.PrimaryPath);
            var r = b.Sync.Sync();
            Assert.AreEqual(SyncOutcome.Conflict, r.Outcome);
            Assert.AreEqual(cloudBefore, cloud.Files[SyncCoordinator.CloudFileName]);     // cloud untouched
            Assert.AreEqual(localBefore, File.ReadAllBytes(b.Store.PrimaryPath));         // local untouched
            Assert.AreEqual("222", b.Cash());
            // asking again changes nothing
            Assert.AreEqual(SyncOutcome.Conflict, b.Sync.Sync().Outcome);
            Assert.AreEqual(1, cloud.Files.Count);
        }

        [Test] public void Conflict_KeepLocal_Backs_Up_The_Cloud_Copy_First()
        {
            var cloud = new InMemoryCloudBackend();
            var a = new Machine(_root, "pcA", cloud); var b = new Machine(_root, "pcB", cloud);
            a.Play("100"); a.Sync.Sync(); b.Sync.Sync();
            a.Play("111"); b.Play("222"); a.Sync.Sync();
            var loserBytes = cloud.Files[SyncCoordinator.CloudFileName].ToArray();
            var r = b.Sync.ResolveConflict(ConflictChoice.KeepLocal);
            Assert.AreEqual(SyncOutcome.PushedLocal, r.Outcome);
            Assert.IsNotNull(r.BackupName); StringAssert.EndsWith(".bak", r.BackupName);
            Assert.AreEqual(loserBytes, cloud.Files[r.BackupName]);
            Assert.AreEqual(SaveFormat.ParseResult.Ok, SaveFormat.TryParse(cloud.Files[SyncCoordinator.CloudFileName], out var now));
            Assert.AreEqual("222", now.Get("cash"));
            Assert.AreEqual(SyncOutcome.PulledRemote, a.Sync.Sync().Outcome);    // A then follows
            Assert.AreEqual("222", a.Cash());
        }

        [Test] public void Conflict_KeepRemote_Backs_Up_The_Local_Save_First()
        {
            var cloud = new InMemoryCloudBackend();
            var a = new Machine(_root, "pcA", cloud); var b = new Machine(_root, "pcB", cloud);
            a.Play("100"); a.Sync.Sync(); b.Sync.Sync();
            a.Play("111"); b.Play("222"); a.Sync.Sync();
            b.Store.Load(out var loserDoc);
            var loserBytes = SaveFormat.Serialize(loserDoc);
            var r = b.Sync.ResolveConflict(ConflictChoice.KeepRemote);
            Assert.AreEqual(SyncOutcome.PulledRemote, r.Outcome);
            Assert.AreEqual(loserBytes, File.ReadAllBytes(Path.Combine(b.Dir, r.BackupName)));
            Assert.AreEqual("111", b.Cash());
            Assert.AreEqual(SyncOutcome.InSync, b.Sync.Sync().Outcome);
            Assert.AreEqual(SyncOutcome.InSync, a.Sync.Sync().Outcome);
        }

        [Test] public void Failed_Backup_Means_Nothing_Is_Overwritten()
        {
            var cloud = new InMemoryCloudBackend();
            var a = new Machine(_root, "pcA", cloud); var b = new Machine(_root, "pcB", cloud);
            a.Play("100"); a.Sync.Sync(); b.Sync.Sync();
            a.Play("111"); b.Play("222"); a.Sync.Sync();
            var cloudBefore = cloud.Files[SyncCoordinator.CloudFileName].ToArray();
            cloud.FailAll = true;
            Assert.AreEqual(SyncOutcome.CloudUnavailable, b.Sync.ResolveConflict(ConflictChoice.KeepLocal).Outcome);
            cloud.FailAll = false;
            Assert.AreEqual(cloudBefore, cloud.Files[SyncCoordinator.CloudFileName]);
            Assert.AreEqual("222", b.Cash());
        }

        [Test] public void Offline_Cloud_Changes_Nothing()
        {
            var cloud = new InMemoryCloudBackend();
            var a = new Machine(_root, "pcA", cloud);
            a.Play("100");
            cloud.FailAll = true;
            Assert.AreEqual(SyncOutcome.CloudUnavailable, a.Sync.Sync().Outcome);
            Assert.AreEqual("100", a.Cash());
            Assert.AreEqual(0, cloud.Files.Count);
        }

        [Test] public void Corrupt_Remote_Is_Replaced_Only_After_A_Backup_Of_It()
        {
            var cloud = new InMemoryCloudBackend();
            var a = new Machine(_root, "pcA", cloud);
            a.Play("100");
            var junk = Encoding.UTF8.GetBytes("TTSAVE 1\ncash=5\ncrc32=00000000\n");
            cloud.Files[SyncCoordinator.CloudFileName] = junk;
            var r = a.Sync.Sync();
            Assert.AreEqual(SyncOutcome.PushedLocal, r.Outcome);
            Assert.AreEqual(junk, cloud.Files[r.BackupName]);
            Assert.AreEqual(SaveFormat.ParseResult.Ok, SaveFormat.TryParse(cloud.Files[SyncCoordinator.CloudFileName], out var d));
            Assert.AreEqual("100", d.Get("cash"));
        }

        [Test] public void Corrupt_Remote_And_No_Local_Save_Is_Reported_And_Left_Alone()
        {
            var cloud = new InMemoryCloudBackend();
            var b = new Machine(_root, "pcB", cloud);
            var junk = new byte[] { 1, 2, 3, 255, 254 };
            cloud.Files[SyncCoordinator.CloudFileName] = junk;
            Assert.AreEqual(SyncOutcome.RemoteCorrupt, b.Sync.Sync().Outcome);
            Assert.AreEqual(junk, cloud.Files[SyncCoordinator.CloudFileName]);
            Assert.AreEqual(CompanySaveStore.LoadStatus.NoSave, b.Store.Load(out _));
        }

        [Test] public void Future_Version_Remote_Is_Never_Overwritten_Or_Pulled()
        {
            var cloud = new InMemoryCloudBackend();
            var a = new Machine(_root, "pcA", cloud);
            a.Play("100");
            var future = new SaveDocument(SaveFormat.CurrentVersion + 41); future.Set("cash", "9"); future.Set("newthing", "x");
            var bytes = SaveFormat.Serialize(future);
            cloud.Files[SyncCoordinator.CloudFileName] = bytes;
            Assert.AreEqual(SyncOutcome.RemoteFutureVersion, a.Sync.Sync().Outcome);
            Assert.AreEqual(bytes, cloud.Files[SyncCoordinator.CloudFileName]);
            Assert.AreEqual("100", a.Cash());
            Assert.AreEqual(SyncOutcome.RemoteFutureVersion, a.Sync.ResolveConflict(ConflictChoice.KeepLocal).Outcome);
            Assert.AreEqual(bytes, cloud.Files[SyncCoordinator.CloudFileName]);
            Assert.AreEqual(1, cloud.Files.Count);       // not even a backup was needed
            // a fresh machine does not pull it either
            var b = new Machine(_root, "pcB", cloud);
            Assert.AreEqual(SyncOutcome.RemoteFutureVersion, b.Sync.Sync().Outcome);
            Assert.AreEqual(CompanySaveStore.LoadStatus.NoSave, b.Store.Load(out _));
        }

        [Test] public void Future_Version_With_Unreadable_Lines_Is_Still_Recognised_As_Future()
        {
            var cloud = new InMemoryCloudBackend();
            var a = new Machine(_root, "pcA", cloud); a.Play("1");
            // intact checksum, a line this build cannot read, header says v50
            var body = "TTSAVE 50\nUPPER=1\n";
            var crc = Crc32.Compute(Encoding.UTF8.GetBytes(body), 0, body.Length);
            var bytes = Encoding.UTF8.GetBytes(body + "crc32=" + crc.ToString("X8") + "\n");
            cloud.Files[SyncCoordinator.CloudFileName] = bytes;
            Assert.AreEqual(SyncOutcome.RemoteFutureVersion, a.Sync.Sync().Outcome);
            Assert.AreEqual(bytes, cloud.Files[SyncCoordinator.CloudFileName]);
        }

        [Test] public void Future_Version_Local_Is_Never_Pushed()
        {
            var cloud = new InMemoryCloudBackend();
            var a = new Machine(_root, "pcA", cloud);
            var future = new SaveDocument(SaveFormat.CurrentVersion + 1); future.Set("cash", "9");
            Directory.CreateDirectory(a.Dir);
            File.WriteAllBytes(a.Store.PrimaryPath, SaveFormat.Serialize(future));
            Assert.AreEqual(SyncOutcome.LocalFutureVersion, a.Sync.Sync().Outcome);
            Assert.AreEqual(0, cloud.Files.Count);
        }

        [Test] public void Unstamped_Legacy_Saves_That_Differ_Are_A_Conflict_And_Equal_Ones_Are_In_Sync()
        {
            var cloud = new InMemoryCloudBackend();
            var a = new Machine(_root, "pcA", cloud); var b = new Machine(_root, "pcB", cloud);
            var d1 = new SaveDocument(1); d1.Set("cash", "1");
            Assert.AreEqual(CompanySaveStore.SaveStatus.Saved, a.Store.Save(d1));
            Assert.AreEqual(SyncOutcome.PushedLocal, a.Sync.Sync().Outcome);        // cloud empty: upload
            Assert.AreEqual(SyncOutcome.PulledRemote, b.Sync.Sync().Outcome);
            Assert.AreEqual(SyncOutcome.InSync, b.Sync.Sync().Outcome);
            var d2 = new SaveDocument(1); d2.Set("cash", "2");
            Assert.AreEqual(CompanySaveStore.SaveStatus.Saved, b.Store.Save(d2));   // changed without a stamp
            Assert.AreEqual(SyncOutcome.Conflict, b.Sync.Sync().Outcome);           // cannot prove it is newer
        }

        [Test] public void Save_Counter_Never_Repeats_After_Losing_A_Conflict()
        {
            var cloud = new InMemoryCloudBackend();
            var a = new Machine(_root, "pcA", cloud); var b = new Machine(_root, "pcB", cloud);
            a.Play("100"); a.Sync.Sync(); b.Sync.Sync();
            b.Play("1"); b.Play("2"); b.Play("3");              // pcB reaches counter 4
            long high = b.Stamp().Counter;
            a.Play("9"); a.Sync.Sync();
            Assert.AreEqual(SyncOutcome.Conflict, b.Sync.Sync().Outcome);
            b.Sync.ResolveConflict(ConflictChoice.KeepRemote);
            b.Play("again");
            Assert.Greater(b.Stamp().Counter, high);
        }

        [Test] public void Directory_Backend_Works_Like_Memory_And_Refuses_Bad_Names()
        {
            var cloud = new DirectoryCloudBackend(Path.Combine(_root, "cloud"));
            var a = new Machine(_root, "pcA", cloud); var b = new Machine(_root, "pcB", cloud);
            a.Play("100");
            Assert.AreEqual(SyncOutcome.PushedLocal, a.Sync.Sync().Outcome);
            Assert.AreEqual(SyncOutcome.PulledRemote, b.Sync.Sync().Outcome);
            a.Play("1"); b.Play("2");
            Assert.AreEqual(SyncOutcome.PushedLocal, a.Sync.Sync().Outcome);
            Assert.AreEqual(SyncOutcome.Conflict, b.Sync.Sync().Outcome);
            var r = b.Sync.ResolveConflict(ConflictChoice.KeepLocal);
            Assert.IsTrue(File.Exists(Path.Combine(_root, "cloud", r.BackupName)));
            foreach (var bad in new[] { "../x", "a/b", "a\\b", "..", ".hidden", "", null, "C:evil", new string('a', 200), "a..b", "a b" })
            {
                Assert.IsFalse(CloudNames.IsValid(bad), bad ?? "null");
                Assert.Throws<ArgumentException>(() => cloud.Read(bad));
                Assert.Throws<ArgumentException>(() => cloud.Write(bad, new byte[1]));
            }
            Assert.IsFalse(Directory.Exists(Path.Combine(_root, "x")));
        }

        [Test] public void Sync_State_Survives_Restart_And_Bad_State_File_Is_Only_Cautious()
        {
            var cloud = new InMemoryCloudBackend();
            var a = new Machine(_root, "pcA", cloud);
            a.Play("1"); a.Sync.Sync();
            var restarted = new SyncCoordinator(a.Store, a.Dir, cloud, "pcA");
            Assert.AreEqual(a.Stamp().Id, restarted.State.LastSyncedId);
            File.WriteAllText(Path.Combine(a.Dir, SyncCoordinator.StateFileName), "garbage\0\u00ff");
            var cautious = new SyncCoordinator(a.Store, a.Dir, cloud, "pcA");
            Assert.IsNull(cautious.State.LastSyncedId);
            Assert.AreEqual(SyncOutcome.InSync, cautious.Sync().Outcome);       // identical bytes: still no conflict
            Assert.IsFalse(SyncState.TryParse("1|a:0|1", out _));
            Assert.IsFalse(SyncState.TryParse("1|-|-5", out _));
        }
    }
}
