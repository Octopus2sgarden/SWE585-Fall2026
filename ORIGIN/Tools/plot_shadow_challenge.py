#!/usr/bin/env python3
"""ORIGIN - charts for the rendering challenge (cost of real-time point-light shadows).

Usage:
    python plot_shadow_challenge.py <frames_shadow_challenge.csv> [output folder]
    python plot_shadow_challenge.py <old frames_shadow_lights.csv> [output folder]   (preview, atlas assumed 4096)

Needs: pandas, matplotlib  (pip install pandas matplotlib)

Editor runs have rare multi-second stalls, so every number is a MEDIAN over the frames of one run;
repeats are then averaged (error bar = std over repeats, when there is more than one).
Writes: shadow_results.md and chart_shadow_*.png
"""
import sys
from pathlib import Path

import pandas as pd
import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt

# validated default categorical slots (light surface), in fixed order
C1, C2, C3 = "#257de0", "#f47230", "#00b894"
INK, INK2, GRID = "#191919", "#666666", "#e6e6e6"

plt.rcParams.update({
    "font.size": 11, "axes.edgecolor": INK2, "axes.labelcolor": INK, "xtick.color": INK2, "ytick.color": INK2,
    "axes.spines.top": False, "axes.spines.right": False, "axes.grid": True, "grid.color": GRID,
    "axes.axisbelow": True, "figure.dpi": 150, "axes.titleweight": "bold", "axes.titlesize": 13,
})


def load(path: Path) -> pd.DataFrame:
    df = pd.read_csv(path)
    df = df[df["t"] > 0.5]  # drop the first half second after recording starts
    if "atlas" not in df.columns:  # old shadow_lights run: Setup Project set the atlas to 4096, props cast shadows
        df["atlas"] = 4096
        df["prop_shadows"] = "on"
    df["fps"] = 1000.0 / df["frame_ms"]
    return df


def summarise(df: pd.DataFrame) -> pd.DataFrame:
    keys = ["config", "shadow_lights", "atlas", "prop_shadows"]
    per_run = (df.groupby(keys + ["repeat"])
                 .agg(frame_ms=("frame_ms", "median"), gpu_ms=("gpu_ms", lambda s: s[s > 0].median()),
                      cpu_ms=("cpu_main_ms", "median"), batches=("batches", "median"),
                      setpass=("setpass", "median"), shadow_casters=("shadow_casters", "median"),
                      triangles=("triangles", "median"), mem_mb=("used_mem_mb", "max"), frames=("t", "size"))
                 .reset_index())
    per_run["fps"] = 1000.0 / per_run["frame_ms"]
    g = per_run.groupby(keys)
    out = g.mean(numeric_only=True).drop(columns=["repeat"]).reset_index()
    sd = g.std(numeric_only=True).reset_index()
    for c in ["fps", "gpu_ms", "frame_ms", "batches"]:
        out[c + "_sd"] = sd[c].fillna(0.0)
    out["repeats"] = g.size().values
    return out.sort_values(["prop_shadows", "shadow_lights", "atlas"], ascending=[False, True, True])


def label(r) -> str:
    s = f"{int(r.shadow_lights)} shadowed"
    if r.prop_shadows == "off":
        s += "\nwalls only"
    return s


def bar_chart(rows: pd.DataFrame, col: str, ylabel: str, title: str, out: Path, fmt="{:.0f}"):
    fig, ax = plt.subplots(figsize=(7.5, 4.2))
    x = range(len(rows))
    colors = [C3 if p == "off" else C1 for p in rows["prop_shadows"]]
    err = rows[col + "_sd"] if col + "_sd" in rows and rows["repeats"].max() > 1 else None
    bars = ax.bar(x, rows[col], width=0.6, color=colors, yerr=err, capsize=4, ecolor=INK2,
                  edgecolor="white", linewidth=2)
    for b, v in zip(bars, rows[col]):
        ax.annotate(fmt.format(v), (b.get_x() + b.get_width() / 2, b.get_height()), ha="center", va="bottom",
                    xytext=(0, 3), textcoords="offset points", color=INK, fontsize=10)
    ax.set_xticks(list(x), [label(r) for r in rows.itertuples()])
    ax.set_ylim(0, rows[col].max() * 1.2)
    ax.set_ylabel(ylabel)
    ax.set_title(title, loc="left", color=INK)
    if (rows["prop_shadows"] == "off").any():
        from matplotlib.patches import Patch
        ax.legend(handles=[Patch(color=C1, label="all meshes cast shadows"),
                           Patch(color=C3, label="mitigation: props don't cast")], frameon=False, loc="upper left")
    ax.grid(axis="x", visible=False)
    fig.tight_layout()
    fig.savefig(out)
    plt.close(fig)


