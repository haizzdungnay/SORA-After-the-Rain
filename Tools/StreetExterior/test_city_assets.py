"""Run python Tools/StreetExterior/test_city_assets.py from the project root."""
import csv
import tempfile
from pathlib import Path

import city_assets as city


def read(path):
    with path.open(encoding="utf-8-sig", newline="") as f:
        return {r["id"]: r for r in csv.DictReader(f)}


if __name__ == "__main__":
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
        print("PASS grouped prompts and scoped file receipts")
