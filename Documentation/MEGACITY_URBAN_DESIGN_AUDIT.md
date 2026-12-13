# Megacity urban design audit

2026-12-13, branch `agent/G/G01-visual-renaissance` at `3efdfab`, before the masterplan generator. Based on the code, the git
history and the screenshots in `docs/img/megacity/` and `docs/img/demo.png`.

## Who made what

| Work | Where it came from |
|---|---|
| Four benchmarks (bus, passengers, shop building, bus stop), Toybox shaders, weather, showcase builder | Claude (commit `2c1bbea`, and Claude's uncommitted work captured in `1e99403`) |
| 55 town modules (`Town_*`, `Car_*`, `Street_*`, `Veg_*`, `Prop_*`, vans, trucks) | Claude's modelling runs, committed in `1e99403` |
| 56 more modules (`Civic_*`, `Ind_*`, `Land_*`, `Res_*`, `Shop_*`, junction pieces) | Gemini, commit `2987333`, built with the same recipe kit |
| Terrain, river, viaduct, mid-city blocks, skyline, route-side placement, district streaming | Gemini, commits `4e909e2` to `3efdfab` |

The authored street-front modules, both batches, are the quality benchmark: windows, doors, shopfronts, balconies, varied roofs.

## Strengths to keep

- The modules themselves and their Toybox materials (palette, surface families, weather response).
- A continuous 2.4 km landscape with a river, bridges, a railway and wooded hills: no visible world edge.
- The route stays flat and collider-free, so driving, ragdolls and networking are untouched.
- One shared material for the generated geometry, and measured frame times well inside 16.6 ms on the test PC.

## Weaknesses, ranked

1. **The background is boxes.** `MegacityGeography.BuildSurroundingMegacity` makes about 380 mid-distance blocks (one box, a
   plinth, four window bands) and 320 towers (two stacked boxes and a mast). Every tower reads the same; the skyline is a
   field of pale slabs (`02_skyline_distant.png`).
2. **There is no city plan.** Mid-city buildings sit on a 22 m square grid with random heights; towers sit on a ring with a
   random angle and radius. Roads are painted into the terrain by a `repeat` function and lead nowhere. No blocks, parcels
   or street hierarchy exist, so nothing has a front, an address or a reason to be where it is.
3. **The playable city is a ribbon.** `MegacityRouteWorld` steps along the route every 10.5 m and drops a module on each
   side, whatever its width, so neighbours interpenetrate. Its twelve "districts" are twelve name lists used in order.
4. **District logic is implausible.** Towers surround the old town on all sides; suburban houses, towers and industry are
   separated by tens of metres; "industrial" has no road or rail access.
5. **No public spaces or hierarchy.** No squares, courtyards, parks tied to neighbourhoods, or landmarks that orient the
   player (the cathedral and needle are single boxes-and-pyramids on the skyline ring).
6. **Procedural limits.** One hard-coded `System.Random` per builder, consumed in loop order: moving one thing changes all
   that follow. No seed to choose, no manifest, no validation.
7. **Performance.** The Demo view shows about 2.9 M triangles. The streamer looks for `Camera.main`, but the Demo's chase
   camera is not tagged as the main camera, so district culling does not follow it (inferred from the code, not profiled).

## Decisions

| Keep | Redesign |
|---|---|
| All authored modules, shaders, weather, the bus stop | Route-side placement (by width, on parcels) |
| River, hills, railway as ideas | Mid-city and skyline: replaced by planned blocks and architectural families |
| `TT_Benchmarks.unity` and its builders, unchanged | District layout, streets, landmarks: from a written masterplan |
| Route data, bus, passengers, networking | Detail by distance: per tile, with stand-ins for far modules |

`MegacityGeography` stays for the showcase scene; the Demo no longer uses its building methods.
