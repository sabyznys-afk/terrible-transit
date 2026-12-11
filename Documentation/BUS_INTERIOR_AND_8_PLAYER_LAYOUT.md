# Bus interior and eight-player layout (City Bus)

Date: 2026-12-10. Decision record: [DR-0004](Decisions/DR-0004-city-bus-14m5-eight-station-layout.md).

**Status: layout approved by the owner on 2026-12-10 (DR-0004), tested in geometry, not played by anyone.**

Single source of numbers: [`Game/Assets/Layout/city_bus_layout.json`](../Game/Assets/Layout/city_bus_layout.json). The greybox, the tests, the drawings and the station table are all generated from it:

```
python Tools/Layout/draw_bus_layout.py Game/Assets/Layout/city_bus_layout.json Documentation/BusLayout
```

Axes (Unity, bus-local, metres): x right (kerb and doors), y up, z forward; origin on the road under the body centre. Conversion from the Sculta authoring frame (Z up, front -Y, doors -X): `unity = (-x, z, -y)`.

## 1. Audit of the current bus

| Fact | Value | Source |
|---|---|---|
| Outer size with mirrors | 12.206 x 3.030 x 3.104 m (L x W x H) | `Game/Assets/Art/WN/Bus/manifest.json` |
| Body width | 2.55 m | `ASSET_PIPELINE_RECIPES/bus/bus.sculta` |
| Floor | 11.72 x 2.40 m | same |
| Passenger seats in the model | 33, plus the driver's | same (`inst(_seat ...)`) |
| Seats in the design | City Bus 24 (F-111) | Master Design and Content Bible |
| Passenger model height | 1.752 m | `Game/Assets/Art/WN/Passenger/manifest.json` |
| **Aisle between seats** | **0.56 m** (inner seat faces at x = ±0.28) | `collision.sculta` |

The decisive finding: a player 0.60 m wide cannot walk down the current aisle at all. The 33-seat 2+2 interior is unusable for a crew that moves around, whatever its length.

`Reports/capacity_model.md` is about development-agent capacity and plays no part here. The "Master 5.3 matrix" that task C05 refers to does not exist in the bible.

## 2. Assumptions (not measured, because the thing does not exist yet)

| Assumption | Value |
|---|---|
| Crew collision capsule | 0.60 m wide, 1.80 m tall (seated driver 1.35 m) |
| Eye height | 1.62 m (driver 1.22 m) above the floor |
| Interaction zone | within 0.50 m of the station's stand point |
| Reach | control at most 0.80 m away horizontally, 0.70 to 1.60 m high |
| Passenger capsule | 0.44 m wide |
| Seat | 0.44 x 0.50 m, back to 1.10 m, row pitch 0.70 to 0.75 m |

There is no player controller yet (task A03), so these values define what it must satisfy.

## 3. Size options

Spatial rule used for all three: a standing crew bay takes 0.95 m of the width, so it may face a single seat or nothing, never a double seat or another bay.

| | A: keep 12 m | **B: 14.5 m single body** | C: 18 m articulated |
|---|---|---|---|
| Usable floor (L x 2.36 m) | 11.72 m, 27.7 m² | 14.22 m, 33.6 m² | about 17.4 m, about 41 m² minus the joint |
| Eight stations | yes | yes | yes |
| Passenger seats with the rule | 12 (greybox, measured) | **24 (built and tested)** | 27 (greybox, measured) |
| Meets 24-seat spec | **no** | yes | yes |
| Narrowest way past a station | same rule | 0.73 m | wider |
| Physics and networking | unchanged | unchanged: one rigid bus frame | two moving frames, joint collision, A03/A04 doubled |
| Camera | unchanged | longer corridor | joint breaks sight lines |
| Art cost | interior rebuild | new body and interior | body, bellows, two frames, extra animation |
| Vehicle progression | fits | long for a city bus; coaches must be re-sized after it | outgrows every later vehicle |
| Boarding | two doors | two doors | three doors |

Measured side by side with pictures: [BUS_SIZE_COMPARISON.md](BUS_SIZE_COMPARISON.md).

