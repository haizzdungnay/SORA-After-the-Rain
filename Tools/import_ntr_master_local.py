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
    "Sprite",
    "TerrainLayer",
    "Texture2D",
    "VisualEffectAsset",
}

URP_LIT_SHADER_GUID = "933532a4fcc9baf4fa0491de14d08ed7"

REQUIRED_SHINANO_SOURCES = (
    "Mesh/Body.asset",
    "Mesh/Body_base.asset",
    "Mesh/Hair_base.asset",
    "Mesh/Hair_back.asset",
    "Mesh/Hair_side.asset",
    "Mesh/Hair_bang.asset",
    "Mesh/Cloth_under_bra_0.asset",
    "Mesh/Cloth_under_shorts_0.asset",
    "Texture2D/Shinano_body_flat.png",
    "Texture2D/Shinano_face_kikyo.png",
    "Texture2D/Shinano_face.png",
    "Texture2D/Shinano_face_alpha_mask.png",
    "Texture2D/Shinano_hair_white.png",
    "Texture2D/Shinano_hair_normal.png",
    "Texture2D/Shinano_costume.png",
    "Texture2D/Shinano_costume_white.png",
    "Texture2D/Shinano_costume_normal.png",
    "Texture2D/LatexServant_Albedo.png",
    "Texture2D/LatexServant_Normal.png",
    "Material/Shinano_body_clip.mat",
    "Material/Shinano_face_eye_kikyo.mat",
    "Material/Shinano_face_alpha.mat",
    "Material/Shinano_hair_white.mat",
    "Material/Shinano_costume.mat",
    "Material/Shinano_costume _white.mat",
    "Material/_SS_Shinano_LatexServant.mat",
)

PROHIBITED_MATERIAL_NAMES = (
    "Shinano_body_R18.mat",
    "Shinano_R18_parts.mat",
    "Shinano_anal.mat",
    "Shinano_body_anal.mat",
    "Shinano_anal.png",
    "Shinano_body.png",
)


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
    """Clone SORA gameplay state machine and replace verified neutral body motions with NTR clips."""
    controller = DEST_ROOT / "Resources" / "SoraCharacters" / "SoraNtrGameplay.controller"
    meta = controller.with_name(controller.name + ".meta")
    legacy_controller = DEST_ROOT / "Controllers" / "SoraNtrGameplay.controller"
    legacy_meta = legacy_controller.with_name(legacy_controller.name + ".meta")

    controller_guid = None
    if meta.is_file():
        match = META_GUID_RE.search(meta.read_text(encoding="utf-8", errors="ignore"))
        if match:
            controller_guid = match.group(1)
    elif legacy_meta.is_file():
        match = META_GUID_RE.search(legacy_meta.read_text(encoding="utf-8", errors="ignore"))
        if match:
            controller_guid = match.group(1)
    if controller_guid is None:
        controller_guid = "a" + uuid.uuid4().hex[:31]

    if legacy_controller.exists():
        legacy_controller.unlink()
    if legacy_meta.exists():
        legacy_meta.unlink()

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
        motions = iter((clip_guids["idle"], clip_guids["walk"], clip_guids["jog"], clip_guids["run"]))
        block = re.sub(
            r"(^    m_Motion: )\{fileID: [^\n]+\}$",
            lambda match: f"    m_Motion: {{fileID: 7400000, guid: {next(motions)}, type: 2}}",
            block,
            flags=re.MULTILINE,
        )
        blocks[index] = block
    text = "".join(blocks)
    controller.parent.mkdir(parents=True, exist_ok=True)
    controller.write_text(text, encoding="utf-8", newline="\n")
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


def cleanup_dummy_shaders() -> None:
    shader_dir = DEST_ROOT / "Dependencies" / "Shader"
    if shader_dir.is_dir():
        for shader_file in list(shader_dir.glob("*.shader")):
            content = shader_file.read_text(encoding="utf-8", errors="ignore")
            if "//DummyShaderTextExporter" in content:
                shader_file.unlink()
                meta = shader_file.with_name(shader_file.name + ".meta")
                if meta.exists():
                    meta.unlink()
        if not any(shader_dir.iterdir()):
            shader_dir.rmdir()
            shader_dir_meta = shader_dir.with_name(shader_dir.name + ".meta")
            if shader_dir_meta.exists():
                shader_dir_meta.unlink()
    deps_dir = DEST_ROOT / "Dependencies"
    if deps_dir.is_dir() and not any(deps_dir.iterdir()):
        deps_dir.rmdir()
        deps_meta = deps_dir.with_name(deps_dir.name + ".meta")
        if deps_meta.exists():
            deps_meta.unlink()


