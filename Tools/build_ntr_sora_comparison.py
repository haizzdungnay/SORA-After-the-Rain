"""Build the offline NTR vs SORA comparison JSON, charts, evidence board, and audit report."""

from __future__ import annotations

import argparse
import csv
import json
import re
import shutil
import subprocess
from collections import Counter
from pathlib import Path

import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
from matplotlib.patches import FancyBboxPatch
from PIL import Image


PRIORITY_MAP = {
    "street_furniture": "P1 - High",
    "retail_cafe_props": "P2 - Selective",
    "street_surface": "P2 - Material Pilot",
    "lighting_render": "P2 - Preset Only",
    "vegetation": "P3 - Selective",
    "architecture_shell": "P3 - Missing Detail",
    "vehicles": "P4 - Deferred",
    "other_visual": "P5 - Hold",
}

COVERAGE_COLORS = {
    "gap": "#ef4444",
    "partial": "#f59e0b",
    "covered": "#22c55e",
    "reference_only": "#64748b",
}

TARGET_CANDIDATE_SPECS: tuple[tuple[str, str, str, str], ...] = (
    ("NTR-VS-01", "Mesh/Lamp_01_LOD0.asset", "Lamp", "SoraCityStreetProps"),
    ("NTR-VS-02", "Mesh/Lamp_03_LOD0.asset", "Lamp", "SoraCityStreetProps"),
    ("NTR-VS-03", "Mesh/Lamp_LED_02.asset", "Lamp", "SoraCityStreetProps"),
    ("NTR-VS-04", "Mesh/Lamp_Square.asset", "Lamp", "SoraCityStreetProps"),
    ("NTR-VS-05", "Mesh/Signboard_06_LOD0.asset", "Signboard_01", "SoraCityStreetProps"),
    ("NTR-VS-06", "Material/Signboard_01.mat", "Signboard_01", "SoraCityStreetProps"),
    ("NTR-VS-07", "Material/Signboard_02.mat", "Signboard_02", "SoraCityStreetProps"),
    ("NTR-VS-08", "Material/Bicycle.mat", "Bicycle", "SoraCityStreetProps"),
    ("NTR-VS-09", "Material/Dumpster.mat", "Dumpster", "SoraCityStreetProps"),
    ("NTR-VS-10", "Material/Cafe_Table.mat", "Cafe_Table", "SoraMartVisuals / SoraCityStreetProps"),
    ("NTR-VS-11", "Material/Showcase_Cafe_01.mat", "Showcase_Cafe_01", "SoraMartVisuals / SoraCityStreetProps"),
    ("NTR-VS-12", "Mesh/Plant 01.asset", "LeafSet002", "SoraCityStreetProps"),
)

DEPENDENCY_COMPANIONS: tuple[tuple[str, str, str], ...] = (
    ("NTR-DEP-01", "Mesh/Post_01_LOD0.asset", "Electric_Post"),
    ("NTR-DEP-02", "Mesh/Wires_01_LOD0.asset", "Electric_Post"),
    ("NTR-DEP-03", "Mesh/Flowers_01_LOD0.asset", "Flowers"),
)


def read_csv(path: Path) -> list[dict[str, str]]:
    with path.open(newline="", encoding="utf-8-sig") as handle:
        return list(csv.DictReader(handle))


def git_head_short(repo_root: Path) -> str:
    try:
        out = subprocess.check_output(
            ["git", "rev-parse", "--short", "HEAD"],
            cwd=repo_root,
            stderr=subprocess.DEVNULL,
            text=True,
        )
        return out.strip() or "unknown"
    except Exception:
        return "unknown"


