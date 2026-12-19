#!/usr/bin/env python3
"""ORIGIN - summary charts for the first profiling round (9 Dec 2026, Editor, 10 s runs).

Usage:
    python plot_earlier_tests.py <folder with frames_cube_size/shadow_lights/culling/rotation_colliders.csv> [output folder]

Every run is summarised by its MEDIAN frame time / batches / SetPass (Editor stalls wreck averages).
Some configurations were run twice (two sessions appended to the same file); those runs are averaged.
Writes chart_earlier_*.png and earlier_results.md.
"""
import sys
from pathlib import Path

import pandas as pd
import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt

C1, C2, C3 = "#257de0", "#f47230", "#00b894"
INK, INK2, GRID = "#191919", "#666666", "#e6e6e6"
plt.rcParams.update({
    "font.size": 11, "axes.edgecolor": INK2, "axes.labelcolor": INK, "xtick.color": INK2, "ytick.color": INK2,
    "axes.spines.top": False, "axes.spines.right": False, "axes.grid": True, "grid.color": GRID,
    "axes.axisbelow": True, "figure.dpi": 150, "axes.titleweight": "bold", "axes.titlesize": 12,
})


def runs(path: Path) -> pd.DataFrame:
    d = pd.read_csv(path)
    d["run"] = ((d["t"].diff() < 0) | (d["config"] != d["config"].shift())).cumsum()
    per = d.groupby(["config", "run"]).agg(frame_ms=("frame_ms", "median"), batches=("batches", "median"),
                                           setpass=("setpass", "median"), shadow_casters=("shadow_casters", "median"),
                                           frames=("t", "size")).reset_index()
    out = per.groupby("config").agg(frame_ms=("frame_ms", "mean"), batches=("batches", "mean"),
                                    setpass=("setpass", "mean"), shadow_casters=("shadow_casters", "mean"),
                                    runs=("run", "size")).reset_index()
    return out


def annotate(ax, bars, fmt):
    for b in bars:
        ax.annotate(fmt.format(b.get_height()), (b.get_x() + b.get_width() / 2, b.get_height()), ha="center",
                    va="bottom", xytext=(0, 3), textcoords="offset points", color=INK, fontsize=9.5)


def pair_bars(df, labels, title, out, color=C1):
    fig, axes = plt.subplots(1, 2, figsize=(10, 3.8))
    for ax, (col, ylabel, fmt) in zip(axes, [("batches", "Batches per frame (median)", "{:.0f}"),
                                             ("frame_ms", "Frame time, ms (median)", "{:.2f}")]):
        bars = ax.bar(range(len(df)), df[col], width=0.6, color=color, edgecolor="white", linewidth=2)
        annotate(ax, bars, fmt)
        ax.set_xticks(range(len(df)), labels)
        ax.set_ylabel(ylabel)
        ax.set_ylim(0, df[col].max() * 1.2)
        ax.grid(axis="x", visible=False)
    fig.suptitle(title, x=0.01, ha="left", fontweight="bold", color=INK)
    fig.tight_layout()
    fig.savefig(out)
    plt.close(fig)


def main():
    src = Path(sys.argv[1])
    out = Path(sys.argv[2]) if len(sys.argv) > 2 else src / "earlier_charts"
    out.mkdir(parents=True, exist_ok=True)
    md = ["# First profiling round (9 Dec, Editor, 10 s per run, medians)", ""]

    cs = runs(src / "frames_cube_size.csv")
    cs["n"] = cs["config"].str[0].astype(int)
    cs = cs.sort_values("n")
    pair_bars(cs, [f"{n}x{n}x{n}" for n in cs["n"]], "Cube size (test only; the game is always 3x3x3), culling off",
              out / "chart_earlier_cube_size.png")

    sl = runs(src / "frames_shadow_lights.csv").sort_values("config")
    pair_bars(sl, [c.replace("_shadowed", " shadowed") for c in sl["config"]],
              "Shadowed point lights per room, 3x3x3, culling off", out / "chart_earlier_shadow_lights.png", C2)

    cu = runs(src / "frames_culling.csv")
    order = ["3^3_culling_off", "3^3_culling_on", "5^3_culling_off", "5^3_culling_on"]
    cu = cu.set_index("config").loc[[o for o in order if o in set(cu["config"])]].reset_index()
    fig, axes = plt.subplots(1, 2, figsize=(10, 3.8))
    for ax, (col, ylabel, fmt) in zip(axes, [("batches", "Batches per frame (median)", "{:.0f}"),
                                             ("frame_ms", "Frame time, ms (median)", "{:.2f}")]):
        colors = [C2 if "off" in c else C1 for c in cu["config"]]
        bars = ax.bar(range(len(cu)), cu[col], width=0.6, color=colors, edgecolor="white", linewidth=2)
        annotate(ax, bars, fmt)
        ax.set_xticks(range(len(cu)), [c.replace("^3_culling_", "³\nculling ") for c in cu["config"]])
        ax.set_ylabel(ylabel)
        ax.set_ylim(0, cu[col].max() * 1.2)
        ax.grid(axis="x", visible=False)
    fig.suptitle("Room-based visibility culling", x=0.01, ha="left", fontweight="bold", color=INK)
    fig.tight_layout()
    fig.savefig(out / "chart_earlier_culling.png")
    plt.close(fig)

    rc = pd.read_csv(src / "frames_rotation_colliders.csv")
    rows = []
    for c, g in rc.groupby("config"):
        r = g[g["rotating"] == 1]
        if r.empty:
            rows.append((c, "no turn recorded", "", "", ""))
            continue
        rows.append((c, f"{r.frame_ms.median():.2f}", f"{r.frame_ms.quantile(.99):.2f}", f"{r.frame_ms.max():.2f}",
                     f"{r.physics_ms.quantile(.99):.3f}"))

    for name, df in [("Cube size", cs), ("Shadowed lights", sl), ("Culling", cu)]:
        md += [f"## {name}", "", "| config | runs | frame ms | batches | SetPass | shadow casters |", "|---|---|---|---|---|---|"]
        for r in df.itertuples():
            md.append(f"| {r.config} | {r.runs} | {r.frame_ms:.2f} | {r.batches:.0f} | {r.setpass:.0f} | {r.shadow_casters:.0f} |")
        md.append("")
    md += ["## Rotation: colliders during a layer turn", "",
           "| config | turn frame ms (median) | p99 | max | physics ms p99 |", "|---|---|---|---|---|"]
    md += [f"| {' | '.join(r)} |" for r in rows]
    (out / "earlier_results.md").write_text("\n".join(md) + "\n")
    print("\n".join(md))


if __name__ == "__main__":
    main()
