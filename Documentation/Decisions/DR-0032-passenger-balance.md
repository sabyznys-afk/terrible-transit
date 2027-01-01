# DR-0032 — Riders feel the bus at their own place, hold on, fall and get up; lifting off is not an emergency stop

Date: 2026-12-30 · Task: realism overhaul, passenger physics · Status: implemented and wired into the game. The pure parts pass
under plain .NET; the PlayMode tests have not been run. Not seen by the owner.

Supersedes the DR-0026 point "a full service brake (5 m/s²) no longer throws an average rider down".

## Decision

**Careful driving drops nobody. A full-pedal stop or a limit corner can drop somebody who holds nothing.** Somebody at a pole or a
rail stays up in the same manoeuvre; a seated rider is never thrown out of the seat.

For this to be true, lifting off the throttle must not brake like the pedal. It did: no throttle meant a target speed of 0 and the
profile's full brake (city bus 5 m/s²).

- Lifting off now slows the bus at 2 m/s² (`DrivingController.LiftOffMps2`). The brake pedal asks for its share of the profile's
  brake, at least 2 m/s²; full pedal is the full brake as before. This changes handling: braking distances without the pedal are
  longer, and a half-pressed pedal brakes less hard than before. Unmanned, held, broken-down and backing buses are unchanged.

## What the game does

- **What a rider feels** is the rigid-body acceleration at their place: `ax = v·w + α·z − w²·x`, `az = dv/dt − α·x − w²·z`
  (x right, z forward, w yaw rate, α yaw acceleration). The host reads it off the simulation's pose once a physics step, a client
  off the bus it draws. The sign is right in reverse; a jump of the bus (restart, back to the road) starts over.
- **Balance** is a damped pendulum (6 rad/s, damping 0.65). Limits, times `0.5 + brace/2` (brace 0.71 frail to 1.42 steady):
  free 4.0, walking 3.6, rail 6.2, pole 6.8 m/s²; seated none. Above the limit longer than the rider's reaction time means a fall.
  All numbers are assumed, not measured.
- **Holding on.** A pole within 0.5 m or a rail within 0.3 m sideways, taken while the ride is quiet, not while reading or on the
  phone. The arm reaches for it.
- **A fall** starts with the velocity of the bus where each part of the body is, the sway it was in and what the bus braked away
  under it. No fixed shove. The body stays down until it lies still and the floor is calm, at most 6 s.
- **A hard fall** (7.5 m/s² over `0.5 + brace/2`: a crash, or a frail rider in an emergency stop) waits for a crew member standing
  within 1.1 m for 1 s, or gets up alone after 10 s.
- **Getting up** happens in the nearest free standing place, clear of seats, furniture, poles, riders and crew; the body is carried
  there over the blend. Then they walk back, and cannot fall again for 4 s.
- **The cabin** the body falls in is built from the layout file (`BusInterior`): floor, walls, ceiling at `ceilingY`, stairs,
  doorways closed by an unseen slab, seats with backs, `solids`, and new `poles` and `rails` entries. It leans on the springs with
  the drawn bus.

## Not decided here

- Nothing new is sent over the network. Host and client simulate falls separately and can disagree about who fell.
- Crew figures do not fall.
- The variant layouts (`Layout/variants`) have no poles or rails. `Tools/Layout/make_variants.py` would copy the city bus's
  unshifted if run again.

## Amendment 2026-12-31 (ragdoll made visible and believable)

The owner could not see the ragdoll in play. From the code: the driver has their back to the passengers, few riders could fall at
all, a body got up within a second or two of landing, and its level of detail was chosen by where the fall had started.
Status: implemented, type-checked; no test run in Unity and nothing seen in the game yet. All numbers assumed.

- **Holding on:** three riders in ten (by id) do not hold on while nothing happens. A push of 1.2 m/s² or more that lasts 0.6 s
  without reaching the stumble level makes anybody with a hand free take hold. A wheelchair rider counts as seated.
- **Sway:** standing 1.8° per m/s² (at most 11°), seated 2.2° (at most 15°). What the bus brakes away under a falling body is
  capped at 2.2 m/s.
- **On the floor:** a body lies still for 1.6 s before it gets up (at most 6 s in all, as before).
- **The body:** joints bend the way human ones do (`RagdollLimits`), limbs collide with each other, standing and seated people
  and crew in the cabin are solid while somebody is down, speed against the bus is capped at 8 m/s and a body found outside
  the cabin is put back. The cabin shell moves after the bus in the same physics step.
- **Seeing it:** a small cabin-camera screen above the windscreen shows the fallen rider to a driver in first person
  (`CabinMonitor`). `-ttRagdollDemo <folder>` films the cases in the built game.
