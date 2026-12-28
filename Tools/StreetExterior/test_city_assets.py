"""Run python Tools/StreetExterior/test_city_assets.py from the project root."""
import csv
import json
import tempfile
from pathlib import Path

import city_assets as city


def read(path):
    with path.open(encoding="utf-8-sig", newline="") as f:
        return {r["id"]: r for r in csv.DictReader(f)}


if __name__ == "__main__":
    layout = city.ROOT / "Assets/SORA/Resources/Alley/CityFrontages.json"
    sites = json.loads(layout.read_text(encoding="utf-8"))["sites"]
    specs = read(city.DOCS / "CITY_ASSETS.csv")
    work = read(city.DOCS / "CITY_WORK.csv")
    assert len({site["id"] for site in sites}) == len(sites)
    ids = [model["id"] for site in sites for model in site["models"]]
    assert set(ids) == {code for code, row in specs.items() if row["kind"] == "model"}
    assert all(ids.count(code) == 1 for code in specs if code.startswith("NHA-"))
    corner = next(site for site in sites if site["id"] == "V3-2-E")
    assert any(m["id"] == "NHA-10" and m["yaw"] == -90 for m in corner["models"])
    for site in sites:
        assert site["id"] in work or site["id"].endswith(("-horizon", "-yard"))
        for model in site["models"]:
            if model["id"].startswith("NEN-"):
                assert site["id"].endswith("-horizon")
                assert abs(model["x"] + 5.5) > 85.5 or abs(model["z"] - 10.5) > 85.5
        houses = [m for m in site["models"] if m["id"].startswith("NHA-")]
        assert len(houses) == sum(b["name"] == "House" for b in site["boxes"]) <= 1
        if houses:
            assert houses[0]["yaw"] % 360 == {"E": 270, "W": 90, "N": 180, "S": 0}[site["id"][-1]]
        for box in site["boxes"]:
            assert min(box["width"], box["height"], box["depth"]) > 0
            assert abs(box["x"]) - box["width"]/2 > 7.2 or abs(box["z"] + 6.5) - box["depth"]/2 > 1.5
    sample = next(site for site in sites if site["id"] == "V2-2-E")
    assert {"NHA-01", "SAN-01", "CAY-01", "XE-04", "DO-01"} <= {m["id"] for m in sample["models"]}
    for box in sample["boxes"]:
        assert abs(box["x"] + 17.5) + box["width"] / 2 <= 4.000001
        assert box["z"] - box["depth"] / 2 >= 5.3  # 1.5 m route on the south side
        assert box["z"] + box["depth"] / 2 <= 16.8

    with tempfile.TemporaryDirectory() as tmp:
        city.OUT = Path(tmp)
        city.build()
        ledger = city.OUT / "THEO_DOI.csv"
        rows = read(ledger)
        assert len(rows) == 60 and len(city.PACKS) < 20
        prompts = (city.OUT / "PROMPTS.md").read_text(encoding="utf8").split("```text\n")[1:]
        assert len(prompts) == len(city.PACKS)
        for text, (pack, (_, ids)) in zip(prompts, city.PACKS.items()):
            assert f"python Tools/StreetExterior/city_assets.py --update {pack}\n" in text
            assert "LocalReferenceAssets/CityInbox/THEO_DOI.csv" in text
            for code in ids.split():
                assert rows[code]["nhom_prompt"] == pack and f"Files/{code}/" in text

        rows["NHA-01"].update(ten_file_chon="custom.glb", ghi_chu='Giữ "bản 1",\nxem sau', duyet="Đã duyệt")
        with ledger.open("w", encoding="utf-8-sig", newline="") as f:
            writer = csv.DictWriter(f, rows["NHA-01"].keys())
            writer.writeheader()
            writer.writerows(rows.values())
        before = ledger.read_bytes()
        files = city.OUT / "Files"
        # Header fixtures exercise receipts only.
        png = b"\x89PNG\r\n\x1a\n\0\0\0\rIHDR\0\0\0\1\0\0\0\1"
        (files / "NHA-01/NHA-01_Ref.png").write_bytes(png)
        (files / "NHA-01/NHA-01.glb").write_bytes(b"bad")
        (files / "MAT-01/MAT-01_BaseColor.png").write_bytes(png)
        city.build("P01")
        after = read(ledger)
        assert after["NHA-01"] == {**rows["NHA-01"], "tep_da_nhan": "NHA-01_Ref.png", "tinh_trang_tep": "Thiếu GLB"}
        assert after["MAT-01"] == rows["MAT-01"]
        assert next((city.OUT / "Backups").glob("*.csv")).read_bytes() == before
        city.build("P13")
        assert read(ledger)["MAT-01"]["tinh_trang_tep"] == "1/6 kênh"
        assert read(ledger)["NHA-01"] == after["NHA-01"]
        print("PASS city layout, grouped prompts and scoped file receipts")
