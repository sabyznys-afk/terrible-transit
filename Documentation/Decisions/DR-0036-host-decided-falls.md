# DR-0036 — The host decides who falls

Date: 2026-12-30 · Status: implemented; covered by automated tests; not checked over a real network or by a person. Amends DR-0032.

## Context

Balance and falls were decided on every machine from its own picture of the bus. A client's picture lags and is smoothed, so a passenger could be on the floor on one screen and standing on another.

## Decision

- The host's crowd decides. Who is on the floor or getting up travels as bit 6 of the state byte each passenger already has in the shift view, so the message keeps its size.
- A client's crowd never decides a fall. It starts one when the host's bit turns on, and plays the tumble and the getting up itself.
- `WireFormat` 12 (with DR-0035), so an older build is refused instead of misreading the state byte.

## Limits

- The ragdoll pose and the place where a passenger lands are still simulated on each machine and can differ.
- A lost packet delays a fall on a client by one view; a fall shorter than the send interval would be missed.
- Crew members do not fall.
