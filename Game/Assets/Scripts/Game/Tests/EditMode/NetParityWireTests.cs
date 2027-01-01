using System;
using System.Collections.Generic;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Cosmetics;
using TerribleTransit.Game;
using TerribleTransit.Net;
using TerribleTransit.Passengers;

namespace TerribleTransit.Game.EditModeTests
{
    /// <summary>DR-0015: the status, board, looks and notice messages survive the trip, fit the envelope and refuse damaged bytes.</summary>
    public class NetParityWireTests
    {
        static ShiftView LevelStatusView() => new ShiftView
        {
            Broken = 5, HealthPct = 63, WearPct = 41, NoisePct = 100, MoodPct = 12, DoorWaiting = 7, LevelFaults = 2, RecoveryCount = 3, RecoveryFine = 12000,
            RecoveryStep = 2, RecoveryReason = 1, PeeveCount = 9, PeeveArchetype = 3, HotSeat = 1, HotSeatLeft = 44, SwapOpen = true,
            LevelNumber = 4, Legs = 3, Leg = 2, LevelState = 2, FailReason = 5, ElapsedSec = 321.5f, LimitSec = 600f, LevelAngry = 2, MaxAngry = 6, MissedStops = 1,
            MaxMissedStops = 3, BrokenLeft = 17, ProgressPct = 88, LevelDelivered = 31, LevelFares = 290, Unlocked = true, FreeUnlocked = true,
            DueSec = 412, InTimeStops = 5, TimedStops = 7
        };

        static string Dump(ShiftView v) => string.Join("|", v.Broken, v.HealthPct, v.WearPct, v.NoisePct, v.MoodPct, v.DoorWaiting, v.LevelFaults, v.RecoveryCount,
            v.RecoveryFine, v.RecoveryStep, v.RecoveryReason, v.PeeveCount, v.PeeveArchetype, v.HotSeat, v.HotSeatLeft, v.SwapOpen, v.LevelNumber, v.Legs, v.Leg,
            v.LevelState, v.FailReason, v.ElapsedSec, v.LimitSec, v.LevelAngry, v.MaxAngry, v.MissedStops, v.MaxMissedStops, v.BrokenLeft, v.ProgressPct,
            v.LevelDelivered, v.LevelFares, v.Unlocked, v.FreeUnlocked,
            v.DueSec, v.InTimeStops, v.TimedStops);

        [Test] public void The_Status_Of_A_Level_Arrives_As_It_Was_Sent()
        {
            var sent = LevelStatusView(); var got = new ShiftView();
            Assert.IsTrue(got.DecodeStatus(sent.EncodeStatus()));
            Assert.AreEqual(Dump(sent), Dump(got));
            Assert.IsTrue(got.StatusReceived);
        }

        [Test] public void The_Status_Without_A_Level_Arrives_Too()
        {
            var got = LevelStatusView();
            Assert.IsTrue(got.DecodeStatus(new ShiftView { Broken = 1 }.EncodeStatus()));
            Assert.AreEqual(1, got.Broken); Assert.AreEqual(0, got.LevelNumber); Assert.AreEqual(0, got.Legs);
        }

        [Test] public void A_Damaged_Status_Changes_Nothing()
        {
            var whole = LevelStatusView().EncodeStatus();
            var got = new ShiftView(); var before = Dump(got);
            for (int n = 0; n < whole.Length; n++) { var cut = new byte[n]; Array.Copy(whole, cut, n); Assert.IsFalse(got.DecodeStatus(cut), "cut at " + n); }
            var longer = new byte[whole.Length + 1]; Array.Copy(whole, longer, whole.Length);
            Assert.IsFalse(got.DecodeStatus(longer));
            var impossible = LevelStatusView(); impossible.Leg = 3;
            Assert.IsFalse(got.DecodeStatus(impossible.EncodeStatus()), "leg past the last one");
            impossible = LevelStatusView(); impossible.ElapsedSec = float.NaN;
            Assert.IsFalse(got.DecodeStatus(impossible.EncodeStatus()), "clock that is no number");
            Assert.IsFalse(got.DecodeStatus(null));
            Assert.AreEqual(before, Dump(got)); Assert.IsFalse(got.StatusReceived);
        }

