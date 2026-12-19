using System;
using System.IO;
using TerribleTransit.Save;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// E06 wiring: the company lives in the versioned save file (<see cref="CompanySaveStore"/>) instead of PlayerPrefs.
    /// The first run without a save file takes over the old PlayerPrefs company and writes it to the file; the old key is left
    /// untouched, so an existing company is never lost. A file this build must not overwrite (newer version, unreadable company
    /// field, failed migration) makes the storage read-only. Damaged files are copied aside before anything is written.
    /// The store's directory is injected, so tests never touch the player's save.
    /// </summary>
    public sealed class CompanyStorage
    {
        public const string Field = "company";
        public const string CorruptSuffix = ".corrupt";

        readonly CompanySaveStore _store; readonly Func<string> _legacy; SaveDocument _doc;

        /// <summary>Nothing is written in this session.</summary>
        public bool ReadOnly { get; private set; }
        /// <summary>The last load took the company over from the old PlayerPrefs value.</summary>
        public bool Migrated { get; private set; }
        public CompanySaveStore.LoadStatus Status { get; private set; }

        public CompanyStorage(CompanySaveStore store, Func<string> legacy)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _legacy = legacy ?? (() => "");
        }

        /// <summary>The player's own save folder and old PlayerPrefs key.</summary>
        public static CompanyStorage ForPlayer() =>
            new CompanyStorage(new CompanySaveStore(CompanySaveStore.DefaultDirectory), () => PlayerPrefs.GetString(DemoGame.CompanyKey, ""));

        /// <summary>K08: the demo keeps its company in a folder of its own and takes over nothing, so the player's company is never read or written.</summary>
        public static CompanyStorage ForDemo() =>
            new CompanyStorage(new CompanySaveStore(Path.Combine(Application.persistentDataPath, "DemoCompany")), () => "");

        public Company Load()
        {
            ReadOnly = false; Migrated = false; _doc = null;
            Status = _store.Load(out var doc);
            bool hasLegacy = Company.TryParse(_legacy(), out var legacy);
            var fallback = hasLegacy ? legacy : new Company();
            switch (Status)
            {
                case CompanySaveStore.LoadStatus.Loaded:
                case CompanySaveStore.LoadStatus.LoadedFromBackup:
                    _doc = doc;
                    var text = doc.Get(Field);
                    if (text == null) break;                                   // a save without a company: take over the old one below
                    if (Company.TryParse(text, out var saved)) return saved;
                    ReadOnly = true; Debug.LogWarning("[save] the company in the save file cannot be read; it is left as it is");
                    return fallback;
                case CompanySaveStore.LoadStatus.NoSave:
                    break;
                case CompanySaveStore.LoadStatus.AllCorrupt:
                    Debug.LogWarning("[save] the company save is damaged; a copy is kept beside it");
                    if (!KeepDamagedFiles()) { ReadOnly = true; return fallback; }
                    break;
                default:                                                       // FutureVersion, MigrationFailed
                    ReadOnly = true; Debug.LogWarning("[save] the company save cannot be used by this version (" + Status + "); it is not overwritten");
                    return fallback;
            }
            if (hasLegacy) Migrated = Save(fallback);
            return fallback;
        }

        /// <summary>A further field of the loaded save (economy, garage), or null.</summary>
        public string Get(string field) => _doc?.Get(field);

        public bool Save(Company company, System.Collections.Generic.IReadOnlyDictionary<string, string> more = null)
        {
            if (ReadOnly || company == null) return false;
            var doc = _doc ?? new SaveDocument(SaveFormat.CurrentVersion);
            doc.Set(Field, company.Write());
            if (more != null) foreach (var field in more) doc.Set(field.Key, field.Value);
            try
            {
                if (_store.Save(doc) != CompanySaveStore.SaveStatus.Saved) return false;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("[save] the company could not be written: " + e.Message);
                return false;
            }
            _doc = doc;
            return true;
        }

        bool KeepDamagedFiles()
        {
            try
            {
                var paths = new string[CompanySaveStore.BackupCount + 1];
                paths[0] = _store.PrimaryPath;
                for (int n = 1; n <= CompanySaveStore.BackupCount; n++) paths[n] = _store.BackupPath(n);
                foreach (var path in paths)
                {
                    if (!File.Exists(path)) continue;
                    string copy = path + CorruptSuffix;
                    for (int i = 1; File.Exists(copy); i++) copy = path + CorruptSuffix + i;      // an earlier copy is never overwritten
                    File.Copy(path, copy);
                }
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return false; }
        }
    }
}
