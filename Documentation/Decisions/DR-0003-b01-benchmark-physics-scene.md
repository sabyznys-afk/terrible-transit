# DR-0003: Which physics scene the B01 pile benchmark is judged in

Status: **option 1 applied on 2026-12-11** (deferred on 2026-12-10; reopened by the owner's directive of 2026-12-11 to fix B01 at the root). Date: 2026-12-10.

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

## 2026-12-11: what was done

The benchmark now runs in its own physics scene, and judges jitter as DR-0002 says: from 5 s into the cruise. Before, it judged from 0.33 s into a cruise only 3.3 s long, which measures the pile relaxing after acceleration. The 4.48 cm above was such a measurement. The 2 cm limit is unchanged, and the whole-cruise value stays in the report as information.

MEASURED, Unity 6000.4.0f1 edit mode, 24 random layouts per body count, solver settings unchanged:

| bodies | median cm | worst cm | layouts over 2 cm |
|---|---|---|---|
| 24 | 0.02 | 1.01 | 0 / 24 |
| 40 | 0.15 | 2.21 | 1 / 24 |
| 60 | 0.33 | 0.81 | 0 / 24 |

Remaining limitation: a body can still slip off a pile late (1 of 72 runs here). The test uses one fixed layout (seed 12345), so it does not prove the limit for every layout. More solver iterations did not remove such events; they moved them to other layouts. The game itself does not use loose rigid bodies for passengers or crew.
