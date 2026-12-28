using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Contracts.Reference;

namespace TerribleTransit.Passengers.Tests
{
    /// <summary>D04 archetype behaviour tests. All tuning numbers under test are PROVISIONAL; these tests prove the behaviours are distinct and wired, not that the tuning is right.</summary>
    public class ArchetypeBehaviourTests
    {
        sealed class FakeBus : IBusState
        {
            public Float3 Accel = Float3.Zero;
            public Float3 Position => Float3.Zero; public Float3 Velocity => Float3.Zero; public Float3 LocalAcceleration => Accel; public Float3 LocalVelocity => Float3.Zero;
            public float YawDegrees => 0f; public float SpeedKph => 0f; public BusType Type => BusType.CityBus; public string HandlingProfileId => "t";
            public uint Tick => 0; public int RouteChunk => 0; public float RouteT => 0f;
        }

        static readonly string[] Ids = { "carl", "gertrude", "zed", "brad", "stan", "sally", "chad", "karen", "ron_and_rhonda", "tina", "ian", "sid", "rita", "pete", "frank", "cathy" };

        static RuleCardData Card(string peeve = null)
        {
            var c = new RuleCardData { CardId = "t", ArchetypeId = "t" };
            if (peeve != null) c.PeeveAny.Add(RuleCardParser.ParseCondition(peeve).Value); return c;
        }
        static PassengerAgent Agent(int id, string arch, string peeve = null) => new PassengerAgent(id, arch, Card(peeve));
        static Dictionary<string, float> World(float noise = 0f, bool jam = false, bool ramp = false) => new Dictionary<string, float> { ["bus.noise"] = noise, ["bus.door_jammed"] = jam ? 1f : 0f, ["bus.ramp_deployed"] = ramp ? 1f : 0f };
        static PassengerSimulation NewSim(ulong seed = 1) => new PassengerSimulation(new BodyBudget(), seed);
        static string F(float v) => v.ToString("0.0000", CultureInfo.InvariantCulture);
        static void Run(PassengerSimulation sim, float seconds, IReadOnlyDictionary<string, float> w, IBusState bus = null) { int n = (int)(seconds * 10f); for (int i = 0; i < n; i++) sim.Step(0.1f, w, bus); }
        static PassengerAgent Get(PassengerSimulation sim, int id) { foreach (var a in sim.Agents) if (a.Id == id) return a; return null; }

        // ---------- distinctness: pairwise outcome signatures ----------

        static readonly float[] EscalateTimes = { 1f, 2.5f, 3.5f, 4.5f, 5.5f, 6.5f, 8.5f, 9.5f, 11f, 13f, 16f, 21f };

        /// <summary>Everything a strategy decides, rendered to a string, using only that strategy object (so swapping the strategy changes the string).</summary>
        static string StrategyTrace(IPassengerBehaviour b)
        {
            var sb = new StringBuilder();
            var envs = new[]
            {
                new PassengerEnvironment(0f, 0f, 0f, false, true, 5, 1, 0),        // calm, seats free
                new PassengerEnvironment(0.8f, 0f, 0.2f, false, true, 5, 1, 0),    // hard brake
                new PassengerEnvironment(0f, 90f, 0.2f, false, true, 5, 1, 0),     // loud
                new PassengerEnvironment(0f, 0f, 0.2f, true, true, 5, 1, 0),       // door jam
                new PassengerEnvironment(0f, 0f, 1f, false, true, 5, 1, 0),        // crush
                new PassengerEnvironment(0f, 0f, 0.5f, false, false, 0, 0, 0),     // no seats, no ramp
                new PassengerEnvironment(0f, 0f, 0.5f, false, true, 1, 0, 0),      // one plain seat
                new PassengerEnvironment(0f, 0f, 0.5f, false, true, 2, 0, 0),      // two seats
            };
            foreach (var e in envs)
            {
                var intent = b.GetBoardingIntent(e);
                sb.Append('|').Append(F(intent.JumpPositions)).Append(intent.NeedsRamp ? 'R' : '-').Append(intent.NeedsSeat ? 'S' : '-').Append(intent.NeedsPrioritySeat ? 'P' : '-');
                sb.Append(F(b.DisruptionMoodRate(e))).Append(',').Append(F(b.CrowdMoodRate(e))).Append(',');
                var rng = new DeterministicRng(3); for (int k = 0; k < 8; k++) sb.Append((int)b.ChooseSpot(e, rng));
                sb.Append(';'); foreach (var t in EscalateTimes) sb.Append((int)b.Escalate(0.1f, t, e));
                sb.Append(';'); for (int s = 0; s < 16; s++) sb.Append(b.WantsToAlight(s, e) ? '1' : '0');
            }
            return sb.ToString();
        }