        static List<NeedsBoardRow> Rows(int count, int needs)
        {
            var rows = new List<NeedsBoardRow>();
            for (int i = 0; i < count; i++)
            {
                var row = new NeedsBoardRow { PassengerId = 1000 + i, ArchetypeId = "", State = PassengerState.Seated, Mood = 0.5f };
                for (int k = 0; k < needs; k++) row.Needs.Add(new Need { WorldKey = ShiftView.NeedKeys[1 + k % 5], Met = false, Satisfaction01 = 0.25f });
                rows.Add(row);
            }
            return rows;
        }

        [Test] public void The_Board_Carries_The_Unmet_Needs_Fatigue_And_The_Map()
        {
            var sent = new ShiftView { RestReady = true, MapNext = 3 };
            var rows = Rows(2, 1);
            rows[1].Needs.Add(new Need { WorldKey = "bus.speed", Met = true, Satisfaction01 = 1f });
            sent.SetBoard(rows);
            sent.CrewTired.Add(new KeyValuePair<StationId, float>(StationId.Mechanic, 0.8f));
            sent.MapMetres.AddRange(new[] { 120, 4000 });
            var got = new ShiftView();
            Assert.IsTrue(got.DecodeBoard(sent.EncodeBoard()));
            Assert.IsTrue(got.BoardReceived); Assert.IsTrue(got.RestReady); Assert.IsFalse(got.MapPastEnd); Assert.AreEqual(3, got.MapNext);
            CollectionAssert.AreEqual(new[] { 120, 4000 }, got.MapMetres);
            Assert.AreEqual(StationId.Mechanic, got.CrewTired[0].Key); Assert.AreEqual(0.8f, got.CrewTired[0].Value, 0.01f);
            var back = got.BoardRows();
            Assert.AreEqual(2, back.Count); Assert.AreEqual(1001, back[1].PassengerId); Assert.AreEqual(PassengerState.Seated, back[1].State);
            Assert.AreEqual(1, back[1].Needs.Count, "a met need is not carried");
            Assert.AreEqual("bus.speed", back[0].Needs[0].WorldKey);
            Assert.AreEqual(PassengerNeeds.LabelFor("bus.speed"), back[0].Needs[0].LabelKey);
        }

        [Test] public void A_Full_Bus_Still_Fits_The_Envelope_In_Whole_Rows()
        {
            var sent = new ShiftView();
            sent.SetBoard(Rows(80, 6));
            for (int i = 0; i < 8; i++) sent.CrewTired.Add(new KeyValuePair<StationId, float>((StationId)i, 1f));
            sent.MapMetres.AddRange(new[] { 1, 2, 3, 4, 5 });
            var framed = NetExtras.Frame(NetExtras.Board, 1, sent.EncodeBoard());
            Assert.LessOrEqual(TerribleTransit.Recovery.EpochSession.Stamp(1, framed).Length, EnvelopeValidator.MaxPayloadFor(NetExtras.HostKind));
            var got = new ShiftView();
            Assert.IsTrue(NetExtras.TryUnframe(framed, out _, out _, out var body));
            Assert.IsTrue(got.DecodeBoard(body));
            Assert.Greater(got.Board.Count, 5);
            Assert.AreEqual(ShiftView.MapRows, got.MapMetres.Count);
        }

        [Test] public void Every_Board_Size_Fits_Once_Framed()
        {
            for (int needs = 0; needs <= 5; needs++)
                for (int tired = 0; tired <= 8; tired++)
                    for (int nodes = 0; nodes <= ShiftView.MapRows; nodes++)
                    {
                        var sent = new ShiftView(); sent.SetBoard(Rows(80, needs));
                        for (int i = 0; i < tired; i++) sent.CrewTired.Add(new KeyValuePair<StationId, float>((StationId)i, 1f));
                        for (int i = 0; i < nodes; i++) sent.MapMetres.Add(100);
                        var framed = NetExtras.Frame(NetExtras.Board, 1, sent.EncodeBoard());
                        Assert.LessOrEqual(TerribleTransit.Recovery.EpochSession.Stamp(1, framed).Length, EnvelopeValidator.MaxPayloadFor(NetExtras.HostKind), needs + "/" + tired + "/" + nodes);
                        Assert.IsTrue(NetExtras.TryUnframe(framed, out _, out _, out var body) && new ShiftView().DecodeBoard(body));
                    }
        }

