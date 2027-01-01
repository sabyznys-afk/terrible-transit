using System;
using System.IO;
using NUnit.Framework;
using TerribleTransit.Save;
using TerribleTransit.TestSupport;

namespace TerribleTransit.Game.EditModeTests
{
    /// <summary>E06 wiring: the one-time move from PlayerPrefs to the save file never loses a company. A temp folder stands in for the player's.</summary>
    public class CompanyStorageTests
    {
        const string Old = "1|1|2|345|3,4";
        TempDirFixture _temp; string _dir;

        // the save folder itself must not exist yet: a first run has none
        [SetUp] public void SetUp() { _temp = TempDirFixture.Create("tt-company-"); _dir = _temp.Sub("Company"); }
        [TearDown] public void TearDown() => _temp.Dispose();

        CompanyStorage Make(string legacy) => new CompanyStorage(new CompanySaveStore(_dir), () => legacy);

        [Test] public void GoldenSaveFiles_LoadThroughTheGamesStorage_AndTheirFieldsSurviveABooking()
        {
            var golden = new GoldenFile(Path.Combine(UnityEngine.Application.dataPath, "Scripts", "Save", "Tests", "EditMode", "Fixtures"));
            foreach (var name in new[] { "company_v1.ttsave", "company_v1_unknown_fields.ttsave" })
            {
                Directory.CreateDirectory(_dir);
                var store = new CompanySaveStore(_dir);
                File.WriteAllBytes(store.PrimaryPath, golden.Bytes(name));
                store.Load(out var before);
                var storage = Make(Old);
                var company = storage.Load();
                Assert.AreEqual(before.Get(CompanyStorage.Field), company.Write(), name);        // the file wins over the old key
                Assert.IsFalse(storage.ReadOnly, name); Assert.IsFalse(storage.Migrated, name);
                company.Record(4, 100);
                Assert.IsTrue(storage.Save(company), name);
                store.Load(out var after);
                Assert.AreEqual(company.Write(), after.Get(CompanyStorage.Field), name);
                Assert.AreEqual(before.Get("future_counter"), after.Get("future_counter"), name);
                Directory.Delete(_dir, true);
            }
        }

        [Test] public void ABackgroundSave_DoesNotWaitForASlowDisk_AndIsThereAfterFlush()
        {
            var store = new CompanySaveStore(_dir);
            var storage = new CompanyStorage(store, () => "");
            var company = storage.Load();
            using var disk = new System.Threading.ManualResetEventSlim(false);
            store.FaultInjector = step => { if (step == SaveStep.TempWritten) disk.Wait(10000); };
            company.Record(4, 100);
            Assert.IsTrue(storage.SaveInBackground(company));          // would hang here for ten seconds if it wrote on this thread
            Assert.IsTrue(storage.Writing, "the disk has not answered yet");
            var first = company.Write();
            company.Record(5, 50);
            Assert.IsTrue(storage.SaveInBackground(company));          // a second one behind it
            disk.Set();
            storage.Flush();
            Assert.IsFalse(storage.Writing);
            new CompanySaveStore(_dir).Load(out var now);
            Assert.AreEqual(company.Write(), now.Get(CompanyStorage.Field), "the later save is the one that stays");
            Assert.AreNotEqual(first, company.Write());
        }

        [Test] public void ABackgroundSaveThatFails_SaysSo_AndTheNextOneThatWorksClearsIt()
        {
            var store = new CompanySaveStore(_dir);
            var storage = new CompanyStorage(store, () => "");
            var company = storage.Load();
            store.FaultInjector = step => { if (step == SaveStep.TempWritten) throw new IOException("the disk is full"); };
            company.Record(4, 100);
            Assert.IsTrue(storage.SaveInBackground(company));
            storage.Flush();
            Assert.IsTrue(storage.BackgroundWriteFailed);
            store.FaultInjector = null;
            Assert.IsTrue(storage.SaveInBackground(company));
            storage.Flush();
            Assert.IsFalse(storage.BackgroundWriteFailed);
        }

