using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Contracts.Reference;

namespace TerribleTransit.Passengers.Tests
{
    /// <summary>EX-P: segments, demand, access and reactions. The numbers under test are PROVISIONAL; these show the wiring and the direction of each effect.</summary>
    public class RiderEcosystemTests
    {
        static readonly PlaceKind[] Line = { PlaceKind.Residential, PlaceKind.School, PlaceKind.Station, PlaceKind.Business, PlaceKind.Hospital, PlaceKind.Stadium, PlaceKind.Residential };
        static readonly Dictionary<string, float> Calm = new Dictionary<string, float> { { "bus.noise", 40f }, { "bus.speed", 8f }, { "bus.lurch", 0f }, { "bus.ramp_deployed", 1f } };

        static PassengerSimulation NewSim(int seats = 24, int priority = 4)
        { var s = new PassengerSimulation(new BodyBudget(), 7UL); s.SetLayout(seats, priority, 40); return s; }

        static PassengerAgent Rider(int id, RiderSegment segment, int destination = 5, string look = null) =>
            new RiderSpec(id, segment, look ?? RiderProfiles.For(segment).Looks[0], 0, destination, JourneyReason.Errand).CreateAgent((a, i) => new RuleCardData { CardId = "t" + i, ArchetypeId = a });

        static void Run(PassengerSimulation sim, float seconds, IReadOnlyDictionary<string, float> world = null)
        { for (int i = 0; i < (int)(seconds * 10f); i++) sim.Step(0.1f, world ?? Calm); }

        [Test]
        public void EverySegmentHasARowAndOnlyKnownFigures()
        {
            Assert.AreEqual(RiderProfiles.Count, RiderProfiles.All.Count);
            for (int i = 0; i < RiderProfiles.Count; i++)
            {
                var p = RiderProfiles.All[i];
                Assert.AreEqual((RiderSegment)i, p.Segment);
                Assert.IsNotEmpty(p.Looks);
                foreach (var look in p.Looks) Assert.IsTrue(PassengerBehaviours.IsKnown(look), look);
                Assert.Greater(p.WalkSpeedMps, 0f); Assert.Greater(p.BoardFactor, 0f); Assert.Greater(p.StopPatienceSec, 0f);
            }
        }

        [Test]
        public void TheSameSeedGivesTheSameCrowd()
        {
            var ctx = DemandContext.At(8f);
            var a = RiderDemand.AtStop(42UL, ctx, Line, 0, 8f, 100);
            var b = RiderDemand.AtStop(42UL, ctx, Line, 0, 8f, 100);
            Assert.IsNotEmpty(a);
            CollectionAssert.AreEqual(a.Select(Text).ToList(), b.Select(Text).ToList());
            CollectionAssert.AreNotEqual(a.Select(Text).ToList(), RiderDemand.AtStop(43UL, ctx, Line, 0, 8f, 100).Select(Text).ToList());
        }

        static string Text(RiderSpec s) => s.Id + "," + s.Segment + "," + s.Look + "," + s.Destination + "," + s.Reason;

        [Test]
        public void DemandFollowsTimeAndPlace()
        {
            float Share(DemandContext c, PlaceKind place, RiderSegment s) { var w = RiderDemand.Weights(c, place); return w[(int)s] / w.Sum(); }
            var rush = DemandContext.At(8f); var midday = DemandContext.At(11f); var school = DemandContext.At(15.5f); var night = DemandContext.At(1f);
            Assert.Greater(Share(rush, PlaceKind.Residential, RiderSegment.OfficeWorker), Share(midday, PlaceKind.Residential, RiderSegment.OfficeWorker));
            Assert.Greater(Share(midday, PlaceKind.Residential, RiderSegment.Elderly), Share(rush, PlaceKind.Residential, RiderSegment.Elderly));
            Assert.Greater(Share(school, PlaceKind.School, RiderSegment.Student), 0.5f);
            Assert.AreEqual(0f, Share(night, PlaceKind.Residential, RiderSegment.ParentWithChild));
            Assert.Greater(Share(midday, PlaceKind.Station, RiderSegment.LuggageCarrier), Share(midday, PlaceKind.Residential, RiderSegment.LuggageCarrier));
            Assert.Less(Share(DemandContext.At(8f, DayKind.Saturday), PlaceKind.Business, RiderSegment.OfficeWorker), Share(rush, PlaceKind.Business, RiderSegment.OfficeWorker));
            Assert.AreEqual(TimeBand.Midday, DemandContext.At(8f, DayKind.Sunday).Band);
            Assert.AreEqual(TimeBand.Night, DemandContext.At(25f).Band);
            Assert.Greater(RiderDemand.CrowdFactor(rush, PlaceKind.Residential), RiderDemand.CrowdFactor(night, PlaceKind.Residential));
            var match = DemandContext.At(20f, DayKind.Saturday, SpecialEvent.Match);
            Assert.Greater(RiderDemand.CrowdFactor(match, PlaceKind.Stadium), 2f * RiderDemand.CrowdFactor(DemandContext.At(20f, DayKind.Saturday), PlaceKind.Stadium));
        }

