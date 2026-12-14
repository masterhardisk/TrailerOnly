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

    def test_native_12_build_is_preferred_and_legacy_build_remains_available(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            legacy, modern = root / "net9/Jellyfin.Plugin.TrailerOnly.dll", root / "net10/Jellyfin.Plugin.TrailerOnly.dll"
            for path, content in [(legacy, b"legacy API"), (modern, b"native 12 API")]:
                path.parent.mkdir()
                path.write_bytes(content)
            _, manifest = packager.package(legacy, root / "out", "0.1.0.5", "owner/TrailerOnly", modern)
            versions = json.loads(manifest.read_text())[0]["versions"]
            self.assertEqual([v["targetAbi"] for v in versions], ["12.4.0.0", "10.11.0.0"])
            for current, expected in [("12.4.0.0", b"native 12 API"), ("10.11.0.0", b"legacy API")]:
                candidate = next(v for v in versions if tuple(map(int, v["targetAbi"].split('.'))) <= tuple(map(int, current.split('.'))))
                archive = root / "out" / candidate["sourceUrl"].rsplit('/', 1)[1]
                self.assertEqual(hashlib.md5(archive.read_bytes()).hexdigest(), candidate["checksum"])
                with zipfile.ZipFile(archive) as bundle:
                    self.assertEqual(bundle.read(legacy.name), expected)

    def test_invalid_versions_are_rejected(self):
        for version in ["1.0", "1.0.0.-1", "1.0.0.65536", "latest"]:
            with self.subTest(version=version), self.assertRaises(ValueError):
                packager.package("missing.dll", ".", version, "owner/repo")

    def test_missing_assembly_is_rejected(self):
        with self.assertRaises(ValueError):
            packager.package("missing.dll", ".", "0.1.0.1", "owner/repo")
