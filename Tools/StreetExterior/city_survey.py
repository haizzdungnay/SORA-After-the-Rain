"""Build a local atlas from AlleyReview -citySurvey. Run from project root."""
import csv
import json
import math
import re
import sys
from collections import Counter
from pathlib import Path

source = Path(sys.argv[1])
layout = json.loads(Path("Docs/StreetExterior/V04_DENSE_GRID_LAYOUT.json").read_text(encoding="utf8"))
# ponytail: V04 grid and CityToGameOffset. Export axes from Unity if the grid changes.
xs = sorted(17 - x for x in layout["roads_x"])
zs = [z - 12 for z in layout["roads_z"]]
half = layout["road_width_m"] / 2
span = 45 - 2 * half
assert xs == [-73, -28, 17, 62] and zs == [-57, -12, 33, 78] and span == 36


def rows(name):
    with (source / (name + ".tsv")).open(encoding="utf-8-sig") as f:
        yield from csv.reader(f, delimiter="\t")


def vec(value):
    x, y, z = map(float, value.strip("()").split(","))
    if not all(map(math.isfinite, (x, y, z))):
        raise ValueError(f"Non-finite vector: {value}")
    return x, y, z


def rect(x, z, dx, dz):
    return dict(x=round(x, 4), z=round(z, 4), dx=round(dx, 4), dz=round(dz, 4))


def box3(center, size):
    x, y, z = vec(center)
    dx, dy, dz = vec(size)
    if min(dx, dy, dz) < 0:
        raise ValueError(f"Negative size: {size}")
    return dict(**rect(x, z, dx, dz), y=y, dy=dy)


def flat(box):
    return rect(*(box[k] for k in ("x", "z", "dx", "dz")))


def dimensions(prefix, box):
    return {prefix + k: box.get(k) if box else None for k in ("x", "y", "z", "dx", "dy", "dz")}


def insert(table, key, value):
    if not key or key in table:
        raise ValueError(f"Empty or duplicate ID: {key!r}")
    table[key] = value


def overlaps(a, b):
    return all(2 * abs(a[k] - b[k]) < a["d"+k] + b["d"+k] - 0.001 for k in "xz")


def facing(forward):
    x, _, z = forward
    if math.hypot(x, z) < .5:
        raise ValueError(f"Invalid frontage direction: {forward}")
    return ("E" if x > 0 else "W") if abs(x) > abs(z) else ("N" if z > 0 else "S")


views, lots, objects, blocks, nodes, streets, sides, gaps = [], [], [], [], [], [], [], []
view_ids = set()
for key, pos, yaw, pitch in rows("views"):
    if key in view_ids or not re.fullmatch(r"(?:F-)?[HV][1-4]-[0-4]-[NSEW]|B0[1-9]|T-[A-Za-z0-9_-]+", key):
        raise ValueError(f"Unexpected or duplicate image ID: {key}")
    view_ids.add(key)
    x, y, z = vec(pos)
    png = source / (key + ".png")
    with png.open("rb") as img:
        if img.read(8) != b"\x89PNG\r\n\x1a\n" or png.stat().st_size <= 10000:
            raise ValueError(f"Invalid PNG: {png}")
    views.append(dict(id=key, x=x, y=y, z=z, yaw=float(yaw), pitch=float(pitch), fov=86 if key.startswith("F-") else 64))
for b in layout["blocks"]:
    x, z = b["center_xz"]
    blocks.append(dict(id=b["id"], **rect(17-x, z-12, span, span)))
for i, x in enumerate(xs, 1):
    for j, z in enumerate(zs, 1):
        nodes.append(dict(id=f"V{i}-H{j}", **rect(x, z, 9, 9)))

required = {b["id"] for b in blocks}
for i in range(1, 5):
    for j in range(1, 5):
        required.update((f"H{j}-{i}-E", f"H{j}-{i-1}-W", f"V{i}-{j}-N", f"V{i}-{j-1}-S"))
        if i < 4:
            required.update((f"F-H{j}-{i}-N", f"F-H{j}-{i}-S", f"F-V{j}-{i}-E", f"F-V{j}-{i}-W"))
