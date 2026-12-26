using System;
using System.IO;
using TerribleTransit.Platform;
using TerribleTransit.Save;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// I02 wiring: the platform service of the running game (achievements, rich presence, timeline markers, cloud). Without a
    /// Steam adapter (<see cref="SteamBackends.Factory"/>) it is offline and keeps everything on this PC.
    /// </summary>
    public sealed partial class DemoGame
    {
        /// <summary>Command-line switch: a shared or synced folder that holds the cloud copy of the company.</summary>
        public const string CloudDirArg = "-cloudDir";

        PlatformService _platform;
        bool _platformOnDisk, _markedFinish;
        string _presenceShown;

        public PlatformService Platform => _platform ?? (_platform = CreatePlatform());

        PlatformService CreatePlatform()
        {
            // only a played game writes to this PC or talks to Steam: tests, pictures, the smoke run and the demo stay in memory
            _platformOnDisk = KeepProgress && !Unattended && !DemoMode && SmokeRun.RequestedFolder() == null;
            var platform = new PlatformService(_platformOnDisk ? Path.Combine(Application.persistentDataPath, "Platform") : null,
                _platformOnDisk ? SteamBackends.Create() : null, _platformOnDisk ? CloudFolder() : null);
            platform.Initialize();
            _presenceShown = null;
            return platform;
        }

        static ICloudBackend CloudFolder()
        {
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, CloudDirArg);
            return at >= 0 && at + 1 < args.Length ? new DirectoryCloudBackend(args[at + 1]) : null;
        }

        // a run that keeps nothing starts each loaded company with a clean platform
        void ForgetPlatform()
        {
            if (_platform == null || _platformOnDisk) return;
            _platform.Shutdown(); _platform = null;
        }

        void TickPlatform()
        {
            if (_platform == null || _loc == null) return;
            _platform.RunCallbacks();
            string status = _loc.T(InDepot || Menu != null && Menu.Open ? "platform.presence.menu" : "platform.presence.shift");
            if (status != _presenceShown) { _presenceShown = status; _platform.SetRichPresence("status", status); }
            bool finished = ShiftStars > 0;
            if (finished && !_markedFinish) _platform.TimelineMarker(_loc.T("platform.timeline.shift_done"), 0);
            _markedFinish = finished;
        }
    }
}
