#!/usr/bin/env python3
"""Phase 9 group Excel: strict source/preview/commit/WPF contract + mutations.

C# xUnit tests prove two-step identity/session semantics, real 4-worksheet
OOXML and formula safety. This gate runs BEFORE packaging in both pipelines.
"""
from pathlib import Path
from xml.etree import ElementTree

ROOT = Path(__file__).resolve().parent.parent
FILES = {
    "source": "src/AlTamam.Application/Bridge/PersonnelGroupExcelExportService.cs",
    "journal": "src/AlTamam.Application/Bridge/ExportPublicationJournal.cs",
    "recovery": "src/AlTamam.Application/Bridge/ExportPublicationRecoveryReader.cs",
    "recoveryvm": "src/AlTamam.NativePresentation/NativeExportRecoveryViewModel.cs",
    "settingspage": "src/AlTamam.NativePresentation/NativePageViewModels.cs",
    "settingsshell": "src/AlTamam.NativePresentation/NativeShellViewModel.cs",
    "settingstemplate": "src/AlTamam.NativeDesktop/Views/NativeSectionTemplates.xaml",
    "recoveryvmtests": "tests/AlTamam.UnitTests/NativeExportRecoveryViewModelTests.cs",
    "individual": "src/AlTamam.Application/Bridge/PersonnelIndividualExcelExportService.cs",
    "personnel": "src/AlTamam.Application/Bridge/PersonnelExcelExportService.cs",
    "monthly": "src/AlTamam.Application/Bridge/MonthlyExcelExportService.cs",
    "personneltests": "tests/AlTamam.Tests/Bridge/PersonnelExcelExportTests.cs",
    "monthlytests": "tests/AlTamam.Tests/Bridge/MonthlyExcelExportTests.cs",
    "output": "src/AlTamam.Application/Bridge/OutputDirectorySettings.cs",
    "workbook": "src/AlTamam.Application/Bridge/PersonnelGroupExcelWorkbook.cs",
    "commit": "src/AlTamam.Infrastructure/Excel/Reports/ReportWorkbookCommit.cs",
    "contracts": "src/AlTamam.NativePresentation/NativePersonnelGroupExcelContracts.cs",
    "vm": "src/AlTamam.NativePresentation/NativePersonnelGroupExcelViewModel.cs",
    "group": "src/AlTamam.NativePresentation/NativePersonnelGroupReportViewModel.cs",
    "adapter": "src/AlTamam.NativeDesktop/Dashboard/NativeSqlCipherDashboardReader.cs",
    "view": "src/AlTamam.NativeDesktop/Views/NativePersonnelGroupReportView.xaml",
    "tests": "tests/AlTamam.UnitTests/NativeGroupExcelExportPhase9Tests.cs",
    "ziptests": "tests/AlTamam.UnitTests/NativeGroupExcelWorkbookPhase9Tests.cs",
    "core": ".github/workflows/windows-ci.yml",
    "release": ".github/workflows/windows-release.yml",
}
TEXT = {k:(ROOT/p).read_text(encoding="utf-8") for k,p in FILES.items()}
COMMAND = "python build/test-native-phase9-group-excel-contract.py"
NEEDED = {
    "recoveryvmtests": (
        "Every_recovery_observation_has_distinct_nonmutating_guidance",
        "Active_observation_is_not_a_recovery_approval_and_is_session_bound",
        "Paging_uses_numeric_cursor_even_after_invalid_evidence_and_refresh_resets",
        "Paging_rejects_nonadvancing_cursor_and_clears_on_session_change",
        "Explicit_general_admin_read_is_frozen_and_never_adopts_files",
        "Pending_read_blocks_reviews_and_logout_discards_late_result",
        "Unsafe_response_and_inconsistent_page_are_rejected",
        "Revocation_during_notification_prevents_dispatch",
    ),
    "settingstemplate": (
        "Binding ReviewGuidance",
        "Binding ExportRecovery.NextCommand",
        "Binding ExportRecovery.IsAvailable",
        "Binding ExportRecovery.RefreshCommand",
        "Binding ExportRecovery.ClearCommand",
        "Binding ExportRecovery.Rows",
    ),
    "settingsshell": (
        "Settings.ExportRecovery.Attach(recoveryReader",
        "Settings.ExportRecovery.Clear();",
    ),
    "settingspage": (
        "ExportRecovery.IsBusy || Overview.IsSavingTheme",
        "ExportRecovery.Clear();",
        "ExportRecovery.PropertyChanged+=(_,_)=>NotifySessionChanged();",
    ),
    "recoveryvm": (
        "public string ReviewGuidance=>Observation switch",
        "NativeExportObservation.ActiveInThisProcess=>\"نشاط مؤكد داخل عملية البرنامج أثناء الفحص\"",
        "result.MoreAvailable!=(result.NextCursor is not null)",
        "next<=previous",
        "ReadPageAsync(cursor,_pageNumber+1,ct)",
        "reader.ReadExportRecoveryAsync(actor,pending.Token,cursor)",
        "Role:UserRole.GeneralAdministration",
        "generation!=_generation || pending.IsCancellationRequested || Authorized!=actor",
        "_bound==Authorized",
        "Array.AsReadOnly(frozen)",
        "result.Rows.Count>50",
        "_pending?.Cancel()",
    ),
    "recovery": (
        "!await EvidenceStillMatchesAsync(row.RowId, row.Key, row.Record, row.Audit, ct)",
        "!string.Equals(configured, currentFolder, StringComparison.Ordinal)",
        "s.rowid=$rowId AND s.SettingKey=$key",
        "audit == (reader.GetInt64(1) != 0)",
        "string.Equals(record, current, StringComparison.Ordinal)",
        "var activeAtStart = ExportPublicationJournal.CaptureActiveIds(database);",
        "activeAtStart.Contains(id) || ExportPublicationJournal.IsActive(database, id)",
        "items.Add(new(id, \"\", \"\", ExportRecoveryObservation.ActiveInThisProcess));",
        "observation = new(id, \"\", \"\", ExportRecoveryObservation.ActiveInThisProcess);",
        "AND ($after IS NULL OR s.rowid>$after)",
        "ORDER BY s.rowid LIMIT $limit",
        "(object?)afterRowId ?? DBNull.Value",
        "more ? records[PageLimit - 1].RowId : null",
        "initial.Role != UserRole.GeneralAdministration",
        "live.SessionNonce != initial.SessionNonce",
        "await Authorize().ConfigureAwait(false);",
        "LIMIT $limit",
        "PageLimit + 1",
        "records.Take(PageLimit)",
        "length(s.SettingValue)<=4096",
        "ExportRecoveryObservation.AuditConflict",
        "ExportRecoveryObservation.AmbiguousFiles",
        "ExportRecoveryObservation.DifferentBytes",
        "OutputDirectorySettings.IsSafeDirectory(configured, database.DatabasePath, out string folder)",
        "string.Equals(Path.GetDirectoryName(path), folder, StringComparison.Ordinal)",
        "FileMode.Open, FileAccess.Read, FileShare.Read",
        "stream.Length > MaxFileBytes",
        "CryptographicOperations.FixedTimeEquals(Convert.FromHexString(hash!), actual)",
        "FileAttributes.Directory | FileAttributes.ReparsePoint",
        "Path.GetFullPath(path)",
    ),
    "journal": (
        "ConcurrentDictionary<string, string> ActiveOperations",
        "ActiveOperations.TryAdd(Id, Path.GetFullPath(database.DatabasePath))",
        "ActiveOperations.TryRemove(Id, out _)",
        "CaptureActiveIds(AlTamamDbContext db)",
        "string.Equals(path, Path.GetFullPath(db.DatabasePath), DatabasePathComparison)",
        "_registered = true;",
        "public void Dispose()",
        "internal const string Prefix = \"NativeExportIntent:\";",
        "INSERT INTO AppSettings(SettingKey,SettingValue,UpdatedAtUtc)",
        "UPDATE AppSettings SET SettingValue=$record,UpdatedAtUtc=$now",
        "WHERE SettingKey=$key AND SettingValue=$previous;",
        "DELETE FROM AppSettings WHERE SettingKey=$key AND SettingValue=$record;",
        "next[\"state\"] = \"prepared\";",
        "CryptographicOperations.FixedTimeEquals(_preparedHash, digest)",
        "command.Transaction = tx;",
        "if (await command.ExecuteNonQueryAsync(ct).ConfigureAwait(false) != 1)",
    ),
    "individual": (
        "using var journal = new ExportPublicationJournal(database, \"nativeIndividual\");",
        "await journal.BeginAsync(destination, fingerprint, ct)",
        "await journal.PrepareAsync(temporary, ct)",
        "journal?.VerifyPreparedHash(destination, publicationHash);",
        "string exportId = journal.Id;",
        "await journal.CompleteAsync(connection, tx, path, actualHash, token)",
        "publicationHash = ReportWorkbookCommit.VerifyFlushAndMove(temporary, destination, ct);",
        "CryptographicOperations.FixedTimeEquals(publicationHash, actualHash)",
        "await auditPublication((JsonObject)receipt.DeepClone(), publicationHash, ct)",
        "ReportWorkbookCommit.TryDeleteMatchingFile(destination, publicationHash)",
        "await RequireSameFolderAsync(folder, ct).ConfigureAwait(false);",
        "await RequireSameFolderAsync(Path.GetDirectoryName(path)!, token).ConfigureAwait(false);",
        "[\"sha256\"] = Convert.ToHexString(actualHash).ToLowerInvariant()",
        "[\"fingerprint\"] = receipt[\"fingerprint\"]!.DeepClone()",
        "if (ownsTemporary && temporary is not null && approvedFolder is not null)",
        "(File.GetAttributes(path) & (FileAttributes.Directory | FileAttributes.ReparsePoint)) == 0",
        "or System.Security.SecurityException or SqliteException",
    ),
    "personnel": (
        "FileMode.CreateNew",
        "ownsPartial=true;",
        "ownsPartial=false;",
        "if(ownsPartial && File.Exists(partial) &&",
        "OutputDirectorySettings.IsSafeDirectory(directory,_db.DatabasePath,out _)",
        "(File.GetAttributes(partial) & (FileAttributes.Directory | FileAttributes.ReparsePoint)) == 0",
        "byte[] publicationHash=ReportWorkbookCommit.VerifyFlushAndMove(partial,destination,ct);",
        "ReportWorkbookCommit.TryDeleteMatchingFile(destination,publicationHash)",
    ),
    "monthly": (
        "FileMode.CreateNew",
        "ownsPartial=true;",
        "ownsPartial=false;",
        "if(ownsPartial && File.Exists(partial) &&",
        "OutputDirectorySettings.IsSafeDirectory(directory,_db.DatabasePath,out _)",
        "(File.GetAttributes(partial) & (FileAttributes.Directory | FileAttributes.ReparsePoint)) == 0",
        "byte[] publicationHash=ReportWorkbookCommit.VerifyFlushAndMove(partial,destination,ct);",
        "publications?.Add((destination,publicationHash));",
        "allowEmpty:false,publications:created",
        "ReportWorkbookCommit.TryDeleteMatchingFile(publication.Path,publication.Hash)",
    ),
    "personneltests": (
        "NativeRecoveryReadbackDiscardsChangedEvidenceBeforeReturning",
        "NativeExportIntentTransactionFaultsPreservePriorFilesAndNeverCommitPartialAudit",
        "CREATE TRIGGER TestRejectNativeIntent BEFORE INSERT ON AppSettings",
        "CREATE TRIGGER TestRejectNativeIntent BEFORE UPDATE ON AppSettings",
        "CREATE TRIGGER TestRejectNativeIntent BEFORE DELETE ON AppSettings",
        "AND TargetEntityId=substr(OLD.SettingKey,length('NativeExportIntent:')+1)",
        "test intent close after audit failure",
        "Assert.Equal(before,await AuditHashes());",
        "Assert.Equal(before,after.Take(before.Length).ToArray());",
        "Assert.Equal(fault==\"begin\"?0L:1L,Convert.ToInt64(await count.ExecuteScalarAsync()));",
        "Assert.Equal(ExportRecoveryObservation.ActiveInThisProcess,active.Observation);",
        "Assert.Equal(ExportRecoveryObservation.DifferentBytes,observed.Observation);",
        "Assert.Equal(ExportRecoveryObservation.NoFileObserved,Assert.Single(after.Items).Observation);",
        "NativeRecoveryPagesPastMalformedBoundaryWithoutExposingKeysOrSkippingRows",
        "NativeRecoveryReadbackClassifiesPendingEvidenceWithoutMutatingFilesOrLedger",
        "NativeRecoveryReadbackRejectsRevokedSessionAndNonGeneralAdministrator",
        "Assert.Equal(\"prepared\", retained[\"state\"]!.GetValue<string>());",
        "Assert.Equal(originalHash, retained[\"sha256\"]!.GetValue<string>());",
        "InterruptedPersonnelPartial_IsNotDeletedByAConflictingRetry",
        "NativeIndividualChangedPublishedBytesArePreservedAndNeverAudited",
    ),
    "monthlytests": (
        "InterruptedMonthlyPartial_IsNotDeletedByAConflictingRetry",
    ),
    "output": (
        "if (HasReparseDirectoryAncestor(folder)) return false;",
        "directory = directory.Parent",
        "File.GetAttributes(directory.FullName)",
        "(attributes & FileAttributes.ReparsePoint) != 0",
        "if (!IsSafeDirectory(folder,_db.DatabasePath,out _))",
    ),
    "source": (
        "using var journal = new ExportPublicationJournal(database, \"nativeGroup\");",
        "await journal.BeginAsync(file, expectedFingerprint, ct)",
        "await journal.PrepareAsync(partial, ct)",
        "journal.VerifyPreparedHash(file, publicationHash);",
        "string exportId = journal.Id;",
        "await journal.CompleteAsync(connection, tx, path, actualHash, token)",
        "publicationHash = ReportWorkbookCommit.VerifyFlushAndMove(partial, file, ct);",
        "CryptographicOperations.FixedTimeEquals(publicationHash, actualHash)",
        "OutputDirectorySettings.IsSafeDirectory(folder, database.DatabasePath, out _)",
        "Group Excel rollback requires operator review",
        "(File.GetAttributes(partial) & (FileAttributes.Directory | FileAttributes.ReparsePoint)) == 0",
        "private readonly PersonnelReportService _canonical = new(database);", # Canonical original source only
        ".ReportAsync(Page(input, page), ct)",
        "OutputDirectorySettings(database).GetAsync(ct)",
        "OutputDirectorySettings.IsSafeDirectory",
        "OutputDirectorySettings.IsUsableDirectory",
        "ReportWorkbookCommit.VerifyFlushAndMove(partial, file, ct)",
        "Fingerprint(first)",
        "Fingerprint(current)",
        "MaxDailyRows",
        "dailyStatusHasNext",
        "allDaily.Sum(x => Number(x, \"count\"))",
        "await authorize(ct).ConfigureAwait(false);",
        "if (published && !completed)",
        "ReportWorkbookCommit.TryDeleteMatchingFile(file, publicationHash)",
        "File.Delete(partial)",
        "public async Task<BridgeResponse> ExportAuditedAsync(",
        "private async Task<BridgeResponse> ExportAsync(",
        "live.SessionNonce != initial.SessionNonce",
        "BridgeAuditWriter.WriteAsync",
        "database.ExecuteInWriteTransactionAsync",
        "await auditPublication(receipt, publicationHash, ct).ConfigureAwait(false);",
        "SHA256.HashDataAsync(stream, token)",
        "if (ownsPartial && File.Exists(partial) &&",
        "[\"mode\"] = \"nativeGroup\"",
        "ApprovalFingerprint(data, folder)",
        "ApprovalFingerprint(first, folder)",
        "Fingerprint(current) != approvedSource",
        "Fingerprint(Obj(verifyResponse.Data)) != approvedSource",
        "await RequireSameFolderAsync(folder, ct).ConfigureAwait(false);",
        "await RequireSameFolderAsync(Path.GetDirectoryName(path)!, token).ConfigureAwait(false);",
        "Group export destination changed after approval.",
        "FileMode.CreateNew",
    ),
    "commit": (
        "public static byte[] VerifyFlushAndMove(",
        "return expectedHash;",
        "if (!TryDeleteMatchingFile(destination, expectedHash))",
        "public static bool TryDeleteMatchingFile(",
        "CryptographicOperations.FixedTimeEquals(expectedHash, currentHash)",
        "(attributes & FileAttributes.ReparsePoint) != 0",
        "(fileAttributes & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != 0",
        "File.Delete(path);",
        "ValidateWorkbook(file,cancellation);",
        "expectedHash=SHA256.HashData(file);",
        "actualHash=SHA256.HashData(published);",
        "CryptographicOperations.FixedTimeEquals(expectedHash,actualHash)",
        "File.Move(temporary,destination,overwrite:false);",
        "archive.GetEntry(\"_rels/.rels\") is null",
        "archive.GetEntry(\"xl/_rels/workbook.xml.rels\") is null",
        "new HashSet<string>(StringComparer.OrdinalIgnoreCase)",
        "if(!names.Add(entry.FullName))",
        "DtdProcessing=DtdProcessing.Prohibit",
        "XmlResolver=null",
        "ConformanceLevel=ConformanceLevel.Document",
        "reader.MoveToContent()!=XmlNodeType.Element",
        "reader.NamespaceURI!=expected.Namespace",
        "while(reader.Read())",
        "catch(XmlException ex)",
        "file.Flush(flushToDisk:true);",
    ),
    "workbook": (
        "public static class PersonnelGroupExcelWorkbook",
        "ZipArchive(output, ZipArchiveMode.Create",
        "ExcelReportLayout.Styles",
        "ExcelReportLayout.Columns",
        "ExcelReportLayout.FinishSheet",
        '"inlineStr"',
        '"rightToLeft","1"',
        "new(\"الأفراد\"",
        "new(\"الحالات\"",
        "new(\"الملخص اليومي\"",
        "new(\"حالات الأفراد\"",
        "XmlConvert.IsXmlChar",
        "1048573",
    ),
    "contracts": (
        "INativePersonnelGroupExcelBackend",
        "PreviewGroupExcelAsync(",
        "ExportGroupExcelAsync(",
        "NativeGroupExcelPreview(",
        "NativeGroupExcelReceipt(",
    ),
    "vm": (
        "OpenPreviewAsync(CancellationToken ct = default)",
        "ConfirmAsync(CancellationToken ct = default)",
        "RoleAuthorizationPolicy.CanAccessUsersManagement",
        "SameRequest(_approvedRequest, _request?.Invoke())",
        "displayed.AttendanceTotal != preview.AttendanceTotal",
        "displayed.MovementTotal != preview.MovementTotal",
        "ReferenceEquals(_approvedReport, _displayedReport())",
        "preview.Fingerprint",
        "ValidatePreview(preview, request)",
        "ValidateReceipt(receipt, preview)",
        "_preview = null; // Never retry an uncertain commit",
        "version != _generation || linked.IsCancellationRequested",
        "FilePath",
    ),
    "group": (
        "public NativePersonnelGroupExcelViewModel Excel",
        "Excel.Attach(excel",
        "private NativePersonnelGroupReportRequest? CurrentExcelRequest()",
        "Excel.Close();",
    ),
    "adapter": (
        "snapshot.MoreAvailable,snapshot.NextCursor",
        "INativeExportRecoveryReader",
        "ReadExportRecoveryAsync(NativeIdentity actor",
        "new ExportPublicationRecoveryReader(database)",
        ".ReadAsync(token=>ResolveBackupPrincipalAsync(actor,token),lifetime.Token,afterRowId)",
        "INativePersonnelGroupExcelBackend",
        "new PersonnelGroupExcelExportService(database)",
        "PreviewGroupExcelAsync(",
        "ExportGroupExcelAsync(",
        ".ExportAuditedAsync(payload, fingerprint, async token =>",
        "Group Excel session changed.",
        'RequiredText(source, "fingerprint")',
        'RequiredNumber(source, "sheetCount") != 4',
    ),
    "view": (
        "Binding Excel.OpenPreviewCommand",
        'DataContext="{Binding Excel}"',
        "Binding ConfirmCommand",
        "Binding Receipt.FilePath",
        "Binding Preview.PersonCount",
        "قبل تأكيد",
    ),
    "tests": (
        "Preview_then_explicit_confirm_uses_exact_ids_filters_and_fingerprint",
        "Changed_group_selection_or_date_after_preview_refuses_stale_export",
        "Revoked_live_role_or_new_session_cannot_export_previous_preview",
        "Displayed_group_totals_must_match_canonical_excel_preview",
        "Failing_export_clears_approval_and_never_auto_retries",
        "Late_preview_after_close_cannot_repopulate_sensitive_export",
    ),
    "ziptests": (
        "Publication_rollback_only_removes_matching_bytes_and_never_a_directory",
        "Publication_verifies_real_workbook_and_preserves_existing_destination",
        "Publication_rejects_malformed_duplicate_and_unsafe_XML_parts_before_move",
        "Publication_cancellation_before_move_never_creates_final_file",
        "Group_export_approval_binds_destination_without_changing_canonical_source_hash",
        "Workbook_is_four_real_RTL_worksheets_and_no_cell_contains_a_formula",
        "Unsafe_excel_xml_characters_are_rejected_before_any_zip_part_is_written",
        'Assert.Empty(doc.Descendants(ns + "f"))',
    ),
    "core": (COMMAND,),
    "release": (COMMAND,),
}
FORBIDDEN = {
    "recoveryvm": ("File.Delete(", "File.Move(", "new SqliteConnection(", "File.Write"),
    "recovery": ("File.Delete(", "File.Move(", "File.Write", "Directory.CreateDirectory(", "ExecuteInWriteTransactionAsync(", "INSERT INTO", "UPDATE AppSettings", "DELETE FROM", "BridgeAuditWriter.WriteAsync("),
    "individual": ("DeleteOwned(destination)", "File.Delete(destination)"),
    "personnel": ("File.Delete(destination)", "Directory.CreateDirectory(directory)"),
    "monthly": ("File.Delete(file)", "Directory.CreateDirectory(directory)"),
    "vm": ("new SqliteConnection(", "File.WriteAllBytes(", "SaveFileDialog(", "ZipArchive(", "File.Move("),
    "group": ("File.WriteAllBytes(", "new SqliteConnection(", "File.Move("),
    "workbook": ("new SqliteConnection(", "INSERT INTO", "UPDATE Persons"),
    "source": ("INSERT INTO", "UPDATE Persons SET", "DELETE FROM AttendanceRecords", "File.Delete(file)"),
    "commit": ("File.Delete(destination)",),
}
RECOVERY_GUIDANCE_ERROR = "settingstemplate: recovery row must render ReviewGuidance through an actual TextBlock.Text binding"
WPF_NS = "{http://schemas.microsoft.com/winfx/2006/xaml/presentation}"

