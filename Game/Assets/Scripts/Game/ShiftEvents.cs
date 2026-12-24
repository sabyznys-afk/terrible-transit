using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;
using TerribleTransit.Passengers;
using TerribleTransit.Stations;

namespace TerribleTransit.Game
{
    public enum ShiftEventKind { Pothole, LowBridge, RushHour, BlownFuse, FlatTyre }
    public enum ShiftEventPhase { Planned, Warned, Happened }
    /// <summary>What came of it: the crew dealt with it in time, or it landed.</summary>
    public enum ShiftEventOutcome { None, Avoided, Hit }

    /// <summary>One thing that happens to the bus on the route. Plain data, so it can be listed, compared in tests and (later) sent to other players.</summary>
    public sealed class ShiftEvent
    {
        public int Id; public ShiftEventKind Kind;
        /// <summary>Distance along the route where it happens, metres. For a rush hour the stop is <see cref="Stop"/> and this is shortly before it.</summary>
        public float At; public int Stop = -1;
        public ShiftEventPhase Phase; public ShiftEventOutcome Outcome;
        /// <summary>How much it did (luggage lost, people who turned up, 0..1 jolt) once it has happened.</summary>
        public float Effect;
        public override string ToString() => $"#{Id} {Kind} at {At:F0} m" + (Stop >= 0 ? $" (stop {Stop})" : "");
    }

    /// <summary>
    /// Things that happen on the road: a pothole, a low bridge, a rush hour at a stop, a blown fuse, a flat tyre. The plan is made from the shift seed and the stops
    /// alone, so the same seed always gives the same events (repeatable in tests, identical on every machine). They are announced a little ahead (further if the
    /// navigator is manned) and then land on the bus through the same logic the crew already works with: the mechanic fixes faults, the roof operator saves tall bags,
    /// a slower bus takes a pothole gently. Host side logic with no engine objects; the screen only shows what it reports.
    /// All distances and strengths are PROVISIONAL (assumed, not tuned by play).
    /// </summary>
    public sealed class ShiftEvents
    {
        public const float MinGapM = 90f, WarnM = 70f, WarnManM = 140f, StopMarginM = 25f, PotholeSlowMps = 4f, PotholeFastMps = 16f;
        /// <summary>A shift always gets at least this many events when the route has room for them (the city route has stops only 75 to 135 m apart).</summary>
        public const int MinEvents = 3;
        public const float BridgeClearanceM = 0.55f, BridgeClearanceCrewM = 0.9f, EventChance = 0.3f;

        readonly List<ShiftEvent> _events; readonly DeterministicRng _rng;
        public IReadOnlyList<ShiftEvent> All => _events;
        /// <summary>Fired once when the bus gets within warning range of an event.</summary>
        public event Action<ShiftEvent> Warned;
        /// <summary>Fired once when an event lands (or is avoided).</summary>
        public event Action<ShiftEvent> Happened;
        public int HappenedCount { get; private set; }
        public int AvoidedCount { get; private set; }

        /// <param name="intensity">A level's hazard strength 0..1; negative (the default) keeps the usual road.</param>
        public ShiftEvents(ulong seed, IReadOnlyList<float> stops, float intensity = -1f)
        {
            _rng = new DeterministicRng(seed ^ 0x5eed5eedUL);
            _events = Plan(seed, stops, intensity);
        }

        /// <summary>A level at intensity 1: the chance of an event after a stop, and the fewest events of a road. PROVISIONAL.</summary>
        public const float FullChance = 0.6f, FullMinEvents = 5f;

