# DR-0019: night shift in co-op, and the wire change it needed

Date: 2026-12-28. Status: wire changes made on the owner's instruction of 2026-12-28 ("decide and implement the required
wire-format changes"); not yet tried between two computers.

## How a night shift travels

- `ShiftStartParams.Stage = -1` (levels use the same field, DR-0009).
- The host alone ends and books the shift. A night too short to count goes out as a plain-shift receipt with `Passed` false.
- The receipt's `Missed` carries, for a night shift, the stops never served.

## Changed with `WireFormat` 8

1. The shift view's scalars end with the number of stops and one bit for each: served (closed) or open. A client marks the
   open stops, exactly as the host's screen does, on a day free drive too.
2. Checkpoint format 4 carries the night: calls, stops ever served, calls counted on this visit, the time until each closed
   stop opens, and every rider's destination. A lost night shift is resumed like a day shift and booked to whoever resumes it,
   under its own shift id, so it is paid once.
3. A build with wire 7 or older is refused at joining (version mismatch).

A checkpoint of a day shift cannot be restored into a night shift, nor the other way round.
None of this touches `com.terribletransit.contracts`. Checkpoints live only in memory, so no saved file changes.

## Known limits

- The night's random draw is not in the checkpoint: a resumed night rolls new crowds and quiet times for stops that close
  from then on. Times already running are kept.
- A checkpoint is sent after each call and every 5 seconds: up to a few seconds of a night can be lost with the host.
- A rider still in the doorway when the checkpoint was taken is given a destination anew.

## Evidence

`NightShiftCoopTests`, `NightShiftWireTests` (EditMode) and `NightShiftCoopPlayModeTests` (PlayMode: several games in one
process over loopback UDP). Never run on two computers, so this is not evidence that night co-op works over a real network.
