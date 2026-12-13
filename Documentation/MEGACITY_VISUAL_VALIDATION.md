# Megacity visual upgrade: validation

2026-12-13. Candidate, **pending owner visual approval**. Numbers marked measured were measured on one PC (Windows 11, RTX 4060, i5-12400F).

## Tests and build (measured)

| Check | Result |
|---|---|
| `.NET` tests `Tests/CityGen.DotNet` | 63/63 passed |
| Unity EditMode | 598 passed, 1 skipped, 0 failed |
| Unity PlayMode | 157 passed, 0 failed |
| Player build | succeeded, 145,570,782 bytes |
| City plan | seed 10001, 5,684 buildings, hash `40ad3e12c69f8395` (unchanged) |

The new `.NET` tests cover, among other things: sign and detail determinism, no sign on a carriageway or in a building, fascias flush and unobstructed, text not mirrored, font coverage, tile triangle budgets, sound building triangles, windows on flanks and rear, party walls.

## Performance (measured)

Player build (not development), 30 s after 15 s warm-up.

| Case | Median | p95 | p99 | Max | Triangles | SetPass |
|---|---|---|---|---|---|---|
| 1920x1080 sunny | 8.77 ms | 10.16 ms | 11.12 ms | 21.47 ms | 3,958,179 | 96 |
| 3440x1440 sunny | 10.87 ms | 12.49 ms | 13.30 ms | 20.34 ms | 4,039,524 | 96 |
| 1920x1080 rain | 8.67 ms | 10.02 ms | 10.76 ms | 18.53 ms | 3,931,439 | 97 |
| 1920x1080 night | 6.67 ms | 7.96 ms | 8.67 ms | 17.45 ms | 3,334,969 | 76 |

A run of an earlier build the same day gave 9.72 ms median (p99 11.75) at 3440x1440, so run-to-run spread at that resolution is about 1 ms.

Load: city assembly about 4 s in three of four runs, 6.3 s in one; about 3 s before. Memory and GC: **unmeasured** for this change (see [overview](MEGACITY_VISUAL_RENAISSANCE.md)).

## Review findings

Two independent visual reviewers and one code reviewer (subagents). The visual reviews used stills only.

Fixed after review:

| Finding |
|---|
| White wet speckle reading as snow |
| Rain haze forming a wall |
| Night moonlight glare and dark streets (lamp light map) |
| Empty tile meshes rebuilt every refresh, able to stall streaming |
| Rain staying paused after screenshots |
| Cabinet and bin repetition |
| Unreadable route board |
| Street-name blade crossed by its post (both crossed blades now start beside the post; covered by a .NET test) |
| Extra bench crowding the shelter |
| Forest starting far from the city |
| Patchwork rock colour on mountains |

The gallery image `after_sign_street_name.jpg` was re-shot after this fix and shows the whole name.

Open: see [limitations](MEGACITY_VISUAL_RENAISSANCE.md#limitations).

## Unverified

- Nothing was judged in motion: flicker, pop-in, z-fighting, water and rain animation.
- No human play session and no owner visual approval.
- Memory, GC, GPU time of the new shaders, weaker hardware.
- Fog and golden-hour presets have no screenshot in the gallery.
- Seeds other than 10001 were not captured for this change.

## Gallery

"Before" is the build with the preceding bug fixes but without this visual pass. The `game_*` shots include the HUD.

| View | Before | After |
|---|---|---|
| street_historic | ![before street_historic](../docs/img/visual-renaissance/before_street_historic.jpg) | ![after street_historic](../docs/img/visual-renaissance/after_street_historic.jpg) |
| street_bridge | ![before street_bridge](../docs/img/visual-renaissance/before_street_bridge.jpg) | ![after street_bridge](../docs/img/visual-renaissance/after_street_bridge.jpg) |
| street_exchange | ![before street_exchange](../docs/img/visual-renaissance/before_street_exchange.jpg) | ![after street_exchange](../docs/img/visual-renaissance/after_street_exchange.jpg) |
| street_north | ![before street_north](../docs/img/visual-renaissance/before_street_north.jpg) | ![after street_north](../docs/img/visual-renaissance/after_street_north.jpg) |
| district_commercial | ![before district_commercial](../docs/img/visual-renaissance/before_district_commercial.jpg) | ![after district_commercial](../docs/img/visual-renaissance/after_district_commercial.jpg) |
| district_residential | ![before district_residential](../docs/img/visual-renaissance/before_district_residential.jpg) | ![after district_residential](../docs/img/visual-renaissance/after_district_residential.jpg) |
| district_industrial | ![before district_industrial](../docs/img/visual-renaissance/before_district_industrial.jpg) | ![after district_industrial](../docs/img/visual-renaissance/after_district_industrial.jpg) |
| district_waterfront | ![before district_waterfront](../docs/img/visual-renaissance/before_district_waterfront.jpg) | ![after district_waterfront](../docs/img/visual-renaissance/after_district_waterfront.jpg) |
| skyline_from_river | ![before skyline_from_river](../docs/img/visual-renaissance/before_skyline_from_river.jpg) | ![after skyline_from_river](../docs/img/visual-renaissance/after_skyline_from_river.jpg) |
| aerial_oblique | ![before aerial_oblique](../docs/img/visual-renaissance/before_aerial_oblique.jpg) | ![after aerial_oblique](../docs/img/visual-renaissance/after_aerial_oblique.jpg) |
| game_chase_camera | ![before game_chase_camera](../docs/img/visual-renaissance/before_game_chase_camera.jpg) | ![after game_chase_camera](../docs/img/visual-renaissance/after_game_chase_camera.jpg) |
| game_first_person | ![before game_first_person](../docs/img/visual-renaissance/before_game_first_person.jpg) | ![after game_first_person](../docs/img/visual-renaissance/after_game_first_person.jpg) |

### Stops, signs and horizon

![after_bus_stop_0](../docs/img/visual-renaissance/after_bus_stop_0.jpg)

![after_sign_road](../docs/img/visual-renaissance/after_sign_road.jpg)

![after_sign_street_name](../docs/img/visual-renaissance/after_sign_street_name.jpg)

![after_sign_route_board](../docs/img/visual-renaissance/after_sign_route_board.jpg)

![after_sign_shop](../docs/img/visual-renaissance/after_sign_shop.jpg)

![after_horizon_south](../docs/img/visual-renaissance/after_horizon_south.jpg)

![after_horizon_west](../docs/img/visual-renaissance/after_horizon_west.jpg)

### Rain and night

![rain_street_bridge](../docs/img/visual-renaissance/rain_street_bridge.jpg)

![rain_district_industrial](../docs/img/visual-renaissance/rain_district_industrial.jpg)

![night_street_historic](../docs/img/visual-renaissance/night_street_historic.jpg)

![night_skyline_from_river](../docs/img/visual-renaissance/night_skyline_from_river.jpg)
