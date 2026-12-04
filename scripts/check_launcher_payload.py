#!/usr/bin/env python3
"""Check stale-source exclusion before graphics startup; this is not a game test."""
import argparse
import os
from pathlib import Path
import subprocess
import tempfile

from verify_package import layout, package_names


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("root", type=Path)
    parser.add_argument("--platform", required=True, choices=["windows", "linux"])
    parser.add_argument("--scratch", required=True, type=Path)
    parser.add_argument("--log", required=True, type=Path)
    args = parser.parse_args()
    runtime, content = layout(args.root.resolve(), args.platform)
    pkg = package_names()
    stale = content / "src/KageroStaleCi.cs"
    args.scratch.mkdir(parents=True, exist_ok=True)
    args.log.parent.mkdir(parents=True, exist_ok=True)
    executable = runtime / (pkg["LAUNCHER_ASSEMBLY"] + (".exe" if args.platform == "windows" else ""))
    # Never overwrite an existing payload file. Remove only the file we create.
    with stale.open("x", encoding="utf-8") as source:
        source.write("#error stale source must never be compiled\n")
    try:
        with tempfile.TemporaryDirectory(prefix="kagero-", dir=args.scratch.resolve()) as scratch:
            env = os.environ.copy()
            prefix = pkg["NAME"].upper()
            env.update({f"{prefix}_DATA": scratch, f"{prefix}_UPDATE_CHECK": "0",
                        "SDL_VIDEODRIVER": "dummy", "ALSOFT_DRIVERS": "null"})
            options = {}
            if os.name == "nt":
                startup = subprocess.STARTUPINFO()
                startup.dwFlags |= subprocess.STARTF_USESHOWWINDOW
                startup.wShowWindow = 0
                options.update(startupinfo=startup, creationflags=subprocess.CREATE_NO_WINDOW)
            with subprocess.Popen([str(executable)], cwd=scratch, env=env,
                                  stdout=subprocess.PIPE, stderr=subprocess.STDOUT, **options) as process:
                try:
                    output, _ = process.communicate(timeout=15)
                except subprocess.TimeoutExpired:
                    process.kill()
                    output, _ = process.communicate()
            log = output.decode("utf-8", errors="replace")
            args.log.write_text(log, encoding="utf-8")
            expected = f"[{pkg['NAME']}]   src/KageroStaleCi.cs"
            if expected not in log.splitlines():
                raise SystemExit(f"FAIL: launcher did not report the unlisted source; see {args.log}")
            print("PASS: packaged launcher excludes the unlisted source before graphics startup")
    finally:
        stale.unlink()


if __name__ == "__main__":
    main()
