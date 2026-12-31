# Agents (at most five at once, the owner's limit)

| Agent | Branch | State | Result |
|---|---|---|---|
| Roads and bus turning | agent/quality/QO-roads | done, NOT merged (head 8c40a6e) | model: pavement overrun 0, opposing lane 10.0 to 12.1% (worse); planner does not yet call SweptPath.Passes; kerbs have no collision |
| Traffic and activities | agent/quality/QO-jobs | done, merged | money exploit and full-repair bug fixed; traffic in free roam and on clients |
| Performance | agent/quality/QO-perf | done, merged | city meshes split; ragdoll pre-warm; perf census |
| Damage and glass | agent/quality/QO-glass | done, merged | per-pane bus glass, fragments, detachable parts, new faults |
| Recovery check | — | not started | waits for the snapshot |

Other sessions: "Hratelná verze hry" runs four agents on agent/expansion/integration (fleet, career, audio, wiring) and will later merge the overhaul there; it asked that expansion2 not be merged there again. "Terrible Transit expansion implementation" is idle and will not merge.
Wire changes (all players need the same build): damage tag 12 now 42 bytes, traffic wire format 13, DriverAck +20 bytes. Save adds `bodydamage` and `bodyglass`.
