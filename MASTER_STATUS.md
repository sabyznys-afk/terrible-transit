# MASTER_STATUS
Snapshot: 2026-12-11, taken with the commit that updates this line (parent `4e3c790`). Evidence ladder per feature: [readiness report](Documentation/FINAL_PRODUCTION_READINESS_REPORT.md). Statuses: NOT STARTED, IN PROGRESS, BLOCKED, READY FOR REVIEW, VERIFIED COMPLETE.
VERIFIED COMPLETE = in the game or build, acceptance met, tests with a recorded passing run, documented. It does not mean a person has tried it: no hands-on playtest is recorded.

## Since this snapshot (2026-12-24, branch `agent/F/F05-integrate-batch-l10n`, local only)
The tables below are the 2026-12-11 snapshot and were not re-verified. **Nothing on this branch has been run in the Unity editor or a build.**

| Checked outside Unity | Result (tests that need the engine are not run) |
|---|---|
| All EditMode assemblies (2026-12-25) | 2458 passed, 0 failed, 195 need Unity, 3 skipped |
| `run_all.py` (2026-12-25) | 69 checks pass; `crew-rig` fails only here for lack of the LFS models and passes on the owner's copies |

Open, known:
- Fixed since, not yet tried in Unity: a client reads why the door reopened, why a driverless bus waits and why the bus jumped back to the road; its results name the stowed cases; a client at the wheel can use back-to-road; a resumed shift keeps stowed cases (checkpoint format 2, so a checkpoint saved by an earlier build is not offered).
- Also fixed, not yet tried in Unity: a client hears a level pass or fail and no star before the host's verdict; a ping from the wheel reaches the whole crew as a text line.
- Pings have no sound and no marker in the world; Steam Voice (the rest of A11) is not started.
- Also fixed, not yet tried in Unity: a client's tutorial no longer sticks at stopping at a stop or at station actions; findings of an independent review of the 25 December commits (wire format is now 6, so older builds are refused).
- Added 25 December, not yet tried in Unity: connected players book the shift into their own company (money, progress, achievements; DR-0011, wire format 7, taken as approved from a short owner reply and revertible as one commit); a VIP passenger who tips (DR-0016, proposal); bus upgrades in the garage (DR-0017, proposal). The stowed-case line is repeated while the results stand.
- Open: a player who drops and rejoins only after the host has ended the shift is not paid. The VIP has no look of their own (a "VIP" text over the head marks them). Tumbling figures are not moved with the bus when it jumps back to the road (they are clamped back inside within 2.4 s). A client driver's tutorial "stop" step waits for a served stop (doors open).
- A resumed shift does not keep which side a damaged tyre pulls to.
- New UI strings in seven languages are not reviewed by a speaker.
- The owner's PC holds uncommitted Steamworks start-up code that is not on this branch; achievements, stats and cloud in it are local only.

## Characters (2026-12-27, branches `agent/G/G07-passenger-characters` and `agent/G/G03-crew-characters`, local only)
G03 and G07 stay IN PROGRESS. Results and open points: [character report](Documentation/Characters/G03_G07_REPORT.md).

## Test evidence
| Check | Result | Where recorded |
|---|---|---|
| `run_all.py` (Python checks + 52 .NET contract tests) | 7/7 PASS on 2026-12-11 | run for this snapshot |
| Unity EditMode | 598 passed, 1 skipped | `Reports/editmode.xml` (this PC only, git-ignored) |
| Unity PlayMode | 100/100 (includes 12 ragdoll tests) | `Reports/playmode.xml` (this PC only, git-ignored; run included the menu work) |
| Eight player processes on one PC: no loss; 10 % loss; 5 % loss with 60 ms delay and 40 ms jitter | pass | commit messages and `Documentation/NETWORKED_DEMO.md`; no report file |
| Demo frame time, i5-12400F + RTX 4060 | MEASURED 4.53 ms mean, 5.17 ms p95 | `Reports/perf_demo.md` |
| GitHub `validate` workflow | passing; Python and contract checks plus secret scan, **no Unity** | GitHub Actions |

