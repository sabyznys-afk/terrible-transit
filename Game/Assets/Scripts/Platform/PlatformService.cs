using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using TerribleTransit.Contracts;
using TerribleTransit.Save;

namespace TerribleTransit.Platform
{
    /// <summary>
    /// I02: <see cref="IPlatformService"/>. Works complete without Steam: achievements, presence, timeline and cloud writes are
    /// kept on this machine and handed to the Steam adapter when there is one and it is connected.
    /// Cloud: <see cref="CloudWrite"/> never replaces a copy this machine has not seen (Conflict, then
    /// <see cref="ResolveConflict"/>). The cloud is the adapter's remote storage, or a plain folder (a shared or synced directory)
    /// given to the constructor, or nothing.
    /// </summary>
    public sealed class PlatformService : IPlatformService
    {
        public const string StateFileName = "platform_state.ttlocal";
        const string QueueFolder = "cloudqueue", ConflictSuffix = ".conflict";
        const int MaxTimeline = 256;

        readonly string _dir;                       // null: nothing is written to disk
        readonly ISteamBackend _steam; readonly ICloudBackend _folder;
        readonly HashSet<string> _unlocked = new HashSet<string>(StringComparer.Ordinal), _pending = new HashSet<string>(StringComparer.Ordinal);
        readonly Dictionary<string, uint> _seen = new Dictionary<string, uint>(StringComparer.Ordinal);       // cloud name -> CRC this machine has seen
        readonly Dictionary<string, byte[]> _queued = new Dictionary<string, byte[]>(StringComparer.Ordinal); // writes not yet in the cloud
        readonly Dictionary<string, string> _presence = new Dictionary<string, string>(StringComparer.Ordinal);
        readonly List<string> _timeline = new List<string>();
        bool _steamStarted;

        public PlatformService(string dataDirectory, ISteamBackend steam = null, ICloudBackend folderCloud = null)
        {
            _dir = string.IsNullOrEmpty(dataDirectory) ? null : dataDirectory;
            _steam = steam; _folder = folderCloud;
            CloudBackend = new Raw(this);
        }

        public PlatformState State { get; private set; } = PlatformState.Uninitialized;
        /// <summary>Why the service is offline; empty while online.</summary>
        public string Problem { get; private set; } = "";
        public PlayerId LocalUser => _steamStarted ? Try(() => new PlayerId(_steam.UserId), PlayerId.None) : PlayerId.None;
        public string LocalUserName => _steamStarted ? Try(() => _steam.UserName, "") : "";
        public bool CloudEnabled => State != PlatformState.Uninitialized && Files != null;
        /// <summary>Markers of this session. A marker made while offline is not replayed into Steam later.</summary>
        public IReadOnlyList<string> Timeline => _timeline;
        public int PendingAchievements => _pending.Count;

        /// <summary>
        /// Plain read and write of the cloud files, IOException when there is no cloud. No conflict guard: it is for the save
        /// coordinator (<see cref="SyncCoordinator"/>), which decides by save lineage and keeps a backup of whatever it replaces.
        /// </summary>
        public ICloudBackend CloudBackend { get; }

        Action<string> _joinRequested;
        string _heldInvite;                         // accepted before anyone listened (a cold start from an invite)

        /// <summary>An invite that nobody has heard yet is kept (the latest one only) and handed to the first listener.</summary>
        public event Action<string> JoinRequested
        {
            add { _joinRequested += value; DeliverInvite(); }
            remove { _joinRequested -= value; }
        }
        public event Action<CloudConflict> CloudConflictDetected;

        bool Ready => State != PlatformState.Uninitialized;
        bool Online => State == PlatformState.Online;
        ICloudBackend Files => _folder ?? (Online ? Try(() => _steam.CloudEnabled ? _steam.CloudFiles : null, null) : null);

        static T Try<T>(Func<T> call, T otherwise) { try { return call(); } catch (Exception) { return otherwise; } }
        static bool Try(Action call) { try { call(); return true; } catch (Exception) { return false; } }

