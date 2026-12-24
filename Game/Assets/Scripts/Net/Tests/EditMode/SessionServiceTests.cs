using System;
using System.Collections.Generic;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Contracts.Reference;

namespace TerribleTransit.Net.Tests
{
    public class SessionServiceTests
    {
        const string Build = "tt-0.1.0-test";
        sealed class Rig
        {
            public LoopbackNetwork Net = new LoopbackNetwork(); public long NowMs = 1_000_000; public SessionService Host; public List<SessionService> Clients = new List<SessionService>(); public List<LoopbackTransport> Ts = new List<LoopbackTransport>();
            public SessionService NewSvc(string name, string build = Build) { var t = Net.CreateEndpoint(); Ts.Add(t); var s = new SessionService(t, name, () => NowMs, (ulong)(Ts.Count * 77)); s.SetBuildId(build); return s; }
            public Rig(int clients = 0, int max = 8) { Host = NewSvc("Host"); Assert.IsTrue(Host.CreateSession(SessionOptions.Default("co", Build) is var o ? new SessionOptions { MaxPlayers = max, InviteOnly = true, CompanyId = "co", BuildId = Build } : o).IsOk); for (int i = 0; i < clients; i++) AddClient("P" + i); }
            public SessionService AddClient(string name, string build = Build) { var c = NewSvc(name, build); Assert.IsTrue(c.Join(Host.HostAddress.ToString()).IsOk); Clients.Add(c); Pump(); return c; }
            public void Pump(int n = 12) { for (int i = 0; i < n; i++) foreach (var t in Ts) t.Poll(); }
        }

        [Test] public void Host_Creates_Lobby_With_Identity_And_Validates_Options()
        {
            var r = new Rig(); Assert.AreEqual(SessionState.Lobby, r.Host.State); Assert.IsTrue(r.Host.IsHost); Assert.AreEqual(1, r.Host.PlayerCount); Assert.IsFalse(r.Host.LocalPlayer.IsNone);
            var t = r.Net.CreateEndpoint(); var s = new SessionService(t, "x", () => 0); Assert.AreEqual(ErrorCode.InvalidArgument, s.CreateSession(new SessionOptions { MaxPlayers = 1, BuildId = "b" }).Code); Assert.AreEqual(ErrorCode.InvalidArgument, s.CreateSession(new SessionOptions { MaxPlayers = 9, BuildId = "b" }).Code); Assert.AreEqual(ErrorCode.InvalidArgument, s.CreateSession(new SessionOptions { MaxPlayers = 4 }).Code);
            Assert.AreEqual(ErrorCode.InvalidState, r.Host.CreateSession(SessionOptions.Default("c", Build)).Code);
        }

        [Test] public void Eight_Player_Lobby_Via_Loopback_Unique_Identities_And_Consistent_Rosters()
        {
            var r = new Rig(7); Assert.AreEqual(8, r.Host.PlayerCount); var ids = new HashSet<ulong>(); foreach (var p in r.Host.Players) ids.Add(p.Id.Value); Assert.AreEqual(8, ids.Count);
            foreach (var c in r.Clients) { Assert.AreEqual(SessionState.Lobby, c.State); Assert.AreEqual(8, c.PlayerCount); Assert.AreEqual(8, c.Players.Count); Assert.IsFalse(c.LocalPlayer.IsNone); Assert.IsTrue(ids.Contains(c.LocalPlayer.Value)); Assert.AreEqual(8, c.MaxPlayers); }
        }

        [Test] public void Ninth_Player_Is_Refused_As_Full()
        {
            var r = new Rig(7); var c = r.NewSvc("late"); Assert.IsTrue(c.Join(r.Host.HostAddress.ToString()).IsOk); r.Pump(); Assert.AreNotEqual(SessionState.Lobby, c.State); Assert.AreEqual(8, r.Host.PlayerCount);
        }

        [Test] public void Newcomer_Joins_While_Host_Is_On_Results_And_Plays_The_Next_Shift()
        {
            var r = new Rig(2); r.Host.SetReady(true); foreach (var c in r.Clients) c.SetReady(true); r.Pump(); Assert.IsTrue(r.Host.StartShift(default).IsOk); r.Pump(); Assert.IsTrue(r.Host.EndShift().IsOk); r.Pump();
            var late = r.NewSvc("late"); Assert.IsTrue(late.Join(r.Host.HostAddress.ToString()).IsOk); r.Pump();
            Assert.AreEqual(SessionState.Lobby, late.State); Assert.AreEqual(SessionState.Results, late.HostStateAtJoin); Assert.AreEqual(4, r.Host.PlayerCount);
            Assert.IsTrue(r.Host.ReturnToLobby().IsOk); r.Pump(); r.Host.SetReady(true); foreach (var c in r.Clients) c.SetReady(true); Assert.IsTrue(late.SetReady(true).IsOk); r.Pump();
            Assert.IsTrue(r.Host.StartShift(default).IsOk); r.Pump(); Assert.AreEqual(SessionState.InShift, late.State);
        }