def inspect_sora_baseline(repo_root: Path, render_baseline: dict) -> dict[str, object]:
    colliders_path = repo_root / "Assets" / "Resources" / "SoraCity" / "V05_COLLIDERS.json"
    layout_path = repo_root / "Assets" / "Resources" / "SoraCity" / "V02_GRID_LAYOUT.json"
    runtime_world_path = repo_root / "Assets" / "SORA" / "Scripts" / "SoraCityRuntimeWorld.cs"
    street_props_path = repo_root / "Assets" / "SORA" / "Scripts" / "SoraCityStreetProps.cs"
    mart_visuals_path = repo_root / "Assets" / "SORA" / "Scripts" / "SoraMartVisuals.cs"
    weather_path = repo_root / "Assets" / "SORA" / "Scripts" / "SoraWeather.cs"

    colliders_data = json.loads(colliders_path.read_text(encoding="utf-8"))
    layout_data = json.loads(layout_path.read_text(encoding="utf-8"))
    runtime_text = runtime_world_path.read_text(encoding="utf-8") if runtime_world_path.is_file() else ""
    street_props_text = street_props_path.read_text(encoding="utf-8") if street_props_path.is_file() else ""

    owners = []
    if "class SoraCityRuntimeWorld" in runtime_text:
        owners.append("SoraCityRuntimeWorld")
    if "class SoraCityStreetProps" in street_props_text:
        owners.append("SoraCityStreetProps")
    if mart_visuals_path.is_file() and "class SoraMartVisuals" in mart_visuals_path.read_text(encoding="utf-8"):
        owners.append("SoraMartVisuals")
    if weather_path.is_file() and "class SoraWeather" in weather_path.read_text(encoding="utf-8"):
        owners.append("SoraWeather")

    stacking_prohibited = "NEVER instantiate V04 and V05 together" in runtime_text
    glb_metrics = render_baseline.get("current_sora_glb_metrics", {})

    return {
        "unity_version": render_baseline.get("sora_project_version", "6000.3.7f1"),
        "urp_version": render_baseline.get("sora_urp_version", "17.3.0"),
        "collider_proxy_count": len(colliders_data.get("items", [])),
        "v02_shop_count": len(layout_data.get("shops", [])),
        "v04_v05_stacking_prohibited": stacking_prohibited,
        "owners": owners,
        "glb_metrics": glb_metrics,
        "street_prop_families": [
            "light-square (Kenney)",
            "traffic-light (Kenney)",
            "road-sign-stop (Kenney)",
            "construction-cone (Kenney)",
            "tree-large / tree-small (Kenney Suburban)",
        ],
    }


def collect_texture_roles_by_prefix(texture_rows: list[dict[str, str]]) -> dict[str, set[str]]:
    by_prefix: dict[str, set[str]] = {}
    for row in texture_rows:
        name = Path(row["source_relative_path"]).stem
        stem = re.sub(r"_(A|AO|MS|MM|N|E|NormalGL|NormalDX|Opacity|Color|Mask)$", "", name, flags=re.I)
        stem = re.sub(r"_(1K|2K|4K)$", "", stem, flags=re.I)
        by_prefix.setdefault(stem.lower(), set()).add(row["texture_role"])
    return by_prefix


def select_vertical_slice(
    manifest_rows: list[dict[str, str]],
    texture_by_prefix: dict[str, set[str]],
) -> tuple[list[dict[str, object]], list[dict[str, object]]]:
    by_rel = {(r["source_scope"], r["source_relative_path"]): r for r in manifest_rows}
    candidates: list[dict[str, object]] = []
    for asset_id, rel, tex_prefix, owner in TARGET_CANDIDATE_SPECS:
        row = by_rel.get(("Environment", rel))
        if not row:
            continue
        roles = sorted(texture_by_prefix.get(tex_prefix.lower(), set()))
        candidates.append(
            {
                "asset_id": asset_id,
                "source_scope": row["source_scope"],
                "primary_group": row["primary_group"],
                "unity_type": row["unity_type"],
                "source_relative_path": row["source_relative_path"],
                "guid": row["guid"],
                "sha256": row["sha256"],
                "scene_usage": row["scene_usage"],
                "pbr_roles": roles,
                "has_pbr_set": "albedo" in roles and ("normal" in roles or "mask_or_metallic_smoothness" in roles or "opacity" in roles),
                "target_owner": owner,
                "qa_state": row["qa_state"],
            }
        )

    companions: list[dict[str, object]] = []
    for asset_id, rel, tex_prefix in DEPENDENCY_COMPANIONS:
        row = by_rel.get(("Dependency", rel))
        if not row:
            continue
        roles = sorted(texture_by_prefix.get(tex_prefix.lower(), set()))
        companions.append(
            {
                "asset_id": asset_id,
                "source_scope": row["source_scope"],
                "primary_group": row["primary_group"],
                "unity_type": row["unity_type"],
                "source_relative_path": row["source_relative_path"],
                "guid": row["guid"],
                "scene_usage": row["scene_usage"],
                "pbr_roles": roles,
                "target_owner": "SoraCityStreetProps (after Dependency closure check)",
            }
        )
    return candidates, companions


