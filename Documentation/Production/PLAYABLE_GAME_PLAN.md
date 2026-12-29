# Playable game milestone: audit and integration plan (2026-12-28)

Source: the owner's directive of 2026-12-28 ("From technical prototype to a complete, playable game") and a reading of
the code at `7acc06f`. Target branch: `agent/I/night-shift-2812`. "Read in code" below means exactly that: it was not
necessarily seen running.

## Architecture as it is (read in code)

| Area | Where | What it does |
|---|---|---|
| Passenger rules | `Passengers/` (engine-free) | 16 archetype strategies (queueing, seat choice, mood from lurch, noise and crowding, escalation: complain, block door, leave early, call supervisor), Rule Cards, needs |
| Passenger pictures | `PassengerCrowd`, `PassengerFigure`, `PassengerCostume`, `PassengerVariation`, `PassengerGait` | 12 models, costumes built in code per archetype, 15 clips, 5 faces, small per-person variation by id, ragdoll falls |
| Shift | `DemoShift`, `ShiftView` | host simulates; every screen draws from the view |
| Events | `Events/` (36 events, director, runner) and `ShiftEvents` (5 road events) | see defect 1 |
| Crew | `Stations/` (8 station logics), `Crew/` (walking, 1 to 8 players) | one action button per station, second for the supervisor |
| Campaign | `Levels/LevelTable` (20 levels, 6 routes), `Tests/Balance.DotNet` gate | weather, hazards, breakdowns, angry and missed limits |
| Progression | `Progression.Company` (4 stages), `CompanyEconomy`, `Garage`, `Achievements/`, `Cosmetics/` (unlock rules) | stars and cash per shift |
| Recovery, network | `ShiftCheckpoint` (format 4), `NetPlay.WireFormat` 8 | host-authoritative, loopback tested |

## Gaps and defects found

1. The 36-event director runs only offline: `DemoGameLive` falls back to the 5 older road events when a session is
   connected. A crew of friends gets the poorest event variety.
2. Passengers have no behaviour of their own between boarding and leaving: seated = one sit loop, standing = one rail
   loop, waiting = one idle. No looking around, phone, reading, talking or window gazing. Only the `sally` type sleeps.
3. Variation between two people of one type is small: 3 % height, one of five shades over the whole body, hair tint,
   carried-item tint. No clothing colour, accessory or facial-hair choice per person.
4. Personality changes mood numbers and seat choice, but creates nothing for the crew to do except fares and complaints.
5. Four types (`rita`, `pete`, `frank`, `cathy`) have no gait of their own.
6. There is no cleanliness, and no way for a walking crew member to deal with a particular passenger.
7. Candidate passenger sounds exist; which of them have an emitter has not been checked here.
8. The build smoke test failed twice on the owner's PC while the mouse was in use (cause not proven).

## Reused, not rewritten

Archetype strategies, escalation and mood; `TransitEventDirector` and `EventRunner`; station logics and walking crew;
`ShiftView` replication and checkpoints; the level table and balance gate; company, economy, achievement and cosmetic
unlock code. The UI redesign (branch of the session "Complete UI Renaissance") owns all menu and HUD presentation; this
work only exposes data to it.

## Stages

