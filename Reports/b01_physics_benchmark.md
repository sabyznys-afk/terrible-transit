# B01 bus-local physics benchmark (MEASURED, not modelled)
Unity 6000.4.0f1, 12th Gen Intel(R) Core(TM) i5-12400F, 12 threads, dt=1/60, 600 steps, seed 12345
Gate (accept): host physics <= 4 ms at 60 bodies (p95 used) and no jitter > 2 cm.

| bodies | mean ms | p95 ms | max ms | max jitter cm (cruise) | max slide cm (whole run) |
|---|---|---|---|---|---|
| 24 | 0.101 | 0.152 | 0.379 | 0.34 | 227.3 |
| 40 | 0.133 | 0.180 | 0.357 | 1.15 | 182.6 |
| 60 | 0.163 | 0.224 | 0.332 | 0.62 | 169.3 |
