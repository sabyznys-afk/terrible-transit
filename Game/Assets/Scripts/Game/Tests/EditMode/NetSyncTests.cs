using System;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Game;
using TerribleTransit.Passengers;

namespace TerribleTransit.Game.EditModeTests
{
    /// <summary>A13: what host and client compare, and when a client asks to be brought up to date.</summary>
    public class NetSyncTests
    {
        static ShiftView Busy(int passengers)
        {
            var v = new ShiftView { Delivered = 3, Fares = 4, Missed = 1, LeftAngry = 2 };
            v.Operators[(int)StationId.Driver] = 1; v.Operators[(int)StationId.Conductor] = 2;
            for (int i = 0; i < passengers; i++) v.Passengers.Add(new PassengerSight { Id = i + 1, Stop = i % 3 - 1, State = PassengerState.Seated, Mood = 0.5f });
            v.Crew.Add(new CrewSight { Player = 1 }); v.Crew.Add(new CrewSight { Player = 2 });
            return v;
        }

        static ShiftView AsReceived(ShiftView host)
        {
            var got = new ShiftView();
            Assert.IsTrue(got.DecodeScalars(host.EncodeScalars())); Assert.IsTrue(got.DecodeCrew(host.EncodeCrew())); Assert.IsTrue(got.DecodePassengers(host.EncodePassengers()));
            return got;
        }

        [Test] public void What_Was_Received_Hashes_Like_What_Was_Sent()
        {
            var host = Busy(200);       // more than one passenger message holds: the host must hash what it can send
            var client = AsReceived(host);
            Assert.Less(client.Passengers.Count, host.Passengers.Count);
            Assert.AreEqual(SyncStamp.ContentOf(client, 2), SyncStamp.ContentOf(AsReceived(host), 2));
        }

        [Test] public void The_Hash_Follows_Seats_Counts_People_And_Bags_But_Not_Motion()
        {
            uint Of(Action<ShiftView> change, int bags = 2) { var v = Busy(5); change?.Invoke(v); return SyncStamp.ContentOf(v, bags); }
            uint plain = Of(null);
            Assert.AreEqual(plain, Of(v => { v.BusDistance = 900f; v.SpeedKph = 30f; var p = v.Passengers[0]; p.Mood = 0.1f; v.Passengers[0] = p; var c = v.Crew[0]; c.X = 3f; v.Crew[0] = c; }));
            Assert.AreNotEqual(plain, Of(v => v.Operators[(int)StationId.Mechanic] = 2));
            Assert.AreNotEqual(plain, Of(v => v.Delivered++));
            Assert.AreNotEqual(plain, Of(v => v.Fares++));
            Assert.AreNotEqual(plain, Of(v => v.Missed++));
            Assert.AreNotEqual(plain, Of(v => v.LeftAngry++));
            Assert.AreNotEqual(plain, Of(v => v.Passengers.RemoveAt(4)));
            Assert.AreNotEqual(plain, Of(v => { var p = v.Passengers[0]; p.Stop = 2; v.Passengers[0] = p; }));
            Assert.AreNotEqual(plain, Of(v => v.Crew.RemoveAt(1)));
            Assert.AreNotEqual(plain, Of(null, 3));
        }

        [Test] public void The_Stamp_Tells_Another_Route_From_Another_Seed()
        {
            var host = Stamp(1); host.Seed = 77; host.GraphHash = 0x9fa5e827b5708853UL; host.RouteHash = 0xb18e041dc73877feUL;
            Assert.IsTrue(SyncStamp.TryDecode(host.Encode(), out var got));
            Assert.AreEqual(77, got.Seed);
            Assert.AreEqual(host.GraphHash, got.GraphHash);
            Assert.AreEqual(host.RouteHash, got.RouteHash);
            Assert.IsFalse(host.OtherRoute(got));
            var other = got; other.RouteHash++;
            Assert.IsTrue(host.OtherRoute(other), "the same seed built another route: an error");
            other = got; other.Seed++; other.RouteHash++;
            Assert.IsFalse(host.SameRoad(other), "another seed: rebuild");
            Assert.IsFalse(host.OtherRoute(other));
        }

        static SyncStamp Stamp(uint content, byte leg = 0) => new SyncStamp { Level = 4, Leg = leg, Route = 2, Bus = 1, Content = content };

