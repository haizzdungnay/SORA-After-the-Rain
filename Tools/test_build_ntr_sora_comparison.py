import json
import tempfile
import unittest
from pathlib import Path

from Tools.build_ntr_sora_comparison import build_comparison


class BuildNtrSoraComparisonTests(unittest.TestCase):
    def test_build_comparison_from_repo_audit_to_temp_output(self):
        repo_root = Path(__file__).resolve().parent.parent
        audit_dir = repo_root / "Artifacts" / "NTREnvironmentAudit"
        if not (audit_dir / "NTR_ENVIRONMENT_MANIFEST.csv").is_file():
            self.skipTest("Local NTR audit catalogs not generated in this environment")

        with tempfile.TemporaryDirectory() as temp:
            temp_dir = Path(temp)
            report_out = temp_dir / "2026-12-07-NTR-ENVIRONMENT-AUDIT.md"
            public_chart_out = temp_dir / "assets" / "2026-12-07-ntr-sora-comparison-matrix.png"
            json_out = temp_dir / "ntr-sora-comparison.json"
            board_out = temp_dir / "ntr-sora-evidence-board.png"

            result = build_comparison(
                repo_root=repo_root,
                audit_dir=audit_dir,
                report_out=report_out,
                public_chart_out=public_chart_out,
                json_out=json_out,
                board_out=board_out,
            )

            self.assertEqual(result["sora_baseline"]["collider_proxy_count"], 122)
            self.assertEqual(result["sora_baseline"]["v02_shop_count"], 16)
            self.assertTrue(result["sora_baseline"]["v04_v05_stacking_prohibited"])
            for owner in ("SoraCityRuntimeWorld", "SoraCityStreetProps", "SoraMartVisuals", "SoraWeather"):
                self.assertIn(owner, result["sora_baseline"]["owners"])

            groups = {item["ntr_primary_group"]: item for item in result["groups"]}
            expected_groups = {
                "lighting_render",
                "street_surface",
                "architecture_shell",
                "street_furniture",
                "vegetation",
                "retail_cafe_props",
                "vehicles",
                "other_visual",
            }
            self.assertEqual(set(groups.keys()), expected_groups)
            for item in groups.values():
                self.assertIn(item["sora_coverage"], {"covered", "partial", "gap", "reference_only"})

            candidates = result["vertical_slice_candidates"]
            self.assertGreaterEqual(len(candidates), 10)
            self.assertLessEqual(len(candidates), 15)
            for cand in candidates:
                self.assertIn(cand["primary_group"], {"street_furniture", "retail_cafe_props", "vegetation"})
                for key in ("asset_id", "primary_group", "source_relative_path", "guid", "scene_usage", "has_pbr_set", "target_owner"):
                    self.assertIn(key, cand)
                    self.assertNotEqual(cand[key], "")

            ver = result["verification_status"]
            self.assertEqual(ver["source_unity_capture"], "BLOCKED_MISSING_SOURCE_EDITOR")
            for pending_key in ("sora_unity_import", "editmode_tests", "playmode_regression", "windows_build"):
                self.assertEqual(ver[pending_key], "NOT RUN")

            self.assertTrue(report_out.is_file())
            self.assertTrue(public_chart_out.is_file())
            self.assertTrue(json_out.is_file())
            self.assertTrue(board_out.is_file())
            self.assertGreater(public_chart_out.stat().st_size, 10_000)
            self.assertGreater(board_out.stat().st_size, 10_000)

            md = report_out.read_text(encoding="utf-8")
            self.assertIn("V04", md)
            self.assertIn("NEVER", md.upper())
            self.assertIn("NOT RUN", md)
            self.assertNotIn("stack V04 with V05", md)
            data = json.loads(json_out.read_text(encoding="utf-8"))
            self.assertEqual(data["sora_baseline"]["collider_proxy_count"], 122)


if __name__ == "__main__":
    unittest.main()
