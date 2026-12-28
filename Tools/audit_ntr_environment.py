"""Audit NTR Master environment assets without mutating source files.

Outputs stay under ignored Artifacts/NTREnvironmentAudit by default. The source
extraction may be supplied outside the current checkout so worktrees do not
copy the multi-gigabyte source tree.
"""

from __future__ import annotations

import argparse
import csv
import hashlib
import io
import json
import re
from collections import Counter, defaultdict
from pathlib import Path
from typing import Iterable


CLASSIFIER_VERSION = "1"
ENVIRONMENT_EXPECTED = 436
DEPENDENCY_EXPECTED = 1826

RULES: tuple[tuple[str, re.Pattern[str]], ...] = (
    ("street_surface", re.compile(r"road|crossroad|parking|kerb|sidewalk|ground|floor|terrain|asphalt|hatch|patch", re.I)),
    ("architecture_shell", re.compile(r"house|block|wall|roof|building|balcony|parapet|window|door|garage|fence|glass|construction", re.I)),
    ("street_furniture", re.compile(r"lamp|sign|bicycle|dumpster|bench|post|meter|mail|telephone|wire|cable|conditioner|ventilation|ladder|socket|doorbell", re.I)),
    ("vegetation", re.compile(r"plant|flower|leaf|tree|grass|bush|garden", re.I)),
    ("retail_cafe_props", re.compile(r"cafe|showcase|table|chair|books|kitchen|cup|bottle|food|shelf|counter", re.I)),
    ("vehicles", re.compile(r"car|truck|vehicle|wheel|bike", re.I)),
)

GROUP_DECISIONS = {
    "lighting_render": ("partial", "convert_render_preset", "portable settings; baked data stays source-reference-only"),
    "street_surface": ("partial", "material_pilot", "terrain/lightmap coupling"),
    "architecture_shell": ("partial", "extract_missing_detail", "V03/V05/V06 already cover core shells"),
    "street_furniture": ("gap", "priority_prop_batch", "utility detail mostly absent from SORA"),
    "vegetation": ("partial", "selective_variants", "avoid duplicating existing tree placements"),
    "retail_cafe_props": ("partial", "visual_only_props", "do not replace SORA MART POS/state"),
    "vehicles": ("covered", "reference_only", "V05 already owns 42 vehicles"),
    "other_visual": ("reference_only", "catalog_only", "no target until scene/SORA gap is confirmed"),
}

TEXTURE_ROLE_RE = re.compile(r"_(A|AO|MS|MM|N|E|NormalGL|NormalDX|Opacity|Color)\.", re.I)
RENDER_DEP_TYPES = {"Cubemap", "RenderTexture", "TerrainLayer", "ComputeShader", "VisualEffectAsset", "Shader"}
RENDER_DEP_RE = re.compile(
    r"road|house|wall|roof|terrain|sidewalk|lamp|sign|bicycle|plant|flower|reflection|sky|light|post|wire|cafe|showcase|table|parking",
    re.I,
)


