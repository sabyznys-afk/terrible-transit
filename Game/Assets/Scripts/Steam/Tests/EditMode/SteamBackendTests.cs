using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Platform;

namespace TerribleTransit.Steam.Tests
{
    /// <summary>A stand-in for the native library. It is NOT Steam: it proves what the adapter asks for, not what Steam does.</summary>
    sealed class FakeNative : ISteamNative
    {
        public Exception LoadFailure;
        public bool Starts = true, Online = true, KnowsAchievements = true, Stores = true, AccountCloud = true, AppCloud = true,
            Writes = true, ShortReads;
        public readonly List<string> Calls = new List<string>();
        public readonly HashSet<string> Achieved = new HashSet<string>();
        public readonly Dictionary<string, string> Presence = new Dictionary<string, string>();
        public readonly Dictionary<string, byte[]> Files = new Dictionary<string, byte[]>();

        public bool Init(out string error)
        {
            Calls.Add("init");
            if (LoadFailure != null) throw LoadFailure;
            error = Starts ? "" : "no Steam client";
            return Starts;
        }
        public void Shutdown() => Calls.Add("shutdown");
        public void RunCallbacks() => Calls.Add("callbacks");
        public bool LoggedOn() { Calls.Add("loggedOn"); return Online; }
        public ulong SteamId() { Calls.Add("id"); return 7; }
        public string PersonaName() { Calls.Add("name"); return "Driver"; }
        public bool SetRichPresence(string key, string value) { Calls.Add("presence"); Presence[key] = value; return true; }
        public void ClearRichPresence() { Calls.Add("clearPresence"); Presence.Clear(); }
        public bool SetAchievement(string id) { Calls.Add("set " + id); if (KnowsAchievements) Achieved.Add(id); return KnowsAchievements; }
        public bool GetAchievement(string id, out bool achieved) { Calls.Add("get " + id); achieved = Achieved.Contains(id); return KnowsAchievements; }
        public bool StoreStats() { Calls.Add("store"); return Stores; }
        public bool CloudEnabledForAccount() => AccountCloud;
        public bool CloudEnabledForApp() => AppCloud;
        public bool FileExists(string name) { Calls.Add("exists"); return Files.ContainsKey(name); }
        public int FileSize(string name) => Files[name].Length;
        public int FileRead(string name, byte[] buffer)
        {
            Calls.Add("read");
            int n = ShortReads ? buffer.Length - 1 : buffer.Length;
            Array.Copy(Files[name], buffer, n);
            return n;
        }
        public bool FileWrite(string name, byte[] data) { Calls.Add("write"); if (Writes) Files[name] = (byte[])data.Clone(); return Writes; }
    }

    public sealed class SteamBackendTests
    {
        static SteamBackend Started(FakeNative native, params string[] args)
        {
            var steam = new SteamBackend(native, args);
            Assert.IsTrue(steam.TryStart(out var why), why);
            return steam;
        }

        static IEnumerable<Exception> LoadFailures()
        {
            yield return new DllNotFoundException("steam_api64");
            yield return new EntryPointNotFoundException("SteamAPI_InitFlat");
            yield return new BadImageFormatException("32 bit");
        }

        [TestCaseSource(nameof(LoadFailures))]
        public void A_library_that_cannot_be_used_is_a_reason_not_an_exception(Exception failure)
        {
            var native = new FakeNative { LoadFailure = failure };
            var steam = new SteamBackend(native);
            Assert.IsFalse(steam.TryStart(out var why));
            StringAssert.Contains("Steam library", why);
            steam.Stop();
            CollectionAssert.AreEqual(new[] { "init" }, native.Calls, "nothing to shut down");
        }

        [Test] public void Steam_saying_no_is_reported_with_its_reason()
        {
            var steam = new SteamBackend(new FakeNative { Starts = false });
            Assert.IsFalse(steam.TryStart(out var why));
            StringAssert.Contains("no Steam client", why);
        }

