using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;

namespace TerribleTransit.Events
{
    public enum DecisionPhase { Offered, Working, Ended }
    public enum DecisionResult { None, Done, Botched, Ignored, Aborted }

    /// <summary>A decision that is open or being carried out.</summary>
    public sealed class RunningDecision
    {
        public int InstanceId; public DecisionSpec Spec; public DecisionPhase Phase; public DecisionResult Result;
        /// <summary>Index into Spec.Options, -1 until somebody chooses.</summary>
        public int Option = -1;
        /// <summary>Seconds in this phase, and how many it has.</summary>
        public float Age, Window;
        /// <summary>Seconds of standing or creeping done so far.</summary>
        public float Progress;
        /// <summary>What it came to (softened), once ended.</summary>
        public Consequence Outcome;
        public float SecondsLeft => Math.Max(0f, Window - Age);
    }

    /// <summary>
    /// Plays the decision director's events on the host: offers the choice, watches it being carried out, settles what it cost.
    /// The dice of a choice come from the shift seed and the instance alone, so the same answers give the same results.
    /// </summary>
    public sealed class DecisionRunner
    {
        /// <summary>Seconds a creeping bus has to slow down before going too fast counts.</summary>
        public const float SlowDownGrace = 4f, TooFast = 1.5f, JoltMps2 = 4f;

        readonly TransitEventDirector _director; readonly IShiftWorld _world;
        readonly Dictionary<string, DecisionSpec> _specs = new Dictionary<string, DecisionSpec>(StringComparer.Ordinal);
        readonly List<RunningDecision> _running = new List<RunningDecision>();
        public float Difficulty;

        public IReadOnlyList<RunningDecision> Running => _running;
        public event Action<RunningDecision> Offered;
        public event Action<RunningDecision> Chosen;
        /// <summary>Over: Result and Outcome say how.</summary>
        public event Action<RunningDecision> Ended;

        public DecisionRunner(TransitEventDirector director, IReadOnlyList<DecisionSpec> specs, IShiftWorld world)
        {
            _director = director ?? throw new ArgumentNullException(nameof(director));
            _world = world ?? throw new ArgumentNullException(nameof(world));
            foreach (var s in specs) _specs.Add(s.Id, s);
            director.EventStarted += OnStarted; director.EventEnded += OnDirectorEnded;
        }

        /// <summary>Call every host physics step, after the world's speed is up to date. Ticks the director too.</summary>
        public void Tick(float dt)
        {
            if (!(dt > 0f) || float.IsInfinity(dt)) return;
            for (int i = _running.Count - 1; i >= 0; i--) if (i < _running.Count) Step(_running[i], dt);
            _director.Tick(dt);
        }

        /// <summary>The crew's answer, checked by the host. <paramref name="by"/> is the asker's station, null on foot.</summary>
        public Result Choose(int instanceId, int option, StationId? by)
        {
            var r = Find(instanceId);
            if (r == null) return Result.Fail(ErrorCode.NotFound, "decision");
            if (r.Phase != DecisionPhase.Offered) return Result.Fail(ErrorCode.InvalidState, "already answered");
            if (option < 0 || option >= r.Spec.Options.Length) return Result.Fail(ErrorCode.InvalidArgument, "option");
            if (by != r.Spec.Decider && _world.IsManned(r.Spec.Decider)) return Result.Fail(ErrorCode.Denied, "not your call");
            var o = r.Spec.Options[option];
            r.Option = option; r.Phase = DecisionPhase.Working; r.Age = 0f;
            r.Window = 2f * o.Seconds + DecisionCatalog.WorkSlack;
            Chosen?.Invoke(r);
            if (o.Work == DecisionWork.None) Finish(r, false);
            return Result.Ok;
        }

        /// <summary>Chance that this option goes wrong here and now.</summary>
        public float RiskOf(DecisionOption o) => Math.Min(0.9f, o.Risk * (1f + 0.5f * Math.Max(0f, Math.Min(1f, Difficulty))));

        public void AbortAll() { for (int i = _running.Count - 1; i >= 0; i--) if (i < _running.Count) End(_running[i], DecisionResult.Aborted, default); }

        RunningDecision Find(int instanceId) { foreach (var r in _running) if (r.InstanceId == instanceId) return r; return null; }

        void OnStarted(EventInstance e)
        {
            if (!_specs.TryGetValue(e.DefinitionId, out var s)) return;
            var r = new RunningDecision { InstanceId = e.InstanceId, Spec = s, Window = DecisionCatalog.ChooseSeconds * (1f + 0.5f * _director.Params.FriendlyForce) };
            _running.Add(r); Offered?.Invoke(r);
        }

