# Megacity architectural guidelines

The authored town modules set the standard: a building must show what it is from its outline, roof, base, window rhythm and
colour, without texture images. Generated buildings (`Game/Assets/Scripts/CityGen/Arch*.cs`) follow the same Toybox language:
flat palette colours, chunky trim, real geometry, no fog or post-processing to hide anything. Numbers below are the rules in
`DistrictRules.cs`.

## Rules for every building

- Four parts: a base that differs from the body (stone plinth, shopfront, arcade), a body with a window rhythm, a finished
  top (cornice, gable, mansard, attic), and roof furniture (chimneys, dormers, lift houses).
- The front faces the street. Nothing sticks out more than 0.9 m beyond the footprint.
- Neighbours must differ: no more than 12 % of near neighbours may look alike (validator).
- Triangle budget per building: ordinary 900 near and 120 far; office towers and landmarks 3000 and 500 (tested).
- Far detail keeps the outline, roof, colours and a few broad windows or bands.

## By district

| District | Families (share) | Floors, height per floor | Parcel width x depth, gap | Roofs | Walls |
|---|---|---|---|---|---|
| Historic | historic house 55, townhouse 30, Art Nouveau 15 | 3-5, 3.2 m | 7-13 x 9-13, under 0.4 m | clay, slate, dark timber; gable, hip, mansard | warm paints and brick |
| Commercial | commercial 50, perimeter 30, Art Nouveau 20 | 4-7, 3.4 m | 11-22 x 11-15, under 0.3 m | slate, charcoal, copper; mansard, flat, hip | stone, cream, pastels |
| Business | office block 70, commercial 30; towers on 42 % of large blocks | 6-11 (towers 18-34), 3.5-3.6 m | 16-30 x 13-18, 1-6 m | flat, with crowns on towers | stone, cream, butter, glass blues |
| Residential | perimeter 55, modern 30, townhouse 15 | 4-7, 3.0 m | 12-24 x 10-13, under 1 m | slate, clay, charcoal; mansard, hip, flat | soft paints and brick |
| Suburban | detached 62, semi 34, modern 4 | 2 (3), 2.9 m | 8-13 x 7.5-10, 3.5-8 m | gable and hip in six colours | soft paints and brick |
| Industrial | warehouse 50, factory 30, freight shed 20 | 1-3, 4.4-6 m | 20-40 x 16-28, 6-14 m | sawtooth, shed, flat, vault | brick, concrete, ochre |
| Waterfront | townhouse 45, Art Nouveau 30, modern 25 | 4-6, 3.2 m | 9-17 x 10-13, under 0.5 m | as historic | warm paints |
| Outskirts | detached 46, post-war slab 34, warehouse 20 | 2-6 (slabs 8-13), 3.0 m | 10-30 x 9-14, 8-20 m | hip, flat, gable | cream, concrete, pastels |

## Families and what identifies them

| Family | Identity |
|---|---|
| Historic house | gable to the street (stepped or half-timbered), jettied floors, shutters, arched door, chimneys |
| Townhouse | narrow fronts of differing colour and height, bell, step or neck gables, shopfronts, hooded windows |
| Art Nouveau | centre bow or corner turret, sweeping gable with round window, arched windows, painted frieze |
| Perimeter block | stone base with arches, corner pavilions or oriels, mansard or attic storey, dormers, balconies |
| Post-war slab | access galleries, loggia stacks or chequered panels, stair shafts, painted end walls |
| Modern residential | oriel bays, staggered balconies, terraced wing |
| Commercial / department store | shopfronts and awnings, tall piers or ribbon windows, pediment, corner turret; atrium lantern |
| Office block / tower | stone frame or curtain wall with shades; setbacks, round, chamfered, ziggurat and turreted towers |
| Warehouse, factory, freight shed | roof profile first; pilasters, loading doors, hoist, chimney, dock canopy |
| Detached and semi-detached | porch, bay window, dormer, wing, party-wall chimney |
| Landmarks | cathedral, parish church, town hall, clock tower, station with train hall, opera house, silo, crane, chimney, three towers |

## Ground floors, entrances, ornament

Commercial and old streets get shops; residential ones plinths and doors; industry docks and roller doors. Ornament belongs to
the old town, the waterfront and the high street; post-war and industrial buildings rely on rhythm and roof shape.

## Known weak points

Backs and sides of ordinary buildings are plain window grids. At far detail, industrial and house windows are bands.
Art Nouveau relief is shallow because of the 0.9 m limit. Post-war slabs and plain office blocks still read as boxes.
