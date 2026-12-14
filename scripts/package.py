#!/usr/bin/env python3
"""Build the Jellyfin repository manifest and a DLL-only install archive."""
import argparse
import datetime
import hashlib
import json
from pathlib import Path
import re
import zipfile

PLUGIN_ID = "fd10e9b9-7490-4b13-bb4b-cd7612cb9457"


def package(dll, output, version, repository, jellyfin12_dll=None):
    if not re.fullmatch(r"[0-9]+(?:\.[0-9]+){3}", version) or any(int(v) > 65535 for v in version.split(".")):
        raise ValueError("Version must have four components between 0 and 65535")
    if not re.fullmatch(r"[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+", repository):
        raise ValueError("Repository must be owner/name")
    dll, output = Path(dll), Path(output)
    if dll.name != "Jellyfin.Plugin.TrailerOnly.dll" or not dll.is_file():
        raise ValueError("Build Jellyfin.Plugin.TrailerOnly.dll first")
    output.mkdir(parents=True, exist_ok=True)
    archive = output / f"TrailerOnly_{version}.zip"
    with zipfile.ZipFile(archive, "w", zipfile.ZIP_DEFLATED) as bundle:
        bundle.write(dll, dll.name)
    # Jellyfin's repository format requires MD5 for archive verification.
    checksum = hashlib.md5(archive.read_bytes()).hexdigest()
    entry = {
        "guid": PLUGIN_ID, "name": "TrailerOnly",
        "description": "Creates movie entries for folders containing only local trailers.",
        "overview": "Local trailers become movie entries with metadata and artwork from your enabled Jellyfin providers. No dummy video files or additional services.",
        "owner": repository.split("/")[0], "category": "General",
        "versions": [{
            "version": version, "changelog": "See the GitHub release notes.",
            "targetAbi": "10.11.0.0",
            "sourceUrl": f"https://github.com/{repository}/releases/download/v{version}/{archive.name}",
            "checksum": checksum,
            "timestamp": datetime.datetime.now(datetime.timezone.utc).isoformat(),
        }],
    }
    if jellyfin12_dll is not None:
        modern_dll = Path(jellyfin12_dll)
        if modern_dll.name != "Jellyfin.Plugin.TrailerOnly.dll" or not modern_dll.is_file():
            raise ValueError("Build the Jellyfin 12.4 assembly first")
        modern_archive = output / f"TrailerOnly_{version}_Jellyfin12.zip"
        with zipfile.ZipFile(modern_archive, "w", zipfile.ZIP_DEFLATED) as bundle:
            bundle.write(modern_dll, modern_dll.name)
        modern = dict(entry["versions"][0])
        modern.update(targetAbi="12.4.0.0",
                      sourceUrl=f"https://github.com/{repository}/releases/download/v{version}/{modern_archive.name}",
                      checksum=hashlib.md5(modern_archive.read_bytes()).hexdigest())
        # Equal-version candidates keep this order in Jellyfin's compatible-version selection.
        # A 12.4 server gets its native API build; 10.11 filters that candidate out.
        entry["versions"].insert(0, modern)
    manifest = output / "manifest.json"
    manifest.write_text(json.dumps([entry], indent=2) + "\n", encoding="utf-8")
    return archive, manifest


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--dll", default="bin/Release/net9.0/Jellyfin.Plugin.TrailerOnly.dll")
    parser.add_argument("--output", default="artifacts")
    parser.add_argument("--version", required=True)
    parser.add_argument("--repository", default="masterhardisk/TrailerOnly")
    parser.add_argument("--jellyfin12-dll", help="Optional native Jellyfin 12.4 DLL to include in the repository")
    args = parser.parse_args()
    for path in package(args.dll, args.output, args.version, args.repository, args.jellyfin12_dll):
        print(path)