        // the slot is longer than any choice needs, so only recovery and shift end find it still open
        void OnDirectorEnded(EventInstance e, bool completed)
        {
            var r = Find(e.InstanceId);
            if (r == null) return;
            if (completed) End(r, DecisionResult.Ignored, r.Spec.Ignored); else End(r, DecisionResult.Aborted, default);
        }

        void Step(RunningDecision r, float dt)
        {
            r.Age += dt;
            if (r.Phase == DecisionPhase.Working)
            {
                var o = r.Spec.Options[r.Option]; float v = _world.SpeedMps;
                if (o.Work == DecisionWork.Hold && v <= EventRunner.StoppedMps) r.Progress += dt;
                if (o.Work == DecisionWork.Crawl)
                {
                    if (v > o.Mps * TooFast && r.Age > SlowDownGrace) { Finish(r, true); return; }
                    if (v > EventRunner.StoppedMps && v <= o.Mps) r.Progress += dt;
                }
                if (r.Progress >= o.Seconds) { Finish(r, false); return; }
            }
            if (r.Age >= r.Window) End(r, DecisionResult.Ignored, r.Spec.Ignored);
        }

        void Finish(RunningDecision r, bool botched)
        {
            var o = r.Spec.Options[r.Option];
            if (!botched && o.Risk > 0f)
                botched = DeterministicRng.FromShiftSeed(_director.Params.ShiftSeed, "decision.risk." + r.InstanceId).NextFloat() < RiskOf(o);
            var c = o.Sure;
            if (botched)
            {
                var b = o.Bad;
                c.Delay += b.Delay; c.Money += b.Money; c.Reputation += b.Reputation; c.Safety += b.Safety; c.Mood += b.Mood;
                // a choice that already brings something aboard keeps it
                if (b.Effect != DecisionEffect.None) { c.Effect = b.Effect; c.Amount = b.Amount; }
            }
            End(r, botched ? DecisionResult.Botched : DecisionResult.Done, c);
        }

        void End(RunningDecision r, DecisionResult result, Consequence c)
        {
            if (!_running.Remove(r)) return;
            r.Phase = DecisionPhase.Ended; r.Result = result;
            if (result != DecisionResult.Aborted)
            {
                r.Outcome = Soften(c, _director.Params.FriendlyForce);
                Apply(r);
            }
            Ended?.Invoke(r);
        }

        /// <summary>A short crew is let off part of every penalty.</summary>
        public static Consequence Soften(Consequence c, float friendlyForce)
        {
            float k = 1f - EventRunner.AssistPenalty * friendlyForce;
            if (c.Delay > 0f) c.Delay *= k;
            if (c.Money < 0) c.Money = (int)Math.Round(c.Money * k);
            if (c.Reputation < 0) c.Reputation = (int)Math.Round(c.Reputation * k);
            if (c.Safety < 0) c.Safety = (int)Math.Round(c.Safety * k);
            if (c.Mood < 0f) c.Mood *= k;
            return c;
        }

        void Apply(RunningDecision r)
        {
            var c = r.Outcome; var m = _world.Mechanic;
            if (c.Mood != 0f)
            {
                var agents = _world.Passengers.Agents;
                for (int i = 0; i < agents.Count; i++) _world.Passengers.AdjustMood(agents[i].Id, c.Mood);
            }
            switch (c.Effect)
            {
                case DecisionEffect.Jolt: _world.Roof.ApplyAcceleration(JoltMps2, Stations.StationRules.ClunkyAutoEfficiency); break;
                case DecisionEffect.Crowd:
                    // nobody left who could board: then there are no fares in it either
                    if (_world.AddCrowd(c.Amount, DeterministicRng.FromShiftSeed(_director.Params.ShiftSeed, "decision.crowd." + r.InstanceId)) <= 0 && r.Outcome.Money > 0)
                        r.Outcome.Money = 0;
                    break;
                case DecisionEffect.BlowFuse: m.Fault(Stations.MechanicFault.Fuse); break;
                case DecisionEffect.FlatTyre: m.Fault(Stations.MechanicFault.Tyre); break;
                case DecisionEffect.Overheat: m.Fault(Stations.MechanicFault.Overheat); break;
                case DecisionEffect.Service:
                    if (m.FuseBlown) m.ReplaceFuse();
                    if (m.TyreHealth < 100f) m.ReplaceTyre(0f);
                    if (m.Heat > EventRunner.EngineCoolHeat) m.Cool(m.Heat - EventRunner.EngineCoolHeat);
                    break;
            }
        }
    }
}