| Stage | Content | Accept when |
|---|---|---|
| B1 Appearance | per-person clothing colours (shared palette variants), accessories and facial hair built in code, posture jitter; all from the passenger id | same id, same person on every screen; 40 riders give at least 30 distinct looks (test); pictures from the game |
| B2 Idle life | a layer of personal actions over the clips (look around, window, phone, watch, read, talk and gesture, adjust clothes, shift weight), own timing and clip phase per person, weighted by personality | no two neighbours start an action on the same frame (test); short recording from the game |
| B3 Personality | a data table of traits per type plus individual spread (engine-free) | adding a type is a table row (test); traits change actions and incident odds (tests) |
| C1 Incidents | host-decided incidents: loud talker, dozes past the stop, sick (mess), argument, unsteady "had one too many", smoking, blocks the aisle, needs help boarding. A crew member walks up and acts; some roles do it better; ignored ones spread mood, dirt, complaints or fines | each incident has start, resolve, ignore tests; replicated (wire 9, checkpoint 5); refused by older builds |
| C2 Events in co-op | run the director on the host with the real crew size; send running events to clients | two loopback games show the same events; night, levels and demo keep their rules |
| D Difficulty and reward | incident kinds introduced level by level with `HazardIntensity` (level 1 none); optional shift objectives with a cash bonus; incidents counted in the rating; unlocks through the existing rules | balance gate passes with unchanged thresholds, with the simulator modelling the crew's answer to incidents |
| E Integration | merge the UI branch into the canonical branch, audio for incidents, frame time with a full bus | Unity suites pass; measured frame time |
| F Validation | Windows development build, scripted full day and night shifts, gallery from the build, documents | logs and pictures kept |

Order: B1, B2, B3, C1, C2, D, then E and F. Each stage is committed on its own after its tests.

## Dependencies and what this cannot prove

- A test on two physical PCs needs the owner; loopback is not a substitute.
- Whether it is fun, and whether the looks are good enough, needs a person playing; no art is approved.
- No new skeletal animation is authored: the new actions are bone poses in code over the existing clips. If they read
  poorly in the game, authored clips are the next step.
- No voice acting exists; reactions use sounds and captions.
- The UI branch is not committed yet, so integration (E) waits for it.

---

## Completion phase (owner's directive of 2026-12-29: completion, graphics overhaul, Krea)

Branch `agent/I/night-shift-2812`, start `1d4b8af`. Issue numbers are those of `PLAYTEST_AUDIT_2026-12-28.md`.

Done before this phase: P-01 self-driving bus, P-03/P-04 manual doors and doorway (tests; not yet played by the owner).

| Order | Item | Issues | Kind | Status |
|------|------|--------|------|--------|
| 1 | Manual gearbox with the Q selector (R, N, 1-5), entertainer PA to J | P-02 | game code | done (tests), not played by the owner |
| 2 | Walking, sprint, stand up, board and leave the bus; no seat by E from afar | P-05 | game code, wire | done (tests, DR-0024), not played by the owner |
| 3 | Garage preparation: choose, walk in, refuel, supplies, charge, roles, ready, depart | P-06 | game code, wire | partly (DR-0025): jobs gate the start, crew boards on foot at the line start; bus not inside the hall, supplies and battery have no effect in the shift |
| 4 | Mirrors and look back | P-08 | rendering | implemented (DR-0026), not seen or measured |
| 5 | Passenger transitions, idle life, recovery after falls | P-09 | animation | partly (DR-0026): sway, no falls on a service brake; no walk back after a fall |
| 6 | Road graph, scenario routes, navigator | P-10, P-11 | city, roles | open |
| 7 | Pedestrians and traffic | P-21 | city | partly (DR-0027): walkers and oncoming cars as pictures, no collisions, not measured |
| 8 | Bus exterior and interior | P-19 | Blender (parallel) | in progress |
| 9 | Character heads, eyes, proportions | P-20 | Blender (parallel) | in progress |
| 10 | Plaster, mountains, clouds, roads, sign lettering, pop-in | P-15 to P-18 | shaders and code (parallel) | in progress |
| 11 | Performance: measure the Windows build, then fix | P-07 | measurement | open |
| 12 | Morning Rush and scenario configuration; city inventory; roles; reports; final build | P-22 to P-24 | content | partly (DR-0028): time of day and a due time for every stop, shown and counted only; times are a model; scenario configuration, city inventory, roles, reports and the final build are open |

Decisions already taken as defaults are listed in the audit. Battery and snacks need consequences before they are built:
a low battery weakens doors, lights and PA; missing snacks and supplies cost passenger mood on long legs.
