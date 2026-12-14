# Art production tracker

Date: 2026-12-13. Licence readings are an engineering audit, **not legal advice**: [THIRD_PARTY_SOFTWARE_AND_MODEL_LICENSES.md](../THIRD_PARTY_SOFTWARE_AND_MODEL_LICENSES.md). Style rules: [ART_STYLE_BIBLE.md](ART_STYLE_BIBLE.md).

Stages: **proof** (generated, files checked), **in demo** (seen in a gameplay scene), **production** (meets the style bible and budgets, owner accepted). Nothing is at production yet.

## Provenance and licence per asset family

All sources are scripts in this repository. No external models, textures, motion capture or AI generation. No tool code ships. Per-file SHA-256 is in each family's `manifest.json`. (`verify_toolchain.py --assets-only`: **122/122 checks across 121 manifests pass** on 2026-12-13.)

| Family (`Game/Assets/Art/WN/`) | Source | Tools that made it (licence) | Third-party content in the output | Commercial use (our reading) | Stage |
|---|---|---|---|---|---|
| Megacity 4-layer procedural urban/topography wrapper (`Megacity/`) | `Game/Assets/Art/WN/Runtime/MegacityGeography.cs` & `MegacityRouteWorld.cs` | Unity procedural mesh + `TerribleTransit/Toybox` palette | none; built from approved Toybox palette & 111 Town modules | ours | candidate, showcase + `Demo.unity` route (`MEGACITY_WORLD_ARCHITECTURE.md`) |
| City visual upgrade (sky, mountains, materials, signs, street detail) | `Scripts/CityGen/` (`Signage*`, `StreetDetail*`, `StrokeFont`, `Arch`), `Scripts/Game/CityGround.cs`, `Art/WN/Shaders/` | Unity procedural meshes and shaders, own code | none; own stroke lettering, invented brands | likely ours; not legally reviewed | candidate, awaiting owner approval, `Demo.unity` (`MEGACITY_VISUAL_RENAISSANCE.md`) |
| Megacity expansion 3.0 (industry, parks, forests, monuments, sculpted facades, night sky) | `Scripts/CityGen/`, `Art/WN/` | Unity procedural meshes and shaders, own code | none; invented brands | likely ours; not legally reviewed | candidate, awaiting owner approval (`MEGACITY_EXPANSION_VALIDATION.md`) |
| Bus (12 m, 33 seats) | `ASSET_PIPELINE_RECIPES/bus` | Sculta (GPL-3.0), Hullyeah (MIT/Apache-2.0), Blender (GPL) | none found | likely ours; not legally reviewed | superseded (DR-0004), not in the demo |
| City bus 14.5 m (`CityBus14`) | `ASSET_PIPELINE_RECIPES/city_bus_14m5` | Sculta (GPL-3.0), Hullyeah (MIT/Apache-2.0), Blender (GPL) | none found | likely ours; not legally reviewed | in demo |
| Passengers, 8 (`Passengers`) | `ASSET_PIPELINE_RECIPES/passengers_g01` | Blender (GPL), own script | none found | likely ours; not legally reviewed | in demo |
| Crew, 8 (`Crew`) | `ASSET_PIPELINE_RECIPES/crew_g01` | Blender (GPL), own script | none found | likely ours; not legally reviewed | candidate, showcase only |
| Town kit, **111 modules** (`Town`: 55 core + 4 street connectors + 52 expansion buildings) | `ASSET_PIPELINE_RECIPES/town` | Blender (GPL), own script | none found; own lettering | likely ours; not legally reviewed | candidate, in expanded showcase |
| Street, 15 modules | `ASSET_PIPELINE_RECIPES/street` | Sculta, Hullyeah, Blender | none found; lettering is own box strokes | likely ours; not legally reviewed | in demo |
| Passenger | `ASSET_PIPELINE_RECIPES/passenger` | Sculta, BoneDry (MIT), Blender | BoneDry's procedural idle and walk clips | likely ours; not legally reviewed | superseded by `Passengers` |
| Rocks, 4 | `ASSET_PIPELINE_RECIPES/rocks` | Loverocks (MIT), Chromium | samples Loverocks erosion maps baked with LibreTerrain (MIT and Apache-2.0): **keep their notices in the game credits if rocks ship** | usable with notices; not legally reviewed | proof; off style, not used |
| Potemkin street corner | `ASSET_PIPELINE_RECIPES/potemkin` | Sculta, Potemkin3D (Apache-2.0), local procedural painter | texture from Potemkin's procedural code | unclear enough to hold back | proof; off style, not used |
| City bus 14.5 m, benchmark (`CityBus14`) | `ASSET_PIPELINE_RECIPES/city_bus_14m5` | Sculta (GPL-3.0), Hullyeah (MIT/Apache-2.0), Blender (GPL) | none; own stroke lettering | likely ours; not legally reviewed | candidate, in demo |
| Passenger "gertrude", benchmark (`Passengers`) | `ASSET_PIPELINE_RECIPES/passengers_g01` | Blender (GPL), own script | none | likely ours; not legally reviewed | candidate, in demo |
| Building bay and two shop variants (`Benchmarks/BM_ShopHouse`) | `ASSET_PIPELINE_RECIPES/benchmarks/building` | Blender (GPL), own script | none; own lettering | likely ours; not legally reviewed | candidate, showcase only |
| Bus stop (`Benchmarks/BM_BusStop`) | `ASSET_PIPELINE_RECIPES/benchmarks/bus_stop` | Blender (GPL), own script | none; own lettering | likely ours; not legally reviewed | candidate, showcase only |

