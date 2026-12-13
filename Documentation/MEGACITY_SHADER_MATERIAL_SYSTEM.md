# Megacity shader and material system

Candidate, pending owner visual approval. Sources: `Game/Assets/Art/WN/Shaders/`, `Runtime/ToyboxWeather.cs`, `Scripts/Game/CityWorld.cs`.

## Model

One opaque shader (`TerribleTransit/Toybox`) and a palette texture. Each vertex carries the palette cell in UV0 and a surface family in UV1 (`surfaces.py`, `MeshKit.Surface`). All variation is computed in the shader; there are no new texture files.

| Shader | Role |
|---|---|
| `Toybox.shader` | opaque surfaces and water |
| `ToyboxCommon.hlsl` | noise, weather globals, air (haze) |
| `ToyboxGlass.shader` | transparent panes, hazed by their own opacity |
| `ToyboxSky.shader` | sky, sun or moon, stars, clouds, horizon haze |
| `ToyboxRain.shader` | rain and splashes, dimmed at night |

## Families changed or added

| Family | Effect |
|---|---|
| 2 painted walls | large blotches; grime below 1.3 m |
| 3 plastic (city roofs) | sloped faces above 2.5 m get tile, slate or patina courses, chosen from the palette colour |
| 5 metal | green (copper) colours become satin with streaks |
| 7 wood | plank variation |
| 8, 9 brick and stone | low-frequency tone variation |
| 9, flat and below 0.3 m | cobbles |
| 11 asphalt | repair patches |
| 12 vegetation | broad green and straw patches |
| 15 lamp and glass | blue-grey panes reflect the sky; at night about 38 % of pane cells (1.5 m hash) light up, lamps glow |
| 16 water (new) | three scrolling ripple layers, sky mirror by view angle, sun glitter, haze; stronger ripples in rain |

Family 16 is a material value (`_Family = 16`, set by `MegacityGeography.CreateWaterMaterial`); it is not listed in `surfaces.py`.

## Wet ground

- Porous surfaces darken; upward faces darken a further 22 % (without this a wet street read as snow).
- Gloss rises toward 0.66 (walls) or 0.6 (upward); vegetation stays at 0.3. It fades with distance.
- Puddles on flat stone, concrete and asphalt: noise mask, smoothness up to 0.8, gone by about 160 m; rain ripples within 40 m.

## Night

| Feature | Implementation |
|---|---|
| Lamp pools | `BuildLampMap`: one R8 texture over the city, 1.5 m per texel, radius 9 m, squared falloff, from lamp props and stops. Added as warm emission below 6 m height. No lights or draw calls |
| Moonlight | smoothness capped at night (0.35 dry, 0.8 glass or wet) so flat roofs do not flare |
| Lawns and hills | albedo reduced 30 % |

## Globals set by the weather

`_TT_Wetness`, `_TT_Puddles`, `_TT_Rain`, `_TT_Night`, `_TT_AirNear`, `_TT_AirFar`, `_TT_AirParams`, `_TT_SunDir`, `_TT_SunGlow`, `_TT_SkyZenith`, shelter boxes (the bus cabin stays dry). `CityWorld` sets `_TT_LampMap` and `_TT_LampRect`.

## Build and cost notes

- The scene references the sky, rain, splash and grading assets so the player build keeps their shaders; `CreateDemoScene` fails if one is missing.
- Reflections follow the sky through `DynamicGI.UpdateEnvironment` when there is no probe.
- GPU cost of the new shader branches has not been measured separately.
