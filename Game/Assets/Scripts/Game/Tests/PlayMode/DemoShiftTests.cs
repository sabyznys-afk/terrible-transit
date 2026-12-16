using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Passengers;
using TerribleTransit.Stations;

namespace TerribleTransit.Game.PlayModeTests
{
    public class DemoShiftTests
    {
        static readonly float[] Stops = { 100f, 300f, 500f };
        static void Hold(DemoShift s, float at, float speed, float seconds) { for (float t = 0; t < seconds; t += 0.1f) s.Tick(0.1f, at, speed, null); }

        static int Boarded(DemoShift s) => s.Sim.Agents.Count;

        [Test] public void Halting_At_A_Stop_Opens_The_Door_Boards_One_By_One_And_Collects_Fares()
        {
            var s = new DemoShift(Stops); int waiting = s.Waiting(0).Count;
            Assert.That(waiting, Is.InRange(DemoShift.MinWaiting, DemoShift.MaxWaiting));
            s.Tick(0.1f, 100f, 0f, null); Assert.AreEqual(0, s.DockedStop); Assert.AreEqual(DoorState.Opening, s.Door.State); Assert.AreEqual(0, s.Aboard, "door first");
            Hold(s, 100f, 0f, 20f);
            Assert.AreEqual(waiting, Boarded(s)); Assert.AreEqual(0, s.Waiting(0).Count); Assert.AreEqual(1, s.NextStop);
            Assert.AreEqual(DoorState.Closed, s.Door.State, "automatic door closes when everybody is in");
            Assert.Greater(s.Fares, 0); Assert.LessOrEqual(s.Fares, waiting * DemoShift.Fare);
        }

        [Test] public void Driving_Past_A_Stop_Counts_It_As_Missed_And_Leaves_People_Waiting()
        {
            var s = new DemoShift(Stops); int waiting = s.Waiting(0).Count;
            Hold(s, 100f, 10f, 1f); Assert.AreEqual(0, s.Aboard, "moving bus takes nobody");
            Hold(s, 150f, 10f, 1f); Assert.AreEqual(1, s.Missed); Assert.AreEqual(waiting, s.Waiting(0).Count);
        }

        [Test] public void A_Manned_Door_Waits_For_The_Player_And_Jams_On_A_Boarder()
        {
            var s = new DemoShift(Stops);
            for (int i = 0; i < 30; i++) s.Tick(0.1f, 100f, 0f, null, doorManned: true);
            Assert.AreEqual(DoorState.Closed, s.Door.State, "nothing happens by itself"); Assert.AreEqual(0, s.Aboard);
            Assert.IsTrue(s.DoorAction(0f).IsOk);
            for (int i = 0; i < 17; i++) s.Tick(0.1f, 100f, 0f, null, doorManned: true);
            Assert.AreEqual(DoorState.Open, s.Door.State); Assert.IsTrue(s.Boarding);
            s.DoorAction(0f); s.Tick(0.1f, 100f, 0f, null, doorManned: true);
            Assert.AreEqual(DoorState.Jammed, s.Door.State);
            Assert.IsFalse(s.DoorAction(10f).IsOk, "jammed");
        }

        [Test] public void The_Doors_Cannot_Open_While_Moving()
        {
            var s = new DemoShift(Stops); Assert.IsFalse(s.DoorAction(5f).IsOk); Assert.AreEqual(DoorState.Closed, s.Door.State);
        }

        [Test] public void A_Manned_Conductor_Takes_Every_Fare_By_Button_And_Settles_Disputes()
        {
            var s = new DemoShift(Stops);
            for (int i = 0; i < 200; i++) s.Tick(0.1f, 100f, 0f, null, conductorManned: true);
            int queued = s.Conductor.Queue.Count; Assert.AreEqual(Boarded(s), queued, "nobody pays by themselves"); Assert.AreEqual(0, s.Fares);
            for (int i = 0; i < queued * 2 && s.Conductor.Queue.Count > 0; i++) s.ConductorAction();
            Assert.AreEqual(0, s.Conductor.Queue.Count); Assert.AreEqual(0, s.Conductor.Escalations); Assert.Greater(s.Fares, 0);
        }

