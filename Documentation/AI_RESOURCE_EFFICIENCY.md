# AI Resource Efficiency

Goal: finish the full scope without wasting credits. Nothing here has been measured yet; T004 produces the first real numbers. No subscription is purchased by agents.

## 1. Model routing
| Tier | Use for | Examples |
|---|---|---|
| Small/fast | Mechanical, well-specified edits | formatting, lint, loc keys, content data rows, status reports, capture analysis |
| Mid | Feature implementation behind a clear contract | stations, UI screens, passenger behaviours, tests, PR review |
| Strong | Where a mistake is expensive | contract changes, netcode and recovery, save format, security review, independent verification, schedule changes, RC checklist |
Rule: start one tier lower than your instinct for tasks with measurable acceptance tests; escalate on the second failed attempt, not the first.

## 2. Waste controls
- Small context: task packet + interface + changed files; skills instead of re-derived process.
- Deterministic work goes to scripts (schedule, matrix, validators), not to repeated model reasoning.
- Caching: simulators, analyzers and reports are committed; re-running is cheap CPU, not tokens.
- Fan-out only after contracts are frozen; parallel agents on an unsettled interface multiply rework.
- Stop rule: > 50 percent over budget -> stop and escalate.
- Reviewer agents use the mid tier; the strong tier verifies only gate-level claims.

## 3. Tracking
`AI/Registry/usage.csv` (via `cost-tracker`): task, tier, minutes, tokens if available, outcome, rework count. Weekly roll-up in `MASTER_STATUS.md`. Targets (ASSUMED, to be replaced after T004): rework <= 1 per task; < 20 percent of tasks escalate a tier.

## 4. Credit-aware schedule
Heavy strong-tier work is front-loaded to D1-D10 (contracts, netcode, save); later days are mostly mid/small tier content and verification. The estimate of overall token spend is not given because no honest basis exists yet.
