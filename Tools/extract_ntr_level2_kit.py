"""De-batch NTR level2.unity static batches & standalone assets into clean URP-ready OBJ + textures.

Outputs go exclusively to local-only staging under
Assets/SORA/Environment/LocalImported/NTRMaster/ExtractedKit and manifest under
Artifacts/NTREnvironmentAudit/extracted-kit-manifest.json. Zero scripts or plugins are copied.
"""

from __future__ import annotations

import argparse
import json
import math
import re
import shutil
import struct
from dataclasses import dataclass
from pathlib import Path
from typing import Any


@dataclass
class SubMeshInfo:
    first_byte: int
    index_count: int
    base_vertex: int
    first_vertex: int
    vertex_count: int
    indices: tuple[int, ...] = ()


@dataclass
class DecodedMesh:
    name: str
    positions: list[tuple[float, float, float]]
    normals: list[tuple[float, float, float]]
    uvs: list[tuple[float, float]]
    submeshes: list[SubMeshInfo]


def _unpack_channel(buf: bytes, stride: int, vcount: int, offset: int, fmt: int, dim: int, take: int) -> list[tuple[float, ...]]:
    real_dim = dim & 0xF
    if real_dim == 0 or take == 0:
        return [tuple(0.0 for _ in range(take)) for _ in range(vcount)]
    type_char = "f" if fmt == 0 else "e"
    count = min(real_dim, take)
    s = struct.Struct("<" + type_char * count)
    out: list[tuple[float, ...]] = []
    for i in range(vcount):
        vals = s.unpack_from(buf, i * stride + offset)
        if len(vals) < take:
            vals = vals + (0.0,) * (take - len(vals))
        out.append(tuple(float(v) if math.isfinite(v) else 0.0 for v in vals))
    return out


def decode_mesh_asset_text(text: str) -> DecodedMesh:
    name_m = re.search(r"m_Name:\s*'?([^\r\n']+)'?", text)
    name = name_m.group(1).strip() if name_m else "mesh"

    sub_block_m = re.search(r"m_SubMeshes:\s*\n([\s\S]*?)\n  m_Shapes:", text)
    sub_block = sub_block_m.group(1) if sub_block_m else ""
    if not sub_block:
        sub_block_m = re.search(r"m_SubMeshes:\s*\n([\s\S]*?)\n  m_IndexFormat:", text)
        sub_block = sub_block_m.group(1) if sub_block_m else ""

    submeshes: list[SubMeshInfo] = []
    for sm in re.finditer(
        r"firstByte:\s*(\d+)\s+indexCount:\s*(\d+)\s+topology:\s*(\d+)\s+baseVertex:\s*(\d+)\s+firstVertex:\s*(\d+)\s+vertexCount:\s*(\d+)",
        sub_block,
    ):
        topo = int(sm.group(3))
        if topo != 0:
            continue
        submeshes.append(
            SubMeshInfo(
                first_byte=int(sm.group(1)),
                index_count=int(sm.group(2)),
                base_vertex=int(sm.group(4)),
                first_vertex=int(sm.group(5)),
                vertex_count=int(sm.group(6)),
            )
        )

    idx_fmt_m = re.search(r"m_IndexFormat:\s*(\d+)", text)
    idx_fmt = int(idx_fmt_m.group(1)) if idx_fmt_m else 0
    idx_hex_m = re.search(r"m_IndexBuffer:\s*([0-9a-fA-F]*)", text)
    idx_bytes = bytes.fromhex(idx_hex_m.group(1)) if idx_hex_m and idx_hex_m.group(1) else b""
    idx_char = "H" if idx_fmt == 0 else "I"

    for sm in submeshes:
        if sm.index_count > 0 and idx_bytes:
            raw = struct.unpack_from("<" + idx_char * sm.index_count, idx_bytes, sm.first_byte)
            if sm.base_vertex:
                sm.indices = tuple(v + sm.base_vertex for v in raw)
            else:
                sm.indices = raw

    vcount_m = re.search(r"m_VertexCount:\s*(\d+)", text)
    vcount = int(vcount_m.group(1)) if vcount_m else 0
    ch_matches = re.findall(r"stream:\s*(\d+)\s+offset:\s*(\d+)\s+format:\s*(\d+)\s+dimension:\s*(\d+)", text)
    dsize_m = re.search(r"m_DataSize:\s*(\d+)", text)
    dsize = int(dsize_m.group(1)) if dsize_m else 0
    vhex_m = re.search(r"_typelessdata:\s*([0-9a-fA-F]*)", text)
    vbytes = bytes.fromhex(vhex_m.group(1)) if vhex_m and vhex_m.group(1) else b""

    stride = dsize // vcount if vcount > 0 else 0
    if vcount == 0 or stride == 0 or len(vbytes) < vcount * stride or len(ch_matches) < 5:
        return DecodedMesh(name, [], [], [], submeshes)

    c0 = tuple(int(x) for x in ch_matches[0])
    c1 = tuple(int(x) for x in ch_matches[1])
    c4 = tuple(int(x) for x in ch_matches[4])

    positions = _unpack_channel(vbytes, stride, vcount, c0[1], c0[2], c0[3], 3)
    if (c1[3] & 0xF) > 0:
        normals = _unpack_channel(vbytes, stride, vcount, c1[1], c1[2], c1[3], 3)
    else:
        normals = [(0.0, 1.0, 0.0)] * vcount
    if (c4[3] & 0xF) > 0:
        uvs = _unpack_channel(vbytes, stride, vcount, c4[1], c4[2], c4[3], 2)
    else:
        uvs = [(0.0, 0.0)] * vcount

    return DecodedMesh(name, positions, normals, uvs, submeshes)


