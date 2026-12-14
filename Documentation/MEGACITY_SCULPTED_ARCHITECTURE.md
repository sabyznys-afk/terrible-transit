# Sculpted architecture

Candidate. Code: `CityGen/Arch*.cs`, helpers in `MeshKit.cs` (`Frame`, `ArchRing`, `Archway`, `Bracket`, `Railing`,
`DoubleSided`, `Ridge`).

Near buildings carry projecting window surrounds, sills and lintels, door portals with canopies, shopfront piers,
cornices, quoins or pilasters, balconies with brackets and railings, oriels, gables, dormers, chimneys, gutters,
downpipes, roof plant and ribs on works buildings. Flanks and rears have windows and trim.

## Triangle budgets (measured in .NET, seed 10001, 4 315 ordinary buildings, without the prefab catalogue)
| | before | after | limit |
|---|---|---|---|
| near, average | 932 | 1 486 | 1 600 |
| near, maximum | 1 600 | 2 600 | 2 600 |
| far, average | 113 | 113 | 124 |

Monuments: 12 000 / 1 500. Other landmarks: 3 000 / 500. `ArchTests` enforces them.

## Known limits
Recesses are relief, not openings cut into the wall: the glass stands a few centimetres proud and the surround
further. The largest buildings reach the cap, so their flanks get plain sills and lintels. Modern housing and office
fronts stay flatter than the historic ones.