def render_public_comparison_matrix(
    groups: list[dict[str, object]],
    sora_baseline: dict[str, object],
    texture_counts: dict[str, int],
    out_path: Path,
    mirror_path: Path | None = None,
) -> None:
    plt.rcParams["font.sans-serif"] = ["DejaVu Sans", "Segoe UI", "Arial"]
    fig = plt.figure(figsize=(14, 8.2), dpi=160)
    fig.patch.set_facecolor("#0f172a")
    gs = fig.add_gridspec(2, 2, width_ratios=[1.25, 1.0], height_ratios=[1.0, 1.0], hspace=0.38, wspace=0.28)

    fig.suptitle(
        "NTR Master vs SORA Neighborhood — Offline Coverage Matrix",
        color="#f8fafc", fontsize=15, fontweight="bold", y=0.965
    )
    fig.text(
        0.5, 0.928,
        "Offline catalog & SORA GLB comparison — NOT a Unity render (Unity 2022.3.33f1c1 capture BLOCKED)",
        ha="center", color="#fbbf24", fontsize=10
    )

    # Panel 1 (left, full height): NTR primary groups colored by SORA coverage
    ax1 = fig.add_subplot(gs[:, 0])
    ax1.set_facecolor("#1e293b")
    ordered = sorted(groups, key=lambda g: int(g["ntr_row_count"]))
    labels = [f"{g['ntr_primary_group']}\n({g['priority']})" for g in ordered]
    values = [int(g["ntr_row_count"]) for g in ordered]
    colors = [COVERAGE_COLORS.get(str(g["sora_coverage"]), "#64748b") for g in ordered]
    bars = ax1.barh(labels, values, color=colors, edgecolor="#0f172a", linewidth=0.8)
    ax1.set_xlim(0, max(values) * 1.24)
    ax1.set_xlabel("NTR Environment Manifest Rows (total = 436)", color="#cbd5e1", fontsize=9.5)
    ax1.set_title("NTR Groups by SORA Coverage Status", color="#f1f5f9", fontsize=11.5, fontweight="bold", pad=10)
    ax1.tick_params(colors="#e2e8f0", labelsize=8.5)
    ax1.grid(axis="x", color="#334155", linestyle="--", linewidth=0.6, alpha=0.6)
    ax1.set_axisbelow(True)
    for spine in ax1.spines.values():
        spine.set_edgecolor("#334155")
    for bar, g in zip(bars, ordered):
        ax1.text(
            bar.get_width() + 4,
            bar.get_y() + bar.get_height() / 2,
            f"{int(g['ntr_row_count'])} | {g['sora_coverage']}",
            va="center", ha="left", color="#f8fafc", fontsize=8.3, fontweight="bold"
        )

    # Panel 2 (top right): SORA GLB baseline nodes & contracts
    ax2 = fig.add_subplot(gs[0, 1])
    ax2.set_facecolor("#1e293b")
    glb = sora_baseline["glb_metrics"]
    glb_names = ["V03\nCC0 Overlay", "V05\nKenney 9-Block", "V06\nFacade Details"]
    glb_nodes = [
        int(glb.get("V03", {}).get("node_count", 0)),
        int(glb.get("V05", {}).get("node_count", 0)),
        int(glb.get("V06", {}).get("node_count", 0)),
    ]
    bars2 = ax2.bar(glb_names, glb_nodes, color=["#38bdf8", "#818cf8", "#34d399"], width=0.52)
    ax2.set_ylim(0, max(glb_nodes) * 1.28)
    ax2.set_ylabel("GLB Scene Nodes", color="#cbd5e1", fontsize=9)
    ax2.set_title(
        f"Current SORA Baseline (Colliders: {sora_baseline['collider_proxy_count']} | V02 Shops: {sora_baseline['v02_shop_count']})",
        color="#f1f5f9", fontsize=10.5, fontweight="bold", pad=10
    )
    ax2.tick_params(colors="#e2e8f0", labelsize=8.5)
    ax2.grid(axis="y", color="#334155", linestyle="--", linewidth=0.6, alpha=0.6)
    ax2.set_axisbelow(True)
    for spine in ax2.spines.values():
        spine.set_edgecolor("#334155")
    for bar, val in zip(bars2, glb_nodes):
        ax2.text(
            bar.get_x() + bar.get_width() / 2,
            bar.get_height() + 90,
            f"{val:,}",
            ha="center", va="bottom", color="#f8fafc", fontsize=9, fontweight="bold"
        )
    ax2.text(
        0.5, 0.87,
        "Rule: NEVER stack V04 with V05",
        transform=ax2.transAxes, ha="center", color="#fca5a5",
        fontsize=8.5, fontweight="bold",
        bbox=dict(boxstyle="round,pad=0.3", facecolor="#450a0a", edgecolor="#ef4444", linewidth=0.8)
    )

    # Panel 3 (bottom right): Texture roles
    ax3 = fig.add_subplot(gs[1, 1])
    ax3.set_facecolor("#1e293b")
    role_order = [
        ("albedo", "Albedo"),
        ("normal", "Normal"),
        ("mask_or_metallic_smoothness", "Mask/MS"),
        ("ao", "AO"),
        ("emission", "Emission"),
        ("opacity", "Opacity"),
        ("other", "Other"),
    ]
    r_labels = [lbl for _, lbl in role_order]
    r_vals = [texture_counts.get(k, 0) for k, _ in role_order]
    bars3 = ax3.bar(r_labels, r_vals, color="#60a5fa", width=0.58)
    ax3.set_ylim(0, max(r_vals) * 1.25)
    ax3.set_ylabel("Cataloged Rows", color="#cbd5e1", fontsize=9)
    ax3.set_title("NTR PBR Texture Roles (Env + Selected Deps = 221)", color="#f1f5f9", fontsize=10.5, fontweight="bold", pad=10)
    ax3.tick_params(colors="#e2e8f0", labelsize=8)
    ax3.grid(axis="y", color="#334155", linestyle="--", linewidth=0.6, alpha=0.6)
    ax3.set_axisbelow(True)
    for spine in ax3.spines.values():
        spine.set_edgecolor("#334155")
    for bar, val in zip(bars3, r_vals):
        ax3.text(
            bar.get_x() + bar.get_width() / 2,
            bar.get_height() + 1.2,
            str(val),
            ha="center", va="bottom", color="#f8fafc", fontsize=8.5, fontweight="bold"
        )

    out_path.parent.mkdir(parents=True, exist_ok=True)
    fig.subplots_adjust(left=0.16, right=0.97, top=0.87, bottom=0.09)
    fig.savefig(out_path, facecolor=fig.get_facecolor())
    plt.close(fig)
    if mirror_path is not None:
        mirror_path.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(out_path, mirror_path)


