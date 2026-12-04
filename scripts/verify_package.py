#!/usr/bin/env python3
"""Validate a packaged Kagero launcher without requiring the player's disc."""
import argparse
import hashlib
import json
from pathlib import Path, PurePosixPath, PureWindowsPath
import re
import sys
import xml.etree.ElementTree as ET
import zipfile


REPO = Path(__file__).resolve().parents[1]
MAPS = "bin_3dmd enty kokumei main open plan staff title".split()
SOURCES = "Program InputSupport Diagnostics LegacyData WallLod PrimHeap GraphicsOptions FrameRate BootPlant IntroCapture".split()
LICENSES = "LICENSE RecompOne-LICENSE verdite-core-LICENSE NotoSans-OFL.txt".split()
DISC_EXTENSIONS = {".cue", ".chd", ".iso", ".img", ".ccd", ".mds", ".bin"}


def require(condition, message):
    if not condition:
        raise ValueError(message)


def package_names():
    return dict(re.findall(r'^([A-Z_]+)=(.*)$',
                          (REPO / "packaging/package.env").read_text(encoding="utf-8"), re.M))


def check_source():
    require(not (REPO / "generated").exists(), "generated/ exists; use a clean checkout without disc output")
    require(not (REPO / "VERSION").exists(), "VERSION exists; reachable release tags are the version source")
    require(not any(p.name != "README.md" for p in (REPO / "disc").glob("*")),
            "disc/ contains more than README.md")
    project = ET.parse(REPO / package_names()["LAUNCHER_PROJECT"])
    require(not any((v.text or "").strip() for v in project.iter("Version")),
            "launcher project declares its own Version")


def normal_path(value):
    value = value.replace("\\", "/")
    path = PurePosixPath(value)
    require(value and not path.is_absolute() and not PureWindowsPath(value).drive
            and ".." not in path.parts, f"unsafe package path: {value}")
    return path.as_posix()


def layout(root, platform):
    runtime = root / ("bin" if platform == "windows" else "usr/bin")
    content = root / "content" if platform == "windows" else runtime / "content"
    return runtime, content


def verify_manifest(content):
    manifest = content / "manifest.txt"
    require(manifest.is_file(), "missing content/manifest.txt")
    lines = [normal_path(line.strip()) for line in manifest.read_text(encoding="utf-8-sig").splitlines()
             if line.strip()]
    # MSBuild also lists LICENSE and the application icon, which packaging moves
    # outside content/. Match Payload.Read's filtering in the launcher.
    entries = [line.removeprefix("content/") for line in lines if line.startswith("content/")]
    require(entries, "manifest has no content entries")
    require(len(entries) == len({line.casefold() for line in entries}), "duplicate manifest entries")
    actual = {p.relative_to(content).as_posix() for p in content.rglob("*")
              if p.is_file() and p != manifest}
    require(set(entries) == actual,
            f"manifest mismatch: missing={sorted(set(entries) - actual)}, unlisted={sorted(actual - set(entries))}")
    return len(entries)


def verify_contents(root, content):
    for path in root.rglob("*"):
        if not path.is_file():
            continue
        name = path.name.lower()
        require(not {part.lower() for part in path.relative_to(root).parts} & {"diagnostics", "crashes"},
                f"player diagnostic report in package: {path.relative_to(root)}")
        require(path.suffix.lower() not in DISC_EXTENSIONS and name != "system.cnf",
                f"disc file in package: {path.relative_to(root)}")
        require(name not in {"settings.json", "interface.ini", "deception.dll"}
                and not name.endswith((".sav", ".sav.bak", ".fog")),
                f"player or generated game file in package: {path.relative_to(root)}")
    for path in content.rglob("*"):
        require(not {part.lower() for part in path.relative_to(content).parts}
                & {"generated", "patches", "mods"}, f"unexpected game payload: {path}")
    expected = {"Deception.json"} | {f"funcmaps/{name}.json" for name in MAPS}
    actual = {p.relative_to(content / "config").as_posix()
              for p in (content / "config").rglob("*") if p.is_file()}
    require(actual == expected, f"unexpected game configuration: {sorted(actual ^ expected)}")
    for name in SOURCES:
        require((content / "src" / f"{name}.cs").is_file(), f"missing source: {name}.cs")
    require(any((content / "src/verdite-core").rglob("*.cs")), "missing verdite-core sources")
    for name in LICENSES:
        require((root / "licenses" / name).is_file(), f"missing license: {name}")


