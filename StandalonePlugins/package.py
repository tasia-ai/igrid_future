#!/usr/bin/env python3
"""Build the standalone plugin solution, one ZIP per plugin, and an all-in-one bundle."""

from __future__ import annotations

import argparse
import hashlib
import json
import os
import shutil
import subprocess
import sys
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parent
SRC = ROOT / "src"
PACKAGES = ROOT / "packages"
STAGE = PACKAGES / ".stage"
BUNDLE_NAME = "TasiaAddons.Bundle.net8.zip"
TOOL_FILES = [
    "plugin_tool.py",
    "install.sh",
    "uninstall.sh",
    "verify-binaries.sh",
    "install.ps1",
    "uninstall.ps1",
    "verify-binaries.ps1",
]

PLUGINS = {
    "TasiaAddons.RegionLoader": {
        "target": "region-addon",
        "description": "Region module host that loads independently removable region features.",
        "addin": None,
        "config": "config-snippet.ini",
    },
    "TasiaAddons.RobustLoader": {
        "target": "grid-connector",
        "description": "Robust service connector host that loads independently removable grid features.",
        "addin": None,
        "config": "config-snippet.ini",
    },
    "TasiaAddons.RestartModule": {
        "target": "region-feature",
        "description": "Region restart scheduling, countdowns and viewer dialogs, loaded by RegionLoader.",
        "addin": None,
        "config": "config-snippet.ini",
    },
    "TasiaAddons.DisplayNameCaps": {
        "target": "region-feature",
        "description": "SetDisplayName / GetDisplayNames CAPS backed by the plugin-owned Robust display-name table, loaded by RegionLoader.",
        "addin": None,
        "config": "config-snippet.ini",
    },
    "TasiaAddons.DisplayNameService": {
        "target": "robust-feature",
        "description": "Plugin-owned display name table and /tasia-display-names API, loaded by RobustLoader.",
        "addin": None,
        "config": "config-snippet.ini",
        "extraFiles": ["schema.sql"],
        "database": True,
    },
    "TasiaAddons.JoinApi": {
        "target": "robust-feature",
        "description": "POST /1-join account registration feature, loaded by RobustLoader.",
        "addin": None,
        "config": "config-snippet.ini",
    },
    "TasiaAddons.ExperienceModule": {
        "target": "region-feature",
        "description": "Full Experience CAPS and IExperienceModule feature, loaded by RegionLoader.",
        "addin": None,
        "config": "config-snippet.ini",
    },
    "TasiaAddons.ExperienceService": {
        "target": "robust-feature",
        "description": "Full Experience /experience service feature, loaded by RobustLoader.",
        "addin": None,
        "config": "config-snippet.ini",
    },
    "TasiaAddons.JoinApi.RobustExtension": {
        "target": "grid-extension",
        "description": "Legacy generic Robust extension wrapper for the /1-join connector.",
        "addin": None,
        "config": "config-snippet.ini",
        "pluginJson": "plugin.json",
        "dependencies": ["TasiaAddons.JoinApi.dll"],
        "bundleExclude": True,
    },
    "TasiaAddons.ExperienceBridge": {
        "target": "region-addon",
        "description": "Legacy read-only Experience capability probe.",
        "addin": None,
        "config": "config-snippet.ini",
        "bundleExclude": True,
    },
}


def bundle_excluded() -> set[str]:
    return {
        f"{name}.zip"
        for name, details in PLUGINS.items()
        if details.get("bundleExclude")
    }


