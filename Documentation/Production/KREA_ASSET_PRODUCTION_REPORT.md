# Krea asset production report

2026-12-29. Two parts: Krea image generation (textures) and the Krea GPU (Blender).

## Textures

Model Flux 2 Klein, 2K, in the Krea web interface, about 40 compute units (approximate). The owner approved using
Krea tiling textures and changing the project rule for them: [DR-0031](../Decisions/DR-0031-krea-textures.md).

| Target | Candidates | State |
|---|---|---|
| Bus seat fabric | 2 | One saved by the owner; in the project as `Art/Krea/tt_seat_fabric.png` |
| Red brick, painted plaster, asphalt, pavement slabs | 2 each | Generated only; the files were not saved, so none is in the project |

Faces, clothing, facades, shelters and city concepts were not started in Krea.

## Krea GPU

Test run 2026-12-29, rented through Krea's own GPU agent.

| | |
|---|---|
| Machine | NVIDIA A10 (23,028 MiB), Blender desktop, Blender 5.2.6 LTS |
| Rate | 1,941.84 CU/hour |
| Cap | 400 CU lifetime cap on the machine, no top-up |
| Test | one 64x64 Cycles (OptiX) frame of the default cube, 1.8 s |
| Billed | 74 s, 39.92 CU (about 0.07 USD at the plan rate of 35 USD per 20,000 CU; an assumption, as the plan is prepaid) |
| Released | yes, machine and disk deleted; balance 15,239 -> 15,199 CU |

**No model or render of this project was produced on the GPU.** The GPU agent's chat did not take the zipped model and
render scripts as an attachment, the test machine's details showed no transfer address, and the recipe commits are not
pushed, so the machine could not fetch them either. A second machine was not rented.

The work was done on the development PC instead (Blender 5.3, NVIDIA RTX 4060): the bus is built by script, which a
graphics card does not speed up, and `render.py --pathtrace` renders six review views in about 70 s.

## The improved bus

`TT_CityBus14R2` is a new variant of the existing recipe (`build.py city_r2`), beside `TT_CityBus14`, which is unchanged.
No AI-generated geometry or texture is in it.

### Files

| What | Path |
|---|---|
| Editable source (git-lfs) | `ASSET_PIPELINE_RECIPES/city_bus_14m5/source/TT_CityBus14R2.blend`, rewritten by every `build.py city_r2` |
| Recipe | `ASSET_PIPELINE_RECIPES/city_bus_14m5/` (`model_r2.py` holds the R2 additions) |
| Model and palette | `Game/Assets/Art/WN/CityBus14R2/TT_CityBus14R2.fbx`, `TT_CityBus14R2_textures/`, `manifest.json` |
| Materials | `Game/Assets/Art/WN/CityBus14R2/Materials/` |
| Door clips | `Game/Assets/Art/WN/CityBus14R2/Animation/Doors_Open.anim`, `Doors_Close.anim` |
| Unity prefab | `Game/Assets/Art/WN/Prefabs/TT_CityBus14R2.prefab` |

The Blender file holds the 360 meshes, three materials and the packed palette, without interface settings or local paths.

### Counts

| | TT_CityBus14 | TT_CityBus14R2 |
|---|---|---|
| Triangles LOD0 / LOD1 / LOD2 | 55,977 / 27,561 / 9,835 | 57,221 / 28,671 / 9,875 |
| Nodes, colliders, model materials | 360 nodes, 70 colliders, 3 | the same |
| Materials on the prefab | 4 (the fourth is the seat fabric) | 4 |

### What changed against the first bus

- Rear: hatch with hinges and latches, reflectors, third brake light, wiper, tail pipe.
- Sides: repeater lamps, reflectors, mud flaps, vent.
- Front: larger headlight clusters. The wheelchair sign is redrawn.
- Darker window glass; woven fabric on the passenger seats (also on the first bus).
- Wheel rims use the paint surface instead of metal, which came out black in Unity. The first bus still has the dark rims.

### Unity setup

- Import: scale 1 with file scale, no animation or rig import, no mesh compression, not readable, materials remapped to the
  project's `Toybox` shader. The 70 `UCX_` hulls become colliders.
- LOD group: switches at 35 %, 12 % and 1 % of screen height.
- Clips: 30 fps, 0.667 s, rotation of the 12 door leaves. They are recorded from `DemoBusArt.SetDoors`, so they match the game.
  The game still moves the doors from code and does not play the clips.
- Build: menu "Terrible Transit/Build the R2 city bus".

### Pictures, all rendered by Unity

`docs/img/bus14r2/`: front and rear three-quarter, side, exterior, cutaway, driver, passenger interior, doors closed, doors
open, and two in-game views.

![street](../../docs/img/bus14r2/bus14r2_in_game_outside.png)

### Assessment

**Update 2026-12-31: the city bus of the game is now drawn by `TT_CityBus14R2`** (`Demo.unity` `BusPrefab` and the build
script). `TT_CityBus14` stays in the project. At the time of this change the swap had not been compiled or run in Unity.

Before the swap the variant passed the automated checks and drove in a test with the game's own controller; nobody has played
with it. Its frame cost has not been measured. The geometry is stylised like the rest of the game, not photorealistic.
