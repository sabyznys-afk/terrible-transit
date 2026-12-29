# Graphics overhaul report

Draft, written 2026-12-29.

**Most of the graphics work has not been looked at in the game.** No item is Manually verified and no art is owner-approved.
Changes come from the project's own Blender recipes, scripts and shaders. One AI-generated image is in the game: the Krea fabric
pattern on the passenger seats of the city bus. A second city bus variant, `TT_CityBus14R2`, is built and not wired into the game
(see [KREA_ASSET_PRODUCTION_REPORT.md](KREA_ASSET_PRODUCTION_REPORT.md)).

Stages: Implemented = committed. Automatically tested = a committed test passed in a recorded run (for models this checks
structure, not looks). Seen working in the game = a committed picture rendered by the running game shows it. Manually verified =
a person confirmed it. Not yet verified = no evidence. Test run figures are in
[PLAYTEST_REGRESSION_REPORT.md](PLAYTEST_REGRESSION_REPORT.md).

## Bus and characters

| Item | Stages reached | What changed | Not verified |
|---|---|---|---|
| City bus exterior (`8bcae53`, `bf943fa`, P-19) | Implemented; Automatically tested (prefab and layout); Seen working in the game ([garage preview](../../Game/Assets/Scripts/UI/Tests/PlayMode/Baselines~/en/Garage.png)) | Lamps, bumpers, mirrors, window seals, glazed doors, arches, wheels, panel lines | On the road, up close; owner approval |
| City bus roof | Implemented; Automatically tested (prefab). Roof outline is visible in the garage preview; detail cannot be judged from it | Cowls, hatches, air conditioning and battery packs, antenna, safety barrier, deck | The detail itself |
| City bus interior (same commits) | Implemented; Automatically tested (layout); Not yet verified visually | Instrument cluster, switches, wheel, seats, grips, stop buttons and displays, light lines, safety items | Everything visual |
| Passenger and crew heads, faces, hands, shoes (`2fad0ce`, P-20) | Implemented; Automatically tested (rig, budgets, prefabs); Not yet verified visually | Shaped heads with jaw and chin, smaller eyes, nose and ears, per-character faces, hands with fingers | How they look. Older pictures in `docs/img` show the previous models |
| Driver's hands stay on the wheel (`c654c6e`) | Implemented; Automatically tested | A figure holding something is animated every frame | In play |

Model triangle counts for the city bus, LOD0/1/2, from the model build and **not measured in Unity**: before 55,737 / 28,729 /
10,759, after 55,977 / 27,561 / 9,835. The other four bus bodies are unchanged.

## City, sky and roads

| Item | Stages reached | What changed | Not verified |
|---|---|---|---|
| Walls without "broken brick" (`89c4cc8`, P-16) | Implemented; Not yet verified | Fallen plaster patches removed; three render finishes and a slight shade per building; flatter wall wobble | Appearance |
| Distant hills (`07d5657`, P-17) | Implemented; .NET test committed (`LandscapeLookTests`); Not yet verified in the game | One welded, smoothed mesh with blended colours and more haze; about 10k to 40k triangles (figure from the .NET test) | Appearance. The commit says the shader was compiled outside Unity only |
| Clouds (`80bad93`, P-17) | Implemented; Not yet verified | Mesh cloud layer turned off; painted clouds more ragged | Appearance |
| Road noise, asphalt, paint, kerbs (`aa55b2b`, P-17) | Implemented; .NET test committed (`StreetEdgeTests`), no pass result recorded here; Not yet verified | Integer hash replaces one that lost precision far from the origin; new asphalt, worn paint, gutter, kerbstone, continuous side streets | Appearance. The precision figures in the commit come from an emulation |
| Sign lettering (`ebfe22f`, P-15) | Implemented; Not yet verified in the game | Far level of detail no longer drops letter points; 43 buildings rebuilt, LOD1 total 15,319 to 16,215 triangles (measured), within budget | Appearance at distance |
| Late pop-in (`b6ecfa3`, P-18) | Implemented; .NET test committed (`PropProxyTests`); Not yet verified in the game | Cheap far shapes for furniture and parked cars at 120-360 m; 962 props and 21k triangles (measured); about one extra draw call per visible mid tile (**estimate**) | Whether pop-in is gone; frame cost |

## Life, view and interface

| Item | Stages reached | What changed | Not verified |
|---|---|---|---|
| Driver mirrors and look back (`d59efb2`, [DR-0026](../Decisions/DR-0026-mirrors-and-sway.md)) | Implemented; Automatically tested | Two rear-view pictures while at the wheel; hold Left Ctrl to look back | Readability, frame time, fit on other buses |
| Passenger sway (same commit) | Implemented; Automatically tested | Lean with braking and bends; fewer falls | How natural it looks |
| People and oncoming cars ([DR-0027](../Decisions/DR-0027-street-life.md)) | Implemented; Automatically tested | Walkers on pavements, cars in the other lane, reusing existing models | Appearance and frame time; no collisions, side streets empty |
| Menu and HUD redesign ([report](../UI_RENAISSANCE_REPORT.md)) | Implemented; Automatically tested; Seen working in the game ([pictures](../../docs/img/ui-renaissance/)) | New design system, fonts and screens | Owner approval; screens changed since the pictures |
| Controls page with the new keys | Implemented; Automatically tested; Seen working in the game ([picture](../../Game/Assets/Scripts/UI/Tests/PlayMode/Baselines~/en/SettingsControls.png), Q and J rows) | Gear selector on Q, PA on J | Rows further down the list are not in the picture |

## Still open

- A look at every item above in the running game, with pictures from a gameplay camera, and owner approval.
- Frame time with all of it on: see [PERFORMANCE_REPORT.md](PERFORMANCE_REPORT.md).
- The playtest audit still marks P-15 to P-20 `open` and the plan marks them `in progress`, although the commits above exist.
- The Toybox art direction itself is [DR-0005](../Decisions/DR-0005-g01-toybox-transit-art-direction.md); approval of the current
  look has not been recorded.
