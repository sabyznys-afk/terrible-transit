# Terrible Transit - showcase

A physics-comedy co-op bus game for 2 to 8 players (Unity 6000.4.0f1). Everyone works a station on one badly run bus.

> **State (2026-12-09): early development.** There is a first drivable demo with placeholder boxes: drive the route, stop at stops, pick up passengers. No art, no sound and no multiplayer yet.

![Demo: the bus halted at a stop with four passengers aboard](docs/img/demo.png)

*Captured by the automated test from the demo scene.*

## Play the demo

Stop within 12 m of a yellow stop sign: the doors open, people get off and board one at a time, and their fares are collected. The bus cannot move until the doors are closed. Drive past and the stop counts as missed. Speeding or hard manoeuvres upset passengers (they turn red), and some walk out. The bus has no roof so you can see inside.

Open `Game/` in Unity 6000.4.0f1, load `Assets/Scenes/Demo.unity` and press Play. To build a Windows executable (`Game/Build/TerribleTransit.exe`), run `Tools/Build/run_unity.ps1 -Mode build`.

| Key | Gamepad | Action |
|---|---|---|
| W / S / A / D or arrows | left stick | throttle, brake, steer |
| E | A | leave the station, or take the wheel again |
| 1 to 8 | RB (next) | driver, doors, conductor, mechanic, entertainer, navigator, roof, supervisor; unmanned stations run themselves |
| Space | X | doors; fares; repair; music; strap luggage; uphold a complaint |
| F | Y | reject a complaint |
| R | Start | restart the route |
| Esc | | quit |

## First art tests (not in the demo yet)

A bus, an animated passenger and a city street made with open-source tools and imported into Unity. They live in `Game/Assets/Art/WN/` as separate proof scenes; the playable demo above still uses boxes.

![Unity render: the test bus at a stop in the test street](Reports/asset_pipeline/unity/street_bus_stop.png)

*Rendered by Unity from `WN_StreetProof.unity`. Flat colours, no textures on the street, blank building backs. Details: [tool compatibility matrix](ASSET_PIPELINE_TOOL_COMPATIBILITY_MATRIX.md).*

## What works in code today

| Area | What exists | Not there yet |
|---|---|---|
| Driving | Driver input drives the bus along a route; per-bus handling; falls back to a "Clunky Auto" when nobody drives | Tuning by play |
| Driver cockpit | Input adapter, speed/next-stop HUD, enter and leave the seat | New Input System is switched off; the demo uses the old one |
| Stations | Rules for all eight: driver, navigator, conductor, door, mechanic, roof, entertainer, supervisor | Only the driver is wired to the world |
| Passengers | 16 archetypes with different behaviour (boarding, seats, complaints, getting off) | Models, animation, real traits from design |
| Grab and throw | Real PhysX tests: continuous collision stopped 100 of 100 thrown crates at a thin wall | In-game hands and carrying |
| Routes | Four routes built from chunks, with validated spawn tables | Visible streets |
| Lobby | Create, join, rejoin, host loss, error states, connected to menu logic (loopback transport) | Real UI, Steam or Unity Transport |
| Music and menus | Adaptive music logic, menu flow, English and Czech strings | Audio files, AudioMixer, real screens |

## Tests

| Check | Result on `main` |
|---|---|
| Unity EditMode | 557 / 557 passed |
| Unity PlayMode | 39 / 39 passed (one test fixed and rerun with the demo set) |
| .NET contract tests | 52 / 52 passed |

Last local runs; there is no CI result yet.

## Graphs

Each graph states whether its numbers are **measured**, **simulated** or a **model**. See [docs/STATS.md](docs/STATS.md). **FPS has not been measured**: placeholder boxes would say nothing about the real game.

![Physics cost per step](docs/img/physics.svg)
![Braking distance](docs/img/braking.svg)

## More

- [To-do list](TODO.md)
- [One-page overview](docs/OVERVIEW.md)
- [All documents](docs/INDEX.md)