        [Test] public void An_Unmanned_Conductor_Loses_Disputes_And_The_Passenger_Gets_Upset()
        {
            // the dispute roll is random per passenger, so try seeds until one produces a dispute
            for (ulong seed = 1; seed < 30; seed++)
            {
                var s = new DemoShift(Stops, seed); Hold(s, 100f, 0f, 40f);
                if (s.Conductor.Escalations == 0) continue;
                Assert.Less(s.Fares, Boarded(s) * DemoShift.Fare); return;
            }
            Assert.Fail("no seed produced a fare dispute");
        }

        [Test] public void At_The_Terminus_Everybody_Gets_Off()
        {
            var s = new DemoShift(Stops);
            Hold(s, 100f, 0f, 20f); Assert.IsFalse(s.Finished); Hold(s, 300f, 0f, 20f); int boarded = Boarded(s);
            Hold(s, 500f, 0f, 5f);
            Assert.AreEqual(0, s.Aboard); Assert.AreEqual(boarded, s.Delivered + s.LeftAngry); Assert.AreEqual(-1, s.NextStop); Assert.IsTrue(s.Finished);
        }

        [Test] public void Flooring_It_Overheats_The_Engine_And_The_Mechanic_Can_Cool_It()
        {
            var s = new DemoShift(Stops) { MechanicManned = true, Throttle01 = 1f };
            for (int i = 0; i < 400 && !s.Mechanic.Overheating; i++) s.Tick(0.1f, 20f, 10f, null);
            Assert.IsTrue(s.Mechanic.Overheating); Assert.Less(s.Mechanic.PowerFactor, 1f);
            Assert.IsTrue(s.MechanicAction(10f).IsOk); Assert.IsFalse(s.Mechanic.Overheating); Assert.AreEqual(1f, s.Mechanic.PowerFactor);
        }

        [Test] public void Nobody_At_The_Engine_Still_Gets_A_Blown_Fuse_Replaced_Eventually()
        {
            var s = new DemoShift(Stops) { Throttle01 = 1f };
            for (int i = 0; i < 600 && !s.Mechanic.FuseBlown; i++) s.Tick(0.1f, 20f, 10f, null);
            Assert.IsTrue(s.Mechanic.FuseBlown); s.Throttle01 = 0f;
            for (float t = 0; t < DemoShift.AutoRepairSec + 1f; t += 0.1f) s.Tick(0.1f, 20f, 10f, null);
            Assert.IsFalse(s.Mechanic.FuseBlown);
        }

        [Test] public void The_Entertainer_Cycles_The_Music_And_An_Unmanned_Radio_Just_Plays()
        {
            var s = new DemoShift(Stops); s.Tick(0.1f, 0f, 0f, null); Assert.AreEqual(EntertainerMode.Radio, s.Entertainer.Mode);
            s.EntertainerManned = true;
            s.EntertainerAction(); Assert.AreEqual(EntertainerMode.Karaoke, s.Entertainer.Mode);
            s.EntertainerAction(); Assert.AreEqual(EntertainerMode.Off, s.Entertainer.Mode);
            s.Tick(0.1f, 0f, 0f, null); Assert.AreEqual(EntertainerMode.Off, s.Entertainer.Mode, "a manned booth stays as set");
        }

        [Test] public void A_Manned_Navigator_Sees_Further_Ahead()
        {
            var s = new DemoShift(Stops);
            Assert.AreEqual(1, s.StopsAhead(0f).Count, "automatic: only the stop 100 m away");
            s.NavigatorManned = true; Assert.AreEqual(2, s.StopsAhead(0f).Count, "manned: 100 m and 300 m");
        }

        [Test] public void Boarders_Bring_Luggage_That_The_Roof_Operator_Straps_And_It_Leaves_With_Them()
        {
            for (ulong seed = 1; seed < 30; seed++)
            {
                var s = new DemoShift(Stops, seed) { RoofManned = true }; Hold(s, 100f, 0f, 20f);
                if (s.Roof.Items.Count == 0) continue;
                Assert.AreEqual(s.Roof.Items.Count, s.Unstrapped);
                while (s.StrapLuggage().IsOk) { }
                Assert.AreEqual(0, s.Unstrapped);
                Hold(s, 300f, 0f, 20f); Hold(s, 500f, 0f, 5f);
                Assert.AreEqual(0, s.Roof.Items.Count, "nobody left aboard, nothing left on the roof"); return;
            }
            Assert.Fail("no seed brought luggage");
        }