def atlas_chart(s: pd.DataFrame, col: str, ylabel: str, title: str, out: Path):
    sweep = s[(s["prop_shadows"] == "on")]
    if sweep["atlas"].nunique() < 2:
        return False
    fig, ax = plt.subplots(figsize=(7.5, 4.2))
    base = sweep[sweep["shadow_lights"] == 0]
    for lights, color in [(1, C1), (2, C2)]:
        d = sweep[sweep["shadow_lights"] == lights].sort_values("atlas")
        if d.empty:
            continue
        ax.errorbar(d["atlas"], d[col], yerr=d.get(col + "_sd") if d["repeats"].max() > 1 else None,
                    color=color, lw=2, marker="o", ms=8, mec="white", mew=2, capsize=4)
        last = d.iloc[-1]
        ax.annotate(f"{lights} shadowed / room", (last["atlas"], last[col]), xytext=(8, 0),
                    textcoords="offset points", va="center", color=INK, fontsize=10)
    if not base.empty:
        y = base[col].iloc[0]
        ax.axhline(y, color=INK2, lw=1.5, ls="--")
        ax.annotate("no shadows", (sweep["atlas"].min(), y), xytext=(0, 4), textcoords="offset points",
                    color=INK2, fontsize=10)
    ax.set_xscale("log", base=2)
    ticks = sorted(sweep["atlas"].unique())
    ax.set_xticks(ticks, [str(int(t)) for t in ticks])
    ax.minorticks_off()
    ax.set_xlim(ticks[0] / 1.3, ticks[-1] * 2.2)
    ax.set_ylim(bottom=0)
    ax.set_xlabel("URP additional-light shadow atlas size (px)")
    ax.set_ylabel(ylabel)
    ax.set_title(title, loc="left", color=INK)
    fig.tight_layout()
    fig.savefig(out)
    plt.close(fig)
    return True


def main():
    if len(sys.argv) < 2:
        print(__doc__)
        sys.exit(1)
    src = Path(sys.argv[1])
    out = Path(sys.argv[2]) if len(sys.argv) > 2 else src.parent / "shadow_charts"
    out.mkdir(parents=True, exist_ok=True)
    s = summarise(load(src))

    cols = ["config", "shadow_lights", "atlas", "prop_shadows", "repeats", "fps", "frame_ms", "gpu_ms", "cpu_ms",
            "batches", "setpass", "shadow_casters", "triangles", "mem_mb"]
    md = ["# Point-light shadow challenge (medians per run, mean over repeats)", "",
          "| " + " | ".join(cols) + " |", "|" + "---|" * len(cols)]
    for r in s[cols].itertuples(index=False):
        md.append("| " + " | ".join(f"{v:.2f}" if isinstance(v, float) else str(v) for v in r) + " |")
    (out / "shadow_results.md").write_text("\n".join(md) + "\n")

    # bars at one atlas size: the largest one present that every lights count has (2048 in the new run)
    common = [a for a in sorted(s["atlas"].unique()) if (s["atlas"] == a).sum() >= 2]
    atlas = 2048 if 2048 in common else (common[-1] if common else s["atlas"].max())
    rows = s[(s["atlas"] == atlas) | (s["shadow_lights"] == 0)].drop_duplicates(["shadow_lights", "prop_shadows"])
    rows = rows.sort_values(["prop_shadows", "shadow_lights"], ascending=[False, True])
    note = f"3x3x3 cube, culling off, atlas {int(atlas)}"
    bar_chart(rows, "batches", "Batches per frame (median)", f"Draw batches vs shadowed point lights\n{note}",
              out / "chart_shadow_batches.png")
    bar_chart(rows, "shadow_casters", "Shadow casters per frame (median)", f"Shadow casters drawn\n{note}",
              out / "chart_shadow_casters.png")
    bar_chart(rows, "fps", "FPS (median frame time)", f"Frame rate\n{note}", out / "chart_shadow_fps.png")
    bar_chart(rows, "gpu_ms", "GPU time per frame, ms (median)", f"GPU cost\n{note}", out / "chart_shadow_gpu.png",
              fmt="{:.2f}")
    atlas_chart(s, "gpu_ms", "GPU time per frame, ms (median)", "GPU cost vs shadow atlas size",
                out / "chart_shadow_gpu_vs_atlas.png")
    atlas_chart(s, "fps", "FPS (median frame time)", "Frame rate vs shadow atlas size",
                out / "chart_shadow_fps_vs_atlas.png")
    atlas_chart(s, "mem_mb", "Peak used memory, MB", "Memory vs shadow atlas size",
                out / "chart_shadow_mem_vs_atlas.png")
    print(s[cols].to_string(index=False))
    print("written to", out)


if __name__ == "__main__":
    main()
