using System;
using System.Collections.Generic;
using System.IO;

namespace TerribleTransit.Contracts.Reference
{
    /// <summary>
    /// Reference ISaveService implementing the mandatory write protocol over ISaveFileSystem. E06 should use this class with a
    /// DiskSaveFileSystem and add only the Unity glue. Crash-safety is proven by SaveCrashTests (every filesystem operation boundary).
    /// Files: {id}.sav (primary), {id}.bak1..3, {id}.tmp, {id}.mirror.
    /// </summary>
    public sealed class SaveService : ISaveService
    {
        private readonly ISaveFileSystem _fs; private readonly Func<long> _nowMs;
        private readonly Dictionary<int, ISaveMigration> _migrations = new Dictionary<int, ISaveMigration>();
        public SaveService(ISaveFileSystem fs, int currentFormatVersion, Func<long> nowUnixMs) { _fs = fs; CurrentFormatVersion = currentFormatVersion; _nowMs = nowUnixMs; }
        public int CurrentFormatVersion { get; }
        public event Action<string, SaveFailure> SaveFailed;
        public void RegisterMigration(ISaveMigration m) { _migrations[m.FromVersion] = m; }

        private static string P(string id) => id + ".sav";
        private static string B(string id, int i) => id + ".bak" + i;

        private Result<(SaveHeader header, byte[] payload)> TryDecode(string path)
        {
            try { if (!_fs.Exists(path)) return Result<(SaveHeader, byte[])>.Fail(ErrorCode.NotFound, path); return SaveEnvelope.Decode(_fs.ReadAll(path)); }
            catch (IOException e) { return Result<(SaveHeader, byte[])>.Fail(ErrorCode.Io, e.Message); }
        }

        public Result<LoadedSave> LoadCompany(string companyId)
        {
            if (string.IsNullOrEmpty(companyId)) return Result<LoadedSave>.Fail(ErrorCode.InvalidArgument, "id");
            bool anyFile = false;
            for (int i = 0; i <= 3; i++)
            {
                string path = i == 0 ? P(companyId) : B(companyId, i);
                if (_fs.Exists(path)) anyFile = true;
                var d = TryDecode(path);
                if (!d.IsOk) continue;
                int found = d.Value.header.FormatVersion; byte[] payload = d.Value.payload;
                if (found > CurrentFormatVersion) { SaveFailed?.Invoke(companyId, SaveFailure.FutureVersion); return Result<LoadedSave>.Fail(ErrorCode.Unsupported, "FutureVersion"); }
                int v = found;
                while (v < CurrentFormatVersion)
                {
                    if (!_migrations.TryGetValue(v, out var m)) { SaveFailed?.Invoke(companyId, SaveFailure.MigrationFailed); return Result<LoadedSave>.Fail(ErrorCode.Unsupported, "migration gap at v" + v); }
                    payload = m.Migrate(payload); v = m.ToVersion;
                }
                return Result<LoadedSave>.Ok(new LoadedSave(payload, found, found < CurrentFormatVersion ? found : 0, i > 0, i, d.Value.header.CheckpointCounter));
            }
            if (!anyFile) return Result<LoadedSave>.Fail(ErrorCode.NotFound, companyId);
            SaveFailed?.Invoke(companyId, SaveFailure.NoValidBackup);
            return Result<LoadedSave>.Fail(ErrorCode.Corrupt, "no valid file or backup");
        }

        public int CheckpointCounter(string companyId)
        {
            for (int i = 0; i <= 3; i++)
            {
                var d = TryDecode(i == 0 ? P(companyId) : B(companyId, i));
                if (d.IsOk) return d.Value.header.CheckpointCounter;
            }
            return 0;
        }

