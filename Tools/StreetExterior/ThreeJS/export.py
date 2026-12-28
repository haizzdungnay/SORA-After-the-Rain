"""Export Three.js PR #47 to Artifacts/AlleyExport. Run npm ci inside the web
source, then python Tools/StreetExterior/ThreeJS/export.py <Three.js-directory>.
Uses Chrome and Python Playwright (same requirements as Three.js/check.py).
"""
import argparse
import base64
import json
import math
from pathlib import Path
import re
import struct
import tempfile
from urllib.parse import urlsplit
import zlib

from playwright.sync_api import sync_playwright


HERE = Path(__file__).resolve().parent
OUTPUT = HERE.parents[2] / "Artifacts" / "AlleyExport"
ORIGIN = "https://alley.invalid/"
HTML = """<link rel=icon href="data:,"><script type=importmap>{"imports":{
"three":"/node_modules/three/build/three.module.js",
"three/addons/":"/node_modules/three/examples/jsm/"}}</script>"""


def instrument(name, source):
    """Identify source construction boundaries in memory. Never rewrite the web project."""
    if name == "street.js":
        return source.replace("mergeGeometries(cables)", "mergeGeometries(globalThis.cables = cables)") + "\nexport {streetlight, mirror}\n"
    if name != "houses.js":
        return source
    source = source.replace("m = surfaces(random)", "m = globalThis.surfaces = surfaces(random)")
    for token, part in [
        ("box(root, m.stone, 0, -.052", "Ground"),
        ("box(root, m.fence, 0, 1,", "Boundary"),
        ("box(root, m.stone, 0, .175,", "Foundation"),
        ("box(root, pick(timber", "LowerWall"),
        ("box(root, pick(m.render)", "UpperWall"),
        ("box(root, m.cedar, 0, floor,", "Trim"),
        ("const gutter = roof(", "Roof"),
        ("const sideWall = group(", "SideWindows"),
        ("box(root, m.cedar, a * (w", "Trim"),
        ("cylinder(root, m.zinc, px,", "Gutters"),
        ("const awning = group(", "Awning"),
        ("entrance(root, m, gateX, z, random()", "Door"),
        ("const lowerWidth =", "Window"),
        ("const balcony = random()", "Balcony"),
        ("windowBay(root, m, random, gateX,", "UpperWindow"),
        ("ac(root, m, acX,", "AC"),
        ("box(root, length > 2", "Fence"),
        ("box(root, post, px,", "Gateposts"),
        ("const inset = m.detail()", "Mailbox"),
        ("const plate = mat(", "Plaque"),
        ("if (id === 2) noticeboard", "NoticeBoard"),
        ("if (style === 1 || style === 2)", "Gate"),
    ]:
        if source.count(token) != 1:
            raise ValueError(f"Unexpected source at {name} {part}. Check against PR #47.")
        source = source.replace(token, f"mark(root, '{part}'); {token}")
    return source + "\nfunction mark(root, part) { (root.userData.marks ??= []).push([root.children.length, part]) }\n"


def serve(route, web):
    url = route.request.url
    if url == ORIGIN:
        return route.fulfill(content_type="text/html", body=HTML)
    name = urlsplit(url).path.lstrip("/")
    path = (web / name).resolve()
    if name == "export.js":
        path = HERE / name
    elif not path.is_relative_to(web):
        return route.abort()
    if not (url.startswith(ORIGIN) and path.is_file() and path.suffix == ".js"):
        return route.abort()
    route.fulfill(content_type="text/javascript", body=instrument(name, path.read_text(encoding="utf-8")))


def rgba_png(data):
    # Preserve all four random channels byte-for-byte, even where alpha == 0.
    def chunk(kind, payload):
        return struct.pack(">I", len(payload)) + kind + payload + struct.pack(">I", zlib.crc32(kind + payload))
    assert len(data) == 256 * 256 * 4
    rows = b"".join(b"\0" + data[i:i+1024] for i in range(0, len(data), 1024))
    return (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">2I5B", 256, 256, 8, 6, 0, 0, 0))
            + chunk(b"IDAT", zlib.compress(rows)) + chunk(b"IEND", b""))


