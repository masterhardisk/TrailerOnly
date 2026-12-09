import hashlib
import importlib.util
import json
from pathlib import Path
import tempfile
import unittest
import zipfile

spec = importlib.util.spec_from_file_location("package", Path(__file__).parents[1] / "scripts/package.py")
packager = importlib.util.module_from_spec(spec)
spec.loader.exec_module(packager)


class PackageTests(unittest.TestCase):
    def test_manifest_matches_archive_and_release(self):
        with tempfile.TemporaryDirectory() as folder:
            dll = Path(folder) / "Jellyfin.Plugin.TrailerOnly.dll"
            dll.write_bytes(b"test assembly")
            archive, manifest = packager.package(dll, Path(folder) / "out", "0.1.0.12", "owner/TrailerOnly")
            with zipfile.ZipFile(archive) as bundle:
                self.assertEqual(bundle.namelist(), [dll.name])
                self.assertEqual(bundle.read(dll.name), dll.read_bytes())
            entry = json.loads(manifest.read_text())[0]
            self.assertEqual(entry["guid"], packager.PLUGIN_ID)
            version = entry["versions"][0]
            self.assertEqual(version["version"], "0.1.0.12")
            self.assertEqual(version["targetAbi"], "10.11.0.0")
            self.assertEqual(version["checksum"], hashlib.md5(archive.read_bytes()).hexdigest())
            self.assertEqual(version["sourceUrl"], "https://github.com/owner/TrailerOnly/releases/download/v0.1.0.12/TrailerOnly_0.1.0.12.zip")

    def test_invalid_versions_are_rejected(self):
        for version in ["1.0", "1.0.0.-1", "1.0.0.65536", "latest"]:
            with self.subTest(version=version), self.assertRaises(ValueError):
                packager.package("missing.dll", ".", version, "owner/repo")

    def test_missing_assembly_is_rejected(self):
        with self.assertRaises(ValueError):
            packager.package("missing.dll", ".", "0.1.0.1", "owner/repo")