        [Test] public void Nothing_reaches_the_library_before_the_start_or_after_the_stop()
        {
            var native = new FakeNative();
            var steam = new SteamBackend(native);
            void UseEverything()
            {
                steam.RunCallbacks(); steam.SetRichPresence("status", "x"); steam.ClearRichPresence(); steam.AddTimelineMarker("x", 0);
                Assert.IsFalse(steam.Connected); Assert.IsFalse(steam.CloudEnabled);
                Assert.AreEqual(0UL, steam.UserId); Assert.AreEqual("", steam.UserName);
                Assert.IsFalse(steam.StoreAchievement("a")); Assert.IsFalse(steam.HasAchievement("a"));
                Assert.Throws<IOException>(() => steam.CloudFiles.Read("profile"));
                Assert.Throws<IOException>(() => steam.CloudFiles.Write("profile", new byte[] { 1 }));
            }
            UseEverything();
            CollectionAssert.IsEmpty(native.Calls);
            Assert.IsTrue(steam.TryStart(out _)); steam.Stop(); native.Calls.Clear();
            UseEverything(); steam.Stop();
            CollectionAssert.IsEmpty(native.Calls);
        }

        [Test] public void Start_and_stop_happen_once()
        {
            var native = new FakeNative();
            var steam = Started(native);
            Assert.IsTrue(steam.TryStart(out _));
            steam.Stop(); steam.Stop();
            CollectionAssert.AreEqual(new[] { "init", "shutdown" }, native.Calls);
        }

        [Test] public void Callbacks_identity_and_presence_pass_through()
        {
            var native = new FakeNative();
            var steam = Started(native);
            steam.RunCallbacks();
            CollectionAssert.Contains(native.Calls, "callbacks");
            Assert.IsTrue(steam.Connected);
            native.Online = false; Assert.IsFalse(steam.Connected);
            Assert.AreEqual(7UL, steam.UserId);
            Assert.AreEqual("Driver", steam.UserName);
            steam.SetRichPresence("status", "Driving");
            Assert.AreEqual("Driving", native.Presence["status"]);
            steam.ClearRichPresence();
            CollectionAssert.IsEmpty(native.Presence);
        }

        [Test] public void An_achievement_counts_only_when_it_is_set_and_stored()
        {
            var native = new FakeNative();
            var steam = Started(native);
            native.Calls.Clear();
            Assert.IsTrue(steam.StoreAchievement("first_shift"));
            CollectionAssert.AreEqual(new[] { "set first_shift", "store" }, native.Calls);
            Assert.IsTrue(steam.HasAchievement("first_shift"));
            Assert.IsFalse(steam.HasAchievement("shifts_10"));
            native.Stores = false;
            Assert.IsFalse(steam.StoreAchievement("shifts_10"));
            native.KnowsAchievements = false; native.Calls.Clear();
            Assert.IsFalse(steam.StoreAchievement("five_stars"));
            CollectionAssert.DoesNotContain(native.Calls, "store");
            Assert.IsFalse(steam.HasAchievement("first_shift"), "an unknown id is not held");
        }

        [TestCase(true, true, true)]
        [TestCase(false, true, false)]
        [TestCase(true, false, false)]
        public void The_cloud_needs_the_account_and_the_app_to_allow_it(bool account, bool app, bool enabled)
        {
            var steam = Started(new FakeNative { AccountCloud = account, AppCloud = app });
            Assert.AreEqual(enabled, steam.CloudEnabled);
        }

        [Test] public void Cloud_files_are_written_and_read_whole()
        {
            var native = new FakeNative();
            var cloud = Started(native).CloudFiles;
            Assert.IsNull(cloud.Read("profile"));
            cloud.Write("profile", new byte[] { 1, 2, 3 });
            CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, cloud.Read("profile"));
            native.Files["empty"] = new byte[0]; native.Calls.Clear();
            CollectionAssert.IsEmpty(cloud.Read("empty"));
            CollectionAssert.DoesNotContain(native.Calls, "read", "there is nothing to ask for");
        }

