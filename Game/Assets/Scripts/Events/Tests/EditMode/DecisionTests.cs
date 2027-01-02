using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Contracts.Reference;
using TerribleTransit.Passengers;
using TerribleTransit.Stations;

namespace TerribleTransit.Events.EditModeTests
{
    /// <summary>The shift's decisions: every option can be carried out, has its price, and replays from the seed.</summary>
    public sealed class DecisionTests
    {
        const float Dt = 0.1f;

        static DecisionSpec Spec(string id) { foreach (var s in DecisionCatalog.All()) if (s.Id == id) return s; return null; }

        static StationShiftWorld World(HashSet<StationId> manned = null, System.Func<int, DeterministicRng, int> crowd = null)
        {
            var sim = new PassengerSimulation(new BodyBudget(), 1UL);
            for (int i = 1; i <= 4; i++) sim.Add(new PassengerAgent(i, "carl", new RuleCardData { CardId = "c" + i, ArchetypeId = "carl" }));
            return new StationShiftWorld(new RoofLogic(), new MechanicLogic(), new DoorLogic(), new ConductorLogic(), new EntertainerLogic(), sim,
                st => manned != null && manned.Contains(st), crowd ?? ((n, rng) => n));
        }

        sealed class Rig
        {
            public readonly StationShiftWorld World; public readonly TransitEventDirector Director; public readonly DecisionRunner Runner;
            public readonly ShiftLedger Ledger = new ShiftLedger();
            public RunningDecision Decision;

            public Rig(string id, int seed = 5, float friendly = 0f, StationShiftWorld world = null)
            {
                World = world ?? DecisionTests.World();
                var spec = DecisionTests.Spec(id);
                Director = new TransitEventDirector();
                Director.RegisterDefinitions(DecisionCatalog.Definitions(new[] { spec }));
                Runner = new DecisionRunner(Director, new[] { spec }, World);
                Runner.Offered += d => { if (Decision == null) Decision = d; };
                Runner.Ended += Ledger.Record;
                Assert.IsTrue(Director.BeginShift(new ShiftParams { ShiftSeed = seed, ChaosDial = 1f, PlayerCount = 4, Stage = 1, FriendlyForce = friendly }).IsOk);
                for (int i = 0; i < 600 && Decision == null; i++) Runner.Tick(Dt);
                Assert.IsNotNull(Decision, "never offered " + id);
            }

            /// <summary>Answers and drives as the option asks.</summary>
            public void Answer(int option)
            {
                var o = Decision.Spec.Options[option];
                Assert.IsTrue(Runner.Choose(Decision.InstanceId, option, Decision.Spec.Decider).IsOk);
                World.SpeedMps = o.Work == DecisionWork.Crawl ? o.Mps - 0.5f : o.Work == DecisionWork.Hold ? 0f : 10f;
                Run();
            }

            public void Run() { for (int i = 0; i < 2000 && Decision.Phase != DecisionPhase.Ended; i++) Runner.Tick(Dt); }
        }

        public static IEnumerable<TestCaseData> Options()
        {
            foreach (var s in DecisionCatalog.All())
                for (int i = 0; i < s.Options.Length; i++)
                    yield return new TestCaseData(s.Id, i).SetName("Decision " + s.Id + " " + s.Options[i].Id);
        }

        public static IEnumerable<TestCaseData> Ids() { foreach (var s in DecisionCatalog.All()) yield return new TestCaseData(s.Id).SetName("Decision unanswered " + s.Id); }

        [TestCaseSource(nameof(Options))]
        public void EveryOptionCanBeCarriedOut(string id, int option)
        {
            var rig = new Rig(id);
            rig.Answer(option);
            Assert.That(rig.Decision.Result, Is.EqualTo(DecisionResult.Done).Or.EqualTo(DecisionResult.Botched));
            Assert.AreEqual(1, rig.Ledger.Lines.Count);
        }

        [TestCaseSource(nameof(Ids))]
        public void NobodyAnsweringHasAPrice(string id)
        {
            var rig = new Rig(id);
            rig.Run();
            Assert.AreEqual(DecisionResult.Ignored, rig.Decision.Result);
            var l = rig.Ledger;
            Assert.IsTrue(l.DelaySeconds > 0f || l.Money < 0 || l.Reputation < 0 || l.Safety < 0, "ignoring " + id + " costs nothing");
        }