        /// <summary>The same idea run end to end through PassengerSimulation (ramp wait, escalation events, stop alighting) for ONE passenger carrying the given strategy.</summary>
        static string SimTrace(IPassengerBehaviour b)
        {
            var sb = new StringBuilder();
            var sim = NewSim(); sim.SetLayout(4, 1, 40);
            sim.Add(new PassengerAgent(0, "probe", Card("bus.noise > 50"), b));
            float t = 0f; sim.Escalated += (id, act) => sb.Append(F(t)).Append(':').Append((int)act).Append(' ');
            var bus = new FakeBus { Accel = new Float3(0.5f * 9.81f, 0f, 0f) };
            var loud = World(90f, jam: true, ramp: false);
            for (int i = 0; i < 400; i++) { t += 0.1f; sim.Step(0.1f, loud, bus); if (i == 50) sb.Append("ramp").Append(sim.Agents[0].WaitingForRamp ? 'w' : '-').Append((int)sim.Agents[0].State).Append(' '); }
            sb.Append((int)sim.Agents[0].State).Append((int)sim.Agents[0].Spot).Append(F(sim.Agents[0].Mood)).Append(' ');
            var quiet = World(0f, ramp: true);
            var sim2 = NewSim(); sim2.SetLayout(4, 1, 40); sim2.Add(new PassengerAgent(0, "probe", Card(), b));
            Run(sim2, 4f, quiet); sb.Append((int)sim2.Agents[0].State).Append((int)sim2.Agents[0].Spot);
            for (int s = 0; s < 16; s++) if (sim2.ArriveAtStop(s, quiet) > 0) sb.Append(" stop").Append(s);
            return sb.ToString();
        }

        [Test] public void All_Sixteen_Archetypes_Are_Registered_And_Match_The_Rule_Card_File_Ids()
        {
            Assert.AreEqual(16, PassengerBehaviours.ArchetypeIds.Count);
            foreach (var id in Ids) { Assert.IsTrue(PassengerBehaviours.IsKnown(id), id); Assert.AreEqual(id, PassengerBehaviours.For(id).ArchetypeId); }
            Assert.AreSame(PassengerBehaviours.Neutral, PassengerBehaviours.For("nobody")); Assert.AreSame(PassengerBehaviours.Neutral, PassengerBehaviours.For(null));
        }

        [Test] public void Swapping_Any_Behaviour_For_Another_Changes_The_Outcome_Pairwise()
        {
            var all = new List<IPassengerBehaviour>(); foreach (var id in Ids) all.Add(PassengerBehaviours.For(id)); all.Add(PassengerBehaviours.Neutral);
            var s = new string[all.Count]; var m = new string[all.Count];
            for (int i = 0; i < all.Count; i++) { s[i] = StrategyTrace(all[i]); m[i] = SimTrace(all[i]); }
            int pairs = 0;
            for (int i = 0; i < all.Count; i++)
                for (int j = i + 1; j < all.Count; j++)
                {
                    pairs++;
                    Assert.AreNotEqual(s[i], s[j], $"strategy outcome identical: {all[i].ArchetypeId} vs {all[j].ArchetypeId}");
                    Assert.IsTrue(s[i] != s[j] || m[i] != m[j]);
                }
            UnityEngine.Debug.Log($"D04: {pairs} behaviour pairs all differ at strategy level");
            // integrated (simulation-level) traces differ for the large majority of pairs too
            int simDiff = 0; for (int i = 0; i < all.Count; i++) for (int j = i + 1; j < all.Count; j++) if (m[i] != m[j]) simDiff++;
            UnityEngine.Debug.Log($"D04: {simDiff}/{pairs} pairs also differ in the single-passenger simulation trace");
            Assert.Greater(simDiff, pairs * 3 / 4);
        }

