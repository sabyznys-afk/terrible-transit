# DR-0037: DirectX 11 is the Windows player's default

Date: 2027-01-01. Status: applied on the release branch; the new build is not yet measured.

## Problem
The quality candidate showed a repeating slow frame (about one in 35) and a higher p99 frame time than the build before it.

## Measured
Build `fdef043`, 1920x1080, RTX 4060, i5-12400F, 20 s per run. A "stall" is a frame whose render counters read zero, followed
by a frame that reads double.

| Renderer | Stalls per run | p99, 26 riders (ms) | p99, empty bus (ms) |
|---|---|---|---|
| DirectX 12, split graphics jobs (default) | 25 to 76 | 18.1 to 24.0 | 14.1 to 16.6 |
| DirectX 12, `-force-gfx-mt` | 0 | 13.6 to 17.4 | 10.7 (one run) |
| DirectX 11, `-force-d3d11` | 0 | 11.5 to 17.1 | 9.0 (one run) |

Runs on this PC vary a lot (other programs were open). Two to three runs per row with 26 riders.

## Decision
The Windows player asks for DirectX 11 first and DirectX 12 second. `-force-d3d12` still selects DirectX 12.

## Not established
- Which code in Unity or the driver stalls. Only the link to split graphics jobs on DirectX 12 was observed.
- Other graphics cards.
- That the pictures look the same on DirectX 11.
