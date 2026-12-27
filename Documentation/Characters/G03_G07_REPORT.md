# G03 / G07 character work: evidence report (2026-12-26/27)

Status of both tasks stays **in progress**. Nothing here is owner-approved or production-approved.

## Fixed (each with a test)
| Defect | Task |
|---|---|
| Driver's hands drawn 17 to 26 cm off the wheel (all 8 crew models) | G03 |
| Crew walk playback did not match walking speed; walkers did not face their direction of travel | G03 |
| 20 character prefabs had no capsule collider | G03 |
| Seated passengers' feet drawn 7 to 19 cm under the floor (introduced by this work's own first foot planting, then removed) | G07 |
| Boarding, stepping down, standing up and the queue: skating, jumps and overlap | G07 |
| A passenger who got off was deleted as their feet touched the road | G07 |
| Found by an independent read-only review: getting off, the step-down clip played while the passenger stood still, then they glided down | G07 |
| Found by the review: your own first-person body turned to face the camera when walking backwards; a driver could sit facing the last walking direction | G03 |
| Found by the review: a path replaced mid-step could make the model jump 0.64 m | G07 |
| The stop's route board stood in front of the bus door (separate branch `agent/K/stop-board-clear-of-door`) | city, outside G03/G07 |

Gaits differ per archetype (pace, posture); Rhonda's legs step with Ron's walk. The 15 animation clips are still shared.
The validator (`Tools/Validation/check_crew_rig.py`) checks all 20 characters file by file; a missing or pointer-only model fails.

## Measured (owner's PC: i5-12400F, RTX 4060; Unity editor, not the player build)
| Check | Result |
|---|---|
| Unity EditMode, full, with all fixes | 2788 passed, 0 failed, 4 skipped |
| Character PlayMode suites with all fixes (lifecycle, crowd, places, costume, crew figure, crew walk, first person, demo scene) | 71 passed, 0 failed |
| Repository checks (`run_all.py`, cloud) | all pass except `crew-rig`, which cannot read the models there (LFS pointers); the validator passes on the real files |
| Unity PlayMode, full, with all fixes (integration branch + characters + stop board) | 383 passed, 8 failed |
| of the 8 | all are menu-page baseline differences (one per language), unrelated to characters, not investigated |
| Windows development build, with all fixes | succeeded, 0 errors, 278,287,645 bytes (exe not launched; licence gate not run) |
| City generation tests (.NET) | 206 of 207; the manifest-hash test fails with and without these changes (run on Linux) |
| Frame time, 40 passengers + 8 crew in an empty scene, 1920x1080 | mean 8.3 ms, p95 9.0 ms |
| Frame time, full bus (25 of 26 aboard), game camera plus a second 1920x1080 camera | mean 10.2 ms, p95 11.0 ms |

Target: 16.6 ms.

## Gallery
On the owner's PC: `Playtest/results/gallery/` (line-ups, views, faces, gaits, sitting, standing, boarding, exiting, depot, full bus, LODs, silhouettes, clips).
The clips of crew walking use scripted positions: they show animation, not collision.

## Not done or not checked
- No per-personality animation clips; no dedicated retargeting library.
- Ladder and climbing, different interiors, low frame rate, and two-PC multiplayer presentation: not specifically checked.
- One test-copy mistake found and corrected: two scripts in the owner's `Playtest` copy had been overwritten with character-branch versions (depot script from about 21:13 on 26.12., main game script at 00:28 on 27.12.). The depot one dropped the demo restrictions on the garage, so test runs and the Windows build made in between did not include them. Real project folder not affected.
- A passenger who has got off is removed about 4.5 m along the pavement.
- Crew silhouettes look much alike; they are told apart by colour, sash and number.
- Crew palette textures a, b and upset are byte-identical.
- First-person driver's feet sit about 14 cm below the floor (from the seated eye height).
- Changed folders outside lane G: `Scripts/Game`, `Scripts/CityGen`, `.github/`, `Tools/Validation/`.
- The registry refused to claim G03 and G07 (G01 unfinished, held by another agent); no claim was forced.
- The GitHub workflow change has not run in CI. No pull requests: this session cannot push.

## Owner approval still needed
Provenance and licensing sign-off, visual review of the gallery, gait approval, new UI baselines.
