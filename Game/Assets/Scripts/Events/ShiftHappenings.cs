using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;

namespace TerribleTransit.Events
{
    /// <summary>A decision as a client would have to be told of it. Number is DecisionSpec.Number.</summary>
    public struct DecisionSight { public byte Number; public int Instance; public sbyte Option; public ushort SecondsLeft; }

    /// <summary>
    /// Everything that happens on one shift, on the host: it gives the station event director its context and variety, runs the
    /// decisions beside it on their own seeded stream, and keeps the account. The station director and runner stay the game's own.
    /// </summary>
    public sealed class ShiftHappenings
    {
        const int SeedSalt = 0x44454349;      // decisions have their own stream; the 36 events' one is untouched by it
        public const int StationMemory = 6, DecisionMemory = 6;

        readonly TransitEventDirector _stations;
        readonly Dictionary<string, DecisionSpec> _specs = new Dictionary<string, DecisionSpec>(StringComparer.Ordinal);
        readonly Dictionary<string, EventDefinition> _stationDefs = new Dictionary<string, EventDefinition>(StringComparer.Ordinal);
        readonly EventVariety _stationVariety = new EventVariety(StationMemory), _variety = new EventVariety(DecisionMemory);

        public ShiftContext Context;
        public TransitEventDirector Director { get; }
        public DecisionRunner Runner { get; }
        public ShiftLedger Ledger { get; } = new ShiftLedger();

        /// <summary>The pacing of decisions: one at a time, well apart. PROVISIONAL.</summary>
        public static EventPacing Pacing() => new EventPacing
        {
            BudgetStart = 1f, BudgetCap = 1f, RateCalm = 0.01f, RateWild = 0.03f, GapCalm = 120f, GapWild = 70f, FirstDelayMin = 25f, FirstDelayMax = 50f
        };

        public ShiftHappenings(TransitEventDirector stations, EventRunner stationRunner, IShiftWorld world, ShiftContext context, EventPacing pacing = null)
        {
            _stations = stations ?? throw new ArgumentNullException(nameof(stations));
            if (stationRunner == null) throw new ArgumentNullException(nameof(stationRunner));
            Context = context;
            var specs = DecisionCatalog.All();
            foreach (var s in specs) _specs.Add(s.Id, s);
            foreach (var d in EventCatalog.Definitions(EventCatalog.All())) _stationDefs.Add(d.Id, d);
            Director = new TransitEventDirector(pacing ?? Pacing());
            Director.RegisterDefinitions(DecisionCatalog.Definitions(specs));
            Director.WeightOf = DecisionWeight;
            Runner = new DecisionRunner(Director, specs, world);
            stations.WeightOf = StationWeight;
            stations.EventStarted += e => _stationVariety.Note(e.DefinitionId);
            stations.RecoveryForced += (kind, reason) => { if (Director.ShiftActive) Director.ForceRecovery(kind, reason); };
            Director.EventStarted += e => _variety.Note(e.DefinitionId);
            stationRunner.Ended += Ledger.Record;
            Runner.Ended += Ledger.Record;
        }

        int StationWeight(EventDefinition d) => _stationVariety.Allows(d.Id) ? d.Weight * StationEventContext.Percent(d.Id, Context) : 0;

        int DecisionWeight(EventDefinition d)
        {
            var s = _specs[d.Id];
            if (!_variety.Allows(d.Id)) return 0;
            if (_variety.Last != null && _specs[_variety.Last].Category == s.Category) return 0;
            // not the same seat as a running station event (events keep their slot, so this does not hang on how the crew does)
            foreach (var a in _stations.ActiveEvents)
                if (_stationDefs.TryGetValue(a.DefinitionId, out var def) && Array.IndexOf(def.RequiredStations, s.Decider.ToString()) >= 0) return 0;
            return d.Weight * DecisionCatalog.Percent(d.Id, Context);
        }

        /// <summary>
        /// Call every host physics step while the station director runs, after the world's speed is up to date. Begins with the station
        /// director's own shift parameters and follows its crew; ends when it has ended.
        /// </summary>
        public void Tick(float dt)
        {
            if (!_stations.ShiftActive) { End(); return; }
            var p = _stations.Params;
            if (!Director.ShiftActive)
            {
                p.ShiftSeed ^= SeedSalt;
                if (!Director.BeginShift(p).IsOk) return;
            }
            else Director.SetCrew(p.PlayerCount, p.FriendlyForce);
            Runner.Difficulty = Context.Difficulty;
            Runner.Tick(dt);
        }

        /// <summary>The shift is over: what is open is dropped without consequences.</summary>
        public void End()
        {
            if (!Director.ShiftActive) return;
            Runner.AbortAll(); Director.EndShift();
        }

        public Result Choose(int instanceId, int option, StationId? by) => Runner.Choose(instanceId, option, by);

        /// <summary>The open decisions, for a network message.</summary>
        public void Sights(List<DecisionSight> into)
        {
            into.Clear();
            foreach (var r in Runner.Running)
                into.Add(new DecisionSight { Number = (byte)r.Spec.Number, Instance = r.InstanceId, Option = (sbyte)r.Option, SecondsLeft = (ushort)Math.Ceiling(r.SecondsLeft) });
        }
    }
}
