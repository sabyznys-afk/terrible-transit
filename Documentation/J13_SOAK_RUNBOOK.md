# J13 long-session soak runbook

Status: **written, not run.** No soak log exists (`Reports/j13_soak_log.csv` is absent), so J13 is NOT RUN. `python Tools/Validation/check_j13_soak_log.py` exits 2 until a log exists.

Pass rule (board J13): no crash, memory growth <= 5 percent per hour after warmup, 0 desync > 2 s, over an 8 h soak with repeated save/load and join/leave cycles.

## What the tools check, and what they do not

| Rule | Checked by | Status |
|---|---|---|
| Working set and handle growth <= 5 %/h after a 30 min warmup, log covers >= 8 h | `Tools/Validation/check_j13_soak_log.py` (least-squares slope on the kept samples, MEASURED from the log) | tool tested on synthetic logs only |
| GC heap growth | same checker, **only if the log has a `gc_heap_bytes` column filled in**. The player has no GC logger today and an external sampler cannot read the Mono heap, so the sampler leaves it empty and the checker prints "not measured". Needs a small in-game logger (C#, outside this task's area) | gap |
| No crash | the sampler exits with code 3 and a short log if the player disappears; the checker then fails the log as too short | partial |
| 0 desync > 2 s | nothing. Multiplayer is out of scope for the tools written here | gap |
| Repeated save/load and join/leave cycles | nothing: **no in-game driver for these cycles exists** (grep of `Game/Assets/Scripts` finds no soak driver; `-ttSmoke` is a bounded menu-to-level-15 run and `-ttPerf` is a short frame-time probe). Without a driver the soak is an idle or hand-driven session and does not meet the board wording | gap |

## Exact commands (run on the reference PC, nobody else using the machine)

1. Build the development player (a development player is the one that exposes counters; use `BuildWindows64` for the release-like player). `UNITY_EXE` must be set:

   `powershell -File Tools\Build\run_unity.ps1 -Mode execute -ExecuteMethod TerribleTransit.Build.BuildScript.BuildWindows64Development`

   Output: `Game\Build\Dev\TerribleTransit.exe`.

2. Start the player normally (no `-tt` switch: those make a run automated and switch the live systems off), muted, and begin a free-driving shift with the players needed, then leave it running:

   `Start-Process "Game\Build\Dev\TerribleTransit.exe" -ArgumentList "-screen-fullscreen","0","-screen-width","1280","-screen-height","800"`

   Mute the game before leaving it (project rule: every run is silent).

3. In a second PowerShell window start the sampler (one row per minute for 8.5 h, 30 min of which the checker drops as warmup):

   `powershell -File Tools\Validation\j13_sample.ps1 -ProcessName TerribleTransit -Hours 8.5 -IntervalSeconds 60 -Out Reports\j13_soak_log.csv`

4. Every 30 to 60 minutes a person performs one save, quit-to-menu, load cycle and, in a multiplayer session, one join and one leave. Note the times in `Reports/j13_soak_notes.md`. (This is manual until a driver exists, so the result is a human-assisted soak.)

5. Check the log:

   `python Tools\Validation\check_j13_soak_log.py Reports\j13_soak_log.csv`

   Exit 0 = PASS for memory and handle growth only; 1 = FAIL; 2 = NOT RUN. Then run `python Tools\Validation\rc_report.py`.

## Log format

`timestamp,working_set_bytes,handles,gc_heap_bytes`, timestamp ISO-8601 UTC or seconds. The checker's `--self-test` builds synthetic flat and leaky logs and proves it passes 0 %/h and 4 %/h, fails 12 %/h on working set and 20 %/h on handles, and rejects a log under 8 h or under 10 kept samples.

## Open before J13 can be called done

- In-game GC heap logger and a soak driver for save/load and join/leave cycles (C# work, not done).
- The desync > 2 s measurement (multiplayer).
- A real 8 h run on the reference PC. Nothing here has been run.