def verify_zip(archive, root):
    staged = {p.relative_to(root).as_posix(): p for p in root.rglob("*") if p.is_file()}
    with zipfile.ZipFile(archive) as package:
        files = [entry for entry in package.infolist() if not entry.is_dir()]
        names = [normal_path(entry.filename) for entry in files]
        require(len(names) == len(set(names)), "duplicate ZIP entries")
        require(set(names) == set(staged), "ZIP file list differs from the validated package")
        for name, entry in zip(names, files):
            require(hashlib.sha256(package.read(entry)).digest()
                    == hashlib.sha256(staged[name].read_bytes()).digest(), f"ZIP content differs: {name}")
    with archive.open("rb") as source:
        return hashlib.file_digest(source, "sha256").hexdigest()


def verify(root, platform, version, commit, archive=None):
    require(re.fullmatch(r"\d+\.\d+\.\d+", version), "version must be MAJOR.MINOR.PATCH")
    require(re.fullmatch(r"[0-9a-f]{9}", commit), "commit must be nine lowercase hexadecimal characters")
    root = root.resolve()
    pkg = package_names()
    runtime, content = layout(root, platform)
    count = verify_manifest(content)
    verify_contents(root, content)
    launcher = pkg["LAUNCHER_ASSEMBLY"]
    for name in [f"{launcher}.dll", f"{launcher}.deps.json", f"{launcher}.runtimeconfig.json",
                 "RecompOne.Runtime.dll", "recompone.dll", f"{pkg['APP_ID']}.png"]:
        require((runtime / name).is_file(), f"missing runtime file: {name}")
    require(f"{version}+{commit}".encode() in (runtime / f"{launcher}.dll").read_bytes(),
            "launcher does not carry the expected version and commit")
    require((root / "version.txt").read_text(encoding="ascii").strip() == version,
            "version.txt differs from the package version")
    options = json.loads((runtime / f"{launcher}.runtimeconfig.json").read_text(encoding="utf-8"))["runtimeOptions"]
    require(any(f["name"] == "Microsoft.NETCore.App" and f["version"].startswith("10.")
                for f in options.get("includedFrameworks", [])), "package must include .NET 10")
    require(options.get("configProperties", {}).get("System.Runtime.TieredCompilation.QuickJit") is False,
            "QuickJit must remain disabled")
    if platform == "windows":
        required = [root / f"{pkg['NAME']}.exe", runtime / f"{launcher}.exe", runtime / "coreclr.dll"]
    else:
        required = [root / "AppRun", runtime / launcher, runtime / "libcoreclr.so", root / f"{pkg['APP_ID']}.png"]
        desktop = (root / f"{pkg['APP_ID']}.desktop").read_text(encoding="utf-8").splitlines()
        for line in [f"Exec={launcher} %f", f"Icon={pkg['APP_ID']}", f"X-AppImage-Version={version}"]:
            require(line in desktop, f"missing desktop metadata: {line}")
    for path in required:
        require(path.is_file(), f"missing platform file: {path.relative_to(root)}")
    report = dict(platform=platform, version=version, commit=commit, payload_files=count, result="passed")
    if archive:
        report["zip_sha256"] = verify_zip(archive, root)
    return report


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("root", nargs="?", type=Path)
    parser.add_argument("--source-only", action="store_true")
    parser.add_argument("--platform", choices=["windows", "linux"])
    parser.add_argument("--version")
    parser.add_argument("--commit")
    parser.add_argument("--zip", type=Path)
    parser.add_argument("--report", type=Path)
    args = parser.parse_args()
    try:
        if args.source_only:
            check_source()
            print("PASS: clean checkout and version source")
            return 0
        require(args.root and args.platform and args.version and args.commit,
                "root, --platform, --version and --commit are required")
        result = json.dumps(verify(args.root, args.platform, args.version, args.commit, args.zip), indent=2)
        if args.report:
            args.report.parent.mkdir(parents=True, exist_ok=True)
            args.report.write_text(result + "\n", encoding="utf-8")
        print(result)
        return 0
    except (ValueError, OSError, KeyError, zipfile.BadZipFile) as error:
        print(f"FAIL: {error}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    sys.exit(main())
