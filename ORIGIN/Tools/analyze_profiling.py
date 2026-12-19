#!/usr/bin/env python3
"""ORIGIN - turns the benchmark CSV files into report tables and charts.

Usage:
    python analyze_profiling.py <folder with summary.csv and frames_*.csv> [output folder]

Needs: pandas, matplotlib  (pip install pandas matplotlib)
Writes: results.md (tables, mean ± std over repeats) and one PNG chart per experiment.
"""
import sys
from pathlib import Path

import pandas as pd
import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt

METRICS = [
    ("avg_fps", "Avg FPS"),
    ("low1_fps", "1% low FPS"),
    ("avg_frame_ms", "Frame ms"),
    ("avg_cpu_main_ms", "CPU main ms"),
    ("avg_gpu_ms", "GPU ms"),
    ("avg_batches", "Batches"),
    ("avg_setpass", "SetPass"),
    ("avg_shadow_casters", "Shadow casters"),
    ("peak_used_mem_mb", "Peak mem MB"),
]
ROT_METRICS = [
    ("rot_avg_frame_ms", "Turn frame ms (avg)"),
    ("rot_max_frame_ms", "Turn frame ms (max)"),
    ("rot_avg_physics_ms", "Turn physics ms (avg)"),
    ("rot_max_physics_ms", "Turn physics ms (max)"),
    ("still_avg_physics_ms", "Idle physics ms"),
]


def table(df: pd.DataFrame, metrics) -> str:
    cols = [m for m, _ in metrics if m in df.columns]
    g = df.groupby("config", sort=False)[cols]
    mean, std = g.mean(), g.std().fillna(0)
    header = "| Config | " + " | ".join(label for m, label in metrics if m in cols) + " |"
    sep = "|---" * (len(cols) + 1) + "|"
    rows = [header, sep]
    for cfg in mean.index:
        cells = []
        for m in cols:
            v, s = mean.loc[cfg, m], std.loc[cfg, m]
            cells.append("n/a" if v < 0 else (f"{v:.1f} ± {s:.1f}" if abs(v) >= 10 else f"{v:.2f} ± {s:.2f}"))
        rows.append(f"| {cfg} | " + " | ".join(cells) + " |")
    return "\n".join(rows)


def bar_chart(df, metrics, title, path):
    cols = [(m, l) for m, l in metrics if m in df.columns and (df[m] >= 0).any()]
    fig, axes = plt.subplots(1, len(cols), figsize=(4 * len(cols), 3.6))
    if len(cols) == 1:
        axes = [axes]
    g = df.groupby("config", sort=False)
    for ax, (m, label) in zip(axes, cols):
        mean, std = g[m].mean(), g[m].std().fillna(0)
        ax.bar(range(len(mean)), mean.values, yerr=std.values, capsize=4, color="#4C78A8")
        ax.set_xticks(range(len(mean)))
        ax.set_xticklabels(mean.index, rotation=30, ha="right", fontsize=8)
        ax.set_title(label, fontsize=10)
        ax.grid(axis="y", alpha=0.3)
    fig.suptitle(title)
    fig.tight_layout()
    fig.savefig(path, dpi=150)
    plt.close(fig)


def rotation_timeline(folder: Path, out: Path):
    f = folder / "frames_rotation_colliders.csv"
    if not f.exists():
        return None
    df = pd.read_csv(f)
    df = df[df["repeat"] == 1]
    fig, axes = plt.subplots(2, 1, figsize=(10, 6), sharex=True)
    for cfg, d in df.groupby("config", sort=False):
        axes[0].plot(d["t"], d["frame_ms"], label=cfg, linewidth=0.8)
        if (d["physics_ms"] >= 0).any():
            axes[1].plot(d["t"], d["physics_ms"], label=cfg, linewidth=0.8)
    axes[0].set_ylabel("frame ms")
    axes[1].set_ylabel("physics ms")
    axes[1].set_xlabel("seconds (layer turns every 6 s)")
    axes[0].legend(fontsize=8)
    for a in axes:
        a.grid(alpha=0.3)
    fig.suptitle("Frame time during layer turns: static colliders vs kinematic Rigidbody")
    fig.tight_layout()
    p = out / "rotation_timeline.png"
    fig.savefig(p, dpi=150)
    plt.close(fig)
    return p


def main():
    if len(sys.argv) < 2:
        print(__doc__)
        sys.exit(1)
    folder = Path(sys.argv[1])
    out = Path(sys.argv[2]) if len(sys.argv) > 2 else folder
    out.mkdir(parents=True, exist_ok=True)
    summary = pd.read_csv(folder / "summary.csv")

    md = ["# ORIGIN profiling results", "", f"Source: `{folder}`", "",
          "Values are mean ± standard deviation over the repeats of each configuration.", ""]
    titles = {
        "cube_size": "Cube size (rooms per edge), 1 shadowed light per room, culling off",
        "shadow_lights": "Real-time shadowed lights per room, 3x3x3, culling off",
        "culling": "Visibility culling off/on",
        "rotation_colliders": "Layer turn cost: static colliders vs kinematic Rigidbody",
    }
    for exp, d in summary.groupby("experiment", sort=False):
        md += [f"## {titles.get(exp, exp)}", "", table(d, METRICS), ""]
        if exp == "rotation_colliders":
            md += [table(d, ROT_METRICS), ""]
            bar_chart(d, ROT_METRICS[:4], titles[exp], out / f"{exp}.png")
            tl = rotation_timeline(folder, out)
            if tl:
                md += [f"![timeline]({tl.name})", ""]
        else:
            bar_chart(d, [METRICS[0], METRICS[4], METRICS[5], METRICS[7]], titles.get(exp, exp), out / f"{exp}.png")
        md += [f"![{exp}]({exp}.png)", ""]

    (out / "results.md").write_text("\n".join(md), encoding="utf-8")
    print(f"Wrote {out / 'results.md'} and charts.")


if __name__ == "__main__":
    main()
