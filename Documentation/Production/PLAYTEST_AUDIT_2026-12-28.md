# Playtest audit, 2026-12-28

Owner playtest of build `F09-4813a1e`. Audited against `agent/I/night-shift-2812` at `5cc3975`, which also holds the passenger looks,
idle actions and incidents that build did not have. Audit method: code and asset reading. **Nothing below was reproduced in play unless
it says so.** "Cause" lines marked *(inferred)* are hypotheses.

Status: `open`, `in progress`, `done (tests)`, `done (seen in game)`. Severity: S1 blocks the intended play, S2 major, S3 minor.

## Priority 1: critical gameplay and bugs

| ID | Sev | Issue | Cause | Files | Fix | Status |
|----|-----|-------|-------|-------|-----|--------|
| P-01 | S1 | The bus moves by itself | A driver who is silent (still loading, lost input) got Clunky Auto at 60 % with no stop (reproduced by test: 8.3 m/s from standstill). An empty seat drives to the next stop, then the recovery watchdog sends it on every 30 s (designed) | `Stations/DrivingController.cs`, `Game/DemoGameUnmanned.cs`, `Recovery/RecoveryWatchdog.cs` | Silent or empty seat: brake gently and hold. No "scooter" order for a standing bus (DR-0021) | done (tests) |
| P-02 | S1 | Manual gearbox with a Q selector | A sequential X/Z box exists, off by default, no reverse; Q is the entertainer PA; gears 4 and 5 are never needed (computed redlines 31/53/79/110/137 km/h, top speed 79) | `Sim/DriveTrain.cs`, `Game/DemoGameGearbox.cs`, `Game/GameKeys.cs` | Q opens a mouse selector (R, N, 1-5); PA moves to J; retune ratios; reverse as a gear | done (tests) |
| P-03 | S1 | Doors open by themselves | Clunky Auto opens and closes an unmanned door (`DemoShift.cs:528-534`) | `Game/DemoShift.cs`, `Game/DemoGame.cs`, `Game/GameKeys.cs` | No automatic doors in played games; a door key for driver and door operator (wire bump) | done (tests) |
| P-04 | S1 | Passengers can pass a shut door | A boarder's figure starts walking after the simulation has boarded them; the walk never checks the door *(inferred)* | `Game/PassengerCrowd.cs:276-289, 352-391` | Doorway-busy time in the simulation; figures never cross the door plane while it is not open | done (tests) |
| P-05 | S1 | No exiting the bus, no sprint, stuck in seats | Outside is only a kerb strip; no sprint exists; E with nothing near walks you to the driver seat (`DemoGame.cs:697-706`) | `Crew/CrewWorld.cs`, `Game/CrewRoster.cs`, `Game/DemoGame.cs` | E only sits where you stand; stand-up prompt; sprint; walkable ground at stops while parked | done (tests): walk round the standing bus, sprint, E only at a station, bus waits (DR-0024); not played by the owner |
| P-06 | S1 | Start Day 1 puts you straight in a seat | Solo skips the walkable hall (`MenuController.cs:221-225`); departure teleports (`DemoGame.cs:787-800`); parked buses are solid boxes | `Game/Depot*.cs`, `NetPlay.cs` | Stage in the existing hall (it is already the multiplayer lobby): walk into the bus, prepare, ready, depart with no teleport | partly (DR-0025): preparation and boarding on foot, not yet inside the hall |
| P-07 | S2 | Lag in quiet play | *(hypotheses, unmeasured)* vsync judder at 180 Hz; main-thread city streaming; day-cycle updates every 0.1 s and reflections every 4 s; MSAA 4x, 4096 shadows, full-res SSAO; about 4.0M triangles against a 1.5M budget | `Game/CityWorld.cs`, `Art/WN/Runtime/ToyboxWeather.cs`, `Settings/UniversalRP.asset` | Measure first (`-ttPerf -ttPerfDay` on the player build, three runs), then change one thing at a time | open |

## Priority 2: core driving

| ID | Sev | Issue | Cause / state | Fix | Status |
|----|-----|-------|---------------|-----|--------|
| P-08 | S1 | No rear view | One camera, no mirrors; mirror heads are modelled but dead | Two mirror render textures (driver seat only, alternating, 100 m, no shadows); hold-to-look-back | implemented (DR-0026), not seen or measured |
| P-09 | S2 | Passengers fall out of nowhere, abrupt transitions | No sway between standing and falling; falls at 4.2 m/s² while the bus brakes at 5; after a ragdoll nobody walks back; instant turns (`PassengerCrowd.cs:185-189, 439-447, 520-525`) | Lean with acceleration, stumble before falling, fall only on hard hits, walk back afterwards, ramp speed and turns, face the arriving bus | partly (DR-0026): sway and fall limit; walk back and turns open |
| P-10 | S1 | Stops along one line; no real network | Each scenario rebuilds the city around its own polyline; the city itself already has arterials and junctions | One fixed city; scenarios as paths through its road graph, stops on different streets | open |
| P-11 | S2 | Navigator does nothing; clients get no map | The navigator has no action; `FreeRoamHud` is never created on a client; tutorial step `nav_route` cannot complete | Map only for the navigator (solo: a map key at the front); route and detour choice; ping turns to the driver | open |