        [Test] public void AnOrdinarySave_WaitsForTheBackgroundOne_SoTheOlderNeverOverwritesIt()
        {
            var store = new CompanySaveStore(_dir);
            var storage = new CompanyStorage(store, () => "");
            var company = storage.Load();
            int writes = 0;
            store.FaultInjector = step => { if (step == SaveStep.TempWritten && System.Threading.Interlocked.Increment(ref writes) == 1) System.Threading.Thread.Sleep(300); };
            company.Record(4, 100);
            Assert.IsTrue(storage.SaveInBackground(company));
            company.Record(5, 50);
            Assert.IsTrue(storage.Save(company));
            Assert.IsFalse(storage.Writing);
            new CompanySaveStore(_dir).Load(out var now);
            Assert.AreEqual(company.Write(), now.Get(CompanyStorage.Field));
        }

        [Test] public void OldCompany_IsMovedToTheFile_Once()
        {
            var storage = Make(Old);
            Assert.AreEqual(Old, storage.Load().Write()); Assert.IsTrue(storage.Migrated);
            Assert.IsTrue(File.Exists(new CompanySaveStore(_dir).PrimaryPath));

            var again = Make("1|0|0|0|");       // the file now wins over whatever the old key says
            Assert.AreEqual(Old, again.Load().Write()); Assert.IsFalse(again.Migrated);
        }

        [Test] public void NothingToMove_WritesNothing_UntilAShiftIsBooked()
        {
            var storage = Make("");
            var company = storage.Load();
            Assert.AreEqual(new Company().Write(), company.Write()); Assert.IsFalse(Directory.Exists(_dir));
            company.Record(4, 100); Assert.IsTrue(storage.Save(company));
            Assert.AreEqual(company.Write(), Make("").Load().Write());
        }

        [Test] public void DamagedFile_IsKept_AndTheOldCompanyComesBack()
        {
            Directory.CreateDirectory(_dir);
            var store = new CompanySaveStore(_dir);
            File.WriteAllText(store.PrimaryPath, "garbage");
            var storage = Make(Old);
            Assert.AreEqual(Old, storage.Load().Write());
            Assert.AreEqual("garbage", File.ReadAllText(store.PrimaryPath + CompanyStorage.CorruptSuffix));
        }

        [Test] public void NewerFile_IsNeverOverwritten()
        {
            Directory.CreateDirectory(_dir);
            var store = new CompanySaveStore(_dir);
            var doc = new SaveDocument(SaveFormat.CurrentVersion + 1); doc.Set(CompanyStorage.Field, "from-the-future");
            File.WriteAllBytes(store.PrimaryPath, SaveFormat.Serialize(doc));
            var before = File.ReadAllBytes(store.PrimaryPath);
            var storage = Make(Old);
            var company = storage.Load();
            Assert.IsTrue(storage.ReadOnly); Assert.IsFalse(storage.Save(company));
            CollectionAssert.AreEqual(before, File.ReadAllBytes(store.PrimaryPath));
        }

        [Test] public void UnreadableCompanyField_IsLeftAsItIs_AndUnknownFieldsSurvive()
        {
            var store = new CompanySaveStore(_dir);
            var doc = new SaveDocument(SaveFormat.CurrentVersion); doc.Set(CompanyStorage.Field, "9|nonsense"); doc.Set("later.field", "kept");
            store.Save(doc);
            var storage = Make(Old);
            Assert.AreEqual(Old, storage.Load().Write()); Assert.IsTrue(storage.ReadOnly); Assert.IsFalse(storage.Save(new Company()));

            doc.Set(CompanyStorage.Field, Old); store.Save(doc);
            var good = Make("");
            var company = good.Load(); company.Record(3, 10); Assert.IsTrue(good.Save(company));
            store.Load(out var read);
            Assert.AreEqual("kept", read.Get("later.field")); Assert.AreEqual(company.Write(), read.Get(CompanyStorage.Field));
        }
    }
}
