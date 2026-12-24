using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Recovery;
using TerribleTransit.Stations;

namespace TerribleTransit.Multiplayer.Tests
{
    /// <summary>A17: what belongs to an earlier shift or leg is refused.</summary>
    public class EpochTests
    {
        [Test] public void A_Message_Of_The_Previous_Shift_Is_Refused_And_Counted()
        {
            var rig = new ShiftRig(2);
            var client = rig.Clients[0];
            var taken = rig.Host.Wire.Epoch.Current;
            Assert.AreEqual(taken, client.Wire.Epoch.Current, "the client heard the epoch");
            rig.Host.Wire.Epoch.Advance();                     // a new leg
            int refused = rig.Host.Wire.Epoch.Rejected;
            // a take from the old leg arrives late
            client.Session.Send(PlayerId.None, NetMessageKind.StationOperate, NetChannel.ReliableOrdered, EpochSession.Stamp(taken, new byte[] { (byte)TerribleTransit.Game.CrewCommand.Take, (byte)StationId.Mechanic }));
            rig.Pump(3);
            Assert.Greater(rig.Host.Wire.Epoch.Rejected, refused);
            Assert.IsNull(rig.Roster.GoalOf(client.Session.LocalPlayer));
            // once the client has heard of the new leg it is listened to again
            rig.Run(3);
            client.Wire.Send(PlayerId.None, NetMessageKind.StationOperate, NetChannel.ReliableOrdered, new byte[] { (byte)TerribleTransit.Game.CrewCommand.Take, (byte)StationId.Mechanic });
            rig.Run(100, () => rig.StationOf(client.Session.LocalPlayer) == StationId.Mechanic);
            Assert.AreEqual(StationId.Mechanic, rig.StationOf(client.Session.LocalPlayer));
        }

        // A18 checks the size of a client's message; an in-shift one carries the A17 stamp on top
        [Test] public void A_Stamped_Station_Command_Is_Not_Taken_For_A_Malformed_One()
        {
            var rig = new ShiftRig(2);
            var client = rig.Clients[0];
            string violation = null;
            rig.Host.Session.ProtocolViolation += (code, detail) => violation = code + " " + detail;
            for (int i = 0; i < 4; i++)
                client.Wire.Send(PlayerId.None, NetMessageKind.StationOperate, NetChannel.ReliableOrdered, new[] { (byte)TerribleTransit.Game.CrewCommand.Take, (byte)StationId.Mechanic });
            rig.Run(100, () => rig.StationOf(client.Session.LocalPlayer) == StationId.Mechanic);
            Assert.IsNull(violation);
            Assert.AreEqual(2, rig.Host.Session.PlayerCount);
            Assert.AreEqual(StationId.Mechanic, rig.StationOf(client.Session.LocalPlayer));
        }

        [Test] public void The_Host_Knows_The_Same_Stamp_As_The_Wire()
        {
            Assert.AreEqual(EpochSession.Mark, TerribleTransit.Net.ClientCommandRules.StampMark);
            Assert.AreEqual(EpochSession.StampBytes, TerribleTransit.Net.ClientCommandRules.StampBytes);
        }

        [Test] public void A_Client_Drops_State_Of_The_Shift_That_Ended()
        {
            var rig = new ShiftRig(2);
            var client = rig.Clients[0]; var old = rig.Host.Wire.Epoch.Current;
            Assert.IsTrue(rig.Host.Session.EndShift().IsOk); rig.Pump(3);
            Assert.IsTrue(client.Wire.Epoch.Accept(old, true), "the results screen still hears the host");
            Assert.IsTrue(rig.Host.Session.ReturnToLobby().IsOk); rig.Pump(3);
            Assert.AreEqual(SessionState.Lobby, client.Session.State);
            Assert.IsFalse(client.Wire.Epoch.Accept(old, true));
            rig.Host.Wire.Epoch.Advance();                     // the next shift's link
            Assert.IsTrue(client.Wire.Epoch.Accept(rig.Host.Wire.Epoch.Current, true));
        }

        // the depot uses the same message kinds in the lobby, and a sight can still be on the way when the next shift starts
        [Test] public void Depot_Traffic_Never_Passes_For_A_Stamp()
        {
            var rig = new ShiftRig(2);
            var client = rig.Clients[0]; var epoch = client.Wire.Epoch.Current; int states = client.States;
            var sights = new TerribleTransit.Game.DepotSight[] { new TerribleTransit.Game.DepotSight { Player = 1, X = 1f, Z = 1f } };
            rig.Host.Session.Send(PlayerId.None, NetMessageKind.ObjectState, NetChannel.Unreliable, TerribleTransit.Game.DepotWire.EncodeAll(sights));
            rig.Pump(3);
            Assert.AreEqual(epoch, client.Wire.Epoch.Current);
            rig.Run(3);
            Assert.Greater(client.States, states, "the shift is still heard");
        }
    }
}
