# Megacity expansion 3.0: validation (2026-12-14)

Status: **candidate**. Nothing here is owner-approved.

## Measured performance

Player build, Ultra, Direct3D12, RTX 4060, i5-12400F, 30 s of driving with 40 passengers.
One run per case. Other programs were running on the PC.

| Case | Median | p95 | p99 | Max | Triangles | SetPass |
|---|---|---|---|---|---|---|
| 1920x1080 sunny | 9.09 ms | 10.27 ms | 11.22 ms | 23.49 ms | 4,758,681 | 96 |
| 3440x1440 sunny | 10.88 ms | 12.13 ms | 12.81 ms | 24.03 ms | 4,849,683 | 99 |
| 1920x1080 night | 7.05 ms | 9.01 ms | 10.27 ms | 22.11 ms | 3,966,204 | 74 |

The probe reported 223-227 MB for its memory counter. GC per frame, load time, streaming behaviour
and rain frame times were **not measured** on this build. The stadium entrance and night shop-window
changes were made after these runs.

Against the previous build (see [visual validation](MEGACITY_VISUAL_VALIDATION.md)): median is about the
same, triangles are up about 0.8 million.

## Visual review

Two independent subagent reviewers compared stills before and after the first round of fixes.

Fixed: museum bridge, rain light columns, glaring tower roof, shop sign under a balcony, route board
overflow, lamp post across a wayfinder, duplicate HUD labels.

Fixed afterwards and checked by one person only (no second review):
- Screenshot cameras stood inside buildings, which looked like floating geometry
  (`street_industrial`, `facade_rear`, library, town hall and tower stops).
- Shop window back walls and the stadium entrance clipped to white at night.

## Still open

- The city edge is still a straight rectangle.
- Park vegetation is unchanged (tent-like willows, identical round trees).
- Sun shafts are barely visible.
- About half of the named stops still do not show their monument.
- Some 3D lettering merges at distance.
- Field patches have saw-toothed edges.
- Mid and far meshes are built on the main thread.
- Some kit businesses still carry generic English names.
- The night rule "near-white burns only above 3.6 m" also dims any near-white emissive part of an
  authored model below that height. Vehicle lamps were not checked.
- Fog and overcast views were not re-checked.
