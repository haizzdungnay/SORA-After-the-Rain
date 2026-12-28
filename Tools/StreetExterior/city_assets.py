"""Prepare SORA's local asset prompts. Run with Python 3 from any directory."""
import argparse
import csv
import hashlib
import io
import json
import re
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
DOCS = ROOT / "Docs/StreetExterior"
OUT = ROOT / "LocalReferenceAssets/CityInbox"
SURVEY = ROOT / "Artifacts/ThreeJS/survey03"
PACKS = {
    "P01": ("Nhà ở · Bốn mặt phố ưu tiên", "NHA-01 NHA-02 NHA-03 NHA-04"),
    "P02": ("Nhà hẹp, căn hộ và xưởng gốm", "NHA-05 NHA-07 NHA-09"),
    "P03": ("Tiệm may, hiệu sách và quán ăn", "NHA-06 NHA-08 NHA-10"),
    "P04": ("Cổng, tường và sân nhà", "SAN-01 SAN-02 SAN-03 SAN-04 SAN-05"),
    "P05": ("Thông, zelkova và phong Nhật", "CAY-01 CAY-02 CAY-03"),
    "P06": ("Cây bụi, hàng rào và long não", "CAY-04 CAY-05 CAY-06"),
    "P07": ("Ô tô kei, xe tải và xe giao hàng", "XE-01 XE-02 XE-03"),
    "P08": ("Xe đạp và xe tay ga", "XE-04 XE-05"),
    "P09": ("Đồ dùng trước cửa nhà", "DO-01 DO-02 DO-04"),
    "P10": ("Tiện ích và quầy ven đường", "DO-03 DO-05 DO-06"),
    "P11": ("Điện, thoát nước và giao thông", "HT-01 HT-02 HT-03 HT-04"),
    "P12": ("Cụm nhà hậu cảnh bốn hướng", "NEN-01 NEN-02 NEN-03 NEN-04"),
    "P13": ("PBR · Vữa, gỗ, ngói, block và tôn", "MAT-01 MAT-02 MAT-03 MAT-04 MAT-06"),
    "P14": ("PBR · Đường, gạch, vỏ cây, rãnh và tường", "MAT-05 MAT-07 MAT-08 MAT-09 MAT-10"),
    "P15": ("Decal · Vệt mưa, rêu, nứt và gỉ", "DEC-01 DEC-02 DEC-03 DEC-04"),
    "P16": ("Ảnh phối cảnh khu phố sau mưa", "ANH-01 ANH-02 ANH-03 ANH-04"),
    "P17": ("Hình in rèm và biển tròn", "ANH-05 ANH-06"),
}
CHANNELS = ("BaseColor", "NormalGL", "Roughness", "AO", "Height", "Metallic")
BRIEFS = {
    "model": """Using Three.js or a 3D authoring tool, build the original, independently reusable models below. Finish every ID. Export one self-contained glTF 2.0 binary per ID, with the root named after that ID. Never merge the batch into a single scene.
Use metres, width × depth × height including projections, Y up, front +Z, unit scale. Ground the base at the origin unless specified. Keep clean normals, meaningful parts, working UVs, embedded PBR textures and separate emissive controls. Exclude cameras, preview floor and lights from the GLBs. If coding in Three.js use matching GLTFExporter in binary mode and bake procedural shaders to portable maps.
For each ID also render <ID>_Ref.png in its own folder, neutral grey background, soft light, isolated three-quarter view with clean margins. Reload the GLB independently. Inspect the rear, sides, underside and a 1.61 m pedestrian view. Test cool HDR skylight against warm window bounce after rain. Fix scale, floating parts, clipping and broken UVs. Keep editable source alongside the export.""",
    "tile": """Create a distinct seamless PBR material for every ID below. Dimensions are real patch width × height in metres. Use one periodic material graph per ID so all six maps share the same UV origin, features and scale.
Export separate 4096 × 4096 PNG files. BaseColor is dry diffuse colour in sRGB. All other maps use linear data. NormalGL is tangent-space +Y up. Roughness is white for rough, AO white for unoccluded, Height 16-bit white for high and Metallic white only on exposed metal. Keep cast shadows, sky, wetness and puddles out of the maps. Check a 3 × 3 repeat and half-tile offsets under grazing and neutral light. Fix seams and misaligned channels before delivery.""",
    "decal": """Create an independent sRGB PNG decal for each ID with genuine straight alpha. Match the real width × height in metres, at least 2048 px on the long edge. Orthographic pigment only. Leave transparent margins, fine fringes and no backing surface, cast shadow, baked reflection, halo or fake transparency grid. Check over pale and dark surfaces.""",
    "scene": """Create separate original photorealistic location studies, one 3840 × 2160 PNG per ID. Show an early-summer shower just cleared at magic hour. Layer sunset-lit cumulus over blue ambient sky, warm domestic lights and restrained bounce. Break sharp puddle reflections into rough, drying asphalt. Use a 28 mm full-frame lens from 1.61 m, straight verticals, natural grain, sagging wires and believable contact shadows. Check scale, highlight roll-off and shadow detail at full size. Preserve existing street geometry. These are proposals, never label them as Unity captures.""",
    "print": """Create separate flat printable designs, one sRGB PNG per ID. Match physical width × height in metres with 4096 px on the long edge. Work straight-on in neutral diffuse light with clean edges, alpha where specified and no perspective, shadows, text or presentation mockups. Inspect edge quality at full resolution.""",
}


