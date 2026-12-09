# Technical Implementation Bible

Authoritative code lives in `Game/Packages/com.terribletransit.contracts` (v1.1.0). Rule: lanes implement interfaces, they do not reach into each other. Verified state: plain-.NET compile with warnings-as-errors and 52 passing tests; mutation checks showed the tests can fail. Unity compile: NOT yet verified.

## 1. Interfaces and their contracts
| Interface | Owner lane | Key rules (see source for the full text) |
|---|---|---|
| ITransportAdapter | A | Lifecycle (Idle->Starting->Connected->Closing->Closed), callbacks on main thread only, adapter owns buffers it returns for one frame, unreliable vs reliable channels, ErrorCode (not exceptions) for expected failures |
| ISessionService | A | State machine in `SessionRules`; host-authoritative; join/leave/rejoin; rejoin token valid 5 min (RejoinTokenStore); no host migration |
| ISaveService | E | Write protocol: temp file -> verify (CRC) -> rotate bak2->3, bak1->2, primary->bak1 -> atomic rename; 28-byte header "TTSV" + version + CRC; never overwrite a newer-version file |
| IPlatformService / IVoiceService | I | All Steam calls behind it; mock must pass same contract tests |
| IEventDirector | E2 | Deterministic from seed (SplitMix64), ShiftParams dial range ASSUMED 0..1 (OD-04) |
| IRouteSource | B/K | Chunked routes; ChunkInfo; authored in parallel |
| IBodyBudget | B | 60 bodies = 12 + 40 + 8 (roots/passengers/props); budgets enforced, not advisory |
| IEconomyService | E | AwardFare(rewardId, ...) idempotent; Chaos Bonus capped at +35 percent (EconomyConstants.ChaosBonusCap) |
| IStation / IRuleCard / IPassengerAgent | C2/D | StationRules incl. Clunky Auto efficiency 0.6 |
| IInputService, IUiBus, ILocalization, IAudioService, ITelemetry | F/H/J | Services.cs |
Versioning: `ContractVersion` Major 1, Minor 1, WireProtocol 1. Major bump = breaking; requires a decision record and all lanes re-pin.

## 2. Wire protocol
NetEnvelope: 12-byte header, validated by `EnvelopeValidator` before any payload is touched (version, kind, length bounds, sequence window via SeqMath). Per-peer `TokenBucket` limits rate. Malformed rule: 3 strikes in 10 s => disconnect with `Malformed` (A18; fuzz 200k inputs in CI).

## 3. Multiplayer recovery specification
Principles: host is authoritative for all game state; clients send intents; every state-changing message carries an epoch; rewards carry a rewardId.
| Case | Rule | Task / scenario |
|---|---|---|
| Simultaneous interaction | Host sequences claims; first valid claim wins; loser gets denial; leases expire after 2 s without heartbeat | A15 / MP-01..03 |
| Client disconnect mid-interaction | Host releases lease within 2 s; object ownership returns to host | A07 / MP-04,05 |
| Host loss | No migration. Clients return to lobby with a clear message; the host's last atomic save is the recovery point | A08 / MP-06,07 |
| Partial boarding | Boarding is a logged transaction on the host; each passenger has exactly one owner state (outside/boarding/seated); a disconnect rolls in-transit passengers to the host | A16 / MP-08 |
| Late join | Snapshot + delta; join blocked only during the 1 s atomic phases (shift start/end) | A16 / MP-09,10 |
| Reconnect | Rejoin token valid 5 min restores PlayerId/seat; after expiry treated as new join | A07 / MP-11,12 |
| Stale state | Messages with an old epoch are rejected and counted | A17 / MP-13 |
| Physics reconciliation | Snap threshold + smoothed correction; unreliable state is idempotent | B-lane / MP-14 |
| Duplicate rewards | Host ledger keyed by rewardId; second award is a no-op | A17, E-lane / MP-15 |
| Malformed messages | Section 2 | A18 / MP-16..18 |
| Session recovery after client crash | Same as reconnect | MP-19 |
Machine-readable scenarios: `Tests/Multiplayer/scenarios.json` (20, status NOT IMPLEMENTED until J14).

## 4. Save system
Crash-safe protocol above, tested by crash sweeps at every step against an in-memory file system with injected `SimulatedCrash`. Migration: `ISaveMigration` chain; each released version has a golden fixture (J09). Steam Cloud conflicts: last-writer rule is NOT acceptable; use highest (saveEpoch, playtime) and keep the loser as a backup slot (to be implemented in E06; decision record needed).

## 5. Bandwidth (model; `Reports/bandwidth_sim_report.md`)
Target: p95 <= 40 KB/s per client downstream at 8 players. Model with explicit overhead (IP/UDP 28 B fixed; transport 24 B ASSUMED; envelope 12 B):
- Sustained worst case (40 awake objects + 4 KB/s events, 2 percent loss): baseline 35.6 KB/s; with levers L1 quantise 29.4, all four levers 23.1.
- If per-tick state is NOT aggregated into one datagram per client, baseline is 41.9 KB/s and fails; therefore aggregation is a design rule.
- This is a model. Real S-05 captures analysed with `Tools/Simulation/analyze_capture.py` replace it. Do not tune from the model.

## 6. Economy (model; `Reports/economy_sim_report.md`)
Stage hours for an average 4-player crew (median): S1 2.2 h (target 1.5-2), S2 4.1 h (target 3-4), S3 7.4 h (target 4-5). The model therefore says progression is **slower than target** and that the V2 Stars requirement for S3 (4 stars) and S4 (5 stars) is not completed by 85 percent of casual or average 4-player crews. Calibration table maximum supported: average crews S3 3, S4 2. Exploit probes: AFK farm X1 earns 0.75 of an active crew's income (flag; mitigation: idle detection or station efficiency floor), duplicate rewards closed by the ledger, Chaos Bonus bounded at 1.35x. All constants ASSUMED; the first real telemetry replaces them. These are tuning tasks owned by lane E (E01-E05, decisions OD-01..03).

## 7. Determinism and RNG
SplitMix64 `DeterministicRng` with Clone and `FromShiftSeed`; event selection must use only this RNG on the host; clients never roll gameplay dice. CRC32 for save and fixture integrity.

## 8. Unity specifics to verify in T002/T003
Unity 6.3 LTS (6000.3); package asmdef `noEngineReferences`; C# 9; NGO exact version resolved in T002 (do not assume); Steam transport from A01 spike. Test runner: EditMode/PlayMode via batchmode flags in `Tools/Build/run_unity.ps1`.

## 9. Definition of interface change
1. Decision record. 2. Contracts version bump. 3. Reference implementation and base fixtures updated. 4. All dependent lanes notified through the board. 5. Contract tests green.