        [Test] public void Swapped_Behaviour_Changes_The_Agent_In_The_Same_Scenario()
        {
            // identical id/card, only the strategy differs -> the single-passenger trace must differ for behaviourally opposite pairs
            Assert.AreNotEqual(SimTrace(PassengerBehaviours.For("karen")), SimTrace(PassengerBehaviours.For("cathy")));
            Assert.AreNotEqual(SimTrace(PassengerBehaviours.For("tina")), SimTrace(PassengerBehaviours.For("carl")));
            Assert.AreNotEqual(SimTrace(PassengerBehaviours.For("rita")), SimTrace(PassengerBehaviours.For("pete")));
        }

        // ---------- boarding / queue ----------

        [Test] public void Pushers_Board_Ahead_Of_The_Polite_And_Sid_Boards_Last()
        {
            var q = new List<PassengerAgent> { Agent(1, "gertrude"), Agent(2, "carl"), Agent(3, "chad"), Agent(4, "sid"), Agent(5, "brad") };
            var r = new BoardingFlow(10).RunQueue(q, 10, 1f, 1f, true, 0, new DeterministicRng(1)); Assert.IsTrue(r.IsOk, r.Detail);
            var chad = Get(q, 3); var brad = Get(q, 5); var gertrude = Get(q, 1); var carl = Get(q, 2); var sid = Get(q, 4);
            Assert.Less(chad.BoardIndex, gertrude.BoardIndex); Assert.Less(brad.BoardIndex, carl.BoardIndex); Assert.AreEqual(4, sid.BoardIndex);
            Assert.AreEqual(0, chad.BoardIndex);
        }
        static PassengerAgent Get(List<PassengerAgent> q, int id) { foreach (var a in q) if (a.Id == id) return a; return null; }

        [Test] public void Ramp_Users_Wait_For_The_Ramp_And_Do_Not_Count_As_Refused()
        {
            var q = new List<PassengerAgent> { Agent(1, "rita"), Agent(2, "pete"), Agent(3, "carl") };
            var r = new BoardingFlow(10).RunQueue(q, 10, 1f, 1f, false, 0, new DeterministicRng(1));
            Assert.AreEqual(2, r.Value.WaitingForRamp); Assert.AreEqual(1, r.Value.Boarded); Assert.AreEqual(0, r.Value.Refused);
            Assert.IsTrue(Get(q, 1).WaitingForRamp); Assert.AreEqual(-1, Get(q, 1).BoardIndex);
            var r2 = new BoardingFlow(10).RunQueue(q, 10, 1f, 1f, true, 0, new DeterministicRng(1));
            Assert.AreEqual(0, r2.Value.WaitingForRamp); Assert.AreEqual(3, r2.Value.Boarded);
        }

        [Test] public void Priority_Seat_Goes_To_Whoever_Gets_There_First_And_The_Needy_Are_Denied()
        {
            var q = new List<PassengerAgent> { Agent(1, "gertrude"), Agent(2, "chad") };       // one seat, and it is the priority seat
            var r = new BoardingFlow(1).RunQueue(q, 10, 1f, 1f, true, 1, new DeterministicRng(1)); Assert.IsTrue(r.IsOk);
            Assert.IsTrue(Get(q, 2).HoldsPrioritySeat, "pushy Chad takes it"); Assert.IsTrue(Get(q, 1).SeatDenied, "Gertrude needed it and is left standing");
            Assert.AreEqual(1, r.Value.PrioritySeated); Assert.AreEqual(1, r.Value.Standing);
        }

