#!/usr/bin/env python3
"""Phase 4 native WPF scheduler + attendance review safety contract.

Fail-closed source gate executed identically in Windows Core and Release,
in addition to real xUnit and live SQLCipher/WebView2/full-package CI tests.
This is not a replacement for native interactive acceptance on clean Windows.
"""
import re
from pathlib import Path
from xml.etree import ElementTree as ET

ROOT=Path(__file__).resolve().parents[1]
FILES={
 "project":"src/AlTamam.NativeDesktop/AlTamam.NativeDesktop.csproj",
 "canonical":"src/AlTamam.DesktopHost/Scheduling/EightPmSchedulerService.cs",
 "backup_canonical":"src/AlTamam.DesktopHost/Scheduling/AutomaticBackupSchedulerService.cs",
 "backup_adapter":"src/AlTamam.NativeDesktop/Scheduling/NativeDurableBackupScheduler.cs",
 "monthly_canonical":"src/AlTamam.DesktopHost/Scheduling/AutomaticMonthlyExcelSchedulerService.cs",
 "monthly_adapter":"src/AlTamam.NativeDesktop/Scheduling/NativeDurableMonthlyExcelScheduler.cs",
 "backup_tests":"tests/AlTamam.Tests/Bridge/Phase12BackupDiskRecoveryTests.cs",
 "backup_test_project":"tests/AlTamam.Tests/AlTamam.Tests.csproj",
 "attendance":"src/AlTamam.Application/Scheduling/AutoAttendanceService.cs",
 "host":"src/AlTamam.NativeDesktop/MainWindow.xaml.cs",
 "backend":"src/AlTamam.NativeDesktop/Auth/NativeSqlCipherAuthenticationBackend.cs",
 "scheduler":"src/AlTamam.NativeDesktop/Scheduling/NativeDurableAttendanceScheduler.cs",
 "gate":"src/AlTamam.NativePresentation/NativeAutomaticSchedulerGate.cs",
 "gate_tests":"tests/AlTamam.UnitTests/NativeAutomaticSchedulerPhase4Tests.cs",
 "operation_gate":"src/AlTamam.NativePresentation/NativeOperationDrainGate.cs",
 "operation_tests":"tests/AlTamam.UnitTests/NativeOperationDrainPhase12Tests.cs",
 "restore_review":"src/AlTamam.NativePresentation/NativeBackupInspectionReview.cs",
 "manual_backup_review":"src/AlTamam.NativePresentation/NativeManualBackupReview.cs",
 "backup_schedule_review":"src/AlTamam.NativePresentation/NativeBackupScheduleReview.cs",
 "manual_backup_ui_tests":"tests/AlTamam.UnitTests/NativeManualBackupPhase12Tests.cs",
 "backup_schedule_ui_tests":"tests/AlTamam.UnitTests/NativeBackupSchedulePhase12Tests.cs",
 "restore_view":"src/AlTamam.NativeDesktop/Views/NativeManualBackupView.xaml",
 "recovery_intent":"src/AlTamam.NativePresentation/NativeRecoveryExportIntent.cs",
 "recovery_tests":"tests/AlTamam.UnitTests/NativeRecoveryExportPhase12Tests.cs",
 "settings_vm":"src/AlTamam.NativePresentation/NativePageViewModels.cs",
 "catchup_admission":"src/AlTamam.NativePresentation/NativeAdministrativeCatchUpReview.cs",
 "policy_admission":"src/AlTamam.NativePresentation/NativeClosedDayPolicyReview.cs",
 "historical_admission":"src/AlTamam.NativePresentation/NativeHistoricalPeriodReview.cs",
 "catchup_admission_tests":"tests/AlTamam.UnitTests/NativeAdministrativeCatchUpPhase10Tests.cs",
 "catchup_status_tests":"tests/AlTamam.UnitTests/NativeAdministrativeCatchUpReviewPhase10Tests.cs",
 "historical_admission_tests":"tests/AlTamam.UnitTests/NativeHistoricalSettingsPhase10Tests.cs",
 "theme_vm":"src/AlTamam.NativePresentation/NativeSettingsOverview.cs",
 "overview_tests":"tests/AlTamam.UnitTests/NativeSettingsOverviewPhase12Tests.cs",
 "monthly_config":"src/AlTamam.Application/Scheduling/AutomaticMonthlyExcelService.cs",
 "monthly_review":"src/AlTamam.NativePresentation/NativeMonthlyExportScheduleReview.cs",
 "monthly_view":"src/AlTamam.NativeDesktop/Views/NativeMonthlyExportScheduleView.xaml",
 "monthly_picker":"src/AlTamam.NativeDesktop/Views/NativeMonthlyExportScheduleView.xaml.cs",
 "monthly_tests":"tests/AlTamam.UnitTests/NativeMonthlyExportSchedulePhase12Tests.cs",
 "monthly_sql_tests":"tests/AlTamam.Tests/Bridge/AutomaticMonthlyExcelTests.cs",
 "attendance_clock_review":"src/AlTamam.NativePresentation/NativeAttendanceClockReview.cs",
 "attendance_clock_service":"src/AlTamam.Application/Bridge/AutoAttendancePolicyService.cs",
 "attendance_clock_tests":"tests/AlTamam.UnitTests/NativeAttendanceClockPhase12Tests.cs",
 "attendance_clock_sql":"tests/AlTamam.Tests/Bridge/AutoAttendanceDefaultPolicyTests.cs",
 "default_status_review":"src/AlTamam.NativePresentation/NativeDefaultStatusReview.cs",
 "default_status_tests":"tests/AlTamam.UnitTests/NativeDefaultStatusPhase12Tests.cs",
 "theme_tests":"tests/AlTamam.UnitTests/NativeThemePhase12Tests.cs",
 "diagnostics_vm":"src/AlTamam.NativePresentation/NativeProgramDiagnosticsViewModel.cs",
 "diagnostics_tests":"tests/AlTamam.UnitTests/NativeProgramDiagnosticsPhase12Tests.cs",
 "settings_shell":"src/AlTamam.NativePresentation/NativeShellViewModel.cs",
 "navigation_tests":"tests/AlTamam.UnitTests/NativeWpfNavigationTests.cs",
 "layout_vm":"src/AlTamam.NativePresentation/NativeRosterLayoutViewModel.cs",
 "layout_mutation":"src/AlTamam.NativePresentation/NativeRosterColumnMutationReview.cs",
 "layout_mutation_tests":"tests/AlTamam.UnitTests/NativeRosterColumnMutationPhase12Tests.cs",
 "layout_tests":"tests/AlTamam.UnitTests/NativeRosterLayoutPhase12Tests.cs",
 "layout_admin":"src/AlTamam.NativePresentation/AdministrationPageViewModel.cs",
 "layout_view":"src/AlTamam.NativeDesktop/Views/NativePersonnelDirectoryView.xaml",
 "settings_templates":"src/AlTamam.NativeDesktop/Views/NativeSectionTemplates.xaml",
 "restore_code":"src/AlTamam.NativeDesktop/Views/NativeManualBackupView.xaml.cs",
 "restore_tests":"tests/AlTamam.UnitTests/NativeBackupInspectionPhase12Tests.cs",
 "restore_integration":"tests/AlTamam.Tests/Bridge/NativeRestoreActivationCoordinatorTests.cs",
 "reset_service":"src/AlTamam.Application/Bridge/FullDataResetService.cs",
 "reset_preview":"src/AlTamam.NativePresentation/NativeFullResetPreview.cs",
 "reset_dialog":"src/AlTamam.NativeDesktop/Views/NativeFullResetDialog.cs",
 "reset_ui_tests":"tests/AlTamam.UnitTests/NativeFullResetPhase12Tests.cs",
 "reset_tests":"tests/AlTamam.Tests/Bridge/Section03FullResetTests.cs",
 "contracts":"src/AlTamam.NativePresentation/NativeAttendanceRevisionContracts.cs",
 "review_vm":"src/AlTamam.NativePresentation/NativeAttendanceReviewViewModel.cs",
 "review_backend":"src/AlTamam.NativeDesktop/Dashboard/NativeSqlCipherAttendanceReviewBackend.cs",
 "review_tests":"tests/AlTamam.UnitTests/NativeAttendanceReviewPhase4Tests.cs",
 "closed_vm":"src/AlTamam.NativePresentation/NativeClosedDayCorrectionReview.cs",
 "range_admission":"src/AlTamam.NativePresentation/NativeHistoricalRangeReview.cs",
 "closed_tests":"tests/AlTamam.UnitTests/NativeClosedDayCorrectionPhase10Tests.cs",
 "closed_service":"src/AlTamam.Application/Bridge/ClosedDayCorrectionService.cs",
 "range_contract":"src/AlTamam.NativePresentation/NativeHistoricalRangeContracts.cs",
 "range_tests":"tests/AlTamam.UnitTests/NativeHistoricalRangePhase10Tests.cs",
 "closed_integration":"tests/AlTamam.Tests/Bridge/ClosedDayCorrectionIntegrationTests.cs",
 "reader":"src/AlTamam.NativeDesktop/Dashboard/NativeSqlCipherDashboardReader.cs",
 "register_vm":"src/AlTamam.NativePresentation/NativeAutoPreparedRegisterViewModel.cs",
 "register_xaml":"src/AlTamam.NativeDesktop/Views/NativeAutoPreparedRegisterView.xaml",
 "review_xaml":"src/AlTamam.NativeDesktop/Views/NativeAttendanceReviewView.xaml",
 "review_code":"src/AlTamam.NativeDesktop/Views/NativeAttendanceReviewView.xaml.cs",
 "register_code":"src/AlTamam.NativeDesktop/Views/NativeAutoPreparedRegisterView.xaml.cs",
 "manifest":"src/AlTamam.Application/Bridge/ActionManifest.cs",
 "commit":"src/AlTamam.Application/Bridge/AttendanceCommitService.cs",
 "release":".github/workflows/windows-release.yml",
}
TEXT={k:(ROOT / p).read_text(encoding="utf-8") for k,p in FILES.items()}