def mat4_mul(a: list[list[float]], b: list[list[float]]) -> list[list[float]]:
    out = [[0.0] * 4 for _ in range(4)]
    for i in range(4):
        for j in range(4):
            out[i][j] = a[i][0] * b[0][j] + a[i][1] * b[1][j] + a[i][2] * b[2][j] + a[i][3] * b[3][j]
    return out


def mat4_trs(pos: tuple[float, float, float], quat: tuple[float, float, float, float], scl: tuple[float, float, float]) -> list[list[float]]:
    x, y, z, w = quat
    n = math.sqrt(x * x + y * y + z * z + w * w) or 1.0
    x, y, z, w = x / n, y / n, z / n, w / n
    xx, yy, zz = x * x, y * y, z * z
    xy, xz, yz = x * y, x * z, y * z
    wx, wy, wz = w * x, w * y, w * z

    sx, sy, sz = scl
    return [
        [(1.0 - 2.0 * (yy + zz)) * sx, (2.0 * (xy - wz)) * sy, (2.0 * (xz + wy)) * sz, pos[0]],
        [(2.0 * (xy + wz)) * sx, (1.0 - 2.0 * (xx + zz)) * sy, (2.0 * (yz - wx)) * sz, pos[1]],
        [(2.0 * (xz - wy)) * sx, (2.0 * (yz + wx)) * sy, (1.0 - 2.0 * (xx + yy)) * sz, pos[2]],
        [0.0, 0.0, 0.0, 1.0],
    ]


def mat4_inverse(m: list[list[float]]) -> list[list[float]]:
    # General 4x4 Gauss-Jordan inverse
    aug = [m[r][:] + [1.0 if r == c else 0.0 for c in range(4)] for r in range(4)]
    for col in range(4):
        pivot = max(range(col, 4), key=lambda r: abs(aug[r][col]))
        aug[col], aug[pivot] = aug[pivot], aug[col]
        div = aug[col][col]
        if abs(div) < 1e-12:
            return [[1.0 if r == c else 0.0 for c in range(4)] for r in range(4)]
        aug[col] = [v / div for v in aug[col]]
        for r in range(4):
            if r != col and aug[r][col] != 0.0:
                factor = aug[r][col]
                aug[r] = [aug[r][k] - factor * aug[col][k] for k in range(8)]
    return [row[4:] for row in aug]


def transform_point(m: list[list[float]], p: tuple[float, float, float]) -> tuple[float, float, float]:
    return (
        m[0][0] * p[0] + m[0][1] * p[1] + m[0][2] * p[2] + m[0][3],
        m[1][0] * p[0] + m[1][1] * p[1] + m[1][2] * p[2] + m[1][3],
        m[2][0] * p[0] + m[2][1] * p[1] + m[2][2] * p[2] + m[2][3],
    )


