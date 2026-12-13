# Megacity seed system

## Determinism

`CityRandom` (SplitMix64) is created from three numbers: city seed, stream and owner id. There is no shared or global random
state. Streams: District, Road, Parcel, Variation, Landmark, Vegetation, Detail. An owner id comes from a name or from a
position rounded to half a metre.

- A building's look (family, floors, colours, roof, mesh details) depends only on the detail seed (defaulting to the city seed when `detailSeed` is omitted or `0`) and where it stands.
- Optional **detail seed separation (`detailSeed`):** setting a non-zero `DetailSeed` in `CityGenerationConfig` / `city_manifest.json` / *City generator* window re-rolls building variation (`CityStream.Variation`), vegetation (`CityStream.Vegetation`), and props (`CityStream.Detail`) without regenerating or moving any roads, blocks, landmarks, or building footprints (`Masterplan` + `Seed` layout remain unchanged).
- Which parcels exist depends on the block it is in. Changing one block's outline changes that block, not the city.
- Adding or removing a landmark does not restyle other buildings (tested).

Same seed, generator version, masterplan version, config and asset catalogue give the same plan. The plan hash covers every
road point, building and prop to 0.1 m. It was checked under .NET; agreement between .NET and the Unity player is reported in
`MEGACITY_GENERATION_VALIDATION.md`. Floating-point results on a different CPU or runtime have not been tested.

## Manifest

`Game/Assets/Art/WN/City/Resources/city_manifest.json`: seed, generatorVersion, masterplanVersion, assetCatalogHash,
planHash, density, heightScale, tree and car limits, and counts. District parameters are code (`DistrictRules.cs`,
`Masterplan.cs`) and are covered by the version numbers.

## Using it

- Editor: **Terrible Transit / City generator** — enter a seed, generate, new random seed, compare two seeds side by side,
  *Use in the game* (writes the manifest), save and load manifest files. Loading warns when the plan hash differs.
- Player: `TerribleTransit.exe -citySeed 38177`.
- Headless plan maps: `dotnet test Tests/CityGen.DotNet/CityGen.Tests.csproj --filter Name=Write_plan_maps`.

Network play: host and clients each generate the city from the committed manifest. The city is scenery without colliders, so a
mismatch would not desync the simulation; `-citySeed` is a development switch and is not shared over the network.
