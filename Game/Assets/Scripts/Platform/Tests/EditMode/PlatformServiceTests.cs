using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Save;

namespace TerribleTransit.Platform.Tests
{
    /// <summary>A stand-in for the Steam adapter. It is NOT Steam: it only answers like the boundary says an adapter must.</summary>
    sealed class FakeSteam : ISteamBackend
    {
        public bool Running = true, Connected_ = true, RejectStores, ThrowOnEverything;
        public readonly HashSet<string> Achievements = new HashSet<string>();
        public readonly Dictionary<string, string> Presence = new Dictionary<string, string>();
        public readonly List<string> Timeline = new List<string>();
        public readonly InMemoryCloudBackend Cloud = new InMemoryCloudBackend();
        public int Stores, Callbacks;
        public string InviteDuringStart;

        void Guard() { if (ThrowOnEverything) throw new InvalidOperationException("adapter broke"); }
        public bool TryStart(out string why)
        {
            Guard(); why = Running ? "" : "Steam is not running";
            if (InviteDuringStart != null) Invite(InviteDuringStart);    // a launch from an invite: the adapter knows at once
            return Running;
        }
        public void Stop() { }
        public void RunCallbacks() { Guard(); Callbacks++; }
        public bool Connected { get { Guard(); return Running && Connected_; } }
        public ulong UserId => 42;
        public string UserName => "Tester";
        public bool CloudEnabled => true;
        public void SetRichPresence(string key, string value) { Guard(); Presence[key] = value; }
        public void ClearRichPresence() { Guard(); Presence.Clear(); }
        public bool StoreAchievement(string id) { Guard(); Stores++; if (RejectStores) return false; Achievements.Add(id); return true; }
        public bool HasAchievement(string id) { Guard(); return Achievements.Contains(id); }
        public void AddTimelineMarker(string title, double offsetSeconds) { Guard(); Timeline.Add(title); }
        public ICloudBackend CloudFiles => Cloud;
        public string CreateJoinTicket() => "steam:42";
        public event Action<string> JoinRequested;
        public void Invite(string ticket) => JoinRequested?.Invoke(ticket);
    }

    public sealed class PlatformServiceTests
    {
        string _dir;
        [SetUp] public void MakeDir() => _dir = Path.Combine(Path.GetTempPath(), "tt-platform-" + Guid.NewGuid().ToString("N"));
        [TearDown] public void DropDir() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

        static PlatformService Started(string dir = null, ISteamBackend steam = null, ICloudBackend folder = null)
        {
            var p = new PlatformService(dir, steam, folder);
            Assert.That(p.Initialize().IsOk);
            return p;
        }

        [Test] public void Calls_before_initialize_are_refused()
        {
            var p = new PlatformService(null);
            Assert.AreEqual(PlatformState.Uninitialized, p.State);
            Assert.AreEqual(ErrorCode.InvalidState, p.UnlockAchievement("a").Code);
            Assert.AreEqual(ErrorCode.InvalidState, p.IsAchievementUnlocked("a").Code);
            Assert.AreEqual(ErrorCode.InvalidState, p.SetRichPresence("status", "x").Code);
            Assert.AreEqual(ErrorCode.InvalidState, p.TimelineMarker("x", 0).Code);
            Assert.AreEqual(ErrorCode.InvalidState, p.CloudWrite("profile", new byte[] { 1 }).Code);
        }

        [Test] public void Without_an_adapter_the_game_is_offline_and_everything_still_answers()
        {
            var p = Started();
            Assert.AreEqual(PlatformState.Offline, p.State);
            Assert.AreEqual(ErrorCode.InvalidState, p.Initialize().Code);
            Assert.That(p.UnlockAchievement("a").IsOk); Assert.That(p.UnlockAchievement("a").IsOk);
            Assert.IsTrue(p.IsAchievementUnlocked("a").Value); Assert.IsFalse(p.IsAchievementUnlocked("b").Value);
            Assert.That(p.SetRichPresence("status", "In the depot").IsOk);
            Assert.That(p.TimelineMarker("shift", 0).IsOk);
            CollectionAssert.AreEqual(new[] { "shift" }, p.Timeline);
            Assert.AreEqual(ErrorCode.Unsupported, p.CreateJoinTicket().Code);
            Assert.IsFalse(p.CloudEnabled);
            p.RunCallbacks(); p.Shutdown();
            Assert.AreEqual(PlatformState.Uninitialized, p.State);
        }

