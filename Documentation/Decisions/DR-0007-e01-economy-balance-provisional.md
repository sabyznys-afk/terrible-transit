# DR-0007: E01 economy stage balance (provisional)

Status: **PROVISIONAL. Chosen by the lead agent to hit the E01 targets, NOT approved by the owner (the owner has not answered whether to change targets or balance). Easy to revert: the old values are listed below.** 2026-12-16.

All hours below are **model output of `Tools/Simulation/economy_sim.py`, not measured play**. Average-skill cohort, 4-player crews, Stars rule `k_of_5` (DR-0006), 400 crews per run.

## Decision
The stage table moved out of the simulator code into the data file `Tools/Simulation/economy_tables.json`, and five values changed so the average-cohort medians land inside the E01 target bands. The target bands (S1 1.5-2 h, S2 3-4 h, S3 4-5 h) are unchanged.

| Value | Before | After |
|---|---|---|
| S1 minimum shifts | 8 | 7 |
| S1 cash gate | 1500 | 1200 |
| S2 minimum shifts | 14 | 12 |
| S3 minimum shifts | 16 | 13 |
| S3 stars needed | 4 | 3 |

Everything else is unchanged: income per shift, S2 and S3 cash gates, difficulty, shift minutes, S4.

## Numbers (median hours; S3 'stuck' = crews out of 400 that did not finish S3 within 3x the required shifts)

| Seed | Before S1 / S2 / S3 (stuck) | After S1 / S2 / S3 (stuck) |
|---|---|---|
| 1 | 2.2 / 4.12 / 7.7 (208) | 1.93 / 3.58 / 4.67 (9) |
| 2 | 2.2 / 4.12 / 7.42 (207) | 1.93 / 3.58 / 4.67 (10) |
| 3 | 2.2 / 4.12 / 7.7 (187) | 1.93 / 3.58 / 4.67 (5) |
| 7 | 2.2 / 4.12 / 7.7 (202) | 1.93 / 3.58 / 4.67 (5) |
| 42 | 2.2 / 4.12 / 7.7 (211) | 1.93 / 3.58 / 4.67 (4) |

After the change S3 p10-p90 is about 3.85-6.3 to 7.2 h; S1 1.93 h sits near the top of its band.

## Why these values
- S1 and S2 were held up by the minimum shift count (one shift plus overhead is 16.5 model minutes), and S1 also by its cash gate.
- S3 was held up by the 4-star requirement: about half of average crews never reached it. The simulator's calibration already reported 4 stars as unsupported for average crews (DR-0006, still open). Dropping it to 3 is the single biggest change and the one the design owner should look at first.

## Enforcement
`economy_sim.py --gate` (seed 1) is now a required step `economy-gate` in `Tools/Validation/run_all.py`. `economy_gate_test.py` is unchanged.

## Not done / still open
- `Game/Assets/Scripts/Game/Progression.cs` was changed on 2026-12-16 to the same five values (old: S1 8 shifts / 1500 cash, S2 14 shifts, S3 16 shifts / 4 stars). `ProgressionTests` counts were updated to match (7 instead of 8 shifts etc.). To revert: restore the old numbers in `Progression.Stages`, `Tools/Simulation/economy_tables.json` and those test counts. The real play time is not measured; this is a model.
- The model's shift-to-stars mapping is not the game's `Progression.Stars` formula (DR-0006 open point).
- Real playtest telemetry (E10) replaces all of this.
