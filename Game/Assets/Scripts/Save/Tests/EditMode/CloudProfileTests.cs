using System;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace TerribleTransit.Save.Tests
{
    /// <summary>E07: two machines and one cloud. Nothing is ever overwritten without proof it is older, or without the player's choice.</summary>
    public sealed class CloudProfileTests
    {
        string _root; InMemoryCloudBackend _cloud;

        [SetUp] public void Up() { _root = Path.Combine(Path.GetTempPath(), "tt-cloud-" + Guid.NewGuid().ToString("N")); _cloud = new InMemoryCloudBackend(); }
        [TearDown] public void Down() { if (Directory.Exists(_root)) Directory.Delete(_root, true); }

        sealed class Machine
        {
            public readonly CompanySaveStore Store; public readonly SyncCoordinator Sync; readonly string _dir; readonly ICloudBackend _cloud; readonly string _name;
            public Machine(string root, string name, ICloudBackend cloud)
            {
                _name = name; _dir = Path.Combine(root, name); _cloud = cloud;
                Store = new CompanySaveStore(_dir); Sync = new SyncCoordinator(Store, _dir, cloud, name);
            }
            public Machine Restarted() => new Machine(Path.GetDirectoryName(_dir), _name, _cloud);
            public void Play(string value) { var d = new SaveDocument(SaveFormat.CurrentVersion); d.Set("company", value); Assert.AreEqual(CompanySaveStore.SaveStatus.Saved, Sync.SaveLocal(d)); }
            public string Value { get { Store.Load(out var d); return d?.Get("company"); } }
        }

        Machine M(string name) => new Machine(_root, name, _cloud);

        string CloudValue { get { SaveFormat.TryParse(_cloud.Files[SyncCoordinator.CloudFileName], out var d); return d.Get("company"); } }

        /// <summary>Both machines hold "base", then both change it; B's change reaches the cloud first.</summary>
        void Diverge(out Machine a, out Machine b)
        {
            a = M("a"); b = M("b");
            a.Play("base"); Assert.AreEqual(SyncOutcome.PushedLocal, a.Sync.Sync().Outcome);
            Assert.AreEqual(SyncOutcome.PulledRemote, b.Sync.Sync().Outcome);
            Assert.AreEqual("base", b.Value);
            a.Play("from a");
            b.Play("from b"); Assert.AreEqual(SyncOutcome.PushedLocal, b.Sync.Sync().Outcome);
        }

        [Test] public void Progress_moves_between_machines_in_both_directions()
        {
            var a = M("a"); var b = M("b");
            a.Play("1"); a.Sync.Sync(); b.Sync.Sync();
            b.Play("2"); Assert.AreEqual(SyncOutcome.PushedLocal, b.Sync.Sync().Outcome);
            Assert.AreEqual(SyncOutcome.PulledRemote, a.Restarted().Sync.Sync().Outcome);
            Assert.AreEqual("2", a.Value);
        }

        [Test] public void A_conflict_writes_nothing_on_either_side()
        {
            Diverge(out var a, out _);
            var before = File.ReadAllBytes(a.Store.PrimaryPath); int writes = _cloud.Writes;
            var r = a.Sync.Sync();
            Assert.AreEqual(SyncOutcome.Conflict, r.Outcome);
            Assert.AreEqual(writes, _cloud.Writes);
            CollectionAssert.AreEqual(before, File.ReadAllBytes(a.Store.PrimaryPath));
            Assert.AreEqual("from b", CloudValue);
            Assert.IsTrue(a.Sync.Peek(out var local, out var remote));
            Assert.AreEqual("from a", local.Get("company")); Assert.AreEqual("from b", remote.Get("company"));
        }

        [Test] public void The_conflict_is_still_there_after_a_restart_and_more_play()
        {
            Diverge(out var a, out _);
            a = a.Restarted(); a.Play("from a, later");
            Assert.AreEqual(SyncOutcome.Conflict, a.Sync.Sync().Outcome);
            Assert.AreEqual("from b", CloudValue);
        }

        [Test] public void Keeping_this_machine_keeps_a_copy_of_the_cloud_one()
        {
            Diverge(out var a, out var b);
            var r = a.Sync.ResolveConflict(ConflictChoice.KeepLocal);
            Assert.AreEqual(SyncOutcome.PushedLocal, r.Outcome);
            Assert.AreEqual("from a", CloudValue); Assert.AreEqual("from a", a.Value);
            SaveFormat.TryParse(_cloud.Files[r.BackupName], out var kept);
            Assert.AreEqual("from b", kept.Get("company"));
            Assert.AreEqual(SyncOutcome.InSync, a.Sync.Sync().Outcome);
            Assert.AreEqual(SyncOutcome.PulledRemote, b.Sync.Sync().Outcome);
        }

        [Test] public void Keeping_the_cloud_keeps_a_copy_of_this_machine()
        {
            Diverge(out var a, out _);
            var r = a.Sync.ResolveConflict(ConflictChoice.KeepRemote);
            Assert.AreEqual(SyncOutcome.PulledRemote, r.Outcome);
            Assert.AreEqual("from b", a.Value);
            SaveFormat.TryParse(File.ReadAllBytes(Path.Combine(_root, "a", r.BackupName)), out var kept);
            Assert.AreEqual("from a", kept.Get("company"));
        }

        [Test] public void A_damaged_primary_never_pushes_an_older_backup_over_the_cloud()
        {
            var a = M("a");
            a.Play("old"); a.Play("new"); Assert.AreEqual(SyncOutcome.PushedLocal, a.Sync.Sync().Outcome);
            File.WriteAllText(a.Store.PrimaryPath, "broken");
            a = a.Restarted();
            Assert.AreEqual("old", a.Value, "the backup is what loads");
            Assert.AreEqual(SyncOutcome.Conflict, a.Sync.Sync().Outcome);
            Assert.AreEqual("new", CloudValue);
        }

        [Test] public void An_unreachable_cloud_changes_nothing()
        {
            var a = M("a"); a.Play("x"); _cloud.FailAll = true;
            Assert.AreEqual(SyncOutcome.CloudUnavailable, a.Sync.Sync().Outcome);
            Assert.AreEqual(SyncOutcome.CloudUnavailable, a.Sync.ResolveConflict(ConflictChoice.KeepRemote).Outcome);
            Assert.AreEqual("x", a.Value);
            var none = new SyncCoordinator(a.Store, Path.Combine(_root, "a"), new NoCloudBackend(), "a");
            Assert.AreEqual(SyncOutcome.CloudUnavailable, none.Sync().Outcome);
        }

        [Test] public void A_folder_works_as_the_cloud_of_two_machines()
        {
            var folder = new DirectoryCloudBackend(Path.Combine(_root, "shared"));
            var a = new Machine(_root, "a", folder); var b = new Machine(_root, "b", folder);
            a.Play("a's"); b.Play("b's");
            Assert.AreEqual(SyncOutcome.PushedLocal, a.Sync.Sync().Outcome);
            Assert.AreEqual(SyncOutcome.Conflict, b.Sync.Sync().Outcome, "two companies started apart are not ordered");
        }

        [Test] public void The_device_id_is_made_once_and_kept()
        {
            string first = DeviceIdentity.LoadOrCreate(_root);
            Assert.IsTrue(SaveStamp.IsValidDeviceId(first));
            Assert.AreEqual(first, DeviceIdentity.LoadOrCreate(_root));
            Assert.AreNotEqual(first, DeviceIdentity.LoadOrCreate(Path.Combine(_root, "other")));
            File.WriteAllText(Path.Combine(_root, DeviceIdentity.FileName), "not valid !!");
            Assert.IsTrue(SaveStamp.IsValidDeviceId(DeviceIdentity.LoadOrCreate(_root)));
        }
    }
}