        [Test] public void Bad_arguments_are_refused()
        {
            var p = Started();
            Assert.AreEqual(ErrorCode.InvalidArgument, p.UnlockAchievement("").Code);
            Assert.AreEqual(ErrorCode.InvalidArgument, p.UnlockAchievement("a b").Code);
            Assert.AreEqual(ErrorCode.InvalidArgument, p.SetRichPresence(null, "x").Code);
            Assert.AreEqual(ErrorCode.InvalidArgument, p.TimelineMarker("", 0).Code);
            Assert.AreEqual(ErrorCode.InvalidArgument, p.CloudWrite("../up", new byte[] { 1 }).Code);
            Assert.AreEqual(ErrorCode.InvalidArgument, p.CloudWrite("ok", null).Code);
        }

        [Test] public void Offline_unlocks_survive_a_restart_and_reach_steam_later()
        {
            var a = Started(_dir);
            a.UnlockAchievement("first_shift"); a.Shutdown();
            var steam = new FakeSteam();
            var b = Started(_dir, steam);
            Assert.AreEqual(PlatformState.Online, b.State);
            Assert.IsTrue(b.IsAchievementUnlocked("first_shift").Value);
            CollectionAssert.Contains(steam.Achievements, "first_shift");
            b.Shutdown(); steam.Stores = 0;
            Started(_dir, steam);
            Assert.AreEqual(0, steam.Stores, "a confirmed unlock is not pushed again");
        }

        [Test] public void A_refused_store_stays_queued()
        {
            var steam = new FakeSteam { RejectStores = true };
            var p = Started(_dir, steam);
            Assert.That(p.UnlockAchievement("a").IsOk);
            Assert.AreEqual(1, p.PendingAchievements);
            steam.RejectStores = false; p.Flush();
            Assert.AreEqual(0, p.PendingAchievements);
            CollectionAssert.Contains(steam.Achievements, "a");
        }

        [Test] public void Losing_and_regaining_steam_flushes_what_waited()
        {
            var steam = new FakeSteam();
            var p = Started(null, steam);
            steam.Connected_ = false; p.RunCallbacks();
            Assert.AreEqual(PlatformState.Offline, p.State);
            p.UnlockAchievement("a"); p.SetRichPresence("status", "Driving"); p.CloudWrite("profile", new byte[] { 7 });
            Assert.IsEmpty(steam.Achievements);
            steam.Connected_ = true; p.RunCallbacks();
            Assert.AreEqual(PlatformState.Online, p.State);
            CollectionAssert.Contains(steam.Achievements, "a");
            Assert.AreEqual("Driving", steam.Presence["status"]);
            CollectionAssert.AreEqual(new byte[] { 7 }, steam.Cloud.Files["profile"]);
        }

        [Test] public void A_broken_adapter_never_breaks_the_game()
        {
            var steam = new FakeSteam();
            var p = Started(null, steam);
            steam.ThrowOnEverything = true;
            Assert.DoesNotThrow(() => p.RunCallbacks());
            Assert.That(p.UnlockAchievement("a").IsOk);
            Assert.That(p.SetRichPresence("status", "x").IsOk);
            Assert.That(p.TimelineMarker("x", 0).IsOk);
            Assert.IsTrue(p.IsAchievementUnlocked("a").Value);
            Assert.DoesNotThrow(() => new PlatformService(null, steam).Initialize());
        }

        [Test] public void Steam_identity_and_invites_pass_through()
        {
            var steam = new FakeSteam();
            var p = Started(null, steam);
            string got = null; p.JoinRequested += t => got = t;
            steam.Invite("abc");
            Assert.AreEqual("abc", got);
            Assert.AreEqual(42UL, p.LocalUser.Value);
            Assert.AreEqual("Tester", p.LocalUserName);
            Assert.AreEqual("steam:42", p.CreateJoinTicket().Value);
        }

        // ------------------------------------------------------------ a cold-start invite arrives before anyone listens

        [Test] public void An_invite_accepted_before_anyone_listens_waits_for_the_first_listener()
        {
            var steam = new FakeSteam { InviteDuringStart = "cold" };
            var p = Started(null, steam);
            var first = new List<string>(); var second = new List<string>();
            p.JoinRequested += first.Add;
            p.JoinRequested += second.Add;
            CollectionAssert.AreEqual(new[] { "cold" }, first);
            Assert.IsEmpty(second, "an invite is handed over once");
        }

        [Test] public void Only_the_latest_unheard_invite_is_kept()
        {
            var steam = new FakeSteam();
            var p = Started(null, steam);
            steam.Invite("old"); steam.Invite("new"); steam.Invite("");
            var got = new List<string>();
            p.JoinRequested += got.Add;
            CollectionAssert.AreEqual(new[] { "new" }, got);
        }

        [Test] public void A_listener_from_before_the_start_hears_the_launch_invite_once_the_service_is_online()
        {
            var p = new PlatformService(null, new FakeSteam { InviteDuringStart = "cold" });
            var got = new List<string>(); var state = PlatformState.Uninitialized;
            p.JoinRequested += t => { got.Add(t); state = p.State; };
            p.Initialize();
            CollectionAssert.AreEqual(new[] { "cold" }, got);
            Assert.AreEqual(PlatformState.Online, state, "joining needs a started service");
        }