def outputs(a):
    code = a["id"]
    if a["kind"] == "tile":
        return [f"{code}_{c}.png" for c in CHANNELS]
    if a["kind"] == "model":
        return [code + ".glb", code + "_Ref.png"]
    return [code + ".png"]


def prompt(pack, items):
    kind, = {a["kind"] for a in items}
    job = [f"""SORA: After the Rain · {pack}
Complete all {len(items)} items as separate original assets for a lived-in residential neighbourhood in Tokyo. Keep wear purposeful and scale believable. No people, real brands, watermarks, collages or copied assets.

【Production and inspection】
{BRIEFS[kind]}

【Save destinations and individual briefs】
All paths are relative to the active SORA project root containing Tools/StreetExterior/city_assets.py and Docs/StreetExterior/CITY_ASSETS.csv. If starting in the main checkout, look in .worktrees/ntr-environment-audit for that project. Check LocalReferenceAssets/CityInbox/THEO_DOI.csv by ID first. Reuse existing valid files. Never overwrite an existing deliverable. Keep new alternatives in a version subfolder and report them separately. Do not edit Unity Assets, gameplay or CITY_WORK.csv."""]
    for a in items:
        code = a["id"]
        size = a["size_m"].replace("x", " × ") + ("" if kind == "scene" else " m")
        extra = ""
        if code in ("SAN-05", "DO-06", "HT-01"):
            extra = " Use a wall-mount root at the backplate centre, back at Z=0, projecting toward +Z."
        elif code == "HT-02":
            extra = " Centre the top rim at Y=0, channel below it and open ends at X=±0.30 m."
        elif code.startswith("CAY-"):
            extra = " Anchor stems at ground level. Use layered cutout foliage with padded UVs."
        paths = "\n".join(f"LocalReferenceAssets/CityInbox/Files/{code}/{f}" for f in a["outputs"])
        job.append(f"""【{code} · {size} · {a['work_ids']}】
Create {a['subject']}. {a['form']}
{a['surface']} {a['check']}{extra}
{paths}""")

    job.append(f"""【Required inventory update and handoff】
Save the files above, inspect each output, and keep tool, author and source or licence evidence in each ID folder. Never invent usage rights or approve an asset. With local access, run this command from the project root even if the batch is only partly complete.
python Tools/StreetExterior/city_assets.py --update {pack}
Reopen LocalReferenceAssets/CityInbox/THEO_DOI.csv and verify nhom_prompt, tep_da_nhan and tinh_trang_tep for every listed ID. Preserve all manual entries, approval decisions and selected files. Report each ID, actual path, checks performed, missing files and defects. A file receipt is not visual approval.
Without filesystem access, return downloadable files in the same folder structure plus a per-ID receipt and the command above. Explicitly report anything you could not generate or save. Never claim local files or the ledger were updated without verification.""")
    return "\n\n".join(job)


