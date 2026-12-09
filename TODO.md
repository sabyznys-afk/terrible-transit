# To-do list

Updated 2026-12-09. Source of truth for task status: `AI/Registry/state.json` (19 done, 13 in progress, out of 133 planned).

## Next, in order

- [ ] **B01 jitter:** host physics passes (p95 0.36 ms of 4 ms at 60 bodies), jitter fails: max 38.8 cm against 2 cm while cruising. Most of it is the pile against the back wall relaxing after acceleration (2.6 cm once the first 5 s are ignored). Decide whether the limit applies to that transient; if it does, tune the loose-body physics.
- [ ] **Ragdoll:** two PlayMode tests fail (joint overshoots by 42 degrees on a hard hit, limit 15; a foot sinks 19 cm into a moving floor, limit 15). Candidates: TGS solver or a smaller physics step, both project-wide.
- [ ] **First playable scene:** bus, one route, driver cockpit and HUD, keyboard or gamepad.

The ragdoll work is on the branch `wip/c02-ragdoll`, not on `main`. B01 evidence: [Reports/b01_profiler_evidence.md](Reports/b01_profiler_evidence.md).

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

- [ ] Decide the B01 jitter rule: whole cruise, or after a settling time
- [ ] Allow switching Unity input handling to "Both", so gamepad and new Input System code can compile
- [ ] Steamworks app and AppID (I01)
- [ ] Art and audio assets
