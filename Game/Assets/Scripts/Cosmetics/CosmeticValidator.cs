using System;
using System.Collections.Generic;

namespace TerribleTransit.Cosmetics
{
    /// <summary>
    /// The "cosmetic validator" (G09 verify): checks a catalogue against the set's rules and returns every problem as text; empty means valid.
    /// Achievement ids are checked through the supplied predicate so this assembly needs no reference to the achievement assembly.
    /// </summary>
    public static class CosmeticValidator
    {
        public const int MaxRank = 10, MaxLevels = 20;

        public static List<string> Validate(CosmeticCatalog c, Func<string, bool> achievementExists)
        {
            var problems = new List<string>();
            if (c.Items.Count != CosmeticCatalog.ItemCount) problems.Add("item count " + c.Items.Count + " != " + CosmeticCatalog.ItemCount);
            if (c.Emotes.Count != CosmeticCatalog.EmoteCount) problems.Add("emote count " + c.Emotes.Count + " != " + CosmeticCatalog.EmoteCount);
            int ea = 0; foreach (var i in c.Items) if (i.EarlyAccess) ea++;
            if (ea != CosmeticCatalog.EarlyAccessItems) problems.Add("early access items " + ea + " != " + CosmeticCatalog.EarlyAccessItems);

            for (int s = 0; s < CosmeticCatalog.SlotCount; s++)
            {
                var slot = (CosmeticSlot)s; int n = 0, free = 0, legendary = 0;
                foreach (var i in c.InSlot(slot)) { n++; if (i.Unlock.Kind == UnlockKind.Always) free++; if (i.Rarity == Rarity.Legendary) legendary++; }
                if (n != CosmeticCatalog.ItemsPerSlot) problems.Add(slot + " has " + n + " items");
                if (free < 2) problems.Add(slot + " has fewer than 2 items available from the start");
                if (legendary < 1) problems.Add(slot + " has no top-tier item");
            }
            foreach (var i in c.Items) CheckRule(problems, i.Id, i.Unlock, achievementExists);
            foreach (var e in c.Emotes)
            {
                CheckRule(problems, e.Id, e.Unlock, achievementExists);
                if (e.Seconds <= 0 || e.Seconds > 10) problems.Add(e.Id + " has an unreasonable duration");
            }
            int freeEmotes = 0; foreach (var e in c.Emotes) if (e.Unlock.Kind == UnlockKind.Always) freeEmotes++;
            if (freeEmotes < CosmeticCatalog.WheelSize - 1) problems.Add("fewer free emotes than needed to fill most of the wheel");

            foreach (var i in c.Items)
            {
                try
                {
                    var m = CosmeticModels.Build(i.Id);
                    if (m.TriangleCount == 0 || m.TriangleCount > CosmeticModels.TriangleBudget) problems.Add(i.Id + " model has " + m.TriangleCount + " triangles");
                    CosmeticModels.SlotBounds(i.Slot, out var min, out var max);
                    m.Bounds(out float x0, out float y0, out float z0, out float x1, out float y1, out float z1);
                    if (x0 < min[0] - 1e-4f || y0 < min[1] - 1e-4f || z0 < min[2] - 1e-4f || x1 > max[0] + 1e-4f || y1 > max[1] + 1e-4f || z1 > max[2] + 1e-4f)
                        problems.Add(i.Id + " model is outside its slot bounds: " + x0 + "," + y0 + "," + z0 + " to " + x1 + "," + y1 + "," + z1);
                }
                catch (ArgumentException) { problems.Add(i.Id + " has no model"); }
            }
            return problems;
        }

        static void CheckRule(List<string> problems, string id, UnlockRule r, Func<string, bool> achievementExists)
        {
            switch (r.Kind)
            {
                case UnlockKind.Rank: if (r.Amount < 2 || r.Amount > MaxRank) problems.Add(id + " rank " + r.Amount + " out of range"); break;
                case UnlockKind.LevelsCompleted: if (r.Amount < 1 || r.Amount > MaxLevels) problems.Add(id + " level count " + r.Amount + " out of range"); break;
                case UnlockKind.Achievement: if (achievementExists != null && !achievementExists(r.AchievementId)) problems.Add(id + " needs unknown achievement " + r.AchievementId); break;
            }
        }
    }
}
