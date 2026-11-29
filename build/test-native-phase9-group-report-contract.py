#!/usr/bin/env python3
"""Phase 9 group report contract: canonical encrypted source or fail closed.

In addition to the native xUnit tests, verify WPF wiring and original
read-only SQLCipher authority. Negative mutations prove every gate is active.
"""
from pathlib import Path
from xml.etree import ElementTree

ROOT = Path(__file__).resolve().parent.parent
FILES = {
    "canonical": "src/AlTamam.Application/Bridge/PersonnelReportService.cs",
    "contracts": "src/AlTamam.NativePresentation/NativePersonnelGroupReportContracts.cs",
    "vm": "src/AlTamam.NativePresentation/NativePersonnelGroupReportViewModel.cs",
    "adapter": "src/AlTamam.NativeDesktop/Dashboard/NativeSqlCipherDashboardReader.cs",
    "view": "src/AlTamam.NativeDesktop/Views/NativePersonnelGroupReportView.xaml",
    "viewcode": "src/AlTamam.NativeDesktop/Views/NativePersonnelGroupReportView.xaml.cs",
    "admin": "src/AlTamam.NativePresentation/AdministrationPageViewModel.cs",
    "adminview": "src/AlTamam.NativeDesktop/Views/NativePersonnelDirectoryView.xaml",
    "shell": "src/AlTamam.NativePresentation/NativeShellViewModel.cs",
    "tests": "tests/AlTamam.UnitTests/NativePersonnelGroupReportPhase9Tests.cs",
    "core": ".github/workflows/windows-ci.yml",
    "release": ".github/workflows/windows-release.yml",
}
DATA = {k: (ROOT / v).read_text(encoding="utf-8") for k,v in FILES.items()}
COMMAND = "python build/test-native-phase9-group-report-contract.py"
NEEDED = {
    "canonical": (
        "private async Task<BridgeResponse> GroupReportAsync(",
        'selected.Count is <1 or >100',
        "if(people.Count!=ids.Count)return NotFound();",
        '["mode"]="group",["personCount"]=ids.Count',
        '["attendanceTotal"]=allAttendance',
        '["movementTotal"]=allMovements',
        '["dailyStatusTotals"]=dailySummary',
        '["dailyStatusPage"]=summaryPage',
        '["dailyStatusHasNext"]=summaryHasNext',
        '["dateFrom"]=from,["dateTo"]=to',
        "WHERE PersonId IN ({placeholders})",
        "($moveType=0 OR MovementType=$moveType)",
    ),
    "contracts": (
        "INativePersonnelGroupReportReader", "ReadGroupAsync(",
        "NativePersonnelGroupReportRequest(",
        "NativePersonnelGroupReportSnapshot(",
        "NativePersonnelGroupPerson(",
        "NativePersonnelGroupDailyStatus(",
        "IReadOnlyList<string> PersonIds",
    ),
    "vm": (
        "RoleAuthorizationPolicy.CanAccessUsersManagement(actor.Role)",
        "ReferenceEquals(_currentRows?.Invoke(), rows)",
        "rows.Any(current => ReferenceEquals(current, row))",
        "_approvedRows.TryGetValue(row.PersonId",
        "_candidateRows.Any(current => ReferenceEquals(current, row))",
        "_selectedRows.Count + added.Length > 100",
        "ReferenceEquals(_rosterPending, linked)",
        "Open(IReadOnlyList<NativePersonnelDisplayRow> rows)",
        "SelectRows(IReadOnlyList<NativePersonnelDisplayRow> selected)",
        "selected.Count > 100",
        "candidates.Any(c => ReferenceEquals(c, r))",
        "RunAsync(CancellationToken ct = default)",
        "ClearFiltersAsync(CancellationToken ct = default)",
        "NextSummaryAsync(CancellationToken ct = default)",
        "PreviousSummaryAsync(CancellationToken ct = default)",
        "version != _generation || linked.IsCancellationRequested",
        "report.PersonIds.SequenceEqual(request.PersonIds, StringComparer.Ordinal)",
        "report.StatusTotals.Sum(s => s.Count) != report.AttendanceTotal",
        "_report = null;",
    ),
    "adapter": (
        "INativePersonnelGroupReportReader",
        "ReadGroupAsync(",
        "await VerifyPersonnelManagerAsync(actor, ct).ConfigureAwait(false)",
        "new PersonnelReportService(database)",
        '["personIds"] = new JsonArray(',
        'RequiredText(data, "mode") != "group"',
        'RequiredNumber(data, "personCount") != request.PersonIds.Count',
        'RequiredNumber(data, "dailyStatusPage") != request.SummaryPage',
        "id != request.PersonIds[index]",
        'RequiredArray(data, "dailyStatusTotals")',
        "report.Persons.Sum(x => x.AttendanceTotal) != report.AttendanceTotal",
        "report.StatusTotals.Sum(x => x.Count) != report.AttendanceTotal",
    ),
    "view": (
        'FlowDirection="RightToLeft"',
        'SelectionMode="Multiple"',
        'SelectionChanged="OnGroupSelectionChanged"',
        "Binding CandidateRows",
        "Binding AddPageSelectionCommand",
        "Binding PreviousRosterPageCommand",
        "Binding NextRosterPageCommand",
        "Binding SelectedPeople",
        "RemoveSelectedPersonCommand",
        "Binding CanSelectRosterRows",
        "Binding RunCommand",
        "Binding Report.Persons",
        "Binding Report.StatusTotals",
        "Binding Report.DailyStatuses",
        "Binding NextSummaryCommand",
        "Binding PreviousSummaryCommand",
        "Binding CloseCommand",
        "قراءة فقط",
    ),
    "viewcode": (
        "OnGroupSelectionChanged(", "vm.SelectRows(",
        "OfType<NativePersonnelDisplayRow>()",
    ),
    "admin": (
        "new NativePersonnelGroupReportViewModel()",
        "GroupReport.Open(_rows)",
        "GroupReport.AttachBackend(groupBackend",
        "GroupReport.AttachRosterPaging(",
        "ReadGroupRosterPageAsync(",
        "page.TotalRows != _total || page.Rows.Count != expected",
        "private bool CanOpenGroupReport()",
        "GroupReport.Close();",
        "OpenGroupReportCommand",
    ),
    "adminview": (
        "Binding OpenGroupReportCommand",
        "<views:NativePersonnelGroupReportView",
        'DataContext="{Binding GroupReport}"',
    ),
    "shell": ("Administration.GroupReport.Close();",),
    "tests": (
        "Explicit_selected_current_roster_rows_keep_identity_and_source_order",
        "Missing_explicit_selection_and_outside_page_row_cannot_be_read",
        "More_than_100_rows_or_duplicate_person_ids_fail_closed",
        "Inclusive_dates_and_movement_type_survive_source_paging",
        "Invalid_date_or_movement_filter_does_not_touch_sqlcipher",
        "Forged_person_order_or_totals_are_rejected_without_showing_any_data",
        "Session_revocation_and_roster_refresh_invalidate_original_selection",
        "Superseded_async_read_cannot_overwrite_new_selection",
        "Closing_dialog_clears_sensitive_person_data_and_ignores_late_result",
        "Paged_picker_accumulates_only_explicit_verified_rows_and_removes_by_identity",
        "Paged_picker_rejects_forged_rows_and_does_not_keep_old_approval",
        "Paged_picker_revoked_session_or_replaced_origin_cannot_adopt_late_page",
        "Paged_picker_total_limit_rejects_addition_without_truncation",
        "Paged_picker_rechecks_authority_after_loading_notification",
        "Group_report_rechecks_selection_after_loading_notification",
        "Group_report_late_result_or_failure_revokes_replaced_session",
    ),
    "core": (COMMAND,),
    "release": (COMMAND,),
}
FORBIDDEN = (
    "new SqliteConnection(", "INSERT INTO ", "DELETE FROM ",
    "UPDATE Persons", "File.WriteAllBytes(", "SaveFileDialog(",
    "new PersonnelReportService("
)

