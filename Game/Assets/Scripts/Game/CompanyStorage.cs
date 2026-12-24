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
        /// <summary>E07: null until <see cref="UseCloud"/>.</summary>
        public SyncCoordinator Cloud { get; private set; }
        /// <summary>E07: the last answer of the cloud.</summary>
        public SyncResult LastSync { get; private set; }
        /// <summary>E07: both copies changed; nothing is written to the cloud until <see cref="ResolveCloud"/>.</summary>
        public bool CloudConflict { get; private set; }
        bool _stale;          // the file was replaced by the cloud copy: what this object and the game hold is old until Load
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
            ReadOnly = false; Migrated = false; _doc = null; _stale = false;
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
            if (ReadOnly || _stale || company == null) return false;
            var doc = _doc ?? new SaveDocument(SaveFormat.CurrentVersion);
            doc.Set(Field, company.Write());
            if (more != null) foreach (var field in more) doc.Set(field.Key, field.Value);
            try
            {
                var status = Cloud != null ? Cloud.SaveLocal(doc) : _store.Save(doc);       // the coordinator stamps the save's lineage
                if (status != CompanySaveStore.SaveStatus.Saved) return false;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("[save] the company could not be written: " + e.Message);
                return false;
            }
            _doc = doc;
            return true;
        }

        /// <summary>
        /// E07: from now on every save carries its lineage, so that a cloud copy can never replace it unnoticed. <paramref name="cloud"/>
        /// may be one that is unreachable (no cloud at all): saves are stamped all the same, for the day there is one.
        /// </summary>
        public void UseCloud(ICloudBackend cloud)
        {
            var folder = Path.GetDirectoryName(Path.GetFullPath(_store.PrimaryPath));
            try { Cloud = new SyncCoordinator(_store, folder, cloud ?? new NoCloudBackend(), DeviceIdentity.LoadOrCreate(folder)); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Debug.LogWarning("[save] no cloud: " + e.Message); }
        }

        /// <summary>E07: bring the file and the cloud copy together where that is safe. After PulledRemote call <see cref="Load"/>.</summary>
        public SyncResult SyncCloud() => Cloud == null || ReadOnly ? null : Took(Cloud.Sync());

        /// <summary>E07: the player's choice in a conflict. The copy not chosen is kept as a .bak.</summary>
        public SyncResult ResolveCloud(ConflictChoice choice) => Cloud == null || ReadOnly ? null : Took(Cloud.ResolveConflict(choice));

        /// <summary>E07: both copies, to describe them to the player.</summary>
        public bool PeekCloud(out SaveDocument here, out SaveDocument there)
        {
            here = there = null;
            return Cloud != null && Cloud.Peek(out here, out there);
        }

        SyncResult Took(SyncResult result)
        {
            if (result.Outcome == SyncOutcome.PulledRemote) _stale = true;
            // a conflict stands until the two copies are one again: an unreachable cloud or a failed write settles nothing
            if (result.Outcome == SyncOutcome.Conflict) CloudConflict = true;
            else if (result.Outcome == SyncOutcome.PulledRemote || result.Outcome == SyncOutcome.PushedLocal || result.Outcome == SyncOutcome.InSync) CloudConflict = false;
            return LastSync = result;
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
