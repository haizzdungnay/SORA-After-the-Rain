"""Prepare SORA's local asset prompts. Run with Python 3 from any directory."""
import csv
import json
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
DOCS = ROOT / "Docs/StreetExterior"
OUT = ROOT / "LocalReferenceAssets/CityInbox"
SURVEY = ROOT / "Artifacts/ThreeJS/survey03"
GROUPS = {"NHA": "Nhà & tiệm", "NEN": "Hậu cảnh", "SAN": "Sân & cổng",
          "CAY": "Cây xanh", "XE": "Xe cộ", "DO": "Đời sống", "HT": "Hạ tầng",
          "MAT": "Vật liệu", "DEC": "Decal", "ANH": "Ảnh & hình in"}


def prompts(a):
    code, kind = a["id"], a["kind"]
    subject, detail, finish, check = (a[k] for k in ("subject", "form", "surface", "check"))
    size = a["size_m"].replace("x", " × ")
    art = f"""【Setting and motifs】
{detail}

【Materials and signs of use】
{finish}"""
    if kind == "scene":
        return {"Ảnh phối cảnh": f"""Create one original photorealistic location study of {subject} for SORA: After the Rain. Compose a single {size} photograph, 3840 × 2160 target.

{art}

【Lighting and atmosphere】
It is the first clear interval after an early-summer shower in Tokyo. Let warm peach edges on towering cumulus fade through lilac into blue. Match the cool open-sky fill with restrained tungsten spill from lived-in rooms. Give thin water films a broken reflection and deep puddles a sharper one. Preserve texture in both clouds and shaded wall returns. No orange wash, cyberpunk neon or persistent downpour.

【Camera and quality review】
View from 1.61 m with a 28 mm full-frame lens, level verticals, natural grain, readable kerbs, overhead wires with realistic sag and plausible contact shadows. {check} Inspect the scale of door handles, windows and kerbs. No people, real brands, captions, UI or watermark. Save {code}.png. This is a design proposal for review."""}

    if kind == "print":
        return {"Hình in": f"""Create an original flat print graphic of {subject} for a lived-in Tokyo street. The real print area is {size} m.

{art}

【Production】
Fill a canvas matching that physical aspect ratio with the printable design, straight-on in even diffuse light. Keep graphic edges clean and original. Exclude scene lighting, cast shadows, perspective, signatures, lettering and presentation mockups. {check} Export {code}.png, sRGB, 4096 pixels on the long edge, with clean alpha where indicated."""}

    if kind == "decal":
        return {"Decal PNG": f"""Produce one isolated surface decal of {subject} for a Japanese neighbourhood after rain. It should cover {size} m at real scale.

{art}

【Output and inspection】
Straight-on orthographic projection, diffuse pigment only. Render a single sRGB PNG with straight alpha, at least 2048 pixels on the long edge. Match canvas proportions to the physical patch. Preserve translucent fringes and fine tips, with clear space at all four borders. No base material, cast light, white halo, fake checkerboard, caption or baked reflection. {check} Inspect over both pale and dark surfaces. Save {code}.png."""}

    if kind == "tile":
        brief = f"""【Material and scale】
One seamless patch of {subject} covering {size} m, viewed perpendicular to the surface. {detail}

【Wear and finish】
{finish} {check}"""
        return {
            "Ảnh BaseColor": f"""Create a single photorealistic, tileable base-colour texture for a Tokyo residential street in SORA: After the Rain.

{brief}

【Output and inspection】
Fill the square frame edge to edge. Reproduce dry diffuse pigment under calibrated neutral, shadowless light. Keep physical relief for the normal map. No perspective, borders, shadows, ambient occlusion, directional highlights, baked wetness, text or map montage. Match both axes seamlessly. Inspect a half-width and half-height offset for joins. Return only {code}_BaseColor.png, 4096 × 4096, sRGB.""",
            "Bộ PBR": f"""Author a relightable PBR material for a real-time Japanese street, using one periodic height and material graph. If supplied, keep {code}_BaseColor.png exactly registered to this graph.

{brief}

【Deliverables】
Export individual 4096 × 4096 PNG files sharing one UV origin and scale. Use {code}_BaseColor.png in sRGB with no lighting, {code}_NormalGL.png as a linear tangent normal with +Y up, {code}_Roughness.png linear with white rough, {code}_AO.png linear with white unoccluded, {code}_Height.png linear 16-bit with white high and {code}_Metallic.png linear, black for nonmetals and white only for exposed metal. Reuse surface features exactly across maps. Do not generate unrelated images for each channel or infer height merely from brightness.

【Lighting and quality review】
Check a 3 × 3 repeat at grazing light and under neutral and blue-hour environments. Offset both axes by half a tile, inspect normal continuity and alignment, then fix any seam or inverted detail. Leave wetness and puddle reflections to the game. Return actual map files, no contact sheet."""}

    mounting = "Use a ground-centred root at the base and place support contacts at Y=0."
    if code in ("SAN-05", "DO-06", "HT-01"):
        mounting = "Use a wall-mount root at the backplate centre with its back at Z=0 and the object projecting toward +Z."
    elif code == "HT-02":
        mounting = "Place the root at the centre of the top rim at Y=0, channel below it and open ends at X=±0.30 m."
    elif code.startswith("CAY-"):
        mounting = "Anchor the base of the main stem at the origin. Use layered alpha-cutout leaf clusters with padded UVs and readable twigs, no single crossed billboard."
    geometry = f"""【Setting, silhouette and proportions】
An original asset for a lived-in Tokyo residential neighbourhood after rain. Target outer dimensions including projections are {size} m in width × depth × height. {detail}

【Materials and signs of use】
{finish}"""
    spec = f"""【Asset delivery】
Deliver one self-contained glTF 2.0 binary named {code}.glb, root {code}, metres, Y up, front +Z, unit scale. {mounting} Keep a complete rear and underside where visible, meaningful part names, clean normals, textured UVs and embedded metallic-roughness PBR materials. Use sRGB colour, linear data maps and a separate emissive channel for any luminous surfaces. No permanent lighting, puddle glare or cast shadows in albedo. Exclude people, real brands, scenery, camera, lights and preview floor from the GLB."""
    return {
        "Ảnh cho 3D": f"""Create one isolated photorealistic image of {subject}, suitable as input to image-to-3D reconstruction.

{geometry}

【Camera and light】
One slightly elevated front three-quarter view, showing the front and right side, 70 mm lens, straight verticals. Fit the complete silhouette in a square frame with 10% clean margin on all sides. Soft neutral daylight on a uniform light-grey background. Keep recesses open and fine edges sharp. Show shape with gentle shading, no hard ground shadow, sunset tint or baked glare.

【Quality check】
{check} Only the requested subject. No scene, separate loose props, people, logo, text, dimensions, collage or turntable sheet. Export one 3072 × 3072 sRGB image named {code}_Ref.png.""",
        "Model 3D": f"""Build one editable, fully textured 3D asset of {subject}. If a reference image is attached, preserve its proportions, asymmetry and material boundaries on the unseen sides as well.

{geometry}

{spec}

【Quality review】
{check} Orbit 360 degrees, inspect from a pedestrian eye height of 1.61 m and check the measured bounds. Repair floating parts, inside-out faces, stretched UVs and coplanar flicker. Return the actual mesh and embedded materials.""",
        "Three.js → GLB": f"""Using Three.js, fully code {subject} as one original reusable 3D asset. Provide runnable browser source, an orbit viewer and a working GLB download.

{geometry}

{spec}

【Lighting and experience】
Build a separate preview scene with a neutral inspection mode and a blue-hour Tokyo mode. Let a cool HDR environment fill recesses, a low apricot key skim the edges and a faint warm bounce lift the underside. Preview on a rain-darkened surface with varying roughness. Preserve detail in highlights. Let the viewer orbit, zoom and return to a 1.61 m eye height.

【Development and quality review】
Use a matching Three.js and GLTFExporter release. Keep the asset in one export group. Bake procedural patterns to portable image textures and use standard PBR materials for export. Export only this group with binary output, then reload the GLB into a clean scene. {check} Run in a browser, inspect front, rear, side and close views, compare the reloaded bounds and materials, and fix defects. Report actual checks, flag any untested step and include the working source."""}


