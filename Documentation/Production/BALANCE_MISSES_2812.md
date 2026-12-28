# Level balance gate: the 61 misses of 2026-12-28 (before commit 27853e8)

Simulated by `Tests/Balance.DotNet` (a model, not measured play). Root cause: commit `40329fa` (D02) gave day riders a destination further along the line.
The gate and its thresholds were not changed. After `27853e8`: 0 misses, all level rows identical to `1a7f0e4`.

```
MISS  city L8: average crew passes 28.2 %, band 35-65 %
MISS  city L8: crew of 5 passes 15.0 %, more than 15 points outside 35-65 %
MISS  city L8: crew of 6 passes 13.3 %, more than 15 points outside 35-65 %
MISS  city L8: crew of 7 passes 16.7 %, more than 15 points outside 35-65 %
MISS  city L8: crew of 8 passes 15.0 %, more than 15 points outside 35-65 %
MISS  city L9: average crew passes 13.5 %, band 15-35 %
MISS  city L10: average crew passes 14.3 %, band 15-35 %
MISS  city L11: average crew passes 1.7 %, band 2-20 %
MISS  city L11: a skilled crew of 4 passes 1.7 %, the floor is 2 %
MISS  city L12: average crew passes 1.4 %, band 2-20 %
MISS  city L12: a skilled crew of 4 passes 0.8 %, the floor is 2 %
MISS  city L12: a skilled crew of 7 passes 0.8 %, the floor is 2 %
MISS  city L13: average crew passes 0.6 %, band 2-20 %
MISS  city L13: a skilled crew of 3 passes 1.7 %, the floor is 2 %
MISS  city L13: a skilled crew of 4 passes 1.7 %, the floor is 2 %
MISS  city L13: a skilled crew of 5 passes 1.7 %, the floor is 2 %
MISS  city L14: average crew passes 0.4 %, band 2-20 %
MISS  city L14: a skilled crew of 2 passes 1.7 %, the floor is 2 %
MISS  city L14: a skilled crew of 3 passes 0.0 %, the floor is 2 %
MISS  city L14: a skilled crew of 4 passes 0.8 %, the floor is 2 %
MISS  city L14: a skilled crew of 5 passes 0.8 %, the floor is 2 %
MISS  city L15: average crew passes 0.2 %, band 2-20 %
MISS  city L15: a skilled crew of 2 passes 0.8 %, the floor is 2 %
MISS  city L15: a skilled crew of 4 passes 1.7 %, the floor is 2 %
MISS  city L15: a skilled crew of 5 passes 1.7 %, the floor is 2 %
MISS  city L15: a skilled crew of 6 passes 1.7 %, the floor is 2 %
MISS  city L16: a skilled crew of 2 passes 0.0 %, the floor is 2 %
MISS  city L16: a skilled crew of 3 passes 0.0 %, the floor is 2 %
MISS  city L16: a skilled crew of 4 passes 0.0 %, the floor is 2 %
MISS  city L16: a skilled crew of 5 passes 0.0 %, the floor is 2 %
MISS  city L16: a skilled crew of 6 passes 0.0 %, the floor is 2 %
MISS  city L16: a skilled crew of 7 passes 0.0 %, the floor is 2 %
MISS  city L16: a skilled crew of 8 passes 0.8 %, the floor is 2 %
MISS  city L17: a skilled crew of 2 passes 0.0 %, the floor is 2 %
MISS  city L17: a skilled crew of 3 passes 0.0 %, the floor is 2 %
MISS  city L17: a skilled crew of 4 passes 0.8 %, the floor is 2 %
MISS  city L17: a skilled crew of 5 passes 0.8 %, the floor is 2 %
MISS  city L17: a skilled crew of 6 passes 0.0 %, the floor is 2 %
MISS  city L17: a skilled crew of 7 passes 0.8 %, the floor is 2 %
MISS  city L17: a skilled crew of 8 passes 0.0 %, the floor is 2 %
MISS  city L18: a skilled crew of 2 passes 0.0 %, the floor is 2 %
MISS  city L18: a skilled crew of 3 passes 0.0 %, the floor is 2 %
MISS  city L18: a skilled crew of 4 passes 0.0 %, the floor is 2 %
MISS  city L18: a skilled crew of 5 passes 0.0 %, the floor is 2 %
MISS  city L18: a skilled crew of 6 passes 0.0 %, the floor is 2 %
MISS  city L18: a skilled crew of 7 passes 0.0 %, the floor is 2 %
MISS  city L18: a skilled crew of 8 passes 0.0 %, the floor is 2 %
MISS  city L19: a skilled crew of 2 passes 0.0 %, the floor is 2 %
MISS  city L19: a skilled crew of 3 passes 0.0 %, the floor is 2 %
MISS  city L19: a skilled crew of 4 passes 0.0 %, the floor is 2 %
MISS  city L19: a skilled crew of 5 passes 0.0 %, the floor is 2 %
MISS  city L19: a skilled crew of 6 passes 0.0 %, the floor is 2 %
MISS  city L19: a skilled crew of 7 passes 0.0 %, the floor is 2 %
MISS  city L19: a skilled crew of 8 passes 0.0 %, the floor is 2 %
MISS  city L20: a skilled crew of 2 passes 0.0 %, the floor is 2 %
MISS  city L20: a skilled crew of 3 passes 0.0 %, the floor is 2 %
MISS  city L20: a skilled crew of 4 passes 0.0 %, the floor is 2 %
MISS  city L20: a skilled crew of 5 passes 0.0 %, the floor is 2 %
MISS  city L20: a skilled crew of 6 passes 0.0 %, the floor is 2 %
MISS  city L20: a skilled crew of 7 passes 0.0 %, the floor is 2 %
MISS  city L20: a skilled crew of 8 passes 0.0 %, the floor is 2 %
```