**Recommendation: B, a 14.5 x 2.55 x 3.10 m tri-axle city bus.** A cannot carry the 24 seats the design promises once the crew has room to work. C buys space the game does not need at the price of the hardest engineering in the project (a second moving frame for players, objects and networking). Widening the body was also considered and rejected: beyond 2.55 m it no longer fits the 3.5 m street lane with mirrors.

## 4. Dimensions of the recommended bus

| Item | Value (m) |
|---|---|
| Body length, width, height | 14.50, 2.55, 3.10 |
| Interior length, width | 14.22 (z -7.11 to 7.11), 2.36 (x ±1.18) |
| Floor, ceiling, headroom | 0.38, 2.69, 2.31 |
| Roof deck | 2.93; a person standing there reaches 4.73 above the road |
| Front door (kerb) | centre z 6.15, width 1.30, height 2.10 |
| Middle door with ramp (kerb) | centre z 1.30, width 1.30, height 2.10 |
| Passenger seats | 24: 9 singles along the front and middle, 5 rows of 2+1 at the rear (z -2.80 to -5.80) |
| Standing and wheelchair bay | driver side opposite the middle door, z -0.15 to 0.85, 2 standing passengers |
| Aisle in the 2+1 rows | 1.03 |
| Narrowest way past a working crew member | 0.73 (door operator beside the standing bay) |
| Roof hatch | 0.70 x 0.70 at x 0.50, z -0.70, straight above the ladder stand |
| Roof walkway | x -0.35 to 0.85, z -5.50 to -0.35, guard rail 1.00 |

## 5. Drawings

![Floor plan](BusLayout/floor_plan.png)

![Side elevation](BusLayout/side_elevation.png)

Editable sources: [floor_plan.svg](BusLayout/floor_plan.svg), [side_elevation.svg](BusLayout/side_elevation.svg).

## 6. Stations

| # | Station | Stand (x, y, z) | Control (x, y, z) | Reach (m) | Controls | Approach | Blocking |
|---|---|---|---|---|---|---|---|
| 1 | Driver | -0.68, 0.38, 5.91 | -0.68, 1.20, 6.39 | 0.48 | wheel, pedals, dashboard | through the gap right of the driver partition | no: the cockpit is a dead end |
| 2 | Navigator | -0.43, 0.38, 4.90 | -0.55, 1.28, 5.25 | 0.37 | map desk on the driver partition, call-out microphone | from the aisle, faces forward over the driver | walkers pass on the kerb side |
| 3 | Conductor | 0.42, 0.38, 3.95 | 0.80, 1.17, 3.95 | 0.38 | ticket counter and fare box on the right front wheel box | from the front door, two steps back | walkers pass on the driver side |
| 4 | Entertainer | -0.50, 0.38, 2.80 | -0.84, 1.38, 2.80 | 0.34 | radio, karaoke deck, PA microphone | from the aisle, faces the wall console | walkers pass on the kerb side |
| 5 | DoorOperator | 0.45, 0.38, 0.30 | 0.84, 1.38, 0.30 | 0.39 | door and ramp levers on a pedestal beside the middle door | from the aisle, behind the doorway | never stands in the doorway; walkers pass on the driver side |
| 6 | RoofOperator | 0.50, 0.38, -0.70 | 1.06, 1.40, -0.70 | 0.56 | ladder, roof hatch above, luggage straps on the roof | from the aisle, climbs straight up through the hatch | walkers pass on the driver side |
| 7 | Supervisor | -0.50, 0.38, -1.60 | -0.84, 1.16, -1.60 | 0.34 | dispatch desk: rule cards, stamps, rest-call button | from the aisle, faces the wall desk | walkers pass on the kerb side |
| 8 | Mechanic | 0.00, 0.38, -6.55 | 0.00, 1.40, -6.86 | 0.31 | engine hatch, fuse box, coolant valve on the rear wall | down the aisle to the rear end | end of the bus: nobody needs to pass |

Roof work spot: stand (0.20, 2.93, -3.00), luggage rack rail (-0.45, 3.68, -3.00).

Rules shared by all stations:

- **Clearance:** the 0.60 m capsule at the stand point touches nothing.
- **While moving:** every station can be operated with the bus in motion. The roof is the risky one by design: guard rails now, overhead hazards (bridges) as gameplay later.
- **Obstruction:** another player can stand in the way but cannot occupy a station's zone and own it at the same time; zones do not overlap.
- **Two players, one station:** the existing `StationCore` gives it to the first claim and answers the second with `Denied`. One player cannot hold two stations unless double-hatting is allowed.
- **Disconnect or swap:** the operator is set to none, the station falls back to Clunky Auto (0.6) and can be claimed again.
- **Feedback (design intent, not built):** a coloured plate and light per station matching the player colour, a prompt inside the zone, and the station's own HUD (task F03).

## 7. Occupancy

8 crew + 24 seated + 2 standing = 34 people in the greybox, none intersecting another. Standing passengers are kept out of the aisle on purpose: the 40-passenger physics budget (F-005) can only be filled if passengers do not block the crew, and that collision rule is still open (section 10).

![Greybox cutaway with eight crew and 26 passengers](../docs/img/layout/greybox_cutaway.png)

![Greybox from above](../docs/img/layout/greybox_top.png)

![Greybox from the front of the aisle](../docs/img/layout/greybox_inside.png)

## 8. Verification

Greybox scene: `Assets/Scenes/BusLayoutGreybox.unity` (menu "Terrible Transit > Create bus layout greybox scene"). Tests: `Game/Assets/Scripts/Game/Tests/PlayMode/BusLayoutPlayModeTests.cs`, PhysX queries in the scene's own physics world.

| Checked automatically | How |
|---|---|
| The checks can fail at all | a capsule in a seat reports a hit; a barrier across the bus stops the walker |
| Eight crew stand without intersecting anything | capsule overlap |
| Every control within reach, at a usable height, visible | distances and ray from the eye |
| Zones do not overlap | pairwise distance |
| Driver and navigator see the road | ray through the windscreen |
| Each station reachable from the front door while the other seven stand | grid search with the crew capsule, 5 cm cells |
| Every seat reachable from both doors past a full crew | grid search with the passenger capsule |
| Doorways free | capsule sweep across both openings |
| Roof: climb through the hatch, walk to the rack, reach it | vertical sweep and grid search on the roof |
| Ownership at 2, 3, 4, 6 and 8 players, conflicts, swaps, disconnect | existing station components |
| Still valid when the bus is moved and turned | repeat of overlap and sight checks |

**Needs a person, or code that does not exist yet:** whether it feels roomy or cramped; walking with a real controller while the bus lurches; climbing the ladder (there is no climbing); camera behaviour for a real player view; passengers walking to seats; two or more people pushing past each other.

## 9. Fit with the existing code

- Uses the existing `StationBase`, `StationRegistry` and eight station components; no new station system and no networking change.
- `StationBase` has no distance rule. The greybox adds one (`BusGreybox.TryInteract`); the host-side version belongs to tasks C05 and A15.
- `DriverCockpit.DefaultInteractRadius` is 2.0 m (provisional), which would reach into the navigator's place. Use 0.5 m with this layout.
- The demo's roof, mechanic and other stations are keyboard shortcuts and are unchanged.

## 10. Open risks and decisions

1. (closed) 14.5 m approved on 2026-12-10.
2. **Minibus (10 seats) cannot hold eight stations at this scale.** It is the first-stage vehicle, so the design must say which stations double up there, or the minibus grows.
3. Regional (32) and Highway (40) coaches must be re-planned with the same rule; they will not be shorter than this.
4. Passenger-versus-crew collision rule and where more than 2 standing passengers go.
5. Two people cannot pass side by side (needs 1.2 m). Possibly good chaos, possibly frustrating: playtest. Since BL-03 (2026-12-11): confirmed in the walking code for the rear 2+1 rows; between z -2.28 and 6.60 there is room. A walk started by a number key squeezes past when stuck, because eight players starting in one spot otherwise block each other for good.
6. Roof height 4.73 m with a player on top: routes need defined bridge clearances.
7. A 14.5 m tri-axle body swings more in curves; handling and street geometry were not re-tuned.
8. Rear wheel boxes and engine space are simplified in the greybox.
9. The art model (24 seats, new body, station furniture, LODs, colliders, pivots) is not built. The 12 m WN01 proof is kept unchanged.
