using System;
using System.Collections.Generic;
using System.Globalization;
using TerribleTransit.Contracts;

namespace TerribleTransit.Passengers
{
    public enum CompareOp { Lt, Le, Gt, Ge, Eq, Ne }

    /// <summary>One test against the world state, e.g. bus.noise > 70. A missing key never satisfies a condition.</summary>
    public readonly struct Condition
    {
        public readonly string Key; public readonly CompareOp Op; public readonly float Value;
        public Condition(string key, CompareOp op, float value) { Key = key; Op = op; Value = value; }

        public bool Holds(IReadOnlyDictionary<string, float> world)
        {
            if (world == null || Key == null || !world.TryGetValue(Key, out var v) || float.IsNaN(v)) return false;
            switch (Op)
            {
                case CompareOp.Lt: return v < Value;
                case CompareOp.Le: return v <= Value;
                case CompareOp.Gt: return v > Value;
                case CompareOp.Ge: return v >= Value;
                case CompareOp.Eq: return Math.Abs(v - Value) < 1e-4f;
                default: return Math.Abs(v - Value) >= 1e-4f;
            }
        }
    }

    /// <summary>
    /// Data-driven Rule Card. Want/Peeve/Quirk are string-table KEYS (L01), not display text.
    /// Satisfied = every Want condition holds AND no Peeve condition holds. No wants + no peeves = satisfied.
    /// </summary>
    public sealed class RuleCardData : IRuleCard
    {
        public string CardId, ArchetypeId;
        public string Want { get; set; } public string Peeve { get; set; } public string Quirk { get; set; }
        public List<Condition> WantAll = new List<Condition>();     // all must hold
        public List<Condition> PeeveAny = new List<Condition>();    // any one violates
        public List<NeedRule> Needs = new List<NeedRule>();         // D06: what this passenger asks for, and when

        public bool IsSatisfied(IReadOnlyDictionary<string, float> worldState)
        {
            foreach (var c in WantAll) if (!c.Holds(worldState)) return false;
            foreach (var c in PeeveAny) if (c.Holds(worldState)) return false;
            return true;
        }
    }

    /// <summary>
    /// Text schema (see rulecards.schema.md):  card: id / archetype: id / want_key: k / peeve_key: k / quirk_key: k /
    /// want: key op value / peeve: key op value   (op: &lt; &lt;= &gt; &gt;= == !=). '#' starts a comment. Never throws.
    /// </summary>
    public static class RuleCardParser
    {
        public static Result<List<RuleCardData>> Parse(string text)
        {
            if (text == null) return Result<List<RuleCardData>>.Fail(ErrorCode.InvalidArgument, "text is null");
            if (text.Length > 1_000_000) return Result<List<RuleCardData>>.Fail(ErrorCode.Oversize, "file > 1 MB");
            var cards = new List<RuleCardData>(); RuleCardData cur = null; var seen = new HashSet<string>(); int n = 0;
            foreach (var raw in text.Split('\n'))
            {
                n++; string line = raw; int h = line.IndexOf('#'); if (h >= 0) line = line.Substring(0, h); line = line.Trim();
                if (line.Length == 0) continue;
                int c = line.IndexOf(':'); if (c <= 0) return Bad(n, "expected key: value");
                string key = line.Substring(0, c).Trim(), val = line.Substring(c + 1).Trim();
                if (key == "card")
                {
                    if (val.Length == 0 || !seen.Add(val)) return Bad(n, "card id missing or duplicate");
                    cur = new RuleCardData { CardId = val }; cards.Add(cur); continue;
                }
                if (cur == null) return Bad(n, "line before first card:");
                switch (key)
                {
                    case "archetype": cur.ArchetypeId = val; break;
                    case "want_key": cur.Want = val; break;
                    case "peeve_key": cur.Peeve = val; break;
                    case "quirk_key": cur.Quirk = val; break;
                    case "want": case "peeve":
                        var cond = ParseCondition(val); if (!cond.IsOk) return Bad(n, cond.Detail);
                        (key == "want" ? cur.WantAll : cur.PeeveAny).Add(cond.Value); break;
                    case "need":
                        int sp = val.IndexOf(' '); string what = sp > 0 ? val.Substring(0, sp) : val;
                        NeedKind kind = what == "music" ? NeedKind.Music : what == "quiet" ? NeedKind.Quiet : what == "smooth" ? NeedKind.SmoothRide : what == "chat" ? NeedKind.Chat : NeedKind.None;
                        if (kind == NeedKind.None) return Bad(n, "unknown need " + what);
                        var when = ParseCondition(sp > 0 ? val.Substring(sp + 1) : ""); if (!when.IsOk) return Bad(n, when.Detail);
                        cur.Needs.Add(new NeedRule { Kind = kind, When = when.Value }); break;
                    default: return Bad(n, "unknown key " + key);
                }
            }
            return Result<List<RuleCardData>>.Ok(cards);
        }

        public static Result<Condition> ParseCondition(string s)
        {
            var parts = (s ?? "").Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 3) return Result<Condition>.Fail(ErrorCode.Malformed, "condition needs: key op value");
            CompareOp op;
            switch (parts[1]) { case "<": op = CompareOp.Lt; break; case "<=": op = CompareOp.Le; break; case ">": op = CompareOp.Gt; break; case ">=": op = CompareOp.Ge; break; case "==": op = CompareOp.Eq; break; case "!=": op = CompareOp.Ne; break; default: return Result<Condition>.Fail(ErrorCode.Malformed, "bad operator " + parts[1]); }
            if (!float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var v) || float.IsNaN(v) || float.IsInfinity(v)) return Result<Condition>.Fail(ErrorCode.Malformed, "bad number " + parts[2]);
            return Result<Condition>.Ok(new Condition(parts[0], op, v));
        }

        static Result<List<RuleCardData>> Bad(int line, string why) => Result<List<RuleCardData>>.Fail(ErrorCode.Malformed, "line " + line + ": " + why);
    }
}