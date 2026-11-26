#!/usr/bin/env python3
"""Install, uninstall and verify standalone Tasia plugin packages.

Works on Linux, macOS and Windows wherever Python 3 is available.
It never modifies or replaces upstream DLLs. It only copies plugin-owned
files and optionally adds/removes a clearly marked INI block.
"""

from __future__ import annotations

import argparse
import hashlib
import json
import re
import shutil
import sys
import zipfile
from pathlib import Path

BINARY_SUFFIXES = {".dll", ".exe"}


def sha256(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as handle:
        for chunk in iter(lambda: handle.read(1024 * 1024), b""):
            digest.update(chunk)
    return digest.hexdigest()


def read_manifest(package: Path) -> tuple[dict, Path]:
    if package.is_dir():
        manifest_path = package / "manifest.json"
        if not manifest_path.is_file():
            raise SystemExit(f"No manifest.json in {package}")
        return json.loads(manifest_path.read_text(encoding="utf-8")), package

    if package.is_file() and zipfile.is_zipfile(package):
        with zipfile.ZipFile(package) as archive:
            names = archive.namelist()
            if "manifest.json" not in names:
                raise SystemExit(f"No manifest.json in {package}")
            manifest = json.loads(archive.read("manifest.json").decode("utf-8"))
        return manifest, package

    raise SystemExit(f"Package must be a directory or ZIP: {package}")


def iter_package_files(package: Path):
    if package.is_dir():
        for path in sorted(p for p in package.rglob("*") if p.is_file()):
            yield path.relative_to(package).as_posix(), path.read_bytes()
    else:
        with zipfile.ZipFile(package) as archive:
            for name in sorted(archive.namelist()):
                info = archive.getinfo(name)
                if not info.is_dir():
                    yield name, archive.read(name)


def plugin_destination(server_bin: Path, manifest: dict) -> Path:
    target = manifest["target"]
    if target == "region-addon":
        return server_bin / "addins" / manifest["name"]
    if target == "region-feature":
        return server_bin / "addins" / "TasiaAddons.RegionLoader" / "features" / manifest["name"]
    if target == "grid-extension":
        return server_bin / "extensions" / manifest["name"]
    if target == "robust-feature":
        return server_bin / "tasia" / "robust" / "features" / manifest["name"]
    return server_bin


def marker(manifest: dict) -> str:
    return f"# BEGIN TASIA PLUGIN {manifest['name']}"


def patch_config(config: Path, manifest: dict, package: Path, install: bool) -> bool:
    snippet_name = manifest.get("configSnippet")
    if not config:
        return False
    if not snippet_name:
        return False

    snippet = None
    for name, data in iter_package_files(package):
        if Path(name).name == snippet_name:
            snippet = data.decode("utf-8")
            break
    if snippet is None:
        raise SystemExit(f"Config snippet {snippet_name} not found in package")

    text = config.read_text(encoding="utf-8") if config.is_file() else ""
    begin = marker(manifest)
    end = f"# END TASIA PLUGIN {manifest['name']}"
    pattern = re.compile(re.escape(begin) + r".*?" + re.escape(end) + r"\n?", re.DOTALL)

    if install:
        if begin in text:
            return False
        block = f"{begin}\n{snippet.rstrip()}\n{end}\n"
        if text and not text.endswith("\n"):
            text += "\n"
        config.write_text(text + "\n" + block, encoding="utf-8")
        return True

    new_text, count = pattern.subn("", text)
    if count == 0:
        return False
    config.write_text(new_text, encoding="utf-8")
    return True


def install(args: argparse.Namespace) -> None:
    manifest, package = read_manifest(Path(args.package))
    server_bin = Path(args.server_bin).resolve()
    if not server_bin.is_dir():
        raise SystemExit(f"Server bin directory does not exist: {server_bin}")

    destination = plugin_destination(server_bin, manifest)
    owned = manifest["ownedFiles"]
    existing = [destination / name for name in owned if (destination / name).exists()]
    if existing and not args.force:
        raise SystemExit(
            "Refusing to overwrite existing files:\n  "
            + "\n  ".join(str(path) for path in existing)
            + "\nUninstall first or pass --force."
        )

    destination.mkdir(parents=True, exist_ok=True)
    for name, data in iter_package_files(package):
        if name not in owned:
            continue
        target = destination / name
        target.parent.mkdir(parents=True, exist_ok=True)
        target.write_bytes(data)
        print(f"INSTALLED {target}")

    if patch_config(Path(args.config) if args.config else None, manifest, package, True):
        print(f"CONFIG    added managed block to {args.config}")
    else:
        print("CONFIG    no change (use the README to add settings manually)")


def uninstall(args: argparse.Namespace) -> None:
    manifest, package = read_manifest(Path(args.package))
    server_bin = Path(args.server_bin).resolve()
    destination = plugin_destination(server_bin, manifest)

    for name in manifest["ownedFiles"]:
        target = destination / name
        if target.is_file():
            target.unlink()
            print(f"REMOVED   {target}")

    if patch_config(Path(args.config) if args.config else None, manifest, package, False):
        print(f"CONFIG    removed managed block from {args.config}")

    if manifest["target"] in (
        "region-addon",
        "region-feature",
        "grid-extension",
        "robust-feature",
    ) and destination.is_dir():
        try:
            destination.rmdir()
            print(f"REMOVED   {destination}")
        except OSError:
            print(f"KEPT      {destination} (not empty; operator files remain)")


def hash_binaries(args: argparse.Namespace) -> None:
    server_bin = Path(args.server_bin).resolve()
    if not server_bin.is_dir():
        raise SystemExit(f"Server bin directory does not exist: {server_bin}")

    result = {}
    for path in sorted(server_bin.rglob("*")):
        if path.is_file() and path.suffix.lower() in BINARY_SUFFIXES:
            result[path.relative_to(server_bin).as_posix()] = sha256(path)

    output = Path(args.output)
    output.write_text(json.dumps(result, indent=2, sort_keys=True) + "\n", encoding="utf-8")
    print(f"BASELINE  {len(result)} binaries -> {output}")


def verify_binaries(args: argparse.Namespace) -> None:
    server_bin = Path(args.server_bin).resolve()
    baseline = json.loads(Path(args.baseline).read_text(encoding="utf-8"))

    missing = []
    changed = []
    for relative, expected in baseline.items():
        path = server_bin / relative
        if not path.is_file():
            missing.append(relative)
        elif sha256(path) != expected:
            changed.append(relative)

    if missing or changed:
        for name in missing:
            print(f"MISSING   {name}")
        for name in changed:
            print(f"CHANGED   {name}")
        raise SystemExit(f"FAILED: {len(missing)} missing, {len(changed)} changed original binaries")

    print(f"VERIFIED  {len(baseline)} original binaries unchanged")


def build_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(description=__doc__)
    subparsers = parser.add_subparsers(dest="command", required=True)

    install_parser = subparsers.add_parser("install")
    install_parser.add_argument("--package", required=True)
    install_parser.add_argument("--server-bin", required=True)
    install_parser.add_argument("--config", help="optional INI file to patch with a managed block")
    install_parser.add_argument("--force", action="store_true")
    install_parser.set_defaults(func=install)

    uninstall_parser = subparsers.add_parser("uninstall")
    uninstall_parser.add_argument("--package", required=True)
    uninstall_parser.add_argument("--server-bin", required=True)
    uninstall_parser.add_argument("--config", help="optional INI file with a managed block")
    uninstall_parser.set_defaults(func=uninstall)

    hash_parser = subparsers.add_parser("hash")
    hash_parser.add_argument("--server-bin", required=True)
    hash_parser.add_argument("--output", required=True)
    hash_parser.set_defaults(func=hash_binaries)

    verify_parser = subparsers.add_parser("verify")
    verify_parser.add_argument("--server-bin", required=True)
    verify_parser.add_argument("--baseline", required=True)
    verify_parser.set_defaults(func=verify_binaries)

    return parser


def main() -> int:
    args = build_parser().parse_args()
    args.func(args)
    return 0


if __name__ == "__main__":
    sys.exit(main())