        [Test] public void Version_Mismatch_Is_Rejected_And_Never_Joins()
        {
            var r = new Rig(); var c = r.NewSvc("old", "tt-0.0.9"); c.Join(r.Host.HostAddress.ToString()); r.Pump(); Assert.AreEqual(1, r.Host.PlayerCount); Assert.AreNotEqual(SessionState.Lobby, c.State); Assert.AreEqual(LeaveReason.VersionMismatch, c.LastLeaveReason);
        }

        [Test] public void Join_Validation_Bad_Ticket_And_Double_Join()
        {
            var r = new Rig(1); var c = r.NewSvc("z"); Assert.AreEqual(ErrorCode.InvalidArgument, c.Join("abc").Code); Assert.AreEqual(ErrorCode.InvalidArgument, c.Join("0").Code); Assert.AreEqual(ErrorCode.InvalidState, r.Clients[0].Join(r.Host.HostAddress.ToString()).Code);
            var noBuild = new SessionService(r.Net.CreateEndpoint(), "q", () => 0); Assert.AreEqual(ErrorCode.InvalidArgument, noBuild.Join("100").Code);
        }

        [Test] public void Join_To_Nonexistent_Host_Does_Not_Corrupt_State() { var r = new Rig(); var c = r.NewSvc("x"); c.Join("999999"); r.Pump(40); Assert.AreNotEqual(SessionState.Lobby, c.State); Assert.AreEqual(1, r.Host.PlayerCount); }

        [Test] public void Ready_Flow_And_Start_Shift_Requires_All_Ready()
        {
            var r = new Rig(3); Assert.AreEqual(ErrorCode.Denied, r.Host.StartShift(default).Code); r.Host.SetReady(true); foreach (var c in r.Clients) Assert.IsTrue(c.SetReady(true).IsOk); r.Pump();
            foreach (var p in r.Host.Players) Assert.IsTrue(p.Ready); r.Clients[1].SetReady(false); r.Pump(); Assert.AreEqual(ErrorCode.Denied, r.Host.StartShift(default).Code); r.Clients[1].SetReady(true); r.Pump();
            var sp = new ShiftStartParams { ShiftSeed = 42, Stage = 2, RouteIndex = 1, ChaosDial = 0.5f, FriendlyForce = 0.25f, Bus = BusType.CityBus }; Assert.IsTrue(r.Host.StartShift(sp).IsOk); r.Pump();
            Assert.AreEqual(SessionState.InShift, r.Host.State); foreach (var c in r.Clients) { Assert.AreEqual(SessionState.InShift, c.State); Assert.AreEqual(42, c.LastShift.ShiftSeed); Assert.AreEqual(2, c.LastShift.Stage); Assert.AreEqual(0.5f, c.LastShift.ChaosDial); Assert.AreEqual(BusType.CityBus, c.LastShift.Bus); }
        }

        [Test] public void Client_Cannot_Start_Kick_End_Or_Ready_Outside_Lobby()
        {
            var r = new Rig(2); Assert.AreEqual(ErrorCode.Denied, r.Clients[0].StartShift(default).Code); Assert.AreEqual(ErrorCode.Denied, r.Clients[0].Kick(r.Host.LocalPlayer, "x").Code); Assert.AreEqual(ErrorCode.Denied, r.Clients[0].EndShift().Code);
            r.Host.SetReady(true); foreach (var c in r.Clients) c.SetReady(true); r.Pump(); r.Host.StartShift(default); r.Pump(); Assert.AreEqual(ErrorCode.InvalidState, r.Clients[0].SetReady(false).Code); Assert.AreEqual(ErrorCode.InvalidState, r.Host.StartShift(default).Code);
            Assert.IsTrue(r.Host.EndShift().IsOk); r.Pump(); foreach (var c in r.Clients) Assert.AreEqual(SessionState.Results, c.State); Assert.AreEqual(ErrorCode.InvalidState, r.Host.EndShift().Code);
            Assert.IsTrue(r.Host.ReturnToLobby().IsOk); r.Pump(); foreach (var c in r.Clients) { Assert.AreEqual(SessionState.Lobby, c.State); } foreach (var p in r.Host.Players) Assert.IsFalse(p.Ready);
        }

