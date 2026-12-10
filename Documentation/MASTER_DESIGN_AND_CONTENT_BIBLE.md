# Master Design and Content Bible

Source: the V2 feature tracker (132 features) plus 15 V3 additions. This bible consolidates the design commitments that are explicit in the V2 package and the simulators. Where V2 did not specify something, it is listed as an open item rather than invented.

## 1. Pillars (from the brief)
- 2-8 player Steam co-op; physics-comedy; a bus that is always slightly out of control.
- Readable chaos: a 60-body physics budget (12 roots + 40 passengers + 8 props) keeps the simulation stable and bandwidth bounded.
- Shift-based progression: stages S1-S4 with income, gates and Stars requirements (values ASSUMED, in `economy_sim.py`; tuning is owner decision OD-01..03).
- Eight stations operated by the crew; the 'Clunky Auto' fallback runs an unmanned station at 0.6 efficiency so small crews can still play.
- Accessibility and Steam Deck are first-class (F-lane, J15).

## 2. Progression model (ASSUMED parameters)
| Stage | Shifts | Income/shift | Gate | Stars needed | Difficulty |
|---|---|---|---|---|---|
| S1 | 8 | 200 | 1500 | 2 | 0.60 |
| S2 | 14 | 400 | 5000 | 3 | 0.68 |
| S3 | 16 | 900 | 12000 | 4 | 0.76 |
| S4 | 12 | 2000 | none | 5 | 0.82 |

Simulation says (average 4-player crew): S1 2.2 h, S2 4.1 h, S3 7.4 h versus targets 1.5-2 / 3-4 / 4-5 h; Stars 4 and 5 are too demanding for casual/average crews. Open tuning items: lower S3 difficulty or gate, or reduce Stars requirement per OD-01. AFK farming exploit X1 needs a rule (OD-02/03).

## 3. Feature inventory by category (all retained from V2 unless marked V3)

### Audio (5)

| ID | Feature | Implementing tasks | Planned |
|---|---|---|---|
| F-140 | Audio architecture and ducking | H01 | D6 |
| F-141 | Music (3 regions, garage, results, adaptive) | H03 | D20 |
| F-142 | SFX (~350) | H02 | D20 |
| F-143 | Passenger barks | H04 | D18 |
| F-144 | Mix and loudness | H05 | D26 |

### Content (7)

| ID | Feature | Implementing tasks | Planned |
|---|---|---|---|
| F-120 | Stage 1 routes | K02 | D10 |
| F-121 | Stage 2 routes | K03 | D16 |
| F-122 | Stage 3 routes | K04 | D20 |
| F-123 | Stage 4 intercity routes | K05 | D24 |
| F-124 | Stage 5 open contracts | K06 | D27 |
| F-125 | Coast region pack (post-launch) | K05 | D24 |
| F-126 | Public demo build | K08 | D26 |

### Economy (12)

| ID | Feature | Implementing tasks | Planned |
|---|---|---|---|
| F-090 | Three currencies (Cash, Reputation, Chaos Stamps) | E02 | D8 |
| F-091 | Chaos Bonus cap 35 percent, 100/50/25 diminishing | E02 | D8 |
| F-092 | Stars rolling average | E02, E01 | D8 |
| F-093 | Ranks 1-10 | E05 | D12 |
| F-094 | Stage gates 1-5 | E05 | D12 |
| F-095 | Garage/shop and bus purchase | E05, F02 | D12 |
| F-096 | Contracts tiers 1, 2, endgame | E05, K06 | D27 |
| F-097 | Cosmetics 60 and 8 emotes (30 at EA) | G09, C07 | D25 |
| F-098 | Achievements 30 EA / 50 1.0 | E08 | D18 |
| F-099 | Company save, mirror, migration | E06 | D8 |
| F-100 | Profile save and Steam Cloud with conflict dialog | E07 | D16 |
| F-101 | Economy balance (stage durations) | E01, E10 | D26 |

