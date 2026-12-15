# Gearbox and steering of the bus (design note)

Status: implemented as a pure model, not yet wired into the demo HUD, audio or the network wire format (see "Open wiring").
All numbers are SIMULATED and ASSUMED (placeholders for playtest tuning), not measured.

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

## Open wiring (not done in this package)

* HUD gear/rpm/stall display and engine sound from `Rpm01` (`DrivingController.Rpm01`, `Gear`, `Stalled`).
* Network: the host receives only throttle, brake and steer from remote drivers, so a remote driver cannot shift; clients do not receive gear or rpm. Local/host driving works.
* Strings for a stall notice and the gear help line (localisation tables).
