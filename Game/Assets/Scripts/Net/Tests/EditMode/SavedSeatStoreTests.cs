using System;
using System.IO;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using TerribleTransit.Contracts;

namespace TerribleTransit.Net.Tests
{
    /// <summary>A02: the seat of a client that was killed or restarted is found again. Everything is written into a temp folder.</summary>
    public sealed class SavedSeatStoreTests
    {
        string _folder;

        [SetUp] public void MakeFolder() { _folder = Path.Combine(Path.GetTempPath(), "tt-seat-" + Guid.NewGuid().ToString("N")); }
        [TearDown] public void RemoveFolder() { if (Directory.Exists(_folder)) Directory.Delete(_folder, true); }

        const long Window = RejoinToken.RejoinWindowSeconds * 1000L;
        static RejoinToken Token(string value = "0123456789abcdef0123456789abcdef") => new RejoinToken(value, 1000, 1000 + Window, new PlayerId(3));

        static void KeepOne(SavedSeatStore store, long seenAlive) => store.Keep(Token(), "192.168.1.20", 47700, "Žofie", seenAlive);

        [Test] public void A_Relaunched_Game_Finds_The_Seat_It_Kept()
        {
            using (var before = new SavedSeatStore(_folder)) KeepOne(before, 5000);
            using var after = new SavedSeatStore(_folder);
            Assert.IsTrue(after.TryGet(6000, out var seat));
            Assert.AreEqual(Token().Value, seat.Token.Value); Assert.AreEqual(new PlayerId(3), seat.Token.Player);
            Assert.AreEqual("192.168.1.20", seat.Address); Assert.AreEqual(47700, seat.Port); Assert.AreEqual("Žofie", seat.Name);
            Assert.AreEqual(5000 + Window, seat.Token.ExpiresUnixMs, "the window counts from when the link was last seen alive");
        }

        [Test] public void An_Expired_Seat_Is_Not_Offered_And_Its_File_Goes()
        {
            using (var before = new SavedSeatStore(_folder)) KeepOne(before, 5000);
            using var after = new SavedSeatStore(_folder);
            Assert.IsFalse(after.TryGet(5000 + Window, out _));
            Assert.IsEmpty(Directory.GetFiles(_folder, "*.bin"));
        }

        [Test] public void A_Forgotten_Seat_Does_Not_Come_Back()
        {
            using (var before = new SavedSeatStore(_folder)) { KeepOne(before, 5000); before.Forget(); Assert.IsFalse(before.TryGet(6000, out _)); }
            using var after = new SavedSeatStore(_folder);
            Assert.IsFalse(after.TryGet(6000, out _));
        }

        [Test] public void A_Damaged_File_Is_No_Seat_And_Throws_Nothing()
        {
            using (var before = new SavedSeatStore(_folder)) KeepOne(before, 5000);
            var file = Directory.GetFiles(_folder, "*.bin").Single();
            var whole = File.ReadAllBytes(file);
            foreach (var bytes in new[] { new byte[0], new byte[] { 200, 1, 2 }, whole.Take(whole.Length / 2).ToArray(), whole.Concat(new byte[] { 0 }).ToArray() })
            {
                File.WriteAllBytes(file, bytes);
                using var after = new SavedSeatStore(_folder);
                Assert.IsFalse(after.TryGet(6000, out _), bytes.Length + " bytes");
            }
        }

        [Test] public void Without_A_Folder_The_Seat_Lives_In_Memory_Only()
        {
            var was = Directory.GetCurrentDirectory();
            Directory.CreateDirectory(_folder); Directory.SetCurrentDirectory(_folder);
            try
            {
                using var store = new SavedSeatStore(null);
                KeepOne(store, 5000);
                Assert.IsTrue(store.TryGet(6000, out _));
                Assert.IsEmpty(Directory.GetFileSystemEntries(_folder), "nothing was written");
            }
            finally { Directory.SetCurrentDirectory(was); }
        }

        // two copies of the game on one machine share the profile folder: the second must not take over the first one's player
        [Test] public void A_Second_Running_Game_Neither_Reads_Nor_Replaces_The_First_Ones_Seat()
        {
            var first = new SavedSeatStore(_folder); KeepOne(first, 5000);
            using (var second = new SavedSeatStore(_folder))
            {
                Assert.IsFalse(second.TryGet(6000, out _));
                second.Keep(Token("ffffffffffffffffffffffffffffffff"), "10.0.0.9", 1234, "Second", 6000);
                second.Forget();
            }
            first.Dispose();
            using var relaunched = new SavedSeatStore(_folder);
            Assert.IsTrue(relaunched.TryGet(7000, out var seat)); Assert.AreEqual(Token().Value, seat.Token.Value);
        }

        [Test] public void A_Closed_Store_Changes_Nothing()
        {
            var closed = new SavedSeatStore(_folder); KeepOne(closed, 5000); closed.Dispose();
            closed.Forget();
            using var after = new SavedSeatStore(_folder);
            Assert.IsTrue(after.TryGet(6000, out _));
        }

        [Test] public void A_Killed_Client_That_Is_Started_Again_Is_The_Same_Player()
        {
            long Now() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            var hostLink = new UdpTransport(); var first = new UdpTransport(); var second = new UdpTransport();
            try
            {
                void Pump(Func<bool> done, params UdpTransport[] all)
                {
                    var end = DateTime.UtcNow.AddSeconds(8);
                    while (!done() && DateTime.UtcNow < end) { foreach (var t in all) t.Poll(); Thread.Sleep(2); }
                }
                var host = new SessionService(hostLink, "Host", Now, 11); host.SetBuildId("seat");
                Assert.IsTrue(host.CreateSession(SessionOptions.Default("co", "seat")).IsOk);
                var ticket = host.HostAddress.ToString(); var at = UdpTransport.EndPointOf(host.HostAddress);

                var client = new SessionService(first, "Ann", Now, 12); client.SetBuildId("seat");
                Assert.IsTrue(client.Join(ticket).IsOk);
                Pump(() => client.State == SessionState.Lobby, hostLink, first);
                var id = client.LocalPlayer;
                using (var store = new SavedSeatStore(_folder)) store.Keep(client.MyRejoinToken.Value, at.Address.ToString(), at.Port, "Ann", Now());
                // killed: the first transport is never polled again and says no goodbye

                using var relaunched = new SavedSeatStore(_folder);
                Assert.IsTrue(relaunched.TryGet(Now(), out var seat));
                var back = new SessionService(second, seat.Name, Now, 13); back.SetBuildId("seat");
                Assert.IsTrue(back.Rejoin(UdpTransport.Address(System.Net.IPAddress.Parse(seat.Address), seat.Port).ToString(), seat.Token).IsOk);
                Pump(() => back.State == SessionState.Lobby, hostLink, second);
                Assert.AreEqual(SessionState.Lobby, back.State);
                Assert.AreEqual(id, back.LocalPlayer);
                Assert.AreEqual(2, host.PlayerCount, "no third player appeared");
            }
            finally { second.Shutdown(); first.Shutdown(); hostLink.Shutdown(); }
        }
    }
}