Blocked for production: Sillage (noncommercial), all AI image and 3D models listed in section 5 of the licence audit, Potemkin sample media.

## Benchmark acceptance records (2026-12-13)

Gates as in [ASSET_ACCEPTANCE_CRITERIA.md](ASSET_ACCEPTANCE_CRITERIA.md). **None is approved.** Details and numbers:
[ASSET_PIPELINE_VALIDATION.md](ASSET_PIPELINE_VALIDATION.md). Pictures: [docs/img/benchmarks](../docs/img/benchmarks/), [docs/img/showcase](../docs/img/showcase/), [docs/img/weather](../docs/img/weather/).

| Gate | City bus | Passenger | Building bay | Bus stop |
|---|---|---|---|---|
| 1 Provenance | pass (rebuilt from the repository) | pass | pass | pass |
| 2 Licence record | row above | row above | row above | row above |
| 3 Manifest | pass | pass | pass | pass |
| 4 Unity import | pass (15/15) | pass (15/15) | pass (15/15) | pass (15/15) |
| 5 Performance | measured at `1920x1080` (`8.48–10.48 ms`) and `3440x1440` (`10.03–12.45 ms`, under `16.6 ms`) | measured at `1080p` & `3440x1440` | measured at `1080p` & `3440x1440` | measured at `1080p` & `3440x1440` |
| 6 Visual review | agent review (`1920x1080` + 1:1 clarity crops); owner review pending | agent review; defects below | agent review; city expansion verified | agent review |
| 7 Owner approval | **pending** | **pending** | **pending** | **pending** |

Known defects and decisions for the owner:

| Asset | Open |
|---|---|
| All | **Resolved for showcase**: frame times now beat `16.6 ms` at both `1920x1080` (`8.48 ms` chase, `10.48 ms` fog) and `3440x1440` (`10.03 ms` chase, `12.45 ms` fog); visual clarity investigated & fixed in [VISUAL_CLARITY_INVESTIGATION.md](VISUAL_CLARITY_INVESTIGATION.md); distant perimeter bordered by outer blocks & tree belts; **Open**: budgets for a prop still differ between toolkit profile (3,000 tris, 2 materials) and acceptance criteria (800, 3); `Gamma` vs `Linear` colour space still open; no weaker-PC benchmark yet |
| City bus | 48,761 triangles in Unity against an art target of 40,000 (hard limit 60,000); off-white `#EDEDE5` and Neutral tonemapping applied |
| Passenger | `stan.fbx` logs a 4.985 mm `UpperLegL/R` avatar mismatch and `_LOD1` naming warning during import; idle sample arms flare slightly and seated/walk clips have not been watched in live PlayMode; all 8 Crew prefabs now individually pass `ValidateTownAndCrew` |
| Building bay & Town | Door trim `-0.11 m` ground penetration fixed in `arch.py`; **all 111 Town prefabs** (incl. 52 new Residential/Commercial/Civic/Industrial/Landmark buildings + 4 street connectors) and **8 Crew prefabs** now pass individual Unity validation in `town_crew_validation.json` |
| Bus stop | Sign at 5.92 m; 2nd stop added at North-East Civic Plaza; dead-center 80 m lane shot still partially occludes central stop behind parked bus |

## Status (2026-12-11)

Decisions: 14.5 m bus ([DR-0004](Decisions/DR-0004-city-bus-14m5-eight-station-layout.md)) and Toybox Transit ([DR-0005](Decisions/DR-0005-g01-toybox-transit-art-direction.md)) approved. Both new families are **in demo, not production**.

### Completed and in the demo
| Work | Evidence |
|---|---|
| 14.5 m bus: 24 seats, 8 stations, LOD0/1/2 = 38,450 / 25,064 / 9,564 triangles (measured in Unity), 70 colliders, anchors, hinge and wheel pivots | `ProductionBusPlayModeTests`, [pictures](../docs/img/bus14/) |
| 8 passenger characters, 15 clips, LOD0 about 3.4 to 3.8 thousand triangles; boarding, sitting, standing, stumbling, falling, leaving | `PassengerCrowdPlayModeTests`, [40 aboard](../docs/img/bus14/bus14_forty_passengers.png) |
| Street kit (previous style; end walls of the three buildings now have windows) | demo test, [contact sheet](../Reports/asset_pipeline/street/contact_sheet.png) |
| Checksums of all manifest files | `verify_toolchain.py --assets-only` 8/8 |

### Open before either family can be called production
| Item | Family |
|---|---|
| Doors are the only moving part gameplay animates; hatch, ramp and wheels have pivots only | bus |
| Camera inside the bus, moving and braking with physical passengers (the figures have no colliders by design) | bus |
| More than 2 standing places are not designed: the demo fills the aisle beyond the 26 capacity only in the stress test | bus, owner |
| No separate luggage compartments in the approved layout (roof rack and hatch only) | bus, owner |
| Animation judged by pictures and bone movement, not yet by a person watching it | passengers |
| Frame time, batches and memory in the player build not measured | both |
| Owner approval | both |

### Blockers
| Blocker | Blocks | Who |
|---|---|---|
| No second, weaker PC | performance test on weaker hardware | owner |
| Unity plan tier unconfirmed; legal reading of GPL tool output | commercial release | owner, lawyer |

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