### Events (13)

| ID | Feature | Implementing tasks | Planned |
|---|---|---|---|
| F-070 | Event Director (pacing, determinism, Chaos Dial, Friendly Force) | E03 | D10 |
| F-071 | Events 1-9 | E04a | D14 |
| F-072 | Events 10-18 | E04b | D17 |
| F-073 | Events 19-27 | E04c | D20 |
| F-074 | Events 28-36 (24 EA, 36 at 1.0) | E04d | D22 |
| F-075 | Seasonal events (post-launch) | E04d | D22 |
| F-076 | Tow and Fine | E09 | D15 |
| F-077 | Walk-of-Shame scooter | E09 | D15 |
| F-078 | Rest stops | E09 | D15 |
| F-079 | Night quiet mode | E09 | D15 |
| F-080 | Needs Board | E09, F03 | D15 |
| F-081 | Chaos Dial | E03, F02 | D10 |
| F-082 | Friendly Force assist | E03 | D10 |

### Net (24)

| ID | Feature | Implementing tasks | Planned |
|---|---|---|---|
| F-010 | Steam lobbies, invites, join | A02, A01 | D6 |
| F-011 | Steam transport with relay (SDR/P2P) | A01 | D4 |
| F-012 | Host-authoritative listen server, 2-8 players | A02, A03 | D9 |
| F-013 | Owner-authoritative player movement in bus frame with host validation | A03 | D9 |
| F-014 | Bus replication and driver prediction | A04 | D10 |
| F-015 | Loose-object replication | A05 | D12 |
| F-016 | Grab/throw intent with host-validated impulse | A05, C02 | D12 |
| F-017 | Cosmetic client ragdolls with root reconciliation | C02, A05 | D12 |
| F-018 | Tiered passenger replication | A06, A10 | D18 |
| F-019 | Reconnect/rejoin token (5 min) | A07 | D14 |
| F-020 | Late join at stops | A07 | D14 |
| F-021 | Host-loss recovery with checkpoint mirror | A08, E06 | D16 |
| F-022 | Steam Voice | A11 | D16 |
| F-023 | Ping wheel (8 pings) | A11, F03 | D16 |
| F-024 | Anti-grief: kick, vote-kick, mute, throw clamps, rate limits | A12 | D20 |
| F-025 | Net diagnostics overlay and Copy diagnostics | A09 | D5 |
| F-026 | Version handshake | A02 | D6 |
| F-027 | Desync detection and resync | A13 | D22 |
| F-028 | Bandwidth budget <=40 KB/s p95 | A10 | D18 |
| F-185 (V3) | Multiplayer recovery scenario suite | J14 | - |
| F-187 (V3) | Simultaneous-interaction arbitration | A15 | - |
| F-188 (V3) | Partial boarding and late-join consistency | A16 | - |
| F-189 (V3) | Reward idempotency and stale-state rejection | A17 | - |
| F-190 (V3) | Malformed-message handling and protocol fuzzing | A18 | - |

### Passengers (18)

| ID | Feature | Implementing tasks | Planned |
|---|---|---|---|
| F-050 | Rule Cards (Want/Peeve/Quirk) | D01 | D5 |
| F-051 | Passenger AI states | D02 | D8 |
| F-052 | Tiered simulation (12 active) | D02, B04 | D10 |
| F-053 | Boarding, seating, fares | D03 | D12 |
| F-054 | Mood/Boredom/Needs | D06 | D22 |
| F-055 | Archetype 1 Carl | D04a | D12 |
| F-056 | Archetype 2 Gertrude | D04a | D12 |
| F-057 | Archetype 3 Zed | D04a | D12 |
| F-058 | Archetype 4 Brad | D04a | D12 |
| F-059 | Archetype 5 Stan | D04b | D15 |
| F-060 | Archetype 6 Sally | D04b | D15 |
| F-061 | Archetype 7 Chad | D04b | D15 |
| F-062 | Archetype 8 Karen | D04b | D15 |
| F-063 | Archetype 9 Ron and Rhonda (pair) | D04c | D20 |
| F-064 | Archetype 10 Tina | D04c | D20 |
| F-065 | Archetype 11 Ian | D04c | D20 |
| F-066 | Archetype 12 Sid | D04c | D20 |
| F-067 | Archetypes 13-16 Rita, Pete, Frank, Cathy (post-launch lane) | D05 | D26 |

