# Risk, Decision and Recovery Register

Likelihood (L) and impact (I): 1 low to 5 high, judgement not measurement. Owner = who acts.

## Risks
| ID | Risk | L | I | Trigger | Mitigation | Contingency | Owner |
|---|---|---|---|---|---|---|---|
| R-01 | Steam transport spike (A01) fails or is unstable at 8 clients | 3 | 5 | A01 not passing by D4 | Run 2 candidate transports; thin wrapper fallback behind ITransportAdapter | Use Unity relay transport for tests; revisit Steam after RC | Orchestrator |
| R-02 | Public release by D30 expected but infeasible | 5 | 4 | Anyone quoting 8 Jan as release | D30 = RC; early store page (I08) | Owner picks release date after review | Owner |
| R-03 | Unity licence/seat blocks CI | 3 | 4 | Runner cannot activate | Self-hosted runner on owner PC; verify terms (OD-07) | Local-only builds by owner; reduce CI to non-Unity checks | Owner |
| R-04 | Human review bottleneck | 5 | 3 | Review queue > 1 day | Batch review; reviewer agents | Owner reviews gates only | Orchestrator |
| R-05 | Agent productivity multiplier below assumption | 4 | 5 | T004 result < 0.75 | More slots; reorder inside float | Escalate to owner: move RC date | Orchestrator |
| R-06 | Holiday availability of owner/testers | 4 | 3 | Fewer than 4 testers on a session day | Bots (J14); sessions scale down | Move session within float | Owner |
| R-07 | Contract insufficient discovered late | 3 | 4 | Lane asks for contract change after D10 | Contract tests, early integration (Gate B) | Minor bump with migration plan | Orchestrator |
| R-08 | Unity compile fails on contracts (never compiled in Unity) | 3 | 3 | T003 compile | Respect C# 9; fix at T003 | Adjust asmdef/language features | NET lane |
| R-09 | Bandwidth model wrong | 3 | 4 | Real capture p95 > 40 KB/s | Levers L1-L4; aggregation rule | Lower tick rate tier | NET lane |
| R-10 | Economy too slow/grindy | 4 | 3 | Playtest 1 notes; sim flags | Tuning tasks; Stars rule OD-01 | Adjust gates | ECO lane |
| R-11 | Secret leaked by an agent | 2 | 5 | secret-scan hit | Secret store only, scan, push protection | Rotate, owner-approved history rewrite | Owner |
| R-12 | Antigravity cannot do assumed steps | 4 | 3 | Audit or T004 | Treat as human tasks | Owner performs | Orchestrator |
| R-13 | Physics stability above 40 awake passengers | 3 | 4 | Perf test fails | IBodyBudget sleeping/LOD | Reduce simultaneous awake count | PHY lane |
| R-14 | Steam review rejects store page/build | 3 | 3 | Review feedback | Early submission (I08) | Fix and resubmit; release date moves | STM lane |
| R-15 | Save corruption on Steam Cloud conflict | 2 | 5 | J09 fails | Backup slots, epoch rule | Disable cloud for RC | SAVE lane |

## Decisions
See `MASTER_DECISIONS.md` (OD-01..OD-08) and `Documentation/Decisions/`. A decision record has: context, options, choice, consequences, who decided, date.

## Recovery playbooks
| Situation | Steps |
|---|---|
| Schedule slips on critical chain | Re-run schedule_v3.py with new dates; see which gates move; report to owner same day |
| `main` broken | Revert the last merge (never force-push); fix on a branch; add the missing check |
| Lane dead-end | Shrink task, change tier, or reassign; do not extend the deadline silently |
| Lost work (machine failure) | Remote has code and LFS; re-clone; Reports and registry restored from the latest commit |
| Corrupted local save during testing | Load bak1/bak2/bak3 per save protocol; attach files to the bug |
| Steam review failure | Read feedback, fix, resubmit; update release estimate |