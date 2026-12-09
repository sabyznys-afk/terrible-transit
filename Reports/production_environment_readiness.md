# Production environment readiness (2026-12-09)

Method: read-only inspection. Nothing was installed, deleted, initialised or reconfigured. Only new files created: this report and `Reports/proposed.gitignore` (proposal, not active). "Verified" = I ran/observed it this session; "Not verified" = could not be checked.

## 1. Verified capabilities
| Capability | Status | Evidence |
|---|---|---|
| Read/write project files | Verified | Created files in `Reports/` |
| PowerShell commands | Verified | Many run |
| Python tests/validators | Verified | `run_all.py` exit 0 (previous report) |
| .NET tests | Verified | `dotnet test` 52/52 passed; net8.0 runtime 8.0.25 present alongside SDK 9.0.312 |
| Git (local tooling) | Verified present | git 2.55.0, git-lfs 3.7.1; **no repository exists** |
| GitHub access | **Not available** | `gh` not installed; auth state unknown |
| Unity compile / tests / build | **Not possible yet** | see section 2 |
| Structured reports | Verified | this file |
| Follow AGENTS.md / skills | Partly | Rules read; branch/claim workflow (rules 1-2) needs a git repo; `validate_skills.py` passed |

## 2. Unity compilation and test results
**No Unity compile or test was executed. Nothing is claimed as passed.**
- **There is no Unity project.** `D:\TerribleTransitCo\TerribleTransitCo\Game` contains only `Packages\com.terribletransit.contracts` (UPM package: `package.json`, `Runtime` with one `.asmdef`, `Tests\Runtime` with 3 `.cs` files). There is no `ProjectSettings\ProjectVersion.txt`, `Assets\`, or `Packages\manifest.json` anywhere under `D:\TerribleTransitCo` (searched recursively). So steps "inspect ProjectVersion.txt" and "verify manifest.json" **cannot be done: the files do not exist.**
- **Version comparison:** AGENTS.md says Unity 6.3 LTS; `package.json` requires `"unity": "6000.3"`; `run_unity.ps1` expects "6000.3.x". Installed editor is **6000.4.0f1** (`C:\Program Files\Unity\Hub\Editor\6000.4.0f1\Editor\Unity.exe` exists). 6000.4 satisfies the package's minimum, but it is not the version the docs name. Whether 6000.4 is an LTS release is not verified. Do not upgrade or downgrade silently; owner must decide which version is canonical (OD-style decision).
- **Unity Test Framework: not configured.** No manifest to hold `com.unity.test-framework`/`testables`, and `Tests\Runtime` has no test `.asmdef`. The tests are only exercised through the plain-.NET csproj (which compiles the same `.cs` files with LangVersion 9, net8.0). That validates logic, **not** Unity compilation.
- **Licence:** Unity Hub installed; licence file exists at `C:\ProgramData\Unity\Unity_lic.ulf` (contents not read). Licence **type** not verified (visible only in Hub UI, which I did not open per headless rule).
- **Batch mode readiness:** `UNITY_EXE` environment variable is **not set**, so `run_unity.ps1` and `verify_env.ps1` would fail immediately (exit 3 / 1 failed check). Even with it set, `-projectPath Game` would fail because Game is not a project. Build mode also references `TerribleTransit.Build.BuildScript.BuildWindows64`, which does not exist. Windows build module presence in the editor was not verified. No Unity.exe processes running (only `mcp-for-unity` helpers).
- Errors/warnings/missing dependencies recorded: all listed above.

## 3. Git readiness
- **Project root:** `D:\TerribleTransitCo\TerribleTransitCo` (contains AGENTS.md, Tools, Tests, Game, AI, Documentation, Reports, `.gitignore`, `.gitattributes`). Siblings in `D:\TerribleTransitCo`: `V2_source` (7 planning `.md`), `_package\TerribleTransitCo_V3_Package.zip` (211 KB, likely the source archive of this repo), `ANTIGRAVITY_TASK_WINDOWS_SETUP.md`, `RUN_AUDIT.bat`. Whole tree: ~5.6 MB, 217 files.
- **History/remote/backups:** no `.git` in either folder, so no history or remotes. Backup status: only the `_package` zip; not compared against the working tree.
- **Existing `.gitignore`/`.gitattributes` are present (not overwritten).** Defect found: `.gitignore` contains global `*.csproj` and `*.sln`, which would **ignore the hand-written `Tests/Contracts.DotNet/Contracts.Tests.csproj`**, silently dropping the .NET test project from the repo. `.gitattributes` sets LFS for png/jpg/psd/fbx/blend/wav/ogg/mp3/mp4/exr/ttf; fine, but `git lfs install` per-machine is needed.
- **Proposed .gitignore:** `Reports/proposed.gitignore` (scopes `.csproj/.sln` ignores to `Game/`, adds Unity/OS/IDE/Python/log entries; keeps `.meta` files tracked).
- **Proposed safe strategy (needs approval):** (1) make a verified copy of the tree outside the repo (or confirm the zip matches); (2) `git init` in `TerribleTransitCo` with default branch `main`; (3) apply the reviewed `.gitignore`; (4) run `Tools\Validation\secret_scan.py` before the first `git add`; (5) `git lfs install`; (6) one baseline commit on `main`, then all work on `agent/<lane>/<TASK-ID>-<slug>` branches (AGENTS.md rule 1); (7) add a remote only after the owner creates/approves the GitHub repo. V2_source and `_package` stay outside the repo unless the owner wants them.

## 4. Dependency and licensing status
| Item | State |
|---|---|
| Unity Hub / Editor 6000.4.0f1 | installed; version differs from docs |
| Unity licence | file present; type not verified |
| Unity project / manifest / packages | **missing** |
| git, git-lfs | OK |
| dotnet SDK 9.0.312 (+ runtimes 6/8/9) | OK |
| Python 3.14.6, Node 24.16 | OK |
| NuGet packages (NUnit 3.14.0, adapter 4.5.0, Test.Sdk 17.9.0) | restored OK (offline cache 1.9 GB) |
| `gh` | **missing** |
| Steam client | installed; Steamworks/Steam credentials not touched |
| `UNITY_EXE` env var | **unset** |

## 5. System bottlenecks
- **C: has 9.6 GB free of ~953 GB.** Unity Library/caches default to C: (`%LOCALAPPDATA%\Unity`), editors alone are 22.1 GB on C:. This is the main risk for builds. D: has 157.7 GB free.
- Measured sizes on C: (GB): Steam 74.4, Downloads 64.7, Videos 60.2, Unity editors 22.1, **Temp 13.1**, NuGet 1.9, npm cache 0.7, Unity cache 0.5, Claude temp 0.4.
- **Safe cleanup candidates (none performed, owner decides):**
  - `%TEMP%\Highlights` 8.3 GB (dated 2026-12-05; likely a game-capture/recording tool; purpose not verified, do not delete without owner OK), `%TEMP%\kzupqhpt` 2.3 GB and `qefhkcj0` 1.2 GB (unknown owner, 2026-12-05).
  - Downloads contains several large zips (e.g. a 5.9 GB archive, two 1.3 GB zips, a 0.9 GB zip, a 0.6 GB mp4): user data, owner to review.
  - Moving Steam library and/or Videos/Downloads to D: would free the most. Windows "Storage Sense"/Disk Cleanup is the safe tool; I did not run it.
- CPU i5-12400F, 31.8 GB RAM, RTX 4060: adequate for Unity batch work.
- **Defender status explained (no change made):** `WinDefend` service is Stopped/Manual and ESET Security is registered as the active antivirus (`AntivirusProduct` lists both; Windows Defender state 393472, ESET 266240). So `defenderEnabled: false` reflects ESET having taken over, not an unprotected PC. ESET's real-time state itself was not queried. Firewall is on for all three profiles.
- **`--md MD` explained:** `run_all.py` runs `economy_sim.py --help` as the "economy-sim-smoke" check and prints the last line of help text, which is the `--md MD` option. So that check only proves the script starts and parses arguments; it does **not** run the simulation. Weak test; consider a real small run with fixed `--seed`.
- Generated artifacts vs source: `bin/`,`obj/` are ignored by existing rules; Unity artifacts live under `Game/Library` etc. (ignored, but not yet exist). Reports mix committed reports with generated logs; proposed `.gitignore` separates them.

## 6. Outstanding blockers
1. No Unity project exists in `Game/` (no ProjectSettings, Assets, manifest). Blocks all Unity compile/test/build work.
2. Not a git repository; AGENTS.md workflow (branches, task claim, PRs) is not usable.
3. `UNITY_EXE` unset; `BuildScript.BuildWindows64` doesn't exist; no test asmdef.
4. Unity version decision (docs say 6.3 LTS, installed 6000.4.0f1).
5. `gh` missing / no GitHub remote.
6. C: nearly full.
7. `.gitignore` bug would drop the .NET test project.

## 7. Exact owner approvals required
1. **Create the Unity project** inside `Game/` (new `ProjectSettings`, `Assets`, `Packages/manifest.json`, referencing the local contracts package, adding Unity Test Framework and a test asmdef) using which editor version: A) 6000.4.0f1 as installed, or B) install 6000.3.x LTS per docs (installing needs approval).
2. **Initialise Git** in `D:\TerribleTransitCo\TerribleTransitCo` per the strategy above, and approve replacing `.gitignore` with the reviewed proposal.
3. **Install GitHub CLI** and authenticate (owner performs the login), and approve/create the remote repository.
4. **Set `UNITY_EXE`** as a user environment variable (a Windows setting change) or approve passing it per command instead.
5. **Disk space:** which of the candidates in section 5 may be cleaned or moved to D:, and whether Unity caches may be relocated to D:.
6. Confirm Unity licence type in Hub (owner looks, or approves me opening the Hub GUI).

## 8. Prioritised action plan
1. Owner decides Unity version (approval 1) and disk space plan (approval 5) - the C: space must be addressed before a Unity project is created.
2. Owner approves Git init + `.gitignore` (approval 2); run secret scan; baseline commit.
3. Create the Unity project skeleton with the contracts package and UTF test asmdef; set `UNITY_EXE`; run `run_unity.ps1 compile` then `editmode`; record results verbatim.
4. Install/authenticate `gh`, add remote (approval 3).
5. Replace the `--help` economy smoke check with a seeded real run; add `.NET` + Unity runs to `run_all.py`.
6. Only then claim tasks and start feature work.

## Addendum: Unity project created and compiled (owner chose 6000.4.0f1)
- Created (nothing overwritten): `Game/ProjectSettings/ProjectVersion.txt`, `Game/Packages/manifest.json` (test-framework 1.6.0 from the editor's built-in packages, 10 core modules, `testables` = contracts package), `Game/Assets/`. The frozen contracts package was not touched. Unity then generated `ProjectSettings/*`, `Library/`, `Logs/`, `UserSettings/`, `Packages/packages-lock.json`.
- Command: `run_unity.ps1 -Mode compile` with `UNITY_EXE` set for that process only (no system setting changed). Result from `Reports/unity_compile.log`: **"Tundra build success", "Exiting batchmode successfully", return code 0, no `error CS`, no compiler warnings found.** `Library/ScriptAssemblies/TerribleTransit.Contracts.dll` was produced. Licensing initialised (log shows "Access token is unavailable" but entitlement resolved and batchmode ran; licence type still not verified).
- **Bug in `run_unity.ps1` (not fixed, existing file):** Unity.exe is a GUI-subsystem program, so `& $UnityExe` does not wait; the script returned instantly with an empty exit code and a "log not found" error while Unity kept running. It needs `Start-Process -Wait -PassThru`. I waited for Unity manually, so the result above is real, but the script's own exit code is unreliable until fixed.
- **Unity tests were NOT run:** the contracts package has no test `.asmdef`, so Unity sees zero tests. Adding one means editing the frozen package (AGENTS.md rule 3), so it needs a decision record / owner approval. `editmode`/`playmode` modes remain unverified.
- `UNITY_EXE` is still not set persistently; Game/ is not yet in git, and the original `.gitignore` already covers `Library/`, `Logs/`, `UserSettings/`.
- C: free is now ~9.0 GB (editor/hub activity); the project itself lives on D:.

## Addendum 2: Git initialised (owner approved "git init")
- Backup first: `D:\TerribleTransitCo\_backup_pre_git\tree` (file copy, 264 files = source count, excluding Unity Library/Logs/UserSettings) and `gitignore.original`.
- `secret_scan.py`: "no secrets found". `git init -b main`, `git lfs install --local` (repo-local only; global git config untouched, existing user.name/email used).
- `.gitignore` replaced by the reviewed proposal; both `.csproj` files under `Tests/Contracts.DotNet` are now tracked; no Library/Logs/bin/obj/log leaked; 32 `.meta` files tracked; no LFS files yet.
- Baseline commit `5f7728d` on `main` (156 files), working tree clean. No remote configured. `run_all.py` re-run afterwards: all 5 checks PASS (incl. 52/52 .NET tests).
- Git blockers removed except: no remote / `gh`. AGENTS.md says never work on `main`, so feature branches `agent/<lane>/<TASK-ID>-<slug>` come next.
- Remaining restrictions: Unity test asmdef decision, `run_unity.ps1` wait bug, `gh`, C: space.

## Addendum 3: Unity EditMode tests (ENV01/ENV02)
- `run_unity.ps1` fixed (branch `agent/tools/ENV01-run-unity-wait`).
- Test asmdef added to contracts package with decision record `DR-0001` (branch `agent/contracts/ENV02-test-asmdef`, no version bump, flagged). `run_unity.ps1 -Mode editmode` on 6000.4.0f1: exit 0, **52/52 passed** in Unity (`Reports/editmode.xml`). PlayMode and build not verified.

## Verdict
**READY WITH RESTRICTIONS** (updated after the addendum above; the first version of this report said NOT READY because no Unity project existed). Unity 6000.4.0f1 compiles the project in batchmode. Restrictions until resolved: no git repo (AGENTS.md workflow unusable), no Unity test asmdef (Unity tests can't run), `run_unity.ps1` wait bug, no `gh`, C: nearly full. Do not start feature work before git init and the test-asmdef decision.

*(Original pre-addendum verdict: **NOT READY** for Unity game development.)* Pure-.NET/Python contract and tooling work is runnable today (52/52 .NET tests and validators passed), but there is no Unity project and no git repository, so no reproducible Unity environment exists yet.