def set_normal_map_metas() -> None:
    for name in ("Shinano_hair_normal.png.meta", "Shinano_costume_normal.png.meta", "LatexServant_Normal.png.meta"):
        meta = DEST_ROOT / "Textures" / name
        if not meta.is_file():
            continue
        text = meta.read_text(encoding="utf-8", errors="ignore")
        text = re.sub(r"^  sRGBTexture: \d+$", "  sRGBTexture: 0", text, flags=re.MULTILINE)
        text = re.sub(r"^  textureType: \d+$", "  textureType: 2", text, flags=re.MULTILINE)
        meta.write_text(text, encoding="utf-8", newline="\n")


def build_shinano_face_alpha_texture() -> str:
    from PIL import Image

    tex_dir = DEST_ROOT / "Textures"
    face_path = tex_dir / "Shinano_face.png"
    mask_path = tex_dir / "Shinano_face_alpha_mask.png"
    out_path = tex_dir / "Shinano_face_alpha_urp.png"
    out_meta = tex_dir / "Shinano_face_alpha_urp.png.meta"

    face = Image.open(face_path).convert("RGBA")
    mask = Image.open(mask_path).convert("L")
    if mask.size != face.size:
        mask = mask.resize(face.size, Image.Resampling.BILINEAR)
    face.putalpha(mask)
    face.save(out_path)

    guid = None
    if out_meta.is_file():
        match = META_GUID_RE.search(out_meta.read_text(encoding="utf-8", errors="ignore"))
        if match:
            guid = match.group(1)
    if guid is None:
        guid = "b" + uuid.uuid4().hex[:31]

    template = (tex_dir / "Shinano_face.png.meta").read_text(encoding="utf-8", errors="ignore")
    template = re.sub(r"^guid: [0-9a-f]{32}$", f"guid: {guid}", template, flags=re.MULTILINE)
    template = re.sub(r"^  alphaIsTransparency: \d+$", "  alphaIsTransparency: 1", template, flags=re.MULTILINE)
    out_meta.write_text(template, encoding="utf-8", newline="\n")
    return guid


