#!/usr/bin/env python3
"""Phase 8 native WPF personnel manager — read-only, fail-closed static guard.

Runs in BOTH Windows Core and Release, before C# build/real xUnit and
four-package build. Does not replace actual SQLCipher/Windows tests.
"""
from pathlib import Path
from xml.etree import ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
FILES = {
    "contracts": "src/AlTamam.NativePresentation/NativePersonnelDirectoryContracts.cs",
    "vm": "src/AlTamam.NativePresentation/AdministrationPageViewModel.cs",
    "tests": "tests/AlTamam.UnitTests/NativePersonnelDirectoryPhase8Tests.cs",
    "backend": "src/AlTamam.NativeDesktop/Dashboard/NativeSqlCipherDashboardReader.cs",
    "canonical": "src/AlTamam.Application/Bridge/PersonRosterService.cs",
    "policy": "src/AlTamam.Domain/Policies/RoleAuthorizationPolicy.cs",
    "shell": "src/AlTamam.NativePresentation/NativeShellViewModel.cs",
    "pages": "src/AlTamam.NativePresentation/NativePageViewModels.cs",
    "templates": "src/AlTamam.NativeDesktop/Views/NativeSectionTemplates.xaml",
    "xaml": "src/AlTamam.NativeDesktop/Views/NativePersonnelDirectoryView.xaml",
    "view": "src/AlTamam.NativeDesktop/Views/NativePersonnelDirectoryView.xaml.cs",
    "layout": "src/AlTamam.NativePresentation/NativeRosterLayoutViewModel.cs",
    "mutation": "src/AlTamam.NativePresentation/NativeRosterColumnMutationReview.cs",
    "layout_tests": "tests/AlTamam.UnitTests/NativeRosterLayoutPhase12Tests.cs",
    "mutation_tests": "tests/AlTamam.UnitTests/NativeRosterColumnMutationPhase12Tests.cs",
    "core": ".github/workflows/windows-ci.yml",
    "release": ".github/workflows/windows-release.yml",
}
TEXT = {k: (ROOT / p).read_text(encoding="utf-8") for k, p in FILES.items()}


