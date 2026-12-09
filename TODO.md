# To-do list

Updated 2026-12-09. Source of truth for task status: `AI/Registry/state.json` (19 done, 13 in progress, out of 133 planned).

## Next, in order

- [ ] **B01 profiler:** custom physics timing markers recorded 0 samples, so physics step time is not measured by the new harness. Fix the recorders.
- [ ] **B01 jitter:** the new benchmark reports 52 cm jitter against a 2 cm limit. Find out whether the physics or the measurement is wrong.
- [ ] **Ragdoll:** two PlayMode tests fail (joint overshoots by 42 degrees on a hard hit, limit 15; a foot sinks 19 cm into a moving floor, limit 15). Candidates: TGS solver or a smaller physics step, both project-wide.
- [ ] **First playable scene:** bus, one route, driver cockpit and HUD, keyboard or gamepad.

The ragdoll and B01 work is on the branches `wip/c02-ragdoll` and `wip/b01-profiler`, not on `main`.

## In progress

- [ ] A02 lobby: real screens, Unity Transport then Steam, late join, host migration
- [ ] C10 driver: mount HUD and cockpit in a scene, register an input service, audio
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