        /// <summary>The same seed and stops always return the same list, in route order.</summary>
        public static List<ShiftEvent> Plan(ulong seed, IReadOnlyList<float> stops, float intensity = -1f)
        {
            var list = new List<ShiftEvent>(); if (stops == null || stops.Count < 2 || intensity == 0f) return list;
            float chance = intensity < 0f ? EventChance : FullChance * Math.Min(1f, intensity);
            int fewest = intensity < 0f ? MinEvents : (int)Math.Round(FullMinEvents * Math.Min(1f, intensity));
            var rng = new DeterministicRng(seed ^ 0xe7e47UL); int id = 1;
            var s = new List<float>(stops); s.Sort();
            var chosen = new List<int>(); var rest = new List<int>();
            for (int i = 0; i + 1 < s.Count; i++)
            {
                if (s[i + 1] - s[i] < MinGapM) continue;
                if (rng.NextFloat() <= chance) chosen.Add(i); else rest.Add(i);
            }
            while (chosen.Count < fewest && rest.Count > 0) { int k = Math.Min(rest.Count - 1, (int)(rng.NextFloat() * rest.Count)); chosen.Add(rest[k]); rest.RemoveAt(k); }
            chosen.Sort();
            foreach (int i in chosen)
            {
                float gap = s[i + 1] - s[i];
                var kind = (ShiftEventKind)Math.Min(4, (int)(rng.NextFloat() * 5));
                var e = new ShiftEvent { Id = id++, Kind = kind };
                if (kind == ShiftEventKind.RushHour)
                {
                    if (i + 1 >= s.Count - 1) { kind = ShiftEventKind.Pothole; e.Kind = kind; }      // nobody boards at the terminus
                    else { e.Stop = i + 1; e.At = Math.Max(s[i] + StopMarginM, s[i + 1] - StopMarginM - 30f); }
                }
                if (e.Kind != ShiftEventKind.RushHour) e.At = s[i] + StopMarginM + (gap - 2f * StopMarginM) * (0.3f + 0.4f * rng.NextFloat());
                list.Add(e);
            }
            list.Sort((a, b) => a.At.CompareTo(b.At));
            for (int k = 0; k < list.Count; k++) list[k].Id = k + 1;
            return list;
        }

        /// <summary>A08: a resumed shift starts here; what lay behind has happened already and does not land again.</summary>
        public void SkipTo(float busDistanceM)
        {
            foreach (var e in _events) if (e.At <= busDistanceM) e.Phase = ShiftEventPhase.Happened;
        }

        /// <summary>Call every physics step with the bus's route distance and speed. Fires the warnings and lets events land.</summary>
        public void Tick(float busDistanceM, float speedMps, DemoShift shift, bool navigatorManned)
        {
            if (shift == null || float.IsNaN(busDistanceM)) return;
            float warn = navigatorManned ? WarnManM : WarnM;
            foreach (var e in _events)
            {
                if (e.Phase == ShiftEventPhase.Happened) continue;
                if (e.Phase == ShiftEventPhase.Planned && busDistanceM >= e.At - warn) { e.Phase = ShiftEventPhase.Warned; Warned?.Invoke(e); }
                if (busDistanceM >= e.At) { Land(e, speedMps, shift); e.Phase = ShiftEventPhase.Happened; HappenedCount++; if (e.Outcome == ShiftEventOutcome.Avoided) AvoidedCount++; Happened?.Invoke(e); }
            }
        }

        void Land(ShiftEvent e, float speedMps, DemoShift shift)
        {
            switch (e.Kind)
            {
                case ShiftEventKind.Pothole:
                {
                    float severity = Math.Max(0f, Math.Min(1f, (speedMps - PotholeSlowMps) / (PotholeFastMps - PotholeSlowMps)));
                    e.Effect = severity; e.Outcome = severity <= 0.05f ? ShiftEventOutcome.Avoided : ShiftEventOutcome.Hit;
                    if (severity > 0.05f)
                    {
                        shift.Roof.ApplyAcceleration(3.2f + 4f * severity, shift.RoofManned ? StationRules.ManualEfficiency : StationRules.ClunkyAutoEfficiency);
                        foreach (var a in shift.Sim.Agents) if (a.State != PassengerState.Alighted) shift.Sim.AdjustMood(a.Id, -0.12f * severity);
                    }
                    break;
                }
                case ShiftEventKind.LowBridge:
                {
                    var hit = shift.Roof.ApplyHazard(shift.RoofManned ? BridgeClearanceCrewM : BridgeClearanceM);
                    e.Effect = hit.Count; e.Outcome = hit.Count == 0 ? ShiftEventOutcome.Avoided : ShiftEventOutcome.Hit;
                    break;
                }
                case ShiftEventKind.RushHour:
                {
                    int n = shift.AddCrowdAt(e.Stop, 3 + (int)(_rng.NextFloat() * 3f), _rng);
                    e.Effect = n; e.Outcome = n > 0 ? ShiftEventOutcome.Hit : ShiftEventOutcome.Avoided;
                    break;
                }
                case ShiftEventKind.BlownFuse: shift.Mechanic.Fault(MechanicFault.Fuse); e.Outcome = ShiftEventOutcome.Hit; e.Effect = 1f; break;
                case ShiftEventKind.FlatTyre: shift.Mechanic.Fault(MechanicFault.Tyre); e.Outcome = ShiftEventOutcome.Hit; e.Effect = 1f; break;
            }
        }

        /// <summary>Localisation key of the text for an event in a phase: "event.pothole.warn", "event.pothole.hit", "event.pothole.avoided".</summary>
        public static string Key(ShiftEvent e, string what) => "event." + e.Kind.ToString().ToLowerInvariant() + "." + what;
    }
}
