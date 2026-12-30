# Test tiers

Which tests to run when, how to run them, and how long they took on the owner's PC (RTX 4060, i5-12400F, Windows 11,
Unity 6000.4.0f1). Times are single measurements, not averages.

No test is removed or skipped to make a tier faster. Every run reports counts, time and commit.

| Tier | When | What | Measured time |
|---|---|---|---|
| 1 | each change | compile; `run_all.py --tier fast`; EditMode or PlayMode filtered to what was touched | filtered PlayMode runs took 1 to 10 minutes; the fast tier was not timed |
| 2 | each milestone | `run_all.py` (full); full EditMode; PlayMode for the touched systems | full `run_all.py` about 15 minutes; full EditMode about 4 minutes |
| 3 | release candidate | tier 2 plus full PlayMode, player build, player smoke, perf probe | full PlayMode about 84 minutes |
| 4 | nightly | the same as tier 3, in CI | not running: no self-hosted runner is registered |

## Commands

From the repository root, in PowerShell. Only one Unity process may use a project folder at a time.

```powershell
$unity = 'C:\Program Files\Unity\Hub\Editor\6000.4.0f1\Editor\Unity.exe'
python Tools/Validation/run_all.py                      # full; --tier fast for tier 1
.\Tools\Build\run_unity.ps1 -Mode compile  -UnityExe $unity
.\Tools\Build\run_unity.ps1 -Mode editmode -UnityExe $unity
.\Tools\Build\run_unity.ps1 -Mode playmode -UnityExe $unity
.\Tools\Build\run_unity.ps1 -Mode playmode -TestFilter 'TerribleTransit.Stations' -UnityExe $unity
.\Tools\Build\owner_playtest.ps1 -UnityExe $unity       # player build and package
.\Game\Build\TerribleTransit.exe -ttSmoke <folder>      # plays level 15 through the real menu; needs a window
```

Performance probe switches and the scenarios they drive are listed in `REALISM_PERFORMANCE_REPORT.md`.

## Things that make a run misleading

- **PlayMode tests rewrite tracked files** (`docs/img/`, `Reports/b01*`, `Reports/b08*`, `Reports/profiler/`) and leave
  new ones. Look at `git status` afterwards and restore them; do not commit them by accident.
- **Player settings persist** between runs on the same PC, so a test that depends on a setting must set it.
- **A class passing alone does not prove it passes in the full run.** Scenes, physics objects and settings can outlive a
  test class. Run the full PlayMode suite before a release candidate.
- **UI picture baselines** live in Git LFS under `Game/Assets/Scripts/UI/Tests/PlayMode/Baselines~/`. Record new ones only
  on purpose, with `TT_WRITE_UI_BASELINES=1`.

## What no tier covers

Two physical PCs, a real gamepad, how the game looks and sounds to a person, and whether it is fun. Those need the owner.