        [Test]
        public void JourneysGoForwardAndTowardsTheRightPlaces()
        {
            var ctx = DemandContext.At(8f);
            int cyclists = 0, medical = 0, medicalAtHospital = 0;
            for (ulong seed = 1; seed <= 200; seed++)
            {
                foreach (var r in RiderDemand.AtStop(seed, ctx, Line, 2, 8f, 1)) { Assert.Greater(r.Destination, 2); Assert.Less(r.Destination, Line.Length); }
                cyclists += RiderDemand.AtStop(seed, ctx, Line, 0, 8f, 1, bikesCarried: false).Count(r => r.Segment == RiderSegment.Cyclist);
                foreach (var r in RiderDemand.AtStop(seed, DemandContext.At(11f), Line, 0, 8f, 1))
                    if (r.Reason == JourneyReason.Medical) { medical++; if (r.Destination == 4) medicalAtHospital++; }
            }
            Assert.AreEqual(0, cyclists);
            Assert.Greater(medical, 0);
            Assert.Greater((float)medicalAtHospital / medical, 0.6f);
            Assert.IsEmpty(RiderDemand.AtStop(1UL, ctx, Line, Line.Length - 1, 8f, 1), "nobody waits at the terminus");
            Assert.IsEmpty(RiderDemand.AtStop(1UL, ctx, Line, 0, float.NaN, 1));
        }

        [Test]
        public void SlowBoardersTakeLongerAndTakeTheirKindOfPlace()
        {
            var sim = NewSim();
            var commuter = Rider(1, RiderSegment.Commuter); var elderly = Rider(2, RiderSegment.Elderly);
            sim.Add(commuter); sim.Add(elderly);
            Run(sim, 2.5f);
            Assert.AreNotEqual(PassengerState.Boarding, commuter.State);
            Assert.AreEqual(PassengerState.Boarding, elderly.State);
            Run(sim, 3f);
            Assert.IsTrue(elderly.HoldsPrioritySeat);
            Assert.AreEqual("gertrude", elderly.ArchetypeId, "the figure is the archetype's");
        }

        [Test]
        public void AWheelchairUserWaitsForTheRampAndNeverStormsOff()
        {
            var sim = NewSim(); var rita = Rider(1, RiderSegment.WheelchairUser); sim.Add(rita);
            var noRamp = new Dictionary<string, float>(Calm) { ["bus.ramp_deployed"] = 0f };
            Run(sim, 5f, noRamp);
            Assert.IsTrue(rita.WaitingForRamp);
            var env = PassengerEnvironment.ForBoarding(true, 0, 0);
            foreach (var look in PassengerBehaviours.ArchetypeIds)
                for (float t = 0f; t < 60f; t += 0.5f)
                    Assert.AreNotEqual(EscalationAction.LeaveEarly, new RiderBehaviour(RiderSegment.WheelchairUser, look, 3, JourneyReason.Medical).Escalate(0.1f, t, env));
        }

        [Test]
        public void PeopleInAHurryComplainSooner()
        {
            var env = PassengerEnvironment.ForBoarding(true, 5, 1);
            float First(RiderSegment s)
            {
                var b = new RiderBehaviour(s, "carl", 3, JourneyReason.Work);
                for (float t = 0f; t < 60f; t += 0.5f) if (b.Escalate(0.1f, t, env) != EscalationAction.None) return t;
                return 60f;
            }
            Assert.Less(First(RiderSegment.InAHurry), First(RiderSegment.Commuter));
            Assert.Less(First(RiderSegment.OfficeWorker), First(RiderSegment.Student) + 0.1f);
        }

        [Test]
        public void RidersGetOffAtTheirOwnDestination()
        {
            var sim = NewSim(); var a = Rider(1, RiderSegment.Commuter, destination: 3); sim.Add(a);
            var b = Rider(2, RiderSegment.Student, destination: 4); sim.Add(b);
            Run(sim, 3f);
            Assert.AreEqual(0, sim.ArriveAtStop(2, Calm));
            Assert.AreEqual(1, sim.ArriveAtStop(3, Calm));
            Assert.AreEqual(PassengerState.Alighted, a.State);
            Assert.AreEqual(1, sim.ArriveAtStop(4, Calm));
        }