def render_local_evidence_board(
    repo_root: Path,
    render_baseline: dict,
    source_qa_status: dict,
    groups: list[dict[str, object]],
    sora_baseline: dict[str, object],
    commit_hash: str,
    verification: dict[str, str],
    out_path: Path,
) -> None:
    fig = plt.figure(figsize=(15, 10.5), dpi=150)
    fig.patch.set_facecolor("#0b1120")

    fig.text(
        0.5, 0.965,
        f"SORA / NTR ENVIRONMENT AUDIT — EVIDENCE BOARD (commit {commit_hash})",
        ha="center", color="#f8fafc", fontsize=15, fontweight="bold"
    )
    fig.text(
        0.5, 0.938,
        "Local-only board combining source scene baselines, SORA map metrics, raw NTR PBR samples, and pending Unity checks",
        ha="center", color="#94a3b8", fontsize=9.8
    )

    # Row 1: 3 Source Scene Cards (level0, level1, level2)
    scenes = render_baseline.get("scenes", {})
    scene_cards = [
        ("level0", "Gameplay / Character Source", "#334155"),
        ("level1", "Night Interior Reference", "#1e3a8a"),
        ("level2", "Day Neighborhood Exterior", "#065f46"),
    ]
    for idx, (sc_name, subtitle, accent) in enumerate(scene_cards):
        ax = fig.add_axes([0.04 + idx * 0.315, 0.67, 0.29, 0.23])
        ax.set_facecolor("#111827")
        ax.set_xticks([])
        ax.set_yticks([])
        for spine in ax.spines.values():
            spine.set_edgecolor(accent)
            spine.set_linewidth(1.8)

        info = scenes.get(sc_name, {})
        rs = info.get("render_settings", {})
        ax.text(0.05, 0.87, f"Scene: {sc_name}.unity", color="#f8fafc", fontsize=11.5, fontweight="bold", transform=ax.transAxes)
        ax.text(0.05, 0.76, subtitle, color="#93c5fd", fontsize=8.8, transform=ax.transAxes)
        ax.text(
            0.05, 0.62,
            f"BLOCKED: {source_qa_status.get('status', 'BLOCKED')}",
            color="#fecaca", fontsize=8.2, fontweight="bold", transform=ax.transAxes,
            bbox=dict(boxstyle="round,pad=0.25", facecolor="#7f1d1d", edgecolor="#ef4444")
        )
        details = (
            f"Unity Source: {source_qa_status.get('source_editor', '2022.3.33f1c1')} (missing locally)\n"
            f"GameObjects: {info.get('game_object_count', 0):,}  |  Lights: {info.get('light_count', 0)}\n"
            f"Reflection Probes: {info.get('reflection_probe_count', 0)}  |  Light Probes: {info.get('light_probe_group_count', 0)}\n"
            f"Fog: {rs.get('m_Fog', '0')}  |  Skybox: {'Yes' if rs.get('m_SkyboxMaterial', '{fileID: 0}') != '{fileID: 0}' else 'None'}"
        )
        ax.text(0.05, 0.14, details, color="#cbd5e1", fontsize=8.3, linespacing=1.45, transform=ax.transAxes)

    # Row 2 Left: Group priority summary bar chart
    ax_mid = fig.add_axes([0.135, 0.30, 0.345, 0.31])
    ax_mid.set_facecolor("#111827")
    ordered = sorted(groups, key=lambda g: int(g["ntr_row_count"]))
    g_labels = [str(g["ntr_primary_group"]) for g in ordered]
    g_vals = [int(g["ntr_row_count"]) for g in ordered]
    g_cols = [COVERAGE_COLORS.get(str(g["sora_coverage"]), "#64748b") for g in ordered]
    bars = ax_mid.barh(g_labels, g_vals, color=g_cols)
    ax_mid.set_xlim(0, max(g_vals) * 1.28)
    ax_mid.set_title("NTR 436 Env Rows vs SORA Status", color="#f1f5f9", fontsize=10.5, fontweight="bold")
    ax_mid.tick_params(colors="#e2e8f0", labelsize=8)
    for spine in ax_mid.spines.values():
        spine.set_edgecolor("#334155")
    for b, g in zip(bars, ordered):
        ax_mid.text(b.get_width() + 3, b.get_y() + b.get_height() / 2, f"{g['ntr_row_count']} ({g['sora_coverage']})", va="center", color="#f8fafc", fontsize=7.8)

    # Row 2 Right: 6 Priority Prop Texture Samples (local-only)
    tex_dir = repo_root / "Artifacts" / "NTR-Master-Extraction" / "UnityProject" / "ExportedProject" / "Assets" / "Texture2D"
    thumbs = [
        ("Lamp_A.png", "Lamp_A"),
        ("Signboard_01_A.png", "Signboard_01_A"),
        ("Dumpster_A.png", "Dumpster_A"),
        ("Bicycle_A.png", "Bicycle_A"),
        ("Cafe_Table_A.png", "Cafe_Table_A"),
        ("Showcase_Cafe_01_A.png", "Showcase_Cafe_01_A"),
    ]
    fig.text(0.735, 0.62, "Priority Vertical-Slice Raw Texture Samples (NOT Unity Renders)", ha="center", color="#fbbf24", fontsize=9.5, fontweight="bold")
    for idx, (fname, title) in enumerate(thumbs):
        row = idx // 3
        col = idx % 3
        ax_t = fig.add_axes([0.52 + col * 0.15, 0.455 - row * 0.165, 0.135, 0.135])
        ax_t.set_facecolor("#1f2937")
        p = tex_dir / fname
        if p.is_file():
            im = Image.open(p).convert("RGB")
            im.thumbnail((256, 256))
            ax_t.imshow(im)
        else:
            ax_t.text(0.5, 0.5, "N/A", ha="center", va="center", color="#f87171")
        ax_t.set_title(title, color="#e2e8f0", fontsize=8, pad=3)
        ax_t.set_xticks([])
        ax_t.set_yticks([])

    # Row 3: SORA Contract + Verification Gate Strip
    ax_bot = fig.add_axes([0.04, 0.04, 0.92, 0.20])
    ax_bot.set_facecolor("#111827")
    ax_bot.set_xticks([])
    ax_bot.set_yticks([])
    for spine in ax_bot.spines.values():
        spine.set_edgecolor("#475569")

    sora_glb = sora_baseline["glb_metrics"]
    contract_line = (
        f"SORA Baseline ({sora_baseline['unity_version']} / URP {sora_baseline['urp_version']}): "
        f"V03={sora_glb.get('V03', {}).get('node_count', 0):,} nodes | "
        f"V05={sora_glb.get('V05', {}).get('node_count', 0):,} nodes | "
        f"V06={sora_glb.get('V06', {}).get('node_count', 0):,} nodes | "
        f"Colliders={sora_baseline['collider_proxy_count']} | V02 Shops={sora_baseline['v02_shop_count']} | "
        f"V04+V05 Stacking=PROHIBITED"
    )
    ax_bot.text(0.02, 0.80, contract_line, color="#93c5fd", fontsize=9.2, fontweight="bold", transform=ax_bot.transAxes)

    gates = [
        ("Source Capture (2022.3)", verification["source_unity_capture"], "#7f1d1d", "#ef4444"),
        ("SORA Import (6000.3)", verification["sora_unity_import"], "#334155", "#94a3b8"),
        ("EditMode Tests", verification["editmode_tests"], "#334155", "#94a3b8"),
        ("Play Mode Regression", verification["playmode_regression"], "#334155", "#94a3b8"),
        ("Windows Build", verification["windows_build"], "#334155", "#94a3b8"),
    ]
    for idx, (label, state, bg, edge) in enumerate(gates):
        x0 = 0.02 + idx * 0.196
        ax_bot.text(
            x0, 0.42,
            f"{label}\n[{state}]",
            color="#f8fafc", fontsize=8, fontweight="bold", transform=ax_bot.transAxes,
            bbox=dict(boxstyle="round,pad=0.38", facecolor=bg, edgecolor=edge, linewidth=1.1)
        )

    ax_bot.text(
        0.02, 0.10,
        "Artifacts: Artifacts/NTREnvironmentAudit/{NTR_ENVIRONMENT_MANIFEST.csv, NTR_TEXTURE_CROSSWALK.csv, NTR_SORA_MAP_CROSSWALK.csv, NTR_RENDER_BASELINE.json, source-qa-report.md}",
        color="#94a3b8", fontsize=8, transform=ax_bot.transAxes
    )

    out_path.parent.mkdir(parents=True, exist_ok=True)
    fig.savefig(out_path, facecolor=fig.get_facecolor())
    plt.close(fig)