def sha256(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as handle:
        for chunk in iter(lambda: handle.read(1024 * 1024), b""):
            digest.update(chunk)
    return digest.hexdigest()


def dotnet_executable() -> str:
    configured = os.environ.get("DOTNET")
    if configured:
        return configured
    found = shutil.which("dotnet")
    if found:
        return found
    raise SystemExit("dotnet SDK 8.x not found. Set DOTNET=/path/to/dotnet or add it to PATH.")


def build_solution() -> None:
    cmd = [dotnet_executable(), "build", "Tasia.Plugins.sln", "-c", "Release", "-v", "minimal"]
    print("+ " + " ".join(cmd))
    subprocess.run(cmd, cwd=ROOT, check=True)


def stage_plugin(name: str, details: dict) -> Path:
    stage = STAGE / name
    if stage.exists():
        shutil.rmtree(stage)
    stage.mkdir(parents=True)

    dll = SRC / name / "bin" / "Release" / "net8.0" / f"{name}.dll"
    if not dll.is_file():
        raise SystemExit(f"Missing build output: {dll}")
    shutil.copy2(dll, stage / dll.name)

    owned_files = [dll.name]
    addin_name = details.get("addin")
    if addin_name:
        addin_src = SRC / name / addin_name
        if not addin_src.is_file():
            raise SystemExit(f"Missing addin manifest: {addin_src}")
        addin_dst = stage / addin_name
        addin_dst.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(addin_src, addin_dst)
        owned_files.append(addin_name)

    plugin_json_name = details.get("pluginJson")
    if plugin_json_name:
        plugin_json_src = SRC / name / plugin_json_name
        if not plugin_json_src.is_file():
            raise SystemExit(f"Missing plugin manifest: {plugin_json_src}")
        shutil.copy2(plugin_json_src, stage / plugin_json_name)
        owned_files.append(plugin_json_name)

    dependencies = details.get("dependencies", [])
    for dependency in dependencies:
        dependency_project = dependency[:-4] if dependency.endswith(".dll") else dependency
        dependency_dll = SRC / dependency_project / "bin" / "Release" / "net8.0" / dependency
        if not dependency_dll.is_file():
            raise SystemExit(f"Missing dependency build output: {dependency_dll}")
        dependency_dst = stage / "deps" / dependency
        dependency_dst.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(dependency_dll, dependency_dst)
        owned_files.append(f"deps/{dependency}")

    config_name = details.get("config")
    config_src = SRC / name / config_name if config_name else None
    if config_src and config_src.is_file():
        shutil.copy2(config_src, stage / config_name)
        owned_files.append(config_name)

    for extra_name in details.get("extraFiles", []):
        extra_src = SRC / name / extra_name
        if not extra_src.is_file():
            raise SystemExit(f"Missing packaged file: {extra_src}")
        extra_dst = stage / extra_name
        extra_dst.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(extra_src, extra_dst)
        owned_files.append(extra_name)

    readme_src = SRC / name / "README.md"
    if readme_src.is_file():
        shutil.copy2(readme_src, stage / "README.md")
        owned_files.append("README.md")

    manifest = {
        "schema": 1,
        "name": name,
        "version": "1.0.0",
        "description": details["description"],
        "targetFramework": "net8.0",
        "host": "OpenSimulator net8.0",
        "target": details["target"],
        "assembly": dll.name,
        "addinManifest": addin_name,
        "pluginManifest": plugin_json_name,
        "dependencies": dependencies,
        "configSnippet": config_name if config_src and config_src.is_file() else None,
        "ownedFiles": owned_files,
        "note": (
            "No upstream DLL is included. Creates only its own plugin-owned table; no upstream table is modified."
            if details.get("database")
            else "No upstream DLL is included. No database is created or migrated."
        ),
    }

    # Flat host locations must not receive operator documentation or snippets.
    if details["target"] == "grid-connector":
        manifest["ownedFiles"] = [dll.name]
    elif details["target"] == "grid-extension":
        manifest["ownedFiles"] = [dll.name]
        if plugin_json_name:
            manifest["ownedFiles"].append(plugin_json_name)
        manifest["ownedFiles"].extend(f"deps/{dependency}" for dependency in dependencies)

    (stage / "manifest.json").write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")
    return stage


def make_zip(name: str, stage: Path) -> Path:
    PACKAGES.mkdir(parents=True, exist_ok=True)
    zip_path = PACKAGES / f"{name}.zip"
    if zip_path.exists():
        zip_path.unlink()

    files = sorted(p for p in stage.rglob("*") if p.is_file())
    with zipfile.ZipFile(zip_path, "w", zipfile.ZIP_DEFLATED) as archive:
        for path in files:
            archive.write(path, path.relative_to(stage).as_posix())

    checksum = zip_path.with_suffix(".zip.sha256")
    checksum.write_text(f"{sha256(zip_path)}  {zip_path.name}\n", encoding="utf-8")
    return zip_path


def make_bundle() -> Path:
    """Create one self-contained ZIP with all packages, tools and instructions."""
    bundle_stage = STAGE / "bundle"
    if bundle_stage.exists():
        shutil.rmtree(bundle_stage)
    bundle_stage.mkdir(parents=True)

    readme = ROOT / "BUNDLE_README.md"
    if not readme.is_file():
        raise SystemExit(f"Missing bundle instructions: {readme}")
    shutil.copy2(readme, bundle_stage / "README.md")

    package_dir = bundle_stage / "packages"
    package_dir.mkdir()
    excluded = bundle_excluded()
    for package in sorted(PACKAGES.glob("*.zip")):
        if package.name == BUNDLE_NAME or package.name in excluded:
            continue
        shutil.copy2(package, package_dir / package.name)
        checksum = Path(str(package) + ".sha256")
        if checksum.is_file():
            shutil.copy2(checksum, package_dir / checksum.name)

    tools_dir = bundle_stage / "tools"
    tools_dir.mkdir()
    for tool_name in TOOL_FILES:
        tool = ROOT / tool_name
        if not tool.is_file():
            raise SystemExit(f"Missing bundle tool: {tool}")
        shutil.copy2(tool, tools_dir / tool_name)

    checksum_lines = []
    for path in sorted(bundle_stage.rglob("*")):
        if path.is_file() and path.name != "SHA256SUMS.txt":
            relative = path.relative_to(bundle_stage).as_posix()
            checksum_lines.append(f"{sha256(path)}  {relative}")
    (bundle_stage / "SHA256SUMS.txt").write_text(
        "\n".join(checksum_lines) + "\n", encoding="utf-8"
    )

    bundle_path = PACKAGES / BUNDLE_NAME
    if bundle_path.exists():
        bundle_path.unlink()
    with zipfile.ZipFile(bundle_path, "w", zipfile.ZIP_DEFLATED) as archive:
        for path in sorted(bundle_stage.rglob("*")):
            if path.is_file():
                archive.write(path, path.relative_to(bundle_stage).as_posix())

    checksum = Path(str(bundle_path) + ".sha256")
    checksum.write_text(f"{sha256(bundle_path)}  {bundle_path.name}\n", encoding="utf-8")
    return bundle_path


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--skip-build", action="store_true", help="package existing build outputs")
    args = parser.parse_args()

    if not args.skip_build:
        build_solution()

    PACKAGES.mkdir(parents=True, exist_ok=True)
    for name, details in PLUGINS.items():
        stage = stage_plugin(name, details)
        zip_path = make_zip(name, stage)
        print(f"PACKAGE {zip_path.name} ({zip_path.stat().st_size} bytes)")

    bundle_path = make_bundle()
    print(f"BUNDLE  {bundle_path.name} ({bundle_path.stat().st_size} bytes)")

    return 0


if __name__ == "__main__":
    sys.exit(main())
