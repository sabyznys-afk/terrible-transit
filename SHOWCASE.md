# Terrible Transit - showcase

A physics-comedy co-op bus game for 2 to 8 players (Unity 6000.4.0f1). Everyone works a station on one badly run bus.

> **State (2026-12-12): early development.** There is a first drivable demo with the 14.5 m bus and the new passengers: drive the route, stop at stops, pick up passengers, walk the crew to any of the eight stations, alone or with up to seven others over a local network. Sound is placeholder only (see below).

![Demo: the bus halted at a stop with four passengers aboard](docs/img/demo.png)

*Captured by the automated test from the demo scene.*

> **2026-12-18:** the built game starts in English, lets you pick any of the 20 levels and lets you drive anywhere in the city (L puts the bus back on the road). The description below is older.

> **2026-12-20:** the minibus is now its own bus: 8.2 m, eight stations, 10 riders, quicker and sharper than the city bus. Choose it in the depot. A candidate, awaiting approval; level targets are not yet balanced for it.

> **2026-12-20:** every bus in the depot now has its own body: city bus, minibus, party bus (dance floor, mostly standing), regional coach (16 seats) and highway coach (26 seats), each with its own size and handling. All are candidates awaiting approval.

## Play the demo

Stop within 12 m of a bus stop: the doors open, people get off and board one at a time, and their fares are collected. The bus cannot move until the doors are closed. Drive past and the stop counts as missed. Speeding or hard manoeuvres upset passengers (they turn red), and some walk out. The roof is taken off the bus so you can see inside, and put back when you stand on it or look from your own eyes.

Open `Game/` in Unity 6000.4.0f1, load `Assets/Scenes/Demo.unity` and press Play. To build a Windows executable (`Game/Build/TerribleTransit.exe`), run `Tools/Build/run_unity.ps1 -Mode build`.

| Key | Gamepad | Action |
|---|---|---|
| W / S / A / D or arrows | left stick | at the wheel: throttle, brake, steer; otherwise: walk |
| Esc | Start | menu: resume, restart, settings, leave |
| H | | hide or show the key help |
| E | A | leave the station; or man the one you stand at, else walk to the wheel |
| C | | climb the ladder at the roof hatch |
| V | | first-person view (right mouse button: look around) |
| 1 to 8 | RB (next) | walk to: driver, doors, conductor, mechanic, entertainer, navigator, roof, supervisor; unmanned stations run themselves |
| Space | X | doors; fares; repair; music; strap luggage; uphold a complaint |
| F | Y | reject a complaint |
| R | | restart the route (playing alone) |

## Results and progression

At the end of the route the shift gets 1 to 5 stars and pays money. The company moves to the next of four stages when it has done enough shifts, earned enough, and 3 of the last 5 shifts reached the stars the stage asks. The numbers are not tuned by play yet. The host's company is the one that counts.

![Results after a route](docs/img/results/results.png)

## Walking crew

![The roof operator at the luggage rack](docs/img/crew/roof_work.png)

Every player has a body in the bus, in the colour and number of their station. Walls, seats, furniture and colleagues stop you; braking and turning push whoever is not holding on; you can step out through an open door when the bus stands. The figures are the passenger models for now.

![Eight crew at their stations](docs/img/crew/eight_crew.png)

![First-person view from inside the bus](docs/img/crew/first_person.png)

> **2026-12-20:** the crew have their own character models (candidates, awaiting approval) in the bus and the depot. From your own eyes you see your arms, legs and, at the wheel, your hands turning it.

