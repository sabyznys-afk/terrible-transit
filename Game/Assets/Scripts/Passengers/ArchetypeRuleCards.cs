using System.Collections.Generic;
using TerribleTransit.Contracts;

namespace TerribleTransit.Passengers
{
    /// <summary>
    /// D04/D05: the 16 archetype Rule Cards for runtime use. Cards/archetypes.rulecards.txt is not loadable in a player build,
    /// so the same conditions live here (a test fails if the two differ). Every number is PROVISIONAL.
    /// World keys: bus.speed (m/s), bus.lurch (horizontal acceleration, m/s^2), bus.noise (0..100).
    /// </summary>
    public static class ArchetypeRuleCards
    {
        // archetype id, want, peeve
        static readonly string[,] Rules =
        {
            { "carl", "bus.noise <= 50", "bus.lurch > 5" },
            { "gertrude", "bus.noise <= 60", "bus.lurch > 2" },
            { "zed", "bus.noise <= 50", "bus.speed > 18" },
            { "brad", "bus.noise >= 40", "bus.speed > 22" },
            { "stan", "bus.speed <= 14", "bus.lurch > 3" },
            { "sally", "bus.noise <= 50", "bus.lurch > 3" },
            { "chad", "bus.speed <= 22", "bus.noise > 65" },
            { "karen", "bus.noise <= 50", "bus.speed > 15" },
            { "ron_and_rhonda", "bus.speed <= 18", "bus.lurch > 3.5" },
            { "tina", "bus.noise <= 65", "bus.lurch > 3.5" },
            { "ian", "bus.noise <= 50", "bus.lurch > 4" },
            { "sid", "bus.noise >= 20", "bus.speed > 20" },
            { "rita", "bus.speed <= 16", "bus.lurch > 2.5" },
            { "pete", "bus.speed <= 16", "bus.noise > 50" },
            { "frank", "bus.speed <= 15", "bus.lurch > 2.5" },
            { "cathy", "bus.noise >= 30", "bus.speed > 20" },
        };

        /// <summary>A new card (safe to modify) for one archetype; null for an unknown id.</summary>
        public static RuleCardData Create(string archetypeId, string cardId = null)
        {
            for (int i = 0; i < Rules.GetLength(0); i++)
            {
                if (Rules[i, 0] != archetypeId) continue;
                string prefix = "card." + archetypeId + ".";
                var card = new RuleCardData { CardId = cardId ?? archetypeId, ArchetypeId = archetypeId, Want = prefix + "want", Peeve = prefix + "peeve", Quirk = prefix + "quirk" };
                card.WantAll.Add(RuleCardParser.ParseCondition(Rules[i, 1]).Value);
                card.PeeveAny.Add(RuleCardParser.ParseCondition(Rules[i, 2]).Value);
                return card;
            }
            return null;
        }
    }
}