def write_markdown_report(
    report_out: Path,
    public_chart_out: Path,
    commit_hash: str,
    sora_baseline: dict[str, object],
    groups: list[dict[str, object]],
    candidates: list[dict[str, object]],
    companions: list[dict[str, object]],
    verification: dict[str, str],
    render_baseline: dict,
) -> None:
    rel_chart = Path("assets") / public_chart_out.name
    glb = sora_baseline["glb_metrics"]
    scenes = render_baseline.get("scenes", {})

    lines = [
        "# NTR Environment Audit & SORA Map Comparison",
        "",
        f"- **Date:** 2026-12-07",
        f"- **Commit Baseline:** `{commit_hash}`",
        f"- **Scope:** Offline environment classification (`436` Environment rows, `1,826` Dependency rows kept separate) vs current SORA `V03`/`V05`/`V06` neighborhood.",
        "",
        "## 1. Current SORA Neighborhood Baseline",
        "",
        f"- **Target Engine:** Unity `{sora_baseline['unity_version']}`, URP `{sora_baseline['urp_version']}`",
        f"- **GLB Layers:** `V03_CC0_Overlay.glb` (`{glb.get('V03', {}).get('node_count', 0):,}` nodes), `V05_Kenney_9Block_Overlay.glb` (`{glb.get('V05', {}).get('node_count', 0):,}` nodes), `V06_Facade_Details.glb` (`{glb.get('V06', {}).get('node_count', 0):,}` nodes)",
        f"- **Invariants:** `{sora_baseline['collider_proxy_count']}` V05 collision proxies, `{sora_baseline['v02_shop_count']}` V02 parcel shops; **NEVER** instantiate V04 and V05 together (`v04_v05_stacking_prohibited: {sora_baseline['v04_v05_stacking_prohibited']}`).",
        f"- **Runtime Owners:** {', '.join(f'`{o}`' for o in sora_baseline['owners'])}",
        "",
        f"![NTR vs SORA Offline Comparison Matrix]({rel_chart.as_posix()})",
        "",
        "> **Note:** The chart above is an offline catalog/node-count comparison, not a Unity render.",
        "",
        "## 2. NTR Primary Group Crosswalk",
        "",
        "| Primary Group | Env Rows | SORA Coverage | Priority | Target Owner | Gap / Action | Collision & Render Risk |",
        "|---|---:|---|---|---|---|---|",
    ]

    for g in groups:
        lines.append(
            f"| `{g['ntr_primary_group']}` | {g['ntr_row_count']} | `{g['sora_coverage']}` | {g['priority']} | `{g['current_sora_owner']}` | `{g['gap']}` | {g['collision_render_risk']} |"
        )

    lines.extend([
        "",
        "## 3. Source Scene Baseline (`NTR_RENDER_BASELINE.json`)",
        "",
        "| Scene | GameObjects | Lights | Reflection Probes | Light Probe Groups | Fog / Skybox |",
        "|---|---:|---:|---:|---:|---|",
    ])
    for sc in ("level0", "level1", "level2"):
        info = scenes.get(sc, {})
        rs = info.get("render_settings", {})
        sky = "Skybox GUID `c146178e...`" if rs.get("m_SkyboxMaterial", "{fileID: 0}") != "{fileID: 0}" else "None"
        lines.append(
            f"| `{sc}` | {info.get('game_object_count', 0):,} | {info.get('light_count', 0)} | {info.get('reflection_probe_count', 0)} | {info.get('light_probe_group_count', 0)} | Fog `{rs.get('m_Fog', '0')}`, {sky} |"
        )

    lines.extend([
        "",
        "## 4. Curated Vertical-Slice Shortlist (Task 4 Candidates)",
        "",
        "Selected `12` high-value `Environment` prop entries (zero source `.cs`/`.dll` scripts) for URP Lit pilot staging:",
        "",
        "| ID | Group | Unity Type | Source Asset | GUID | Scene | PBR Maps | Target SORA Owner |",
        "|---|---|---|---|---|---|---|---|",
    ])
    for c in candidates:
        pbr = ", ".join(c["pbr_roles"]) if c["pbr_roles"] else "none"
        lines.append(
            f"| `{c['asset_id']}` | `{c['primary_group']}` | `{c['unity_type']}` | `{c['source_relative_path']}` | `{c['guid']}` | `{c['scene_usage']}` | {pbr} | `{c['target_owner']}` |"
        )

    lines.extend([
        "",
        "### Companion Utility Props (`Dependency` Scope — Not Counted as Environment)",
        "",
        "| ID | Scope | Source Asset | GUID | Scene | PBR Maps | Notes |",
        "|---|---|---|---|---|---|---|",
    ])
    for d in companions:
        pbr = ", ".join(d["pbr_roles"]) if d["pbr_roles"] else "none"
        lines.append(
            f"| `{d['asset_id']}` | `{d['source_scope']}` | `{d['source_relative_path']}` | `{d['guid']}` | `{d['scene_usage']}` | {pbr} | {d['target_owner']} |"
        )

    lines.extend([
        "",
        "## 5. Verification & Gate Status",
        "",
        "| Check | Status | Details |",
        "|---|---|---|",
        f"| Source Unity Capture (`2022.3.33f1c1`) | `{verification['source_unity_capture']}` | Unity `2022.3.33f1c1` not installed locally; see `Artifacts/NTREnvironmentAudit/Logs/source-qa-2022.3.33f1c1.log` |",
        f"| SORA Unity Import (`6000.3.7f1` / URP `17.3.0`) | `{verification['sora_unity_import']}` | Pending Task 4 staging approval |",
        f"| Unity EditMode Tests | `{verification['editmode_tests']}` | Pending Task 4 |",
        f"| Unity Play Mode Regression | `{verification['playmode_regression']}` | Pending Task 4 |",
        f"| Windows x64 Build | `{verification['windows_build']}` | Pending Task 4 |",
        "",
        "## 6. Local-Only Artifacts (Ignored, Not Tracked in Git)",
        "",
        "- `Artifacts/NTREnvironmentAudit/NTR_ENVIRONMENT_MANIFEST.csv`",
        "- `Artifacts/NTREnvironmentAudit/NTR_TEXTURE_CROSSWALK.csv`",
        "- `Artifacts/NTREnvironmentAudit/NTR_SORA_MAP_CROSSWALK.csv`",
        "- `Artifacts/NTREnvironmentAudit/NTR_RENDER_BASELINE.json`",
        "- `Artifacts/NTREnvironmentAudit/NTR_ENVIRONMENT_OMITTED_REFERENCES.csv`",
        "- `Artifacts/NTREnvironmentAudit/source-qa-report.md`",
        "- `Artifacts/NTREnvironmentAudit/Comparison/ntr-pbr-texture-samples.png`",
        "- `Artifacts/NTREnvironmentAudit/Comparison/ntr-sora-evidence-board.png`",
        "- `Artifacts/NTREnvironmentAudit/Comparison/ntr-sora-comparison.json`",
        "",
    ])

    report_out.parent.mkdir(parents=True, exist_ok=True)
    report_out.write_text("\n".join(lines), encoding="utf-8")


