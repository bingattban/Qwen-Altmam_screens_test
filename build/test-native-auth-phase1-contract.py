#!/usr/bin/env python3
"""Test-first fail-closed Phase 1 native WPF authentication and visual parity gate.

This is a structural guard in addition to actual .NET xUnit/Windows XAML builds.
It must not label the 69 operational WebUI routes as migrated.
"""
from pathlib import Path
import re
from native_theme_contract import check_visual_resources
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
SOURCES = {
    "theme_light":"src/AlTamam.NativeDesktop/Themes/Light.xaml",
    "theme_dark":"src/AlTamam.NativeDesktop/Themes/Dark.xaml",
    "theme_app":"src/AlTamam.NativeDesktop/App.xaml",
    "host": "src/AlTamam.NativeDesktop/MainWindow.xaml",
    "login": "src/AlTamam.NativeDesktop/Views/NativeLoginView.xaml",
    "login_csharp": "src/AlTamam.NativeDesktop/Views/NativeLoginView.xaml.cs",
    "attendance_review": "src/AlTamam.NativeDesktop/Views/NativeAttendanceReviewView.xaml",
    "group_view": "src/AlTamam.NativeDesktop/Views/NativePersonnelGroupReportView.xaml",
    "admin_vm": "src/AlTamam.NativePresentation/AdministrationPageViewModel.cs",
    "windows_probe": "tests/AlTamam.NativeWindowsProbe/Program.cs",
    "crash_probe": "tests/AlTamam.NativeWindowsProbe/ExportCrashProbe.cs",
    "export_lease": "src/AlTamam.Application/Bridge/ExportDatabaseLease.cs",
    "fat32_fixture": "build/test-native-export-fat32-vhd.ps1",
    "readonly_ntfs_fixture": "build/test-native-export-readonly-ntfs-vhd.ps1",
    "native_app": "src/AlTamam.NativeDesktop/App.xaml.cs",
    "backend": "src/AlTamam.NativeDesktop/Auth/NativeSqlCipherAuthenticationBackend.cs",
    "vm": "src/AlTamam.NativePresentation/NativeShellViewModel.cs",
    "tests": "tests/AlTamam.UnitTests/NativeAuthenticationPhase1Tests.cs",
    "shared": "src/AlTamam.Application/Bridge/BridgeSharedServices.cs",
    "issuance_tests": "tests/AlTamam.Tests/Bridge/AuthenticationIssuanceRecoveryTests.cs",
    "production": "src/AlTamam.DesktopHost/MainWindow.xaml.cs",
    "release": ".github/workflows/windows-release.yml",
    "matrix": "docs/native-wpf-migration/SCREEN_MIGRATION_MATRIX.json",
}