def check(models, textures, metadata):
    materials = {}
    expected = {
        "HouseA", "HouseB", "HouseC", "HouseD", "Roof", "Door", "Gutters", "AC", "Fence",
        "Gate", "Mailbox", "NoticeBoard", "Plaque", "Siding", "Wall", "Balcony", "Window",
        "WireSpan", "Pole", "Streetlight", "ServiceDrop", "Mirror", "Bike", "Car",
        "Pine", "Broadleaf", "Pot", "FlowerPot", "Planter", "Shrub",
        "Road", "Drain", "Grate", "DrainRun", "Manhole",
    }
    assert {p.stem for p in models.glob("*.glb")} == expected
    for path in sorted(models.glob("*.glb")):
        raw = path.read_bytes()
        magic, version, size, length, kind = struct.unpack_from("<4sIII4s", raw)
        assert (magic, version, size, kind) == (b"glTF", 2, len(raw), b"JSON")
        gltf = json.loads(raw[20:20 + length])
        assert gltf["meshes"] and not any("uri" in b for b in gltf["buffers"])
        for accessor in gltf["accessors"]:
            if accessor["componentType"] == 5126:
                view = gltf["bufferViews"][accessor["bufferView"]]
                start = 28 + length + view.get("byteOffset", 0)
                values = memoryview(raw)[start:start + view["byteLength"]].cast("f")
                assert all(map(math.isfinite, values)), path
        for image in gltf.get("images", []):
            assert "bufferView" in image and (textures / (image["name"] + ".png")).exists(), image
        for material in gltf["materials"]:
            key = material["name"]
            assert re.fullmatch("[A-Za-z0-9]+", key), key
            signature = json.dumps(material, sort_keys=True)
            def resolve_index(match):
                return gltf["textures"][int(match[1])]["name"]
            signature = re.sub(r'"index": (\d+)', resolve_index, signature)
            assert materials.setdefault(key, signature) == signature, f"Material mismatch for {key}"
        if path.stem.startswith("House"):
            parts = {node["name"] for node in gltf["nodes"]}
            assert {"LowerWall", "UpperWall", "Roof", "Gutters", "Door", "Window", "AC", "Gateposts", "Fence", "Plaque"} <= parts
    rows = json.loads(metadata.read_text(encoding="utf-8"))["materials"]
    assert {r["name"] for r in rows} == materials.keys()
    for row in rows:
        for slot in ("texture", "emissionMap", "normalMap", "metallicRoughnessMap"):
            assert not row[slot] or (textures / (row[slot] + ".png")).is_file(), row
    print(f"PASS {len(expected)} models, {len(materials)} materials, {len(list(textures.glob('*.png')))} textures")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path)
    web = parser.parse_args().source.resolve()
    if not (web / "node_modules/three/build/three.module.js").is_file():
        parser.error("Expected Three.js source after npm ci")
    OUTPUT.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=OUTPUT.parent) as staging, sync_playwright() as pw:
        models, textures = Path(staging) / "Models", Path(staging) / "Textures"
        models.mkdir()
        textures.mkdir()

        def save(name, encoded):
            if not re.fullmatch(r"[A-Za-z0-9]+\.(glb|png|rgba)", name):
                raise ValueError(name)
            data = base64.b64decode(encoded, validate=True)
            if name.endswith(".rgba"):
                data = rgba_png(data)
                name = name[:-5] + ".png"
            path = (models if name.endswith(".glb") else textures) / name
            if path.exists():
                raise ValueError(f"Duplicate output {name}")
            path.write_bytes(data)

        browser = pw.chromium.launch(channel="chrome", args=["--enable-gpu"])
        page = browser.new_page()
        page.route("**/*", lambda route: serve(route, web))
        page.expose_function("saveFile", save)
        metadata = Path(staging) / "materials.json"
        page.expose_function("saveMaterials", lambda rows: metadata.write_text(
            json.dumps({"materials": rows}, indent=2, allow_nan=False), encoding="utf-8"))
        errors = []
        page.on("console", lambda msg: (errors.append(msg.text) if msg.type == "error" else print(msg.text, flush=True)))
        page.goto(ORIGIN)
        page.evaluate("async () => (await import('/export.js')).build()")
        browser.close()
        assert not errors, errors
        check(models, textures, metadata)
        metadata.replace(OUTPUT / metadata.name)
        for directory in (models, textures):
            destination = OUTPUT / directory.name
            destination.mkdir(exist_ok=True)
            for file in directory.iterdir():
                file.replace(destination / file.name)


if __name__ == "__main__":
    main()
