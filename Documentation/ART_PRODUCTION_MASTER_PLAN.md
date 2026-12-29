# Art production master plan

Written 2026-12-12. Style: [ART_STYLE_BIBLE.md](ART_STYLE_BIBLE.md) (Toybox Transit, approved). Gates:
[ASSET_ACCEPTANCE_CRITERIA.md](ASSET_ACCEPTANCE_CRITERIA.md). Status of every family:
[ART_PRODUCTION_TRACKER.md](ART_PRODUCTION_TRACKER.md). How the pipeline works and what it proved:
[ASSET_PIPELINE_VALIDATION.md](ASSET_PIPELINE_VALIDATION.md).

## 1. The gate before bulk production

Four benchmark assets set the standard. **No other family is produced in bulk until the owner approves them in
writing, with the commit they approve.**

| Benchmark | Asset | What the owner is asked to judge |
|---|---|---|
| Bus with interior | `CityBus14` | proportions, interior detail, readability of the eight stations, material quality |
| Passenger | `gertrude` | silhouette, face and expressions, clothing detail, rounded-toy feel next to the bus |
| Modular building | `BM_ShopHouse` | shopfront detail, roof line, how three in a row read, palette next to the company colours |
| Bus stop | `BM_BusStop` | shelter, sign, bench, readability from the road and at 80 m |

Look at them together in `Assets/Art/WN/Scenes/TT_Benchmarks.unity` and in `docs/img/benchmarks/`.

## 2. Order of production

1. Four benchmarks (this round).
2. Owner visual review. Changes go back into the recipes, not into hand-edited files.
3. Production bus.
4. Crew and passenger characters.
5. Modular city.
6. Props and interactive objects.
7. Lighting and effects.
8. UI redesign.
9. Full scene integration.
10. Performance and visual QA.

Gameplay work continues throughout. Demo scenes keep their current art until a family is approved.

## 3. Workstreams

| Stream | Content | Today | Still to make |
|---|---|---|---|
| A Bus and interior | body, cockpit, 8 stations, seats, doors, roof access, controls, windows, lights, mirrors, wheels, interior materials | 14.5 m bus with 8 stations and 24 seats in the demo | moving hatch and ramp, station moving parts driven by gameplay, interior lighting |
| B Characters | 8 crew, 8 passenger types, faces, hair, clothing, colours, humanoid rigs, clips | 8 passengers with 15 clips in the demo; benchmark upgrade for one | the other 7 passengers to benchmark level; all 8 crew (none modelled); delighted and scared faces for all |
| C City | modular buildings, shops, homes, roadside, stops, pavement, road, furniture, lights, signs, districts | 15-module street in the previous style; 1 benchmark bay and 1 stop | bay family (at least 4 shop fronts, 4 homes, corner), district variants, road and pavement kit, signs, traffic lights |
| D Props | cases, bags, tools, cleaning kit, belongings, station equipment, controls | bags and station equipment as simple shapes | all, each readable as holdable (yellow) where the player can take it |
| E Environment and effects | trees, decorations, traffic, weather, dust, impacts, passenger reactions, icons | need bubbles and placeholder effects | all |

## 4. Rules for every asset

- Made by a script in `ASSET_PIPELINE_RECIPES/`; rebuilding it gives the same geometry.
- No external models, textures, fonts or motion capture; no AI-generated images or models. One exception, approved by the owner:
  tiling surface textures made in Krea (`Decisions/DR-0031-krea-textures.md`).
- Manifest with SHA-256 and a licence row in the tracker.
- Passes `python Tools/AssetPipeline/validate_assets.py` and the Unity checks, then a picture from a gameplay camera,
  then the owner. A pass of the automated checks means "tested", never "approved".

## 5. Effort

Agent working days, **assumed, not measured**, without owner review time: bus 3 to 5, characters 11 to 17, city 6 to
10, props 3 to 5, effects and UI 4 to 6, integration and QA 3. The benchmark round is the cheap point at which to
change the look.