        [Test] public void A_Damaged_Board_Changes_Nothing()
        {
            var sent = new ShiftView(); sent.SetBoard(Rows(3, 2)); sent.MapMetres.Add(9);
            var whole = sent.EncodeBoard();
            var got = new ShiftView();
            for (int n = 0; n < whole.Length; n++) { var cut = new byte[n]; Array.Copy(whole, cut, n); Assert.IsFalse(got.DecodeBoard(cut), "cut at " + n); }
            var random = new Random(7);
            for (int i = 0; i < 2000; i++)
            {
                var noise = new byte[random.Next(0, 300)]; random.NextBytes(noise);
                Assert.DoesNotThrow(() => { got.DecodeBoard(noise); got.DecodeStatus(noise); got.BoardRows(); });
            }
        }

        [Test] public void Looks_Arrive_And_Nonsense_Is_Taken_Off()
        {
            var catalog = CosmeticCatalog.Default;
            var look = PlayerLook.Empty(12345678901UL);
            var item = catalog.Items[0];
            look.Slots[(int)item.Slot] = LookWire.IndexOfItem(catalog, item.Id);
            look.Slots[((int)item.Slot + 1) % CosmeticCatalog.SlotCount] = 0;        // right item, wrong slot
            look.Emote = LookWire.IndexOfEmote(catalog, catalog.Emotes[1].Id); look.EmoteSeq = 4;
            var got = new List<PlayerLook>();
            Assert.IsTrue(LookWire.Decode(LookWire.Encode(new[] { look }), got));
            var safe = LookWire.Sanitize(catalog, got[0]);
            Assert.AreEqual(12345678901UL, safe.Player); Assert.AreEqual(4, safe.EmoteSeq); Assert.AreEqual(1, safe.Emote);
            Assert.AreEqual(item.Id, LookWire.ItemId(catalog, safe, (int)item.Slot));
            Assert.AreEqual(PlayerLook.None, safe.Slots[((int)item.Slot + 1) % CosmeticCatalog.SlotCount]);
            look.Emote = 200; look.Slots[0] = 254;
            safe = LookWire.Sanitize(catalog, look);
            Assert.AreEqual(PlayerLook.None, safe.Emote); Assert.AreEqual(PlayerLook.None, safe.Slots[0]);
        }

        [Test] public void Looks_Refuse_Damaged_Bytes_And_More_Than_A_Crew()
        {
            var many = new List<PlayerLook>(); for (ulong i = 1; i <= 12; i++) many.Add(PlayerLook.Empty(i));
            var whole = LookWire.Encode(many);
            var got = new List<PlayerLook>();
            Assert.LessOrEqual(whole.Length, NetExtras.BodyLimit);
            Assert.IsTrue(LookWire.Decode(whole, got)); Assert.AreEqual(LookWire.MaxLooks, got.Count);
            for (int n = 0; n < whole.Length; n++) { var cut = new byte[n]; Array.Copy(whole, cut, n); Assert.IsFalse(LookWire.Decode(cut, got), "cut at " + n); }
            Assert.IsFalse(LookWire.Decode(new byte[] { 9 }, got));
            Assert.AreEqual(LookWire.MaxLooks, got.Count, "a refused message leaves the list");
        }