        [Test] public void A_Complaint_Can_Be_Stamped_And_Lapses_If_Nobody_Does()
        {
            for (ulong seed = 1; seed < 60; seed++)
            {
                var s = new DemoShift(Stops, seed); Hold(s, 100f, 0f, 20f);
                for (int i = 0; i < 300 && s.Complaints.Count == 0; i++) s.Tick(0.1f, 120f, DemoShift.PeeveSpeedMps + 3f, null);
                if (s.Complaints.Count == 0) continue;
                var c = s.Complaints[0]; Assert.IsTrue(c.Genuine, "the bus really was too fast");
                int before = s.Complaints.Count; Assert.IsTrue(s.Rule(true).IsOk);
                Assert.AreEqual(before - 1, s.Complaints.Count); Assert.AreEqual(1, s.Supervisor.Upheld);
                // standing still: upset passengers may still escalate and add new ones, but none outlives its time
                for (float t = 0; t < DemoShift.ComplaintSec + 1f; t += 0.1f) s.Tick(0.1f, 120f, 0f, null);
                foreach (var left in s.Complaints) Assert.Less(left.Age, DemoShift.ComplaintSec);
                for (float t = 0; t < 120f; t += 0.1f) s.Tick(0.1f, 120f, 0f, null);
                Assert.AreEqual(0, s.Complaints.Count, "everybody calmed down"); return;
            }
            Assert.Fail("no seed produced a complaint");
        }

        [Test] public void Speeding_Makes_Passengers_Angry()
        {
            var s = new DemoShift(Stops);
            Hold(s, 100f, 0f, 20f); Assert.AreEqual(0, s.Angry);
            Hold(s, 120f, DemoShift.PeeveSpeedMps + 3f, 8f);
            Assert.Greater(s.Angry + s.LeftAngry, 0);
        }

        // ---- W3-stations: C16 PA and genre, C17 fatigue and rest calls, C11 map, D06 Needs Board

        [Test] public void A_PA_Announcement_Lifts_Everyone_Aboard_Then_Cools_Down()
        {
            var s = new DemoShift(Stops) { EntertainerManned = true }; Hold(s, 100f, 0f, 20f);
            Assert.Greater(s.Aboard, 0);
            foreach (var a in s.Sim.Agents) s.Sim.AdjustMood(a.Id, -0.5f);
            var before = new System.Collections.Generic.Dictionary<int, float>(); foreach (var a in s.Sim.Agents) before[a.Id] = a.Mood;
            Assert.IsTrue(s.PaAction().IsOk); Assert.AreEqual(EntertainerMode.PA, s.Entertainer.Mode);
            foreach (var a in s.Sim.Agents) if (a.State != PassengerState.Alighted) Assert.AreEqual(before[a.Id] + DemoShift.PaMoodBoost, a.Mood, 1e-4f, "PA mood effect");
            Assert.IsFalse(s.PaAction().IsOk, "cooldown");
            Assert.IsFalse(s.GenreAction().IsOk, "no genre change on air");
            Hold(s, 100f, 0f, EntertainerLogic.PaAnnounceSec + 0.5f); Assert.AreEqual(EntertainerMode.Off, s.Entertainer.Mode, "announcement ends");
        }

        [Test] public void The_Entertainer_Picks_A_Genre_And_Matching_Taste_Gains_Mood()
        {
            var s = new DemoShift(Stops) { EntertainerManned = true };
            s.Tick(0.1f, 0f, 0f, null); s.EntertainerAction(); Assert.AreEqual(EntertainerMode.Radio, s.Entertainer.Mode);
            int g = s.Entertainer.Genre; Assert.IsTrue(s.GenreAction().IsOk); Assert.AreEqual((g + 1) % 5, s.Entertainer.Genre); Assert.AreEqual(EntertainerMode.Radio, s.Entertainer.Mode);
            Assert.Greater(s.Entertainer.MoodPerSecond(s.Entertainer.Genre, 100f, 1f), 0f);
            Assert.Less(s.Entertainer.MoodPerSecond((s.Entertainer.Genre + 1) % 5, 100f, 1f), 0f);
        }