## What exists
| Area | Status | Notes |
|---|---|---|
| Demo scene `Game/Assets/Scenes/Demo.unity` + Windows build | IN PROGRESS | One route (Downtown Loop), 14.5 m bus, 8 stations, animated passengers, HUD (English, Czech). Art is candidate, none is production |
| LAN multiplayer (own UDP transport, host decides) | IN PROGRESS | Tested on one PC only, with simulated loss, delay and jitter. `two_pc.ps1` is ready for the two-computer check, which has not been run. Own walking is predicted, the bus is not. A player can join a running shift (boards at a stop or after 6 s) and a dropped player can come back the same way; a kept seat is given to a newcomer when the session is full. After a lost link the menu offers Rejoin (5 minutes): same player id, name and station, automated tests only (2026-12-14). No encryption, host migration or rejoin after closing the game |
| Menu and lobby (F02) | READY FOR REVIEW | `129b60c`; automated tests only, nobody has used it by hand |
| Walking crew (BL-03) | READY FOR REVIEW | Automated tests and eight processes on one PC; not tried by hand. Roof luggage is strapped at the rack. Placeholder figures |
| Results and progression in the demo | IN PROGRESS | Stars, pay, four stages, DR-0006 rule. The results screen shows the three parts and the quality. Provisional numbers; E01 open, E02 not built |
| Sound | IN PROGRESS | Mixer, voice pool, events from the shift and volume settings are in the game; every sound is a generated placeholder; nobody has listened. [AUDIO.md](Documentation/AUDIO.md) |
| Steam (A01) | NOT STARTED | |
| Test on two physical computers; test on a weak PC | NOT STARTED | |
| Unity in CI (J01) | BLOCKED | `unity.yml` needs a self-hosted runner; its 3 runs were cancelled |
| Public release | NOT STARTED | Not approved |

## Tasks (registry: `AI/Registry/state.json`, `done` = VERIFIED COMPLETE)
| Task | Status | Why / what is missing |
|---|---|---|
| T003 contracts | VERIFIED COMPLETE | |
| B02 route follower | VERIFIED COMPLETE | |
| C01 interaction framework | VERIFIED COMPLETE | |
| C04 Clunky Auto | VERIFIED COMPLETE | |
| D01 Rule Card model and evaluator | VERIFIED COMPLETE | The demo builds simple cards in code; the 16 authored cards are not loaded |
| D02 passenger AI | VERIFIED COMPLETE | 40-passenger budget measured in the editor, not in CI |
| D03 boarding flow | VERIFIED COMPLETE | Boarding times are ASSUMED; the 40-passenger scenario is EditMode, not PlayMode |
| L01 string tables and lint | VERIFIED COMPLETE | |
| A02 lobby and join | IN PROGRESS | No Steam transport |
| A09 network emulation | IN PROGRESS | Used by tests only; no overlay in the game |
| B01 physics spike | IN PROGRESS | Benchmark now repeatable and passing (DR-0003); a late slip in a pile remains possible (1 of 72 layouts) |
| B03 lurch force | IN PROGRESS | Not used by the game; no tuning UI |
| B04 body budget | IN PROGRESS | The demo has no loose physics bodies; soak is simulated ticks |
| B05 handling profiles | IN PROGRESS | The demo uses City only |
| C02 grab/throw/ragdoll | IN PROGRESS | Humanoid ragdoll is on `main` (`c4f15c2`), PhysX tests 12/12, **not used by the game yet** (no passenger falls into one, no replication, no bus-interior test). PR 2 (`wip/c02-ragdoll`) is superseded and still open; nothing was deleted |
| C10-C17 eight stations | IN PROGRESS | In the demo and tested; no sound, no hands-on test |
| F01 UI framework | IN PROGRESS | No glyph system or prefab library; navigation reaches players only with the menu |
| H01, H03 audio and music | IN PROGRESS | Logic only |
| K01 route format | IN PROGRESS | Used by the demo; "author a chunk in under 5 minutes" never measured |
| K02, K03 routes | IN PROGRESS | 4 routes pass headless tests; only Route A is in the game |
| K04 Stage 3 routes | NOT STARTED | No Stage 3 chunks. Commit `b36fcf5`, labelled K04, added spawn tables for the 4 existing routes |
| T001 repo setup, T002 Unity project | IN PROGRESS | `main` unprotected; no Unity compile in CI |
| G01, G05, G06 art | IN PROGRESS | Direction and bus layout approved (DR-0004, DR-0005); no asset approved. Megacity expansion 3.0 candidate on `agent/G/G01-visual-renaissance` (e335fb7), not merged |
| J01 CI | BLOCKED | No self-hosted runner |

## Before registering a runner
The repository is **public** and `unity.yml` runs on pull requests. A self-hosted runner on the owner's PC could then run code from a stranger's pull request. Decide first: make the repository private, or restrict workflows from forks.

## Plan
V3 schedule: 133 tasks, 147 features, no errors (`schedule_v3.py --check`). Economy, bandwidth and capacity reports in `Reports/` are MODELS with ASSUMED constants.