        [Test] public void RunQueue_Respects_Capacity_And_Keeps_Existing_Run_Semantics()
        {
            var q = new List<PassengerAgent>(); for (int i = 0; i < 6; i++) q.Add(Agent(i, "n" + i));
            var r = new BoardingFlow(2).RunQueue(q, 4, 1f, 1f, true, 0, new DeterministicRng(1));
            var plain = new BoardingFlow(2).Run(6, 4, 1f, 1f);
            Assert.AreEqual(plain.Value.Boarded, r.Value.Boarded); Assert.AreEqual(plain.Value.Refused, r.Value.Refused); Assert.AreEqual(plain.Value.Seated, r.Value.Seated); Assert.AreEqual(plain.Value.DurationSec, r.Value.DurationSec, 1e-4f);
        }

        [Test] public void Sim_Boarding_Rita_Stays_Boarding_Until_The_Ramp_Deploys_Then_Takes_The_Priority_Seat()
        {
            var sim = NewSim(); sim.SetLayout(4, 1, 40); sim.Add(Agent(1, "rita")); sim.Add(Agent(2, "carl"));
            Run(sim, 10f, World(ramp: false));
            Assert.AreEqual(PassengerState.Boarding, Get(sim, 1).State); Assert.IsTrue(Get(sim, 1).WaitingForRamp); Assert.AreNotEqual(PassengerState.Boarding, Get(sim, 2).State);
            Run(sim, 4f, World(ramp: true));
            Assert.IsTrue(Get(sim, 1).HoldsPrioritySeat); Assert.AreEqual(PassengerState.Seated, Get(sim, 1).State); Assert.AreEqual(SpotChoice.StandNearDoor, Get(sim, 2).Spot);
        }

        // ---------- disruptions ----------

        [Test] public void Hard_Brake_Hurts_Gertrude_And_Rita_But_Brad_Enjoys_It()
        {
            var sim = NewSim(); foreach (var id in new[] { "gertrude", "rita", "brad", "carl" }) sim.Add(Agent(Array.IndexOf(Ids, id), id));
            var bus = new FakeBus { Accel = new Float3(0.8f * 9.81f, 0f, 0f) }; var w = World(ramp: true);
            Run(sim, 3f, w); Run(sim, 8f, w, bus);
            Assert.AreEqual(PassengerState.Agitated, Get(sim, 1).State); Assert.AreEqual(PassengerState.Agitated, Get(sim, 12).State);
            Assert.AreNotEqual(PassengerState.Agitated, Get(sim, 3).State); Assert.Greater(Get(sim, 3).Mood, 0.9f); Assert.AreNotEqual(PassengerState.Agitated, Get(sim, 0).State);
        }

        [Test] public void Lurch_Is_Read_From_IBusState_And_Is_Horizontal_Only()
        {
            var up = PassengerEnvironment.Build(World(), new FakeBus { Accel = new Float3(0f, 9.81f * 3f, 0f) }, 0f, 1, 0, 0);
            var side = PassengerEnvironment.Build(World(), new FakeBus { Accel = new Float3(9.81f, 0f, 0f) }, 0f, 1, 0, 0);
            Assert.AreEqual(0f, up.LurchG, 1e-5f); Assert.AreEqual(1f, side.LurchG, 1e-4f);
        }

        [Test] public void Noise_Wakes_Sally_And_Pete_But_Cathy_Does_Not_Care()
        {
            var sim = NewSim(); sim.Add(Agent(1, "sally")); sim.Add(Agent(2, "pete")); sim.Add(Agent(3, "cathy")); var w = World(95f, ramp: true);
            Run(sim, 12f, w);
            Assert.AreEqual(PassengerState.Agitated, Get(sim, 1).State); Assert.AreEqual(PassengerState.Agitated, Get(sim, 2).State); Assert.AreNotEqual(PassengerState.Agitated, Get(sim, 3).State);
        }

