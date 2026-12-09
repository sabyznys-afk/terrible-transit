# Antigravity setup report (run by Claude Code, 2026-12-09)

## Audit JSON path
`D:\TerribleTransitCo\TerribleTransitCo\Reports\studio_audit_20261209.json` (newly created by `Tools\Setup\audit_pc.ps1`; no existing file overwritten).

## Versions found (all observed directly)
| Item | Result |
|---|---|
| OS | Windows 11 Home 10.0.26300 |
| CPU / RAM / GPU | i5-12400F (6 cores) / 31.8 GB / RTX 4060 (driver 32.0.16.1088) |
| Disk free | C: 9.6 GB (low), D: 157.7 GB |
| Unity Hub | installed |
| Unity Editor | 6000.4.0f1 (in `C:\Program Files\Unity\Hub\Editor`); nothing in `%LOCALAPPDATA%\Programs`; `%USERPROFILE%\.unity` contains only `mcp`, `relay` |
| Unity licence type | NOT checked (Hub GUI only; not opened, per headless rule) |
| Steam client | installed (`C:\Program Files (x86)\Steam\steam.exe`); not run/logged-in state not checked |
| `.git` in `D:\TerribleTransitCo` | no |
| `.git` in project folder | no |
| git | 2.55.0.windows.5 |
| git lfs | 3.7.1 |
| gh | NOT installed (not on PATH) |
| dotnet SDK | 9.0.312 |
| python | 3.14.6 |
| node | v24.16.0 |
| Firewall | enabled on Domain/Private/Public |
| Power plan | Balanced |

## Missing tools (NEEDS OWNER APPROVAL)
- **GitHub CLI (`gh`)**: not installed; `gh auth status` could not run. NEEDS OWNER APPROVAL to install/authenticate.
- **Git repository**: neither folder is a git repo, so AGENTS.md branch/worktree rules cannot be applied yet. NEEDS OWNER APPROVAL to `git init` / clone.
- Nothing was installed or changed.

## Test output (verbatim)
Command: `python Tools\Validation\run_all.py` — exit code 0
```
PASS  schedule  errors: none
PASS  skills  skills ok
PASS  plan-consistency  plan ok: 133 tasks, 147 features
PASS  economy-sim-smoke    --md MD
PASS  contracts-dotnet  Passed!  - Failed:     0, Passed:    52, Skipped:     0, Total:    52, Duration: 1 s - Contracts.Tests.dll (net8.0)
```

Command: `dotnet test Tests\Contracts.DotNet\Contracts.Tests.csproj` — exit code 0
```
  Determining projects to restore...
  All projects are up-to-date for restore.
  Contracts.Tests -> D:\TerribleTransitCo\TerribleTransitCo\Tests\Contracts.DotNet\bin\Debug\net8.0\Contracts.Tests.dll
Test run for D:\TerribleTransitCo\TerribleTransitCo\Tests\Contracts.DotNet\bin\Debug\net8.0\Contracts.Tests.dll (.NETCoreApp,Version=v8.0)
VSTest version 17.14.1 (x64)

Starting test execution, please wait...
A total of 1 test files matched the specified pattern.

Passed!  - Failed:     0, Passed:    52, Skipped:     0, Total:    52, Duration: 1 s - Contracts.Tests.dll (net8.0)
```
No failures occurred. Evidence rung reached: automated tests passed (contracts + validators only; no Unity compile/tests were run).

## Anything unexpected
- Unity Editor installed is **6000.4.0f1**, while AGENTS.md says Unity **6.3 LTS**. Version mismatch needs an owner decision. No Unity project folder/`ProjectVersion.txt` was found under the repo, so the project's pinned version could not be compared.
- Audit reported `defenderEnabled: false`. This may mean a third-party AV or that the query was unavailable; not verified, nothing changed.
- C: drive has only 9.6 GB free.
- `economy-sim-smoke` printed the odd line `--md MD` (appears to be usage/argument text); it was reported as PASS by the runner, and I did not investigate further.
- Running `dotnet test` may have created/updated `bin/`/`obj/` build output under `Tests\Contracts.DotNet` (restore reported up-to-date, so these likely existed already). No source files were modified.
- Unity licence type, Steam login state, and `gh auth` state were not determinable (see above).
