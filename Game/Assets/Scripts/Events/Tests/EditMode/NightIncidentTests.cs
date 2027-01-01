using System.Collections.Generic;
using NUnit.Framework;
using TerribleTransit.Events;
using TerribleTransit.Passengers;

namespace TerribleTransit.Events.EditModeTests
{
    /// <summary>DR-0034: the serious night incidents, their rarity, the crew scaling and the message that carries both to clients.</summary>
    public class NightIncidentTests
    {
        const float Dt = 0.1f;
        static readonly NightContext Stand = new NightContext { Stopped = true, AtStop = true };
        static readonly NightContext Drive = new NightContext();
        static readonly NightContext Rough = new NightContext { Jolt = 4f };

        static NightIncident Make(NightKind kind, NightScenario scenario = NightScenario.None) => new NightIncident(kind, scenario, 7);

        static void Run(NightIncident i, float seconds, in NightContext c)
        {
            for (float t = 0f; t < seconds && !i.Over; t += Dt) i.Step(Dt, c);
        }

        // talk, and wait until they can be talked to again
        static void Talk(NightIncident i, in NightContext c)
        {
            Assert.IsTrue(i.Do(NightAction.Calm, c), "calm refused");
            Run(i, NightIncident.TalkSeconds + Dt, c);
        }

        [Test] public void One_Saved_Halfway_Goes_On_Where_It_Was()
        {
            var i = Make(NightKind.Medical);
            Assert.IsTrue(i.Do(NightAction.Ambulance, Drive));
            Run(i, 12f, Drive);
            Assert.IsTrue(NightIncident.TryLoad(i.Save(), out var again));
            CollectionAssert.AreEqual(i.Save(), again.Save());
            Run(i, 60f, Stand); Run(again, 60f, Stand);
            Assert.AreEqual(NightEnding.Ambulance, again.Ending);
            Assert.AreEqual(i.Outcome, again.Outcome);
            var bytes = i.Save(); bytes[1] = 9;
            Assert.IsFalse(NightIncident.TryLoad(bytes, out _), "a kind that does not exist");
            Assert.IsFalse(NightIncident.TryLoad(new byte[] { 1, 0 }, out _), "cut off");
        }

        [Test] public void An_Aggressive_Passenger_Is_Talked_Down()
        {
            var i = Make(NightKind.Aggressive);
            Talk(i, Stand);
            Assert.IsFalse(i.Over, "one talk is not enough");
            Talk(i, Stand);
            Assert.AreEqual(NightEnding.Calmed, i.Ending);
            Assert.AreEqual(NightOutcome.Resolved, i.Outcome);
            Assert.AreEqual(NightIncident.ReputationGood, i.ReputationChange);
        }

        [Test] public void Ignored_Aggression_Hurts_Somebody_Unless_The_Others_Are_Kept_Clear()
        {
            var alone = Make(NightKind.Aggressive);
            Run(alone, 200f, Drive);
            Assert.AreEqual(NightEnding.Harm, alone.Ending);
            Assert.AreEqual(NightOutcome.PassengerHurt | NightOutcome.VehicleDamaged, alone.Outcome);
            Assert.AreEqual(NightIncident.ReputationHurt, alone.ReputationChange);

            var kept = Make(NightKind.Aggressive);
            for (float t = 0f; t < 200f && !kept.Over; t += Dt)
            {
                kept.Do(NightAction.Protect, Drive);
                kept.Step(Dt, Drive);
            }
            Assert.AreEqual(NightEnding.Harm, kept.Ending);
            Assert.AreEqual(NightOutcome.None, kept.Outcome & NightOutcome.PassengerHurt);
        }

        [Test] public void Police_Board_Only_A_Standing_Bus_And_Sooner_At_A_Stop()
        {
            var i = Make(NightKind.Aggressive);
            i.Do(NightAction.Police, Drive);
            Run(i, NightIncident.PoliceSeconds + 2f, Drive);
            Assert.IsFalse(i.Over, "they wait for the bus");
            Assert.AreEqual(0f, i.PoliceLeft);
            i.Step(Dt, Stand);
            Assert.AreEqual(NightEnding.Police, i.Ending);
            Assert.AreNotEqual(NightOutcome.None, i.Outcome & NightOutcome.PoliceCalled);
            Assert.AreNotEqual(NightOutcome.None, i.Outcome & NightOutcome.Resolved);

            var atStop = Make(NightKind.Aggressive);
            atStop.Do(NightAction.Police, Stand);
            Run(atStop, NightIncident.PoliceSeconds / NightIncident.AtStopSpeedup + 1f, Stand);
            Assert.AreEqual(NightEnding.Police, atStop.Ending);
            Assert.AreNotEqual(NightOutcome.None, atStop.Outcome & NightOutcome.Delayed, "the bus stood for more than the grace");
        }