        [Test] public void Cloud_failures_are_io_errors_and_bad_names_are_refused()
        {
            var native = new FakeNative();
            var cloud = Started(native).CloudFiles;
            cloud.Write("profile", new byte[] { 1, 2, 3 });
            native.ShortReads = true;
            Assert.Throws<IOException>(() => cloud.Read("profile"), "half a save must never pass as a save");
            native.Writes = false;
            Assert.Throws<IOException>(() => cloud.Write("profile", new byte[] { 4 }));
            native.Calls.Clear();
            Assert.Throws<ArgumentException>(() => cloud.Read("../up"));
            Assert.Throws<ArgumentException>(() => cloud.Write("a/b", new byte[] { 1 }));
            Assert.Throws<ArgumentNullException>(() => cloud.Write("profile", null));
            CollectionAssert.IsEmpty(native.Calls);
        }

        [Test] public void A_file_over_the_steam_limit_is_not_handed_over()
        {
            var native = new FakeNative();
            var cloud = Started(native).CloudFiles;
            native.Calls.Clear();
            Assert.Throws<IOException>(() => cloud.Write("big", new byte[SteamBackend.MaxCloudFileBytes + 1]));
            CollectionAssert.IsEmpty(native.Calls);
        }

        [Test] public void There_is_no_join_ticket_while_there_is_no_lobby()
            => Assert.IsNull(Started(new FakeNative()).CreateJoinTicket());

        // ------------------------------------------------------------ a game started by accepting a lobby invite

        [Test] public void A_launch_from_a_lobby_invite_reaches_a_late_listener_once()
        {
            var steam = new SteamBackend(new FakeNative(), new[] { "game.exe", "+connect_lobby", "109775241234567890" });
            var service = new PlatformService(null, steam);
            service.Initialize();
            var got = new List<string>();
            service.JoinRequested += got.Add;
            service.Shutdown(); service.Initialize();
            CollectionAssert.AreEqual(new[] { "steam-lobby:109775241234567890" }, got);
        }

        [TestCase("+connect_lobby")]
        [TestCase("+connect_lobby", "abc")]
        [TestCase("+connect_lobby", "0")]
        [TestCase("-connect_lobby", "5")]
        public void Other_command_lines_are_not_invites(params string[] args)
        {
            var steam = new SteamBackend(new FakeNative(), args);
            var got = new List<string>(); steam.JoinRequested += got.Add;
            steam.TryStart(out _);
            CollectionAssert.IsEmpty(got);
        }

        // ------------------------------------------------------------ with the real service

        [Test] public void The_service_delivers_what_waited_and_queues_while_logged_off()
        {
            var native = new FakeNative { Online = false };
            var service = new PlatformService(null, new SteamBackend(native));
            service.Initialize();
            service.RunCallbacks();
            Assert.AreEqual(PlatformState.Offline, service.State);
            service.UnlockAchievement("first_shift"); service.CloudWrite("profile", new byte[] { 3 });
            CollectionAssert.IsEmpty(native.Achieved); CollectionAssert.IsEmpty(native.Files);
            native.Online = true; service.RunCallbacks();
            Assert.AreEqual(PlatformState.Online, service.State);
            CollectionAssert.Contains(native.Achieved, "first_shift");
            CollectionAssert.AreEqual(new byte[] { 3 }, native.Files["profile"]);
            service.Shutdown();
            CollectionAssert.Contains(native.Calls, "shutdown");
        }

        [Test] public void Without_the_library_the_service_is_offline_and_answers()
        {
            var service = new PlatformService(null, new SteamBackend(new FakeNative { LoadFailure = new DllNotFoundException() }));
            Assert.IsTrue(service.Initialize().IsOk);
            Assert.AreEqual(PlatformState.Offline, service.State);
            StringAssert.Contains("steam_api64", service.Problem);
            Assert.IsTrue(service.UnlockAchievement("first_shift").IsOk);
            Assert.AreEqual(1, service.PendingAchievements);
            service.RunCallbacks(); service.Shutdown();
        }

        [Test] public void Registering_gives_the_game_a_steam_adapter()
        {
            var before = SteamBackends.Factory;
            try
            {
                SteamRegistration.Register();
                Assert.IsInstanceOf<SteamBackend>(SteamBackends.Create());
            }
            finally { SteamBackends.Factory = before; }
        }
    }
}
