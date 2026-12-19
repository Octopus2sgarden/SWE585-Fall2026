# Profiling data

Raw CSV files written by the in-game benchmark (`F1` menu → `BenchmarkRunner` / `PerfLogger`).
Every `frames_<experiment>.csv` has one row per frame; `summary.csv` has one row per run.

| Folder | Date | What |
|---|---|---|
| `2026-12-09_editor_parameters/` | 9 Dec 2026 | First experiments from the Phase I plan: cube size (2³–5³), shadowed lights per room (0/1/2), visibility culling off/on, static vs kinematic colliders during turns. `first_trial_031727_frames_cube_size.csv` is an earlier short trial of the cube size test. |
| `2026-12-19_finale_cubes/` | 19 Dec 2026 | Final technical challenge: falling cubes in the finale. 11 configurations × 3 repeats (cube count × rendering method × collider type). |

All runs were recorded in the Unity Editor (Unity 6.3 LTS, macOS, Metal). Report **medians**: a few single-frame Editor stalls
(14–80 s) make the averages in `summary.csv` meaningless for some runs.

Charts and tables:

```
pip install pandas matplotlib
python ../Tools/plot_earlier_tests.py 2026-12-09_editor_parameters
python ../Tools/plot_final_cubes.py 2026-12-19_finale_cubes/frames_final_cubes.csv
```
