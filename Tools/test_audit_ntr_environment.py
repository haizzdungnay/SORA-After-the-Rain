import csv
import tempfile
import unittest
from pathlib import Path

from Tools.audit_ntr_environment import (
    append_register_row,
    classify_environment,
    texture_role,
)


class AuditNtrEnvironmentTests(unittest.TestCase):
    def test_classifier_order_and_secondary_tags(self):
        self.assertEqual(classify_environment("Scenes/level2.unity", "Scenes")[0], "lighting_render")
        self.assertEqual(classify_environment("Texture2D/Road_A.png", "Texture2D")[0], "street_surface")
        self.assertEqual(classify_environment("Mesh/Lamp_01_LOD0.asset", "Mesh")[0], "street_furniture")
        self.assertEqual(classify_environment("Mesh/Plant_01.asset", "Mesh")[0], "vegetation")

    def test_texture_roles(self):
        self.assertEqual(texture_role("Texture2D/Road_A.png"), "albedo")
        self.assertEqual(texture_role("Texture2D/Road_AO.png"), "ao")
        self.assertEqual(texture_role("Texture2D/Road_MS.png"), "mask_or_metallic_smoothness")
        self.assertEqual(texture_role("Texture2D/Road_N.png"), "normal")
        self.assertEqual(texture_role("Texture2D/Lamp_E.png"), "emission")

    def test_register_append_preserves_existing_bytes_and_rejects_collision(self):
        with tempfile.TemporaryDirectory() as temp:
            path = Path(temp) / "ASSET_REGISTER.csv"
            original = b"asset_id,path,creator_or_source,license,commercial_use,proof_url_or_reference,review_status\r\nOLD,x,y,z,c,p,r\r\n"
            path.write_bytes(original)
            row = {
                "asset_id": "NEW",
                "path": "p",
                "creator_or_source": "s",
                "license": "l",
                "commercial_use": "c",
                "proof_url_or_reference": "u",
                "review_status": "r",
            }
            self.assertTrue(append_register_row(path, row))
            self.assertTrue(path.read_bytes().startswith(original))
            self.assertFalse(append_register_row(path, row))
            changed = dict(row)
            changed["review_status"] = "changed"
            with self.assertRaises(ValueError):
                append_register_row(path, changed)
            with path.open(newline="", encoding="utf-8") as handle:
                self.assertEqual(len(list(csv.DictReader(handle))), 2)


if __name__ == "__main__":
    unittest.main()
