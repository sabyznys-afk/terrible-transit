using System;
using System.Collections.Generic;

namespace TerribleTransit.Contracts
{
    public enum PlatformState { Uninitialized, Initializing, Online, Offline, Faulted }
    public struct CloudFileInfo { public string Name; public long SizeBytes; public long ModifiedUnixMs; public uint Crc32; }
    public struct CloudConflict { public string Name; public CloudFileInfo Local, Remote; }
    public enum CloudChoice { KeepLocal, KeepRemote }

    /// <summary>
    /// Platform (Steam) boundary. Everything Steam-specific lives behind this; game code never references Steamworks directly (I02).
    /// LIFECYCLE: Uninitialized -> Initializing -> Online | Offline (Steam not running: game still playable, Cloud/achievements queue) ; Faulted terminal.
    /// RunCallbacks() must be called once per frame by the app shell. Offline mode: writes are queued and flushed on reconnect; never lost silently.
    /// CLOUD: no silent overwrite (E07): when remote and local differ and both changed since last sync, CloudConflictDetected fires and
    /// ResolveConflict(choice) is required; the unchosen copy is kept as a .conflict backup.
    /// </summary>
    public interface IPlatformService
    {
        PlatformState State { get; }
        PlayerId LocalUser { get; }
        string LocalUserName { get; }
        bool CloudEnabled { get; }

        Result Initialize();
        void Shutdown();
        void RunCallbacks();

        Result SetRichPresence(string key, string value);
        Result ClearRichPresence();
        Result UnlockAchievement(string id);                   // idempotent; unlocking twice => Ok, fires once (E08 acceptance)
        Result<bool> IsAchievementUnlocked(string id);
        Result TimelineMarker(string title, double offsetSeconds);

        Result<string> CreateJoinTicket();                     // opaque string the lobby/invite carries; consumed by ISessionService.Join
        event Action<string> JoinRequested;                    // overlay invite accepted

        Result CloudWrite(string name, byte[] data);
        Result<byte[]> CloudRead(string name);
        Result<CloudFileInfo> CloudStat(string name);
        Result ResolveConflict(string name, CloudChoice choice);
        event Action<CloudConflict> CloudConflictDetected;
    }

    public interface IVoiceService
    {
        bool Available { get; }                                // false => ping-only play still fully supported (F-022)
        Result Start(); void Stop();
        Result SetMuted(PlayerId player, bool muted);
        Result SetPushToTalk(bool enabled);
        event Action<PlayerId, bool> Speaking;
    }

    public readonly struct FareBreakdown
    {
        public readonly double Base, BonusApplied, BonusCapped, Total; public readonly bool WasDuplicate;
        public FareBreakdown(double b, double applied, double capped, double total, bool dup) { Base = b; BonusApplied = applied; BonusCapped = capped; Total = total; WasDuplicate = dup; }
    }

    public static class EconomyConstants { public const double ChaosBonusCap = 0.35; /* F-091: bonus never exceeds 35 percent of base fare */ }

    public interface IEconomyService
    {
        double Get(Currency c);
        /// <summary>rewardId must be unique per reward grant (e.g. "{shiftId}:{stopIndex}:{passengerId}"). A repeated id returns Ok with WasDuplicate=true and changes nothing (duplicate-reward protection, multiplayer recovery).</summary>
        Result<FareBreakdown> AwardFare(string rewardId, double baseFare, double chaosBonusRaw);
        Result TrySpend(Currency c, double amount, string reason);        // InsufficientFunds => Denied
        float StarsRolling { get; }
        int Rank { get; }
        event Action<Currency, double> Changed;
    }
}
