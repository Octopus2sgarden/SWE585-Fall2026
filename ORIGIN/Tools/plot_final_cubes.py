#!/usr/bin/env python3
"""ORIGIN - charts for the finale challenge (thousands of falling physics cubes in the start room).

Usage:
    python plot_final_cubes.py <frames_final_cubes.csv> [output folder]

Needs: pandas, matplotlib  (pip install pandas matplotlib)

Frame time, GPU time, batches and SetPass are MEDIANS per run (Editor runs have rare long stalls);
physics time is the MEAN per run (physics only runs on some frames, so its median is often 0).
t = 0 is the moment the first cube falls. "fall_p95_ms" = 95th percentile frame time during the
rain (first FALL_SECONDS seconds), the spike the player feels.
Repeats are averaged; the error bar is the std over repeats when there is more than one.
Writes: final_results.md, chart_final_*.png (incl. a frame-time-over-time chart)
"""
import sys
from pathlib import Path

import pandas as pd
import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt

# validated default categorical slots (light surface), fixed order
C1, C2, C3, C4 = "#257de0", "#f47230", "#00b894", "#f2a600"
INK, INK2, GRID = "#191919", "#666666", "#e6e6e6"
plt.rcParams.update({
    "font.size": 11, "axes.edgecolor": INK2, "axes.labelcolor": INK, "xtick.color": INK2, "ytick.color": INK2,
    "axes.spines.top": False, "axes.spines.right": False, "axes.grid": True, "grid.color": GRID,
    "axes.axisbelow": True, "figure.dpi": 150, "axes.titleweight": "bold", "axes.titlesize": 13,
})

METRICS = {  # column: (aggregate per run, axis label, number format)
    "frame_ms": ("median", "Frame time, ms (median)", "{:.2f}"),
    "fps": (None, "FPS (from median frame time)", "{:.0f}"),
    "gpu_ms": ("median", "GPU time, ms (median)", "{:.2f}"),
    "cpu_main_ms": ("median", "CPU main thread, ms (median)", "{:.2f}"),
    "physics_ms": ("mean", "Physics time per frame, ms (mean)", "{:.2f}"),
    "batches": ("median", "Batches per frame (median)", "{:.0f}"),
    "setpass": ("median", "SetPass calls per frame (median)", "{:.0f}"),
    "shadow_casters": ("median", "Shadow casters (median)", "{:.0f}"),
}
FALL_SECONDS = 5.0
METRICS["fall_p95_ms"] = ("p95fall", "Frame time during the rain, ms (95th pct)", "{:.2f}")
NAIVE = ("naive", "mesh_dynamic")
BEST = ("instanced", "box_baked")
STEP_LABELS = {
    ("naive", "mesh_dynamic"): "naive\nmesh colliders",
    ("shared", "mesh_dynamic"): "shared material\nmesh colliders",
    ("instanced", "mesh_dynamic"): "GPU instancing\nmesh colliders",
    ("naive", "box_dynamic"): "naive\nbox colliders",
    ("naive", "box_baked"): "naive\nbaked boxes",
    ("instanced", "box_baked"): "instancing +\nbaked boxes",
}


def summarise(path: Path) -> pd.DataFrame:
    df = pd.read_csv(path)
    df = df[df["t"] > 0.05]
    keys = ["config", "cubes", "cube_render", "cube_physics"]
    fall = (df[df["t"] < FALL_SECONDS].groupby(keys + ["repeat"])["frame_ms"].quantile(0.95)
            .rename("fall_p95_ms").reset_index())
    agg = {}
    for col, (how, _, _) in METRICS.items():
        if how is None or how == "p95fall":
            continue
        if col in ("gpu_ms", "physics_ms"):
            agg[col] = (col, (lambda s: s[s >= 0].median()) if how == "median" else (lambda s: s[s >= 0].mean()))
        else:
            agg[col] = (col, how)
    per_run = df.groupby(keys + ["repeat"]).agg(**agg).reset_index()
    per_run["fps"] = 1000.0 / per_run["frame_ms"]
    per_run = per_run.merge(fall, on=keys + ["repeat"], how="left")
    g = per_run.groupby(keys)
    out = g.mean(numeric_only=True).drop(columns=["repeat"]).reset_index()
    sd = g.std(numeric_only=True).reset_index()
    for c in METRICS:
        out[c + "_sd"] = sd[c].fillna(0.0)
    out["repeats"] = g.size().values
    return out


def pick(s, render, physics, n=None):
    d = s[(s["cube_render"] == render) & (s["cube_physics"] == physics)]
    return d if n is None else d[d["cubes"] == n]


def line_chart(s: pd.DataFrame, col: str, out: Path):
    _, label, _ = METRICS[col]
    empty = s[s["cubes"] == 0]
    fig, ax = plt.subplots(figsize=(7.5, 4.2))
    for (render, physics), color, name in [(NAIVE, C2, "naive: own materials + mesh colliders"),
                                            (BEST, C1, "fixed: GPU instancing + baked box colliders")]:
        d = pd.concat([empty, pick(s, render, physics)]).sort_values("cubes")
        if len(d) < 2:
            continue
        ax.errorbar(d["cubes"], d[col], yerr=d[col + "_sd"] if d["repeats"].max() > 1 else None, color=color, lw=2,
                    marker="o", ms=8, mec="white", mew=2, capsize=4, label=name)
    ax.set_xlabel("Falling cubes")
    ax.set_ylabel(label)
    ax.set_ylim(bottom=0)
    ax.set_xticks(sorted(s["cubes"].unique()))
    ax.legend(frameon=False, loc="upper left")
    ax.set_title(f"{label.split(',')[0]} vs number of cubes", loc="left", color=INK)
    fig.tight_layout()
    fig.savefig(out)
    plt.close(fig)


