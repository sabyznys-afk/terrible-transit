# Realism and gameplay overhaul: performance

Measured 2026-12-30 with `-ttPerf` in Windows release builds. All numbers below are measured on one PC unless marked
otherwise. They are not a promise for any other hardware.

- PC: Intel i5-12400F, NVIDIA RTX 4060, 32 GB RAM, Windows 11, Direct3D 12.
- 1920x1080 window, quality "Ultra", vsync off, no frame cap, game muted.
- Before: `e110b9a` (the baseline the overhaul started from), with one temporary switch added to set the rider count.
- After: the working tree at `41689b66` plus the changes later committed as `853d17e` and the other session's
  uncommitted road-drive change. The build is not from the final commit.
- Each row: 15 s warm-up, 30 s measured, median of three runs. Runs alternated before and after.

To repeat a run, start the built game with `-ttPerf <report.json>` and add:

| Switch | Effect |
|---|---|
| `-ttPerfDay` | run through a day cycle |
| `-ttPerfRiders N` | put N riders in the bus (default 40, at most 60) |
| `-ttPerfFalls` | shove riders off their feet |
| `-ttPerfRoam` | free roam instead of the route |
| `-ttPerfSeconds S` | seconds measured (5 to 3600, default 30) |

## Frame time (ms)

| Scenario | Build | mean | p50 | p95 | p99 | worst |
|---|---|---|---|---|---|---|
| Empty bus, city route | before | 5.54 | 5.55 | 6.96 | 7.64 | 23.1 |
| Empty bus, city route | after | 5.93 | 5.88 | 7.56 | 8.38 | 25.0 |
| 20 riders | before | 7.02 | 7.29 | 8.82 | 9.47 | 25.2 |
| 20 riders | after | 7.45 | 7.38 | 9.46 | 10.32 | 25.6 |
| 40 riders (over the city bus's 26) | before | 8.36 | 8.30 | 10.89 | 11.40 | 25.1 |
| 40 riders | after | 8.71 | 8.66 | 11.01 | 11.80 | 26.2 |
| 40 riders, riders thrown off their feet | after | 8.74 | 8.72 | 11.08 | 12.20 | 38.6 |
| 40 riders, free roam | after | 8.80 | 8.72 | 11.11 | 12.24 | 24.1 |
| 600 s, day cycle and falls (one run) | after | 6.55 | 6.12 | 10.68 | 13.13 | 40.3 |

The city's cars and walkers are part of every row; they were not measured on their own. Other programs on the PC
were not controlled for (a video render and Blender work of other sessions ran that day). Alternating the builds spreads
such load over both, it does not remove it.

## Reading

- On the same scenario the new build is 0.1 to 0.4 ms slower at the median (1 to 6 %) and at most 0.9 ms slower at p99.
  Every p99 is under 16.7 ms on this PC.
- Falls add single slow frames of about 38 ms (all three runs), against about 25 ms without them. It is inferred, not
  profiled, that this is the cost of starting a ragdoll.
- The falls runs asked for one shove a second; the game counted 10 falls in 30 s and 106 in 600 s.
- Memory (engine's "Total Used Memory", highest frame): 283 to 315 MB in the short runs, 295 MB in the 600 s run.
  The 600 s run shows no sign of growth, but only the highest value is recorded, not the course over time.

## Open: more triangles with a full bus

The highest triangle count of a frame went from 6.26 M to 9.81 M with 40 riders (from 5.94 M to 6.72 M with 20, from
5.59 M to 5.67 M with none). Set-pass calls are the same (824) and the frame time moved little. The cause has not been
looked for. It matters for weaker graphics cards.

## Not measured

- GC allocations and batch counts: the release build reports neither.
- CPU and GPU time separately.
- A host or a client in a network session, and weaker hardware.
- Sound on. Automated runs are muted.

The raw reports and player logs are in `Reports/realism/perf/` on the PC that ran them; they are not committed.

## 2026-12-31: after the visual and character pass

Measured on the same PC, window size, quality and switches as above, three runs each, alternating, with the builds of
`241c0b7f` (before the pass) and `3961586c` (after it). No other build, test or render of this project was running.
Other programs on the PC were not controlled for. Values are the median of the three runs.

| Scenario | Build | mean | p50 | p95 | p99 | worst | peak triangles | set-pass | memory |
|---|---|---|---|---|---|---|---|---|---|
| Empty bus, city route | `241c0b7f` | 6.19 | 6.11 | 7.88 | 8.75 | 24.7 | 5.90 M | 386 | 292 MB |
| Empty bus, city route | `3961586c` | 6.24 | 6.14 | 7.93 | 8.85 | 25.6 | **9.51 M** | 454 | 291 MB |
| 40 riders | `241c0b7f` | 9.11 | 9.18 | 11.49 | 12.84 | 26.7 | 9.89 M | 829 | 306 MB |
| 40 riders | `3961586c` | 9.27 | 9.38 | 11.74 | 13.08 | 27.2 | 9.93 M | 816 | 315 MB |

- Frame time is the same within 0.05 ms for the empty bus and 0.16 ms (2 %) with 40 riders, on this graphics card.
- **Open:** the peak triangle count with an empty bus rose from 5.90 M to 9.51 M, about the figure both builds reach
  with 40 riders. The cause has not been looked for. The new city bus model is probably not it: its stated triangle
  counts are nearly the same as the old model's. It matters for weaker graphics cards.
- The falls, free-roam, 20-rider and 600 s rows above were not repeated.