def check(data):
    errors = []
    for k, terms in NEEDED.items():
        for term in terms:
            if term not in data[k]:
                errors.append(f"{k}: missing group source invariant: {term}")
    paging=data["vm"].split("private async Task LoadRosterPageAsync(",1)[-1].split("public async Task RunAsync(",1)[0]
    report=data["vm"].split("private async Task LoadAsync(",1)[-1].split("private void ResetHistoricalChoices()",1)[0]
    for name, body, ordered in (
        ("picker", paging, ("InvalidateLoadedResult();",
            "if (!ReferenceEquals(_rosterPending, linked)) return;",
            "if (!CanRead || _actor != actor || linked.IsCancellationRequested)",
            "await _pageReader(actor, page, linked.Token)")),
        ("report", report, ("Changed();", "if (version != _generation) return;",
            "if (!CanRead || _actor != actor) { Close(); return; }",
            "if (linked.IsCancellationRequested) return;",
            "await _backend.ReadGroupAsync(actor, request, linked.Token)")),
    ):
        positions=[body.find(token) for token in ordered]
        if min(positions)<0 or positions!=sorted(positions):
            errors.append(f"{name}: request admission must follow UI notifications")
    for k in ("contracts", "vm", "view", "viewcode"):
        for term in FORBIDDEN:
            if term in data[k]:
                errors.append(f"{k}: forbidden group reporter/writer: {term}")
    for k in ("view", "adminview"):
        try:
            ElementTree.fromstring(data[k])
        except ElementTree.ParseError as exc:
            errors.append(f"{k}: invalid WPF XAML: {exc}")
    if data["tests"].count("[Fact]") < 8 or data["tests"].count("[Theory]") < 1:
        errors.append("tests: missing original read, pagination, role and stale-response red cases")
    for k in ("core", "release"):
        lines = data[k].splitlines()
        positions = [i for i,line in enumerate(lines) if line.strip() == COMMAND]
        if len(positions) != 1 or positions[0] + 1 >= len(lines) or (
            "if ($LASTEXITCODE -ne 0) { throw " not in lines[positions[0] + 1]
        ):
            errors.append(f"{k}: missing fatal group-report preflight")
    return errors