def check(files: dict[str, str]) -> list[str]:
    problems = []
    def require(file: str, token: str, reason: str):
        if token not in files[file]:
            problems.append(reason)

    for file in ("host", "login"):
        try:
            ET.fromstring(files[file])
        except ET.ParseError as exc:
            problems.append("Invalid WPF XAML "+file+": "+str(exc))
    require("login", 'FlowDirection="RightToLeft"', "Arabic RTL login required")
    # Run.Text defaults to TwoWay in WPF, unlike TextBlock.Text. An immutable
    # audit receipt must never be a write target, even inside a collapsed review.
    try:
        runs = [node.attrib.get("Text", "") for node in
                ET.fromstring(files["attendance_review"]).iter("{http://schemas.microsoft.com/winfx/2006/xaml/presentation}Run")]
        receipt = [binding for binding in runs if "AuditEventId" in binding]
        if receipt != ["{Binding AuditEventId, Mode=OneWay}"]:
            problems.append("Attendance audit receipt Run.Text requires explicit OneWay binding")
    except ET.ParseError as exc:
        problems.append("Invalid attendance review XAML: " + str(exc))
    problems.extend(check_visual_resources(files["login"],files["theme_light"],files["theme_dark"],files["theme_app"],(
        ("Background","NativeHeader","#0F2942"),
        ("Background","NativeAccentFill","#0F766E"),
        ("Background","NativeCanvas","#F1F5F9"),
        ("BorderBrush","NativeBorder","#CBD5E1"),
    )))
    for label in ("اسم المستخدم", "كلمة المرور", "تأكيد كلمة المرور",
                  "إنشاء الإدارة العامة والدخول"):
        require("login", label, "Native login has dropped an existing Arabic field: "+label)
    if files["host"].count('Binding="{Binding IsAuthenticated}"') < 2:
        problems.append("Both login visibility and native shell visibility must depend on real authentication")
    require("host", "NativeLoginView", "Real XAML authentication form must be wired to the window")
    require("vm", "ResolveSessionAsync(answer.Identity.SessionNonce", "Login must resolve live nonce before unlocking navigation")
    require("vm", "RoleAuthorizationPolicy.CanPerformStandardOperations", "RBAC required on navigation")
    require("vm", "IsAuthenticated && _pages.ContainsKey", "Unauthenticated route switching must be denied")
    require("vm", "RecordGenuineUserActivityAsync", "Verified native input must govern idle refresh")
    require("vm", "VerifyCurrentSessionAsync", "Background session checker required")
    verify=files["vm"].split("public async Task VerifyCurrentSessionAsync(",1)[-1].split("public async Task RecordGenuineUserActivityAsync(",1)[0]
    refresh=files["vm"].split("public async Task RecordGenuineUserActivityAsync(",1)[-1].split("public async Task LogoutAsync(",1)[0]
    for body, tokens in (
        (verify, ("await _backend.ResolveSessionAsync(prior.SessionNonce, ct)",
                  "if (_active is not { } live || !Matches(prior, live)) return;",
                  "ct.ThrowIfCancellationRequested();", "if (current is null || !Matches(prior, current))",
                  "if (_active is { } live && Matches(prior, live))")),
        (refresh, ("await _backend.RefreshIdleDeadlineAsync(session.SessionNonce, ct)",
                   "if (_active is not { } live || !Matches(session, live)) return;",
                   "await VerifyCurrentSessionAsync(ct);",
                   "if (_active is { } live && Matches(session, live))")),
    ):
        positions=[body.find(token) for token in tokens]
        if min(positions)<0 or positions!=sorted(positions):
            problems.append("Old asynchronous session result must not revoke or refresh a new login")
    for token in ("Late_session_check_cannot_revoke_a_new_login", "Late_input_refresh_cannot_affect_a_new_login"):
        require("tests",token,"Late session reply regression coverage required")
    login=files["vm"].split("public async Task<bool> LoginAsync(",1)[-1].split("public async Task VerifyCurrentSessionAsync(",1)[0]
    admission=("ct.ThrowIfCancellationRequested();", "await backend.SignInAsync(",
               "issued = answer.Identity;", "ct.ThrowIfCancellationRequested();",
               "await backend.ResolveSessionAsync(answer.Identity.SessionNonce, ct);",
               "ct.ThrowIfCancellationRequested();", "if (confirmed is null || !Matches(answer.Identity, confirmed))",
               "_active = confirmed;", "admitted = true;")
    cleanup=("if (issued is not null && !admitted)", "await backend.RevokeSessionAsync(issued.SessionNonce, CancellationToken.None);",
             "_isReady = false;", "if (foundingAttempt && !admitted && _isReady)",
             "_isFirstRun = !await backend.IsProvisionedAsync(CancellationToken.None);",
             "_isReady = false;", "IsBusySet(false);")
    for sequence in (admission,cleanup):
        position=0
        for token in sequence:
            found=login.find(token,position)
            if found<0:
                problems.append("Native login admission/recovery order violated: "+token)
                break
            position=found+len(token)
    for token in ("Cancelled_login_before_sign_in_does_not_issue_a_session",
                  "Cancelled_sign_in_reply_revokes_nonce_before_resolving",
                  "Cancelled_login_after_issuance_revokes_unadmitted_nonce",
                  "Unconfirmed_login_revokes_issued_nonce_exactly_once",
                  "Unconfirmed_nonce_with_failed_revocation_blocks_further_login",
                  "Founder_created_but_sign_in_failed_reconciles_durable_setup",
                  "Failed_founder_reconciliation_requires_restart_instead_of_guessing"):
        require("tests",token,"Native admission recovery regression coverage required")
    shared=files["shared"].split("public async Task<(BridgePrincipal? Principal, BridgeResponse? Failure)> AuthenticateAsync(",1)[-1].split("/// <summary>Resolves a live nonce",1)[0]
    for body, tokens in (
        (login, ("signInDispatched = true;", "await backend.SignInAsync(",
                 "issued = answer.Identity;", "signInReturned = true;",
                 "if (signInDispatched && !signInReturned)", "_isReady = false;",
                 "if (issued is not null && !admitted)")),
        (shared, ("string? attemptedNonce = null;", "ExecuteInWriteTransactionAsync(",
                  "SELECT EXISTS(SELECT 1 FROM UserSessions", "await session.ExecuteNonQueryAsync(ct)",
                  "attemptedNonce = nonce;", '"AUTH_LOGIN_SUCCESS"',
                  "return (new BridgePrincipal", "}, ct).ConfigureAwait(false);",
                  "catch (Exception issuanceFailure) when (attemptedNonce is not null)",
                  "await RevokeSessionAsync(attemptedNonce, CancellationToken.None)",
                  "new AggregateException(issuanceFailure, cleanupFailure)", "throw;")),
    ):
        position=0
        for token in tokens:
            found=body.find(token,position)
            if found<0:
                problems.append("Authentication issuance recovery order violated: "+token)
                break
            position=found+len(token)
    for token in ("Unanswered_sign_in_blocks_reentry_until_restart",
                  "Explicit_credentials_rejection_allows_another_attempt"):
        require("tests",token,"Unanswered sign-in regression coverage required")
    for token in ("DEFERRABLE INITIALLY DEFERRED", "failure.SqliteErrorCode",
                  "Deferred_commit_failure_rolls_back_session_and_audit_and_allows_retry"):
        require("issuance_tests",token,"Real SQLCipher deferred-commit regression required")
    invalidation=files["vm"].split("private async Task InvalidateSessionAsync(",1)[-1].split("public async Task LogoutAsync(",1)[0]
    sequence=("if (_active is not { } live || !Matches(prior, live) || _backend is null) return;",
              "_isReady = false;", "ForgetSession(message);",
              "await backend.RevokeSessionAsync(prior.SessionNonce, CancellationToken.None);",
              "_isReady = true;", "catch", "أعد تشغيل البرنامج")
    position=0
    for token in sequence:
        found=invalidation.find(token,position)
        if found<0:
            problems.append("Session invalidation cleanup order violated: "+token)
            break
        position=found+len(token)
    if verify.count("await InvalidateSessionAsync(prior,") != 2:
        problems.append("Both negative session resolution and read failure require exact cleanup")
    refresh_only=refresh.split("private async Task InvalidateSessionAsync(",1)[0]
    if refresh_only.count("await InvalidateSessionAsync(session,") != 1:
        problems.append("Input refresh failure requires exact cleanup")
    require("tests", "Invalidated_session_requires_exact_durable_cleanup_before_reentry", "Invalidation cleanup regression coverage required")
    logout=files["vm"].split("public async Task LogoutAsync(",1)[-1].split("private static bool Matches(",1)[0]
    forget=files["vm"].split("private void ForgetSession(",1)[-1].split("private void Fail(",1)[0]
    revoke=files["shared"].split("public async Task RevokeSessionAsync(",1)[-1].split("// ------------------------------------------------------------------ reads",1)[0]
    observer=files["shared"].split("private static void CancelRevokedLifetime(",1)[-1].split("/// <summary>Revokes the presenting session",1)[0]
    for body, tokens in (
        (logout, ("_isReady = false;", 'ForgetSession("");',
                  "await backend.RevokeSessionAsync(session.SessionNonce, ct);",
                  "_isReady = true;", "catch (OperationCanceledException)", "أعد تشغيل البرنامج",
                  "catch", "أعد تشغيل البرنامج", "IsBusySet(false);")),
        (forget, ("_active = null;", "Dashboard.Clear();", "Administration.Clear();", "Settings.Clear();")),
        (revoke, ("_logoutStarted.TryAdd(sessionNonce, 0);", "CancelRevokedLifetime(lifetime);",
                  "ExecuteInWriteTransactionAsync(", "UPDATE UserSessions SET RevokedFlag = 1",
                  '"AUTH_LOGOUT"')),
        (observer, ("lifetime.Cancel(throwOnFirstException: false);", "catch (AggregateException)")),
    ):
        position=0
        for token in tokens:
            found=body.find(token,position)
            if found<0:
                problems.append("Durable logout / local fail-closed order violated: "+token)
                break
            position=found+len(token)
    require("shared", "if (_logoutStarted.ContainsKey(sessionNonce)) CancelRevokedLifetime(lifetime);", "Racing resolve must not propagate callback faults")
    require("tests", "Logout_scrubs_shell_before_durable_reply_and_blocks_uncertain_reentry", "Native logout regression required")
    require("issuance_tests", "Faulting_revocation_callback_cannot_prevent_durable_logout_or_duplicate_audit", "Real SQLCipher logout regression required")
    require("vm", "RevokeSessionAsync(session.SessionNonce", "Logout must revoke the durable nonce")
    require("login_csharp", "PasswordInput.Password", "Must use native PasswordBox, no fake password binding")
    require("login_csharp", "PasswordInput.Clear()", "Native PasswordBox must clear submitted credentials")
    for token in ("BridgeSharedServices", "AuthenticateAsync(username, password",
                  "ProvisionFirstAdministratorAsync(", "IsProvisionedAsync(",
                  "ResolveSessionAsync(", "RevokeSessionAsync(", "RefreshSessionIdleDeadlineAsync(",
                  "AppDataLayout.ResolveDatabasePath()",
                  "WindowsDatabaseKeyStore", "OfflineRestoreSwitch",
                  "RevokeOrphanedSessionsOnStartupAsync("):
        require("backend", token, "Live canonical SQLCipher authentication capability removed: "+token)
    require("native_app", r'Local\AlTamamDaily_DesktopHost', "Pilot must share production mutex")
    require("production", "private readonly WebView2 _webView", "The existing production WebView2 host must be preserved")
    require("release", "dotnet publish src/AlTamam.DesktopHost/AlTamam.DesktopHost.csproj",
            "Do not silently ship the native pilot before 69-route parity")
    require("release", "verify-release-test-shards.py", "All 1162+ original tests remain required")
    # The runtime attendance acceptance must use the real templates and
    # navigation, require successful SQLCipher reads, and remain before logout.
    for token in (
        "presenter.SetBinding(ContentControl.ContentProperty",
        "vm.NavigateCommand.Execute(NativeScreen.DailyAttendance);",
        "vm.DailyAttendance.IsDataConnected && !vm.DailyAttendance.IsLoading",
        "FindVisual<NativeDailyAttendanceView>(presenter)",
        "vm.NavigateCommand.Execute(NativeScreen.MonthlyAttendance);",
        "vm.MonthlyAttendance.IsDataConnected && !vm.MonthlyAttendance.IsLoading",
        "FindVisual<NativeMonthlyAttendanceView>(presenter)",
        "DateTime.DaysInMonth(period.Year, period.Month)",
        "grid.Columns.Count == expectedColumns",
        "grid.IsLoaded && grid.IsVisible && grid.IsReadOnly",
        "logout scrubs both attendance rosters",
    ):
        require("windows_probe", token, "Native attendance probe coverage removed: "+token)
    probe=files["windows_probe"]
    start=probe.find("await ProbeAttendanceAsync(window, vm);")
    end=probe.find("await vm.LogoutAsync();")
    if start<0 or end<=start:
        problems.append("Real attendance probe must finish before durable logout")
    require("release", "NATIVE PROBE CHECKPOINT: daily attendance navigation, template and SQLCipher roster verified",
            "Release must require daily attendance runtime checkpoint")
    require("release", "NATIVE PROBE CHECKPOINT: monthly attendance navigation, template and calendar verified",
            "Release must require monthly attendance runtime checkpoint")
    for token in (
        "vm.NavigateCommand.Execute(NativeScreen.Administration);",
        "vm.NavigateCommand.Execute(NativeScreen.Accounts);",
        "vm.NavigateCommand.Execute(NativeScreen.AuditLog);",
        "vm.Administration.IsDataConnected && !vm.Administration.IsLoading",
        "vm.Accounts.IsDataConnected && !vm.Accounts.IsLoading",
        "vm.Audit.IsDataConnected && !vm.Audit.IsLoading",
        'vm.Audit.Operation = "AUTH_LOGIN_SUCCESS";',
        "await vm.Audit.SearchAsync();",
        "displayed account is canonical row",
        "displayed audit is canonical row",
        "await ProbeAuditDetailAcceptanceAsync(window, vm, db);",
        "audit detail exact canonical row and verified chain",
        "audit detail independently matches encrypted original event hash",
        "audit detail hash is visible read-only without implicit mutation",
        "audit detail explicit close scrubs evidence",
        "audit filter edit invalidates old detail and stale row command",
        "audit unmatched filter returns canonical empty grid",
        "audit refreshed identity denies stale row instance",
        "audit detail and filter operations preserve original evidence and overlays",
        "audit navigation away scrubs loaded detail",
        "await ProbeAuditDescriptionAcceptanceAsync(window, vm, db);",
        "audit edit explicit review locks navigation and search",
        "audit edit missing reason rejects preview",
        "audit edit exact explicit preview",
        "audit edit changed reason revokes approval",
        "audit edit preview and cancellation preserve durable evidence",
        "audit edit canceled review clears intent",
        "audit edit canonical receipt preserves raw evidence",
        "audit edit exactly one overlay audit and receipt",
        "audit edit independent SQLCipher hash unchanged",
        "audit edit independent operation evidence exists",
        "audit edit refreshed display rejects stale row",
        "audit edit original description hash and chain preserved",
        "audit hide available only for verified visible event",
        "audit hide cannot change description or bypass reason",
        "audit hide missing reason rejects preview",
        "audit hide exact reviewed overlay and mandatory reason",
        "audit hide cancellation preserves edited overlay and evidence",
        "audit hide confirmation must return verified receipt:",
        "audit hide verified receipt changes visibility only",
        "audit hide exactly one additional overlay audit and receipt",
        "audit hide ordinary list excludes hidden event",
        "audit hide founder explicit hidden filter available",
        "audit hide explicit filter reveals retained identity and description",
        "audit hide original evidence verified and further mutations denied",
        "audit history exact scoped two-version archive",
        "audit history original edit and hide evidence preserved in sequence",
        "audit history real read-only archive grid",
        "audit history close clears archive without changing event",
        "audit history read and close preserve all durable evidence",
        "logout scrubs administrative account and audit data",
        "logout denies administrative navigation",
    ):
        require("windows_probe", token, "Native administrative acceptance removed: "+token)
    # Audit confirmation uses ICommand, unlike password-bearing Click handlers.
    audit_edit_region = probe.split("private static async Task ProbeAuditDescriptionAcceptanceAsync", 1)[-1].split("private static T? FindVisible", 1)[0]
    audit_description_region, _, audit_hide_region = audit_edit_region.partition('Console.WriteLine("NATIVE AUDIT DESCRIPTION ACCEPTANCE PASS");')
    for token in ("ExecuteBoundButton(presenter, edit.ConfirmCommand);",
                  "audit edit confirmation must return verified receipt:",
                  "!edit.ConfirmCommand.CanExecute(submit.CommandParameter)",
                  "edit.ConfirmCommand.Execute(submit.CommandParameter);"):
        if token not in audit_description_region:
            problems.append("Audit confirmation must dispatch the bound command and verify its receipt: "+token)
    for token in ("ExecuteBoundButton(presenter, edit.ConfirmCommand);",
                  "audit hide confirmation must return verified receipt:",
                  "ExecuteBoundButton(presenter, audit.OpenEntryHistoryCommand);",
                  "audit history original edit and hide evidence preserved in sequence"):
        if token not in audit_hide_region:
            problems.append("Audit hide/history must verify canonical evidence: "+token)
    if "RaiseEvent(" in audit_edit_region:
        problems.append("Audit ICommand confirmation cannot be simulated with a bare routed Click event")
    admin=probe.find("await ProbeAdministrationAsync(window, vm);")
    if not start<admin<end:
        problems.append("Administrative runtime acceptance must follow attendance and precede logout")
    for marker in (
        "NATIVE PROBE CHECKPOINT: administration personnel directory verified",
        "NATIVE PROBE CHECKPOINT: founder accounts template and canonical row verified",
        "NATIVE PROBE CHECKPOINT: audit template and canonical login event verified",
        "NATIVE AUDIT DETAIL ACCEPTANCE PASS",
        "NATIVE AUDIT DESCRIPTION ACCEPTANCE PASS",
        "NATIVE AUDIT HIDE HISTORY ACCEPTANCE PASS",
    ):
        require("windows_probe", marker, "Missing administrative runtime marker")
        require("release", marker, "Release must require administrative runtime marker")
    for token in (
        "vm.NavigateCommand.Execute(NativeScreen.Reports);",
        "personnel.Command.Execute(personnel.CommandParameter);",
        "monthly.Command.Execute(monthly.CommandParameter);",
        "report entry never starts export",
        "vm.NavigateCommand.Execute(NativeScreen.Settings);",
        "vm.Settings.Overview.HasSnapshot && !vm.Settings.Overview.IsLoading",
        "refresh!.Command.Execute(refresh.CommandParameter);",
        "integrity!.Command.Execute(integrity.CommandParameter);",
        "vm.Settings.Diagnostics.Integrity == NativeIntegrityStatus.Passed",
        "logout scrubs settings and denies reports",
    ):
        require("windows_probe", token, "Native reports/settings acceptance removed: "+token)
    settings=probe.find("await ProbeReportsAndSettingsAsync(window, vm);")
    if not admin<settings<end:
        problems.append("Reports/settings runtime acceptance must follow administration and precede logout")
    for marker in (
        "NATIVE PROBE CHECKPOINT: reports template and both authorized destinations verified",
        "NATIVE PROBE CHECKPOINT: settings template, canonical overview and encrypted integrity verified",
    ):
        require("windows_probe", marker, "Missing reports/settings runtime marker")
        require("release", marker, "Release must require reports/settings runtime marker")
    for token in (
        "await ProbeStatusCatalogueAsync(presenter, vm, db);",
        "status actual RTL catalogue contains canonical active definitions",
        "status grid displays the canonical rows",
        "status invalid name and color denied",
        "status field drift revokes approval",
        "status actual edit binds exact selected identity without automatic approval",
        "status withdrawing acknowledgement revokes confirmation",
        "status close scrubs catalogue and denies stale row",
        "status preview and cancel preserve definitions history and audit",
        "NATIVE STATUS CATALOGUE REVIEW ACCEPTANCE PASS",
    ):
        require("windows_probe", token, "Missing native status review evidence: "+token)
    require("release", "NATIVE STATUS CATALOGUE REVIEW ACCEPTANCE PASS", "Missing mandatory native status review marker")
    for token in (
        "await ProbeStatusCatalogueCommitsAsync((ContentControl)window.Content, vm, db);",
        "status create durable definition history and exact audit",
        "status update closes old interval without rewriting history and adds one audit",
        "status logical deactivation retains identity and history with exactly one audit",
        "status canonical default protection rejects actual confirmed disable without durable mutation",
        "status mutations preserve complete attendance and revision snapshots with three exact audits",
        "NATIVE STATUS CATALOGUE COMMIT ACCEPTANCE PASS",
    ):
        require("windows_probe", token, "Missing native status commit evidence: "+token)
    require("release", "NATIVE STATUS CATALOGUE COMMIT ACCEPTANCE PASS", "Missing mandatory native status commit marker")
    for token in (
        "ExecuteBoundButton(presenter, vm.Administration.OpenCreateCommand);",
        "no creation before preview",
        "create preview is non-mutating",
        "exactly one durable person and creation audit",
        "vm.Administration.OpenEditCommand.Execute(row);",
        "no identity edit before preview",
        "edit preview is non-mutating",
        "identity correction preserves stable person id and advances revision once",
        "durable identity history and exactly one correction audit",
        "populated dashboard reflects corrected identity",
    ):
        require("windows_probe", token, "Native personnel write acceptance removed: "+token)
    writes=probe.find("await ProbePersonnelWritesAsync(window, vm, db);")
    if not settings<writes<end:
        problems.append("Personnel write acceptance must follow read-only probes and precede logout")
    marker="NATIVE PROBE CHECKPOINT: personnel create and identity correction durable readback verified"
    require("windows_probe", marker, "Missing personnel write runtime marker")
    require("release", marker, "Release must require personnel write runtime marker")
    require("windows_probe", "TimeSpan.FromSeconds(60)", "Keep independent condition timeout")
    require("windows_probe", "Console.Out.Flush();", "Preserve last runtime stage on failure")
    require("windows_probe", "Require(mutation.HasReceipt && !mutation.HasUnverifiedCommit", "Reject unverified write completion")
    require("release", "$primaryTimeoutMs = if ($env:RUNTIME -eq 'win-x86') { 1200000 } else { 960000 }", "Keep exact architecture-specific primary budget")
    require("release", "$process.WaitForExit($primaryTimeoutMs)", "Keep bounded full native probe")
    require("release", "Native primary process elapsed seconds:", "Record actual primary elapsed time")
    require("release", "Native primary local business-day window:", "Record date-stable primary runner window")
    require("release", "Set-TimeZone -Id $originalPrimaryZone -ErrorAction Stop", "Restore disposable runner timezone")
    primary_section = files["release"].split("if ($env:NATIVE_SCENARIO -eq 'primary') {", 1)[-1].split("elseif ($env:NATIVE_SCENARIO -eq 'bulk')", 1)[0]
    budget = "$primaryTimeoutMs = if ($env:RUNTIME -eq 'win-x86') { 1200000 } else { 960000 }"
    if primary_section.count(budget) != 1 or files["release"].count(budget) != 1:
        problems.append("Architecture-specific watchdog must be confined to primary scenario")
    require("release", "foreach ($log in @($stdout, $stderr))", "Preserve both streams on native timeout")
    require("release", 'throw "Real native WPF probe timed out after $($primaryTimeoutMs / 1000) seconds; see last stage above"', "Timeout must fail Release")
    for token in (
        "await OpenDailyReviewAsync(presenter, vm, initial: true);",
        "initial attendance preview writes no record or audit",
        "exactly one initial attendance and audit",
        "await OpenDailyReviewAsync(presenter, vm, initial: false);",
        "revision preview writes no attendance history or audit",
        "one durable attendance revision and immutable prior status",
        "clock.Hour = 21;",
        "canonical cutoff blocks new approval",
        "cutoff rejection leaves durable attendance unchanged",
        "monthly cell matches durable revised attendance",
    ):
        require("windows_probe", token, "Native attendance write acceptance removed: "+token)
    attendance=probe.find("await ProbeAttendanceWritesAsync(window, vm, db, attendanceClock);")
    if not writes<attendance<end:
        problems.append("Attendance write probe must follow personnel creation and precede logout")
    marker="NATIVE PROBE CHECKPOINT: attendance initial commit, revision, cutoff and monthly readback verified"
    require("windows_probe", marker, "Missing attendance write runtime marker")
    require("release", marker, "Release must require attendance write runtime marker")
    for token in (
        "missing range dates rejected",
        "reversed range dates rejected",
        "native date picker bindings verified",
        "editing range invalidates previous approval",
        "leave previews do not write attendance, ranges or audit",
        "one durable leave range and today-only attendance",
        "permission never inherits prior leave dates",
        "permission preview does not terminate active leave",
        "permission replaces active range while preserving leave history and audits",
        "monthly permission cell matches durable record",
    ):
        require("windows_probe", token, "Bounded attendance acceptance removed: "+token)
    bounded=probe.find("await ProbeBoundedAttendanceAsync(window, vm, db, attendanceClock);")
    if not attendance<bounded<end:
        problems.append("Bounded attendance acceptance must follow daily write and precede logout")
    marker="NATIVE PROBE CHECKPOINT: bounded leave and permission, invalidation and durable range history verified"
    require("windows_probe", marker, "Missing bounded range runtime marker")
    require("release", marker, "Release must require bounded range runtime marker")
    for token in (
        "await vm.RecordGenuineUserActivityAsync();",
        "operator session expired or invalid before ",
        'await RecordProbeOperatorActionAsync(vm, "open daily attendance write");',
        'await RecordProbeOperatorActionAsync(vm, "open after-cutoff review");',
        'await RecordProbeOperatorActionAsync(vm, "open monthly readback after cutoff");',
        'await RecordProbeOperatorActionAsync(vm, "open bounded attendance");',
        'await RecordProbeOperatorActionAsync(vm, "open permission review");',
        'await RecordProbeOperatorActionAsync(vm, "open monthly readback after permission");',
        "monthly canonical read failed: ",
    ):
        require("windows_probe", token, "Native explicit operator activity or fail-fast evidence removed: "+token)
    if probe.count("await vm.RecordGenuineUserActivityAsync();") != 1:
        problems.append("Native probe must use one explicit operator activity helper")
    require("vm", "TimeSpan.FromSeconds(10)", "Production input refresh throttle must remain")
    for token in (
        "new AutoAttendanceService(db, clock)",
        "scheduler.RunPendingAsync()",
        "no automatic preparation before due time",
        "scheduled run preserves reviewed manual attendance",
        "active permission propagated on inclusive range day",
        "automatic attendance uses active permission not ended leave",
        "scheduler restart and replay never duplicate records or ledger",
        "expired permission not carried forward without configured fallback",
        "scheduler preserves original human history and exact automatic audit count",
        "configured fallback applies without reviving expired permission or user session",
        "cross-month scheduler preserves prior month closure",
    ):
        require("windows_probe", token, "Automatic range acceptance removed: "+token)
    scheduled=probe.find("await ProbeScheduledRangesAsync(db);")
    logout_proof=probe.find("one canonical logout audit")
    if not end<logout_proof<scheduled:
        problems.append("Scheduled range fixture must run only after durable logout verification")
    marker="NATIVE PROBE CHECKPOINT: scheduled permission propagation, expiry, replay and fallback verified"
    require("windows_probe", marker, "Missing automatic range runtime marker")
    require("release", marker, "Release must require automatic range runtime marker")
    for token in (
        "bridge.ErrorCode",
        "await SeedFixtureSchedulerWatermarkAsync(db, clock.GetUtcNow());",
        "ex.ErrorCode == BridgeErrorCodes.ClockRollbackSuspected",
        "rollback guard rejects simulated earlier clock without durable mutations",
    ):
        require("windows_probe", token, "Scheduler clock regression evidence removed: "+token)
    clock_tokens = (
        "clock.Hour = 6;",
        "await SeedFixtureSchedulerWatermarkAsync(db, clock.GetUtcNow());",
        "clock.Hour = 5;",
        "ex.ErrorCode == BridgeErrorCodes.ClockRollbackSuspected",
        "rollback guard rejects simulated earlier clock without durable mutations",
        "clock.Hour = 7;",
        "no automatic preparation before due time",
    )
    clock_positions = [probe.find(token) for token in clock_tokens]
    if min(clock_positions)<0 or clock_positions!=sorted(clock_positions):
        problems.append("Scheduler fixture must reject rollback before normal forward clock simulation")
    for token in (
        'startup.Args.SequenceEqual(new[] { "--bulk" }, StringComparer.Ordinal)',
        "await RunBulkAsync(app);",
        '"altamam-native-bulk-probe-"',
        "three real fixture persons",
        "two real grid selections",
        "group preview contains exactly selected identities",
        "group initial preview writes no attendance or audit",
        "group initial exactly two records and audits",
        "mixed prepared and unprepared selection rejected",
        "group revision preview retains selected previous statuses",
        "group revision preview preserves original records",
        "group revision exactly two durable histories and excluded third person",
        "group roster readback retains exact selected identities",
        "bulk logout scrubs selection and revokes durable session",
    ):
        require("windows_probe", token, "Bulk acceptance evidence removed: "+token)
    for token in (
        "-ArgumentList '--bulk'",
        "$process.WaitForExit(1200000)",
        "throw 'Native bulk probe timed out after 1200 seconds'",
        'throw "Native bulk attendance probe failed: $errors"',
    ):
        require("release", token, "Independent bulk gate removed: "+token)
    require("release", "# Packaging only; separate artifact acceptance jobs test the genuine uploads.\n    timeout-minutes: 45", "Package job must accommodate both bounded probes and actual packaging")
    for marker in (
        "NATIVE BULK PROBE PASS: group selection, atomic attendance and durable logout",
        "NATIVE PROBE CHECKPOINT: bulk initial and revision, mixed selection rejection and excluded person verified",
    ):
        require("windows_probe", marker, "Missing bulk runtime marker")
        require("release", marker, "Release must require bulk runtime marker")
    if files["release"].find("-ArgumentList '--bulk'") < files["release"].find("Missing native attendance runtime evidence:"):
        problems.append("Bulk scenario branch must retain existing primary evidence checks")
    # The external-batch and archive-roles partitions return before the
    # shared reports/movements path. Never treat their independent logout
    # as the end of the reports/movements acceptance sequence.
    external_start = probe.find("if (externalBatchOnly)")
    archive_start = probe.find("if (archiveRolesOnly)")
    reports_start = probe.find("if (!movementsOnly)")
    reports_logout = -1
    if not 0 <= external_start < archive_start < reports_start:
        problems.append("Native independent partitions must precede shared reports")
    else:
        external_leg = probe[external_start:archive_start]
        archive_leg = probe[archive_start:reports_start]
        external_tokens = (
            "await ProbeBulkExternalTransferAcceptanceAsync(presenter, bulkVm, db, services, backend.LastIssued!);",
            "await bulkVm.LogoutAsync();",
            "external batch partition durable founder logout and scrubbed attendance",
            "return;",
        )
        external_positions = [external_leg.find(token) for token in external_tokens]
        if min(external_positions) < 0 or external_positions != sorted(external_positions):
            problems.append("External batch must verify its own logout and return before reports")
        archive_tokens = (
            "await ProbeBulkInternalTransferAcceptanceAsync(presenter, bulkVm, db);",
            "await ProbeArchiveRoleSessionAsync(presenter, bulkVm, db, services, backend, operations);",
            "archive partition three durable logouts and scrubbed attendance",
            "return;",
        )
        archive_positions = [archive_leg.find(token) for token in archive_tokens]
        if min(archive_positions) < 0 or archive_positions != sorted(archive_positions):
            problems.append("Archive roles must verify its own logout and return before reports")
        # End at the common logout readback, not an unrelated method later in
        # the source. The first logout within this path must follow all reports.
        reports_end = probe.find("bulk logout scrubs selection and revokes durable session", reports_start)
        if reports_end > reports_start:
            reports_logout = probe.find("await bulkVm.LogoutAsync();", reports_start, reports_end)
        if reports_logout < 0:
            problems.append("Shared reports path requires its own durable logout")
    bulk_tokens = (
        "group initial preview writes no attendance or audit",
        "group initial exactly two records and audits",
        "mixed prepared and unprepared selection rejected",
        "group revision preview preserves original records",
        "group revision exactly two durable histories and excluded third person",
        "await bulkVm.LogoutAsync();",
        "bulk logout scrubs selection and revokes durable session",
    )
    bulk_positions = [reports_logout if token == "await bulkVm.LogoutAsync();" else probe.find(token) for token in bulk_tokens]
    if min(bulk_positions)<0 or bulk_positions!=sorted(bulk_positions):
        problems.append("Bulk initial, mixed rejection, revision and logout ordering violated")
    for token in (
        "await ProbeMonthlyExcelAsync(presenter, bulkVm, db, outputFolder);",
        "isolated export destination outside database folder",
        "Excel cannot write without preview",
        "canonical all-sites Excel preview matches roster and calendar",
        "Excel rejects path traversal filename",
        "Excel preview creates no workbooks or attendance mutations",
        "verified consolidated and per-site Excel receipt",
        "Excel publishes only complete files and preserves prior files",
        "ZipFile.OpenRead(file.FilePath)",
        "exported worksheet preserves RTL",
        "complete monthly Excel day headers",
        "independent XLSX readback matches selected attendance and excluded person",
        "Excel export leaves attendance and revision history unchanged",
        "closing Excel review clears result and approval state",
    ):
        require("windows_probe", token, "Monthly Excel runtime evidence removed: "+token)
    export=probe.find("await ProbeMonthlyExcelAsync(presenter, bulkVm, db, outputFolder);")
    if not probe.find("group roster readback retains exact selected identities")<export<reports_logout:
        problems.append("Excel acceptance must follow verified bulk roster and precede logout")
    marker="NATIVE PROBE CHECKPOINT: monthly Excel preview, safe destination and independent workbook readback verified"
    require("windows_probe", marker, "Missing monthly Excel runtime marker")
    require("release", marker, "Release must require monthly Excel runtime marker")
    for token in (
        "await ProbeIndividualExcelAsync(presenter, bulkVm, db, outputFolder);",
        "isolated individual output destination",
        "individual report resolves exact stable identity and attendance history",
        "individual Excel requires approval",
        "individual Excel preview matches stable identity and directory",
        "individual preview writes no workbook or export audit",
        "individual Excel verified nine-sheet receipt and single-use approval",
        "individual export publishes one complete file and preserves unrelated files",
        "independent individual workbook has nine declared sheets",
        "independent individual workbook has nine worksheet parts",
        "individual XLSX content matches selected identity and excludes other personnel",
        "individual export has exactly one audit and preserves attendance history",
        "individual export review clears approval and receipt",
        "individual report closes and scrubs history",
    ):
        require("windows_probe", token, "Individual Excel evidence removed: "+token)
    for token in (
        "individual report actual RTL controls and export entry",
        "individual report displays exact historical attendance row",
        "individual report actual confirmation enabled after preview",
        "group report actual RTL controls and export entry",
        "group report displays exact approved historical rows",
        "group report actual confirmation enabled after preview",
        "direct group entry displays picker without report or publication",
        "ExecuteBoundButton(presenter, vm.OpenGroupReportEntryCommand)",
        "NATIVE DIRECT GROUP REPORT ENTRY ACCEPTANCE PASS",
        "NATIVE INDIVIDUAL REPORT CONTROL ACCEPTANCE PASS",
        "NATIVE GROUP REPORT CONTROL ACCEPTANCE PASS",
    ):
        require("windows_probe", token, "Missing native report control evidence: "+token)
    for marker in ("NATIVE INDIVIDUAL REPORT CONTROL ACCEPTANCE PASS", "NATIVE GROUP REPORT CONTROL ACCEPTANCE PASS"):
        require("release", marker, "Release must require native report control evidence: "+marker)
    individual=probe.find("await ProbeIndividualExcelAsync(presenter, bulkVm, db, outputFolder);")
    if not export<individual<reports_logout:
        problems.append("Individual export must follow monthly export and precede durable logout")
    marker="NATIVE PROBE CHECKPOINT: individual historical Excel identity, nine sheets and durable audit verified"
    require("windows_probe", marker, "Missing individual Excel runtime marker")
    require("release", marker, "Release must require individual Excel runtime marker")
    for token in (
        "await ProbeGroupExcelAsync(presenter, bulkVm, db, outputFolder);",
        "group report never automatically approves roster",
        "visible group selection alone is not approval",
        "group approval contains exactly selected stable identities",
        "canonical group report includes prepared and unprepared identities without outside totals",
        "group preview verifies approved identities and totals",
        "group selected identity has an enabled bound removal button",
        "group membership removal invalidates old report and Excel approval without publication",
        "group reselecting removed identity requires explicit approval",
        "group reapproval restores exact identities but not stale report",
        "group repeated approval cannot duplicate identity",
        "group fresh report after membership change",
        "group fresh export review after membership change creates no files",
        "changed group period invalidates report and Excel approval",
        "invalidated group preview writes no files",
        "group date-filtered report retains reviewed identities and exact period",
        "group historical filter controls expose canonical choices",
        "group historical status filter revokes old Excel approval",
        "group movement filter preserves approved identities without stale report",
        "group historical filters retain exact dates identities and canonical totals",
        "group filtered Excel review binds exact historical filters and writes nothing",
        "group site filter exposes saved historical site identity",
        "group site change invalidates previous review without changing approved identities",
        "group site scoped report reconciles saved attendance and selected persons",
        "group site scoped Excel preview exactly matches reviewed filters without publication",
        "await ProbeCrossSiteGroupAsync(presenter, bulkVm, db, outputFolder);",
        "cross-site begins with previously loaded original catalogue",
        "site actual RTL catalogue contains canonical definitions",
        "site catalogue displays exact canonical rows",
        "site protected unspecified identity denies rename and retirement",
        "site short name denied",
        "site reserved name denied",
        "site changed name revokes review",
        "site cancelled review preserves definitions history and audit",
        "site closed catalogue scrubs review and rejects stale identity",
        "NATIVE SITE CATALOGUE REVIEW ACCEPTANCE PASS",
        "await ProbeSiteRenameRetirementReviewAsync(presenter, admin, db, secondSite, secondSiteName, false);",
        "await ProbeSiteRenameRetirementReviewAsync(presenter, admin, db, secondSite, secondSiteName, true);",
        "site rename binds selected identity without approval",
        "site rename review exposes stable identity and previous name",
        "site rename drift revokes approval",
        "site retirement exact RTL source and unapproved confirmation",
        "site retirement canonical impact matches exact empty or same-day populated site",
        "site retirement same-day assignment blocks confirmation even with consent",
        "site retirement eligible preview requires explicit bound consent",
        "site retirement withdrawing consent revokes confirmation",
        "site retirement cancellation scrubs identity and approval",
        "site cancelled catalogue rejects stale row",
        "site rename and retirement reviews preserve canonical definitions history assignments attendance and audits",
        "NATIVE SITE RENAME RETIREMENT REVIEW ACCEPTANCE PASS",
        "await RunBulkAsync(app, siteCommitsOnly: true);",
        "await RunBulkAsync(app, rosterCommitsOnly: true);",
        "await RunBulkAsync(app, importPreviewOnly: true);",
        "if (importPreviewOnly)",
        "await ProbeNativeImportPreviewAsync(presenter, bulkVm, db);",
        "await RunBulkAsync(app, importPreviewOnly: true, importCommit: true);",
        "await RunBulkAsync(app, importPreviewOnly: true, importCommit: true, importIssuesExport: true);",
        "await RunBulkAsync(app, rosterExportRoute: true);",
        "await RunBulkAsync(app, rosterExportRoute: true, rosterExportCancel: true);",
        "await ProbeRosterExportCancelAsync(presenter, bulkVm, db, outputFolder);",
        "await RunBulkAsync(app, accountReviewOnly: true);",
        "await ProbeAccountCreateReviewAsync(presenter, bulkVm, db);",
        "await RunBulkAsync(app, accountReviewOnly: true, accountCommit: true);",
        "await ProbeAccountCreateReviewAsync(presenter, bulkVm, db, accountPassword);",
        "await RunBulkAsync(app, accountRolesOnly: true);",
        "await ProbeAccountRolesAsync(presenter, bulkVm, db, services, backend, outputFolder);",
        "await RunBulkAsync(app, accountPasswordOnly: true);",
        "await ProbeAccountPasswordAsync(presenter, bulkVm, db, services, backend, secret);",
        "await RunBulkAsync(app, accountLifecycleOnly: true);",
        "await ProbeAccountLifecycleAsync(presenter, bulkVm, db, services, backend, secret);",
        "account eligibility real competing active account",
        "account eligibility competing account rejects native reactivation",
        "account eligibility rejection preserves all durable counts",
        "account eligibility refreshed original still disabled",
        "account eligibility denied original login after rejection",
        "account eligibility competing account remains usable",
        "account eligibility final session revoked",
        "inactive roster eligibility separation suspends all linked accounts",
        "inactive roster eligibility canonical creation denied",
        "inactive roster eligibility canonical reactivation denied",
        "inactive roster eligibility active search positive control",
        "inactive roster eligibility native search excludes separated person",
        "inactive roster eligibility native reactivation denied",
        "inactive roster eligibility rejected mutations preserve durable evidence",
        "inactive roster eligibility both suspended credentials denied",
        "NATIVE INACTIVE ROSTER ACCOUNT ELIGIBILITY PASS",
        "account lifecycle founder protected",
        "account lifecycle actual row action requires explicit preview",
        "account lifecycle non-password actions hide password controls",
        "account lifecycle canceled deactivate writes nothing",
        "account lifecycle verified exact state transition receipt",
        "account lifecycle refreshed state rejects stale rows and clears review",
        "account lifecycle deactivation preserves account and prior session revocation",
        "account lifecycle disabled row permits only reactivation",
        "account lifecycle disabled account login denied",
        "account lifecycle missing reason denied",
        "account lifecycle changed reason revokes approval without writes",
        "account lifecycle changed reason explicitly reviewed",
        "account lifecycle exact two state commits preserve identity credentials history and revoked session",
        "account lifecycle reactivated account accepts original credentials and role",
        "account lifecycle reactivation issues fresh session only",
        "account lifecycle durable final logout and scrub",
        "NATIVE ACCOUNT LIFECYCLE ACCEPTANCE PASS",
        "NATIVE ACCOUNT LIFECYCLE PROBE PASS: explicit deactivate reactivate and durable login",
        "account password original credentials authenticate",
        "account password founder self modification denied",
        "account password stale row rejected",
        "account password real row action and explicit preview required",
        "account password exact reviewed identity and revision",
        "account password actual WPF confirm",
        "account password mismatch denies rotation without writes",
        "account password verified receipt and cleared secrets",
        "account password credential hash and salt rotate without identity change",
        "account password exactly one rotation audit receipt and prior session remains revoked",
        "account password refreshed grid rejects old revision and clears review",
        "account password old credentials denied after rotation",
        "account password new credentials authenticate with unchanged role",
        "account password final logout durable and review scrubbed",
        "NATIVE ACCOUNT PASSWORD ACCEPTANCE PASS",
        "NATIVE ACCOUNT PASSWORD PROBE PASS: credential rotation and identity preservation",
        "account roles exact permitted role choices",
        "account roles rejects ordinary-admin elevation in native review",
        "account roles canonical service denies escalation without writes",
        "account roles verified native creation receipt and cleared passwords",
        "account roles real ordinary-admin login",
        "account roles ordinary admin cannot discover founder or own account",
        "account roles founder search remains hidden",
        "account roles ordinary catalogue exposes only created supervisor",
        "account roles durable supervisor attribution",
        "account roles durable ordinary-admin attribution",
        "account roles exactly two account commits and no attendance mutation",
        "account roles durable logout and account state scrub",
        "account roles created supervisor cannot manage users",
        "account roles three canonical logouts",
        "audit roles ordinary admin edit hide and history authorized",
        "audit roles ordinary admin real verified hide commit:",
        "audit roles ordinary admin exactly one durable overlay audit and receipt",
        "audit roles ordinary admin reads intact hidden evidence",
        "audit roles ordinary admin reads attributed history",
        "audit roles logout scrubs privileged history and hidden scope",
        "audit roles supervisor cannot discover hidden event or reuse privileged row",
        "audit roles supervisor forced hidden scope denied",
        "audit roles supervisor visible detail read only without privileged buttons",
        "audit roles supervisor canonical service denies edit hide history and hidden query",
        "audit roles supervisor denied operations preserve durable evidence",
        "NATIVE AUDIT ROLE BOUNDARIES ACCEPTANCE PASS",
        "NATIVE SETTINGS ROLE BOUNDARIES ACCEPTANCE PASS",
        "NATIVE ATTENDANCE CLOCK COMMITS ACCEPTANCE PASS",
        "NATIVE DEFAULT STATUS COMMIT ACCEPTANCE PASS",
        "NATIVE BACKUP SCHEDULE COMMIT ACCEPTANCE PASS",
        "NATIVE MONTHLY EXPORT SCHEDULE COMMIT ACCEPTANCE PASS",
        "monthly schedule unchanged review denied",
        "monthly schedule invalid clock denied",
        "monthly schedule stale folder selection denied",
        "monthly schedule enable without directory denied",
        "monthly schedule current folder selection single use",
        "monthly schedule toggle revokes approval",
        "monthly schedule preview and cancel preserve durable state and files",
        "monthly schedule exact independent SQLCipher settings audit receipt and files",
        "monthly schedule canonical refresh preserves backup and attendance settings",
        "monthly schedule canonical supervisor write denied",
        "backup schedule invalid clock denied",
        "backup schedule invalid retention denied",
        "backup schedule excessive retention denied",
        "backup schedule enable requires available directory",
        "backup schedule retention edit revokes approval",
        "backup schedule preview and cancel preserve durable state",
        "backup schedule exact independent SQLCipher rows audit and receipt",
        "backup schedule canonical refresh preserves unrelated settings and last success",
        "backup schedule canonical supervisor write denied",
        "default status bound catalogue excludes ranged choices",
        "default status forged choice denied",
        "default status explicit canonical preview",
        "default status selection revokes approval",
        "default status preview and cancellation preserve durable state",
        "default status verified receipt preserves clocks:",
        "default status exact independent SQLCipher row audit and receipt",
        "default status canonical refresh clears review",
        "default status canonical supervisor write denied",
        "clock commit rejects invalid time",
        "clock commit editing revokes approval",
        "clock commit preview performs no durable write",
        "clock commit cancel preserves durable state",
        "clock commit verified receipt and no repeat:",
        "clock commit exact independent SQLCipher row audit and receipt",
        "clock commit refreshed canonical settings and cleared review",
        "clock commit canonical supervisor write denied",
        "settings roles canonical identity and restricted recovery",
        "settings roles administrative clock and backup schedule gate",
        "settings roles supervisor privileged commands denied",
        "settings roles direct supervisor attempts open no review",
        "settings roles reads and denied attempts preserve durable state",
        "settings roles leaving route scrubs role-bound snapshot",
        "NATIVE ORDINARY ADMIN ACCOUNT ACCEPTANCE PASS",
        "NATIVE ACCOUNT ROLES PROBE PASS: constrained creation and durable logout",
        "account commit fresh explicit review",
        "account commit actual confirm button",
        "account commit mismatched password rejected without writes",
        "account commit verified receipt and password controls scrubbed",
        "account commit independent durable user identity",
        "account commit immutable role history",
        "account commit exactly one audit receipt and no roster mutation",
        "account commit canonical refreshed grid and scrubbed review",
        "account commit real supervisor credentials and user-management denial",
        "account commit supervisor durable logout",
        "NATIVE ACCOUNT CREATE COMMIT ACCEPTANCE PASS",
        "NATIVE ACCOUNT COMMIT PROBE PASS: real credentials role denial and durable logout",
        "account review protects founder identity",
        "account review empty search rejects stale row",
        "account review excludes founding role",
        "account review exact active person search",
        "account review exact native creation intent",
        "account review changed metadata revokes approval",
        "account review canceled without durable business writes",
        "account review durable logout scrubs identities",
        "NATIVE ACCOUNT CREATE REVIEW ACCEPTANCE PASS",
        "NATIVE ACCOUNT REVIEW PROBE PASS: founder protection and durable logout",
        "roster cancel native stop command revokes preview and denies false success",
        "stopObserved = true;",
        "NATIVE EXPORT STOP: observed=",
        "roster cancel real writer stops after first workbook publication",
        "roster cancel preserves prior bytes and leaves no new or partial files",
        "roster cancel collision denies result and requires fresh review",
        "roster cancel fresh explicit review recovers with complete workbook set",
        "roster cancel preserves durable table",
        "roster cancel preserves global output preference",
        "roster cancel close scrubs all result state",
        "NATIVE ROSTER EXPORT CANCEL ROLLBACK ACCEPTANCE PASS",
        "NATIVE ROSTER EXPORT CANCEL PROBE PASS: rollback no-clobber and durable logout",
        "await ProbeRosterExportRouteAsync(presenter, bulkVm, db, outputFolder);",
        "roster export route durable logout scrubs scope",
        "roster export administration actual bound entry does not preview or write",
        "roster export exact bound search",
        "roster export reviewed scope matches canonical filter",
        "roster export reports entry retains scope without automatic export",
        "roster export fresh filtered preview",
        "roster export destination and filename review is nonmutating",
        "roster export single scoped verified result and completed progress",
        "roster export actual result grid matches verified files",
        "roster export scoped XLSX excludes all other identities",
        "roster export preserves attendance prior files and global output preference",
        "roster export close scrubs verified file result",
        "NATIVE ROSTER EXPORT ROUTE ACCEPTANCE PASS",
        "NATIVE ROSTER EXPORT ROUTE PROBE PASS: scoped workbook and durable logout",
        "await ProbeNativeImportCommitAsync(presenter, bulkVm, db, outputFolder);",
        "await ProbeNativeImportIssuesExportAsync(presenter, vm, db, issuesOutputFolder);",
        "import issues bound export denied without explicit approval",
        "import issues denied export creates no file",
        "import issues approval alone does not write",
        "import issues verified exact batch workbook receipt",
        "import issues RTL workbook contains only literal rejected data",
        "import issues workbook exact durable rejection and headers",
        "import issues repeat denied and prior files preserved without partial output",
        "import issues export preserves durable table",
        "NATIVE IMPORT ISSUES XLSX ACCEPTANCE PASS",
        "NATIVE IMPORT ISSUES EXPORT PROBE PASS: saved evidence workbook and durable logout",
        "await ProbeNativeImportCommitAsync(presenter, bulkVm, db);",
        "native import commit exact additive all-sheet review",
        "native import commit denied before approval",
        "native import commit new site approval mandatory",
        "native import commit approval is nonmutating",
        "native import commit verified receipt and duplicate confirmation denied",
        "native import commit exact people sites batch issues receipts and audit",
        "native import commit preserves existing identity assignment attendance and values",
        "native import outcome exact durable rejection and export requires separate approval",
        "native import outcome renders exact saved rejected row",
        "native import outcome refresh rejects stale selection and clears export approval",
        "native import outcome read-only and close scrubs history",
        "NATIVE EXCEL IMPORT COMMIT OUTCOME ACCEPTANCE PASS",
        "NATIVE IMPORT COMMIT PROBE PASS: encrypted additive commit history and durable logout",
        "import preview durable logout scrubs review",
        "native import opens RTL with first-sheet default and no approval",
        "native import first sheet rejects existing identity and shows accepted row",
        "native import bound grids show complete accepted and rejected rows",
        "native import explicit new-site approval required",
        "native import worksheet scope invalidates review approvals and stale picker",
        "native import all sheets requires fresh complete review",
        "native import cancellation scrubs workbook review",
        "native import preview preserves durable table",
        "NATIVE EXCEL IMPORT PREVIEW ACCEPTANCE PASS",
        "NATIVE IMPORT PREVIEW PROBE PASS: encrypted additive review and durable logout",
        "await RunBulkAsync(app, rosterCommitsOnly: true, populatedRoster: true);",
        "await ProbeRosterColumnCommitsAsync(presenter, bulkVm, db, populated: true);",
        "populated roster fixture inserts exactly two nonempty values",
        "populated roster refresh reads exact stored count and rejects stale empty row",
        "populated roster actual bound type editor is disabled",
        "populated roster direct type change rejected without mutation",
        "populated roster preserves both original values after rename and retirement",
        "NATIVE POPULATED ROSTER VALUES ACCEPTANCE PASS",
        "NATIVE POPULATED ROSTER PROBE PASS: preserved values and durable logout",
        "if (rosterCommitsOnly)",
        "await ProbeRosterColumnCommitsAsync(presenter, bulkVm, db);",
        "roster commits logout revokes session and scrubs layout",
        "roster commit requires explicit review",
        "roster commit preview is nonmutating",
        "roster commit verified receipt and exactly one audit and receipt",
        "roster commit create persists exactly one custom definition",
        "roster commit rename preserves identity and rejects stale row",
        "roster commit retirement retains historical identity without deletion",
        "roster commit preserves attendance values and protected definitions with exact operation audits",
        "NATIVE ROSTER COLUMN COMMITS ACCEPTANCE PASS",
        "NATIVE ROSTER COMMITS PROBE PASS: independent encrypted roster layout and durable logout",
        "if (siteCommitsOnly)",
        "site commits starts with unrelated retained search",
        "site commit exact search replaces retained filter and finds original identity",
        "site commits logout revokes session and scrubs directory",
        "NATIVE SITE COMMITS PROBE PASS: independent encrypted site history and durable logout",
        "await ProbeSiteCommitsAsync(presenter, bulkVm, db, backend.LastIssued!.UserId);",
        "await ProbeRosterLayoutReviewAsync(presenter, bulkVm, db);",
        "roster layout exact RTL canonical catalogue",
        "roster layout displays exact canonical rows",
        "roster layout protected identity denies mutation",
        "roster layout direct protected mutation denied",
        "roster layout valid draft awaits explicit review",
        "roster layout reviewed draft permits confirmation",
        "roster layout caption change invalidates review",
        "roster layout cancellation scrubs draft",
        "roster layout close rejects stale row",
        "roster layout review preserves definitions values and audit",
        "NATIVE ROSTER LAYOUT REVIEW ACCEPTANCE PASS",
        "site commit fixture has prior dated historical attendance",
        "site actual rename review has no audit before confirmation",
        "site actual rename receipt preserves stable identity",
        "site rename durable history intervals and assignment preservation",
        "site actual rename refresh denies stale row",
        "site actual retirement preview exact prior assignment and no writes",
        "site actual retirement requires bound consent",
        "site actual retirement verified atomic receipt",
        "site retirement durable dated reassignment and exact audits",
        "site retirement refresh clears receipt and stale commands",
        "site retirement parent refresh closes and scrubs catalogue",
        "site retirement reopened catalogue has exactly one historical row",
        "site retirement reopened catalogue closes cleanly",
        "site retirement parent refresh verified; reopen catalogue",
        "site retirement refreshed inactive historical identity remains visible",
        "site retirement former site excludes reassigned active person",
        "site retirement refreshed destination shows exactly one reassigned active identity",
        "site actual commits preserve complete attendance identity and revision snapshots",
        "NATIVE SITE RENAME RETIREMENT COMMIT ACCEPTANCE PASS",
        "cross-site catalogue review creates no site before confirmation",
        "cross-site canonical site creation receipt verified",
        "cross-site site and historical name independently verified",
        "cross-site committed catalogue refresh exposes new exact site identity in same session",
        "cross-site fixture verifies durable second-site assignment",
        "cross-site second-site attendance committed canonically",
        "cross-site saved records prove two populated historical sites",
        "cross-site unfiltered report reconciles both sites and excludes other persons",
        "cross-site switching filter invalidates previous report and Excel approval",
        "cross-site each filter excludes the other populated site without removing group members",
        "cross-site Excel preview binds each selected site without writing",
        "cross-site reads and previews preserve durable records audits and prior files",
        "await ProbeGroupMovementAsync(presenter, bulkVm, db, outputFolder);",
        "movement fixture starts from explicit authorized source and no prior movements",
        "movement canonical preview verifies exact person and sites without writing",
        "movement canonical internal transfer receipt is single-use",
        "movement independent SQLCipher readback preserves attendance and confirms new assignment",
        "movement unfiltered report reconciles actual transfer and distinct attendance",
        "movement populated type change revokes stale report and Excel review",
        "movement populated internal and absent external filters reconcile exact selected identities",
        "movement Excel preview matches positive and zero filtered movement totals without publication",
        "movement report and previews preserve durable movement attendance audit and prior files",
        "await ProbeGroupExternalMovementAsync(presenter, bulkVm, db, outputFolder);",
        "external movement fixture retains prior internal movement and explicit source",
        "external movement preview verifies exact identity and destination without writing",
        "external movement receipt verifies one canonical transfer",
        "external movement durable readback proves inactive identity and preserved historical attendance",
        "external movement group explicitly selects inactive and internal transfer identities",
        "external movement unfiltered report reconciles both real movements and historical attendance",
        "external movement filter switch invalidates stale review",
        "external movement type filters distinguish two populated movement types",
        "external movement Excel previews reconcile both populated types without publication",
        "external movement reports preserve durable history audits and prior files",
        "date boundary fixture verifies both persisted movements on receipt date",
        "date boundary edit invalidates prior report and review without changing membership",
        "date boundary report reconciles inclusive and excluded persisted facts",
        "date boundary Excel preview matches exact positive period without publication",
        "date boundary reversed and impossible dates reject report and export",
        "date boundary clear restores full canonical totals without stale approval",
        "date boundary clear leaves Excel modal already closed",
        "external movement previews preserve audit history before boundary activity",
        "await ProbeGroupSeparationAsync(presenter, bulkVm, db, outputFolder);",
        "separation fixture uses active identity with two unrelated movements",
        "separation preview verifies exact identity reason and no movement before confirmation",
        "separation canonical receipt confirms one non-deleting transition",
        "separation SQLCipher readback confirms movement inactive person closed assignment and audit",
        "return preview identifies separated same-day person and requires identity acknowledgement",
        "return same-day request cannot reactivate identity or create movement",
        "separation group unfiltered totals retain separated historical person",
        "separation filter change invalidates report and export approval",
        "separation and absent return type filters reconcile actual historical movement",
        "separation Excel preview reconciles actual separation and rejected return",
        "separation report preserves durable movements attendance audits and prior files",
        "await RunArchivedReturnAsync(app);",
        "response.Data is not System.Text.Json.Nodes.JsonObject data",
        "!value.TryGetValue<string>(out var text) || string.IsNullOrWhiteSpace(text)",
        "RequiredReturnFixtureText(created, \"personId\", \"historical person creation\")",
        "RequiredReturnFixtureText(attendancePreview, \"previewToken\", \"historical attendance preview\")",
        "RequiredReturnFixtureText(separationPreview, \"previewToken\", \"historical separation preview\")",
        "return fixture canonical prior attendance committed",
        "return fixture canonical prior separation committed",
        "return fixture independent prior movement attendance and closed assignment readback",
        "return preview matches earlier exit and cannot write before identity acknowledgement",
        "return canonical current-day receipt preserves original identity and is single-use",
        "return independent SQLCipher readback verifies same person assignments movements attendance and one audit",
        "return historical report reconciles prior separation and successful return on same identity",
        "return and separation filters each include one real movement",
        "return positive Excel previews reconcile both movement types without writing",
        "return group reads and previews preserve durable records and audit",
        "return isolated probe verifies durable logout",
        "await ProbeEmptyGroupWorkbookAsync(presenter, vm, db, outputFolder, originalId, priorDate);",
        "empty period begins with real prior populated approval",
        "empty period edit revokes populated approval and preserves original identity",
        "empty period canonical report retains person but invents no historical records",
        "empty period fresh Excel approval matches zero facts and writes nothing",
        "empty period Excel receipt proves four sheets zero facts and single-use approval",
        "empty period workbook publication preserves existing file and leaves no partial",
        "empty period independent workbook declares exact four sheets",
        "empty period independent sheet readback proves date metadata RTL and no fabricated detail rows",
        "empty period independent person sheet preserves identity with explicit zero totals",
        "empty period export preserves SQLCipher person attendance movement and adds one audit",
        "empty period close clears report approval and receipt",
        "await ProbeMultiPageGroupAsync(presenter, vm, db, outputFolder, actor.UserId);",
        "paging fixture has 102 genuine encrypted roster records with 101 synthetic identities",
        "paging begins unapproved with genuine first-page navigation",
        "paging highlighting alone does not approve first-page identity",
        "paging next page preserves approved identity but revokes old report and Excel approval",
        "paging two distinct page identities approved in exact order",
        "paging return to first page preserves both approved identities",
        "paging repeated approval across refreshed page cannot duplicate identity",
        "paging first page matches all 100 independently expected sorted synthetic identities",
        "paging second page contains expected synthetic boundary identity and original return fixture",
        "paging first identity exists exactly once on refreshed first page",
        "paging canonical report excludes all 100 nonselected people",
        "paging fresh Excel preview uses exactly the two approved page identities",
        "paging removal of off-page identity invalidates prior export",
        "paging report preview and close preserve all existing durable records and workbook hashes",
        "group audit verifies real actor and immutable previous event hash",
        "group audit reconciles actual workbook hash and approved counters without personal contents",
        "group audit preview writes neither file nor audit",
        "group failed audit removes new workbook preserves prior files and consumes approval",
        "CREATE TRIGGER ProbeRejectGroupExportAudit BEFORE INSERT ON AuditEvents",
        "group destination drift rejects stale confirmation before any new file or audit",
        "group destination changed folder requires a distinct fresh approval fingerprint",
        "group destination regression preserves prior workbook hashes and audit ledger",
        "junction fixture proves actual Windows reparse redirection",
        "output policy rejects direct junction and junction ancestor before probing writes",
        "group junction preview refuses redirected destination without file or audit",
        "junction cleanup preserves target sentinel",
        "junction regression preserves prior exports and audit ledger",
        "fresh filtered group preview creates no files",
        "group Excel verified four-sheet receipt and single-use review",
        "group Excel preserves every prior file and publishes no partial",
        "independent group workbook has four declared sheets",
        "independent group workbook has four worksheet parts",
        "group XLSX includes selected identities and excludes unrelated person",
        "group export preserves attendance and records exactly one new audit",
        "closing group report scrubs selected identities and export evidence",
    ):
        require("windows_probe", token, "Group Excel evidence removed: "+token)
    require("group_view", "عند إتاحة التنقل بين الصفحات، أضف المحددين صراحة من كل صفحة؛ الحد الأقصى 100 فرد.", "Group picker instructions must describe explicit cross-page approval")
    group_export=probe.find("await ProbeGroupExcelAsync(presenter, bulkVm, db, outputFolder);")
    if not individual<group_export<reports_logout:
        problems.append("Group export must follow individual export and precede durable logout")
    marker="NATIVE PROBE CHECKPOINT: group historical Excel selection, filter invalidation and four sheets verified"
    require("windows_probe", marker, "Missing group Excel runtime marker")
    require("release", marker, "Release must require group Excel runtime marker")
    marker="NATIVE PROBE CHECKPOINT: group historical status and movement filters verified"
    require("windows_probe", marker, "Missing historical group filter runtime marker")
    require("release", marker, "Release must require historical group filter runtime marker")
    marker="NATIVE PROBE CHECKPOINT: group historical site filter verified"
    require("windows_probe", marker, "Missing historical group site runtime marker")
    require("release", marker, "Release must require historical group site runtime marker")
    admin_source=files["admin_vm"]
    site_hook=admin_source.split("SiteCatalog.CommittedAndClosed += () =>",1)
    if len(site_hook)!=2:
        problems.append("Missing verified site catalogue close handler")
    else:
        handler=site_hook[1].split("};",1)[0]
        if "_catalogueLoaded = false;" not in handler or "_ = RefreshAsync();" not in handler or handler.index("_catalogueLoaded = false;")>handler.index("_ = RefreshAsync();"):
            problems.append("Verified site mutation must invalidate cached catalogue before directory refresh")
    cross_site=probe.find("await ProbeCrossSiteGroupAsync(presenter, bulkVm, db, outputFolder);")
    if not group_export<cross_site<reports_logout:
        problems.append("Cross-site scenario must follow original group acceptance and precede logout")
    marker="NATIVE PROBE CHECKPOINT: populated cross-site group exclusion and Excel previews verified"
    require("windows_probe", marker, "Missing populated cross-site runtime marker")
    require("release", marker, "Release must require populated cross-site runtime marker")
    movement_probe=probe.find("await ProbeGroupMovementAsync(presenter, bulkVm, db, outputFolder);")
    if not cross_site<movement_probe<reports_logout:
        problems.append("Populated movement must follow cross-site acceptance and precede logout")
    marker="NATIVE PROBE CHECKPOINT: populated internal movement report and Excel type filters verified"
    require("windows_probe", marker, "Missing populated movement runtime marker")
    require("release", marker, "Release must require populated movement runtime marker")
    external_probe=probe.find("await ProbeGroupExternalMovementAsync(presenter, bulkVm, db, outputFolder);")
    if not movement_probe<external_probe<reports_logout:
        problems.append("External movement must follow internal movement acceptance and precede logout")
    marker="NATIVE PROBE CHECKPOINT: populated external and internal group movement filters verified"
    require("windows_probe", marker, "Missing populated external movement runtime marker")
    require("release", marker, "Release must require populated external movement runtime marker")
    marker="NATIVE PROBE CHECKPOINT: historical group date boundaries and invalid period rejection verified"
    # The date-boundary teardown must not dispatch a close against the modal
    # already closed by date invalidation and ClearFiltersCommand.
    clear_end = probe.find("date boundary clear restores full canonical totals without stale approval")
    group_close = probe.find("ExecuteBoundButton(presenter, group.CloseCommand);", clear_end)
    if not 0 <= clear_end < group_close or "ExecuteBoundButton(presenter, excel.CloseCommand);" in probe[clear_end:group_close]:
        problems.append("Date boundary teardown must close only the group after filters cleared Excel")
    require("windows_probe", marker, "Missing historical group date boundary runtime marker")
    require("release", marker, "Release must require historical group date boundary runtime marker")
    separation_probe=probe.find("await ProbeGroupSeparationAsync(presenter, bulkVm, db, outputFolder);")
    if not external_probe<separation_probe<reports_logout:
        problems.append("Separation must follow external movement and precede logout")
    marker="NATIVE PROBE CHECKPOINT: populated separation and same-day return rejection verified"
    require("windows_probe", marker, "Missing populated separation runtime marker")
    require("release", marker, "Release must require populated separation runtime marker")
    for token in (
        "await ProbeReturnArchivePaginationAsync(presenter, vm, db, originalId, actor.UserId);",
        "return archive begins with genuine separation and return",
        "return archive all filter includes genuine return but excludes separation",
        "return archive actual details preserve canonical return identity and actor",
        "movement archive synthetic fifty distinct read-only paging rows",
        "movement archive independent expected 51 rows without separation",
        "movement archive pagination exact first fifty and next enabled",
        "movement archive pagination exact second page no duplicate or stale row",
        "movement archive pagination previous restores exact ordered first page",
        "movement archive return filter resets pagination to genuine return",
        "movement archive external filter exact fifty boundary",
        "movement archive number search resets page and returns original return",
        "movement archive pagination close and read-only durable invariants",
        "NATIVE RETURN MOVEMENT ARCHIVE PAGINATION ACCEPTANCE PASS",
    ):
        require("windows_probe", token, "Missing return archive pagination evidence: "+token)
    for token in (
        "separation actual RTL review binds exact identity and mandatory reason",
        "separation blank reason denied",
        "separation short reason denied",
        "separation oversized reason denied",
        "separation fresh preview starts mandatory safety delay",
        "separation early direct confirmation cannot dispatch",
        "separation actual confirmation enabled only after safety delay",
        "separation close scrubs review and rejects inactive or stale identity",
        "await ProbeHistoricalSeparationArchiveAsync(presenter, vm, db, originalId, actor.UserId, priorDate);",
        "separation archive actual RTL immutable grid excludes return movement",
        "separation archive retains historical identity reason date and actor after return",
        "separation archive actual bound detail matches original historical row",
        "separation archive detail close clears historical evidence",
        "separation archive exact number search rejects stale row",
        "separation archive read-only history and close preserve active returned identity",
        "NATIVE SEPARATION REVIEW ACCEPTANCE PASS",
        "NATIVE HISTORICAL SEPARATION ARCHIVE ACCEPTANCE PASS",
    ):
        require("windows_probe", token, "Missing separation review/history evidence: "+token)
    for token in (
        "return actual RTL review shows historical identity and requires explicit destination",
        "return unknown destination denied",
        "return actual destination selection enables preview only",
        "return withdrawing identity acknowledgement revokes approval",
        "return actual confirm enabled only with explicit identity acknowledgement",
        "return completed review scrubs identity and rejects stale or active rows",
        "separation and return supervisor commands denied in actual session",
        "separation and return denied commands leave review closed",
        "NATIVE ARCHIVED RETURN REVIEW ACCEPTANCE PASS",
        "NATIVE SEPARATION RETURN SUPERVISOR ROLE ACCEPTANCE PASS",
    ):
        require("windows_probe", token, "Missing return review and role evidence: "+token)
    for return_marker in ("NATIVE PROBE CHECKPOINT: successful historical archived return and group movement filters verified", "NATIVE RETURN PROBE PASS: original identity and historical records", "NATIVE RETURN MOVEMENT ARCHIVE PAGINATION ACCEPTANCE PASS", "NATIVE HISTORICAL SEPARATION ARCHIVE ACCEPTANCE PASS", "NATIVE ARCHIVED RETURN REVIEW ACCEPTANCE PASS"):
        require("windows_probe", return_marker, "Missing isolated return runtime marker")
        require("release", return_marker, "Release must require isolated return runtime marker")
    require("release", "-ArgumentList '--return'", "Missing independent return probe process")
    require("release", "$process.WaitForExit(780000)", "Keep isolated return probe bounded")
    require("release", "Native isolated return probe timed out after 780 seconds; see last stage above", "Missing return timeout diagnostics")
    require("windows_probe", "private static async Task<bool> CountsMatchAsync(", "Missing independent grouped readback")
    require("windows_probe", "command.CommandText = check.Sql;", "Grouped readback must execute each SQL check")
    require("windows_probe", "if (actual != check.Expected)", "Grouped readback must compare each expected value")
    require("windows_probe", "matched = false;", "Grouped readback must reject mismatches")
    grouped_region = probe.split("private static async Task RunArchivedReturnAsync", 1)[-1].split("// Fixture plumbing only:", 1)[0]
    if grouped_region.count("await CountsMatchAsync(db,") != 6:
        problems.append("Return scenario must retain all six grouped readbacks")
    # The primary/bulk optimization preserves every original SQL assertion,
    # not just the existence of the shared helper. Scope each scenario.
    primary_region, _, remainder = probe.partition("private static async Task RunBulkAsync")
    bulk_region, _, _ = remainder.partition("private static async Task RunArchivedReturnAsync")
    for region, groups, checks, label in (
        (primary_region, 30, 99, "primary"),
        (bulk_region, 113, 426, "bulk"),
    ):
        if region.count("await CountsMatchAsync(db,") != groups:
            problems.append(f"{label}: grouped readback count changed")
        # A tuple starts independently, not immediately after a method name.
        # CountForStatusAsync(sql, createdId) is a parameterized scalar call,
        # not a (sql, expected_count) tuple in CountsMatchAsync.
        if len(re.findall(r'(?<!\w)\("SELECT COUNT\(\*\)[^"\n]*", (?:\d+|[A-Za-z_]\w*(?: \+ \d+)?)\)', region)) != checks:
            problems.append(f"{label}: grouped SQL assertion count changed")
    # Include interpolated SQL in the preserved grouped readback inventory.
    for region, checks, label in ((primary_region, 105, "primary"), (bulk_region, 458, "bulk")):
        if len(re.findall(r'(?<!\w)\(\$?"SELECT COUNT\(\*\)[^"\n]*", (?:\d+|[A-Za-z_]\w*(?: \+ \d+)?)\)', region)) != checks:
            problems.append(f"{label}: total grouped SQL assertion count changed")
    # Preserve all account-role baseline queries after grouping adjacent reads.
    account_roles_region = probe.split("private static async Task ProbeAccountRolesAsync", 1)[-1].split('Console.WriteLine("NATIVE MONTHLY EXPORT SCHEDULE COMMIT ACCEPTANCE PASS")', 1)[0]
    baseline_calls = re.findall(r'await ReadProbeCountsAsync\(db,\s*(.*?)\);', account_roles_region, re.S)
    if len(baseline_calls) != 9 or sum(call.count('"SELECT COUNT(*)') for call in baseline_calls) != 32:
        problems.append("Account roles: grouped baseline query inventory changed")
    require("windows_probe", "counts[i] = Convert.ToInt64(await command.ExecuteScalarAsync());", "Independent baseline readback removed")
    status_region = primary_region.split("private static async Task ProbeStatusCatalogueCommitsAsync", 1)[-1].split("private static async Task ProbePersonnelWritesAsync", 1)[0]
    # Keep independent scalar checks mandatory without counting them as grouped tuples.
    status_checks = re.findall(r'await CountForStatusAsync\("(SELECT COUNT\(\*\)[^"\n]*\$id[^"\n]*)", (createdId|original\.StatusId|protectedRow\.StatusId)\) == ([01])\b', status_region)
    if (len(status_checks) != 13 or len(set(status_checks)) != 13 or
        sorted((identity, expected) for _, identity, expected in status_checks) !=
        sorted([("createdId", "1")] * 6 + [("original.StatusId", "1")] * 5 +
               [("protectedRow.StatusId", "1"), ("protectedRow.StatusId", "0")])):
        problems.append("Status catalogue: parameterized durable SQL assertion count or expected value changed")
    for token in (
        'command.Parameters.AddWithValue("$id", id);',
        "return Convert.ToInt64(await command.ExecuteScalarAsync());",
        'await SnapshotAsync("SELECT * FROM AttendanceRecords ORDER BY rowid;") == attendance',
        'await SnapshotAsync("SELECT * FROM AttendanceRevisions ORDER BY rowid;") == revisions',
    ):
        if token not in status_region:
            problems.append("Status catalogue: missing independent readback: " + token)
    if "useConnectionPooling: false" not in grouped_region:
        problems.append("Return scenario must retain independent nonpooled SQLCipher readback")
    if "return matched;" not in probe:
        problems.append("Grouped readback must return actual comparison result")
    if files["release"].find("-ArgumentList '--return'") < files["release"].find('throw "Native bulk attendance probe failed: $errors"'):
        problems.append("Return scenario branch must retain existing bulk evidence checks")
    require("crash_probe", "await KillAtBoundaryAsync(root,key,\"writing\",opposite);", "Native crash acceptance evidence missing")
    require("crash_probe", "await KillAtBoundaryAsync(root,key,\"published\",opposite);", "Native crash acceptance evidence missing")
    require("crash_probe", "child.Kill(entireProcessTree:true);", "Native crash acceptance evidence missing")
    require("crash_probe", "await child.WaitForExitAsync(timeout.Token);", "Native crash acceptance evidence missing")
    require("crash_probe", "if(line==Ready+stage){ready=true;break;}", "Native crash acceptance evidence missing")
    require("crash_probe", "await service.ExportAuditedAsync(Request(),fingerprint,Resolve,CancellationToken.None);", "Native crash acceptance evidence missing")
    require("crash_probe", "await Task.Delay(Timeout.Infinite,ct);", "Native crash acceptance evidence missing")
    require("crash_probe", "await VerifyContendersBlockedAsync(root,key,child,timeout.Token);", "Native cross-process exclusion acceptance evidence missing")
    require("crash_probe", "await VerifyReacquisitionIsNonmutatingAsync(root,key,timeout.Token);", "Native cross-process exclusion acceptance evidence missing")
    require("crash_probe", 'phase="contender rejection and child termination";\n            timeout.CancelAfter(TimeSpan.FromSeconds(90));', "Independent contention timeout budget missing")
    require("crash_probe", 'phase="leased recovery and evidence verification";\n            timeout.CancelAfter(TimeSpan.FromSeconds(90));', "Independent recovery timeout budget missing")
    require("crash_probe", "catch(OperationCanceledException ex) when(timeout.IsCancellationRequested)", "Crash timeout diagnostics missing")
    native_timeout = files["release"].split("  native-acceptance:\n", 1)[-1].split("  package:\n", 1)[0]
    if re.findall(r"(?m)^    timeout-minutes:[^\n]*$", native_timeout) != ["    timeout-minutes: 30"]:
        problems.append("Each independent native acceptance job requires the exact 30-minute ceiling")
    require("crash_probe", "independent individual contender rejected by database lease", "Native cross-process exclusion acceptance evidence missing")
    require("crash_probe", "independent group contender rejected by database lease", "Native cross-process exclusion acceptance evidence missing")
    require("crash_probe", "individual contender preserved exact evidence", "Native cross-process exclusion acceptance evidence missing")
    require("crash_probe", "group contender preserved exact evidence", "Native cross-process exclusion acceptance evidence missing")
    require("crash_probe", "holder remained alive through both rejections", "Native cross-process exclusion acceptance evidence missing")
    require("crash_probe", "using(var lease=ExportDatabaseLease.Acquire(db.DatabasePath,ct))", "Native cross-process exclusion acceptance evidence missing")
    require("crash_probe", "await VerifyLeasedRecoveryReadbackAsync(db,root,key,before,ct);", "Leased read-only recovery integration missing")
    require("crash_probe", "leased recovery readback covers exact pending intents", "Leased read-only recovery integration missing")
    require("crash_probe", "leased recovery matches each genuine interrupted operation", "Leased read-only recovery integration missing")
    require("crash_probe", "leased recovery resolves principal repeatedly", "Leased read-only recovery integration missing")
    require("crash_probe", "authorized leased recovery readback preserves evidence", "Leased read-only recovery integration missing")
    require("crash_probe", "++replacedCalls>=calls?replacement:Actor", "Leased read-only recovery integration missing")
    require("crash_probe", "leased recovery rejects late session replacement", "Leased read-only recovery integration missing")
    require("crash_probe", "replaced leased recovery session preserves evidence", "Leased read-only recovery integration missing")
    require("crash_probe", "leased recovery rejects cancelled readback", "Leased read-only recovery integration missing")
    require("crash_probe", "cancelled leased recovery readback preserves evidence", "Leased read-only recovery integration missing")
    require("crash_probe", "await VerifyLeasedStaleEvidenceAsync(db,root,key,before,snapshot,ct);", "Leased stale recovery evidence integration missing")
    require("crash_probe", "synthetic changed intent differs from original", "Leased stale recovery evidence integration missing")
    require("crash_probe", "WHERE SettingKey=$key AND SettingValue=$expected AND UpdatedAtUtc=$timestamp;", "Leased stale recovery evidence integration missing")
    require("crash_probe", "synthetic intent exact compare-and-swap", "Leased stale recovery evidence integration missing")
    require("crash_probe", "if(++calls==3)", "Leased stale recovery evidence integration missing")
    require("crash_probe", "synthetic intent changed after observation", "Leased stale recovery evidence integration missing")
    require("crash_probe", "stale leased readback retains pagination shape", "Leased stale recovery evidence integration missing")
    require("crash_probe", "leased stale evidence suppresses filename and mode", "Leased stale recovery evidence integration missing")
    require("crash_probe", "leased stale evidence does not hide independent intents", "Leased stale recovery evidence integration missing")
    require("crash_probe", "stale readback preserves files audits and all unrelated intents", "Leased stale recovery evidence integration missing")
    require("crash_probe", "fresh leased readback accepts reobserved valid evidence", "Leased stale recovery evidence integration missing")
    require("crash_probe", "if(changedApplied) await ReplaceAsync(changed,original,CancellationToken.None);", "Leased stale recovery evidence integration missing")
    require("crash_probe", "leased stale fixture restores exact durable evidence", "Leased stale recovery evidence integration missing")
    require("crash_probe", "NATIVE LEASED STALE EVIDENCE PASS", "Leased stale recovery evidence integration missing")
    require("crash_probe", "NATIVE LEASED RECOVERY READBACK PASS", "Leased read-only recovery integration missing")
    require("crash_probe", "reacquisition alone preserved exact evidence", "Native cross-process exclusion acceptance evidence missing")
    require("crash_probe", "lease release preserved exact evidence", "Native cross-process exclusion acceptance evidence missing")
    require("crash_probe", "before.Intents.SequenceEqual(after.Intents)", "Native cross-process exclusion acceptance evidence missing")
    require("crash_probe", "before.Files.SequenceEqual(after.Files) && before.Audits.SequenceEqual(after.Audits)", "Native cross-process exclusion acceptance evidence missing")
    require("crash_probe", "await RunFixtureAsync(groupHolder:false);", "Native group holder acceptance evidence missing")
    require("crash_probe", "await RunFixtureAsync(groupHolder:true);", "Native group holder acceptance evidence missing")
    require("crash_probe", "await KillAtBoundaryAsync(root,key,\"group-writing\",opposite);", "Native group holder acceptance evidence missing")
    require("crash_probe", "await KillAtBoundaryAsync(root,key,\"group-published\",opposite);", "Native group holder acceptance evidence missing")
    require("crash_probe", "await group.ExportAuditedAsync(request,fingerprint,Resolve,CancellationToken.None);", "Native group holder acceptance evidence missing")
    require("crash_probe", "record[\"mode\"]!.GetValue<string>()==(groupHolder?\"nativeGroup\":\"nativeIndividual\")", "Native group holder acceptance evidence missing")
    require("crash_probe", "e.FullName.EndsWith(\".xml\"))==(groupHolder?4:9)", "Native group holder acceptance evidence missing")
    require("windows_probe", "await ExportCrashProbe.RunChildAsync(\"group-writing\");", "Native group holder acceptance evidence missing")
    require("windows_probe", "await ExportCrashProbe.RunChildAsync(\"group-published\");", "Native group holder acceptance evidence missing")
    require("crash_probe", "EntryPoint=\"CreateHardLinkW\"", "Native file alias acceptance evidence missing")
    require("crash_probe", "Require(CreateHardLink(HardLinkPath(root),Path.Combine(root,\"data\",\"fixture.db\"),IntPtr.Zero),", "Native file alias acceptance evidence missing")
    require("crash_probe", "Path.Combine(root,\"data\",\"FIXTURE.DB\")", "Native file alias acceptance evidence missing")
    require("crash_probe", "Path.Combine(root,\"data\",\"..\",\"data\",\"fixture.db\")", "Native file alias acceptance evidence missing")
    require("crash_probe", "using var unexpected=ExportDatabaseLease.Acquire(alias,ct);", "Native file alias acceptance evidence missing")
    require("crash_probe", "catch(IOException ex) when((ex.HResult & 0xffff)==33)", "Native file alias acceptance evidence missing")
    require("crash_probe", "Require(locked,\"same-file alias rejected with ERROR_LOCK_VIOLATION\");", "Native file alias acceptance evidence missing")
    require("crash_probe", "RequireAliasesReacquirable(root,CancellationToken.None);", "Native file alias acceptance evidence missing")
    require("crash_probe", "RequireAliasesBlocked(root,ct);", "Native file alias acceptance evidence missing")
    require("crash_probe", "alias contenders preserved exact evidence", "Native file alias acceptance evidence missing")
    require("crash_probe", "RequireAliasesReacquirable(root,ct);", "Native file alias acceptance evidence missing")
    require("crash_probe", "alias reacquisition preserved exact evidence", "Native file alias acceptance evidence missing")
    require("crash_probe", "await VerifyUnsafeLeasePathsAsync(root,key);", "Native lease unsafe path/access acceptance missing")
    require("crash_probe", "Arguments=$\"/d /c mklink /J \\\"{junction}\\\" \\\"{data}\\\"\"", "Native lease unsafe path/access acceptance missing")
    require("crash_probe", "(File.GetAttributes(junction)&FileAttributes.ReparsePoint)!=0", "Native lease unsafe path/access acceptance missing")
    require("crash_probe", "using var unexpected=ExportDatabaseLease.Acquire(redirected,ct);", "Native lease unsafe path/access acceptance missing")
    require("crash_probe", "catch(IOException ex) when(ex.Message==\"Reparse paths are not supported for export exclusion.\")", "Native lease unsafe path/access acceptance missing")
    require("crash_probe", "Require(reparseRejected,\"database reparse ancestor rejected explicitly while idle\");", "Native lease unsafe path/access acceptance missing")
    require("crash_probe", "Directory.Delete(junction,recursive:false)", "Native lease unsafe path/access acceptance missing")
    require("crash_probe", "new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)", "Native lease unsafe path/access acceptance missing")
    require("crash_probe", "catch(IOException ex) when((ex.HResult&0xffff)==32)", "Native lease unsafe path/access acceptance missing")
    require("crash_probe", "Require(sharingRejected,\"incompatible database handle rejected with ERROR_SHARING_VIOLATION\");", "Native lease unsafe path/access acceptance missing")
    require("crash_probe", "using(var recovered=ExportDatabaseLease.Acquire(path,ct))", "Native lease unsafe path/access acceptance missing")
    require("crash_probe", "unsupported paths and unavailable handles preserve exact evidence", "Native lease unsafe path/access acceptance missing")
    require("crash_probe", "await VerifyAclDenialAsync(root,key);", "Native lease DACL denial acceptance missing")
    require("crash_probe", "FileSecurity acl=file.GetAccessControl(section);", "Native lease DACL denial acceptance missing")
    require("crash_probe", "string originalDacl=acl.GetSecurityDescriptorSddlForm(section);", "Native lease DACL denial acceptance missing")
    require("crash_probe", "acl.AddAccessRule(new FileSystemAccessRule(sid,FileSystemRights.WriteData,AccessControlType.Deny));", "Native lease DACL denial acceptance missing")
    require("crash_probe", "ACL fixture remains readable and unchanged", "Native lease DACL denial acceptance missing")
    require("crash_probe", "catch(UnauthorizedAccessException ex) when((ex.HResult&0xffff)==5)", "Native lease DACL denial acceptance missing")
    require("crash_probe", "database write DACL rejected with ERROR_ACCESS_DENIED", "Native lease DACL denial acceptance missing")
    require("crash_probe", "restore.SetSecurityDescriptorSddlForm(originalDacl,section);", "Native lease DACL denial acceptance missing")
    require("crash_probe", "await VerifyInheritedAclDenialAsync(root,key);", "Inherited ACL acceptance missing")
    require("crash_probe", "InheritanceFlags.ObjectInherit,PropagationFlags.InheritOnly,AccessControlType.Deny", "Inherited ACL acceptance missing")
    require("crash_probe", "inherited write deny ACE propagated to existing child", "Inherited ACL acceptance missing")
    require("crash_probe", "independent inherited ACL OS write open denied", "Inherited ACL acceptance missing")
    require("crash_probe", "inherited ACL lease denied with ERROR_ACCESS_DENIED", "Inherited ACL acceptance missing")
    require("crash_probe", "inherited ACL denial releases handle", "Inherited ACL acceptance missing")
    require("crash_probe", "inherited ACL parent DACL restored exactly", "Inherited ACL acceptance missing")
    require("crash_probe", "inherited ACL child DACL restored exactly", "Inherited ACL acceptance missing")
    require("crash_probe", "inherited ACL restored admission releases handle", "Inherited ACL acceptance missing")
    require("crash_probe", "inherited ACL recovery preserves sentinel bytes", "Inherited ACL acceptance missing")
    require("crash_probe", "inherited ACL fixture preserves exact export evidence", "Inherited ACL acceptance missing")
    require("crash_probe", "NATIVE INHERITED ACL PASS", "Inherited ACL acceptance missing")
    require("crash_probe", "original database DACL restored exactly", "Native lease DACL denial acceptance missing")
    require("crash_probe", "ACL denial and lease retry preserve database bytes", "Native lease DACL denial acceptance missing")
    require("crash_probe", "ACL denial preserves exact export evidence", "Native lease DACL denial acceptance missing")
    require("crash_probe", "internal static async Task RunReadOnlyNtfsStorageAsync()", "Read-only NTFS storage acceptance missing")
    require("crash_probe", "actual fixed NTFS test volume verified", "Read-only NTFS storage acceptance missing")
    require("crash_probe", "FileOptions.WriteThrough);", "Read-only NTFS write-through and actual handle volume admission required")
    require("crash_probe", "direct.WriteByte((byte)(before[0]^0xff));", "Read-only NTFS write-through and actual handle volume admission required")
    require("crash_probe", "direct.Flush(flushToDisk:true);", "Read-only NTFS write-through and actual handle volume admission required")
    require("export_lease", "FileReadOnlyVolume = 0x00080000;", "Read-only NTFS write-through and actual handle volume admission required")
    require("export_lease", "GetVolumeInformationByHandleW", "Read-only NTFS write-through and actual handle volume admission required")
    require("export_lease", "RequireWritableVolume(handle.SafeFileHandle);", "Read-only NTFS write-through and actual handle volume admission required")
    require("export_lease", "if ((flags & FileReadOnlyVolume) != 0)", "Read-only NTFS write-through and actual handle volume admission required")
    require("export_lease", "WriteProtectHResult = unchecked((int)0x80070013);", "Read-only NTFS write-through and actual handle volume admission required")
    require("export_lease", "Marshal.GetHRForLastWin32Error()", "Read-only NTFS write-through and actual handle volume admission required")
    require("crash_probe", "OS denies write access on read-only NTFS", "Read-only NTFS storage acceptance missing")
    require("readonly_ntfs_fixture", "Mount-DiskImage -ImagePath $imagePath -StorageType VHD -Access ReadWrite -ErrorAction Stop", "Read-only NTFS remount acceptance missing")
    require("readonly_ntfs_fixture", "VHD detach before remount failed", "Read-only NTFS remount acceptance missing")
    require("readonly_ntfs_fixture", "$actualPartition[0].Offset -ne $partitionOffset", "Read-only NTFS remount acceptance missing")
    require("readonly_ntfs_fixture", "$actualPartition[0].Size -ne $partitionSize", "Read-only NTFS remount acceptance missing")
    require("readonly_ntfs_fixture", "$actualVolume[0].FileSystemLabel -ne 'ALTAMAMRO'", "Read-only NTFS remount acceptance missing")
    require("readonly_ntfs_fixture", "$priorNumbers -contains $current[0].Number -or $current[0].IsBoot -or $current[0].IsSystem", "Read-only NTFS remount acceptance missing")
    require("crash_probe", "Require(osError is (5 or 19),\"expected access denied or write-protect OS error\");", "Read-only NTFS remount acceptance missing")
    require("crash_probe", "Console.WriteLine(\"READONLY NTFS OS WRITE: unexpectedly succeeded\");", "Read-only NTFS remount acceptance missing")
    require("crash_probe", "Console.WriteLine(\"READONLY NTFS OS WRITE: error=\"+osError);", "Read-only NTFS remount acceptance missing")
    require("crash_probe", "denied=leaseError==osError || leaseError==19;", "Read-only NTFS remount acceptance missing")
    require("crash_probe", "lease rejected with independently observed write denial", "Read-only NTFS storage acceptance missing")
    require("crash_probe", "readonly rejection releases handle", "Read-only NTFS storage acceptance missing")
    require("crash_probe", "writable NTFS admission releases handle", "Read-only NTFS storage acceptance missing")
    require("crash_probe", "NTFS fixture bytes preserved in every mode", "Read-only NTFS storage acceptance missing")
    require("windows_probe", "await ExportCrashProbe.RunReadOnlyNtfsStorageAsync();", "Read-only NTFS storage acceptance missing")
    require("release", "./build/test-native-export-readonly-ntfs-vhd.ps1 -ProbeExe", "Read-only NTFS storage acceptance missing")
    require("readonly_ntfs_fixture", "$env:RUNNER_ENVIRONMENT -ne 'github-hosted'", "Read-only NTFS storage acceptance missing")
    require("readonly_ntfs_fixture", "$priorNumbers -contains $disk.Number -or $disk.IsBoot -or $disk.IsSystem", "Read-only NTFS storage acceptance missing")
    require("readonly_ntfs_fixture", "$partition | Format-Volume -FileSystem NTFS", "Read-only NTFS storage acceptance missing")
    require("readonly_ntfs_fixture", "foreach ($mode in @('writable','readonly','restored'))", "Read-only NTFS storage acceptance missing")
    require("readonly_ntfs_fixture", "Refusing read-only change outside the original VHD fixture", "Read-only NTFS storage acceptance missing")
    require("readonly_ntfs_fixture", "Mount-DiskImage -ImagePath $imagePath -StorageType VHD -Access ReadOnly -ErrorAction Stop", "Read-only NTFS storage acceptance missing")
    require("readonly_ntfs_fixture", "$current[0].IsReadOnly -ne $readOnly", "Read-only NTFS storage acceptance missing")
    require("readonly_ntfs_fixture", "$output.Contains(\"NATIVE READONLY NTFS PASS: $mode\")", "Read-only NTFS storage acceptance missing")
    require("readonly_ntfs_fixture", "Dismount-DiskImage -ImagePath $imagePath -ErrorAction Stop", "Read-only NTFS storage acceptance missing")
    require("readonly_ntfs_fixture", "NATIVE READONLY NTFS VHD CLEANUP PASS", "Read-only NTFS storage acceptance missing")
    require("crash_probe", "internal static async Task RunFat32StorageAsync()", "Real FAT32 storage acceptance missing")
    require("crash_probe", "drive.DriveType==DriveType.Fixed && drive.DriveFormat==\"FAT32\"", "Real FAT32 storage acceptance missing")
    require("crash_probe", "actual fixed FAT32 volume rejected by production lease", "Real FAT32 storage acceptance missing")
    require("crash_probe", "FAT32 rejection preserves bytes", "Real FAT32 storage acceptance missing")
    require("crash_probe", "byte[] after=await File.ReadAllBytesAsync(path,ct);", "FAT32 asynchronous readback evidence missing")
    require("crash_probe", "Require(before.SequenceEqual(after),\"FAT32 rejection preserves bytes\");", "FAT32 asynchronous readback evidence missing")
    require("crash_probe", "FAT32 rejection leaves no open handle", "Real FAT32 storage acceptance missing")
    require("windows_probe", "await ExportCrashProbe.RunFat32StorageAsync();", "Real FAT32 storage acceptance missing")
    require("release", "./build/test-native-export-fat32-vhd.ps1 -ProbeExe", "Real FAT32 storage acceptance missing")
    require("fat32_fixture", "$env:RUNNER_ENVIRONMENT -ne 'github-hosted'", "Real FAT32 storage acceptance missing")
    require("fat32_fixture", "$priorNumbers -contains $disk.Number -or $disk.IsBoot -or $disk.IsSystem", "Real FAT32 storage acceptance missing")
    require("fat32_fixture", "$disk.PartitionStyle -ne 'RAW' -or $disk.BusType -ne 'File Backed Virtual' -or $disk.Size -ne 128MB", "Real FAT32 storage acceptance missing")
    require("fat32_fixture", "$image | Get-Disk -ErrorAction Stop", "Real FAT32 storage acceptance missing")
    require("fat32_fixture", "$partition.DiskNumber -ne $disk.Number", "Real FAT32 storage acceptance missing")
    require("fat32_fixture", "$partition | Format-Volume -FileSystem FAT32", "Real FAT32 storage acceptance missing")
    require("fat32_fixture", "$process.WaitForExit(60000)", "Real FAT32 storage acceptance missing")
    require("fat32_fixture", "$process.ExitCode -ne 0 -or -not $output -or -not $output.Contains('NATIVE FAT32 STORAGE PASS')", "Real FAT32 storage acceptance missing")
    require("fat32_fixture", "Dismount-DiskImage -ImagePath $imagePath -ErrorAction Stop", "Real FAT32 storage acceptance missing")
    require("fat32_fixture", "NATIVE FAT32 VHD CLEANUP PASS", "Real FAT32 storage acceptance missing")
    require("crash_probe", "await VerifyStorageBoundariesAsync(root,key);", "Storage boundary acceptance missing")
    require("crash_probe", "storage fixture resides on fixed NTFS", "Storage boundary acceptance missing")
    require("crash_probe", "string unc=@\"\\\\localhost\\\"+driveRoot[0]+@\"$\\\"+path[driveRoot.Length..];", "Storage boundary acceptance missing")
    require("crash_probe", "string extended=@\"\\\\?\\\"+path;", "Storage boundary acceptance missing")
    require("crash_probe", "string extendedUnc=@\"\\\\?\\UNC\\\"+unc[2..];", "Storage boundary acceptance missing")
    require("crash_probe", "foreach(string unsupported in new[]{unc,extended,extendedUnc})", "Storage boundary acceptance missing")
    require("crash_probe", "UNC and extended namespace rejected before opening", "Storage boundary acceptance missing")
    require("crash_probe", "zero-length database rejected without growth", "Storage boundary acceptance missing")
    require("crash_probe", "empty fixture failure releases handle", "Storage boundary acceptance missing")
    require("crash_probe", "missing database rejected without creating file", "Storage boundary acceptance missing")
    require("crash_probe", "pre-cancelled lease acquisition fails closed", "Storage boundary acceptance missing")
    require("crash_probe", "missing fixture stays absent", "Storage boundary acceptance missing")
    require("crash_probe", "storage boundary rejection preserves original database bytes", "Storage boundary acceptance missing")
    require("crash_probe", "storage boundary rejection preserves exact export evidence", "Storage boundary acceptance missing")
    require("crash_probe", "internal static async Task RunMixedAuditedReverseAsync()", "Reverse mixed audited export acceptance missing")
    require("crash_probe", "reverse mixed audited opposite probe exists", "Reverse mixed audited export acceptance missing")
    require("crash_probe", "bool groupHolder=Environment.Is64BitProcess;", "Reverse mixed audited export acceptance missing")
    require("crash_probe", "NATIVE MIXED AUDITED REVERSE PASS: parent=64 holder=32 mode=group", "Reverse mixed audited export acceptance missing")
    require("crash_probe", "NATIVE MIXED AUDITED REVERSE PASS: parent=32 holder=64 mode=individual", "Reverse mixed audited export acceptance missing")
    require("windows_probe", "startup.Args.SequenceEqual(new[] { \"--export-mixed-audited-reverse\" }, StringComparer.Ordinal)", "Reverse mixed audited export acceptance missing")
    require("windows_probe", "await ExportCrashProbe.RunMixedAuditedReverseAsync();", "Reverse mixed audited export acceptance missing")
    require("release", "-ArgumentList '--export-mixed-audited-reverse'", "Reverse mixed audited export acceptance missing")
    require("release", "NATIVE MIXED AUDITED REVERSE PASS: parent=32 holder=64 mode=individual", "Reverse mixed audited export acceptance missing")
    require("release", "NATIVE MIXED AUDITED REVERSE PASS: parent=64 holder=32 mode=group", "Reverse mixed audited export acceptance missing")
    require("release", "Reverse mixed audited export probe timed out after 360 seconds", "Reverse mixed audited export acceptance missing")
    require("release", "-not $output.Contains($reverseMarker)", "Reverse mixed audited export acceptance missing")
    require("release", "throw \"Reverse mixed audited export probe failed: $errors\"", "Reverse mixed audited export acceptance missing")
    require("crash_probe", "internal static async Task RunMixedAuditedAsync()", "Mixed audited export acceptance missing")
    require("crash_probe", "bool groupHolder=!Environment.Is64BitProcess;", "Mixed audited export acceptance missing")
    require("crash_probe", "await RunFixtureAsync(groupHolder,opposite);", "Mixed audited export acceptance missing")
    require("crash_probe", "new ProcessStartInfo(opposite ?? Environment.ProcessPath ??", "Mixed audited export acceptance missing")
    require("crash_probe", "string expectedBits=(Environment.Is64BitProcess==(opposite is null))?\"64\":\"32\";", "Mixed audited export acceptance missing")
    require("crash_probe", "Require(!bitnessVerified && line==\"EXPORT CRASH CHILD BITS:\"+expectedBits,", "Mixed audited export acceptance missing")
    require("crash_probe", "Require(ready && bitnessVerified && !child.HasExited,\"child reached exact interruption boundary\");", "Mixed audited export acceptance missing")
    require("crash_probe", "Console.WriteLine(\"EXPORT CRASH CHILD BITS:\"+(Environment.Is64BitProcess?\"64\":\"32\"));", "Mixed audited export acceptance missing")
    require("windows_probe", "await ExportCrashProbe.RunMixedAuditedAsync();", "Mixed audited export acceptance missing")
    require("release", "-ArgumentList '--export-mixed-audited'", "Mixed audited export acceptance missing")
    require("release", "NATIVE MIXED AUDITED PASS: parent=32 holder=64 mode=group", "Mixed audited export acceptance missing")
    require("release", "NATIVE MIXED AUDITED PASS: parent=64 holder=32 mode=individual", "Mixed audited export acceptance missing")
    require("release", "Mixed audited export probe timed out after 360 seconds", "Mixed audited export acceptance missing")
    require("release", "-not $output.Contains($auditedMarker)", "Mixed audited export acceptance missing")
    require("release", "throw \"Mixed audited export probe failed: $errors\"", "Mixed audited export acceptance missing")
    require("crash_probe", "internal static async Task RunMixedLeaseAsync()", "Mixed architecture lease acceptance missing")
    require("crash_probe", "start.ArgumentList.Add(\"--export-mixed-lease-child\");", "Mixed architecture lease acceptance missing")
    require("crash_probe", "ready==\"MIXED LEASE CHILD READY:\"+childBits && !child.HasExited", "Mixed architecture lease acceptance missing")
    require("crash_probe", "mixed architecture canonical ERROR_LOCK_VIOLATION", "Mixed architecture lease acceptance missing")
    require("crash_probe", "mixed architecture contention preserves evidence", "Mixed architecture lease acceptance missing")
    require("crash_probe", "opposite holder terminated abnormally", "Mixed architecture lease acceptance missing")
    require("crash_probe", "mixed architecture reacquisition preserves evidence", "Mixed architecture lease acceptance missing")
    require("crash_probe", "mixed architecture preserves exact database bytes", "Mixed architecture lease acceptance missing")
    require("crash_probe", "mixed architecture SQLCipher integrity", "Mixed architecture lease acceptance missing")
    require("crash_probe", "if(stage==\"mixed-lease\")", "Mixed architecture lease acceptance missing")
    require("crash_probe", "Console.WriteLine(\"MIXED LEASE CHILD READY:\"+(Environment.Is64BitProcess?\"64\":\"32\"));", "Mixed architecture lease acceptance missing")
    require("windows_probe", "await ExportCrashProbe.RunMixedLeaseAsync();", "Mixed architecture lease acceptance missing")
    require("windows_probe", "await ExportCrashProbe.RunChildAsync(\"mixed-lease\");", "Mixed architecture lease acceptance missing")
    require("release", "$oppositeRuntime = if ($env:RUNTIME -eq 'win-x86') { 'win-x64' } else { 'win-x86' }", "Mixed architecture lease acceptance missing")
    require("release", "-r $oppositeRuntime --self-contained true", "Mixed architecture lease acceptance missing")
    require("release", "-ArgumentList '--export-mixed-lease'", "Mixed architecture lease acceptance missing")
    require("release", "NATIVE MIXED LEASE PASS: parent=32 holder=64", "Mixed architecture lease acceptance missing")
    require("release", "NATIVE MIXED LEASE PASS: parent=64 holder=32", "Mixed architecture lease acceptance missing")
    require("release", "$process.WaitForExit(120000)", "Mixed architecture lease acceptance missing")
    require("release", "-not $output.Contains($mixedMarker)", "Mixed architecture lease acceptance missing")
    require("release", "throw \"Mixed architecture lease probe failed: $errors\"", "Mixed architecture lease acceptance missing")
    require("crash_probe", "baseline.SetAccessRuleProtection(isProtected:true,preserveInheritance:false);", "Native lease DACL denial acceptance missing")
    require("crash_probe", "baseline.AddAccessRule(new FileSystemAccessRule(sid,FileSystemRights.FullControl,AccessControlType.Allow));", "Native lease DACL denial acceptance missing")
    require("crash_probe", "file.SetAccessControl(baseline);", "Native lease DACL denial acceptance missing")
    require("crash_probe", "fixture DACL baseline protected and canonical", "Native lease DACL denial acceptance missing")
    require("crash_probe", "using(var initialLease=ExportDatabaseLease.Acquire(path,ct))", "Native lease DACL denial acceptance missing")
    require("crash_probe", "var restore=new FileSecurity();", "Native lease DACL denial acceptance missing")
    require("crash_probe", "restore.SetAccessRuleProtection(isProtected:true,preserveInheritance:false);", "Native lease DACL denial acceptance missing")
    require("crash_probe", "file.SetAccessControl(restore);", "Native lease DACL denial acceptance missing")
    require("crash_probe", "restored.AreAccessRulesProtected && restored.AreAccessRulesCanonical", "Native lease DACL denial acceptance missing")
    require("crash_probe", "restored.GetSecurityDescriptorSddlForm(section)==originalDacl", "Native lease DACL denial acceptance missing")
    require("crash_probe", "Require(db.HasValidIntegrity()", "Native crash acceptance evidence missing")
    require("crash_probe", "SequenceEqual(before)", "Native crash acceptance evidence missing")
    require("crash_probe", "ExportRecoveryObservation.WritingEvidence", "Native crash acceptance evidence missing")
    require("crash_probe", "ExportRecoveryObservation.MatchingPublication", "Native crash acceptance evidence missing")
    require("crash_probe", "==record[\"sha256\"]!.GetValue<string>()", "Native crash acceptance evidence missing")
    require("crash_probe", "NATIVE EXPORT CRASH PROBE PASS: killed child writing and published evidence verified", "Native crash acceptance evidence missing")
    require("windows_probe", "await ExportCrashProbe.RunAsync();", "Native crash acceptance evidence missing")
    require("windows_probe", "await ExportCrashProbe.RunChildAsync(\"writing\");", "Native crash acceptance evidence missing")
    require("windows_probe", "await ExportCrashProbe.RunChildAsync(\"published\");", "Native crash acceptance evidence missing")
    require("windows_probe", "await ExportCrashProbe.RunFixtureAsync(groupHolder:false);", "Independent export crash acceptance evidence missing")
    require("windows_probe", "await ExportCrashProbe.RunFixtureAsync(groupHolder:true);", "Independent export crash acceptance evidence missing")
    require("windows_probe", "\"--export-crash-individual\"", "Independent export crash acceptance evidence missing")
    require("windows_probe", "\"--export-crash-group\"", "Independent export crash acceptance evidence missing")
    require("release", "-ArgumentList '--export-crash-individual'", "Independent export crash acceptance evidence missing")
    require("release", "-ArgumentList '--export-crash-group'", "Independent export crash acceptance evidence missing")
    require("release", "Native individual export crash probe failed: $errors", "Independent export crash acceptance evidence missing")
    require("release", "Native group export crash probe failed: $errors", "Independent export crash acceptance evidence missing")
    require("release", "Native individual export crash probe timed out after 360 seconds", "Independent export crash acceptance evidence missing")
    require("release", "Native group export crash probe timed out after 360 seconds", "Independent export crash acceptance evidence missing")
    require("release", "NATIVE INDIVIDUAL HOLDER PROBE PASS", "Independent export crash acceptance evidence missing")
    require("release", "NATIVE GROUP HOLDER PROBE PASS", "Independent export crash acceptance evidence missing")
    require("release", "$process.WaitForExit(360000)", "Native crash acceptance evidence missing")
    release = files["release"]
    native = release.split("  native-acceptance:\n", 1)[-1].split("  package:\n", 1)[0]
    package = release.split("  package:\n", 1)[-1].split("  package-acceptance:\n", 1)[0]
    def native_leg(scenario: str) -> str:
        opening = "elseif ($env:NATIVE_SCENARIO -eq '" + scenario + "') {"
        if native.count(opening) != 1:
            problems.append("Missing exact independent native scenario: " + scenario)
            return ""
        return native.split(opening, 1)[1].split("\n            }\n            elseif (", 1)[0].split("\n            }\n            else {", 1)[0]
    # Matrix completeness is a packaging prerequisite, not an optional fast path.
    matrix_shape = "        runtime: [win-x86, win-x64]\n        scenario: [primary, bulk, movements, return, archive-roles, external-batch, account-lifecycle, roster-commits, storage, mixed-audited, crash-individual+account-review, crash-group+account-commit, mixed-reverse+account-roles, site-commits+populated-roster-commits, import-preview+import-commit, import-issues-export+roster-export-cancel, roster-export-route+account-password]"
    if native.count(matrix_shape) != 1 or re.search(r"(?m)^\s*(?:include|exclude|max-parallel):", native):
        problems.append("All native scenarios must run on both architectures without exclusions")
    # Batching changes runner allocation only. Every original case remains mandatory
    # exactly once per architecture; no alternative branch or subset can package.
    expected_cases = ["primary","bulk","movements","return","crash-individual","crash-group","mixed-audited","mixed-reverse","storage","archive-roles","external-batch","site-commits","roster-commits","populated-roster-commits","import-preview","import-commit","import-issues-export","roster-export-route","roster-export-cancel","account-review","account-commit","account-roles","account-password","account-lifecycle"]
    batches = re.search(r"(?m)^        scenario: \[([^\n]+)\]$", native)
    actual_batches = batches.group(1).split(", ") if batches else []
    actual_cases = [case for batch in actual_batches for case in batch.split("+")]
    if sorted(actual_cases) != sorted(expected_cases) or len(actual_batches) != 17 or any(len(batch.split("+")) not in (1, 2) for batch in actual_batches):
        problems.append("Native batch coverage must contain all 24 cases exactly once")
    for heavy in ("primary", "bulk", "movements", "return", "archive-roles", "external-batch", "account-lifecycle", "roster-commits", "storage", "mixed-audited"):
        if heavy not in actual_batches:
            problems.append("Heavy or runner-sensitive native scenario must remain standalone: " + heavy)
    for token in (
        "$scenarios = @($env:NATIVE_SCENARIOS -split '\\+')",
        'foreach ($scenario in $scenarios) {',
        '$probe = Join-Path $env:RUNNER_TEMP ("altamam-native-probe-" + [Guid]::NewGuid().ToString("N"))',
        'if ($LASTEXITCODE -ne 0) { throw \'Native WPF probe publish failed\' }',
        '$passedScenarios.Add($scenario)',
        '$failedScenarios.Add($scenario)',
        '$failedScenarios.Count -ne 0 -or $passedScenarios.Count -ne $scenarios.Count -or ($passedScenarios -join \'+\') -cne ($scenarios -join \'+\')',
        'throw "Native acceptance batch failed:',
        'Remove-Item Env:ALTAMAM_TEST_OPPOSITE_PROBE -ErrorAction SilentlyContinue',
        'NATIVE CASE ELAPSED:',
    ):
        if native.count(token) != 1:
            problems.append("Native batch isolation or fail-closed evidence missing: " + token)
    # Match the complete executable assignment, not a prefix: $scenarios[0]
    # and $scenario + ... must never be accepted as the current case.
    native_lines = [line.strip() for line in native.splitlines()]
    scenario_assignment = "$env:NATIVE_SCENARIO = $scenario"
    if native_lines.count(scenario_assignment) != 1:
        problems.append("Native batch must assign the exact current scenario")
    if len(re.findall(r"(?mi)^\s*\$env:NATIVE_SCENARIO\s*=", native)) != 1:
        problems.append("Native batch scenario assignment must not be overridden")
    if "      fail-fast: false" not in native or "    timeout-minutes: 30" not in native:
        problems.append("Independent native scenarios require fail-fast false and bounded jobs")
    for scenario, argument, bound, markers in (
        ("bulk", "--bulk", 1200000, ("NATIVE BULK PROBE PASS: group selection, atomic attendance and durable logout",)),
        ("archive-roles", "--archive-roles", 900000, ("$output.Contains(\'NATIVE ARCHIVE ROLES PROBE PASS: independent encrypted archive and role boundaries\')", "$output.Contains(\'NATIVE ROSTER ARCHIVE MIXED BATCH ACCEPTANCE PASS\')", "$output.Contains(\'NATIVE ROSTER ARCHIVE ROLE SESSION ACCEPTANCE PASS\')", "$output.Contains(\'NATIVE ROSTER ARCHIVE ORDINARY ADMIN ACCEPTANCE PASS\')", "$output.Contains(\'NATIVE ROSTER ARCHIVE REVIEW LAYOUT ACCEPTANCE PASS\')", "$output.Contains(\'NATIVE BULK INTERNAL TRANSFER ATOMIC ACCEPTANCE PASS\')", "$output.Contains('NATIVE INTERNAL MOVEMENT ARCHIVE ACCEPTANCE PASS')", "$output.Contains('NATIVE SEPARATION RETURN SUPERVISOR ROLE ACCEPTANCE PASS')")),
        ("external-batch", "--external-batch", 720000, ("$output.Contains('NATIVE EXTERNAL BATCH PROBE PASS: independent encrypted transfer and account lifecycle')", "$output.Contains('NATIVE BULK EXTERNAL TRANSFER ATOMIC ACCEPTANCE PASS')", "$output.Contains('NATIVE EXTERNAL MOVEMENT ARCHIVE LOGOUT ACCEPTANCE PASS')")),
        ("site-commits", "--site-commits", 720000, ("$output.Contains('NATIVE SITE COMMITS PROBE PASS: independent encrypted site history and durable logout')", "$output.Contains('NATIVE SITE RENAME RETIREMENT COMMIT ACCEPTANCE PASS')", "$output.Contains('NATIVE ROSTER LAYOUT REVIEW ACCEPTANCE PASS')")),
        ("roster-commits", "--roster-commits", 720000, ("$output.Contains('NATIVE ROSTER COMMITS PROBE PASS: independent encrypted roster layout and durable logout')", "$output.Contains('NATIVE ROSTER COLUMN COMMITS ACCEPTANCE PASS')")),
        ("populated-roster-commits", "--populated-roster-commits", 720000, ("$output.Contains('NATIVE POPULATED ROSTER PROBE PASS: preserved values and durable logout')", "$output.Contains('NATIVE ROSTER COLUMN COMMITS ACCEPTANCE PASS')", "$output.Contains('NATIVE POPULATED ROSTER VALUES ACCEPTANCE PASS')")),
        ("account-lifecycle", "--account-lifecycle", 720000, ("$output.Contains('NATIVE ACCOUNT LIFECYCLE PROBE PASS: explicit deactivate reactivate and durable login')", "$output.Contains('NATIVE ACCOUNT LIFECYCLE ACCEPTANCE PASS')", "$output.Contains('NATIVE INACTIVE ROSTER ACCOUNT ELIGIBILITY PASS')")),
        ("account-password", "--account-password", 720000, ("$output.Contains('NATIVE ACCOUNT PASSWORD PROBE PASS: credential rotation and identity preservation')", "$output.Contains('NATIVE ACCOUNT PASSWORD ACCEPTANCE PASS')")),
        ("account-roles", "--account-roles", 720000, ("$output.Contains('NATIVE ACCOUNT ROLES PROBE PASS: constrained creation and durable logout')", "$output.Contains('NATIVE ORDINARY ADMIN ACCOUNT ACCEPTANCE PASS')", "$output.Contains('NATIVE AUDIT ROLE BOUNDARIES ACCEPTANCE PASS')", "$output.Contains('NATIVE SETTINGS ROLE BOUNDARIES ACCEPTANCE PASS')", "$output.Contains('NATIVE ATTENDANCE CLOCK COMMITS ACCEPTANCE PASS')", "$output.Contains('NATIVE DEFAULT STATUS COMMIT ACCEPTANCE PASS')", "$output.Contains('NATIVE BACKUP SCHEDULE COMMIT ACCEPTANCE PASS')", "$output.Contains('NATIVE MONTHLY EXPORT SCHEDULE COMMIT ACCEPTANCE PASS')")),
        ("account-commit", "--account-commit", 720000, ("$output.Contains('NATIVE ACCOUNT COMMIT PROBE PASS: real credentials role denial and durable logout')", "$output.Contains('NATIVE ACCOUNT CREATE COMMIT ACCEPTANCE PASS')")),
        ("account-review", "--account-review", 720000, ("$output.Contains('NATIVE ACCOUNT REVIEW PROBE PASS: founder protection and durable logout')", "$output.Contains('NATIVE ACCOUNT CREATE REVIEW ACCEPTANCE PASS')")),
        ("roster-export-cancel", "--roster-export-cancel", 720000, ("$output.Contains('NATIVE ROSTER EXPORT CANCEL PROBE PASS: rollback no-clobber and durable logout')", "$output.Contains('NATIVE ROSTER EXPORT CANCEL ROLLBACK ACCEPTANCE PASS')")),
        ("roster-export-route", "--roster-export-route", 720000, ("$output.Contains('NATIVE ROSTER EXPORT ROUTE PROBE PASS: scoped workbook and durable logout')", "$output.Contains('NATIVE ROSTER EXPORT ROUTE ACCEPTANCE PASS')")),
        ("import-issues-export", "--import-issues-export", 720000, ("$output.Contains('NATIVE IMPORT ISSUES EXPORT PROBE PASS: saved evidence workbook and durable logout')", "$output.Contains('NATIVE EXCEL IMPORT COMMIT OUTCOME ACCEPTANCE PASS')", "$output.Contains('NATIVE IMPORT ISSUES XLSX ACCEPTANCE PASS')")),
        ("import-commit", "--import-commit", 720000, ("$output.Contains('NATIVE IMPORT COMMIT PROBE PASS: encrypted additive commit history and durable logout')", "$output.Contains('NATIVE EXCEL IMPORT COMMIT OUTCOME ACCEPTANCE PASS')")),
        ("import-preview", "--import-preview", 720000, ("$output.Contains('NATIVE IMPORT PREVIEW PROBE PASS: encrypted additive review and durable logout')", "$output.Contains('NATIVE EXCEL IMPORT PREVIEW ACCEPTANCE PASS')")),
        ("crash-individual", "--export-crash-individual", 360000, ("NATIVE INDIVIDUAL HOLDER PROBE PASS",)),
        ("crash-group", "--export-crash-group", 360000, ("NATIVE GROUP HOLDER PROBE PASS",)),
        ("mixed-audited", "--export-mixed-lease", 120000, ("NATIVE MIXED LEASE PASS: parent=32 holder=64", "NATIVE MIXED LEASE PASS: parent=64 holder=32", "$output.Contains($mixedMarker)")),
        ("mixed-audited", "--export-mixed-audited", 360000, ("NATIVE MIXED AUDITED PASS: parent=32 holder=64 mode=group", "NATIVE MIXED AUDITED PASS: parent=64 holder=32 mode=individual", "$output.Contains($auditedMarker)")),
        ("mixed-reverse", "--export-mixed-audited-reverse", 360000, ("NATIVE MIXED AUDITED REVERSE PASS: parent=32 holder=64 mode=individual", "NATIVE MIXED AUDITED REVERSE PASS: parent=64 holder=32 mode=group", "$output.Contains($reverseMarker)")),
    ):
        section = native_leg(scenario)
        start = "-ArgumentList '" + argument + "'"
        if section.count(start) != 1 or native.count(start) != 1:
            problems.append("Mandatory native process belongs exactly once to its own scenario: " + argument)
            continue
        process = section.split(start, 1)[1]
        for token in ("if (-not $process.WaitForExit(" + str(bound) + ")) {",
                      "$process.Kill($true)", "$process.ExitCode -ne 0 -or -not $output",
                      "Get-Content -LiteralPath $stdout -Raw", "Get-Content -LiteralPath $stderr -Raw"):
            if token not in process:
                problems.append("Independent native process must fail closed: " + argument + "/" + token)
        for marker in markers:
            if marker not in section:
                problems.append("Missing scenario-local runtime evidence: " + argument + "/" + marker)
    for mode, marker in (("individual", "NATIVE INDIVIDUAL HOLDER PROBE PASS"),
                         ("group", "NATIVE GROUP HOLDER PROBE PASS")):
        section = native_leg("crash-" + mode)
        start = "-ArgumentList '--export-crash-" + mode + "'"
        end = 'throw "Native ' + mode + ' export crash probe failed: $errors"'
        if section.count(start) != 1 or section.count(end) != 1:
            problems.append("Missing independent mandatory crash fixture: " + mode)
            continue
        process = section.split(start, 1)[1].split(end, 1)[0]
        for token in ("if (-not $process.WaitForExit(360000)) {",
                      "throw 'Native " + mode + " export crash probe timed out after 360 seconds'",
                      "if ($process.ExitCode -ne 0 -or -not $output -or -not $output.Contains('" + marker + "')) {"):
            if token not in process:
                problems.append("Crash fixture must independently fail closed: " + mode + "/" + token)
    for scenario in ("mixed-audited", "mixed-reverse"):
        section = native_leg(scenario)
        for token in ("$oppositeRuntime = if ($env:RUNTIME -eq 'win-x86') { 'win-x64' } else { 'win-x86' }",
                      "dotnet publish tests/AlTamam.NativeWindowsProbe/AlTamam.NativeWindowsProbe.csproj -c $env:CONFIGURATION -r $oppositeRuntime",
                      "if ($LASTEXITCODE -ne 0) { throw 'Opposite native probe publish failed' }",
                      "$env:ALTAMAM_TEST_OPPOSITE_PROBE = Join-Path $opposite 'AlTamam.NativeWindowsProbe.exe'"):
            if token not in section:
                problems.append("Mixed scenario must build its own opposite architecture: " + scenario)
    storage = native_leg("storage")
    for token in ("./build/test-native-export-fat32-vhd.ps1 -ProbeExe (Join-Path $probe 'AlTamam.NativeWindowsProbe.exe')",
                  "if ($LASTEXITCODE -ne 0) { throw 'FAT32 VHD acceptance failed' }",
                  "./build/test-native-export-readonly-ntfs-vhd.ps1 -ProbeExe (Join-Path $probe 'AlTamam.NativeWindowsProbe.exe')",
                  "if ($LASTEXITCODE -ne 0) { throw 'Read-only NTFS VHD acceptance failed' }"):
        if storage.count(token) != 1 or native.count(token) != 1:
            problems.append("Missing mandatory isolated storage evidence: " + token)
    for token in (
        "  native-acceptance:\n",
        "scenario: [primary, bulk, movements, return, archive-roles, external-batch, account-lifecycle, roster-commits, storage, mixed-audited, crash-individual+account-review, crash-group+account-commit, mixed-reverse+account-roles, site-commits+populated-roster-commits, import-preview+import-commit, import-issues-export+roster-export-cancel, roster-export-route+account-password]",
        "NATIVE_SCENARIOS: ${{ matrix.scenario }}",
        "runtime: [win-x86, win-x64]",
        "if ($env:NATIVE_SCENARIO -eq 'primary') {",
        "elseif ($env:NATIVE_SCENARIO -eq 'bulk') {",
        "elseif ($env:NATIVE_SCENARIO -eq 'movements') {",
        "elseif ($env:NATIVE_SCENARIO -eq 'return') {",
        "else { throw 'Unknown native acceptance scenario' }",
        "needs: [preflight, build-test, verify-full-test-shards, webview-e2e, native-acceptance]",
    ):
        require("release", token, "Parallel native acceptance gate missing: "+token)
    if "    needs:" in native or "continue-on-error:" in native or "    if:" in native:
        problems.append("Native acceptance must run independently and fail closed")
    # A cleanup-only step must run even after failure. Never allow the job,
    # any publication step, or any other step to bypass the success gate.
    if re.search(r"(?m)^    if\s*:", package) or re.search(r"(?m)^\s*continue-on-error\s*:", package):
        problems.append("Package job must not bypass required test success")
    cleanup_name = "Always remove temporary Windows signing certificate"
    cleanup_body = "\n".join((
        "        if: always()",
        "        shell: pwsh",
        "        run: |",
        '          $dir = Join-Path $env:RUNNER_TEMP "altamam-signing-$env:RUNTIME"',
        "          $pfx = Join-Path $dir 'bingattban.pfx'",
        "          if (Test-Path -LiteralPath $pfx) { Remove-Item -LiteralPath $pfx -Force -ErrorAction Stop }",
        "          if (Test-Path -LiteralPath $dir) { Remove-Item -LiteralPath $dir -Force -ErrorAction Stop }",
    ))
    allowed_conditions = {
        "env.BUILD_MODE == 'full'",
        "env.BUILD_MODE == 'development'",
        "env.BUILD_MODE == 'full' && github.event_name != 'pull_request' && (github.ref == 'refs/heads/main' || startsWith(github.ref, 'refs/tags/v'))",
    }
    # Split at actual step boundaries, including unnamed uses/run steps.
    steps = re.split(r"(?m)^      - ", package)
    for step in steps[1:]:
        name, _, body = step.partition("\n")
        if name == "name: " + cleanup_name:
            if body.rstrip() != cleanup_body:
                problems.append("Unconditional certificate cleanup must contain only approved deletion commands")
            continue
        for condition in re.findall(r"(?m)^        if\s*:\s*(.+)$", body):
            if condition.strip() not in allowed_conditions:
                problems.append("Package step has unapproved failure bypass or condition: " + name)
    if "dotnet publish tests/AlTamam.NativeWindowsProbe/" in package or "-ArgumentList '--bulk'" in package:
        problems.append("Native acceptance must not be duplicated in package job")
    for left, right, expected in (
        ("if ($env:NATIVE_SCENARIO -eq 'primary') {", "elseif ($env:NATIVE_SCENARIO -eq 'bulk') {", "NATIVE WINDOWS PROBE PASS:"),
        ("elseif ($env:NATIVE_SCENARIO -eq 'bulk') {", "elseif ($env:NATIVE_SCENARIO -eq 'crash-individual') {", "NATIVE BULK PROBE PASS:"),
        ("elseif ($env:NATIVE_SCENARIO -eq 'movements') {", "elseif ($env:NATIVE_SCENARIO -eq 'return') {", "NATIVE MOVEMENTS PROBE PASS:"),
        ("elseif ($env:NATIVE_SCENARIO -eq 'return') {", "else { throw 'Unknown native acceptance scenario' }", "NATIVE RETURN PROBE PASS:"),
    ):
        if left not in native or right not in native or expected not in native.split(left,1)[1].split(right,1)[0]:
            problems.append("Missing scenario-specific runtime gate: "+expected)
    # Each mandatory scenario must independently require its own evidence.
    for term in (
        "startup.Args.SequenceEqual(new[] { \"--movements\" }, StringComparer.Ordinal)",
        "await RunBulkAsync(app, movementsOnly: true);",
        "startup.Args.SequenceEqual(new[] { \"--bulk-all\" }, StringComparer.Ordinal)",
        "await RunBulkAsync(app, combined: true);",
        "if (!movementsOnly)",
        "if (movementsOnly || combined)",
        "await ProbeGroupExcelAsync(presenter, bulkVm, db, outputFolder, movementFixtureOnly: true);",
        "if (movementFixtureOnly)",
        "movement fixture real group receipt and consumed approval",
        "movement fixture preserves real individual workbook and adds exactly one group audit",
        "movement fixture clears group selection and export review before movements",
        "NATIVE PROBE CHECKPOINT: movement fixture published real prior individual and group workbooks",
        "NATIVE MOVEMENTS PROBE PASS: independent encrypted movement history and durable logout",
    ):
        require("windows_probe", term, "Missing split scenario evidence: "+term)
    for term in (
        "-ArgumentList '--movements'",
        "Native movements probe timed out after 1200 seconds",
        "Native movements probe failed: $errors",
        "NATIVE PROBE CHECKPOINT: movement fixture published real prior individual and group workbooks",
        "NATIVE MOVEMENTS PROBE PASS: independent encrypted movement history and durable logout",
    ):
        require("release", term, "Missing movements scenario gate: "+term)
    for left, right, markers in (
        ("elseif ($env:NATIVE_SCENARIO -eq 'bulk') {", "elseif ($env:NATIVE_SCENARIO -eq 'crash-individual') {", (
            "NATIVE BULK PROBE PASS: group selection, atomic attendance and durable logout",
            "NATIVE PROBE CHECKPOINT: bulk initial and revision, mixed selection rejection and excluded person verified",
            "NATIVE PROBE CHECKPOINT: monthly Excel preview, safe destination and independent workbook readback verified",
            "NATIVE PROBE CHECKPOINT: individual historical Excel identity, nine sheets and durable audit verified",
            "NATIVE INDIVIDUAL REPORT CONTROL ACCEPTANCE PASS",
            "NATIVE GROUP REPORT CONTROL ACCEPTANCE PASS",
            "NATIVE DIRECT GROUP REPORT ENTRY ACCEPTANCE PASS",
            "NATIVE PROBE CHECKPOINT: group historical site filter verified",
            "NATIVE PROBE CHECKPOINT: group historical status and movement filters verified",
            "NATIVE PROBE CHECKPOINT: output junction and ancestor redirection rejected",
            "NATIVE PROBE CHECKPOINT: group Excel destination-bound approval and stale-path rejection verified",
            "NATIVE PROBE CHECKPOINT: group Excel durable audit and rollback on audit failure verified",
            "NATIVE PROBE CHECKPOINT: group historical Excel selection, filter invalidation and four sheets verified",
        )),
        ("elseif ($env:NATIVE_SCENARIO -eq 'movements') {", "elseif ($env:NATIVE_SCENARIO -eq 'return') {", (
            "NATIVE MOVEMENTS PROBE PASS: independent encrypted movement history and durable logout",
            "NATIVE PROBE CHECKPOINT: bulk initial and revision, mixed selection rejection and excluded person verified",
            "NATIVE PROBE CHECKPOINT: individual historical Excel identity, nine sheets and durable audit verified",
            "NATIVE INDIVIDUAL REPORT CONTROL ACCEPTANCE PASS",
            "NATIVE GROUP REPORT CONTROL ACCEPTANCE PASS",
            "NATIVE PROBE CHECKPOINT: movement fixture published real prior individual and group workbooks",
            "NATIVE PROBE CHECKPOINT: populated separation and same-day return rejection verified",
            "NATIVE SEPARATION REVIEW ACCEPTANCE PASS",
            "NATIVE PROBE CHECKPOINT: historical group date boundaries and invalid period rejection verified",
            "NATIVE PROBE CHECKPOINT: populated external and internal group movement filters verified",
            "NATIVE EXTERNAL PERSON LOOKUP ACCEPTANCE PASS",
            "NATIVE SINGLE INTERNAL TRANSFER ENTRY ACCEPTANCE PASS",
            "NATIVE SINGLE EXTERNAL TRANSFER ENTRY ACCEPTANCE PASS",
            "NATIVE PROBE CHECKPOINT: populated internal movement report and Excel type filters verified",
            "NATIVE SITE CATALOGUE REVIEW ACCEPTANCE PASS",
            "NATIVE SITE RENAME RETIREMENT REVIEW ACCEPTANCE PASS",
            "NATIVE PROBE CHECKPOINT: populated cross-site group exclusion and Excel previews verified",
        )),
    ):
        leg = native.split(left,1)[-1].split(right,1)[0]
        if left not in native or right not in native or "$process.WaitForExit(1200000)" not in leg:
            problems.append("Missing bounded native split scenario: "+left)
        for marker in markers:
            if ("$output.Contains('" + marker + "')") not in leg:
                problems.append("Missing required scenario checkpoint: "+marker)
    if "-ArgumentList '--movements'" in package:
        problems.append("Movements acceptance belongs before package job")
    if "-ArgumentList '--archive-roles'" in package:
        problems.append("Archive roles acceptance belongs before package job")
    if "-ArgumentList '--external-batch'" in package:
        problems.append("External batch acceptance belongs before package job")
    for token in (
        "await RunBulkAsync(app, externalBatchOnly: true);",
        "if (externalBatchOnly)",
        "external batch partition durable founder logout and scrubbed attendance",
        "external batch all-sites actual entry denied",
        "external batch direct all-sites entry denied",
        "external batch exact two prepared identities",
        "external batch seeded three active linked accounts and two sessions",
        "external batch linked session resolves before transfer",
        "external batch actual RTL current-page selection starts empty",
        "external batch highlighting is not consent",
        "external batch rejects short destination",
        "external batch exact selection needs preview",
        "external batch canonical exact preview without approval",
        "external batch identity consent alone insufficient",
        "external batch actual dual consent enables confirmation",
        "external batch destination change invalidates both consents without writes",
        "external batch fresh exact preview needs both consents",
        "external batch verified single two-person receipt",
        "external batch atomic durable transfers and account suspensions preserve attendance and excluded person",
        "external batch linked session no longer resolves",
        "external batch founder session unaffected",
        "external batch close scrubs approval and active roster reconciles exclusion",
        "NATIVE BULK EXTERNAL TRANSFER ATOMIC ACCEPTANCE PASS",
        "NATIVE EXTERNAL BATCH PROBE PASS: independent encrypted transfer and account lifecycle",
    ):
        require("windows_probe", token, "Missing isolated external batch evidence: "+token)
    for token in (
        "await ProbeMovementArchiveReadbackAsync(presenter, bulkVm, db, external: true);",
        "await ProbeMovementArchiveReadbackAsync(presenter, bulkVm, db, external: false);",
        "await VerifyMovementArchiveLogoutAsync(bulkVm.Administration.Archive, staleMovement);",
        "movement archive actual RTL immutable grid and bounded pagination",
        "movement archive exact two historical identities type and destination",
        "movement archive exact durable snapshot fields",
        "movement archive independent readback covers both movements",
        "movement archive actual bound historical detail and actor",
        "movement archive detail close scrubs evidence",
        "movement archive refreshed rows reject stale detail reference",
        "movement archive direct stale detail rejected",
        "movement archive opposite type filter empty",
        "movement archive return filter excludes external transfers",
        "movement archive excluded person search empty",
        "movement archive exact number search returns original movement",
        "movement archive populated detail ready for logout privacy",
        "movement archive filters and detail leave all durable counts unchanged",
        "movement archive close clears internal history",
        "movement archive logout scrubs rows filters detail and disables commands",
        "movement archive stale direct calls cannot restore logged-out history",
        "NATIVE INTERNAL MOVEMENT ARCHIVE ACCEPTANCE PASS",
        "NATIVE EXTERNAL MOVEMENT ARCHIVE LOGOUT ACCEPTANCE PASS",
    ):
        require("windows_probe", token, "Missing movement archive runtime evidence: "+token)
    for token in ("await RunBulkAsync(app, archiveRolesOnly: true);", "if (archiveRolesOnly)", "archive partition three durable logouts and scrubbed attendance"):
        require("windows_probe", token, "Missing isolated archive roles evidence: "+token)
    require("windows_probe", "NATIVE PROBE CHECKPOINT: empty historical period Excel publication and independent readback verified", "Missing empty period workbook checkpoint")
    require("release", "NATIVE PROBE CHECKPOINT: empty historical period Excel publication and independent readback verified", "Release must require empty period workbook checkpoint")
    require("windows_probe", "NATIVE PROBE CHECKPOINT: multi-page group selection and exact Excel approval verified", "Missing multi-page group selection checkpoint")
    require("release", "NATIVE PROBE CHECKPOINT: multi-page group selection and exact Excel approval verified", "Release must require multi-page group selection checkpoint")
    require("windows_probe", "NATIVE DASHBOARD PAGINATION ACCEPTANCE PASS", "Missing Dashboard pagination runtime checkpoint")
    require("release", "-not $output.Contains('NATIVE DASHBOARD PAGINATION ACCEPTANCE PASS') -or", "Release must require Dashboard pagination runtime checkpoint")
    require("windows_probe", "automatic register empty canonical counter and bound button", "Missing mandatory automatic register empty acceptance evidence")
    require("windows_probe", "automatic register real empty RTL grid without fabricated attendance", "Missing mandatory automatic register empty acceptance evidence")
    require("windows_probe", "automatic register empty selection denies review and pagination", "Missing mandatory automatic register empty acceptance evidence")
    require("windows_probe", "automatic register select empty page cannot enable review", "Missing mandatory automatic register empty acceptance evidence")
    require("windows_probe", "automatic register invalid search rejects without stale rows", "Missing mandatory automatic register empty acceptance evidence")
    require("windows_probe", "automatic register close scrubs state and disables commands", "Missing mandatory automatic register empty acceptance evidence")
    require("windows_probe", "automatic register read and invalid search preserve durable records and audit", "Missing mandatory automatic register empty acceptance evidence")
    require("windows_probe", "NATIVE AUTO REGISTER EMPTY ACCEPTANCE PASS", "Missing mandatory automatic register empty acceptance evidence")
    require("release", "'NATIVE AUTO REGISTER EMPTY ACCEPTANCE PASS',", "Release must require automatic register runtime checkpoint")
    require("windows_probe", "unified lookup starts closed and authorized", "Missing mandatory unified person lookup acceptance evidence")
    require("windows_probe", "unified lookup empty term denies search", "Missing mandatory unified person lookup acceptance evidence")
    require("windows_probe", "unified lookup exact canonical identity and organizational status", "Missing mandatory unified person lookup acceptance evidence")
    require("windows_probe", "unified lookup bound results grid exists", "Missing mandatory unified person lookup acceptance evidence")
    require("windows_probe", "unified lookup actual RTL read-only grid matches identity", "Missing mandatory unified person lookup acceptance evidence")
    require("windows_probe", "unified lookup term edit immediately revokes old results", "Missing mandatory unified person lookup acceptance evidence")
    require("windows_probe", "unified lookup unmatched term returns canonical empty result", "Missing mandatory unified person lookup acceptance evidence")
    require("windows_probe", "unified lookup close scrubs results and denies stale search", "Missing mandatory unified person lookup acceptance evidence")
    require("windows_probe", "unified lookup remains independent of roster and durable attendance and audit", "Missing mandatory unified person lookup acceptance evidence")
    require("windows_probe", "NATIVE UNIFIED PERSON LOOKUP ACCEPTANCE PASS", "Missing mandatory unified person lookup acceptance evidence")
    require("release", "'NATIVE UNIFIED PERSON LOOKUP ACCEPTANCE PASS',", "Release must require unified person lookup runtime checkpoint")
    require("windows_probe", "separated lookup starts outside active force", "Missing separated person lookup runtime acceptance evidence")
    require("windows_probe", "separated Arabic lookup preserves exact original identity and inactive status", "Missing separated person lookup runtime acceptance evidence")
    require("windows_probe", "separated lookup actual bound grid", "Missing separated person lookup runtime acceptance evidence")
    require("windows_probe", "separated lookup displays original inactive row in RTL grid", "Missing separated person lookup runtime acceptance evidence")
    require("windows_probe", "separated lookup close clears private data and leaves active force empty", "Missing separated person lookup runtime acceptance evidence")
    require("windows_probe", "separated lookup preserves durable separation attendance and audit", "Missing separated person lookup runtime acceptance evidence")
    require("windows_probe", "NATIVE SEPARATED PERSON LOOKUP ACCEPTANCE PASS", "Missing separated person lookup runtime acceptance evidence")
    require("release", "$output.Contains('NATIVE SEPARATED PERSON LOOKUP ACCEPTANCE PASS')", "Release must require separated lookup runtime evidence")
    require("windows_probe", "bounded lookup fixture has 101 matching encrypted identities", "Missing mandatory bounded person lookup runtime evidence")
    require("windows_probe", "bounded lookup returns exactly 50 distinct matching active identities", "Missing mandatory bounded person lookup runtime evidence")
    require("windows_probe", "bounded lookup real RTL grid contains only returned identities", "Missing mandatory bounded person lookup runtime evidence")
    require("windows_probe", "bounded lookup term edit removes stale capped results", "Missing mandatory bounded person lookup runtime evidence")
    require("windows_probe", "bounded lookup exact search reaches identity beyond first page", "Missing mandatory bounded person lookup runtime evidence")
    require("windows_probe", "bounded lookup close preserves roster paging and durable records", "Missing mandatory bounded person lookup runtime evidence")
    require("windows_probe", "NATIVE PERSON LOOKUP LIMIT ACCEPTANCE PASS", "Missing mandatory bounded person lookup runtime evidence")
    require("windows_probe", "bounded lookup bound results grid exists", "Missing mandatory bounded person lookup runtime evidence")
    require("release", "$output.Contains('NATIVE PERSON LOOKUP LIMIT ACCEPTANCE PASS')", "Release must require bounded lookup runtime evidence")
    require("windows_probe", "archived lookup fixture has durable inactive identity without assignment", "Missing archived lookup logout runtime evidence")
    require("windows_probe", "archived lookup excludes synthetic archive from active dashboard", "Missing archived lookup logout runtime evidence")
    require("windows_probe", "archived lookup exact number returns canonical archived identity", "Missing archived lookup logout runtime evidence")
    require("windows_probe", "archived lookup actual RTL read-only grid contains original identity", "Missing archived lookup logout runtime evidence")
    require("windows_probe", "archived lookup preserves durable personnel attendance movement and audit", "Missing archived lookup logout runtime evidence")
    require("windows_probe", "archived lookup logout scrubs populated results and denies stale commands", "Missing archived lookup logout runtime evidence")
    require("windows_probe", "NATIVE ARCHIVED PERSON LOOKUP LOGOUT ACCEPTANCE PASS", "Missing archived lookup logout runtime evidence")
    require("windows_probe", "archived lookup bound grid exists", "Missing archived lookup logout runtime evidence")
    require("release", "$output.Contains('NATIVE ARCHIVED PERSON LOOKUP LOGOUT ACCEPTANCE PASS')", "Release must require archived lookup logout runtime evidence")
    require("windows_probe", "populated register fixture retains two reviewed manual records", "Missing populated auto register acceptance evidence")
    require("windows_probe", "populated register canonical scheduler prepares only omitted identity", "Missing populated auto register acceptance evidence")
    require("windows_probe", "populated register durable scheduler evidence matches omitted identity", "Missing populated auto register acceptance evidence")
    require("windows_probe", "populated register actual dashboard automatic counter", "Missing populated auto register acceptance evidence")
    require("windows_probe", "populated register real RTL grid matches persisted scheduler record", "Missing populated auto register acceptance evidence")
    require("windows_probe", "populated register selection cannot close without clearing", "Missing populated auto register acceptance evidence")
    require("windows_probe", "populated register exact search excludes manual identity", "Missing populated auto register acceptance evidence")
    require("windows_probe", "populated register close clears selection and preserves durable records", "Missing populated auto register acceptance evidence")
    require("windows_probe", "NATIVE AUTO REGISTER POPULATED ACCEPTANCE PASS", "Missing populated auto register acceptance evidence")
    require("windows_probe", "populated register selects exactly automatic identity", "Missing populated auto register acceptance evidence")
    require("windows_probe", "populated register clearing selection denies review", "Missing populated auto register acceptance evidence")
    require("windows_probe", "populated register clear search restores exact automatic identity", "Missing populated auto register acceptance evidence")
    require("release", "$output.Contains('NATIVE AUTO REGISTER POPULATED ACCEPTANCE PASS')", "Release must require populated auto register acceptance")
    require("windows_probe", "automatic revision opens exact selected identity without implicit commit", "Missing automatic revision runtime evidence")
    require("windows_probe", "automatic revision preview shows original automatic status", "Missing automatic revision runtime evidence")
    require("windows_probe", "automatic revision cancelled preview leaves records and audit unchanged", "Missing automatic revision runtime evidence")
    require("windows_probe", "automatic revision confirmed receipt is single use", "Missing automatic revision runtime evidence")
    require("windows_probe", "automatic revision durable row preserves automatic origin and manual correction", "Missing automatic revision runtime evidence")
    require("windows_probe", "automatic revision durable history and audit identify only selected person", "Missing automatic revision runtime evidence")
    require("windows_probe", "automatic revision register refresh shows corrected status and clears selection", "Missing automatic revision runtime evidence")
    require("windows_probe", "automatic revision close and dashboard refresh reconcile revised totals", "Missing automatic revision runtime evidence")
    require("windows_probe", "NATIVE AUTO REGISTER REVISION ACCEPTANCE PASS", "Missing automatic revision runtime evidence")
    require("windows_probe", "automatic revision starts from canonical saved row", "Missing automatic revision runtime evidence")
    require("windows_probe", "automatic revision cancellation retains explicitly selected row", "Missing automatic revision runtime evidence")
    require("windows_probe", "automatic revision fresh preview is read only and bound to same identity", "Missing automatic revision runtime evidence")
    require("release", "$output.Contains('NATIVE AUTO REGISTER REVISION ACCEPTANCE PASS')", "Release must require automatic revision acceptance")
    require("windows_probe", "automatic leave requires explicit dates", "Missing automatic bounded leave runtime evidence")
    require("windows_probe", "automatic leave rejects missing and reversed dates", "Missing automatic bounded leave runtime evidence")
    require("windows_probe", "automatic leave edit invalidates preliminary approval", "Missing automatic bounded leave runtime evidence")
    require("windows_probe", "automatic leave fresh preview matches inclusive dates and original identity", "Missing automatic bounded leave runtime evidence")
    require("windows_probe", "automatic leave preview leaves durable records unchanged", "Missing automatic bounded leave runtime evidence")
    require("windows_probe", "automatic leave confirmed exactly once with verified receipt", "Missing automatic bounded leave runtime evidence")
    require("windows_probe", "automatic leave durable range and history match approved person and dates", "Missing automatic bounded leave runtime evidence")
    require("windows_probe", "automatic leave refresh reconciles register and dashboard totals", "Missing automatic bounded leave runtime evidence")
    require("windows_probe", "NATIVE AUTO REGISTER BOUNDED LEAVE ACCEPTANCE PASS", "Missing automatic bounded leave runtime evidence")
    require("windows_probe", "automatic leave starts without any existing ranges", "Missing automatic bounded leave runtime evidence")
    require("windows_probe", "automatic leave missing dates rejected", "Missing automatic bounded leave runtime evidence")
    require("windows_probe", "automatic leave preliminary valid preview", "Missing automatic bounded leave runtime evidence")
    require("windows_probe", "automatic leave register retains original provenance", "Missing automatic bounded leave runtime evidence")
    require("release", "$output.Contains('NATIVE AUTO REGISTER BOUNDED LEAVE ACCEPTANCE PASS')", "Release must require automatic bounded leave acceptance")
    require("windows_probe", "automatic permission begins with original active leave", "Missing automatic permission replacement runtime evidence")
    require("windows_probe", "automatic permission never inherits prior leave dates", "Missing automatic permission replacement runtime evidence")
    require("windows_probe", "automatic permission preview matches original identity and inclusive replacement dates", "Missing automatic permission replacement runtime evidence")
    require("windows_probe", "automatic permission preview preserves active leave without durable writes", "Missing automatic permission replacement runtime evidence")
    require("windows_probe", "automatic permission confirmed exactly once with verified receipt", "Missing automatic permission replacement runtime evidence")
    require("windows_probe", "automatic permission replaces only active leave and preserves durable history", "Missing automatic permission replacement runtime evidence")
    require("windows_probe", "automatic permission register retains original provenance", "Missing automatic permission replacement runtime evidence")
    require("windows_probe", "automatic permission refresh reconciles register and dashboard totals", "Missing automatic permission replacement runtime evidence")
    require("windows_probe", "NATIVE AUTO REGISTER PERMISSION REPLACEMENT ACCEPTANCE PASS", "Missing automatic permission replacement runtime evidence")
    require("release", "$output.Contains('NATIVE AUTO REGISTER PERMISSION REPLACEMENT ACCEPTANCE PASS')", "Release must require automatic permission replacement acceptance")
    require("windows_probe", "automatic recovery opens real register with existing permission", "Missing automatic recovery runtime evidence")
    require("windows_probe", "automatic recovery preview is read only and identifies approved person", "Missing automatic recovery runtime evidence")
    require("windows_probe", "automatic recovery lost reply locks approved intent and requires explicit retry", "Missing automatic recovery runtime evidence")
    require("windows_probe", "automatic recovery first commit is durable despite missing UI receipt", "Missing automatic recovery runtime evidence")
    require("windows_probe", "automatic recovery never automatically retries or remints preview", "Missing automatic recovery runtime evidence")
    require("windows_probe", "automatic recovery explicit retry reuses exact token and operation and original audit receipt", "Missing automatic recovery runtime evidence")
    require("windows_probe", "automatic recovery replay does not duplicate durable history audit or receipt", "Missing automatic recovery runtime evidence")
    require("windows_probe", "automatic recovery refresh retains original automatic provenance", "Missing automatic recovery runtime evidence")
    require("windows_probe", "automatic recovery dashboard reconciles exactly one committed correction", "Missing automatic recovery runtime evidence")
    require("windows_probe", "Synthetic lost response after durable canonical commit.", "Missing automatic recovery runtime evidence")
    require("windows_probe", "NATIVE AUTO REGISTER LOST RECEIPT RECOVERY ACCEPTANCE PASS", "Missing automatic recovery runtime evidence")
    require("release", "$output.Contains('NATIVE AUTO REGISTER LOST RECEIPT RECOVERY ACCEPTANCE PASS')", "Release must require automatic lost receipt recovery acceptance")
    require("windows_probe", "automatic logout opens populated actual dashboard register", "Missing automatic logout privacy runtime evidence")
    require("windows_probe", "automatic logout starts with real uncommitted bounded approval and no durable mutation", "Missing automatic logout privacy runtime evidence")
    require("windows_probe", "automatic logout clears dashboard register rows counters and selection", "Missing automatic logout privacy runtime evidence")
    require("windows_probe", "automatic logout clears approval identity dates and stale commands", "Missing automatic logout privacy runtime evidence")
    require("windows_probe", "automatic logout independently verifies durable session revocation", "Missing automatic logout privacy runtime evidence")
    require("windows_probe", "automatic logout stale calls cannot restore private data or approval", "Missing automatic logout privacy runtime evidence")
    require("windows_probe", "automatic logout leaves all attendance history and receipts unchanged", "Missing automatic logout privacy runtime evidence")
    require("windows_probe", "NATIVE AUTO REGISTER LOGOUT PRIVACY ACCEPTANCE PASS", "Missing automatic logout privacy runtime evidence")
    require("release", "$output.Contains('NATIVE AUTO REGISTER LOGOUT PRIVACY ACCEPTANCE PASS')", "Release must require automatic register logout privacy acceptance")
    require("windows_probe", "archive same-day fixture independently proves current assignment", "Missing native archive same-day guard runtime evidence")
    require("windows_probe", "archive real RTL selection grid contains only current-page identity", "Missing native archive same-day guard runtime evidence")
    require("windows_probe", "removal.Options.Single().PersonId == person.PersonId", "Archive probe must use public option identity evidence")
    require("windows_probe", "removal.Options.Single().Number == person.ServiceNumberA", "Archive probe must use public option identity evidence")
    require("windows_probe", "removal.Options.Single().Revision == person.Revision", "Archive probe must use public option identity evidence")
    require("windows_probe", "archive explicit selection and reason require server preview", "Missing native archive same-day guard runtime evidence")
    require("windows_probe", "archive canonical preview blocks same-day assignment while retaining attendance evidence", "Missing native archive same-day guard runtime evidence")
    require("windows_probe", "archive review acknowledges identity and associated account suspension", "Missing native archive same-day guard runtime evidence")
    require("windows_probe", "archive acknowledgements cannot override canonical blocker", "Missing native archive same-day guard runtime evidence")
    require("windows_probe", "archive close scrubs blocked review without removing active identity", "Missing native archive same-day guard runtime evidence")
    require("windows_probe", "archive blocked preview leaves personnel attendance movements audits and receipts unchanged", "Missing native archive same-day guard runtime evidence")
    require("windows_probe", "NATIVE ROSTER ARCHIVE SAME DAY GUARD ACCEPTANCE PASS", "Missing native archive same-day guard runtime evidence")
    require("release", "'NATIVE ROSTER ARCHIVE SAME DAY GUARD ACCEPTANCE PASS'", "Release must require primary archive same-day guard acceptance")
    require("windows_probe", "eligible archive fixture has prior assignment and active linked account session", "Missing native eligible archive runtime evidence")
    require("windows_probe", "eligible archive current-page filter selects exact active identity", "Missing native eligible archive runtime evidence")
    require("windows_probe", "eligible archive option exposes exact public identity evidence", "Missing native eligible archive runtime evidence")
    require("windows_probe", "eligible archive canonical preview approves scope without writing business evidence", "Missing native eligible archive runtime evidence")
    require("windows_probe", "eligible archive identity acknowledgement alone cannot authorize", "Missing native eligible archive runtime evidence")
    require("windows_probe", "eligible archive requires both acknowledgements", "Missing native eligible archive runtime evidence")
    require("windows_probe", "eligible archive canonical receipt confirms one identity exactly once", "Missing native eligible archive runtime evidence")
    require("windows_probe", "eligible archive closes assignment prospectively and retains original identity history", "Missing native eligible archive runtime evidence")
    require("windows_probe", "eligible archive atomically suspends linked account and revokes only its session", "Missing native eligible archive runtime evidence")
    require("windows_probe", "eligible archive refresh removes identity from active roster", "Missing native eligible archive runtime evidence")
    require("windows_probe", "eligible archive archived roster retains exact original identity", "Missing native eligible archive runtime evidence")
    require("windows_probe", "eligible archive preserves prior attendance and movements and writes exact audits and receipt", "Missing native eligible archive runtime evidence")
    require("windows_probe", "NATIVE ROSTER ARCHIVE ELIGIBLE ACCOUNT ACCEPTANCE PASS", "Missing native eligible archive runtime evidence")
    require("release", "$output.Contains('NATIVE ROSTER ARCHIVE ELIGIBLE ACCOUNT ACCEPTANCE PASS')", "Release must require movements eligible archive acceptance")
    require("windows_probe", "eligible archive historical attendance record exists", "Missing archive historical attendance and authentication evidence")
    require("windows_probe", "eligible archive historical attendance is unique", "Missing archive historical attendance and authentication evidence")
    require("windows_probe", "eligible archive fixture contains target historical attendance snapshot", "Missing archive historical attendance and authentication evidence")
    require("windows_probe", "eligible archive linked session resolves before suspension", "Missing archive historical attendance and authentication evidence")
    require("windows_probe", "eligible archive previously resolvable nonce is rejected after suspension", "Missing archive historical attendance and authentication evidence")
    require("windows_probe", "eligible archive correct password cannot sign in after linked account suspension", "Missing archive historical attendance and authentication evidence")
    require("windows_probe", "eligible archive preserves all target historical attendance snapshot fields", "Missing archive historical attendance and authentication evidence")
    require("windows_probe", "NATIVE ROSTER ARCHIVE HISTORICAL ATTENDANCE AUTH ACCEPTANCE PASS", "Missing archive historical attendance and authentication evidence")
    require("release", "$output.Contains('NATIVE ROSTER ARCHIVE HISTORICAL ATTENDANCE AUTH ACCEPTANCE PASS')", "Release must require archive historical attendance and authentication acceptance")
    require("windows_probe", "mixed archive fixture independently proves two eligible and one same-day assignment", "Missing mixed archive runtime evidence")
    require("windows_probe", "mixed archive canonical blocker rejects entire three-member approval", "Missing mixed archive runtime evidence")
    require("windows_probe", "mixed archive acknowledgements cannot authorize partial batch", "Missing mixed archive runtime evidence")
    require("windows_probe", "mixed archive blocked batch leaves every member and durable write count unchanged", "Missing mixed archive runtime evidence")
    require("windows_probe", "mixed archive selection change invalidates blocked preview and acknowledgements", "Missing mixed archive runtime evidence")
    require("windows_probe", "mixed archive fresh canonical preview binds only two eligible identities", "Missing mixed archive runtime evidence")
    require("windows_probe", "mixed archive fresh dual acknowledgement authorizes exact eligible batch", "Missing mixed archive runtime evidence")
    require("windows_probe", "mixed archive verified receipt contains both and only approved members", "Missing mixed archive runtime evidence")
    require("windows_probe", "mixed archive commits both eligible members and preserves excluded individual and history", "Missing mixed archive runtime evidence")
    require("windows_probe", "mixed archive active roster reconciles excluded individual", "Missing mixed archive runtime evidence")
    require("windows_probe", "mixed archive archived roster reconciles both approved identities", "Missing mixed archive runtime evidence")
    require("windows_probe", "mixed archive writes exactly two audits and one atomic receipt without changing attendance or movement history", "Missing mixed archive runtime evidence")
    require("windows_probe", "NATIVE ROSTER ARCHIVE MIXED BATCH ACCEPTANCE PASS", "Missing mixed archive runtime evidence")
    require("windows_probe", "archive role founder obtains canonical eligible preview", "Missing mixed archive runtime evidence")
    require("windows_probe", "archive role founder dual approval is ready before logout", "Missing mixed archive runtime evidence")
    require("windows_probe", "archive role logout revokes founder and scrubs approved review", "Missing mixed archive runtime evidence")
    require("windows_probe", "archive role revoked founder preview cannot commit through real adapter", "Missing mixed archive runtime evidence")
    require("windows_probe", "archive role actual canonical supervisor login succeeds", "Missing mixed archive runtime evidence")
    require("windows_probe", "archive role supervisor cannot navigate or open removal", "Missing mixed archive runtime evidence")
    require("windows_probe", "archive role direct stale UI calls expose no administration or approval", "Missing mixed archive runtime evidence")
    require("windows_probe", "archive role supervisor direct adapter preview denied", "Missing mixed archive runtime evidence")
    require("windows_probe", "archive role supervisor direct adapter commit denied", "Missing mixed archive runtime evidence")
    require("windows_probe", "archive role forged privileged role cannot override stored supervisor role", "Missing mixed archive runtime evidence")
    require("windows_probe", "archive role rejected attempts preserve roster history and mutation evidence", "Missing mixed archive runtime evidence")
    require("windows_probe", "archive role supervisor logout revokes actual session", "Missing mixed archive runtime evidence")
    require("windows_probe", "NATIVE ROSTER ARCHIVE ROLE SESSION ACCEPTANCE PASS", "Missing mixed archive runtime evidence")
    require("windows_probe", "ordinary archive actual canonical administrator login succeeds", "Missing mixed archive runtime evidence")
    require("windows_probe", "ordinary archive distinct durable identity and nonce", "Missing mixed archive runtime evidence")
    require("windows_probe", "ordinary archive refuses previous founder approval without writes", "Missing mixed archive runtime evidence")
    require("windows_probe", "ordinary archive authorized navigation", "Missing mixed archive runtime evidence")
    require("windows_probe", "ordinary archive exact still-active target", "Missing mixed archive runtime evidence")
    require("windows_probe", "ordinary archive no inherited selection or approval", "Missing mixed archive runtime evidence")
    require("windows_probe", "ordinary archive fresh canonical session-bound preview", "Missing mixed archive runtime evidence")
    require("windows_probe", "ordinary archive single acknowledgement insufficient", "Missing mixed archive runtime evidence")
    require("windows_probe", "ordinary archive fresh dual approval authorizes commit", "Missing mixed archive runtime evidence")
    require("windows_probe", "ordinary archive verified exact canonical receipt", "Missing mixed archive runtime evidence")
    require("windows_probe", "ordinary archive exact durable write preserves actor and historical records", "Missing mixed archive runtime evidence")
    require("windows_probe", "ordinary archive reconciles archived roster and denies repeat", "Missing mixed archive runtime evidence")
    require("windows_probe", "ordinary archive logout revokes session and clears evidence", "Missing mixed archive runtime evidence")
    require("windows_probe", "NATIVE ROSTER ARCHIVE ORDINARY ADMIN ACCEPTANCE PASS", "Missing mixed archive runtime evidence")
    require("windows_probe", "archive visual all review controls realized", "Missing mixed archive runtime evidence")
    require("windows_probe", "archive visual RTL controls fit arranged presenter at ", "Missing mixed archive runtime evidence")
    require("windows_probe", "archive visual exact Arabic selection and review column headers", "Missing mixed archive runtime evidence")
    require("windows_probe", "archive visual resize preserves fresh preview and disabled confirmation", "Missing mixed archive runtime evidence")
    require("windows_probe", "archive visual actual acknowledgement controls", "Missing mixed archive runtime evidence")
    require("windows_probe", "archive visual actual confirmation enabled only after both acknowledgements", "Missing mixed archive runtime evidence")
    require("windows_probe", "(Width: 1024d, Height: 720d)", "Missing mixed archive runtime evidence")
    require("windows_probe", "control.TransformToAncestor(presenter).TransformBounds(", "Missing mixed archive runtime evidence")
    require("windows_probe", "NATIVE ROSTER ARCHIVE REVIEW LAYOUT ACCEPTANCE PASS", "Missing mixed archive runtime evidence")
    require("windows_probe", "bulk transfer all-sites entry denied", "Missing mixed archive runtime evidence")
    require("windows_probe", "bulk transfer direct all-sites entry denied", "Missing mixed archive runtime evidence")
    require("windows_probe", "bulk transfer destination canonical receipt", "Missing mixed archive runtime evidence")
    require("windows_probe", "bulk transfer actual RTL current-page options and no implicit selection", "Missing mixed archive runtime evidence")
    require("windows_probe", "bulk transfer excludes source from actual destination picker", "Missing mixed archive runtime evidence")
    require("windows_probe", "bulk transfer row highlight is not approval", "Missing mixed archive runtime evidence")
    require("windows_probe", "bulk transfer same-source destination rejected", "Missing mixed archive runtime evidence")
    require("windows_probe", "bulk transfer exact selection and destination require preview", "Missing mixed archive runtime evidence")
    require("windows_probe", "bulk transfer canonical exact preview without consent", "Missing mixed archive runtime evidence")
    require("windows_probe", "bulk transfer actual bound consent enables approval", "Missing mixed archive runtime evidence")
    require("windows_probe", "bulk transfer selection change invalidates preview and consent without writes", "Missing mixed archive runtime evidence")
    require("windows_probe", "bulk transfer fresh exact batch requires fresh consent", "Missing mixed archive runtime evidence")
    require("windows_probe", "bulk transfer one verified two-person receipt", "Missing mixed archive runtime evidence")
    require("windows_probe", "bulk transfer durable exact two movements one receipt and preserved attendance and excluded assignment", "Missing mixed archive runtime evidence")
    require("windows_probe", "bulk transfer close scrubs approved identities", "Missing mixed archive runtime evidence")
    require("windows_probe", "NATIVE BULK INTERNAL TRANSFER ATOMIC ACCEPTANCE PASS", "Missing mixed archive runtime evidence")
    require("release", "$output.Contains('NATIVE ROSTER ARCHIVE MIXED BATCH ACCEPTANCE PASS')", "Release must require mixed archive acceptance")
    require("release", "$output.Contains('NATIVE ROSTER ARCHIVE ROLE SESSION ACCEPTANCE PASS')", "Release must require mixed archive acceptance")
    require("release", "$output.Contains('NATIVE ROSTER ARCHIVE ORDINARY ADMIN ACCEPTANCE PASS')", "Release must require mixed archive acceptance")
    require("release", "$output.Contains('NATIVE ROSTER ARCHIVE REVIEW LAYOUT ACCEPTANCE PASS')", "Release must require mixed archive acceptance")
    require("release", "$output.Contains('NATIVE BULK INTERNAL TRANSFER ATOMIC ACCEPTANCE PASS')", "Release must require mixed archive acceptance")
    require("windows_probe", "external lookup begins with durable inactive identity and closed assignment", "Missing external person lookup runtime evidence")
    require("windows_probe", "external lookup exact number matches original transferred identity", "Missing external person lookup runtime evidence")
    require("windows_probe", "external lookup actual RTL read-only results grid", "Missing external person lookup runtime evidence")
    require("windows_probe", "external lookup close scrubs private results and preserves dashboard snapshot", "Missing external person lookup runtime evidence")
    require("windows_probe", "external lookup preserves durable movement attendance revisions and audit", "Missing external person lookup runtime evidence")
    require("windows_probe", "NATIVE EXTERNAL PERSON LOOKUP ACCEPTANCE PASS", "Missing external person lookup runtime evidence")
    require("windows_probe", "transfer entry starts with all sites and a loaded canonical directory", "Missing external person lookup runtime evidence")
    require("windows_probe", "transfer entry all-sites selection disables both actual transfer buttons", "Missing external person lookup runtime evidence")
    require("windows_probe", "transfer entry direct all-sites commands cannot open a review", "Missing external person lookup runtime evidence")
    require("windows_probe", "internal transfer RTL review shows exact identity and excludes source destination", "Missing external person lookup runtime evidence")
    require("windows_probe", "internal transfer rejects direct same-source destination", "Missing external person lookup runtime evidence")
    require("windows_probe", "internal transfer rejects unknown destination", "Missing external person lookup runtime evidence")
    require("windows_probe", "internal transfer real confirmation enabled only after canonical preview", "Missing external person lookup runtime evidence")
    require("windows_probe", "internal transfer close scrubs review and rejects obsolete row", "Missing external person lookup runtime evidence")
    require("windows_probe", "external transfer RTL review shows exact identity and hides internal selector", "Missing external person lookup runtime evidence")
    require("windows_probe", "external transfer rejects blank destination", "Missing external person lookup runtime evidence")
    require("windows_probe", "external transfer rejects one-character destination", "Missing external person lookup runtime evidence")
    require("windows_probe", "external transfer real confirmation enabled only after canonical preview", "Missing external person lookup runtime evidence")
    require("windows_probe", "external transfer close scrubs review and rejects obsolete row", "Missing external person lookup runtime evidence")
    require("windows_probe", "NATIVE SINGLE INTERNAL TRANSFER ENTRY ACCEPTANCE PASS", "Missing external person lookup runtime evidence")
    require("windows_probe", "NATIVE SINGLE EXTERNAL TRANSFER ENTRY ACCEPTANCE PASS", "Missing external person lookup runtime evidence")
    require("windows_probe", "external lookup bound grid exists", "Missing external person lookup runtime evidence")
    require("release", "$output.Contains('NATIVE EXTERNAL PERSON LOOKUP ACCEPTANCE PASS')", "Release must require external lookup runtime evidence")
    require("release", "$output.Contains('NATIVE SINGLE INTERNAL TRANSFER ENTRY ACCEPTANCE PASS')", "Release must require external lookup runtime evidence")
    require("release", "$output.Contains('NATIVE SINGLE EXTERNAL TRANSFER ENTRY ACCEPTANCE PASS')", "Release must require external lookup runtime evidence")
    require("windows_probe", "dashboard logout starts with a populated snapshot", "Missing mandatory Dashboard logout privacy evidence")
    require("windows_probe", "dashboard logout starts with enabled read commands", "Missing mandatory Dashboard logout privacy evidence")
    require("windows_probe", "dashboard logout removes all personnel and aggregate data", "Missing mandatory Dashboard logout privacy evidence")
    require("windows_probe", "dashboard logout resets search filters and pagination", "Missing mandatory Dashboard logout privacy evidence")
    require("windows_probe", "dashboard logout denies all read and navigation commands", "Missing mandatory Dashboard logout privacy evidence")
    require("windows_probe", "NATIVE DASHBOARD LOGOUT PRIVACY ACCEPTANCE PASS", "Missing mandatory Dashboard logout privacy evidence")
    require("release", "-not $output.Contains('NATIVE DASHBOARD LOGOUT PRIVACY ACCEPTANCE PASS') -or", "Release must require Dashboard logout privacy runtime checkpoint")
    require("windows_probe", "NATIVE PROBE CHECKPOINT: group Excel durable audit and rollback on audit failure verified", "Missing group audit runtime checkpoint")
    require("release", "NATIVE PROBE CHECKPOINT: group Excel durable audit and rollback on audit failure verified", "Release must require group audit runtime checkpoint")
    require("windows_probe", "NATIVE PROBE CHECKPOINT: group Excel destination-bound approval and stale-path rejection verified", "Missing group destination runtime checkpoint")
    require("release", "NATIVE PROBE CHECKPOINT: group Excel destination-bound approval and stale-path rejection verified", "Release must require group destination runtime checkpoint")
    require("windows_probe", "NATIVE PROBE CHECKPOINT: output junction and ancestor redirection rejected", "Missing junction safety runtime checkpoint")
    require("release", "NATIVE PROBE CHECKPOINT: output junction and ancestor redirection rejected", "Release must require junction safety checkpoint")
    require("tests", "[Fact]", "Native authentication xUnit coverage missing")
    if files["tests"].count("[Fact]") < 7:
        problems.append("Native authentication xUnit test cases reduced")
    if "public string Password" in files["vm"] or "public string SessionNonce" in files["vm"]:
        problems.append("ViewModel must never expose password or nonce as public UI state")
    if files["matrix"].count('"migrationState": "not_migrated"') != 69:
        problems.append("Do not claim operational screen conversion before native end-to-end parity")
    return problems


