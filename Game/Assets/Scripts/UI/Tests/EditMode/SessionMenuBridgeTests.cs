using System;
using System.Collections.Generic;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Contracts.Reference;
using TerribleTransit.Net;

namespace TerribleTransit.UI.Tests
{
    /// <summary>A02 integration: SessionService (loopback) driving MenuFlow through SessionMenuBridge. Logic only, no real UI.</summary>
    public class SessionMenuBridgeTests
    {
        const string Build = "tt-0.1.0-test";
        sealed class Peer
        {
            public SessionService Svc; public MenuFlow Menu; public SessionMenuBridge Bridge; public LoopbackTransport T;
            public void Press(params UiAction[] a) { foreach (var x in a) Menu.Handle(x); }
        }
        sealed class Rig
        {
            public LoopbackNetwork Net = new LoopbackNetwork(); public long NowMs = 1_000_000; public List<Peer> Peers = new List<Peer>();
            public Peer Host => Peers[0];
            public Peer NewPeer(string name, string build = Build)
            {
                var t = Net.CreateEndpoint(); var s = new SessionService(t, name, () => NowMs, (ulong)((Peers.Count + 1) * 77)); s.SetBuildId(build); var m = new MenuFlow();
                var p = new Peer { Svc = s, Menu = m, T = t, Bridge = new SessionMenuBridge(m, s, new SessionOptions { MaxPlayers = 8, InviteOnly = true, CompanyId = "co", BuildId = Build }) }; Peers.Add(p); return p;
            }
            public Rig(int clients = 0) { var h = NewPeer("Host"); h.Press(UiAction.Confirm); for (int i = 0; i < clients; i++) AddClient("P" + i); }
            public Peer AddClient(string name, string build = Build)
            {
                var c = NewPeer(name, build); c.Bridge.Join(Host.Svc.HostAddress.ToString(), build); Pump(); return c;
            }
            public void Pump(int n = 12) { for (int i = 0; i < n; i++) foreach (var p in Peers) p.T.Poll(); foreach (var p in Peers) p.Bridge.Tick(); }
        }

        [Test] public void Creating_A_Session_From_Title_Opens_Lobby()
        {
            var r = new Rig(); Assert.AreEqual(SessionState.Lobby, r.Host.Svc.State); Assert.AreEqual(Screen.Lobby, r.Host.Menu.Current); Assert.AreEqual(1, r.Host.Bridge.PlayerCount); Assert.IsTrue(r.Host.Bridge.IsHost);
            r.Host.Press(UiAction.Back); Assert.AreEqual(Screen.Title, r.Host.Menu.Current); Assert.AreEqual(SessionState.None, r.Host.Svc.State, "Back from the lobby leaves the session");
        }

        [Test] public void Joining_Opens_Lobby_And_Player_Count_Updates_On_Both_Sides()
        {
            var r = new Rig(); int host = 0; r.Host.Bridge.RosterChanged += () => host++; var c = r.AddClient("A");
            Assert.AreEqual(Screen.Lobby, c.Menu.Current); Assert.AreEqual(2, c.Bridge.PlayerCount); Assert.AreEqual(2, r.Host.Bridge.PlayerCount); Assert.AreEqual(8, c.Bridge.MaxPlayers); Assert.Greater(host, 0); Assert.AreEqual(2, c.Bridge.Players.Count);
            var c2 = r.AddClient("B"); Assert.AreEqual(3, r.Host.Bridge.PlayerCount); Assert.AreEqual(3, c.Bridge.PlayerCount); c2.Press(UiAction.Back); r.Pump(); Assert.AreEqual(2, r.Host.Bridge.PlayerCount); Assert.AreEqual(Screen.Title, c2.Menu.Current);
        }

        [Test] public void Ninth_Player_Gets_The_Full_Lobby_Error_Screen_And_Back_Returns_To_Title()
        {
            var r = new Rig(7); var late = r.AddClient("late"); Assert.AreEqual(8, r.Host.Svc.PlayerCount);
            Assert.AreEqual(Screen.ConnectionError, late.Menu.Current); Assert.AreEqual(SessionMenuBridge.KeyFull, late.Bridge.StatusKey);
            late.Press(UiAction.Confirm); Assert.AreEqual(Screen.Title, late.Menu.Current);
        }