        [Test] public void Door_Jam_Makes_Tina_Bolt_While_Carl_Stays()
        {
            var sim = NewSim(); sim.Add(Agent(1, "tina", "bus.door_jammed > 0.5")); sim.Add(Agent(2, "carl", "bus.door_jammed > 0.5"));
            var seen = new List<EscalationAction>(); sim.Escalated += (id, a) => { if (id == 1) seen.Add(a); };
            Run(sim, 20f, World(jam: true));
            Assert.AreEqual(PassengerState.Alighted, Get(sim, 1).State); CollectionAssert.Contains(seen, EscalationAction.LeaveEarly); Assert.AreNotEqual(PassengerState.Alighted, Get(sim, 2).State);
        }

        // ---------- patience / escalation ----------

        [Test] public void Angry_Passengers_Escalate_Differently()
        {
            var sim = NewSim(); foreach (var id in new[] { "karen", "carl", "sid", "cathy", "stan" }) sim.Add(Agent(Array.IndexOf(Ids, id), id, "bus.noise > 50"));
            var log = new Dictionary<int, List<EscalationAction>>(); sim.Escalated += (id, a) => { if (!log.ContainsKey(id)) log[id] = new List<EscalationAction>(); log[id].Add(a); };
            Run(sim, 40f, World(90f));
            int karen = 7, carl = 0, sid = 11, cathy = 15, stan = 4;
            CollectionAssert.AreEqual(new[] { EscalationAction.Complain, EscalationAction.CallSupervisor }, log[karen]);
            CollectionAssert.AreEqual(new[] { EscalationAction.Complain }, log[carl]);
            CollectionAssert.AreEqual(new[] { EscalationAction.BlockDoor }, log[sid]);
            CollectionAssert.AreEqual(new[] { EscalationAction.CallSupervisor }, log[stan]);
            Assert.IsFalse(log.ContainsKey(cathy), "Cathy never escalates");
            Assert.AreEqual(2, sim.SupervisorCalls); Assert.AreEqual(1, sim.DoorBlockers); Assert.IsTrue(Get(sim, sid).BlockingDoor); Assert.AreEqual(1, Get(sim, carl).ComplaintCount);
        }

        [Test] public void Escalation_Timing_Differs_Chad_Blocks_Before_Brad()
        {
            var sim = NewSim(); sim.Add(Agent(6, "chad", "bus.noise > 50")); sim.Add(Agent(3, "brad", "bus.noise > 50"));
            float t = 0f; float chadAt = -1f, bradAt = -1f; sim.Escalated += (id, a) => { if (a == EscalationAction.BlockDoor) { if (id == 6) chadAt = t; else bradAt = t; } };
            var w = World(90f); for (int i = 0; i < 400; i++) { t += 0.1f; sim.Step(0.1f, w); }
            Assert.Greater(chadAt, 0f); Assert.Greater(bradAt, chadAt + 5f);
        }

        [Test] public void Ian_Leaves_A_Packed_Bus_Early_And_Releases_Seat_And_Body_Slot()
        {
            var budget = new BodyBudget(); var sim = new PassengerSimulation(budget, 1); sim.SetLayout(20, 0, 10);
            sim.Add(Agent(1, "ian", "bus.noise > 50")); for (int i = 2; i <= 10; i++) sim.Add(Agent(i, "carl"));
            Run(sim, 20f, World(90f));
            Assert.AreEqual(PassengerState.Alighted, Get(sim, 1).State); Assert.IsFalse(Get(sim, 1).IsActive); Assert.AreEqual(0, budget.Count(BodyKind.ActivePassenger));
            Assert.AreNotEqual(PassengerState.Alighted, Get(sim, 2).State);
        }

        // ---------- crowd, seat choice, stops ----------