wrong = required ^ {v for v in view_ids if not v.startswith("T-")}
if wrong:
    raise ValueError(f"Wrong base view IDs: {sorted(wrong)}")

measured = (source / "scene.tsv").exists()
models, walls, plinths, boxes, houseboxes = {}, {}, {}, {}, {}
cars, solids, shadows = {}, {}, {}
district, props, houses, bases, unpaired = {}, [], [], [], []


def building(key, model, origin, site, pos, forward, mesh):
    if not re.fullmatch(r"[A-Za-z0-9_-]+", key) or not model:
        raise ValueError(f"Invalid lot: {key!r}, {model!r}")
    insert(models, key, dict(model=model, origin=origin, site=site, face=facing(forward),
                             pivot_x=pos[0], pivot_y=pos[1], pivot_z=pos[2],
                             forward_x=forward[0], forward_z=forward[2], **dimensions("mesh_", mesh)))


if measured:
    scene = rows("scene")
    if next(scene, []) != "kind id model site position forward center size".split():
        raise ValueError("Unknown scene.tsv format")
    for kind, key, model, site, pos, forward, center, size in scene:
        box, at, direction = box3(center, size), vec(pos), vec(forward)
        if kind in ("lot", "glb", "glbCulled", "mart"):
            building(key, model, kind, site, at, direction, box)
        elif kind == "wall":
            insert(walls, key, dict(box, source=model))
        elif kind == "housebox":
            insert(houseboxes, key, box)
        elif kind in ("vehicle", "shadow"):
            insert(cars if kind == "vehicle" else shadows, key,
                   dict(model=model, site=site, at=at, direction=direction, box=box))
        else:
            raise ValueError(f"Unknown scene kind: {kind}")
    if "NE-01" not in models or models["NE-01"]["origin"] != "mart" or (walls.keys() | houseboxes.keys()) - models.keys():
        raise ValueError("Missing MART or unowned survey record")

for index, (name, pos, forward, center, size) in enumerate(rows("district"), 1):
    box = box3(center, size)
    model, sep, key = name.partition("_Lot_")
    if sep:
        insert(district, key, model)
        if measured:
            if key not in models or models[key]["model"] != model:
                raise ValueError(f"District/scene mismatch: {key}")
        else:
            # Old TSV records raw forward. New scene.tsv already stores the corrected face.
            direction = vec(forward)
            if model == "House_08":
                direction = tuple(-v for v in direction)
            building(key, model, "lot", "", vec(pos), direction, box)
    elif name not in ("Car", "Paving and open drains"):
        props.append(dict(id=f"D{index:04}", kind=name, **flat(box)))
        if name == "Masonry plinth":
            bases.append(box)
if not district:
    raise ValueError("No district lots mounted")

anchors_by_lot = {}
for name, center, size in rows("colliders"):
    box = box3(center, size)
    group, _, key = name.partition(" - ")
    if box["dx"] == 0 or box["dz"] == 0:  # Disabled colliders in pre-scene.tsv captures.
        continue
    if name == "Store tiled floor":
        insert(boxes, "NE-01", box)
        if not measured:
            building("NE-01", "SORA MART", "mart", name, vec(center), (0, 0, -1), flat(box))
    elif measured and name.partition("_")[0] in models and "_" in name and "_Cover_" not in name:
        anchors_by_lot.setdefault(name.partition("_")[0], []).append(box)
    elif name == "House":
        houses.append(box)
    elif name in models or re.fullmatch("[NS][EW]-0[1-4]", name) or group == "BUILDING":
        insert(boxes, key if group == "BUILDING" else name, box)
    elif group in ("VEHICLE", "ROAD_BLOCK", "HARD_BOUNDARY") or name == "Car":
        slot = f"Car-{box['x']}" if name == "Car" else key
        if group == "VEHICLE" or name == "Car":
            insert(solids, slot, box)
        objects.append(dict(id=slot, kind=group, **flat(box)))
# Actual solid envelope for split colliders. Keep each stair/rail separately in colliders.tsv.
for k, parts in anchors_by_lot.items():
    bounds = {}
    for axis in "xyz":
        lo = min(b[axis] - b["d"+axis]/2 for b in parts)
        hi = max(b[axis] + b["d"+axis]/2 for b in parts)
        bounds[axis], bounds["d"+axis] = round((lo+hi)/2, 4), round(hi-lo, 4)
    insert(boxes, k, bounds)