if __name__ == "__main__":
    problems = check(DATA)
    if problems:
        raise SystemExit("NATIVE GROUP REPORT CONTRACT FAIL:\n" + "\n".join(problems))
    for key, term in (
        ("canonical", "if(people.Count!=ids.Count)return NotFound();"),
        ("contracts", "IReadOnlyList<string> PersonIds"),
        ("vm", "ReferenceEquals(_currentRows?.Invoke(), rows)"),
        ("vm", "report.PersonIds.SequenceEqual(request.PersonIds, StringComparer.Ordinal)"),
        ("vm", "_selectedRows.Count + added.Length > 100"),
        ("vm", "ReferenceEquals(_rosterPending, linked)"),
        ("vm", "if (!CanRead || _actor != actor || linked.IsCancellationRequested)"),
        ("vm", "if (!CanRead || _actor != actor) { Close(); return; }"),
        ("tests", "Paged_picker_rechecks_authority_after_loading_notification"),
        ("tests", "Group_report_rechecks_selection_after_loading_notification"),
        ("tests", "Group_report_late_result_or_failure_revokes_replaced_session"),
        ("view", "Binding AddPageSelectionCommand"),
        ("admin", "page.TotalRows != _total || page.Rows.Count != expected"),
        ("adapter", '["personIds"] = new JsonArray('),
        ("adapter", "id != request.PersonIds[index]"),
        ("view", 'SelectionMode="Multiple"'),
        ("viewcode", "vm.SelectRows("),
        ("admin", "GroupReport.Close();"),
        ("adminview", 'DataContext="{Binding GroupReport}"'),
        ("shell", "Administration.GroupReport.Close();"),
        ("tests", "Superseded_async_read_cannot_overwrite_new_selection"),
        ("core", COMMAND), ("release", COMMAND),
    ):
        altered = dict(DATA)
        altered[key] = altered[key].replace(term, "MUTATED_SOURCE_GUARD")
        if not check(altered):
            raise SystemExit(f"Negative group report mutation was accepted: {key}/{term}")
    print("PASS: native group PersonId identity, original SQLCipher, role, WPF selection and Core/Release gates")