        [Test] public void Confused_Is_Not_Dangerous()
        {
            var ignored = Make(NightKind.Intoxicated, NightScenario.Confused);
            Run(ignored, 400f, Rough);
            Assert.AreEqual(NightEnding.Unanswered, ignored.Ending);
            Assert.AreEqual(NightOutcome.None, ignored.Outcome & (NightOutcome.PassengerHurt | NightOutcome.VehicleDamaged | NightOutcome.MoneyLost));

            var told = Make(NightKind.Intoxicated, NightScenario.Confused);
            Talk(told, Drive);
            Assert.AreEqual(NightEnding.Calmed, told.Ending);
        }

        [Test] public void Unsteady_Falls_When_Driven_Roughly_Then_Needs_An_Ambulance()
        {
            var smooth = Make(NightKind.Intoxicated, NightScenario.Unsteady);
            Talk(smooth, Drive);
            Assert.AreEqual(NightEnding.Calmed, smooth.Ending);

            var i = Make(NightKind.Intoxicated, NightScenario.Unsteady);
            for (int n = 0; n < 200 && (i.Flags & NightFlags.Fallen) == 0; n++) i.Step(Dt, Rough);
            Assert.AreNotEqual(NightFlags.None, i.Flags & NightFlags.Fallen);
            Assert.AreNotEqual(NightOutcome.None, i.Outcome & NightOutcome.PassengerHurt);
            Assert.IsFalse(i.Over);
            Assert.IsTrue(i.Do(NightAction.Ambulance, Stand));
            Run(i, NightIncident.AmbulanceSeconds, Stand);
            Assert.AreEqual(NightEnding.Ambulance, i.Ending);
            Assert.AreNotEqual(NightOutcome.None, i.Outcome & NightOutcome.Resolved);
        }

        [Test] public void A_Medical_Case_Needs_The_Ambulance_Not_Talk()
        {
            foreach (var kind in new[] { Make(NightKind.Medical), Make(NightKind.Intoxicated, NightScenario.Unwell) })
            {
                float before = kind.Level;
                Talk(kind, Stand);
                Assert.IsFalse(kind.Over);
                Assert.GreaterOrEqual(kind.Level, before, "talking does not make them better");
                Run(kind, 200f, Stand);
                Assert.AreEqual(NightEnding.Harm, kind.Ending);
                Assert.AreNotEqual(NightOutcome.None, kind.Outcome & NightOutcome.PassengerHurt);
            }
            var called = Make(NightKind.Medical);
            called.Do(NightAction.Ambulance, Stand);
            Run(called, NightIncident.AmbulanceSeconds, Stand);
            Assert.AreEqual(NightEnding.Ambulance, called.Ending);
            Assert.AreEqual(NightOutcome.None, called.Outcome & NightOutcome.PassengerHurt);
        }

        [Test] public void Police_Called_For_A_Medical_Case_Call_The_Ambulance()
        {
            var i = Make(NightKind.Medical);
            i.Do(NightAction.Police, Stand);
            Run(i, 100f, Stand);
            Assert.AreEqual(NightEnding.Ambulance, i.Ending);
            Assert.AreEqual(NightOutcome.PoliceCalled | NightOutcome.AmbulanceCalled, i.Outcome & (NightOutcome.PoliceCalled | NightOutcome.AmbulanceCalled));
        }

        [Test] public void Dispatch_Gets_The_Services_There_Sooner()
        {
            var i = Make(NightKind.Medical);
            i.Do(NightAction.Dispatch, Stand);
            i.Do(NightAction.Ambulance, Stand);
            Assert.AreEqual(NightIncident.AmbulanceSeconds - NightIncident.DispatchSaves, i.AmbulanceLeft, 1e-3f);
        }

        [Test] public void Robbery_Paying_Is_Safe_And_Costs_Police_Keep_The_Money()
        {
            var paid = Make(NightKind.Robbery);
            paid.Do(NightAction.Pay, Drive);
            Run(paid, 60f, Drive);
            Assert.IsFalse(paid.Over, "they get off when the bus stands");
            paid.Step(Dt, Stand);
            Assert.AreEqual(NightEnding.Paid, paid.Ending);
            Assert.AreEqual(NightOutcome.Resolved | NightOutcome.MoneyLost, paid.Outcome);
            Assert.AreEqual(0, paid.ReputationChange);

            var police = Make(NightKind.Robbery);
            police.Do(NightAction.Police, Stand);
            Run(police, 40f, Stand);
            Assert.AreEqual(NightEnding.Police, police.Ending);
            Assert.AreEqual(NightOutcome.None, police.Outcome & NightOutcome.MoneyLost);

            var ignored = Make(NightKind.Robbery);
            Run(ignored, 200f, Drive);
            Assert.AreEqual(NightEnding.Harm, ignored.Ending);
            Assert.AreEqual(NightOutcome.PassengerHurt | NightOutcome.VehicleDamaged | NightOutcome.MoneyLost, ignored.Outcome);
        }

