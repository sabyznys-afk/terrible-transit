# City bus size: 12 m, 14.5 m or 18 m articulated

Date: 2026-12-10. Input for the owner's decision on [DR-0004](Decisions/DR-0004-city-bus-14m5-eight-station-layout.md). **Nothing here is decided.**

## 1. How they were compared
All three are Unity greybox layouts built by the same component and measured by the same test (`BusComparisonPlayModeTests`): same station bays, same seat size and 0.75 m row pitch, same capsules (crew 0.60 x 1.80 m, passenger 0.44 m), same camera. The 12 m and 18 m layouts are generated from the 14.5 m one by `Tools/Layout/make_variants.py`. Raw output: [Reports/bus_comparison.md](../Reports/bus_comparison.md).

**Limit of the method:** the variants are generated mechanically. A designer could probably squeeze a few more seats out of the 12 m and 18 m versions; their seat counts are lower bounds, not optima.

## 2. Pictures (top view, one scale)
12 m:

![12 m](../docs/img/layout/compare_12m.png)

14.5 m:

![14.5 m](../docs/img/layout/compare_14m5.png)

18 m (straight; the joint is only a zone without seats):

![18 m](../docs/img/layout/compare_18m.png)

Blue seats, orange crew furniture, ellipsoids crew capsules seen from above.

## 3. Measured
| Criterion | 12 m | 14.5 m | 18 m |
|---|---|---|---|
| Passenger seats | **12** | **24** | **27** |
| Meets the 24-seat specification | no | yes | yes |
| Eight stations, no crew overlap | yes | yes | yes |
| All stations reachable past the other seven | 8/8 | 8/8 | 8/8 |
| Widest body that still reaches every station | 0.64 m | 0.64 m | 0.64 m |
| Seat routes from both doors | 24/24 | 48/48 | 54/54 |
| Crew visible from a station (average of 7) | 3.8 | 3.5 | 3.5 |
| Driver and navigator see the road | yes | yes | yes |
| Current demo chase camera frames the whole bus | yes | yes | **no** |
| Swept width in the tightest authored curve (radius 183 m) | 2.65 m | 2.72 m | 2.74 m |

The 0.64 m result matters: crew bodies have only **4 cm** of spare width in every size. A larger player model or controller radius would break all three layouts. Fix the controller radius at 0.30 m, or widen the bays.

## 4. Calculated or judged (not measured)
| Criterion | 12 m | 14.5 m | 18 m |
|---|---|---|---|
| Swept width in a 12 m radius turn (calculated; lane is 3.5 m) | about 4.1 m | about 5.4 m | about 5.9 m |
| Physics | one rigid frame | one rigid frame, longer lever arm in lurches | **two frames and a joint** |
| Networking | as designed | as designed | second moving frame to replicate; players crossing it |
| Art cost | interior rebuild | new body and interior | body, bellows, joint animation, two frames |
| Later vehicles | coaches fit easily | Regional 32 and Highway 40 must be planned at least this long | outgrows the coach tier |
| Minibus (10 seats) | eight stations do not fit at this scale in any option | same | same |

The authored routes are very gentle, so road clearance does not separate the options today. It will if city junctions with tight turns are added: at 12 m radius none of the three stays inside one lane, and the longer ones need much more.

**Not tested for any option:** walking with a real controller (none exists), a moving and lurching bus with people in it, first- or third-person player camera, networked play, handling.

## 5. Recommendation
**14.5 m.** It is the shortest option that keeps both promises, 24 seats and eight physical stations. The 18 m bus buys only 3 more seats in this layout and costs a second physics and network frame. The 12 m bus holds half the specified passengers.

If 14.5 m is rejected, the honest choices are: fewer seats (12 m), or crew stations that are not physical places. Both reduce what the design promises, so they need your explicit decision.

## 6. Assumptions behind the recommendation
- Crew need 0.60 m width and walk between stations during a shift.
- 24 seats is a firm requirement (F-111).
- Players cannot pass each other side by side, and that is acceptable.
- A tri-axle 14.5 m body is acceptable for the game's streets.

Approval is a written yes or no. Until then no 14.5 m production model is started.
