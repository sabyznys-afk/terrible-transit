# Character visual overhaul: report

Written 2026-12-31. Earlier work and its open points: [G03_G07_REPORT.md](G03_G07_REPORT.md). Nothing here is
owner-approved, and nobody has played with these characters.

All models are built by the project's own Blender recipes (`ASSET_PIPELINE_RECIPES/passengers_g01`, `crew_g01`).
No AI-generated geometry or texture and no third-party asset is in them.

## Cast

Both pictures are **Blender renders of the committed FBX files, not game pictures**.

![crew](../../docs/img/visual-2026-12-31/crew_blender_render.jpg)

![passengers](../../docs/img/visual-2026-12-31/passengers_blender_render.jpg)

## Changed in this pass

| Area | Change | Test |
|---|---|---|
| Crew | Each of the eight stations has its own clothing shape (long coat, anorak, apron, high-visibility vest, bib overalls, harness, bow tie and top hat, skirt), so a role reads without colour or number | rig and budget check, `check_crew_rig.py` |
| Passengers | Knees, elbows and shoulders are thicker and rounder | the same |
| Idle | The shared idle now shifts weight and looks about over 6 s | the same; suite results below |
| Standing passengers | Two who only stand no longer move in step | `Two_Who_Only_Stand_Idle_Do_Not_Move_In_Step` |
| Leaving passengers | One who got off walks on while still on screen instead of vanishing (up to 15 m further) | `PassengerLifePlayModeTests` |
| Driver in first person | The driver's own feet stay on the floor (they were about 14 cm under it) | `CrewFigurePlayModeTests` |
| Driver's hands | The brown hands are the driver's leather gloves, as designed; not changed | |

## Triangle counts

From the model build, not measured in Unity. Budgets: passengers 4000, crew 6000.

| | LOD0 |
|---|---|
| Passengers | 3340 to 3910 |
| Crew | 4318 to 5296 |

## Implemented, tested, seen

| Stage | State |
|---|---|
| Implemented | yes |
| Integrated in the game | yes: the game loads these FBX files |
| Automated tests | see "Test results" in [VISUAL_QUALITY_REPORT.md](../Production/VISUAL_QUALITY_REPORT.md) |
| Seen in the running game | only small in the distance at bus stops; no close-up of the new crew clothing in the game yet |
| Verified by the owner | no |

## Not done

- The 15 animation clips are still shared by all bodies; there are no per-character clips.
- Faces are fixed; there are two palettes and an upset one for colour variety. The three crew palette files are identical.
- Ladder climbing, ragdoll to standing transitions and low frame rates were not looked at by eye.
- Two physical PCs: not tested.
