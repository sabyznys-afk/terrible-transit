using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;

namespace TerribleTransit.Passengers
{
    public enum NeedKind { Want, Peeve }

    /// <summary>One need of a passenger, derived from one Rule Card condition. LabelKey is a string-table key (never display text).</summary>
    public struct Need
    {
        public NeedKind Kind; public string WorldKey, LabelKey; public CompareOp Op; public float Threshold;
        /// <summary>The want holds / the peeve does NOT hold right now.</summary>
        public bool Met;
        /// <summary>0..1; 1 when met, otherwise how close the world is to meeting it.</summary>
        public float Satisfaction01;
    }

    /// <summary>One row of the Needs Board: a passenger, their mood and boredom and the needs from their Rule Card.</summary>
    public sealed class NeedsBoardRow
    {
        public int PassengerId; public string ArchetypeId; public float Mood, Boredom, Satisfaction01; public PassengerState State;
        public readonly List<Need> Needs = new List<Need>();
        public int Unmet { get { int n = 0; foreach (var x in Needs) if (!x.Met) n++; return n; } }
    }

    /// <summary>
    /// D06 Needs model: each passenger's needs come from their Rule Card (want conditions and peeve conditions) with the current satisfaction
    /// against the shared world state. Pure and deterministic: same cards and world, same board (rows ordered by passenger id).
    /// </summary>
    public static class PassengerNeeds
    {
        public const string LabelPrefix = "needs.key.", OverallKey = "needs.key.overall";

        public static string LabelFor(string worldKey) => worldKey == null ? OverallKey : LabelPrefix + worldKey.Replace('.', '_');

        static float Closeness(Condition c, IReadOnlyDictionary<string, float> world)
        {
            if (world == null || c.Key == null || !world.TryGetValue(c.Key, out var v) || float.IsNaN(v) || float.IsInfinity(v)) return 0f;
            float gap = Math.Abs(v - c.Value) / Math.Max(1f, Math.Abs(c.Value));
            return Math.Max(0f, Math.Min(0.99f, 1f - gap));
        }

        /// <summary>Needs of one card. A RuleCardData gives one need per condition; any other IRuleCard gives a single overall need from IsSatisfied.</summary>
        public static List<Need> Derive(IRuleCard card, IReadOnlyDictionary<string, float> world)
        {
            var list = new List<Need>();
            if (card == null) return list;
            if (card is RuleCardData data)
            {
                foreach (var c in data.WantAll)
                {
                    bool met = c.Holds(world);
                    list.Add(new Need { Kind = NeedKind.Want, WorldKey = c.Key, LabelKey = LabelFor(c.Key), Op = c.Op, Threshold = c.Value, Met = met, Satisfaction01 = met ? 1f : Closeness(c, world) });
                }
                foreach (var c in data.PeeveAny)
                {
                    bool met = !c.Holds(world);
                    // a peeve that holds: the further past the threshold, the less satisfied
                    float s = met ? 1f : 0.5f * Closeness(c, world);
                    list.Add(new Need { Kind = NeedKind.Peeve, WorldKey = c.Key, LabelKey = LabelFor(c.Key), Op = c.Op, Threshold = c.Value, Met = met, Satisfaction01 = s });
                }
                if (list.Count > 0) return list;
            }
            bool ok = card.IsSatisfied(world);
            list.Add(new Need { Kind = NeedKind.Want, WorldKey = null, LabelKey = OverallKey, Met = ok, Satisfaction01 = ok ? 1f : 0f });
            return list;
        }

        /// <summary>Overall satisfaction 0..1: the worst need (one unmet need is enough to spoil the ride). No needs = 1.</summary>
        public static float Satisfaction(IReadOnlyList<Need> needs)
        {
            if (needs == null || needs.Count == 0) return 1f;
            float m = 1f; foreach (var n in needs) m = Math.Min(m, n.Satisfaction01); return m;
        }

        /// <summary>The Needs Board: every passenger not yet alighted, ordered by id.</summary>
        public static List<NeedsBoardRow> Board(IReadOnlyList<PassengerAgent> agents, IReadOnlyDictionary<string, float> world)
        {
            var rows = new List<NeedsBoardRow>();
            if (agents == null) return rows;
            foreach (var a in agents)
            {
                if (a == null || a.State == PassengerState.Alighted) continue;
                var r = new NeedsBoardRow { PassengerId = a.Id, ArchetypeId = a.ArchetypeId, Mood = a.Mood, Boredom = a.Boredom, State = a.State };
                r.Needs.AddRange(Derive(a.Card, world));
                r.Satisfaction01 = Satisfaction(r.Needs);
                rows.Add(r);
            }
            rows.Sort((x, y) => x.PassengerId.CompareTo(y.PassengerId));
            return rows;
        }
    }
}