### Platform (9)

| ID | Feature | Implementing tasks | Planned |
|---|---|---|---|
| F-160 | Steam integration: rich presence, Input, overlay | I02, I03 | D16 |
| F-161 | Steam Timeline markers | I02 | D10 |
| F-162 | Steam Deck compatibility | I03, F07 | D24 |
| F-163 | Steam Playtest and demo apps | I04 | D18 |
| F-164 | Store page, trailer capture, capsules, AI disclosure | I06 | D22 |
| F-165 | Privacy/GDPR, telemetry opt-in, crash reporting | I05 | D20 |
| F-166 | AI-asset licence log | G13 | D27 |
| F-167 | Replay alternative: ghost-cam ring buffer | A14 | D26 |
| F-193 (V3) | Early store page and Coming Soon (14-day Steam rule) | I08 | - |

### Process (17)

| ID | Feature | Implementing tasks | Planned |
|---|---|---|---|
| F-170 | CI/CD, builds, merge queue | J01, T001 | D3 |
| F-171 | Backup and restore drills | T001 | D1 |
| F-172 | Asset naming/versioning lint | T001 | D1 |
| F-173 | Performance budgets and nightly benchmark | J05, B07 | D30 |
| F-174 | QA matrix (2/3/4/6/8, net, saves) | J04, J07 | D27 |
| F-175 | No-softlock chaos-monkey | J06 | D20 |
| F-176 | Release candidate and Steam build submission | I07, J08 | D30 |
| F-177 | Integration contracts, calibration, harness, soak bots, Steamworks app | T002, T003, T004, J02, J03, C01, I01 | D10 |
| F-178 | Performance at 40 passengers and physics stress | A14, D07, B08 | D26 |
| F-180 (V3) | Save migration and forward/backward compatibility fixtures | J09 | - |
| F-181 (V3) | Independent security review of netcode, saves, telemetry | J10 | - |
| F-182 (V3) | Content consistency validation across all content sets | J11 | - |
| F-183 (V3) | Clean-machine install, first-run and uninstall | J12 | - |
| F-184 (V3) | Long-session (8 h) stability and leak detection | J13 | - |
| F-191 (V3) | Studio environment, build farm and worktree infrastructure | T005, M01 | - |
| F-192 (V3) | Owner decisions and human playtest/review calendar | O01, O03, O04, O05, O06, O07, O08 | - |
| F-194 (V3) | Final regression on freeze build and fix verification | J07b | - |

### Sim (8)

| ID | Feature | Implementing tasks | Planned |
|---|---|---|---|
| F-001 | Bus kinematic route following along authored corridors | B02 | D6 |
| F-002 | Bus-local reference frame for players/objects/passengers | B01, A03 | D9 |
| F-003 | Lurch force F=-m*k*a_local (k=1.6) | B03 | D7 |
| F-004 | Weight shift affecting handling | B03, B05 | D14 |
| F-005 | Body budget: 60 dynamic roots (12 active passenger, 40 loose, 8 carry proxies) | B04 | D10 |
| F-006 | Route chunks 150 m: 12 (Slice/Demo), 36 (EA), 56 (1.0) | K01, K02, K03, K04, K05, G06 | D24 |
| F-007 | Bus handling profiles for 5 buses | B05 | D14 |
| F-008 | Bus damage states and mechanical failures | B06, G04 | D15 |

### Stations (12)