        [Test]
        public void TheQueuePutsAccessFirstAndTheUnhurriedLast()
        {
            var queue = new List<PassengerAgent> { Rider(1, RiderSegment.Tourist), Rider(2, RiderSegment.Commuter), Rider(3, RiderSegment.InAHurry, look: "carl"), Rider(4, RiderSegment.WheelchairUser) };
            var r = new BoardingFlow(24).RunQueue(queue, 10, 1f, 1f, true, 4, new DeterministicRng(1));
            Assert.IsTrue(r.IsOk);
            CollectionAssert.AreEqual(new[] { 4, 3, 2, 1 }, queue.Select(x => x.Id).ToArray());
        }

        [Test]
        public void AccessDependsOnBusStopAndRamp()
        {
            var city = BusAccess.For(BusType.CityBus); var party = BusAccess.For(BusType.PartyBus); var spaces = new SpaceLedger(city);
            var wheel = RiderProfiles.For(RiderSegment.WheelchairUser); var old = RiderProfiles.For(RiderSegment.Elderly); var bike = RiderProfiles.For(RiderSegment.Cyclist);
            var good = StopAccess.Good; var flat = new StopAccess { GapM = 0.4f }; var far = new StopAccess { RaisedKerb = true, GapM = 1.5f };
            Assert.AreEqual(AccessVerdict.NeedsRamp, AccessRules.Check(wheel, city, good, spaces, 0, 26, false));
            Assert.AreEqual(AccessVerdict.Ok, AccessRules.Check(wheel, city, good, spaces, 0, 26, true));
            Assert.AreEqual(AccessVerdict.TooFarFromKerb, AccessRules.Check(wheel, city, far, spaces, 0, 26, false));
            Assert.AreEqual(AccessVerdict.UnsuitableStop, AccessRules.Check(wheel, city, new StopAccess { GapM = 0.3f, NoPavement = true }, spaces, 0, 26, false));
            Assert.AreEqual(AccessVerdict.BayFull, AccessRules.Check(wheel, party, good, null, 0, 26, false));
            Assert.AreEqual(AccessVerdict.Ok, AccessRules.Check(old, city, good, spaces, 0, 26, false), "level boarding");
            Assert.AreEqual(AccessVerdict.NeedsRamp, AccessRules.Check(old, city, flat, spaces, 0, 26, false));
            Assert.AreEqual(AccessVerdict.NeedsHelp, AccessRules.Check(old, party, flat, null, 0, 26, false));
            Assert.AreEqual(AccessVerdict.NoBikeSpace, AccessRules.Check(bike, city, good, spaces, 0, 26, false));
            Assert.AreEqual(AccessVerdict.Ok, AccessRules.Check(bike, BusAccess.For(BusType.RegionalCoach), good, null, 0, 40, false));
            Assert.AreEqual(AccessVerdict.BusTooFull, AccessRules.Check(wheel, city, good, spaces, 26, 26, true));
        }

        [Test]
        public void TheRampTakesTimeAndHoldsTheBus()
        {
            var ramp = new RampController(BusAccess.For(BusType.CityBus));
            Assert.IsFalse(ramp.Deploy(3f).IsOk);
            Assert.IsTrue(ramp.Deploy(0f).IsOk);
            Assert.IsFalse(ramp.SafeToMove);
            ramp.Tick(RampController.PoweredSec * 0.5f, false); Assert.IsFalse(ramp.Deployed);
            ramp.Tick(RampController.PoweredSec, false); Assert.IsTrue(ramp.Deployed); Assert.AreEqual(1f, ramp.WorldValue);
            ramp.Stow(); ramp.Tick(RampController.PoweredSec, false); Assert.IsTrue(ramp.SafeToMove);

            var manual = new RampController(BusAccess.For(BusType.Minibus));
            manual.Deploy(0f); manual.Tick(60f, false); Assert.IsFalse(manual.Deployed, "a fold-out ramp needs somebody");
            manual.Tick(60f, true); Assert.IsTrue(manual.Deployed);
            Assert.IsFalse(new RampController(BusAccess.For(BusType.PartyBus)).Deploy(0f).IsOk);
        }

        [Test]
        public void APramGivesWayToAWheelchair()
        {
            var spaces = new SpaceLedger(BusAccess.For(BusType.CityBus));
            Assert.IsTrue(spaces.Reserve(1, SpaceNeed.Pram, out _).IsOk);
            Assert.IsFalse(spaces.Reserve(2, SpaceNeed.Pram, out _).IsOk);
            Assert.IsTrue(spaces.Reserve(3, SpaceNeed.Wheelchair, out int moved).IsOk);
            Assert.AreEqual(1, moved);
            Assert.IsFalse(spaces.Reserve(4, SpaceNeed.Wheelchair, out _).IsOk);
            spaces.Release(3); Assert.AreEqual(1, spaces.BaysFree);
            for (int i = 10; i < 15; i++) spaces.Reserve(i, SpaceNeed.Luggage, out _);
            Assert.AreEqual(2, spaces.LooseLuggage);
        }

