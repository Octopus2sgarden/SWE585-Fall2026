# First profiling round (9 Dec, Editor, 10 s per run, medians)

## Cube size

| config | runs | frame ms | batches | SetPass | shadow casters |
|---|---|---|---|---|---|
| 2x2x2 | 2 | 1.49 | 502 | 116 | 390 |
| 3x3x3 | 2 | 1.87 | 1198 | 132 | 1036 |
| 4x4x4 | 2 | 1.95 | 1662 | 150 | 1476 |
| 5x5x5 | 2 | 2.74 | 2914 | 183 | 2654 |

## Shadowed lights

| config | runs | frame ms | batches | SetPass | shadow casters |
|---|---|---|---|---|---|
| 0_shadowed | 2 | 1.15 | 255 | 81 | 0 |
| 1_shadowed | 2 | 1.90 | 1266 | 132 | 1099 |
| 2_shadowed | 2 | 2.17 | 1611 | 175 | 1467 |

## Culling

| config | runs | frame ms | batches | SetPass | shadow casters |
|---|---|---|---|---|---|
| 3^3_culling_off | 2 | 1.78 | 1056 | 132 | 913 |
| 3^3_culling_on | 1 | 1.31 | 342 | 104 | 231 |
| 5^3_culling_off | 1 | 2.75 | 3222 | 201 | 2916 |
| 5^3_culling_on | 1 | 1.38 | 485 | 105 | 307 |

## Rotation: colliders during a layer turn

| config | turn frame ms (median) | p99 | max | physics ms p99 |
|---|---|---|---|---|
| 3^3_kinematic | 1.65 | 2.88 | 12.18 | 0.113 |
| 3^3_static | no turn recorded |  |  |  |
| 5^3_kinematic | 1.39 | 2.22 | 12.98 | 0.301 |
| 5^3_static | 1.43 | 2.46 | 15.99 | 0.282 |
