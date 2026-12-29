# Gearbox and steering of the bus (design note)

Status: implemented as a pure model; the player option "Manual gearbox" (lever mode) is wired into settings, HUD, cab lever and shift sounds for the local driver. Engine sound from rpm and the network are not (see "Open wiring").
All numbers are SIMULATED and ASSUMED (placeholders for playtest tuning), not measured.

Since DR-0023 the driver also has a selector on Q (D, R, N, forward gears), the city bus has five gears, and a remote driver can use the selector.
Where the text below says otherwise (six city-bus ratios, no reverse, local driver only), DR-0023 wins.

## Steering (context)

The bus is a kinematic bicycle model (`Sim/BusRouteFollower.cs`, `BicycleModel`): front wheel angle follows the input with a speed-sensitive lock
(city bus 32 degrees at standstill fading to 6 degrees at 25 m/s) and a rate limit, yaw rate = v * tan(angle) / wheelbase (city bus 7.4 m), the velocity
always points where the bus faces, grip is lost only beyond a lateral acceleration limit (understeer). The route centreline stays the reference for progress,
stops and events; the bus can leave it by up to 2.5 m (road corridor) and scrapes and slows at the edge. Unmanned, Clunky Auto and degraded drivers are
steered by an autopilot (Stanley controller with curvature feed-forward) through the same model. Per-bus data lives in `HandlingProfile`
(`WheelbaseM`, `MaxSteerDeg`, `HighSpeedSteerDeg`, `SteerFadeSpeedMps`, `SteerRateDegPerSec`, `MaxLatAccelMps2`).

## Goal of the gearbox

Each bus type describes its drivetrain as data. Every bus ships as AUTOMATIC, so nothing changes until a bus is set to MANUAL.
A manual bus has a clutch, can stall, needs shifts and rewards rev matching.

## Data (`TransmissionSpec`, on `HandlingProfile.Transmission`)

| Field | Meaning (city bus default) |
|---|---|
| `Mode` | `Automatic` (default) or `Manual` |
| `GearRatios` | forward ratios, gear 1 first, strictly descending (3.6, 2.1, 1.4, 1.0, 0.8, 0.65) |
| `FinalDrive`, `WheelRadiusM` | 4.1, 0.5 m |
| `IdleRpm`, `RedlineRpm`, `StallRpm` | 700, 2400, 420 |
| `PeakTorquePos01` | torque peak position between idle and redline (0.45) |
| `ShiftTimeS` | drive cut while a gear changes (0.35 s) |
| `AutoUpshift01`, `AutoDownshift01` | automatic shift points as a fraction of redline (0.82, 0.38) |

Switching a bus to manual at runtime: `HandlingProfiles.City.Transmission.Mode = TransmissionMode.Manual;` (the drivetrain resets to neutral on the change).

## Model (`Sim/DriveTrain.cs`, pure C#, fixed step, deterministic)

