#!/usr/bin/env python3
"""Fail-closed static checks for PFX signing, scope, cleanup and package order."""
from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[1]
RELEASE = (ROOT / ".github/workflows/windows-release.yml").read_text(encoding="utf-8")
CORE = (ROOT / ".github/workflows/windows-ci.yml").read_text(encoding="utf-8")
SCRIPT = (ROOT / "build/sign-windows-release.ps1").read_text(encoding="utf-8")
SECRETS = ("WINDOWS_CERT_BASE64", "WINDOWS_CERT_PASSWORD", "WINDOWS_CERT_ALIAS")

def defects(release, script):
    problems = []
    package = release.split("  package:\n", 1)[1].split("  package-acceptance:\n", 1)[0]
    app = package.split("      - name: Optional signing", 1)[-1].split("      - name:", 1)[0]
    setup = package.split("      - name: Sign compiled Windows Installer", 1)[-1].split("      - name:", 1)[0]
    for step, target in ((app, "Application"), (setup, "Installer")):
        for token in ("if: env.BUILD_MODE == 'full'", "github.event_name != 'pull_request'",
                      "github.ref == 'refs/heads/main'", "startsWith(github.ref, 'refs/tags/v')",
                      "sign-windows-release.ps1 -Target " + target):
            if token not in step:
                problems.append("missing signing scope: " + token)
        for secret in SECRETS:
            if ("secrets." + secret) not in step:
                problems.append("missing signing secret reference")
    ordered = ("Publish genuine WPF executable", "Optional signing", "Build Portable ZIP",
               "Install Inno Setup 6", "Sign compiled Windows Installer",
               "Always remove temporary Windows signing certificate", "Generate SHA-256 checksums")
    positions = [package.find(token) for token in ordered]
    if min(positions) < 0 or positions != sorted(set(positions)):
        problems.append("signatures must precede archive/checksums and follow compilation")
    cleanup = package.split("Always remove temporary Windows signing certificate", 1)[-1].split("      - name:", 1)[0]
    if "if: always()" not in cleanup or "bingattban.pfx" not in cleanup or "Remove-Item" not in cleanup:
        problems.append("unconditional certificate cleanup missing")
    for token in ("FromBase64String", "ConvertTo-SecureString", "Import-PfxCertificate",
                  "Cert:\\CurrentUser\\My", "HasPrivateKey", "$matches.Count -ne 1",
                  "sign /s My /sha1 $thumb /fd SHA256 /tr http://timestamp.digicert.com /td SHA256",
                  "verify /pa /all /tw", "Get-AuthenticodeSignature", "TimeStamperCertificate",
                  "SignerCertificate.Thumbprint -ne $thumb", "AlTamam*.exe",
                  "AlTamamDaily_{0}_Setup_{1}.exe", "SIGNING SKIPPED", "finally",
                  "-DeleteKey", "Remove-Item -LiteralPath $pfx -Force"):
        if token not in script:
            problems.append("missing signing protection: " + token)
    if "SMTOOL_USER" in package or "sigclient2.jar" in package or "secrets.WINDOWS_CERT" in CORE:
        problems.append("legacy signing or test secret exposure")
    if "continue-on-error: true" in app or "continue-on-error: true" in setup:
        problems.append("signing errors must block distribution")
    return problems

class SigningContract(unittest.TestCase):
    def test_release(self):
        self.assertEqual(defects(RELEASE, SCRIPT), [])
    def test_negative_guards(self):
        for token in ("github.event_name != 'pull_request'", "if: always()",
                      "sign-windows-release.ps1 -Target Installer", "secrets.WINDOWS_CERT_ALIAS"):
            self.assertTrue(defects(RELEASE.replace(token, "REMOVED"), SCRIPT), token)
        for token in ("/fd SHA256", "/td SHA256", "TimeStamperCertificate", "-DeleteKey", "$matches.Count -ne 1"):
            self.assertTrue(defects(RELEASE, SCRIPT.replace(token, "REMOVED")), token)

if __name__ == "__main__":
    unittest.main()
