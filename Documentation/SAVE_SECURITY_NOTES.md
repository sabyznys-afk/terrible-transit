# Save security notes (J10 slice) and cloud conflict logic (E07)

Date 2026-12-24. Tests: `Tests/Save.DotNet/SaveTamperTests.cs`, `SaveConflictTests.cs`. Run: `dotnet test Tests/Save.DotNet/Save.Tests.csproj`.
Labels: MEASURED = a test or script run showed it. MODEL = reasoning from the code, not run.

## MEASURED (company save parser, `SaveFormat.TryParse`, and `CompanySaveStore`)
- Every single-byte flip of the golden all-fields fixture (masks 0x01, 0x20, 0x80, 0xFF at every position) is refused, except flips that cannot change data (hex letter case of the checksum digits).
- Every truncation length of the fixture is refused. Appended bytes, a second or misplaced `crc32` line, a checksum with sign, space, `0x`, wrong length or non-ASCII digits are refused.
- 20,000 seeded random mutations (replace, flip, cut, insert, delete) and 3,000 random garbage buffers: no exception; an accepted file always equals the original document.
- Wrong versions (`-1`, overflow, `1.5`, empty, `+1`, BOM, non-ASCII digits, lowercase magic) are refused; `2147483647` parses and is then reported as a future version, never migrated or overwritten.
- Keys with `/`, `\`, `..`, drive letters, NUL, upper case, over 64 characters, `=` or newlines never become fields. Duplicate keys and bare lines are refused. There are no user-named save slots: the file name is the constant `company.ttsave`.
- A damaged primary falls back to the newest valid backup; all files damaged is reported (`AllCorrupt`); a future-version primary is never overwritten.
- The field parsers inside the save (Company, CompanyEconomy, Garage, LevelProgress and best results, AchievementProgress, Tutorial, CosmeticLoadout) were fed every digit run replaced by `NaN`, negative, huge, infinity, hex, non-ASCII digits, empty, plus 5,000 to 20,000 element strings: none threw, all finished in under 20 s in total.
- Cloud file names: `CloudNames.IsValid` and both fake backends refuse separators, `..`, leading dot, spaces, over 120 characters.

## Defects found and fixed (regression tests added)
1. **Quadratic parse time (hang).** `SaveDocument` looked fields up by scanning a list, so a file with many fields took quadratic time. MEASURED on the old code: 15,000 fields 0.64 s, 50,000 fields 6.1 s (a 400,000-field file would take minutes: MODEL, extrapolated). Fix: dictionary index in `SaveDocument`, plus limits `SaveFormat.MaxFields = 20000` and `MaxFileBytes = 8 MiB` (new `ParseResult.TooLarge`). Tests: `Many_Fields_Do_Not_Hang_The_Parser`, `Oversized_File_Is_Refused_And_One_Huge_Value_Is_Fine`, `Field_Operations_Stay_Consistent_After_Remove_And_Overwrite`.
2. **Trailing newlines after the checksum line were accepted** (`TrimEnd('\n')`). Harmless to data but the file was not canonical. Now exactly one checksum line and nothing after it. Test: `Appended_Garbage_Is_Refused`.

## Not covered
- Intent of an attacker who recomputes the CRC-32: it is an integrity check against damage, not authentication. A hand-edited save with a correct CRC loads (cheating the single-player save is out of scope).
- A file with an invalid UTF-8 byte whose header says a newer version is reported as a future-version file (safe: it is never overwritten) without a checksum check. MODEL; not changed.
- Value ranges inside fields beyond "does not throw" (for example a negative cash that parses): not asserted here; the owners of each parser decide.
- OS-level behaviour (disk full, antivirus locks, permissions), Steam Cloud itself, and any Unity run.
- Multiplayer messages and host copies of the save (out of scope).

## E07: Steam Cloud conflict logic (engine-free, no Steam API)
Files: `Save/SaveConflict.cs` (`SaveStamp`, `SaveConflict.Resolve`, `ICloudBackend`, `InMemoryCloudBackend`, `DirectoryCloudBackend`, `SyncState`, `SyncCoordinator`).
- **Lineage stamp** is the optional save field `sync.stamp` = `1|device|counter|baseDevice:baseCounter`. This is backward compatible: the format version stays 1, the parser already keeps unknown fields (J09), existing fixtures have no stamp and still pass `check_save_fixtures.py`. A build without this code that saves the file keeps the stamp but does not bump it (MODEL), which later shows as a Conflict, never as silent loss.
- **Last-synced id and the device's highest counter** live in a machine-local sidecar `company.ttsync` next to the save, never in the cloud copy.
- `Resolve(local, remote, lastSyncedId)` gives `Same`, `FastForwardLocal` (cloud moved on, local did not), `FastForwardRemote` (local moved on, cloud did not) or `Conflict`. An unstamped side is always a Conflict unless the bytes are equal.
- `SyncCoordinator.Sync()` overwrites a side only on a proven fast-forward. On Conflict it writes nothing. `ResolveConflict(KeepLocal|KeepRemote)` first writes the losing side as a `.bak` (cloud: `company.ttsave.lose-remote-CRC.bak`; local: `company.ttsave.lose-local-CRC.bak` next to the save), reads it back, and only then overwrites. A damaged cloud copy is backed up as `company.ttsave.corrupt-CRC.bak` before a good local save replaces it. A future-version cloud or local file is never touched in either direction.
- MEASURED by `SaveConflictTests` (18 tests): two machines fast-forwarding both ways, diverging machines (nothing overwritten, repeat sync unchanged), both resolution choices with backups, offline cloud, corrupt remote with and without a local save, future-version remote and local, unreadable-lines future file, legacy unstamped saves, counter never repeating after a lost conflict, directory backend and name validation, sync state restart and damaged state file.
- Not done: the Steam wrapper (I02) implementing `ICloudBackend`; wiring `SyncCoordinator` into the game and a conflict dialog (player strings); real Steam Cloud behaviour (quota, latency, its own conflict callback in `IPlatformService`).
