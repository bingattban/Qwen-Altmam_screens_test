#!/usr/bin/env python3
"""Audit a real, isolated, self-contained WPF publish before legacy packaging.
This is a binary/payload gate, not a claim of functional or visual route parity.
"""
import argparse
import json
import runpy
from pathlib import Path

pe_machine = runpy.run_path(str(Path(__file__).with_name("validate-layout.py")))["pe_machine"]
HOST = "AlTamam.NativeDesktop.Pilot"
MACHINES = {"win-x86": 0x14c, "win-x64": 0x8664}

def forbidden(name):
    name = name.casefold()
    return ("webview2" in name or "altamam.desktophost" in name
            or "altamam.webui" in name or name == "webui"
            or Path(name).suffix in {".html", ".htm", ".css", ".js", ".mjs", ".cjs"})

def validate(root, rid):
    errors = []
    if not root.is_dir():
        return ["Native publish directory missing"]
    expected = MACHINES[rid]
    for name in (HOST + ".exe", "hostfxr.dll", "hostpolicy.dll", "coreclr.dll"):
        if pe_machine(str(root / name)) != expected:
            errors.append("Missing or wrong architecture PE: " + name)
    for name in (HOST + ".dll", HOST + ".runtimeconfig.json", HOST + ".deps.json",
                 "AlTamam.NativePresentation.dll", "AlTamam.Application.dll",
                 "AlTamam.Infrastructure.dll", "PresentationFramework.dll"):
        if not (root / name).is_file() or (root / name).stat().st_size == 0:
            errors.append("Required native payload missing/empty: " + name)
    cipher = []
    for path in root.rglob("*"):
        rel = path.relative_to(root)
        if any(forbidden(part) for part in rel.parts):
            errors.append("Forbidden legacy payload: " + rel.as_posix())
        if path.is_file() and path.name.casefold() in {"e_sqlcipher.dll", "sqlcipher.dll"}:
            cipher.append(path)
    if not cipher or any(pe_machine(str(path)) != expected for path in cipher):
        errors.append("Missing or wrong architecture native SQLCipher")
    try:
        deps = json.loads((root / (HOST + ".deps.json")).read_text(encoding="utf-8-sig"))
        target = deps["runtimeTarget"]["name"]
        if not target.endswith("/" + rid) or target not in deps["targets"]:
            errors.append("Dependency runtime target mismatch")
        libraries = deps["libraries"]
        targets = deps["targets"]
        if not libraries or not targets:
            errors.append("Empty dependency metadata")
        for name in libraries:
            if forbidden(name.split("/")[0]):
                errors.append("Forbidden dependency library: " + name)
        for entries in targets.values():
            for name, entry in entries.items():
                if forbidden(name.split("/")[0]):
                    errors.append("Forbidden target library: " + name)
                for dependency in entry.get("dependencies", {}):
                    if forbidden(dependency):
                        errors.append("Forbidden transitive dependency: " + dependency)
                for kind in ("runtime", "native", "runtimeTargets", "resources"):
                    for asset in entry.get(kind, {}):
                        if any(forbidden(part) for part in asset.replace("\\", "/").split("/")):
                            errors.append("Forbidden dependency asset: " + asset)
        json.loads((root / (HOST + ".runtimeconfig.json")).read_text(encoding="utf-8-sig"))
    except (OSError, ValueError, TypeError, KeyError, AttributeError) as exc:
        errors.append("Invalid native dependency/config metadata: " + type(exc).__name__)
    return errors

def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("root", type=Path)
    parser.add_argument("--arch", choices=tuple(MACHINES), required=True)
    args = parser.parse_args()
    errors = validate(args.root, args.arch)
    if errors:
        raise SystemExit("NATIVE PUBLISH ISOLATION FAIL:\n" + "\n".join(errors))
    print("NATIVE PUBLISH ISOLATION PASS: " + args.arch
          + " WPF, self-contained PE, SQLCipher, no WebView2/legacy web payload or dependency")

if __name__ == "__main__":
    main()