def convert_shinano_materials_to_urp() -> dict[str, str]:
    tex_dir = DEST_ROOT / "Textures"
    mat_dir = DEST_ROOT / "Materials"

    def tex_guid(filename: str) -> str:
        meta = tex_dir / (filename + ".meta")
        match = META_GUID_RE.search(meta.read_text(encoding="utf-8", errors="ignore"))
        if not match:
            raise ValueError(f"Missing texture GUID: {meta}")
        return match.group(1)

    face_alpha_urp_guid = build_shinano_face_alpha_texture()

    specs = {
        "Shinano_body_clip.mat": {
            "base": tex_guid("Shinano_body_flat.png"),
            "bump": None,
            "bump_scale": 1.0,
            "smoothness": 0.12,
            "cull": 2,
            "transparent": False,
        },
        "Shinano_face_eye_kikyo.mat": {
            "base": tex_guid("Shinano_face_kikyo.png"),
            "bump": None,
            "bump_scale": 1.0,
            "smoothness": 0.15,
            "cull": 2,
            "transparent": False,
        },
        "Shinano_face_alpha.mat": {
            "base": face_alpha_urp_guid,
            "bump": None,
            "bump_scale": 1.0,
            "smoothness": 0.1,
            "cull": 0,
            "transparent": True,
        },
        "Shinano_hair_white.mat": {
            "base": tex_guid("Shinano_hair_white.png"),
            "bump": tex_guid("Shinano_hair_normal.png"),
            "bump_scale": 0.6,
            "smoothness": 0.2,
            "cull": 0,
            "transparent": False,
        },
        "Shinano_costume.mat": {
            "base": tex_guid("Shinano_costume.png"),
            "bump": tex_guid("Shinano_costume_normal.png"),
            "bump_scale": 0.8,
            "smoothness": 0.15,
            "cull": 0,
            "transparent": False,
        },
        "Shinano_costume _white.mat": {
            "base": tex_guid("Shinano_costume_white.png"),
            "bump": tex_guid("Shinano_costume_normal.png"),
            "bump_scale": 0.8,
            "smoothness": 0.15,
            "cull": 0,
            "transparent": False,
        },
        "_SS_Shinano_LatexServant.mat": {
            "base": tex_guid("LatexServant_Albedo.png"),
            "bump": tex_guid("LatexServant_Normal.png"),
            "bump_scale": 0.8,
            "smoothness": 0.55,
            "cull": 0,
            "transparent": False,
        },
    }

    mat_guids: dict[str, str] = {}
    for mat_name, spec in specs.items():
        mat_path = mat_dir / mat_name
        mat_meta = mat_dir / (mat_name + ".meta")
        match = META_GUID_RE.search(mat_meta.read_text(encoding="utf-8", errors="ignore"))
        if not match:
            raise ValueError(f"Missing material GUID: {mat_meta}")
        mat_guids[mat_name] = match.group(1)

        keywords = []
        if spec["bump"]:
            keywords.append("_NORMALMAP")
        if spec["transparent"]:
            keywords.append("_SURFACE_TYPE_TRANSPARENT")
        keywords_yaml = "  m_ValidKeywords: []" if not keywords else "  m_ValidKeywords:\n" + "".join(
            f"  - {kw}\n" for kw in keywords
        ).rstrip("\n")

        bump_ref = f"{{fileID: 2800000, guid: {spec['bump']}, type: 3}}" if spec["bump"] else "{fileID: 0}"
        base_ref = f"{{fileID: 2800000, guid: {spec['base']}, type: 3}}"
        transparent = spec["transparent"]
        render_queue = 3000 if transparent else 2000
        render_type = "Transparent" if transparent else "Opaque"
        surface = 1 if transparent else 0
        zwrite = 0 if transparent else 1
        src_blend = 5 if transparent else 1
        dst_blend = 10 if transparent else 0
        dst_blend_alpha = 10 if transparent else 0

        yaml_text = f"""%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!21 &2100000
Material:
  serializedVersion: 8
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_Name: {mat_path.stem}
  m_Shader: {{fileID: 4800000, guid: {URP_LIT_SHADER_GUID}, type: 3}}
  m_Parent: {{fileID: 0}}
  m_ModifiedSerializedProperties: 0
{keywords_yaml}
  m_InvalidKeywords: []
  m_LightmapFlags: 4
  m_EnableInstancingVariants: 0
  m_DoubleSidedGI: 1
  m_CustomRenderQueue: {render_queue}
  stringTagMap:
    RenderType: {render_type}
  disabledShaderPasses:
  - MOTIONVECTORS
  m_LockedProperties: 
  m_SavedProperties:
    serializedVersion: 3
    m_TexEnvs:
    - _BaseMap:
        m_Texture: {base_ref}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _BumpMap:
        m_Texture: {bump_ref}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _DetailAlbedoMap:
        m_Texture: {{fileID: 0}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _DetailMask:
        m_Texture: {{fileID: 0}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _DetailNormalMap:
        m_Texture: {{fileID: 0}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _EmissionMap:
        m_Texture: {{fileID: 0}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _MainTex:
        m_Texture: {base_ref}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _MetallicGlossMap:
        m_Texture: {{fileID: 0}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _OcclusionMap:
        m_Texture: {{fileID: 0}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _ParallaxMap:
        m_Texture: {{fileID: 0}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _SpecGlossMap:
        m_Texture: {{fileID: 0}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - unity_Lightmaps:
        m_Texture: {{fileID: 0}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - unity_LightmapsInd:
        m_Texture: {{fileID: 0}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - unity_ShadowMasks:
        m_Texture: {{fileID: 0}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    m_Ints: []
    m_Floats:
    - _AddPrecomputedVelocity: 0
    - _AlphaClip: 0
    - _AlphaToMask: 0
    - _Blend: 0
    - _BlendModePreserveSpecular: 1
    - _BumpScale: {spec['bump_scale']:g}
    - _ClearCoatMask: 0
    - _ClearCoatSmoothness: 0
    - _Cull: {spec['cull']}
    - _Cutoff: 0.35
    - _DetailAlbedoMapScale: 1
    - _DetailNormalMapScale: 1
    - _DstBlend: {dst_blend}
    - _DstBlendAlpha: {dst_blend_alpha}
    - _EnvironmentReflections: 1
    - _GlossMapScale: 0
    - _Glossiness: 0
    - _GlossyReflections: 0
    - _Metallic: 0
    - _OcclusionStrength: 1
    - _Parallax: 0.005
    - _QueueOffset: 0
    - _ReceiveShadows: 1
    - _Smoothness: {spec['smoothness']:g}
    - _SmoothnessTextureChannel: 0
    - _SpecularHighlights: 1
    - _SrcBlend: {src_blend}
    - _SrcBlendAlpha: 1
    - _Surface: {surface}
    - _WorkflowMode: 1
    - _XRMotionVectorsPass: 1
    - _ZWrite: {zwrite}
    m_Colors:
    - _BaseColor: {{r: 1, g: 1, b: 1, a: 1}}
    - _Color: {{r: 1, g: 1, b: 1, a: 1}}
    - _EmissionColor: {{r: 0, g: 0, b: 0, a: 1}}
    - _SpecColor: {{r: 0.2, g: 0.2, b: 0.2, a: 1}}
  m_BuildTextureStacks: []
  m_AllowLocking: 1
"""
        mat_path.write_text(yaml_text, encoding="utf-8", newline="\n")
    return mat_guids


