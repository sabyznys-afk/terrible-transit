# Regression matrix (J07 pass 1, J07b freeze) - skeleton

Status: **nothing has been run.** Every cell is `NOT RUN`. A cell may be changed to `PASS <artifact path>` or `FAIL <artifact path>` only when that file exists in the repository and shows the result. `Tools/Validation/rc_report.py` downgrades a PASS with a missing or absent artifact path to `INVALID` and counts it as not run. Do not write PASS from memory, from a unit test of a different thing, or on behalf of a human.

Thresholds come from the board: J07 needs S1 = 0 and S2 <= 25; J07b needs S1 = 0, S2 = 0 in the last 3 days (`Documentation/V3_EXECUTION_BOARD.md`). The QA document named in the board ("QA doc thresholds") is not in `Documentation/`; the perf budget below is the project's 16.6 ms frame (60 fps) from `Documentation/ART_PRODUCTION_TRACKER.md` and must be confirmed by the owner. The memory limit is the J13 rule (5 percent per hour after warmup).

Columns: **Shift** = one full shift played start to end with that many players (bots count; a bot-only run says so in the artifact); **Save** = save, quit, load, resume with the same player count with no loss (J09 fixtures cover file formats, not this); **Perf** = frame time p95 within budget on the reference PC with that many players in the player build (not the Editor).

## J07 pass 1

| Players | Shift | Save | Perf |
|---|---|---|---|
| 2 | NOT RUN | NOT RUN | NOT RUN |
| 3 | NOT RUN | NOT RUN | NOT RUN |
| 4 | NOT RUN | NOT RUN | NOT RUN |
| 6 | NOT RUN | NOT RUN | NOT RUN |
| 8 | NOT RUN | NOT RUN | NOT RUN |

## J07b freeze build (same grid, plus 40 passengers)

| Players | Shift | Save | Perf |
|---|---|---|---|
| 2 | NOT RUN | NOT RUN | NOT RUN |
| 3 | NOT RUN | NOT RUN | NOT RUN |
| 4 | NOT RUN | NOT RUN | NOT RUN |
| 6 | NOT RUN | NOT RUN | NOT RUN |
| 8 | NOT RUN | NOT RUN | NOT RUN |
| 8 with 40 passengers aboard | NOT RUN | NOT RUN | NOT RUN |

## Defect counts (J07 / J07b)

| Pass | S1 open | S2 open | Source |
|---|---|---|---|
| J07 | NOT RUN | NOT RUN | none |
| J07b | NOT RUN | NOT RUN | none |

## Related partial evidence (not a PASS for any cell above)

- 8-process `Tools/Validation/net_smoke.py`: network smoke on one PC, no shift played, no save, no frame time.
- `Tools/Validation/check_save_fixtures.py`: save file format fixtures, not a per-player-count resume.
- `Tools/Validation/perf_gate.py`: needs the self-hosted runner and a player build; not run.
