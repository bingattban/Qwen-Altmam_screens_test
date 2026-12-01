#!/usr/bin/env python3
"""Section 05 / Phase 01: fail closed if CI speedups silently weaken test/release gates.

This runs in BOTH existing Windows preflight jobs. It has no third pipeline.
"""
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
CORE = ROOT / ".github/workflows/windows-ci.yml"
RELEASE = ROOT / ".github/workflows/windows-release.yml"


def cache_issues(core: str, release: str) -> list[str]:
    """Cache downloads only; never trust a previous compiled/tested workspace."""
    problems = []
    cached_setup = (
        "      - uses: actions/setup-dotnet@v4\n"
        "        with:\n"
        "          dotnet-version: '10.0.x'\n"
        "          cache: true\n"
        "          cache-dependency-path: Directory.Packages.props"
    )
    clean_setup = (
        "      - uses: actions/setup-dotnet@v4\n"
        "        with:\n"
        "          dotnet-version: '10.0.x'"
    )

    def jobs(workflow: str) -> dict[str, str]:
        return {part.group(1): part.group(2)
                for part in re.finditer(
                    r"(?ms)^  ([a-z][a-z0-9-]*): *\n(.*?)(?=^  [a-z][a-z0-9-]*: *\n|\Z)",
                    workflow)}

    # These are the only allowed .NET bootstrap/cache steps. The clean-machine
    # acceptance job intentionally does not inherit the NuGet download cache.
    for label, workflow, required, uncached in (
        ("Core", core, ("core-tests",), ()),
        ("Release", release, ("preflight", "build-test", "webview-e2e",
                               "native-acceptance", "package"), ("clean-windows-acceptance",)),
    ):
        sections = jobs(workflow)
        setup_count = 0
        for job, body in sections.items():
            # Capture all step-level setup actions, regardless of action version
            # or whether an id/name precedes uses. Reject extra settings/paths.
            matches = re.findall(
                r"(?m)^      - uses: actions/setup-dotnet@[^\n]+\n(?: {8,}[^\n]*\n)*",
                body)
            expected = cached_setup if job in required else clean_setup if job in uncached else None
            if expected is not None:
                if len(matches) != 1 or matches[0].rstrip() != expected:
                    problems.append(f"{label}/{job}: required exact NuGet-only bootstrap changed")
            elif matches:
                problems.append(f"{label}/{job}: unexpected .NET cache/bootstrap")
            setup_count += len(matches)
        if setup_count != len(required) + len(uncached):
            problems.append(f"{label}: .NET bootstrap inventory changed")
        # Count uses lines independently to catch alternate step layouts.
        if len(re.findall(r"(?mi)^\s*(?:-\s+)?uses:\s*[\"']?actions/setup-dotnet@", workflow)) != setup_count:
            problems.append(f"{label}: unrecognized .NET bootstrap layout")
        if not all(job in sections for job in required + uncached):
            problems.append(f"{label}: required cache job missing")
        if re.search(r"(?mi)^\s*(?:-\s+)?uses:\s*[\"']?actions/cache(?:[/@])", workflow):
            problems.append(f"{label}: additional cache action may restore unverified build outputs")
        if re.search(r"(?i)\bcache-hit\b", workflow):
            problems.append(f"{label}: cache hit must never control restore, build or tests")
        if re.search(r"(?mi)^\s*(?:NUGET_PACKAGES|RestorePackagesPath|RestoreIgnoreFailedSources)\s*:", workflow):
            problems.append(f"{label}: package cache path or restore safety override is not approved")
        if re.search(r"(?i)(?:--ignore-failed-sources|(?:-p:|/p:)RestoreIgnoreFailedSources\s*=\s*true)", workflow):
            problems.append(f"{label}: package restore errors must not be suppressed")
    return problems


