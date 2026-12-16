namespace TerribleTransit.Meta
{
    public enum ContractTier { Tier1, Tier2, Endgame }

    /// <summary>
    /// When contract tiers open (F-096). Only the unlock rule: the contracts themselves are content (K06). The requirements
    /// are PROVISIONAL. Stages are 0-based (0 is S1).
    /// </summary>
    public static class ContractTiers
    {
        public static int MinStage(ContractTier tier) => tier == ContractTier.Tier1 ? 0 : tier == ContractTier.Tier2 ? 2 : 3;
        public static int MinRank(ContractTier tier) => tier == ContractTier.Tier1 ? 1 : tier == ContractTier.Tier2 ? 4 : 8;

        public static bool IsOpen(ContractTier tier, int stage, int rank) =>
            tier >= ContractTier.Tier1 && tier <= ContractTier.Endgame && stage >= MinStage(tier) && rank >= MinRank(tier);

        public static string NameKey(ContractTier tier) =>
            tier == ContractTier.Tier1 ? "economy.contract.tier1" : tier == ContractTier.Tier2 ? "economy.contract.tier2" : "economy.contract.endgame";
    }
}
