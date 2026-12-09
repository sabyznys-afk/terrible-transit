# V2 to V3 Changelog

Scope policy: nothing from V2 was removed. 132 features and 111 tasks are retained; V3 adds items and corrects dates.

## Corrections to V2 claims

| # | V2 claim / defect | Finding | V3 fix |
|---|---|---|---|
| 1 | 'Script-checked' schedule | Checks were structural only; five gate scopes contradicted task dates, the plan placed work on 24-26 Dec / 1 Jan, and five tasks had <=1 day slack to a dependency | Dependency lag rule R1, computed gates, holiday-aware review days (`schedule_v3.py`) |
| 2 | Public release by D30 | Steam rules (2-week Coming Soon, build review time) make a public release by Fri 8 Jan 2027 infeasible even if everything else is perfect | D30 deliverable redefined as Release Candidate; store page pulled forward (I08, submit ~D8); earliest public date computed in the plan; release is an owner decision |
| 3 | Bandwidth 41.3 KB/s over budget | Used a different overhead model; with explicit overhead and one aggregated datagram/tick the sustained worst case is 35.6 KB/s baseline, 23.1-27.0 with levers | Aggregation rule + levers L1-L4 + analyzer for real S-05 captures; still a MODEL |
| 4 | Interfaces named but unspecified | Threading, ownership, errors, versioning missing | Contracts v1.1.0, compiled and tested (52 tests) |
| 5 | Multiplayer recovery | Only partial coverage | A15-A18, J14 and a machine-readable scenario file |
| 6 | Economy 'balanced' | No simulation | Monte-Carlo sim with cohorts and exploit probes, all constants ASSUMED |
| 7 | Capacity | Agent and human capacity not modelled | `capacity_model.py`; finding: human review need exceeds a 4 h/day owner budget on most days, so review is batched (see AI_AGENT_ORCHESTRATION_BIBLE) |

## Task date changes (original V2 tasks)

| Task | V2 done | V3 done | Reason |
|---|---|---|---|
| A02 | D6 Tue 15 Dec | D7 Wed 16 Dec | R1: finish D6 -> D7 (needs >= 2 integration days after last dependency D5) |
| C05 | D14 Wed 23 Dec | D16 Fri 25 Dec | R1: finish D14 -> D16 (needs >= 2 integration days after last dependency D14) |
| C07 | D25 Sun 03 Jan | D26 Mon 04 Jan | R1: finish D25 -> D26 (needs >= 2 integration days after last dependency D24) |
| C12 | D13 Tue 22 Dec | D14 Wed 23 Dec | R1: finish D13 -> D14 (needs >= 2 integration days after last dependency D12) |
| F04 | D16 Fri 25 Dec | D18 Sun 27 Dec | R1: finish D16 -> D18 (needs >= 2 integration days after last dependency D16) |

## Dependency changes