        [Test] public void A_Notice_Arrives_And_Unknown_Codes_Do_Not()
        {
            var sent = new NetNotice { Code = NetNoticeCode.SwapWanted, Player = 42, Station = (byte)StationId.Supervisor, Seconds = 9 };
            Assert.IsTrue(NetNotice.TryDecode(sent.Encode(), out var got));
            Assert.AreEqual(sent.Code, got.Code); Assert.AreEqual(42UL, got.Player); Assert.AreEqual(sent.Station, got.Station); Assert.AreEqual(9, got.Seconds);
            var bytes = sent.Encode(); bytes[0] = (byte)((int)NetNoticeCode.VipArrived + 1); Assert.IsFalse(NetNotice.TryDecode(bytes, out _));
            bytes = sent.Encode(); bytes[9] = 8; Assert.IsFalse(NetNotice.TryDecode(bytes, out _));
            Assert.IsFalse(NetNotice.TryDecode(new byte[3], out _));
        }

        // what the host's HUD says about the bus, everybody aboard is told
        [Test] public void The_Lines_Only_The_Host_Knows_Have_A_Notice_That_Arrives()
        {
            foreach (var key in new[] { "hud.door_blocked", "hud.unmanned.next_stop", "hud.unmanned.waiting", "hud.free.returned", "hud.free.auto_returned", "hud.vip.aboard", "hud.vip.arrived" })
            {
                Assert.IsTrue(NetNotice.ForBus(key, out var code), key);
                Assert.IsTrue(NetNotice.TryDecode(new NetNotice { Code = code }.Encode(), out var got), key);
                Assert.AreEqual(key, NetNotice.BusKey(got.Code));
            }
            Assert.IsFalse(NetNotice.ForBus("hud.restart_confirm", out _), "a line for the host alone stays with the host");
            Assert.IsNull(NetNotice.BusKey(NetNoticeCode.SwapAsked));
        }

        // a client at the wheel asks for the road back; a command nobody knows, or a short one, is ignored
        [Test] public void The_Drivers_Way_Back_To_The_Road_Passes_The_Command_Gate()
        {
            Assert.IsTrue(CrewLink.TryCommand(new[] { (byte)CrewCommand.BackToRoad, (byte)StationId.Driver }, out var command, out var station));
            Assert.AreEqual(CrewCommand.BackToRoad, command); Assert.AreEqual(StationId.Driver, station);
            Assert.IsTrue(CrewLink.TryCommand(new[] { (byte)CrewCommand.Doors, (byte)0 }, out _, out _), "the door button (DR-0022)");
            Assert.IsTrue(CrewLink.TryCommand(new[] { (byte)CrewCommand.Gear, (byte)ShiftView.GearBoxMax }, out _, out _), "a gear instead of a station (DR-0023)");
            Assert.IsFalse(CrewLink.TryCommand(new[] { (byte)CrewCommand.Gear, (byte)(ShiftView.GearBoxMax + 1) }, out _, out _));
            Assert.IsTrue(CrewLink.TryCommand(new[] { (byte)CrewCommand.Service, (byte)200 }, out _, out _), "a service point's code instead of a station (DR-0033)");
            Assert.IsFalse(CrewLink.TryCommand(new[] { (byte)((int)CrewCommand.Service + 1), (byte)0 }, out _, out _));
            Assert.IsFalse(CrewLink.TryCommand(new[] { (byte)CrewCommand.Take, (byte)((int)StationId.Supervisor + 1) }, out _, out _));
            Assert.IsFalse(CrewLink.TryCommand(new byte[1], out _, out _));
        }

        // a ping names one of the eight things on the wheel, and nobody can flood the crew with them
        [Test] public void A_Ping_Passes_The_Wire_Junk_Does_Not_And_Floods_Are_Dropped()
        {
            Assert.IsTrue(NetExtras.TryReadPing(new byte[] { 2 }, out var kind)); Assert.AreEqual(TerribleTransit.UI.PingKind.Danger, kind);
            Assert.IsFalse(NetExtras.TryReadPing(new byte[] { TerribleTransit.UI.PingWheelModel.Sectors }, out _));
            Assert.IsFalse(NetExtras.TryReadPing(new byte[0], out _));
            Assert.IsFalse(NetExtras.TryReadPing(new byte[] { 1, 1 }, out _));
            var gate = new ResyncLimiter(NetExtras.PingMinSeconds);
            Assert.IsTrue(gate.Allow(7, 10.0)); Assert.IsFalse(gate.Allow(7, 10.5)); Assert.IsTrue(gate.Allow(8, 10.5)); Assert.IsTrue(gate.Allow(7, 10.9));
        }