def problems(contents):
    errors=[]
    def need(key, token):
        if token not in contents[key]:
            errors.append(f"Missing {key} invariant: {token}")
    # The canonical service keeps the real production clock by default; only
    # the isolated Windows probe supplies a controlled TimeProvider.
    need("reader","NativeOperationDrainGate operations, TimeProvider? attendanceClock = null)")
    need("reader","new(services, database, attendanceClock);")
    need("review_backend","TimeProvider? attendanceClock = null)")
    need("commit","_time=time??TimeProvider.System;")
    need("commit","if(CutoffReached())")
    if contents["review_backend"].count("new AttendanceCommitService(database, attendanceClock)") != 2:
        errors.append("Both attendance preview and commit must use the same canonical clock-aware service")
    need("settings_shell","if (CurrentPage.Screen == screen) return;")
    for token in ("CaptureInspectionSelection()", "CaptureBackupFolderSelection()", "++_selectionGeneration;",
                  "generation==_selectionGeneration && _inspectionActor?.Invoke()==actor",
                  "generation==_selectionGeneration && _backupActor?.Invoke()==actor",
                  "ReferenceEquals(Overview.Snapshot,snapshot) && OpenInspection(path)",
                  "ReferenceEquals(Overview.Snapshot,snapshot) && OpenBackupReview(directory)"):
        need("settings_vm",token)
    for token in ("settings.CaptureInspectionSelection()", "settings.CaptureBackupFolderSelection()",
                  "IsLoaded && ReferenceEquals(DataContext,settings)", "apply(picker.FileName)", "apply(picker.FolderName)"):
        need("restore_code",token)
    need("monthly_review","generation!=_generation || _actor!=actor || !CanEdit")
    need("monthly_review","!ReferenceEquals(_prepared,prepared)")
    need("monthly_review","(!Enabled && Directory==Before.Directory)")
    need("monthly_review","long draftRevision=_draftRevision;")
    need("monthly_review","draftRevision!=_draftRevision")
    need("monthly_review","private void Invalidate(){++_draftRevision;")
    need("monthly_view","MonthlyExportSchedule.Prepared.EffectLabel")
    need("monthly_tests","Monthly_schedule_can_disable_with_unchanged_unavailable_saved_directory")
    need("monthly_picker","CaptureDirectorySelection()")
    need("monthly_picker","IsLoaded && ReferenceEquals(DataContext,settings)")
    need("settings_templates","Overview.Snapshot.DirectoryRecoveryNotice")
    need("settings_templates","Binding DataContext.LogoutCommand, RelativeSource={RelativeSource AncestorType={x:Type Window}}")
    need("settings_templates",'Text="التمام اليومي"')
    need("overview_tests","Settings_status_reflects_verified_snapshot_and_current_role")
    need("settings_vm","if(Overview.Snapshot is {} snapshot)")
    need("settings_vm","if(Overview.CanRead)")
    need("catchup_status_tests","Settings_status_and_connection_follow_live_authorized_session")
    need("catchup_status_tests","Settings_partial_services_preserve_role_status_without_overview")
    for token in ("var actor = _liveActor?.Invoke() ?? _policyActor?.Invoke() ?? _historicalActor?.Invoke();",
                  "if(actor is not null && !Authorized(actor))",
                  "if(HasCatchUpAccess && HasPolicyAccess)",
                  "if(HasPolicyAccess)", "if(HasCatchUpAccess)"):
        need("settings_vm",token)
    need("overview_tests","Settings_picker_result_is_single_use_and_bound_to_original_session_and_snapshot")
    need("overview_tests","Unavailable_output_directory_blocks_manual_backup_but_allows_explicit_recovery")
    for token in ("ReferenceEquals(Overview.Snapshot,_folderDraftSnapshot)",
                  "_backupActor?.Invoke()==_folderDraftActor",
                  "if(!FolderDraftIsCurrent)ClearFolderDraft();",
                  "NativeManualBackupReceipt.ValidDirectory(_folderDraft)",
                  "if(!CanReviewTypedBackupFolder || CaptureBackupFolderSelection() is not {} apply)return;",
                  "apply(BackupFolderDraft);"):
        need("settings_vm",token)
    need("restore_view","Binding BackupFolderDraft, Mode=TwoWay, UpdateSourceTrigger=PropertyChanged")
    need("restore_view","Binding OpenTypedBackupFolderCommand")
    need("overview_tests","Typed_shared_folder_uses_same_explicit_review_without_writing")
    need("overview_tests","Typed_shared_folder_draft_is_revoked_with_original_snapshot")
    need("monthly_tests","Monthly_folder_picker_rejects_stale_review_and_is_single_use")
    for key,method,gate,dispatch in (
        ("catchup_admission","PreviewAsync(CancellationToken","if (generation != _generation || linked.IsCancellationRequested || !ContextValid()) return;","await _backend.PreviewCatchUpAsync"),
        ("catchup_admission","ConfirmAsync(CancellationToken","if (!ContextValid()) { ForceClear(); return; }","await _backend.CommitCatchUpAsync"),
        ("policy_admission","ConfirmAsync(CancellationToken","if (!ContextValid()) { ForceClear(); return; }","await _backend.SetClosedDayPolicyAsync"),
        ("historical_admission","SearchAsync(CancellationToken","if (generation!=_generation || linked.IsCancellationRequested || !ContextValid() || _scopeLocked?.Invoke()==true) return;","await _reader.SearchHistoricalPeopleAsync"),
        ("historical_admission","ReadAsync(CancellationToken","if (generation!=_generation || linked.IsCancellationRequested || !ContextValid() || _scopeLocked?.Invoke()==true) return;","await _reader.ReadHistoricalPeriodAsync"),
    ):
        part=contents[key].split(method,1)
        if len(part)!=2:
            errors.append("Missing historical admission method: "+key)
            continue
        body=part[1].split("public async Task ",1)[0]
        tokens=("try\n        {\n            Notify();",gate,dispatch)
        positions=[body.find(token) for token in tokens]
        if min(positions)<0 or positions!=sorted(positions):
            errors.append("Historical operation must recheck admission before dispatch: "+key)
    for key,prop,method in (
        ("catchup_admission","Preview","CommitCatchUpAsync"),
        ("policy_admission","Approved","SetClosedDayPolicyAsync"),
    ):
        body=contents[key].split("public async Task ConfirmAsync(",1)[-1]
        tokens=("string priorError = Error, operationId = _operationId;",
                "_busy = true;", "try\n        {\n            Notify();",
                "if (generation != _generation) return;",
                "if (!ContextValid()) { ForceClear(); return; }",
                "linked.IsCancellationRequested || !ReferenceEquals("+prop+",approved)",
                "_operationId != operationId", "_uncertain = true; dispatched = true;",
                "await _backend."+method+"(_actor!,approved,operationId,linked.Token)")
        positions=[body.find(token) for token in tokens]
        if min(positions)<0 or positions!=sorted(positions):
            errors.append("Emergency review must recheck exact intent before dispatch: "+key)
        need(key,"if (!dispatched)")
        need(key,"Error = retry ? priorError")
    need("catchup_admission","(!retry && !approved.Matches(approved.Request,Today))")
    need("catchup_admission_tests","Emergency_observer_failure_preserves_only_dispatched_uncertainty")
    need("catchup_admission","if (!retry) { _uncertain = false; RevokePreview(); }")
    need("policy_admission","if (!retry) { _uncertain=false; RevokeIntent(); }")
    for token in ("CatchUp_never_dispatches_after_observer_invalidation","Policy_never_dispatches_after_observer_invalidation",
                  "Cancelled_retry_retains_prior_uncertain_operation_for_both_reviews"):
        need("catchup_admission_tests",token)
    need("historical_admission_tests","Historical_read_never_dispatches_after_observer_invalidation")
    need("historical_admission_tests","Historical_correction_never_dispatches_after_observer_invalidation")
    need("historical_admission_tests","Historical_child_close_revokes_old_evidence_before_observers_and_readback")
    need("historical_admission","internal void InvalidateEvidenceBeforeChildClose()=>ClearEvidence();")
    need("settings_vm","()=>_closingHistoricalForReload || HistoricalRange.IsOpen || HistoricalSingle.IsOpen")
    for review in ("HistoricalRange","HistoricalSingle"):
        need("settings_vm","await CloseHistoricalReviewAsync("+review+".CanClose,reload,"+review+".Close,ct);")
    historical_close=contents["settings_vm"].split("private async Task CloseHistoricalReviewAsync(",1)
    if len(historical_close)!=2:
        errors.append("Missing historical child close/readback admission")
    else:
        body=historical_close[1].split("private void OpenPolicy(",1)[0]
        tokens=("_closingHistoricalForReload=true;", "Historical.InvalidateEvidenceBeforeChildClose();",
                "try { closed=close(); }", "finally { _closingHistoricalForReload=false; }",
                "if(closed && generation==_selectionGeneration)", "await Historical.ReadAsync(ct);")
        positions=[body.find(token) for token in tokens]
        if min(positions)<0 or positions!=sorted(positions):
            errors.append("Historical evidence must be revoked under scope lock before child close")
    for key,method,notification,gate,dispatch in (
        ("range_admission","LoadChoicesAsync(CancellationToken","Notify();","if (generation != _generation || linked.IsCancellationRequested || !ContextValid()) return;","await _catalogue.ReadCorrectionChoicesAsync"),
        ("range_admission","PreviewAsync(CancellationToken","Notify();","if (generation != _generation || linked.IsCancellationRequested || !ContextValid()) return;","await _backend.PreviewRangeAsync"),
        ("range_admission","ConfirmAsync(CancellationToken","Notify();","if (linked.IsCancellationRequested || !ContextValid())","await _backend.CommitRangeAsync"),
        ("closed_vm","LoadChoicesAsync(CancellationToken","RevokePreview();","if (generation != _generation || linked.IsCancellationRequested || !ContextValid()) return;","await _backend.ReadCorrectionChoicesAsync"),
        ("closed_vm","PreviewAsync(string statusId","Notify();","if (generation != _generation || ct.IsCancellationRequested || !ContextValid()) return;","await _backend.PreviewAsync"),
        ("closed_vm","ConfirmAsync(CancellationToken","Notify();","if (ct.IsCancellationRequested || !ContextValid())","await _backend.CommitAsync"),
    ):
        part=contents[key].split(method,1)
        if len(part)!=2:
            errors.append("Missing correction admission method: "+key)
            continue
        body=part[1].split("public async Task ",1)[0]
        tokens=("try\n        {\n            "+notification,gate,dispatch)
        positions=[body.find(token) for token in tokens]
        if min(positions)<0 or positions!=sorted(positions):
            errors.append("Correction must recheck admission before dispatch: "+key)
    need("range_admission","if (!retry)\n                {\n                    _uncertain = false;\n                    RevokePreview();")
    need("closed_vm","if (!retry)\n                {\n                    _uncertain = false;\n                    Preview = null;")
    for key,method,admission,dispatch in (
        ("manual_backup_review","public async Task ConfirmAsync(","if (ct.IsCancellationRequested || !ContextValid())","await _backend.SaveBackupDirectoryAsync("),
        ("backup_schedule_review","public async Task ConfirmAsync(","if (ct.IsCancellationRequested || !ContextValid() || !ReferenceEquals(Prepared,intent))","await _backend.SaveBackupScheduleAsync("),
        ("restore_review","private async Task RunAsync(","if (pending.IsCancellationRequested || !IsOpen)","await inspect(pending.Token)"),
    ):
        part=contents[key].split(method,1)
        if len(part)!=2:
            errors.append("Missing backup admission method: "+key)
            continue
        body=part[1].split("public bool Close()",1)[0]
        tokens=("long generation=++_generation;","try\n        {\n            Notify();",
                "if (generation!=_generation)return;",admission,dispatch)
        if key!="restore_review":
            tokens=tokens[:-1]+("_uncertain=true; dispatched=true;",tokens[-1])
        positions=[body.find(token) for token in tokens]
        if min(positions)<0 or positions!=sorted(positions):
            errors.append("Backup must recheck admission before dispatch: "+key)
    need("backup_schedule_review","if(!retry)\n                {\n                    NeedsReload=true; Prepared=null; _uncertain=false;")
    need("manual_backup_review","_uncertain=false; NeedsReload=true;")
    need("restore_review","Evidence=null; Comparison=null;\n                return;")
    need("manual_backup_ui_tests","Backup_never_dispatches_after_observer_invalidates_review")
    need("backup_schedule_ui_tests","Schedule_never_dispatches_after_observer_invalidates_review")
    need("backup_schedule_ui_tests","Schedule_cancelled_retry_preserves_prior_uncertain_intent")
    need("restore_tests","Inspection_never_dispatches_after_observer_invalidates_review")
    for token in ('RequireObject(data["autoMonthlyExcel"])', 'MonthlyExport=new NativeAutomaticMonthlyExcelState(',
                  'RequiredText(monthly,"lastSuccessDate")', 'RequiredText(monthly,"lastFailure")'):
        need("reader",token)
    need("theme_vm","MonthlyExport is not {} monthly || monthly.IsValid")
    for token in ("Overview.Snapshot.MonthlyExport.EnabledLabel","Overview.Snapshot.MonthlyExport.LastSuccessLabel",
                  "Overview.Snapshot.MonthlyExport.LastFailure","هذه الإعدادات المحفوظة لا تثبت نجاح تصدير جديد أو توفر المجلد حاليا"):
        need("settings_templates",token)
    need("overview_tests","Monthly_export_overview_rejects_invalid_evidence_and_never_shows_replaced_session_state")
    for token in ('new AutoAttendancePolicyService(database).GetAsync(ct).ConfigureAwait(false),"GetAutoAttendancePolicy(settings)"',
                  'if(RoleAuthorizationPolicy.CanAccessUsersManagement(principal.Role))',
                  'RequiredText(policy,"dailyLockTimeLocal")','AttendanceSettings=attendanceSettings'):
        need("reader",token)
    need("theme_vm","AttendanceSettings is not {} policy || (RoleAuthorizationPolicy.CanAccessUsersManagement(actor.Role) && policy.IsValid)")
    need("theme_vm",'DefaultStatusId is not ("STS-LEAVE" or "STS-PERMISSION")')
    for token in ("Overview.Snapshot.HasAttendanceSettings","Overview.Snapshot.AttendanceSettings.DueTime",
                  "Overview.Snapshot.AttendanceSettings.LockTime","Overview.Snapshot.AttendanceSettings.DefaultLabel"):
        need("settings_templates",token)
    need("overview_tests","Attendance_policy_read_is_session_bound_and_rejects_malformed_evidence")
    for token in ("NativeAttendanceClockKind.Due","NativeAttendanceClockKind.Lock","_pending=pending;_busy=true;","_attempted=_uncertain=true;dispatched=true;",
                  "ReferenceEquals(_current?.Invoke(),_snapshot)","intent.Matches(result)"):
        need("attendance_clock_review",token)
    for token in ('payload?.ContainsKey("expectedValue")==true','if(expected is not null &&','BridgeErrorCodes.ConflictStale'):
        need("attendance_clock_service",token)
    for token in ("SaveAttendanceClockAsync(", 'service.SetScheduleAsync(new JsonObject',
                  '[intent.PayloadKey]=intent.Time,["expectedValue"]=intent.Previous', 'if(!intent.Matches(current))'):
        need("reader",token)
    need("settings_vm","AttendanceClock.ForceClear();")
    need("settings_vm","|| AttendanceClock.IsOpen || MonthlyExportSchedule.IsOpen;")
    need("settings_vm","|| AttendanceClock.IsOpen || MonthlyExportSchedule.IsOpen;")
    need("settings_templates","AttendanceClock.ConfirmCommand")
    need("attendance_clock_tests","Clock_requires_exact_review_and_never_repeats_write")
    need("attendance_clock_sql","Reviewed_clock_rejects_stale_value_and_preserves_other_clock_and_legacy_writes")
    for token in ("ReferenceEquals(choice,value)","Choice.Id!=Before.DefaultStatusId","_pending=pending;_busy=true;","_attempted=_uncertain=true;dispatched=true;","intent.Matches(result)"):
        need("default_status_review",token)
    need("attendance_clock_service","if(reviewed && (previous!=expectedStatus || name!=expectedName))")
    for token in ('"GetActiveAttendanceStatuses(settings)"','Where(choice=>choice.Id is not ("STS-LEAVE" or "STS-PERMISSION"))',
                  '["expectedDefaultStatusId"]=intent.Before.DefaultStatusId','["expectedStatusName"]=intent.Choice.Name'):
        need("reader",token)
    need("settings_vm","DefaultStatus.ForceClear();")
    need("settings_vm","|| DefaultStatus.IsOpen || AttendanceClock.IsOpen")
    need("settings_vm","public bool CanOpenCatchUp => HasCatchUpAccess && !IsReviewOpen && !Overview.IsLoading;")
    need("settings_vm","public bool CanOpenPolicy => HasPolicyAccess && !IsReviewOpen && !Overview.IsLoading;")
    need("settings_vm","public bool CanOpenHistorical => HasHistoricalAccess && !IsReviewOpen && !Overview.IsLoading;")
    need("theme_vm","if(IsLoading || IsSavingTheme || _canRefresh?.Invoke()==false) return;")
    need("overview_tests","Overview_rejects_overlapping_refresh_and_preserves_snapshot_during_diagnostics")
    need("overview_tests","Overview_publishes_loading_before_observers_can_reenter_or_open_review")
    need("overview_tests","Closing_saved_settings_review_revokes_old_snapshot_before_observers_and_refreshes")
    need("settings_vm","public bool IsReviewOpen => _closingReviewForReload ||")
    for review in ("Backup","Schedule","MonthlyExportSchedule","AttendanceClock","DefaultStatus"):
        need("settings_vm","await CloseSettingsReviewAsync("+review+".CanClose,reload,"+review+".Close,ct);")
    close=contents["settings_vm"].split("private async Task CloseSettingsReviewAsync(",1)
    if len(close)!=2:
        errors.append("Missing settings close/readback admission")
    else:
        body=close[1].split("private void NotifyBackupCommands()",1)[0]
        tokens=("_closingReviewForReload=true;", "Overview.InvalidateSnapshotBeforeReviewClose();",
                "try { closed=close(); }", "finally { _closingReviewForReload=false; }",
                "if(closed && generation==_selectionGeneration)", "await Overview.RefreshAsync(ct);")
        positions=[body.find(token) for token in tokens]
        if min(positions)<0 or positions!=sorted(positions):
            errors.append("Settings must invalidate old evidence under close gate before readback")
    need("theme_vm","internal void InvalidateSnapshotBeforeReviewClose()\n    {\n        _snapshot=null; _bound=null;\n    }")
    need("overview_tests","Overview_rechecks_session_and_generation_after_loading_notification")
    refresh=contents["theme_vm"].split("public async Task RefreshAsync(",1)
    if len(refresh)!=2:
        errors.append("Native settings refresh method missing")
    else:
        refresh_body=refresh[1].split("public void Clear()",1)[0]
        ordered_tokens=("long generation=++_generation;", "_pending=pending; _loading=true;",
                        "Notify();", "if(generation!=_generation || pending.IsCancellationRequested || Authorized!=actor) return;",
                        "await reader.ReadSettingsOverviewAsync(actor,pending.Token)")
        positions=[refresh_body.find(token) for token in ordered_tokens]
        if min(positions)<0 or positions!=sorted(positions):
            errors.append("Settings refresh must publish loading and recheck session before backend read")
    need("settings_shell","ReferenceEquals(refresh,_settingsEntryRefresh) && Settings.CanOpenHistorical")
    need("settings_shell","Settings.Overview.Attach(overviewReader, () => _active, () => !Settings.IsReviewOpen && ReferenceEquals(CurrentPage,Settings))")
    need("settings_templates","DefaultStatus.ConfirmCommand")
    need("default_status_tests","Only_canonical_eligible_choice_can_be_reviewed_and_saved_once")
    need("attendance_clock_sql","Reviewed_default_rejects_stale_selection_or_renamed_target_and_replays_once")
    for token in ('payload.ContainsKey("expectedConfiguration")','previouslyEnabled!=expectedEnabled.Value',
                  'previousDirectory!=expectedDirectory','BridgeErrorCodes.ConflictStale'):
        need("monthly_config",token)
    for token in ("SaveMonthlyExportScheduleAsync(","service.ConfigureAsync(new JsonObject",
                  '["expectedConfiguration"]=new JsonObject','!intent.Matches(receipt) || !intent.Matches(current)'):
        need("reader",token)
    for token in ("ReferenceEquals(_current?.Invoke(),_snapshot)","_pending=pending;_busy=true;","_attempted=_uncertain=true;dispatched=true;",
                  "intent.Matches(result)","RoleAuthorizationPolicy.CanAccessUsersManagement(actor.Role)"):
        need("monthly_review",token)
    need("settings_vm","MonthlyExportSchedule.ForceClear();")
    need("settings_vm","|| MonthlyExportSchedule.IsOpen;")
    # The centralized review gate must block navigation while monthly export is open.
    need("settings_shell","(screen == NativeScreen.Settings || !Settings.IsReviewOpen) &&")
    review_gate=re.search(r"public\s+bool\s+IsReviewOpen\s*=>\s*([^;]+);",contents["settings_vm"])
    required_review_terms = {
        "_closingReviewForReload", "Overview.IsSavingTheme", "Diagnostics.IsBusy",
        "Inspection.IsOpen", "Schedule.IsOpen", "Backup.IsOpen", "CatchUp.IsOpen",
        "Policy.IsOpen", "Historical.IsOpen", "HistoricalRange.IsOpen",
        "HistoricalSingle.IsOpen", "DefaultStatus.IsOpen", "AttendanceClock.IsOpen",
        "MonthlyExportSchedule.IsOpen", "ExportRecovery.IsBusy",
    }
    actual_review_terms = {part.strip() for part in review_gate.group(1).split("||")} if review_gate else set()
    missing_review_terms = required_review_terms - actual_review_terms
    if missing_review_terms:
        errors.append("Settings.IsReviewOpen missing review gates: " + ", ".join(sorted(missing_review_terms)))
    need("settings_templates","<views:NativeMonthlyExportScheduleView/>")
    if "هذه البيانات لا تثبت تشغيل مجدول التصدير في الواجهة الأصلية" in contents["settings_templates"]:
        errors.append("Native settings overview retains obsolete pre-scheduler warning")
    need("monthly_view","MonthlyExportSchedule.ConfirmCommand")
    need("monthly_tests","Unverified_receipt_blocks_repeat_and_success_message")
    for key,test_key,method,test_name in (
        ("monthly_review","monthly_tests","SaveMonthlyExportScheduleAsync","MonthlyExportSchedule"),
        ("attendance_clock_review","attendance_clock_tests","SaveAttendanceClockAsync","AttendanceClock"),
        ("default_status_review","default_status_tests","SaveDefaultStatusAsync","DefaultStatus"),
    ):
        need(test_key,test_name+"_never_dispatches_after_observer_invalidates_review")
        confirm=contents[key].split("public async Task ConfirmAsync(",1)
        if len(confirm)!=2:
            errors.append("Missing reviewed settings confirmation: "+key)
            continue
        body=confirm[1].split("public bool Close()",1)[0]
        need(test_key,test_name+"_observer_failure_before_dispatch_requires_reload_without_uncertainty")
        need(test_key,test_name+"_snapshot_change_after_dispatch_retains_visible_uncertainty")
        need(key,"!_attempted && !_reload")
        need(key,"if(!dispatched)")
        tokens=("long generation=++_generation;", "_pending=pending;_busy=true;",
                "try\n        {\n            Notify();", "if (generation!=_generation)return;",
                "if (pending.IsCancellationRequested || !ContextValid || !ReferenceEquals(_prepared,intent))",
                "_prepared=null;_uncertain=false;_reload=true;",
                "_attempted=_uncertain=true;dispatched=true;",
                "await backend."+method+"(actor,intent,pending.Token)")
        positions=[body.find(token) for token in tokens]
        if min(positions)<0 or positions!=sorted(positions):
            errors.append("Reviewed settings must recheck admission before dispatch: "+key)
    need("monthly_sql_tests","Reviewed_configuration_rejects_stale_settings_and_preserves_legacy_writes")
    need("settings_shell","(screen == NativeScreen.Administration ||\n            !ReferenceEquals(CurrentPage,Administration) || Administration.CanLeaveForHistoricalReview) &&")
    need("navigation_tests","Administration_review_blocks_all_other_navigation_and_same_page_does_not_reload")
    need("navigation_tests","Repeated_click_on_current_settings_does_not_start_second_read")
    for token in ("OpenPersonnelReportsCommand","OpenMonthlyReportsCommand",
                  "reader is INativePersonnelDirectoryReader &&",
                  "reader is INativePersonnelReportReader && reader is INativePersonnelGroupReportReader",
                  "reader is INativeMonthlyAttendanceReader && reader is INativeMonthlyExcelExportBackend",
                  "_personnelAvailable && _canNavigate(NativeScreen.Administration)",
                  "_monthlyAvailable && _canNavigate(NativeScreen.MonthlyAttendance)"):
        need("settings_vm",token)
    for token in ("!IsBusy && ReferenceEquals(CurrentPage,Reports) && CanNavigate(destination)",
                  "if(CanOpenReportDestination(destination))","_navigateCommand.Execute(destination);",
                  "Reports.AttachReader(reader);"):
        need("settings_shell",token)
    for token in ("Binding OpenPersonnelReportsCommand","Binding OpenMonthlyReportsCommand"):
        need("settings_templates",token)
    for token in ("Report_entries_reuse_existing_routes_and_never_elevate_roles",
                  "Reports_without_backend_never_advertise_working_actions"):
        need("navigation_tests",token)

    for token in ("NativeRosterColumn.ValidCatalogue(rows)","Snapshot.All(Uri.IsHexDigit)",
                  "RoleAuthorizationPolicy.CanAccessUsersManagement(actor.Role)",
                  "version!=_generation || linked.IsCancellationRequested",
                  "if(!CanRead){Clear();return;}", "_pending?.Cancel()"):
        need("layout_vm",token)
    for token in ("ReadRosterLayoutAsync(", "new RosterColumnStructureService(database)",
                  '.ListAsync(new JsonObject{["includeInactive"]=true},ct)',
                  'RequiredNumber(data,"total")!=rows.Length || !NativeRosterColumn.ValidCatalogue(rows)'):
        need("reader",token)
    for token in ("CanLeaveForHistoricalReview => !Removal.IsOpen && !_loading && !ColumnLayout.IsOpen",
                  "ColumnLayout.Clear();","ColumnLayout.Attach(layoutReader,()=>_liveActor?.Invoke());",
                  "if(ColumnLayout.IsOpen || Removal.IsOpen)return;"):
        need("layout_admin",token)
    for token in ("Binding OpenColumnLayoutCommand","Binding ColumnLayout","Binding StoredValueCount"):
        need("layout_view",token)
    for token in ("Metadata_denies_duplicate_identity_bad_snapshot_and_unprotected_system_positions",
                  "Catalogue_is_read_only_and_denies_supervisor_or_missing_session",
                  "Late_catalogue_is_discarded_after_close_or_session_change"):
        need("layout_tests",token)
    for token in ("!change.CanApply(before)", 'payload["expectedSnapshot"]=previous.Snapshot',
                  'payload["confirmed"]=true', "service.CreateAsync(payload,principal,lifetime.Token)",
                  "service.UpdateAsync(payload,principal,lifetime.Token)",
                  "service.DeactivateAsync(payload,principal,lifetime.Token)",
                  "ReadRosterLayoutCoreAsync(actor,lifetime.Token)", "!change.MatchesReceipt(result)",
                  "result.Snapshot!=snapshot"):
        need("reader",token)
    # Check the scoped call chain as well as the private catalogue helper:
    # moving the read into a helper must not bypass the caller's session or lease.
    reader_source=contents["reader"]
    read_start=reader_source.find("public async Task<IReadOnlyList<NativeRosterColumn>> ReadRosterLayoutAsync(")
    core_start=reader_source.find("private async Task<IReadOnlyList<NativeRosterColumn>> ReadRosterLayoutCoreAsync(")
    write_start=reader_source.find("public async Task<NativeRosterColumn> CommitRosterColumnAsync(")
    write_end=reader_source.find("public async Task<IReadOnlyList<NativeStatusRow>> ReadActiveStatusesAsync(",write_start)
    if not (0<=read_start<core_start<write_start<write_end):
        errors.append("Missing or reordered native roster catalogue/read/write entry points")
    else:
        read=reader_source[read_start:core_start]
        core=reader_source[core_start:write_start]
        write=reader_source[write_start:write_end]
        for entry in (read,write):
            if entry.count("using var nativeOperation = operations.Enter();")!=1 or "CancellationTokenSource.CreateLinkedTokenSource(ct,principal.SessionRevocation)" not in entry or "ResolveSitesPrincipalAsync(actor,ct)" not in entry:
                errors.append("Roster layout entry must own one admission lease and an exact session-linked lifetime")
        if "operations.Enter()" in core or '.ListAsync(new JsonObject{["includeInactive"]=true},ct)' not in core or "VerifyPersonnelManagerAsync(actor,ct)" not in core:
            errors.append("Roster layout helper must preserve the caller lifetime and revalidate the session without nested admission")
        ordered=("var before=await ReadRosterLayoutCoreAsync(actor,lifetime.Token)", "!change.CanApply(before)", "BridgeResponse response=change.Operation switch", "var after=await ReadRosterLayoutCoreAsync(actor,lifetime.Token)", "!change.MatchesReceipt(result)")
        offsets=[write.find(token) for token in ordered]
        if min(offsets)<0 or offsets!=sorted(offsets):
            errors.append("Roster write must validate fresh evidence before mutation and verify read-back afterwards")
    for token in ("_issued is null", "ReferenceEquals(reviewed,_draft)", "Guid.NewGuid().ToString(\"N\")",
                  "result.StoredValueCount!=old.StoredValueCount", "IsSystemProtected:false",
                  "FieldType==old.FieldType || old.StoredValueCount==0"):
        need("layout_mutation",token)
    for token in ("_mutation.Take(_liveActor?.Invoke(),_rows)", "_mutation.Accept(operation,receipt)",
                  "_uncertainActor=operation.Actor", "if(_busy && _mutation.HasUnverifiedCommit)return;",
                  "InvalidateReview()", "_uncertainActor!=_actor"):
        need("layout_vm",token)
    need("layout_mutation_tests","Column_confirmation_rechecks_admission_before_taking_operation")
    need("layout_mutation_tests","Column_confirmation_pre_cancelled_token_does_not_consume_review")
    for method,tokens in (
        ("ConfirmAsync",("ct.IsCancellationRequested","try\n        {\n            Notify();",
                         "if(version!=_generation)return;","if(!CanRead){Clear();return;}",
                         "linked.IsCancellationRequested || !ReferenceEquals(reviewed,_mutation)",
                         "!ReferenceEquals(rows,_rows)","_mutation.Take(_liveActor?.Invoke(),_rows)",
                         "dispatched=operation;","await backend.CommitRosterColumnAsync(operation,linked.Token)")),
        ("RefreshAsync",("ct.IsCancellationRequested","try\n        {\n            Notify();",
                         "if(version!=_generation || linked.IsCancellationRequested)return;",
                         "if(!CanRead){Clear();return;}","await reader.ReadRosterLayoutAsync(actor,linked.Token)")),
    ):
        body=contents["layout_vm"].split("public async Task "+method+"(",1)[-1].split("\n    public ",1)[0]
        positions=[body.find(token) for token in tokens]
        if min(positions)<0 or positions!=sorted(positions):
            errors.append("Roster column operation must recheck admission: "+method)
    need("layout_vm","if(dispatched is { } operation)")
    for token in ("Binding CreateCommand","Binding EditCommand","Binding DeactivateCommand",
                  "Binding ReviewCommand","Binding ConfirmCommand","Binding CanEditType"):
        need("layout_view",token)
    for token in ("Exact_current_metadata_and_protected_columns_are_required",
                  "Create_and_retire_have_distinct_rules_and_cannot_change_saved_values",
                  "Commit_requires_review_and_does_not_automatically_retry_uncertain_result",
                  "ViewModel_requires_fresh_review_and_clears_saved_metadata_on_close",
                  "Lost_commit_reply_blocks_repeat_mutation_for_same_session"):
        need("layout_mutation_tests",token)
    for key in ("register_xaml","review_xaml","project","layout_view"):
        try: ET.fromstring(contents[key])
        except ET.ParseError as ex: errors.append(f"Invalid XML/XAML in {key}: {ex}")
    need("project",'Compile Include="../AlTamam.DesktopHost/Scheduling/EightPmSchedulerService.cs"')
    for token in ("RunPendingAsync(ct)", "GetDueTimeAsync(ct)",
                  "await _attendance.RunPendingAsync(ct)", "public async ValueTask DisposeAsync()"):
        need("canonical",token)
    need("project",'Compile Include="../AlTamam.DesktopHost/Scheduling/AutomaticBackupSchedulerService.cs"')
    need("backup_test_project",'Compile Include="../../src/AlTamam.DesktopHost/Scheduling/AutomaticBackupSchedulerService.cs"')
    for token in ("_service.RunIfDueAsync(ct)", "_service.RecordFailureAsync", "await _loop.ConfigureAwait(false)"):
        need("backup_canonical", token)
    for token in ("new AutomaticBackupSchedulerService(", "new AutomaticBackupService(database)",
                  "_original.Start()", "_original.DisposeAsync()"):
        need("backup_adapter", token)
    for token in ("new NativeDurableBackupScheduler(database)", "_autoBackup.StartOnce()",
                  "Task backupDrain = _autoBackup.DisposeAsync().AsTask();",
                  "await backupDrain.ConfigureAwait(false);"):
        need("backend", token)
    shutdown = contents["backend"].split("private async Task DrainNativeWorkAsync()", 1)
    if len(shutdown) != 2:
        errors.append("Missing shared native drain")
    else:
        stop = shutdown[1]
        tokens = ("Task backupDrain = _autoBackup.DisposeAsync().AsTask();",
                  "await _autoAttendance.DisposeAsync()", "await backupDrain.ConfigureAwait(false);",
                  "await nativeDrain.ConfigureAwait(false);")
        indices = [stop.find(token) for token in tokens]
        if min(indices) < 0 or indices != sorted(indices):
            errors.append("Both scheduler drains must complete before shared drain returns")
    need("backend","private async Task ShutdownCoreAsync()\n    {\n        await DrainNativeWorkAsync().ConfigureAwait(false);\n        _database.Dispose();")
    need("host", "_backend.StartAutomaticBackupScheduler();")
    need("project",'Compile Include="../AlTamam.DesktopHost/Scheduling/AutomaticMonthlyExcelSchedulerService.cs"')
    need("backup_test_project",'Compile Include="../../src/AlTamam.DesktopHost/Scheduling/AutomaticMonthlyExcelSchedulerService.cs"')
    for token in ("_service.RunIfDueAsync(ct)", "_service.RecordFailureAsync", "await _loop.ConfigureAwait(false)"):
        need("monthly_canonical",token)
    for token in ("new AutomaticMonthlyExcelSchedulerService(new AutomaticMonthlyExcelService(database))",
                  "_original.Start()", "_original.DisposeAsync()"):
        need("monthly_adapter",token)
    for token in ("new NativeDurableMonthlyExcelScheduler(database)", "_autoMonthlyExcel.StartOnce()",
                  "Task monthlyDrain = _autoMonthlyExcel.DisposeAsync().AsTask();",
                  "await monthlyDrain.ConfigureAwait(false);"):
        need("backend",token)
    need("host","_backend.StartAutomaticMonthlyExcelScheduler();")
    if contents["host"].count("_backend.StartAutomaticMonthlyExcelScheduler();") != 1:
        errors.append("Monthly export scheduler must have one native startup call")
    if len(shutdown)==2:
        stop=shutdown[1]
        tokens=("Task nativeDrain = _operations.StopAndDrainAsync();",
                "Task backupDrain = _autoBackup.DisposeAsync().AsTask();",
                "Task monthlyDrain = _autoMonthlyExcel.DisposeAsync().AsTask();",
                "await _autoAttendance.DisposeAsync()", "await backupDrain.ConfigureAwait(false);",
                "await monthlyDrain.ConfigureAwait(false);","await nativeDrain.ConfigureAwait(false);")
        indices=[stop.find(token) for token in tokens]
        if min(indices)<0 or indices!=sorted(indices):
            errors.append("All three canonical schedulers and native work must drain")
    for token in ("ConditionalWeakTable<AlTamamDbContext,SemaphoreSlim>",
                  "DatabaseGates.GetValue(db,static _=>new SemaphoreSlim(1,1))",
                  "return await ConfigureCoreAsync(payload,actor,ct).ConfigureAwait(false);"):
        need("monthly_config",token)
    need("monthly_sql_tests","OriginalHostMonthlyScheduler_StartsDueExportAndDrainsBeforeDatabaseDisposal")
    for token in ("EnabledSchedules_PersistAcrossDatabaseReopen_AndExecuteIndependentlyWithoutDuplicates", "await ReopenAsync();",
                  "Assert.False(await backup.RunIfDueAsync());", "Assert.False(await monthly.RunIfDueAsync());",
                  "Assert.Equal(manualBytes,await File.ReadAllBytesAsync(manual));",
                  "SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='AUTO_BACKUP_CREATE';"):
        need("monthly_sql_tests",token)
    for token in ("ObjectDisposedException.ThrowIf(_stopping,this)", "_stopping=true",
                  "if(_stopping && _active==0) _drained.TrySetResult()", "Interlocked.Exchange(ref _gate,null)"):
        need("operation_gate", token)
    for token in ("Drain_waits_for_all_existing_operations_and_denies_new_ones",
                  "Concurrent_stop_callers_share_completion",
                  "Async_wrapper_keeps_lease_until_completion_and_releases_on_failure",
                  "Idle_gate_stops_immediately_and_cancellation_does_not_leak"):
        need("operation_tests", token)
    for token in ("new NativeSqlCipherDashboardReader(_services, _database, _operations)",
                  "Task nativeDrain = _operations.StopAndDrainAsync();",
                  "await nativeDrain.ConfigureAwait(false);",
                  "_operations.RunAsync(() => _services.IsProvisionedAsync(ct))",
                  "_operations.RunAsync(() => _services.RefreshSessionIdleDeadlineAsync(nonce, ct))",
                  "_operations.RunAsync(() => _services.RevokeSessionAsync(nonce, ct))"):
        need("backend", token)
    if contents["backend"].count("using var nativeOperation = _operations.Enter();") != 3:
        errors.append("Authentication and session resolution must be admitted")
    if len(shutdown) == 2:
        stop = shutdown[1]
        tokens = ("Task nativeDrain = _operations.StopAndDrainAsync();",
                  "Task backupDrain = _autoBackup.DisposeAsync().AsTask();",
                  "await nativeDrain.ConfigureAwait(false);")
        indices = [stop.find(token) for token in tokens]
        if min(indices) < 0 or indices != sorted(indices):
            errors.append("All admitted native requests must drain before DB disposal")
    reader = contents["reader"]
    async_entries = re.findall(r"^    public async Task[^\{]+?\n    \{([^\n]*\n[^\n]*)", reader, re.M)
    forwarded = re.findall(r"^    (?:public )?Task[^\n]*[\s\S]*?=>\s*([^;]+);", reader, re.M)
    if len(async_entries) < 62 or any("using var nativeOperation = operations.Enter();" not in e for e in async_entries):
        errors.append("Every async native reader entrypoint requires an operation lease")
    if len(forwarded) < 16 or any(not e.startswith("operations.RunAsync(") for e in forwarded):
        errors.append("Every native task forwarder requires an operation lease")
    need("host", "IsEnabled = false;")
    need("host", "if (!_mayClose && !drainStarted)")
    need("project",'Compile Include="../AlTamam.DesktopHost/Bridge/NativeRestoreConfirmationDialog.cs"')
    for token in ("_actor?.Role==UserRole.GeneralAdministration", "comparison.Matches(evidence)",
                  "ReferenceEquals(Evidence,intent.Evidence)", "ReferenceEquals(Comparison,intent.Comparison)"):
        need("restore_review",token)
    need("restore_view",'Click="OnRestoreClick"')
    need("restore_view","Binding Inspection.CanRequestRestore")
    need("restore_code","await host.RequestRestoreAsync(settings)")
    need("project",'Compile Include="../AlTamam.DesktopHost/Bridge/NativeRecoveryKeyExportDialog.cs"')
    need("restore_view",'Click="OnRecoveryExportClick"')
    need("restore_view","Binding CanExportRecovery")
    need("restore_code","await host.RequestRecoveryExportAsync(settings)")
    for token in ("Role:UserRole.GeneralAdministration","Actor==liveActor","Path.IsPathFullyQualified(path)",
                  'Path.GetExtension(path),".altrecovery"',"Path.GetFullPath(path)==path"):
        need("recovery_intent",token)
    for token in ("!IsReviewOpen && !Overview.IsLoading","GetRecoveryExportIntent(string destination)",
                  "intent.Matches(RecoveryExportActor)"):
        need("settings_vm",token)
    for token in ("NativeRecoveryKeyExportDialog.RequestCredentials(this,intent.Destination)",
                  "intent.Matches(settings.RecoveryExportActor)", "OverwritePrompt=false",
                  "System.IO.File.Exists(intent.Destination)", "if (_recoveryExportInProgress)",
                  "credentials=null;"):
        need("host",token)
    recovery=contents["backend"].split("internal async Task<bool> ExportRecoveryKeyAsync(",1)
    if len(recovery)!=2:
        errors.append("Missing recovery export backend")
    else:
        export=recovery[1].split("public ValueTask DisposeAsync()",1)[0]
        for token in ("using var nativeOperation = _operations.Enter();",
                      "_services.ResolveSessionAsync(actor.SessionNonce,ct)",
                      "principal.SessionNonce!=actor.SessionNonce",
                      "new NativePortableRecoveryExportService(_database,_services,keyStore)",
                      ".TryExportAsync(principal,currentAdminPassword,recoveryPassphrase,intent.Destination,ct)"):
            if token not in export:
                errors.append("Recovery export invariant missing: "+token)
    for token in ("Intent_requires_founder_and_live_same_nonce",
                  "Rejects_nonlocal_or_relative_destinations",
                  "Rejects_wrong_extension_and_noncanonical_path",
                  "Settings_require_founder_and_no_other_review"):
        need("recovery_tests",token)

    for token in ("NativeRestoreConfirmationDialog.RequestFreshPassword(", "NativeRestoreConfirmationDialog.ConfirmFinal(this,prepared)",
                  "settings.Inspection.MatchesRestoreIntent(intent)", "private volatile bool _restoreQuiescing;",
                  "_restoreQuiescing=true;", "DataContext=null;", "_restoreDrainCompleted=true;",
                  "if(!_restoreQuiescing && !_mayClose)", "if(_restoreQuiescing && _restoreDrainCompleted)"):
        need("host",token)
    for token in ("new NativeRestoreActivationCoordinator(_database,_services)",
                  "intent.Evidence.Sha256,key,finalApproval", "principal.SessionNonce!=actor.SessionNonce",
                  "await enteringShutdown().ConfigureAwait(false);",
                  "await _operations.StopAndDrainAsync().ConfigureAwait(false);",
                  "await _services.RevokeSessionAsync(actor.SessionNonce,ct).ConfigureAwait(false);",
                  "await DisposeAsync().ConfigureAwait(false);", "await drainCompleted().ConfigureAwait(false);"):
        need("backend",token)
    restore=contents["backend"].split("internal async Task<NativeRestoreActivationCoordinator.Result?> TryRestoreAsync(",1)
    if len(restore)!=2:
        errors.append("Missing physical restore adapter")
    else:
        adapter=restore[1].split("internal async Task<bool> ExportRecoveryKeyAsync(",1)[0]
        tokens=("await enteringShutdown()", "await _operations.StopAndDrainAsync()", "await _services.RevokeSessionAsync(actor.SessionNonce,ct)", "await DisposeAsync()", "await drainCompleted()")
        indices=[adapter.find(token) for token in tokens]
        if min(indices)<0 or indices!=sorted(indices) or "using var nativeOperation" in adapter:
            errors.append("Restore must drain outside its own operation lease and revoke before disposal")
    for token in ("Restore_intent_requires_live_general_admin_and_exact_completed_comparison",
                  "Ordinary_admin_can_preview_but_cannot_request_native_activation",
                  "Reinspection_invalidates_previous_restore_intent"):
        need("restore_tests",token)
    need("restore_integration","NativeAdmissionDrain_PrecedesReplacement_AndRestartRevokesRestoredSessions")
    for token in ("RuntimeInformation.ProcessArchitecture.ToString()",
                  "GetCustomAttribute<AssemblyInformationalVersionAttribute>()",
                  "AlTamamDbContext.CurrentSchemaVersion",
                  "new SettingsReadBackupService(database).Integrity()",
                  "response.Code==BridgeErrorCodes.BackupIntegrityFailed",
                  'RequiredText(data,"integrity")!="ok"',
                  'RequiredBoolean(data,"encrypted")'):
        need("reader",token)
    for method in ("ReadProgramInformationAsync","CheckDatabaseIntegrityAsync"):
        match=re.search(r"public async Task[^\n]* "+method+r"\([\s\S]*?(?=\n    (?:public|private) |\Z)",reader)
        if not match:
            errors.append("Missing native diagnostics adapter: "+method)
        else:
            body=match.group(0)
            for token in ("using var nativeOperation = operations.Enter();",
                          "await ResolveBackupPrincipalAsync(actor,ct)",
                          "await VerifyContinuationIdentityAsync(actor,ct)",
                          "ct.ThrowIfCancellationRequested();"):
                if token not in body:
                    errors.append("Diagnostics identity/drain invariant missing: "+token)
    for token in ("RoleAuthorizationPolicy.CanPerformStandardOperations(actor.Role)",
                  "generation!=_generation || pending.IsCancellationRequested || Authorized!=actor",
                  "_integrityActor is not null && _integrityActor==Authorized?_integrity:null",
                  "if(!CanRun || _backend is not { } backend ||",
                  "CheckCommand=new NativeCommand(_=>_ = CheckAsync(),_=>CanRun);",
                  "_integrityActor=actor; _integrity=result;",
                  "_integrity=null; _integrityActor=null;",
                  "_pending?.Cancel()", "NotifyAvailability()"):
        need("diagnostics_vm",token)
    need("diagnostics_tests","Diagnostics_rechecks_admission_after_observer_notification")
    for token in ("Integrity_can_run_independently_of_program_information",
                  "Standalone_integrity_result_is_revoked_on_session_change_and_clear",
                  "Metadata_failure_does_not_block_standalone_integrity_but_review_gate_does"):
        need("diagnostics_tests",token)
    templates=contents["settings_templates"]
    integrity_at=templates.find("Binding Diagnostics.IntegrityLabel")
    info_at=templates.find("Binding Diagnostics.HasInformation")
    if not (0<=integrity_at<info_at):
        errors.append("Standalone integrity status must be visible before metadata-dependent panel")
    diag=contents["diagnostics_vm"].split("private async Task RunAsync(",1)
    if len(diag)!=2:
        errors.append("Native diagnostics admission method missing")
    else:
        diag_body=diag[1].split("public void Clear()",1)[0]
        diag_tokens=("long generation=++_generation;", "_pending=pending; _busy=true;",
                     "try\n        {\n            Notify();",
                     "if (generation!=_generation || pending.IsCancellationRequested || Authorized!=actor) return;",
                     "await backend.CheckDatabaseIntegrityAsync(actor,pending.Token)",
                     "await backend.ReadProgramInformationAsync(actor,pending.Token)")
        positions=[diag_body.find(token) for token in diag_tokens]
        if min(positions)<0 or positions!=sorted(positions):
            errors.append("Diagnostics must publish admission and recheck session before either backend call")
    for token in ("Overview.IsSavingTheme || Diagnostics.IsBusy || Inspection.IsOpen",
                  "Diagnostics.Clear();","Diagnostics.NotifyAvailability();"):
        need("settings_vm",token)
    for token in ("Settings.Diagnostics.Clear();","Settings.Diagnostics.Attach(diagnosticsBackend, () => _active,",
                  "ReferenceEquals(CurrentPage,Settings)"):
        need("settings_shell",token)
    for token in ("Binding Diagnostics.RefreshCommand","Binding Diagnostics.CheckCommand",
                  "Binding Diagnostics.Information.Version","Binding Diagnostics.IntegrityLabel"):
        need("settings_templates",token)
    for token in ("Authorized_roles_read_info_but_integrity_requires_explicit_action",
                  "Failed_integrity_and_unavailable_service_are_distinct",
                  "Revoked_or_replaced_session_cannot_receive_late_result",
                  "Invalid_metadata_and_blocked_review_do_not_allow_check",
                  "Diagnostics_busy_blocks_settings_reviews_and_clear_releases_guard"):
        need("diagnostics_tests",token)
    for token in ("INativeThemeBackend","IsSavingTheme","Snapshot is { } snapshot && snapshot.Theme!=theme",
                  "generation!=_generation || pending.IsCancellationRequested || Authorized!=actor",
                  "result.Theme!=theme","_snapshot=null; _bound=null;",
                  "SaveLightCommand.NotifyAvailabilityChanged(); SaveDarkCommand.NotifyAvailabilityChanged();"):
        need("theme_vm",token)
    need("settings_vm","Overview.PropertyChanged+=(_,_)=>NotifySettingsAvailability();")
    need("settings_shell","Settings.Overview.AttachTheme(themeBackend, () => !Settings.IsReviewOpen &&")
    need("settings_templates","Binding Overview.SaveLightCommand")
    need("settings_templates","Binding Overview.SaveDarkCommand")
    for token in ("Save_uses_canonical_receipt_for_each_authorized_role",
                  "Invalid_same_or_disallowed_theme_is_never_sent",
                  "Invalid_receipt_clears_uncertain_snapshot",
                  "Late_save_never_repaints_new_session_or_cleared_view"):
        need("theme_tests",token)
    need("theme_tests","Theme_save_rechecks_admission_after_observer_notification")
    save=contents["theme_vm"].split("public async Task SaveThemeAsync(",1)
    if len(save)!=2:
        errors.append("Native theme save method missing")
    else:
        save_body=save[1].split("public string Error=>",1)[0]
        save_tokens=("long generation=++_generation;", "_pending=pending; _savingTheme=true;",
                     "try\n        {\n            Notify();",
                     "if (generation!=_generation || pending.IsCancellationRequested || Authorized!=actor) return;",
                     "await backend.SaveThemeAsync(actor,theme,pending.Token)")
        positions=[save_body.find(token) for token in save_tokens]
        if min(positions)<0 or positions!=sorted(positions):
            errors.append("Theme save must publish admission and recheck session before backend write")
    theme=reader.split("public async Task<NativeSettingsOverview> SaveThemeAsync(",1)
    if len(theme)!=2:
        errors.append("Missing native theme adapter")
    else:
        adapter=theme[1].split("private async Task<NativeSettingsOverview> ReadSettingsOverviewCoreAsync",1)[0]
        order=[adapter.find(t) for t in ("using var nativeOperation = operations.Enter();",
                 "ResolveBackupPrincipalAsync(actor,ct)",
                 "CreateLinkedTokenSource(ct,principal.SessionRevocation)",
                 '.SetThemeAsync(new JsonObject{["theme"]=theme},lifetime.Token,principal)',
                 'RequiredText(receipt,"theme")!=theme',
                 "ReadSettingsOverviewCoreAsync(actor,lifetime.Token)",
                 "saved.Theme!=theme")]
        if min(order)<0 or order!=sorted(order) or "ReadSettingsOverviewAsync(" in adapter:
            errors.append("Theme save requires one lease, real principal, canonical audit and verified readback")


    need("reset_tests","NativeReset_ChangedDataFromAdmittedWorkDuringDrainRejectsPreviewWithoutRescue")
    need("restore_view",'Click="OnFullResetClick"')
    need("restore_code","await host.RequestFullResetAsync(settings)")
    for token in ("Actor==liveActor","Actor.Role==UserRole.GeneralAdministration",
                  "DeleteLiveData:true,DeleteOwnedBackups:true","consent.Phrase==RequiredPhrase",
                  "elapsed>=TimeSpan.FromSeconds(CountdownSeconds)","revision>9007199254740991L",
                  "counts.Any(n=>n<0)"):
        need("reset_preview",token)
    for token in ("IsChecked=false","IsCancel=true,IsDefault=true","new PasswordBox",
                  "new Stopwatch()","review.CanCommit(review.Actor,Consent(),elapsed.Elapsed)",
                  "timer.Stop(); elapsed.Stop(); password.Clear();"):
        need("reset_dialog",token)
    for token in ("Review_requires_founder_and_complete_canonical_evidence",
                  "Missing_required_evidence_is_denied",
                  "Rejects_forged_revision_countdown_counts_and_path",
                  "Confirmation_requires_exact_phrase_both_consents_five_seconds_and_same_session"):
        need("reset_ui_tests",token)
    for token in ("_operations.RunAsync(async ()=>","PreviewNativeAsync(principal,ct)",
                  "NativeFullResetPreview.Read(actor,response.Data as JsonObject)",
                  "review.CanCommit(review.Actor,consent,elapsed)",
                  '["confirmDeleteLiveData"]=consent.DeleteLiveData',
                  '["confirmDeleteOwnedBackups"]=consent.DeleteOwnedBackups',
                  'payload.Remove("password")'):
        need("backend",token)
    reset_adapter=contents["backend"].split("internal async Task<BridgeResponse?> CommitFullResetAsync(",1)
    if len(reset_adapter)!=2:
        errors.append("Missing native reset commit")
    else:
        adapter=reset_adapter[1].split("public ValueTask DisposeAsync()",1)[0]
        order=[adapter.find(t) for t in ("await DrainNativeWorkAsync().ConfigureAwait(false);",
                 "_services.ResolveSessionAsync(actor.SessionNonce,CancellationToken.None)",
                 ".CommitNativeAsync(payload,principal,_services,CancellationToken.None)")]
        if min(order)<0 or order!=sorted(order) or "_operations.Enter()" in adapter or "_operations.RunAsync(" in adapter:
            errors.append("Native reset must drain outside a lease before live authorization and commit")
    for token in ("NativeFullResetDialog.Confirm(this,review)",
                  "review.CanCommit(settings.RecoveryExportActor,approval.Consent,approval.Elapsed)",
                  "_resetQuiescing=true;", "_resetInProgress || _resetQuiescing",
                  "backend.CommitFullResetAsync(review,accepted.Consent",
                  'data["requiresFirstSetup"]?.GetValue<bool>()==true',
                  'data["rescuePath"]?.GetValue<string>()',
                  "if(_resetQuiescing)"):
        need("host",token)
    reset_host=contents["host"].split("internal async Task RequestFullResetAsync(",1)
    if len(reset_host)!=2:
        errors.append("Missing physical reset host")
    else:
        reset_flow=reset_host[1].split("private async void OnWindowClosing",1)[0]
        order=[reset_flow.find(t) for t in ("_resetQuiescing=true;", "_sessionTimer.Stop();",
                "DataContext=null;", "backend.CommitFullResetAsync(", "await backend.DisposeAsync();",
                "_mayClose=true;", "Close();")]
        if min(order)<0 or order!=sorted(order):
            errors.append("Native reset must close admission and detach UI before commit; disposal before process close")

    for token in ('Operation+":native:"+',
                  "SHA256.HashData(Encoding.UTF8.GetBytes(actor.SessionNonce))",
                  "actor.SessionRevocation.IsCancellationRequested",
                  "s.SessionNonce=$nonce AND s.RevokedFlag=0 AND s.ExpiresAtUtc>$now",
                  "u.UserId=$user AND u.Username=$username AND u.ActiveFlag=1",
                  "s.Role=1 AND u.Role=1",
                  "PreviewCoreAsync(actor,NativeOperation(actor),true,ct)",
                  "CommitCoreAsync(payload,actor,NativeOperation(actor),true,ct)",
                  "CommitCoreAsync(payload,actor,Operation,false,ct)",
                  "PreviewCoreAsync(actor,Operation,false,ct)",
                  "VerifyCurrentGeneralAdministratorPasswordAsync(actor,password,ct)",
                  "IsNativeSessionLiveAsync(c,null,actor,ct)",
                  "IsNativeSessionLiveAsync(connection,null,actor,ct)",
                  "IsNativeSessionLiveAsync(c,t,actor,ct)",
                  "BridgePreviewTokens.Issue(_db,_clock,operation,actor.UserId",
                  "_db,_clock,c,t,token,operation,actor.UserId,expected,ct"):
        need("reset_service",token)
    reset=contents["reset_service"]
    order=[reset.find(t) for t in ("IsNativeSessionLiveAsync(connection,null,actor,ct)",
                    "new ResetRescueService(_db).CreateAsync(ct)",
                    "IsNativeSessionLiveAsync(c,t,actor,ct)",
                    "BridgePreviewTokens.ConsumeAsync(",
                    "foreach(string table in tables)\n                await Execute(c,t,")]
    if min(order)<0 or order!=sorted(order):
        errors.append("Native reset must check session before rescue and inside transaction before consuming token or deleting rows")
    for token in ("NativeResetPreview_RejectsForgedAndRevokedSession",
                  "NativeResetPreview_CannotBeConsumedByAnotherSessionOrLegacyEntry",
                  "NativeResetWrongPassword_UsesExistingLockoutGateBeforeRescue",
                  "NativeReset_ValidSessionAndFreshPasswordPreserveVerifiedRescueAndClearSessions"):
        need("reset_tests",token)

    need("gate", "_stopTask ??= StopCoreAsync()")
    need("gate_tests", "Concurrent_shutdown_callers_share_the_same_drain")
    need("gate_tests", "Failed_drain_never_reports_success_to_a_later_disposal")
    need("backup_tests", "OriginalHostScheduler_StartsDueBackupAndDrainsBeforeDatabaseDisposal")
    need("attendance", "IsCatchUpRun")
    for token in ("new EightPmSchedulerService(",
                  "new AutoAttendanceService(database)",
                  "new PreviewTokenRetentionService(database)",
                  "_original.Start()", "_original.DisposeAsync()"):
        need("scheduler",token)
    for token in ("INativeAutomaticScheduler", "StartOnce()", "_scheduler.Start()",
                  "await _scheduler.StopAsync().ConfigureAwait(false)", "ObjectDisposedException"):
        need("gate",token)
    for token in ("new NativeAutomaticSchedulerGate(", "StartAutomaticAttendanceScheduler()",
                  "await _autoAttendance.DisposeAsync()", "_database.Dispose()",
                  "public ValueTask DisposeAsync()"):
        need("backend",token)
    for token in ("_backend.StartAutomaticAttendanceScheduler();",
                  "await _backend.DisposeAsync();", "_mayClose = true;", "Close();"):
        need("host",token)
    if contents["host"].find("await _backend.DisposeAsync();") > contents["host"].find("_mayClose = true;"):
        errors.append("Native host must drain scheduler BEFORE releasing mutex/closing SQLCipher")
    for token in ("INativeAttendanceReviewBackend", "NativeAttendanceRevisionPreview",
                  "NativeAttendanceCommitReceipt", "PreviewToken", "OperationId"):
        # Contract names use lowercase positional params for 2 last fields:
        need("contracts",token if token not in ("PreviewToken","OperationId") else "string")
    for token in ("new AttendanceCommitService(database, attendanceClock)",
                  ".PreviewAsync(payload, principal, combined.Token)",
                  "CommitAsync(new JsonObject", '"previewToken"','"operationId"',
                  "revise: revise", 'revise ? "ReviseTodayAttendance" : "SubmitAttendance"',
                  "CommitCoreAsync(identity, previewToken, operationId, true, ct)",
                  "CommitCoreAsync(identity, previewToken, operationId, false, ct)",
                  'RequiredText(data, "mode") != (initial ? "initial" : "revise")',
                  'data["revised"]?.GetValue<bool>() != revise',
                  "MutationIdempotency", "ResolveSessionAsync(expected.SessionNonce",
                  "ActionManifest.All.Single", "principal.SessionRevocation",
                  "AttendanceDateRangePolicy.TryParse",
                  "NativeAttendanceDateRange.TryCreate",
                  "actualStart != validatedRange?.StartDate",
                  "actualEnd != validatedRange?.EndDate"):
        # The idempotency implementation is in canonical commit service.
        need("commit" if token=="MutationIdempotency" else "review_backend",token)
    for token in ("_operationId = Guid.NewGuid().ToString(\"N\")",
                  "draft.PreviewToken, _operationId", "public async Task ConfirmAsync(",
                  "if (!HasValidActor(actor))", "draft.Persons.Count != _personIds.Length",
                  "returned.SequenceEqual(_personIds", "ForceCancel()", "IsCommitting", "draft.IsInitial != _initial",
                  "_backend.PreviewInitialAsync(", "_backend.CommitInitialAsync("):
        need("review_vm",token)
    review=contents["review_vm"]
    for method,boundary,ordered in (
        ("SaveDraftAsync","public bool IsInitial",("Update();","if(version!=_generation)return;",
            "if(!HasValidActor(actor)){ForceCancel();return;}",
            "if(linked.IsCancellationRequested){_draftAttempted=false;return;}",
            "dispatched=true;","await writer.SaveAttendanceDraftAsync")),
        ("OpenCoreAsync","public void ChooseStatus",("Update();","if (version != _generation) return;",
            "if (!HasValidActor(actor) || ct.IsCancellationRequested) { ForceCancel(); return; }",
            "await _backend.ReadChoicesAsync")),
        ("PreviewAsync","public async Task ConfirmAsync",("Update();","if (version != _generation) return;",
            "if (!HasValidActor(actor)) { ForceCancel(); return; }","if (linked.IsCancellationRequested) return;",
            "await _backend.PreviewInitialAsync")),
        ("ConfirmAsync","public void Cancel()",("Update();","if (version != _generation) return;",
            "if (!HasValidActor(actor)) { ForceCancel(); return; }",
            "if (ct.IsCancellationRequested) { _error = priorError; return; }",
            "dispatched = true;","await _backend.CommitInitialAsync")),
    ):
        body=review.split("Task "+method+"(",1)[-1].split(boundary,1)[0]
        body=body.split("try",1)[-1]
        positions=[body.find(token) for token in ordered]
        if min(positions)<0 or positions!=sorted(positions):
            errors.append(f"Attendance {method}: dispatch must follow notification and live admission")
    need("review_tests","Attendance_admission_rechecks_after_loading_notification")
    need("review_tests","Cancelled_retry_before_dispatch_preserves_original_ambiguous_intent")
    need("review_xaml","للإجازة والإذن حدد تاريخي البداية والنهاية قبل حفظ المسودة")
    for token in ("INativeAttendanceReviewBackend", "ReadChoicesAsync(",
                  "_review.PreviewAsync(", "_review.CommitAsync(", "SavedStatusId",
                  "NativeAttendanceDateRange? range = null",
                  "_review.PreviewAsync(actor, date, site, people, statusId, ct, range)"):
        need("reader",token)
    for token in ("_selection.Count >= 100", "SelectVisiblePage()", "ClearSelection()",
                  "OpenReviewAsync(", "Review.Committed", "Review.ForceCancel()",
                  "Review.AttachBackend("):
        need("register_vm",token)
    for token in ("<views:NativeAttendanceReviewView", "DataContext=\"{Binding Review}\"",
                  "SelectVisiblePageCommand", "ClearSelectionCommand",
                  "ReviewSelectedCommand", "OnRegisterCheckboxChanged"):
        need("register_xaml",token)
    for token in ("PreviewCommand", "ConfirmCommand", "CancelCommand", "PreviewPersons",
                  "الحالة السابقة", "تأكيد", 'IsReadOnly="True"',
                  'KeyboardNavigation.TabNavigation="Cycle"'):
        need("review_xaml",token)
    need("review_code","Key.Escape")
    need("register_code","OnRegisterCheckboxChanged")
    for t in ("PreviewAttendanceChange", "ReviseTodayAttendance", "SubmitAttendance", "GeneralAdministration",
              "OrdinaryAdministration", "Supervisor"):
        need("manifest",t)
    if contents["gate_tests"].count("[Fact]") < 5:
        errors.append("Scheduler gate lost a required xUnit regression")
    if contents["review_tests"].count("[Fact]") < 10:
        errors.append("Operator-intent review gate lost xUnit regression coverage")
    need("release","dotnet publish src/AlTamam.DesktopHost/AlTamam.DesktopHost.csproj")
    for token in ("CanExecuteClosedDayEmergencyOverride(actor.Role)",
                  "ReferenceEquals(_currentDetail?.Invoke(), detail)",
                  "response.Request != request", "response.RequiresExplicitConfirmation",
                  "result.RevisionNumber != preview.PreviousRevision + 1",
                  "_uncertain = true", "preview.Token, _operationId"):
        need("closed_vm",token)
    for token in ("PreviewClosedDayCorrection", "CommitClosedDayCorrection",
                  "new ClosedDayCorrectionService(database)", 'data.ContainsKey("days")'):
        need("review_backend",token)
    for token in ("Historical_review_requires_valid_reason_and_explicit_confirmation",
                  "Wrong_role_future_day_and_missing_saved_record_are_rejected",
                  "Forged_preview_and_changed_context_cannot_commit",
                  "Uncertain_receipt_reuses_same_operation_and_disallows_new_preview"):
        need("closed_tests",token)
    # A business-error response does not roll back ExecuteInWriteTransactionAsync.
    # All range-day conflicts must be resolved before consuming the token or
    # entering the mutation loop.
    source = contents["closed_service"]
    for token in ("var verifiedDays = new List<RangeDayState>(days.Count);",
                  "verifiedDays.Add(live);", "long? consumedRange",
                  "foreach (var live in verifiedDays)",
                  'live.BeforeName != Read(dayEntry, "beforeStatusName")',
                  'live.AssignmentId != Read(dayEntry, "assignmentId")',
                  'live.AfterName != Read(dayEntry, "afterStatusName")',
                  "var rangeResult = new JsonObject"):
        need("closed_service", token)
    verified = source.find("verifiedDays.Add(live);")
    consume = source.find("long? consumedRange")
    writes = source.find("foreach (var live in verifiedDays)")
    end = source.find("var rangeResult = new JsonObject")
    if not (0 <= verified < consume < writes < end) or "return Deny(" in source[writes:end]:
        errors.append("Historical range must validate every day before any mutation; no partial conflict return.")
    need("closed_integration", "HistoricalRangeCorrection_StaleLastDayRejectsEntireRangeWithoutPartialWrites")
    for token in ("SpanDays is >= 1 and <= 62 && To <= today",
                  "day.BusinessDate <= previous", "day.HasExistingRecord != (day.PreviousRevision > 0)",
                  "day.BeforeStatusId == expected.StatusId", "MatchesReceipt(",
                  "receipt.FinalRevisionNumber == Days[^1].PreviousRevision + 1"):
        need("range_contract",token)
    for token in ("PreviewRangeAsync(", "CommitRangeAsync(", 'RequiredText(data, "mode") != "range"',
                  '["dateFrom"] = from', '["dateTo"] = to',
                  "revisionSum != aggregate", "approved.MatchesReceipt(receipt)"):
        need("review_backend",token)
    for token in ("Request_bounds_match_canonical_inclusive_62_day_policy",
                  "Preview_preserves_skipped_days_and_accepts_new_or_existing_records",
                  "Preview_rejects_duplicate_out_of_range_or_forged_days",
                  "Range_receipt_must_match_person_start_and_final_approved_revision"):
        need("range_tests",token)
    for key in ("register_vm","review_vm","closed_vm","range_contract","host"):
        for forbidden in ("new AttendanceCommitService", "ExecuteInWriteTransactionAsync(",
                          "RunPendingAsync(", "new BridgePrincipal("):
            if forbidden in contents[key]:
                errors.append(f"Unauthorized direct write/scheduler or forged principal in {key}: {forbidden}")
    return errors

