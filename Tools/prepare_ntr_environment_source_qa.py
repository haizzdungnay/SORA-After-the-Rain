"""Prepare an isolated source-QA record without copying source code into SORA."""

from __future__ import annotations

import argparse
import json
import shutil
from pathlib import Path


SOURCE_EDITOR = "2022.3.33f1c1"


def count_files(root: Path, suffixes: tuple[str, ...]) -> int:
    if not root.exists():
        return 0
    return sum(1 for path in root.rglob("*") if path.is_file() and path.suffix.lower() in suffixes)


def verify_sora_staging_isolation(repo_root: Path, source_scripts: int, source_plugins: int, output: Path) -> dict[str, object]:
    staging_path = (repo_root / "Assets" / "SORA" / "Environment" / "LocalImported" / "NTRMaster").resolve()
    staging_scripts = count_files(staging_path, (".cs",))
    staging_plugins = count_files(staging_path, (".dll", ".so", ".dylib"))
    if staging_scripts > 0 or staging_plugins > 0:
        raise ValueError(
            f"Source script/plugin files found under SORA staging ({staging_path}): "
            f"{staging_scripts} scripts, {staging_plugins} plugins"
        )
    proof = {
        "sora_staging_path": str(staging_path),
        "exists": staging_path.exists(),
        "sora_staging_scripts_count": staging_scripts,
        "sora_staging_plugins_count": staging_plugins,
        "source_scripts_count": source_scripts,
        "source_plugins_count": source_plugins,
        "isolation_verified": True,
    }
    (output / "sora-staging-isolation-proof.json").write_text(
        json.dumps(proof, ensure_ascii=False, indent=2) + "\n", encoding="utf-8"
    )
    return proof


def install_capture_script(repo_root: Path, capture_dest: Path) -> Path:
    resolved_dest = capture_dest.resolve()
    forbidden = (repo_root / "Assets" / "SORA").resolve()
    if resolved_dest == forbidden or forbidden in resolved_dest.parents:
        raise ValueError("Capture script destination cannot be inside Assets/SORA")
    template = Path(__file__).resolve().with_name("NtrEnvironmentSourceQaCapture.cs.template")
    if not template.is_file():
        raise FileNotFoundError(template)
    resolved_dest.mkdir(parents=True, exist_ok=True)
    target = resolved_dest / "NtrEnvironmentSourceQaCapture.cs"
    shutil.copyfile(template, target)
    return target


def prepare(
    repo_root: Path,
    source_root: Path,
    output: Path,
    unity_exe: Path | None = None,
    install_capture: bool = False,
    capture_dest: Path | None = None,
) -> dict[str, object]:
    source_project = source_root / "UnityProject" / "ExportedProject"
    version_file = source_project / "ProjectSettings" / "ProjectVersion.txt"
    if not version_file.is_file():
        raise FileNotFoundError(version_file)
    version = version_file.read_text(encoding="utf-8", errors="ignore").strip()
    if version != f"m_EditorVersion: {SOURCE_EDITOR}":
        raise ValueError(f"Unexpected source editor version: {version}")
    resolved_output = output.resolve()
    forbidden = (repo_root / "Assets" / "SORA").resolve()
    if resolved_output == forbidden or forbidden in resolved_output.parents:
        raise ValueError("Source QA output cannot be inside Assets/SORA")

    output.mkdir(parents=True, exist_ok=True)
    (output / "Captures").mkdir(exist_ok=True)
    (output / "Logs").mkdir(exist_ok=True)
    (output / "QAProject").mkdir(exist_ok=True)
    source_assets = source_project / "Assets"
    packages = source_project / "Packages" / "manifest.json"
    source_scripts = count_files(source_assets, (".cs",))
    source_plugins = count_files(source_assets, (".dll", ".so", ".dylib"))
    verify_sora_staging_isolation(repo_root, source_scripts, source_plugins, output)

    has_editor = bool(unity_exe and unity_exe.is_file())
    if install_capture:
        if not has_editor and capture_dest is None:
            raise ValueError("--install-capture-script requires a valid --unity-exe or explicit --capture-dest")
        dest = capture_dest or (source_assets / "Editor")
        install_capture_script(repo_root, dest)

    status = "ready_for_source_editor" if has_editor else "BLOCKED_MISSING_SOURCE_EDITOR"
    blocker = f"Unity {SOURCE_EDITOR} executable not found on this machine" if status.startswith("BLOCKED") else ""
    record = {
        "source_project": str(source_project),
        "source_editor": SOURCE_EDITOR,
        "source_packages_manifest": str(packages),
        "source_scripts_count": source_scripts,
        "source_plugins_count": source_plugins,
        "sora_staging_path": str(repo_root / "Assets" / "SORA" / "Environment" / "LocalImported" / "NTRMaster"),
        "source_files_copied_to_sora": False,
        "unity_exe": str(unity_exe) if unity_exe else "",
        "status": status,
        "blocker": blocker,
        "capture_contract": "Captures/<scene>/<camera>_<resolution>_<editor>.png",
    }
    (output / "source-qa-status.json").write_text(json.dumps(record, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    if status == "BLOCKED_MISSING_SOURCE_EDITOR":
        log_path = output / "Logs" / f"source-qa-{SOURCE_EDITOR}.log"
        log_path.write_text(
            f"[BLOCKED_MISSING_SOURCE_EDITOR] Unity {SOURCE_EDITOR} executable not found on this machine.\n"
            f"Source project checked: {source_project}\n"
            "No source Unity scene captures were generated; fake/substitute screenshots are prohibited.\n",
            encoding="utf-8",
        )
    if packages.is_file():
        shutil.copyfile(packages, output / "source-packages-manifest.json")
    return record


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser()
    parser.add_argument("--root", type=Path, default=Path.cwd())
    parser.add_argument("--source-root", type=Path)
    parser.add_argument("--output", type=Path)
    parser.add_argument("--unity-exe", type=Path)
    parser.add_argument("--install-capture-script", action="store_true")
    parser.add_argument("--capture-dest", type=Path)
    return parser.parse_args()


def main() -> None:
    args = parse_args()
    root = args.root.resolve()
    source = (args.source_root or root / "Artifacts" / "NTR-Master-Extraction").resolve()
    output = (args.output or root / "Artifacts" / "NTREnvironmentAudit").resolve()
    print(
        json.dumps(
            prepare(
                root,
                source,
                output,
                args.unity_exe,
                install_capture=args.install_capture_script,
                capture_dest=args.capture_dest,
            ),
            ensure_ascii=False,
            sort_keys=True,
        )
    )


if __name__ == "__main__":
    main()
