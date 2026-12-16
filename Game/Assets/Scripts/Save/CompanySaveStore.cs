using System;
using System.Collections.Generic;
using System.IO;

namespace TerribleTransit.Save
{
    /// <summary>Hook for a future mirror of the company save (e.g. a host copy). Interface only: nothing in this assembly sends anything.</summary>
    public interface ISaveMirror
    {
        void OnSaved(string fileName, byte[] bytes);
    }

    /// <summary>Steps of a save, for tests that simulate a kill at that moment by throwing.</summary>
    public enum SaveStep { TempPartiallyWritten, TempWritten, BackupsRotated, Committed }

    /// <summary>
    /// Company save v1 (E06): atomic write (temp file, flush, then replace), CRC-32 checksum, 3 rotating backups,
    /// corrupt or missing primary falls back to the newest valid backup, a future-version file is never overwritten.
    /// The directory is injected; game code uses <see cref="DefaultDirectory"/>.
    /// </summary>
    public sealed class CompanySaveStore
    {
        public const string FileName = "company.ttsave";
        public const int BackupCount = 3;

        public enum LoadStatus { Loaded, LoadedFromBackup, NoSave, AllCorrupt, FutureVersion, MigrationFailed }
        public enum SaveStatus { Saved, RefusedFutureVersion }

        readonly string _dir;

        /// <summary>Optional mirror hook, called after a committed save. Its exceptions never fail the save.</summary>
        public ISaveMirror Mirror { get; set; }
        /// <summary>Test-only fault injection: called at each step; throwing simulates a process kill there.</summary>
        public Action<SaveStep> FaultInjector { get; set; }
        /// <summary>Migration chain used by Load; defaults to <see cref="SaveMigrations.Default"/>.</summary>
        public IReadOnlyDictionary<int, Action<SaveDocument>> Migrations { get; set; } = SaveMigrations.Default;

        public CompanySaveStore(string directory)
        {
            if (string.IsNullOrEmpty(directory)) throw new ArgumentException("Directory required.", nameof(directory));
            _dir = directory;
        }

        public static string DefaultDirectory => Path.Combine(UnityEngine.Application.persistentDataPath, "Company");

        public string PrimaryPath => Path.Combine(_dir, FileName);
        public string TempPath => PrimaryPath + ".tmp";
        public string BackupPath(int n) => PrimaryPath + ".bak" + n; // 1 = newest

        public SaveStatus Save(SaveDocument doc)
        {
            if (doc == null) throw new ArgumentNullException(nameof(doc));
            Directory.CreateDirectory(_dir);
            // Never overwrite a file written by a newer game version.
            if (TryRead(PrimaryPath, out var existing) && existing.Version > SaveFormat.CurrentVersion) return SaveStatus.RefusedFutureVersion;
            if (doc.Version != SaveFormat.CurrentVersion) throw new InvalidOperationException("Only the current format version can be written.");

            var bytes = SaveFormat.Serialize(doc);
            using (var fs = new FileStream(TempPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                int half = bytes.Length / 2;
                fs.Write(bytes, 0, half);
                fs.Flush(true);
                FaultInjector?.Invoke(SaveStep.TempPartiallyWritten);
                fs.Write(bytes, half, bytes.Length - half);
                fs.Flush(true);
            }
            FaultInjector?.Invoke(SaveStep.TempWritten);

            // Rotate backups only when the current primary is valid, so a corrupt primary never pushes out good backups.
            if (existing != null)
            {
                if (File.Exists(BackupPath(BackupCount))) File.Delete(BackupPath(BackupCount));
                for (int n = BackupCount - 1; n >= 1; n--)
                    if (File.Exists(BackupPath(n))) File.Move(BackupPath(n), BackupPath(n + 1));
                File.Copy(PrimaryPath, BackupPath(1), true);
            }
            FaultInjector?.Invoke(SaveStep.BackupsRotated);

            if (File.Exists(PrimaryPath)) File.Replace(TempPath, PrimaryPath, null);
            else File.Move(TempPath, PrimaryPath);
            FaultInjector?.Invoke(SaveStep.Committed);

            if (Mirror != null)
            {
                try { Mirror.OnSaved(FileName, (byte[])bytes.Clone()); }
                catch (Exception) { /* a mirror failure must not lose or fail the local save */ }
            }
            return SaveStatus.Saved;
        }

        /// <summary>Loads the primary file, else the newest valid backup. A temp file is never trusted.</summary>
        public LoadStatus Load(out SaveDocument doc)
        {
            doc = null;
            bool anyFile = false;
            var candidates = new List<string> { PrimaryPath };
            for (int n = 1; n <= BackupCount; n++) candidates.Add(BackupPath(n));
            for (int i = 0; i < candidates.Count; i++)
            {
                if (File.Exists(candidates[i])) anyFile = true;
                if (!TryRead(candidates[i], out var found)) continue;
                if (found.Version > SaveFormat.CurrentVersion) { doc = found; return LoadStatus.FutureVersion; }
                var outcome = SaveMigrations.Migrate(found, SaveFormat.CurrentVersion, Migrations);
                if (outcome == SaveMigrations.Outcome.NoPath) return LoadStatus.MigrationFailed;
                doc = found;
                return i == 0 ? LoadStatus.Loaded : LoadStatus.LoadedFromBackup;
            }
            return anyFile ? LoadStatus.AllCorrupt : LoadStatus.NoSave;
        }

        static bool TryRead(string path, out SaveDocument doc)
        {
            doc = null;
            byte[] bytes;
            try
            {
                if (!File.Exists(path)) return false;
                bytes = File.ReadAllBytes(path);
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
            return SaveFormat.TryParse(bytes, out doc) == SaveFormat.ParseResult.Ok;
        }
    }
}
