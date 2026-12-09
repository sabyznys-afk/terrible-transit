# V3 Master Production Plan - Terrible Transit Co

Status of this document: planning, written 2026-12-09 (Day 0). Everything marked ASSUMED is unmeasured. Nothing in the game has been built; the only verified artefacts are the contracts package (compiles and passes 52 plain-.NET tests in a sandbox), the simulators, and the schedule/validation scripts.

## 1. What V3 changes and what it does not
Scope is unchanged: 147 features (132 V2 + 15 V3 process/robustness features) and 133 tasks (111 V2 + 22 new). Nothing was removed or merged away. See `V2_TO_V3_CHANGELOG.md`.

## 2. The honest D30 definition
Day 1 = Thu 10 Dec 2026, Day 30 = Fri 8 Jan 2027.
**Day 30 delivers a Release Candidate build, not a public release.** Reasons:
- Steam requires the store page to be public as "Coming Soon" for at least 2 weeks before release (verified against Steamworks documentation during planning; recheck at submission because Valve changes rules).
- Store page and build reviews take several business days each (Valve states roughly 3-5; the plan assumes 7 to absorb the holiday period).
- Holiday period (24-26 Dec, 1 Jan) slows reviews and removes testers.
Plan: submit the store page for review on about D8 (task I08, Thu 17 Dec). If approved by about D14 and made public as Coming Soon around Mon 28 Dec, the 2-week rule is met around Mon 11 Jan 2027. That makes **about 11-15 Jan 2027 the earliest realistic public release**, after the RC and after the final build review. This is an estimate, not a promise; the release date is an owner decision (OD-08).
Anyone promising "public release by D30" would have to break a Steam rule or ship without review.

## 3. Schedule (computed by `Tools/Validation/schedule_v3.py`)
Gates are the maximum finish of the tasks in their scope, never asserted. Review days skip holidays.
| Gate | Review day | Meaning |
|---|---|---|
| A | Sun 13 Dec (D4) | Spikes decided: transport, physics budget, tooling |
| B | Sun 27 Dec (D18) | Core loop integrated: drive, stations, passengers, basic economy |
| C | Tue 29 Dec (D20) | Systems complete incl. recovery (A15-A18), saves |
| D1 | Thu 31 Dec (D22) | Core content complete |
| D2 | Mon 4 Jan (D26) | Full content complete |
| E | Tue 5 Jan (D27) | Content/feature freeze |
| F | Fri 8 Jan (D30) | RC checklist (J08) |
V2 had Gate B on 24 Dec; actual task dates put it on 25 Dec (C05 plus integration lag), a holiday, so B moved to D18. Critical chain: T001 -> T002 -> J01 -> J12 -> J07b -> J08. Float on the final chain is zero: any slip in clean-machine testing, final regression or the RC checklist moves the RC date.
Full task table: `V3_EXECUTION_BOARD.md`.

## 4. Capacity (model, ASSUMED inputs; `Reports/capacity_model.md`)
- Peak: 53 tasks active on D10. With a duty factor of 0.45 (share of each task window that occupies an agent), 12 concurrent agent slots and productivity multiplier 1.0, demand exceeds capacity on 18 of 30 days. It drops to 11 days at 16 slots, 0 days at 24 slots, and to 7 days at 12 slots if the multiplier is 1.5. **Agent throughput is the largest unmeasured quantity in the plan.** T004 (calibration, D1-D3) must measure it on real tasks before any lane count is trusted.
- Human review: a 4 h/day owner budget is exceeded on most days under the assumption of 0.06 h review per active task-day. Mitigation: batch review (see orchestration bible), reviewer agents with independent verification, owner reviews only gates and playtests.
- Build/CI: no day exceeds 20 runner-hours per runner with 2 runners (M01 provisions the second runner). This depends on a 9-minute build assumption that is unmeasured.
If T004 shows lower throughput, the contingency order is: (1) add agent slots, (2) reorder within float, (3) defer items to post-RC polish in the same scope list, (4) the owner moves the RC date. Cutting scope is not in the contingency list because V3 forbids it; scope pressure is reported as a risk, not hidden.

## 5. Work breakdown by lane
15 lanes: WS-0 orchestration, A net/session, B bus/physics, C interaction, C2 stations, D passengers, E economy/save, E2 events, F UI, F2 localisation, G art/anim, H audio, I Steam/platform, J QA/CI, K content/routes. Lane boundaries and folders: `AI/Registry/lanes.json`. Each lane builds only against frozen interface contracts (TECHNICAL_IMPLEMENTATION_BIBLE).

## 6. Human workload calendar (owner and testers H-1..H-8)
Human tasks are scheduled on non-holiday days only (validated in `schedule_v3.py`, rule R5):
- D1-D3: environment setup with the owner (T005), owner decisions batch (O01).
- Sat 19 Dec (D10): playtest 1, driver feel (O03).
- Wed 23 Dec (D14): playtest 2 plus Steam Deck hardware check (O04).
- Mon 28 Dec (D19): playtest 3, 8 players, cold tutorial test (O05).
- Wed 30 Dec (D21): playtest 4, content wave 1, store page review (O06).
- Mon 4 Jan (D26): playtest 5, freeze candidate (O07).
- Thu 7 Jan (D29): RC smoke on a clean machine (O08).
- 24, 25, 26 Dec and 1 Jan: no human sessions. Agents may run; no human review is assumed.
Whether eight real testers exist and are available on those dates is **unknown**; if fewer, sessions scale down and 8-player coverage relies on bots (J14) plus whatever real hardware is available (risk R-06).

## 7. Resource plan
- Owner PC as primary build/test machine plus a self-hosted GitHub runner (Unity Personal licensing ties activation to a machine/account; verify current licence terms before using it for CI; OD-07).
- Second runner (M01) only if the owner approves cost/hardware. No purchase is made by agents.
- Real multiplayer testing needs at least two Steam-connected PCs (A01 acceptance).

## 8. Definition of done
Evidence ladder: implemented < integrated < automated tests passed < human verified < RC ready < public release approved. `COMPLETE_VERIFICATION_MATRIX.md` tracks each feature; at this moment every feature is NOT STARTED at "none".

## 9. Known weaknesses in this plan (not hidden)
1. Agent productivity multiplier unmeasured (T004).
2. Antigravity capabilities are assumed from the brief and not inspected on this machine.
3. Contracts have not been compiled by Unity (C# 9 / netstandard2.1 constraints were respected, but Unity compile is the real check).
4. Economy progression targets are not met by the model as parameterised (see TECHNICAL bible section on economy): treat tuning as a task, not a finished state.
5. The PC audit, GitHub repo state, installed Unity/Hub versions and Antigravity status are unknown because no folder on the user's computer was connected during planning.