def _parse_unity_blocks(text: str) -> tuple[dict[str, tuple[str, str]], dict[str, dict], dict[str, dict], dict[str, str]]:
    blocks_raw = re.split(r"(?=--- !u!\d+ &)", text)
    blocks: dict[str, tuple[str, str]] = {}
    gos: dict[str, dict] = {}
    trs: dict[str, dict] = {}
    smr_by_go: dict[str, str] = {}

    for raw in blocks_raw:
        header = re.match(r"^--- !u!(\d+) &(-?\d+)\r?\n", raw)
        if not header:
            continue
        cid, fid = header.group(1), header.group(2)
        blocks[fid] = (cid, raw.rstrip("\r\n") + "\n")
        if cid == "1":
            name_m = re.search(r"^  m_Name: (.*)$", raw, re.MULTILINE)
            comps = re.findall(r"^  - component: \{fileID: (-?\d+)\}", raw, re.MULTILINE)
            gos[fid] = {
                "name": name_m.group(1).strip() if name_m else "",
                "components": comps,
            }
        elif cid == "4":
            go_m = re.search(r"^  m_GameObject: \{fileID: (-?\d+)\}", raw, re.MULTILINE)
            father_m = re.search(r"^  m_Father: \{fileID: (-?\d+)\}", raw, re.MULTILINE)
            children_block = re.search(r"^  m_Children:(?:\s*\[\]|\n(?:  - \{fileID: -?\d+\}\n)*)", raw, re.MULTILINE)
            children = re.findall(r"- \{fileID: (-?\d+)\}", children_block.group(0)) if children_block else []
            trs[fid] = {
                "go": go_m.group(1) if go_m else "0",
                "father": father_m.group(1) if father_m else "0",
                "children": children,
            }
        elif cid == "137":
            go_m = re.search(r"^  m_GameObject: \{fileID: (-?\d+)\}", raw, re.MULTILINE)
            if go_m:
                smr_by_go[go_m.group(1)] = fid

    return blocks, gos, trs, smr_by_go


def _rewrite_file_id_header(block: str, class_id: str, new_id: str) -> str:
    return re.sub(r"^--- !u!\d+ &-?\d+", f"--- !u!{class_id} &{new_id}", block, count=1)


def _set_go_fields(block: str, new_go_id: str, component_ids: list[str], name_override: str | None = None) -> str:
    block = _rewrite_file_id_header(block, "1", new_go_id)
    comp_yaml = "  m_Component:\n" + "".join(f"  - component: {{fileID: {cid}}}\n" for cid in component_ids)
    block = re.sub(
        r"^  m_Component:\n(?:  - component: \{fileID: -?\d+\}\r?\n)+",
        comp_yaml,
        block,
        count=1,
        flags=re.MULTILINE,
    )
    block = re.sub(r"^  m_Layer: \d+$", "  m_Layer: 0", block, flags=re.MULTILINE)
    block = re.sub(r"^  m_IsActive: \d+$", "  m_IsActive: 1", block, flags=re.MULTILINE)
    if name_override is not None:
        block = re.sub(r"^  m_Name: .*$", f"  m_Name: {name_override}", block, count=1, flags=re.MULTILINE)
    return block


