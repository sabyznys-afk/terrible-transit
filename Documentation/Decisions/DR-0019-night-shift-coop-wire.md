# DR-0019: night shift in co-op, and what would need a wire change

Date: 2026-12-28. Status: proposed (draft for the owner; the wire changes below are not made).

## In the build (NS02), no message changes shape

- A night shift travels as `ShiftStartParams.Stage = -1` (levels use the same field, DR-0009). `WireFormat` stays 7.
- The host alone ends and books the shift. A night too short to count goes out as a plain-shift receipt with `Passed` false.
- The receipt's `Missed` carries, for a night shift, the stops never served.
- A client marks the next stop and every stop somebody stands at.
- The host sends no checkpoint on a night shift.

## Known limits

- A client's markers differ from the host's: an open stop with nobody at it is marked only while it is the next one, and a served stop where somebody was left behind stays marked.
- A lost host ends a night shift: nothing to resume, nobody is paid.
- A build from before NS02 with wire 7 can still join a night host. It shows a daytime free drive and books a short night as a shift.

## Proposed, needs a wire change

1. A served-stop mask in the replicated scalars, so a client's markers match the host's.
2. Night state in the checkpoint (calls, stops ever served, reopening clocks, the night draw), so a lost night shift can be resumed.
3. `WireFormat` 8, which also keeps pre-NS02 builds out of a night lobby. This one could be taken alone.

None of these touches `com.terribletransit.contracts`.

## Evidence

`NightShiftCoopTests` (EditMode) and `NightShiftCoopPlayModeTests` (PlayMode, one process over loopback). Not seen on two PCs.