        // ------------------------------------------------------------ lifecycle
        public Result Initialize()
        {
            if (Ready) return Result.Fail(ErrorCode.InvalidState, "already initialised");
            LoadState();
            State = PlatformState.Initializing;
            string why = "no Steam adapter in this build";
            if (_steam != null)
            {
                Try(() => _steam.JoinRequested += OnJoinRequested);     // first: the launch invite may come from TryStart
                try { _steamStarted = _steam.TryStart(out why); }
                catch (Exception e) { _steamStarted = false; why = e.Message; }
                if (!_steamStarted) { Try(() => _steam.JoinRequested -= OnJoinRequested); _heldInvite = null; }
            }
            State = _steamStarted ? PlatformState.Online : PlatformState.Offline;
            Problem = _steamStarted ? "" : why ?? "";
            Flush();
            DeliverInvite();
            return Result.Ok;
        }

        public void Shutdown()
        {
            if (!Ready) return;
            SaveState();
            if (_steamStarted) { Try(() => _steam.JoinRequested -= OnJoinRequested); Try(_steam.Stop); }
            _steamStarted = false; _presence.Clear(); _heldInvite = null;
            State = PlatformState.Uninitialized;
        }

        public void RunCallbacks()
        {
            if (!Ready || !_steamStarted) return;
            Try(_steam.RunCallbacks);
            bool connected = Try(() => _steam.Connected, false);
            if (connected == Online) return;
            State = connected ? PlatformState.Online : PlatformState.Offline;
            Problem = connected ? "" : "Steam connection lost";
            if (connected) Flush();
        }

        void OnJoinRequested(string ticket)
        {
            if (string.IsNullOrEmpty(ticket)) return;
            _heldInvite = ticket;
            DeliverInvite();
        }

        // not during Initialize: whoever joins needs a service that has finished starting
        void DeliverInvite()
        {
            var ticket = _heldInvite;
            if (ticket == null || _joinRequested == null || State == PlatformState.Initializing) return;
            _heldInvite = null;
            _joinRequested(ticket);
        }

        /// <summary>Hand over everything that waited: achievements, presence, queued cloud writes. Safe to call at any time.</summary>
        public void Flush()
        {
            if (!Ready) return;
            bool changed = false;
            if (Online)
            {
                foreach (var id in new List<string>(_pending))
                    if (Try(() => _steam.StoreAchievement(id), false)) { _pending.Remove(id); changed = true; }
                foreach (var pair in _presence) Try(() => _steam.SetRichPresence(pair.Key, pair.Value));
            }
            foreach (var name in new List<string>(_queued.Keys)) CloudWrite(name, _queued[name]);
            if (changed) SaveState();
        }

        // ------------------------------------------------------------ presence, achievements, timeline
        public Result SetRichPresence(string key, string value)
        {
            if (!Ready) return Result.Fail(ErrorCode.InvalidState);
            if (string.IsNullOrEmpty(key) || value == null) return Result.Fail(ErrorCode.InvalidArgument, "presence");
            _presence[key] = value;
            if (Online) Try(() => _steam.SetRichPresence(key, value));
            return Result.Ok;
        }

        public Result ClearRichPresence()
        {
            _presence.Clear();
            if (Online) Try(_steam.ClearRichPresence);
            return Result.Ok;
        }

        static bool ValidId(string id) => !string.IsNullOrEmpty(id) && CloudNames.IsValid(id);

        public Result UnlockAchievement(string id)
        {
            if (!Ready) return Result.Fail(ErrorCode.InvalidState);
            if (!ValidId(id)) return Result.Fail(ErrorCode.InvalidArgument, "achievement id");
            if (!_unlocked.Add(id)) return Result.Ok;
            if (!Online || !Try(() => _steam.StoreAchievement(id), false)) _pending.Add(id);
            SaveState();
            return Result.Ok;
        }

        public Result<bool> IsAchievementUnlocked(string id)
        {
            if (!Ready) return Result<bool>.Fail(ErrorCode.InvalidState);
            if (!ValidId(id)) return Result<bool>.Fail(ErrorCode.InvalidArgument, "achievement id");
            return Result<bool>.Ok(_unlocked.Contains(id) || Online && Try(() => _steam.HasAchievement(id), false));
        }

        public Result TimelineMarker(string title, double offsetSeconds)
        {
            if (!Ready) return Result.Fail(ErrorCode.InvalidState);
            if (string.IsNullOrEmpty(title) || double.IsNaN(offsetSeconds) || double.IsInfinity(offsetSeconds)) return Result.Fail(ErrorCode.InvalidArgument, "marker");
            if (_timeline.Count == MaxTimeline) _timeline.RemoveAt(0);
            _timeline.Add(title);
            if (Online) Try(() => _steam.AddTimelineMarker(title, offsetSeconds));
            return Result.Ok;
        }