        public Result WriteCheckpoint(string companyId, byte[] payload)
        {
            if (string.IsNullOrEmpty(companyId) || payload == null) return Result.Fail(ErrorCode.InvalidArgument);
            var cur = TryDecode(P(companyId));
            if (cur.IsOk && cur.Value.header.FormatVersion > CurrentFormatVersion) return Result.Fail(ErrorCode.Denied, "primary has future format version");
            string tmp = companyId + ".tmp";
            try
            {
                var bytes = SaveEnvelope.Encode(CurrentFormatVersion, CheckpointCounter(companyId) + 1, _nowMs(), payload);
                _fs.WriteAll(tmp, bytes);                                              // step 2 (fsync inside)
                var verify = SaveEnvelope.Decode(_fs.ReadAll(tmp));                    // step 3
                if (!verify.IsOk) { _fs.Delete(tmp); SaveFailed?.Invoke(companyId, SaveFailure.Corrupt); return Result.Fail(ErrorCode.Corrupt, "verify failed"); }
                // step 4: rotate backups, only moving files that decode (never rotate a corrupt primary over a good backup)
                if (_fs.Exists(B(companyId, 2))) _fs.Rename(B(companyId, 2), B(companyId, 3));
                if (_fs.Exists(B(companyId, 1))) _fs.Rename(B(companyId, 1), B(companyId, 2));
                if (cur.IsOk) _fs.Rename(P(companyId), B(companyId, 1)); else if (_fs.Exists(P(companyId))) _fs.Delete(P(companyId));
                _fs.Rename(tmp, P(companyId));                                         // step 5: atomic publish
                return Result.Ok;
            }
            catch (IOException e) { SaveFailed?.Invoke(companyId, SaveFailure.DiskFull); return Result.Fail(ErrorCode.Io, e.Message); }
        }

        public Result<byte[]> LoadMirror(string companyId)
        {
            string path = companyId + ".mirror";
            var d = TryDecode(path);
            return d.IsOk ? Result<byte[]>.Ok(d.Value.payload) : Result<byte[]>.Fail(d.Code, d.Detail);
        }

        public Result WriteMirror(string companyId, byte[] blob, int checkpointCounter)
        {
            string path = companyId + ".mirror", tmp = companyId + ".mirror.tmp";
            var cur = TryDecode(path);
            if (cur.IsOk && checkpointCounter <= cur.Value.header.CheckpointCounter) return Result.Fail(ErrorCode.Duplicate, "stale mirror");
            try { _fs.WriteAll(tmp, SaveEnvelope.Encode(CurrentFormatVersion, checkpointCounter, _nowMs(), blob)); _fs.Rename(tmp, path); return Result.Ok; }
            catch (IOException e) { return Result.Fail(ErrorCode.Io, e.Message); }
        }

        public Result Restore(string companyId, int backupIndex)
        {
            if (backupIndex < 1 || backupIndex > 3) return Result.Fail(ErrorCode.InvalidArgument, "index");
            var d = TryDecode(B(companyId, backupIndex));
            if (!d.IsOk) return d.AsResult();
            string tmp = companyId + ".tmp";
            try { _fs.WriteAll(tmp, _fs.ReadAll(B(companyId, backupIndex))); _fs.Rename(tmp, P(companyId)); return Result.Ok; }
            catch (IOException e) { return Result.Fail(ErrorCode.Io, e.Message); }
        }
    }


    /// <summary>In-memory filesystem with crash injection: after N mutating operations the next one throws SimulatedCrash AFTER applying a
    /// partial effect (half-written file for WriteAll), modelling power loss mid-operation.</summary>
    public sealed class SimulatedCrash : IOException { public SimulatedCrash() : base("simulated crash") { } }

    public sealed class MemoryFileSystem : ISaveFileSystem
    {
        public readonly Dictionary<string, byte[]> Files = new Dictionary<string, byte[]>();
        public int CrashAfterOps = -1;   // -1 = disabled
        public int OpCount;
        private void Tick(Action partial) { if (CrashAfterOps >= 0 && OpCount >= CrashAfterOps) { partial?.Invoke(); throw new SimulatedCrash(); } OpCount++; }
        public bool Exists(string path) => Files.ContainsKey(path);
        public byte[] ReadAll(string path) { if (!Files.TryGetValue(path, out var b)) throw new FileNotFoundException(path); return (byte[])b.Clone(); }
        public void WriteAll(string path, byte[] data) { Tick(() => { var half = new byte[data.Length / 2]; Array.Copy(data, half, half.Length); Files[path] = half; }); Files[path] = (byte[])data.Clone(); }
        public void Rename(string from, string to) { Tick(null); if (!Files.TryGetValue(from, out var b)) throw new FileNotFoundException(from); Files.Remove(from); Files[to] = b; }
        public void Delete(string path) { Tick(null); Files.Remove(path); }
    }
}
