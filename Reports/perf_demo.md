# Demo performance (MEASURED)

Date: 2026-12-11. Scene: 40 passengers + 8 crew stand-ins (passenger models) in the driving 14.5 m bus, street kit, vsync off, 1920x1080 window, quality "Ultra". 15 s warm-up, 30 s measured.

Machine: 12th Gen Intel(R) Core(TM) i5-12400F; NVIDIA GeForce RTX 4060 (Direct3D12); 32557 MB RAM; Windows 11  (10.0.26300). Other programs were running. This is not a weak PC: the 33.3 ms target on weaker hardware is NOT MEASURED.

| Measure | Target | release build | development build |
|---|---|---|---|
| Frame time mean, ms | <= 16.6 | 4.53 | 4.61 |
| Frame time median, ms |  | 4.5 | 4.53 |
| Frame time p95, ms | <= 16.6 | 5.17 | 5.16 |
| Frame time p99, ms |  | 5.56 | 5.54 |
| Worst frame, ms |  | 6.5 | 360.11 |
| Batches | <= 1,500 | not available | not available |
| SetPass calls | <= 150 | 28 | 56 |
| Triangles | <= 1,500,000 | 1,129,243 | 1,391,202 |
| Used memory, bytes | <= 2,147,483,648 | 150,852,625 | 542,445,503 |
| Managed allocation per frame, bytes |  | not available | 2,056 |
| Passengers aboard |  | 40 | 40 |
| Metres driven while measuring |  | 352.94 | 352.7 |

Command: `python Tools/Validation/perf_report.py`.
