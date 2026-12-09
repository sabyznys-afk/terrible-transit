# B01 bus-local physics benchmark (MEASURED, not modelled)
Unity 6000.4.0f1, 12th Gen Intel(R) Core(TM) i5-12400F, 12 threads, dt=1/60, 600 steps, seed 12345
Gate (accept): host physics <= 4 ms at 60 bodies (p95 used) and no jitter > 2 cm.

| bodies | mean ms | p95 ms | max ms | max jitter cm (cruise) | max slide cm (whole run) |
|---|---|---|---|---|---|
| 24 | 0.102 | 0.176 | 0.467 | 0.34 | 227.3 |
| 40 | 0.152 | 0.228 | 0.436 | 1.15 | 182.6 |
| 60 | 0.178 | 0.264 | 0.418 | 0.62 | 169.3 |