def build():
    def table(name):
        with (DOCS / name).open(encoding="utf-8-sig", newline="") as f:
            return list(csv.DictReader(f))

    work = {w["id"]: w for w in table("CITY_WORK.csv")}
    assets = table("CITY_ASSETS.csv")
    linked = {key: [] for key in work}
    ids = set()
    pages = ["# SORA · Kho prompt khu phố\n", "Mỗi mục là một tài nguyên. Chọn một prompt phù hợp với công cụ. Các tên file là gợi ý.\n"]
    for a in assets:
        code = a["id"]
        if not re.fullmatch(r"[A-Z]{2,3}-[0-9]{2}", code) or code in ids:
            raise ValueError(code)
        if a["kind"] not in ("model", "scene", "print", "tile", "decal") or not a["work_ids"]:
            raise ValueError(f"Missing kind or work IDs for {code}")
        ids.add(code)
        a["group"] = GROUPS[code.split("-")[0]]
        a["prompts"] = prompts(a)
        assert all(code in prompt for prompt in a["prompts"].values()), code
        a["sites"] = a["work_ids"].split()
        for key in a["sites"]:
            linked[key].append(code)
            if code.startswith("NHA-"):
                width, depth, _ = map(float, a["size_m"].split("x"))
                assert width <= float(work[key]["width_m"]) and depth <= 8, (code, key)
        pages.append(f"## {code} · {a['name_vi']}\n\nĐợt {a['batch']} · {a['work_ids']} · `Files/{code}/`\n\n{a['use_vi']} · {a['purpose_vi']}\n")
        for title, prompt in a["prompts"].items():
            pages.append(f"### {title}\n\n```text\n{prompt}\n```\n")

    assert len(work) == 64 and all(linked.values()), "Check unmapped CITY_WORK rows"
    for key, w in work.items():
        photo = w["photos"].split()[0] + ".png"
        if not re.fullmatch(r"(F-)?[HV][1-4]-[0-4]-[NSEW]\.png", photo):
            raise ValueError(photo)
        w["photo"] = "../../Artifacts/ThreeJS/survey03/" + photo if (SURVEY / photo).is_file() else ""
    for code in ids:
        (OUT / "Files" / code).mkdir(exist_ok=True, parents=True)
    ledger = OUT / "THEO_DOI.csv"
    if not ledger.exists():
        with ledger.open("x", encoding="utf-8-sig", newline="") as f:
            writer = csv.writer(f)
            writer.writerow(["id", "ten", "dot", "vi_tri", "thu_muc", "ten_file_chon", "cong_cu_tac_gia",
                             "nguon_bang_chung", "quyen_su_dung", "duyet", "ghi_chu"])
            for a in assets:
                writer.writerow([a["id"], a["name_vi"], a["batch"], a["work_ids"],
                                 "Files/" + a["id"], "", "", "", "", "Chưa duyệt", ""])
    with (OUT / "THEO_PHO.csv").open("w", encoding="utf-8-sig", newline="") as f:
        writer = csv.writer(f)
        writer.writerow(["id", "block", "priority", "ma_de_xuat", "vung_thu", "x", "z", "ngang_m", "chong_lan", "xe", "anh"])
        for key, w in work.items():
            writer.writerow([key, w["block"], w["priority"], " ".join(linked[key]), w["survey"],
                             w["zone_x"], w["zone_z"], w["width_m"], w["conflicts"], w["vehicles"], w["photos"]])
    (OUT / "PROMPTS.md").write_text("\n".join(pages), encoding="utf8")
    fields = "id block priority x z survey zone_x zone_z width_m conflicts vehicles photos proposal photo".split()
    sites = {k: {name: w[name] for name in fields} for k, w in work.items()}
    data = json.dumps([assets, sites], ensure_ascii=False).replace("<", r"\u003c")
    template = Path(__file__).with_suffix(".html").read_text(encoding="utf8")
    (OUT / "index.html").write_text(template.replace("__DATA__", data), encoding="utf8")
    print(len(ids), "assets,", sum(len(a["prompts"]) for a in assets), "prompts,", len(work), "sites")
    print(OUT / "index.html")


if __name__ == "__main__":
    build()