def check_recovery_guidance_binding(source):
    try:
        root = ElementTree.fromstring(source)
    except ElementTree.ParseError:
        return False
    controls = [node for node in root.iter(WPF_NS + "ItemsControl")
                if node.get("ItemsSource") == "{Binding ExportRecovery.Rows}"]
    if len(controls) != 1:
        return False
    templates = controls[0].findall(
        f"./{WPF_NS}ItemsControl.ItemTemplate/{WPF_NS}DataTemplate")
    if len(templates) != 1:
        return False
    return sum(node.get("Text") == "{Binding ReviewGuidance}"
               for node in templates[0].iter(WPF_NS + "TextBlock")) == 1

def check(data):
    errors=[]
    if not check_recovery_guidance_binding(data["settingstemplate"]):
        errors.append(RECOVERY_GUIDANCE_ERROR)
    for key, terms in NEEDED.items():
        for term in terms:
            if term not in data[key]:
                errors.append(f"{key}: required guard missing: {term}")
    for key, terms in FORBIDDEN.items():
        for term in terms:
            if term in data[key]:
                errors.append(f"{key}: forbidden UI writer/second SQL writer: {term}")
    if data["source"].count("await RequireSameFolderAsync(folder, ct).ConfigureAwait(false);") != 3:
        errors.append("Require destination checks before write, before move and after move")
    if data["source"].find("await auditPublication(receipt, publicationHash, ct)") > data["source"].find("completed = true;"):
        errors.append("Audit must commit before success")
    for key, begin, prepare, move, verify in (
        ("source", "await journal.BeginAsync(file,", "await journal.PrepareAsync(partial,", "publicationHash = ReportWorkbookCommit.VerifyFlushAndMove(partial,", "journal.VerifyPreparedHash(file,"),
        ("individual", "await journal.BeginAsync(destination,", "await journal.PrepareAsync(temporary,", "publicationHash = ReportWorkbookCommit.VerifyFlushAndMove(temporary,", "journal?.VerifyPreparedHash(destination,"),
    ):
        body=data[key]
        order=[body.find(term) for term in (begin, "FileMode.CreateNew", prepare, move, verify)]
        if min(order)<0 or order!=sorted(set(order)):
            errors.append(key+": persist intent before create and prepared digest before move")
        audit=body.find("await BridgeAuditWriter.WriteAsync(")
        close=body.find("await journal.CompleteAsync(connection, tx, path, actualHash, token)")
        end=body.find("}, token).ConfigureAwait(false);",audit)
        if not 0<=audit<close<end:
            errors.append(key+": audit and intent closure must share the same transaction")
    journal=data["journal"]
    registration=journal.find("ActiveOperations.TryAdd(Id, Path.GetFullPath(database.DatabasePath))")
    insert=journal.find("INSERT INTO AppSettings(SettingKey,SettingValue,UpdatedAtUtc)")
    if not 0<=registration<insert:
        errors.append("Active export must be registered before durable intent insertion")
    recovery=data["recovery"]
    active=recovery.find("activeAtStart.Contains(id) || ExportPublicationJournal.IsActive(database, id)")
    inspect=recovery.find("var observation = await ObserveAsync(")
    if not 0<=active<inspect:
        errors.append("Locally active export must not enter file inspection")
    commit=data["commit"]
    order=[commit.find(term) for term in ("ValidateWorkbook(file,cancellation);",
        "file.Flush(flushToDisk:true);", "expectedHash=SHA256.HashData(file);",
        "File.Move(temporary,destination,overwrite:false);", "actualHash=SHA256.HashData(published);",
        "CryptographicOperations.FixedTimeEquals(expectedHash,actualHash)")]
    if min(order)<0 or order!=sorted(set(order)):
        errors.append("Publication integrity must validate and hash before move, verify exact bytes after move")
    try:
        ElementTree.fromstring(data["view"])
    except ElementTree.ParseError as err:
        errors.append(f"view: invalid RTL WPF XAML: {err}")
    for key in ("core","release"):
        lines=data[key].splitlines()
        indexes=[i for i,line in enumerate(lines) if line.strip()==COMMAND]
        if len(indexes)!=1 or indexes[0]+1>=len(lines) or (
            "if ($LASTEXITCODE -ne 0) { throw " not in lines[indexes[0]+1]
        ):
            errors.append(f"{key}: missing fatal group-Excel pre-build gate")
    if data["tests"].count("[Fact]") < 6 or data["ziptests"].count("[Fact]") < 2:
        errors.append("tests: insufficient malicious source/session and genuine OOXML coverage")
    return errors

