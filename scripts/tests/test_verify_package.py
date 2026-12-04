"""Exercise release-blocking regressions with small synthetic package fixtures."""
import json
from pathlib import Path
import sys
import tempfile
import unittest
from unittest.mock import patch
import zipfile

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import verify_package as package


class PackageTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory(prefix="kagero-package-test-")
        self.addCleanup(self.temp.cleanup)
        self.base = Path(self.temp.name)
        self.names = package.package_names()

    def write(self, path, text="fixture"):
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(text, encoding="utf-8")

    def manifest(self, content, separator="/"):
        paths = sorted("content/" + p.relative_to(content).as_posix()
                       for p in content.rglob("*") if p.is_file() and p.name != "manifest.txt")
        paths.extend(["LICENSE", f"{self.names['APP_ID']}.png"])
        self.write(content / "manifest.txt", "\n".join(paths).replace("/", separator))

    def fixture(self, platform="windows"):
        root = self.base / platform
        runtime, content = package.layout(root, platform)
        launcher = self.names["LAUNCHER_ASSEMBLY"]
        self.write(content / "config/Deception.json", "{}")
        for name in package.MAPS:
            self.write(content / "config/funcmaps" / f"{name}.json", "{}")
        for name in package.SOURCES:
            self.write(content / "src" / f"{name}.cs")
        self.write(content / "src/verdite-core/Core.cs")
        self.manifest(content)
        for name in package.LICENSES:
            self.write(root / "licenses" / name)
        for name in [f"{launcher}.deps.json", "RecompOne.Runtime.dll", "recompone.dll",
                     f"{self.names['APP_ID']}.png"]:
            self.write(runtime / name)
        # Only a metadata fixture. Real binaries are built and checked by CI.
        self.write(runtime / f"{launcher}.dll", "0.1.1+123456789")
        self.write(root / "version.txt", "0.1.1\n")
        options = {"includedFrameworks": [{"name": "Microsoft.NETCore.App", "version": "10.0.1"}],
                   "configProperties": {"System.Runtime.TieredCompilation.QuickJit": False}}
        self.write(runtime / f"{launcher}.runtimeconfig.json", json.dumps({"runtimeOptions": options}))
        if platform == "windows":
            for path in [root / f"{self.names['NAME']}.exe", runtime / f"{launcher}.exe", runtime / "coreclr.dll"]:
                self.write(path)
        else:
            for path in [root / "AppRun", runtime / launcher, runtime / "libcoreclr.so", root / f"{self.names['APP_ID']}.png"]:
                self.write(path)
            self.write(root / f"{self.names['APP_ID']}.desktop",
                       f"Exec={launcher} %f\nIcon={self.names['APP_ID']}\nX-AppImage-Version=0.1.1\n")
        return root, runtime, content

    def verify(self, root, platform="windows", **kwargs):
        return package.verify(root, platform, "0.1.1", "123456789", **kwargs)

    def test_both_layouts_and_windows_manifest_separators(self):
        for platform in ["windows", "linux"]:
            with self.subTest(platform=platform):
                root, _, content = self.fixture(platform)
                self.manifest(content, "\\" if platform == "windows" else "/")
                self.assertEqual(self.verify(root, platform)["result"], "passed")

    def test_unlisted_source_and_missing_source_fail(self):
        root, _, content = self.fixture()
        stale = content / "src/Stale.cs"
        self.write(stale, "#error left by an older release")
        with self.assertRaisesRegex(ValueError, "manifest mismatch"):
            self.verify(root)
        stale.unlink()
        (content / "src/InputSupport.cs").unlink()
        with self.assertRaisesRegex(ValueError, "manifest mismatch"):
            self.verify(root)

    def test_unsafe_and_duplicate_manifest_paths_fail(self):
        root, _, content = self.fixture()
        for entry in ["../secret", "/absolute", "C:\\absolute", "content/../secret", "content/src/Program.cs"]:
            with self.subTest(entry=entry):
                self.manifest(content)
                with (content / "manifest.txt").open("a", encoding="utf-8") as manifest:
                    manifest.write("\n" + entry)
                with self.assertRaisesRegex(ValueError, "unsafe|duplicate"):
                    self.verify(root)

    def test_disc_save_and_generated_game_files_fail(self):
        root, _, _ = self.fixture()
        for name in ["Game.BIN", "game.cue", "game.iso", "game.chd", "SYSTEM.CNF",
                     "carda.sav", "cardb.sav.bak", "level.fog", "settings.json", "interface.ini", "Deception.dll",
                     "diagnostics/session-latest.json", "crashes/failure.log"]:
            with self.subTest(name=name):
                path = root / "accidental" / name
                self.write(path)
                with self.assertRaisesRegex(ValueError, "disc file|player or generated|player diagnostic"):
                    self.verify(root)
                path.unlink()

    def test_registered_inherited_payload_still_fails(self):
        root, _, content = self.fixture()
        for name in ["config/kf2.json", "src/generated/main.cs", "src/patches/Old.cs", "mods/Old.cs"]:
            with self.subTest(name=name):
                path = content / name
                self.write(path)
                self.manifest(content)
                with self.assertRaisesRegex(ValueError, "unexpected game"):
                    self.verify(root)
                path.unlink()
                # The forbidden empty directory also should not be shipped.
                if name != "config/kf2.json":
                    path.parent.rmdir()

    def test_missing_runtime_or_license_fails(self):
        root, runtime, _ = self.fixture()
        for path in [runtime / "coreclr.dll", runtime / "recompone.dll", root / "licenses/NotoSans-OFL.txt"]:
            with self.subTest(path=path.name):
                original = path.read_bytes()
                path.unlink()
                with self.assertRaisesRegex(ValueError, "missing"):
                    self.verify(root)
                path.write_bytes(original)

    def test_wrong_commit_and_quickjit_fail(self):
        root, runtime, _ = self.fixture()
        with self.assertRaisesRegex(ValueError, "expected version and commit"):
            package.verify(root, "windows", "0.1.1", "abcdef123")
        config = runtime / f"{self.names['LAUNCHER_ASSEMBLY']}.runtimeconfig.json"
        options = json.loads(config.read_text(encoding="utf-8"))
        options["runtimeOptions"]["configProperties"]["System.Runtime.TieredCompilation.QuickJit"] = True
        self.write(config, json.dumps(options))
        with self.assertRaisesRegex(ValueError, "QuickJit"):
            self.verify(root)

    def test_zip_must_match_validated_bytes(self):
        root, runtime, _ = self.fixture()
        archive = self.base / "package.zip"
        with zipfile.ZipFile(archive, "w") as output:
            for path in root.rglob("*"):
                if path.is_file():
                    output.write(path, path.relative_to(root))
        self.assertEqual(len(self.verify(root, archive=archive)["zip_sha256"]), 64)
        self.write(runtime / "coreclr.dll", "different bytes under the same filename")
        with self.assertRaisesRegex(ValueError, "ZIP content differs"):
            self.verify(root, archive=archive)

    def test_clean_checkout_rejects_local_inputs_and_version_file(self):
        source = self.base / "source"
        self.write(source / "packaging/package.env", "LAUNCHER_PROJECT=Launcher.csproj\n")
        self.write(source / "Launcher.csproj", "<Project />")
        self.write(source / "disc/README.md")
        with patch.object(package, "REPO", source):
            package.check_source()
            for name in ["generated", "disc/game.cue", "VERSION"]:
                with self.subTest(name=name):
                    self.write(source / name)
                    with self.assertRaises(ValueError):
                        package.check_source()
                    (source / name).unlink()
            self.write(source / "Launcher.csproj", "<Project><PropertyGroup><Version>1.0.0</Version></PropertyGroup></Project>")
            with self.assertRaisesRegex(ValueError, "own Version"):
                package.check_source()


if __name__ == "__main__":
    unittest.main()
