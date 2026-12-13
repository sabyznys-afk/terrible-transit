# Megacity atmosphere, visibility and streaming

Candidate, pending owner visual approval. Values are from `ToyboxWeather.cs`, `ToyboxCommon.hlsl`, `CityGround.cs` and `CityWorld.cs`.

## Haze formula

```
thickness = 0.5 * (exp(-camY * falloff) + exp(-pointY * falloff))
amount    = max * (1 - exp(-density * max(distance - start, 0) * thickness))
colour    = lerp(near, far, distance / 2500 m) + glow toward the sun
```

`amount` never exceeds `max`, so the horizon is never fully erased. Orthographic map views are not hazed. Unity linear fog remains for non-Toybox materials and as the fallback without a weather controller.

## Per weather

| Preset (key) | Density /m | Max | Falloff /m | Clear m | Sun glow | Near / far colour | Unity fog m | 50 % haze at ground, m (computed) |
|---|---|---|---|---|---|---|---|---|
| sunny (F5) | 0.00028 | 0.82 | 0.0032 | 150 | 0.22 | C6DCEC / B9D8F2 | 250 to 5500 | about 3500 |
| overcast (F6) | 0.00045 | 0.86 | 0.003 | 120 | 0 | BCC5CE / B6C2CE | 200 to 3600 | about 2050 |
| rain (F7) | 0.0006 | 0.75 | 0.002 | 120 | 0 | 8F9BA8 / 8E9AA8 | 80 to 3000 | about 1950 |
| fog (F8) | 0.0065 | 0.95 | 0.012 | 12 | 0.18 | C9CFD4 / C6CED6 | 15 to 420 | about 125 |
| golden_hour (F9) | 0.00036 | 0.84 | 0.0032 | 120 | 0.6 | D9B09A / C9A6AC | 200 to 4500 | about 2650 |
| night (F10) | 0.00045 | 0.85 | 0.003 | 90 | 0.1 | 1B2644 / 293A66 | 150 to 3500 | about 2050 |

The last column is calculated from the formula with camera and point at height 0; it is not a measurement. Higher viewpoints see farther. Fog and golden-hour appearance have no screenshot in the gallery.

## Sky and horizon

| Element | Value |
|---|---|
| Sky edge | blends to the far haze colour near the horizon (`exp(-11 * up)`) |
| Night | moon (the directional light), stars, dimmer clouds |
| Near terrain | to 624 m beyond the city, 24 m grid |
| Hills | noise-based, lowered beyond about 2400 m from the city middle |
| Mountain rings | about 2300 m and 3350 m from the middle; mesh cut beyond 4100 m; 90 m grid |
| Vegetation | five-triangle tree clumps in the forest patches |
| River | continues between the ranges in a carved valley |
| Camera far plane | 6500 m |

Terrain and mountains are built once at load into the terrain mesh, without shadow casting; they do not stream.

## Detail levels and streaming

128 m tiles, updated every 0.2 s, nearest first.

| Level | Distance to tile | Drawn |
|---|---|---|
| Near | up to 120 m (150 m before dropping) | full buildings, signs, street detail, authored prefabs and trees, paint; the full-detail generated meshes cast shadows |
| Middle | up to 360 m (390 m) | light buildings and stand-ins, light signs and detail, paint, far trees |
| Far | beyond | light buildings and stand-ins, far trees |

- While playing, one tile's close-up meshes are built at a time on a worker thread and uploaded on the main thread; lighter meshes stand in until then.
- At load, on bus spawn and for screenshots the build is synchronous.
- Close-up meshes are destroyed beyond 620 m.
- Signs and props are planned for the whole city at load (the load-time cost in [the overview](MEGACITY_VISUAL_RENAISSANCE.md)).

Pop-in, flicker and z-fighting in motion have not been checked.
