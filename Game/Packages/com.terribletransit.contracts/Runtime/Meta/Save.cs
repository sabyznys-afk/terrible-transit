using System;
using System.Collections.Generic;

namespace TerribleTransit.Contracts
{
    public enum SaveFailure { None, DiskFull, AccessDenied, Corrupt, NoValidBackup, MigrationFailed, FutureVersion }

    public readonly struct SaveHeader
    {
        public readonly int FormatVersion; public readonly int PayloadLength; public readonly uint Crc32; public readonly long WrittenUnixMs; public readonly int CheckpointCounter;
        public SaveHeader(int fv, int len, uint crc, long ms, int cp) { FormatVersion = fv; PayloadLength = len; Crc32 = crc; WrittenUnixMs = ms; CheckpointCounter = cp; }
    }

    /// <summary>
    /// On-disk container (little-endian): "TTSV"(4) | formatVersion(4) | checkpointCounter(4) | writtenUnixMs(8) | payloadLength(4) | crc32(4, of payload) | payload.
    /// A file whose length != 28+payloadLength, whose magic differs or whose CRC fails is Corrupt - never partially trusted.
    /// </summary>
    public static class SaveEnvelope
    {
        public const int HeaderSize = 28;
        public static byte[] Encode(int formatVersion, int checkpointCounter, long writtenUnixMs, byte[] payload)
        {
            payload ??= Array.Empty<byte>();
            var b = new byte[HeaderSize + payload.Length];
            b[0] = (byte)'T'; b[1] = (byte)'T'; b[2] = (byte)'S'; b[3] = (byte)'V';
            W32(b, 4, formatVersion); W32(b, 8, checkpointCounter); W64(b, 12, writtenUnixMs); W32(b, 20, payload.Length);
            W32(b, 24, (int)Crc32.Compute(payload, 0, payload.Length));
            Buffer.BlockCopy(payload, 0, b, HeaderSize, payload.Length);
            return b;
        }
        public static Result<(SaveHeader header, byte[] payload)> Decode(byte[] file)
        {
            if (file == null || file.Length < HeaderSize) return Result<(SaveHeader, byte[])>.Fail(ErrorCode.Corrupt, "short");
            if (file[0] != 'T' || file[1] != 'T' || file[2] != 'S' || file[3] != 'V') return Result<(SaveHeader, byte[])>.Fail(ErrorCode.Corrupt, "magic");
            int fv = R32(file, 4), cp = R32(file, 8); long ms = R64(file, 12); int len = R32(file, 20); uint crc = (uint)R32(file, 24);
            if (len < 0 || file.Length != HeaderSize + len) return Result<(SaveHeader, byte[])>.Fail(ErrorCode.Corrupt, "length");
            var payload = new byte[len]; Buffer.BlockCopy(file, HeaderSize, payload, 0, len);
            if (Crc32.Compute(payload, 0, len) != crc) return Result<(SaveHeader, byte[])>.Fail(ErrorCode.Corrupt, "crc");
            return Result<(SaveHeader, byte[])>.Ok((new SaveHeader(fv, len, crc, ms, cp), payload));
        }
        private static void W32(byte[] b, int o, int v) { b[o] = (byte)v; b[o + 1] = (byte)(v >> 8); b[o + 2] = (byte)(v >> 16); b[o + 3] = (byte)(v >> 24); }
        private static void W64(byte[] b, int o, long v) { for (int i = 0; i < 8; i++) b[o + i] = (byte)(v >> (8 * i)); }
        private static int R32(byte[] b, int o) => b[o] | (b[o + 1] << 8) | (b[o + 2] << 16) | (b[o + 3] << 24);
        private static long R64(byte[] b, int o) { long v = 0; for (int i = 7; i >= 0; i--) v = (v << 8) | b[o + i]; return v; }
    }

    /// <summary>Filesystem seam so the production save logic is unit-testable and crash-injectable. Real impl: DiskSaveFileSystem (fsync on WriteAll). Paths are opaque keys.</summary>
    public interface ISaveFileSystem
    {
        bool Exists(string path);
        byte[] ReadAll(string path);                 // throws IOException-like on failure; implementations may throw
        void WriteAll(string path, byte[] data);     // must flush to stable storage before returning
        void Rename(string from, string to);         // atomic replace of 'to' if it exists, same volume
        void Delete(string path);
    }

    /// <summary>Migration step N -> N+1 over the opaque payload. Chain is applied in order; each step must be pure and idempotent on its own output version.</summary>
    public interface ISaveMigration { int FromVersion { get; } int ToVersion { get; } byte[] Migrate(byte[] payload); }

    public readonly struct LoadedSave
    {
        public readonly byte[] Payload; public readonly int FoundVersion; public readonly int MigratedFrom; public readonly bool RecoveredFromBackup; public readonly int BackupIndex; public readonly int CheckpointCounter;
        public LoadedSave(byte[] p, int fv, int mig, bool rec, int bi, int cp) { Payload = p; FoundVersion = fv; MigratedFrom = mig; RecoveredFromBackup = rec; BackupIndex = bi; CheckpointCounter = cp; }
    }

    /// <summary>
    /// Company save service (F-099). WRITE PROTOCOL (mandatory, crash-safe at every step; verified by the kill-during-write suite S-10):
    ///  1. encode envelope to bytes; 2. write to "{id}.tmp", flush+fsync; 3. read back tmp and Decode (verify); 4. rotate: bak2->bak3, bak1->bak2, primary->bak1 (rename each);
    ///  5. rename tmp -> primary (atomic on same volume). A crash before step 5 leaves the previous primary or bak1 intact; after step 5 the new file is complete.
    /// LOAD ORDER: primary, bak1, bak2, bak3 - first that Decodes; migrate to CurrentFormatVersion. FutureVersion (file newer than build) => never overwritten.
    /// IDEMPOTENCE: WriteMirror with a counter not greater than the stored mirror's => Duplicate (stale mirrors never replace newer ones). WriteCheckpoint is refused (Denied) while the primary holds a FUTURE format version.
    /// </summary>
    public interface ISaveService
    {
        int CurrentFormatVersion { get; }
        Result<LoadedSave> LoadCompany(string companyId);
        Result WriteCheckpoint(string companyId, byte[] payload);            // increments counter internally
        int CheckpointCounter(string companyId);
        Result<byte[]> LoadMirror(string companyId);                         // client-held mirror blob of last stop (F-021)
        Result WriteMirror(string companyId, byte[] blob, int checkpointCounter);
        Result Restore(string companyId, int backupIndex);                   // 1..3, copies backup over primary after verify
        event Action<string, SaveFailure> SaveFailed;
    }
}
