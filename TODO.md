# To-do list

Updated 2026-12-11. Source of truth for task status: `AI/Registry/state.json` (19 done, 13 in progress, out of 133 planned).

## Next, in order

- [ ] **B01 jitter:** host physics passes (p95 0.36 ms of 4 ms at 60 bodies). Jitter, judged 5 s after cruising starts ([DR-0002](Documentation/Decisions/DR-0002-b01-jitter-settling.md)), is 2.64 cm against 2 cm: one crate slipping off the top of the pile. Tune loose-body physics.
- [ ] **Ragdoll:** two PlayMode tests fail (joint overshoots by 42 degrees on a hard hit, limit 15; a foot sinks 19 cm into a moving floor, limit 15). Candidates: TGS solver or a smaller physics step, both project-wide.
- [x] **First playable scene:** `Assets/Scenes/Demo.unity`, driver only.
- [x] **Stops and passengers in the demo:** boarding, alighting, fares, moods. Numbers are provisional.
- [ ] **Try the demo by hand:** keyboard and gamepad controls are not covered by automated tests.
- [x] **Doors and conductor as playable stations, end-of-route summary.** Passenger seat counter bug fixed.
- [x] **Mechanic and entertainer in the demo:** engine heat, fuel, tyres, fuse; radio and karaoke change moods.
- [x] **All eight stations are playable in the demo** (first rough version).
- [x] **Decided (2026-12-10): 14.5 m city bus** with eight crew stations ([DR-0004](Documentation/Decisions/DR-0004-city-bus-14m5-eight-station-layout.md)) and the **Toybox Transit** style ([DR-0005](Documentation/Decisions/DR-0005-g01-toybox-transit-art-direction.md)).
- [ ] **G01 production art:** bus, passengers, city revision, HUD ([tracker](Documentation/ART_PRODUCTION_TRACKER.md)). Nothing is production until it passes all seven gates and you approve it.
- [x] **Playing together over a local network:** host and up to seven clients, new HUD in the G01 style, English and Czech ([net check](Tools/Validation/net_smoke.py), [performance](Reports/perf_demo.md)). Tested as eight programs on one PC only.
- [ ] **Multiplayer next:** two real computers; reconnect after a dropped link; client-side smoothing of passengers and prediction for the driver (A04); Steam transport (A01).
- [ ] **Walking crew (BL-03, A03):** players are still camera and keys; there are no crew characters.
- [x] **Menus:** title, join, crew room with station choice, pause, settings (language, display, interface size, steady camera), connection errors.
- [ ] **Menus next:** tutorial, results screen with progression, session browser, audio settings (needs sound), key rebinding, rounded font and role icons.
- [ ] **Demo next:** sound; navigator detour choice (needs a route with a branch); rest calls for the supervisor.
- [ ] **Star rating and pay (E02):** blocked until E01 is closed and you choose the Stars rule (OD-01; three candidates in `Tools/Simulation/economy_sim.py`).
- [ ] **B01 benchmark is not reliable:** its pass at 40 bodies depends on PhysX state; in its own physics scene it reads 4.48 cm (limit 2). Left as is for now by your decision: [DR-0003](Documentation/Decisions/DR-0003-b01-benchmark-physics-scene.md).

The ragdoll work is on the branch `wip/c02-ragdoll`, not on `main`. B01 evidence: [Reports/b01_profiler_evidence.md](Reports/b01_profiler_evidence.md).

## Art pipeline (WN01)

- [x] Tools pinned and installed, Goal Planner set up, three asset proofs imported into Unity ([matrix](ASSET_PIPELINE_TOOL_COMPATIBILITY_MATRIX.md), [recipes](ASSET_PIPELINE_RECIPES/README.md)).
- [x] Bus, passenger and street are in the demo (your go-ahead, 2026-12-10). The art style bible (G01) was approved later the same day (DR-0005).
- [x] Sitting, walking and falling passengers, eight models.
- [ ] Eight more passenger models; measure frame time on a weak PC.
- [ ] Textures for street and bus; fix rock colour and the Potemkin corner facing; passenger Humanoid retargeting.
- [ ] Legal check of output rights from the GPL modelling tool (Sculta) before release.

## In progress

- [ ] A02 lobby: real screens, Steam transport (a plain UDP one works on a LAN), late join, host migration
- [ ] C10 driver: audio, feel tuning after playtest, new Input System
- [ ] C11-C17 other stations: connect to the bus, passengers, HUD and audio
- [ ] F02 menus: real UI built; open: results screen, garage, route choice, rejoin
- [ ] H03 music: audio files and AudioMixer
- [ ] T002 project setup: package versions and CI

## Not started (selection)

- [ ] A03 player movement inside the moving bus
- [ ] A04 bus replication and driver prediction
- [ ] E02 currencies, Chaos Bonus, star rating
- [ ] F03 HUD: ping wheel and Needs Board (station panels exist)

## Needs the owner

- [ ] Allow switching Unity input handling to "Both", so gamepad and new Input System code can compile
- [ ] Steamworks app and AppID (I01)
- [ ] Art and audio assets
