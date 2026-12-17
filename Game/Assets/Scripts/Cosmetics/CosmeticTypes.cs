using System;
using System.Collections.Generic;

namespace TerribleTransit.Cosmetics
{
    /// <summary>Where a cosmetic is worn. One item per slot. BusDecal and BusOrnament dress the bus, the others the driver.</summary>
    public enum CosmeticSlot { Hat = 0, Face = 1, Body = 2, Back = 3, BusDecal = 4, BusOrnament = 5 }

    /// <summary>PROVISIONAL tiers. They only sort and colour the picker; nothing is bought with money (no real-money items).</summary>
    public enum Rarity { Common = 0, Uncommon = 1, Rare = 2, Legendary = 3 }

    public enum UnlockKind { Always, Rank, LevelsCompleted, Achievement }

    /// <summary>
    /// How an item becomes usable, as data. Rank is the company rank 1-10 (Meta.Ranks), LevelsCompleted counts finished levels,
    /// Achievement names an id of the achievement catalogue. No currency and no real money are involved.
    /// </summary>
    public readonly struct UnlockRule
    {
        public readonly UnlockKind Kind; public readonly int Amount; public readonly string AchievementId;
        UnlockRule(UnlockKind k, int amount, string ach) { Kind = k; Amount = amount; AchievementId = ach; }
        public static UnlockRule Always() => new UnlockRule(UnlockKind.Always, 0, null);
        public static UnlockRule Rank(int rank) => new UnlockRule(UnlockKind.Rank, rank, null);
        public static UnlockRule Levels(int count) => new UnlockRule(UnlockKind.LevelsCompleted, count, null);
        public static UnlockRule Achievement(string id) => new UnlockRule(UnlockKind.Achievement, 0, id);

        public bool IsMetBy(UnlockProgress p)
        {
            switch (Kind)
            {
                case UnlockKind.Always: return true;
                case UnlockKind.Rank: return p != null && p.Rank >= Amount;
                case UnlockKind.LevelsCompleted: return p != null && p.LevelsCompleted >= Amount;
                case UnlockKind.Achievement: return p != null && p.HasAchievement(AchievementId);
                default: return false;
            }
        }

        /// <summary>Localisation key of the "how to get it" hint; "{0}" is the amount, or for achievements the achievement name.</summary>
        public string HintKey
        {
            get
            {
                switch (Kind)
                {
                    case UnlockKind.Rank: return "cos.lock.rank";
                    case UnlockKind.LevelsCompleted: return "cos.lock.levels";
                    case UnlockKind.Achievement: return "cos.lock.achievement";
                    default: return "cos.lock.free";
                }
            }
        }
    }

    /// <summary>What the profile knows about progress; the game fills it from Meta.Ranks, level progress and the achievement store.</summary>
    public sealed class UnlockProgress
    {
        readonly HashSet<string> _achievements = new HashSet<string>(StringComparer.Ordinal);
        public int Rank { get; set; } = 1;
        public int LevelsCompleted { get; set; }
        public void GrantAchievement(string id) { if (!string.IsNullOrEmpty(id)) _achievements.Add(id); }
        public void RevokeAchievement(string id) { if (id != null) _achievements.Remove(id); }
        public bool HasAchievement(string id) => id != null && _achievements.Contains(id);
        public UnlockProgress Clone()
        {
            var c = new UnlockProgress { Rank = Rank, LevelsCompleted = LevelsCompleted };
            foreach (var a in _achievements) c._achievements.Add(a);
            return c;
        }
    }

    /// <summary>One wearable. The id is lower case [a-z0-9_.] (it goes into the save), "slot.name".</summary>
    public sealed class CosmeticItem
    {
        public readonly string Id; public readonly CosmeticSlot Slot; public readonly Rarity Rarity; public readonly UnlockRule Unlock; public readonly bool EarlyAccess;
        public CosmeticItem(string id, CosmeticSlot slot, Rarity rarity, UnlockRule unlock, bool earlyAccess)
        { Id = id; Slot = slot; Rarity = rarity; Unlock = unlock; EarlyAccess = earlyAccess; }
        public string NameKey => "cos." + Id + ".name";
    }

    /// <summary>One emote for the emote wheel. Id is "emote.name".</summary>
    public sealed class EmoteDefinition
    {
        public readonly string Id; public readonly Rarity Rarity; public readonly UnlockRule Unlock; public readonly bool EarlyAccess;
        /// <summary>PROVISIONAL seconds the animation plays; the animation itself is a later art task.</summary>
        public readonly double Seconds;
        public EmoteDefinition(string id, Rarity rarity, UnlockRule unlock, bool earlyAccess, double seconds)
        { Id = id; Rarity = rarity; Unlock = unlock; EarlyAccess = earlyAccess; Seconds = seconds; }
        public string NameKey => "cos." + Id + ".name";
    }

    public static class CosmeticKeys
    {
        public static string SlotKey(CosmeticSlot s) => "cos.slot." + SlotTag(s);
        public static string RarityKey(Rarity r) => "cos.rarity." + r.ToString().ToLowerInvariant();

        /// <summary>Short tag of a slot in the save text and in localisation keys.</summary>
        public static string SlotTag(CosmeticSlot s)
        {
            switch (s)
            {
                case CosmeticSlot.Hat: return "hat";
                case CosmeticSlot.Face: return "face";
                case CosmeticSlot.Body: return "body";
                case CosmeticSlot.Back: return "back";
                case CosmeticSlot.BusDecal: return "decal";
                default: return "ornament";
            }
        }

        public static bool TryParseSlotTag(string tag, out CosmeticSlot slot)
        {
            for (int i = 0; i < CosmeticCatalog.SlotCount; i++)
                if (SlotTag((CosmeticSlot)i) == tag) { slot = (CosmeticSlot)i; return true; }
            slot = CosmeticSlot.Hat; return false;
        }

        /// <summary>Every key the cosmetics need in every localisation table (item and emote names, slot and rarity names, lock hints).</summary>
        public static IReadOnlyList<string> All(CosmeticCatalog catalog)
        {
            var keys = new List<string>();
            foreach (var i in catalog.Items) keys.Add(i.NameKey);
            foreach (var e in catalog.Emotes) keys.Add(e.NameKey);
            for (int s = 0; s < CosmeticCatalog.SlotCount; s++) keys.Add(SlotKey((CosmeticSlot)s));
            for (int r = 0; r <= (int)Rarity.Legendary; r++) keys.Add(RarityKey((Rarity)r));
            keys.Add("cos.lock.free"); keys.Add("cos.lock.rank"); keys.Add("cos.lock.levels"); keys.Add("cos.lock.achievement");
            return keys;
        }
    }
}
