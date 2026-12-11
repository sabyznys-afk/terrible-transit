# DR-0002: B01 jitter limit applies after the pile has settled

Date: 2026-12-09. Task: B01.

## Decision
The "no jitter > 2 cm" gate is judged during constant-speed cruise **starting 5 s after the cruise begins**.

- Owner decision: the limit applies after settling, not to the transient after acceleration.
- The 5 s figure was chosen by the implementing agent and is open to change.

## Why
Acceleration presses the loose bodies against the back wall. When it stops, the pile relaxes. Measured in the B01 high-load workload (Unity Editor PlayMode): 38.8 cm maximum over the whole cruise, 22.6 cm ignoring 1 s, 2.6 cm ignoring 5 s.

## Consequence
The gate still **fails** under this rule: 2.64 cm against 2 cm, from a crate on top of the pile slipping and landing about 14.5 s into the cruise. The whole-cruise value stays in the report as information.

2026-12-11: the same rule is now also applied by the pile benchmark `BusLocalPhysicsBench`, which had not implemented it (see DR-0003).