        [Test] public void The_Stamp_Arrives_As_Sent_And_Damage_Is_Refused()
        {
            var sent = Stamp(0xDEADBEEF, 2);
            var bytes = sent.Encode();
            Assert.IsTrue(SyncStamp.TryDecode(bytes, out var got));
            Assert.IsTrue(got.SameRoad(sent)); Assert.AreEqual(sent.Content, got.Content);
            for (int n = 0; n < bytes.Length; n++) { var cut = new byte[n]; Array.Copy(bytes, cut, n); Assert.IsFalse(SyncStamp.TryDecode(cut, out _)); }
            Assert.IsFalse(SyncStamp.TryDecode(new byte[bytes.Length + 1], out _));
            var bad = sent; bad.Level = 200; Assert.IsFalse(SyncStamp.TryDecode(bad.Encode(), out _));
        }

        [Test] public void A_Passing_Difference_Asks_For_Nothing()
        {
            var watch = new DesyncWatch();
            Assert.AreEqual(DesyncWatch.Verdict.Fine, watch.Check(Stamp(1), Stamp(1), 0));
            Assert.AreEqual(DesyncWatch.Verdict.Wait, watch.Check(Stamp(2), Stamp(1), 1));
            Assert.AreEqual(DesyncWatch.Verdict.Wait, watch.Check(Stamp(3), Stamp(2), 2), "the host moved on: counting starts again");
            Assert.AreEqual(DesyncWatch.Verdict.Wait, watch.Check(Stamp(3), Stamp(2), 3));
            Assert.AreEqual(DesyncWatch.Verdict.Fine, watch.Check(Stamp(3), Stamp(3), 4));
            Assert.AreEqual(DesyncWatch.Verdict.Wait, watch.Check(Stamp(3), Stamp(2), 5));
        }

        [Test] public void A_Lasting_Difference_Asks_Waits_And_Gives_Up_Once()
        {
            var watch = new DesyncWatch();
            int asks = 0, gaveUp = 0;
            for (int second = 0; second < 60; second++)
            {
                var verdict = watch.Check(Stamp(7), Stamp(8), second);
                if (second < 2) Assert.AreEqual(DesyncWatch.Verdict.Wait, verdict);
                if (second == 2) Assert.AreEqual(DesyncWatch.Verdict.Ask, verdict);
                if (second > 2 && second < 2 + DesyncWatch.CooldownSeconds) Assert.AreNotEqual(DesyncWatch.Verdict.Ask, verdict);
                if (verdict == DesyncWatch.Verdict.Ask) asks++;
                if (verdict == DesyncWatch.Verdict.GiveUp) gaveUp++;
            }
            Assert.AreEqual(DesyncWatch.MaxAsks, asks); Assert.AreEqual(1, gaveUp);
            Assert.AreEqual(DesyncWatch.Verdict.Fine, watch.Check(Stamp(8), Stamp(8), 61));
            watch.Check(Stamp(7), Stamp(8), 62); watch.Check(Stamp(7), Stamp(8), 63);
            Assert.AreEqual(DesyncWatch.Verdict.Ask, watch.Check(Stamp(7), Stamp(8), 64), "after agreeing again it may ask again");
        }

        [Test] public void The_Wrong_Road_Counts_Even_While_The_Bus_Is_Busy()
        {
            var watch = new DesyncWatch();
            Assert.AreEqual(DesyncWatch.Verdict.Wait, watch.Check(Stamp(1, 1), Stamp(9, 0), 0));
            Assert.AreEqual(DesyncWatch.Verdict.Wait, watch.Check(Stamp(2, 1), Stamp(9, 0), 1));
            Assert.AreEqual(DesyncWatch.Verdict.Ask, watch.Check(Stamp(3, 1), Stamp(9, 0), 2));
        }

        [Test] public void The_Host_Answers_One_Request_Per_Player_At_A_Time()
        {
            var limit = new ResyncLimiter();
            Assert.IsTrue(limit.Allow(2, 0)); Assert.IsFalse(limit.Allow(2, 1)); Assert.IsTrue(limit.Allow(3, 1));
            Assert.IsTrue(limit.Allow(2, ResyncLimiter.MinSeconds));
            limit.Forget(3); Assert.IsTrue(limit.Allow(3, 1.5));
        }
    }
}
