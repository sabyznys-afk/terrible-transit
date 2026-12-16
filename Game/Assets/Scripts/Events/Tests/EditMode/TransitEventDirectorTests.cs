using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Contracts.Tests;

namespace TerribleTransit.Events.EditModeTests
{
    /// <summary>The shared IEventDirector contract fixtures (their scenarios are seconds long, so pacing is compressed here).</summary>
    public sealed class TransitEventDirectorContractTests : EventDirectorContractTests
    {
        protected override IEventDirector Create() => new TransitEventDirector(new EventPacing { FirstDelayMin = 0.5f, FirstDelayMax = 3f, GapCalm = 3f, GapWild = 1f });
    }

    public sealed class TransitEventDirectorTests
    {
        static ShiftParams Params(int seed, float chaos = 0.6f, float assist = 0.2f, int players = 4) =>
            new ShiftParams { ShiftSeed = seed, ChaosDial = chaos, FriendlyForce = assist, PlayerCount = players, Stage = 1, ShiftSeconds = 900f };

        static string Stream(ShiftParams p, out ulong hash)
        {
            var d = new TransitEventDirector();
            d.RegisterDefinitions(EventCatalog.Definitions(EventCatalog.All()));
            var log = new StringBuilder();
            d.EventStarted += e => log.Append(e.DefinitionId).Append('@').Append(e.StartTick).Append('+').Append(e.Duration.ToString("R")).Append(';');
            Assert.IsTrue(d.BeginShift(p).IsOk);
            for (int i = 0; i < 1800; i++) d.Tick(0.5f);
            hash = d.StreamHash;
            return log.ToString();
        }

        [Test] public void FullShiftStreamIsTheSameForTheSameSeedAcross1000Seeds()
        {
            var distinct = new HashSet<ulong>();
            for (int seed = 0; seed < 1000; seed++)
            {
                string a = Stream(Params(seed), out var ha), b = Stream(Params(seed), out var hb);
                Assert.AreEqual(a, b, "seed " + seed); Assert.AreEqual(ha, hb, "seed " + seed);
                Assert.IsNotEmpty(a, "seed " + seed); distinct.Add(ha);
            }
            Assert.Greater(distinct.Count, 990);
        }

        static int Started(ShiftParams p) => Stream(p, out _).Split(';').Length - 1;

        [Test] public void ChaosDialRaisesAndFriendlyForceLowersTheNumberOfEvents()
        {
            int calm = 0, wild = 0, assisted = 0;
            for (int seed = 0; seed < 20; seed++)
            {
                calm += Started(Params(seed, 0f, 0f)); wild += Started(Params(seed, 1f, 0f)); assisted += Started(Params(seed, 1f, 1f));
            }
            Assert.Greater(wild, calm); Assert.Less(assisted, wild);
        }

        [Test] public void ActiveEventsRespectTheCapAndNeverShareAStation()
        {
            foreach (int players in new[] { 2, 4, 8 })
            {
                var specs = EventCatalog.All(); var byId = new Dictionary<string, EventSpec>(); foreach (var s in specs) byId[s.Id] = s;
                var d = new TransitEventDirector(); d.RegisterDefinitions(EventCatalog.Definitions(specs));
                d.BeginShift(Params(11, 1f, 0f, players));
                for (int i = 0; i < 3600; i++)
                {
                    d.Tick(0.5f);
                    Assert.LessOrEqual(d.ActiveEvents.Count, TransitEventDirector.MaxConcurrent(players, 1f));
                    var used = new HashSet<string>();
                    foreach (var e in d.ActiveEvents) foreach (var st in byId[e.DefinitionId].Def.RequiredStations) Assert.IsTrue(used.Add(st), "two events need " + st);
                }
            }
        }

        [Test] public void DialsOutOfRangeAreRefused()
        {
            var d = new TransitEventDirector();
            Assert.AreEqual(ErrorCode.InvalidArgument, d.BeginShift(Params(1, 1.1f)).Code);
            Assert.AreEqual(ErrorCode.InvalidArgument, d.BeginShift(Params(1, 0.5f, float.NaN)).Code);
        }
    }
}