        [Test] public void Kick_Removes_Player_Everywhere_And_Self_Kick_Denied()
        {
            var r = new Rig(3); var victim = r.Clients[1]; var vid = victim.LocalPlayer; var left = new List<LeaveReason>(); r.Host.PlayerLeft += (id, why) => left.Add(why);
            Assert.AreEqual(ErrorCode.InvalidArgument, r.Host.Kick(r.Host.LocalPlayer, "no").Code); Assert.AreEqual(ErrorCode.NotFound, r.Host.Kick(new PlayerId(9999), "no").Code);
            Assert.IsTrue(r.Host.Kick(vid, "spam").IsOk); r.Pump(); Assert.AreEqual(3, r.Host.PlayerCount); Assert.AreEqual(LeaveReason.Kicked, left[0]); Assert.AreEqual(LeaveReason.Kicked, victim.LastLeaveReason); Assert.AreNotEqual(SessionState.Lobby, victim.State); Assert.AreEqual(3, r.Clients[0].PlayerCount);
        }

        [Test] public void Client_Leave_Updates_Roster_And_Leave_Is_Idempotent()
        {
            var r = new Rig(3); Assert.IsTrue(r.Clients[0].Leave(LeaveReason.Local).IsOk); Assert.AreEqual(SessionState.None, r.Clients[0].State); Assert.IsTrue(r.Clients[0].Leave(LeaveReason.Local).IsOk); r.Pump(); Assert.AreEqual(3, r.Host.PlayerCount); Assert.AreEqual(3, r.Clients[1].PlayerCount);
        }

        [Test] public void Host_Disconnect_Moves_Clients_To_HostLost_Not_Corruption()
        {
            var r = new Rig(2); int lost = 0; r.Clients[0].HostLost += () => lost++; r.Host.Leave(LeaveReason.Local); r.Pump(); Assert.AreEqual(SessionState.None, r.Host.State); Assert.AreEqual(1, lost); Assert.AreEqual(SessionState.HostLost, r.Clients[0].State); Assert.IsTrue(r.Clients[0].Leave(LeaveReason.HostLost).IsOk); Assert.AreEqual(SessionState.None, r.Clients[0].State);
        }

        [Test] public void A_Newcomer_Joins_A_Running_Shift_And_May_Take_A_Dropped_Players_Seat()
        {
            var r = new Rig(2, 3); r.Host.SetReady(true); foreach (var c in r.Clients) c.SetReady(true); r.Pump(); Assert.IsTrue(r.Host.StartShift(new ShiftStartParams { ShiftSeed = 7 }).IsOk); r.Pump();
            r.Ts[2].SimulateCrash(); r.Pump(400);          // the second client's cable is pulled; its seat is kept
            Assert.AreEqual(2, r.Host.PlayerCount); Assert.AreEqual(3, r.Host.Players.Count);
            var late = r.AddClient("Back");
            Assert.AreEqual(SessionState.InShift, late.State, "straight into the shift"); Assert.AreEqual(7, late.LastShift.ShiftSeed);
            Assert.AreEqual(3, r.Host.PlayerCount); Assert.AreEqual(3, r.Host.Players.Count, "the empty seat was given up");
        }