if __name__ == "__main__":
    files = {key:(ROOT/path).read_text(encoding="utf-8") for key,path in SOURCES.items()}
    issues=check(files)
    if issues: raise SystemExit("NATIVE AUTH PHASE1 CONTRACT FAIL:\n"+"\n".join(issues))
    # Reproduce the false positive and prove that neither class of evidence
    # can silently disappear under the corrected discriminator.
    for pattern, expected_issue in (
        (r'\("SELECT COUNT\(\*\)[^"\n]*", (?:\d+|[A-Za-z_]\w*(?: \+ \d+)?)\)', "primary: grouped SQL assertion count changed"),
        (r'await CountForStatusAsync\("SELECT COUNT\(\*\)[^"\n]*", createdId\) == 1', "Status catalogue: parameterized durable SQL assertion count or expected value changed"),
    ):
        changed = files.copy()
        if expected_issue.startswith("primary"):
            pattern = r'(?<!\w)' + pattern
        changed["windows_probe"], removed = re.subn(pattern, "true", changed["windows_probe"], count=1)
        assert removed == 1, "Missing SQL evidence mutation target"
        assert expected_issue in check(changed), "Removed SQL evidence was not rejected: " + expected_issue
    # Phase 12K.7 adds two groups and eleven exact SQL/expected tuples.
    # Removing a new SQL assertion must still fail the bulk inventory.
    changed = files.copy()
    new_tuple = "(\"SELECT COUNT(*) FROM Persons WHERE CurrentServiceNumberA='923451' AND ActiveFlag=0 AND OrganizationalStatus=3;\", 1),"
    # The same SQL is used elsewhere: scope the mutation to the new scenario.
    before, sep, tail = changed["windows_probe"].partition("// Exercise roster eligibility independently of duplicate-account denial.")
    assert sep and new_tuple in tail, "Missing inactive-roster SQL mutation target"
    changed["windows_probe"] = before + sep + tail.replace(new_tuple, "", 1)
    new_issues = check(changed)
    assert "bulk: grouped SQL assertion count changed" in new_issues
    assert "bulk: total grouped SQL assertion count changed" in new_issues
    for key,term in (
        ("login","{DynamicResource NativeAccentFill}"),
        ("theme_light",'x:Key="NativeAccentFill" Color="#0F766E"'),
        ("theme_dark",'x:Key="NativeAccentFill"'),
        ("theme_app",'Source="Themes/Light.xaml"'),
        ("attendance_review", "AuditEventId, Mode=OneWay"),
        ("windows_probe", "await ProbeAttendanceAsync(window, vm);"),
        ("windows_probe", "await ProbeAdministrationAsync(window, vm);"),
        ("windows_probe", "await ProbeReportsAndSettingsAsync(window, vm);"),
        ("windows_probe", "await ProbePersonnelWritesAsync(window, vm, db);"),
        ("windows_probe", "await ProbeStatusCatalogueAsync(presenter, vm, db);"),
        ("windows_probe", "status actual RTL catalogue contains canonical active definitions"),
        ("windows_probe", "status grid displays the canonical rows"),
        ("windows_probe", "status invalid name and color denied"),
        ("windows_probe", "status field drift revokes approval"),
        ("windows_probe", "status actual edit binds exact selected identity without automatic approval"),
        ("windows_probe", "status withdrawing acknowledgement revokes confirmation"),
        ("windows_probe", "status close scrubs catalogue and denies stale row"),
        ("windows_probe", "status preview and cancel preserve definitions history and audit"),
        ("windows_probe", "NATIVE STATUS CATALOGUE REVIEW ACCEPTANCE PASS"),
        ("release", "NATIVE STATUS CATALOGUE REVIEW ACCEPTANCE PASS"),
        ("windows_probe", "await ProbeStatusCatalogueCommitsAsync((ContentControl)window.Content, vm, db);"),
        ("windows_probe", "status create durable definition history and exact audit"),
        ("windows_probe", "status update closes old interval without rewriting history and adds one audit"),
        ("windows_probe", "status logical deactivation retains identity and history with exactly one audit"),
        ("windows_probe", "status canonical default protection rejects actual confirmed disable without durable mutation"),
        ("windows_probe", "status mutations preserve complete attendance and revision snapshots with three exact audits"),
        ("windows_probe", "NATIVE STATUS CATALOGUE COMMIT ACCEPTANCE PASS"),
        ("release", "NATIVE STATUS CATALOGUE COMMIT ACCEPTANCE PASS"),
        ("windows_probe", "await ProbeAttendanceWritesAsync(window, vm, db, attendanceClock);"),
        ("windows_probe", "await ProbeBoundedAttendanceAsync(window, vm, db, attendanceClock);"),
        ("windows_probe", "await ProbeScheduledRangesAsync(db);"),
        ("windows_probe", "await RunBulkAsync(app);"),
        ("windows_probe", "await ProbeMonthlyExcelAsync(presenter, bulkVm, db, outputFolder);"),
        ("windows_probe", "await ProbeIndividualExcelAsync(presenter, bulkVm, db, outputFolder);"),
        ("windows_probe", "individual report actual RTL controls and export entry"),
        ("windows_probe", "individual report displays exact historical attendance row"),
        ("windows_probe", "individual report actual confirmation enabled after preview"),
        ("windows_probe", "group report actual RTL controls and export entry"),
        ("windows_probe", "group report displays exact approved historical rows"),
        ("windows_probe", "group report actual confirmation enabled after preview"),
        ("windows_probe", "NATIVE INDIVIDUAL REPORT CONTROL ACCEPTANCE PASS"),
        ("windows_probe", "NATIVE GROUP REPORT CONTROL ACCEPTANCE PASS"),
        ("release", "NATIVE INDIVIDUAL REPORT CONTROL ACCEPTANCE PASS"),
        ("release", "NATIVE GROUP REPORT CONTROL ACCEPTANCE PASS"),
        ("release", "NATIVE DIRECT GROUP REPORT ENTRY ACCEPTANCE PASS"),
        ("windows_probe", "NATIVE DIRECT GROUP REPORT ENTRY ACCEPTANCE PASS"),
        ("windows_probe", "direct group entry displays picker without report or publication"),
        ("windows_probe", "ExecuteBoundButton(presenter, vm.OpenGroupReportEntryCommand)"),
        ("windows_probe", "await ProbeGroupExcelAsync(presenter, bulkVm, db, outputFolder);"),
        ("windows_probe", "visible group selection alone is not approval"),
        ("group_view", "عند إتاحة التنقل بين الصفحات، أضف المحددين صراحة من كل صفحة؛ الحد الأقصى 100 فرد."),
        ("windows_probe", "group selected identity has an enabled bound removal button"),
        ("windows_probe", "group membership removal invalidates old report and Excel approval without publication"),
        ("windows_probe", "group reselecting removed identity requires explicit approval"),
        ("windows_probe", "group reapproval restores exact identities but not stale report"),
        ("windows_probe", "group repeated approval cannot duplicate identity"),
        ("windows_probe", "group fresh report after membership change"),
        ("windows_probe", "group fresh export review after membership change creates no files"),
        ("windows_probe", "changed group period invalidates report and Excel approval"),
        ("windows_probe", "group historical filter controls expose canonical choices"),
        ("windows_probe", "group historical status filter revokes old Excel approval"),
        ("windows_probe", "group movement filter preserves approved identities without stale report"),
        ("windows_probe", "group historical filters retain exact dates identities and canonical totals"),
        ("windows_probe", "group filtered Excel review binds exact historical filters and writes nothing"),
        ("windows_probe", "NATIVE PROBE CHECKPOINT: group historical status and movement filters verified"),
        ("release", "NATIVE PROBE CHECKPOINT: group historical status and movement filters verified"),
        ("windows_probe", "group site filter exposes saved historical site identity"),
        ("windows_probe", "group site change invalidates previous review without changing approved identities"),
        ("windows_probe", "group site scoped report reconciles saved attendance and selected persons"),
        ("windows_probe", "group site scoped Excel preview exactly matches reviewed filters without publication"),
        ("windows_probe", "NATIVE PROBE CHECKPOINT: group historical site filter verified"),
        ("release", "NATIVE PROBE CHECKPOINT: group historical site filter verified"),
        ("windows_probe", "await ProbeCrossSiteGroupAsync(presenter, bulkVm, db, outputFolder);"),
        ("windows_probe", "cross-site begins with previously loaded original catalogue"),
        ("windows_probe", "site actual RTL catalogue contains canonical definitions"),
        ("windows_probe", "site catalogue displays exact canonical rows"),
        ("windows_probe", "site protected unspecified identity denies rename and retirement"),
        ("windows_probe", "site short name denied"),
        ("windows_probe", "site reserved name denied"),
        ("windows_probe", "site changed name revokes review"),
        ("windows_probe", "site cancelled review preserves definitions history and audit"),
        ("windows_probe", "site closed catalogue scrubs review and rejects stale identity"),
        ("windows_probe", "NATIVE SITE CATALOGUE REVIEW ACCEPTANCE PASS"),
        ("release", "NATIVE SITE CATALOGUE REVIEW ACCEPTANCE PASS"),
        ("windows_probe", "await ProbeSiteRenameRetirementReviewAsync(presenter, admin, db, secondSite, secondSiteName, false);"),
        ("windows_probe", "await ProbeSiteRenameRetirementReviewAsync(presenter, admin, db, secondSite, secondSiteName, true);"),
        ("windows_probe", "site rename binds selected identity without approval"),
        ("windows_probe", "site rename review exposes stable identity and previous name"),
        ("windows_probe", "site rename drift revokes approval"),
        ("windows_probe", "site retirement exact RTL source and unapproved confirmation"),
        ("windows_probe", "site retirement canonical impact matches exact empty or same-day populated site"),
        ("windows_probe", "site retirement same-day assignment blocks confirmation even with consent"),
        ("windows_probe", "site retirement eligible preview requires explicit bound consent"),
        ("windows_probe", "site retirement withdrawing consent revokes confirmation"),
        ("windows_probe", "site retirement cancellation scrubs identity and approval"),
        ("windows_probe", "site cancelled catalogue rejects stale row"),
        ("windows_probe", "site rename and retirement reviews preserve canonical definitions history assignments attendance and audits"),
        ("windows_probe", "NATIVE SITE RENAME RETIREMENT REVIEW ACCEPTANCE PASS"),
        ("release", "NATIVE SITE RENAME RETIREMENT REVIEW ACCEPTANCE PASS"),
        ("windows_probe", "await RunBulkAsync(app, siteCommitsOnly: true);"),
        ("windows_probe", "await RunBulkAsync(app, rosterCommitsOnly: true);"),
        ("windows_probe", "await RunBulkAsync(app, importPreviewOnly: true);"),
        ("windows_probe", "if (importPreviewOnly)"),
        ("windows_probe", "await ProbeNativeImportPreviewAsync(presenter, bulkVm, db);"),
        ("windows_probe", "await RunBulkAsync(app, importPreviewOnly: true, importCommit: true);"),
        ("windows_probe", "await RunBulkAsync(app, importPreviewOnly: true, importCommit: true, importIssuesExport: true);"),
        ("windows_probe", "await RunBulkAsync(app, rosterExportRoute: true);"),
        ("windows_probe", "await RunBulkAsync(app, rosterExportRoute: true, rosterExportCancel: true);"),
        ("windows_probe", "await ProbeRosterExportCancelAsync(presenter, bulkVm, db, outputFolder);"),
        ("windows_probe", "await RunBulkAsync(app, accountReviewOnly: true);"),
        ("windows_probe", "await ProbeAccountCreateReviewAsync(presenter, bulkVm, db);"),
        ("windows_probe", "await RunBulkAsync(app, accountReviewOnly: true, accountCommit: true);"),
        ("windows_probe", "await ProbeAccountCreateReviewAsync(presenter, bulkVm, db, accountPassword);"),
        ("windows_probe", "await RunBulkAsync(app, accountRolesOnly: true);"),
        ("windows_probe", "await ProbeAccountRolesAsync(presenter, bulkVm, db, services, backend, outputFolder);"),
        ("windows_probe", "await RunBulkAsync(app, accountPasswordOnly: true);"),
        ("windows_probe", "await ProbeAccountPasswordAsync(presenter, bulkVm, db, services, backend, secret);"),
        ("windows_probe", "await RunBulkAsync(app, accountLifecycleOnly: true);"),
        ("windows_probe", "await ProbeAccountLifecycleAsync(presenter, bulkVm, db, services, backend, secret);"),
        ("windows_probe", "account eligibility real competing active account"),
        ("windows_probe", "account eligibility competing account rejects native reactivation"),
        ("windows_probe", "account eligibility rejection preserves all durable counts"),
        ("windows_probe", "account eligibility refreshed original still disabled"),
        ("windows_probe", "account eligibility denied original login after rejection"),
        ("windows_probe", "account eligibility competing account remains usable"),
        ("windows_probe", "account eligibility final session revoked"),
        ("windows_probe", "inactive roster eligibility separation suspends all linked accounts"),
        ("windows_probe", "inactive roster eligibility canonical creation denied"),
        ("windows_probe", "inactive roster eligibility canonical reactivation denied"),
        ("windows_probe", "inactive roster eligibility active search positive control"),
        ("windows_probe", "inactive roster eligibility native search excludes separated person"),
        ("windows_probe", "inactive roster eligibility native reactivation denied"),
        ("windows_probe", "inactive roster eligibility rejected mutations preserve durable evidence"),
        ("windows_probe", "inactive roster eligibility both suspended credentials denied"),
        ("windows_probe", "NATIVE INACTIVE ROSTER ACCOUNT ELIGIBILITY PASS"),
        ("windows_probe", "account lifecycle founder protected"),
        ("windows_probe", "account lifecycle actual row action requires explicit preview"),
        ("windows_probe", "account lifecycle non-password actions hide password controls"),
        ("windows_probe", "account lifecycle canceled deactivate writes nothing"),
        ("windows_probe", "account lifecycle verified exact state transition receipt"),
        ("windows_probe", "account lifecycle refreshed state rejects stale rows and clears review"),
        ("windows_probe", "account lifecycle deactivation preserves account and prior session revocation"),
        ("windows_probe", "account lifecycle disabled row permits only reactivation"),
        ("windows_probe", "account lifecycle disabled account login denied"),
        ("windows_probe", "account lifecycle missing reason denied"),
        ("windows_probe", "account lifecycle changed reason revokes approval without writes"),
        ("windows_probe", "account lifecycle changed reason explicitly reviewed"),
        ("windows_probe", "account lifecycle exact two state commits preserve identity credentials history and revoked session"),
        ("windows_probe", "account lifecycle reactivated account accepts original credentials and role"),
        ("windows_probe", "account lifecycle reactivation issues fresh session only"),
        ("windows_probe", "account lifecycle durable final logout and scrub"),
        ("windows_probe", "NATIVE ACCOUNT LIFECYCLE ACCEPTANCE PASS"),
        ("windows_probe", "NATIVE ACCOUNT LIFECYCLE PROBE PASS: explicit deactivate reactivate and durable login"),
        ("release", "-ArgumentList '--account-lifecycle'"),
        ("release", "NATIVE ACCOUNT LIFECYCLE ACCEPTANCE PASS"),
        ("release", "NATIVE INACTIVE ROSTER ACCOUNT ELIGIBILITY PASS"),
        ("release", "NATIVE ACCOUNT LIFECYCLE PROBE PASS: explicit deactivate reactivate and durable login"),
        ("windows_probe", "account password original credentials authenticate"),
        ("windows_probe", "account password founder self modification denied"),
        ("windows_probe", "account password stale row rejected"),
        ("windows_probe", "account password real row action and explicit preview required"),
        ("windows_probe", "account password exact reviewed identity and revision"),
        ("windows_probe", "account password actual WPF confirm"),
        ("windows_probe", "account password mismatch denies rotation without writes"),
        ("windows_probe", "account password verified receipt and cleared secrets"),
        ("windows_probe", "account password credential hash and salt rotate without identity change"),
        ("windows_probe", "account password exactly one rotation audit receipt and prior session remains revoked"),
        ("windows_probe", "account password refreshed grid rejects old revision and clears review"),
        ("windows_probe", "account password old credentials denied after rotation"),
        ("windows_probe", "account password new credentials authenticate with unchanged role"),
        ("windows_probe", "account password final logout durable and review scrubbed"),
        ("windows_probe", "NATIVE ACCOUNT PASSWORD ACCEPTANCE PASS"),
        ("windows_probe", "NATIVE ACCOUNT PASSWORD PROBE PASS: credential rotation and identity preservation"),
        ("release", "-ArgumentList '--account-password'"),
        ("release", "NATIVE ACCOUNT PASSWORD ACCEPTANCE PASS"),
        ("release", "NATIVE ACCOUNT PASSWORD PROBE PASS: credential rotation and identity preservation"),
        ("windows_probe", "account roles exact permitted role choices"),
        ("windows_probe", "account roles rejects ordinary-admin elevation in native review"),
        ("windows_probe", "account roles canonical service denies escalation without writes"),
        ("windows_probe", "account roles verified native creation receipt and cleared passwords"),
        ("windows_probe", "account roles real ordinary-admin login"),
        ("windows_probe", "account roles ordinary admin cannot discover founder or own account"),
        ("windows_probe", "account roles founder search remains hidden"),
        ("windows_probe", "account roles ordinary catalogue exposes only created supervisor"),
        ("windows_probe", "account roles durable supervisor attribution"),
        ("windows_probe", "account roles durable ordinary-admin attribution"),
        ("windows_probe", "account roles exactly two account commits and no attendance mutation"),
        ("windows_probe", "account roles durable logout and account state scrub"),
        ("windows_probe", "account roles created supervisor cannot manage users"),
        ("windows_probe", "account roles three canonical logouts"),
        ("windows_probe", "NATIVE ORDINARY ADMIN ACCOUNT ACCEPTANCE PASS"),
        ("windows_probe", "NATIVE ACCOUNT ROLES PROBE PASS: constrained creation and durable logout"),
        ("release", "-ArgumentList '--account-roles'"),
        ("release", "NATIVE ORDINARY ADMIN ACCOUNT ACCEPTANCE PASS"),
        ("release", "NATIVE AUDIT ROLE BOUNDARIES ACCEPTANCE PASS"),
        ("release", "NATIVE SETTINGS ROLE BOUNDARIES ACCEPTANCE PASS"),
        ("release", "NATIVE ATTENDANCE CLOCK COMMITS ACCEPTANCE PASS"),
        ("release", "NATIVE DEFAULT STATUS COMMIT ACCEPTANCE PASS"),
        ("release", "NATIVE BACKUP SCHEDULE COMMIT ACCEPTANCE PASS"),
        ("release", "NATIVE MONTHLY EXPORT SCHEDULE COMMIT ACCEPTANCE PASS"),
        ("windows_probe", "monthly schedule exact independent SQLCipher settings audit receipt and files"),
        ("windows_probe", "monthly schedule canonical supervisor write denied"),
        ("windows_probe", "monthly schedule preview and cancel preserve durable state and files"),
        ("windows_probe", "monthly schedule stale folder selection denied"),
        ("windows_probe", "backup schedule exact independent SQLCipher rows audit and receipt"),
        ("windows_probe", "backup schedule canonical supervisor write denied"),
        ("windows_probe", "backup schedule preview and cancel preserve durable state"),
        ("windows_probe", "default status exact independent SQLCipher row audit and receipt"),
        ("windows_probe", "default status canonical supervisor write denied"),
        ("windows_probe", "default status preview and cancellation preserve durable state"),
        ("windows_probe", "clock commit exact independent SQLCipher row audit and receipt"),
        ("windows_probe", "clock commit canonical supervisor write denied"),
        ("windows_probe", "clock commit cancel preserves durable state"),
        ("windows_probe", "settings roles direct supervisor attempts open no review"),
        ("windows_probe", "settings roles reads and denied attempts preserve durable state"),
        ("windows_probe", "settings roles leaving route scrubs role-bound snapshot"),
        ("windows_probe", "audit roles ordinary admin exactly one durable overlay audit and receipt"),
        ("windows_probe", "audit roles supervisor canonical service denies edit hide history and hidden query"),
        ("windows_probe", "audit roles supervisor denied operations preserve durable evidence"),
        ("release", "NATIVE ACCOUNT ROLES PROBE PASS: constrained creation and durable logout"),
        ("windows_probe", "account commit fresh explicit review"),
        ("windows_probe", "account commit actual confirm button"),
        ("windows_probe", "account commit mismatched password rejected without writes"),
        ("windows_probe", "account commit verified receipt and password controls scrubbed"),
        ("windows_probe", "account commit independent durable user identity"),
        ("windows_probe", "account commit immutable role history"),
        ("windows_probe", "account commit exactly one audit receipt and no roster mutation"),
        ("windows_probe", "account commit canonical refreshed grid and scrubbed review"),
        ("windows_probe", "account commit real supervisor credentials and user-management denial"),
        ("windows_probe", "account commit supervisor durable logout"),
        ("windows_probe", "NATIVE ACCOUNT CREATE COMMIT ACCEPTANCE PASS"),
        ("windows_probe", "NATIVE ACCOUNT COMMIT PROBE PASS: real credentials role denial and durable logout"),
        ("release", "-ArgumentList '--account-commit'"),
        ("release", "NATIVE ACCOUNT CREATE COMMIT ACCEPTANCE PASS"),
        ("release", "NATIVE ACCOUNT COMMIT PROBE PASS: real credentials role denial and durable logout"),
        ("windows_probe", "account review protects founder identity"),
        ("windows_probe", "account review empty search rejects stale row"),
        ("windows_probe", "account review excludes founding role"),
        ("windows_probe", "account review exact active person search"),
        ("windows_probe", "account review exact native creation intent"),
        ("windows_probe", "account review changed metadata revokes approval"),
        ("windows_probe", "account review canceled without durable business writes"),
        ("windows_probe", "account review durable logout scrubs identities"),
        ("windows_probe", "NATIVE ACCOUNT CREATE REVIEW ACCEPTANCE PASS"),
        ("windows_probe", "NATIVE ACCOUNT REVIEW PROBE PASS: founder protection and durable logout"),
        ("release", "-ArgumentList '--account-review'"),
        ("release", "NATIVE ACCOUNT CREATE REVIEW ACCEPTANCE PASS"),
        ("release", "NATIVE ACCOUNT REVIEW PROBE PASS: founder protection and durable logout"),
        ("windows_probe", "roster cancel native stop command revokes preview and denies false success"),
        ("windows_probe", "stopObserved = true;"),
        ("windows_probe", "NATIVE EXPORT STOP: observed="),
        ("release", "Native primary local business-day window:"),
        ("release", "Set-TimeZone -Id $originalPrimaryZone -ErrorAction Stop"),
        ("windows_probe", "roster cancel real writer stops after first workbook publication"),
        ("windows_probe", "roster cancel preserves prior bytes and leaves no new or partial files"),
        ("windows_probe", "roster cancel collision denies result and requires fresh review"),
        ("windows_probe", "roster cancel fresh explicit review recovers with complete workbook set"),
        ("windows_probe", "roster cancel preserves durable table"),
        ("windows_probe", "roster cancel preserves global output preference"),
        ("windows_probe", "roster cancel close scrubs all result state"),
        ("windows_probe", "NATIVE ROSTER EXPORT CANCEL ROLLBACK ACCEPTANCE PASS"),
        ("windows_probe", "NATIVE ROSTER EXPORT CANCEL PROBE PASS: rollback no-clobber and durable logout"),
        ("release", "-ArgumentList '--roster-export-cancel'"),
        ("release", "NATIVE ROSTER EXPORT CANCEL ROLLBACK ACCEPTANCE PASS"),
        ("release", "NATIVE ROSTER EXPORT CANCEL PROBE PASS: rollback no-clobber and durable logout"),
        ("windows_probe", "await ProbeRosterExportRouteAsync(presenter, bulkVm, db, outputFolder);"),
        ("windows_probe", "roster export route durable logout scrubs scope"),
        ("windows_probe", "roster export administration actual bound entry does not preview or write"),
        ("windows_probe", "roster export exact bound search"),
        ("windows_probe", "roster export reviewed scope matches canonical filter"),
        ("windows_probe", "roster export reports entry retains scope without automatic export"),
        ("windows_probe", "roster export fresh filtered preview"),
        ("windows_probe", "roster export destination and filename review is nonmutating"),
        ("windows_probe", "roster export single scoped verified result and completed progress"),
        ("windows_probe", "roster export actual result grid matches verified files"),
        ("windows_probe", "roster export scoped XLSX excludes all other identities"),
        ("windows_probe", "roster export preserves attendance prior files and global output preference"),
        ("windows_probe", "roster export close scrubs verified file result"),
        ("windows_probe", "NATIVE ROSTER EXPORT ROUTE ACCEPTANCE PASS"),
        ("windows_probe", "NATIVE ROSTER EXPORT ROUTE PROBE PASS: scoped workbook and durable logout"),
        ("release", "-ArgumentList '--roster-export-route'"),
        ("release", "NATIVE ROSTER EXPORT ROUTE ACCEPTANCE PASS"),
        ("release", "NATIVE ROSTER EXPORT ROUTE PROBE PASS: scoped workbook and durable logout"),
        ("windows_probe", "await ProbeNativeImportCommitAsync(presenter, bulkVm, db, outputFolder);"),
        ("windows_probe", "await ProbeNativeImportIssuesExportAsync(presenter, vm, db, issuesOutputFolder);"),
        ("windows_probe", "import issues bound export denied without explicit approval"),
        ("windows_probe", "import issues denied export creates no file"),
        ("windows_probe", "import issues approval alone does not write"),
        ("windows_probe", "import issues verified exact batch workbook receipt"),
        ("windows_probe", "import issues RTL workbook contains only literal rejected data"),
        ("windows_probe", "import issues workbook exact durable rejection and headers"),
        ("windows_probe", "import issues repeat denied and prior files preserved without partial output"),
        ("windows_probe", "import issues export preserves durable table"),
        ("windows_probe", "NATIVE IMPORT ISSUES XLSX ACCEPTANCE PASS"),
        ("windows_probe", "NATIVE IMPORT ISSUES EXPORT PROBE PASS: saved evidence workbook and durable logout"),
        ("release", "-ArgumentList '--import-issues-export'"),
        ("release", "NATIVE IMPORT ISSUES XLSX ACCEPTANCE PASS"),
        ("release", "NATIVE IMPORT ISSUES EXPORT PROBE PASS: saved evidence workbook and durable logout"),
        ("windows_probe", "await ProbeNativeImportCommitAsync(presenter, bulkVm, db);"),
        ("windows_probe", "native import commit exact additive all-sheet review"),
        ("windows_probe", "native import commit denied before approval"),
        ("windows_probe", "native import commit new site approval mandatory"),
        ("windows_probe", "native import commit approval is nonmutating"),
        ("windows_probe", "native import commit verified receipt and duplicate confirmation denied"),
        ("windows_probe", "native import commit exact people sites batch issues receipts and audit"),
        ("windows_probe", "native import commit preserves existing identity assignment attendance and values"),
        ("windows_probe", "native import outcome exact durable rejection and export requires separate approval"),
        ("windows_probe", "native import outcome renders exact saved rejected row"),
        ("windows_probe", "native import outcome refresh rejects stale selection and clears export approval"),
        ("windows_probe", "native import outcome read-only and close scrubs history"),
        ("windows_probe", "NATIVE EXCEL IMPORT COMMIT OUTCOME ACCEPTANCE PASS"),
        ("windows_probe", "NATIVE IMPORT COMMIT PROBE PASS: encrypted additive commit history and durable logout"),
        ("release", "-ArgumentList '--import-commit'"),
        ("release", "NATIVE EXCEL IMPORT COMMIT OUTCOME ACCEPTANCE PASS"),
        ("release", "NATIVE IMPORT COMMIT PROBE PASS: encrypted additive commit history and durable logout"),
        ("windows_probe", "import preview durable logout scrubs review"),
        ("windows_probe", "native import opens RTL with first-sheet default and no approval"),
        ("windows_probe", "native import first sheet rejects existing identity and shows accepted row"),
        ("windows_probe", "native import bound grids show complete accepted and rejected rows"),
        ("windows_probe", "native import explicit new-site approval required"),
        ("windows_probe", "native import worksheet scope invalidates review approvals and stale picker"),
        ("windows_probe", "native import all sheets requires fresh complete review"),
        ("windows_probe", "native import cancellation scrubs workbook review"),
        ("windows_probe", "native import preview preserves durable table"),
        ("windows_probe", "NATIVE EXCEL IMPORT PREVIEW ACCEPTANCE PASS"),
        ("windows_probe", "NATIVE IMPORT PREVIEW PROBE PASS: encrypted additive review and durable logout"),
        ("release", "NATIVE EXCEL IMPORT PREVIEW ACCEPTANCE PASS"),
        ("release", "NATIVE IMPORT PREVIEW PROBE PASS: encrypted additive review and durable logout"),
        ("release", "-ArgumentList '--import-preview'"),
        ("windows_probe", "await RunBulkAsync(app, rosterCommitsOnly: true, populatedRoster: true);"),
        ("windows_probe", "await ProbeRosterColumnCommitsAsync(presenter, bulkVm, db, populated: true);"),
        ("windows_probe", "populated roster fixture inserts exactly two nonempty values"),
        ("windows_probe", "populated roster refresh reads exact stored count and rejects stale empty row"),
        ("windows_probe", "populated roster actual bound type editor is disabled"),
        ("windows_probe", "populated roster direct type change rejected without mutation"),
        ("windows_probe", "populated roster preserves both original values after rename and retirement"),
        ("windows_probe", "NATIVE POPULATED ROSTER VALUES ACCEPTANCE PASS"),
        ("windows_probe", "NATIVE POPULATED ROSTER PROBE PASS: preserved values and durable logout"),
        ("release", "NATIVE POPULATED ROSTER VALUES ACCEPTANCE PASS"),
        ("release", "NATIVE POPULATED ROSTER PROBE PASS: preserved values and durable logout"),
        ("release", "-ArgumentList '--populated-roster-commits'"),
        ("windows_probe", "if (rosterCommitsOnly)"),
        ("windows_probe", "await ProbeRosterColumnCommitsAsync(presenter, bulkVm, db);"),
        ("windows_probe", "roster commits logout revokes session and scrubs layout"),
        ("windows_probe", "roster commit requires explicit review"),
        ("windows_probe", "roster commit preview is nonmutating"),
        ("windows_probe", "roster commit verified receipt and exactly one audit and receipt"),
        ("windows_probe", "roster commit create persists exactly one custom definition"),
        ("windows_probe", "roster commit rename preserves identity and rejects stale row"),
        ("windows_probe", "roster commit retirement retains historical identity without deletion"),
        ("windows_probe", "roster commit preserves attendance values and protected definitions with exact operation audits"),
        ("windows_probe", "NATIVE ROSTER COLUMN COMMITS ACCEPTANCE PASS"),
        ("windows_probe", "NATIVE ROSTER COMMITS PROBE PASS: independent encrypted roster layout and durable logout"),
        ("release", "NATIVE ROSTER COLUMN COMMITS ACCEPTANCE PASS"),
        ("release", "NATIVE ROSTER COMMITS PROBE PASS: independent encrypted roster layout and durable logout"),
        ("release", "-ArgumentList '--roster-commits'"),
        ("windows_probe", "if (siteCommitsOnly)"),
        ("windows_probe", "site commits starts with unrelated retained search"),
        ("windows_probe", "site commit exact search replaces retained filter and finds original identity"),
        ("windows_probe", "site commits logout revokes session and scrubs directory"),
        ("windows_probe", "NATIVE SITE COMMITS PROBE PASS: independent encrypted site history and durable logout"),
        ("windows_probe", "await ProbeSiteCommitsAsync(presenter, bulkVm, db, backend.LastIssued!.UserId);"),
        ("windows_probe", "await ProbeRosterLayoutReviewAsync(presenter, bulkVm, db);"),
        ("windows_probe", "roster layout exact RTL canonical catalogue"),
        ("windows_probe", "roster layout displays exact canonical rows"),
        ("windows_probe", "roster layout protected identity denies mutation"),
        ("windows_probe", "roster layout direct protected mutation denied"),
        ("windows_probe", "roster layout valid draft awaits explicit review"),
        ("windows_probe", "roster layout reviewed draft permits confirmation"),
        ("windows_probe", "roster layout caption change invalidates review"),
        ("windows_probe", "roster layout cancellation scrubs draft"),
        ("windows_probe", "roster layout close rejects stale row"),
        ("windows_probe", "roster layout review preserves definitions values and audit"),
        ("windows_probe", "NATIVE ROSTER LAYOUT REVIEW ACCEPTANCE PASS"),
        ("release", "NATIVE ROSTER LAYOUT REVIEW ACCEPTANCE PASS"),
        ("windows_probe", "site commit fixture has prior dated historical attendance"),
        ("windows_probe", "site actual rename review has no audit before confirmation"),
        ("windows_probe", "site actual rename receipt preserves stable identity"),
        ("windows_probe", "site rename durable history intervals and assignment preservation"),
        ("windows_probe", "site actual rename refresh denies stale row"),
        ("windows_probe", "site actual retirement preview exact prior assignment and no writes"),
        ("windows_probe", "site actual retirement requires bound consent"),
        ("windows_probe", "site actual retirement verified atomic receipt"),
        ("windows_probe", "site retirement durable dated reassignment and exact audits"),
        ("windows_probe", "site retirement refresh clears receipt and stale commands"),
        ("windows_probe", "site retirement parent refresh closes and scrubs catalogue"),
        ("windows_probe", "site retirement reopened catalogue has exactly one historical row"),
        ("windows_probe", "site retirement reopened catalogue closes cleanly"),
        ("windows_probe", "site retirement parent refresh verified; reopen catalogue"),
        ("windows_probe", "site retirement refreshed inactive historical identity remains visible"),
        ("windows_probe", "site retirement former site excludes reassigned active person"),
        ("windows_probe", "site retirement refreshed destination shows exactly one reassigned active identity"),
        ("windows_probe", "site actual commits preserve complete attendance identity and revision snapshots"),
        ("windows_probe", "NATIVE SITE RENAME RETIREMENT COMMIT ACCEPTANCE PASS"),
        ("release", "NATIVE SITE RENAME RETIREMENT COMMIT ACCEPTANCE PASS"),
        ("release", "NATIVE SITE COMMITS PROBE PASS: independent encrypted site history and durable logout"),
        ("release", "-ArgumentList '--site-commits'"),
        ("windows_probe", "cross-site catalogue review creates no site before confirmation"),
        ("windows_probe", "cross-site canonical site creation receipt verified"),
        ("windows_probe", "cross-site site and historical name independently verified"),
        ("windows_probe", "cross-site committed catalogue refresh exposes new exact site identity in same session"),
        ("admin_vm", "SiteCatalog.CommittedAndClosed += () =>"),
        ("admin_vm", "_catalogueLoaded = false;\n                _ = RefreshAsync();"),
        ("windows_probe", "cross-site fixture verifies durable second-site assignment"),
        ("windows_probe", "cross-site second-site attendance committed canonically"),
        ("windows_probe", "cross-site saved records prove two populated historical sites"),
        ("windows_probe", "cross-site unfiltered report reconciles both sites and excludes other persons"),
        ("windows_probe", "cross-site switching filter invalidates previous report and Excel approval"),
        ("windows_probe", "cross-site each filter excludes the other populated site without removing group members"),
        ("windows_probe", "cross-site Excel preview binds each selected site without writing"),
        ("windows_probe", "cross-site reads and previews preserve durable records audits and prior files"),
        ("windows_probe", "NATIVE PROBE CHECKPOINT: populated cross-site group exclusion and Excel previews verified"),
        ("release", "NATIVE PROBE CHECKPOINT: populated cross-site group exclusion and Excel previews verified"),
        ("windows_probe", "await ProbeGroupMovementAsync(presenter, bulkVm, db, outputFolder);"),
        ("windows_probe", "movement fixture starts from explicit authorized source and no prior movements"),
        ("windows_probe", "movement canonical preview verifies exact person and sites without writing"),
        ("windows_probe", "movement canonical internal transfer receipt is single-use"),
        ("windows_probe", "movement independent SQLCipher readback preserves attendance and confirms new assignment"),
        ("windows_probe", "movement unfiltered report reconciles actual transfer and distinct attendance"),
        ("windows_probe", "movement populated type change revokes stale report and Excel review"),
        ("windows_probe", "movement populated internal and absent external filters reconcile exact selected identities"),
        ("windows_probe", "movement Excel preview matches positive and zero filtered movement totals without publication"),
        ("windows_probe", "movement report and previews preserve durable movement attendance audit and prior files"),
        ("windows_probe", "NATIVE PROBE CHECKPOINT: populated internal movement report and Excel type filters verified"),
        ("release", "NATIVE PROBE CHECKPOINT: populated internal movement report and Excel type filters verified"),
        ("windows_probe", "await ProbeGroupExternalMovementAsync(presenter, bulkVm, db, outputFolder);"),
        ("windows_probe", "external movement fixture retains prior internal movement and explicit source"),
        ("windows_probe", "external movement preview verifies exact identity and destination without writing"),
        ("windows_probe", "external movement receipt verifies one canonical transfer"),
        ("windows_probe", "external movement durable readback proves inactive identity and preserved historical attendance"),
        ("windows_probe", "external movement group explicitly selects inactive and internal transfer identities"),
        ("windows_probe", "external movement unfiltered report reconciles both real movements and historical attendance"),
        ("windows_probe", "external movement filter switch invalidates stale review"),
        ("windows_probe", "external movement type filters distinguish two populated movement types"),
        ("windows_probe", "external movement Excel previews reconcile both populated types without publication"),
        ("windows_probe", "external movement reports preserve durable history audits and prior files"),
        ("windows_probe", "NATIVE PROBE CHECKPOINT: populated external and internal group movement filters verified"),
        ("release", "NATIVE PROBE CHECKPOINT: populated external and internal group movement filters verified"),
        ("windows_probe", "date boundary fixture verifies both persisted movements on receipt date"),
        ("windows_probe", "date boundary edit invalidates prior report and review without changing membership"),
        ("windows_probe", "date boundary report reconciles inclusive and excluded persisted facts"),
        ("windows_probe", "date boundary Excel preview matches exact positive period without publication"),
        ("windows_probe", "date boundary reversed and impossible dates reject report and export"),
        ("windows_probe", "date boundary clear restores full canonical totals without stale approval"),
        ("windows_probe", "date boundary clear leaves Excel modal already closed"),
        ("windows_probe", "external movement previews preserve audit history before boundary activity"),
        ("windows_probe", "NATIVE PROBE CHECKPOINT: historical group date boundaries and invalid period rejection verified"),
        ("release", "NATIVE PROBE CHECKPOINT: historical group date boundaries and invalid period rejection verified"),
        ("windows_probe", "await ProbeGroupSeparationAsync(presenter, bulkVm, db, outputFolder);"),
        ("windows_probe", "separation fixture uses active identity with two unrelated movements"),
        ("windows_probe", "separation preview verifies exact identity reason and no movement before confirmation"),
        ("windows_probe", "separation canonical receipt confirms one non-deleting transition"),
        ("windows_probe", "separation SQLCipher readback confirms movement inactive person closed assignment and audit"),
        ("windows_probe", "return preview identifies separated same-day person and requires identity acknowledgement"),
        ("windows_probe", "return same-day request cannot reactivate identity or create movement"),
        ("windows_probe", "separation group unfiltered totals retain separated historical person"),
        ("windows_probe", "separation filter change invalidates report and export approval"),
        ("windows_probe", "separation and absent return type filters reconcile actual historical movement"),
        ("windows_probe", "separation Excel preview reconciles actual separation and rejected return"),
        ("windows_probe", "separation report preserves durable movements attendance audits and prior files"),
        ("windows_probe", "NATIVE PROBE CHECKPOINT: populated separation and same-day return rejection verified"),
        ("release", "NATIVE PROBE CHECKPOINT: populated separation and same-day return rejection verified"),
        ("windows_probe", "await RunArchivedReturnAsync(app);"),
        ("windows_probe", "response.Data is not System.Text.Json.Nodes.JsonObject data"),
        ("windows_probe", "!value.TryGetValue<string>(out var text) || string.IsNullOrWhiteSpace(text)"),
        ("windows_probe", "RequiredReturnFixtureText(created, \"personId\", \"historical person creation\")"),
        ("windows_probe", "RequiredReturnFixtureText(attendancePreview, \"previewToken\", \"historical attendance preview\")"),
        ("windows_probe", "RequiredReturnFixtureText(separationPreview, \"previewToken\", \"historical separation preview\")"),
        ("windows_probe", "return fixture canonical prior attendance committed"),
        ("windows_probe", "return fixture canonical prior separation committed"),
        ("windows_probe", "return fixture independent prior movement attendance and closed assignment readback"),
        ("windows_probe", "return preview matches earlier exit and cannot write before identity acknowledgement"),
        ("windows_probe", "return canonical current-day receipt preserves original identity and is single-use"),
        ("windows_probe", "return independent SQLCipher readback verifies same person assignments movements attendance and one audit"),
        ("windows_probe", "return historical report reconciles prior separation and successful return on same identity"),
        ("windows_probe", "return and separation filters each include one real movement"),
        ("windows_probe", "return positive Excel previews reconcile both movement types without writing"),
        ("windows_probe", "return group reads and previews preserve durable records and audit"),
        ("windows_probe", "return isolated probe verifies durable logout"),
        ("windows_probe", "NATIVE PROBE CHECKPOINT: successful historical archived return and group movement filters verified"),
        ("release", "NATIVE PROBE CHECKPOINT: successful historical archived return and group movement filters verified"),
        ("release", "NATIVE RETURN PROBE PASS: original identity and historical records"),
        ("release", "NATIVE RETURN MOVEMENT ARCHIVE PAGINATION ACCEPTANCE PASS"),
        ("release", "NATIVE SEPARATION REVIEW ACCEPTANCE PASS"),
        ("release", "NATIVE HISTORICAL SEPARATION ARCHIVE ACCEPTANCE PASS"),
        ("release", "NATIVE ARCHIVED RETURN REVIEW ACCEPTANCE PASS"),
        ("release", "$output.Contains('NATIVE SEPARATION RETURN SUPERVISOR ROLE ACCEPTANCE PASS')"),
        ("windows_probe", "return actual RTL review shows historical identity and requires explicit destination"),
        ("windows_probe", "return unknown destination denied"),
        ("windows_probe", "return actual destination selection enables preview only"),
        ("windows_probe", "return withdrawing identity acknowledgement revokes approval"),
        ("windows_probe", "return actual confirm enabled only with explicit identity acknowledgement"),
        ("windows_probe", "return completed review scrubs identity and rejects stale or active rows"),
        ("windows_probe", "separation and return supervisor commands denied in actual session"),
        ("windows_probe", "separation and return denied commands leave review closed"),
        ("windows_probe", "NATIVE ARCHIVED RETURN REVIEW ACCEPTANCE PASS"),
        ("windows_probe", "NATIVE SEPARATION RETURN SUPERVISOR ROLE ACCEPTANCE PASS"),
        ("windows_probe", "separation actual RTL review binds exact identity and mandatory reason"),
        ("windows_probe", "separation blank reason denied"),
        ("windows_probe", "separation short reason denied"),
        ("windows_probe", "separation oversized reason denied"),
        ("windows_probe", "separation fresh preview starts mandatory safety delay"),
        ("windows_probe", "separation early direct confirmation cannot dispatch"),
        ("windows_probe", "separation actual confirmation enabled only after safety delay"),
        ("windows_probe", "separation close scrubs review and rejects inactive or stale identity"),
        ("windows_probe", "await ProbeHistoricalSeparationArchiveAsync(presenter, vm, db, originalId, actor.UserId, priorDate);"),
        ("windows_probe", "separation archive actual RTL immutable grid excludes return movement"),
        ("windows_probe", "separation archive retains historical identity reason date and actor after return"),
        ("windows_probe", "separation archive actual bound detail matches original historical row"),
        ("windows_probe", "separation archive detail close clears historical evidence"),
        ("windows_probe", "separation archive exact number search rejects stale row"),
        ("windows_probe", "separation archive read-only history and close preserve active returned identity"),
        ("windows_probe", "NATIVE SEPARATION REVIEW ACCEPTANCE PASS"),
        ("windows_probe", "NATIVE HISTORICAL SEPARATION ARCHIVE ACCEPTANCE PASS"),
        ("windows_probe", "await ProbeReturnArchivePaginationAsync(presenter, vm, db, originalId, actor.UserId);"),
        ("windows_probe", "return archive begins with genuine separation and return"),
        ("windows_probe", "return archive all filter includes genuine return but excludes separation"),
        ("windows_probe", "return archive actual details preserve canonical return identity and actor"),
        ("windows_probe", "movement archive synthetic fifty distinct read-only paging rows"),
        ("windows_probe", "movement archive independent expected 51 rows without separation"),
        ("windows_probe", "movement archive pagination exact first fifty and next enabled"),
        ("windows_probe", "movement archive pagination exact second page no duplicate or stale row"),
        ("windows_probe", "movement archive pagination previous restores exact ordered first page"),
        ("windows_probe", "movement archive return filter resets pagination to genuine return"),
        ("windows_probe", "movement archive external filter exact fifty boundary"),
        ("windows_probe", "movement archive number search resets page and returns original return"),
        ("windows_probe", "movement archive pagination close and read-only durable invariants"),
        ("windows_probe", "NATIVE RETURN MOVEMENT ARCHIVE PAGINATION ACCEPTANCE PASS"),
        ("release", "-ArgumentList '--return'"),
        ("crash_probe", "await KillAtBoundaryAsync(root,key,\"writing\",opposite);"),
        ("crash_probe", "await KillAtBoundaryAsync(root,key,\"published\",opposite);"),
        ("crash_probe", "child.Kill(entireProcessTree:true);"),
        ("crash_probe", "await child.WaitForExitAsync(timeout.Token);"),
        ("crash_probe", "if(line==Ready+stage){ready=true;break;}"),
        ("crash_probe", "await service.ExportAuditedAsync(Request(),fingerprint,Resolve,CancellationToken.None);"),
        ("crash_probe", "await Task.Delay(Timeout.Infinite,ct);"),
        ("crash_probe", "await VerifyContendersBlockedAsync(root,key,child,timeout.Token);"),
        ("crash_probe", "await VerifyReacquisitionIsNonmutatingAsync(root,key,timeout.Token);"),
        ("crash_probe", "independent individual contender rejected by database lease"),
        ("crash_probe", "independent group contender rejected by database lease"),
        ("crash_probe", "individual contender preserved exact evidence"),
        ("crash_probe", "group contender preserved exact evidence"),
        ("crash_probe", "holder remained alive through both rejections"),
        ("crash_probe", "using(var lease=ExportDatabaseLease.Acquire(db.DatabasePath,ct))"),
        ("crash_probe", "await VerifyLeasedRecoveryReadbackAsync(db,root,key,before,ct);"),
        ("crash_probe", "leased recovery readback covers exact pending intents"),
        ("crash_probe", "leased recovery matches each genuine interrupted operation"),
        ("crash_probe", "leased recovery resolves principal repeatedly"),
        ("crash_probe", "authorized leased recovery readback preserves evidence"),
        ("crash_probe", "++replacedCalls>=calls?replacement:Actor"),
        ("crash_probe", "leased recovery rejects late session replacement"),
        ("crash_probe", "replaced leased recovery session preserves evidence"),
        ("crash_probe", "leased recovery rejects cancelled readback"),
        ("crash_probe", "cancelled leased recovery readback preserves evidence"),
        ("crash_probe", "await VerifyLeasedStaleEvidenceAsync(db,root,key,before,snapshot,ct);"),
        ("crash_probe", "synthetic changed intent differs from original"),
        ("crash_probe", "WHERE SettingKey=$key AND SettingValue=$expected AND UpdatedAtUtc=$timestamp;"),
        ("crash_probe", "synthetic intent exact compare-and-swap"),
        ("crash_probe", "if(++calls==3)"),
        ("crash_probe", "synthetic intent changed after observation"),
        ("crash_probe", "stale leased readback retains pagination shape"),
        ("crash_probe", "leased stale evidence suppresses filename and mode"),
        ("crash_probe", "leased stale evidence does not hide independent intents"),
        ("crash_probe", "stale readback preserves files audits and all unrelated intents"),
        ("crash_probe", "fresh leased readback accepts reobserved valid evidence"),
        ("crash_probe", "if(changedApplied) await ReplaceAsync(changed,original,CancellationToken.None);"),
        ("crash_probe", "leased stale fixture restores exact durable evidence"),
        ("crash_probe", "NATIVE LEASED STALE EVIDENCE PASS"),
        ("crash_probe", "NATIVE LEASED RECOVERY READBACK PASS"),
        ("crash_probe", "reacquisition alone preserved exact evidence"),
        ("crash_probe", "lease release preserved exact evidence"),
        ("crash_probe", "before.Intents.SequenceEqual(after.Intents)"),
        ("crash_probe", "before.Files.SequenceEqual(after.Files) && before.Audits.SequenceEqual(after.Audits)"),
        ("crash_probe", "await RunFixtureAsync(groupHolder:false);"),
        ("crash_probe", "await RunFixtureAsync(groupHolder:true);"),
        ("crash_probe", "await KillAtBoundaryAsync(root,key,\"group-writing\",opposite);"),
        ("crash_probe", "await KillAtBoundaryAsync(root,key,\"group-published\",opposite);"),
        ("crash_probe", "await group.ExportAuditedAsync(request,fingerprint,Resolve,CancellationToken.None);"),
        ("crash_probe", "record[\"mode\"]!.GetValue<string>()==(groupHolder?\"nativeGroup\":\"nativeIndividual\")"),
        ("crash_probe", "e.FullName.EndsWith(\".xml\"))==(groupHolder?4:9)"),
        ("windows_probe", "await ExportCrashProbe.RunChildAsync(\"group-writing\");"),
        ("windows_probe", "await ExportCrashProbe.RunChildAsync(\"group-published\");"),
        ("crash_probe", "EntryPoint=\"CreateHardLinkW\""),
        ("crash_probe", "Require(CreateHardLink(HardLinkPath(root),Path.Combine(root,\"data\",\"fixture.db\"),IntPtr.Zero),"),
        ("crash_probe", "Path.Combine(root,\"data\",\"FIXTURE.DB\")"),
        ("crash_probe", "Path.Combine(root,\"data\",\"..\",\"data\",\"fixture.db\")"),
        ("crash_probe", "using var unexpected=ExportDatabaseLease.Acquire(alias,ct);"),
        ("crash_probe", "catch(IOException ex) when((ex.HResult & 0xffff)==33)"),
        ("crash_probe", "Require(locked,\"same-file alias rejected with ERROR_LOCK_VIOLATION\");"),
        ("crash_probe", "RequireAliasesReacquirable(root,CancellationToken.None);"),
        ("crash_probe", "RequireAliasesBlocked(root,ct);"),
        ("crash_probe", "alias contenders preserved exact evidence"),
        ("crash_probe", "RequireAliasesReacquirable(root,ct);"),
        ("crash_probe", "alias reacquisition preserved exact evidence"),
        ("crash_probe", "await VerifyUnsafeLeasePathsAsync(root,key);"),
        ("crash_probe", "Arguments=$\"/d /c mklink /J \\\"{junction}\\\" \\\"{data}\\\"\""),
        ("crash_probe", "(File.GetAttributes(junction)&FileAttributes.ReparsePoint)!=0"),
        ("crash_probe", "using var unexpected=ExportDatabaseLease.Acquire(redirected,ct);"),
        ("crash_probe", "catch(IOException ex) when(ex.Message==\"Reparse paths are not supported for export exclusion.\")"),
        ("crash_probe", "Require(reparseRejected,\"database reparse ancestor rejected explicitly while idle\");"),
        ("crash_probe", "Directory.Delete(junction,recursive:false)"),
        ("crash_probe", "new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)"),
        ("crash_probe", "catch(IOException ex) when((ex.HResult&0xffff)==32)"),
        ("crash_probe", "Require(sharingRejected,\"incompatible database handle rejected with ERROR_SHARING_VIOLATION\");"),
        ("crash_probe", "using(var recovered=ExportDatabaseLease.Acquire(path,ct))"),
        ("crash_probe", "unsupported paths and unavailable handles preserve exact evidence"),
        ("crash_probe", "await VerifyAclDenialAsync(root,key);"),
        ("crash_probe", "FileSecurity acl=file.GetAccessControl(section);"),
        ("crash_probe", "string originalDacl=acl.GetSecurityDescriptorSddlForm(section);"),
        ("crash_probe", "acl.AddAccessRule(new FileSystemAccessRule(sid,FileSystemRights.WriteData,AccessControlType.Deny));"),
        ("crash_probe", "ACL fixture remains readable and unchanged"),
        ("crash_probe", "catch(UnauthorizedAccessException ex) when((ex.HResult&0xffff)==5)"),
        ("crash_probe", "database write DACL rejected with ERROR_ACCESS_DENIED"),
        ("crash_probe", "restore.SetSecurityDescriptorSddlForm(originalDacl,section);"),
        ("crash_probe", "await VerifyInheritedAclDenialAsync(root,key);"),
        ("crash_probe", "InheritanceFlags.ObjectInherit,PropagationFlags.InheritOnly,AccessControlType.Deny"),
        ("crash_probe", "inherited write deny ACE propagated to existing child"),
        ("crash_probe", "independent inherited ACL OS write open denied"),
        ("crash_probe", "inherited ACL lease denied with ERROR_ACCESS_DENIED"),
        ("crash_probe", "inherited ACL denial releases handle"),
        ("crash_probe", "inherited ACL parent DACL restored exactly"),
        ("crash_probe", "inherited ACL child DACL restored exactly"),
        ("crash_probe", "inherited ACL restored admission releases handle"),
        ("crash_probe", "inherited ACL recovery preserves sentinel bytes"),
        ("crash_probe", "inherited ACL fixture preserves exact export evidence"),
        ("crash_probe", "NATIVE INHERITED ACL PASS"),
        ("crash_probe", "original database DACL restored exactly"),
        ("crash_probe", "ACL denial and lease retry preserve database bytes"),
        ("crash_probe", "ACL denial preserves exact export evidence"),
        ("crash_probe", "internal static async Task RunReadOnlyNtfsStorageAsync()"),
        ("crash_probe", "actual fixed NTFS test volume verified"),
        ("crash_probe", "FileOptions.WriteThrough);"),
        ("crash_probe", "direct.WriteByte((byte)(before[0]^0xff));"),
        ("crash_probe", "direct.Flush(flushToDisk:true);"),
        ("export_lease", "FileReadOnlyVolume = 0x00080000;"),
        ("export_lease", "GetVolumeInformationByHandleW"),
        ("export_lease", "RequireWritableVolume(handle.SafeFileHandle);"),
        ("export_lease", "if ((flags & FileReadOnlyVolume) != 0)"),
        ("export_lease", "WriteProtectHResult = unchecked((int)0x80070013);"),
        ("export_lease", "Marshal.GetHRForLastWin32Error()"),
        ("crash_probe", "OS denies write access on read-only NTFS"),
        ("readonly_ntfs_fixture", "Mount-DiskImage -ImagePath $imagePath -StorageType VHD -Access ReadWrite -ErrorAction Stop"),
        ("readonly_ntfs_fixture", "VHD detach before remount failed"),
        ("readonly_ntfs_fixture", "$actualPartition[0].Offset -ne $partitionOffset"),
        ("readonly_ntfs_fixture", "$actualPartition[0].Size -ne $partitionSize"),
        ("readonly_ntfs_fixture", "$actualVolume[0].FileSystemLabel -ne 'ALTAMAMRO'"),
        ("readonly_ntfs_fixture", "$priorNumbers -contains $current[0].Number -or $current[0].IsBoot -or $current[0].IsSystem"),
        ("crash_probe", "Require(osError is (5 or 19),\"expected access denied or write-protect OS error\");"),
        ("crash_probe", "Console.WriteLine(\"READONLY NTFS OS WRITE: unexpectedly succeeded\");"),
        ("crash_probe", "Console.WriteLine(\"READONLY NTFS OS WRITE: error=\"+osError);"),
        ("crash_probe", "denied=leaseError==osError || leaseError==19;"),
        ("crash_probe", "lease rejected with independently observed write denial"),
        ("crash_probe", "readonly rejection releases handle"),
        ("crash_probe", "writable NTFS admission releases handle"),
        ("crash_probe", "NTFS fixture bytes preserved in every mode"),
        ("windows_probe", "await ExportCrashProbe.RunReadOnlyNtfsStorageAsync();"),
        ("release", "./build/test-native-export-readonly-ntfs-vhd.ps1 -ProbeExe"),
        ("readonly_ntfs_fixture", "$env:RUNNER_ENVIRONMENT -ne 'github-hosted'"),
        ("readonly_ntfs_fixture", "$priorNumbers -contains $disk.Number -or $disk.IsBoot -or $disk.IsSystem"),
        ("readonly_ntfs_fixture", "$partition | Format-Volume -FileSystem NTFS"),
        ("readonly_ntfs_fixture", "foreach ($mode in @('writable','readonly','restored'))"),
        ("readonly_ntfs_fixture", "Refusing read-only change outside the original VHD fixture"),
        ("readonly_ntfs_fixture", "Mount-DiskImage -ImagePath $imagePath -StorageType VHD -Access ReadOnly -ErrorAction Stop"),
        ("readonly_ntfs_fixture", "$current[0].IsReadOnly -ne $readOnly"),
        ("readonly_ntfs_fixture", "$output.Contains(\"NATIVE READONLY NTFS PASS: $mode\")"),
        ("readonly_ntfs_fixture", "Dismount-DiskImage -ImagePath $imagePath -ErrorAction Stop"),
        ("readonly_ntfs_fixture", "NATIVE READONLY NTFS VHD CLEANUP PASS"),
        ("crash_probe", "internal static async Task RunFat32StorageAsync()"),
        ("crash_probe", "drive.DriveType==DriveType.Fixed && drive.DriveFormat==\"FAT32\""),
        ("crash_probe", "actual fixed FAT32 volume rejected by production lease"),
        ("crash_probe", "FAT32 rejection preserves bytes"),
        ("crash_probe", "byte[] after=await File.ReadAllBytesAsync(path,ct);"),
        ("crash_probe", "Require(before.SequenceEqual(after),\"FAT32 rejection preserves bytes\");"),
        ("crash_probe", "FAT32 rejection leaves no open handle"),
        ("windows_probe", "await ExportCrashProbe.RunFat32StorageAsync();"),
        ("release", "./build/test-native-export-fat32-vhd.ps1 -ProbeExe"),
        ("fat32_fixture", "$env:RUNNER_ENVIRONMENT -ne 'github-hosted'"),
        ("fat32_fixture", "$priorNumbers -contains $disk.Number -or $disk.IsBoot -or $disk.IsSystem"),
        ("fat32_fixture", "$disk.PartitionStyle -ne 'RAW' -or $disk.BusType -ne 'File Backed Virtual' -or $disk.Size -ne 128MB"),
        ("fat32_fixture", "$image | Get-Disk -ErrorAction Stop"),
        ("fat32_fixture", "$partition.DiskNumber -ne $disk.Number"),
        ("fat32_fixture", "$partition | Format-Volume -FileSystem FAT32"),
        ("fat32_fixture", "$process.WaitForExit(60000)"),
        ("fat32_fixture", "$process.ExitCode -ne 0 -or -not $output -or -not $output.Contains('NATIVE FAT32 STORAGE PASS')"),
        ("fat32_fixture", "Dismount-DiskImage -ImagePath $imagePath -ErrorAction Stop"),
        ("fat32_fixture", "NATIVE FAT32 VHD CLEANUP PASS"),
        ("crash_probe", "await VerifyStorageBoundariesAsync(root,key);"),
        ("crash_probe", "storage fixture resides on fixed NTFS"),
        ("crash_probe", "string unc=@\"\\\\localhost\\\"+driveRoot[0]+@\"$\\\"+path[driveRoot.Length..];"),
        ("crash_probe", "string extended=@\"\\\\?\\\"+path;"),
        ("crash_probe", "string extendedUnc=@\"\\\\?\\UNC\\\"+unc[2..];"),
        ("crash_probe", "foreach(string unsupported in new[]{unc,extended,extendedUnc})"),
        ("crash_probe", "UNC and extended namespace rejected before opening"),
        ("crash_probe", "zero-length database rejected without growth"),
        ("crash_probe", "empty fixture failure releases handle"),
        ("crash_probe", "missing database rejected without creating file"),
        ("crash_probe", "pre-cancelled lease acquisition fails closed"),
        ("crash_probe", "missing fixture stays absent"),
        ("crash_probe", "storage boundary rejection preserves original database bytes"),
        ("crash_probe", "storage boundary rejection preserves exact export evidence"),
        ("crash_probe", "internal static async Task RunMixedAuditedReverseAsync()"),
        ("crash_probe", "reverse mixed audited opposite probe exists"),
        ("crash_probe", "bool groupHolder=Environment.Is64BitProcess;"),
        ("crash_probe", "NATIVE MIXED AUDITED REVERSE PASS: parent=64 holder=32 mode=group"),
        ("crash_probe", "NATIVE MIXED AUDITED REVERSE PASS: parent=32 holder=64 mode=individual"),
        ("windows_probe", "startup.Args.SequenceEqual(new[] { \"--export-mixed-audited-reverse\" }, StringComparer.Ordinal)"),
        ("windows_probe", "await ExportCrashProbe.RunMixedAuditedReverseAsync();"),
        ("release", "-ArgumentList '--export-mixed-audited-reverse'"),
        ("release", "NATIVE MIXED AUDITED REVERSE PASS: parent=32 holder=64 mode=individual"),
        ("release", "NATIVE MIXED AUDITED REVERSE PASS: parent=64 holder=32 mode=group"),
        ("release", "Reverse mixed audited export probe timed out after 360 seconds"),
        ("release", "-not $output.Contains($reverseMarker)"),
        ("release", "throw \"Reverse mixed audited export probe failed: $errors\""),
        ("crash_probe", "internal static async Task RunMixedAuditedAsync()"),
        ("crash_probe", "bool groupHolder=!Environment.Is64BitProcess;"),
        ("crash_probe", "await RunFixtureAsync(groupHolder,opposite);"),
        ("crash_probe", "new ProcessStartInfo(opposite ?? Environment.ProcessPath ??"),
        ("crash_probe", "string expectedBits=(Environment.Is64BitProcess==(opposite is null))?\"64\":\"32\";"),
        ("crash_probe", "Require(!bitnessVerified && line==\"EXPORT CRASH CHILD BITS:\"+expectedBits,"),
        ("crash_probe", "Require(ready && bitnessVerified && !child.HasExited,\"child reached exact interruption boundary\");"),
        ("crash_probe", "Console.WriteLine(\"EXPORT CRASH CHILD BITS:\"+(Environment.Is64BitProcess?\"64\":\"32\"));"),
        ("windows_probe", "await ExportCrashProbe.RunMixedAuditedAsync();"),
        ("release", "-ArgumentList '--export-mixed-audited'"),
        ("release", "NATIVE MIXED AUDITED PASS: parent=32 holder=64 mode=group"),
        ("release", "NATIVE MIXED AUDITED PASS: parent=64 holder=32 mode=individual"),
        ("release", "Mixed audited export probe timed out after 360 seconds"),
        ("release", "-not $output.Contains($auditedMarker)"),
        ("release", "throw \"Mixed audited export probe failed: $errors\""),
        ("crash_probe", "internal static async Task RunMixedLeaseAsync()"),
        ("crash_probe", "start.ArgumentList.Add(\"--export-mixed-lease-child\");"),
        ("crash_probe", "ready==\"MIXED LEASE CHILD READY:\"+childBits && !child.HasExited"),
        ("crash_probe", "mixed architecture canonical ERROR_LOCK_VIOLATION"),
        ("crash_probe", "mixed architecture contention preserves evidence"),
        ("crash_probe", "opposite holder terminated abnormally"),
        ("crash_probe", "mixed architecture reacquisition preserves evidence"),
        ("crash_probe", "mixed architecture preserves exact database bytes"),
        ("crash_probe", "mixed architecture SQLCipher integrity"),
        ("crash_probe", "if(stage==\"mixed-lease\")"),
        ("crash_probe", "Console.WriteLine(\"MIXED LEASE CHILD READY:\"+(Environment.Is64BitProcess?\"64\":\"32\"));"),
        ("windows_probe", "await ExportCrashProbe.RunMixedLeaseAsync();"),
        ("windows_probe", "await ExportCrashProbe.RunChildAsync(\"mixed-lease\");"),
        ("release", "$oppositeRuntime = if ($env:RUNTIME -eq 'win-x86') { 'win-x64' } else { 'win-x86' }"),
        ("release", "-r $oppositeRuntime --self-contained true"),
        ("release", "-ArgumentList '--export-mixed-lease'"),
        ("release", "NATIVE MIXED LEASE PASS: parent=32 holder=64"),
        ("release", "NATIVE MIXED LEASE PASS: parent=64 holder=32"),
        ("release", "$process.WaitForExit(120000)"),
        ("release", "-not $output.Contains($mixedMarker)"),
        ("release", "throw \"Mixed architecture lease probe failed: $errors\""),
        ("crash_probe", "baseline.SetAccessRuleProtection(isProtected:true,preserveInheritance:false);"),
        ("crash_probe", "baseline.AddAccessRule(new FileSystemAccessRule(sid,FileSystemRights.FullControl,AccessControlType.Allow));"),
        ("crash_probe", "file.SetAccessControl(baseline);"),
        ("crash_probe", "fixture DACL baseline protected and canonical"),
        ("crash_probe", "using(var initialLease=ExportDatabaseLease.Acquire(path,ct))"),
        ("crash_probe", "var restore=new FileSecurity();"),
        ("crash_probe", "restore.SetAccessRuleProtection(isProtected:true,preserveInheritance:false);"),
        ("crash_probe", "file.SetAccessControl(restore);"),
        ("crash_probe", "restored.AreAccessRulesProtected && restored.AreAccessRulesCanonical"),
        ("crash_probe", "restored.GetSecurityDescriptorSddlForm(section)==originalDacl"),
        ("crash_probe", "Require(db.HasValidIntegrity()"),
        ("crash_probe", "SequenceEqual(before)"),
        ("crash_probe", "ExportRecoveryObservation.WritingEvidence"),
        ("crash_probe", "ExportRecoveryObservation.MatchingPublication"),
        ("crash_probe", "==record[\"sha256\"]!.GetValue<string>()"),
        ("crash_probe", "NATIVE EXPORT CRASH PROBE PASS: killed child writing and published evidence verified"),
        ("windows_probe", "await ExportCrashProbe.RunAsync();"),
        ("windows_probe", "await ExportCrashProbe.RunChildAsync(\"writing\");"),
        ("windows_probe", "await ExportCrashProbe.RunChildAsync(\"published\");"),
        ("windows_probe", "await ExportCrashProbe.RunFixtureAsync(groupHolder:false);"),
        ("windows_probe", "await ExportCrashProbe.RunFixtureAsync(groupHolder:true);"),
        ("windows_probe", "\"--export-crash-individual\""),
        ("windows_probe", "\"--export-crash-group\""),
        ("release", "-ArgumentList '--export-crash-individual'"),
        ("release", "-ArgumentList '--export-crash-group'"),
        ("release", "Native individual export crash probe failed: $errors"),
        ("release", "Native group export crash probe failed: $errors"),
        ("release", "Native individual export crash probe timed out after 360 seconds"),
        ("release", "Native group export crash probe timed out after 360 seconds"),
        ("release", "NATIVE INDIVIDUAL HOLDER PROBE PASS"),
        ("release", "NATIVE GROUP HOLDER PROBE PASS"),
        ("release", "$process.WaitForExit(360000)"),
        ("release", "$process.WaitForExit(780000)"),
        ("release", "Native isolated return probe timed out after 780 seconds; see last stage above"),
        ("windows_probe", "private static async Task<bool> CountsMatchAsync("),
        ("windows_probe", "await CountsMatchAsync(db,"),
        ("windows_probe", "command.CommandText = check.Sql;"),
        ("windows_probe", "if (actual != check.Expected)"),
        ("windows_probe", "matched = false;"),
        ("windows_probe", "return matched;"),
        ("release", "scenario: [primary, bulk, movements, return, archive-roles, external-batch, account-lifecycle, roster-commits, storage, mixed-audited, crash-individual+account-review, crash-group+account-commit, mixed-reverse+account-roles, site-commits+populated-roster-commits, import-preview+import-commit, import-issues-export+roster-export-cancel, roster-export-route+account-password]"),
        ("release", "elseif ($env:NATIVE_SCENARIO -eq 'crash-individual') {"),
        ("release", "elseif ($env:NATIVE_SCENARIO -eq 'crash-group') {"),
        ("release", "elseif ($env:NATIVE_SCENARIO -eq 'mixed-audited') {"),
        ("release", "elseif ($env:NATIVE_SCENARIO -eq 'mixed-reverse') {"),
        ("release", "elseif ($env:NATIVE_SCENARIO -eq 'storage') {"),
        ("release", "      fail-fast: false"),
        ("release", "    timeout-minutes: 30"),
        ("windows_probe", "startup.Args.SequenceEqual(new[] { \"--movements\" }, StringComparer.Ordinal)"),
        ("windows_probe", "await RunBulkAsync(app, movementsOnly: true);"),
        ("windows_probe", "startup.Args.SequenceEqual(new[] { \"--bulk-all\" }, StringComparer.Ordinal)"),
        ("windows_probe", "await RunBulkAsync(app, combined: true);"),
        ("windows_probe", "if (!movementsOnly)"),
        ("windows_probe", "if (movementsOnly || combined)"),
        ("windows_probe", "await ProbeGroupExcelAsync(presenter, bulkVm, db, outputFolder, movementFixtureOnly: true);"),
        ("windows_probe", "if (movementFixtureOnly)"),
        ("windows_probe", "movement fixture real group receipt and consumed approval"),
        ("windows_probe", "movement fixture preserves real individual workbook and adds exactly one group audit"),
        ("windows_probe", "movement fixture clears group selection and export review before movements"),
        ("windows_probe", "NATIVE PROBE CHECKPOINT: movement fixture published real prior individual and group workbooks"),
        ("windows_probe", "NATIVE MOVEMENTS PROBE PASS: independent encrypted movement history and durable logout"),
        ("release", "-ArgumentList '--movements'"),
        ("release", "-ArgumentList '--archive-roles'"),
        ("release", "-ArgumentList '--external-batch'"),
        ("release", "$process.WaitForExit(720000)"),
        ("release", "$output.Contains('NATIVE EXTERNAL BATCH PROBE PASS: independent encrypted transfer and account lifecycle')"),
        ("release", "$output.Contains('NATIVE BULK EXTERNAL TRANSFER ATOMIC ACCEPTANCE PASS')"),
        ("windows_probe", "await RunBulkAsync(app, externalBatchOnly: true);"),
        ("windows_probe", "if (externalBatchOnly)"),
        ("windows_probe", "external batch partition durable founder logout and scrubbed attendance"),
        ("windows_probe", "external batch all-sites actual entry denied"),
        ("windows_probe", "external batch direct all-sites entry denied"),
        ("windows_probe", "external batch exact two prepared identities"),
        ("windows_probe", "external batch seeded three active linked accounts and two sessions"),
        ("windows_probe", "external batch linked session resolves before transfer"),
        ("windows_probe", "external batch actual RTL current-page selection starts empty"),
        ("windows_probe", "external batch highlighting is not consent"),
        ("windows_probe", "external batch rejects short destination"),
        ("windows_probe", "external batch exact selection needs preview"),
        ("windows_probe", "external batch canonical exact preview without approval"),
        ("windows_probe", "external batch identity consent alone insufficient"),
        ("windows_probe", "external batch actual dual consent enables confirmation"),
        ("windows_probe", "external batch destination change invalidates both consents without writes"),
        ("windows_probe", "external batch fresh exact preview needs both consents"),
        ("windows_probe", "external batch verified single two-person receipt"),
        ("windows_probe", "external batch atomic durable transfers and account suspensions preserve attendance and excluded person"),
        ("windows_probe", "external batch linked session no longer resolves"),
        ("windows_probe", "external batch founder session unaffected"),
        ("windows_probe", "external batch close scrubs approval and active roster reconciles exclusion"),
        ("windows_probe", "NATIVE BULK EXTERNAL TRANSFER ATOMIC ACCEPTANCE PASS"),
        ("windows_probe", "await ProbeMovementArchiveReadbackAsync(presenter, bulkVm, db, external: true);"),
        ("windows_probe", "await ProbeMovementArchiveReadbackAsync(presenter, bulkVm, db, external: false);"),
        ("windows_probe", "await VerifyMovementArchiveLogoutAsync(bulkVm.Administration.Archive, staleMovement);"),
        ("windows_probe", "movement archive actual RTL immutable grid and bounded pagination"),
        ("windows_probe", "movement archive exact two historical identities type and destination"),
        ("windows_probe", "movement archive exact durable snapshot fields"),
        ("windows_probe", "movement archive independent readback covers both movements"),
        ("windows_probe", "movement archive actual bound historical detail and actor"),
        ("windows_probe", "movement archive detail close scrubs evidence"),
        ("windows_probe", "movement archive refreshed rows reject stale detail reference"),
        ("windows_probe", "movement archive direct stale detail rejected"),
        ("windows_probe", "movement archive opposite type filter empty"),
        ("windows_probe", "movement archive return filter excludes external transfers"),
        ("windows_probe", "movement archive excluded person search empty"),
        ("windows_probe", "movement archive exact number search returns original movement"),
        ("windows_probe", "movement archive populated detail ready for logout privacy"),
        ("windows_probe", "movement archive filters and detail leave all durable counts unchanged"),
        ("windows_probe", "movement archive close clears internal history"),
        ("windows_probe", "movement archive logout scrubs rows filters detail and disables commands"),
        ("windows_probe", "movement archive stale direct calls cannot restore logged-out history"),
        ("windows_probe", "NATIVE INTERNAL MOVEMENT ARCHIVE ACCEPTANCE PASS"),
        ("windows_probe", "NATIVE EXTERNAL MOVEMENT ARCHIVE LOGOUT ACCEPTANCE PASS"),
        ("release", "$output.Contains('NATIVE INTERNAL MOVEMENT ARCHIVE ACCEPTANCE PASS')"),
        ("release", "$output.Contains('NATIVE EXTERNAL MOVEMENT ARCHIVE LOGOUT ACCEPTANCE PASS')"),
        ("windows_probe", "NATIVE EXTERNAL BATCH PROBE PASS: independent encrypted transfer and account lifecycle"),
        ("release", "$process.WaitForExit(900000)"),
        ("release", "$output.Contains('NATIVE ARCHIVE ROLES PROBE PASS: independent encrypted archive and role boundaries')"),
        ("windows_probe", "await RunBulkAsync(app, archiveRolesOnly: true);"),
        ("windows_probe", "archive partition three durable logouts and scrubbed attendance"),
        ("release", "Native movements probe timed out after 1200 seconds"),
        ("release", "Native movements probe failed: $errors"),
        ("release", "NATIVE PROBE CHECKPOINT: movement fixture published real prior individual and group workbooks"),
        ("release", "NATIVE MOVEMENTS PROBE PASS: independent encrypted movement history and durable logout"),
        ("release", "elseif ($env:NATIVE_SCENARIO -eq 'movements') {"),
        ("release", "NATIVE_SCENARIOS: ${{ matrix.scenario }}"),
        ("release", "needs: [preflight, build-test, verify-full-test-shards, webview-e2e, native-acceptance]"),
        ("release", "elseif ($env:NATIVE_SCENARIO -eq 'bulk') {"),
        ("release", "elseif ($env:NATIVE_SCENARIO -eq 'return') {"),
        ("windows_probe", "await ProbeEmptyGroupWorkbookAsync(presenter, vm, db, outputFolder, originalId, priorDate);"),
        ("windows_probe", "empty period begins with real prior populated approval"),
        ("windows_probe", "empty period edit revokes populated approval and preserves original identity"),
        ("windows_probe", "empty period canonical report retains person but invents no historical records"),
        ("windows_probe", "empty period fresh Excel approval matches zero facts and writes nothing"),
        ("windows_probe", "empty period Excel receipt proves four sheets zero facts and single-use approval"),
        ("windows_probe", "empty period workbook publication preserves existing file and leaves no partial"),
        ("windows_probe", "empty period independent workbook declares exact four sheets"),
        ("windows_probe", "empty period independent sheet readback proves date metadata RTL and no fabricated detail rows"),
        ("windows_probe", "empty period independent person sheet preserves identity with explicit zero totals"),
        ("windows_probe", "empty period export preserves SQLCipher person attendance movement and adds one audit"),
        ("windows_probe", "empty period close clears report approval and receipt"),
        ("windows_probe", "NATIVE PROBE CHECKPOINT: empty historical period Excel publication and independent readback verified"),
        ("release", "NATIVE PROBE CHECKPOINT: empty historical period Excel publication and independent readback verified"),
        ("windows_probe", "await ProbeMultiPageGroupAsync(presenter, vm, db, outputFolder, actor.UserId);"),
        ("windows_probe", "paging fixture has 102 genuine encrypted roster records with 101 synthetic identities"),
        ("windows_probe", "paging begins unapproved with genuine first-page navigation"),
        ("windows_probe", "paging highlighting alone does not approve first-page identity"),
        ("windows_probe", "paging next page preserves approved identity but revokes old report and Excel approval"),
        ("windows_probe", "paging two distinct page identities approved in exact order"),
        ("windows_probe", "paging return to first page preserves both approved identities"),
        ("windows_probe", "paging repeated approval across refreshed page cannot duplicate identity"),
        ("windows_probe", "paging first page matches all 100 independently expected sorted synthetic identities"),
        ("windows_probe", "paging second page contains expected synthetic boundary identity and original return fixture"),
        ("windows_probe", "paging first identity exists exactly once on refreshed first page"),
        ("windows_probe", "paging canonical report excludes all 100 nonselected people"),
        ("windows_probe", "paging fresh Excel preview uses exactly the two approved page identities"),
        ("windows_probe", "paging removal of off-page identity invalidates prior export"),
        ("windows_probe", "paging report preview and close preserve all existing durable records and workbook hashes"),
        ("windows_probe", "NATIVE PROBE CHECKPOINT: multi-page group selection and exact Excel approval verified"),
        ("release", "NATIVE PROBE CHECKPOINT: multi-page group selection and exact Excel approval verified"),
        ("windows_probe", "NATIVE DASHBOARD PAGINATION ACCEPTANCE PASS"),
        ("release", "-not $output.Contains('NATIVE DASHBOARD PAGINATION ACCEPTANCE PASS') -or"),
        ("windows_probe", "automatic register empty canonical counter and bound button"),
        ("windows_probe", "automatic register real empty RTL grid without fabricated attendance"),
        ("windows_probe", "automatic register empty selection denies review and pagination"),
        ("windows_probe", "automatic register select empty page cannot enable review"),
        ("windows_probe", "automatic register invalid search rejects without stale rows"),
        ("windows_probe", "automatic register close scrubs state and disables commands"),
        ("windows_probe", "automatic register read and invalid search preserve durable records and audit"),
        ("windows_probe", "NATIVE AUTO REGISTER EMPTY ACCEPTANCE PASS"),
        ("release", "'NATIVE AUTO REGISTER EMPTY ACCEPTANCE PASS',"),
        ("windows_probe", "unified lookup starts closed and authorized"),
        ("windows_probe", "unified lookup empty term denies search"),
        ("windows_probe", "unified lookup exact canonical identity and organizational status"),
        ("windows_probe", "unified lookup bound results grid exists"),
        ("windows_probe", "unified lookup actual RTL read-only grid matches identity"),
        ("windows_probe", "unified lookup term edit immediately revokes old results"),
        ("windows_probe", "unified lookup unmatched term returns canonical empty result"),
        ("windows_probe", "unified lookup close scrubs results and denies stale search"),
        ("windows_probe", "unified lookup remains independent of roster and durable attendance and audit"),
        ("windows_probe", "NATIVE UNIFIED PERSON LOOKUP ACCEPTANCE PASS"),
        ("release", "'NATIVE UNIFIED PERSON LOOKUP ACCEPTANCE PASS',"),
        ("windows_probe", "separated lookup starts outside active force"),
        ("windows_probe", "separated Arabic lookup preserves exact original identity and inactive status"),
        ("windows_probe", "separated lookup actual bound grid"),
        ("windows_probe", "separated lookup displays original inactive row in RTL grid"),
        ("windows_probe", "separated lookup close clears private data and leaves active force empty"),
        ("windows_probe", "separated lookup preserves durable separation attendance and audit"),
        ("windows_probe", "NATIVE SEPARATED PERSON LOOKUP ACCEPTANCE PASS"),
        ("release", "$output.Contains('NATIVE SEPARATED PERSON LOOKUP ACCEPTANCE PASS')"),
        ("windows_probe", "bounded lookup fixture has 101 matching encrypted identities"),
        ("windows_probe", "bounded lookup returns exactly 50 distinct matching active identities"),
        ("windows_probe", "bounded lookup real RTL grid contains only returned identities"),
        ("windows_probe", "bounded lookup term edit removes stale capped results"),
        ("windows_probe", "bounded lookup exact search reaches identity beyond first page"),
        ("windows_probe", "bounded lookup close preserves roster paging and durable records"),
        ("windows_probe", "NATIVE PERSON LOOKUP LIMIT ACCEPTANCE PASS"),
        ("windows_probe", "bounded lookup bound results grid exists"),
        ("release", "$output.Contains('NATIVE PERSON LOOKUP LIMIT ACCEPTANCE PASS')"),
        ("windows_probe", "archived lookup fixture has durable inactive identity without assignment"),
        ("windows_probe", "archived lookup excludes synthetic archive from active dashboard"),
        ("windows_probe", "archived lookup exact number returns canonical archived identity"),
        ("windows_probe", "archived lookup actual RTL read-only grid contains original identity"),
        ("windows_probe", "archived lookup preserves durable personnel attendance movement and audit"),
        ("windows_probe", "archived lookup logout scrubs populated results and denies stale commands"),
        ("windows_probe", "NATIVE ARCHIVED PERSON LOOKUP LOGOUT ACCEPTANCE PASS"),
        ("windows_probe", "archived lookup bound grid exists"),
        ("release", "$output.Contains('NATIVE ARCHIVED PERSON LOOKUP LOGOUT ACCEPTANCE PASS')"),
        ("windows_probe", "populated register fixture retains two reviewed manual records"),
        ("windows_probe", "populated register canonical scheduler prepares only omitted identity"),
        ("windows_probe", "populated register durable scheduler evidence matches omitted identity"),
        ("windows_probe", "populated register actual dashboard automatic counter"),
        ("windows_probe", "populated register real RTL grid matches persisted scheduler record"),
        ("windows_probe", "populated register selection cannot close without clearing"),
        ("windows_probe", "populated register exact search excludes manual identity"),
        ("windows_probe", "populated register close clears selection and preserves durable records"),
        ("windows_probe", "NATIVE AUTO REGISTER POPULATED ACCEPTANCE PASS"),
        ("windows_probe", "populated register selects exactly automatic identity"),
        ("windows_probe", "populated register clearing selection denies review"),
        ("windows_probe", "populated register clear search restores exact automatic identity"),
        ("release", "$output.Contains('NATIVE AUTO REGISTER POPULATED ACCEPTANCE PASS')"),
        ("windows_probe", "automatic revision opens exact selected identity without implicit commit"),
        ("windows_probe", "automatic revision preview shows original automatic status"),
        ("windows_probe", "automatic revision cancelled preview leaves records and audit unchanged"),
        ("windows_probe", "automatic revision confirmed receipt is single use"),
        ("windows_probe", "automatic revision durable row preserves automatic origin and manual correction"),
        ("windows_probe", "automatic revision durable history and audit identify only selected person"),
        ("windows_probe", "automatic revision register refresh shows corrected status and clears selection"),
        ("windows_probe", "automatic revision close and dashboard refresh reconcile revised totals"),
        ("windows_probe", "NATIVE AUTO REGISTER REVISION ACCEPTANCE PASS"),
        ("windows_probe", "automatic revision starts from canonical saved row"),
        ("windows_probe", "automatic revision cancellation retains explicitly selected row"),
        ("windows_probe", "automatic revision fresh preview is read only and bound to same identity"),
        ("release", "$output.Contains('NATIVE AUTO REGISTER REVISION ACCEPTANCE PASS')"),
        ("windows_probe", "automatic leave requires explicit dates"),
        ("windows_probe", "automatic leave rejects missing and reversed dates"),
        ("windows_probe", "automatic leave edit invalidates preliminary approval"),
        ("windows_probe", "automatic leave fresh preview matches inclusive dates and original identity"),
        ("windows_probe", "automatic leave preview leaves durable records unchanged"),
        ("windows_probe", "automatic leave confirmed exactly once with verified receipt"),
        ("windows_probe", "automatic leave durable range and history match approved person and dates"),
        ("windows_probe", "automatic leave refresh reconciles register and dashboard totals"),
        ("windows_probe", "NATIVE AUTO REGISTER BOUNDED LEAVE ACCEPTANCE PASS"),
        ("windows_probe", "automatic leave starts without any existing ranges"),
        ("windows_probe", "automatic leave missing dates rejected"),
        ("windows_probe", "automatic leave preliminary valid preview"),
        ("windows_probe", "automatic leave register retains original provenance"),
        ("release", "$output.Contains('NATIVE AUTO REGISTER BOUNDED LEAVE ACCEPTANCE PASS')"),
        ("windows_probe", "automatic permission begins with original active leave"),
        ("windows_probe", "automatic permission never inherits prior leave dates"),
        ("windows_probe", "automatic permission preview matches original identity and inclusive replacement dates"),
        ("windows_probe", "automatic permission preview preserves active leave without durable writes"),
        ("windows_probe", "automatic permission confirmed exactly once with verified receipt"),
        ("windows_probe", "automatic permission replaces only active leave and preserves durable history"),
        ("windows_probe", "automatic permission register retains original provenance"),
        ("windows_probe", "automatic permission refresh reconciles register and dashboard totals"),
        ("windows_probe", "NATIVE AUTO REGISTER PERMISSION REPLACEMENT ACCEPTANCE PASS"),
        ("release", "$output.Contains('NATIVE AUTO REGISTER PERMISSION REPLACEMENT ACCEPTANCE PASS')"),
        ("windows_probe", "automatic recovery opens real register with existing permission"),
        ("windows_probe", "automatic recovery preview is read only and identifies approved person"),
        ("windows_probe", "automatic recovery lost reply locks approved intent and requires explicit retry"),
        ("windows_probe", "automatic recovery first commit is durable despite missing UI receipt"),
        ("windows_probe", "automatic recovery never automatically retries or remints preview"),
        ("windows_probe", "automatic recovery explicit retry reuses exact token and operation and original audit receipt"),
        ("windows_probe", "automatic recovery replay does not duplicate durable history audit or receipt"),
        ("windows_probe", "automatic recovery refresh retains original automatic provenance"),
        ("windows_probe", "automatic recovery dashboard reconciles exactly one committed correction"),
        ("windows_probe", "Synthetic lost response after durable canonical commit."),
        ("windows_probe", "NATIVE AUTO REGISTER LOST RECEIPT RECOVERY ACCEPTANCE PASS"),
        ("release", "$output.Contains('NATIVE AUTO REGISTER LOST RECEIPT RECOVERY ACCEPTANCE PASS')"),
        ("windows_probe", "automatic logout opens populated actual dashboard register"),
        ("windows_probe", "automatic logout starts with real uncommitted bounded approval and no durable mutation"),
        ("windows_probe", "automatic logout clears dashboard register rows counters and selection"),
        ("windows_probe", "automatic logout clears approval identity dates and stale commands"),
        ("windows_probe", "automatic logout independently verifies durable session revocation"),
        ("windows_probe", "automatic logout stale calls cannot restore private data or approval"),
        ("windows_probe", "automatic logout leaves all attendance history and receipts unchanged"),
        ("windows_probe", "NATIVE AUTO REGISTER LOGOUT PRIVACY ACCEPTANCE PASS"),
        ("release", "$output.Contains('NATIVE AUTO REGISTER LOGOUT PRIVACY ACCEPTANCE PASS')"),
        ("windows_probe", "archive same-day fixture independently proves current assignment"),
        ("windows_probe", "archive real RTL selection grid contains only current-page identity"),
        ("windows_probe", "removal.Options.Single().PersonId == person.PersonId"),
        ("windows_probe", "removal.Options.Single().Number == person.ServiceNumberA"),
        ("windows_probe", "removal.Options.Single().Revision == person.Revision"),
        ("windows_probe", "archive explicit selection and reason require server preview"),
        ("windows_probe", "archive canonical preview blocks same-day assignment while retaining attendance evidence"),
        ("windows_probe", "archive review acknowledges identity and associated account suspension"),
        ("windows_probe", "archive acknowledgements cannot override canonical blocker"),
        ("windows_probe", "archive close scrubs blocked review without removing active identity"),
        ("windows_probe", "archive blocked preview leaves personnel attendance movements audits and receipts unchanged"),
        ("windows_probe", "NATIVE ROSTER ARCHIVE SAME DAY GUARD ACCEPTANCE PASS"),
        ("release", "'NATIVE ROSTER ARCHIVE SAME DAY GUARD ACCEPTANCE PASS'"),
        ("windows_probe", "eligible archive fixture has prior assignment and active linked account session"),
        ("windows_probe", "eligible archive current-page filter selects exact active identity"),
        ("windows_probe", "eligible archive option exposes exact public identity evidence"),
        ("windows_probe", "eligible archive canonical preview approves scope without writing business evidence"),
        ("windows_probe", "eligible archive identity acknowledgement alone cannot authorize"),
        ("windows_probe", "eligible archive requires both acknowledgements"),
        ("windows_probe", "eligible archive canonical receipt confirms one identity exactly once"),
        ("windows_probe", "eligible archive closes assignment prospectively and retains original identity history"),
        ("windows_probe", "eligible archive atomically suspends linked account and revokes only its session"),
        ("windows_probe", "eligible archive refresh removes identity from active roster"),
        ("windows_probe", "eligible archive archived roster retains exact original identity"),
        ("windows_probe", "eligible archive preserves prior attendance and movements and writes exact audits and receipt"),
        ("windows_probe", "NATIVE ROSTER ARCHIVE ELIGIBLE ACCOUNT ACCEPTANCE PASS"),
        ("release", "$output.Contains('NATIVE ROSTER ARCHIVE ELIGIBLE ACCOUNT ACCEPTANCE PASS')"),
        ("windows_probe", "eligible archive historical attendance record exists"),
        ("windows_probe", "eligible archive historical attendance is unique"),
        ("windows_probe", "eligible archive fixture contains target historical attendance snapshot"),
        ("windows_probe", "eligible archive linked session resolves before suspension"),
        ("windows_probe", "eligible archive previously resolvable nonce is rejected after suspension"),
        ("windows_probe", "eligible archive correct password cannot sign in after linked account suspension"),
        ("windows_probe", "eligible archive preserves all target historical attendance snapshot fields"),
        ("windows_probe", "NATIVE ROSTER ARCHIVE HISTORICAL ATTENDANCE AUTH ACCEPTANCE PASS"),
        ("release", "$output.Contains('NATIVE ROSTER ARCHIVE HISTORICAL ATTENDANCE AUTH ACCEPTANCE PASS')"),
        ("windows_probe", "mixed archive fixture independently proves two eligible and one same-day assignment"),
        ("windows_probe", "mixed archive canonical blocker rejects entire three-member approval"),
        ("windows_probe", "mixed archive acknowledgements cannot authorize partial batch"),
        ("windows_probe", "mixed archive blocked batch leaves every member and durable write count unchanged"),
        ("windows_probe", "mixed archive selection change invalidates blocked preview and acknowledgements"),
        ("windows_probe", "mixed archive fresh canonical preview binds only two eligible identities"),
        ("windows_probe", "mixed archive fresh dual acknowledgement authorizes exact eligible batch"),
        ("windows_probe", "mixed archive verified receipt contains both and only approved members"),
        ("windows_probe", "mixed archive commits both eligible members and preserves excluded individual and history"),
        ("windows_probe", "mixed archive active roster reconciles excluded individual"),
        ("windows_probe", "mixed archive archived roster reconciles both approved identities"),
        ("windows_probe", "mixed archive writes exactly two audits and one atomic receipt without changing attendance or movement history"),
        ("windows_probe", "NATIVE ROSTER ARCHIVE MIXED BATCH ACCEPTANCE PASS"),
        ("windows_probe", "archive role founder obtains canonical eligible preview"),
        ("windows_probe", "archive role founder dual approval is ready before logout"),
        ("windows_probe", "archive role logout revokes founder and scrubs approved review"),
        ("windows_probe", "archive role revoked founder preview cannot commit through real adapter"),
        ("windows_probe", "archive role actual canonical supervisor login succeeds"),
        ("windows_probe", "archive role supervisor cannot navigate or open removal"),
        ("windows_probe", "archive role direct stale UI calls expose no administration or approval"),
        ("windows_probe", "archive role supervisor direct adapter preview denied"),
        ("windows_probe", "archive role supervisor direct adapter commit denied"),
        ("windows_probe", "archive role forged privileged role cannot override stored supervisor role"),
        ("windows_probe", "archive role rejected attempts preserve roster history and mutation evidence"),
        ("windows_probe", "archive role supervisor logout revokes actual session"),
        ("windows_probe", "NATIVE ROSTER ARCHIVE ROLE SESSION ACCEPTANCE PASS"),
        ("windows_probe", "ordinary archive actual canonical administrator login succeeds"),
        ("windows_probe", "ordinary archive distinct durable identity and nonce"),
        ("windows_probe", "ordinary archive refuses previous founder approval without writes"),
        ("windows_probe", "ordinary archive authorized navigation"),
        ("windows_probe", "ordinary archive exact still-active target"),
        ("windows_probe", "ordinary archive no inherited selection or approval"),
        ("windows_probe", "ordinary archive fresh canonical session-bound preview"),
        ("windows_probe", "ordinary archive single acknowledgement insufficient"),
        ("windows_probe", "ordinary archive fresh dual approval authorizes commit"),
        ("windows_probe", "ordinary archive verified exact canonical receipt"),
        ("windows_probe", "ordinary archive exact durable write preserves actor and historical records"),
        ("windows_probe", "ordinary archive reconciles archived roster and denies repeat"),
        ("windows_probe", "ordinary archive logout revokes session and clears evidence"),
        ("windows_probe", "NATIVE ROSTER ARCHIVE ORDINARY ADMIN ACCEPTANCE PASS"),
        ("windows_probe", "archive visual all review controls realized"),
        ("windows_probe", "archive visual RTL controls fit arranged presenter at "),
        ("windows_probe", "archive visual exact Arabic selection and review column headers"),
        ("windows_probe", "archive visual resize preserves fresh preview and disabled confirmation"),
        ("windows_probe", "archive visual actual acknowledgement controls"),
        ("windows_probe", "archive visual actual confirmation enabled only after both acknowledgements"),
        ("windows_probe", "(Width: 1024d, Height: 720d)"),
        ("windows_probe", "control.TransformToAncestor(presenter).TransformBounds("),
        ("windows_probe", "NATIVE ROSTER ARCHIVE REVIEW LAYOUT ACCEPTANCE PASS"),
        ("windows_probe", "bulk transfer all-sites entry denied"),
        ("windows_probe", "bulk transfer direct all-sites entry denied"),
        ("windows_probe", "bulk transfer destination canonical receipt"),
        ("windows_probe", "bulk transfer actual RTL current-page options and no implicit selection"),
        ("windows_probe", "bulk transfer excludes source from actual destination picker"),
        ("windows_probe", "bulk transfer row highlight is not approval"),
        ("windows_probe", "bulk transfer same-source destination rejected"),
        ("windows_probe", "bulk transfer exact selection and destination require preview"),
        ("windows_probe", "bulk transfer canonical exact preview without consent"),
        ("windows_probe", "bulk transfer actual bound consent enables approval"),
        ("windows_probe", "bulk transfer selection change invalidates preview and consent without writes"),
        ("windows_probe", "bulk transfer fresh exact batch requires fresh consent"),
        ("windows_probe", "bulk transfer one verified two-person receipt"),
        ("windows_probe", "bulk transfer durable exact two movements one receipt and preserved attendance and excluded assignment"),
        ("windows_probe", "bulk transfer close scrubs approved identities"),
        ("windows_probe", "NATIVE BULK INTERNAL TRANSFER ATOMIC ACCEPTANCE PASS"),
        ("release", "$output.Contains('NATIVE ROSTER ARCHIVE MIXED BATCH ACCEPTANCE PASS')"),
        ("release", "$output.Contains('NATIVE ROSTER ARCHIVE ROLE SESSION ACCEPTANCE PASS')"),
        ("release", "$output.Contains('NATIVE ROSTER ARCHIVE ORDINARY ADMIN ACCEPTANCE PASS')"),
        ("release", "$output.Contains('NATIVE ROSTER ARCHIVE REVIEW LAYOUT ACCEPTANCE PASS')"),
        ("release", "$output.Contains('NATIVE BULK INTERNAL TRANSFER ATOMIC ACCEPTANCE PASS')"),
        ("windows_probe", "external lookup begins with durable inactive identity and closed assignment"),
        ("windows_probe", "external lookup exact number matches original transferred identity"),
        ("windows_probe", "external lookup actual RTL read-only results grid"),
        ("windows_probe", "external lookup close scrubs private results and preserves dashboard snapshot"),
        ("windows_probe", "external lookup preserves durable movement attendance revisions and audit"),
        ("windows_probe", "NATIVE EXTERNAL PERSON LOOKUP ACCEPTANCE PASS"),
        ("windows_probe", "transfer entry starts with all sites and a loaded canonical directory"),
        ("windows_probe", "transfer entry all-sites selection disables both actual transfer buttons"),
        ("windows_probe", "transfer entry direct all-sites commands cannot open a review"),
        ("windows_probe", "internal transfer RTL review shows exact identity and excludes source destination"),
        ("windows_probe", "internal transfer rejects direct same-source destination"),
        ("windows_probe", "internal transfer rejects unknown destination"),
        ("windows_probe", "internal transfer real confirmation enabled only after canonical preview"),
        ("windows_probe", "internal transfer close scrubs review and rejects obsolete row"),
        ("windows_probe", "external transfer RTL review shows exact identity and hides internal selector"),
        ("windows_probe", "external transfer rejects blank destination"),
        ("windows_probe", "external transfer rejects one-character destination"),
        ("windows_probe", "external transfer real confirmation enabled only after canonical preview"),
        ("windows_probe", "external transfer close scrubs review and rejects obsolete row"),
        ("windows_probe", "NATIVE SINGLE INTERNAL TRANSFER ENTRY ACCEPTANCE PASS"),
        ("windows_probe", "NATIVE SINGLE EXTERNAL TRANSFER ENTRY ACCEPTANCE PASS"),
        ("windows_probe", "external lookup bound grid exists"),
        ("release", "$output.Contains('NATIVE EXTERNAL PERSON LOOKUP ACCEPTANCE PASS')"),
        ("release", "$output.Contains('NATIVE SINGLE INTERNAL TRANSFER ENTRY ACCEPTANCE PASS')"),
        ("release", "$output.Contains('NATIVE SINGLE EXTERNAL TRANSFER ENTRY ACCEPTANCE PASS')"),
        ("windows_probe", "dashboard logout starts with a populated snapshot"),
        ("windows_probe", "dashboard logout starts with enabled read commands"),
        ("windows_probe", "dashboard logout removes all personnel and aggregate data"),
        ("windows_probe", "dashboard logout resets search filters and pagination"),
        ("windows_probe", "dashboard logout denies all read and navigation commands"),
        ("windows_probe", "NATIVE DASHBOARD LOGOUT PRIVACY ACCEPTANCE PASS"),
        ("release", "-not $output.Contains('NATIVE DASHBOARD LOGOUT PRIVACY ACCEPTANCE PASS') -or"),
        ("windows_probe", "group audit verifies real actor and immutable previous event hash"),
        ("windows_probe", "group audit reconciles actual workbook hash and approved counters without personal contents"),
        ("windows_probe", "group audit preview writes neither file nor audit"),
        ("windows_probe", "group failed audit removes new workbook preserves prior files and consumes approval"),
        ("windows_probe", "CREATE TRIGGER ProbeRejectGroupExportAudit BEFORE INSERT ON AuditEvents"),
        ("windows_probe", "NATIVE PROBE CHECKPOINT: group Excel durable audit and rollback on audit failure verified"),
        ("release", "NATIVE PROBE CHECKPOINT: group Excel durable audit and rollback on audit failure verified"),
        ("windows_probe", "group destination drift rejects stale confirmation before any new file or audit"),
        ("windows_probe", "group destination changed folder requires a distinct fresh approval fingerprint"),
        ("windows_probe", "group destination regression preserves prior workbook hashes and audit ledger"),
        ("windows_probe", "NATIVE PROBE CHECKPOINT: group Excel destination-bound approval and stale-path rejection verified"),
        ("release", "NATIVE PROBE CHECKPOINT: group Excel destination-bound approval and stale-path rejection verified"),
        ("windows_probe", "junction fixture proves actual Windows reparse redirection"),
        ("windows_probe", "output policy rejects direct junction and junction ancestor before probing writes"),
        ("windows_probe", "group junction preview refuses redirected destination without file or audit"),
        ("windows_probe", "junction cleanup preserves target sentinel"),
        ("windows_probe", "junction regression preserves prior exports and audit ledger"),
        ("windows_probe", "NATIVE PROBE CHECKPOINT: output junction and ancestor redirection rejected"),
        ("release", "NATIVE PROBE CHECKPOINT: output junction and ancestor redirection rejected"),
        ("windows_probe", "fresh filtered group preview creates no files"),
        ("windows_probe", "independent group workbook has four worksheet parts"),
        ("windows_probe", "group XLSX includes selected identities and excludes unrelated person"),
        ("windows_probe", "group export preserves attendance and records exactly one new audit"),
        ("release", "NATIVE PROBE CHECKPOINT: group historical Excel selection, filter invalidation and four sheets verified"),
        ("windows_probe", "individual preview writes no workbook or export audit"),
        ("windows_probe", "individual Excel verified nine-sheet receipt and single-use approval"),
        ("windows_probe", "independent individual workbook has nine worksheet parts"),
        ("windows_probe", "individual XLSX content matches selected identity and excludes other personnel"),
        ("windows_probe", "individual export has exactly one audit and preserves attendance history"),
        ("release", "NATIVE PROBE CHECKPOINT: individual historical Excel identity, nine sheets and durable audit verified"),
        ("windows_probe", "Excel rejects path traversal filename"),
        ("windows_probe", "Excel preview creates no workbooks or attendance mutations"),
        ("windows_probe", "ZipFile.OpenRead(file.FilePath)"),
        ("windows_probe", "independent XLSX readback matches selected attendance and excluded person"),
        ("windows_probe", "Excel export leaves attendance and revision history unchanged"),
        ("release", "NATIVE PROBE CHECKPOINT: monthly Excel preview, safe destination and independent workbook readback verified"),
        ("windows_probe", "three real fixture persons"),
        ("windows_probe", "group initial preview writes no attendance or audit"),
        ("windows_probe", "mixed prepared and unprepared selection rejected"),
        ("windows_probe", "group revision exactly two durable histories and excluded third person"),
        ("windows_probe", "bulk logout scrubs selection and revokes durable session"),
        ("release", "-ArgumentList '--bulk'"),
        ("release", "$process.WaitForExit(1200000)"),
        ("release", "# Packaging only; separate artifact acceptance jobs test the genuine uploads.\n    timeout-minutes: 45"),
        ("release", "NATIVE BULK PROBE PASS: group selection, atomic attendance and durable logout"),
        ("release", "NATIVE PROBE CHECKPOINT: bulk initial and revision, mixed selection rejection and excluded person verified"),
        ("windows_probe", "bridge.ErrorCode"),
        ("windows_probe", "await SeedFixtureSchedulerWatermarkAsync(db, clock.GetUtcNow());"),
        ("windows_probe", "ex.ErrorCode == BridgeErrorCodes.ClockRollbackSuspected"),
        ("windows_probe", "rollback guard rejects simulated earlier clock without durable mutations"),
        ("windows_probe", "clock.Hour = 5;"),
        ("windows_probe", "clock.Hour = 7;"),
        ("windows_probe", "no automatic preparation before due time"),
        ("windows_probe", "scheduled run preserves reviewed manual attendance"),
        ("windows_probe", "active permission propagated on inclusive range day"),
        ("windows_probe", "scheduler restart and replay never duplicate records or ledger"),
        ("windows_probe", "expired permission not carried forward without configured fallback"),
        ("windows_probe", "scheduler preserves original human history and exact automatic audit count"),
        ("windows_probe", "configured fallback applies without reviving expired permission or user session"),
        ("release", "NATIVE PROBE CHECKPOINT: scheduled permission propagation, expiry, replay and fallback verified"),
        ("windows_probe", "await vm.RecordGenuineUserActivityAsync();"),
        ("windows_probe", "operator session expired or invalid before "),
        ("windows_probe", 'await RecordProbeOperatorActionAsync(vm, "open monthly readback after cutoff");'),
        ("windows_probe", 'await RecordProbeOperatorActionAsync(vm, "open permission review");'),
        ("windows_probe", "monthly canonical read failed: "),
        ("windows_probe", "missing range dates rejected"),
        ("windows_probe", "reversed range dates rejected"),
        ("windows_probe", "editing range invalidates previous approval"),
        ("windows_probe", "leave previews do not write attendance, ranges or audit"),
        ("windows_probe", "permission preview does not terminate active leave"),
        ("windows_probe", "permission replaces active range while preserving leave history and audits"),
        ("windows_probe", "monthly permission cell matches durable record"),
        ("release", "NATIVE PROBE CHECKPOINT: bounded leave and permission, invalidation and durable range history verified"),
        ("windows_probe", "initial attendance preview writes no record or audit"),
        ("windows_probe", "one durable attendance revision and immutable prior status"),
        ("windows_probe", "canonical cutoff blocks new approval"),
        ("windows_probe", "cutoff rejection leaves durable attendance unchanged"),
        ("windows_probe", "monthly cell matches durable revised attendance"),
        ("release", "NATIVE PROBE CHECKPOINT: attendance initial commit, revision, cutoff and monthly readback verified"),
        ("windows_probe", "TimeSpan.FromSeconds(60)"),
        ("windows_probe", "Console.Out.Flush();"),
        ("windows_probe", "Require(mutation.HasReceipt && !mutation.HasUnverifiedCommit"),
        ("release", "$primaryTimeoutMs = if ($env:RUNTIME -eq 'win-x86') { 1200000 } else { 960000 }"),
        ("release", "$process.WaitForExit($primaryTimeoutMs)"),
        ("release", "Native primary process elapsed seconds:"),
        ("release", "foreach ($log in @($stdout, $stderr))"),
        ("release", 'throw "Real native WPF probe timed out after $($primaryTimeoutMs / 1000) seconds; see last stage above"'),
        ("windows_probe", "create preview is non-mutating"),
        ("windows_probe", "edit preview is non-mutating"),
        ("windows_probe", "durable identity history and exactly one correction audit"),
        ("windows_probe", "populated dashboard reflects corrected identity"),
        ("release", "NATIVE PROBE CHECKPOINT: personnel create and identity correction durable readback verified"),
        ("windows_probe", "personnel.Command.Execute(personnel.CommandParameter);"),
        ("windows_probe", "monthly.Command.Execute(monthly.CommandParameter);"),
        ("windows_probe", "vm.NavigateCommand.Execute(NativeScreen.Settings);"),
        ("windows_probe", "vm.Settings.Diagnostics.Integrity == NativeIntegrityStatus.Passed"),
        ("windows_probe", "logout scrubs settings and denies reports"),
        ("release", "NATIVE PROBE CHECKPOINT: reports template and both authorized destinations verified"),
        ("release", "NATIVE PROBE CHECKPOINT: settings template, canonical overview and encrypted integrity verified"),
        ("windows_probe", "vm.NavigateCommand.Execute(NativeScreen.Administration);"),
        ("windows_probe", "vm.NavigateCommand.Execute(NativeScreen.Accounts);"),
        ("windows_probe", "vm.NavigateCommand.Execute(NativeScreen.AuditLog);"),
        ("windows_probe", "await vm.Audit.SearchAsync();"),
        ("windows_probe", "logout scrubs administrative account and audit data"),
        ("release", "NATIVE PROBE CHECKPOINT: administration personnel directory verified"),
        ("release", "NATIVE PROBE CHECKPOINT: founder accounts template and canonical row verified"),
        ("release", "NATIVE PROBE CHECKPOINT: audit template and canonical login event verified"),
        ("release", "NATIVE AUDIT DETAIL ACCEPTANCE PASS"),
        ("release", "NATIVE AUDIT DESCRIPTION ACCEPTANCE PASS"),
        ("release", "NATIVE AUDIT HIDE HISTORY ACCEPTANCE PASS"),
        ("windows_probe", "audit hide exactly one additional overlay audit and receipt"),
        ("windows_probe", "audit hide ordinary list excludes hidden event"),
        ("windows_probe", "audit history original edit and hide evidence preserved in sequence"),
        ("windows_probe", "audit history read and close preserve all durable evidence"),
        ("windows_probe", "audit edit preview and cancellation preserve durable evidence"),
        ("windows_probe", "audit edit exactly one overlay audit and receipt"),
        ("windows_probe", "ExecuteBoundButton(presenter, edit.ConfirmCommand);"),
        ("windows_probe", "audit edit original description hash and chain preserved"),
        ("windows_probe", "audit detail independently matches encrypted original event hash"),
        ("windows_probe", "audit filter edit invalidates old detail and stale row command"),
        ("windows_probe", "audit detail and filter operations preserve original evidence and overlays"),
        ("windows_probe", "vm.NavigateCommand.Execute(NativeScreen.DailyAttendance);"),
        ("windows_probe", "vm.NavigateCommand.Execute(NativeScreen.MonthlyAttendance);"),
        ("windows_probe", "DateTime.DaysInMonth(period.Year, period.Month)"),
        ("windows_probe", "logout scrubs both attendance rosters"),
        ("release", "NATIVE PROBE CHECKPOINT: daily attendance navigation, template and SQLCipher roster verified"),
        ("release", "NATIVE PROBE CHECKPOINT: monthly attendance navigation, template and calendar verified"),
        ("vm", "ResolveSessionAsync(answer.Identity.SessionNonce"),
        ("vm", "IsAuthenticated && _pages.ContainsKey"),
        ("vm", "if (_active is not { } live || !Matches(prior, live)) return;"),
        ("vm", "if (_active is { } live && Matches(prior, live))"),
        ("vm", "if (_active is not { } live || !Matches(session, live)) return;"),
        ("vm", "if (_active is { } live && Matches(session, live))"),
        ("vm", "await InvalidateSessionAsync(prior,"),
        ("vm", "await InvalidateSessionAsync(session,"),
        ("vm", "if (_active is not { } live || !Matches(prior, live) || _backend is null) return;"),
        ("vm", "ForgetSession(message);"),
        ("vm", "await backend.RevokeSessionAsync(prior.SessionNonce, CancellationToken.None);"),
        ("tests", "Invalidated_session_requires_exact_durable_cleanup_before_reentry"),
        ("vm", 'ForgetSession("");'),
        ("vm", "await backend.RevokeSessionAsync(session.SessionNonce, ct);"),
        ("vm", "_active = null;"),
        ("shared", "_logoutStarted.TryAdd(sessionNonce, 0);"),
        ("shared", "CancelRevokedLifetime(lifetime);"),
        ("shared", "lifetime.Cancel(throwOnFirstException: false);"),
        ("shared", "catch (AggregateException)"),
        ("issuance_tests", "Faulting_revocation_callback_cannot_prevent_durable_logout_or_duplicate_audit"),
        ("vm", "signInDispatched = true;"),
        ("vm", "signInReturned = true;"),
        ("vm", "if (signInDispatched && !signInReturned)"),
        ("shared", "attemptedNonce = nonce;"),
        ("shared", "await RevokeSessionAsync(attemptedNonce, CancellationToken.None)"),
        ("shared", "new AggregateException(issuanceFailure, cleanupFailure)"),
        ("issuance_tests", "DEFERRABLE INITIALLY DEFERRED"),
        ("vm", "issued = answer.Identity;"),
        ("vm", "admitted = true;"),
        ("vm", "if (issued is not null && !admitted)"),
        ("vm", "await backend.RevokeSessionAsync(issued.SessionNonce, CancellationToken.None);"),
        ("vm", "if (foundingAttempt && !admitted && _isReady)"),
        ("vm", "_isFirstRun = !await backend.IsProvisionedAsync(CancellationToken.None);"),
        ("vm", "_isReady = false;"),
        ("backend", "ProvisionFirstAdministratorAsync("),
        ("backend", "RevokeOrphanedSessionsOnStartupAsync("),
        ("native_app", r'Local\AlTamamDaily_DesktopHost'),
        ("host", 'Binding="{Binding IsAuthenticated}"'),
        ("release", "dotnet publish src/AlTamam.DesktopHost/AlTamam.DesktopHost.csproj"),
    ):
        changed=files.copy()
        changed[key]=changed[key].replace(term,"INTENTIONALLY_REMOVED")
        assert check(changed),f"Negative-path regression was bypassed for {key}: {term}"
    # An early logout in the shared path must fail even when the isolated
    # branch has a valid logout. Each isolated branch must exit explicitly.
    for before, after in (
        ("await ProbeMonthlyExcelAsync(presenter, bulkVm, db, outputFolder);",
         "await bulkVm.LogoutAsync();\n                    await ProbeMonthlyExcelAsync(presenter, bulkVm, db, outputFolder);"),
        ('"external batch partition durable founder logout and scrubbed attendance");\n                    return;',
         '"external batch partition durable founder logout and scrubbed attendance");'),
        ('"archive partition three durable logouts and scrubbed attendance");\n                    return;',
         '"archive partition three durable logouts and scrubbed attendance");'),
    ):
        changed = files.copy()
        changed["windows_probe"] = changed["windows_probe"].replace(before, after, 1)
        assert changed["windows_probe"] != files["windows_probe"], "Missing partition ordering mutation target: " + before
        assert check(changed), "Native partition ordering regression was bypassed: " + before
    # Negative mutations specific to job vs cleanup semantics. The cleanup
    # exemption must never extend to a build or upload step.
    for before, after in (
        ("  package:\n", "  package:\n    if: always()\n"),
        ("      - name: Build Portable ZIP (clean directory, real runnable EXE)\n",
         "      - name: Build Portable ZIP (clean directory, real runnable EXE)\n        if: always()\n"),
        ("      - name: Upload development Portable x86 (NOT release candidate)\n        if: env.BUILD_MODE == 'development'",
         "      - name: Upload development Portable x86 (NOT release candidate)\n        if: always()"),
        ("      - name: Always remove temporary Windows signing certificate\n        if: always()",
         "      - name: Always remove temporary Windows signing certificate\n        if: always()\n        continue-on-error: true"),
        ("          if (Test-Path -LiteralPath $dir) { Remove-Item -LiteralPath $dir -Force -ErrorAction Stop }",
         "          if (Test-Path -LiteralPath $dir) { Remove-Item -LiteralPath $dir -Force -ErrorAction Stop }\n          Write-Host 'unexpected cleanup action'"),
    ):
        changed = files.copy()
        changed["release"] = changed["release"].replace(before, after, 1)
        assert changed["release"] != files["release"], "Missing bypass mutation target: " + before
        assert check(changed), "Package failure bypass not rejected: " + before
    # Removing a single independent leg or allowing a matrix exclusion must fail.
    for before, after in (
        ("        scenario: [primary, bulk, movements, return, archive-roles, external-batch, account-lifecycle, roster-commits, storage, mixed-audited, crash-individual+account-review, crash-group+account-commit, mixed-reverse+account-roles, site-commits+populated-roster-commits, import-preview+import-commit, import-issues-export+roster-export-cancel, roster-export-route+account-password]", "        scenario: [primary, bulk, movements, return, archive-roles, external-batch, account-lifecycle, roster-commits, storage, mixed-audited, crash-individual+account-review, crash-group+account-commit, mixed-reverse+account-roles, site-commits+populated-roster-commits, import-preview+import-commit, import-issues-export+roster-export-cancel, roster-export-route+account-password]\n        exclude:\n          - runtime: win-x86\n            scenario: crash-individual+account-review"),
        ("crash-individual+account-review", "crash-individual"),
        ("crash-group+account-commit", "crash-group+account-review"),
        ("foreach ($scenario in $scenarios) {", "foreach ($scenario in @($scenarios[0])) {"),
        ("$env:NATIVE_SCENARIO = $scenario", "$env:NATIVE_SCENARIO = $scenarios[0]"),
        ("$env:NATIVE_SCENARIO = $scenario", "$env:NATIVE_SCENARIO = $scenario + '-wrong'"),
        ("$env:NATIVE_SCENARIO = $scenario", "# $env:NATIVE_SCENARIO = $scenario"),
        ("$env:NATIVE_SCENARIO = $scenario", "$env:NATIVE_SCENARIO = $scenario\n          $env:NATIVE_SCENARIO = $scenarios[0]"),
        ("$passedScenarios.Add($scenario)", "# missing pass evidence"),
        ("$failedScenarios.Add($scenario)", "# ignored scenario failure"),
        ('throw "Native acceptance batch failed:', 'Write-Host "Native acceptance batch failed:'),
        ("elseif ($env:NATIVE_SCENARIO -eq 'crash-individual') {", "elseif ($env:NATIVE_SCENARIO -eq 'not-required') {"),
        ("    # Heavy cases stay standalone; short pairs use separate processes and fresh fixtures on one runner.\n    timeout-minutes: 30", "    # Heavy cases stay standalone; short pairs use separate processes and fresh fixtures on one runner.\n    timeout-minutes: 55"),
        ("    # Heavy cases stay standalone; short pairs use separate processes and fresh fixtures on one runner.\n    timeout-minutes: 30", "    # Heavy cases stay standalone; short pairs use separate processes and fresh fixtures on one runner."),
        ("if ($LASTEXITCODE -ne 0) { throw 'FAT32 VHD acceptance failed' }", "# ignored FAT32 failure"),
    ):
        changed = files.copy()
        changed["release"] = changed["release"].replace(before, after, 1)
        assert changed["release"] != files["release"], "Missing split matrix mutation target: " + before
        assert check(changed), "Native split matrix failure bypass not rejected: " + before
    print("NATIVE AUTH PHASE1 CONTRACT PASS: RTL parity, live SQLCipher, native RBAC, login/expiry/logout and unchanged production gates")