![The driver's hands on the steering wheel](docs/img/crew/driver_hands.png)

## Newer in the demo (2026-12-12)

Implemented and checked by automated tests only; nobody has played or listened to these by hand, and the values are not tuned.

- **Sound layer:** generated placeholder sounds, a code mixer and volume settings. Nothing is recorded; no music is in the game. [Audio](Documentation/AUDIO.md).
- **Passengers:** falls tuned, wheels turn, the walk cycle follows real movement, boarding walks from the stop to the door and leaving waits at a shut door. Carryable suitcases (pick up, carry, put down, throw, slide when braking; a thrown one knocks passengers over, also on clients). Failed station actions say why; a lost bag is announced; brake hiss and warning sounds.
- **Body roll:** the bus body pitches and rolls on springs from real acceleration (visual only; riders react to sideways push).
- **Ragdoll:** passengers can go limp on the real skeleton inside a solid bus shell. Playing alone or hosting only, not sent to other players, provisional values.
- **Road events:** seeded pothole, low bridge, rush hour, blown fuse and flat tyre, with warnings and crew counterplay.
- **Music:** only concept prompts exist; the owner rejected the "Toybox Transit" concept. Two owner-generated tracks are outside the repo with unknown licence.

## Megacity expansion 3.0 (candidate, 2026-12-14)

On branch `agent/G/G01-visual-renaissance`, not yet owner-approved. [Validation and open defects](Documentation/MEGACITY_EXPANSION_VALIDATION.md).

![Masterplan](docs/img/megacity-expansion/aerial_masterplan.jpg)
![Historic skyline](docs/img/megacity-expansion/skyline_historic.jpg)
![Night sky](docs/img/megacity-expansion/night_sky_night.jpg)

## About the art

The 14.5 m bus (24 seats, eight stations) and eight passengers in the Toybox Transit style walk, sit and react to the driving (twelve passengers since 2026-12-20). The street is still the earlier test kit (windows added to the end walls; backs are blank). Nothing is accepted as production art: four benchmark assets wait for the owner's approval. Frame time was measured on one fast PC only. Details: [art tracker](Documentation/ART_PRODUCTION_TRACKER.md), [pipeline validation](Documentation/ASSET_PIPELINE_VALIDATION.md).

### Art benchmarks (awaiting approval)

A 14.5 m bus, one passenger, one building bay and one bus stop, photographed in their own test scene (`Game/Assets/Art/WN/Scenes/TT_Benchmarks.unity`). The building and the stop are not in the demo yet. All pictures: [docs/img/benchmarks](docs/img/benchmarks/).

![Forty passengers in the bus with the roof removed](docs/img/bus14/bus14_forty_passengers.png)

### City visual upgrade (awaiting approval)

On the branch `agent/G/G01-visual-renaissance`, not on `main`: distance haze and mountains, six weather presets (F5 to F10, including night), signs, road markings, street furniture and finished building backs in the generated city. Judged from stills only; the city edge is still a straight rectangle from the air. [Before and after, measurements, limits](Documentation/MEGACITY_VISUAL_VALIDATION.md).

![A generated-city street at night](docs/img/visual-renaissance/night_street_historic.jpg)

## What works in code today

| Area | What exists | Not there yet |
|---|---|---|
| Driving | Driver input drives the bus along a route; per-bus handling; falls back to a "Clunky Auto" when nobody drives | Tuning by play |
| Driver cockpit | Input adapter, speed/next-stop HUD, enter and leave the seat | New Input System is switched off; the demo uses the old one |
| Stations | All eight playable; the crew walks between them | Station animations |
| Passengers | 16 archetypes with different behaviour; 8 animated characters (walking, sitting, falling) | Characters for the other 8 archetypes |
| Grab and throw | Real PhysX tests: continuous collision stopped 100 of 100 thrown crates at a thin wall | In-game hands and carrying |
| Routes | Four routes built from chunks, with validated spawn tables | Visible streets |
| Playing together | Host runs the shift; clients see the same bus, passengers and HUD and operate their stations; UDP on a local network; checked with eight programs on one PC, also with 10 % packet loss | A test between real computers, Steam, internet play, host migration. A player whose link drops can press Rejoin within 5 minutes and keeps their identity and station (automated tests only) |
| Music and menus | Adaptive music logic, menu flow, English and Czech strings | Recorded audio, AudioMixer asset, real screens |

## Tests

| Check | Result on `main` |
|---|---|
| Unity EditMode | 598 passed, 1 skipped (allocation counter not available in Unity) |
| Unity PlayMode | 131 / 131 passed |
| Windows build / 8-process LAN smoke | succeeded / PASS (local) |
| .NET contract tests | 52 / 52 passed |

Measured locally. GitHub Actions "validate" (python, contracts, secret scan; no Unity) is green for every commit up to 396fbab; Unity tests are not run in CI.

## Menus

The game opens on a title screen: play alone, host, or join. The crew room shows who is on board and which station each has chosen. Settings: language (English, Czech), full screen, vertical sync, interface size, steady camera.

![Crew room](docs/img/menu/lobby.png)

## Performance

Measured in the release build on one PC (i5-12400F, RTX 4060), 1920x1080, 40 passengers and eight crew stand-ins aboard: 4.5 ms mean frame time, 5.2 ms at the 95th percentile. A weaker PC has **not** been measured. [Full table](Reports/perf_demo.md).

## Graphs

Each graph states whether its numbers are **measured**, **simulated** or a **model**. See [docs/STATS.md](docs/STATS.md). Frame times are in the performance section above.

![Physics cost per step](docs/img/physics.svg)
![Braking distance](docs/img/braking.svg)

## More

- [To-do list](TODO.md)
- [Playing together: what works and what does not](Documentation/NETWORKED_DEMO.md)
- [One-page overview](docs/OVERVIEW.md)
- [All documents](docs/INDEX.md)

## Newer (2026-12-16, not hand-played)
- First person is the default; the driver sits in the cab with a wheel that turns; third person stays a setting.
- The depot is one indoor hall with parked buses and a carrier desk.
- Real bicycle-model steering, a gearbox model (automatic by default), louder default audio.
- Entertainer: Q = announcement, B = genre; Supervisor: K = rest call; Navigator: next stops with distances (host and offline only).

## Levels and passengers (2026-12-16, automated tests only, not hand-played)
- 20 levels with a clock and limits on angry passengers and missed stops; a failed level is repeated, free mode opens after level 20.
- 16 passenger types you can tell apart (placeholder art, not approved):

![Passenger line-up](docs/img/passengers/lineup.png)

> **2026-12-20:** the 12 launch passengers now each have their own model (Ron, Tina, Ian and Sid were added). Candidates, awaiting approval. The picture shows all 16 passenger types; Rita, Pete, Frank and Cathy still reuse a model.

- Bus breakdowns the mechanic repairs, road events in solo shifts, key rebinding, sound captions, 8 menu languages.

> **2026-12-21:** every bus now has its own number plate and three damage states (light, heavy, wrecked) that follow the wear; crew walk up real steps on the tall coaches; and the smaller buses get smaller crowds and limits so levels stay fair. Candidates, not yet seen in play.

> **2026-12-22:** a manual gear lever (optional, in Settings), a day-by-day New Game (Continue day N, one day at a time) and a tutorial that starts by itself on the first day. First versions, not yet played by the owner.

> **2026-12-23:** the gamepad bumpers now shift the manual gearbox, the smaller and bigger buses have fairer limits, bus prices are lower, and station timings sit in one tuning table for the playtest. Numbers are from the simulator, not yet played.

> **2026-12-23:** the public demo is now defined and its playtime estimated (about an hour, from the simulator); thousands of random-input test shifts never got stuck; automatic accessibility checks cover captions, remapping and text sizes. A colour-blind mode is still missing.