| ID | Feature | Implementing tasks | Planned |
|---|---|---|---|
| F-030 | Driver station | C10 | D10 |
| F-031 | Navigator station | C11 | D10 |
| F-032 | Conductor station | C12 | D13 |
| F-033 | Door Operator station | C13 | D10 |
| F-034 | Mechanic station | C14, B06 | D15 |
| F-035 | Roof Operator station (light S1, full S2+) | C15 | D11 |
| F-036 | Entertainer station | C16 | D11 |
| F-037 | Supervisor station + Rule Card adjudication | C17 | D11 |
| F-038 | Clunky Auto (60 percent) | C04 | D10 |
| F-039 | Assignment/swap/double-hatting matrix 2-8 | C05 | D14 |
| F-040 | Hot-Seat challenge (station swap pays Stamps) | C05 | D14 |
| F-179 | Station polish and balance hooks | C06 | D18 |

### UI (10)

| ID | Feature | Implementing tasks | Planned |
|---|---|---|---|
| F-130 | Menu architecture | F02, F01 | D10 |
| F-131 | HUD per station | F03 | D14 |
| F-132 | Results screen / Incident Report card | F02 | D10 |
| F-133 | Onboarding/tutorial | F04 | D16 |
| F-134 | Settings (controls, audio, video, language, privacy) | F02 | D10 |
| F-135 | Controller navigation and glyphs | F01, F07 | D24 |
| F-136 | Accessibility and remapping | F05 | D14 |
| F-137 | Localization pipeline | L01 | D6 |
| F-138 | Six languages FR DE ES PT-BR ZH-Hans RU | F06, F08 | D27 |
| F-186 (V3) | Accessibility independent verification | J15 | - |

### Vehicles (6)

| ID | Feature | Implementing tasks | Planned |
|---|---|---|---|
| F-110 | Minibus (10 seats) | G04, B05 | D14 |
| F-111 | City Bus (24) | G05, B05 | D14 |
| F-112 | Regional Coach (32) | G10, B05 | D16 |
| F-113 | Highway Coach (40) | G11, B05 | D18 |
| F-114 | Party Bus (post-launch lane) | G12, B05 | D24 |
| F-115 | Player customization and emotes | C07, G09 | D25 |

### Visual (6)

| ID | Feature | Implementing tasks | Planned |
|---|---|---|---|
| F-150 | Toybox Transit style bible | G01 | D3 |
| F-151 | Shader/comic FX kit and lighting | G02 | D6 |
| F-152 | VFX library | G08 | D22 |
| F-153 | Character rig and animation set | G03 | D8 |
| F-154 | Passenger variants | G07, D05 | D26 |
| F-155 | Environment kits and dressing | G06 | D24 |

## 4. Content cross-reference rules (enforced by J11)
- Every event references existing VFX, audio, loc keys, and rule cards.
- Every cosmetic and achievement has an icon, loc key and unlock source.
- Every route chunk is reachable and has station and passenger spawn data.
- No hard-coded player-facing strings.

## 5. Open content items (not specified in the V2 package; owner or agent proposal needed)
- Final lists of event names, rank names, cosmetics, achievements (OD-05, OD-06). Counts per list exist in the tracker; exact content does not exist yet and is written by content tasks K02-K05 under owner review.
- Tutorial script wording and tone guide.
- Store copy and trailer plan (I08, G-lane).

## 6. City Bus vehicle specification (proposed, DR-0004, owner approval pending)
- Capacity: **24 passenger seats** (F-111) plus 2 standing places. The 33-seat, 12 m test model does not conform and is kept only as an art test.
- Body 14.5 x 2.55 x 3.10 m, two kerb doors (the middle one with a ramp), eight physical crew stations, roof access through a hatch with guard rails.
- Positions, dimensions and rules: [BUS_INTERIOR_AND_8_PLAYER_LAYOUT.md](BUS_INTERIOR_AND_8_PLAYER_LAYOUT.md).
- Open: how the 10-seat minibus carries eight roles.