        [Test] public void Shutting_The_Doors_On_A_Robbery_Makes_It_Worse()
        {
            var i = Make(NightKind.Robbery);
            Assert.IsFalse(i.Do(NightAction.Secure, Drive), "only a standing bus is secured");
            float before = i.Level;
            Assert.IsTrue(i.Do(NightAction.Secure, Stand));
            Assert.Greater(i.Level, before + 0.2f);
        }

        [Test] public void Somebody_Refusing_To_Leave_Gets_Off_A_Standing_Bus_After_Talk()
        {
            var i = Make(NightKind.Intoxicated, NightScenario.Refusing);
            Talk(i, Drive); Talk(i, Drive); Talk(i, Drive);
            Assert.IsFalse(i.Over);
            i.Step(Dt, Stand);
            Assert.AreEqual(NightEnding.Calmed, i.Ending);
        }

        [Test] public void The_Same_Answers_End_The_Same_Way()
        {
            NightIncident Play()
            {
                var i = Make(NightKind.Aggressive);
                Run(i, 10f, Drive);
                Talk(i, Rough);
                i.Do(NightAction.Police, Drive);
                Run(i, 40f, Drive);
                i.Step(Dt, Stand);
                return i;
            }
            var a = Play(); var b = Play();
            Assert.AreEqual(a.Ending, b.Ending); Assert.AreEqual(a.Outcome, b.Outcome); Assert.AreEqual(a.Level, b.Level);
        }

        [Test] public void Closing_Says_Whether_Anybody_Did_Anything()
        {
            var nobody = Make(NightKind.Medical);
            nobody.Close();
            Assert.AreEqual(NightEnding.Unanswered, nobody.Ending);
            var somebody = Make(NightKind.Medical);
            somebody.Do(NightAction.Ambulance, Drive);
            somebody.Close();
            Assert.AreEqual(NightEnding.Unfinished, somebody.Ending);
            Assert.IsFalse(somebody.Do(NightAction.Calm, Drive), "nothing is done to what is over");
        }

        [Test] public void Roles_Decide_Who_Can_Do_What()
        {
            var driver = new NightActor { Driver = true, Radio = true };
            var navigator = new NightActor { Radio = true };
            var walker = new NightActor { OnFoot = true, Near = true };
            Assert.IsTrue(NightIncident.MayDo(NightAction.Police, driver));
            Assert.IsTrue(NightIncident.MayDo(NightAction.Ambulance, navigator));
            Assert.IsFalse(NightIncident.MayDo(NightAction.Police, walker));
            Assert.IsTrue(NightIncident.MayDo(NightAction.Calm, walker));
            Assert.IsFalse(NightIncident.MayDo(NightAction.Calm, driver));
            Assert.IsTrue(NightIncident.MayDo(NightAction.Secure, driver));
            Assert.IsFalse(NightIncident.MayDo(NightAction.Secure, navigator));
            Assert.IsTrue(NightIncident.MayDo(NightAction.Protect, walker));
            Assert.IsTrue(NightIncident.MayDo(NightAction.Pay, driver));
        }

        static readonly int[] Aboard = { 1, 2, 3 };

        [Test] public void Serious_Incidents_Are_Night_Only_Rare_And_At_Most_One()
        {
            var kinds = new Dictionary<NightKind, int>();
            int planned = 0;
            for (int seed = 0; seed < 2000; seed++)
            {
                Assert.IsFalse(new NightPlanner(seed, false).Planned, "never by day, seed " + seed);
                var night = new NightPlanner(seed, true);
                if (!night.Planned) continue;
                planned++;
                kinds.TryGetValue(night.Kind, out int n); kinds[night.Kind] = n + 1;
                Assert.That(night.At, Is.InRange(NightPlanner.EarliestSeconds, NightPlanner.LatestSeconds));
                Assert.AreEqual(night.Kind == NightKind.Intoxicated, night.Scenario != NightScenario.None);
            }
            Assert.That(planned, Is.InRange(850, 1150), "about one night shift in two");
            Assert.AreEqual(4, kinds.Count);
            Assert.Less(kinds[NightKind.Robbery], kinds[NightKind.Intoxicated], "the robbery is the rarest thing");

            int seedWith = 0; while (!new NightPlanner(seedWith, true).Planned) seedWith++;
            var p = new NightPlanner(seedWith, true);
            int started = 0; float at = -1f;
            for (float t = 0f; t < 600f; t += 1f) if (p.Step(1f, Aboard) != null) { started++; at = t + 1f; }
            Assert.AreEqual(1, started);
            Assert.GreaterOrEqual(at, p.At);
            var empty = new NightPlanner(seedWith, true);
            Assert.IsNull(empty.Step(500f, new int[0]), "nobody aboard, nobody to be in trouble");
        }

