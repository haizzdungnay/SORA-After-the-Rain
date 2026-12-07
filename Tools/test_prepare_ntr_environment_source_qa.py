import json
import tempfile
import unittest
from pathlib import Path

from Tools.prepare_ntr_environment_source_qa import install_capture_script, prepare


class PrepareSourceQaTests(unittest.TestCase):
    def make_source(self, root: Path) -> Path:
        project = root / "UnityProject" / "ExportedProject"
        (project / "ProjectSettings").mkdir(parents=True)
        (project / "Packages").mkdir()
        (project / "Assets" / "Scripts").mkdir(parents=True)
        (project / "Assets" / "Plugins").mkdir()
        (project / "ProjectSettings" / "ProjectVersion.txt").write_text("m_EditorVersion: 2022.3.33f1c1\n", encoding="utf-8")
        (project / "Packages" / "manifest.json").write_text('{"dependencies":{}}\n', encoding="utf-8")
        (project / "Assets" / "Scripts" / "Source.cs").write_text("class Source {}\n", encoding="utf-8")
        (project / "Assets" / "Plugins" / "Source.dll").write_bytes(b"dll")
        return root

    def test_prepare_records_isolation_and_missing_editor(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            source = self.make_source(root / "source")
            output = root / "audit"
            record = prepare(root, source, output)
            self.assertEqual(record["source_editor"], "2022.3.33f1c1")
            self.assertFalse(record["source_files_copied_to_sora"])
            self.assertEqual(record["status"], "BLOCKED_MISSING_SOURCE_EDITOR")
            data = json.loads((output / "source-qa-status.json").read_text(encoding="utf-8"))
            self.assertEqual(data["source_scripts_count"], 1)
            self.assertEqual(data["source_plugins_count"], 1)
            self.assertTrue((output / "source-packages-manifest.json").is_file())
            proof = json.loads((output / "sora-staging-isolation-proof.json").read_text(encoding="utf-8"))
            self.assertTrue(proof["isolation_verified"])
            self.assertEqual(proof["sora_staging_scripts_count"], 0)
            self.assertEqual(proof["sora_staging_plugins_count"], 0)
            log_file = output / "Logs" / "source-qa-2022.3.33f1c1.log"
            self.assertTrue(log_file.is_file())
            self.assertIn("BLOCKED_MISSING_SOURCE_EDITOR", log_file.read_text(encoding="utf-8"))

    def test_rejects_sora_output(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            source = self.make_source(root / "source")
            with self.assertRaises(ValueError):
                prepare(root, source, root / "Assets" / "SORA" / "Environment")

    def test_rejects_stray_script_or_plugin_in_sora_staging(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            source = self.make_source(root / "source")
            staging = root / "Assets" / "SORA" / "Environment" / "LocalImported" / "NTRMaster"
            staging.mkdir(parents=True)
            (staging / "Leak.cs").write_text("class Leak {}\n", encoding="utf-8")
            with self.assertRaises(ValueError):
                prepare(root, source, root / "audit")

    def test_install_capture_script_rejects_sora_and_template_has_required_fields(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            with self.assertRaises(ValueError):
                install_capture_script(root, root / "Assets" / "SORA" / "Scripts")
            dest = root / "qa_editor"
            copied = install_capture_script(root, dest)
            text = copied.read_text(encoding="utf-8")
            self.assertIn("using UnityEngine.Rendering;", text)
            self.assertIn("missingReferenceCount", text)
            self.assertIn("commit", text)
            self.assertIn("CaptureAll", text)


if __name__ == "__main__":
    unittest.main()
