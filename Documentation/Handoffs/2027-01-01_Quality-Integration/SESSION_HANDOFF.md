# Session handoff — 2027-01-01 about 10:30

Newer than `2026-12-31_Claude-Account-Switch/`, which is out of date.

Project: Terrible Transit (Unity 6000.4.0f1). Repository: sabyznys-afk/terrible-transit (public).
Push as sabyznys-afk only. Never push to main, never force-push, never discard uncommitted work.

## Where the work is
- `agent/quality/integration` (worktree D:\TerribleTransitCo\swarm\graphics). Code head `fdef043`, pushed.
- `agent/quality/QO-lane` (worktree swarm\vehicle, `bc3f789`): pushed, NOT merged. Waits for the owner (see NEXT_ACTIONS).
- Unity test worktree D:\TerribleTransitCo\wt-verify (detached). Unity runs rewrite two tracked settings files: copy aside, restore, never commit.
- Another session merges `fdef043` into `agent/expansion/integration` (C:\tt-overhaul). It asked that expansion2 not be merged there again.
  Its Unity editor test runs and ours share editor PlayerPrefs: do not run them at the same time.

## Build
- Package: D:\TerribleTransitCo\wt-verify\Game\Build\OwnerPlaytest\TerribleTransit-fdef0438.zip (100,310,241 bytes)
- SHA-256: `e46fd86a5155212d56a324f31626d924ae3ce1bfe0be495b7de285ae55ce806f`
- VERSION.txt says `dirty: true` (the test worktree had Unity-rewritten settings and untracked test output).
- Unpacked into an empty folder and smoke-tested: pass.

## Measured
| Check | Commit | Result |
|---|---|---|
| EditMode, full | 83fdff7 | 3043: 3039 pass, 0 fail, 4 skip |
| PlayMode, full | 83fdff7 | 519: 508 pass, 2 fail, 9 skip; the failed ones passed on their own (23/23 re-run) |
| Type-check | fdef043 | 65 assemblies, 0 errors |
| Smoke in the built player, 3 runs | 83fdff7 | pass |
| Smoke from the unpacked ZIP | fdef043 | pass |
| -ttShowcase | 83fdff7 | 1065 frames, 0 errors |
| -ttRagdollDemo | fdef043 | completed; 10 falls, everyone got up; bus reached 40 km/h |

`fdef043` changes only the -ttRagdollDemo driver's pedals; the test suites were not re-run on it.

The two full-run failures: a network test saw the two games in different languages (probably the shared PlayerPrefs above,
not proven); a humanoid ragdoll platform test sits on its limit (-0.154 against -0.15). The UI text-scale picture test
(ratio 0.304) failed in earlier rounds and passed in the last ones.

## Frame time against c0544b4 (RTX 4060, 1080p, 3 runs of 20 s each, mean / p99 ms)
| Scenario | c0544b4 | fdef043 |
|---|---|---|
| no riders | 5.84 / 8.29 | 6.43 / 15.71 |
| 26 riders | 7.78 / 12.45 | 8.47 / 16.80 |
| 40 riders | 8.69 / 13.27 | 9.38 / 16.79 |
| 26 riders, falls | 7.82 / 13.11 | 9.45 / 20.57 |

The new build has a regular slow frame (about every 35 frames). With 26 riders, p99 drops to about 10 ms with driver
mirrors off or shadows off, and stays at 16.8 ms with city mesh splitting off. Root cause not found.

## Resume
1. Read this, NEXT_ACTIONS.md, SWARM_STATUS.md, FILE_INVENTORY.md, RECOVERY_MANIFEST.json.
2. `git worktree list`; `git fetch`; compare heads with those above.
3. Backup: `python Tools/Handoff/handoff.py snapshot --repo D:/TerribleTransitCo/TerribleTransitCo --backup D:/TerribleTransitCo/recovery/<stamp>`, then `verify`.

## Krea
Brief D:\TerribleTransitCo\KREA_BRIEF.md, log D:\TerribleTransitCo\KREA_CREDIT_LOG.md (3,000 paid credits in total; see the log for use).
