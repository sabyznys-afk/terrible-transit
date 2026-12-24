# Station tuning hooks (C06, for human test H-5)

Status: PROVISIONAL. No number here has been played; the defaults are exactly the values the code had before C06 (a test pins this). This document does not claim the H-5 playtest.

## How it works
- `StationDefaults` (in `Game/Assets/Scripts/Stations/StationLogic.cs`) holds every default as a `const`. The old public constants (`DoorLogic.MoveSeconds`, `AssignmentPlanner.SwapCooldownSeconds`, ...) now point at it, so nothing that read them changes.
- `StationTuning` is the live table. `StationTuning.Active` is read by the logic every time it runs; assign a modified `Clone()` to retune, `StationTuning.Reset()` to restore. Assigning null restores the defaults.
- It is local and not networked: host and clients must run the same values (the host decides outcomes, so only the host's table matters for the rules, but HUD thresholds are read locally). No wire format changed.
- Not yet reachable from a settings screen or file: a playtest build sets it from code. Wiring a debug menu or JSON override is a follow-up.
- Unmanned stations are not a tuning field here: Clunky Auto efficiency (0.6) lives in `StationRules` (Contracts) and is pinned by C04 tests.

## Hooks (default, what it does, what to watch in H-5)
| Field | Default | Watch for |
|---|---|---|
| ManualLookAheadM / AutoLookAheadM | 300 / 120 m | Navigator call-outs arrive too late to act on (raise) or the board is noisy (lower); the gap is the reward for manning |
| DetourSecondsPerPoint | 120 s | Detour score weight of extra seconds vs risk and reward |
| DisputeTimeoutManned / Auto | 20 / 8 s | Conductor overwhelmed (raise) or disputes never bite (lower) |
| DoorMoveSeconds | 1.5 s | Door feels sluggish at stops (this is the door time) |
| DoorMaxOpenSpeedMps | 1.0 m/s | Door refuses to open on a slow roll |
| UnjamManned / UnjamAuto | 2 / 5 s | Unjam wait; manned should feel clearly faster |
| DoorSafetyCloseSpeedMps | 5 m/s | Doors slam shut under the player |
| OverheatAt, HeatPerLoad, HeatPerMps, HeatPassiveCool, HeatMannedCool | 100, 2.5, 0.02, 1.2, 0.4 | Mechanic idle (never overheats) or swamped (always); manned cool bonus |
| OverRevHeatPerSec / ClutchSlipHeatPerSec | 1.5 / 2 | Manual gearbox punishment |
| FuelIdleBurnPerSec / FuelThrottleBurnPerSec | 0.05 / 0.15 per s | How often refuelling is needed per shift |
| TyreWearPerKm | 4 | Tyre service frequency |
| FuseBlowThrottle / FuseBlowHeatMargin | 0.9 / 10 | Fuse blows too easily |
| FusePowerFactor / OverheatPowerFactor | 0.5 / 0.5 | Severity of faults |
| ServiceMaxSpeedMps | 0.5 m/s | Refuel and tyre swap refused at a crawl (repair time itself is `AutoRepairSec`/`AutoDamageRepairSec`; the manned repair is instant) |
| SlideThresholdMps2 / StrappedThresholdMps2 / MannedForceFactor | 3 / 9 / 0.8 | Luggage lost too often or never; value of the roof operator |
| PaAnnounceSec / PaCooldownSec | 5 / 15 s | PA spam or never used |
| KaraokeNoise, RadioNoise, PaNoise, IdleNoise | 75, 45, 60, 10 | Noise vs passenger tolerance |
| Radio/Karaoke Match/Miss mood, PaMood, NoisePenaltyMood | 0.04/-0.01, 0.06/-0.03, 0.02, -0.1 per s | Entertainer effect strength |
| PaMoodBoost | 0.1 | One-off lift of the PA (scaled by manned efficiency) |
| StampsPerStop | 5 | Supervisor rulings per stop (runs out too early?) |
| RestCooldownSec / FatigueFullSec | 60 / 300 s | How soon crews tire and rest calls are needed |
| UpheldCheer / WrongRulingUpset / ComplaintSec | 0.4 / 0.3 / 20 s | Supervisor feedback strength and complaint life |
| AutoStrapSec / AutoRepairSec / AutoDamageRepairSec | 8 / 10 / 20 s | How slow Clunky Auto is for roof strapping and mechanic repairs (the main cost of leaving a seat empty) |
| SwapCooldownSeconds | 30 s | Seat swapping too restricted or too free |
| HotSeatWindowSeconds / StampsPerSeatChange / StampsCompletionBonus | 60 s / 2 / 5 | Is the challenge doable with 8 players in 60 s; is the payout worth it |
| NearLimitFraction / OverLimitToleranceKph | 0.9 / 1 kph | Driver HUD warning colours |
| HudRefreshSeconds | 0.1 s | Refresh period of the shift HUD text and the Needs Board (ten times a second); also the Needs Board "cadence" |

Not hooked (not a station number): ticket/fare time, and Fare amount (`DemoShift.Fare`, economy).  No per-ticket service time exists; the Conductor serves instantly on the player's action. Say so in H-5 notes if serving feels too fast or slow.

## Defects found and fixed in C06 (code reading, with tests in StationTuningTests)
1. `MechanicLogic.Refuel` and `ReplaceTyre` accepted NaN speed and any reversing speed (the check was `speed > 0.5`). Now `!(|speed| <= limit)` like `RepairSystem`.
2. `DoorLogic.SafetyClose` changed the state of a Stuck (broken) door to Closing, where it then froze; a stuck door now stays as it was.

## Defects noticed, not fixed (design questions or other owners' files)
- `AssignmentPlanner.Swap` records the swap time even during a Hot-Seat, so a 30 s cooldown starts the moment the challenge ends or expires.
- `Swap`/`SwapCooldownLeft` with a NaN clock never cools down (callers pass the host clock; not reachable today).
- `StationRegistry` tracks one station per player, so with double-hatting the registry forgets the first hat when the second is released. Harmless while double-hat skips the conflict check; revisit if that rule changes.
- `ApplyHazard(NaN)` hits nothing; `NoiseLevel > NaN tolerance` gives no penalty.
- A PA announcement overwrites the previous Radio/Karaoke mode and turns the Entertainer Off afterwards (the music does not resume). Design call for H-5.

## What to watch in H-5 (needs humans)
Crews of 2, 4 and 8: which empty (Clunky Auto) station hurts most; Hot-Seat completable in 60 s at 8; unmanned Door and Mechanic at stops; Needs Board readability and refresh feel; Entertainer mood effect visible within one stop; Navigator warning gives enough time at bus speed. Record changes as a modified `StationTuning` and update the defaults and the pin test (`Defaults_Equal_The_Literal_Values_Of_Before_C06`) together.

## 2026-12-24: C06 fuzz, C05 matrix check, C10 client HUD (agent work, MEASURED by dotnet tests only; no Unity run, no human play)
Fuzz tests (`StationFuzzTests.cs`, fixed seeds, random + zero + negative + NaN + Infinity + huge inputs) over Door, Mechanic, Conductor, Roof, Entertainer, Navigator, Driver, Supervisor and AssignmentPlanner. Defects found by them and fixed, each with a regression test:
1. `MechanicLogic.Update` with `dt = Infinity` (or a huge dt) while standing still: `Infinity * 0` made TyreHealth NaN and `Math.Max(0, NaN)` kept it. Wear is now skipped at zero speed.
2. `DriverLogic.SpeedingSeconds10` overflowed `int` (became int.MinValue, so the clock ran backwards) after a huge dt. The clock is now capped.
3. `DriverHudModel` speed and limit: `(int)Math.Round(huge)` gave int.MinValue (negative speed on the HUD). Inputs are capped at 1e6.
4. `AssignmentPlanner.Swap` and `StartHotSeat` accepted a NaN or Infinity clock: a NaN clock skipped every cooldown and made a Hot-Seat window that never expires. Both now return InvalidArgument.
Still open (design question, pinned by a test, NOT changed): a swap made inside the Hot-Seat window records its time, so its 30 s cooldown can run past the end of the window (existing test `HotSeat_NeedsTwo_AndPaysPerSeatChange_ThenCompletionBonus` pins "cooldown is back after the challenge").

Crew matrix (C05): `CrewMatrixTests.cs` encodes DR-0013 separately from the code and checks crews 2..8 for full coverage, no idle player, double-hat only for the listed pairs, deterministic and stable results under join/leave/swap sequences, and the Hot-Seat rules (60 s window, 2 Stamps first change, 5 Stamp bonus, cancel on crew change). `Tools/Validation/check_station_matrix.py` generates `Documentation/STATION_MATRIX.md` from `StationMatrix.cs` and fails `run_all.py` (steps station-matrix-selftest, station-matrix) when the code, that file or the DR-0013 table disagree. The matrix is AGENT-DERIVED and awaits owner approval; nothing here shows it plays well.

Client driver HUD (C10): `DriverStationCrewTests.cs` checks, for crews 1..8, that the Driver is always held by a crew member, and that a network client's `DriverHudModel` (UpdateSeen) shows speed, limit and the no-stop line, no gear, no degraded line. WIRE-CHANGE ITEM (not done, multiplayer out of scope): the host knows `DrivingController.Degraded` (stale or invalid driver command) but a replica is told only the speed, so a client driver whose input is not arriving gets no degraded warning. Fixing it needs a new field in the host snapshot or a message. The client also does not get the next stop or the gear for the same reason.

## C10: a bus with nobody at the wheel (agent decision, UNPLAYED, not run in Unity)
Before: Clunky Auto drove on for ever and passed every stop. Now (played games; `DriverlessStops`, off in automated runs):
- Clunky Auto makes for the next open stop it can still halt at (braking 2 m/s2, never more than 3 m/s2), stops there and waits. Doors and boarding work as usual.
- With no stop left ahead, or off the road in free driving, it just comes to a stop where it is.
- A driver who gets up at a standstill still leaves the bus parked, as before.
- After the recovery layer's wait for a driverless bus (`ScooterAfterSec`, 30 s, PROVISIONAL) Clunky Auto moves on by one stop, so no shift can stick.
- A network crew that picks no driver in the lobby now stops at each stop.
Rule: `UnmannedStop` (engine-free), wired in `DemoGameUnmanned.cs`, capped through `DrivingController.AutoCapMps`.
