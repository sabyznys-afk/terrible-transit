using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using TerribleTransit.Save;

namespace TerribleTransit.Game.EditModeTests
{
    /// <summary>E07: the company storage of the game with a cloud behind it.</summary>
    public sealed class CompanyCloudTests
    {
        string _root; InMemoryCloudBackend _cloud;

        [SetUp] public void Up() { _root = Path.Combine(Path.GetTempPath(), "tt-company-cloud-" + Guid.NewGuid().ToString("N")); _cloud = new InMemoryCloudBackend(); }
        [TearDown] public void Down() { if (Directory.Exists(_root)) Directory.Delete(_root, true); }

        CompanyStorage Machine(string name, ICloudBackend cloud)
        {
            var s = new CompanyStorage(new CompanySaveStore(Path.Combine(_root, name)), () => "");
            s.Load(); s.UseCloud(cloud);
            return s;
        }

        static bool Play(CompanyStorage s, int cash)
        {
            var c = s.Load(); c.Record(3, cash);
            return s.Save(c);
        }

        [Test] public void Saves_made_without_a_cloud_are_not_pulled_over_later()
        {
            var a = Machine("a", _cloud);
            Play(a, 10); Assert.AreEqual(SyncOutcome.PushedLocal, a.SyncCloud().Outcome);
            var b = Machine("b", _cloud); Assert.AreEqual(SyncOutcome.PulledRemote, b.SyncCloud().Outcome);
            b.Load(); Play(b, 100); b.SyncCloud();
            var offline = Machine("a", new NoCloudBackend());
            Play(offline, 7);
            var back = Machine("a", _cloud);
            Assert.AreEqual(SyncOutcome.Conflict, back.SyncCloud().Outcome);
            Assert.IsTrue(back.CloudConflict);
            Assert.AreEqual(17, back.Load().Cash, "this PC keeps what was played offline");
        }

        [Test] public void After_the_cloud_copy_was_taken_the_old_company_cannot_be_written_over_it()
        {
            var a = Machine("a", _cloud); Play(a, 10); a.SyncCloud();
            var b = Machine("b", _cloud); b.SyncCloud(); b.Load(); Play(b, 100); b.SyncCloud();
            var again = Machine("a", _cloud);
            var stale = again.Load();
            Assert.AreEqual(SyncOutcome.PulledRemote, again.SyncCloud().Outcome);
            Assert.IsFalse(again.Save(stale), "not before the new file was read");
            Assert.AreEqual(110, again.Load().Cash);
            Assert.IsTrue(again.Save(again.Load()));
        }

        [TestCase(ConflictChoice.KeepLocal, 15)]
        [TestCase(ConflictChoice.KeepRemote, 30)]
        public void The_players_choice_settles_it(ConflictChoice choice, int cash)
        {
            var a = Machine("a", _cloud); Play(a, 10); a.SyncCloud();
            var b = Machine("b", _cloud); b.SyncCloud(); b.Load(); Play(b, 20); b.SyncCloud();
            Play(a, 5);
            Assert.AreEqual(SyncOutcome.Conflict, a.SyncCloud().Outcome);
            Assert.IsTrue(a.PeekCloud(out var here, out var there));
            Assert.AreEqual(15, CloudSide.Of(here).CompanyCash);
            Assert.AreEqual(30, CloudSide.Of(there).CompanyCash);
            a.ResolveCloud(choice);
            Assert.IsFalse(a.CloudConflict);
            Assert.AreEqual(cash, a.Load().Cash);
        }

        [Test] public void A_side_is_described_from_its_save_fields()
        {
            var doc = new SaveDocument(SaveFormat.CurrentVersion);
            var empty = CloudSide.Of(doc);
            Assert.AreEqual(0, empty.Days); Assert.AreEqual(0, empty.Cash); Assert.AreEqual(1, empty.Rank);
            var progress = new TerribleTransit.Levels.LevelProgress();
            doc.Set("levels", progress.Write());
            var company = new Company(); company.Record(4, 25); doc.Set(CompanyStorage.Field, company.Write());
            var side = CloudSide.Of(doc);
            Assert.AreEqual(25, side.CompanyCash); Assert.AreEqual(1, side.Shifts);
            Assert.DoesNotThrow(() => CloudSide.Of(null));
        }
    }
}