        [Test] public void Crews_Of_One_To_Eight_Are_Paced_For_What_They_Are()
        {
            var players = new[] { 2, 2, 3, 4, 5, 6, 7, 8 };
            var help = new[] { 1f, 0.75f, 0.5f, 0.25f, 0f, 0f, 0f, 0f };
            var director = new TransitEventDirector();
            director.RegisterDefinitions(EventCatalog.Definitions(EventCatalog.All()));
            Assert.IsTrue(director.BeginShift(new TerribleTransit.Contracts.ShiftParams
                { ShiftSeed = 1, ChaosDial = 0.6f, FriendlyForce = 1f, PlayerCount = 2, Stage = 1 }).IsOk);
            for (int crew = 1; crew <= 8; crew++)
            {
                Assert.AreEqual(players[crew - 1], CrewScaling.Players(crew), "crew " + crew);
                Assert.AreEqual(help[crew - 1], CrewScaling.FriendlyForce(crew), 1e-4f, "crew " + crew);
                director.SetCrew(CrewScaling.Players(crew), CrewScaling.FriendlyForce(crew));
                Assert.AreEqual(players[crew - 1], director.Params.PlayerCount);
                Assert.AreEqual(help[crew - 1], director.Params.FriendlyForce, 1e-4f);
            }
        }

        [Test] public void The_Message_Carries_Events_The_Incident_And_The_Report()
        {
            var sent = new NightWire();
            for (int i = 0; i < NightWire.MaxEvents; i++) sent.Events.Add(new EventSight { Number = (byte)(i + 1), Instance = -i - 1, Active = i % 2 == 0, SecondsLeft = 300 });
            for (int i = 0; i < NightWire.MaxDone; i++) sent.Done.Add(new EventDone { Instance = i + 10, Number = 36, Result = EventResult.Resolved });
            var incident = Make(NightKind.Intoxicated, NightScenario.Unwell);
            incident.Do(NightAction.Ambulance, Stand);
            sent.HasNight = true; sent.Night = NightSight.Of(incident, 3);
            for (int i = 0; i < NightWire.MaxReports; i++)
                sent.Reports.Add(new NightReport { Kind = NightKind.Robbery, Ending = NightEnding.Paid, Outcome = NightOutcome.MoneyLost, Money = 60, Reputation = -10 });

            var bytes = sent.Encode();
            Assert.LessOrEqual(bytes.Length, 249, "one frame: 256 less the tag header and the stamp");
            var got = new NightWire();
            Assert.IsTrue(got.Decode(bytes));
            CollectionAssert.AreEqual(sent.Events, got.Events);
            CollectionAssert.AreEqual(sent.Done, got.Done);
            CollectionAssert.AreEqual(sent.Reports, got.Reports);
            Assert.IsTrue(got.HasNight);
            Assert.AreEqual(sent.Night, got.Night);
            Assert.AreEqual(40, got.Night.AmbulanceLeft);
            Assert.AreEqual(NightSight.NotComing, got.Night.PoliceLeft);

            Assert.AreEqual(4, new NightWire().Encode().Length, "nothing to say");
        }

        [Test] public void A_Broken_Message_Is_Refused_Whole()
        {
            var sent = new NightWire();
            sent.Events.Add(new EventSight { Number = 1, Instance = 1, SecondsLeft = 5 });
            var good = sent.Encode();
            var got = new NightWire();
            var cut = new byte[good.Length - 1]; System.Array.Copy(good, cut, cut.Length);
            Assert.IsFalse(got.Decode(cut)); Assert.IsTrue(got.IsEmpty);
            var longer = new byte[good.Length + 1]; System.Array.Copy(good, longer, good.Length);
            Assert.IsFalse(got.Decode(longer));
            var unknown = (byte[])good.Clone(); unknown[1] = 200;        // no event has this number
            Assert.IsFalse(got.Decode(unknown)); Assert.IsTrue(got.IsEmpty);
            Assert.IsFalse(got.Decode(null));
        }
    }
}