if __name__ == "__main__":
    bad=check(TEXT)
    if bad:
        raise SystemExit("NATIVE GROUP EXCEL CONTRACT FAIL:\n"+"\n".join(bad))
    # A literal in a comment, a different property, or a different row cannot satisfy the UI contract.
    binding = 'Text="{Binding ReviewGuidance}"'
    row_control = '<ItemsControl ItemsSource="{Binding ExportRecovery.Rows}">'
    original = TEXT["settingstemplate"]
    if original.count(binding) != 1 or original.count(row_control) != 1:
        raise SystemExit("Recovery guidance regression fixture must locate exactly one binding and row control")
    without_binding = original.replace(binding, 'Text=""')
    for label, source in (
        ("comment only", original.replace('<TextBlock ' + binding,
            '<!-- Binding ReviewGuidance --><TextBlock Text=""')),
        ("wrong property", original.replace(binding, 'Text="" Tag="{Binding ReviewGuidance}"')),
        ("outside recovery row", without_binding.replace(row_control,
            '<TextBlock Text="{Binding ReviewGuidance}"/>' + row_control)),
    ):
        if source == original or "Binding ReviewGuidance" not in source:
            raise SystemExit(f"Invalid recovery guidance negative fixture: {label}")
        mutated = dict(TEXT, settingstemplate=source)
        if RECOVERY_GUIDANCE_ERROR not in check(mutated):
            raise SystemExit(f"Recovery guidance structural mutation unexpectedly passed: {label}")
    for key,term in (
        ("source","publicationHash = ReportWorkbookCommit.VerifyFlushAndMove(partial, file, ct);"),
        ("source","CryptographicOperations.FixedTimeEquals(publicationHash, actualHash)"),
        ("source","OutputDirectorySettings.IsSafeDirectory(folder, database.DatabasePath, out _)"),
        ("source","Group Excel rollback requires operator review"),
        ("source","(File.GetAttributes(partial) & (FileAttributes.Directory | FileAttributes.ReparsePoint)) == 0"),
        ("personnel","FileMode.CreateNew"),
        ("personnel","ownsPartial=true;"),
        ("personnel","ownsPartial=false;"),
        ("personnel","if(ownsPartial && File.Exists(partial) &&"),
        ("personnel","OutputDirectorySettings.IsSafeDirectory(directory,_db.DatabasePath,out _)"),
        ("personnel","(File.GetAttributes(partial) & (FileAttributes.Directory | FileAttributes.ReparsePoint)) == 0"),
        ("personnel","byte[] publicationHash=ReportWorkbookCommit.VerifyFlushAndMove(partial,destination,ct);"),
        ("personnel","ReportWorkbookCommit.TryDeleteMatchingFile(destination,publicationHash)"),
        ("monthly","FileMode.CreateNew"),
        ("monthly","ownsPartial=true;"),
        ("monthly","ownsPartial=false;"),
        ("monthly","if(ownsPartial && File.Exists(partial) &&"),
        ("monthly","OutputDirectorySettings.IsSafeDirectory(directory,_db.DatabasePath,out _)"),
        ("monthly","(File.GetAttributes(partial) & (FileAttributes.Directory | FileAttributes.ReparsePoint)) == 0"),
        ("monthly","byte[] publicationHash=ReportWorkbookCommit.VerifyFlushAndMove(partial,destination,ct);"),
        ("monthly","publications?.Add((destination,publicationHash));"),
        ("monthly","allowEmpty:false,publications:created"),
        ("monthly","ReportWorkbookCommit.TryDeleteMatchingFile(publication.Path,publication.Hash)"),
        ("personneltests","InterruptedPersonnelPartial_IsNotDeletedByAConflictingRetry"),
        ("monthlytests","InterruptedMonthlyPartial_IsNotDeletedByAConflictingRetry"),
        ("individual","publicationHash = ReportWorkbookCommit.VerifyFlushAndMove(temporary, destination, ct);"),
        ("individual","CryptographicOperations.FixedTimeEquals(publicationHash, actualHash)"),
        ("individual","await auditPublication((JsonObject)receipt.DeepClone(), publicationHash, ct)"),
        ("individual","ReportWorkbookCommit.TryDeleteMatchingFile(destination, publicationHash)"),
        ("individual","await RequireSameFolderAsync(folder, ct).ConfigureAwait(false);"),
        ("individual","await RequireSameFolderAsync(Path.GetDirectoryName(path)!, token).ConfigureAwait(false);"),
        ("individual","[\"sha256\"] = Convert.ToHexString(actualHash).ToLowerInvariant()"),
        ("individual","[\"fingerprint\"] = receipt[\"fingerprint\"]!.DeepClone()"),
        ("individual","if (ownsTemporary && temporary is not null && approvedFolder is not null)"),
        ("individual","(File.GetAttributes(path) & (FileAttributes.Directory | FileAttributes.ReparsePoint)) == 0"),
        ("individual","or System.Security.SecurityException or SqliteException"),
        ("personneltests","NativeIndividualChangedPublishedBytesArePreservedAndNeverAudited"),
        ("journal","internal const string Prefix = \"NativeExportIntent:\";"),
        ("journal","INSERT INTO AppSettings(SettingKey,SettingValue,UpdatedAtUtc)"),
        ("journal","UPDATE AppSettings SET SettingValue=$record,UpdatedAtUtc=$now"),
        ("journal","WHERE SettingKey=$key AND SettingValue=$previous;"),
        ("journal","DELETE FROM AppSettings WHERE SettingKey=$key AND SettingValue=$record;"),
        ("journal","next[\"state\"] = \"prepared\";"),
        ("journal","CryptographicOperations.FixedTimeEquals(_preparedHash, digest)"),
        ("journal","command.Transaction = tx;"),
        ("journal","if (await command.ExecuteNonQueryAsync(ct).ConfigureAwait(false) != 1)"),
        ("source","await journal.BeginAsync(file, expectedFingerprint, ct)"),
        ("source","await journal.PrepareAsync(partial, ct)"),
        ("source","journal.VerifyPreparedHash(file, publicationHash);"),
        ("source","string exportId = journal.Id;"),
        ("source","await journal.CompleteAsync(connection, tx, path, actualHash, token)"),
        ("individual","await journal.BeginAsync(destination, fingerprint, ct)"),
        ("individual","await journal.PrepareAsync(temporary, ct)"),
        ("individual","journal?.VerifyPreparedHash(destination, publicationHash);"),
        ("individual","string exportId = journal.Id;"),
        ("individual","await journal.CompleteAsync(connection, tx, path, actualHash, token)"),
        ("personneltests","Assert.Equal(\"prepared\", retained[\"state\"]!.GetValue<string>());"),
        ("personneltests","Assert.Equal(originalHash, retained[\"sha256\"]!.GetValue<string>());"),
        ("recovery","!await EvidenceStillMatchesAsync(row.RowId, row.Key, row.Record, row.Audit, ct)"),
        ("recovery","!string.Equals(configured, currentFolder, StringComparison.Ordinal)"),
        ("recovery","s.rowid=$rowId AND s.SettingKey=$key"),
        ("recovery","audit == (reader.GetInt64(1) != 0)"),
        ("recovery","string.Equals(record, current, StringComparison.Ordinal)"),
        ("personneltests","NativeRecoveryReadbackDiscardsChangedEvidenceBeforeReturning"),
        ("recovery","initial.Role != UserRole.GeneralAdministration"),
        ("recovery","live.SessionNonce != initial.SessionNonce"),
        ("recovery","await Authorize().ConfigureAwait(false);"),
        ("recovery","LIMIT $limit"),
        ("recovery","PageLimit + 1"),
        ("recovery","records.Take(PageLimit)"),
        ("recovery","length(s.SettingValue)<=4096"),
        ("recovery","ExportRecoveryObservation.AuditConflict"),
        ("recovery","ExportRecoveryObservation.AmbiguousFiles"),
        ("recovery","ExportRecoveryObservation.DifferentBytes"),
        ("recovery","OutputDirectorySettings.IsSafeDirectory(configured, database.DatabasePath, out string folder)"),
        ("recovery","string.Equals(Path.GetDirectoryName(path), folder, StringComparison.Ordinal)"),
        ("recovery","FileMode.Open, FileAccess.Read, FileShare.Read"),
        ("recovery","stream.Length > MaxFileBytes"),
        ("recovery","CryptographicOperations.FixedTimeEquals(Convert.FromHexString(hash!), actual)"),
        ("recovery","FileAttributes.Directory | FileAttributes.ReparsePoint"),
        ("recovery","Path.GetFullPath(path)"),
        ("personneltests","NativeRecoveryReadbackClassifiesPendingEvidenceWithoutMutatingFilesOrLedger"),
        ("personneltests","NativeRecoveryReadbackRejectsRevokedSessionAndNonGeneralAdministrator"),
        ("recoveryvm","public string ReviewGuidance=>Observation switch"),
        ("recoveryvmtests","Every_recovery_observation_has_distinct_nonmutating_guidance"),
        ("settingstemplate","Binding ReviewGuidance"),
        ("recoveryvm","Role:UserRole.GeneralAdministration"),
        ("recoveryvm","generation!=_generation || pending.IsCancellationRequested || Authorized!=actor"),
        ("recoveryvm","_bound==Authorized"),
        ("recoveryvm","Array.AsReadOnly(frozen)"),
        ("recoveryvm","result.Rows.Count>50"),
        ("recoveryvm","_pending?.Cancel()"),
        ("settingspage","ExportRecovery.IsBusy || Overview.IsSavingTheme"),
        ("settingspage","ExportRecovery.Clear();"),
        ("settingspage","ExportRecovery.PropertyChanged+=(_,_)=>NotifySessionChanged();"),
        ("settingsshell","Settings.ExportRecovery.Attach(recoveryReader"),
        ("settingsshell","Settings.ExportRecovery.Clear();"),
        ("settingstemplate","Binding ExportRecovery.IsAvailable"),
        ("settingstemplate","Binding ExportRecovery.RefreshCommand"),
        ("settingstemplate","Binding ExportRecovery.ClearCommand"),
        ("settingstemplate","Binding ExportRecovery.Rows"),
        ("adapter","INativeExportRecoveryReader"),
        ("adapter","ReadExportRecoveryAsync(NativeIdentity actor"),
        ("adapter","new ExportPublicationRecoveryReader(database)"),
        ("adapter",".ReadAsync(token=>ResolveBackupPrincipalAsync(actor,token),lifetime.Token,afterRowId)"),
        ("recoveryvmtests","Explicit_general_admin_read_is_frozen_and_never_adopts_files"),
        ("recoveryvmtests","Pending_read_blocks_reviews_and_logout_discards_late_result"),
        ("recoveryvmtests","Unsafe_response_and_inconsistent_page_are_rejected"),
        ("recoveryvmtests","Revocation_during_notification_prevents_dispatch"),
        ("recovery","AND ($after IS NULL OR s.rowid>$after)"),
        ("recovery","ORDER BY s.rowid LIMIT $limit"),
        ("recovery","(object?)afterRowId ?? DBNull.Value"),
        ("recovery","more ? records[PageLimit - 1].RowId : null"),
        ("recoveryvm","result.MoreAvailable!=(result.NextCursor is not null)"),
        ("recoveryvm","next<=previous"),
        ("recoveryvm","ReadPageAsync(cursor,_pageNumber+1,ct)"),
        ("recoveryvm","reader.ReadExportRecoveryAsync(actor,pending.Token,cursor)"),
        ("settingstemplate","Binding ExportRecovery.NextCommand"),
        ("adapter","snapshot.MoreAvailable,snapshot.NextCursor"),
        ("recoveryvmtests","Paging_uses_numeric_cursor_even_after_invalid_evidence_and_refresh_resets"),
        ("recoveryvmtests","Paging_rejects_nonadvancing_cursor_and_clears_on_session_change"),
        ("personneltests","NativeRecoveryPagesPastMalformedBoundaryWithoutExposingKeysOrSkippingRows"),
        ("journal","ConcurrentDictionary<string, string> ActiveOperations"),
        ("journal","ActiveOperations.TryAdd(Id, Path.GetFullPath(database.DatabasePath))"),
        ("journal","ActiveOperations.TryRemove(Id, out _)"),
        ("journal","CaptureActiveIds(AlTamamDbContext db)"),
        ("journal","string.Equals(path, Path.GetFullPath(db.DatabasePath), DatabasePathComparison)"),
        ("journal","_registered = true;"),
        ("journal","public void Dispose()"),
        ("recovery","var activeAtStart = ExportPublicationJournal.CaptureActiveIds(database);"),
        ("recovery","activeAtStart.Contains(id) || ExportPublicationJournal.IsActive(database, id)"),
        ("recovery","items.Add(new(id, \"\", \"\", ExportRecoveryObservation.ActiveInThisProcess));"),
        ("recovery","observation = new(id, \"\", \"\", ExportRecoveryObservation.ActiveInThisProcess);"),
        ("source","using var journal = new ExportPublicationJournal(database, \"nativeGroup\");"),
        ("individual","using var journal = new ExportPublicationJournal(database, \"nativeIndividual\");"),
        ("recoveryvm","NativeExportObservation.ActiveInThisProcess=>\"نشاط مؤكد داخل عملية البرنامج أثناء الفحص\""),
        ("recoveryvmtests","Active_observation_is_not_a_recovery_approval_and_is_session_bound"),
        ("personneltests","Assert.Equal(ExportRecoveryObservation.ActiveInThisProcess,active.Observation);"),
        ("personneltests","Assert.Equal(ExportRecoveryObservation.DifferentBytes,observed.Observation);"),
        ("personneltests","Assert.Equal(ExportRecoveryObservation.NoFileObserved,Assert.Single(after.Items).Observation);"),
        ("personneltests","NativeExportIntentTransactionFaultsPreservePriorFilesAndNeverCommitPartialAudit"),
        ("personneltests","CREATE TRIGGER TestRejectNativeIntent BEFORE INSERT ON AppSettings"),
        ("personneltests","CREATE TRIGGER TestRejectNativeIntent BEFORE UPDATE ON AppSettings"),
        ("personneltests","CREATE TRIGGER TestRejectNativeIntent BEFORE DELETE ON AppSettings"),
        ("personneltests","AND TargetEntityId=substr(OLD.SettingKey,length('NativeExportIntent:')+1)"),
        ("personneltests","test intent close after audit failure"),
        ("personneltests","Assert.Equal(before,await AuditHashes());"),
        ("personneltests","Assert.Equal(before,after.Take(before.Length).ToArray());"),
        ("personneltests","Assert.Equal(fault==\"begin\"?0L:1L,Convert.ToInt64(await count.ExecuteScalarAsync()));"),
        ("commit","public static byte[] VerifyFlushAndMove("),
        ("commit","return expectedHash;"),
        ("commit","if (!TryDeleteMatchingFile(destination, expectedHash))"),
        ("commit","public static bool TryDeleteMatchingFile("),
        ("commit","CryptographicOperations.FixedTimeEquals(expectedHash, currentHash)"),
        ("commit","(attributes & FileAttributes.ReparsePoint) != 0"),
        ("commit","(fileAttributes & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != 0"),
        ("commit","File.Delete(path);"),
        ("ziptests","Publication_rollback_only_removes_matching_bytes_and_never_a_directory"),
        ("commit","ValidateWorkbook(file,cancellation);"),
        ("commit","expectedHash=SHA256.HashData(file);"),
        ("commit","actualHash=SHA256.HashData(published);"),
        ("commit","CryptographicOperations.FixedTimeEquals(expectedHash,actualHash)"),
        ("commit","File.Move(temporary,destination,overwrite:false);"),
        ("commit","archive.GetEntry(\"_rels/.rels\") is null"),
        ("commit","archive.GetEntry(\"xl/_rels/workbook.xml.rels\") is null"),
        ("commit","new HashSet<string>(StringComparer.OrdinalIgnoreCase)"),
        ("commit","if(!names.Add(entry.FullName))"),
        ("commit","DtdProcessing=DtdProcessing.Prohibit"),
        ("commit","XmlResolver=null"),
        ("commit","ConformanceLevel=ConformanceLevel.Document"),
        ("commit","reader.MoveToContent()!=XmlNodeType.Element"),
        ("commit","reader.NamespaceURI!=expected.Namespace"),
        ("commit","while(reader.Read())"),
        ("commit","catch(XmlException ex)"),
        ("commit","file.Flush(flushToDisk:true);"),
        ("ziptests","Publication_verifies_real_workbook_and_preserves_existing_destination"),
        ("ziptests","Publication_rejects_malformed_duplicate_and_unsafe_XML_parts_before_move"),
        ("ziptests","Publication_cancellation_before_move_never_creates_final_file"),
        ("source","ReportWorkbookCommit.VerifyFlushAndMove(partial, file, ct)"),
        ("source","if (published && !completed)"),
        ("source","public async Task<BridgeResponse> ExportAuditedAsync("),
        ("source","private async Task<BridgeResponse> ExportAsync("),
        ("source","live.SessionNonce != initial.SessionNonce"),
        ("source","BridgeAuditWriter.WriteAsync"),
        ("source","database.ExecuteInWriteTransactionAsync"),
        ("source","await auditPublication(receipt, publicationHash, ct).ConfigureAwait(false);"),
        ("source","SHA256.HashDataAsync(stream, token)"),
        ("source","if (ownsPartial && File.Exists(partial) &&"),
        ("source","[\"mode\"] = \"nativeGroup\""),
        ("source","ApprovalFingerprint(data, folder)"),
        ("source","ApprovalFingerprint(first, folder)"),
        ("source","Fingerprint(current) != approvedSource"),
        ("source","Fingerprint(Obj(verifyResponse.Data)) != approvedSource"),
        ("source","await RequireSameFolderAsync(folder, ct).ConfigureAwait(false);"),
        ("source","await RequireSameFolderAsync(Path.GetDirectoryName(path)!, token).ConfigureAwait(false);"),
        ("source","Group export destination changed after approval."),
        ("output","if (HasReparseDirectoryAncestor(folder)) return false;"),
        ("output","directory = directory.Parent"),
        ("output","File.GetAttributes(directory.FullName)"),
        ("output","(attributes & FileAttributes.ReparsePoint) != 0"),
        ("output","if (!IsSafeDirectory(folder,_db.DatabasePath,out _))"),
        ("source","Fingerprint(current)"),
        ("workbook",'"inlineStr"'),
        ("workbook",'"rightToLeft","1"'),
        ("vm","SameRequest(_approvedRequest, _request?.Invoke())"),
        ("vm","_preview = null; // Never retry an uncertain commit"),
        ("group","Excel.Close();"),
        ("adapter",".ExportAuditedAsync(payload, fingerprint, async token =>"),
        ("view","Binding ConfirmCommand"),
        ("tests","Revoked_live_role_or_new_session_cannot_export_previous_preview"),
        ("ziptests",'Assert.Empty(doc.Descendants(ns + "f"))'),
        ("core",COMMAND), ("release",COMMAND)
    ):
        mutated=dict(TEXT)
        mutated[key]=mutated[key].replace(term,"REMOVED_SECURITY_GATE")
        if not check(mutated):
            raise SystemExit(f"Negative safety mutation unexpectedly passed: {key}/{term}")
    print("PASS: source-authorized group XLSX preview, no second SQL, 4 RTL sheets, formula-safe, SHA/atomic")
