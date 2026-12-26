using System.Collections.Generic;
using NUnit.Framework;
using TerribleTransit.Stations;

namespace TerribleTransit.Game.EditModeTests
{
    /// <summary>A02: what happened before a client joined (or came back) is not played to it as news.</summary>
    public sealed class LateJoinQuietTests
    {
        // a shift well under way, seen from the host
        static ShiftView UnderWay() => new ShiftView
        {
            Delivered = 3, Fares = 2, Missed = 1, LeftAngry = 1, RoofLost = 1, Complaints = 1, Unstrapped = 2, Upheld = 1, FuseBlown = true, Docked = true,
            Overheating = true, Tyres = 0f, Door = DoorState.Jammed, RoadWarnings = 2, RoadHits = 1, BagKnocks = 1, LastHitKind = (byte)ShiftEventKind.Pothole
        };

        // what a client's screen holds between starting the shift and hearing from the host
        static ShiftView NewClientView() => new ShiftView { AwaitingHost = true };

        static void Hear(ShiftView client, ShiftView host)
        {
            Assert.IsTrue(client.DecodeScalars(host.EncodeScalars()));
            Assert.IsTrue(client.DecodePassengers(host.EncodePassengers()));
        }

        [Test] public void A_Late_Joiner_Hears_Nothing_Of_What_Already_Happened()
        {
            var cues = new AudioCues(); var client = NewClientView(); var heard = new List<GameSound>();
            cues.Read(client, heard);                       // frames before the first state
            var host = UnderWay(); Hear(client, host);
            cues.Read(client, heard);
            CollectionAssert.IsEmpty(heard);
            host.RoadWarnings++; Hear(client, host);
            cues.Read(client, heard);
            CollectionAssert.AreEqual(new[] { GameSound.RoadWarn }, heard, "what happens from now on is heard");
        }

        // a resync or the next leg gives a client a new view while the sounds still remember the old one
        [Test] public void A_Rebuilt_View_Is_Not_Compared_With_The_One_Before_It()
        {
            var cues = new AudioCues(); var heard = new List<GameSound>();
            var client = NewClientView(); Hear(client, new ShiftView()); cues.Read(client, heard);
            client = NewClientView(); cues.Read(client, heard);
            Hear(client, UnderWay()); cues.Read(client, heard);
            CollectionAssert.IsEmpty(heard);
        }

        [Test] public void A_Late_Joiner_Sees_No_Old_Damage_Effects()
        {
            var effects = new VfxMoments(); var client = NewClientView();
            CollectionAssert.IsEmpty(effects.Read(client, 0));
            var host = UnderWay(); Hear(client, host);
            CollectionAssert.IsEmpty(effects.Read(client, 0));
            host.RoofLost++; Hear(client, host);
            CollectionAssert.AreEqual(new[] { VfxMoments.LuggageLost }, effects.Read(client, 0));
        }

        // the passengers come in a message of their own: without them everybody aboard would seem to have just boarded
        [Test] public void The_View_Is_Heard_Once_Both_The_State_And_The_Passengers_Arrived()
        {
            var host = UnderWay(); var client = NewClientView();
            Assert.IsTrue(client.DecodeScalars(host.EncodeScalars()));
            Assert.IsTrue(client.AwaitingHost);
            Assert.IsTrue(client.DecodePassengers(host.EncodePassengers()));
            Assert.IsFalse(client.AwaitingHost);

            var other = NewClientView();
            Assert.IsTrue(other.DecodePassengers(host.EncodePassengers()));
            Assert.IsTrue(other.AwaitingHost);
            Assert.IsFalse(other.DecodeScalars(new byte[] { 1, 2 }));
            Assert.IsTrue(other.AwaitingHost, "a damaged message is not the host");
        }
    }
}