        [Test] public void Crowd_Interaction_Signs_Differ()
        {
            var crush = new PassengerEnvironment(0f, 0f, 1f, false, true, 0, 0, 0);
            Assert.Less(PassengerBehaviours.For("zed").CrowdMoodRate(crush), 0f); Assert.Less(PassengerBehaviours.For("ian").CrowdMoodRate(crush), PassengerBehaviours.For("zed").CrowdMoodRate(crush));
            Assert.Greater(PassengerBehaviours.For("brad").CrowdMoodRate(crush), 0f); Assert.Greater(PassengerBehaviours.For("cathy").CrowdMoodRate(crush), 0f);
            Assert.AreEqual(0f, PassengerBehaviours.Neutral.CrowdMoodRate(crush));
        }

        [Test] public void Seat_Versus_Standing_Choice()
        {
            var sim = NewSim(); sim.SetLayout(10, 2, 40); sim.Add(Agent(1, "carl")); sim.Add(Agent(2, "ian")); sim.Add(Agent(3, "gertrude")); sim.Add(Agent(4, "ron_and_rhonda")); sim.Add(Agent(5, "pete")); sim.Add(Agent(6, "sid"));
            Run(sim, 3f, World(ramp: true));
            Assert.AreEqual(SpotChoice.StandNearDoor, Get(sim, 1).Spot); Assert.AreEqual(SpotChoice.StandRear, Get(sim, 2).Spot); Assert.AreEqual(SpotChoice.PrioritySeat, Get(sim, 3).Spot);
            Assert.AreEqual(SpotChoice.Seat, Get(sim, 4).Spot); Assert.AreEqual(SpotChoice.StandMid, Get(sim, 5).Spot); Assert.AreEqual(SpotChoice.StandMid, Get(sim, 6).Spot);
            Assert.AreEqual(PassengerState.Standing, Get(sim, 1).State); Assert.AreEqual(PassengerState.Seated, Get(sim, 3).State);
        }

        [Test] public void Needy_Passenger_Left_Standing_Loses_Mood()
        {
            var sim = NewSim(); sim.SetLayout(0, 0, 40); sim.Add(Agent(1, "stan")); sim.Add(Agent(2, "carl")); Run(sim, 2.5f, World());
            Assert.IsTrue(Get(sim, 1).SeatDenied); Assert.IsFalse(Get(sim, 2).SeatDenied); Assert.Less(Get(sim, 1).Mood, Get(sim, 2).Mood - 0.2f);
        }

        [Test] public void Passengers_Alight_At_Their_Preferred_Stop_And_Sally_Oversleeps_When_Quiet()
        {
            var sim = NewSim(); sim.Add(Agent(1, "carl")); sim.Add(Agent(2, "gertrude")); sim.Add(Agent(3, "sally")); sim.Add(Agent(4, "karen")); var quiet = World();
            Run(sim, 3f, quiet);
            Assert.AreEqual(0, sim.ArriveAtStop(0, quiet)); Assert.AreEqual(1, sim.ArriveAtStop(3, quiet)); Assert.AreEqual(PassengerState.Alighted, Get(sim, 1).State); Assert.AreNotEqual(PassengerState.Alighted, Get(sim, 2).State);
            Assert.AreEqual(1, sim.ArriveAtStop(5, quiet)); Assert.AreEqual(PassengerState.Alighted, Get(sim, 2).State);
            Assert.AreEqual(0, sim.ArriveAtStop(6, quiet)); Assert.AreNotEqual(PassengerState.Alighted, Get(sim, 3).State);
            Assert.AreEqual(1, sim.ArriveAtStop(7, quiet)); Assert.AreEqual(PassengerState.Alighted, Get(sim, 3).State);
            var sim2 = NewSim(); sim2.Add(Agent(3, "sally")); Run(sim2, 3f, World(60f)); Assert.AreEqual(1, sim2.ArriveAtStop(6, World(60f)));
            Assert.AreEqual(0, sim.ArriveAtStop(-1, quiet));
        }

        // ---------- destinations: always ahead of where they got on ----------

        [Test] public void A_Destination_Is_Always_Ahead_Of_Where_The_Rider_Boards()
        {
            foreach (var id in Ids)
            {
                int preferred = PassengerBehaviours.For(id).PreferredStop; if (preferred < 0) continue;
                for (int stops = 2; stops <= 24; stops++)
                    for (int board = 0; board < stops - 1; board++)
                        Assert.That(PassengerBehaviours.DestinationFor(preferred, board, stops), Is.InRange(board + 1, stops - 1), $"{id} boards at {board} of {stops}");
            }
        }

