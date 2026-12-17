"""Build a local atlas from AlleyReview -citySurvey. Run from project root."""
import csv
import json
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
    return x, y, z


def rect(x, z, dx, dz):
    return dict(x=round(x, 4), z=round(z, 4), dx=round(dx, 4), dz=round(dz, 4))


def bounds(center, size):
    x, _, z = vec(center)
    dx, _, dz = vec(size)
    return rect(x, z, dx, dz)


def overlaps(a, b):
    return all(2 * abs(a[k] - b[k]) < a["d"+k] + b["d"+k] - 0.001 for k in "xz")


def facing(model, forward):
    x, _, z = vec(forward)
    sign = -1 if model == "House_08" else 1  # SoraNtrRuntimeDistrict.Dress
    return {(0, 1): "N", (0, -1): "S", (1, 0): "E", (-1, 0): "W"}[sign*x, sign*z]


views, lots, objects, blocks, nodes, streets, sides, gaps = [], [], [], [], [], [], [], []
for key, pos, yaw, pitch in rows("views"):
    if not re.fullmatch(r"(?:F-)?[HV][1-4]-[0-4]-[NSEW]|B0[1-9]", key):
        raise ValueError(f"Unexpected image ID: {key}")
    x, y, z = vec(pos)
    assert (source / (key + ".png")).stat().st_size > 10000
    views.append(dict(id=key, x=x, y=y, z=z, yaw=int(yaw), pitch=int(pitch), fov=86 if key.startswith("F-") else 64))
for b in layout["blocks"]:
    x, z = b["center_xz"]
    blocks.append(dict(id=b["id"], **rect(17-x, z-12, span, span)))
for i, x in enumerate(xs, 1):
    for j, z in enumerate(zs, 1):
        nodes.append(dict(id=f"V{i}-H{j}", **rect(x, z, 9, 9)))

boxes, houses = {}, []
for name, center, size in rows("colliders"):
    box = bounds(center, size)
    group, _, key = name.partition(" - ")
    if name == "Store tiled floor":
        boxes["NE-01"] = box
    elif name == "House":
        houses.append(box)
    elif re.fullmatch("[NS][EW]-0[1-4]", name) or group == "BUILDING":
        boxes[key or name] = box
    elif group in ("VEHICLE", "ROAD_BLOCK", "HARD_BOUNDARY") or name == "Car":
        objects.append(dict(id=key or f"Car-{box['x']}", kind=group, **box))

models = {"NE-01": ("SORA MART", "S", boxes["NE-01"], None)}
for index, (name, pos, forward, center, size) in enumerate(rows("district"), 1):
    model, sep, key = name.partition("_Lot_")
    if sep:
        assert key not in models
        models[key] = model, facing(model, forward), bounds(center, size), vec(size)[1]
    elif name not in ("Car", "Paving and open drains"):
        objects.append(dict(id=f"D{index:04}", kind=name, **bounds(center, size)))
for i, (name, pos) in enumerate(rows("interactions"), 1):
    x, _, z = vec(pos)
    objects.append(dict(id=f"I{i:02}", kind=name, **rect(x, z, 0, 0)))
assert set(models) == set(boxes) and len(boxes) == 76
if houses:
    # Match only mounted solids. Missing GLBs must not fill empty plots in the atlas.
    sites = json.loads(Path("Assets/SORA/Resources/Alley/CityFrontages.json").read_text(encoding="utf8"))["sites"]
    for box in houses:
        site, = [s for s in sites for b in s["boxes"] if b["name"] == "House" and
                 rect(b["x"], b["z"], b["width"], b["depth"]) == box]
        house, = [m for m in site["models"] if m["id"].startswith("NHA-")]
        key = house["id"]
        assert key not in boxes
        boxes[key] = box
        # These captures record the house collider only. Leave unmeasured mesh bounds blank.
        face = {0: "N", 90: "E", 180: "S", 270: "W"}[house["yaw"] % 360]
        models[key] = key, face, dict.fromkeys(("x", "z", "dx", "dz")), None
for key, box in sorted(boxes.items()):
    model, face, mesh, h = models[key]
    block, = [b["id"] for b in blocks if overlaps(box, b)]
    lots.append(dict(id=key, block=block, model=model, face=face, **box,
                     mesh_x=mesh["x"], mesh_z=mesh["z"], mesh_dx=mesh["dx"], mesh_dz=mesh["dz"],
                     mesh_dy=h, side=""))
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
                front = [l for l in near if l["face"] == toward_road and "INNER" not in l["id"]]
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
                    cars = [o["id"] for o in hits if o["kind"] in ("VEHICLE", "Car")]
                    gaps.append(dict(id=f"{sid}@{round((lo+hi)/2, 4):.3f}", side=sid, block=block,
                                     **zone, width=round(hi-lo, 3), vehicles=" ".join(cars),
                                     objects=" ".join(o["id"] for o in hits), photos=side_photos))

for g in gaps:
    assert not any(overlaps(g, l) for l in lots)
    g["conflicts"] = " ".join(t["id"] for t in gaps if t != g and overlaps(g, t))
assert all(bool(l["side"]) == ("INNER" not in l["id"]) for l in lots)
assert len(views) == 121 and len(streets) == 40 and len(sides) == 48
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
            objects=objects, views=views, work=work)
for name, items in data.items():
    assert len({r["id"] for r in items}) == len(items), name
    print(name, len(items))
print(Counter(s["priority"] for s in sides))
out = source / "atlas"
out.mkdir(exist_ok=False)
for name, items in data.items():
    if items:
        with (out / (name + ".csv")).open("w", newline="", encoding="utf-8-sig") as f:
            writer = csv.DictWriter(f, items[0].keys())
            writer.writeheader()
            writer.writerows(items)
payload = json.dumps(data, ensure_ascii=False, separators=(",", ":"))
(out / "city.json").write_text(payload, encoding="utf8")
template = Path(__file__).with_suffix(".html").read_text(encoding="utf8")
template = template.replace("__LOTS__", str(len(lots)))
(out / "index.html").write_text(template.replace("__CITY__", payload.replace("<", r"\u003c")), encoding="utf8")
