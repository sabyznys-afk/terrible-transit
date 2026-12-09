# To-do list

Updated 2026-12-09. Source of truth for task status: `AI/Registry/state.json` (19 done, 13 in progress, out of 133 planned).

## Next, in order

- [ ] **B01 jitter:** host physics passes (p95 0.36 ms of 4 ms at 60 bodies). Jitter, judged 5 s after cruising starts ([DR-0002](Documentation/Decisions/DR-0002-b01-jitter-settling.md)), is 2.64 cm against 2 cm: one crate slipping off the top of the pile. Tune loose-body physics.
- [ ] **Ragdoll:** two PlayMode tests fail (joint overshoots by 42 degrees on a hard hit, limit 15; a foot sinks 19 cm into a moving floor, limit 15). Candidates: TGS solver or a smaller physics step, both project-wide.
- [x] **First playable scene:** `Assets/Scenes/Demo.unity`, driver only.
- [x] **Stops and passengers in the demo:** boarding, alighting, fares, moods. Numbers are provisional.
- [ ] **Try the demo by hand:** keyboard and gamepad controls are not covered by automated tests.
- [ ] **Demo next:** doors and conductor as playable stations, sound, end-of-route summary.
- [ ] **Passenger seat counters:** `PassengerSimulation.Alight` on a still-boarding passenger processed by `BoardingFlow.RunQueue` would count their seat as freed although it was never taken. Not reachable in the demo.
- [ ] **B01 benchmark isolation:** its jitter result depends on what used the default physics scene before it (1.15 cm alone, 4.27 cm after the demo test). The demo test now uses its own physics scene; the benchmark itself should too.

The ragdoll work is on the branch `wip/c02-ragdoll`, not on `main`. B01 evidence: [Reports/b01_profiler_evidence.md](Reports/b01_profiler_evidence.md).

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
