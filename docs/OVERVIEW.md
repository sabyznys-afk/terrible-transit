# Terrible Transit in one page

A physics-comedy co-op bus game for 2 to 8 players, built in Unity 6.3.

**Where it stands:** early development. A first drivable demo exists (placeholder boxes, one route, driver only).

![Demo scene](img/demo.png)

```mermaid
flowchart LR
  P[Players] --> S[Stations: drive, tickets, repairs...]
  S --> B[Bus simulation and physics]
  R[Routes and spawns] --> B
  X[Passengers] --> B
  B --> E[Fares and progression]
  S <--> N[Network session]
```

- [Numbers and graphs](STATS.md)
- [All documents](INDEX.md)
- [Current status](../MASTER_STATUS.md)