        // a client's tutorial waits for its station action to have worked, and only the host knows that it did
        [Test] public void The_Host_Answers_A_Clients_Action_Whether_It_Worked_Or_Not()
        {
            Assert.IsTrue(CrewLink.TryAnswer(TerribleTransit.Contracts.Result.Ok, StationId.Conductor, out var notice));
            Assert.AreEqual(NetNoticeCode.ActionDone, notice.Code); Assert.AreEqual((byte)StationId.Conductor, notice.Station);
            Assert.IsTrue(NetNotice.TryDecode(notice.Encode(), out _));
            Assert.IsTrue(CrewLink.TryAnswer(TerribleTransit.Contracts.Result.Fail(TerribleTransit.Contracts.ErrorCode.InvalidState, "no"), StationId.Mechanic, out notice));
            Assert.AreEqual(NetNoticeCode.ActionFailed, notice.Code);
            Assert.IsFalse(CrewLink.TryAnswer(null, StationId.Mechanic, out _), "nothing was done");
            Assert.IsFalse(CrewLink.TryAnswer(TerribleTransit.Contracts.Result.Ok, null, out _), "nobody at a station");
        }

        [Test] public void Frames_Have_A_Size_Limit_Both_Ways()
        {
            var framed = NetExtras.Frame(NetExtras.Looks, 513, new byte[] { 1, 2 });
            Assert.IsTrue(NetExtras.TryUnframe(framed, out var tag, out var number, out var body));
            Assert.AreEqual(NetExtras.Looks, tag); Assert.AreEqual(513, number); CollectionAssert.AreEqual(new byte[] { 1, 2 }, body);
            Assert.IsFalse(NetExtras.TryUnframe(new byte[2], out _, out _, out _));
            Assert.IsFalse(NetExtras.TryUnframe(new byte[300], out _, out _, out _));
            Assert.IsFalse(NetExtras.TryUnframe(null, out _, out _, out _));
        }

        [Test] public void Out_Of_Order_Messages_Are_Dropped_Per_Stream()
        {
            var gate = new SequenceGate();
            Assert.IsTrue(gate.Accept(1, 65534)); Assert.IsFalse(gate.Accept(1, 65534)); Assert.IsFalse(gate.Accept(1, 65000));
            Assert.IsTrue(gate.Accept(1, 2), "the counter wraps");
            Assert.IsTrue(gate.Accept(2, 1));
            gate.Reset(); Assert.IsTrue(gate.Accept(1, 1));
        }

        [Test] public void A_Taken_Seat_Is_Only_Swapped_When_Its_Holder_Agrees_In_Time()
        {
            var desk = new SwapDesk();
            Assert.AreEqual(SwapDesk.Answer.Asked, desk.Ask(1, 2, 0));
            Assert.AreEqual(SwapDesk.Answer.AlreadyAsked, desk.Ask(1, 2, 1));
            Assert.AreEqual(1UL, desk.Agree(2, 5));
            Assert.AreEqual(0UL, desk.Agree(2, 5), "one request, one swap");
            desk.Ask(1, 2, 10);
            Assert.AreEqual(SwapDesk.Answer.Swap, desk.Ask(2, 1, 12), "asking for the asker's seat is agreeing");
            desk.Ask(1, 2, 20);
            Assert.AreEqual(0UL, desk.Agree(2, 20 + SwapDesk.ExpirySeconds + 1), "too late");
            desk.Ask(1, 2, 100); desk.Forget(1);
            Assert.AreEqual(0UL, desk.Agree(2, 101));
            desk.Ask(1, 2, 100); desk.Forget(2);
            Assert.AreEqual(0UL, desk.Agree(2, 101));
        }
    }
}
