# Megacity urban diversity masterplan (Expansion 3.0, masterplan A-2)

Candidate, not approved by the owner. Coordinates are metres, x east, z north. The route runs south to north from (0,0)
to (344,1706); the river crosses at z about 612, the railway viaduct at z = 147. Source of truth:
`Game/Assets/Scripts/CityGen/Masterplan.cs`; the areas below are read from `city_manifest.json` (seed 10001).

## South: the industrial city (z -342 to 112)
| Zone | Use | Hectares | Connection |
|---|---|---|---|
| Hutní kombinát | heavy industry: blast furnaces, chimneys, pipe racks, gasholder | 9.8 | west of the old sidings, under the viaduct |
| Dílny Západ / Východ | workshops, sheds, material yards | 6.0 / 7.0 | either side of the route start |
| Logistický park | distribution centres, loading docks, truck yards | 13.5 | Depot Road, Exchange Avenue |
| Nákladové nádraží / Překladiště | ground sidings, wagons, gantry cranes, containers | 2.8 / 4.1 | along the railway |
| Energetika / Teplárna | tank farm, substation; cooling towers, boiler house | 5.0 / 7.3 | south-east, downwind of the old town |

## Parks
| Zone | Character | Hectares |
|---|---|---|
| Lipové sady | formal central park, on the route's east side from z 1064 to 1438 | 9.1 |
| Vrbové nábřeží, Vrbové louky | natural riverside, west of the old town on the north bank | 4.5 + 4.7 |
| Botanická zahrada | gardens round the Palm House | 5.1 |
| Sportovní park | stadium, track, pitches, courts | 11.6 |
| Solné sady, Severní park, Park Na Výsluní | neighbourhood parks west and east | 1.3 to 2.2 |

A street 8 m wide surrounds every zone and reaches the route or the district grid; no district street crosses one.
The route passes the zones at 10 m or more.

## Monument squares
Tržní náměstí, Muzejní náměstí, Knihovní náměstí, Náměstí Republiky, Univerzitní náměstí, Výstaviště. See
[MEGACITY_LANDMARK_CATALOG.md](MEGACITY_LANDMARK_CATALOG.md).

## Forest and edge
City, then fringe trees and groves, woodland, hills and the mountain horizon, reaching about 960 m beyond the city
rectangle. See [MEGACITY_GREENSPACE_AND_FORESTS.md](MEGACITY_GREENSPACE_AND_FORESTS.md).

## Data and seeds
- `LandUseZone`, `LandmarkInfo`, `SiteItem` (`CityGen/LandUse.cs`); `LandmarkSlot.Major/StopName/Yaw`.
- City seed: zones, streets, parcels, landmarks, forest shape. Detail seed: planting, finishes, facades, businesses.
- The manifest records zones, landmarks with their bus stop, generator 2.0.0, masterplan A-2 and the plan hash.
