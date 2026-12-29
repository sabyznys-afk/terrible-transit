# DR-0030 — Passengers go back after a fall, look for the bus, and turn instead of snapping

Date: 2026-12-29 · Task: P-09 (part, after DR-0026) · Status: implemented and covered by PlayMode tests. Not seen by the owner.

## What the crowd does now

- **After a fall.** A rider who gets up away from their seat or standing place walks back: into the aisle, along it, to the place.
  This covers the ragdoll (a body lands where it lands) and somebody knocked over on the way to a seat. A rider still waiting
  inside the door goes back there.
- **At a stop.** A waiting rider turns to the bus's front door when it is within 27 to 35 m (by passenger id, so heads do not
  turn together), stops what they were doing, and turns back when the bus has gone.
- **Turning.** 360°/s on the move, 150°/s while waiting. A rider's first appearance is not a turn.
- **Shut doors.** A boarding figure waits outside a door that is not open (one already up on the step is stopped only by a fully
  closed door, so a client's figure that trails the host is not shut out). If the bus drives off meanwhile (over 2 km/h), the
  figure is put inside: the simulation already has them aboard.
- **On a jolt** (2.5 m/s² and up) riders put down the phone or the book, seated ones too.
- **Doors.** A rider who had once fallen as a ragdoll no longer held the doors on the way out; now they do (DR-0022).

All of it is presentation: a function of the replicated view and the drawn bus's pose. Nothing new is sent, and the simulation
does not see it. A thrown body can land in different places on host and client; both walk back to the place each reserved.

All numbers above are design choices, not measurements.

## Not done (P-09)

- Walking speed still starts and stops at once. Ramping it would lengthen boarding, which shift time limits depend on (DR-0022).
- Walkers back to their place go through standing riders and seats' legroom: there is no path finding.
- Seated riders do not lean with the bus.
- Several figures shut out together can end up on the same spot at the kerb.
- A driverless automatic door does not reopen for a figure it shut out after its 30 s; that figure is put inside on departure.
- Whether it looks believable is for the owner to judge.
