# DR-0020: incidents in the status message (wire 9)

Date: 2026-12-28. Status: implemented, not tested on two physical PCs. Owner decision: none needed to ship on the branch.

## Decision

The host runs the incidents on board (`IncidentBoard`). Clients are told in the DR-0015 status message: up to 3 open incidents
(kind, passenger id, seconds left, past patience), a running count of settled ones and the kind of the last. A client's action
button already reaches the host, so no command changed. `WireFormat` 8 -> 9: a build of the other number is refused at join.

## Why the status message

The scalar message is close to its 256-byte limit; the status message has room (about 25 bytes added).

## Not covered

- Open incidents are not in the checkpoint: after a resume or a host change they are gone, without penalty. Ignored ones are kept,
  as part of the saved mistakes.
- The client judges its own distance to nobody; the host does, with its own passenger positions (reach 1.4 m).
