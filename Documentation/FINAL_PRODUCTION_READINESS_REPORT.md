# Production Readiness Report

Date: 2026-12-11. Verdict: **early development. A playable demo exists; the game is not ready for release.**
Task-by-task status: [MASTER_STATUS.md](../MASTER_STATUS.md).

## Verified (automated runs on one PC)
| Claim | Evidence |
|---|---|
| Demo scene: one route, 14.5 m bus, eight stations, animated passengers, HUD | PlayMode tests (`DemoShiftTests`, `ProductionBusPlayModeTests`, `PassengerCrowdPlayModeTests`) |
| Host and join over the project's own UDP transport | `NetworkPlayModeTests`, `UdpTransportTests`; `net_smoke.py` pass with eight processes, recorded in commit messages |
| Unity EditMode 568/568, PlayMode 70/71 (B01 benchmark fails) | `Reports/editmode.xml`, `Reports/playmode.xml` (local, git-ignored) |
| Plan consistency, lint, 52 .NET contract tests | `python Tools/Validation/run_all.py` |
| Release build, 40 passengers: 4.53 ms mean frame (MEASURED, i5-12400F, RTX 4060) | `Reports/perf_demo.md` |

## Built, not finished
- Menu and lobby: READY FOR REVIEW, being committed.
- Grab/throw, lurch force, audio and music logic, three of the four routes: code and tests, not in the game.
- Humanoid ragdoll: branch `wip/c02-ragdoll` (PR 2), failing tests.

## Not verified or not there
- Two physical computers, real latency or NAT, host loss, a weak PC.
- Keyboard and gamepad feel: no hands-on playtest recorded.
- No walking crew characters, no sound, no Steam integration.
- No production art asset.
- Unity is not built or tested in CI (no self-hosted runner). The repository is public; settle that before adding one.
- B01 physics benchmark: its result depends on PhysX state (DR-0002, DR-0003). A pass is no evidence the gate is met.

## Models, not measurements
- Economy (`Reports/economy_sim_report.md`): ASSUMED constants; flags slow progression, hard Stars 4/5 and an AFK-farm exploit.
- Bandwidth (`Reports/bandwidth_sim_report.md`): transport overhead ASSUMED; not compared with the demo's real traffic.
- Capacity (`Reports/capacity_model.md`): agent productivity ASSUMED.

## Highest evidence rung
Automated tests passed. Nothing is human verified, RC ready or approved for release.

## Next gates
- Try the demo by hand (keyboard and gamepad).
- Run the network check between two computers.
- Steam transport spike (A01).
- Do not promise a public release by 8 Jan 2027 (planning estimate, not re-checked).
