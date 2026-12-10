# DR-0003: Which physics scene the B01 pile benchmark is judged in

Status: **deferred by the owner on 2026-12-10**: the benchmark stays as it is for now. The finding below stands. Date: 2026-12-10.

## What was measured

`BusLocalPhysicsBench`, 40 bodies, gate: cruise jitter <= 2 cm. All figures MEASURED in Unity 6000.4.0f1.

| Setup | Jitter at 40 bodies | Gate |
|---|---|---|
| Default physics scene, fresh process (what the test does today) | 1.15 cm | pass |
| Default physics scene, after another test had used it | 2.33, 3.76, 4.27 cm | fail |
| Dedicated physics scene per run, alone and inside the full suite | 4.48 cm both times | fail |

24 and 60 bodies were 0.94 cm and 0.70 cm in the dedicated scene.

## Reading

The pile is chaotic: the 2 cm result at 40 bodies depends on PhysX internal state, not only on the workload.
The current pass is therefore not evidence that the gate is met. A dedicated scene makes the number repeatable, and it fails.

## Options

1. Judge in a dedicated scene (repeatable) and treat 40 bodies as failing until loose-body physics is tuned. (Recommended.)
2. Keep the default scene and accept that the result depends on test order.
3. Judge several seeds or layouts and gate on a percentile instead of the maximum.

The benchmark is unchanged. To apply option 1, create the scene with `LocalPhysicsMode.Physics3D` in `Run`
and step it with `scene.GetPhysicsScene().Simulate`.
