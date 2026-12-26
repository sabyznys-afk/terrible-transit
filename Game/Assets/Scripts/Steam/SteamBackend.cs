using System;
using System.Globalization;
using System.IO;
using TerribleTransit.Platform;
using TerribleTransit.Save;

namespace TerribleTransit.Steam
{
    /// <summary>
    /// I02: <see cref="ISteamBackend"/> over <see cref="ISteamNative"/>. Queues, conflicts and offline play stay in
    /// <see cref="PlatformService"/>. NEVER RUN AGAINST REAL STEAM: tested with a fake and without the library only.
    /// Not done: Timeline markers (no native signature we are sure of), lobbies and therefore join tickets and invites
    /// accepted while the game runs. See Documentation/Human/STEAM_SETUP.md.
    /// </summary>
    public sealed class SteamBackend : ISteamBackend
    {
        /// <summary>Marks a ticket as a Steam lobby id. The session layer cannot join one yet and refuses it.</summary>
        public const string LobbyTicketPrefix = "steam-lobby:";
        /// <summary>k_unMaxCloudFileChunkSize: the most one FileWrite takes.</summary>
        public const int MaxCloudFileBytes = 100 * 1024 * 1024;
        /// <summary>Steam starts a game with this and the lobby id when a lobby invite is accepted while it is not running.</summary>
        const string LobbyArgument = "+connect_lobby";

        readonly ISteamNative _native;
        readonly string[] _args;
        bool _started, _launchRead;

        public SteamBackend(ISteamNative native, string[] launchArguments = null)
        {
            _native = native ?? throw new ArgumentNullException(nameof(native));
            _args = launchArguments ?? new string[0];
            CloudFiles = new Remote(this);
        }

        public event Action<string> JoinRequested;

        public bool TryStart(out string why)
        {
            why = "";
            if (_started) return true;
            try
            {
                if (!_native.Init(out var error)) { why = "Steam did not start: " + error; return false; }
            }
            catch (DllNotFoundException) { why = "the Steam library (steam_api64) is not with the game"; return false; }
            catch (Exception e) { why = "the Steam library could not be used: " + e.Message; return false; }
            _started = true;
            ReadLaunchInvite();
            return true;
        }

        void ReadLaunchInvite()
        {
            if (_launchRead) return;
            _launchRead = true;
            int at = Array.IndexOf(_args, LobbyArgument);
            if (at >= 0 && at + 1 < _args.Length
                && ulong.TryParse(_args[at + 1], NumberStyles.None, CultureInfo.InvariantCulture, out var lobby) && lobby != 0)
                JoinRequested?.Invoke(LobbyTicketPrefix + lobby.ToString(CultureInfo.InvariantCulture));
        }

        public void Stop()
        {
            if (!_started) return;
            _started = false;
            _native.Shutdown();
        }

        public void RunCallbacks() { if (_started) _native.RunCallbacks(); }
        public bool Connected => _started && _native.LoggedOn();
        public ulong UserId => _started ? _native.SteamId() : 0;
        public string UserName => _started ? _native.PersonaName() : "";
        public bool CloudEnabled => _started && _native.CloudEnabledForAccount() && _native.CloudEnabledForApp();
        public ICloudBackend CloudFiles { get; }

        public void SetRichPresence(string key, string value) { if (_started) _native.SetRichPresence(key, value); }
        public void ClearRichPresence() { if (_started) _native.ClearRichPresence(); }

        /// <summary>True means the Steam client took it; Steam's later confirmation (UserStatsStored_t) is not awaited.</summary>
        public bool StoreAchievement(string id) => _started && _native.SetAchievement(id) && _native.StoreStats();
        public bool HasAchievement(string id) => _started && _native.GetAchievement(id, out var achieved) && achieved;

        public void AddTimelineMarker(string title, double offsetSeconds) { }
        public string CreateJoinTicket() => null;

        sealed class Remote : ICloudBackend
        {
            readonly SteamBackend _steam;
            public Remote(SteamBackend steam) { _steam = steam; }

            ISteamNative Native => _steam._started ? _steam._native : throw new IOException("Steam is not running");

            public byte[] Read(string name)
            {
                CloudNames.Require(name);
                var native = Native;
                if (!native.FileExists(name)) return null;
                int size = native.FileSize(name);
                if (size < 0 || size > MaxCloudFileBytes) throw new IOException("Steam Cloud size of " + name + ": " + size);
                var data = new byte[size];
                if (size > 0 && native.FileRead(name, data) != size) throw new IOException("short Steam Cloud read: " + name);
                return data;
            }

            public void Write(string name, byte[] data)
            {
                CloudNames.Require(name);
                if (data == null) throw new ArgumentNullException(nameof(data));
                var native = Native;
                if (data.Length > MaxCloudFileBytes) throw new IOException("too large for Steam Cloud: " + name);
                if (!native.FileWrite(name, data)) throw new IOException("Steam Cloud refused the write: " + name);
            }
        }
    }
}
