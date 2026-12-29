# DR-0023: Q opens a gear selector (D, R, N, forward gears); the PA moves to J

Date: 2026-12-29. Status: implemented, owner approval pending (asked for in the owner's directive, not yet played by the owner).

## Context

The owner wants to change gear from a selector opened with Q: reverse, neutral and 1-5, picked with the mouse. Q was the entertainer's PA.
The lever mode (X/Z) existed, without reverse, and was for the local driver only.

## Decision

- **Q** (`drive.gears`) opens a gate over the screen; only the driver has it. The mouse is released, driving keys keep working, the game does not pause.
  The PA defaults to **J**. A saved key map still holding PA on Q moves it to J.
- The gate has D (automatic), R, N and every forward gear of the bus. Picking R, N or a number switches to the manual box; D switches back.
- **City bus: five gears** (5.5, 3.5, 2.2, 1.7, 1.38, final drive 4.1), about 20 / 31 / 50 / 65 / 80 km/h at the redline. ASSUMED values, not tuned by play.
  The other buses keep their own sets (regional 6, highway 8).
- Refused, with a message and no change: a gear that would over-rev; third or higher when it could only stall; reverse unless standing;
  a forward gear while rolling backwards.
- With the manual box, **reverse is R plus throttle and the brake is only a brake**. The automatic still reverses on the held brake, as before.
- A **remote driver** can pick gears too (command `Gear`), and the host's gearbox is sent to clients for their HUD. X/Z are still local only.
- **Network protocol 3** (wire format 10): builds with protocol 2 or older are refused.

## Not done

Gamepad access to the selector (bumpers shift while the manual box is on). Engine sound from rpm (audio is out of scope).