def validate(core: str, release: str) -> list[str]:
    issues = cache_issues(core, release)
    if "  compile-core:\n" in core:
        issues.append("Core still starts a second Windows runner for duplicate solution compilation")
    if "  core-tests:\n    needs: manifest-contract\n" not in core:
        issues.append("Core full test job must depend on the manifest/security gate")
    section = core.split("  core-tests:\n", 1)[-1] if "  core-tests:\n" in core else ""
    if section.count("dotnet restore AlTamam.slnx") != 1:
        issues.append("Core must restore the full solution exactly once per runner")
    if section.count("dotnet build AlTamam.slnx") != 1 or "dotnet build AlTamam.slnx --configuration Release --no-restore" not in section:
        issues.append("Core must explicitly compile the full solution after restore")
    if section.count("dotnet test tests/AlTamam.Tests/AlTamam.Tests.csproj") != 1:
        issues.append("Core must run exactly one focused suite, not duplicate full Release")
    # Core is scoped to critical smoke tests; Release is exhaustive.
    full_suite = section.split(
        "      - name: Run focused security/attendance smoke tests on Windows runner", 1
    )[-1].split("      - name:", 1)[0]
    if "--configuration Release --no-build --no-restore" not in full_suite:
        issues.append("Core smoke tests must reuse the validated build outputs")
    if '--filter "FullyQualifiedName~BridgeRbacMatrixTests|' not in full_suite:
        issues.append("Core critical smoke filter is missing")
    phase02_suite = section.split(
        "      - name: Phase 02 actual SQLCipher integration tests", 1
    )[-1].split("      - name:", 1)[0]
    if "--configuration Release --no-build --no-restore" not in phase02_suite:
        issues.append("Phase 02 Core tests must reuse the validated build outputs")
    if "Capture measured ten-thousand-person search benchmark" in section or "ALTAMAM_PHASE15_MULTIYEAR_PERF_REPORT" in section:
        issues.append("Duplicated Core performance diagnostic must not run")
    if "TestResults/core-tests.trx" not in section or "ResultSummary.Counters.total" not in section:
        issues.append("Core must reject zero-executed full test suites")
    if "if ($count -lt 5)" not in section:
        issues.append("Core smoke test count guard must fail closed")
    if "dotnet test tests/AlTamam.Tests/AlTamam.Tests.csproj -c $env:CONFIGURATION --no-build --no-restore" not in release:
        issues.append("Release must execute the established full xUnit suite without building or restoring")
    if "dotnet test tests/AlTamam.IntegrationTests/AlTamam.IntegrationTests.csproj -c $env:CONFIGURATION --no-build --no-restore" not in release:
        issues.append("Release must execute the independent Phase 02 SQLCipher suite before packaging")
    if "dotnet test tests/AlTamam.IntegrationTests/AlTamam.IntegrationTests.csproj" not in core:
        issues.append("Core must execute the independent Phase 02 integration project")
    if "phase02-integration.trx" not in core or "phase02-integration.trx" not in release:
        issues.append("Both workflows must retain Phase 02 real TRX evidence")
    if "  preflight:\n" not in release or "  build-test:\n" not in release:
        issues.append("Release preflight and full test jobs must both exist")
    build_test = release.split("  build-test:\n", 1)[-1].split("  package:\n", 1)[0]
    if "    needs: preflight" in build_test:
        issues.append("Release full tests must run in parallel with preflight")
    if 'shard: [r01-config, r01-excel, r01-ops, r01-other, bridge-heavy, bridge-light, performance, security, other]' not in build_test or '--filter "$filter"' not in build_test:
        issues.append("Release must execute nine exhaustive, disjoint FQN shards")
    # Scope the build to its own shard job, not the independent UI job.
    shard_job = build_test.split("  webview-e2e:\n", 1)[0]
    expected_build = "      - name: Restore / Build\n        shell: pwsh\n        run: |\n          # Only 'other' runs the additional integration and unit projects.\n          # All remaining shards compile their exact test project and its\n          # transitive project references on a fresh runner, never cached binaries.\n          if ('${{ matrix.shard }}' -eq 'other') {\n            $target = 'AlTamam.slnx'\n          }\n          else {\n            $target = 'tests/AlTamam.Tests/AlTamam.Tests.csproj'\n          }\n          dotnet restore $target\n          if ($LASTEXITCODE -ne 0) { throw \"Release shard restore failed: $target\" }\n          dotnet build $target -c $env:CONFIGURATION --no-restore\n          if ($LASTEXITCODE -ne 0) { throw \"Release shard build failed: $target\" }"
    if shard_job.count(expected_build) != 1:
        issues.append("Release shard must build its exact test target, retain the full other build and fail immediately on restore/build errors")
    if shard_job.count("dotnet restore ") != 1 or shard_job.count("dotnet build ") != 1:
        issues.append("Release shard must restore and build exactly once")
    if "--no-dependencies" in shard_job or "--no-project-references" in shard_job:
        issues.append("Release shard must compile transitive project dependencies")
    ui_job = release.split("  webview-e2e:\n", 1)[-1].split("  verify-full-test-shards:\n", 1)[0]
    if "dotnet restore AlTamam.slnx" not in ui_job or "dotnet build AlTamam.slnx -c Release --no-restore" not in ui_job:
        issues.append("Independent UI acceptance must retain the full solution build")
    for project in ("AlTamam.IntegrationTests", "AlTamam.UnitTests"):
        command = f"dotnet test tests/{project}/{project}.csproj -c $env:CONFIGURATION --no-build --no-restore"
        suite = re.findall(r"(?m)^      - name: [^\n]+\n        if: matrix\.shard == 'other'\n        run: >\n          " + re.escape(command) + r"$", shard_job)
        if len(suite) != 1:
            issues.append("Independent extra suite must run exactly once on full-build other shard: " + project)
    if "  package:\n" not in release:
        issues.append("Release x86/x64 packaging matrix is missing")
    else:
        package = release.split("  package:\n", 1)[1].split("  clean-windows-acceptance:\n", 1)[0]
        if "    needs: [preflight, build-test, verify-full-test-shards, webview-e2e, native-acceptance]" not in package:
            issues.append("Release packages MUST depend on green preflight, all Release shards and independent attestation")
        for required in ("\"runtime\":\"win-x64\"", "\"runtime\":\"win-x86\"",
                         "Build Portable ZIP", "compile installer", "SHA-256 checksums",
                         "Upload standalone Portable", "Upload standalone Installer",
                         "Upload checksums and build metadata"):
            if required not in package:
                issues.append("Release package output/gate missing: " + required)
        for label in ("Upload standalone Portable", "Upload standalone Installer"):
            part = package.split("- name: " + label, 1)
            if len(part) != 2 or "compression-level: 0" not in part[1].split("- name:", 1)[0]:
                issues.append("Already-compressed ZIP/EXE upload must avoid redundant compression: " + label)
        raw = package.split("- name: Retain raw publish dir for acceptance testing", 1)
        if len(raw) != 2 or "compression-level: 1" not in raw[1].split("- name:", 1)[0]:
            issues.append("Raw publish artifact should use fast compression, retaining acceptance evidence")
    for label, workflow, jobs in (
        ("Core", core, ("  core-tests:",)),
        ("Release", release, ("  preflight:", "  build-test:", "  package:")),
    ):
        for job in jobs:
            segment = workflow.split(job, 1)
            if len(segment) != 2:
                issues.append(label + " missing job " + job.strip())
                continue
            body = re.split(r"(?m)^  [a-z][a-z0-9-]*: *$", segment[1], maxsplit=1)[0]
            if "actions/setup-dotnet@v4" not in body:
                issues.append(label + " missing .NET bootstrap in " + job.strip())
            if "cache: true" not in body or "cache-dependency-path: Directory.Packages.props" not in body:
                issues.append(label + " must cache immutable NuGet package downloads in " + job.strip())
    for workflow in (core, release):
        if "pwsh -NoProfile -File ./build/test-webview-ui-e2e.ps1" not in workflow:
            issues.append("A real WPF/WebView2 UI E2E must run in both Windows test phases")
        if "python build/test-ci-exit-guards.py\n          if ($LASTEXITCODE -ne 0)" not in workflow:
            issues.append("Existing immediate Node/Python failure guard must be retained")
        if "python build/test-ci-performance-contract.py\n          if ($LASTEXITCODE -ne 0)" not in workflow:
            issues.append("New performance safety guard must run in BOTH preflight gates")
        if "cancel-in-progress: true" not in workflow:
            issues.append("Obsolete PR head runs must be cancelled to avoid overload")
    return issues


