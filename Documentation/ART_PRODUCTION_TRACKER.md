# Art production tracker

Date: 2026-12-10. Licence readings are an engineering audit, **not legal advice**: [THIRD_PARTY_SOFTWARE_AND_MODEL_LICENSES.md](../THIRD_PARTY_SOFTWARE_AND_MODEL_LICENSES.md). Style rules: [ART_STYLE_BIBLE.md](ART_STYLE_BIBLE.md).

Stages: **proof** (generated, files checked), **in demo** (seen in a gameplay scene), **production** (meets the style bible and budgets, owner accepted). Nothing is at production yet.

## Provenance and licence per asset family

All sources are scripts in this repository. No external models, textures, motion capture or AI generation. No tool code ships. Per-file SHA-256 is in each family's `manifest.json`.

| Family (`Game/Assets/Art/WN/`) | Source | Tools that made it (licence) | Third-party content in the output | Commercial use (our reading) | Stage |
|---|---|---|---|---|---|
| Bus (12 m, 33 seats) | `ASSET_PIPELINE_RECIPES/bus` | Sculta (GPL-3.0), Hullyeah (MIT/Apache-2.0), Blender (GPL) | none found | likely ours; not legally reviewed | in demo; superseded as design target (DR-0004) |
| Street, 15 modules | `ASSET_PIPELINE_RECIPES/street` | Sculta, Hullyeah, Blender | none found; lettering is own box strokes | likely ours; not legally reviewed | in demo |
| Passenger | `ASSET_PIPELINE_RECIPES/passenger` | Sculta, BoneDry (MIT), Blender | BoneDry's procedural idle and walk clips | likely ours; not legally reviewed | in demo (model only, clips not played) |
| Rocks, 4 | `ASSET_PIPELINE_RECIPES/rocks` | Loverocks (MIT), Chromium | samples Loverocks erosion maps baked with LibreTerrain (MIT and Apache-2.0): **keep their notices in the game credits if rocks ship** | usable with notices; not legally reviewed | proof; off style, not used |
| Potemkin street corner | `ASSET_PIPELINE_RECIPES/potemkin` | Sculta, Potemkin3D (Apache-2.0), local procedural painter | texture from Potemkin's procedural code | unclear enough to hold back | proof; off style, not used |

Blocked for production: Sillage (noncommercial), all AI image and 3D models listed in section 5 of the licence audit, Potemkin sample media.

## Status (2026-12-10)

### Completed (as drafts or proofs; none is production)
| Work | Evidence |
|---|---|
| 12 m bus, passenger and street kit in the playable demo | PlayMode and EditMode tests, player build (commit `413c5a7`) |
| 14.5 m eight-station layout and greybox | `BusLayoutPlayModeTests` (commit `00d6781`) |
| Visual design specification | written, awaiting owner |
| Passenger production plan, acceptance criteria | written |
| Licence audit per dependency | written; open items listed there |
| Checksums for all 61 manifest files | `verify_toolchain.py --assets-only` passed |
| 12, 14.5 and 18 m comparison | [BUS_SIZE_COMPARISON.md](BUS_SIZE_COMPARISON.md) |

### In progress
| Work | Next step |
|---|---|
| Nothing: waiting on the two owner decisions below | M3 performance baseline can start without them |

### Blockers
| Blocker | Blocks | Who |
|---|---|---|
| DR-0004 not decided | bus production model, seat anchors, passenger sitting, minibus rule | owner |
| Style specification not approved | all production art | owner |
| No second, weaker PC | performance test on weaker hardware | owner |
| Unity plan tier unconfirmed; legal reading of GPL tool output | commercial release | owner, lawyer |
| Passengers do not move to seats in gameplay; no seat anchors | sit, board and exit animation | development |

### Milestones, dependencies and effort
Effort is in agent working days, **assumed**, without owner review time.

| Milestone | Content | Depends on | Days |
|---|---|---|---|
| M1 Decisions | DR-0004 and style spec approved | comparison, spec | owner |
| M2 One of each to target | one passenger, one building bay, one prop, lighting setup; owner judges the look | M1 | 3 to 4 |
| M3 Performance baseline | frame time, batches, memory measured in the player build | none | 1 |
| M4 City bus | 14.5 m model, LODs, colliders, anchors, moving doors and hatch, luggage racks | M1 | 5 to 8 |
| M5 Passengers | plan steps P2 to P7 | M2, M4 for sitting | 11 to 17 |
| M6 Environment kit | buildings, shops, stops, furniture, vegetation, markings, signs, traffic | M2 | 6 to 10 |
| M7 Integration and approval | every asset in a gameplay scene, seven gates, owner approval | M4 to M6 | 3 |

M2 comes before bulk work on purpose: it is the cheap point at which to change the look.
