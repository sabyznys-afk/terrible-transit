# DR-0024: the crew can walk round a standing bus and sprint; the bus waits for them; E takes only the station you stand at

Date: 2026-12-29. Status: implemented, owner approval pending (asked for in the owner's directive, not yet played by the owner).

## Context

Outside the bus there was only a small strip in front of each door, there was no sprint, and pressing E with nothing near walked
the player to the driver's seat.

## Decision

- While the bus **stands**, the ground all round it can be walked: a strip `KerbDepth` (1.2 m) wide on all four sides. It is entered
  and left only through an open door. The hull is solid from outside. The route finder knows the whole strip.
- **Left Shift** (`walk.sprint`) sprints: 3.2 m/s instead of 1.8 m/s around the bus, 6 m/s instead of 3.6 m/s in the depot yard.
  ASSUMED values. No gamepad button yet.
- **The bus does not move while anybody of the crew is outside.** With the doors shut the game says why. The recovery watchdog counts
  this as standing by choice. A player who stays outside keeps the bus where it is; one who leaves the game no longer does.
- **E** takes a free station only if you stand at it. Otherwise it says so and nobody moves. The number keys still walk you there.
- While the bus is held (doors open, somebody outside) a seated driver **keeps the chosen gear**. A client driver's predicted bus
  uses the host's gear.

## Wire

The walk message's climb byte is now a set of flags (bit 0 climb, bit 1 sprint), and the driver acknowledgement carries the gearbox
in the upper bits of its flags byte. Both ship under protocol 3, which no distributed build has used yet.

## Consequences

- The strip is flat and 1.2 m wide everywhere: it does not look at kerbs, walls or traffic beside the bus. The crew can stand on the
  road side of the bus. When there is traffic (issue P-21) the road side needs a rule.
- Walking away from the bus, into the city, is not part of this.