def normal_matrix_from_mat4(m: list[list[float]]) -> list[list[float]]:
    # Inverse transpose of upper-left 3x3
    a, b, c = m[0][0], m[0][1], m[0][2]
    d, e, f = m[1][0], m[1][1], m[1][2]
    g, h, i = m[2][0], m[2][1], m[2][2]
    cof = [
        [e * i - f * h, -(d * i - f * g), d * h - e * g],
        [-(b * i - c * h), a * i - c * g, -(a * h - b * g)],
        [b * f - c * e, -(a * f - c * d), a * e - b * d],
    ]
    det = a * cof[0][0] + b * cof[0][1] + c * cof[0][2]
    if abs(det) < 1e-12:
        return [[1.0, 0.0, 0.0], [0.0, 1.0, 0.0], [0.0, 0.0, 1.0]]
    return [[cof[c_idx][r_idx] / det for c_idx in range(3)] for r_idx in range(3)]


def transform_normal(nm: list[list[float]], n: tuple[float, float, float]) -> tuple[float, float, float]:
    nx = nm[0][0] * n[0] + nm[0][1] * n[1] + nm[0][2] * n[2]
    ny = nm[1][0] * n[0] + nm[1][1] * n[1] + nm[1][2] * n[2]
    nz = nm[2][0] * n[0] + nm[2][1] * n[1] + nm[2][2] * n[2]
    length = math.sqrt(nx * nx + ny * ny + nz * nz)
    if length < 1e-9:
        return (0.0, 1.0, 0.0)
    return (nx / length, ny / length, nz / length)


def write_obj(
    out_path: Path,
    positions: list[tuple[float, float, float]],
    normals: list[tuple[float, float, float]],
    uvs: list[tuple[float, float]],
    mat_groups: list[tuple[str, list[tuple[int, int, int]]]],
) -> list[str]:
    out_path.parent.mkdir(parents=True, exist_ok=True)
    mtl_path = out_path.with_suffix(".mtl")
    mtl_lines = [f"# Material library for {out_path.stem}"]
    written_mats: list[str] = []
    lines: list[str] = [f"# Extracted NTR level2 OBJ: {out_path.stem}", f"mtllib {mtl_path.name}"]
    for x, y, z in positions:
        lines.append(f"v {-x:.6f} {y:.6f} {z:.6f}")
    for u, v in uvs:
        lines.append(f"vt {u:.6f} {v:.6f}")
    for nx, ny, nz in normals:
        lines.append(f"vn {-nx:.6f} {ny:.6f} {nz:.6f}")
    for mat_name, tris in mat_groups:
        if not tris:
            continue
        written_mats.append(mat_name)
        mtl_lines.extend([f"newmtl {mat_name}", "Kd 1.000000 1.000000 1.000000", "d 1.000000"])
        lines.append(f"g {mat_name}")
        lines.append(f"usemtl {mat_name}")
        for i0, i1, i2 in tris:
            a, b, c = i0 + 1, i1 + 1, i2 + 1
            lines.append(f"f {a}/{a}/{a} {c}/{c}/{c} {b}/{b}/{b}")
    mtl_path.write_text("\n".join(mtl_lines) + "\n", encoding="utf-8")
    out_path.write_text("\n".join(lines) + "\n", encoding="utf-8")
    return written_mats


def _parse_rgba(block: str, prop: str, default: tuple[float, float, float, float]) -> list[float]:
    m = re.search(rf"{prop}:\s*\{{r:\s*([0-9eE.+-]+),\s*g:\s*([0-9eE.+-]+),\s*b:\s*([0-9eE.+-]+),\s*a:\s*([0-9eE.+-]+)\}}", block)
    if not m:
        return list(default)
    return [float(m.group(i)) for i in range(1, 5)]


def _parse_float(block: str, prop: str, default: float) -> float:
    m = re.search(rf"^\s*{prop}:\s*([0-9eE.+-]+)", block, re.M)
    return float(m.group(1)) if m else default


def _parse_tex(block: str, prop: str, guid_map: dict[str, str]) -> str:
    m = re.search(rf"{prop}:\s*\n\s*m_Texture:\s*\{{fileID:\s*\d+,\s*guid:\s*([0-9a-fA-F]+)", block)
    if not m:
        return ""
    rel = guid_map.get(m.group(1), "")
    return Path(rel).name if rel else ""