        /// <summary>A choice is only a choice when no answer is at least as good as another on every count (at the base risk).</summary>
        [Test] public void NoOptionIsBetterThanAnotherOnEveryCount()
        {
            foreach (var s in DecisionCatalog.All())
                for (int a = 0; a < s.Options.Length; a++)
                    for (int b = 0; b < s.Options.Length; b++)
                    {
                        if (a == b) continue;
                        float[] x = Worth(s.Options[a]), y = Worth(s.Options[b]);
                        bool everywhere = true, somewhere = false;
                        for (int k = 0; k < x.Length; k++) { if (x[k] < y[k]) everywhere = false; if (x[k] > y[k]) somewhere = true; }
                        Assert.IsFalse(everywhere && somewhere, s.Id + ": " + s.Options[a].Id + " makes " + s.Options[b].Id + " pointless");
                    }
        }

        // higher is better: time, money, reputation, safety, mood
        static float[] Worth(DecisionOption o) => new[]
        {
            -(o.Seconds + o.Sure.Delay + o.Risk * o.Bad.Delay), o.Sure.Money + o.Risk * o.Bad.Money,
            o.Sure.Reputation + o.Risk * o.Bad.Reputation, o.Sure.Safety + o.Risk * o.Bad.Safety, o.Sure.Mood + o.Risk * o.Bad.Mood
        };

        [Test] public void CatalogueCoversFourKindsWithTwoOrThreeAnswersEach()
        {
            var all = DecisionCatalog.All(); var ids = new HashSet<string>(); var kinds = new HashSet<DecisionCategory>();
            Assert.AreEqual(DecisionCatalog.Count, all.Count);
            for (int i = 0; i < all.Count; i++)
            {
                var s = all[i];
                Assert.AreEqual(i + 1, s.Number); Assert.IsTrue(ids.Add(s.Id), s.Id); kinds.Add(s.Category);
                Assert.That(s.Options.Length, Is.InRange(2, 3), s.Id);
                var options = new HashSet<string>(); foreach (var o in s.Options) Assert.IsTrue(options.Add(o.Id), s.Id + " " + o.Id);
            }
            Assert.AreEqual(4, kinds.Count);
        }

        static string Here([CallerFilePath] string here = "") => Path.GetDirectoryName(here);

        [Test] public void EveryDecisionHasItsStringsInEnglishAndCzech()
        {
            var blocks = new Dictionary<string, HashSet<string>>(); HashSet<string> keys = null;
            foreach (var line in File.ReadAllLines(Path.Combine(Here(), "..", "..", "decision_strings.en-cs.txt")))
            {
                if (line.StartsWith("# ---- ")) blocks[line.Substring(7).Trim()] = keys = new HashSet<string>();
                else if (keys != null && line.Contains("=")) keys.Add(line.Substring(0, line.IndexOf('=')).Trim());
            }
            foreach (var lang in new[] { "en", "cs" })
            {
                foreach (var k in new[] { DecisionSpec.DoneKey, DecisionSpec.BotchedKey, DecisionSpec.IgnoredKey }) Assert.IsTrue(blocks[lang].Contains(k), lang + " " + k);
                foreach (var s in DecisionCatalog.All())
                {
                    Assert.IsTrue(blocks[lang].Contains(s.TitleKey), lang + " " + s.TitleKey);
                    for (int i = 0; i < s.Options.Length; i++) Assert.IsTrue(blocks[lang].Contains(s.OptionKey(i)), lang + " " + s.OptionKey(i));
                }
            }
        }