Inputs per tick: throttle, wheel speed, clutch pedal 0..1, shift up/down pulses. Outputs: `Gear` (0 = neutral), `Rpm`, `Rpm01`, `Clutch01`, `Stalled`,
`Shifting`, `TorqueFactor` (0..1, scales the bus's maximum acceleration), `EngineLoad01`, `ClutchSlip01`, `OverRev`, `Jolt`, counters `Grinds`, `Stalls`, `RefusedDownshifts`.

* Automatic: the gear and rpm are simulated (for engine sound and HUD) but `TorqueFactor` is always 1, so vehicle behaviour is bit-identical to a bus without a drivetrain.
  It shifts up above 82 percent of redline, down below 38 percent, and kicks down at full throttle below 45 percent.
* Manual starts in neutral. A shift needs the clutch pressed (above 0.6), else it grinds (no change, small jolt). One gear per pulse, never during a shift in progress.
  A downshift into a gear that would turn the engine above 110 percent of redline is refused (money-shift protection).
* Clutch: the pedal is smoothed (0.15 s). Engagement blends the engine between free revving (idle plus throttle) and the wheel-locked rpm.
  Locked rpm below `StallRpm` (with the clutch more than 30 percent engaged) stalls the engine: no torque until the clutch is pressed (or neutral) for 0.8 s.
  Slipping the clutch at a standstill in first gear pulls away without stalling.
* Traction: `TorqueFactor = torqueCurve(rpm) * gearRatio / (0.8 * ratio of 2nd gear) * clutchBite`, so low gears pull hard, top gear pulls weakly, a shift or neutral gives 0,
  and above redline the limiter cuts the torque. With zero traction the bus coasts down (`CoastDecelMps2` = 2.5) instead of holding speed.
* Rev matching: dropping the clutch with the engine rpm far from the wheel-locked rpm gives a backwards jolt (`Jolt`, m/s^2, one tick) that reaches
  `LocalAcceleration.Z` and therefore the passengers. Matched revs give none.
* Heat: `MechanicLogic.Update(dt, speed, throttle, efficiency, engineLoad01, overRev, clutchSlip01)` heats by engine load (lugging in a high gear is hotter), plus over-rev and clutch slip.
* Unmanned or degraded driver on a manual bus: the drivetrain runs as automatic (`ForceAutomatic`), so Clunky Auto never stalls.

## Input mapping (action ids in `DriverActions`)

| Action | Keyboard | Gamepad (Input System service) |
|---|---|---|
| `drive.shift.up` | X | right bumper |
| `drive.shift.down` | Z | left bumper |
| `drive.clutch` | Left Shift (held) | d-pad down |

Z, X and Left Shift are not used by any other game action. `DriverInputAdapter` edge-detects the shift keys (holding a key is one shift) and reads the clutch as an axis
(analogue trigger later) or digital 0/1. The legacy `KeyboardGamepadInput` in `Scripts/Game` must map the same ids (hook in the work report).
On the legacy gamepad mapping RB/LB are already "next station"/"climb"; they may be claimed only while seated at the driver station of a manual bus. The left trigger is free there and suits an analogue clutch.

## Lever mode (the player option "Manual gearbox")

Settings > Controls > "Manual gearbox" (`GameSettings.ManualGearbox`, off by default: every bus shifts itself, as before). When on, the local player's own bus uses the manual model in **lever mode**:

* `DriveTrain.AutoClutch = true`: the clutch pedal is ignored, a shift never grinds or jolts (it only cuts the drive for `ShiftTimeS`), and the two lowest gears slip below `LaunchSlipMps` so pulling away from a stop does not stall. Higher gears stay locked: lugging in third at a crawl stalls (`Stalls`, a one-tick shudder), the engine restarts by itself after `RestartDelayS` and the lever drops to neutral, so it cannot stall again at once and nothing needs the clutch. The limiter and the money-shift refusal on downshifts stay.
* `DriveTrain.ShiftCount` / `LastShiftDir` count real gear changes (no refused, top-gear or neutral no-ops): the shift sound and the tutorial read them. `DrivingController.Shifted(gear, dir)` is raised after each one.
* The mode lives on a per-controller clone of the spec (`DrivingController.SetManual`); `HandlingProfiles.*` are never mutated. Switching on while rolling picks the best-fit gear (`DriveTrain.BestGearFor`), at a standstill it starts in neutral. Z/X shift, Left Shift (the pedal) is ignored in lever mode. Pad: only the Input System service maps the bumpers; the legacy `KeyboardGamepadInput` has no shift mapping yet.
* HUD: `DriverHudModel.GearLine` ("Gear 3" / "Gear: neutral", empty in automatic) and `GearAlertLine` ("Engine stalled" or the gear in the danger colour at the redline). Cab: `GearLeverView` (greybox shaft and knob, layout in the pure `GearGate`; final art awaits owner approval). Sounds: `sfx.station.driver.shift_up` / `shift_down` (candidate audio, local manual driver only).
* Remote drivers and replicas: `DrivingController.ManualAllowed` is false unless the LOCAL player sits at the wheel on a solo or host machine (`DemoGame.ManualGearboxAllowed`), so that bus shifts itself. The wire format is unchanged.

## Open wiring

* Engine sound from `Rpm01` (`GameAudio` still follows speed and load).
* Network: the host receives only throttle, brake and steer from remote drivers, so a remote driver cannot shift (forced automatic); clients do not receive gear or rpm and show no gear line.
* Legacy gamepad shift mapping, mouse-wheel lever, a hand on the lever, a gear help line.