        [Test] public void Version_Mismatch_Shows_Version_Error()
        {
            var r = new Rig(); var c = r.AddClient("old", "tt-0.0.9"); Assert.AreEqual(Screen.ConnectionError, c.Menu.Current); Assert.AreEqual(SessionMenuBridge.KeyVersion, c.Bridge.StatusKey); Assert.AreEqual(1, r.Host.Svc.PlayerCount);
            c.Press(UiAction.Back); Assert.AreEqual(Screen.Title, c.Menu.Current);
        }

        [Test] public void Kicked_Shows_Error_Then_Title()
        {
            var r = new Rig(2); var v = r.Peers[1]; Assert.IsTrue(r.Host.Svc.Kick(v.Svc.LocalPlayer, "x").IsOk); r.Pump();
            Assert.AreEqual(Screen.ConnectionError, v.Menu.Current); Assert.AreEqual(SessionMenuBridge.KeyKicked, v.Bridge.StatusKey); Assert.AreEqual(SessionState.None, v.Svc.State);
            v.Press(UiAction.Confirm); Assert.AreEqual(Screen.Title, v.Menu.Current); Assert.AreEqual(Screen.Lobby, r.Peers[2].Menu.Current);
        }

        [Test] public void Host_Disconnect_Shows_HostLost_And_Leave_Returns_To_Title()
        {
            var r = new Rig(2); var c = r.Peers[1]; r.Host.Svc.Leave(LeaveReason.Local); r.Pump();
            Assert.AreEqual(SessionState.HostLost, c.Svc.State); Assert.AreEqual(Screen.HostLost, c.Menu.Current); Assert.AreEqual(SessionMenuBridge.KeyHostLost, c.Bridge.StatusKey);
            c.Press(UiAction.Down, UiAction.Confirm); Assert.AreEqual(Screen.Title, c.Menu.Current); Assert.AreEqual(SessionState.None, c.Svc.State);
            Assert.AreEqual(Screen.Title, r.Host.Menu.Current, "host called the service directly; menu falls back to Title");
        }

        [Test] public void Host_Lost_Rejoin_Without_Token_Ends_On_Error_Screen_Then_Title()
        {
            var r = new Rig(1); var c = r.Peers[1]; r.Host.Svc.Leave(LeaveReason.Local); r.Pump(); c.Press(UiAction.Confirm);
            Assert.AreEqual(Screen.ConnectionError, c.Menu.Current); Assert.AreEqual(SessionMenuBridge.KeyHostLost, c.Bridge.StatusKey); Assert.AreEqual(SessionState.None, c.Svc.State); c.Press(UiAction.Confirm); Assert.AreEqual(Screen.Title, c.Menu.Current);
        }

        [Test] public void Timeout_Offers_Rejoin_And_Rejoin_Returns_To_Lobby_With_Same_Identity()
        {
            var r = new Rig(2); var c = r.Peers[1]; var pid = c.Svc.LocalPlayer; r.Host.Svc.RejoinTokenIssued += t => { if (t.Player == pid) c.Bridge.OfferRejoin(t); };
            c.T.Disconnect(r.Host.Svc.HostAddress, DisconnectReason.TransportError); r.Pump(); c.Svc.Leave(LeaveReason.TransportError); r.Pump();
            Assert.IsTrue(c.Bridge.HasRejoinOffer); Assert.AreEqual(Screen.HostLost, c.Menu.Current); Assert.AreEqual(SessionMenuBridge.KeyTimeout, c.Bridge.StatusKey);
            c.Press(UiAction.Confirm); Assert.AreEqual(Screen.Reconnecting, c.Menu.Current); r.Pump();
            Assert.AreEqual(SessionState.Lobby, c.Svc.State); Assert.AreEqual(Screen.Lobby, c.Menu.Current); Assert.AreEqual(pid, c.Svc.LocalPlayer); Assert.AreEqual(3, r.Host.Bridge.PlayerCount); Assert.IsFalse(c.Bridge.HasRejoinOffer, "token is single use");
        }

