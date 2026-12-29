# Performance of the Windows build (audit item P-07)

**The measurement code described below is not committed yet:** it has not been run in a build.

Date: 2026-12-29. **Nothing has been measured with the measurement described here.** It is written and it compiles
without Unity; the game has not been built or run with it. There are no new numbers in this file.

The only earlier figures are in [Reports/perf_demo.md](../../Reports/perf_demo.md) (2026-12-11). They come from a
different drive and an older game, so they are not a "before" for anything.

## Status

| Item | Implemented | Measured | Not yet measured |
|---|---|---|---|
| Frame time: median, p95, p99, worst | yes, wall clock | no | release and development builds |
| CPU time, main and render thread | yes, `FrameTimingManager` | no | whether the release build returns values |
| GPU time | yes, needs Frame Timing Stats (now on in Project Settings) | no | whether D3D12 returns values on this PC |
| Draw calls, batches, set-pass calls, triangles, vertices | yes, per frame | no | which counters exist in a release build (`null` where absent) |
| Shadow casters, visible skinned meshes | yes | no | same |
| Shadow cost | yes, second run without shadows, difference of medians | no | the two runs' noise against the difference |
| Memory: total, managed, graphics | yes | no | graphics memory may exist in the development build only |
| GC bytes and allocations per frame | yes, plus a count of collections | no | per-frame values are expected from the development build only |
| Same conditions before and after | yes, see below | no | run-to-run spread (run it three times) |
| Audio cost | no: automated runs are muted | no | cost with sound on |
| Vsync judder at 180 Hz (P-07 hypothesis) | no: the drive runs with vsync off | no | needs a played session or a vsync variant |
| Network session (host or client) | no | no | the drive is solo |
| Weaker hardware | no | no | the 33.3 ms target |

## How to run it

PowerShell, from the repository root. Build first: an older build has the old measurement, and the demo build ignores
every `-tt` switch.

```powershell
$env:UNITY_EXE = 'C:\Program Files\Unity\Hub\Editor\6000.4.0f1\Editor\Unity.exe'
powershell -File Tools\Build\run_unity.ps1 -Mode build
powershell -File Tools\Build\run_unity.ps1 -Mode execute -ExecuteMethod TerribleTransit.Build.BuildScript.BuildWindows64Development
python Tools\Validation\perf_report.py --day --out Reports\perf\before
```

Output in `Reports\perf\before`:

- `perf_report.md`: the table, with the shadow cost
- `perf_release.json`, `perf_release_without_shadows.json`, `perf_development.json`,
  `perf_development_without_shadows.json`: everything recorded

After a change, build again and use `--out Reports\perf\after`. For one player only, add `--exe <path to the exe>`.

One run without Python:

```powershell
Start-Process -Wait Game\Build\TerribleTransit.exe -ArgumentList '-screen-fullscreen','0','-screen-width','1920','-screen-height','1080','-ttPerf',"$PWD\Reports\perf\drive.json",'-ttPerfDay'
```

| Switch | Meaning |
|---|---|
| `-ttPerf <out.json>` | run the drive, write the report, quit. Without it none of this runs |
| `-ttPerfDay` | the day cycle runs, as for a player |
| `-ttPerfNoShadows` | the main camera draws no shadows (the mirrors never do) |

The window opens for about as long as the drive takes. Leave the PC alone while it runs, or note that it was in use.
The reports hold the hardware names (CPU, GPU, RAM, OS) and no user name, machine name or path. The player log, which
does hold paths, stays in the temporary folder.

## What the drive is (scenario 2)