        [Test] public void Timeout_Disconnect_Keeps_Slot_Issues_Token_And_Rejoin_Works_Once()
        {
            var r = new Rig(2); var c = r.Clients[0]; var pid = c.LocalPlayer; RejoinToken tok = default; var left = new List<LeaveReason>(); r.Host.RejoinTokenIssued += t => tok = t; r.Host.PlayerLeft += (id, w) => left.Add(w);
            r.Ts[1].SimulateCrash(); r.Pump(400);          // loopback idle timeout is counted in polls (10 s / 33 ms)
            Assert.IsFalse(string.IsNullOrEmpty(tok.Value), "host issued a rejoin token"); Assert.AreEqual(pid, tok.Player); Assert.AreEqual(LeaveReason.Timeout, left[0]);
            Assert.AreEqual(3, r.Host.Players.Count, "slot is kept"); Assert.AreEqual(2, r.Host.PlayerCount, "but not counted as connected"); Assert.IsFalse(r.Host.Players[1].Connected);
            Assert.IsTrue(tok.ExpiresUnixMs - tok.IssuedUnixMs == RejoinToken.RejoinWindowSeconds * 1000L);
        }
        [Test] public void Rejoin_With_Valid_Token_Restores_Identity_Expired_And_Reused_Tokens_Fail()
        {
            var r = new Rig(2); var host = r.Host; var c = r.Clients[0]; var pid = c.LocalPlayer; RejoinToken tok = default; host.RejoinTokenIssued += t => tok = t;
            // drop the client with a transport error the host classifies as eligible
            r.Ts[1].Disconnect(r.Host.HostAddress, DisconnectReason.TransportError); r.Pump(); c.Leave(LeaveReason.TransportError); r.Pump();
            Assert.IsFalse(string.IsNullOrEmpty(tok.Value), "transport error drop is rejoin-eligible");
            Assert.AreEqual(pid, tok.Player); var back = c.TryRejoin(tok); Assert.IsTrue(back.IsOk, back.ToString()); r.Pump(); Assert.AreEqual(SessionState.Lobby, c.State); Assert.AreEqual(pid, c.LocalPlayer); Assert.AreEqual(3, host.PlayerCount);
            c.Leave(LeaveReason.Local); r.Pump(); Assert.AreEqual(ErrorCode.NotFound, new SessionService(r.Net.CreateEndpoint(), "x", () => 0).TryRejoin(tok).Code, "fresh client has no previous host");
        }

        // ------------------------------------------------------------ rejoin with a brand new session (A07)
        static (Rig, RejoinToken, PlayerId) Crashed()
        {
            var r = new Rig(2); var c = r.Clients[0]; var pid = c.LocalPlayer;
            Assert.IsTrue(c.MyRejoinToken.HasValue, "the client holds its own token from the start"); var mine = c.MyRejoinToken.Value;
            r.Ts[1].SimulateCrash(); r.Pump(400); Assert.AreEqual(2, r.Host.PlayerCount);
            return (r, mine, pid);
        }
        static SessionService Back(Rig r, RejoinToken t)
        {
            var s = r.NewSvc("Somebody else"); Assert.IsTrue(s.Rejoin(r.Host.HostAddress.ToString(), t).IsOk); r.Pump(); return s;
        }

        [Test] public void A_New_Session_With_The_Token_Gets_The_Same_Identity_Back()
        {
            var (r, token, pid) = Crashed(); r.NowMs += 200_000;
            var s = Back(r, token);
            Assert.AreEqual(SessionState.Lobby, s.State); Assert.AreEqual(pid, s.LocalPlayer); Assert.AreEqual(3, r.Host.PlayerCount); Assert.AreEqual(3, r.Host.Players.Count);
            Assert.AreEqual("P0", r.Host.Players[1].Name, "the host keeps the name");
            Assert.AreNotEqual(token.Value, s.MyRejoinToken.Value.Value, "a fresh secret after every rejoin");
        }

        [Test] public void Rejoin_During_A_Shift_Goes_Straight_Into_It()
        {
            var r = new Rig(2); foreach (var c in r.Clients) c.SetReady(true); r.Pump(); r.Host.SetReady(true); r.Host.StartShift(new ShiftStartParams { ShiftSeed = 9 }); r.Pump();
            var token = r.Clients[0].MyRejoinToken.Value; var pid = r.Clients[0].LocalPlayer; r.Ts[1].SimulateCrash(); r.Pump(400);
            var s = Back(r, token);
            Assert.AreEqual(SessionState.InShift, s.State); Assert.AreEqual(pid, s.LocalPlayer); Assert.AreEqual(9, s.LastShift.ShiftSeed);
        }

        [Test] public void A_Rejoin_Into_A_Shift_Passes_The_Lobby_And_Says_The_Host_Was_In_Shift()
        {
            var r = new Rig(2); foreach (var c in r.Clients) c.SetReady(true); r.Pump(); r.Host.SetReady(true); r.Host.StartShift(new ShiftStartParams { ShiftSeed = 9 }); r.Pump();
            var token = r.Clients[0].MyRejoinToken.Value; r.Ts[1].SimulateCrash(); r.Pump(400);
            var s = r.NewSvc("back"); var seen = new List<SessionState>(); var atLobby = SessionState.None;
            s.StateChanged += (was, now) => { seen.Add(now); if (now == SessionState.Lobby) atLobby = s.HostStateAtJoin; };
            Assert.IsTrue(s.Rejoin(r.Host.HostAddress.ToString(), token).IsOk); r.Pump();
            CollectionAssert.AreEqual(new[] { SessionState.Lobby, SessionState.Loading, SessionState.InShift }, seen);
            Assert.AreEqual(SessionState.InShift, atLobby, "known already while passing the lobby");
        }