def sha256(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as handle:
        for chunk in iter(lambda: handle.read(1024 * 1024), b""):
            digest.update(chunk)
    return digest.hexdigest()


def read_rows(path: Path) -> list[dict[str, str]]:
    with path.open(newline="", encoding="utf-8-sig") as handle:
        return list(csv.DictReader(handle))


def classify_environment(relative_path: str, unity_type: str) -> tuple[str, list[str]]:
    """Return one primary group plus deterministic secondary tags."""
    normalized = relative_path.replace("\\", "/")
    if unity_type in {"Scenes", "TerrainData", "NavMeshData"} or normalized.startswith("Scenes/"):
        primary = "lighting_render"
    else:
        primary = next((name for name, pattern in RULES if pattern.search(normalized)), "other_visual")
    secondary = [name for name, pattern in RULES if name != primary and pattern.search(normalized)]
    if primary != "lighting_render" and (
        unity_type in RENDER_DEP_TYPES or re.search(r"lightmap|lighting|probe|sky", normalized, re.I)
    ):
        secondary.append("lighting_render")
    return primary, sorted(set(secondary))


def texture_role(relative_path: str) -> str:
    match = TEXTURE_ROLE_RE.search(Path(relative_path).name)
    if not match:
        return "other"
    role = match.group(1).lower()
    if role in {"a", "color"}:
        return "albedo"
    if role == "ao":
        return "ao"
    if role in {"ms", "mm"}:
        return "mask_or_metallic_smoothness"
    if role in {"n", "normalgl", "normaldx"}:
        return "normal"
    if role == "e":
        return "emission"
    if role == "opacity":
        return "opacity"
    return "other"


def source_assets_root(source_root: Path) -> Path:
    return source_root / "UnityProject" / "ExportedProject" / "Assets"


def asset_guid(path: Path) -> str:
    meta = path.with_name(path.name + ".meta")
    if not meta.is_file():
        return ""
    match = re.search(r"^guid:\s*([0-9a-f]{32})\s*$", meta.read_text(encoding="utf-8", errors="ignore"), re.M)
    return match.group(1) if match else ""


def scene_guid_index(assets_root: Path) -> dict[str, list[str]]:
    result: dict[str, list[str]] = defaultdict(list)
    for scene_name in ("level0", "level1", "level2"):
        scene = assets_root / "Scenes" / f"{scene_name}.unity"
        if not scene.is_file():
            continue
        text = scene.read_text(encoding="utf-8", errors="ignore")
        for guid in set(re.findall(r"guid:\s*([0-9a-f]{32})", text)):
            result[guid].append(scene_name)
    return result


def dependency_selected(row: dict[str, str]) -> bool:
    if row["UnityType"] in RENDER_DEP_TYPES:
        return True
    return bool(RENDER_DEP_RE.search(row["RelativePath"])) and row["UnityType"] in {"Texture2D", "Material", "Mesh"}


def current_sora_glb_metrics(repo_root: Path) -> dict[str, dict[str, object]]:
    metrics: dict[str, dict[str, object]] = {}
    for version, filename in (
        ("V03", "V03_CC0_Overlay.glb"),
        ("V05", "V05_Kenney_9Block_Overlay.glb"),
        ("V06", "V06_Facade_Details.glb"),
    ):
        path = repo_root / "Assets" / "Resources" / "SoraCity" / "Models" / filename
        item: dict[str, object] = {"path": str(path.relative_to(repo_root)), "exists": path.is_file(), "bytes": path.stat().st_size if path.is_file() else 0}
        if path.is_file() and path.read_bytes()[:4] == b"glTF":
            try:
                data = path.read_bytes()
                offset = 12
                names: list[str] = []
                while offset + 8 <= len(data):
                    length = int.from_bytes(data[offset : offset + 4], "little")
                    chunk_type = data[offset + 4 : offset + 8]
                    chunk = data[offset + 8 : offset + 8 + length]
                    offset += 8 + length
                    if chunk_type == b"JSON":
                        payload = json.loads(chunk.decode("utf-8").rstrip(" \t\r\n\x00"))
                        names = [node.get("name", "") for node in payload.get("nodes", []) if node.get("name")]
                        break
                item["node_count"] = len(names)
                item["node_prefixes"] = dict(Counter("/".join(name.split("/")[:2]) for name in names))
            except (OSError, ValueError, UnicodeError, json.JSONDecodeError) as exc:
                item["parse_error"] = str(exc)
        else:
            item["parse_error"] = "GLB bytes unavailable (pointer or missing)"
        metrics[version] = item
    return metrics


def render_baseline(assets_root: Path, rows: list[dict[str, str]], source_root: Path, repo_root: Path) -> dict[str, object]:
    scenes: dict[str, object] = {}
    for scene_name in ("level0", "level1", "level2"):
        path = assets_root / "Scenes" / f"{scene_name}.unity"
        text = path.read_text(encoding="utf-8", errors="ignore") if path.is_file() else ""
        render_block = re.search(r"^--- !u!104 .*?^RenderSettings:\n(.*?)(?=^--- !u!|\Z)", text, re.M | re.S)
        block = render_block.group(1) if render_block else ""
        fields: dict[str, str] = {}
        for key in (
            "m_Fog", "m_FogColor", "m_FogMode", "m_LinearFogStart", "m_LinearFogEnd",
            "m_SkyboxMaterial", "m_AmbientMode", "m_AmbientSkyColor", "m_AmbientEquatorColor",
            "m_AmbientGroundColor", "m_AmbientIntensity", "m_ReflectionIntensity", "m_Sun",
        ):
            match = re.search(r"^  " + re.escape(key) + r": (.*)$", block, re.M)
            if match:
                fields[key] = match.group(1)
        scenes[scene_name] = {
            "path": str(path.relative_to(assets_root.parent.parent.parent)) if path.is_file() else str(path),
            "bytes": path.stat().st_size if path.is_file() else 0,
            "game_object_count": len(re.findall(r"^--- !u!1 &", text, re.M)),
            "light_count": len(re.findall(r"^--- !u!108 &", text, re.M)),
            "reflection_probe_count": text.count("ReflectionProbe:"),
            "light_probe_group_count": text.count("LightProbeGroup:"),
            "volume_mentions": text.count("Volume:"),
            "render_settings": fields,
        }
    version_file = source_root / "UnityProject" / "ExportedProject" / "ProjectSettings" / "ProjectVersion.txt"
    editor_version = version_file.read_text(encoding="utf-8", errors="ignore").strip() if version_file.is_file() else "unknown"
    return {
        "classifier_version": CLASSIFIER_VERSION,
        "source_editor_version": editor_version,
        "source_root": str(source_root),
        "source_manifest_rows": len(rows),
        "environment_rows": sum(row["Category"] == "Environment" for row in rows),
        "dependency_rows": sum(row["Category"] == "Dependency" for row in rows),
        "scenes": scenes,
        "sora_project_version": "6000.3.7f1",
        "sora_urp_version": "17.3.0",
        "not_verified": ["Unity source import", "SORA import", "shader parity", "Play Mode", "Windows build", "FPS/VRAM"],
        "current_sora_glb_metrics": current_sora_glb_metrics(repo_root),
    }


def write_csv(path: Path, fieldnames: list[str], rows: Iterable[dict[str, object]]) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    with path.open("w", newline="", encoding="utf-8") as handle:
        writer = csv.DictWriter(handle, fieldnames=fieldnames, extrasaction="ignore")
        writer.writeheader()
        writer.writerows(rows)


def build_catalog(repo_root: Path, source_root: Path, output: Path) -> dict[str, object]:
    manifest_path = source_root / "EXTRACTION_MANIFEST.csv"
    rows = read_rows(manifest_path)
    assets_root = source_assets_root(source_root)
    guid_scenes = scene_guid_index(assets_root)
    catalog_rows: list[dict[str, object]] = []
    environment_rows = [row for row in rows if row["Category"] == "Environment"]
    selected_dependencies = [row for row in rows if row["Category"] == "Dependency" and dependency_selected(row)]
    for source_scope, source_rows in (("Environment", environment_rows), ("Dependency", selected_dependencies)):
        for row in source_rows:
            path = assets_root / row["RelativePath"]
            if not path.is_file():
                raise FileNotFoundError(path)
            primary, secondary = classify_environment(row["RelativePath"], row["UnityType"])
            coverage, decision, risk = GROUP_DECISIONS.get(primary, ("reference_only", "catalog_only", "unclassified"))
            guid = asset_guid(path)
            scenes = ";".join(guid_scenes.get(guid, []))
            catalog_rows.append(
                {
                    "source_scope": source_scope,
                    "source_relative_path": row["RelativePath"],
                    "primary_group": primary if source_scope == "Environment" else "render_dependency",
                    "secondary_groups": ";".join(secondary),
                    "unity_type": row["UnityType"],
                    "guid": guid,
                    "bytes": path.stat().st_size,
                    "sha256": sha256(path),
                    "scene_usage": scenes or "unresolved",
                    "sora_coverage": coverage,
                    "decision": decision,
                    "risk": risk,
                    "license_status": "owner-stated permission; local-only; commercial redistribution pending",
                    "qa_state": "offline_catalog_only",
                }
            )
    catalog_rows.sort(key=lambda row: (str(row["source_scope"]), str(row["primary_group"]), str(row["source_relative_path"])))
    write_csv(
        output / "NTR_ENVIRONMENT_MANIFEST.csv",
        list(catalog_rows[0]),
        catalog_rows,
    )

    texture_rows: list[dict[str, object]] = []
    for row in catalog_rows:
        if row["unity_type"] not in {"Texture2D", "Cubemap", "TerrainLayer"}:
            continue
        texture_rows.append(
            {
                "source_scope": row["source_scope"],
                "source_relative_path": row["source_relative_path"],
                "texture_role": texture_role(str(row["source_relative_path"])),
                "source_material_reference": "pending_scene_material_closure",
                "urp_mapping_candidate": "URP Lit" if row["unity_type"] == "Texture2D" else "scene_reference_only",
                "normal_flag": texture_role(str(row["source_relative_path"])) == "normal",
                "alpha_or_opacity_flag": texture_role(str(row["source_relative_path"])) == "opacity" or "alpha" in str(row["source_relative_path"]).lower(),
                "emission_flag": texture_role(str(row["source_relative_path"])) == "emission",
                "sha256": row["sha256"],
                "qa_state": "offline_catalog_only",
            }
        )
    write_csv(output / "NTR_TEXTURE_CROSSWALK.csv", list(texture_rows[0]), texture_rows)

    metrics = current_sora_glb_metrics(repo_root)
    group_rows = []
    group_examples = {
        "street_surface": "V03 asphalt/sidewalk + SORA collision owner",
        "architecture_shell": "V03/V05/V06 facade layers",
        "street_furniture": "SoraCityStreetProps",
        "vegetation": "V03 vegetation + SoraCityStreetProps tree placement",
        "retail_cafe_props": "SORA MART visual owner",
        "vehicles": "V05 Kenney vehicle replacement",
        "lighting_render": "SoraWeather/SORA URP volume and city lights",
        "other_visual": "catalog owner pending",
    }
    for group in ("lighting_render", "street_surface", "architecture_shell", "street_furniture", "vegetation", "retail_cafe_props", "vehicles", "other_visual"):
        coverage, decision, risk = GROUP_DECISIONS[group]
        group_rows.append(
            {
                "ntr_primary_group": group,
                "ntr_row_count": sum(row["primary_group"] == group for row in catalog_rows if row["source_scope"] == "Environment"),
                "sora_coverage": coverage,
                "current_sora_owner": group_examples[group],
                "current_v03_nodes": metrics["V03"].get("node_count", "unavailable"),
                "current_v05_nodes": metrics["V05"].get("node_count", "unavailable"),
                "current_v06_nodes": metrics["V06"].get("node_count", "unavailable"),
                "gap": decision,
                "target_staging_segment": "SEG-01 after visual QA",
                "collision_render_risk": risk,
                "status": "PLANNED",
            }
        )
    write_csv(output / "NTR_SORA_MAP_CROSSWALK.csv", list(group_rows[0]), group_rows)

    baseline = render_baseline(assets_root, rows, source_root, repo_root)
    (output / "NTR_RENDER_BASELINE.json").parent.mkdir(parents=True, exist_ok=True)
    (output / "NTR_RENDER_BASELINE.json").write_text(json.dumps(baseline, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")

    omitted_rows = []
    for row in rows:
        if row["Category"] != "Dependency":
            continue
        if row["UnityType"] in {"Scripts", "Plugins", "MonoBehaviour", "AudioClip"} or row["RelativePath"].startswith(("Scripts/", "Plugins/")):
            omitted_rows.append(
                {
                    "source_relative_path": row["RelativePath"],
                    "unity_type": row["UnityType"],
                    "reason": "source code/plugin/component/audio stays in isolated QA; never enters SORA runtime",
                }
            )
    write_csv(output / "NTR_ENVIRONMENT_OMITTED_REFERENCES.csv", list(omitted_rows[0]), omitted_rows)

    counts = Counter(row["primary_group"] for row in catalog_rows if row["source_scope"] == "Environment")
    return {
        "manifest_rows": len(rows),
        "environment_rows": len(environment_rows),
        "dependency_rows": len([row for row in rows if row["Category"] == "Dependency"]),
        "selected_dependency_rows": len(selected_dependencies),
        "group_counts": dict(counts),
        "output": str(output),
    }


def append_register_row(register_path: Path, row: dict[str, str]) -> bool:
    """Append one stable provenance row; refuse ID collisions with changed data."""
    with register_path.open(newline="", encoding="utf-8-sig") as handle:
        existing = list(csv.DictReader(handle))
        fieldnames = existing[0].keys() if existing else ("asset_id", "path", "creator_or_source", "license", "commercial_use", "proof_url_or_reference", "review_status")
    for item in existing:
        if item.get("asset_id") == row["asset_id"]:
            if dict(item) == row:
                return False
            raise ValueError(f"Refusing to replace existing asset register row: {row['asset_id']}")
    buffer = io.StringIO()
    writer = csv.DictWriter(buffer, fieldnames=fieldnames, extrasaction="raise", lineterminator="\n")
    writer.writerow(row)
    data = register_path.read_bytes()
    separator = b"" if data.endswith((b"\n", b"\r")) else b"\r\n"
    register_path.write_bytes(data + separator + buffer.getvalue().encode("utf-8"))
    return True


def check_counts(summary: dict[str, object]) -> None:
    if summary["environment_rows"] != ENVIRONMENT_EXPECTED:
        raise AssertionError(summary)
    if summary["dependency_rows"] != DEPENDENCY_EXPECTED:
        raise AssertionError(summary)
    groups = summary["group_counts"]
    expected = {
        "lighting_render": 61,
        "street_surface": 62,
        "architecture_shell": 208,
        "street_furniture": 38,
        "vegetation": 8,
        "retail_cafe_props": 33,
        "vehicles": 4,
        "other_visual": 22,
    }
    if groups != expected:
        raise AssertionError({"expected": expected, "actual": groups})


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser()
    parser.add_argument("--root", type=Path, default=Path.cwd())
    parser.add_argument("--source-root", type=Path)
    parser.add_argument("--output", type=Path)
    parser.add_argument("--register", action="store_true")
    parser.add_argument("--check", action="store_true")
    return parser.parse_args()


def main() -> None:
    args = parse_args()
    repo_root = args.root.resolve()
    source_root = (args.source_root or repo_root / "Artifacts" / "NTR-Master-Extraction").resolve()
    output = (args.output or repo_root / "Artifacts" / "NTREnvironmentAudit").resolve()
    summary = build_catalog(repo_root, source_root, output)
    if args.check:
        check_counts(summary)
    if args.register:
        append_register_row(
            repo_root / "Docs" / "ASSET_REGISTER.csv",
            {
                "asset_id": "SORA-NTR-MASTER-ENVIRONMENT-20261207",
                "path": "Artifacts/NTR-Master-Extraction/UnityProject/ExportedProject/Assets; Artifacts/NTREnvironmentAudit",
                "creator_or_source": "Owner-supplied NTR Master Demo V0.1 environment extraction; MuzimiStudio metadata",
                "license": "Owner-stated permission for local reuse; source rights not independently verified",
                "commercial_use": "LOCAL ONLY; commercial redistribution pending",
                "proof_url_or_reference": "Docs/superpowers/specs/2026-12-07-ntr-environment-audit-design.md; Artifacts/NTREnvironmentAudit/NTR_RENDER_BASELINE.json",
                "review_status": "offline catalog generated; Unity source QA and SORA URP integration pending",
            },
        )
    print(json.dumps(summary, ensure_ascii=False, sort_keys=True))


if __name__ == "__main__":
    main()