        [Test] public void Crew_On_Stations_Tire_And_The_Supervisor_Calls_A_Rest()
        {
            var s = new DemoShift(Stops); var driver = new PlayerId(7); var door = new PlayerId(8);
            Assert.IsFalse(s.RestCallAction().IsOk, "nobody aboard to rest");
            s.SetCrew(StationId.Driver, driver); Hold(s, 0f, 0f, 30f);
            s.SetCrew(StationId.DoorOperator, door); Hold(s, 0f, 0f, 10f);
            Assert.Greater(s.Fatigue(StationId.Driver), s.Fatigue(StationId.DoorOperator)); Assert.Greater(s.Fatigue(StationId.DoorOperator), 0f);
            var board = s.CrewFatigue(); Assert.AreEqual(2, board.Count); Assert.AreEqual(StationId.Driver, board[0].Key);
            Assert.IsTrue(s.RestCallAction().IsOk); Assert.AreEqual(0f, s.Fatigue(StationId.Driver)); Assert.Greater(s.Fatigue(StationId.DoorOperator), 0f);
            Assert.IsFalse(s.RestCallAction().IsOk, "rest call cooldown");
            s.SetCrew(StationId.Driver, PlayerId.None); Assert.AreEqual(0f, s.Fatigue(StationId.Driver)); Assert.AreEqual(1, s.CrewFatigue().Count);
        }

        [Test] public void The_Navigator_Map_Has_A_Node_Per_Stop_And_Tracks_The_Bus()
        {
            var s = new DemoShift(Stops); Assert.AreEqual(Stops.Length, s.Map.Nodes.Count);
            var p = s.ProjectOnMap(200f); Assert.AreEqual(0, p.Segment); Assert.AreEqual(1, p.NextNode); Assert.AreEqual(100f, p.DistanceToNextM, 1e-3f);
            Assert.IsTrue(s.ProjectOnMap(900f).PastEnd);
        }

        [Test] public void The_Needs_Board_Shows_Each_Passenger_Aboard_With_Card_Needs()
        {
            var s = new DemoShift(Stops); Hold(s, 100f, 0f, 20f);
            var board = s.NeedsBoard(); Assert.AreEqual(s.Aboard, board.Count);
            foreach (var r in board) { Assert.AreEqual(2, r.Needs.Count, "two peeves on every demo card"); Assert.That(r.Mood, Is.InRange(0f, 1f)); }
            Hold(s, 120f, DemoShift.PeeveSpeedMps + 3f, 0.5f);
            foreach (var r in s.NeedsBoard()) Assert.Greater(r.Unmet, 0, "too fast: the speed peeve shows unmet");
        }

        sealed class KeyLoc : ILocalization { public string Language { get; set; } = "en"; public string T(string key) => key == "hud.needs.passenger_unmet" ? "{0}|{1}|{2}" : key == "hud.needs.fatigue" ? "{0}={1}" : key; }

        [Test] public void The_Hud_Formats_The_Needs_Board_From_Keys()
        {
            var s = new DemoShift(Stops); s.SetCrew(StationId.Driver, new PlayerId(3)); Hold(s, 100f, 0f, 20f);
            Hold(s, 120f, DemoShift.PeeveSpeedMps + 3f, 0.5f);
            string text = ShiftHud.NeedsBoardText(new KeyLoc(), s.CrewFatigue(), s.Supervisor.RestCooldown <= 0f, s.NeedsBoard());
            StringAssert.StartsWith("hud.needs.title", text);
            StringAssert.Contains("hud.role.driver=", text);
            StringAssert.Contains("hud.needs.rest_ready", text);
            if (s.Aboard > 0) StringAssert.Contains("needs.key.bus_speed", text);
            Assert.AreEqual("", ShiftHud.NeedsBoardText(null, null, true, null));
        }
    }
}
