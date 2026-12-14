# Autonomous development progress (resume file)

Branch: main (local only, no remote) | HEAD at start of this section: 512652d | Unity 6000.4.0f1 | host i5-12400F

## Test evidence this session (all executed)
- EditMode: **464/464** passed (was 406). PlayMode: **10/10** passed (first real-PhysX run). run_all.py 7/7. .NET contracts 52/52.

## Registry (AI/Registry/state.json)
| task | status |
|---|---|
| A02 | in_progress |
| A09 | done |
| B01 | in_progress |
| B02 | done |
| B03 | done |
| B04 | done |
| B05 | done |
| C01 | done |
| C02 | done |
| C04 | done |
| C10 | in_progress |
| C11 | in_progress |
| C12 | in_progress |
| C13 | in_progress |
| C14 | in_progress |
| C15 | in_progress |
| C16 | in_progress |
| C17 | in_progress |
| D01 | done |
| D02 | done |
| D03 | done |
| F01 | done |
| F02 | in_progress |
| H01 | done |
| H03 | in_progress |
| K01 | done |
| K02 | done |
| K03 | done |
| L01 | done |
| T002 | in_progress |
| T003 | done |

Dependencies this session were respected (no --ignore-deps): C10-C17 (C01,B02,D01,D03 done), A02 (T003,A09), H03 (H01), F02 (F01,L01), C02 and the earlier tasks used deps already done. Caveat: tasks claimed earlier with --ignore-deps are listed in autonomous_run_report.md.

## Completed this session
- **C02 done**: 10 PlayMode PhysX tests. MEASURED: 100 throws at a 5 cm wall, ContinuousDynamic -> 0 tunnelled, Discrete -> 30/100 tunnelled. Friction on a decelerating platform grips up to ~9 m/s2, slips from 15 m/s2. Ragdoll is a capsule stand-in (no humanoid rig yet).

## In progress (logic exists, acceptance NOT met)
- **C10-C17** stations: 8 distinct logic cores + 25 tests (driver, navigator, conductor, door, mechanic, roof, entertainer, supervisor). Missing: scenes/prefabs, wiring to StationBase/bus/passengers, HUD+audio feedback, PlayMode tests, playtest. All numbers PLACEHOLDER.
- **A02** lobby: SessionService on ITransportAdapter, 19 tests on LoopbackTransport (8 players, 9th refused, version mismatch, kick, leave, host loss, timeout->token->rejoin identity, hostile packets, rate limit). Missing: Steam/UTP transport swap, host migration, lobby UI, late-join snapshot.
- **H03** adaptive music: MusicDirector (chaos layers, bar-quantised crossfade, missing-clip fallback), 6 tests, caught a crossfade-restart bug. Missing: all music assets, AudioMixer asset, AudioSource binding.
- **F02** menus: MenuFlow 10 screens controller-navigable, 7 tests, 17 loc keys en+cs. Missing: Unity UI scenes, real controls on Garage/Settings, link to SessionService.
- **T002, B01** unchanged: no CI; no profiler capture.

## Blocked / needs owner
- T002/J01 CI: needs a GitHub remote + runner (outward-facing, not done). C: drive space. Sculta not installed.

## Tuning list (values that are placeholders)
Station constants in StationLogic.cs, handling profiles, boarding times, music thresholds (0/.25/.5/.75), Rule Cards, UI tokens.

## Exact next task
1. C10 Driver: bind DriverLogic to BusRouteFollower + HandlingProfiles in an integration EditMode test, then a PlayMode scene test.
2. A02: lobby <-> MenuFlow wiring test (SessionService events drive MenuFlow screens).
3. B01 profiler capture via unityMCP manage_profiler (needs editor open) or headless -profiler-log-file.
4. E01 economy port, K-lane spawn tables + chunk collision validator, D04 archetype behaviours.
---
## Session 3 (2026-12-09) - C10 integration
- **C10** (in_progress): DrivingController wires DriverLogic -> BusRouteFollower through HandlingProfile (no second controller); lateral steering inside the lane (+-1.5 m, rate from profile); stale/invalid command (>0.5 s, NaN, invalid) degrades to Clunky Auto; BusDriveBehaviour hosts it in FixedUpdate; DriverStation.Efficiency selects manned/auto. Tests: EditMode 475/475, PlayMode 17/17 (7 new real-scene tests). MEASURED (sim, 60 Hz): 0->15 m/s 4.4/5.8/6.8/7.9/7.5 s, 15->0 m 18/22/25/28/31, top 25/22/28/33/20 m/s, lane steer 0.95-1.9 s for Minibus/City/Regional/Highway/Party. Found+fixed: DriverLogic speeding counter rounded to 0 each step. Missing for done: player input binding (IInputService), Driver HUD, cockpit prefab, audio, playtest. Steering is lane offset on rails.
- Parallel agents (worktrees, one Unity each) launched for A02 bridge, K04 spawn validator, D04 archetypes, B01 profiler; their results are merged only after I check them.

---
## Session 3 end state (usage limit reached)
- In main and verified in Unity: C10 core integration (EditMode 475 / PlayMode 17), K04 spawn validator (511), D04 archetype behaviours (534), A02 SessionMenuBridge (545/545 EditMode).
- Delivered by agents, NOT yet merged or run in Unity (one Unity at a time, parallel Unity instances hang): worktree-agent-aad4d678d0de54c71 (C10 input/HUD/cockpit; merge conflicts in en.txt/cs.txt - keep both appended blocks), worktree-agent-ad14898a894c290ee (C02 humanoid ragdoll, never compiled), worktree-agent-aa04da15fdbea3b93 (B01 profiler benchmarks + Tools/Build/b01_report.py, nothing measured).
- Next: merge those 3 branches one by one, run editmode+playmode after each, fix compile/test failures, then run b01_report.py. Registry: C10, A02, C02, B01 stay in_progress.

---
## Session 2026-12-14 - rejoin and suitcase hits
- **A02 rejoin** (54a3aeb): after a lost link a player can return within 5 minutes with the same identity and station. EditMode 603/604 (1 skipped), PlayMode 157/157, Windows build, 8-process net smoke clean and lossy.
- **C02 suitcase hits:** a thrown case knocks passengers over, host-decided and replicated. EditMode 603/604 (1 skipped), PlayMode 160/160, Windows build, run_all 7/7, 8-process net smoke clean (own-move median 83 ms) and with 5 % loss + 60 ms delay + 40 ms jitter (median 269 ms).
- NOT verified for either: playing by hand, two computers. Speeds, reach and mood cost of a suitcase hit are guesses.
