#!/usr/bin/env python3
"""Negative cases for the isolated native publish gate; synthetic PE headers
are test fixtures only, never release or real Windows acceptance evidence."""
import json
import runpy
import struct
import tempfile
import unittest
from pathlib import Path

validate = runpy.run_path(str(Path(__file__).with_name("validate-native-publish.py")))["validate"]
HOST = "AlTamam.NativeDesktop.Pilot"

def pe(path, machine):
    header = bytearray(128)
    header[:2] = b"MZ"
    struct.pack_into("<I", header, 60, 64)
    header[64:68] = b"PE\0\0"
    struct.pack_into("<H", header, 68, machine)
    path.write_bytes(header)

class NativePublishLayoutTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.root = Path(self.tmp.name)
        for name in (HOST + ".exe", "hostfxr.dll", "hostpolicy.dll", "coreclr.dll", "e_sqlcipher.dll"):
            pe(self.root / name, 0x14c)
        for name in (HOST + ".dll", "AlTamam.NativePresentation.dll", "AlTamam.Application.dll",
                     "AlTamam.Infrastructure.dll", "PresentationFramework.dll"):
            (self.root / name).write_bytes(b"fixture")
        (self.root / (HOST + ".runtimeconfig.json")).write_text("{}", encoding="utf-8")
        self.deps = {"runtimeTarget": {"name": ".NETCoreApp,Version=v10.0/win-x86"},
                     "libraries": {HOST + "/1.0.0": {"type": "project"}},
                     "targets": {".NETCoreApp,Version=v10.0/win-x86": {HOST + "/1.0.0": {}}}}
        self.write_deps()

    def write_deps(self):
        (self.root / (HOST + ".deps.json")).write_text(json.dumps(self.deps), encoding="utf-8")

    def test_clean_native_fixture(self):
        self.assertEqual([], validate(self.root, "win-x86"))

    def test_web_payloads_even_nested_and_mixed_case(self):
        for name in ("page.HTML", "theme.CSS", "main.JS", "module.mjs", "view.HTM",
                     "WebView2Loader.dll", "MicrosoftEdgeWebView2RuntimeInstaller.exe",
                     "AlTamam.DesktopHost.dll", "webui/index.json", "AlTamam.WebUI/data.json"):
            with self.subTest(name=name):
                p = self.root / "nested" / name
                p.parent.mkdir(parents=True, exist_ok=True)
                p.write_bytes(b"fixture")
                self.assertTrue(validate(self.root, "win-x86"))
                p.unlink()
                # Remove directories too, since empty legacy folders are forbidden.
                for d in sorted((self.root / "nested").rglob("*"), reverse=True):
                    if d.is_dir():
                        d.rmdir()

    def test_transitive_webview_or_legacy_host_dependency(self):
        for dependency in ("Microsoft.Web.WebView2/1.0", "AlTamam.DesktopHost/1.0", "AlTamam.WebUI/1.0"):
            with self.subTest(dependency=dependency):
                self.deps["libraries"][dependency] = {}
                self.write_deps()
                self.assertTrue(validate(self.root, "win-x86"))
                del self.deps["libraries"][dependency]
        self.write_deps()
        target = self.deps["runtimeTarget"]["name"]
        self.deps["targets"][target][HOST + "/1.0.0"]["dependencies"] = {"Microsoft.Web.WebView2": "1.0"}
        self.write_deps()
        self.assertTrue(validate(self.root, "win-x86"))

    def test_missing_required_files_and_wrong_native_bitness(self):
        for name in (HOST + ".exe", "hostfxr.dll", "hostpolicy.dll", "coreclr.dll", "e_sqlcipher.dll"):
            with self.subTest(name=name):
                pe(self.root / name, 0x8664)
                self.assertTrue(validate(self.root, "win-x86"))
                pe(self.root / name, 0x14c)
        (self.root / "PresentationFramework.dll").unlink()
        self.assertTrue(validate(self.root, "win-x86"))

    def test_invalid_dependency_metadata(self):
        self.deps["runtimeTarget"]["name"] = ".NETCoreApp,Version=v10.0/win-x64"
        self.write_deps()
        self.assertTrue(validate(self.root, "win-x86"))
        (self.root / (HOST + ".deps.json")).write_text("{", encoding="utf-8")
        self.assertTrue(validate(self.root, "win-x86"))

if __name__ == "__main__":
    unittest.main()
