# Autonomous run report (2026-12-09, about 30 minutes, after the first 5-task batch)

All measurements below were observed this session on i5-12400F / Unity 6000.4.0f1 (EditMode, batchmode). Models and placeholders are labelled as such.

## Result
- Unity EditMode: **406/406 passed** (was 53 at the start of task work). un_all.py: 7/7 PASS. .NET contracts: 52/52.
- 26 commits on local main (no remote exists, nothing pushed). Every task ran on its own gent/<lane>/<TASK>-<slug> branch, fast-forward merged.

## Registry state (AI/Registry/state.json)
| task | status |
|---|---|
| A09 | done |
| B01 | in_progress |
| B02 | done |
| B03 | done |
| B04 | done |
| B05 | done |
| C01 | done |
| C02 | in_progress |
| C04 | done |
| D01 | done |
| D02 | done |
| D03 | done |
| F01 | done |
| H01 | done |
| K01 | done |
| K02 | done |
| K03 | done |
| L01 | done |
| T002 | in_progress |
| T003 | done |

`in_progress` = deliberately not marked done: T002 (needs CI), B01 (profiler capture + integration missing), C02 (no PlayMode throw bot).

## Newly completed in this run
A09 network emulation harness, B03 lurch force, K02/K03 four 12-chunk routes + chaos monkey, C02 (partial, logic only), D02 passenger AI (0.0103 ms/step for 40 pax, measured), B04 soak (3 x simulated 1 h, max 60 roots), C04 Clunky Auto, B05 handling profiles, D03 boarding (54.7 s for 40 pax on Clunky Auto, MODEL).

## Real bug found by testing
The K02 chaos monkey found that a NaN `TargetSpeedMps` teleported the bus back to the chunk start. `BusRouteFollower` now sanitises NaN/negative/infinite speed commands (max 50 m/s).

## Honest gaps and caveats
- No CI, no remote, no gh: nothing verified on CI; tasks were claimed with `--ignore-deps` where T001/T002/B01 were only partly done.
- Not built: PlayMode tests (only 1 smoke test exists), profiler captures, UI screens, audio mixer assets, real station behaviours (C10-C17), jitter emulation, spawn tables, collision/nav chunk validation.
- Placeholders awaiting owner/design: Rule Card numbers (D04), handling profile numbers, UI tokens (G01), boarding times.
- D01 commit message says 328 tests; the correct number was 327 (history not rewritten).
- Sculta was NOT installed (unverified download; see conversation).
- `Reports/unity_*.log` are git-ignored local logs.

## Commit log
- 5f7728d BASELINE: initial import of Terrible Transit Co repo
- 859015e ENV01: make run_unity.ps1 wait for Unity and return its real exit code
- 6b6fee2 ENV02: add Unity test asmdef to contracts package (DR-0001)
- 00c7cd2 ENV02: record owner decision - no contracts version bump (DR-0001)
- 8fefdad T002: add URP 17.4.0, NGO 2.10.0, Input System 1.19.0, Localization 1.5.8 to Unity manifest (partial)
- 0a9c41c T002: create and assign URP pipeline asset (UrpSetup editor script)
- 06bba6d T003: mark done - contracts compile and 52 contract tests pass in .NET and Unity EditMode (6000.4.0f1)
- 9174821 C01: interaction framework - IInteractable, InteractionInput, StationCore/StationBase, 8 station stubs
- 97709d9 B01: bus-local physics spike - benchmark for 24/40/60 bodies on a moving kinematic bus (partial)
- 87f3d40 K01: route chunk format v1, YAML parser/baker, RouteSource (IRouteSource) + validator, headless bake tool
- 9e46707 B02: BusRouteFollower (IBusState) drives the 3 sample chunks; accel exported; 10 replays identical
- e8e5919 D01: data-driven Rule Cards (Want/Peeve/Quirk), text schema, parser, evaluator, 16 placeholder archetype cards
- 7f3a314 L01: string tables, ILocalization service with fallback, key/placeholder lint, no-hardcoded-UI-text lint wired into run_all.py
- 95284b7 H01: audio architecture - bus ids, VoiceLimiter (32 voices, priority eviction), voice-chat DuckingController, synthetic loudness render
- 32bcfec F01: UI framework core - design tokens, UiInput (edge-triggered, shared by controller and KBM via IInputService), directional UiNavigator
- 72c767d A09: network emulation harness - measured RTT/loss vs configured (RTT 20-250 ms, loss 0-10 percent), overlay text model
- 2c10591 B03: LurchForce F=-m*k*a_local (k=1.6 default, runtime-tunable 0..4, spike clamp)
- 510c781 K02: Stage 1 routes - 2 routes x 12 chunks (author YAML), validated, baked headless, chaos-monkey test (80 runs); fixes NaN target-speed bug in BusRouteFollower
- 8d81466 C02: grab/carry/throw state machine, throw velocity, ragdoll blend timer, swept wall test (partial)
- b28a5be K03: Stage 2 routes - 2 routes x 12 chunks, validated, baked, chaos-monkey over all 4 routes (160 runs)
- d16aceb D02: passenger AI state machine with tiered simulation (kinematic / Active via IBodyBudget, max 12), mood and boredom from Rule Cards
- 349d8a0 B04: body-budget soak - 3 seeds x simulated 1 h (216,000 ticks) against the production BodyBudget, invariants checked every tick
- 945afbd C04: Clunky Auto verified - all 8 stations run unmanned at 60 percent (+-5), return to it when the operator leaves; crew-of-2 case
- c815c33 B05: 5 bus handling profiles (accel, brake, top speed, lurch k) applied through BusRouteFollower.ApplyProfile
- f2d9c84 D03: boarding/seat/fare flow model (door -> conductor -> seat), efficiency-scaled, capacity and refusal

## Session 2 (2026-12-09)
See Reports/autonomous_development_progress.md. Highlights: C02 done with real PhysX evidence (CCD 0/100 tunnelled vs Discrete 30/100), stations C10-C17 / A02 / H03 / F02 logic layers added and left in_progress, EditMode 464/464, PlayMode 10/10.
