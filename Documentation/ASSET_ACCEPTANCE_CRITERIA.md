# Asset acceptance criteria

Date: 2026-12-10. An asset is **production** only when every row for its family passes and the owner has approved it. Today no asset is production.

## 1. Required for every asset (seven gates)
| Gate | Pass when | Checked by |
|---|---|---|
| 1 Provenance | recipe script in the repo rebuilds it; all inputs listed | review of `ASSET_PIPELINE_RECIPES/` and manifest |
| 2 Licence record | row in [ART_PRODUCTION_TRACKER.md](ART_PRODUCTION_TRACKER.md) with tool licences, output rights, bundled content, notices | licence audit |
| 3 Manifest | `manifest.json` entry; SHA-256 matches the file | `python Tools/AssetPipeline/verify_toolchain.py --assets-only` (automated) |
| 4 Unity import | scale, pivot, axis, materials, 0 console errors, size matches manifest within 1 cm | import validation script |
| 5 Performance | within triangle, material and texture budget; measured in the player build | budget check; profiler capture |
| 6 Visual review | screenshot from a gameplay camera compared with the style spec, defects listed | agent review, then owner |
| 7 Owner approval | written yes with date and commit | owner |

## 2. Family criteria
| Family | Triangles LOD0 | Material slots | LODs | Colliders | Other measurable criteria |
|---|---|---|---|---|---|
| City bus | 60 000 or less | 12 or less | 3 | convex or box, every walkable and solid part | layout tests pass against the model's colliders; 24 seat anchors, 8 station anchors, door and hatch pivots move |
| Passenger | 4 000 | 2 or less | 3 | 1 capsule, ragdoll set | Humanoid avatar valid; all clips of the plan; feet within 3 cm of floor; silhouette test at 100 px |
| Crew | 6 000 | 2 or less | 3 | 1 capsule 0.60 x 1.80 m | role colour and number readable at 10 m in a screenshot |
| Building bay | 3 000 | 4 or less | 2 | one box | tiles on the 3 m grid with gaps under 1 cm; no open side visible from route cameras |
| Street prop | 800 | 3 or less | 1 plus cull distance | box or up to 4 hulls where a vehicle can hit it | no part under 3 cm |
| Vegetation | 800 | 2 | 2 | trunk only | |
| UI element | n/a | n/a | n/a | n/a | text contrast 4.5 : 1, icons 3 : 1, minimum 18 px at 1080p, readable at 1280x720 |

## 3. Scene performance (targets, none measured)
| Measure | Target on this PC | Target on weaker hardware |
|---|---|---|
| Frame time, 40 passengers, 8 crew, street | 16.6 ms or less at 1080p | 33.3 ms or less |
| Batches / SetPass calls | 1 500 / 150 or less | same |
| Triangles on screen | 1.5 million or less | same |
| Memory used by the player | 2 GB or less | same |

"Weaker hardware" is not yet defined and no second machine is available to the agent.