def self_test(core: str, release: str) -> None:
    marker = "      - name: Run focused security/attendance smoke tests on Windows runner"
    before, after = core.split(marker, 1)
    broken = before + marker + after.replace(
        "--configuration Release --no-build --no-restore",
        "--configuration Release --no-restore", 1)
    assert any("reuse the validated build outputs" in x for x in validate(broken, release))
    phase02_marker = "      - name: Phase 02 actual SQLCipher integration tests"
    first, second = core.split(phase02_marker, 1)
    broken_phase02 = first + phase02_marker + second.replace(
        "--configuration Release --no-build --no-restore",
        "--configuration Release --no-restore", 1)
    assert any("Phase 02 Core tests must reuse" in x
               for x in validate(broken_phase02, release))
    broken_release = release.replace("    needs: [preflight, build-test, verify-full-test-shards, webview-e2e, native-acceptance]", "    needs: build-test", 1)
    assert any("MUST depend on green preflight" in x for x in validate(core, broken_release))
    for old, new, diagnostic in (
        ("$target = 'AlTamam.slnx'", "$target = 'tests/AlTamam.Tests/AlTamam.Tests.csproj'", "Release shard must build its exact test target"),
        ("$target = 'tests/AlTamam.Tests/AlTamam.Tests.csproj'", "$target = 'AlTamam.slnx'", "Release shard must build its exact test target"),
        ("if ($LASTEXITCODE -ne 0) { throw \"Release shard restore failed: $target\" }", "# ignored restore failure", "Release shard must build its exact test target"),
        ("if ($LASTEXITCODE -ne 0) { throw \"Release shard build failed: $target\" }", "# ignored build failure", "Release shard must build its exact test target"),
        ("dotnet build $target -c $env:CONFIGURATION --no-restore", "dotnet build $target -c $env:CONFIGURATION --no-restore --no-dependencies", "compile transitive project dependencies"),
        ("dotnet build AlTamam.slnx -c Release --no-restore", "dotnet build tests/AlTamam.Tests/AlTamam.Tests.csproj -c Release --no-restore", "Independent UI acceptance must retain"),
        ("dotnet test tests/AlTamam.UnitTests/AlTamam.UnitTests.csproj -c $env:CONFIGURATION --no-build --no-restore", "dotnet test tests/AlTamam.UnitTests/AlTamam.UnitTests.csproj -c $env:CONFIGURATION", "Independent extra suite must run exactly once"),
    ):
        broken = release.replace(old, new, 1)
        assert broken != release, "Missing targeted-build mutation anchor: " + old
        assert any(diagnostic in issue for issue in validate(core, broken)), diagnostic

    # P5 regressions: cache is never a substitute for current-head compilation,
    # test execution or the clean acceptance boundary.
    assert not cache_issues(core, release)
    for job in ("webview-e2e", "native-acceptance"):
        before, after = release.split("  " + job + ":\n", 1)
        changed = before + "  " + job + ":\n" + after.replace("cache: true", "cache: false", 1)
        assert any(job + ": required exact" in issue for issue in cache_issues(core, changed))
    before, after = release.split("  clean-windows-acceptance:\n", 1)
    changed = before + "  clean-windows-acceptance:\n" + after.replace(
        "          dotnet-version: '10.0.x'",
        "          dotnet-version: '10.0.x'\n          cache: true\n          cache-dependency-path: Directory.Packages.props", 1)
    assert any("clean-windows-acceptance: required exact" in issue for issue in cache_issues(core, changed))
    for old, new, expected in (
        ("      - name: Restore / Build",
         "      - uses: actions/cache@v4\n        with:\n          path: '**/bin/**'\n          key: cached-binaries\n      - name: Restore / Build",
         "additional cache action"),
        ("      - name: Restore / Build\n        shell: pwsh",
         "      - name: Restore / Build\n        if: steps.nuget.outputs.cache-hit != 'true'\n        shell: pwsh",
         "cache hit must never control"),
        ("          dotnet restore $target", "          dotnet restore $target --ignore-failed-sources",
         "restore errors must not be suppressed"),
        ("  DOTNET_NOLOGO: 'true'", "  DOTNET_NOLOGO: 'true'\n  NUGET_PACKAGES: ./bin",
         "package cache path"),
        ("cache-dependency-path: Directory.Packages.props", "cache-dependency-path: '**/bin/**'",
         "required exact NuGet-only bootstrap changed"),
        ("actions/setup-dotnet@v4", "actions/setup-dotnet@v3",
         "required exact NuGet-only bootstrap changed"),
    ):
        changed = release.replace(old, new, 1)
        assert changed != release, old
        assert any(expected in issue for issue in cache_issues(core, changed)), expected

    unsafe = release.replace("compression-level: 0", "compression-level: 6", 1)
    assert any("redundant compression" in x for x in validate(core, unsafe))


if __name__ == "__main__":
    core, release = CORE.read_text(encoding="utf-8"), RELEASE.read_text(encoding="utf-8")
    self_test(core, release)
    issues = validate(core, release)
    if issues:
        raise SystemExit("SECTION05 CI OPTIMIZATION GUARD FAIL:\n" + "\n".join(issues))
    print("SECTION05 CI OPTIMIZATION GUARD PASS: focused Core, exhaustive sharded Release, triple-gated packaging")
