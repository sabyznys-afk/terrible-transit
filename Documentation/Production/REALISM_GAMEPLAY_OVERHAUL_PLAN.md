# Realism and gameplay overhaul: plan

Branch `agent/phase/realism-physics-gameplay-overhaul`, from `main` at `e110b9a`. Nothing on it is merged into `main`
until the owner has played the build.

Spec: the owner's "Realism & Gameplay Overhaul" directive and its "Repository reality check" addendum (2026-12-30).
The owner's instruction for one phase branch replaces the one-task-per-branch rule in `AGENTS.md` for this work.
The contracts package is not edited.

## 1. Audit of what exists

Classes: **1** usable, **2** incomplete, **3** disconnected, **4** needs improvement, **5** to build, **6** blocked.
Everything here comes from reading code at `e110b9a`, not from playing it.

| Area | Class | What is there | What is missing |
|---|---|---|---|
| Passenger ragdoll (`SkeletonRagdoll`) | 1 | 12 rigidbodies, CharacterJoints, gravity, budgeted | free-spot check on recovery |
| Bus interior collision (`RagdollWorld`) | 2 | floor, ceiling, four walls | seats, poles, rails, door frames, steps, partitions; does not tilt with the drawn bus on the host |
| Bus prefab colliders | 3 | about 70 `UCX_` colliders per bus | destroyed at spawn (`RouteScenery.Spawn`); no poles or rails |
| Balance and fall (`PassengerCrowd`) | 4 | one scalar threshold, 5.35 m/s2 | vector motion, position in bus, support, posture; a city bus brakes at 5.0 so almost nobody can fall |
| Bus motion data | 4 | `Lurch`, `LateralAccel` | sign wrong in reverse; spikes on impact and teleport; no yaw acceleration |
| Pedestrian and crew ground | 4 | constant heights | walkers float 12 cm at junctions, crew sink 15 cm on the pavement, no foot placement |
| Road graph, planner, turn guide | 3 | pure code and tests | nothing in the game calls it |
| Depot preparation | 4 | three 3-second timers that gate departure | no physical action, no effect in the shift |
| Fuel | 2 | burns in `MechanicLogic`, one tank of 100 units | full again every shift, free refills, no price, no gauge for the driver |
| Company economy | 2 | wallet, spend and award | no transaction history |
| Cleaning | 5 | | |
| Inspection | 3 | `BusDamage` with five systems | new every shift, no inspection |
| 36-event director | 3 | full catalogue, deterministic | offline and solo only |
| Passenger incidents (DR-0020) | 2 | eight kinds, synced | no list on screen, fines never charged, nothing serious |
| UI kit and localization | 4 | code-built uGUI, 8 languages | title has up to 14 rows, little motion, plain text cards |
| CI | 4 | `validate` on GitHub, `unity` for a self-hosted runner | checks run one after another; **no runner is registered**, so Unity jobs stay queued |

## 2. Architecture decisions

1. **One collision world.** `RagdollWorld` gains primitive shapes built from the bus layout JSON (seats, solids,
   door frames, headers, steps) plus `poles` and `rails` added to that JSON. No mesh colliders, no second world.
2. **Balance is a pure class** (`RiderBalance`) fed with the rigid-body acceleration at the rider's own place,
   `ax = v*w + a*z - w^2*x`, `az = dv/dt - a*x - w^2*z` (w = yaw rate, a = yaw acceleration). Holding a rail or pole
   raises the limit, standing free lowers it. No random numbers. Careful driving drops nobody; a full-pedal stop or a
   limit corner can drop a rider with no support. This replaces DR-0026's "a full service brake drops nobody".
3. **Ground is analytic** (`StreetGround.Height`), from the same constants that draw the road. No colliders or
   raycasts over the city. Feet are placed with the existing two-bone solver, near the camera only.
4. **Preparation happens at the real bus.** A shift from the depot already starts on foot beside it (DR-0025). The
   fuel dispenser, litter, dirt and inspection points are there. The hall keeps supplies and battery; its fuel timer goes.
5. **Fuel is money.** Tank level is saved per bus, bought by the litre as it flows, so no payment is ever pending.
   Levels, contracts and the demo keep a free full tank so their balance gates do not move. A roadside delivery
   prevents a dead end.
