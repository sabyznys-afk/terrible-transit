# Terrible Transit - showcase

A physics-comedy co-op bus game for 2 to 8 players (Unity 6000.4.0f1). Everyone works a station on one badly run bus.

> **State (2026-12-09): early development.** Game logic and automated tests exist. There is **no playable scene, no art and no screenshots yet**.

## What works in code today

| Area | What exists | Not there yet |
|---|---|---|
| Driving | Driver input drives the bus along a route; per-bus handling; falls back to a "Clunky Auto" when nobody drives | Playable scene, tuning by play |
| Driver cockpit | Input adapter, speed/next-stop HUD, enter and leave the seat | Mounted in a game scene; new Input System is switched off |
| Stations | Rules for all eight: driver, navigator, conductor, door, mechanic, roof, entertainer, supervisor | Only the driver is wired to the world |
| Passengers | 16 archetypes with different behaviour (boarding, seats, complaints, getting off) | Models, animation, real traits from design |
| Grab and throw | Real PhysX tests: continuous collision stopped 100 of 100 thrown crates at a thin wall | In-game hands and carrying |
| Routes | Four routes built from chunks, with validated spawn tables | Visible streets |
| Lobby | Create, join, rejoin, host loss, error states, connected to menu logic (loopback transport) | Real UI, Steam or Unity Transport |
| Music and menus | Adaptive music logic, menu flow, English and Czech strings | Audio files, AudioMixer, real screens |

## Tests

| Check | Result on `main` |
|---|---|
| Unity EditMode | 555 / 555 passed |
| Unity PlayMode | 24 / 24 passed |
| .NET contract tests | 52 / 52 passed |

Last local runs; there is no CI result yet.

## Graphs

Each graph states whether its numbers are **measured**, **simulated** or a **model**. See [docs/STATS.md](docs/STATS.md). **FPS has not been measured**, because there is nothing to render yet.

![Physics cost per step](docs/img/physics.svg)
![Braking distance](docs/img/braking.svg)

## More

- [To-do list](TODO.md)
- [One-page overview](docs/OVERVIEW.md)
- [All documents](docs/INDEX.md)
