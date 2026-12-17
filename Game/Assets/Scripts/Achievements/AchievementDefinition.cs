using System;

namespace TerribleTransit.Achievements
{
    public enum Compare { AtLeast, AtMost }

    /// <summary>One condition over one fact.</summary>
    public readonly struct Clause
    {
        public readonly FactId Fact; public readonly Compare Op; public readonly double Threshold;
        public Clause(FactId fact, Compare op, double threshold) { Fact = fact; Op = op; Threshold = threshold; }

        public bool Holds(FactBatch b)
        {
            if (b == null || !b.TryGet(Fact, out double v)) return false;
            return Op == Compare.AtLeast ? v >= Threshold : v <= Threshold;
        }
    }

    public enum AchievementGroup { Shift, Economy, Station, Level, Recovery, Crew }

    /// <summary>
    /// A data-only achievement. <see cref="Id"/> is also the id handed to IPlatformService.UnlockAchievement.
    /// Texts live in the localisation tables under <see cref="NameKey"/> and <see cref="DescriptionKey"/>; "{0}" in a description is the first clause's threshold.
    /// </summary>
    public sealed class AchievementDefinition
    {
        public readonly string Id; public readonly AchievementGroup Group; public readonly Clause[] Clauses;
        public AchievementDefinition(string id, AchievementGroup group, params Clause[] clauses)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("id");
            if (clauses == null || clauses.Length == 0) throw new ArgumentException("an achievement needs a condition");
            Id = id; Group = group; Clauses = clauses;
        }
        public string NameKey => "ach." + Id + ".name";
        public string DescriptionKey => "ach." + Id + ".desc";

        public bool IsMetBy(FactBatch b)
        {
            for (int i = 0; i < Clauses.Length; i++) if (!Clauses[i].Holds(b)) return false;
            return true;
        }
    }
}