def parse_material_yaml(mat_name: str, text: str, guid_map: dict[str, str]) -> dict[str, Any]:
    rt_m = re.search(r"RenderType:\s*(\S+)", text)
    render_type = rt_m.group(1) if rt_m else "Opaque"
    keywords = set(re.findall(r"^\s*-\s*([A-Z0-9_]+)\s*$", text, re.M))

    base_map = _parse_tex(text, "_BaseMap", guid_map) or _parse_tex(text, "_MainTex", guid_map) or _parse_tex(text, "_Base_Color", guid_map)
    bump_map = _parse_tex(text, "_BumpMap", guid_map) or _parse_tex(text, "_Normal", guid_map)
    metallic_map = _parse_tex(text, "_MetallicGlossMap", guid_map)
    occlusion_map = _parse_tex(text, "_OcclusionMap", guid_map)
    emission_map = _parse_tex(text, "_EmissionMap", guid_map)

    alpha_clip = _parse_float(text, "_AlphaClip", 0.0) >= 0.5 or ("_ALPHATEST_ON" in keywords) or ("Cutout" in render_type)
    transparent = (_parse_float(text, "_Surface", 0.0) >= 0.5) or (render_type == "Transparent") or ("_SURFACE_TYPE_TRANSPARENT" in keywords)
    cutoff = _parse_float(text, "_Cutoff", 0.5)
    smoothness = _parse_float(text, "_Smoothness", 0.5)
    metallic = _parse_float(text, "_Metallic", 0.0)
    cull = _parse_float(text, "_Cull", 2.0)

    base_color = _parse_rgba(text, "_BaseColor", (1.0, 1.0, 1.0, 1.0))
    if base_color == [1.0, 1.0, 1.0, 1.0]:
        base_color = _parse_rgba(text, "_Color", (1.0, 1.0, 1.0, 1.0))
    emission_color = _parse_rgba(text, "_EmissionColor", (0.0, 0.0, 0.0, 1.0))

    return {
        "name": mat_name,
        "render_type": render_type,
        "transparent": transparent,
        "alpha_clip": alpha_clip,
        "cutoff": cutoff,
        "smoothness": smoothness,
        "metallic": metallic,
        "cull": cull,
        "base_color": base_color,
        "emission_color": emission_color,
        "has_emission": bool(emission_map) or ("_EMISSION" in keywords) or any(c > 0.01 for c in emission_color[:3]),
        "base_map": base_map,
        "bump_map": bump_map,
        "metallic_map": metallic_map,
        "occlusion_map": occlusion_map,
        "emission_map": emission_map,
    }


def sanitize_mat_name(name: str) -> str:
    clean = re.sub(r"[^A-Za-z0-9_.-]+", "_", name.strip()).strip("_")
    return clean or "NTR_Default"


SKIP_DESCENDANT_RE = re.compile(r"(_LOD[123]\b|_Collider\b|Collider$)", re.I)

