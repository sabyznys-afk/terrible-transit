# Production Readiness Report

Date: 2026-12-11. Verdict: **early development. A playable demo exists; the game is not ready for release.**
Test runs and task-by-task status: [MASTER_STATUS.md](../MASTER_STATUS.md). This report does not repeat the numbers, so the two cannot disagree.

## Evidence ladder
| Rung | Meaning |
|---|---|
| implemented | code exists |
| integrated | reachable in the demo scene or build |
| automated-tested | a recorded passing run |
| manually tested | a person used it |
| production-approved | the owner accepted it |

| Feature | implemented | integrated | automated-tested | manually tested | approved |
|---|---|---|---|---|---|
| Driving, one route, stops, doors, fares, passengers | yes | yes | yes | no | no |
| Eight stations | yes | yes | yes | no | no |
| Walking crew, roof ladder, luggage straps, first person | yes | yes | yes | no | no |
| Menu, crew room, pause, settings | yes | yes | yes | no | no |
| Results, stars, pay, stages | yes | yes | yes | no | no |
| LAN multiplayer (own UDP) | yes | yes | one PC only | no | no |
| 14.5 m bus, passengers, street art | yes | yes | files and budgets | no | no (candidates) |
| Grab and throw, lurch force on objects, audio and music logic, 3 further routes | yes | **no** | yes | no | no |
| Humanoid ragdoll (`c4f15c2`) | yes | **no** | yes (PhysX, PGS) | no | no |
| Join a running shift, come back after a drop | yes | yes | yes (one PC) | no | no |
| Sound layer with placeholder sounds ([AUDIO.md](AUDIO.md)) | yes | yes | yes (no audio device) | no | no |
| Steam, recorded sound or soundtrack, tutorial, route events, rejoin with the old identity, host migration | **no** | - | - | - | - |

## Not verified
- Two physical computers, a real router, internet play, host loss, a weak PC.
- How it feels with keyboard or gamepad.
- Unity is not built or tested in CI (no self-hosted runner). The repository is public; settle fork permissions before adding one.

## Models, not measurements
- Economy (`Reports/economy_sim_report.md`), bandwidth (`Reports/bandwidth_sim_report.md`), capacity (`Reports/capacity_model.md`): ASSUMED constants.
- Progression numbers: [PROGRESSION_BALANCE.md](PROGRESSION_BALANCE.md).

## Next gates
1. The owner plays the demo (keyboard and gamepad).
2. `Tools/Validation/two_pc.ps1` between two computers.
3. Driver prediction for a joined player (A04).
4. Steam transport spike (A01): needs a Steamworks account and App ID.
5. Do not promise a public release by 8 Jan 2027 (planning estimate, not re-checked).
