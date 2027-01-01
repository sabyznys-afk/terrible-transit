# Agents (at most five at once, the owner's limit)

No agent of this session is running.

| Lane | Branch | State |
|---|---|---|
| Roads and bus turning | agent/quality/QO-roads | merged |
| Traffic on city streets | agent/quality/QO-traffic | merged |
| Activities | agent/quality/QO-activities | merged |
| Traffic and jobs, performance, damage and glass | QO-jobs, QO-perf, QO-glass | merged |
| Lane rule | agent/quality/QO-lane | pushed, not merged |

Other session: "Hratelná verze hry" works on agent/expansion/integration (fleet, career, audio). It resolves the merge
conflicts on its side; it changed shift-bus lookups from DepotCatalog.Buses to AllBuses for its fleet buses.