def problems(files):
    failures = []

    def require(key, token):
        if token not in files[key]:
            failures.append(f"{key}: required Phase8 invariant missing: {token}")

    for key in ("templates", "xaml"):
        try:
            ET.fromstring(files[key])
        except ET.ParseError as err:
            failures.append(f"Malformed native WPF {key}: {err}")
    for token in (
        "interface INativePersonnelDirectoryReader",
        "ReadPersonnelCatalogueAsync(", "ReadPageAsync(", "ReadProfileAsync(",
        "NativePersonnelFilter(", "NativePersonnelSnapshot(",
        "NativePersonnelProfile(", "NativePersonnelIdentityHistory(",
        "NativePersonnelDisplayRow("
    ):
        require("contracts", token)
    for token in (
        "VerifyPersonnelManagerAsync(actor, ct)",
        "RoleAuthorizationPolicy.CanAccessUsersManagement(actor.Role)",
        "new PersonRosterService(database)",
        "QueryPersonsAsync(new JsonObject", "GetPersonSummaryAsync(new JsonObject",
        '["includeArchived"] = filter.OrganizationalStatus == 0',
        '["pageSize"] = filter.PageSize',
        'RequiredText(row, "personId")', "RequiredBoolean(row, \"active\")",
        "RequiredArray(data, \"customColumns\")",
        "RequiredArray(data, \"identityHistory\")",
        "new NativePersonnelSnapshot(", "new NativePersonnelProfile("
    ):
        require("backend", token)
    for token in ("QueryPersonsAsync(", "GetPersonSummaryAsync(",
                  "p.PersonId", "NormalizedServiceNumberA",
                  "RosterCustomFieldProjection.AttachAsync",
                  '["identityHistory"] = history'):
        require("canonical", token)
    require("policy", "CanAccessUsersManagement(UserRole role)")
    for token in (
        "RoleAuthorizationPolicy.CanAccessUsersManagement(actor.Role)",
        "ReadPersonnelCatalogueAsync(actor, linked.Token)",
        "_reader.ReadPageAsync(actor, filter, linked.Token)",
        "_reader.ReadProfileAsync(actor, row.PersonId, linked.Token)",
        "_boundActor != actor", "_liveActor?.Invoke() != actor",
        "version != _generation", "version != _profileGeneration",
        "ReferenceEquals(current, row)", "profile.PersonId != row.PersonId",
        "person.CustomCells[rank]", "SelectSiteAsync(", "SelectStatusAsync(",
        "SearchAsync(", "NextPageAsync(", "PreviousPageAsync(",
        "CloseProfile()", "HideRows(", "Validate(page, filter)",
        "new NativePersonnelDisplayRow("
    ):
        require("vm", token)
    for token in (
        "Administration = new AdministrationPageViewModel()",
        "Administration.AttachReader(personnelReader, () => _active)",
        "Administration.RefreshAsync()", "Administration.CloseProfile()",
        "Administration.Clear();",
        "screen != NativeScreen.Administration",
        "RoleAuthorizationPolicy.CanAccessUsersManagement(identity.Role)"
    ):
        require("shell", token)
    if "public sealed class AdministrationPageViewModel()" in files["pages"]:
        failures.append("Disconnected Administration placeholder must be removed.")
    require("templates", "<views:NativePersonnelDirectoryView")
    for token in (
        'Header="الرقم"', 'Header="الرقم (ع)"',
        'Header="الرتبة"', 'Header="الاسم"',
        'Header="الموقع"', 'Header="الحالة"',
        'IsReadOnly="True"', "SelectedSiteId", "SelectedStatus",
        "ProfileError", "SelectedProfile.IdentityHistory",
        "OpenProfileCommand", "CloseProfileCommand"
    ):
        require("xaml", token)
    for token in ("RenderCustomColumns()", "PersonnelGrid.Columns.Add(",
                  "CustomCells[{i}]", "OnSiteChanged(", "OnStatusChanged("):
        require("view", token)
    for token in (
        "Missing_session_and_supervisor_cannot_read_admin_personnel",
        "Authenticated_personnel_show_original_number_rank_site_and_stable_identity",
        "Site_status_search_and_pagination_use_exact_canonical_filters",
        "Forged_old_row_and_nonce_swap_never_read_another_person_profile",
        "Canonical_profile_history_is_read_only_and_closes_on_refresh",
        "Logout_discards_inflight_read_and_malformed_page_fails_closed"
    ):
        require("tests", token)
    for token in ("Profile_never_dispatches_after_selection_is_invalidated_by_observer",
                  "Profile_late_result_or_failure_scrubs_replaced_session"):
        require("tests",token)
    profile=files["vm"].split("public async Task OpenProfileAsync(",1)
    if len(profile)!=2:
        failures.append("Missing profile admission")
    else:
        body=profile[1].split("public void CloseProfile()",1)[0]
        ordered=("try\n        {\n            NotifyProfile();",
                 "if (version != _profileGeneration) return;",
                 "if (_liveActor?.Invoke() != actor || _boundActor != actor)",
                 "if (linked.IsCancellationRequested || !_profileOpen || !_connected || _loading ||",
                 "await _reader.ReadProfileAsync(actor, row.PersonId, linked.Token)")
        positions=[body.find(token) for token in ordered]
        if min(positions)<0 or positions!=sorted(positions):
            failures.append("Profile dispatch must follow observer/session/selection admission checks")
    for token in ("Roster_revoke_precedes_child_close_notifications_and_rejects_old_row",
                  "Roster_dispatch_rechecks_after_loading_and_catalogue_notifications",
                  "Roster_late_result_or_failure_scrubs_replaced_session"):
        require("tests",token)
    hide=files["vm"].split("private void HideRows(string error)",1)[-1].split("public async Task RefreshAsync(",1)[0]
    ordered=("_connected = false;", "_rows = [];", "CloseProfile();")
    positions=[hide.find(token) for token in ordered]
    if min(positions)<0 or positions!=sorted(positions):
        failures.append("Roster evidence must be revoked before child-close notifications")
    refresh=files["vm"].split("public async Task RefreshAsync(",1)[-1].split("private bool CanContinueRosterRead(",1)[0]
    admission="if (!CanContinueRosterRead(version, actor, linked.Token)) return;"
    if refresh.count(admission)!=5:
        failures.append("Roster read must recheck admission at all five boundaries")
    require("vm","private bool CanContinueRosterRead(int version, NativeIdentity actor, CancellationToken ct)")
    if files["tests"].count("[Fact]") < 6:
        failures.append("Missing Phase8 manager-only native C# regressions.")
    for token in ("SequenceEqual(Enumerable.Range(1,rows.Count(x=>x.Active)))",
                  "RoleAuthorizationPolicy.CanAccessUsersManagement(actor.Role)",
                  "NativeRosterColumn.ValidCatalogue(rows)"):
        require("layout",token)
    for token in ("ArabicTextNormalizer.NormalizeForSearch(Caption).Length>0",
                  "ArabicTextNormalizer.NormalizeForSearch(r.Caption)==normalized",
                  "old.StoredValueCount==0"):
        require("mutation",token)
    require("layout_tests","Active_order_must_be_contiguous_even_when_retired_rows_reuse_positions")
    require("mutation_tests","Native_caption_review_matches_canonical_arabic_normalization")
    try:
        root=ET.fromstring(files["xaml"])
        ns="{http://schemas.microsoft.com/winfx/2006/xaml/presentation}"
        groups=[node for node in root.iter(ns+"GroupBox") if node.get("Header")=="إدارة الكشوفات"]
        commands=("OpenExcelImportCommand","OpenImportHistoryCommand","OpenRosterExportCommand","OpenColumnLayoutCommand")
        if len(groups)!=1 or any(sum(command in node.get("Command","") for node in groups[0].iter(ns+"Button"))!=1 for command in commands):
            failures.append("Roster management must group all four existing commands exactly once.")
    except ET.ParseError:
        pass
    for key in ("core", "release"):
        require(key, "python build/test-native-phase8-personnel-directory-contract.py")
    for token in ("new SqliteConnection(", "ExecuteInWriteTransactionAsync(",
                  "CreatePersonAsync(", "UpdatePersonIdentityAsync(",
                  "ArchivePersonsAsync(", "RevokeSessionAsync("):
        if token in files["vm"] or token in files["view"]:
            failures.append(f"Native admin presentation may not bypass canonical bridge: {token}")
    return failures