## Priority 3: interface and flow

| ID | Sev | Issue | Fix | Status |
|----|-----|-------|-----|--------|
| P-12 | S2 | Title screen has up to 14 rows | At most five: Depot, Wardrobe, Garage, Join, Host. Settings, Tutorial and Quit as corner icons; Levels and Continue on the depot's route board; New game under Settings | open |
| P-13 | S2 | "Continue (day 1)" | "Start Day 1" always selects level 1; it is the departure action of the garage | open |
| P-14 | S2 | Crew panel on the right, role card bottom centre, tutorial low | Remove both cards (keep a small action prompt); tutorial to upper right (`ShiftHud.cs`, `TutorialHud.cs`) | open |
| P-15 | S3 | Sign letters of different sizes | The LOD1 step simplifies letter outlines (`ASSET_PIPELINE_RECIPES/.../arch.py:325-371`), reproduced in plain Python | Do not simplify lettering; rebuild and reimport | open |

## Priority 4: visual quality

| ID | Sev | Issue | Cause | Fix | Status |
|----|-----|-------|-------|-----|--------|
| P-16 | S2 | Broken brick on buildings | Not a texture: procedural "fallen plaster" (`Toybox.shader:133-145`) | Remove or much reduce | open |
| P-17 | S2 | Pixelated mountains, unnatural clouds, poor streets up close | 90 m flat-shaded triangles; two cloud systems; road noise loses float precision far from the origin *(inferred)* | Smooth and recolour mountains; one cloud system; safe hash | open |
| P-18 | S2 | Late pop-in | Cars, lamps and benches exist only within about 120 m; signs and paint within 360 m | Keep them to mid range, measure draw calls | open |
| P-19 | S2 | Bus looks toy-like and unfinished on top | Modelled in Blender recipes | Roof, lights and interior detail pass in the recipes; renders before import | open |
| P-20 | S3 | Round heads, odd eyes | Parametric generator: near-sphere head, 8.6 x 10 cm eyes | Narrower head, jaw, smaller eyes in the generator; renders first | open |

## Priority 5: content

| ID | Sev | Issue | State | Fix | Status |
|----|-----|-------|-------|-----|--------|
| P-21 | S2 | City feels empty | Parked cars and queuing passengers only | Pooled lane traffic and pavement walkers with distance budgets | partly (DR-0027): walkers and oncoming cars, pictures only |
| P-22 | S2 | Scenarios (morning rush) | One overall time limit per level | Scenario overlay: start time, per-stop due times, punctuality score | open |
| P-23 | S2 | Vague roles | Navigator empty, entertainer blind, conductor and supervisor overlap | Role specification; keep the eight station ids | open |
| P-24 | S3 | City inventory with screenshots | 14 districts, 23 landmarks and named zones exist in data; `-ttCityShots` can photograph them | Capture and document | open |

Audio is out of scope by the owner's instruction.

## Dependencies

- P-03 and P-04 come before P-06 (boarding in the garage needs doors that behave).
- P-05 (walking outside, E key) comes before P-06.
- P-10 comes before the navigator's route choice (P-11) and the scenarios (P-22); traffic (P-21) needs the road graph.
- Wire format changes (P-03, P-05, P-06) should ship in as few bumps as possible.

## Decisions taken as defaults (owner can reverse)

1. A played game has no self-driving bus: an empty seat holds. The autopilot stays for automated runs and the balance simulator.
2. "Start Day 1" lives in the garage, not as a sixth title button.
3. Visual work goes through the existing Blender and shader sources; Krea is used in the browser for concepts and textures where a
   texture is really what is wrong, with a backup of every replaced asset and an entry in `Documentation/ASSET_LICENCE_LOG.json`.

## Open owner questions (needed before the stage that uses them)

- Snacks, battery and restocking do not exist. What should running out do? Proposal: battery powers doors, lights and PA; snacks
  lift passenger mood on long legs.
- May the bus leave while a crew member is still outside? Proposal: no, departure waits.
