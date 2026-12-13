# Megacity visual audit (state before the visual pass)

Written **after** the implementation, on 2026-12-13. Based on the code at commit `accd811` (`git show`) and on the `before_*.jpg` screenshots. The screenshots were taken from a build that already had the preceding bug fixes (quay wall, river, viaduct ends, far trees; commit `661ab0a`), so they are not a picture of `accd811` itself. All art is a candidate, not owner-approved.

## Strengths to keep

| Strength | Evidence |
|---|---|
| Deterministic city: one seed, one plan hash, validator and tests | `CityGen`, `Tests/CityGen.DotNet` |
| Distinct districts, river, rail viaduct, landmarks and a readable skyline | `before_skyline_from_river`, `before_aerial_oblique` |
| Authored prefabs with shop fronts and lettering near the route | `before_street_historic`, `before_street_exchange` |
| One Toybox shader and palette for the whole city | `Toybox.shader` |
| Tiled city with three detail levels | `CityWorld` |

## Weak points

| Area | State at `accd811` |
|---|---|
| Weather | `ToyboxWeather` existed (five presets, no night) but the game code did not use it: `DemoGame` set light, ambient and linear fog (240 to 1650 m) by hand |
| Horizon | Terrain to 624 m beyond the city, one band of smooth hills; far plane 2200 m; flat colour sky edge |
| Signs | No road signs, street names, route information or signs on generated buildings |
| Road and street | Little road paint (no crossings, stop bays or arrows); pavements almost empty apart from lamps, trees and benches |
| Buildings away from the street | Generated flanks, rears and roofs mostly plain (only a few flank windows were added) |
| Materials | Roofs, grass, asphalt and water read as flat colour; the river was a uniform light blue |
| Shadows | 70 m shadow distance, 3 cascades, 2048 map |
| Streaming | Close-up tile meshes built on the main thread; full detail out to 170 m |

## Prioritised plan (as carried out)

| # | Item | Result |
|---|---|---|
| 1 | One weather and atmosphere system in the game, with night | done |
| 2 | Distance haze and a horizon with mountains | done; mountains still faceted |
| 3 | Road markings and street furniture | done |
| 4 | Signs and wayfinding | done; authored prefab lettering unchanged |
| 5 | Material variation: roofs, cobbles, walls, water, wet ground | done |
| 6 | Finished flanks, rears and roofs | done |
| 7 | City edge (streets and viaduct into the countryside) | **not done** |
| 8 | Debug overlay, quality presets and sliders | **not done** |

Result and limitations: [MEGACITY_VISUAL_RENAISSANCE.md](MEGACITY_VISUAL_RENAISSANCE.md).