        [Test] public void A_Preferred_Stop_Still_Ahead_Is_Kept_And_One_Behind_Becomes_The_Length_Of_The_Trip()
        {
            Assert.AreEqual(3, PassengerBehaviours.DestinationFor(3, 0, 16));
            Assert.AreEqual(3, PassengerBehaviours.DestinationFor(3, 2, 16));
            Assert.AreEqual(6, PassengerBehaviours.DestinationFor(3, 3, 16), "boards at the stop itself: rides three stops");
            Assert.AreEqual(8, PassengerBehaviours.DestinationFor(3, 5, 16));
            Assert.AreEqual(5, PassengerBehaviours.DestinationFor(10, 1, 6), "beyond the line: to the end of it");
            Assert.AreEqual(14, PassengerBehaviours.DestinationFor(5, 13, 16), "fewer stops left than the trip: counted round those left");
            Assert.AreEqual(-1, PassengerBehaviours.DestinationFor(-1, 5, 16), "no stop of their own");
        }

        [Test] public void A_Rider_Gets_Off_At_Their_Own_Destination_Instead_Of_The_Archetypes_Stop()
        {
            var sim = NewSim(); var carl = Agent(1, "carl"); var sally = Agent(2, "sally");
            carl.Destination = 9; sally.Destination = 9; sim.Add(carl); sim.Add(sally); var quiet = World();
            Run(sim, 3f, quiet);
            Assert.AreEqual(0, sim.ArriveAtStop(3, quiet), "Carl is bound for 9, not 3");
            Assert.AreEqual(0, sim.ArriveAtStop(7, quiet), "Sally is bound for 9 too, not 6 or 7");
            Assert.AreEqual(1, sim.ArriveAtStop(9, quiet)); Assert.AreEqual(PassengerState.Alighted, carl.State);
            Assert.AreEqual(1, sim.ArriveAtStop(10, quiet), "Sally still oversleeps by one stop when it is quiet");
        }

        // ---------- determinism / invalid input / stress ----------

        static PassengerSimulation Mixed(int n, ulong seed)
        {
            var sim = NewSim(seed); sim.SetLayout(12, 2, 30);
            for (int i = 0; i < n; i++) sim.Add(Agent(i, Ids[i % 16], "bus.noise > 55"));
            return sim;
        }
        static string Digest(PassengerSimulation sim) { var sb = new StringBuilder(); foreach (var a in sim.Agents) sb.Append(a.Id).Append((int)a.State).Append((int)a.Spot).Append((int)a.Escalation).Append(F(a.Mood)).Append(';'); return sb.Append(sim.SupervisorCalls).ToString(); }
        static string RunMixed(ulong seed, int steps)
        {
            var sim = Mixed(40, seed); var bus = new FakeBus(); var log = new StringBuilder(); sim.Escalated += (id, a) => log.Append(id).Append(':').Append((int)a).Append(',');
            for (int i = 0; i < steps; i++)
            {
                bus.Accel = new Float3(((i / 50) % 3) * 4f, 0f, 0f); var w = World(40f + (i / 80 % 4) * 20f, jam: (i / 200) % 2 == 1, ramp: i > 100);
                sim.Step(0.1f, w, bus); if (i % 150 == 149) sim.ArriveAtStop((i / 150) % 15, w, bus);
            }
            return Digest(sim) + "|" + log;
        }

        [Test] public void Same_Seed_Gives_Identical_Run_And_A_Different_Seed_Differs()
        {
            string a = RunMixed(5, 800), b = RunMixed(5, 800), c = RunMixed(6, 800);
            Assert.AreEqual(a, b); Assert.AreNotEqual(a, c, "seed must reach Zed/Brad spot choices");
        }