def build_comparison(
    repo_root: Path,
    audit_dir: Path,
    report_out: Path,
    public_chart_out: Path,
    json_out: Path,
    board_out: Path,
) -> dict[str, object]:
    manifest_rows = read_csv(audit_dir / "NTR_ENVIRONMENT_MANIFEST.csv")
    texture_rows = read_csv(audit_dir / "NTR_TEXTURE_CROSSWALK.csv")
    crosswalk_rows = read_csv(audit_dir / "NTR_SORA_MAP_CROSSWALK.csv")
    omitted_rows = read_csv(audit_dir / "NTR_ENVIRONMENT_OMITTED_REFERENCES.csv")
    render_baseline = json.loads((audit_dir / "NTR_RENDER_BASELINE.json").read_text(encoding="utf-8"))
    source_qa_status = json.loads((audit_dir / "source-qa-status.json").read_text(encoding="utf-8"))

    sora_baseline = inspect_sora_baseline(repo_root, render_baseline)
    texture_by_prefix = collect_texture_roles_by_prefix(texture_rows)
    texture_counts = dict(Counter(r["texture_role"] for r in texture_rows))
    candidates, companions = select_vertical_slice(manifest_rows, texture_by_prefix)

    groups: list[dict[str, object]] = []
    for row in crosswalk_rows:
        grp = row["ntr_primary_group"]
        groups.append(
            {
                "ntr_primary_group": grp,
                "ntr_row_count": int(row["ntr_row_count"]),
                "sora_coverage": row["sora_coverage"],
                "priority": PRIORITY_MAP.get(grp, "P5 - Hold"),
                "current_sora_owner": row["current_sora_owner"],
                "gap": row["gap"],
                "target_staging_segment": row["target_staging_segment"],
                "collision_render_risk": row["collision_render_risk"],
                "status": row["status"],
            }
        )

    verification = {
        "source_unity_capture": str(source_qa_status.get("status", "BLOCKED_MISSING_SOURCE_EDITOR")),
        "sora_unity_import": "NOT RUN",
        "editmode_tests": "NOT RUN",
        "playmode_regression": "NOT RUN",
        "windows_build": "NOT RUN",
    }

    commit_hash = git_head_short(repo_root)
    result: dict[str, object] = {
        "commit": commit_hash,
        "manifest_counts": {
            "environment_rows": sum(1 for r in manifest_rows if r["source_scope"] == "Environment"),
            "dependency_rows": sum(1 for r in manifest_rows if r["source_scope"] == "Dependency"),
            "texture_crosswalk_rows": len(texture_rows),
            "omitted_reference_rows": len(omitted_rows),
        },
        "sora_baseline": sora_baseline,
        "groups": groups,
        "texture_role_counts": texture_counts,
        "vertical_slice_candidates": candidates,
        "dependency_companion_props": companions,
        "verification_status": verification,
    }

    json_out.parent.mkdir(parents=True, exist_ok=True)
    json_out.write_text(json.dumps(result, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")

    local_matrix_mirror = audit_dir / "Comparison" / "ntr-sora-coverage-matrix.png"
    render_public_comparison_matrix(groups, sora_baseline, texture_counts, public_chart_out, mirror_path=local_matrix_mirror)
    render_local_evidence_board(repo_root, render_baseline, source_qa_status, groups, sora_baseline, commit_hash, verification, board_out)
    write_markdown_report(report_out, public_chart_out, commit_hash, sora_baseline, groups, candidates, companions, verification, render_baseline)
    return result


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser()
    parser.add_argument("--root", type=Path, default=Path.cwd())
    parser.add_argument("--audit-dir", type=Path)
    parser.add_argument("--report-out", type=Path)
    parser.add_argument("--public-chart-out", type=Path)
    return parser.parse_args()


def main() -> None:
    args = parse_args()
    root = args.root.resolve()
    audit_dir = (args.audit_dir or root / "Artifacts" / "NTREnvironmentAudit").resolve()
    report_out = (args.report_out or root / "Docs" / "StreetExterior" / "Reports" / "2026-12-07-NTR-ENVIRONMENT-AUDIT.md").resolve()
    public_chart_out = (args.public_chart_out or root / "Docs" / "StreetExterior" / "Reports" / "assets" / "2026-12-07-ntr-sora-comparison-matrix.png").resolve()
    json_out = audit_dir / "Comparison" / "ntr-sora-comparison.json"
    board_out = audit_dir / "Comparison" / "ntr-sora-evidence-board.png"
    res = build_comparison(root, audit_dir, report_out, public_chart_out, json_out, board_out)
    print(json.dumps({"commit": res["commit"], "candidates": len(res["vertical_slice_candidates"]), "report": str(report_out)}))


if __name__ == "__main__":
    main()