- Default game settings, not the ones saved on the PC; nothing is saved.
- The city bus drives the route at a fixed throttle with lane assist. No keyboard, mouse or pad input reaches the game.
- 40 passengers (more than the city bus's capacity of 26, on purpose) and 8 crew stand-ins aboard.
- City life (walkers and cars) on, driver in first person, so one mirror is drawn each frame.
- The HUD a solo player gets (`TidyHud`, station HUDs).
- Vsync off, no frame cap. Each frame advances the game by 1/60 s; 900 frames of warm-up, then 1800 measured.

The report records what was really there (`passengers`, `walkersShown`, `carsShown`, `mirrorFrames`, `shadows`,
`metresDriven`, `unfocusedFrames`). Read those before comparing two runs.

Limits of "same conditions":

- City meshes are built on a worker thread and arrive by wall clock, so the frame on which one is uploaded can differ.
- The HUD and city refresh timers use unscaled time. Whether `Time.captureDeltaTime` covers that was not verified.
- The 1/60 s step means physics runs more per frame than in real play above 60 frames per second.
- Road events, breakdowns, the event director and the tutorial are off, as in every automated run.
- Esc is not blocked: opening the menu during the run spoils it.

## Changes that come with this

- `Game/ProjectSettings/ProjectSettings.asset`: `enableFrameTimingStats` is now 1. It applies to every build, with or
  without the switch. Without it a release build reports no CPU or GPU time. Unity describes the cost as small; that
  was not measured here.
- `Tools/Validation/perf_gate.py` now refuses to compare reports of different drives. `perf_baseline.json` is from the
  first drive, so the nightly `perf_gate.py --run` will report INCOMPARABLE (exit 2) until a new baseline is measured
  and approved. The baseline was not edited.

## Likely costs

**All of this is a reading of the code, not a measurement.** The order is a judgement. Line numbers are from
2026-12-29; `PassengerCrowd.cs` was being edited at the time. Paths are under `Game/Assets/Scripts/Game` unless noted.

| # | Where | What may cost |
|---|---|---|
| 1 | `CityWorld.cs:670-675` | When a tile changes level, its far and mid buildings, signs, street detail, furniture and road paint are built and uploaded **on the main thread**. Only close-up meshes (`:660-664`) and site meshes (`:507`) go to a worker. A likely source of hitches. |
| 2 | `CityWorld.cs:578-585`, `:364-389` | A finished close-up tile uploads up to four meshes in one frame, each through new managed arrays (garbage). |
| 3 | `DriverMirrors.cs:34-35`, `:54-66` | One extra camera every frame: its own culling and URP passes. |
| 4 | `Game/Assets/Settings/UniversalRenderer.asset:67-72` | SSAO at full resolution (`Downsample: 0`), a renderer feature, so presumably for the mirror cameras too. |
| 5 | `Game/Assets/Art/WN/Runtime/ToyboxWeather.cs:321-331` | The sun-shaft pass is queued for every game camera, mirrors included, when the sun is in front of it. |
| 6 | `Game/Assets/Settings/UniversalRP.asset:28,46,57,58`, `ToyboxWeather.cs:156` | MSAA 4x; 4096 shadow map, 150 m, 4 cascades, soft shadows. |
| 7 | `ToyboxWeather.cs:362-367`, `:180-181` | Day cycle: light, sky and post written 10 times a second; reflections (`DynamicGI.UpdateEnvironment`) every 4 s. |
| 8 | `PassengerFigure.cs:250-281` | Per figure per frame: visibility test, a loop over the corrective blend shapes, bone corrections. Applies to passengers and street walkers. |
| 9 | `PassengerCrowd.cs:441`, `:540`, `:614` | Loops over all riders from inside one rider's update: cost can grow with the square of a full bus. |
| 10 | `ShiftView.cs:67` onwards, called from `DemoGame.cs:1297` | The view of the shift, including the passenger list and every stop's queue, is rebuilt every frame. |
| 11 | `CityLife.cs:81-101`, `RouteScenery.cs:25-40` | Every walker of the whole route is examined every frame; each shown one then searches the route's chunks from the start. |
| 12 | `DemoGameNet.cs:556` | A new list and delegate every frame, offline too. |
| 13 | `ToyboxWeather.cs:394` | An `OnGUI` method (preset keys) makes Unity run IMGUI events every frame, which usually allocates. |
| 14 | `DemoGame.cs:1130-1139`, `:1190-1201`; `ShiftHud.cs:398-412` | HUD text 10 times a second allocates lists and joined strings; changed text rebuilds its canvas. |
| 15 | `Game/Assets/Scripts/Stations/DriverHudPresenter.cs:21-47` | The driver HUD is refreshed every frame, not at 10 Hz. |
| 16 | `FigureRig.cs:77-86` | `AlwaysAnimate` only while a figure holds something: in play that is the seated driver (`CrewFigures.cs:73`), one animator. Probably small. |
| 17 | `FigureRig.cs:111-172` | Mesh variants with copied blend shapes are built the first time a figure needs them: a single hitch, then cached. |
| 18 | `GameAudio.cs:287-312` | A few sources updated per frame. Probably small; muted in the measurement. |

## Next

1. Build, then run the measurement three times and keep all three.
2. Look at the worst frames against the median first: rows 1 and 2 would show there, rows 3 to 6 in GPU time.
3. Change one thing at a time and measure again with the same switches.
4. Replace `Tools/Validation/perf_baseline.json` after the owner has seen the numbers.
