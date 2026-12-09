# Economy simulation report (model, not measurement)

seed 1, 400 crews per cell. All parameters ASSUMED unless marked fixed by spec; see economy_sim.py header.

## Stage hours by Stars rule, cohort and crew size (median [p10-p90]; 'stuck' = crews not finishing within 3x required shifts)

| Rule | Cohort | Players | S1 h | S2 h | S3 h | S4 h | stuck S1/S2/S3/S4 |
|---|---|---|---|---|---|---|---|
| mean3 | casual | 2 | 2.48 [2.2-2.75] | 5.78 [4.4-8.25] | - | - | 0/11/389/0 |
| mean3 | casual | 4 | 2.2 [2.2-2.48] | 4.67 [4.12-5.78] | 9.62 [6.88-12.93] | - | 0/0/383/17 |
| mean3 | casual | 8 | 2.2 [2.2-2.48] | 4.12 [3.85-4.67] | 7.15 [4.95-11.28] | - | 0/0/157/243 |
| mean3 | average | 2 | 2.2 [2.2-2.48] | 4.67 [4.12-6.05] | 9.9 [6.05-12.1] | - | 0/0/387/13 |
| mean3 | average | 4 | 2.2 [2.2-2.48] | 4.12 [3.85-4.67] | 7.42 [5.22-11.82] | - | 0/0/129/271 |
| mean3 | average | 8 | 2.2 [2.2-2.2] | 3.85 [3.85-4.12] | 4.67 [4.4-5.5] | 11.55 [7.15-18.15] | 0/0/0/340 |
| mean3 | skilled | 2 | 2.2 [2.2-2.48] | 4.12 [3.85-4.95] | 8.8 [6.33-11.82] | - | 0/0/297/103 |
| mean3 | skilled | 4 | 2.2 [2.2-2.2] | 3.85 [3.85-4.12] | 4.95 [4.4-6.6] | - | 0/0/0/397 |
| mean3 | skilled | 8 | 2.2 [2.2-2.2] | 3.85 [3.85-3.85] | 4.4 [4.4-4.67] | 7.7 [6.6-11.55] | 0/0/0/6 |
| mean3 | mixed | 2 | 2.48 [2.2-2.75] | 4.67 [3.85-6.05] | 8.25 [5.78-12.1] | - | 0/2/379/19 |
| mean3 | mixed | 4 | 2.2 [2.2-2.48] | 4.12 [3.85-4.67] | 6.88 [4.95-11.0] | - | 0/0/169/231 |
| mean3 | mixed | 8 | 2.2 [2.2-2.2] | 3.85 [3.85-4.12] | 4.67 [4.4-5.78] | 11.55 [7.15-17.6] | 0/0/2/330 |
| mean5 | casual | 2 | 2.48 [2.2-2.75] | 5.78 [4.4-9.07] | - | - | 0/33/367/0 |
| mean5 | casual | 4 | 2.48 [2.2-2.48] | 4.67 [4.12-6.05] | - | - | 0/1/395/4 |
| mean5 | casual | 8 | 2.2 [2.2-2.48] | 4.12 [3.85-4.67] | 7.7 [5.22-12.65] | - | 0/0/278/122 |
| mean5 | average | 2 | 2.48 [2.2-2.75] | 4.67 [4.12-6.33] | - | - | 0/0/399/1 |
| mean5 | average | 4 | 2.2 [2.2-2.48] | 4.12 [3.85-4.4] | 7.15 [5.22-11.55] | - | 0/0/271/129 |
| mean5 | average | 8 | 2.2 [2.2-2.2] | 3.85 [3.85-4.12] | 4.67 [4.4-5.5] | 9.35 [6.6-18.15] | 0/0/1/381 |
| mean5 | skilled | 2 | 2.2 [2.2-2.48] | 4.12 [3.85-4.95] | 7.97 [6.05-11.82] | - | 0/0/378/22 |
| mean5 | skilled | 4 | 2.2 [2.2-2.2] | 3.85 [3.85-4.12] | 5.22 [4.4-7.7] | - | 0/0/5/395 |
| mean5 | skilled | 8 | 2.2 [2.2-2.2] | 3.85 [3.85-3.85] | 4.4 [4.4-4.67] | 7.7 [6.6-14.3] | 0/0/0/22 |
| mean5 | mixed | 2 | 2.48 [2.2-2.75] | 4.67 [4.12-6.6] | - | - | 0/5/395/0 |
| mean5 | mixed | 4 | 2.2 [2.2-2.48] | 4.12 [3.85-4.67] | 6.88 [4.95-11.82] | - | 0/0/248/152 |
| mean5 | mixed | 8 | 2.2 [2.2-2.2] | 3.85 [3.85-4.12] | 4.67 [4.4-5.78] | 10.45 [6.6-18.15] | 0/0/2/370 |
| k_of_5 | casual | 2 | 2.48 [2.2-2.75] | 5.78 [4.4-8.25] | - | - | 0/18/381/1 |
| k_of_5 | casual | 4 | 2.2 [2.2-2.75] | 4.67 [4.12-6.05] | - | - | 0/0/398/2 |
| k_of_5 | casual | 8 | 2.2 [2.2-2.48] | 4.12 [3.85-4.67] | 7.84 [4.95-11.82] | - | 0/0/232/168 |
| k_of_5 | average | 2 | 2.48 [2.2-2.75] | 4.67 [4.12-6.05] | - | - | 0/0/397/3 |
| k_of_5 | average | 4 | 2.2 [2.2-2.48] | 4.12 [3.85-4.67] | 7.7 [5.22-11.55] | - | 0/0/208/192 |
| k_of_5 | average | 8 | 2.2 [2.2-2.2] | 3.85 [3.85-4.12] | 4.67 [4.4-5.22] | 13.2 [6.6-19.25] | 0/0/0/363 |
| k_of_5 | skilled | 2 | 2.2 [2.2-2.48] | 4.12 [3.85-4.95] | 9.07 [5.78-12.65] | - | 0/0/355/45 |
| k_of_5 | skilled | 4 | 2.2 [2.2-2.2] | 3.85 [3.85-4.12] | 4.95 [4.4-7.15] | - | 0/0/1/397 |
| k_of_5 | skilled | 8 | 2.2 [2.2-2.2] | 3.85 [3.85-3.85] | 4.4 [4.4-4.67] | 7.15 [6.6-12.65] | 0/0/0/11 |
| k_of_5 | mixed | 2 | 2.2 [2.2-2.75] | 4.67 [4.12-6.6] | 8.11 [6.33-11.55] | - | 0/5/385/10 |
| k_of_5 | mixed | 4 | 2.2 [2.2-2.48] | 4.12 [3.85-4.67] | 7.15 [4.95-11.0] | - | 0/0/222/178 |
| k_of_5 | mixed | 8 | 2.2 [2.2-2.2] | 3.85 [3.85-4.12] | 4.67 [4.4-5.78] | 10.45 [7.7-19.25] | 0/0/3/350 |