        [Test] public void OnlyTheSeatWhoseCallItIsMayAnswerWhileItIsManned()
        {
            var manned = new HashSet<StationId> { StationId.Mechanic };
            var rig = new Rig("warning_light", world: World(manned));
            int id = rig.Decision.InstanceId;
            Assert.AreEqual(ErrorCode.Denied, rig.Runner.Choose(id, 0, StationId.Driver).Code);
            Assert.AreEqual(ErrorCode.Denied, rig.Runner.Choose(id, 0, null).Code);
            Assert.AreEqual(ErrorCode.InvalidArgument, rig.Runner.Choose(id, 9, StationId.Mechanic).Code);
            Assert.AreEqual(ErrorCode.NotFound, rig.Runner.Choose(id + 7, 0, StationId.Mechanic).Code);
            manned.Clear();
            Assert.IsTrue(rig.Runner.Choose(id, 0, null).IsOk);
            Assert.AreEqual(ErrorCode.InvalidState, rig.Runner.Choose(id, 1, null).Code);
        }

        [Test] public void CreepingTooFastBotchesIt()
        {
            var rig = new Rig("lane_closure");
            Assert.IsTrue(rig.Runner.Choose(rig.Decision.InstanceId, 0, null).IsOk);
            rig.World.SpeedMps = 12f; rig.Run();
            Assert.AreEqual(DecisionResult.Botched, rig.Decision.Result);
            Assert.Less(rig.Ledger.Safety, 0);
        }

        [Test] public void AChosenActionThatIsNeverDoneCountsAsIgnored()
        {
            var rig = new Rig("tyre_pressure");
            Assert.IsTrue(rig.Runner.Choose(rig.Decision.InstanceId, 0, null).IsOk);
            rig.World.SpeedMps = 10f; rig.Run();
            Assert.AreEqual(DecisionResult.Ignored, rig.Decision.Result);
            Assert.IsTrue(rig.World.Mechanic.TyreFlat);
        }

        [Test] public void AShortCrewIsLetOffHalfThePenaltyWhenAlone()
        {
            var full = new Rig("complaint"); full.Run();
            var alone = new Rig("complaint", friendly: 1f); alone.Run();
            Assert.AreEqual(-3, full.Ledger.Reputation);
            Assert.AreEqual(-2, alone.Ledger.Reputation);
        }

        [Test] public void ASwapRepairsTheBusAndAnEmptyRoadBringsNoFares()
        {
            var swap = new Rig("replacement_bus"); swap.World.Mechanic.Fault(MechanicFault.Fuse); swap.World.Mechanic.Fault(MechanicFault.Tyre);
            swap.Answer(0);
            Assert.IsFalse(swap.World.Mechanic.FuseBlown); Assert.IsFalse(swap.World.Mechanic.TyreFlat);
            var nobody = new Rig("special_service", world: World(crowd: (n, rng) => 0));
            nobody.Answer(0);
            Assert.AreEqual(0, nobody.Ledger.Money);
        }

        [Test] public void RecoveryDropsTheDecisionWithoutAPrice()
        {
            var rig = new Rig("sudden_illness");
            Assert.IsTrue(rig.Director.ForceRecovery(RecoveryKind.TowAndFine, "test").IsOk);
            Assert.AreEqual(DecisionResult.Aborted, rig.Decision.Result);
            Assert.AreEqual(0, rig.Ledger.Lines.Count); Assert.AreEqual(0, rig.Runner.Running.Count);
        }

        // ------------------------------------------------------------ a whole shift: both directors together
        sealed class Shift
        {
            public readonly StringBuilder Stations = new StringBuilder(), Decisions = new StringBuilder();
            public readonly List<string> StationIds = new List<string>(), DecisionIds = new List<string>();
            public readonly ShiftHappenings Happenings;

