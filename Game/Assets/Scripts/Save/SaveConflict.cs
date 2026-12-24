using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace TerribleTransit.Save
{
    /// <summary>
    /// E07: lineage stamp of one save. Stored as the optional save field <see cref="FieldKey"/> ("sync.stamp"), which is backward
    /// compatible: format v1 parsers keep fields they do not know (J09), old fixtures simply have no stamp, and the format version
    /// stays 1. Value: "1|device|counter|baseDevice:baseCounter" (the base part is "-" for the first save of a lineage).
    /// <see cref="Id"/> ("device:counter") names one saved state; <see cref="BaseId"/> is the state this save was made from.
    /// </summary>
    public sealed class SaveStamp
    {
        public const string FieldKey = "sync.stamp";
        public readonly string DeviceId; public readonly long Counter; public readonly string BaseId;

        public SaveStamp(string deviceId, long counter, string baseId)
        {
            if (!IsValidDeviceId(deviceId)) throw new ArgumentException("Invalid device id.", nameof(deviceId));
            if (counter < 1) throw new ArgumentOutOfRangeException(nameof(counter));
            if (baseId != null && !IsValidId(baseId)) throw new ArgumentException("Invalid base id.", nameof(baseId));
            DeviceId = deviceId; Counter = counter; BaseId = baseId;
        }

        public string Id => DeviceId + ":" + Counter.ToString(CultureInfo.InvariantCulture);

        public static bool IsValidDeviceId(string s)
        {
            if (string.IsNullOrEmpty(s) || s.Length > 32) return false;
            foreach (char c in s) if (!((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_' || c == '-')) return false;
            return true;
        }

        /// <summary>"device:counter", counter a positive number. Never throws.</summary>
        public static bool IsValidId(string id)
        {
            if (id == null) return false;
            int colon = id.LastIndexOf(':');
            return colon > 0 && IsValidDeviceId(id.Substring(0, colon)) &&
                   long.TryParse(id.Substring(colon + 1), NumberStyles.None, CultureInfo.InvariantCulture, out long n) && n >= 1;
        }

        public string Write() => "1|" + DeviceId + "|" + Counter.ToString(CultureInfo.InvariantCulture) + "|" + (BaseId ?? "-");

        public static bool TryParse(string text, out SaveStamp stamp)
        {
            stamp = null;
            var p = text?.Split('|');
            if (p == null || p.Length != 4 || p[0] != "1" || !IsValidDeviceId(p[1])) return false;
            if (!long.TryParse(p[2], NumberStyles.None, CultureInfo.InvariantCulture, out long counter) || counter < 1) return false;
            string baseId = p[3] == "-" ? null : p[3];
            if (baseId != null && !IsValidId(baseId)) return false;
            stamp = new SaveStamp(p[1], counter, baseId);
            return true;
        }

        public static SaveStamp Read(SaveDocument doc) => doc != null && TryParse(doc.Get(FieldKey), out var s) ? s : null;
        public void WriteTo(SaveDocument doc) => doc.Set(FieldKey, Write());
    }

    public enum SaveRelation { Same, FastForwardLocal, FastForwardRemote, Conflict }

    public static class SaveConflict
    {
        /// <summary>
        /// Pure decision. <paramref name="lastSyncedId"/> is the state id this machine last saw in sync with the cloud (machine-local
        /// bookkeeping, never inside the save), or null if it never synced. A null stamp is an unstamped (legacy or damaged-stamp) save.
        /// FastForwardLocal: the cloud moved on and local did not: take the cloud copy. FastForwardRemote: local moved on and the cloud
        /// did not: upload local. Conflict whenever neither side is provably an ancestor of the other.
        /// </summary>
        public static SaveRelation Resolve(SaveStamp local, SaveStamp remote, string lastSyncedId)
        {
            if (local == null || remote == null) return SaveRelation.Conflict;   // no lineage, so no proof of ancestry
            if (local.Id == remote.Id) return SaveRelation.Same;
            if (lastSyncedId != null)
            {
                if (local.Id == lastSyncedId) return SaveRelation.FastForwardLocal;     // local untouched since the last sync
                if (remote.Id == lastSyncedId) return SaveRelation.FastForwardRemote;   // cloud untouched since the last sync
            }
            if (remote.BaseId != null && remote.BaseId == local.Id) return SaveRelation.FastForwardLocal;    // remote was made from local
            if (local.BaseId != null && local.BaseId == remote.Id) return SaveRelation.FastForwardRemote;    // local was made from remote
            return SaveRelation.Conflict;
        }
    }

    /// <summary>Cloud storage seen by the coordinator. No Steam code here: the Steam wrapper (I02) will implement this.</summary>
    public interface ICloudBackend
    {
        /// <summary>Null if the file does not exist. May throw IOException when the cloud is unreachable.</summary>
        byte[] Read(string name);
        void Write(string name, byte[] data);
    }

    public static class CloudNames
    {
        /// <summary>File names only: letters, digits, '.', '_' and '-', not starting with '.', at most 120 characters. No separators, no "..".</summary>
        public static bool IsValid(string name)
        {
            if (string.IsNullOrEmpty(name) || name.Length > 120 || name[0] == '.' || name.Contains("..")) return false;
            foreach (char c in name)
                if (!((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '.' || c == '_' || c == '-')) return false;
            return true;
        }
        public static void Require(string name) { if (!IsValid(name)) throw new ArgumentException("Invalid cloud file name: " + name, nameof(name)); }
    }

    /// <summary>Fake cloud held in memory. FailAll simulates being offline.</summary>
    public sealed class InMemoryCloudBackend : ICloudBackend
    {
        public readonly Dictionary<string, byte[]> Files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        public bool FailAll { get; set; }
        public int Writes { get; private set; }

        public byte[] Read(string name)
        {
            CloudNames.Require(name);
            if (FailAll) throw new IOException("cloud offline");
            return Files.TryGetValue(name, out var b) ? (byte[])b.Clone() : null;
        }

        public void Write(string name, byte[] data)
        {
            CloudNames.Require(name);
            if (data == null) throw new ArgumentNullException(nameof(data));
            if (FailAll) throw new IOException("cloud offline");
            Files[name] = (byte[])data.Clone(); Writes++;
        }
    }

    /// <summary>Fake cloud that is a directory on disk (a second machine's view of the same Steam Cloud folder). Writes go through a temp file.</summary>
    public sealed class DirectoryCloudBackend : ICloudBackend
    {
        readonly string _dir;
        public DirectoryCloudBackend(string directory) { if (string.IsNullOrEmpty(directory)) throw new ArgumentException("directory"); _dir = directory; }

        public byte[] Read(string name)
        {
            CloudNames.Require(name);
            var path = Path.Combine(_dir, name);
            try { return File.Exists(path) ? File.ReadAllBytes(path) : null; }
            catch (UnauthorizedAccessException e) { throw new IOException(e.Message, e); }
        }

        public void Write(string name, byte[] data)
        {
            CloudNames.Require(name);
            if (data == null) throw new ArgumentNullException(nameof(data));
            try
            {
                Directory.CreateDirectory(_dir);
                var path = Path.Combine(_dir, name);
                var tmp = path + ".tmp";
                File.WriteAllBytes(tmp, data);
                if (File.Exists(path)) File.Replace(tmp, path, null); else File.Move(tmp, path);
            }
            catch (UnauthorizedAccessException e) { throw new IOException(e.Message, e); }
        }
    }

    /// <summary>Machine-local sync bookkeeping: the state id last seen in sync, and the highest save counter this device ever issued.</summary>
    public sealed class SyncState
    {
        public string LastSyncedId; public long HighWater;

        public string Write() => "1|" + (LastSyncedId ?? "-") + "|" + HighWater.ToString(CultureInfo.InvariantCulture);

        public static bool TryParse(string text, out SyncState state)
        {
            state = new SyncState();
            var p = text?.Trim().Split('|');
            if (p == null || p.Length != 3 || p[0] != "1") return false;
            if (!long.TryParse(p[2], NumberStyles.None, CultureInfo.InvariantCulture, out long hw)) return false;
            if (p[1] != "-" && !SaveStamp.IsValidId(p[1])) return false;
            state = new SyncState { LastSyncedId = p[1] == "-" ? null : p[1], HighWater = hw };
            return true;
        }

        public static SyncState Load(string path)
        {
            try { if (File.Exists(path) && TryParse(File.ReadAllText(path, Encoding.UTF8), out var s)) return s; }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return new SyncState();    // unreadable bookkeeping only makes the next sync more cautious (more Conflict), never destructive
        }

        public void Save(string path) { Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))); File.WriteAllText(path, Write(), new UTF8Encoding(false)); }
    }

    public enum SyncOutcome
    {
        InSync,               // both sides hold the same state, or neither has a save
        PulledRemote,         // local took the cloud copy (local was untouched since the last sync)
        PushedLocal,          // cloud took the local copy
        Conflict,             // both changed: NOTHING was written, ResolveConflict decides
        CloudUnavailable,     // the cloud could not be read or written: nothing changed
        RemoteCorrupt,        // the cloud copy is damaged and there is no local save to replace it with
        RemoteFutureVersion,  // the cloud copy is from a newer game: never touched
        LocalFutureVersion,   // the local save is from a newer game: never touched
        LocalUnreadable,      // the local save exists but cannot be read
        MigrationFailed,      // the cloud copy is an older format with no migration path: nothing changed
        WriteFailed           // an upload or a local save did not verify
    }

    public sealed class SyncResult
    {
        public SyncOutcome Outcome; public string LocalId, RemoteId; public string BackupName; public string Detail;
        public bool Changed => Outcome == SyncOutcome.PulledRemote || Outcome == SyncOutcome.PushedLocal;
    }

    public enum ConflictChoice { KeepLocal, KeepRemote }

    /// <summary>
    /// E07 coordinator between the company save and a cloud copy. It overwrites a side only when the other side is provably newer
    /// (fast-forward). On a Conflict it writes nothing; <see cref="ResolveConflict"/> first stores the losing side as a .bak, verifies it,
    /// and only then overwrites. A future-version or damaged cloud file is never overwritten by a stale local one.
    /// </summary>
    public sealed class SyncCoordinator
    {
        public const string CloudFileName = CompanySaveStore.FileName;
        public const string StateFileName = "company.ttsync";

        readonly CompanySaveStore _local; readonly ICloudBackend _cloud; readonly string _device; readonly string _localDir;
        public SyncState State { get; private set; }

        public SyncCoordinator(CompanySaveStore local, string localDirectory, ICloudBackend cloud, string deviceId)
        {
            _local = local ?? throw new ArgumentNullException(nameof(local));
            _cloud = cloud ?? throw new ArgumentNullException(nameof(cloud));
            if (!SaveStamp.IsValidDeviceId(deviceId)) throw new ArgumentException("Invalid device id.", nameof(deviceId));
            if (string.IsNullOrEmpty(localDirectory)) throw new ArgumentException("directory", nameof(localDirectory));
            _device = deviceId; _localDir = localDirectory;
            State = SyncState.Load(StatePath);
        }

        string StatePath => Path.Combine(_localDir, StateFileName);

        void Remember(string lastSyncedId)
        {
            State.LastSyncedId = lastSyncedId;
            try { State.Save(StatePath); } catch (IOException) { } catch (UnauthorizedAccessException) { }   // bookkeeping only
        }

        /// <summary>Stamps the document as a new state derived from the last synced state, then saves it locally.</summary>
        public CompanySaveStore.SaveStatus SaveLocal(SaveDocument doc)
        {
            if (doc == null) throw new ArgumentNullException(nameof(doc));
            long current = 0;
            if (_local.Load(out var existing) != CompanySaveStore.LoadStatus.NoSave) { var s = SaveStamp.Read(existing); if (s != null) current = s.Counter; }
            long last = SaveStamp.IsValidId(State.LastSyncedId) ? long.Parse(State.LastSyncedId.Substring(State.LastSyncedId.LastIndexOf(':') + 1), CultureInfo.InvariantCulture) : 0;
            long counter = Math.Max(State.HighWater, Math.Max(current, last)) + 1;
            var stamp = new SaveStamp(_device, counter, State.LastSyncedId);
            stamp.WriteTo(doc);
            var status = _local.Save(doc);
            if (status == CompanySaveStore.SaveStatus.Saved) { State.HighWater = counter; try { State.Save(StatePath); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
            return status;
        }

        enum Side { Missing, Ok, Corrupt, Future, Unreadable, MigrationFailed }

        bool _localFromBackup;

        Side ReadLocal(out SaveDocument doc)
        {
            var status = _local.Load(out doc);
            _localFromBackup = status == CompanySaveStore.LoadStatus.LoadedFromBackup;
            switch (status)
            {
                case CompanySaveStore.LoadStatus.NoSave: return Side.Missing;
                case CompanySaveStore.LoadStatus.Loaded: case CompanySaveStore.LoadStatus.LoadedFromBackup: return Side.Ok;
                case CompanySaveStore.LoadStatus.FutureVersion: return Side.Future;
                case CompanySaveStore.LoadStatus.MigrationFailed: return Side.MigrationFailed;
                default: return Side.Unreadable;
            }
        }

        Side ReadRemote(byte[] bytes, out SaveDocument doc)
        {
            doc = null;
            if (bytes == null) return Side.Missing;
            var r = SaveFormat.TryParse(bytes, out doc);
            if (r == SaveFormat.ParseResult.Ok)
            {
                if (doc.Version > SaveFormat.CurrentVersion) return Side.Future;
                return SaveMigrations.Migrate(doc, SaveFormat.CurrentVersion, _local.Migrations) == SaveMigrations.Outcome.NoPath ? Side.MigrationFailed : Side.Ok;
            }
            // intact file of a newer format with lines this build cannot read: only the version is known (same rule as the local store)
            if (r == SaveFormat.ParseResult.BadLine && SaveFormat.TryPeekVersion(bytes, out int v) && v > SaveFormat.CurrentVersion) return Side.Future;
            return Side.Corrupt;
        }

        /// <summary>Both copies as they are now, to show the player what they choose between. Writes nothing. False when either is not readable.</summary>
        public bool Peek(out SaveDocument local, out SaveDocument remote)
        {
            local = remote = null;
            byte[] bytes;
            try { bytes = _cloud.Read(CloudFileName); }
            catch (IOException) { return false; }
            return ReadLocal(out local) == Side.Ok & ReadRemote(bytes, out remote) == Side.Ok;
        }

        public SyncResult Sync()
        {
            byte[] remoteBytes;
            try { remoteBytes = _cloud.Read(CloudFileName); }
            catch (IOException e) { return new SyncResult { Outcome = SyncOutcome.CloudUnavailable, Detail = e.Message }; }

            var localSide = ReadLocal(out var localDoc);
            var remoteSide = ReadRemote(remoteBytes, out var remoteDoc);
            var localStamp = SaveStamp.Read(localDoc); var remoteStamp = SaveStamp.Read(remoteDoc);
            var res = new SyncResult { LocalId = localStamp?.Id, RemoteId = remoteStamp?.Id };

            if (localSide == Side.Future) { res.Outcome = SyncOutcome.LocalFutureVersion; return res; }
            if (remoteSide == Side.Future) { res.Outcome = SyncOutcome.RemoteFutureVersion; return res; }
            if (localSide == Side.Unreadable || localSide == Side.MigrationFailed) { res.Outcome = SyncOutcome.LocalUnreadable; return res; }
            if (remoteSide == Side.MigrationFailed) { res.Outcome = SyncOutcome.MigrationFailed; return res; }

            if (localSide == Side.Missing && (remoteSide == Side.Missing)) { res.Outcome = SyncOutcome.InSync; return res; }
            if (localSide == Side.Missing && remoteSide == Side.Corrupt) { res.Outcome = SyncOutcome.RemoteCorrupt; return res; }
            if (localSide == Side.Missing) return Pull(remoteDoc, remoteStamp, res);
            if (remoteSide == Side.Missing) return Push(localDoc, localStamp, res);
            if (remoteSide == Side.Corrupt)
            {
                // a damaged cloud copy holds nothing worth keeping, but keep it anyway before replacing it
                res.BackupName = BackupNameFor("corrupt", remoteBytes);
                if (!TryBackupCloud(res.BackupName, remoteBytes)) { res.Outcome = SyncOutcome.WriteFailed; res.Detail = "backup of the damaged cloud copy failed"; return res; }
                return Push(localDoc, localStamp, res);
            }

            if (Same(localDoc, remoteDoc)) { Remember(remoteStamp?.Id ?? State.LastSyncedId); res.Outcome = SyncOutcome.InSync; return res; }
            switch (SaveConflict.Resolve(localStamp, remoteStamp, State.LastSyncedId))
            {
                case SaveRelation.Same: Remember(remoteStamp.Id); res.Outcome = SyncOutcome.InSync; return res;
                case SaveRelation.FastForwardLocal: return Pull(remoteDoc, remoteStamp, res);
                // a local copy that came from a backup is older than what was synced: its lineage proves nothing
                case SaveRelation.FastForwardRemote: if (!_localFromBackup) return Push(localDoc, localStamp, res); res.Outcome = SyncOutcome.Conflict; return res;
                default: res.Outcome = SyncOutcome.Conflict; return res;
            }
        }

        static bool Same(SaveDocument a, SaveDocument b) => Equal(SaveFormat.Serialize(a), SaveFormat.Serialize(b));
        static bool Equal(byte[] a, byte[] b) { if (a.Length != b.Length) return false; for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false; return true; }

        SyncResult Pull(SaveDocument remoteDoc, SaveStamp remoteStamp, SyncResult res)
        {
            var status = _local.Save(remoteDoc);
            if (status != CompanySaveStore.SaveStatus.Saved) { res.Outcome = SyncOutcome.LocalFutureVersion; return res; }
            if (!VerifyLocal(remoteDoc)) { res.Outcome = SyncOutcome.WriteFailed; res.Detail = "local save did not verify"; return res; }
            Remember(remoteStamp?.Id);
            res.Outcome = SyncOutcome.PulledRemote; return res;
        }

        SyncResult Push(SaveDocument localDoc, SaveStamp localStamp, SyncResult res)
        {
            var bytes = SaveFormat.Serialize(localDoc);
            try
            {
                _cloud.Write(CloudFileName, bytes);
                var back = _cloud.Read(CloudFileName);
                if (back == null || !Equal(back, bytes)) { res.Outcome = SyncOutcome.WriteFailed; res.Detail = "cloud copy did not verify"; return res; }
            }
            catch (IOException e) { res.Outcome = SyncOutcome.CloudUnavailable; res.Detail = e.Message; return res; }
            Remember(localStamp?.Id);
            res.Outcome = SyncOutcome.PushedLocal; return res;
        }

        bool VerifyLocal(SaveDocument expected)
        {
            if (_local.Load(out var now) != CompanySaveStore.LoadStatus.Loaded) return false;
            return Same(now, expected);
        }

        static string BackupNameFor(string kind, byte[] bytes)
        {
            uint crc = Crc32.Compute(bytes, 0, bytes.Length);
            return CloudFileName + "." + kind + "-" + crc.ToString("X8", CultureInfo.InvariantCulture) + ".bak";
        }

        bool TryBackupCloud(string name, byte[] bytes)
        {
            try { _cloud.Write(name, bytes); var back = _cloud.Read(name); return back != null && Equal(back, bytes); }
            catch (IOException) { return false; }
        }

        /// <summary>
        /// Settles a <see cref="SyncOutcome.Conflict"/> by the player's choice. The losing side is first written as a .bak
        /// (cloud: "company.ttsave.lose-REMOTE-CRC.bak"; local: next to the save, "...lose-LOCAL-CRC.bak") and read back; only if that
        /// verifies is the other side overwritten. Re-checks that the conflict still stands (the cloud may have changed meanwhile).
        /// </summary>
        public SyncResult ResolveConflict(ConflictChoice choice)
        {
            var res = Sync();
            if (res.Outcome != SyncOutcome.Conflict) return res;   // it settled by itself, or something else is wrong: do nothing more
            byte[] remoteBytes;
            try { remoteBytes = _cloud.Read(CloudFileName); }
            catch (IOException e) { return new SyncResult { Outcome = SyncOutcome.CloudUnavailable, Detail = e.Message }; }
            ReadLocal(out var localDoc); ReadRemote(remoteBytes, out var remoteDoc);
            var localStamp = SaveStamp.Read(localDoc); var remoteStamp = SaveStamp.Read(remoteDoc);
            res = new SyncResult { LocalId = localStamp?.Id, RemoteId = remoteStamp?.Id };
            if (choice == ConflictChoice.KeepLocal)
            {
                res.BackupName = BackupNameFor("lose-remote", remoteBytes);
                if (!TryBackupCloud(res.BackupName, remoteBytes)) { res.Outcome = SyncOutcome.WriteFailed; res.Detail = "backup of the cloud copy failed; nothing overwritten"; return res; }
                return Push(localDoc, localStamp, res);
            }
            var localBytes = SaveFormat.Serialize(localDoc);
            res.BackupName = CloudFileName + "." + "lose-local-" + Crc32.Compute(localBytes, 0, localBytes.Length).ToString("X8", CultureInfo.InvariantCulture) + ".bak";
            try
            {
                Directory.CreateDirectory(_localDir);
                var path = Path.Combine(_localDir, res.BackupName);
                File.WriteAllBytes(path, localBytes);
                if (!Equal(File.ReadAllBytes(path), localBytes)) throw new IOException("verify");
            }
            catch (IOException) { res.Outcome = SyncOutcome.WriteFailed; res.Detail = "backup of the local save failed; nothing overwritten"; return res; }
            catch (UnauthorizedAccessException) { res.Outcome = SyncOutcome.WriteFailed; res.Detail = "backup of the local save failed; nothing overwritten"; return res; }
            return Pull(remoteDoc, remoteStamp, res);
        }
    }
}
