using System;
using System.Collections.Generic;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Contracts.Reference;
using TerribleTransit.Crew;
using TerribleTransit.Net;

namespace TerribleTransit.Game.EditModeTests
{
    /// <summary>A15 on the game's own rules: the lobby's station table and the suitcases.</summary>
    public class ContestedInteractionTests
    {
        [Test] public void Lobby_Station_Asked_For_Twice_At_Once_Goes_To_One_And_The_Other_Is_Told()
        {
            var net = new LoopbackNetwork(); long now = 1_000_000; var ts = new List<LoopbackTransport>(); var crews = new List<LobbyCrew>(); var sessions = new List<SessionService>();
            void Pump() { for (int i = 0; i < 12; i++) foreach (var t in ts) t.Poll(); }
            for (int i = 0; i < 3; i++)
            {
                var t = net.CreateEndpoint(); ts.Add(t); var s = new SessionService(t, "P" + i, () => now, (ulong)(i + 1)); s.SetBuildId("b"); sessions.Add(s); crews.Add(new LobbyCrew(s));
                if (i == 0) s.CreateSession(SessionOptions.Default("co", "b")); else s.Join(sessions[0].HostAddress.ToString());
                Pump();
            }
            var told = new List<(int, StationId)>();
            for (int i = 0; i < 3; i++) { int me = i; crews[i].Denied += station => told.Add((me, station)); }
            crews[1].Pick(StationId.Conductor); crews[2].Pick(StationId.Conductor); Pump();
            ulong holder = crews[0].Picks[(int)StationId.Conductor];
            Assert.IsTrue(holder == sessions[1].LocalPlayer.Value || holder == sessions[2].LocalPlayer.Value);
            int loser = holder == sessions[1].LocalPlayer.Value ? 2 : 1;
            CollectionAssert.AreEqual(new[] { (loser, StationId.Conductor) }, told);
            foreach (var c in crews) Assert.AreEqual(holder, c.Picks[(int)StationId.Conductor]);
            told.Clear(); crews[0].Pick(StationId.Conductor); Pump();
            CollectionAssert.AreEqual(new[] { (0, StationId.Conductor) }, told, "the host is told the same way");
        }

        [Test] public void Who_Joins_During_The_Results_Sees_The_Station_Picks_Back_In_The_Lobby()
        {
            long now = 0; var net = new LoopbackNetwork();
            var ts = new List<LoopbackTransport>(); var sessions = new List<SessionService>(); var crews = new List<LobbyCrew>();
            void Pump() { for (int i = 0; i < 12; i++) foreach (var t in ts) t.Poll(); }
            void Add(int i)
            {
                var t = net.CreateEndpoint(); ts.Add(t); var s = new SessionService(t, "P" + i, () => now, (ulong)(i + 1)); s.SetBuildId("b"); sessions.Add(s); crews.Add(new LobbyCrew(s));
                if (i == 0) s.CreateSession(SessionOptions.Default("co", "b")); else s.Join(sessions[0].HostAddress.ToString());
                Pump();
            }
            Add(0); Add(1);
            crews[1].Pick(StationId.Conductor); Pump();
            sessions[0].SetReady(true); sessions[1].SetReady(true); Pump();
            Assert.IsTrue(sessions[0].StartShift(default).IsOk); Pump(); Assert.IsTrue(sessions[0].EndShift().IsOk); Pump();
            Add(2);
            Assert.IsTrue(sessions[0].ReturnToLobby().IsOk); Pump();
            Assert.AreEqual(sessions[1].LocalPlayer.Value, crews[2].Picks[(int)StationId.Conductor], "the newcomer is told who holds what");
        }

        [Test] public void Ten_Thousand_Grabs_For_The_Same_Suitcase_Never_Give_It_Two_Carriers()
        {
            var rng = new Random(77);
            for (int trial = 0; trial < 10_000; trial++)
            {
                var bags = new LooseBags(null); bags.Spawn(0f, 0f);
                var near = new CrewState { Active = true, Level = CrewLevel.Cabin, X = 0.1f, Z = 0.2f };
                ulong first = (ulong)rng.Next(1, 9), second = first % 8 + 1;
                Assert.IsTrue(bags.Grab(first, near)); Assert.IsFalse(bags.Grab(second, near));
                Assert.AreEqual(first, bags.All[0].Carrier); Assert.IsNull(bags.Carrying(second));
            }
        }
    }
}