        [Test] public void Shift_Start_Shows_InShift_And_EndShift_Shows_Results_Then_Lobby()
        {
            var r = new Rig(1); var c = r.Peers[1];
            r.Host.Press(UiAction.Confirm); c.Press(UiAction.Confirm); r.Pump();                                    // both Ready (first lobby item)
            foreach (var p in r.Host.Svc.Players) Assert.IsTrue(p.Ready);
            r.Host.Press(UiAction.Down, UiAction.Down, UiAction.Down, UiAction.Confirm); r.Pump();                  // Start shift
            Assert.AreEqual(SessionState.InShift, r.Host.Svc.State); Assert.AreEqual(Screen.InShift, r.Host.Menu.Current); Assert.AreEqual(Screen.InShift, c.Menu.Current);
            r.Host.Press(UiAction.Confirm); r.Pump();                                                               // End shift (first InShift item)
            Assert.AreEqual(Screen.Results, r.Host.Menu.Current); Assert.AreEqual(Screen.Results, c.Menu.Current);
            c.Press(UiAction.Confirm); Assert.AreEqual(Screen.Results, c.Menu.Current, "client cannot leave Results until the host does");
            r.Host.Press(UiAction.Confirm); r.Pump(); Assert.AreEqual(SessionState.Lobby, r.Host.Svc.State); Assert.AreEqual(Screen.Lobby, r.Host.Menu.Current); Assert.AreEqual(Screen.Lobby, c.Menu.Current);
        }

        // a client cannot leave Results by itself, so "play again" would be a dead button; its first item must also be harmless,
        // or the Enter pressed by habit would leave the session
        [Test] public void A_Clients_Results_Page_Says_It_Waits_And_Its_First_Item_Does_Nothing()
        {
            var defaults = new MenuFlow().ItemsOf(Screen.Results);
            CollectionAssert.AreEqual(new[] { "again", "title" }, System.Linq.Enumerable.Select(MenuFlow.NetworkResults(defaults, true), i => i.Id));
            var client = new List<MenuFlow.Item>(MenuFlow.NetworkResults(defaults, false));
            CollectionAssert.AreEqual(new[] { "waiting", "title" }, System.Linq.Enumerable.Select(client, i => i.Id));
            Assert.AreEqual("menu.results.wait_host", client[0].LabelKey);
            Assert.IsNull(client[0].Do); Assert.IsNull(client[0].Goto); Assert.IsFalse(client[0].Back);
        }

        [Test] public void Leaving_From_Any_State_Returns_To_Title()
        {
            // Lobby
            var r = new Rig(1); var c = r.Peers[1]; c.Press(UiAction.Back); Assert.AreEqual(Screen.Title, c.Menu.Current); Assert.AreEqual(SessionState.None, c.Svc.State);
            // InShift
            r = new Rig(1); c = r.Peers[1]; r.Host.Press(UiAction.Confirm); c.Press(UiAction.Confirm); r.Pump(); r.Host.Press(UiAction.Down, UiAction.Down, UiAction.Down, UiAction.Confirm); r.Pump();
            Assert.AreEqual(Screen.InShift, c.Menu.Current); c.Press(UiAction.Down, UiAction.Confirm); Assert.AreEqual(Screen.Title, c.Menu.Current); Assert.AreEqual(SessionState.None, c.Svc.State);
            // Results (host)
            r.Host.Press(UiAction.Confirm); r.Pump(); Assert.AreEqual(Screen.Results, r.Host.Menu.Current); r.Host.Press(UiAction.Down, UiAction.Confirm); Assert.AreEqual(Screen.Title, r.Host.Menu.Current); Assert.AreEqual(SessionState.None, r.Host.Svc.State);
            // Reconnecting
            r = new Rig(1); c = r.Peers[1]; c.Bridge.OfferRejoin(new RejoinToken("bogus", 0, 1, c.Svc.LocalPlayer)); c.Svc.Leave(LeaveReason.TransportError); c.Press(UiAction.Confirm); Assert.AreEqual(Screen.Reconnecting, c.Menu.Current);
            c.Press(UiAction.Confirm); Assert.AreEqual(Screen.Title, c.Menu.Current); Assert.AreEqual(SessionState.None, c.Svc.State);
            // HostLost via Bridge.Leave()
            r = new Rig(1); c = r.Peers[1]; r.Host.Svc.Leave(LeaveReason.Local); r.Pump(); Assert.AreEqual(Screen.HostLost, c.Menu.Current); c.Bridge.Leave(); Assert.AreEqual(Screen.Title, c.Menu.Current); Assert.AreEqual(SessionState.None, c.Svc.State);
        }