if __name__ == "__main__":
    errors = problems(TEXT)
    if errors:
        raise SystemExit("PHASE8 NATIVE PERSONNEL FAIL:\n" + "\n".join(errors))
    for key, token in (
        ("layout", "SequenceEqual(Enumerable.Range(1,rows.Count(x=>x.Active)))"),
        ("mutation", "ArabicTextNormalizer.NormalizeForSearch(r.Caption)==normalized"),
        ("mutation", "ArabicTextNormalizer.NormalizeForSearch(Caption).Length>0"),
        ("xaml", 'Header="إدارة الكشوفات"'),
        ("xaml", "OpenColumnLayoutCommand"),
        ("xaml", "OpenExcelImportCommand"),
        ("xaml", "OpenImportHistoryCommand"),
        ("xaml", "OpenRosterExportCommand"),
        ("vm", "RoleAuthorizationPolicy.CanAccessUsersManagement(actor.Role)"),
        ("vm", "_reader.ReadProfileAsync(actor, row.PersonId, linked.Token)"),
        ("vm", "try\n        {\n            NotifyProfile();"),
        ("vm", "if (version != _profileGeneration) return;"),
        ("vm", "if (_liveActor?.Invoke() != actor || _boundActor != actor)"),
        ("vm", "if (linked.IsCancellationRequested || !_profileOpen || !_connected || _loading ||"),
        ("tests", "Profile_never_dispatches_after_selection_is_invalidated_by_observer"),
        ("tests", "Profile_late_result_or_failure_scrubs_replaced_session"),
        ("vm", "if (!CanContinueRosterRead(version, actor, linked.Token)) return;"),
        ("vm", "private bool CanContinueRosterRead(int version, NativeIdentity actor, CancellationToken ct)"),
        ("tests", "Roster_dispatch_rechecks_after_loading_and_catalogue_notifications"),
        ("tests", "Roster_revoke_precedes_child_close_notifications_and_rejects_old_row"),
        ("vm", "ReferenceEquals(current, row)"),
        ("backend", "new PersonRosterService(database)"),
        ("backend", "VerifyPersonnelManagerAsync(actor, ct)"),
        ("shell", "Administration.Clear();"),
        ("templates", "<views:NativePersonnelDirectoryView"),
        ("xaml", 'IsReadOnly="True"'),
        ("view", "CustomCells[{i}]"),
        ("tests", "Missing_session_and_supervisor_cannot_read_admin_personnel"),
        ("core", "python build/test-native-phase8-personnel-directory-contract.py"),
        ("release", "python build/test-native-phase8-personnel-directory-contract.py"),
    ):
        modified = TEXT.copy()
        modified[key] = modified[key].replace(token, "REMOVED_BY_NEGATIVE_TEST")
        if not problems(modified):
            raise SystemExit(f"Unsafe native personnel removal passed: {key}:{token}")
    print("PHASE8 NATIVE PERSONNEL PASS: canonical SQLCipher, manager RBAC, PersonId, nonce, Core+Release")