TARGET_SPECS: list[tuple[str, str, str, list[str]]] = [
    # 8 Detailed Japanese Houses
    ("House_01", "house", "House", ["House_01"]),
    ("House_02", "house", "House", ["House_02"]),
    ("House_03", "house", "House", ["House_03"]),
    ("House_04", "house", "House", ["House_04"]),
    ("House_05", "house", "House", ["House_05"]),
    ("House_06", "house", "House", ["House_06"]),
    ("House_07", "house", "House", ["House_07"]),
    ("House_08", "house", "House", ["House_08"]),
    # 6 Background Buildings
    ("BG_House_01", "bg_building", "Background_(Not_Interior)", ["BG_House_01"]),
    ("BG_House_02", "bg_building", "Background_(Not_Interior)", ["BG_House_02"]),
    ("BG_House_03", "bg_building", "Background_(Not_Interior)", ["BG_House_03"]),
    ("BG_House_04", "bg_building", "Background_(Not_Interior)", ["BG_House_04"]),
    ("BG_House_05", "bg_building", "Background_(Not_Interior)", ["BG_House_05"]),
    ("BG_House_06", "bg_building", "Background_(Not_Interior)", ["BG_House_06"]),
    # Vehicle
    ("Japan_Minivan", "vehicle", "", ["Japan_Minivan (1)", "Japan_Minivan (2)", "Japan_Minivan (3)", "Japan_Minivan (4)"]),
    # Poles, Wires & Street Lamps
    ("Electric_Post_Big_01", "pole_wire", "Street", ["Electric_Post_Big_01"]),
    ("Electric_Post_Big_02", "pole_wire", "Street", ["Electric_Post_Big_02"]),
    ("Electric_Post_01", "pole_wire", "Street", ["Electric_Post_01"]),
    ("Support_Post", "pole_wire", "Street", ["Support_Post"]),
    ("Street_Lamp_01", "pole_wire", "Street", ["Street_Lamp"]),
    ("Street_Lamp_02", "pole_wire", "Street", ["Street_Lamp_02"]),
    ("Wires_10m_03", "pole_wire", "Street", ["Wires_10m_03"]),
    ("Wires_20m", "pole_wire", "Street", ["Wires_20m"]),
    # Hero Street Props
    ("Vending_Machine_01", "street_prop", "Environment", ["Vending_Machine_01"]),
    ("Vending_Machine_02", "street_prop", "Environment", ["Vending_Machine_02"]),
    ("Bicycle_01", "street_prop", "Environment", ["Bicycle_01"]),
    ("Bicycle_02", "street_prop", "Environment", ["Bicycle_02"]),
    ("Dumpster", "street_prop", "Environment", ["Dumpster"]),
    ("Signboard_01", "street_prop", "Environment", ["Signboard_01"]),
    ("Signboard_02", "street_prop", "Environment", ["Signboard_02"]),
    ("Signboard_06", "street_prop", "Environment", ["Signboard_06"]),
    ("Signboard_07", "street_prop", "Environment", ["Signboard_07"]),
    ("Fence_Concrete_4m_01", "street_prop", "Environment", ["Fence_Concrete_4m_01"]),
    ("Fence_02", "street_prop", "Environment", ["Fence_02"]),
    ("Canopy_Base", "street_prop", "Environment", ["Canopy_Base"]),
    ("Chair_Cafe_01", "street_prop", "Environment", ["Chair_Cafe_01"]),
    ("Conditioner_01", "street_prop", "Environment", ["Conditioner_01", "Conditioner"]),
    ("Downpipes_v1_3m_01", "street_prop", "Environment", ["Downpipes_v1_3m_01"]),
    ("Flowers_01", "street_prop", "Environment", ["Flowers_01", "Flowers"]),
    ("Flowers_07", "street_prop", "Environment", ["Flowers_07"]),
    ("Road_Signs", "street_prop", "Street", ["Road_Signs"]),
    # Road Markings & Decals
    ("Pedestrian_Crossing_01_Marking", "road_decal", "Decals", ["Pedestrian_Crossing_01_Marking"]),
    ("Stop_Line_Marking", "road_decal", "Decals", ["Stop_Line_Marking"]),
    ("Line_Yellow", "road_decal", "Decals", ["Line_Yellow"]),
    ("Road_Patches_01", "road_decal", "Decals", ["Road_Patches_01", "Road_Patches"]),
    ("Road_Hatch_06", "road_decal", "Street", ["Road_Hatch_06", "Road_Hatch"]),
    ("Paving_Tactile", "road_decal", "Street", ["Paving_Tactile"]),
]


def _parse_vec3(block: str, field: str, default: tuple[float, float, float]) -> tuple[float, float, float]:
    m = re.search(rf"{field}:\s*\{{x:\s*([0-9eE.+-]+),\s*y:\s*([0-9eE.+-]+),\s*z:\s*([0-9eE.+-]+)\}}", block)
    return (float(m.group(1)), float(m.group(2)), float(m.group(3))) if m else default


def _parse_quat(block: str, field: str) -> tuple[float, float, float, float]:
    m = re.search(
        rf"{field}:\s*\{{x:\s*([0-9eE.+-]+),\s*y:\s*([0-9eE.+-]+),\s*z:\s*([0-9eE.+-]+),\s*w:\s*([0-9eE.+-]+)\}}",
        block,
    )
    return (float(m.group(1)), float(m.group(2)), float(m.group(3)), float(m.group(4))) if m else (0.0, 0.0, 0.0, 1.0)