def _set_transform_fields(
    block: str,
    new_tr_id: str,
    go_id: str,
    father_id: str,
    children_ids: list[str],
    normalize_root: bool = False,
) -> str:
    block = _rewrite_file_id_header(block, "4", new_tr_id)
    block = re.sub(r"^  m_GameObject: \{fileID: -?\d+\}$", f"  m_GameObject: {{fileID: {go_id}}}", block, flags=re.MULTILINE)
    if normalize_root:
        block = re.sub(r"^  m_LocalRotation: .*$", "  m_LocalRotation: {x: 0, y: 0, z: 0, w: 1}", block, flags=re.MULTILINE)
        block = re.sub(r"^  m_LocalPosition: .*$", "  m_LocalPosition: {x: 0, y: 0, z: 0}", block, flags=re.MULTILINE)
        block = re.sub(r"^  m_LocalScale: .*$", "  m_LocalScale: {x: 1, y: 1, z: 1}", block, flags=re.MULTILINE)
    if children_ids:
        children_yaml = "  m_Children:\n" + "".join(f"  - {{fileID: {cid}}}\n" for cid in children_ids)
    else:
        children_yaml = "  m_Children: []\n"
    block = re.sub(
        r"^  m_Children:(?:\s*\[\]\r?\n|\r?\n(?:  - \{fileID: -?\d+\}\r?\n)*)",
        children_yaml,
        block,
        count=1,
        flags=re.MULTILINE,
    )
    block = re.sub(r"^  m_Father: \{fileID: -?\d+\}$", f"  m_Father: {{fileID: {father_id}}}", block, flags=re.MULTILINE)
    return block


def _extract_smr_bone_refs(block: str) -> set[str]:
    refs = set()
    rb = re.search(r"^  m_RootBone: \{fileID: (-?\d+)\}", block, re.MULTILINE)
    if rb and rb.group(1) != "0":
        refs.add(rb.group(1))
    bones_m = re.search(r"^  m_Bones:\r?\n((?:  - \{fileID: -?\d+\}\r?\n)*)", block, re.MULTILINE)
    if bones_m:
        for bid in re.findall(r"\{fileID: (-?\d+)\}", bones_m.group(1)):
            if bid != "0":
                refs.add(bid)
    return refs


def _remap_smr_block(
    block: str,
    new_smr_id: str,
    go_id: str,
    tr_map: dict[str, str],
    valid_trs: set[str],
    override_material_guid: str | None = None,
) -> str:
    block = _rewrite_file_id_header(block, "137", new_smr_id)
    block = re.sub(r"^  m_GameObject: \{fileID: -?\d+\}$", f"  m_GameObject: {{fileID: {go_id}}}", block, flags=re.MULTILINE)
    block = re.sub(r"^  m_Enabled: \d+$", "  m_Enabled: 1", block, flags=re.MULTILINE)
    block = re.sub(r"^  m_StaticBatchRoot: .*$", "  m_StaticBatchRoot: {fileID: 0}", block, flags=re.MULTILINE)
    block = re.sub(r"^  m_LightProbeVolumeOverride: .*$", "  m_LightProbeVolumeOverride: {fileID: 0}", block, flags=re.MULTILINE)

    probe_m = re.search(r"^  m_ProbeAnchor: \{fileID: (-?\d+)\}$", block, re.MULTILINE)
    if probe_m:
        mapped_probe = tr_map.get(probe_m.group(1), "0")
        if mapped_probe not in valid_trs:
            mapped_probe = "0"
        block = re.sub(
            r"^  m_ProbeAnchor: .*$",
            f"  m_ProbeAnchor: {{fileID: {mapped_probe}}}",
            block,
            flags=re.MULTILINE,
        )

    rb_m = re.search(r"^  m_RootBone: \{fileID: (-?\d+)\}$", block, re.MULTILINE)
    if rb_m and rb_m.group(1) != "0":
        mapped_rb = tr_map.get(rb_m.group(1))
        if mapped_rb is None or mapped_rb not in valid_trs:
            raise ValueError(f"Unresolved m_RootBone {rb_m.group(1)}")
        block = re.sub(
            r"^  m_RootBone: .*$",
            f"  m_RootBone: {{fileID: {mapped_rb}}}",
            block,
            flags=re.MULTILINE,
        )

    def _remap_bones_section(match: re.Match[str]) -> str:
        ids = re.findall(r"\{fileID: (-?\d+)\}", match.group(1))
        lines = []
        for old_id in ids:
            if old_id == "0":
                lines.append("  - {fileID: 0}\n")
                continue
            mapped = tr_map.get(old_id)
            if mapped is None or mapped not in valid_trs:
                raise ValueError(f"Unresolved m_Bones entry {old_id}")
            lines.append(f"  - {{fileID: {mapped}}}\n")
        return "  m_Bones:\n" + "".join(lines)

    block = re.sub(
        r"^  m_Bones:\r?\n((?:  - \{fileID: -?\d+\}\r?\n)*)",
        _remap_bones_section,
        block,
        count=1,
        flags=re.MULTILINE,
    )

    if override_material_guid is not None:
        def _override_mats(match: re.Match[str]) -> str:
            count = len(re.findall(r"  - \{fileID:", match.group(1)))
            count = max(1, count)
            return "  m_Materials:\n" + "".join(
                f"  - {{fileID: 2100000, guid: {override_material_guid}, type: 2}}\n" for _ in range(count)
            )

        block = re.sub(
            r"^  m_Materials:\r?\n((?:  - \{fileID: [^\r\n]+\}\r?\n)*)",
            _override_mats,
            block,
            count=1,
            flags=re.MULTILINE,
        )
    return block