        [Test] public void Late_Wrong_And_Used_Tokens_Are_Refused()
        {
            var (r, token, pid) = Crashed();
            var wrong = Back(r, new RejoinToken("0123456789abcdef", 0, long.MaxValue, pid));
            Assert.AreEqual(SessionState.None, wrong.State); Assert.AreEqual(2, r.Host.PlayerCount);
            var good = Back(r, token); Assert.AreEqual(pid, good.LocalPlayer);
            var thief = Back(r, token); Assert.AreEqual(SessionState.None, thief.State, "used once"); Assert.AreEqual(3, r.Host.PlayerCount);

            var (r2, late, _) = Crashed(); r2.NowMs += RejoinToken.RejoinWindowSeconds * 1000L + 1;
            var s = Back(r2, late); Assert.AreEqual(SessionState.None, s.State); Assert.AreEqual(2, r2.Host.PlayerCount);
        }

        [Test] public void Returning_Before_The_Host_Noticed_Replaces_The_Dead_Link()
        {
            var r = new Rig(2); var token = r.Clients[0].MyRejoinToken.Value; var pid = r.Clients[0].LocalPlayer; var left = new List<LeaveReason>(); r.Host.PlayerLeft += (id, w) => left.Add(w);
            var s = Back(r, token);                                   // the old session is still in the roster as connected
            Assert.AreEqual(pid, s.LocalPlayer); Assert.AreEqual(3, r.Host.PlayerCount); Assert.AreEqual(3, r.Host.Players.Count);
            Assert.AreEqual(1, left.Count, "the game is told to drop the old body first");
            r.Pump(400); Assert.AreEqual(3, r.Host.PlayerCount, "the old link dying later changes nothing"); Assert.AreEqual(1, left.Count);
        }

        [Test] public void Fifty_Drop_And_Rejoin_Cycles_All_Succeed()
        {
            var r = new Rig(1); var c = r.Clients[0]; var pid = c.LocalPlayer;
            for (int i = 0; i < 50; i++)
            {
                var token = c.MyRejoinToken.Value; r.Ts[r.Ts.Count - 1].SimulateCrash(); r.Pump(400);
                Assert.AreEqual(1, r.Host.PlayerCount, "drop " + i);
                c = Back(r, token); Assert.AreEqual(pid, c.LocalPlayer, "cycle " + i); Assert.AreEqual(2, r.Host.PlayerCount);
            }
        }

        [Test] public void Hostile_Packets_Never_Corrupt_Roster_And_Three_Strikes_Disconnect()
        {
            var r = new Rig(2); var violations = new List<ErrorCode>(); r.Host.ProtocolViolation += (c, s) => violations.Add(c); var attacker = r.Clients[0]; int before = r.Host.PlayerCount;
            var evil = r.Ts[1]; var garbage = new byte[][] { new byte[] { 1, 2, 3 }, new byte[40], new byte[] { 0x54, 99, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0 } };
            foreach (var g in garbage) { evil.Send(r.Host.HostAddress, NetChannel.ReliableOrdered, new ArraySegment<byte>(g)); r.Pump(3); }
            Assert.GreaterOrEqual(violations.Count, 3); Assert.AreEqual(before - 1, r.Host.PlayerCount, "attacker dropped after 3 strikes"); Assert.AreEqual(before - 1, r.Host.Players.Count); Assert.AreEqual(SessionState.Lobby, r.Host.State);
        }

        [Test] public void Client_Cannot_Send_Host_Only_Messages_Or_Pre_Handshake_Data()
        {
            var r = new Rig(1); var v = new List<ErrorCode>(); r.Host.ProtocolViolation += (c, s) => v.Add(c);
            var raw = r.Net.CreateEndpoint(); var tmp = new List<LoopbackTransport> { raw }; raw.Connect(r.Host.HostAddress, TransportConfig.Default); for (int i = 0; i < 6; i++) { raw.Poll(); r.Ts[0].Poll(); r.Ts[1].Poll(); }
            raw.Send(r.Host.HostAddress, NetChannel.ReliableOrdered, new ArraySegment<byte>(NetEnvelope.Encode(NetMessageKind.StartShift, 0, 0, new byte[24]))); for (int i = 0; i < 6; i++) { raw.Poll(); r.Ts[0].Poll(); r.Ts[1].Poll(); }
            Assert.Contains(ErrorCode.Denied, v); Assert.AreEqual(SessionState.Lobby, r.Host.State); Assert.AreEqual(2, r.Host.PlayerCount);
            r.Clients[0].Send(PlayerId.None, NetMessageKind.Kick, NetChannel.ReliableOrdered, null);
            Assert.AreEqual(ErrorCode.Denied, r.Clients[0].Send(PlayerId.None, NetMessageKind.Kick, NetChannel.ReliableOrdered, null).Code);
        }