if "NE-01" not in boxes:
    raise ValueError("Missing MART floor")
objects.extend(props)
for i, (name, pos) in enumerate(rows("interactions"), 1):
    x, _, z = vec(pos)
    objects.append(dict(id=f"I{i:02}", kind=name, **rect(x, z, 0, 0)))

if measured:
    for key, box in houseboxes.items():
        if houses.count(box) != 1:
            raise ValueError(f"Missing or ambiguous House collider: {key}")
        houses.remove(box)
        insert(boxes, key, box)
    # A remaining solid is an obstruction, never proof that its GLB was instantiated.
    for i, box in enumerate(houses, 1):
        insert(boxes, f"House-{i}", box)
elif houses:
    # Legacy only. Use the matching capture revision, never enumerate a plan into the atlas.
    sites = json.loads(Path("Assets/SORA/Resources/Alley/CityFrontages.json").read_text(encoding="utf8"))["sites"]
    for box in houses:
        site, = [s for s in sites for b in s["boxes"] if b["name"] == "House" and
                 rect(b["x"], b["z"], b["width"], b["depth"]) == flat(box)]
        house, = [m for m in site["models"] if m["id"].startswith("NHA-")]
        key = house["id"]
        insert(boxes, key, box)
        yaw = math.radians(house["yaw"])
        building(key, key, "legacyHouse", site["id"], (None,) * 3,
                 (round(math.sin(yaw), 6), 0, round(math.cos(yaw), 6)), None)

for key in sorted(boxes.keys() - models.keys()):
    unpaired.append(key)
    objects.append(dict(id=key, kind="Unpaired collider", **flat(boxes[key])))

# Dress adds sibling plinths, not children. Match by wall centre or, for old data, one containing lot.
for base in bases:
    owners = [k for k, wall in walls.items() if all(abs(base[a] - wall[a]) <= .002 for a in "xz")]
    if not owners:
        owners = [k for k, b in boxes.items() if k in district and k not in walls and
                  all(abs(base[a]-b[a]) <= b["d"+a]/2 for a in "xz")]
    if len(owners) == 1:
        insert(plinths, owners[0], base)

for key, model in sorted(models.items()):
    solid = boxes.get(key)
    footprint = flat(solid) if solid else rect(*(model["mesh_"+k] for k in ("x", "z", "dx", "dz")))
    block, = [b["id"] for b in blocks if overlaps(footprint, b)]
    wall, base = walls.get(key), plinths.get(key)
    lots.append(dict(id=key, block=block, **model, **footprint, side="", collider=bool(solid),
                     **dimensions("box_", solid), **dimensions("wall_", wall), **dimensions("plinth_", base),
                     wall_source=wall["source"] if wall else "",
                     wall_base_y=round(wall["y"] - wall["dy"]/2, 4) if wall else None,
                     plinth_top_y=round(base["y"] + base["dy"]/2, 4) if base else None,
                     closeup="T-"+key if "T-"+key in view_ids else ""))
if {v[2:] for v in view_ids if v.startswith("T-")} - models.keys():
    raise ValueError("Stair view without a lot")

# A replacement may keep the original solid and shadow. Join only at the same anchor.
def anchored(table, position, fallback):
    x, _, z = position
    matches = [key for key, b in table.items() if abs(b["x"]-x) <= .02 and abs(b["z"]-z) <= .02]
    if len(matches) > 1:
        raise ValueError(f"Ambiguous vehicle anchor: {position}")
    return matches[0] if matches else fallback


vehicles, bodies, cards = [], {}, {}
anchors = solids.copy()
for key, car in cars.items():
    slot = key if key in solids else anchored(solids, car["at"], key)
    insert(bodies, slot, car)
    if slot not in solids:
        box = car["box"]
        objects.append(dict(id=slot, kind="VEHICLE", **flat(box)))
        x, _, z = car["at"]
        anchors[slot] = box if car["site"] == "V05" else dict(x=x, z=z)