def extract_kit(repo_root: Path, source_assets: Path, kit_root: Path, manifest_out: Path) -> dict[str, Any]:
    guid_map: dict[str, str] = {}
    for meta in source_assets.rglob("*.meta"):
        m = re.search(r"^guid:\s*([0-9a-f]{32})$", meta.read_text(encoding="utf-8", errors="ignore"), re.M)
        if m:
            guid_map[m.group(1)] = str(meta.with_suffix("").relative_to(source_assets)).replace("\\", "/")

    scene_text = (source_assets / "Scenes" / "level2.unity").read_text(encoding="utf-8", errors="ignore")
    gos: dict[str, tuple[str, bool]] = {}
    trs: dict[str, tuple[str, str, list[list[float]]]] = {}
    children: dict[str, list[str]] = {}
    mf_by_go: dict[str, str] = {}
    mr_by_go: dict[str, tuple[bool, int, int, list[str]]] = {}

    for block in scene_text.split("\n--- !u!")[1:]:
        hm = re.match(r"(\d+) &(\d+)", block)
        if not hm:
            continue
        cid, fid = hm.group(1), hm.group(2)
        if cid == "1":
            nm = re.search(r"m_Name:\s*(.*)", block)
            act = re.search(r"m_IsActive:\s*(\d+)", block)
            gos[fid] = (nm.group(1).strip() if nm else "", (act.group(1) != "0") if act else True)
        elif cid == "4":
            go_m = re.search(r"m_GameObject:\s*\{fileID:\s*(\d+)\}", block)
            fa_m = re.search(r"m_Father:\s*\{fileID:\s*(\d+)\}", block)
            if go_m:
                pos = _parse_vec3(block, "m_LocalPosition", (0.0, 0.0, 0.0))
                rot = _parse_quat(block, "m_LocalRotation")
                scl = _parse_vec3(block, "m_LocalScale", (1.0, 1.0, 1.0))
                fa = fa_m.group(1) if fa_m else "0"
                trs[fid] = (go_m.group(1), fa, mat4_trs(pos, rot, scl))
                children.setdefault(fa, []).append(fid)
        elif cid == "33":
            go_m = re.search(r"m_GameObject:\s*\{fileID:\s*(\d+)\}", block)
            mg_m = re.search(r"m_Mesh:\s*\{fileID:\s*\d+,\s*guid:\s*([0-9a-f]{32})", block)
            if go_m and mg_m:
                mf_by_go[go_m.group(1)] = mg_m.group(1)
        elif cid == "23":
            go_m = re.search(r"m_GameObject:\s*\{fileID:\s*(\d+)\}", block)
            en_m = re.search(r"m_Enabled:\s*(\d+)", block)
            sb_m = re.search(r"firstSubMesh:\s*(\d+)\s+subMeshCount:\s*(\d+)", block)
            ms_m = re.findall(r"m_Materials:[\s\S]*?(?=\n  m_)", block)
            mats = re.findall(r"guid:\s*([0-9a-f]{32})", ms_m[0]) if ms_m else []
            if go_m:
                mr_by_go[go_m.group(1)] = (
                    (en_m.group(1) != "0") if en_m else True,
                    int(sb_m.group(1)) if sb_m else 0,
                    int(sb_m.group(2)) if sb_m else 0,
                    mats,
                )

    world_cache: dict[str, list[list[float]]] = {}
    ident = [[1.0 if r == c else 0.0 for c in range(4)] for r in range(4)]

    def get_world(tid: str) -> list[list[float]]:
        if tid in world_cache:
            return world_cache[tid]
        _, father, local_m = trs[tid]
        m = local_m if father == "0" or father not in trs else mat4_mul(get_world(father), local_m)
        world_cache[tid] = m
        return m

    def get_root_ancestors(tid: str) -> str:
        cur = tid
        while trs[cur][1] != "0" and trs[cur][1] in trs:
            cur = trs[cur][1]
        return gos.get(trs[cur][0], ("", True))[0]

    def collect_active_renderers(root_tid: str) -> list[tuple[str, str]]:
        # Returns list of (tid, go_id) skipping LOD1/2/3 and Collider children
        collected: list[tuple[str, str]] = []

        def walk(tid: str) -> None:
            gid = trs[tid][0]
            name, active = gos.get(gid, ("", True))
            if not active:
                return
            if tid != root_tid and SKIP_DESCENDANT_RE.search(name):
                return
            if gid in mr_by_go and gid in mf_by_go and mr_by_go[gid][0]:
                collected.append((tid, gid))
            for ch_tid in children.get(tid, []):
                walk(ch_tid)

        walk(root_tid)
        return collected

    mesh_cache: dict[str, DecodedMesh] = {}

    def load_mesh(mesh_guid: str) -> DecodedMesh | None:
        if mesh_guid in mesh_cache:
            return mesh_cache[mesh_guid]
        rel = guid_map.get(mesh_guid)
        if not rel:
            return None
        path = source_assets / rel
        if not path.is_file():
            return None
        decoded = decode_mesh_asset_text(path.read_text(encoding="utf-8", errors="ignore"))
        mesh_cache[mesh_guid] = decoded
        return decoded

    def resolve_mat_name(mat_guid: str) -> str:
        rel = guid_map.get(mat_guid, "")
        if not rel:
            return "NTR_Default"
        return sanitize_mat_name(Path(rel).stem)

    models_dir = kit_root / "Models"
    textures_dir = kit_root / "Textures"
    models_dir.mkdir(parents=True, exist_ok=True)
    textures_dir.mkdir(parents=True, exist_ok=True)

    extracted_assets: list[dict[str, Any]] = []
    used_mat_guids: dict[str, str] = {}

    for out_name, category, required_root, candidate_names in TARGET_SPECS:
        best_tid = None
        best_score = -1
        for tid, (gid, _, _) in trs.items():
            gname, active = gos.get(gid, ("", True))
            if not active or gname not in candidate_names:
                continue
            if required_root and get_root_ancestors(tid) != required_root:
                continue
            rends = collect_active_renderers(tid)
            if len(rends) > best_score:
                best_score = len(rends)
                best_tid = tid

        if best_tid is None or best_score <= 0:
            continue

        rends = collect_active_renderers(best_tid)
        root_inv = mat4_inverse(get_world(best_tid))

        all_pos: list[tuple[float, float, float]] = []
        all_nrm: list[tuple[float, float, float]] = []
        all_uv: list[tuple[float, float]] = []
        mat_tris: dict[str, list[tuple[int, int, int]]] = {}

        for child_tid, gid in rends:
            mesh_guid = mf_by_go[gid]
            decoded = load_mesh(mesh_guid)
            if decoded is None or not decoded.positions or not decoded.submeshes:
                continue
            _, first_sm, sm_count, mat_guids = mr_by_go[gid]
            is_batched = sm_count > 0
            xform = root_inv if is_batched else mat4_mul(root_inv, get_world(child_tid))
            nmat = normal_matrix_from_mat4(xform)

            sm_range = range(first_sm, min(first_sm + sm_count, len(decoded.submeshes))) if is_batched else range(len(decoded.submeshes))
            for local_idx, sm_idx in enumerate(sm_range):
                sm = decoded.submeshes[sm_idx]
                if not sm.indices:
                    continue
                m_guid = mat_guids[min(local_idx, len(mat_guids) - 1)] if mat_guids else ""
                m_name = resolve_mat_name(m_guid)
                if m_guid:
                    used_mat_guids[m_guid] = m_name

                vert_remap: dict[int, int] = {}
                tris = mat_tris.setdefault(m_name, [])
                for t in range(0, len(sm.indices) - 2, 3):
                    tri_idx: list[int] = []
                    for src_i in (sm.indices[t], sm.indices[t + 1], sm.indices[t + 2]):
                        if src_i not in vert_remap:
                            if src_i >= len(decoded.positions):
                                vert_remap[src_i] = 0
                            else:
                                vert_remap[src_i] = len(all_pos)
                                all_pos.append(transform_point(xform, decoded.positions[src_i]))
                                all_nrm.append(transform_normal(nmat, decoded.normals[src_i]))
                                all_uv.append(decoded.uvs[src_i])
                        tri_idx.append(vert_remap[src_i])
                    tris.append((tri_idx[0], tri_idx[1], tri_idx[2]))

        if not all_pos:
            continue

        xs = [p[0] for p in all_pos]
        ys = [p[1] for p in all_pos]
        zs = [p[2] for p in all_pos]
        cx = (min(xs) + max(xs)) * 0.5
        cy_min = min(ys)
        cz = (min(zs) + max(zs)) * 0.5
        centered_pos = [(x - cx, y - cy_min, z - cz) for x, y, z in all_pos]
        size_xyz = [round(max(xs) - min(xs), 4), round(max(ys) - min(ys), 4), round(max(zs) - min(zs), 4)]

        obj_rel = f"Models/{out_name}.obj"
        obj_path = kit_root / obj_rel
        ordered_mats = write_obj(obj_path, centered_pos, all_nrm, all_uv, list(mat_tris.items()))

        tri_count = sum(len(v) for v in mat_tris.values())
        extracted_assets.append(
            {
                "name": out_name,
                "category": category,
                "obj_relative_path": obj_rel,
                "vertex_count": len(centered_pos),
                "triangle_count": tri_count,
                "renderer_count": len(rends),
                "size_xyz": size_xyz,
                "materials": ordered_mats,
            }
        )

    materials_info: list[dict[str, Any]] = []
    copied_textures: set[str] = set()
    for m_guid, m_name in sorted(used_mat_guids.items(), key=lambda kv: kv[1]):
        rel = guid_map.get(m_guid, "")
        mat_path = source_assets / rel if rel else None
        if mat_path and mat_path.is_file():
            spec = parse_material_yaml(m_name, mat_path.read_text(encoding="utf-8", errors="ignore"), guid_map)
        else:
            spec = parse_material_yaml(m_name, "", guid_map)
        materials_info.append(spec)
        for key in ("base_map", "bump_map", "metallic_map", "occlusion_map", "emission_map"):
            tex_name = spec.get(key, "")
            if tex_name:
                src_tex = source_assets / "Texture2D" / tex_name
                if src_tex.is_file():
                    shutil.copyfile(src_tex, textures_dir / tex_name)
                    copied_textures.add(tex_name)

    sky_src = source_assets / "Cubemap" / "Day_Sky_HDRI.png"
    sky_copied = ""
    if sky_src.is_file():
        shutil.copyfile(sky_src, textures_dir / "Day_Sky_HDRI.png")
        sky_copied = "Day_Sky_HDRI.png"
        copied_textures.add("Day_Sky_HDRI.png")

    manifest = {
        "source_scene": "Scenes/level2.unity",
        "kit_root_asset_path": str(kit_root.relative_to(repo_root)).replace("\\", "/"),
        "skybox_texture": sky_copied,
        "extracted_count": len(extracted_assets),
        "material_count": len(materials_info),
        "texture_count": len(copied_textures),
        "assets": extracted_assets,
        "materials": materials_info,
    }
    manifest_out.parent.mkdir(parents=True, exist_ok=True)
    manifest_out.write_text(json.dumps(manifest, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    return manifest


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser()
    parser.add_argument("--root", type=Path, default=Path.cwd())
    parser.add_argument("--source-assets", type=Path)
    parser.add_argument("--kit-root", type=Path)
    parser.add_argument("--manifest-out", type=Path)
    return parser.parse_args()


def main() -> None:
    args = parse_args()
    root = args.root.resolve()
    source_assets = (args.source_assets or root / "Artifacts" / "NTR-Master-Extraction" / "UnityProject" / "ExportedProject" / "Assets").resolve()
    kit_root = (args.kit_root or root / "Assets" / "SORA" / "Environment" / "LocalImported" / "NTRMaster" / "ExtractedKit").resolve()
    manifest_out = (args.manifest_out or root / "Artifacts" / "NTREnvironmentAudit" / "extracted-kit-manifest.json").resolve()
    res = extract_kit(root, source_assets, kit_root, manifest_out)
    print(json.dumps({
        "extracted_count": res["extracted_count"],
        "material_count": res["material_count"],
        "texture_count": res["texture_count"],
        "houses": [a["name"] for a in res["assets"] if a["category"] == "house"],
        "bg_buildings": [a["name"] for a in res["assets"] if a["category"] == "bg_building"],
        "vehicles": [a["name"] for a in res["assets"] if a["category"] == "vehicle"],
    }))


if __name__ == "__main__":
    main()