        public Result<string> CreateJoinTicket()
        {
            if (!Ready) return Result<string>.Fail(ErrorCode.InvalidState);
            if (!Online) return Result<string>.Fail(ErrorCode.Unsupported, "offline: join by address");
            var ticket = Try(() => _steam.CreateJoinTicket(), null);
            return string.IsNullOrEmpty(ticket) ? Result<string>.Fail(ErrorCode.Io, "no ticket") : Result<string>.Ok(ticket);
        }

        // ------------------------------------------------------------ cloud
        static uint Crc(byte[] d) => Contracts.Crc32.Compute(d, 0, d.Length);

        public Result CloudWrite(string name, byte[] data)
        {
            if (!Ready) return Result.Fail(ErrorCode.InvalidState);
            if (!CloudNames.IsValid(name) || data == null) return Result.Fail(ErrorCode.InvalidArgument, "cloud file");
            var copy = (byte[])data.Clone();
            var files = Files;
            if (files == null) return Queue(name, copy);
            try
            {
                var remote = files.Read(name);
                uint crc = Crc(copy);
                if (remote != null && Crc(remote) != crc && (!_seen.TryGetValue(name, out var seen) || Crc(remote) != seen))
                {
                    Queue(name, copy);
                    CloudConflictDetected?.Invoke(new CloudConflict
                    {
                        Name = name,
                        Local = new CloudFileInfo { Name = name, SizeBytes = copy.Length, Crc32 = crc },
                        Remote = new CloudFileInfo { Name = name, SizeBytes = remote.Length, Crc32 = Crc(remote) }
                    });
                    return Result.Fail(ErrorCode.Conflict, name);
                }
                files.Write(name, copy);
                _seen[name] = crc; Unqueue(name); SaveState();
                return Result.Ok;
            }
            catch (Exception) { return Queue(name, copy); }
        }

        public Result<byte[]> CloudRead(string name)
        {
            if (!Ready) return Result<byte[]>.Fail(ErrorCode.InvalidState);
            if (!CloudNames.IsValid(name)) return Result<byte[]>.Fail(ErrorCode.InvalidArgument, "cloud file");
            var files = Files;
            if (files == null) return Result<byte[]>.Fail(ErrorCode.Io, "no cloud");
            try
            {
                var data = files.Read(name);
                if (data == null) return Result<byte[]>.Fail(ErrorCode.NotFound, name);
                _seen[name] = Crc(data); SaveState();        // the caller has this copy now
                return Result<byte[]>.Ok(data);
            }
            catch (Exception e) { return Result<byte[]>.Fail(ErrorCode.Io, e.Message); }
        }

        public Result<CloudFileInfo> CloudStat(string name)
        {
            if (!Ready) return Result<CloudFileInfo>.Fail(ErrorCode.InvalidState);
            if (!CloudNames.IsValid(name)) return Result<CloudFileInfo>.Fail(ErrorCode.InvalidArgument, "cloud file");
            var files = Files;
            if (files == null) return Result<CloudFileInfo>.Fail(ErrorCode.Io, "no cloud");
            try
            {
                var data = files.Read(name);
                return data == null ? Result<CloudFileInfo>.Fail(ErrorCode.NotFound, name)
                    : Result<CloudFileInfo>.Ok(new CloudFileInfo { Name = name, SizeBytes = data.Length, Crc32 = Crc(data) });
            }
            catch (Exception e) { return Result<CloudFileInfo>.Fail(ErrorCode.Io, e.Message); }
        }

        /// <summary>Where <see cref="ResolveConflict"/> keeps the copy that was not chosen; null without a data directory.</summary>
        public string ConflictBackupPath(string name) => _dir == null ? null : Path.Combine(_dir, name + ConflictSuffix);

        public Result ResolveConflict(string name, CloudChoice choice)
        {
            if (!Ready) return Result.Fail(ErrorCode.InvalidState);
            var files = Files;
            if (name == null || files == null || !_queued.TryGetValue(name, out var local)) return Result.Fail(ErrorCode.NotFound, "no conflict");
            try
            {
                var remote = files.Read(name);
                if (remote == null) return Result.Fail(ErrorCode.NotFound, name);
                var keep = choice == CloudChoice.KeepLocal ? local : remote;
                var drop = choice == CloudChoice.KeepLocal ? remote : local;
                if (_dir == null) return Result.Fail(ErrorCode.Io, "nowhere to keep the other copy");
                Directory.CreateDirectory(_dir);
                File.WriteAllBytes(ConflictBackupPath(name), drop);           // first the backup, then the overwrite
                if (Crc(File.ReadAllBytes(ConflictBackupPath(name))) != Crc(drop)) return Result.Fail(ErrorCode.Io, "backup did not verify");
                files.Write(name, keep);
                _seen[name] = Crc(keep); Unqueue(name); SaveState();
                return Result.Ok;
            }
            catch (Exception e) { return Result.Fail(ErrorCode.Io, e.Message); }
        }