## Exploit scenarios

| ID | Scenario | Result | Verdict |
|---|---|---|---|
| X1 | AFK farm: 1 active player, 7 stations Clunky Auto | ratio 0.75 vs average 4-crew, stage S2 (1107) | FLAG: >0.6 of active income per hour for no effort |
| X2 | Quit-before-fail (no abandon penalty), casual crew | ratio 1.06 vs honest play (1322) | ok |
| X3 | Duplicate reward on rejoin x3 | ratio 1.0 vs single payout (-) | Closed by IEconomyService.AwardFare(rewardId): repeated id pays once (unit-tested) |
| X4 | Chaos Bonus stacking | ratio 1.35 vs base fare (-) | Bounded: max 1.35x base per fare (property-tested 1e6 fares) |
| X5 | Crew-size scaling if fare/shift does not depend on crew size | ratio 1.42 vs 2-player crew ({'2': 1236, '4': 1467, '8': 1761}) | INFO: 8-player crew earns this multiple of a 2-player crew per hour; per-player share is 1/n of it (see OD-02) |

## Stars calibration (rule k_of_5, 4-player crews): highest Stars requirement that >=85 percent of crews can complete

| Cohort | Stage | V2 requirement | Max supported by model |
|---|---|---|---|
| casual | S1 | 2 | 4 |
| casual | S2 | 3 | 3 |
| casual | S3 | 4 | 2 |
| casual | S4 | 5 | none |
| average | S1 | 2 | 5 |
| average | S2 | 3 | 4 |
| average | S3 | 4 | 3 |
| average | S4 | 5 | 2 |
| skilled | S1 | 2 | 5 |
| skilled | S2 | 3 | 5 |
| skilled | S3 | 4 | 4 |
| skilled | S4 | 5 | 3 |

## Sensitivity (S2 median hours, average 4-crew, k_of_5; base 4.12 h)

| Knob | x | median h | delta h |
|---|---|---|---|
| S2.income | 0.8 | 4.4 | 0.28 |
| S2.income | 1.2 | 4.12 | 0.0 |
| S2.gate | 0.8 | 4.12 | 0.0 |
| S2.gate | 1.2 | 4.12 | 0.0 |
| S2.diff | 0.8 | 3.85 | -0.27 |
| S2.diff | 1.2 | 6.88 | 2.76 |
| S2.shifts | 0.8 | 3.58 | -0.54 |
| S2.shifts | 1.2 | 4.95 | 0.83 |

Target bands (Execution Board E01, average skill): S1 1.5-2 h, S2 3-4 h, S3 4-5 h. Compare the 'average' rows.