# Megacity signage and urban detail

Candidate, pending owner visual approval. Both planners only read the finished `CityPlan`, so the plan hash is unchanged. Placement is deterministic (signs from the city seed; street detail from the detail seed, or the city seed when it is zero). Geometry only: no colliders.

## Signs (`Signage*.cs`, `StrokeFont.cs`)

Lettering is a capitals-only stroke font with Czech accents and arrows, drawn as mesh. Brands, businesses and campaigns are invented.

| Kind | Where |
|---|---|
| Speed limit (30, 40, 50) | main roads and some street entries |
| Priority, stop, give way | junctions by road rank |
| No entry, one way | some historic and commercial local streets |
| Parking | beside some parked cars |
| Pedestrian crossing | before some main-road junctions |
| Direction panels | before junctions of two main roads; landmark names and `CENTRUM` |
| Warnings | parks (children), river bridges (bend), rail underpass (height) |
| Roadworks barrier | up to six side streets |
| Street names | junction corners |
| Shop, office and works fascias | fronts of generated buildings |
| Route board | each stop: line 11, stop names, current stop marked |
| Advertising panel | near stops and every 190 m along the route |
| Stop flag, timetable | planned, then removed by `CityWorld`: the authored `BM_BusStop` already has them |

Rules in code:

- Sign furniture keeps 0.12 m off every carriageway and out of buildings; on the route, posts also stay out of the walking strip (5.3 to 7.7 m from the centre line). Stop furniture ignores trees and lamps but not roads or walls.
- Fascias are fitted by rasterising the building's real front, so a board sits on bare wall, not over glass or behind an awning; long names shrink or shorten.
- Budget: at most 12,000 sign triangles per 128 m tile at full detail; lowest priority is dropped first.
- Lower detail keeps posts and plates without lettering; street names, timetables and small fascias are not drawn.
- `SignType.MaxViewM` is catalogue data; the runtime uses the tile levels instead.

## Street detail (`StreetDetail*.cs`)

| Group | Items |
|---|---|
| Flat | lane paint, crossings, stop and give-way bars, arrows, bus stop bays with `BUS`, manholes, drains, patches, tactile paving |
| Furniture | bollards, bins, recycling, bike racks, cabinets, guard rails, parking meters, clocks, traffic and pedestrian lights (static, no signal logic) |
| Squares, parks, frontages | fountains, sculptures, flower beds, info boards, café terraces, potted plants, benches |
| Yards | loading docks, fences, containers, pallets, barrels, pipe racks |
| Waterfront | mooring posts, water stairs, river lights |

Rules: nothing standing on carriageways, walking lines, the rail band or the shelter side within 12 m of a stop; no overlap with buildings, props, sign footprints or other standing detail; cabinets at least 45 m apart and bins 22 m. Tests limit a tile to 25,000 triangles at full detail and 2,500 at lower detail.

## Not done or weak

- Authored prefab lettering is hard to read at stop distance (unchanged).
- Street names are not in the HUD localization.
- Industrial yards look sparse.
- A traffic or pedestrian signal pole can still hide part of a street-name blade from some angles (seen on the riverfront blade in rain).
