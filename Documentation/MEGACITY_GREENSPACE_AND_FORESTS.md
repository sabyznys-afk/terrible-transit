# Green space and forests

Candidate. Code: `CityGen/Parks.cs` + `Park*.cs`, `CityGen/Forest*.cs`, `Game/CityGround.cs`.

## Parks (about 1 450 items, about 1 730 trees)
- Lipové sady: two lime-lined axes, loop paths, striped lawns, parterre with fountain, two-lobed lake with footbridge,
  jetty and boats, bandstand, café with toilets, sculptures, playground, named gates, map boards, fence.
- Vrbové nábřeží and louky: river walk, ponds with reeds and willows, wildflower meadows, timber lookouts, picnics.
- Botanická zahrada: rose garden, water garden, herb parterre, alpine rockery, hedge maze, pergolas, fountain axis.
- Sportovní park: track and pitches, six tennis courts, multi-courts, basketball, beach volleyball, clubhouse, stands.
- Neighbourhood parks: loop, playground, open lawn, and one feature each (orchard, pond, pergola).
- Seven tree silhouettes (lime, oak, poplar, conifer, willow, birch, blossom), in clusters and avenues.

## Forest (757 patches of 128 m)
- Dense spruce north, spruce and oak west, fields with hedgerows and groves east, pine and birch south.
- Species with their own silhouettes, clearings, forest roads, footpaths, rocks, logs, hunting stands, bales, shrines.
- One height and cover model for terrain colour and planting; arterials continue as country roads; the railway ends
  in tunnel portals in hills.

## Performance design
Three levels per tile (near under 120 m, mid under 360 m, far). Tiles holding only forest are drawn four by four as
one mesh while all of them are far.

## Known limits
Forest geometry stops about 960 m out (the horizon mesh carries the colour beyond); crowns change shape visibly at
360 m; field edges follow the terrain triangles and zigzag; country roads run over hills without cuttings; park trees
are a different mesh set from the street trees; the neighbourhood parks share one plan.
