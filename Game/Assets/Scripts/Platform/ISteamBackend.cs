using System;
using TerribleTransit.Save;

namespace TerribleTransit.Platform
{
    /// <summary>
    /// I02: the Steam adapter boundary. NOTHING IN THIS REPOSITORY IMPLEMENTS IT: there is no Steamworks SDK and no AppID here.
    /// An implementation wraps the Steamworks calls and nothing else; queues, conflict rules and offline behaviour live in
    /// <see cref="PlatformService"/> so they are tested without Steam. Register it with <see cref="SteamBackends.Factory"/>.
    /// A method may throw when Steam misbehaves: the service catches it and keeps what it could not deliver.
    /// </summary>
    public interface ISteamBackend
    {
        /// <summary>Start the API (SteamAPI.Init). False with a reason when Steam is not running.</summary>
        bool TryStart(out string why);
        void Stop();
        /// <summary>SteamAPI.RunCallbacks, once per frame.</summary>
        void RunCallbacks();
        bool Connected { get; }
        ulong UserId { get; }
        string UserName { get; }
        bool CloudEnabled { get; }
        /// <summary>SteamFriends.SetRichPresence.</summary>
        void SetRichPresence(string key, string value);
        void ClearRichPresence();
        /// <summary>SetAchievement followed by StoreStats. False when Steam did not take it.</summary>
        bool StoreAchievement(string id);
        bool HasAchievement(string id);
        /// <summary>SteamTimeline.AddTimelineEvent.</summary>
        void AddTimelineMarker(string title, double offsetSeconds);
        /// <summary>ISteamRemoteStorage as plain file read and write; IOException when it fails.</summary>
        ICloudBackend CloudFiles { get; }
        /// <summary>Whatever a lobby invite carries so that the session layer can connect.</summary>
        string CreateJoinTicket();
        /// <summary>An overlay invite was accepted.</summary>
        event Action<string> JoinRequested;
    }

    /// <summary>Where a Steam build plugs its adapter in, before the game creates the platform service
    /// (for example from a [RuntimeInitializeOnLoadMethod(BeforeSceneLoad)] in the adapter's own assembly). Null: offline.</summary>
    public static class SteamBackends
    {
        public static Func<ISteamBackend> Factory;
        public static ISteamBackend Create() => Factory?.Invoke();
    }
}