        static bool Allowed(SessionState st, Screen s)
        {
            switch (st)
            {
                case SessionState.Lobby: return s == Screen.Lobby || s == Screen.RouteSelect;
                case SessionState.Loading: case SessionState.InShift: return s == Screen.InShift;
                case SessionState.Results: return s == Screen.Results;
                case SessionState.Reconnecting: case SessionState.Recovering: return s == Screen.Reconnecting;
                case SessionState.HostLost: return s == Screen.HostLost;
            }
            return true;
        }

        [Test] public void Random_Session_And_Input_Fuzz_Never_Leaves_The_Menu_In_An_Invalid_State()
        {
            var r = new Rig(2); var rnd = new Random(1234); var acts = (UiAction[])Enum.GetValues(typeof(UiAction));
            for (int step = 0; step < 1500; step++)
            {
                var p = r.Peers[rnd.Next(r.Peers.Count)];
                switch (rnd.Next(12))
                {
                    case 0: case 1: case 2: case 3:
                        if (p.Svc.Role == SessionRole.Client && p.Svc.State == SessionState.None) break;          // join in flight: Play would create a second role
                        p.Menu.Handle(acts[rnd.Next(acts.Length)]); break;
                    case 4: case 5: r.Pump(4); break;
                    case 6: { var v = r.Peers[1 + rnd.Next(r.Peers.Count - 1)]; r.Host.Svc.Kick(v.Svc.LocalPlayer, "f"); break; }
                    case 7: if (p != r.Host) p.Svc.Leave(LeaveReason.TransportError); break;
                    case 8: if (p != r.Host && p.Svc.State == SessionState.None && p.Svc.Role == SessionRole.None && r.Host.Svc.State != SessionState.None) p.Bridge.Join(r.Host.Svc.HostAddress.ToString(), Build); break;
                    case 9: if (rnd.Next(2) == 0) r.Host.Svc.EndShift(); else r.Host.Svc.ReturnToLobby(); break;
                    case 10: if (p != r.Host && r.Host.Svc.LastIssuedToken.HasValue) p.Bridge.OfferRejoin(r.Host.Svc.LastIssuedToken.Value); break;
                    case 11: if (rnd.Next(25) == 0) r.Host.Svc.Leave(LeaveReason.Local); break;
                }
                r.Pump(2);
                foreach (var q in r.Peers)
                {
                    Assert.IsEmpty(q.Menu.Validate()); Assert.IsNotNull(q.Menu.Navigator.FocusedId); Assert.IsEmpty(q.Menu.Navigator.Validate());
                    var st = q.Svc.State;
                    if (st != SessionState.None && st != SessionState.Closed) Assert.IsTrue(Allowed(st, q.Menu.Current), "step " + step + ": state " + st + " but screen " + q.Menu.Current);
                    else if (!(q.Svc.Role == SessionRole.Client)) { var c = q.Menu.Current; Assert.IsFalse(c == Screen.Lobby || c == Screen.RouteSelect || c == Screen.InShift || c == Screen.Reconnecting || c == Screen.Results, "step " + step + ": no session but screen " + c); }
                }
            }
        }
    }
}
