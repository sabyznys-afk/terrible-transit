# AI Agent Orchestration Bible

## 1. Model of work
Contract-first lanes. An agent works on exactly one task from `V3_EXECUTION_BOARD.md`, in its own git worktree, on its own branch, against frozen interfaces. Merge queue + required checks keep `main` building.

## 2. Roles
| Role | Responsibility | Never does |
|---|---|---|
| Owner (human) | Decisions OD-xx, gates, playtests, secrets, purchases, account steps | - |
| Orchestrator (Claude, WS-0) | Writes task packets, assigns, tracks board, escalates, runs T004 calibration | Implements feature code in lanes; approves its own plan changes |
| Lane agents (Claude lane agents) | Implement tasks inside their lane | Edit other lanes, contracts, CI, or the board |
| Reviewer agents | `pr-review` skill; read-only on code, comment on PR | Merge |
| Independent verifier | `independent-verifier` skill: sees claim and artifact, not author reasoning | Fix what it finds (reports it) |
| Local agent (Antigravity) | Tasks needing the owner's machine: 2-PC net tests, Unity editor-only steps, build farm | Assumed capabilities only; unverified (see audit) |

## 3. Planned agent roster (about 32, ASSUMED sizing, subject to T004)
WS-0: Orchestrator, Planner, Reporter. A: NET-1, NET-2. B: PHY-1, PHY-2. C: INT-1, INT-2. C2: eight station agents (one per station, same contract). D: PAX-1, PAX-2. E: ECO-1, SAVE-1. E2: EVT-1. F: UI-1, UI-2. F2: LOC-1. G: ART-1, ANI-1, VFX-1. H: AUD-1. I: STM-1. J: QA-1, QA-2, SEC-1 (reviewer). K: CONT-1, CONT-2. Not all run concurrently; concurrency is bounded by agent slots (capacity model: 12 baseline, 16-24 needed under pessimistic multiplier).

## 4. Task packet (required fields)
Task ID, lane, model tier, inputs (files and interfaces), outputs, measurable acceptance, verification method, out-of-scope, budget (time and tokens), escalate-if. Template: `.github/ISSUE_TEMPLATE/task_packet.md`. A packet without measurable acceptance is rejected by the Orchestrator.

## 5. Claim/lock protocol
`Tools/Validation/task_registry.py claim <TASK> <agent>`: refuses if any dependency is not `done`, uses an exclusive file create so two agents cannot claim the same task (tested), stale claims older than 12 h may be broken by the Orchestrator with `--force`. State of record is `AI/Registry/state.json` (committed), locks are local.

## 6. Merge queue and conflict rules
- Squash merge only, linear history, required checks: validate, secret-scan, Unity compile/editmode (self-hosted) for `Game/` changes.
- Conflicts: the later PR rebases. Two agents touching the same file means the lane map is wrong: stop and ask the Orchestrator.
- Scenes and prefabs are single-writer: only one open PR may touch a given scene/prefab (enforced by a CODEOWNERS entry per scene and the Orchestrator's assignment). Unity YAML merge driver is configured in `.gitattributes`.
- Contract folder: CODEOWNERS = Orchestrator + owner; no lane PR may change it.

## 7. Review batching (answer to the human-capacity finding)
The capacity model shows a 4 h/day owner budget is exceeded if the owner reviews every task. Therefore: lane PRs are reviewed by a reviewer agent plus CI; the owner reviews only (a) gates, (b) contract changes, (c) the weekly "digest" produced by the `status-reporter` skill, (d) playtests. Anything an agent is unsure of is escalated to the Orchestrator first, not the owner.

## 8. Verification without self-grading
Every high-stakes claim (gate passes, security review, RC checklist) is re-run by an independent verifier from a clean checkout. Agents never mark their own gate-level evidence.

## 9. Calibration task T004 (D1-D3)
Run 6 representative tasks (one per type: contract impl, station, content add, test authoring, doc, netcode scenario) with each model tier; record minutes, tokens, rework count in `AI/Registry/usage.csv` (`cost-tracker`). Output: measured productivity multiplier and a tier policy. Until then every capacity figure is ASSUMED.

## 10. Failure handling
| Failure | Response |
|---|---|
| Agent stalls > 2x budget | Orchestrator reclaims task, shrinks it, reassigns |
| Flaky test | Quarantine with an owner and date; a quarantined test counts as NOT passing for gates |
| Agent weakens a test | PR rejected; incident logged in risk register |
| Agent leaks a secret | Treat as compromised: owner rotates it; history rewrite needs owner approval |
| CI queue > 30 min | Orchestrator throttles claims; M01 adds runner |
| Antigravity unavailable | Its tasks fall back to the owner or are re-queued; schedule float is consumed, reported at the next status |

## 11. Antigravity
Assumed to be an agent-capable IDE on the owner's PC that can run Unity editor steps and two-instance net tests. The V3 plan treats these as assumptions until the audit (needs a connected folder) confirms what is installed. If it cannot do a step, that step becomes a human task for the owner.
