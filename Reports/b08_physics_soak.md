# B08 physics soak, 60 bodies (MEASURED, written by PhysicsSoak60Tests, do not edit by hand)
Unity 6000.4.0f1, 12th Gen Intel(R) Core(TM) i5-12400F, 12 threads, dt=1/60, own physics scene (DR-0003), bodies and bus as in the B01 bench, seed 12345.

**Result: PASS**

- Simulated time: 1800 s (108000 fixed steps, 57 drive cycles). Wall time: 20.7 s. Simulated time is NOT wall time: the loop steps PhysX as fast as the CPU allows, with no rendering.
- Step cost (PhysicsScene.Simulate only): mean 0.182 ms, p95 0.255 ms (B01 gate 4 ms), max 2.697 ms.
- Jitter after settling (second difference of bus-local position, from 5 s into each straight cruise, DR-0002): max 0.49 cm (B01 gate 2 cm), 0 of 57 cycles over, 1411200 samples.
- Escaped body samples: 0. Non-finite samples: 0. Dynamic bodies in the scene: 60. Peak body budget roots: 60 of 60, invariant violations 0, over-budget probes wrongly admitted 0.
- Settled (last 1 s of each 6 s rest): max 0.033845 J/kg (0.1692 J largest single body), limit 0.05 J/kg PROVISIONAL. Bodies PhysX reports asleep: 0 samples, max 0.00000000 J/kg, limit 5E-05 J/kg PROVISIONAL.
- Stress actually applied: bus peak 15.0 m/s, fastest body 16.45 m/s.

Bodies: 12 capsule passengers (ActivePassenger), 8 capsule carry proxies (CarryProxy), 40 cubes (LooseObject) = 60, through CheckedBodyBudget. Each cycle (32 s): accelerate 3 m/s^2 for 5 s, cruise 12 s, 90 degree turn 5.25 s at 15 m/s, brake 4 m/s^2 for 3.75 s, rest 6 s. Four cycles close the path.

What this does not show: that the bus feels stable to a person (a feel judgement, needs a playtest), rendering cost, player-build or min-spec behaviour, or 30 minutes of wall-clock play. Limits marked PROVISIONAL are not owner numbers.

```
B08_SOAK_SUMMARY result=PASS bodies=60 sim_s=1800.0 steps=108000 cycles=57 wall_s=20.7 p95_ms=0.255 mean_ms=0.182 max_ms=2.697 jitter_cm=0.49 cycles_over_jitter=0 settled_ke_j_per_kg=0.033845 sleeping_ke_j_per_kg=0.00000000 max_body_speed=16.45 max_bus_speed=15.0 escaped=0 non_finite=0 max_roots=60 budget_violations=0 unity=6000.4.0f1
```