        [Test]
        public void APrioritySeatCanBeAskedFor()
        {
            var sim = NewSim(seats: 1, priority: 1);
            var sitter = new PassengerAgent(1, "chad", new RuleCardData { CardId = "a", ArchetypeId = "chad" }); sim.Add(sitter);
            Run(sim, 3f);
            Assert.IsTrue(sitter.HoldsPrioritySeat);
            var old = Rider(2, RiderSegment.Elderly); sim.Add(old); Run(sim, 5f);
            Assert.IsTrue(old.SeatDenied);

            var rng = new DeterministicRng(5); var outcome = YieldOutcome.Refused; int asked = 0;
            while (outcome == YieldOutcome.Refused && asked++ < 50) outcome = PrioritySeating.TryMakeRoom(sim, 2, true, rng, out _);
            Assert.AreEqual(YieldOutcome.Yielded, outcome);
            Assert.IsTrue(old.HoldsPrioritySeat); Assert.AreEqual(PassengerState.Seated, old.State); Assert.IsFalse(old.SeatDenied);
            Assert.IsFalse(sitter.HoldsSeat); Assert.AreEqual(PassengerState.Standing, sitter.State);
            Assert.AreEqual(YieldOutcome.NotNeeded, PrioritySeating.TryMakeRoom(sim, 2, true, rng, out _));

            // the seat count survives the swap: after both leave, exactly one seat is free again
            sim.Alight(1); sim.Alight(2);
            var a = Rider(3, RiderSegment.Elderly); var b = Rider(4, RiderSegment.Elderly); sim.Add(a); sim.Add(b); Run(sim, 6f);
            Assert.AreEqual(1, new[] { a, b }.Count(x => x.HoldsSeat));
        }

        [Test]
        public void DelaysBiteTheHurriedMostAndEachSaysItOnce()
        {
            var sim = NewSim(); var hurried = Rider(1, RiderSegment.InAHurry, look: "carl"); var tourist = Rider(2, RiderSegment.Tourist); sim.Add(hurried); sim.Add(tourist);
            Run(sim, 5f);
            var reactions = new RiderReactions(); var heard = new List<RiderComplaint>(); reactions.Complained += heard.Add;
            for (int i = 0; i < 1800; i++) reactions.Step(0.1f, sim, 300f, 0.2f);
            Assert.Less(hurried.Mood, tourist.Mood);
            Assert.AreEqual(1, heard.Count(c => c.PassengerId == 1 && c.Reason == ComplaintReason.Late));
            Assert.AreEqual(0, heard.Count(c => c.PassengerId == 2), "a tourist inside their grace says nothing");
            Assert.IsTrue(RiderReactions.GivesUpWaiting(RiderSegment.InAHurry, 200f));
            Assert.IsFalse(RiderReactions.GivesUpWaiting(RiderSegment.Elderly, 200f));
        }

        [Test]
        public void TheHurriedLeaveFirstAndTheWheelchairLast()
        {
            var riders = new[] { Rider(1, RiderSegment.WheelchairUser), Rider(2, RiderSegment.Elderly), Rider(3, RiderSegment.InAHurry), Rider(4, RiderSegment.Commuter) };
            CollectionAssert.AreEqual(new[] { 3, 4, 2, 1 }, DoorFlow.ExitOrder(riders).Select(a => a.Id).ToArray());
            Assert.Greater(DoorFlow.AlightSeconds(riders[0]), DoorFlow.AlightSeconds(riders[3]));
        }

        [Test]
        public void AWholeRunRepeatsExactly()
        {
            string Play()
            {
                var sim = NewSim(8, 2); var ctx = DemandContext.At(15.5f); int id = 1; var log = new System.Text.StringBuilder();
                var reactions = new RiderReactions(); reactions.Complained += c => log.Append(c.PassengerId).Append(c.Reason).Append(';');
                for (int stop = 0; stop < Line.Length; stop++)
                {
                    log.Append(sim.ArriveAtStop(stop, Calm)).Append('/');
                    foreach (var spec in RiderDemand.AtStop(99UL, ctx, Line, stop, 5f, id)) { sim.Add(spec.CreateAgent()); id++; }
                    for (int i = 0; i < 300; i++) { sim.Step(0.1f, Calm); reactions.Step(0.1f, sim, stop * 90f, 0.5f); }
                }
                foreach (var a in sim.Agents) log.Append(a.Id).Append(a.State).Append(a.Spot).Append(a.Mood.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)).Append(' ');
                return log.ToString();
            }
            Assert.AreEqual(Play(), Play());
        }
    }
}