6. **Fuel stops reuse the same dispenser** at a marked stop on the line.
7. **Road graph lines are new entries** at the end of the line list, for free driving first. The host's route seed travels
   in `ShiftStartParams.ShiftSeed`; a route hash travels in the existing sync stamp.
8. **The host owns events, incidents, money and fuel.** All new messages ship in one wire bump (10 to 11).
9. **Serious incidents are night content** with a response chain (calm, dispatch, police, stop, wait). No combat.

## 3. Order, dependencies, priority

Relative priority P1 (first) to P3; size S, M, L, XL. No dates.

| # | Work | Depends on | Priority | Size | Owns |
|---|---|---|---|---|---|
| A | Baseline: compile, tests, build at `e110b9a` | | P1 | S | Reports |
| B1 | Bus interior colliders, balance, recovery, motion fixes | | P1 | XL | `PassengerCrowd`, `RagdollWorld`, `SkeletonRagdoll`, new `BusInterior`, `RiderBalance`, layout JSON |
| B2 | Ground contact, foot placement | | P1 | M | new `StreetGround`, `CityLife`, `CrewFigures`, `FigureRig` |
| C | Fuel, ledger, dispenser, cleaning, inspection | | P1 | XL | `Depot*`, new preparation and ledger files, `DemoShift` fuel |
| CI | Parallel checks, test tiers | | P2 | M | `Tools/`, workflows |
| R | Road graph in the game, navigator, client map | B, C (shared files) | P1 | XL | new `DemoGameScenario`, `FreeRoamHud`, checkpoint, sync stamp |
| E | Director in co-op, serious night incidents | B, C | P2 | L | `DemoGameLive`, `NetExtras`, `DemoGameFx`, `Incidents` |
| D | UI: title, HUD, preparation and event screens, motion | C, E, R | P2 | L | `ShiftHud`, `DepotScreen`, `MenuController`, `MenuView`, `UiMotion` |
| F | Full loop test, performance | all | P1 | M | tests |
| G | Build, screenshots, reports, draft PR | F | P1 | M | docs |

## 4. Risks

| Risk | Effect | Handling |
|---|---|---|
| Ragdolls against many colliders jitter or fly | bad physics, slow frames | primitives only, clamped impulses, soak test, measure with a full bus |
| New fall limits change level balance and old tests | gates fail | keep the balance simulator's rules; change tests only where the owner asked for new behaviour, and record it |
| Route on streets the coach cannot turn | unplayable line | minimum radius per bus, fit check on the built city, refuse the line when none fits |
| Client and host plan different routes | desync | hash check; a mismatch stops the client with a message |
| Fuel money dead end | soft lock | roadside delivery, free emergency reserve at zero balance |
| Save fields | lost company | new fields only, never extend the strict economy and garage blobs |
| Disk: about 20 GB free on C:, 15 GB on D: | builds fail | one extra Unity copy at a time |

## 5. Performance

Ragdoll bodies stay budgeted (40 ragdolls, 12 bones each, only while down). Interior colliders are static children of one
kinematic body. Foot placement only for near, visible figures. Measure with the existing `-ttPerf` probe on the player
build, three runs, normal and full bus, before and after; record in `REALISM_PERFORMANCE_REPORT.md`.

## 6. Multiplayer

Host decides falls' money and rating effects, events, incidents, fuel, cleaning and inspection. Falls themselves are
presentation computed on each machine from the same bus motion, so two screens can differ in detail; this is stated as a
limit. Testing is loopback in one process. Two physical PCs are not covered.

## 7. Testing

| Tier | When | What |
|---|---|---|
| 1 | each change | compile, `run_all.py --tier fast`, EditMode filtered to the touched assembly |
| 2 | each milestone | all of `run_all.py`, full EditMode, PlayMode for the touched systems |
| 3 | release candidate | everything, player build, player smoke, perf probe |
| 4 | nightly | the same as tier 3 once a runner exists |

No test is removed or skipped to make a tier faster. Each run reports counts, time and commit.

## 8. Acceptance

A feature counts only at the level reached: implemented, integrated, automatically tested, seen in a running build,
manually verified (owner only). The phase is done when the loop in the directive's Part 11 runs in the Windows build,
full EditMode and PlayMode have run on the final commit with every failure listed, and the owner has the build and the
checklist. Then stop. No merge.
