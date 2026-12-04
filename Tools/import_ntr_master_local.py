"""Copy the approved NTR Master extraction subset into SORA's local-only area.

The source export stays under Artifacts/. This script copies selected character and
motion assets, follows serialized GUID references for non-code dependencies, and
writes a hash manifest beside the imported files. It never copies scripts, plugins,
DLLs, scenes, or the original build.
"""

from __future__ import annotations

import csv
import hashlib
import re
import shutil
import uuid
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]
SOURCE_ROOT = ROOT / "Artifacts" / "NTR-Master-Extraction" / "UnityProject" / "ExportedProject" / "Assets"
MANIFEST_PATH = ROOT / "Artifacts" / "NTR-Master-Extraction" / "EXTRACTION_MANIFEST.csv"
CANDIDATE_PATH = ROOT / "Artifacts" / "NTR-Master-Extraction" / "SORA_CANDIDATE_ASSETS.csv"
DEST_ROOT = ROOT / "Assets" / "SORA" / "Characters" / "LocalImported" / "NTRMaster"

GUID_RE = re.compile(r"guid: ([0-9a-f]{32})")
META_GUID_RE = re.compile(r"^guid: ([0-9a-f]{32})$", re.MULTILINE)

SELECTED_CATEGORIES = {"Character", "Motion", "AdultAnimation_Quarantine"}
COPYABLE_DEPENDENCIES = {
    "AnimationClip",
    "AnimatorController",
    "Avatar",
    "ComputeShader",
    "Cubemap",
    "Font",
    "GameObject",
    "Material",
    "Mesh",
    "RenderTexture",
    "Shader",
    "Sprite",
    "TerrainLayer",
    "Texture2D",
    "VisualEffectAsset",
}