def steps_chart(s: pd.DataFrame, col: str, n: int, out: Path):
    _, label, fmt = METRICS[col]
    rows = []
    for key, text in STEP_LABELS.items():
        d = pick(s, key[0], key[1], n)
        if not d.empty:
            rows.append((text, d.iloc[0], key))
    if not rows:
        return
    fig, ax = plt.subplots(figsize=(9, 4.4))
    colors = []
    for _, _, key in rows:
        colors.append(C2 if key == NAIVE else (C1 if key == BEST else (C3 if key[1] == "mesh_dynamic" else C4)))
    vals = [r[col] for _, r, _ in rows]
    err = [r[col + "_sd"] for _, r, _ in rows] if max(r["repeats"] for _, r, _ in rows) > 1 else None
    bars = ax.bar(range(len(rows)), vals, width=0.6, color=colors, yerr=err, capsize=4, ecolor=INK2,
                  edgecolor="white", linewidth=2)
    for i, (b, v) in enumerate(zip(bars, vals)):
        top = b.get_height() + (err[i] if err else 0)
        ax.annotate(fmt.format(v), (b.get_x() + b.get_width() / 2, top), ha="center", va="bottom",
                    xytext=(0, 3), textcoords="offset points", color=INK, fontsize=10)
    ax.set_xticks(range(len(rows)), [t for t, _, _ in rows], fontsize=9.5)
    ax.set_ylim(0, max(vals) * 1.2 if max(vals) > 0 else 1)
    ax.set_ylabel(label)
    from matplotlib.patches import Patch
    ax.legend(handles=[Patch(color=C2, label="starting point"), Patch(color=C3, label="rendering fix"),
                       Patch(color=C4, label="physics fix"), Patch(color=C1, label="both fixes")],
              frameon=False, loc="upper right", fontsize=9.5, ncol=2)
    ax.grid(axis="x", visible=False)
    ax.set_title(f"{label.split(',')[0]} with {n} cubes: one fix at a time", loc="left", color=INK)
    fig.tight_layout()
    fig.savefig(out)
    plt.close(fig)


def time_chart(path: Path, n: int, out: Path):
    df = pd.read_csv(path)
    fig, ax = plt.subplots(figsize=(8.5, 4.2))
    for (render, physics), color, name in [(NAIVE, C2, "naive + mesh colliders"), (BEST, C1, "instancing + baked boxes")]:
        d = df[(df["cubes"] == n) & (df["cube_render"] == render) & (df["cube_physics"] == physics)]
        d = d[d["repeat"] == d["repeat"].min()].sort_values("t")
        if d.empty:
            continue
        y = d["frame_ms"].rolling(9, center=True, min_periods=1).median()
        ax.plot(d["t"], y, color=color, lw=2, label=name)
    base = df[df["cubes"] == 0]
    if not base.empty:
        ax.axhline(base["frame_ms"].median(), color=INK2, lw=1.5, ls="--", label="no cubes")
    ax.axvspan(0, 2.2, color=GRID, alpha=0.6, lw=0)
    ax.annotate("cubes falling", (1.1, 0), xytext=(0, 6), textcoords="offset points", ha="center", color=INK2, fontsize=10,
                xycoords=("data", "axes fraction"))
    ax.set_xlabel("Seconds since the first cube fell")
    ax.set_ylabel("Frame time, ms (rolling median)")
    ax.set_ylim(bottom=0)
    ax.legend(frameon=False, loc="best")
    ax.set_title(f"Frame time over the finale, {n} cubes (first repeat)", loc="left", color=INK)
    fig.tight_layout()
    fig.savefig(out)
    plt.close(fig)


def main():
    if len(sys.argv) < 2:
        print(__doc__)
        sys.exit(1)
    src = Path(sys.argv[1])
    out = Path(sys.argv[2]) if len(sys.argv) > 2 else src.parent / "final_charts"
    out.mkdir(parents=True, exist_ok=True)
    s = summarise(src)

    cols = ["config", "cubes", "cube_render", "cube_physics", "repeats"] + list(METRICS)
    md = ["# Finale challenge: falling cubes (per run: medians, physics mean, rain p95; then mean over repeats)", "",
          "| " + " | ".join(cols) + " |", "|" + "---|" * len(cols)]
    for r in s.sort_values(["cubes", "config"])[cols].itertuples(index=False):
        md.append("| " + " | ".join(f"{v:.2f}" if isinstance(v, float) else str(v) for v in r) + " |")
    (out / "final_results.md").write_text("\n".join(md) + "\n")

    for col in ["frame_ms", "fps", "batches", "physics_ms", "gpu_ms", "fall_p95_ms"]:
        line_chart(s, col, out / f"chart_final_{col}_vs_count.png")
    n = int(s["cubes"].max())
    for col in ["frame_ms", "fps", "batches", "setpass", "physics_ms", "gpu_ms", "cpu_main_ms", "fall_p95_ms"]:
        steps_chart(s, col, n, out / f"chart_final_{col}_fixes_{n}.png")
    time_chart(src, n, out / f"chart_final_frame_time_over_time_{n}.png")
    print(s.sort_values(["cubes", "config"])[cols].to_string(index=False))
    print("written to", out)


if __name__ == "__main__":
    main()