        [Test] public void An_unheard_invite_is_dropped_at_shutdown()
        {
            var steam = new FakeSteam();
            var p = Started(null, steam);
            steam.Invite("stale"); p.Shutdown();
            string got = null; p.JoinRequested += t => got = t;
            Assert.IsNull(got);
        }

        [Test] public void A_start_that_fails_leaves_no_invite_behind()
        {
            var p = Started(null, new FakeSteam { Running = false, InviteDuringStart = "cold" });
            string got = null; p.JoinRequested += t => got = t;
            Assert.IsNull(got);
        }

        // ------------------------------------------------------------ cloud: never a silent overwrite

        [TestCase(true)]
        [TestCase(false)]
        public void A_change_from_another_machine_is_a_conflict_not_an_overwrite(bool keepLocal)
        {
            var folder = new InMemoryCloudBackend();
            var p = Started(_dir, null, folder);
            Assert.IsTrue(p.CloudEnabled);
            CloudConflict? seen = null; p.CloudConflictDetected += c => seen = c;
            Assert.That(p.CloudWrite("profile", new byte[] { 1 }).IsOk);
            folder.Write("profile", new byte[] { 2 });
            Assert.AreEqual(ErrorCode.Conflict, p.CloudWrite("profile", new byte[] { 3 }).Code);
            Assert.IsNotNull(seen);
            CollectionAssert.AreEqual(new byte[] { 2 }, folder.Files["profile"], "nothing was written");
            Assert.That(p.ResolveConflict("profile", keepLocal ? CloudChoice.KeepLocal : CloudChoice.KeepRemote).IsOk);
            CollectionAssert.AreEqual(new byte[] { keepLocal ? (byte)3 : (byte)2 }, p.CloudRead("profile").Value);
            CollectionAssert.AreEqual(new byte[] { keepLocal ? (byte)2 : (byte)3 }, File.ReadAllBytes(p.ConflictBackupPath("profile")), "the other copy is kept");
        }

        [Test] public void A_file_never_seen_here_is_not_overwritten()
        {
            var folder = new InMemoryCloudBackend();
            folder.Write("profile", new byte[] { 9 });
            var p = Started(_dir, null, folder);
            Assert.AreEqual(ErrorCode.Conflict, p.CloudWrite("profile", new byte[] { 1 }).Code);
            CollectionAssert.AreEqual(new byte[] { 9 }, folder.Files["profile"]);
        }

        [Test] public void Writes_made_while_the_cloud_is_away_are_queued_on_disk_and_flushed()
        {
            var folder = new InMemoryCloudBackend { FailAll = true };
            var a = Started(_dir, null, folder);
            Assert.That(a.CloudWrite("profile", new byte[] { 5 }).IsOk);
            a.Shutdown();
            folder.FailAll = false;
            Started(_dir, null, folder);
            CollectionAssert.AreEqual(new byte[] { 5 }, folder.Files["profile"]);
        }

        // a queued save is uploaded at the next start: half a file there would replace the good one in the cloud
        [Test] public void A_queued_write_that_cannot_finish_leaves_the_earlier_one_whole()
        {
            var folder = new InMemoryCloudBackend { FailAll = true };
            var p = Started(_dir, null, folder);
            Assert.That(p.CloudWrite("profile", new byte[] { 5 }).IsOk);
            var queued = Directory.GetFiles(_dir, "profile", SearchOption.AllDirectories)[0];
            Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(queued), ".profile.tmp"));      // the new copy cannot be written
            Assert.AreEqual(ErrorCode.Io, p.CloudWrite("profile", new byte[] { 6 }).Code);
            CollectionAssert.AreEqual(new byte[] { 5 }, File.ReadAllBytes(queued));
        }

        [Test] public void The_raw_cloud_backend_fails_as_unreachable_when_there_is_no_cloud()
        {
            var p = Started();
            Assert.Throws<IOException>(() => p.CloudBackend.Read("profile"));
            Assert.Throws<IOException>(() => p.CloudBackend.Write("profile", new byte[] { 1 }));
        }

        [Test] public void A_damaged_state_file_is_ignored()
        {
            Directory.CreateDirectory(_dir);
            File.WriteAllText(Path.Combine(_dir, PlatformService.StateFileName), "rubbish\nach\nseen x notanumber\n");
            var p = Started(_dir);
            Assert.IsFalse(p.IsAchievementUnlocked("a").Value);
            Assert.That(p.UnlockAchievement("a").IsOk);
        }
    }
}
