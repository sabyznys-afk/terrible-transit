# Megacity urban masterplan (version A-1)

A European river city that grew north from a railway and a freight harbour. The bus route (RouteA_DowntownLoop, 1.8 km, south
to north) is its history in order: depot, old town, river crossing, high street and exchange district, inner neighbourhoods,
garden suburbs. The code form of this plan is `Game/Assets/Scripts/CityGen/Masterplan.cs`; the seed never changes it.

Plan maps (north up): `docs/img/city/plan_seed_<seed>.png`. Coordinates are metres; the route starts at (0, 0) heading north.

## Boundaries and geography

- Built area: x -700 to 1000, z -350 to 2100 (1.7 x 2.45 km), flat.
- Beyond it, wooded hills rise over about 400 m on every side: the natural edge.
- River: meanders west to east around z = 612, 52 m of water, quay walls, an embankment road on both banks.
- Railway: east-west viaduct at z = 147, deck 11.5 m; the route and the avenues pass under it.

## Districts, south to north

| District | Type | Role | Heights |
|---|---|---|---|
| Depot Quarter, Freight Yards | Industrial | bus depot, sheds, silos, crane, works chimney; beside the railway | 1-3 floors |
| Old Town | Historic | irregular streets, cathedral, town hall, market clock tower, central station | 3-5 |
| Saltmarket Terraces, Station East | Residential | neighbourhoods either side of the old town | 4-7 |
| East Sidings | Industrial | rail-served works on the east ring | 1-3 |
| River banks (105 m each side) | Waterfront | town houses and apartments facing the water, River Opera | 4-6 |
| High Street | Commercial | shop streets west of the route, Grand Arcade | 4-7 |
| Exchange District | Business | avenues, office blocks, the tower cluster | 6-11, towers 18-34 and three landmarks to 170 m |
| Northern Quarter, Eastgate, Lindfield | Residential | perimeter blocks with courtyards, apartment blocks, parks, St Anne's | 4-7, slabs 8-13 |
| Meadow Hills | Suburban | detached and semi-detached houses with gardens, Meadow Chapel | 2-3 |
| West Fringe | Outskirts | loose slabs, houses and sheds fading to the hills | 2-13 |

## Road hierarchy

| Level | Width | Which |
|---|---|---|
| Route | 7.6 m plus 4.5 m pavements | the bus line |
| Arterial | 9-14 m | West Ring, East Ring, Exchange Avenue, Northern Boulevard, Meadow Road, two embankments, two railway roads, district edges |
| Secondary | 11-12 m | streets of the business and industrial districts |
| Local | 7-9 m | everything else; historic streets bend up to 16 degrees, suburban ones 9 |

Every local street starts on the road that bounds its block and ends on another; streets that stop short of the route are
run into it, so the route has real junctions. The validator requires the network to be a single connected piece.

Bridges: the route, the West and East rings and the two old-town streets cross the river.

## Skyline composition

One cluster, not a ring. The Exchange District east of the route holds every office tower and the three landmarks: the Needle
(170 m), Crown House (132 m) and the Twin Gates (112 m). South of the river the skyline is the cathedral and clock tower;
north of the boulevard it is roofs and two church spires; the far south has the silos and the chimney. So each direction
looks different, and the player can tell where they are.

## Public space

Squares around every landmark; a share of blocks left as parks (old town 5 %, residential 10 %, waterfront 12 %, fringe 18 %);
courtyards inside perimeter blocks; a quay walk on both banks.

## Transit logic

The central station sits between the railway and the old town. The depot is beside the railway at the start of the line.
Freight has its own district with wide streets. Stops keep 12 m of clear pavement on the right-hand side.

## Limits of this version

- One route only; RouteB_HillRoad is not in the plan.
- The city is flat inside its boundary; hills are only outside it.
- The station, depot and harbour have no working function.
