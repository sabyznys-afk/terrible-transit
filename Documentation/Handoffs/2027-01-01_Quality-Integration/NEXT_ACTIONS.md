# Next actions, in order

## Found in the last checks, not fixed
1. Regular slow frame in the new build (see SESSION_HANDOFF). Profile a development build with mirrors on and off.
2. One rider's joint bent 121 degrees past its limit in the hardest corner of -ttRagdollDemo (the cabin test allows 35).
3. About 2 s stall when the company save is written inside a physics step after damage (seen with the test save on D:).
4. Smaller: oil stains at stops read as hard black blots; a passenger holding a rail still falls on full emergency braking;
   demo backdrop posts pass through the bus in its turn (demo only).

## Waiting for the owner
- Lane rule: `QO-lane` refuses any corner that leaves the bus's lane, and then only the minibus fits the generated lines.
  Recommended: keep it unmerged and widen the streets until at least the city bus fits. Until then the planner does not
  stop a bus swinging into the oncoming lane.
- Playing the build; two-PC co-op test; approval before any merge to main.

## Not finished from "Quality Integration V2"
- 12 of the 20 jobs are still text panels; wheelchair work overlaps the expansion branch.
- Krea textures: confirm each is used; normal and roughness maps.
- Glass: repair cost and persistence tests and captures; the `Close(arc)` road closure is not triggered by any game event.
- Independent code review of the branch.
