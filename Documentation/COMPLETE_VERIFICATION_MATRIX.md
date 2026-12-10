# Complete Verification Matrix

All 147 features (132 V2 + 15 V3). Every row starts at status NOT STARTED: no evidence level has been reached for any feature, and none is claimed.

Evidence ladder (a feature is only as done as the highest rung with recorded evidence): implemented < integrated < automated tests passed < human verified < RC ready < public release approved.

Each feature maps to implementing tasks. Verification method is taken from the tasks' own verification column; a feature with no task is a defect and is reported below.

| Feature | Category | Name | Tasks | Last task done | Verification method | Highest evidence | Status |
|---|---|---|---|---|---|---|---|
| F-001 | Sim | Bus kinematic route following along authored corridors | B02 | D6 Tue 15 Dec | Deterministic replay of 10 runs equal within 1 cm | none | NOT STARTED |
| F-002 | Sim | Bus-local reference frame for players/objects/passengers | B01, A03 | D9 Fri 18 Dec | Net harness at RTT 100/150; Unity profiler capture committed; batchmode benchmark | none | NOT STARTED |
| F-003 | Sim | Lurch force F=-m*k*a_local (k=1.6) | B03 | D7 Wed 16 Dec | Scripted run with recorded object trajectories | none | NOT STARTED |
| F-004 | Sim | Weight shift affecting handling | B03, B05 | D14 Wed 23 Dec | Handling test run; Scripted run with recorded object trajectories | none | NOT STARTED |
| F-005 | Sim | Body budget: 60 dynamic roots (12 active passenger, 40 loose, 8 carry proxies) | B04 | D10 Sat 19 Dec | Runtime assertion + soak | none | NOT STARTED |
| F-006 | Sim | Route chunks 150 m: 12 (Slice/Demo), 36 (EA), 56 (1.0) | K01, K02, K03, K04, K05, G06 | D24 Sat 02 Jan | Chaos-monkey; Chaos-monkey completes route; Chunk validator (collision, nav, budget); Generate 3 sample chunks headless | none | NOT STARTED |
| F-007 | Sim | Bus handling profiles for 5 buses | B05 | D14 Wed 23 Dec | Handling test run | none | NOT STARTED |
| F-008 | Sim | Bus damage states and mechanical failures | B06, G04 | D15 Thu 24 Dec | Asset budget linter; Failure test | none | NOT STARTED |
| F-010 | Net | Steam lobbies, invites, join | A02, A01 | D7 Wed 16 Dec | 2+ real PCs over Steam; soak log; pass criteria in Architecture S-01; Same test suite on both transports | none | NOT STARTED |
| F-011 | Net | Steam transport with relay (SDR/P2P) | A01 | D4 Sun 13 Dec | 2+ real PCs over Steam; soak log; pass criteria in Architecture S-01 | none | NOT STARTED |
| F-012 | Net | Host-authoritative listen server, 2-8 players | A02, A03 | D9 Fri 18 Dec | Net harness at RTT 100/150; Same test suite on both transports | none | NOT STARTED |
| F-013 | Net | Owner-authoritative player movement in bus frame with host validation | A03 | D9 Fri 18 Dec | Net harness at RTT 100/150 | none | NOT STARTED |
| F-014 | Net | Bus replication and driver prediction | A04 | D10 Sat 19 Dec | Automated driving bot + 6 human raters | none | NOT STARTED |
| F-015 | Net | Loose-object replication | A05 | D12 Mon 21 Dec | 8-bot throw spam | none | NOT STARTED |
| F-016 | Net | Grab/throw intent with host-validated impulse | A05, C02 | D12 Mon 21 Dec | 8-bot throw spam; PlayMode throw bot | none | NOT STARTED |
| F-017 | Net | Cosmetic client ragdolls with root reconciliation | C02, A05 | D12 Mon 21 Dec | 8-bot throw spam; PlayMode throw bot | none | NOT STARTED |
| F-018 | Net | Tiered passenger replication | A06, A10 | D18 Sun 27 Dec | Bandwidth capture (S-05); S-05 capture | none | NOT STARTED |
| F-019 | Net | Reconnect/rejoin token (5 min) | A07 | D14 Wed 23 Dec | Forced-disconnect automation | none | NOT STARTED |
| F-020 | Net | Late join at stops | A07 | D14 Wed 23 Dec | Forced-disconnect automation | none | NOT STARTED |
| F-021 | Net | Host-loss recovery with checkpoint mirror | A08, E06 | D16 Fri 25 Dec | Host-kill automation; Kill-during-write automation (S-10) | none | NOT STARTED |
| F-022 | Net | Steam Voice | A11 | D16 Fri 25 Dec | 8-bot + human test | none | NOT STARTED |
| F-023 | Net | Ping wheel (8 pings) | A11, F03 | D16 Fri 25 Dec | 8-bot + human test; Legibility script + review | none | NOT STARTED |
| F-024 | Net | Anti-grief: kick, vote-kick, mute, throw clamps, rate limits | A12 | D20 Tue 29 Dec | Adversarial test suite | none | NOT STARTED |
| F-025 | Net | Net diagnostics overlay and Copy diagnostics | A09 | D5 Mon 14 Dec | Measured packet stats match configured within 10 percent | none | NOT STARTED |
| F-026 | Net | Version handshake | A02 | D7 Wed 16 Dec | Same test suite on both transports | none | NOT STARTED |
| F-027 | Net | Desync detection and resync | A13 | D22 Thu 31 Dec | Soak | none | NOT STARTED |
| F-028 | Net | Bandwidth budget <=40 KB/s p95 | A10 | D18 Sun 27 Dec | S-05 capture | none | IN PROGRESS (tooling) |
| F-030 | Stations | Driver station | C10 | D10 Sat 19 Dec | Station PlayMode test + manual | none | NOT STARTED |
| F-031 | Stations | Navigator station | C11 | D10 Sat 19 Dec | Station test | none | NOT STARTED |
| F-032 | Stations | Conductor station | C12 | D14 Wed 23 Dec | Station test | none | NOT STARTED |
| F-033 | Stations | Door Operator station | C13 | D10 Sat 19 Dec | Station test | none | NOT STARTED |
| F-034 | Stations | Mechanic station | C14, B06 | D15 Thu 24 Dec | Failure test; Station test | none | NOT STARTED |
| F-035 | Stations | Roof Operator station (light S1, full S2+) | C15 | D11 Sun 20 Dec | Station test | none | NOT STARTED |
| F-036 | Stations | Entertainer station | C16 | D11 Sun 20 Dec | Station test | none | NOT STARTED |
| F-037 | Stations | Supervisor station + Rule Card adjudication | C17 | D11 Sun 20 Dec | Station test | none | NOT STARTED |
| F-038 | Stations | Clunky Auto (60 percent) | C04 | D10 Sat 19 Dec | Measured throughput vs manned | none | NOT STARTED |
| F-039 | Stations | Assignment/swap/double-hatting matrix 2-8 | C05 | D16 Fri 25 Dec | Automated test per player count | none | NOT STARTED |
| F-040 | Stations | Hot-Seat challenge (station swap pays Stamps) | C05 | D16 Fri 25 Dec | Automated test per player count | none | NOT STARTED |
| F-050 | Passengers | Rule Cards (Want/Peeve/Quirk) | D01 | D5 Mon 14 Dec | Unit tests: 200+ rule evaluation cases | none | NOT STARTED |
| F-051 | Passengers | Passenger AI states | D02 | D8 Thu 17 Dec | Profiler benchmark in CI | none | NOT STARTED |
| F-052 | Passengers | Tiered simulation (12 active) | D02, B04 | D10 Sat 19 Dec | Profiler benchmark in CI; Runtime assertion + soak | none | NOT STARTED |
| F-053 | Passengers | Boarding, seating, fares | D03 | D12 Mon 21 Dec | PlayMode scenario | none | NOT STARTED |
| F-054 | Passengers | Mood/Boredom/Needs | D06 | D22 Thu 31 Dec | Rule tests | none | NOT STARTED |
| F-055 | Passengers | Archetype 1 Carl | D04a | D12 Mon 21 Dec | Rule tests | none | NOT STARTED |
| F-056 | Passengers | Archetype 2 Gertrude | D04a | D12 Mon 21 Dec | Rule tests | none | NOT STARTED |
| F-057 | Passengers | Archetype 3 Zed | D04a | D12 Mon 21 Dec | Rule tests | none | NOT STARTED |
| F-058 | Passengers | Archetype 4 Brad | D04a | D12 Mon 21 Dec | Rule tests | none | NOT STARTED |
| F-059 | Passengers | Archetype 5 Stan | D04b | D15 Thu 24 Dec | Rule tests | none | NOT STARTED |
| F-060 | Passengers | Archetype 6 Sally | D04b | D15 Thu 24 Dec | Rule tests | none | NOT STARTED |
| F-061 | Passengers | Archetype 7 Chad | D04b | D15 Thu 24 Dec | Rule tests | none | NOT STARTED |
| F-062 | Passengers | Archetype 8 Karen | D04b | D15 Thu 24 Dec | Rule tests | none | NOT STARTED |
| F-063 | Passengers | Archetype 9 Ron and Rhonda (pair) | D04c | D20 Tue 29 Dec | Rule tests | none | NOT STARTED |
| F-064 | Passengers | Archetype 10 Tina | D04c | D20 Tue 29 Dec | Rule tests | none | NOT STARTED |
| F-065 | Passengers | Archetype 11 Ian | D04c | D20 Tue 29 Dec | Rule tests | none | NOT STARTED |
| F-066 | Passengers | Archetype 12 Sid | D04c | D20 Tue 29 Dec | Rule tests | none | NOT STARTED |
| F-067 | Passengers | Archetypes 13-16 Rita, Pete, Frank, Cathy (post-launch lane) | D05 | D26 Mon 04 Jan | Rule tests | none | NOT STARTED |
| F-070 | Events | Event Director (pacing, determinism, Chaos Dial, Friendly Force) | E03 | D10 Sat 19 Dec | Determinism test x1000 seeds | none | NOT STARTED |
| F-071 | Events | Events 1-9 | E04a | D14 Wed 23 Dec | Event test matrix | none | NOT STARTED |
| F-072 | Events | Events 10-18 | E04b | D17 Sat 26 Dec | Event test matrix | none | NOT STARTED |
| F-073 | Events | Events 19-27 | E04c | D20 Tue 29 Dec | Event test matrix | none | NOT STARTED |
| F-074 | Events | Events 28-36 (24 EA, 36 at 1.0) | E04d | D22 Thu 31 Dec | Event test matrix | none | NOT STARTED |
| F-075 | Events | Seasonal events (post-launch) | E04d | D22 Thu 31 Dec | Event test matrix | none | NOT STARTED |
| F-076 | Events | Tow and Fine | E09 | D15 Thu 24 Dec | Chaos-monkey 1000 shifts | none | NOT STARTED |
| F-077 | Events | Walk-of-Shame scooter | E09 | D15 Thu 24 Dec | Chaos-monkey 1000 shifts | none | NOT STARTED |
| F-078 | Events | Rest stops | E09 | D15 Thu 24 Dec | Chaos-monkey 1000 shifts | none | NOT STARTED |
| F-079 | Events | Night quiet mode | E09 | D15 Thu 24 Dec | Chaos-monkey 1000 shifts | none | NOT STARTED |
| F-080 | Events | Needs Board | E09, F03 | D15 Thu 24 Dec | Chaos-monkey 1000 shifts; Legibility script + review | none | NOT STARTED |
| F-081 | Events | Chaos Dial | E03, F02 | D10 Sat 19 Dec | Determinism test x1000 seeds; Scripted UI-flow test | none | NOT STARTED |
| F-082 | Events | Friendly Force assist | E03 | D10 Sat 19 Dec | Determinism test x1000 seeds | none | NOT STARTED |
| F-090 | Economy | Three currencies (Cash, Reputation, Chaos Stamps) | E02 | D8 Thu 17 Dec | Property-based tests | none | NOT STARTED |
| F-091 | Economy | Chaos Bonus cap 35 percent, 100/50/25 diminishing | E02 | D8 Thu 17 Dec | Property-based tests | none | NOT STARTED |
| F-092 | Economy | Stars rolling average | E02, E01 | D8 Thu 17 Dec | Property-based tests; Sim run in CI; failing gate prints table | none | IN PROGRESS (tooling) |
| F-093 | Economy | Ranks 1-10 | E05 | D12 Mon 21 Dec | Table-driven tests | none | NOT STARTED |
| F-094 | Economy | Stage gates 1-5 | E05 | D12 Mon 21 Dec | Table-driven tests | none | NOT STARTED |
| F-095 | Economy | Garage/shop and bus purchase | E05, F02 | D12 Mon 21 Dec | Scripted UI-flow test; Table-driven tests | none | NOT STARTED |
| F-096 | Economy | Contracts tiers 1, 2, endgame | E05, K06 | D27 Tue 05 Jan | Property tests; Table-driven tests | none | NOT STARTED |
| F-097 | Economy | Cosmetics 60 and 8 emotes (30 at EA) | G09, C07 | D26 Mon 04 Jan | Cosmetic validator; Save test | none | NOT STARTED |
| F-098 | Economy | Achievements 30 EA / 50 1.0 | E08 | D18 Sun 27 Dec | Test-mode trigger of all 50 | none | NOT STARTED |
| F-099 | Economy | Company save, mirror, migration | E06 | D8 Thu 17 Dec | Kill-during-write automation (S-10) | none | NOT STARTED |
| F-100 | Economy | Profile save and Steam Cloud with conflict dialog | E07 | D16 Fri 25 Dec | Two-machine conflict test | none | NOT STARTED |
| F-101 | Economy | Economy balance (stage durations) | E01, E10 | D26 Mon 04 Jan | Sim + playtest; Sim run in CI; failing gate prints table | none | IN PROGRESS (tooling) |
| F-110 | Vehicles | Minibus (10 seats) | G04, B05 | D14 Wed 23 Dec | Asset budget linter; Handling test run | none | NOT STARTED |
| F-111 | Vehicles | City Bus (24) | G05, B05 | D14 Wed 23 Dec | Handling test run; Linter + visual review | none | NOT STARTED |
| F-112 | Vehicles | Regional Coach (32) | G10, B05 | D16 Fri 25 Dec | Handling test run; Linter | none | NOT STARTED |
| F-113 | Vehicles | Highway Coach (40) | G11, B05 | D18 Sun 27 Dec | Handling test run; Linter | none | NOT STARTED |
| F-114 | Vehicles | Party Bus (post-launch lane) | G12, B05 | D24 Sat 02 Jan | Handling test run; Linter | none | NOT STARTED |
| F-115 | Vehicles | Player customization and emotes | C07, G09 | D26 Mon 04 Jan | Cosmetic validator; Save test | none | NOT STARTED |
| F-120 | Content | Stage 1 routes | K02 | D10 Sat 19 Dec | Chaos-monkey completes route | none | NOT STARTED |
| F-121 | Content | Stage 2 routes | K03 | D16 Fri 25 Dec | Chaos-monkey | none | NOT STARTED |
| F-122 | Content | Stage 3 routes | K04 | D20 Tue 29 Dec | Chaos-monkey | none | NOT STARTED |
| F-123 | Content | Stage 4 intercity routes | K05 | D24 Sat 02 Jan | Chaos-monkey | none | NOT STARTED |
| F-124 | Content | Stage 5 open contracts | K06 | D27 Tue 05 Jan | Property tests | none | NOT STARTED |
| F-125 | Content | Coast region pack (post-launch) | K05 | D24 Sat 02 Jan | Chaos-monkey | none | NOT STARTED |
| F-126 | Content | Public demo build | K08 | D26 Mon 04 Jan | Playthrough bot | none | NOT STARTED |
| F-130 | UI | Menu architecture | F02, F01 | D10 Sat 19 Dec | PlayMode navigation tests; Scripted UI-flow test | none | NOT STARTED |
| F-131 | UI | HUD per station | F03 | D14 Wed 23 Dec | Legibility script + review | none | NOT STARTED |
| F-132 | UI | Results screen / Incident Report card | F02 | D10 Sat 19 Dec | Scripted UI-flow test | none | NOT STARTED |
| F-133 | UI | Onboarding/tutorial | F04 | D18 Sun 27 Dec | Human test H-5 | none | NOT STARTED |
| F-134 | UI | Settings (controls, audio, video, language, privacy) | F02 | D10 Sat 19 Dec | Scripted UI-flow test | none | NOT STARTED |
| F-135 | UI | Controller navigation and glyphs | F01, F07 | D24 Sat 02 Jan | Legibility script + Deck H-6; PlayMode navigation tests | none | NOT STARTED |
| F-136 | UI | Accessibility and remapping | F05 | D14 Wed 23 Dec | Checklist run | none | NOT STARTED |
| F-137 | UI | Localization pipeline | L01 | D6 Tue 15 Dec | CI lint job | none | NOT STARTED |
| F-138 | UI | Six languages FR DE ES PT-BR ZH-Hans RU | F06, F08 | D27 Tue 05 Jan | Overflow screenshot diff; Reviewer reports H-7 | none | NOT STARTED |
| F-140 | Audio | Audio architecture and ducking | H01 | D6 Tue 15 Dec | Automated loudness render of test scene | none | NOT STARTED |
| F-141 | Audio | Music (3 regions, garage, results, adaptive) | H03 | D20 Tue 29 Dec | Automated layer-trigger test | none | NOT STARTED |
| F-142 | Audio | SFX (~350) | H02 | D20 Tue 29 Dec | Coverage script maps action IDs to sounds | none | NOT STARTED |
| F-143 | Audio | Passenger barks | H04 | D18 Sun 27 Dec | Coverage script | none | NOT STARTED |
| F-144 | Audio | Mix and loudness | H05 | D26 Mon 04 Jan | Automated loudness render | none | NOT STARTED |
| F-150 | Visual | Toybox Transit style bible | G01 | D3 Sat 12 Dec | Visual diff against reference; owner sign-off | none | NOT STARTED |
| F-151 | Visual | Shader/comic FX kit and lighting | G02 | D6 Tue 15 Dec | Automated frame-time capture | none | NOT STARTED |
| F-152 | Visual | VFX library | G08 | D22 Thu 31 Dec | Event-VFX coverage script | none | NOT STARTED |
| F-153 | Visual | Character rig and animation set | G03 | D8 Thu 17 Dec | Import validation script | none | NOT STARTED |
| F-154 | Visual | Passenger variants | G07, D05 | D26 Mon 04 Jan | Rule tests; Silhouette test + anim import validator | none | NOT STARTED |
| F-155 | Visual | Environment kits and dressing | G06 | D24 Sat 02 Jan | Chunk validator (collision, nav, budget) | none | NOT STARTED |
| F-160 | Platform | Steam integration: rich presence, Input, overlay | I02, I03 | D16 Fri 25 Dec | Controller-only automated run + real Deck H-6; Integration test with real AppID | none | NOT STARTED |
| F-161 | Platform | Steam Timeline markers | I02 | D10 Sat 19 Dec | Integration test with real AppID | none | NOT STARTED |
| F-162 | Platform | Steam Deck compatibility | I03, F07 | D24 Sat 02 Jan | Controller-only automated run + real Deck H-6; Legibility script + Deck H-6 | none | NOT STARTED |
| F-163 | Platform | Steam Playtest and demo apps | I04 | D18 Sun 27 Dec | SteamCMD + access test | none | NOT STARTED |
| F-164 | Platform | Store page, trailer capture, capsules, AI disclosure | I06 | D22 Thu 31 Dec | Review H-4 | none | NOT STARTED |
| F-165 | Platform | Privacy/GDPR, telemetry opt-in, crash reporting | I05 | D20 Tue 29 Dec | Policy checklist + network capture | none | NOT STARTED |
| F-166 | Platform | AI-asset licence log | G13 | D27 Tue 05 Jan | Log lint | none | NOT STARTED |
| F-167 | Platform | Replay alternative: ghost-cam ring buffer | A14 | D26 Mon 04 Jan | Stress soak | none | NOT STARTED |
| F-170 | Process | CI/CD, builds, merge queue | J01, T001 | D3 Sat 12 Dec | CI lint job passes on empty project; Intentional-break PR is blocked | none | NOT STARTED |
| F-171 | Process | Backup and restore drills | T001 | D1 Thu 10 Dec | CI lint job passes on empty project | none | NOT STARTED |
| F-172 | Process | Asset naming/versioning lint | T001 | D1 Thu 10 Dec | CI lint job passes on empty project | none | NOT STARTED |
| F-173 | Process | Performance budgets and nightly benchmark | J05, B07 | D30 Fri 08 Jan | Benchmark; Intentional-regression test | none | NOT STARTED |
| F-174 | Process | QA matrix (2/3/4/6/8, net, saves) | J04, J07 | D27 Tue 05 Jan | Matrix report; Report vs QA doc thresholds | none | NOT STARTED |
| F-175 | Process | No-softlock chaos-monkey | J06 | D20 Tue 29 Dec | Bot report | none | NOT STARTED |
| F-176 | Process | Release candidate and Steam build submission | I07, J08 | D30 Fri 08 Jan | Checklist signed; SteamCMD + partner portal | none | NOT STARTED |
| F-177 | Process | Integration contracts, calibration, harness, soak bots, Steamworks app | T002, T003, T004, J02, J03, C01, I01 | D10 Sat 19 Dec | Compare planned vs measured; reschedule if <50 percent; Contract test suite green; no lane references another lane's implement; Contract tests + PlayMode smoke; | none | NOT STARTED |
| F-178 | Process | Performance at 40 passengers and physics stress | A14, D07, B08 | D26 Mon 04 Jan | Benchmark; Stress soak | none | NOT STARTED |
| F-179 | Stations | Station polish and balance hooks | C06 | D18 Sun 27 Dec | Human test H-5 | none | NOT STARTED |
| F-180 | Process | Save migration and forward/backward compatibility fixtures | J09 | D18 Sun 27 Dec | Fixture job in nightly | none | NOT STARTED |
| F-181 | Process | Independent security review of netcode, saves, telemetry | J10 | D24 Sat 02 Jan | Report + re-test | none | NOT STARTED |
| F-182 | Process | Content consistency validation across all content sets | J11 | D26 Mon 04 Jan | CI job on every content PR | none | NOT STARTED |
| F-183 | Process | Clean-machine install, first-run and uninstall | J12 | D28 Wed 06 Jan | Scripted run + O08 human check | none | NOT STARTED |
| F-184 | Process | Long-session (8 h) stability and leak detection | J13 | D28 Wed 06 Jan | Soak log | none | NOT STARTED |
| F-185 | Net | Multiplayer recovery scenario suite | J14 | D20 Tue 29 Dec | Nightly job | none | NOT STARTED |
| F-186 | UI | Accessibility independent verification | J15 | D26 Mon 04 Jan | Independent agent + human spot check | none | NOT STARTED |
| F-187 | Net | Simultaneous-interaction arbitration | A15 | D11 Sun 20 Dec | Net harness at RTT 0/100/200 | none | NOT STARTED |
| F-188 | Net | Partial boarding and late-join consistency | A16 | D15 Thu 24 Dec | Scenario suite (J14) | none | NOT STARTED |
| F-189 | Net | Reward idempotency and stale-state rejection | A17 | D13 Tue 22 Dec | Adversarial suite + rejoin tests | none | NOT STARTED |
| F-190 | Net | Malformed-message handling and protocol fuzzing | A18 | D9 Fri 18 Dec | Fuzz job + adversarial RPC tests | none | NOT STARTED |
| F-191 | Process | Studio environment, build farm and worktree infrastructure | T005, M01 | D8 Thu 17 Dec | Queue metrics over 24 h; Script output committed to Reports/ | none | NOT STARTED |
| F-192 | Process | Owner decisions and human playtest/review calendar | O01, O03, O04, O05, O06, O07, O08 | D29 Thu 07 Jan | Decision records exist; Session report | none | NOT STARTED |
| F-193 | Platform | Early store page and Coming Soon (14-day Steam rule) | I08 | D14 Wed 23 Dec | Steamworks checklist + review state | none | NOT STARTED |
| F-194 | Process | Final regression on freeze build and fix verification | J07b | D29 Thu 07 Jan | Report vs QA doc thresholds | none | NOT STARTED |

## Traceability check

Features with no implementing task: none
Features referencing unknown task IDs: none
Tasks that implement no feature (support/process tasks, expected for infrastructure): 0 - 


## Addendum: eight-station bus layout (DR-0004)

This records evidence for the spatial design only. It does not raise the status of any feature row above.

| Item | Planned | Implemented | Automated test | Human verified |
|---|---|---|---|---|
| 14.5 m layout, 24 seats (F-111 spatial) | yes, layout approved 2026-12-10 | greybox only | yes: BusLayoutPlayModeTests | no |
| Eight station positions, reach, sight lines (F-030 to F-037 spatial) | yes | greybox only | yes | no |
| Seats and doors reachable past a full crew (F-053 spatial) | yes | greybox only | yes, geometry search; no passenger movement | no |
| Roof access and work spot (F-035 spatial) | yes | greybox only | yes, geometry sweep; no climbing | no |
| 12 m and 18 m comparison layouts | for the decision only | greybox only | yes: BusComparisonPlayModeTests | no |
| City bus art for this layout | BL-02 | no | no | no |
| Crew movement in a moving bus (F-002, F-013) | BL-03, A03 | no | no | no |