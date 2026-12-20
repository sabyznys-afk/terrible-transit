# The Depot (G08, first playable prototype)

Status: **prototype, evidence rung "automated tests passed" for what is listed under "Tested"; nothing here is human verified.** All art is placeholder (primitive boards, the existing passenger rig as the crew, the existing city-bus prefab). Numbers (walk speed, camera) are assumed, not tuned by play.

## What the player sees

Before a shift everybody stands together in the **bus depot "Vozovna"** of the generated city (zone x -178..-22, z -80..106, the same yard the city already draws with its parked buses, shed, fuel canopy and office). Players arrive just inside the gate, walk about (WASD or left stick, third-person camera behind and above), and see the others walk. On the apron in front of the parked ranks are four places; the use key (**E**, Enter or pad A) works within about 2.6 m of one:

| Place | What it does |
|---|---|
| **Route board** | List of lines with stop count and length. The host picks; others can look. |
| **Bus bay** | The chosen bus stands in the painted bay (the model changes length by type). List of buses; the host picks; placeholders are marked `*` and say so in the text and on the sign. |
| **Crew board** | In a session: opens the existing lobby screen (station choice, leave). Alone: a notice that you take every station yourself. |
| **Dispatcher** (kiosk) | Clients: "I am ready" toggle. Host (and a solo player): "Start the shift" (greyed until everybody is ready), plus the list of who is ready. |

A small panel top-left shows the current bus, line and "crew ready n/N". Esc opens the normal menu over the yard (pause menu alone; lobby in a session, with "Back to the depot").

This is the flow of Peak's airport: arrive together, wander, choose, go.

## Bus choice

`DepotCatalog.Buses`:

1. **City bus 14.5 m** — the real bus, eight stations, the approved layout (DR-0004).
2. **Minibus** - own 8.2 m body and layout.
3. **Party bus** - own 11.5 m low-floor body and layout: 10 seats, 19 marked standing places on a lit dance floor, mirror balls inside and on the roof.
4. **Regional coach** (11 m, floor 0.80 m, 16 seats) and 5. **Highway coach** (13 m, floor 1.16 m, 26 seats, tag axle) - own bodies and layouts, with luggage-hold skirts.

New buses are appended to the list, because the index goes over the wire. An own body is an entry in `DemoGame.Bodies` (built by `BuildScript` from the prefabs of `CityBus14Builder.Bodies`).

## Route choice (what is real and what is not)

The generated city is drawn around **one** road line (`CityGenerator.Generate(config, RouteLine(route), stops, …)`), so a second, different road does not exist in the world. The three lines are therefore the **same road, driven from the same start**, cut differently (`DepotRoute`):

| Line | Chunks | Stops | Length |
|---|---|---|---|
| 1 Full line | all 12 | all 16 | 1800 m |
| 2 Short run | first 6 | 8 | 900 m |
| 3 Express | all 12 | every second stop (8) | 1800 m |