            public Shift(int seed, ShiftContext context, bool answer)
            {
                var world = World();
                var specs = EventCatalog.All();
                var director = new TransitEventDirector(); director.RegisterDefinitions(EventCatalog.Definitions(specs));
                var runner = new EventRunner(director, specs, world);
                Happenings = new ShiftHappenings(director, runner, world, context);
                director.EventStarted += e => { StationIds.Add(e.DefinitionId); Stations.Append(e.DefinitionId).Append('@').Append(e.StartTick).Append(';'); };
                Happenings.Director.EventStarted += e => { DecisionIds.Add(e.DefinitionId); Decisions.Append(e.DefinitionId).Append('@').Append(e.StartTick).Append(';'); };
                director.BeginShift(new ShiftParams { ShiftSeed = seed, ChaosDial = 0.6f, PlayerCount = 4, Stage = 2 });
                for (int i = 0; i < 2400; i++)
                {
                    runner.Tick(0.5f);
                    Happenings.Tick(0.5f);
                    if (answer && Happenings.Runner.Running.Count > 0)
                    {
                        var d = Happenings.Runner.Running[0];
                        if (d.Phase == DecisionPhase.Offered) Happenings.Choose(d.InstanceId, 0, d.Spec.Decider);
                        else world.SpeedMps = d.Spec.Options[d.Option].Work == DecisionWork.Crawl ? 2f : 0f;
                    }
                }
                director.EndShift(); Happenings.Tick(0.5f);
            }
        }

        static ShiftContext Day => new ShiftContext { Time = DayPart.Day, Weather = Weather.Clear, Difficulty = 0.5f };

        [Test] public void TheSameSeedAndAnswersReplayTheSameShift()
        {
            for (int seed = 0; seed < 20; seed++)
            {
                var a = new Shift(seed, Day, true); var b = new Shift(seed, Day, true); var silent = new Shift(seed, Day, false);
                Assert.AreEqual(a.Stations.ToString(), b.Stations.ToString());
                Assert.AreEqual(a.Decisions.ToString(), b.Decisions.ToString());
                Assert.AreEqual(a.Decisions.ToString(), silent.Decisions.ToString(), "answering must not change what comes, seed " + seed);
                Assert.AreEqual(a.Happenings.Ledger.Money, b.Happenings.Ledger.Money);
                Assert.AreEqual(a.Happenings.Ledger.Safety, b.Happenings.Ledger.Safety);
                Assert.AreEqual(a.Happenings.Ledger.DelaySeconds, b.Happenings.Ledger.DelaySeconds);
                Assert.IsNotEmpty(a.DecisionIds, "seed " + seed);
                Assert.AreEqual(0, a.Happenings.Runner.Running.Count);
            }
        }

        [Test] public void ShiftsVaryAndDoNotRepeatThemselves()
        {
            var streams = new HashSet<string>();
            for (int seed = 0; seed < 50; seed++)
            {
                var s = new Shift(seed, Day, false);
                streams.Add(s.Decisions.ToString());
                NoRepeat(s.StationIds, ShiftHappenings.StationMemory, seed);
                NoRepeat(s.DecisionIds, ShiftHappenings.DecisionMemory, seed);
                for (int i = 1; i < s.DecisionIds.Count; i++) Assert.AreNotEqual(Spec(s.DecisionIds[i - 1]).Category, Spec(s.DecisionIds[i]).Category, "seed " + seed);
            }
            Assert.Greater(streams.Count, 45);
        }

        static void NoRepeat(List<string> ids, int memory, int seed)
        {
            var pairs = new HashSet<string>();
            for (int i = 0; i < ids.Count; i++)
            {
                for (int k = System.Math.Max(0, i - memory); k < i; k++) Assert.AreNotEqual(ids[k], ids[i], "seed " + seed);
                if (i > 0) Assert.IsTrue(pairs.Add(ids[i - 1] + ">" + ids[i]), "seed " + seed + " pair again");
            }
        }

        [Test] public void TheContextDecidesWhatCanHappen()
        {
            var night = new ShiftContext { Time = DayPart.Night, Weather = Weather.Clear };
            var fog = new ShiftContext { Time = DayPart.Morning, Weather = Weather.Fog };
            int fogNight = 0, fogFog = 0;
            for (int seed = 0; seed < 40; seed++)
            {
                var n = new Shift(seed, night, false); var f = new Shift(seed, fog, false);
                foreach (var id in n.DecisionIds) Assert.Greater(DecisionCatalog.Percent(id, night), 0, id);
                foreach (var id in n.StationIds) { Assert.Greater(StationEventContext.Percent(id, night), 0, id); if (id == "fog_bank") fogNight++; }
                foreach (var id in f.StationIds) if (id == "fog_bank") fogFog++;
            }
            Assert.Greater(fogFog, 2 * fogNight);
        }
    }
}