for key, card in shadows.items():
    insert(cards, anchored(anchors, card["at"], key), card["box"])
for key in sorted(solids.keys() | bodies.keys() | cards.keys()):
    body, solid, shadow = bodies.get(key), solids.get(key), cards.get(key)
    mesh = body["box"] if body else None
    vehicles.append(dict(id=key, **flat(mesh or solid or shadow), model=body["model"] if body else "",
                         site=body["site"] if body else "", forward_x=body["direction"][0] if body else None,
                         forward_z=body["direction"][2] if body else None,
                         visible=bool(body) if measured else None, shadow=bool(shadow) if measured else None,
                         collider=bool(solid), **dimensions("mesh_", mesh), **dimensions("box_", solid),
                         **dimensions("shadow_", shadow)))

for b in blocks:
    group = [l for l in lots if l["block"] == b["id"]]
    b.update(count=len(group), models=len({l["model"] for l in group}), area_pct=round(100 * sum(l["dx"]*l["dz"] for l in group)/span**2, 1))
    assert any(v["id"] == b["id"] and (v["x"], v["z"]) == (b["x"], b["z"]) for v in views)


def free_ranges(start, end, occupied):
    for lo, hi in sorted(occupied):
        if start >= end:
            break
        if lo > start:
            yield start, min(lo, end)
        start = max(start, hi)
    if start < end:
        yield start, end


def interval(item, axis):
    t, r = item[axis], item["d"+axis]/2
    return t-r, t+r


# Each road has three links between intersections plus two stubs up to the barriers.
for prefix, centers, cross, axis, directions in [("H", zs, xs, "x", "SN"), ("V", xs, zs, "z", "WE")]:
    horizontal = prefix == "H"
    across = "z" if horizontal else "x"

    def strip(mid, offset, length, depth):
        return rect(mid, offset, length, depth) if horizontal else rect(offset, mid, depth, length)

    for i, c in enumerate(centers, 1):
        ends = sorted(o[axis] for o in objects if o["kind"] == "ROAD_BLOCK" and o[across] == c)
        assert len(ends) == 2
        points = [ends[0], *cross, ends[1]]
        for j, (a, b) in enumerate(zip(points, points[1:])):
            segment = f"{prefix}{i}-{j}"
            m = (a+b)/2
            photos = " ".join(v["id"] for v in views if v["id"].startswith(segment+"-"))
            assert len(photos.split()) == (1 if j in (0, 4) else 2)
            streets.append(dict(id=segment, **strip(m, c, b-a, 9), start=a, end=b, photos=photos))
            if j in (0, 4):
                continue
            for sign, direction in zip((-1, 1), directions):
                sid = segment + "-" + direction
                assert any(v["id"] == "F-" + sid for v in views)
                side_photos = f"F-{sid} {photos}"
                band = strip(m, c + sign*(half+5), span, 10)
                block, = [t["id"] for t in blocks if overlaps(t, band)] or ["RIM"]
                near = [l for l in lots if overlaps(l, band)]
                toward_road = directions[1] if sign < 0 else directions[0]
                front = [l for l in near if l["face"] == toward_road]
                for l in front:
                    assert not l["side"]
                    l["side"] = sid
                projected = [interval(l, axis) for l in near]
                start, end = a+half, b-half
                free = sum(hi-lo for lo, hi in free_ranges(start, end, projected))
                width = sum(l["d"+axis] for l in front)
                priority = "RIM" if block == "RIM" else "P1" if width == 0 else "P2" if width < 15 else "P3"
                sides.append(dict(id=sid, segment=segment, block=block, priority=priority,
                                  **band, fronts=" ".join(l["id"] for l in front),
                                  flank=" ".join(l["id"] for l in near if l not in front),
                                  front_m=round(width, 3), free_m=round(free, 3), photos=side_photos))
                # Test rectangles only. Keep 2 m off curb, 3 m off corners, 0.75 m off neighbouring lots.
                for lo, hi in free_ranges(start+3, end-3, [(x-.75, y+.75) for x, y in projected]):
                    if hi-lo < 6:
                        continue
                    zone = strip((lo+hi)/2, c + sign*(half+6), hi-lo, 8)
                    hits = [o for o in objects if overlaps(zone, o)]
                    parked = [o["id"] for o in hits if o["kind"] in ("VEHICLE", "Car")]
                    gaps.append(dict(id=f"{sid}@{round((lo+hi)/2, 4):.3f}", side=sid, block=block,
                                     **zone, width=round(hi-lo, 3), vehicles=" ".join(parked),
                                     objects=" ".join(o["id"] for o in hits), photos=side_photos))