        Result Queue(string name, byte[] data)
        {
            _queued[name] = data;
            if (_dir == null) return Result.Ok;
            try
            {
                var folder = Path.Combine(_dir, QueueFolder);
                Directory.CreateDirectory(folder);
                // beside, then swap: a crash never leaves half a file to upload later (the leading dot keeps LoadState off the scratch)
                var path = Path.Combine(folder, name); var tmp = Path.Combine(folder, "." + name + ".tmp");
                File.WriteAllBytes(tmp, data);
                if (File.Exists(path)) File.Replace(tmp, path, null); else File.Move(tmp, path);
                return Result.Ok;
            }
            catch (IOException e) { return Result.Fail(ErrorCode.Io, e.Message); }
            catch (UnauthorizedAccessException e) { return Result.Fail(ErrorCode.Io, e.Message); }
        }

        void Unqueue(string name)
        {
            _queued.Remove(name);
            if (_dir == null) return;
            Try(() => { var path = Path.Combine(_dir, QueueFolder, name); if (File.Exists(path)) File.Delete(path); });
        }

        // ------------------------------------------------------------ this machine's memory
        void LoadState()
        {
            _unlocked.Clear(); _pending.Clear(); _seen.Clear(); _queued.Clear();
            if (_dir == null) return;
            Try(() =>
            {
                var path = Path.Combine(_dir, StateFileName);
                if (File.Exists(path))
                    foreach (var line in File.ReadAllLines(path, Encoding.UTF8))
                    {
                        var p = line.Split(' ');
                        if (p.Length == 2 && ValidId(p[1]) && (p[0] == "ach" || p[0] == "pend")) { _unlocked.Add(p[1]); if (p[0] == "pend") _pending.Add(p[1]); }
                        else if (p.Length == 3 && p[0] == "seen" && ValidId(p[1]) && uint.TryParse(p[2], NumberStyles.None, CultureInfo.InvariantCulture, out var crc)) _seen[p[1]] = crc;
                    }
                var folder = Path.Combine(_dir, QueueFolder);
                if (Directory.Exists(folder))
                    foreach (var file in Directory.GetFiles(folder))
                        if (CloudNames.IsValid(Path.GetFileName(file))) _queued[Path.GetFileName(file)] = File.ReadAllBytes(file);
            });
        }

        void SaveState()
        {
            if (_dir == null) return;
            var sb = new StringBuilder();
            foreach (var id in _unlocked) sb.Append(_pending.Contains(id) ? "pend " : "ach ").Append(id).Append('\n');
            foreach (var pair in _seen) sb.Append("seen ").Append(pair.Key).Append(' ').Append(pair.Value.ToString(CultureInfo.InvariantCulture)).Append('\n');
            Try(() =>
            {
                Directory.CreateDirectory(_dir);
                var path = Path.Combine(_dir, StateFileName);
                File.WriteAllText(path + ".tmp", sb.ToString(), new UTF8Encoding(false));
                if (File.Exists(path)) File.Replace(path + ".tmp", path, null); else File.Move(path + ".tmp", path);
            });
        }

        sealed class Raw : ICloudBackend
        {
            readonly PlatformService _p;
            public Raw(PlatformService p) { _p = p; }
            ICloudBackend Files => _p.Ready && _p.Files is ICloudBackend f ? f : throw new IOException("no cloud");
            public byte[] Read(string name)
            {
                try { return Files.Read(name); }
                catch (IOException) { throw; }
                catch (ArgumentException) { throw; }
                catch (Exception e) { throw new IOException(e.Message, e); }
            }
            public void Write(string name, byte[] data)
            {
                try { Files.Write(name, data); }
                catch (IOException) { throw; }
                catch (ArgumentException) { throw; }
                catch (Exception e) { throw new IOException(e.Message, e); }
            }
        }
    }
}
