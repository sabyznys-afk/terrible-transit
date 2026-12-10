# To-do list

Updated 2026-12-09. Source of truth for task status: `AI/Registry/state.json` (19 done, 13 in progress, out of 133 planned).

## Next, in order

- [ ] **B01 jitter:** host physics passes (p95 0.36 ms of 4 ms at 60 bodies). Jitter, judged 5 s after cruising starts ([DR-0002](Documentation/Decisions/DR-0002-b01-jitter-settling.md)), is 2.64 cm against 2 cm: one crate slipping off the top of the pile. Tune loose-body physics.
- [ ] **Ragdoll:** two PlayMode tests fail (joint overshoots by 42 degrees on a hard hit, limit 15; a foot sinks 19 cm into a moving floor, limit 15). Candidates: TGS solver or a smaller physics step, both project-wide.
- [x] **First playable scene:** `Assets/Scenes/Demo.unity`, driver only.
- [x] **Stops and passengers in the demo:** boarding, alighting, fares, moods. Numbers are provisional.
- [ ] **Try the demo by hand:** keyboard and gamepad controls are not covered by automated tests.
- [x] **Doors and conductor as playable stations, end-of-route summary.** Passenger seat counter bug fixed.
- [x] **Mechanic and entertainer in the demo:** engine heat, fuel, tyres, fuse; radio and karaoke change moods.
- [x] **All eight stations are playable in the demo** (first rough version).
- [ ] **Your decision: 14.5 m city bus** with eight crew stations ([comparison](Documentation/BUS_SIZE_COMPARISON.md), [layout](Documentation/BUS_INTERIOR_AND_8_PLAYER_LAYOUT.md), [DR-0004](Documentation/Decisions/DR-0004-city-bus-14m5-eight-station-layout.md)). Greybox built and tested; follow-ups BL-01 to BL-06 are in the execution board.
- [ ] **Your approval: visual design specification** ([style](Documentation/ART_STYLE_BIBLE.md), [passengers](Documentation/PASSENGER_PRODUCTION_PLAN.md), [tracker](Documentation/ART_PRODUCTION_TRACKER.md)). Production art waits for it.
- [ ] **Demo next:** sound; navigator detour choice (needs a route with a branch); rest calls for the supervisor.
- [ ] **Star rating and pay (E02):** blocked until E01 is closed and you choose the Stars rule (OD-01; three candidates in `Tools/Simulation/economy_sim.py`).
- [ ] **B01 benchmark is not reliable:** its pass at 40 bodies depends on PhysX state; in its own physics scene it reads 4.48 cm (limit 2). Left as is for now by your decision: [DR-0003](Documentation/Decisions/DR-0003-b01-benchmark-physics-scene.md).

The ragdoll work is on the branch `wip/c02-ragdoll`, not on `main`. B01 evidence: [Reports/b01_profiler_evidence.md](Reports/b01_profiler_evidence.md).

## Art pipeline (WN01)

- [x] Tools pinned and installed, Goal Planner set up, three asset proofs imported into Unity ([matrix](ASSET_PIPELINE_TOOL_COMPATIBILITY_MATRIX.md), [recipes](ASSET_PIPELINE_RECIPES/README.md)).
- [x] Bus, passenger and street are in the demo (your go-ahead, 2026-12-10). The art style bible (G01) is still open.
- [ ] Demo art: sitting and walking passengers, more passenger models, measure frame time on a weak PC.
- [ ] Textures for street and bus; fix rock colour and the Potemkin corner facing; passenger Humanoid retargeting.
- [ ] Legal check of output rights from the GPL modelling tool (Sculta) before release.

## In progress

- [ ] A02 lobby: real screens, Unity Transport then Steam, late join, host migration
- [ ] C10 driver: audio, feel tuning after playtest, new Input System
- [ ] C11-C17 other stations: connect to the bus, passengers, HUD and audio
- [ ] F02 menus: build the real Unity UI on top of the menu logic
- [ ] H03 music: audio files and AudioMixer
- [ ] T002 project setup: package versions and CI

## Not started (selection)

- [ ] A03 player movement inside the moving bus
- [ ] A04 bus replication and driver prediction
- [ ] E02 currencies, Chaos Bonus, star rating
- [ ] F03 HUD per station, ping wheel, Needs Board
- [ ] G01 art style bible and test frame

## Needs the owner

- [ ] Allow switching Unity input handling to "Both", so gamepad and new Input System code can compile
- [ ] Steamworks app and AppID (I01)
- [ ] Art and audio assets
