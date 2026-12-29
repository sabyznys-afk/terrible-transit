# DR-0027 — People on the pavements and cars in the other lane

Date: 2026-12-29 · Task: F20 (P-21, part) · Status: see the plan for what is tested; not seen by the owner.

## Decision

- `CityLife` draws walkers (one per 14 m and pavement, 45 m behind to 85 m ahead of the bus) and cars in the oncoming lane (one per 95 m, 10 m/s).
- Their place is a function of their number and the time, so only what is near the bus exists. Figures and cars that drop out of sight are reused.
- It reuses the passenger models and the town's parked-car models. No new assets.
- On in a played game, off in automated runs, so balance, performance baselines and screenshot tests are unchanged.

## Limits

- Pictures only: the bus drives through them. Nobody reacts, cars do not stop or queue.
- Each screen runs its own clock: two players may see a walker in slightly different places.
- Only the bus's own street; side streets stay empty.
- **Frame time with them on is not measured.**