Counts and lengths are computed from the baked chunks, not typed in (**measured from the chunk data**; passenger numbers per stop remain the demo's provisional ones). A line passes the unserved stops as street furniture only. Genuinely different roads (RouteB/C/D exist as chunk data) need the city generator to build more than one route line; that is future work.

## Ready check and starting

`DepotState` (pure C#, `Scripts/Game/DepotState.cs`) holds the bus, the line, who is here and who is ready.

- Only the **host** changes bus and line. A change takes everybody's ready flag back (they said ready to something else).
- A player is ready when they say so; the **host is ready by starting**.
- `CanStart` ⇔ a host exists and every other player is ready. Someone leaving never blocks the rest; the host leaving leaves nobody to start.
- **Alone** the state has one player, the host, so the check is trivially satisfied: walk to the dispatcher (or even straight to the bus/route boards first) and start.

## Multiplayer rules

Same style as the crew roster: **host authoritative**, clients ask. No change to the frozen contracts (no new message kinds, no wire-protocol bump): existing kinds carry a tag byte.

| Direction | Kind | Content | Channel |
|---|---|---|---|
| host → all | `PlayerState` | `DepotState` snapshot (tag `0xD0`, bus, line, players+flags); resent on change and every 1 s. Never 64 bytes, so the lobby's station table ignores it. | reliable |
| host → all | `ObjectState` | everybody's position (tag `0xD0`) at 15 Hz | unreliable |
| client → host | `PlayerInput` | own position (tag `0xD0`, 14 bytes) at 15 Hz | unreliable sequenced |
| client → host | `StationOperate` | `[0xD1, 0\|1]` ready flag | reliable |

The depot **is** the session's lobby state (`SessionState.Lobby`). Entering the lobby (host: after Host, client: after Join) puts the player in the yard; the session's own roster feeds `DepotState`. `NetPlay.StartShift` refuses while `!CanStart` and otherwise sends the usual `StartShift` with `ShiftStartParams.Bus` and `RouteIndex` filled in, so **every machine applies the same bus and line from the one message the host sent** (`Session.LastShift`). Positions are trusted from clients and only clamped into the yard by the host (prototype, not anti-cheat). Station picking stays the existing lobby screen, reached from the crew board.

Automated runs (batch mode, any `-tt…` argument, `net_smoke.py`) **skip the depot** so they still start directly in the shift on the default bus and full line; `-ttDepot` turns it on. `-ttDepotShots <folder>` captures the screenshots used in the docs.

## What changed in the code

New: `DepotState.cs` (model, catalog, wire), `DepotWorld.cs` (walkable yard, pure), `DepotLink.cs` (network), `DepotController.cs` (scene, walking, interactions), `DepotScreen.cs` (UI), `DepotShots.cs` (captures). Small edits: `DemoGame` (route/bus applied per shift, depot hides the shift world), `MenuController` (menu over the depot, "Back to the depot"), `NetPlay` (lobby = depot, start rules, apply start parameters), string tables (en, cs).

## Tested

- EditMode (`Scripts/Game/Tests/EditMode/DepotStateTests.cs`): catalog, line measurement, host-only choice, ready/start rules (solo, several players, leaving, host gone, choice resets ready), snapshot round trip and hostile snapshots, position messages, yard walking, fences, bus bay, trim, client clamp.
- PlayMode (`DepotPlayModeTests.cs`): solo flow end to end (walk, choose express + minibus, start, the shift runs 8 stops and the minibus profile); pause menu back to the depot; host + client over loopback UDP (both see each other walk, the client cannot choose, the host's choice reaches the client, start is refused until ready, a changed choice resets ready, both start with the same bus and line); a player leaving does not block; automated runs still skip the depot.

## The indoor hall (G08 follow-up)

The open yard is replaced by one garage hall, built in code by `DepotHall.cs` (static boxes merged per colour by `DepotHallMesh.cs`).

- **Layout (from the code, not measured in game):** 60 x 30 m, 9 m to the roof, at x -130..-70, z -70..-40 (inside the city's Vozovna zone; the city is hidden while inside). Five roller doors in the north wall, one per bay; five bays with parked buses (the catalogue in order; each shows its own body; without one the city bus model stands in scaled in length, and a block without a prefab). Carrier desk with the route and bus screens and a localised sign (`depot.hall.desk`) by the south wall, dispatch window to its east, crew board on the west wall. Pillars, trusses, skylight strips, strip lights, tool racks, barrels, crates, cable reels and tyres; painted bay lines and a dashed lane.
- **Walking:** `DepotHall.Plan` gives the `DepotWorld` (walls plus AABB obstacles for the desk, the dispatch window, every parked bus, pillars and clutter). Host and clients build the same plan from the same catalogue. Doors are closed: nobody walks out.
- **Light:** at most 6 real-time point lights (`MaxLights`), 6 used (five bays and the desk), no shadows. While inside, the weather's sun light, the rain particles, the clouds and the city are switched off and the far plane is 160 m; on leaving (shift start, exit, or the controller destroyed) exactly the previous states are restored. This is local to each screen, nothing goes over the network.
- **Camera:** first person (the default) puts the camera at the walker's eye (floor + 1.62 m), mouse look with the cursor locked while walking and free while a list or the menu is open, pitch clamp +-70, walking relative to the look yaw, near 0.08, FOV 75, your own figure and name tag hidden. Third person is a short chase (6 m back, 3.4 m up) pulled in before walls and obstacles and kept under the roof. `FreeCamera` still lets the screenshots place the camera.
- **Draw calls (assumed from the code, not profiled):** about 20 merged hall meshes plus 4 parked bus models plus text signs.
- **Screenshots:** `depot_arrival`, `depot_first_person` (new), `depot_third_person` (new), `depot_overview` (now an inside corner view), then the lists as before.

Not done: no collision for the camera against parked buses in first person beyond the walker's own obstacles; doors do not open; no baked lighting or reflection probes; no sound; the hall does not change with the day cycle (the outdoors is off); nobody has looked at it with human eyes or profiled it yet.

## Prototype limits (honest list)

- **Not verified by a human**, not with two computers (only two game instances over loopback in one process, and the automated net check), **not with a gamepad** (pad buttons are wired the same way as the existing menu but untested).
- The bus bodies are candidates the owner has not approved, placeholder art elsewhere, no depot sound, no animation beyond the passenger rig's walk/idle, no jump or interaction with the parked buses.
- One road line only (see above); lines 2 and 3 are cuts of it.
- After a shift there is no return to the depot in a network session (the session goes on to results as before; `ReturnToLobby` would re-enter the depot automatically but is not wired to a button). Alone, the pause menu has "Back to the depot".
- A client that joins while the host is already in a shift is refused as before.
- Players cannot yet be told apart in the yard beyond the name tag and ring colour; no emotes, no ping.
- The depot UI strings are in en and cs; the Czech is a first draft.