def build_complete_shinano_prefab(
    outfit_prefab: Path,
    destination: Path,
    avatar_guid: str,
    controller_guid: str,
    body_clip_mat_guid: str,
    include_base_underwear: bool,
    prefab_root_name: str,
) -> None:
    """Reconstruct a complete Shinano prefab by merging level0 Shinano_kisekae base + outfit prefab."""
    level0_text = (SOURCE_ROOT / "Scenes" / "level0.unity").read_text(encoding="utf-8", errors="ignore")
    b_blocks, b_gos, b_trs, b_smr_by_go = _parse_unity_blocks(level0_text)

    sk_go_id = next(gid for gid, info in b_gos.items() if info["name"] == "Shinano_kisekae")
    sk_tr_id = next(tid for tid, info in b_trs.items() if info["go"] == sk_go_id)
    arm_tr_id = next(
        cid for cid in b_trs[sk_tr_id]["children"] if b_gos[b_trs[cid]["go"]]["name"] == "Armature"
    )

    keep_base_mesh_names = {"Body", "Body_base", "Hair_base", "Hair_back", "Hair_side", "Hair_bang"}
    if include_base_underwear:
        keep_base_mesh_names.update({"Cloth_under_bra", "Cloth_under_shorts"})

    base_mesh_trs = [
        cid for cid in b_trs[sk_tr_id]["children"] if b_gos[b_trs[cid]["go"]]["name"] in keep_base_mesh_names
    ]

    referenced_base_bones: set[str] = set()
    for m_tr in base_mesh_trs:
        m_go = b_trs[m_tr]["go"]
        smr_id = b_smr_by_go[m_go]
        referenced_base_bones.update(_extract_smr_bone_refs(b_blocks[smr_id][1]))

    def is_excluded_bone_name(name: str) -> bool:
        return (
            name.startswith("ClothHandle_")
            or name.startswith("MCC (")
            or name.startswith("Xue")
            or name == "FootAudio"
        )

    # Traverse base Armature top-down and decide which bones to keep.
    kept_arm_trs: list[str] = []
    kept_arm_set: set[str] = set()
    base_path_to_tr: dict[str, str] = {}
    base_name_to_tr: dict[str, str] = {}

    def walk_base_arm(tr_id: str, rel_path: str) -> None:
        name = b_gos[b_trs[tr_id]["go"]]["name"]
        cur_path = f"{rel_path}/{name}" if rel_path else name
        if is_excluded_bone_name(name) and tr_id not in referenced_base_bones:
            # Check if any descendant is referenced; if not, skip subtree.
            has_ref = False
            stack = list(b_trs[tr_id]["children"])
            while stack:
                sub = stack.pop()
                if sub in referenced_base_bones:
                    has_ref = True
                    break
                stack.extend(b_trs[sub]["children"])
            if not has_ref:
                return
        kept_arm_trs.append(tr_id)
        kept_arm_set.add(tr_id)
        base_path_to_tr[cur_path] = tr_id
        base_name_to_tr.setdefault(name, tr_id)
        for ch in b_trs[tr_id]["children"]:
            walk_base_arm(ch, cur_path)

    walk_base_arm(arm_tr_id, "")

    # Allocate fresh non-colliding positive IDs starting above max base ID.
    max_id = max(abs(int(fid)) for fid in b_blocks)
    next_id_counter = max_id + 100000

    def alloc_id() -> str:
        nonlocal next_id_counter
        next_id_counter += 1
        return str(next_id_counter)

    # Parse outfit prefab.
    outfit_text = outfit_prefab.read_text(encoding="utf-8", errors="ignore")
    o_blocks, o_gos, o_trs, o_smr_by_go = _parse_unity_blocks(outfit_text)
    o_root_tr = next(tid for tid, info in o_trs.items() if info["father"] == "0")
    o_arm_tr = next(
        cid for cid in o_trs[o_root_tr]["children"] if o_gos[o_trs[cid]["go"]]["name"] == "Armature"
    )
    o_mesh_trs = [cid for cid in o_trs[o_root_tr]["children"] if o_trs[cid]["go"] in o_smr_by_go]

    referenced_outfit_bones: set[str] = set()
    for m_tr in o_mesh_trs:
        smr_id = o_smr_by_go[o_trs[m_tr]["go"]]
        referenced_outfit_bones.update(_extract_smr_bone_refs(o_blocks[smr_id][1]))

    # Track children lists for kept base transforms (including extra bones added from outfit).
    kept_children: dict[str, list[str]] = {
        tid: [c for c in b_trs[tid]["children"] if c in kept_arm_set] for tid in kept_arm_trs
    }
    kept_children[sk_tr_id] = [arm_tr_id, *base_mesh_trs]
    for m_tr in base_mesh_trs:
        kept_children[m_tr] = []

    outfit_tr_to_merged: dict[str, str] = {}
    extra_bone_entries: list[tuple[str, str, str, str, str]] = []  # (o_tr, new_go, new_tr, merged_father, orig_o_go)

    def walk_outfit_arm(o_tr: str, rel_path: str, merged_parent_tr: str | None) -> None:
        o_go = o_trs[o_tr]["go"]
        name = o_gos[o_go]["name"]
        cur_path = f"{rel_path}/{name}" if rel_path else name
        matched = base_path_to_tr.get(cur_path) or base_name_to_tr.get(name)
        if matched is not None:
            outfit_tr_to_merged[o_tr] = matched
            cur_merged_tr = matched
        else:
            if is_excluded_bone_name(name) and o_tr not in referenced_outfit_bones:
                has_ref = False
                stack = list(o_trs[o_tr]["children"])
                while stack:
                    sub = stack.pop()
                    if sub in referenced_outfit_bones:
                        has_ref = True
                        break
                    stack.extend(o_trs[sub]["children"])
                if not has_ref:
                    return
            new_go = alloc_id()
            new_tr = alloc_id()
            assert merged_parent_tr is not None
            outfit_tr_to_merged[o_tr] = new_tr
            kept_children[merged_parent_tr].append(new_tr)
            kept_children[new_tr] = []
            extra_bone_entries.append((o_tr, new_go, new_tr, merged_parent_tr, o_go))
            cur_merged_tr = new_tr

        for ch in o_trs[o_tr]["children"]:
            walk_outfit_arm(ch, cur_path, cur_merged_tr)

    walk_outfit_arm(o_arm_tr, "", None)

    valid_merged_trs: set[str] = set(kept_arm_set) | {sk_tr_id} | set(base_mesh_trs) | {
        entry[2] for entry in extra_bone_entries
    }

    outfit_mesh_entries: list[tuple[str, str, str, str, str, str]] = []
    for o_m_tr in o_mesh_trs:
        o_m_go = o_trs[o_m_tr]["go"]
        o_smr_id = o_smr_by_go[o_m_go]
        new_go = alloc_id()
        new_tr = alloc_id()
        new_smr = alloc_id()
        kept_children[sk_tr_id].append(new_tr)
        kept_children[new_tr] = []
        valid_merged_trs.add(new_tr)
        outfit_mesh_entries.append((o_m_tr, o_m_go, o_smr_id, new_go, new_tr, new_smr))

    animator_id = alloc_id()
    base_tr_identity = {tid: tid for tid in valid_merged_trs}

    out_parts = ["%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n"]

    # 1. Root Shinano_kisekae GameObject + normalized Transform + clean Animator
    out_parts.append(_set_go_fields(b_blocks[sk_go_id][1], sk_go_id, [sk_tr_id, animator_id], name_override=prefab_root_name))
    out_parts.append(_set_transform_fields(b_blocks[sk_tr_id][1], sk_tr_id, sk_go_id, "0", kept_children[sk_tr_id], normalize_root=True))
    out_parts.append(
        f"""--- !u!95 &{animator_id}
Animator:
  serializedVersion: 7
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {sk_go_id}}}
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
    )

    # 2. Kept base Armature bones (GO + Transform only)
    for b_tr in kept_arm_trs:
        b_go = b_trs[b_tr]["go"]
        father = b_trs[b_tr]["father"]
        out_parts.append(_set_go_fields(b_blocks[b_go][1], b_go, [b_tr]))
        out_parts.append(_set_transform_fields(b_blocks[b_tr][1], b_tr, b_go, father, kept_children[b_tr]))

    # 3. Kept base SkinnedMeshRenderer nodes (Body, Body_base, Hair_*, optional underwear)
    for m_tr in base_mesh_trs:
        m_go = b_trs[m_tr]["go"]
        m_name = b_gos[m_go]["name"]
        smr_id = b_smr_by_go[m_go]
        out_parts.append(_set_go_fields(b_blocks[m_go][1], m_go, [m_tr, smr_id]))
        out_parts.append(_set_transform_fields(b_blocks[m_tr][1], m_tr, m_go, sk_tr_id, []))
        override_mat = body_clip_mat_guid if m_name == "Body_base" else None
        out_parts.append(
            _remap_smr_block(b_blocks[smr_id][1], smr_id, m_go, base_tr_identity, valid_merged_trs, override_material_guid=override_mat)
        )

    # 4. Extra Armature bones from outfit prefab
    for o_tr, new_go, new_tr, merged_father, o_go in extra_bone_entries:
        out_parts.append(_set_go_fields(o_blocks[o_go][1], new_go, [new_tr]))
        out_parts.append(_set_transform_fields(o_blocks[o_tr][1], new_tr, new_go, merged_father, kept_children[new_tr]))

    # 5. Outfit SkinnedMeshRenderer nodes (Cloth_* or [SS]LS_*)
    for o_m_tr, o_m_go, o_smr_id, new_go, new_tr, new_smr in outfit_mesh_entries:
        out_parts.append(_set_go_fields(o_blocks[o_m_go][1], new_go, [new_tr, new_smr]))
        out_parts.append(_set_transform_fields(o_blocks[o_m_tr][1], new_tr, new_go, sk_tr_id, []))
        out_parts.append(_remap_smr_block(o_blocks[o_smr_id][1], new_smr, new_go, outfit_tr_to_merged, valid_merged_trs))

    destination.parent.mkdir(parents=True, exist_ok=True)
    destination.write_text("".join(out_parts), encoding="utf-8", newline="\n")
    meta = destination.with_name(destination.name + ".meta")
    if not meta.is_file():
        meta.write_text(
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


def make_resource_prefab(preview: Path, destination: Path) -> None:
    """Copy reconstructed preview prefab to local Resources while preserving its .meta GUID."""
    destination.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(preview, destination)
    meta = destination.with_name(destination.name + ".meta")
    if not meta.is_file():
        meta.write_text(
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
    for relative in REQUIRED_SHINANO_SOURCES:
        row = rows.get(relative)
        source_path = SOURCE_ROOT / relative
        if row is not None and source_path.is_file():
            selected.setdefault(source_path, row)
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
            if dependency.name in PROHIBITED_MATERIAL_NAMES:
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
        if source_path.name in PROHIBITED_MATERIAL_NAMES:
            continue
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

    cleanup_dummy_shaders()
    set_normal_map_metas()
    mat_guids = convert_shinano_materials_to_urp()

    neutral_names = {
        "idle": "AnimationClip/Shinano_Idle01_breathing.anim",
        "walk": "AnimationClip/KA_Walk04.anim",
        "jog": "AnimationClip/Walking.anim",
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
    gameplay_controller, gameplay_controller_guid = write_ntr_gameplay_controller(neutral_clip_guids)
    avatar_guid = asset_guid(SOURCE_ROOT / "Avatar/Shinano_kisekaeAvatar.asset")
    body_clip_mat_guid = mat_guids["Shinano_body_clip.mat"]

    previews = []
    resources = []
    for prefab_name, preview_name, model_id, include_underwear in (
        ("Shinano_Cloth.prefab", "Shinano_Cloth_NeutralPreview.prefab", "ShinanoClothNTR", False),
        ("Shinano_Servant.prefab", "Shinano_Servant_NeutralPreview.prefab", "ShinanoServantNTR", True),
    ):
        source_prefab = DEST_ROOT / "Prefabs" / prefab_name
        preview = DEST_ROOT / "Prefabs" / "Preview" / preview_name
        build_complete_shinano_prefab(
            source_prefab,
            preview,
            avatar_guid,
            gameplay_controller_guid,
            body_clip_mat_guid,
            include_base_underwear=include_underwear,
            prefab_root_name=preview_name.replace(".prefab", ""),
        )
        previews.append(preview)
        resource = DEST_ROOT / "Resources" / "SoraCharacters" / f"{model_id}.prefab"
        make_resource_prefab(preview, resource)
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