def sha256(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as handle:
        for chunk in iter(lambda: handle.read(1024 * 1024), b""):
            digest.update(chunk)
    return digest.hexdigest()


def strip_source_animation_events(path: Path) -> None:
    """Remove source-game audio callbacks; SORA owns footstep/audio dispatch."""
    text = path.read_text(encoding="utf-8", errors="ignore")
    normalized = re.sub(
        r"(?ms)^  m_Events:\n.*?(?=^  m_[A-Za-z]|\Z)",
        "  m_Events: []\n",
        text,
    )
    if normalized != text:
        path.write_text(normalized, encoding="utf-8", newline="\n")


def read_rows() -> dict[str, dict[str, str]]:
    with MANIFEST_PATH.open(newline="", encoding="utf-8-sig") as handle:
        return {row["RelativePath"]: row for row in csv.DictReader(handle)}


def read_candidate_paths() -> set[str]:
    with CANDIDATE_PATH.open(newline="", encoding="utf-8-sig") as handle:
        return {
            row["RelativePath"]
            for row in csv.DictReader(handle)
            if row["Category"] in {"Character", "Motion"}
        }


def build_guid_index() -> dict[str, Path]:
    result: dict[str, Path] = {}
    for meta_path in SOURCE_ROOT.rglob("*.meta"):
        asset_path = meta_path.with_suffix("")
        if not asset_path.is_file():
            continue
        match = META_GUID_RE.search(meta_path.read_text(encoding="utf-8", errors="ignore"))
        if match:
            result[match.group(1)] = asset_path
    return result


def destination_path(row: dict[str, str], source_path: Path) -> Path:
    unity_type = row["UnityType"]
    category = row["Category"]
    if unity_type == "AnimationClip":
        folder = "Animations/AdultQuarantine" if category == "AdultAnimation_Quarantine" else "Animations/Neutral"
    else:
        folder = {
            "AnimatorController": "Controllers",
            "Avatar": "Avatars",
            "GameObject": "Prefabs",
            "Material": "Materials",
            "Mesh": "Meshes",
            "Texture2D": "Textures",
            "Sprite": "Textures",
            "Cubemap": "Textures",
            "RenderTexture": "Textures",
            "Font": "Textures",
        }.get(unity_type, f"Dependencies/{unity_type}")
    return DEST_ROOT / folder / source_path.name


def asset_guid(source_path: Path) -> str:
    meta = source_path.with_name(source_path.name + ".meta")
    match = META_GUID_RE.search(meta.read_text(encoding="utf-8", errors="ignore"))
    if not match:
        raise ValueError(f"Missing GUID: {meta}")
    return match.group(1)


def write_neutral_controller(clip_guids: dict[str, str]) -> tuple[Path, str]:
    controller = DEST_ROOT / "Controllers" / "SoraNtrNeutralLocomotion.controller"
    controller.parent.mkdir(parents=True, exist_ok=True)
    meta = controller.with_name(controller.name + ".meta")
    if controller.exists() or meta.exists():
        if not controller.is_file() or not meta.is_file():
            raise FileExistsError(f"Incomplete existing neutral controller: {controller}")
        match = META_GUID_RE.search(meta.read_text(encoding="utf-8", errors="ignore"))
        if not match:
            raise ValueError(f"Missing controller GUID: {meta}")
        return controller, match.group(1)
    controller_guid = "f" + uuid.uuid4().hex[:31]
    states = {
        "locomotion": 1102730242686860875,
        "walk": 1102703437598541787,
        "run": 1102243736805655561,
        "turn_left": 1102412643100011001,
        "turn_right": 1102412643100011002,
    }
    transitions = {
        "idle_walk": 1101724804207875695,
        "idle_run": 1101618682377417806,
        "walk_idle": 1101884547391421755,
        "walk_run": 1101099118695303065,
        "run_walk": 1101061268324235159,
        "run_idle": 1101587765826080250,
        "idle_left": 1102412643100011010,
        "idle_right": 1102412643100011011,
        "turn_left_done": 1102412643100011012,
        "turn_right_done": 1102412643100011013,
    }

    def parameter(name: str, type_id: int, default_float: float = 0) -> str:
        return f"""  - m_Name: {name}
    m_Type: {type_id}
    m_DefaultFloat: {default_float:g}
    m_DefaultInt: 0
    m_DefaultBool: 0
    m_Controller: {{fileID: 9100000}}
"""

    def state(file_id: int, name: str, clip: str, x: int, y: int, transitions_text: str = "") -> str:
        return f"""--- !u!1102 &{file_id}
AnimatorState:
  serializedVersion: 6
  m_ObjectHideFlags: 1
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_Name: {name}
  m_Speed: 1
  m_CycleOffset: 0
  m_Transitions:
{transitions_text or '  []'}
  m_StateMachineBehaviours: []
  m_Position: {{x: {x}, y: {y}, z: 0}}
  m_IKOnFeet: 1
  m_WriteDefaultValues: 1
  m_Mirror: 0
  m_SpeedParameterActive: 0
  m_MirrorParameterActive: 0
  m_CycleOffsetParameterActive: 0
  m_TimeParameterActive: 0
  m_Motion: {{fileID: 7400000, guid: {clip_guids[clip]}, type: 2}}
  m_Tag:
  m_SpeedParameter:
  m_MirrorParameter:
  m_CycleOffsetParameter:
  m_TimeParameter:
"""

    def transition(file_id: int, destination: int, conditions: list[tuple[int, str, float]],
                   duration: float = 0.08, exit_time: float = 0.0, has_exit_time: int = 0) -> str:
        condition_text = "".join(
            f"  - m_ConditionMode: {mode}\n    m_ConditionEvent: {name}\n    m_EventTreshold: {threshold:g}\n"
            for mode, name, threshold in conditions
        )
        conditions_block = "  m_Conditions: []\n" if not conditions else f"  m_Conditions:\n{condition_text}"
        return f"""--- !u!1101 &{file_id}
AnimatorStateTransition:
  serializedVersion: 3
  m_ObjectHideFlags: 1
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_Name:
{conditions_block}  m_DstStateMachine: {{fileID: 0}}
  m_DstState: {{fileID: {destination}}}
  m_Solo: 0
  m_Mute: 0
  m_IsExit: 0
  m_OrderedInterruption: 0
  m_CanTransitionToSelf: 1
  m_TransitionDuration: {duration:g}
  m_TransitionOffset: 0
  m_ExitTime: {exit_time:g}
  m_HasExitTime: {has_exit_time}
  m_HasFixedDuration: 1
  m_InterruptionSource: 0
"""

    locomotion_transitions = "".join(
        f"  - {{fileID: {transitions[name]}}}\n" for name in ("idle_walk", "idle_run", "idle_left", "idle_right")
    )
    walk_transitions = "".join(
        f"  - {{fileID: {transitions[name]}}}\n" for name in ("walk_idle", "walk_run")
    )
    run_transitions = "".join(
        f"  - {{fileID: {transitions[name]}}}\n" for name in ("run_walk", "run_idle")
    )
    turn_left_transitions = f"  - {{fileID: {transitions['turn_left_done']}}}\n"
    turn_right_transitions = f"  - {{fileID: {transitions['turn_right_done']}}}\n"

    body = "%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n"
    body += """--- !u!91 &9100000
AnimatorController:
  serializedVersion: 5
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_Name: SoraNtrNeutralLocomotion
  m_AnimatorParameters:
"""
    for args in (
        ("Speed", 1, 0), ("IsGrounded", 4, 0), ("VerticalSpeed", 1, 0), ("Jump", 9, 0),
        ("Turn", 1, 0), ("GaitRate", 1, 1), ("IdleAction", 9, 0), ("IdleVariant", 3, 0),
        ("MoveStart", 9, 0), ("MoveStop", 9, 0), ("StopFoot", 3, 0), ("Moving", 4, 0),
        ("MotionBlocked", 4, 0), ("UmbrellaOpen", 4, 0), ("UmbrellaBusy", 4, 0),
        ("UmbrellaAdjust", 9, 0), ("Action", 9, 0), ("ActionId", 3, 0), ("Sitting", 4, 0),
        ("Gesture", 9, 0), ("GestureId", 3, 0),
    ):
        body += parameter(*args)
    body += f"""  m_AnimatorLayers:
  - serializedVersion: 5
    m_Name: Base Layer
    m_StateMachine: {{fileID: 1107709254077376921}}
    m_Mask: {{fileID: 0}}
    m_Motions: []
    m_Behaviours: []
    m_BlendingMode: 0
    m_SyncedLayerIndex: -1
    m_DefaultWeight: 1
    m_IKPass: 1
    m_SyncedLayerAffectsTiming: 0
    m_Controller: {{fileID: 9100000}}
"""
    body += f"""--- !u!1107 &1107709254077376921
AnimatorStateMachine:
  serializedVersion: 6
  m_ObjectHideFlags: 1
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_Name: Base Layer
  m_ChildStates:
  - m_State: {{fileID: {states['locomotion']}}}
    m_Position: {{x: 0, y: 0, z: 0}}
  - m_State: {{fileID: {states['walk']}}}
    m_Position: {{x: 260, y: 0, z: 0}}
  - m_State: {{fileID: {states['run']}}}
    m_Position: {{x: 520, y: 0, z: 0}}
  - m_State: {{fileID: {states['turn_left']}}}
    m_Position: {{x: 260, y: 160, z: 0}}
  - m_State: {{fileID: {states['turn_right']}}}
    m_Position: {{x: 520, y: 160, z: 0}}
  m_ChildStateMachines: []
  m_AnyStateTransitions: []
  m_EntryTransitions: []
  m_StateMachineTransitions: {{}}
  m_StateMachineBehaviours: []
  m_AnyStatePosition: {{x: 0, y: -100, z: 0}}
  m_EntryPosition: {{x: 260, y: -100, z: 0}}
  m_ExitPosition: {{x: 520, y: -100, z: 0}}
  m_ParentStateMachinePosition: {{x: 0, y: -200, z: 0}}
  m_DefaultState: {{fileID: {states['locomotion']}}}
"""
    body += state(states["locomotion"], "Locomotion", "idle", 0, 0, locomotion_transitions)
    body += state(states["walk"], "Walk", "walk", 260, 0, walk_transitions)
    body += state(states["run"], "Run", "run", 520, 0, run_transitions)
    body += state(states["turn_left"], "TurnLeft", "turn_left", 260, 160, turn_left_transitions)
    body += state(states["turn_right"], "TurnRight", "turn_right", 520, 160, turn_right_transitions)
    body += transition(transitions["idle_walk"], states["walk"], [(3, "Speed", 0.1)])
    body += transition(transitions["idle_run"], states["run"], [(3, "Speed", 2.0)])
    body += transition(transitions["walk_idle"], states["locomotion"], [(4, "Speed", 0.1)])
    body += transition(transitions["walk_run"], states["run"], [(3, "Speed", 2.0)])
    body += transition(transitions["run_walk"], states["walk"], [(4, "Speed", 2.0), (3, "Speed", 0.1)])
    body += transition(transitions["run_idle"], states["locomotion"], [(4, "Speed", 0.1)])
    body += transition(transitions["idle_left"], states["turn_left"], [(4, "Speed", 0.8), (4, "Turn", -20), (1, "IsGrounded", 0)])
    body += transition(transitions["idle_right"], states["turn_right"], [(4, "Speed", 0.8), (3, "Turn", 20), (1, "IsGrounded", 0)])
    body += transition(transitions["turn_left_done"], states["locomotion"], [], duration=0.12, exit_time=0.85, has_exit_time=1)
    body += transition(transitions["turn_right_done"], states["locomotion"], [], duration=0.12, exit_time=0.85, has_exit_time=1)
    controller.write_text(body, encoding="utf-8", newline="\n")
    meta.write_text(
        "fileFormatVersion: 2\n"
        f"guid: {controller_guid}\n"
        "NativeFormatImporter:\n"
        "  externalObjects: {}\n"
        "  mainObjectFileID: 9100000\n"
        "  userData: \n"
        "  assetBundleName: \n"
        "  assetBundleVariant: \n",
        encoding="utf-8",
        newline="\n",
    )
    return controller, controller_guid


def write_ntr_gameplay_controller(clip_guids: dict[str, str]) -> tuple[Path, str]:
    """Clone SORA gameplay state machine and replace neutral body motions with NTR clips."""
    controller = DEST_ROOT / "Controllers" / "SoraNtrGameplay.controller"
    meta = controller.with_name(controller.name + ".meta")
    if controller.exists() and meta.exists():
        match = META_GUID_RE.search(meta.read_text(encoding="utf-8", errors="ignore"))
        if not match:
            raise ValueError(f"Missing controller GUID: {meta}")
        return controller, match.group(1)
    source = ROOT / "Assets" / "SORA" / "Characters" / "LocalImported" / "PlayableLocomotion.controller"
    if not source.is_file():
        raise FileNotFoundError(f"Missing SORA gameplay controller: {source}")
    text = source.read_text(encoding="utf-8", errors="ignore")
    text = re.sub(r"(^  m_Name: )PlayableLocomotion$", r"\1SoraNtrGameplay", text, flags=re.MULTILINE)
    replacements = {
        "IdleLookAround": clip_guids["idle_variant_a"],
        "IdleStretch": clip_guids["idle_variant_b"],
        "TurnLeft": clip_guids["turn_left"],
        "TurnRight": clip_guids["turn_right"],
        "SitDown": clip_guids["sit_start"],
        "SitIdle": clip_guids["sit_idle"],
        "StandUp": clip_guids["sit_loop"],
        "Wave": clip_guids["gesture"],
        "Nod": clip_guids["gesture"],
        "Shake": clip_guids["gesture"],
    }
    blocks = re.split(r"(?=--- !u!\d+ &)", text)
    for index, block in enumerate(blocks):
        if "AnimatorState:" not in block:
            continue
        name = re.search(r"^  m_Name: (.*)$", block, re.MULTILINE)
        if name is None or name.group(1) not in replacements:
            continue
        block = re.sub(
            r"^  m_Motion: .*$",
            f"  m_Motion: {{fileID: 7400000, guid: {replacements[name.group(1)]}, type: 2}}",
            block,
            flags=re.MULTILINE,
        )
        blocks[index] = block
    text = "".join(blocks)
    blocks = re.split(r"(?=--- !u!\d+ &)", text)
    for index, block in enumerate(blocks):
        if "BlendTree:" not in block or "m_Name: Locomotion speed" not in block:
            continue
        motions = iter((clip_guids["idle"], clip_guids["walk"], clip_guids["run"], clip_guids["run"]))
        block = re.sub(
            r"(^    m_Motion: )\{fileID: [^\n]+\}$",
            lambda match: f"    m_Motion: {{fileID: 7400000, guid: {next(motions)}, type: 2}}",
            block,
            flags=re.MULTILINE,
        )
        blocks[index] = block
    text = "".join(blocks)
    # Remaining SORA action and umbrella states use neutral idle until NTR-specific
    # gameplay clips pass Unity retarget and contact review.
    text = text.replace("guid: 00c22610dd04bb64fb89983bc6c71511", f"guid: {clip_guids['idle']}")
    controller.parent.mkdir(parents=True, exist_ok=True)
    controller.write_text(text, encoding="utf-8", newline="\n")
    controller_guid = "a" + uuid.uuid4().hex[:31]
    meta.write_text(
        "fileFormatVersion: 2\n"
        f"guid: {controller_guid}\n"
        "NativeFormatImporter:\n"
        "  externalObjects: {}\n"
        "  userData: \n"
        "  assetBundleName: \n"
        "  assetBundleVariant: \n",
        encoding="utf-8",
        newline="\n",
    )
    return controller, controller_guid


def add_preview_animator(prefab: Path, avatar_guid: str, controller_guid: str) -> None:
    text = prefab.read_text(encoding="utf-8")
    game_object = re.search(
        r"^--- !u!1 &(\d+)\nGameObject:\n.*?^  m_Component:\n(?P<components>(?:^  - component:[^\r\n]*\r?\n)+)",
        text,
        re.S | re.M,
    )
    if not game_object:
        return
    root_id = game_object.group(1)
    animator_id = str(950000000000000000 + int(root_id[-6:]))
    components = game_object.group("components")
    if f"fileID: {animator_id}" not in components:
        components += f"  - component: {{fileID: {animator_id}}}\n"
    text = text[:game_object.start("components")] + components + text[game_object.end("components"):]
    marker = f"--- !u!95 &{animator_id}"
    if marker in text:
        text = text[:text.index(marker)]
    text += f"""--- !u!95 &{animator_id}
Animator:
  serializedVersion: 7
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {root_id}}}
  m_Enabled: 1
  m_Avatar: {{fileID: 9000000, guid: {avatar_guid}, type: 2}}
  m_Controller: {{fileID: 9100000, guid: {controller_guid}, type: 2}}
  m_CullingMode: 0
  m_UpdateMode: 0
  m_ApplyRootMotion: 0
  m_LinearVelocityBlending: 0
  m_StabilizeFeet: 1
  m_AnimatePhysics: 0
  m_WarningMessage:
  m_HasTransformHierarchy: 1
  m_AllowConstantClipSamplingOptimization: 1
  m_KeepAnimatorStateOnDisable: 0
  m_WriteDefaultValuesOnDisable: 0
"""
    prefab.write_text(text, encoding="utf-8", newline="\n")


def make_preview(source_prefab: Path, destination: Path, avatar_guid: str, controller_guid: str) -> None:
    if destination.exists() or destination.with_name(destination.name + ".meta").exists():
        if not destination.is_file() or not destination.with_name(destination.name + ".meta").is_file():
            raise FileExistsError(f"Incomplete existing preview: {destination}")
        add_preview_animator(destination, avatar_guid, controller_guid)
        return
    destination.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(source_prefab, destination)
    strip_prohibited_components(destination)
    add_preview_animator(destination, avatar_guid, controller_guid)
    destination.with_name(destination.name + ".meta").write_text(
        "fileFormatVersion: 2\n"
        f"guid: {uuid.uuid4().hex}\n"
        "PrefabImporter:\n"
        "  externalObjects: {}\n"
        "  userData: \n"
        "  assetBundleName: \n"
        "  assetBundleVariant: \n",
        encoding="utf-8",
        newline="\n",
    )


def make_resource_prefab(preview: Path, destination: Path, avatar_guid: str, controller_guid: str) -> None:
    """Create a local Resources entry without duplicating source GUIDs."""
    if destination.exists() or destination.with_name(destination.name + ".meta").exists():
        if not destination.is_file() or not destination.with_name(destination.name + ".meta").is_file():
            raise FileExistsError(f"Incomplete Resources prefab: {destination}")
        add_preview_animator(destination, avatar_guid, controller_guid)
        return
    destination.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(preview, destination)
    destination.with_name(destination.name + ".meta").write_text(
        "fileFormatVersion: 2\n"
        f"guid: {uuid.uuid4().hex}\n"
        "PrefabImporter:\n"
        "  externalObjects: {}\n"
        "  userData: \n"
        "  assetBundleName: \n"
        "  assetBundleVariant: \n",
        encoding="utf-8",
        newline="\n",
    )


def write_local_readme() -> None:
    character_dir = DEST_ROOT / "Characters"
    character_dir.mkdir(parents=True, exist_ok=True)
    character_readme = character_dir / "README.md"
    if not character_readme.exists():
        character_readme.write_text(
        """# Character grouping

The source character prefabs stay under `Prefabs/`. This folder records the
grouping without duplicating mesh or material files.

- Shinano Servant uses `Prefabs/Shinano_Servant.prefab`.
- Shinano Cloth uses `Prefabs/Shinano_Cloth.prefab`.
- Local neutral previews are under `Prefabs/Preview/`.
""",
        encoding="utf-8",
        newline="\n",
    )
    character_readme_meta = character_dir / "README.md.meta"
    if not character_readme_meta.exists():
        character_readme_meta.write_text(
            "fileFormatVersion: 2\n"
            f"guid: {uuid.uuid4().hex}\n"
            "TextScriptImporter:\n"
            "  externalObjects: {}\n"
            "  userData: \n"
            "  assetBundleName: \n"
            "  assetBundleVariant: \n",
            encoding="utf-8",
            newline="\n",
        )
    readme = DEST_ROOT / "README.md"
    if not readme.exists():
        readme.write_text(
        """# NTR Master local-only import

Copied from `Artifacts/NTR-Master-Extraction/UnityProject/ExportedProject/Assets`.
This directory is ignored by Git and stays local to the owner's Unity checkout.

- `Prefabs/Shinano_Servant.prefab` and `Prefabs/Shinano_Cloth.prefab` preserve source YAML and source GUIDs.
- `Characters/` records the character grouping without duplicating source assets.
- `Prefabs/Preview/` contains local preview copies with prohibited source scripts removed and the SORA neutral adapter attached.
- `Resources/SoraCharacters/` contains local runtime copies for the optional Akiko model menu entries.
- `Animations/Neutral/` contains 32 non-quarantine clips.
- `Animations/AdultQuarantine/` contains 41 adult clips. They are not referenced by preview assets or gameplay.
- `Controllers/` contains all 14 extracted controllers plus `SoraNtrNeutralLocomotion.controller`.
- `LOCAL_IMPORT_MANIFEST.csv` records source path, target path, GUID, SHA-256, metadata hash and quarantine status.
- `LOCAL_IMPORT_OMITTED_REFERENCES.csv` records source code/plugin references intentionally omitted.
- `NEUTRAL_REVIEW.csv` lists the requested neutral clips and marks Unity retarget/contact verification as pending.

Owner confirmation grants local reuse permission. Commercial redistribution review remains pending.
""",
        encoding="utf-8",
        newline="\n",
    )
    meta = DEST_ROOT / "README.md.meta"
    if not meta.exists():
        meta.write_text(
            "fileFormatVersion: 2\n"
            f"guid: {uuid.uuid4().hex}\n"
            "TextScriptImporter:\n"
            "  externalObjects: {}\n"
            "  userData: \n"
            "  assetBundleName: \n"
            "  assetBundleVariant: \n",
            encoding="utf-8",
            newline="\n",
        )


def write_neutral_review() -> None:
    bound = {
        "Shinano_Idle01_breathing.anim": "idle",
        "KA_Walk04.anim": "walk",
        "KA_Run01.anim": "run",
        "KA_TurnLeft_90.anim": "turn-left",
        "KA_TurnRight_90.anim": "turn-right",
    }
    names = [
        "idle.anim", "walk.anim", "run.anim", "Walking.anim", "Running.anim",
        "KA_Run01.anim", "KA_Walk04.anim", "KA_TurnLeft_90.anim", "KA_TurnRight_90.anim",
        "left turn 90.anim", "right turn 90.anim", "Ren_Sitting_Idle.anim",
        "Ren_Sitting_Sleep_Start.anim", "Ren_Sitting_Sleep_Loop.anim",
        "Shinano_Idle01_breathing.anim", "Shinano_Idle19_ShyRefusal.anim",
        "Shinano_Idle41_CuteShyPose.anim", "Shy_4.anim",
    ]
    path = DEST_ROOT / "NEUTRAL_REVIEW.csv"
    if path.exists():
        return
    with path.open("w", newline="", encoding="utf-8") as handle:
        writer = csv.DictWriter(handle, fieldnames=["clip", "source_relative_path", "bound_to_sora_adapter", "retarget_status", "review_status"])
        writer.writeheader()
        for name in names:
            writer.writerow({
                "clip": name,
                "source_relative_path": f"AnimationClip/{name}",
                "bound_to_sora_adapter": bound.get(name, ""),
                "retarget_status": "not verified without Unity Editor",
                "review_status": "copied; Unity preview pending",
            })
    meta = path.with_name(path.name + ".meta")
    meta.write_text(
        "fileFormatVersion: 2\n"
        f"guid: {uuid.uuid4().hex}\n"
        "TextScriptImporter:\n"
        "  externalObjects: {}\n"
        "  userData: \n"
        "  assetBundleName: \n"
        "  assetBundleVariant: \n",
        encoding="utf-8",
        newline="\n",
    )


def ensure_folder_metas() -> None:
    directories = [DEST_ROOT, *[path for path in DEST_ROOT.rglob("*") if path.is_dir()]]
    for directory in sorted(directories, key=str):
        meta = directory.with_name(directory.name + ".meta")
        if meta.exists():
            continue
        meta.write_text(
            "fileFormatVersion: 2\n"
            f"guid: {uuid.uuid4().hex}\n"
            "folderAsset: yes\n"
            "timeCreated: 1796285485\n"
            "licenseType: Free\n"
            "DefaultImporter:\n"
            "  externalObjects: {}\n"
            "  userData: \n"
            "  assetBundleName: \n"
            "  assetBundleVariant: \n",
            encoding="utf-8",
            newline="\n",
        )


def strip_prohibited_components(prefab: Path) -> None:
    prohibited = {
        "7a01117269fb71d5027510036085eda9",
        "cbd1e24286cefc54263590e2628cae7e",
        "e5660d2d0647700577e6f1ea9a389393",
        "e75672d64c0708663700f592407d25fe",
        "ab57a9538f4798ea3e3076baee09d1af",
    }
    text = prefab.read_text(encoding="utf-8")
    blocks = re.split(r"(?=--- !u!\d+ &)", text)
    removed_ids = {
        match.group(1)
        for block in blocks
        if any(f"guid: {guid}" in block for guid in prohibited)
        for match in [re.match(r"--- !u!\d+ &(-?\d+)", block)]
        if match
    }
    text = "".join(
        block for block in blocks
        if not any(f"guid: {guid}" in block for guid in prohibited)
    )
    for file_id in removed_ids:
        text = re.sub(rf"^  - component: \{{fileID: {re.escape(file_id)}\}}\n", "", text, flags=re.MULTILINE)
    prefab.write_text(
        text,
        encoding="utf-8",
        newline="\n",
    )


def main() -> None:
    rows = read_rows()
    candidate_paths = read_candidate_paths()
    guid_index = build_guid_index()
    selected: dict[Path, dict[str, str]] = {
        SOURCE_ROOT / relative: row
        for relative, row in rows.items()
        if row["Category"] == "AdultAnimation_Quarantine" or relative in candidate_paths
    }
    queue = list(selected)
    omitted: list[dict[str, str]] = []

    while queue:
        source_path = queue.pop()
        try:
            text = source_path.read_text(encoding="utf-8", errors="ignore")
        except OSError:
            continue
        for guid in sorted(set(GUID_RE.findall(text))):
            dependency = guid_index.get(guid)
            if dependency is None:
                continue
            relative = dependency.relative_to(SOURCE_ROOT).as_posix()
            row = rows.get(relative)
            if row is None:
                continue
            if row["Category"] in SELECTED_CATEGORIES:
                if dependency not in selected:
                    selected[dependency] = row
                    queue.append(dependency)
                continue
            if row["UnityType"] not in COPYABLE_DEPENDENCIES:
                omitted.append({
                    "referenced_from": source_path.relative_to(SOURCE_ROOT).as_posix(),
                    "guid": guid,
                    "source_relative_path": relative,
                    "category": row["Category"],
                    "unity_type": row["UnityType"],
                    "reason": "code/plugin or unsupported dependency; intentionally omitted",
                })
                continue
            if dependency not in selected:
                selected[dependency] = row
                queue.append(dependency)

    manifest_rows: list[dict[str, str]] = []
    for source_path, row in sorted(selected.items(), key=lambda item: str(item[0]).lower()):
        destination = destination_path(row, source_path)
        destination.parent.mkdir(parents=True, exist_ok=True)
        asset_status = "local-only copied"
        if not destination.exists():
            shutil.copy2(source_path, destination)
        elif sha256(destination) != sha256(source_path):
            asset_status = "local-only existing preserved; Unity-normalized payload"
        if row["UnityType"] == "AnimationClip" and row["Category"] == "Motion":
            strip_source_animation_events(destination)
        source_meta = source_path.with_name(source_path.name + ".meta")
        destination_meta = destination.with_name(destination.name + ".meta")
        if not source_meta.is_file():
            raise FileNotFoundError(f"Missing source meta: {source_meta}")
        if not destination_meta.exists():
            shutil.copy2(source_meta, destination_meta)
        elif sha256(destination_meta) != sha256(source_meta):
            asset_status = "local-only existing preserved; Unity-normalized payload/meta"
        meta_text = source_meta.read_text(encoding="utf-8", errors="ignore")
        guid_match = META_GUID_RE.search(meta_text)
        if not guid_match:
            raise ValueError(f"Missing GUID: {source_meta}")
        manifest_rows.append({
            "source_relative_path": source_path.relative_to(SOURCE_ROOT).as_posix(),
            "destination_relative_path": destination.relative_to(ROOT).as_posix(),
            "category": row["Category"],
            "unity_type": row["UnityType"],
            "guid": guid_match.group(1),
            "bytes": str(source_path.stat().st_size),
            "sha256": sha256(destination),
            "meta_sha256": sha256(destination_meta),
            "quarantine": "true" if row["Category"] == "AdultAnimation_Quarantine" else "false",
            "status": asset_status,
        })

    DEST_ROOT.mkdir(parents=True, exist_ok=True)
    for filename, guid in (
        ("LOCAL_IMPORT_MANIFEST.csv", "d" + uuid.uuid4().hex[:31]),
        ("LOCAL_IMPORT_OMITTED_REFERENCES.csv", "e" + uuid.uuid4().hex[:31]),
    ):
        meta = DEST_ROOT / (filename + ".meta")
        if not meta.exists():
            meta.write_text(
                "fileFormatVersion: 2\n"
                f"guid: {guid}\n"
                "TextScriptImporter:\n"
                "  externalObjects: {}\n"
                "  userData: \n"
                "  assetBundleName: \n"
                "  assetBundleVariant: \n",
                encoding="utf-8",
                newline="\n",
            )
    omitted_path = DEST_ROOT / "LOCAL_IMPORT_OMITTED_REFERENCES.csv"
    if not omitted_path.exists():
        with omitted_path.open("w", newline="", encoding="utf-8") as handle:
            fields = ["referenced_from", "guid", "source_relative_path", "category", "unity_type", "reason"]
            writer = csv.DictWriter(handle, fieldnames=fields)
            writer.writeheader()
            unique_omitted = {tuple(sorted(item.items())) for item in omitted}
            writer.writerows(dict(item) for item in sorted(unique_omitted))
    else:
        unique_omitted = {tuple(sorted(item.items())) for item in omitted}

    neutral_names = {
        "idle": "AnimationClip/Shinano_Idle01_breathing.anim",
        "walk": "AnimationClip/KA_Walk04.anim",
        "run": "AnimationClip/KA_Run01.anim",
        "turn_left": "AnimationClip/KA_TurnLeft_90.anim",
        "turn_right": "AnimationClip/KA_TurnRight_90.anim",
        "idle_variant_a": "AnimationClip/Shinano_Idle19_ShyRefusal.anim",
        "idle_variant_b": "AnimationClip/Shinano_Idle41_CuteShyPose.anim",
        "sit_start": "AnimationClip/Ren_Sitting_Sleep_Start.anim",
        "sit_idle": "AnimationClip/Ren_Sitting_Idle.anim",
        "sit_loop": "AnimationClip/Ren_Sitting_Sleep_Loop.anim",
        "gesture": "AnimationClip/Shy_4.anim",
    }
    neutral_clip_guids = {name: asset_guid(SOURCE_ROOT / relative) for name, relative in neutral_names.items()}
    _, neutral_controller_guid = write_neutral_controller(neutral_clip_guids)
    _, gameplay_controller_guid = write_ntr_gameplay_controller(neutral_clip_guids)
    avatar_guid = asset_guid(SOURCE_ROOT / "Avatar/Shinano_kisekaeAvatar.asset")
    previews = []
    for prefab_name in ("Shinano_Cloth.prefab", "Shinano_Servant.prefab"):
        source_prefab = DEST_ROOT / "Prefabs" / prefab_name
        preview = DEST_ROOT / "Prefabs" / "Preview" / prefab_name.replace(
            ".prefab", "_NeutralPreview.prefab"
        )
        make_preview(source_prefab, preview, avatar_guid, gameplay_controller_guid)
        previews.append(preview)
    resources = []
    for preview, model_id in zip(previews, ("ShinanoServantNTR", "ShinanoClothNTR")):
        resource = DEST_ROOT / "Resources" / "SoraCharacters" / f"{model_id}.prefab"
        make_resource_prefab(preview, resource, avatar_guid, gameplay_controller_guid)
        resources.append(resource)

    for row in manifest_rows:
        destination = ROOT / row["destination_relative_path"]
        if destination.is_file():
            row["bytes"] = str(destination.stat().st_size)
            row["sha256"] = sha256(destination)
    generated_controller = DEST_ROOT / "Controllers" / "SoraNtrNeutralLocomotion.controller"
    generated_meta = generated_controller.with_name(generated_controller.name + ".meta")
    manifest_rows.append({
        "source_relative_path": "SORA-generated neutral adapter",
        "destination_relative_path": generated_controller.relative_to(ROOT).as_posix(),
        "category": "SORA",
        "unity_type": "AnimatorController",
        "guid": neutral_controller_guid,
        "bytes": str(generated_controller.stat().st_size),
        "sha256": sha256(generated_controller),
        "meta_sha256": sha256(generated_meta),
        "quarantine": "false",
        "status": "local-only generated; preview binding only",
    })
    gameplay_controller = DEST_ROOT / "Controllers" / "SoraNtrGameplay.controller"
    gameplay_meta = gameplay_controller.with_name(gameplay_controller.name + ".meta")
    manifest_rows.append({
        "source_relative_path": "SORA-generated NTR gameplay controller",
        "destination_relative_path": gameplay_controller.relative_to(ROOT).as_posix(),
        "category": "SORA",
        "unity_type": "AnimatorController",
        "guid": META_GUID_RE.search(gameplay_meta.read_text(encoding="utf-8")).group(1),
        "bytes": str(gameplay_controller.stat().st_size),
        "sha256": sha256(gameplay_controller),
        "meta_sha256": sha256(gameplay_meta),
        "quarantine": "false",
        "status": "local-only generated; NTR neutral locomotion bound to SORA gameplay states",
    })
    for preview in previews:
        preview_meta = preview.with_name(preview.name + ".meta")
        manifest_rows.append({
            "source_relative_path": "SORA-generated preview copy",
            "destination_relative_path": preview.relative_to(ROOT).as_posix(),
            "category": "SORA",
            "unity_type": "GameObject",
            "guid": META_GUID_RE.search(preview_meta.read_text(encoding="utf-8")).group(1),
            "bytes": str(preview.stat().st_size),
            "sha256": sha256(preview),
            "meta_sha256": sha256(preview_meta),
            "quarantine": "false",
            "status": "local-only generated preview; prohibited code removed",
        })
    for resource in resources:
        resource_meta = resource.with_name(resource.name + ".meta")
        manifest_rows.append({
            "source_relative_path": "SORA-generated runtime character copy",
            "destination_relative_path": resource.relative_to(ROOT).as_posix(),
            "category": "SORA",
            "unity_type": "GameObject",
            "guid": META_GUID_RE.search(resource_meta.read_text(encoding="utf-8")).group(1),
            "bytes": str(resource.stat().st_size),
            "sha256": sha256(resource),
            "meta_sha256": sha256(resource_meta),
            "quarantine": "false",
            "status": "local-only generated Resources prefab; NTR gameplay controller bound",
        })
    write_local_readme()
    write_neutral_review()
    ensure_folder_metas()
    neutral_review = DEST_ROOT / "NEUTRAL_REVIEW.csv"
    neutral_review_meta = neutral_review.with_name(neutral_review.name + ".meta")
    manifest_rows.append({
        "source_relative_path": "SORA-generated neutral review checklist",
        "destination_relative_path": neutral_review.relative_to(ROOT).as_posix(),
        "category": "SORA",
        "unity_type": "TextAsset",
        "guid": META_GUID_RE.search(neutral_review_meta.read_text(encoding="utf-8")).group(1),
        "bytes": str(neutral_review.stat().st_size),
        "sha256": sha256(neutral_review),
        "meta_sha256": sha256(neutral_review_meta),
        "quarantine": "false",
        "status": "local-only review checklist; Unity retarget/contact verification pending",
    })
    final_manifest = DEST_ROOT / "LOCAL_IMPORT_MANIFEST.csv"
    with final_manifest.open("w", newline="", encoding="utf-8") as handle:
        fields = list(manifest_rows[0])
        writer = csv.DictWriter(handle, fieldnames=fields)
        writer.writeheader()
        writer.writerows(manifest_rows)

    print(f"copied={len(manifest_rows)} omitted_references={len(unique_omitted)}")
    for category in sorted(SELECTED_CATEGORIES):
        print(category, sum(1 for row in manifest_rows if row["category"] == category))


if __name__ == "__main__":
    main()