| Task | Change |
|---|---|
| J07 | R2: deps A14/E10 moved to J07b (they finish after J07's original end; pass 1 verifies matrix/saves/perf on the nightly build) |
| I07 | R3: build review needs the store page submitted first (Steamworks rule) |
| J08 | R3: RC checklist now requires J07b, J12, J13, J10, J11, J14, J15, O08 |

## New tasks (all additive)

| ID | Task | Window | Why |
|---|---|---|---|
| A15 | Simultaneous-interaction arbitration: host-sequenced claims/leases for stations, grab, doors, seats | D6 Tue 15 Dec - D11 Sun 20 Dec | gap found in V2 audit |
| A16 | Partial boarding transaction and late-join consistency: boarding txn log, snapshot+delta, ownership of in-transit passen | D10 Sat 19 Dec - D15 Thu 24 Dec | gap found in V2 audit |
| A17 | Reward idempotency and stale-state rejection: rewardId ledger, state epoch counters, host-authoritative ledgers | D8 Thu 17 Dec - D13 Tue 22 Dec | gap found in V2 audit |
| A18 | Malformed-message handling: EnvelopeValidator in Unity, per-peer strikes/kick, protocol fuzz corpus in CI | D4 Sun 13 Dec - D9 Fri 18 Dec | gap found in V2 audit |
| I08 | Early store page v1: text, screenshots, capsules, placeholder trailer; submit for Steam store review, then Post as Comin | D8 Thu 17 Dec - D14 Wed 23 Dec | gap found in V2 audit |
| J07b | Final regression on freeze build plus fix verification (2/3/4/6/8 players, saves, perf, 40 pax) | D27 Tue 05 Jan - D29 Thu 07 Jan | gap found in V2 audit |
| J09 | Save migration tests: golden fixtures per format version, forward/backward compat, Cloud path kill tests | D12 Mon 21 Dec - D18 Sun 27 Dec | gap found in V2 audit |
| J10 | Independent security review: RPC validation, rate limits, save tampering, telemetry privacy (reviewer agent separate fro | D18 Sun 27 Dec - D24 Sat 02 Jan | gap found in V2 audit |
| J11 | Content consistency validator: cross-references events, VFX, audio, loc keys, rule cards, achievements, cosmetics, route | D8 Thu 17 Dec - D26 Mon 04 Jan | gap found in V2 audit |
| J12 | Clean-machine install/uninstall/first-run test (Windows Sandbox or VM, Steam client only, no dev tools) | D24 Sat 02 Jan - D28 Wed 06 Jan | gap found in V2 audit |
| J13 | Long-session stability: 8 h soak, memory and handle growth, repeated save/load and join/leave cycles | D23 Fri 01 Jan - D28 Wed 06 Jan | gap found in V2 audit |
| J14 | Multiplayer recovery scenario suite: executes scenarios in Tests/Multiplayer/scenarios.json with bots | D12 Mon 21 Dec - D20 Tue 29 Dec | gap found in V2 audit |
| J15 | Accessibility verification: independent run of the full checklist plus Deck legibility script | D18 Sun 27 Dec - D26 Mon 04 Jan | gap found in V2 audit |
| M01 | Build farm expansion: additional Unity build machines or cloud runners + per-worktree Library cache strategy | D3 Sat 12 Dec - D8 Thu 17 Dec | gap found in V2 audit |
| O01 | Owner decision batch 1 (OD-01..OD-08: Stars rule, fare vs crew size, abandon rule, Chaos Dial range, rank names source,  | D1 Thu 10 Dec - D3 Sat 12 Dec | gap found in V2 audit |
| O03 | Playtest session 1 (Sat 19 Dec): driver feel, stations, 4+ friends | D10 Sat 19 Dec - D10 Sat 19 Dec | gap found in V2 audit |
| O04 | Playtest session 2 (Wed 23 Dec) + Steam Deck hardware check (H-6) | D14 Wed 23 Dec - D14 Wed 23 Dec | gap found in V2 audit |
| O05 | Playtest session 3 (Mon 28 Dec): 8 players, tutorial cold-group test, station polish notes | D19 Mon 28 Dec - D19 Mon 28 Dec | gap found in V2 audit |
| O06 | Playtest session 4 (Wed 30 Dec): content wave 1, economy feel, store page review (H-4) | D21 Wed 30 Dec - D21 Wed 30 Dec | gap found in V2 audit |
| O07 | Playtest session 5 (Mon 4 Jan): freeze candidate, Deck final check | D26 Mon 04 Jan - D26 Mon 04 Jan | gap found in V2 audit |
| O08 | Playtest session 6 (Thu 7 Jan): RC smoke on clean machine plus final owner approval inputs | D29 Thu 07 Jan - D29 Thu 07 Jan | gap found in V2 audit |
| T005 | Studio environment and build farm baseline: PC audit, Unity+Hub, git+LFS, gh, self-hosted runner, worktree farm, backups | D1 Thu 10 Dec - D2 Fri 11 Dec | gap found in V2 audit |

## New features (additive)

| ID | Category | Name | Tasks |
|---|---|---|---|
| F-180 | Process | Save migration and forward/backward compatibility fixtures | J09 |
| F-181 | Process | Independent security review of netcode, saves, telemetry | J10 |
| F-182 | Process | Content consistency validation across all content sets | J11 |
| F-183 | Process | Clean-machine install, first-run and uninstall | J12 |
| F-184 | Process | Long-session (8 h) stability and leak detection | J13 |
| F-185 | Net | Multiplayer recovery scenario suite | J14 |
| F-186 | UI | Accessibility independent verification | J15 |
| F-187 | Net | Simultaneous-interaction arbitration | A15 |
| F-188 | Net | Partial boarding and late-join consistency | A16 |
| F-189 | Net | Reward idempotency and stale-state rejection | A17 |
| F-190 | Net | Malformed-message handling and protocol fuzzing | A18 |
| F-191 | Process | Studio environment, build farm and worktree infrastructure | T005, M01 |
| F-192 | Process | Owner decisions and human playtest/review calendar | O01, O03, O04, O05, O06, O07, O08 |
| F-193 | Platform | Early store page and Coming Soon (14-day Steam rule) | I08 |
| F-194 | Process | Final regression on freeze build and fix verification | J07b |