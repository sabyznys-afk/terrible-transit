# J06 chaos-monkey bot report (no-softlock)

Status: single-player / pure-logic part only. Multiplayer (E09 events across clients, J03 network bots) is out of scope and NOT covered.

## What exists

Two headless bot suites, both pure C# NUnit tests compiled by `Tests/Recovery.DotNet/Recovery.Tests.csproj` (no Unity). They run the real shift, level, contract, station, recovery and free-driving logic through `ShiftRig` (`Game/Assets/Scripts/Recovery/Tests/EditMode/ShiftRig.cs`).

| Suite | File | Seeds | What the bots do |
|---|---|---|---|
| E09 chaos monkey | `ChaosMonkeyShiftTests.cs` | 1..1000 | Random stops/route/night/level; every ~4 s breaks a bus system, jams the mechanic, runs the tank dry, seats/removes/idles crew, hits door and ramp buttons, steers randomly, forces random events, parks the bus. |
| J06 hostile bots | `NoSoftlockBotTests.cs` | 1..1000 | 7 bot types (Competent, Monkey, Garbage, SeatGriefer, Sleepers, ButtonMasher, Saboteur) x 4 modes (campaign level, free contract, line without level, free drive) x roam on/off. Garbage bot feeds NaN, +-Infinity, float.MaxValue/MinValue, 1e9, Epsilon as pedals, steer, clutch and command age; invalid commands; teleports the bus. Multi-leg levels are driven leg by leg with a new watchdog per leg. |

Assertions: every shift ends (finished, level passed/failed, or towed to the depot) within the step budget (1800 s chaos, 3600 s hostile, simulated), with no exception, finite bus speed/distance/position at every step, level not still running after its last leg, level clock not past its limit by more than 1 s. Coverage gates: all 20 levels played, passed and failed levels both occur, last rung (depot tow) reached, every recovery rung exercised.

Control experiments (the bots must be able to find a softlock): the same seeds without the `RecoveryWatchdog` leave many shifts stuck, so the bot is not vacuous.

Softlock detector: the `RecoveryWatchdog` itself (no progress for 45/90/135 simulated seconds -> rest stop / tow and fine / tow to depot, which ends the shift). The bots assert that this ladder always terminates a shift, rather than re-implementing a second detector.

## MEASURED results (dotnet test, this worktree, 2026-12-23)

`dotnet test Tests/Recovery.DotNet/Recovery.Tests.csproj`: 60 passed, 0 failed, 9 s test time (14.5 s wall including build check).

- Chaos monkey: 1000 shifts, 0 stuck; 868 to end of line, 0 towed to depot, 132 level failed first; longest 594 s simulated; rungs used: scooter 823, rest stop 899, tow 121, night quiet 260. Control without watchdog: 44 of 100 shifts never ended.
- Hostile bots: 1000 shifts, 1060 legs, 0 stuck, 0 exceptions, 0 non-finite state; passed 18, failed 482 (BrokenDownTooLong 89, TimeUp 52, TooManyMissedStops 223, Abandoned 103, TooManyAngry 15); ended without a level 500; towed to depot 242; walked away 204; 20 of 20 levels; 49 mode/bot/roam mixes; longest 2470 s simulated. Control without watchdog: 28 of 41 level-less shifts never ended.
- Free-driving pin test passes (see below).

Both suites are deterministic (seeded). Seeds are 1..1000 in each; to reproduce a failure, use the seed printed in the failure message.

## Real softlocks found

No uncaught softlock was found in the current logic by these runs, so no logic change was made in this task. One open-ended case is by design (DR-0014) and pinned by a test (`Free_Driving_Without_A_Level_Waits_For_A_Seated_Driver_And_Ends_Once_He_Leaves`): free driving without a level has no clock, so a seated driver looking around is not ended; the bots walk away after 600 s and the shift then ends. This is a design choice, not a defect, but a human player can stay in it indefinitely.

## What the bot does NOT cover

- Unity physics: wheel colliders, real collisions, getting wedged against real geometry. Free roam uses the pure `RoamWorld` box model only.
- Multiplayer: several clients, dropped packets, host migration, seat races over the network, E09 event synchronisation, J03 network bots. Out of scope here.
- Rendering, audio, UI flow, menus, save/load interruption, scene loading.
- Real route chunk data: stops and route length are synthetic (chunk-aligned), not the authored chunks.
- Real-time behaviour (frame hitches, timers driven by Time.deltaTime); the rig uses a fixed 0.2/0.25 s step.
- Tuning: all recovery numbers are PROVISIONAL; this report proves termination, not that the experience is fun or fair.
- Passed shifts are rare (18 of 1000 hostile) by design; this is not a balance test (that is E01).

## Wiring

`Tools/Validation/run_all.py` already runs `recovery-dotnet` (which contains both suites, ~10 s). No further change.