def receipt(a):
    # ponytail: check canonical file headers only. Inspect mesh and pixels before approval.
    folder = OUT / "Files" / a["id"]
    found = []
    for name in a["outputs"]:
        path = folder / name
        if not path.is_file():
            continue
        with path.open("rb") as f:
            header = f.read(24)
        if name.endswith(".glb"):
            valid = (header[:8] == b"glTF\x02\0\0\0" and len(header) == 24
                     and int.from_bytes(header[8:12], "little") == path.stat().st_size
                     and header[16:20] == b"JSON")
        else:
            valid = header[:8] == b"\x89PNG\r\n\x1a\n" and header[12:16] == b"IHDR" and len(header) == 24
        if valid:
            found.append(name)
    if len(found) == len(a["outputs"]):
        state = "Đủ file · chờ kiểm"
    elif not found:
        state = "Chưa nhận"
    elif a["kind"] == "model":
        state = "Thiếu GLB" if found[0].endswith(".png") else "Thiếu ảnh xem trước"
    else:
        state = f"{len(found)}/{len(a['outputs'])} kênh"
    return state, " ".join(found)


def update_ledger(path, assets, pack):
    original = path.read_bytes()
    reader = csv.DictReader(io.StringIO(original.decode("utf-8-sig"), newline=""), strict=True)
    fields = reader.fieldnames
    if not fields or "id" not in fields or len(fields) != len(set(fields)):
        raise ValueError("Check THEO_DOI.csv headers")
    rows = list(reader)
    if any(None in row or None in row.values() or not row["id"] for row in rows):
        raise ValueError("Check THEO_DOI.csv row lengths and IDs")
    by_id = {row["id"]: row for row in rows}
    if len(by_id) != len(rows):
        raise ValueError("Duplicate ledger ID")
    for field in ("nhom_prompt", "tep_da_nhan", "tinh_trang_tep"):
        if field not in fields:
            fields.append(field)
    for a in assets:
        if pack in ("ALL", a["pack"]):
            row = by_id[a["id"]]
            row.update(nhom_prompt=a["pack"], tep_da_nhan=a["received"], tinh_trang_tep=a["status"])
    result = io.StringIO(newline="")
    writer = csv.DictWriter(result, fields)
    writer.writeheader()
    writer.writerows(rows)
    data = result.getvalue().encode("utf-8-sig")
    if data == original:
        return
    backup = OUT / "Backups" / ("THEO_DOI-" + hashlib.sha256(original).hexdigest()[:16] + ".csv")
    backup.parent.mkdir(exist_ok=True)
    if not backup.exists():
        backup.write_bytes(original)
    if backup.read_bytes() != original:
        raise ValueError("Ledger backup verification failed")
    with tempfile.NamedTemporaryFile(dir=OUT, delete=False) as temp:
        temp.write(data)
    draft = Path(temp.name)
    try:
        if path.read_bytes() != original:
            raise ValueError("Ledger changed during scan. Run again.")
        draft.replace(path)
    finally:
        draft.unlink(missing_ok=True)