for g in gaps:
    assert not any(overlaps(g, l) for l in lots)
    g["conflicts"] = " ".join(t["id"] for t in gaps if t != g and overlaps(g, t))
assert len(streets) == 40 and len(sides) == 48
assert sum(s["block"] == "RIM" for s in sides) == 12
actions = {
    "P1": "Thử mặt nhà giữa hai hông, giữ lối vào sân",
    "P2": "Rà khoảng ngắt và góc nhìn trước khi thêm nhà",
    "P3": "Rà độ lặp, cổng, tường bên và chiều cao",
    "RIM": "Thử hậu cảnh sau bãi xe, giữ xe và hành lang biên",
    "END": "Rà tầm nhìn hai bên rào và nhà nền, giữ chặn đường",
}
work = []
for s in sides + [t for t in streets if t["id"].endswith(("-0", "-4"))]:
    priority = s.get("priority", "END")
    zones = [g for g in gaps if g["side"] == s["id"]]
    work.append(dict(id=s["id"], block=s.get("block", ""), priority=priority, x=s["x"], z=s["z"],
                     survey=" ".join(g["id"] for g in zones),
                     zone_x=" ".join(str(g["x"]) for g in zones),
                     zone_z=" ".join(str(g["z"]) for g in zones),
                     width_m=" ".join(str(g["width"]) for g in zones),
                     conflicts=" ".join(g["conflicts"] for g in zones if g["conflicts"]),
                     vehicles=" ".join(g["vehicles"] for g in zones if g["vehicles"]),
                     photos=s["photos"], proposal=actions[priority], status="Chưa duyệt",
                     asset="", owner="", notes="", verified_at=""))
work.sort(key=lambda w: (list(actions).index(w["priority"]), w["id"]))
data = dict(blocks=blocks, lots=lots, streets=streets, nodes=nodes, sides=sides, gaps=gaps,
            objects=objects, vehicles=vehicles, views=views, work=work)
used = set()
for name, items in data.items():
    keys = {r["id"] for r in items}
    selectable = name not in ("objects", "work", "views")
    if len(keys) != len(items) or (selectable and keys & used):
        raise ValueError(f"Duplicate ID in {name}")
    if selectable:
        used.update(keys)
    print(name, len(items))
print(Counter(s["priority"] for s in sides))
glb = [l for l in lots if l["origin"] in ("glb", "glbCulled", "legacyHouse")]
survey = dict(measured=measured, district=sum(l["origin"] == "lot" for l in lots), glb=len(glb),
              missing_baseline=sorted({f"NHA-{i:02}" for i in range(1, 11)} - {l["model"] for l in glb}),
              walls=len(walls), plinths=len(plinths), unpaired_plinths=len(bases)-len(plinths),
              no_collider=sorted(models.keys()-boxes.keys()), unpaired_colliders=unpaired,
              car_meshes=len(cars) if measured else None, car_shadows=len(shadows) if measured else None,
              car_colliders=len(solids))
print(survey)
payload = json.dumps(dict(data, survey=survey), ensure_ascii=False, separators=(",", ":"), allow_nan=False)
template = Path(__file__).with_suffix(".html").read_text(encoding="utf8")
template = template.replace("__LOTS__", str(len(lots))).replace("__VIEWS__", str(len(views)))
out = source / "atlas"
out.mkdir(exist_ok=False)
for name, items in data.items():
    if items:
        with (out / (name + ".csv")).open("w", newline="", encoding="utf-8-sig") as f:
            writer = csv.DictWriter(f, items[0].keys())
            writer.writeheader()
            writer.writerows(items)
(out / "city.json").write_text(payload, encoding="utf8")
(out / "index.html").write_text(template.replace("__CITY__", payload.replace("<", r"\u003c")), encoding="utf8")
