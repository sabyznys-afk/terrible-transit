using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;

namespace TerribleTransit.Achievements
{
    /// <summary>
    /// Consumes fact batches and unlocks each achievement exactly once.
    /// Exactly once means: the <see cref="Unlocked"/> event fires once per id for the life of the saved progress, replaying a batch
    /// (or reloading the save and replaying) changes nothing, and the platform is asked to unlock an id once, then retried only by
    /// <see cref="SyncWithPlatform"/> while the platform has not confirmed it (offline, not yet initialised).
    /// Talks to <see cref="IPlatformService"/> only; the Steam wrapper itself is I02.
    /// </summary>
    public sealed class AchievementService
    {
        readonly IPlatformService _platform;
        AchievementProgress _progress;

        public AchievementService(IPlatformService platform, AchievementProgress progress = null)
        {
            _platform = platform ?? throw new ArgumentNullException(nameof(platform));
            _progress = progress ?? new AchievementProgress();
        }

        /// <summary>Fires once per achievement, after it is recorded locally and the platform has been asked.</summary>
        public event Action<AchievementDefinition> Unlocked;

        public AchievementProgress Progress => _progress;
        public bool IsUnlocked(string id) => _progress.IsUnlocked(id);
        public int UnlockedCount => _progress.Count;

        /// <summary>Replaces the progress, for example after loading a save. No event fires for ids that were already unlocked.</summary>
        public void Load(AchievementProgress progress) { _progress = progress ?? new AchievementProgress(); }

        /// <summary>Checks every not-yet-unlocked definition against the batch. Returns the ids newly unlocked by this call, in catalogue order.</summary>
        public IReadOnlyList<string> Consume(FactBatch batch)
        {
            var fresh = new List<string>();
            if (batch == null) return fresh;
            var all = AchievementCatalog.All;
            for (int i = 0; i < all.Count; i++)
            {
                var d = all[i];
                if (_progress.IsUnlocked(d.Id) || !d.IsMetBy(batch)) continue;
                _progress.Add(d.Id);
                fresh.Add(d.Id);
                _platform.UnlockAchievement(d.Id);        // a failure is not lost: SyncWithPlatform pushes it again later
                Unlocked?.Invoke(d);
            }
            return fresh;
        }

        /// <summary>
        /// Reconciles with the platform: ids unlocked here but not confirmed there are pushed; ids the platform already holds
        /// (another machine, Steam cloud) are adopted silently. Returns how many pushes were made.
        /// </summary>
        public int SyncWithPlatform()
        {
            int pushed = 0;
            foreach (var d in AchievementCatalog.All)
            {
                var there = _platform.IsAchievementUnlocked(d.Id);
                if (!there.IsOk) return pushed;                       // platform not available: leave everything as it is
                bool here = _progress.IsUnlocked(d.Id);
                if (here && !there.Value) { if (_platform.UnlockAchievement(d.Id).IsOk) pushed++; }
                else if (!here && there.Value) _progress.Add(d.Id);
            }
            return pushed;
        }
    }
}