        [Test] public void Nan_And_Infinity_Inputs_Never_Corrupt_State()
        {
            var sim = Mixed(32, 1); var bus = new FakeBus { Accel = new Float3(float.NaN, float.PositiveInfinity, float.NegativeInfinity) };
            var w = new Dictionary<string, float> { ["bus.noise"] = float.NaN, ["bus.door_jammed"] = float.NaN, ["bus.ramp_deployed"] = float.PositiveInfinity };
            for (int i = 0; i < 300; i++) sim.Step(0.1f, w, bus);
            sim.Step(float.NaN, w, bus); sim.Step(float.PositiveInfinity, w, bus); sim.Step(-1f, null, null); sim.Step(0.1f, null, null);
            foreach (var a in sim.Agents) { Assert.IsFalse(float.IsNaN(a.Mood) || float.IsInfinity(a.Mood)); Assert.That(a.Mood, Is.InRange(0f, 1f)); }
            var e = new PassengerEnvironment(float.NaN, float.PositiveInfinity, float.NaN, false, true, -5, -5, 0);
            Assert.AreEqual(0f, e.LurchG); Assert.AreEqual(0f, e.Noise); Assert.AreEqual(0f, e.Occupancy); Assert.AreEqual(0, e.SeatsFree);
            foreach (var id in Ids) { var b = PassengerBehaviours.For(id); Assert.IsFalse(float.IsNaN(b.DisruptionMoodRate(e)) || float.IsNaN(b.CrowdMoodRate(e)), id); b.Escalate(float.NaN, float.NaN, e); }
            Assert.IsFalse(sim.SetLayout(-1, 0, 10).IsOk); Assert.IsFalse(sim.SetLayout(2, 3, 10).IsOk); Assert.IsFalse(sim.SetLayout(2, 1, 0).IsOk); Assert.IsTrue(sim.SetLayout(2, 1, 5).IsOk);
            Assert.AreEqual(ErrorCode.InvalidArgument, new BoardingFlow(2).RunQueue(null, 1, 1f, 1f, true, 0, new DeterministicRng(1)).Code);
            Assert.AreEqual(ErrorCode.InvalidArgument, new BoardingFlow(2).RunQueue(new List<PassengerAgent> { null }, 1, 1f, 1f, true, 0, new DeterministicRng(1)).Code);
            Assert.AreEqual(ErrorCode.InvalidArgument, new BoardingFlow(2).RunQueue(new List<PassengerAgent>(), 1, 1f, 1f, true, 3, new DeterministicRng(1)).Code);
            Assert.AreEqual(ErrorCode.InvalidArgument, new BoardingFlow(2).RunQueue(new List<PassengerAgent>(), 1, float.NaN, 1f, true, 0, new DeterministicRng(1)).Code);
        }

        [Test] public void Unknown_Archetype_Id_Behaves_Like_The_Pre_D04_Passenger()
        {
            var a = Agent(1, "someone_new"); Assert.AreSame(PassengerBehaviours.Neutral, a.Behaviour);
        }

        [Test] public void Forty_Mixed_Archetype_Passengers_Step_Under_1ms_On_This_Host()
        {
            var sim = Mixed(40, 9); var bus = new FakeBus { Accel = new Float3(3f, 0f, 2f) }; var w = World(70f, jam: true, ramp: true);
            for (int i = 0; i < 600; i++) sim.Step(1f / 60f, w, bus);       // warm up
            var sw = new Stopwatch(); double worst = 0, sum = 0; const int N = 2000;
            for (int i = 0; i < N; i++) { sw.Restart(); sim.Step(1f / 60f, w, bus); sw.Stop(); double ms = sw.Elapsed.TotalMilliseconds; sum += ms; if (ms > worst) worst = ms; }
            UnityEngine.Debug.Log($"D04 benchmark (MEASURED in the Unity editor on this host, not a build; 40 mixed archetypes, behaviours active): mean {sum / N:0.0000} ms, worst {worst:0.000} ms over {N} steps");
            Assert.Less(sum / N, 1.0, "mean ms per step");
        }
    }
}