if __name__=="__main__":
    faults=problems(TEXT)
    if faults: raise SystemExit("NATIVE PHASE 4 CONTRACT FAILED:\n"+"\n".join(faults))
    for key,token in (
        ("project",'Compile Include="../AlTamam.DesktopHost/Scheduling/EightPmSchedulerService.cs"'),
        ("backend","await _autoAttendance.DisposeAsync()"),
        ("backend","await backupDrain.ConfigureAwait(false);"),
        ("backend","await nativeDrain.ConfigureAwait(false);"),
        ("reader","using var nativeOperation = operations.Enter();"),
        ("operation_gate","ObjectDisposedException.ThrowIf(_stopping,this)"),
        ("restore_review","ReferenceEquals(Comparison,intent.Comparison)"),
        ("host","NativeRestoreConfirmationDialog.ConfirmFinal(this,prepared)"),
        ("backend","await _services.RevokeSessionAsync(actor.SessionNonce,ct).ConfigureAwait(false);"),
        ("restore_view",'Click="OnRestoreClick"'),
        ("restore_view",'Click="OnRecoveryExportClick"'),
        ("recovery_intent","Actor==liveActor"),
        ("backend","new NativePortableRecoveryExportService(_database,_services,keyStore)"),
        ("host","NativeRecoveryKeyExportDialog.RequestCredentials(this,intent.Destination)"),
        ("restore_integration","NativeAdmissionDrain_PrecedesReplacement_AndRestartRevokesRestoredSessions"),
        ("reset_service","IsNativeSessionLiveAsync(c,t,actor,ct)"),
        ("reader","new SettingsReadBackupService(database).Integrity()"),
        ("diagnostics_vm","generation!=_generation || pending.IsCancellationRequested || Authorized!=actor"),
        ("diagnostics_vm","_pending=pending; _busy=true;"),
        ("diagnostics_vm","if (generation!=_generation || pending.IsCancellationRequested || Authorized!=actor) return;"),
        ("diagnostics_tests","Diagnostics_rechecks_admission_after_observer_notification"),
        ("diagnostics_vm","_integrityActor is not null && _integrityActor==Authorized?_integrity:null"),
        ("diagnostics_vm","CheckCommand=new NativeCommand(_=>_ = CheckAsync(),_=>CanRun);"),
        ("diagnostics_vm","_integrityActor=actor; _integrity=result;"),
        ("diagnostics_vm","_integrity=null; _integrityActor=null;"),
        ("diagnostics_tests","Integrity_can_run_independently_of_program_information"),
        ("theme_vm","result.Theme!=theme"),
        ("theme_vm","_pending=pending; _savingTheme=true;"),
        ("theme_vm","if (generation!=_generation || pending.IsCancellationRequested || Authorized!=actor) return;"),
        ("theme_tests","Theme_save_rechecks_admission_after_observer_notification"),
        ("theme_vm","MonthlyExport is not {} monthly || monthly.IsValid"),
        ("reader",'RequiredText(policy,"dailyLockTimeLocal")'),
        ("theme_vm","AttendanceSettings is not {} policy || (RoleAuthorizationPolicy.CanAccessUsersManagement(actor.Role) && policy.IsValid)"),
        ("settings_templates","Overview.Snapshot.AttendanceSettings.DefaultLabel"),
        ("attendance_clock_service","if(expected is not null &&"),
        ("reader",'[intent.PayloadKey]=intent.Time,["expectedValue"]=intent.Previous'),
        ("settings_vm","|| AttendanceClock.IsOpen || MonthlyExportSchedule.IsOpen;"),
        ("settings_templates","AttendanceClock.ConfirmCommand"),
        ("attendance_clock_service","if(reviewed && (previous!=expectedStatus || name!=expectedName))"),
        ("reader",'["expectedDefaultStatusId"]=intent.Before.DefaultStatusId'),
        ("settings_shell","Settings.Overview.Attach(overviewReader, () => _active, () => !Settings.IsReviewOpen && ReferenceEquals(CurrentPage,Settings))"),
        ("settings_templates","DefaultStatus.ConfirmCommand"),
        ("theme_vm","if(IsLoading || IsSavingTheme || _canRefresh?.Invoke()==false) return;"),
        ("theme_vm","_pending=pending; _loading=true;"),
        ("overview_tests","Overview_publishes_loading_before_observers_can_reenter_or_open_review"),
        ("settings_vm","public bool IsReviewOpen => _closingReviewForReload ||"),
        ("settings_vm","ExportRecovery.IsBusy || "),
        ("settings_vm","Overview.InvalidateSnapshotBeforeReviewClose();"),
        ("settings_vm","if(closed && generation==_selectionGeneration)"),
        ("theme_vm","internal void InvalidateSnapshotBeforeReviewClose()\n    {\n        _snapshot=null; _bound=null;\n    }"),
        ("overview_tests","Closing_saved_settings_review_revokes_old_snapshot_before_observers_and_refreshes"),
        ("overview_tests","Overview_rechecks_session_and_generation_after_loading_notification"),
        ("settings_vm","public bool CanOpenHistorical => HasHistoricalAccess && !IsReviewOpen && !Overview.IsLoading;"),
        ("settings_shell","ReferenceEquals(refresh,_settingsEntryRefresh) && Settings.CanOpenHistorical"),
        ("settings_templates","هذه الإعدادات المحفوظة لا تثبت نجاح تصدير جديد أو توفر المجلد حاليا"),
        ("monthly_config","previousDirectory!=expectedDirectory"),
        ("reader",'["expectedConfiguration"]=new JsonObject'),
        ("monthly_review","intent.Matches(result)"),
        ("settings_vm","generation==_selectionGeneration && _inspectionActor?.Invoke()==actor"),
        ("settings_vm","generation==_selectionGeneration && _backupActor?.Invoke()==actor"),
        ("settings_vm","ReferenceEquals(Overview.Snapshot,_folderDraftSnapshot)"),
        ("settings_vm","_backupActor?.Invoke()==_folderDraftActor"),
        ("settings_vm","if(!FolderDraftIsCurrent)ClearFolderDraft();"),
        ("settings_vm","NativeManualBackupReceipt.ValidDirectory(_folderDraft)"),
        ("settings_vm","apply(BackupFolderDraft);"),
        ("restore_view","Binding OpenTypedBackupFolderCommand"),
        ("overview_tests","Typed_shared_folder_draft_is_revoked_with_original_snapshot"),
        ("monthly_review","generation!=_generation || _actor!=actor || !CanEdit"),
        ("monthly_review","(!Enabled && Directory==Before.Directory)"),
        ("monthly_review","draftRevision!=_draftRevision"),
        ("monthly_review","private void Invalidate(){++_draftRevision;"),
        ("monthly_view","MonthlyExportSchedule.Prepared.EffectLabel"),
        ("monthly_tests","Monthly_schedule_can_disable_with_unchanged_unavailable_saved_directory"),
        ("monthly_picker","IsLoaded && ReferenceEquals(DataContext,settings)"),
        ("settings_templates","Overview.Snapshot.DirectoryRecoveryNotice"),
        ("settings_templates","Binding DataContext.LogoutCommand, RelativeSource={RelativeSource AncestorType={x:Type Window}}"),
        ("overview_tests","Settings_status_reflects_verified_snapshot_and_current_role"),
        ("settings_vm","if(Overview.Snapshot is {} snapshot)"),
        ("settings_vm","var actor = _liveActor?.Invoke() ?? _policyActor?.Invoke() ?? _historicalActor?.Invoke();"),
        ("settings_vm","if(actor is not null && !Authorized(actor))"),
        ("settings_vm","if(HasCatchUpAccess && HasPolicyAccess)"),
        ("settings_vm","if(HasPolicyAccess)"),
        ("settings_vm","if(HasCatchUpAccess)"),
        ("catchup_status_tests","Settings_partial_services_preserve_role_status_without_overview"),
        ("catchup_admission","if (generation != _generation || linked.IsCancellationRequested || !ContextValid()) return;"),
        ("catchup_admission","if (!retry) { _uncertain = false; RevokePreview(); }"),
        ("catchup_admission","_uncertain = true; dispatched = true;"),
        ("policy_admission","_uncertain = true; dispatched = true;"),
        ("catchup_admission","(!retry && !approved.Matches(approved.Request,Today))"),
        ("policy_admission","!ReferenceEquals(Approved,approved)"),
        ("catchup_admission","if (!dispatched)"),
        ("policy_admission","if (!dispatched)"),
        ("catchup_admission_tests","Emergency_observer_failure_preserves_only_dispatched_uncertainty"),
        ("policy_admission","if (!retry) { _uncertain=false; RevokeIntent(); }"),
        ("historical_admission","if (generation!=_generation || linked.IsCancellationRequested || !ContextValid() || _scopeLocked?.Invoke()==true) return;"),
        ("historical_admission_tests","Historical_read_never_dispatches_after_observer_invalidation"),
        ("manual_backup_review","if (ct.IsCancellationRequested || !ContextValid())"),
        ("backup_schedule_review","if (ct.IsCancellationRequested || !ContextValid() || !ReferenceEquals(Prepared,intent))"),
        ("backup_schedule_review","_uncertain=true; dispatched=true;"),
        ("manual_backup_review","_uncertain=true; dispatched=true;"),
        ("restore_review","if (pending.IsCancellationRequested || !IsOpen)"),
        ("backup_schedule_review","if(!retry)\n                {\n                    NeedsReload=true; Prepared=null; _uncertain=false;"),
        ("backup_schedule_ui_tests","Schedule_cancelled_retry_preserves_prior_uncertain_intent"),
        ("monthly_review","if (pending.IsCancellationRequested || !ContextValid || !ReferenceEquals(_prepared,intent))"),
        ("monthly_review","_attempted=_uncertain=true;dispatched=true;"),
        ("monthly_review","if(!dispatched)"),
        ("monthly_review","!_attempted && !_reload"),
        ("attendance_clock_review","if (pending.IsCancellationRequested || !ContextValid || !ReferenceEquals(_prepared,intent))"),
        ("attendance_clock_review","_attempted=_uncertain=true;dispatched=true;"),
        ("attendance_clock_review","if(!dispatched)"),
        ("attendance_clock_review","!_attempted && !_reload"),
        ("default_status_review","if (pending.IsCancellationRequested || !ContextValid || !ReferenceEquals(_prepared,intent))"),
        ("default_status_review","_attempted=_uncertain=true;dispatched=true;"),
        ("default_status_review","if(!dispatched)"),
        ("default_status_review","!_attempted && !_reload"),
        ("monthly_review","_prepared=null;_uncertain=false;_reload=true;"),
        ("attendance_clock_review","_prepared=null;_uncertain=false;_reload=true;"),
        ("default_status_review","_prepared=null;_uncertain=false;_reload=true;"),
        ("settings_vm","MonthlyExportSchedule.ForceClear();"),
        ("settings_shell","(screen == NativeScreen.Settings || !Settings.IsReviewOpen) &&"),
        ("settings_vm","|| MonthlyExportSchedule.IsOpen;"),
        ("reader",'RequireObject(data["autoMonthlyExcel"])'),
        ("settings_templates","Overview.Snapshot.MonthlyExport.LastSuccessLabel"),
        ("reader",'.SetThemeAsync(new JsonObject{["theme"]=theme},lifetime.Token,principal)'),
        ("settings_templates","Binding Overview.SaveDarkCommand"),
        ("settings_shell","Settings.Diagnostics.Clear();"),
        ("settings_shell","if (CurrentPage.Screen == screen) return;"),
        ("layout_vm","Snapshot.All(Uri.IsHexDigit)"),
        ("layout_mutation","result.StoredValueCount!=old.StoredValueCount"),
        ("layout_mutation","ReferenceEquals(reviewed,_draft)"),
        ("reader",'payload["expectedSnapshot"]=previous.Snapshot'),
        ("layout_vm","_mutation.Take(_liveActor?.Invoke(),_rows)"),
        ("layout_vm","linked.IsCancellationRequested || !ReferenceEquals(reviewed,_mutation)"),
        ("layout_vm","!ReferenceEquals(rows,_rows)"),
        ("layout_vm","dispatched=operation;"),
        ("layout_vm","if(dispatched is { } operation)"),
        ("layout_mutation_tests","Column_confirmation_rechecks_admission_before_taking_operation"),
        ("layout_view","Binding ConfirmCommand"),
        ("layout_admin","CanLeaveForHistoricalReview => !Removal.IsOpen && !_loading && !ColumnLayout.IsOpen"),
        ("layout_admin","if(ColumnLayout.IsOpen || Removal.IsOpen)return;"),
        ("reader",'.ListAsync(new JsonObject{["includeInactive"]=true},ct)'),
        ("layout_view","Binding StoredValueCount"),
        ("reader","var before=await ReadRosterLayoutCoreAsync(actor,lifetime.Token)"),
        ("reader","var after=await ReadRosterLayoutCoreAsync(actor,lifetime.Token)"),
        ("reader","CancellationTokenSource.CreateLinkedTokenSource(ct,principal.SessionRevocation)"),
        ("settings_shell","!IsBusy && ReferenceEquals(CurrentPage,Reports) && CanNavigate(destination)"),
        ("settings_vm","_personnelAvailable && _canNavigate(NativeScreen.Administration)"),
        ("settings_templates","Binding OpenMonthlyReportsCommand"),
        ("settings_shell","(screen == NativeScreen.Administration ||\n            !ReferenceEquals(CurrentPage,Administration) || Administration.CanLeaveForHistoricalReview) &&"),
        ("settings_templates","Binding Diagnostics.CheckCommand"),
        ("reset_preview","consent.Phrase==RequiredPhrase"),
        ("reset_dialog","password.Clear();"),
        ("restore_view",'Click="OnFullResetClick"'),
        ("backend","await DrainNativeWorkAsync().ConfigureAwait(false);"),
        ("host","_resetQuiescing=true;"),
        ("reset_service","CommitCoreAsync(payload,actor,NativeOperation(actor),true,ct)"),
        ("reset_service","VerifyCurrentGeneralAdministratorPasswordAsync(actor,password,ct)"),
        ("reset_tests","NativeResetPreview_CannotBeConsumedByAnotherSessionOrLegacyEntry"),
        ("host","_backend.StartAutomaticBackupScheduler();"),
        ("host","_backend.StartAutomaticMonthlyExcelScheduler();"),
        ("backend","await monthlyDrain.ConfigureAwait(false);"),
        ("monthly_adapter","new AutomaticMonthlyExcelSchedulerService(new AutomaticMonthlyExcelService(database))"),
        ("monthly_config","DatabaseGates.GetValue(db,static _=>new SemaphoreSlim(1,1))"),
        ("monthly_sql_tests","OriginalHostMonthlyScheduler_StartsDueExportAndDrainsBeforeDatabaseDisposal"),
        ("monthly_sql_tests","EnabledSchedules_PersistAcrossDatabaseReopen_AndExecuteIndependentlyWithoutDuplicates"),
        ("monthly_sql_tests","Assert.Equal(manualBytes,await File.ReadAllBytesAsync(manual));"),
        ("gate","_stopTask ??= StopCoreAsync()"),
        ("backup_adapter","new AutomaticBackupService(database)"),
        ("backup_tests","OriginalHostScheduler_StartsDueBackupAndDrainsBeforeDatabaseDisposal"),
        ("host","_backend.StartAutomaticAttendanceScheduler();"),
        ("reader","NativeOperationDrainGate operations, TimeProvider? attendanceClock = null)"),
        ("reader","new(services, database, attendanceClock);"),
        ("review_backend","TimeProvider? attendanceClock = null)"),
        ("review_backend","new AttendanceCommitService(database, attendanceClock)"),
        ("commit","_time=time??TimeProvider.System;"),
        ("commit","if(CutoffReached())"),
        ("review_backend","principal.SessionRevocation"),
        ("review_backend",'"operationId"'),
        ("review_backend",'revise ? "ReviseTodayAttendance" : "SubmitAttendance"'),
        ("review_vm","draft.IsInitial != _initial"),
        ("closed_vm","response.Request != request"),
        ("range_admission","if (linked.IsCancellationRequested || !ContextValid())"),
        ("closed_vm","if (ct.IsCancellationRequested || !ContextValid())"),
        ("historical_admission_tests","Historical_correction_never_dispatches_after_observer_invalidation"),
        ("historical_admission_tests","Historical_child_close_revokes_old_evidence_before_observers_and_readback"),
        ("historical_admission","internal void InvalidateEvidenceBeforeChildClose()=>ClearEvidence();"),
        ("settings_vm","()=>_closingHistoricalForReload || HistoricalRange.IsOpen || HistoricalSingle.IsOpen"),
        ("settings_vm","Historical.InvalidateEvidenceBeforeChildClose();"),
        ("settings_vm","_closingHistoricalForReload=true;"),
        ("closed_service","verifiedDays.Add(live);"),
        ("range_contract","SpanDays is >= 1 and <= 62 && To <= today"),
        ("range_contract","day.BusinessDate <= previous"),
        ("review_backend","approved.MatchesReceipt(receipt)"),
        ("review_backend","revisionSum != aggregate"),
        ("range_tests","Preview_rejects_duplicate_out_of_range_or_forged_days"),
        ("closed_service","foreach (var live in verifiedDays)"),
        ("closed_integration","HistoricalRangeCorrection_StaleLastDayRejectsEntireRangeWithoutPartialWrites"),
        ("closed_vm","result.RevisionNumber != preview.PreviousRevision + 1"),
        ("review_backend",'data.ContainsKey("days")'),
        ("review_backend","AttendanceDateRangePolicy.TryParse"),
        ("review_backend","NativeAttendanceDateRange.TryCreate"),
        ("review_backend","actualStart != validatedRange?.StartDate"),
        ("reader","_review.PreviewAsync(actor, date, site, people, statusId, ct, range)"),
        ("review_vm","draft.PreviewToken, _operationId"),
        ("review_vm","if (ct.IsCancellationRequested) { _error = priorError; return; }"),
        ("review_vm","if(linked.IsCancellationRequested){_draftAttempted=false;return;}"),
        ("review_vm","if (!HasValidActor(actor) || ct.IsCancellationRequested) { ForceCancel(); return; }"),
        ("review_tests","Attendance_admission_rechecks_after_loading_notification"),
        ("review_tests","Cancelled_retry_before_dispatch_preserves_original_ambiguous_intent"),
        ("review_xaml","للإجازة والإذن حدد تاريخي البداية والنهاية قبل حفظ المسودة"),
        ("register_vm","Review.ForceCancel()"),
        ("review_xaml","ConfirmCommand"),
        ("release","dotnet publish src/AlTamam.DesktopHost/AlTamam.DesktopHost.csproj")
    ):
        # A stale mutation target is a broken test, not a security regression.
        if token not in TEXT[key]:
            raise SystemExit(f"Stale negative-test target in {key}: {token}")
        mutated=TEXT.copy()
        mutated[key]=mutated[key].replace(token,"REMOVED_BY_NEGATIVE_TEST")
        if mutated[key]==TEXT[key]:
            raise SystemExit(f"Negative test did not change source in {key}: {token}")
        if not problems(mutated):
            raise SystemExit(f"Unsafe mutation incorrectly passed for {key}:{token}")
    # Theme resources are checked in both mandatory Windows CI workflows.
    import subprocess, sys
    subprocess.run([sys.executable, str(ROOT / "build/test-native-theme-palette-contract.py")], check=True)
    # Source-level route review is not production acceptance.
    import json
    canonical=json.loads((ROOT/"docs/native-wpf-migration/SCREEN_MIGRATION_MATRIX.json").read_text(encoding="utf-8"))
    review=json.loads((ROOT/"docs/native-wpf-migration/PHASE12_ROUTE_REVIEW.json").read_text(encoding="utf-8"))
    identities=lambda rows:{(r["screenId"],r["routeKey"]) for r in rows}
    assert len(review["routes"])==len(identities(review["routes"]))==69
    assert identities(review["routes"])==identities(canonical["routes"])
    assert review["productionSwitchAllowed"] is False
    for row in review["routes"]:
        assert row["reviewStatus"] in ("candidate","partial","gap") and row["functionalParityVerified"] is False
        assert row["note"].strip()
        assert row["reviewStatus"]=="gap" or row["evidence"]
        assert all((ROOT/p).is_file() for p in row["evidence"]), row["screenId"]
    print("NATIVE ROUTE REVIEW PASS: 69 source-level entries, no false physical acceptance")
    print("NATIVE PHASE 4 PASS: exact durable engine, one-owner scheduler, audited human-preview/confirm/replay and four old customer packages intact")
