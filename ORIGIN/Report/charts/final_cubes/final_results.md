# Finale challenge: falling cubes (per run: medians, physics mean, rain p95; then mean over repeats)

| config | cubes | cube_render | cube_physics | repeats | frame_ms | fps | gpu_ms | cpu_main_ms | physics_ms | batches | setpass | shadow_casters | fall_p95_ms |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| no_cubes | 0 | - | - | 3 | 5.12 | 211.85 | 0.00 | 5.12 | 0.03 | 762.33 | 165.67 | 479.00 | 10.42 |
| n250_instanced_box_baked | 250 | instanced | box_baked | 3 | 9.72 | 102.97 | 0.00 | 9.72 | 0.08 | 791.00 | 195.00 | 506.00 | 16.63 |
| n250_naive_mesh_dynamic | 250 | naive | mesh_dynamic | 3 | 5.76 | 177.53 | 0.00 | 5.77 | 0.06 | 1756.33 | 166.00 | 1150.67 | 9.16 |
| n1000_instanced_box_baked | 1000 | instanced | box_baked | 3 | 10.42 | 95.95 | 0.00 | 10.42 | 0.14 | 821.00 | 195.00 | 506.00 | 16.79 |
| n1000_naive_mesh_dynamic | 1000 | naive | mesh_dynamic | 3 | 10.30 | 97.08 | 7.72 | 10.29 | 0.88 | 4894.00 | 202.33 | 3304.83 | 15.34 |
| n2000_instanced_box_baked | 2000 | instanced | box_baked | 3 | 10.95 | 91.32 | 0.00 | 10.94 | 0.43 | 908.00 | 195.00 | 532.00 | 18.48 |
| n2000_instanced_mesh_dynamic | 2000 | instanced | mesh_dynamic | 3 | 10.11 | 98.93 | 9.89 | 10.09 | 1.93 | 908.00 | 195.00 | 532.00 | 16.13 |
| n2000_naive_box_baked | 2000 | naive | box_baked | 3 | 10.67 | 99.13 | 5.80 | 10.67 | 0.40 | 8269.17 | 240.67 | 5977.33 | 14.14 |
| n2000_naive_box_dynamic | 2000 | naive | box_dynamic | 3 | 14.10 | 70.92 | 9.40 | 14.10 | 4.08 | 8323.33 | 238.00 | 5981.67 | 21.05 |
| n2000_naive_mesh_dynamic | 2000 | naive | mesh_dynamic | 3 | 12.53 | 79.86 | 8.87 | 12.52 | 2.00 | 9698.00 | 248.67 | 6607.83 | 19.46 |
| n2000_shared_mesh_dynamic | 2000 | shared | mesh_dynamic | 3 | 12.48 | 80.13 | 8.80 | 12.48 | 2.04 | 9664.67 | 248.00 | 6603.33 | 18.63 |