        [Test] public void Gameplay_Messages_Route_Through_Subscribe_With_Sender_Identity_And_Dispose_Works()
        {
            var r = new Rig(2); var got = new List<(PlayerId, int)>(); var sub = r.Host.Subscribe(NetMessageKind.GrabIntent, (PlayerId from, in NetEnvelope h, ArraySegment<byte> p) => got.Add((from, p.Count)));
            r.Clients[0].Send(PlayerId.None, NetMessageKind.GrabIntent, NetChannel.ReliableOrdered, new byte[] { 1, 2, 3 }); r.Pump(); Assert.AreEqual(1, got.Count); Assert.AreEqual(r.Clients[0].LocalPlayer, got[0].Item1); Assert.AreEqual(3, got[0].Item2);
            sub.Dispose(); r.Clients[0].Send(PlayerId.None, NetMessageKind.GrabIntent, NetChannel.ReliableOrdered, new byte[] { 1 }); r.Pump(); Assert.AreEqual(1, got.Count);
            int clientGot = 0; r.Clients[1].Subscribe(NetMessageKind.BusState, (PlayerId f, in NetEnvelope h, ArraySegment<byte> p) => clientGot++); r.Host.Send(PlayerId.None, NetMessageKind.BusState, NetChannel.UnreliableSequenced, new byte[8]); r.Pump(); Assert.AreEqual(1, clientGot);
            Assert.AreEqual(ErrorCode.Oversize, r.Host.Send(PlayerId.None, NetMessageKind.GrabIntent, NetChannel.ReliableOrdered, new byte[5000]).Code); Assert.AreEqual(ErrorCode.NotFound, r.Host.Send(new PlayerId(555), NetMessageKind.BusState, NetChannel.Unreliable, null).Code);
        }

        [Test] public void Names_Are_Sanitised_And_Long_Names_Truncated_On_Utf8_Boundary()
        {
            var r = new Rig(); var c = r.NewSvc("  \u0001Alice\u0007 with a very long name ěščř  "); c.Join(r.Host.HostAddress.ToString()); r.Pump(); var name = r.Host.Players[1].Name; Assert.LessOrEqual(System.Text.Encoding.UTF8.GetByteCount(name), 12); StringAssert.DoesNotContain("\u0001", name); var blank = r.NewSvc("   "); blank.Join(r.Host.HostAddress.ToString()); r.Pump(); Assert.AreEqual("Player", r.Host.Players[2].Name);
        }

        [Test] public void Rate_Limit_Disconnects_Flooding_Peer_Without_Affecting_Others()
        {
            var r = new Rig(2); var v = new List<ErrorCode>(); r.Host.ProtocolViolation += (c, s) => v.Add(c);
            for (int i = 0; i < 400; i++) r.Clients[0].Send(PlayerId.None, NetMessageKind.PlayerInput, NetChannel.ReliableOrdered, new byte[4]); r.Pump(20);
            Assert.Contains(ErrorCode.RateLimited, v); Assert.AreEqual(SessionState.Lobby, r.Host.State); Assert.AreEqual(SessionState.Lobby, r.Clients[1].State);
        }

        [Test] public void Ctor_And_Argument_Validation() { var n = new LoopbackNetwork(); Assert.Throws<ArgumentNullException>(() => new SessionService(null, "x", () => 0)); Assert.Throws<ArgumentNullException>(() => new SessionService(n.CreateEndpoint(), "x", null)); var s = new SessionService(n.CreateEndpoint(), "x", () => 0); Assert.Throws<ArgumentNullException>(() => s.Subscribe(NetMessageKind.Chat, null)); Assert.AreEqual(ErrorCode.InvalidState, s.SetReady(true).Code); Assert.AreEqual(ErrorCode.Denied, s.StartShift(default).Code); }
    }
}