def build(update=None):
    def table(name):
        with (DOCS / name).open(encoding="utf-8-sig", newline="") as f:
            return list(csv.DictReader(f))

    work = {w["id"]: w for w in table("CITY_WORK.csv")}
    assets = table("CITY_ASSETS.csv")
    linked = {key: [] for key in work}
    indexed = {}
    pages = ["# SORA · Prompt theo nhóm\n", "Mỗi khối là một prompt hoàn chỉnh. Sao chép cả khối, gồm cả phần lưu file và cập nhật bảng.\n"]
    for a in assets:
        code = a["id"]
        if not re.fullmatch(r"[A-Z]{2,3}-[0-9]{2}", code) or code in indexed:
            raise ValueError(code)
        if a["kind"] not in ("model", "scene", "print", "tile", "decal") or not a["work_ids"]:
            raise ValueError(f"Missing kind or work IDs for {code}")
        indexed[code] = a
        a["outputs"] = outputs(a)
        a["status"], a["received"] = receipt(a)
        a["sites"] = a["work_ids"].split()
        for key in a["sites"]:
            linked[key].append(code)
            if code.startswith("NHA-"):
                width, depth, _ = map(float, a["size_m"].split("x"))
                assert width <= float(work[key]["width_m"]) and depth <= 8, (code, key)

    packs = []
    for pack, (name, codes) in PACKS.items():
        items = [indexed[c] for c in codes.split()]
        for item in items:
            if "pack" in item:
                raise ValueError("Duplicate assignment " + item["id"])
            item["pack"] = pack
        text = prompt(pack, items)
        packs.append(dict(id=pack, title=name, ids=codes.split(), prompt=text))
        pages.append(f"## {pack} · {name}\n\n{codes}\n\n```text\n{text}\n```\n")
    assert len(packs) < 20 and all("pack" in a for a in assets), "Check group assignments"
    assert len(work) == 64 and all(linked.values()), "Check unmapped CITY_WORK rows"
    for key, w in work.items():
        photo = w["photos"].split()[0] + ".png"
        if not re.fullmatch(r"(F-)?[HV][1-4]-[0-4]-[NSEW]\.png", photo):
            raise ValueError(photo)
        w["photo"] = "../../Artifacts/ThreeJS/survey03/" + photo if (SURVEY / photo).is_file() else ""
    for code in indexed:
        (OUT / "Files" / code).mkdir(exist_ok=True, parents=True)
    ledger = OUT / "THEO_DOI.csv"
    if not ledger.exists():
        with ledger.open("x", encoding="utf-8-sig", newline="") as f:
            writer = csv.writer(f)
            writer.writerow(["id", "ten", "dot", "vi_tri", "thu_muc", "ten_file_chon", "cong_cu_tac_gia",
                             "nguon_bang_chung", "quyen_su_dung", "duyet", "ghi_chu", "nhom_prompt",
                             "tep_da_nhan", "tinh_trang_tep"])
            for a in assets:
                writer.writerow([a["id"], a["name_vi"], a["batch"], a["work_ids"],
                                 "Files/" + a["id"], "", "", "", "", "Chưa duyệt", "",
                                 a["pack"], a["received"], a["status"]])
    elif update:
        update_ledger(ledger, assets, update)
    with (OUT / "THEO_PHO.csv").open("w", encoding="utf-8-sig", newline="") as f:
        writer = csv.writer(f)
        writer.writerow(["id", "block", "priority", "ma_de_xuat", "vung_thu", "x", "z", "ngang_m", "chong_lan", "xe", "anh"])
        for key, w in work.items():
            writer.writerow([key, w["block"], w["priority"], " ".join(linked[key]), w["survey"],
                             w["zone_x"], w["zone_z"], w["width_m"], w["conflicts"], w["vehicles"], w["photos"]])
    (OUT / "PROMPTS.md").write_text("\n".join(pages), encoding="utf8")
    fields = "id block priority x z survey zone_x zone_z width_m conflicts vehicles photos proposal photo".split()
    sites = {k: {name: w[name] for name in fields} for k, w in work.items()}
    for item in assets:
        for field in ("form", "surface", "check", "received"):
            del item[field]
    data = json.dumps([packs, assets, sites], ensure_ascii=False).replace("<", r"\u003c")
    template = Path(__file__).with_suffix(".html").read_text(encoding="utf8")
    (OUT / "index.html").write_text(template.replace("__DATA__", data), encoding="utf8")
    print(len(assets), "assets,", len(packs), "prompts,", len(work), "sites")
    print(OUT / "index.html")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--update", choices=[*PACKS, "ALL"], help="Refresh file receipts for one group or all IDs")
    build(parser.parse_args().update)
