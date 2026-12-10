# DR-0004: City Bus becomes 14.5 m with eight physical crew stations

Date: 2026-12-10. Status: **approved by the owner** (chat, 2026-12-10). Reviewed state: commit `4394107`.

The approval covers the bus architecture and layout. It is **not** production acceptance of any model.

## Context
The design promises a 24-seat City Bus run by up to eight players. The 12 m test model has 33 seats and a 0.56 m aisle, which a 0.60 m player cannot walk.

## Decision
- City Bus body 14.5 x 2.55 x 3.10 m, single rigid body.
- 24 passenger seats (the specification wins over the model's 33), 2 standing places, 8 crew stations, roof access through a hatch.
- Layout data in `Game/Assets/Layout/city_bus_layout.json`; rationale and alternatives in `Documentation/BUS_INTERIOR_AND_8_PLAYER_LAYOUT.md`.

## Rejected
- Keep 12 m: 12 seats once the crew has room (measured, `Documentation/BUS_SIZE_COMPARISON.md`).
- 18 m articulated: 27 seats, at the price of a second moving frame for physics, cameras and networking.
- Wider body: no longer fits the street lane.

## Consequences
Rebuild the city bus art; define minibus double-up rules; re-plan the coaches; set interaction radius 0.5 m; define bridge clearances.
