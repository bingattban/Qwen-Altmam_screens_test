#!/usr/bin/env python3
"""Native screen_025 slice 3: original monthly totals and immutable audit guard.

Extends tests-first C# behavior regression; both Windows workflows run this
before packaging. It does not assert customer readiness or route parity.
"""
from pathlib import Path
from xml.etree import ElementTree

ROOT = Path(__file__).resolve().parent.parent
PATHS = {
    "original": "src/AlTamam.Application/Bridge/PersonnelReportService.cs",
    "audit_contracts": "src/AlTamam.NativePresentation/NativeAuditReadContracts.cs",
    "audit_detail": "src/AlTamam.NativePresentation/NativeAuditDetailContracts.cs",
    "canonical_audit": "src/AlTamam.Application/Bridge/AuditOverlayService.cs",
    "audit_evidence": "src/AlTamam.Infrastructure/Audit/AuditPresentationEvidenceReader.cs",
    "audit_integration_tests": "tests/AlTamam.Tests/Bridge/Phase11AuditHistoryAcceptanceTests.cs",
    "backup_inspection": "src/AlTamam.NativePresentation/NativeBackupInspectionReview.cs",
    "backup_inspection_tests": "tests/AlTamam.UnitTests/NativeBackupInspectionPhase12Tests.cs",
    "backup_schedule": "src/AlTamam.NativePresentation/NativeBackupScheduleReview.cs",
    "backup_schedule_tests": "tests/AlTamam.UnitTests/NativeBackupSchedulePhase12Tests.cs",
    "manual_backup": "src/AlTamam.NativePresentation/NativeManualBackupReview.cs",
    "manual_backup_tests": "tests/AlTamam.UnitTests/NativeManualBackupPhase12Tests.cs",
    "manual_backup_view": "src/AlTamam.NativeDesktop/Views/NativeManualBackupView.xaml",
    "manual_backup_code": "src/AlTamam.NativeDesktop/Views/NativeManualBackupView.xaml.cs",
    "settings_picker_vm": "src/AlTamam.NativePresentation/NativePageViewModels.cs",
    "manual_backup_service": "src/AlTamam.Application/Bridge/SettingsReadBackupService.cs",
    "settings_overview": "src/AlTamam.NativePresentation/NativeSettingsOverview.cs",
    "settings_overview_tests": "tests/AlTamam.UnitTests/NativeSettingsOverviewPhase12Tests.cs",
    "account_contract": "src/AlTamam.NativePresentation/NativeAccountReadContracts.cs",
    "create_contract": "src/AlTamam.NativePresentation/NativeAccountCreateContracts.cs",
    "lifecycle_contract": "src/AlTamam.NativePresentation/NativeAccountLifecycleContracts.cs",
    "lifecycle_review": "src/AlTamam.NativePresentation/NativeAccountLifecycleReview.cs",
    "lifecycle_tests": "tests/AlTamam.UnitTests/NativeAccountLifecyclePhase11Tests.cs",
    "lifecycle_view": "src/AlTamam.NativeDesktop/Views/NativeAccountLifecycleView.xaml",
    "lifecycle_code": "src/AlTamam.NativeDesktop/Views/NativeAccountLifecycleView.xaml.cs",
    "create_review": "src/AlTamam.NativePresentation/NativeAccountCreateReview.cs",
    "create_tests": "tests/AlTamam.UnitTests/NativeAccountCreatePhase11Tests.cs",
    "create_view": "src/AlTamam.NativeDesktop/Views/NativeAccountCreateView.xaml",
    "create_code": "src/AlTamam.NativeDesktop/Views/NativeAccountCreateView.xaml.cs",
    "account_vm": "src/AlTamam.NativePresentation/NativeAccountsPageViewModel.cs",
    "account_tests": "tests/AlTamam.UnitTests/NativeAccountListPhase11Tests.cs",
    "audit_history_contract": "src/AlTamam.NativePresentation/NativeAuditHistoryContracts.cs",
    "audit_history_vm": "src/AlTamam.NativePresentation/NativeAuditHistoryViewModel.cs",
    "audit_history_tests": "tests/AlTamam.UnitTests/NativeAuditHistoryPhase11Tests.cs",
    "audit_edit_contract": "src/AlTamam.NativePresentation/NativeAuditEditContracts.cs",
    "audit_edit_review": "src/AlTamam.NativePresentation/NativeAuditEditReview.cs",
    "audit_edit_tests": "tests/AlTamam.UnitTests/NativeAuditEditPhase11Tests.cs",
    "audit_detail_tests": "tests/AlTamam.UnitTests/NativeAuditDetailsPhase11Tests.cs",
    "audit_tests": "tests/AlTamam.UnitTests/NativeAuditReadPhase11Tests.cs",
    "audit_list": "src/AlTamam.NativePresentation/NativeAuditPageViewModel.cs",
    "audit_list_tests": "tests/AlTamam.UnitTests/NativeAuditListPhase11Tests.cs",
    "audit_shell": "src/AlTamam.NativePresentation/NativeShellViewModel.cs",
    "audit_host": "src/AlTamam.NativeDesktop/MainWindow.xaml",
    "audit_template": "src/AlTamam.NativeDesktop/Views/NativeSectionTemplates.xaml",
    "audit_nav_tests": "tests/AlTamam.UnitTests/NativeWpfNavigationTests.cs",
    "contracts": "src/AlTamam.NativePresentation/NativePersonnelReportContracts.cs",
    "viewmodel": "src/AlTamam.NativePresentation/NativePersonnelReportViewModel.cs",
    "adapter": "src/AlTamam.NativeDesktop/Dashboard/NativeSqlCipherDashboardReader.cs",
    "view": "src/AlTamam.NativeDesktop/Views/NativePersonnelReportView.xaml",
    "tests": "tests/AlTamam.UnitTests/NativeMonthlyHistoryAndAuditPhase9Tests.cs",
    "core": ".github/workflows/windows-ci.yml",
    "release": ".github/workflows/windows-release.yml",
}
SOURCE = {key: (ROOT / path).read_text(encoding="utf-8") for key, path in PATHS.items()}
COMMAND = "python build/test-native-phase9-monthly-audit-report-contract.py"
REQUIRED = {
    "original": ("FROM AttendanceRecords WHERE PersonId=$id",
                 "GROUP BY SUBSTR(AttendanceLocalDate,1,7),StatusId,StatusNameSnapshot",
                 "FROM AuditEvents", "TargetEntityId=$id",
                 '["monthlyTotals"]=monthly', '["audit"]=events',
                 '["auditPage"]=auditPage', '["auditTotal"]=audits',
                 '["auditHasNext"]=' ),
    "contracts": ("NativePersonnelReportMonthSummary(",
                  "NativePersonnelReportAuditRecord(",
                  "int AuditPage = 1", "MonthlyTotals { get; init; }",
                  "AuditTotal { get; init; }",
                  "AuditHasNext { get; init; }"),
    "viewmodel": ("NextAuditAsync(", "PreviousAuditAsync(",
                  "AuditPageLabel", "report.AuditPage != requested.AuditPage",
                  "report.AuditHasNext !=",
                  "ValidPageCount(report.Audit.Count, report.AuditTotal, requested.AuditPage)",
                  "report.MonthlyTotals.Sum(month => month.Count) != report.AttendanceTotal",
                  "month.Period + \"-01\"", "month.Count <= 0",
                  "item.UsernameSnapshot", "version != _generation",
                  "_pending?.Cancel();"),
    "lifecycle_contract": ("row.UserId!=actor.UserId", "row.Revision<long.MaxValue",
                           "row.Role!=UserRole.GeneralAdministration", "Reason is { Length:>=5 and <=400 }",
                           "Revision==intent.Row.Revision+1", "Active==(intent.Action!=NativeAccountAction.Deactivate)"),
    "lifecycle_review": ("ReferenceEquals(_currentRow?.Invoke(),row)", "generation!=_generation",
                         "NativeAccountCreateIntent.ValidPassword(password,confirmation)", "_uncertain=true",
                         "result.Matches(intent)", "bool retry=_uncertain", "if(!retry)",
                         "ApplyAccountActionAsync(actor,intent,password,ct)"),
    "lifecycle_tests": ("Lifecycle_confirmation_rechecks_context_after_notification",
                        "Lifecycle_cancelled_retry_preserves_original_intent",
                        "Lifecycle_intent_and_receipt_enforce_scope_revision_and_action",
                        "Review_requires_exact_row_preview_and_password_confirmation",
                        "Activation_review_uses_exact_operation_on_retry",
                        "Review_distinguishes_stale_rejection_and_ambiguous_reactivation",
                        "Lifecycle_session_teardown_discards_late_receipt",
                        "Account_page_blocks_overlapping_actions_and_refreshes_after_verified_commit"),
    "lifecycle_view": ('<PasswordBox x:Name="PasswordInput"', '<PasswordBox x:Name="ConfirmationInput"',
                       "Binding NeedsReason", "Binding NeedsPassword", "Binding PreviewCommand", 'Click="OnConfirmClick"'),
    "lifecycle_code": ("ClearPasswords();", "review.ConfirmAsync(password,confirmation)",
                       "PasswordInput?.Clear()", "ConfirmationInput?.Clear()", "OnUnloaded"),
    "create_contract": ("OrganizationalStatus==1", "CanCreateAccountWithRole(actorRole,Role)",
                        "PasswordPolicyValidator.Validate(password).IsValid", "PersonId==intent.Person.PersonId"),
    "create_review": ("ReferenceEquals(person,value)", "generation!=_generation", "_uncertain=true",
                      "receipt.Matches(intent)", "NativeAccountCreateRejectedException", "Prepared=intent",
                      "CreateAccountAsync(actor,intent,password,confirmation,ct)"),
    "create_tests": ("Create_search_rechecks_context_after_notification",
                     "Create_confirmation_rechecks_context_after_notification",
                     "Create_cancelled_retry_preserves_original_intent",
                     "Create_intent_validates_role_active_person_password_and_receipt",
                     "Create_requires_current_search_selection_explicit_review_and_password_confirmation",
                     "Create_ambiguous_commit_freezes_nonsecret_intent_and_reuses_operation_id",
                     "Create_search_late_result_cannot_repaint_after_scope_change",
                     "Create_rejects_supervisor_and_clears_late_receipt_after_session_teardown",
                     "Create_forged_receipt_is_uncertain_and_canonical_rejection_allows_review"),
    "create_view": ('<PasswordBox x:Name="PasswordInput"', '<PasswordBox x:Name="ConfirmationInput"',
                    "Binding Prepared.Person.Label", "Binding PreviewCommand", 'Click="OnConfirmClick"'),
    "create_code": ("ClearPasswords();", "review.ConfirmAsync(password,confirmation)", "PasswordInput?.Clear()",
                    "ConfirmationInput?.Clear()", "OnUnloaded"),
    "backup_inspection": ("RoleAuthorizationPolicy.CanAccessUsersManagement(_actor!.Role)",
                          "Incoming==evidence.Counts", "string.Equals(Sha256,evidence.Sha256",
                          "generation==_generation && IsOpen && !pending.IsCancellationRequested",
                          "_pending?.Cancel()", "result.Matches(evidence)"),
    "backup_inspection_tests": ("Inspection_then_explicit_preview_matches_hash_and_counts",
                               "Supervisor_can_inspect_but_never_preview",
                               "Invalid_path_incompatible_schema_and_forged_comparison_fail_closed",
                               "Late_inspection_cannot_repaint_after_session_teardown"),
    "backup_schedule": ("RoleAuthorizationPolicy.CanAccessUsersManagement(actor.Role)", "(!Enabled || Before.DirectoryAvailable)",
                        "RetentionCount==0 || RetentionCount is >=2 and <=365",
                        "ReferenceEquals(_current?.Invoke(),_before)", "receipt.Matches(intent)",
                        "bool retry=_uncertain", "if(!retry)", "generation!=_generation"),
    "backup_schedule_tests": ("Schedule_validates_role_time_retention_and_available_directory",
                              "Schedule_requires_exact_snapshot_review_and_explicit_confirmation",
                              "Schedule_uncertain_retry_preserves_intent_and_rejection_does_not_unlock",
                              "Schedule_first_rejection_requires_reload_and_forged_receipt_is_uncertain",
                              "Schedule_late_receipt_cannot_repaint_after_session_teardown"),
    "manual_backup": ("ReferenceEquals(_current?.Invoke(),_snapshot)", "SameDirectory(System.IO.Path.GetDirectoryName(Path),directory)",
                      "_uncertain=true", "HasUnverifiedResult", "result.Matches(Directory)", "generation!=_generation",
                      "CreateManualBackupAsync(actor,Directory,ct)", "SaveBackupDirectoryAsync(actor,Directory,ct)"),
    "manual_backup_tests": ("Receipt_requires_exact_folder_identity_hash_and_verified_catalog",
                            "Backup_requires_live_snapshot_and_explicit_confirmation_and_blocks_duplicate_calls",
                            "Folder_change_is_explicit_and_available_when_old_folder_is_missing",
                            "Ambiguous_backup_cannot_be_repeated_or_reported_as_success",
                            "Rejected_or_stale_destination_requires_refresh_without_automatic_retry",
                            "Late_backup_receipt_is_discarded_after_session_change"),
    "manual_backup_view": ("Binding Backup.ConfirmCommand", "Binding Backup.Receipt.Sha256", 'Click="OnChooseFolder"', 'Click="OnChooseBackup"', "Binding Inspection.InspectCommand", "Binding Inspection.PreviewCommand"),
    "manual_backup_code": ("new OpenFolderDialog", "settings.CaptureBackupFolderSelection()",
                           "new OpenFileDialog", "settings.CaptureInspectionSelection()",
                           "IsLoaded && ReferenceEquals(DataContext,settings)",
                           "apply(picker.FolderName)", "apply(picker.FileName)"),
    "settings_picker_vm": ("++_selectionGeneration;", "if(used)return false;", "used=true;",
                           "generation==_selectionGeneration && _inspectionActor?.Invoke()==actor",
                           "generation==_selectionGeneration && _backupActor?.Invoke()==actor",
                           "ReferenceEquals(Overview.Snapshot,snapshot) && OpenInspection(path)",
                           "ReferenceEquals(Overview.Snapshot,snapshot) && OpenBackupReview(directory)"),
    "manual_backup_service": ("expectedDirectory is not null", "CreateVerifiedEncryptedBackupAsync(destination,ct)"),
    "settings_overview": ("CanPerformStandardOperations(actor.Role)", "Username==actor.Username", "Role==actor.Role",
                          "generation!=_generation", "Authorized!=actor", "result.Matches(actor)", "_pending?.Cancel()",
                          "مفعّل في الإعدادات"),
    "settings_overview_tests": ("Overview_validates_identity_schedule_and_retention_without_claiming_scheduler_running",
                                "Overview_reads_all_authorized_roles_and_clears_on_exit",
                                "Overview_denies_missing_session_and_rejects_wrong_identity",
                                "Overview_discards_late_result_after_navigation_or_session_change",
                                "Settings_picker_result_is_single_use_and_bound_to_original_session_and_snapshot"),
    "account_contract": ("CanAccessUsersManagement(role)", "CanCreateAccountWithRole(actorRole,role)",
                         "actor.Role!=UserRole.OrdinaryAdministration || Role==UserRole.Supervisor",
                         "actor.UserId!=UserId", "!ids.Add(row.UserId)", "row.Index!=offset+i+1"),
    "account_vm": ("Lifecycle.ForceClear()", "if(Lifecycle.IsOpen) return;", "ReferenceEquals(item,row)",
                   "Lifecycle.Receipt is not null || Lifecycle.NeedsReload", "Create.ForceClear()", "if(Create.IsOpen) return;", "Create.Receipt is not null", "generation!=_generation", "AuthorizedActor!=actor", "_pending?.Cancel()",
                   "result.Matches(request,actor)", "Array.AsReadOnly(result.Rows.ToArray())"),
    "account_tests": ("Account_page_rejects_scope_leaks_forged_permissions_and_duplicate_identity",
                      "Account_creation_roles_exclude_founder_and_follow_canonical_policy",
                      "Account_search_and_paging_require_explicit_requests",
                      "Account_page_denies_supervisor_and_fails_closed_on_forged_response",
                      "Account_list_cannot_repaint_after_clear_or_session_change"),
    "audit_history_contract": ("CanReviewAuditOverlayHistory(role)", "After.Version==Before.Version+1",
                               "After.Description==Before.Description", "!keys.Add((row.AuditEventId,row.After.Version))",
                               "row.AuditEventId!=expected.AuditEventId"),
    "audit_history_vm": ("generation!=_generation", "AuthorizedActor!=actor", "_pending?.Cancel()",
                         "result.Matches(request)", "Array.AsReadOnly(result.Rows.ToArray())"),
    "audit_history_tests": ("History_preserves_versions_and_rejects_duplicate_or_forged_states",
                            "History_reads_selected_scope_and_pages_then_clears",
                            "History_denies_supervisor_and_discards_wrong_scope",
                            "History_cannot_repaint_after_close_or_session_change"),
    "audit_edit_contract": ("Hide ? Description==Row.Description", "request.Hide,request.Description", "CanEditOrDeleteVisibleAuditLog(role)", "detail.ChainValid",
                            "OperationAuditEventId!=AuditEventId", "RawEvidenceUntouched",
                            "Before==new NativeAuditEditState", "After==new NativeAuditEditState"),
    "audit_edit_review": ("IsHide || _description==value", "_backend.HideAuditEntryAsync(_actor!,request,ct)",
                          "ReferenceEquals(_currentRow?.Invoke(),row)", "ReferenceEquals(_currentDetail?.Invoke(),detail)",
                          "_uncertain=true", "result.Matches(request)", "NativeAuditEditStaleException",
                          "Prepared=request", "if(!CanClose) return false"),
    "audit_edit_tests": ("Audit_confirmation_rechecks_context_after_notification",
                         "Audit_cancelled_retry_retains_exact_unverified_intent",
                         "Hide_intent_requires_reason_visible_verified_row_and_unchanged_description",
                         "Hide_review_uses_distinct_canonical_action_and_exact_retry",
                         "Page_hide_cannot_overlap_edit_and_refreshes_only_after_verified_receipt",
                         "Edit_request_and_receipt_enforce_identity_role_revision_and_raw_evidence",
                         "Edit_review_requires_explicit_preview_and_retries_identical_operation",
                         "Edit_review_rejects_forged_receipt_and_definitive_stale_version",
                         "Edit_review_scrubs_pending_result_on_session_teardown",
                         "Page_edit_freezes_filters_and_reloads_after_verified_receipt"),
    "canonical_audit": ("AND p.CorrectedDescription IS NOT NULL",
                        "AND o.CorrectedDescription IS NOT NULL",
                        "ORDER BY o.EditedAtUtc DESC, o.OverlayVersion DESC, o.AuditEventId DESC"),
    "audit_evidence": ("AND corrected.CorrectedDescription IS NOT NULL",
                       "ORDER BY corrected.OverlayVersion DESC LIMIT 1"),
    "audit_integration_tests": ("Hidden_overlay_preserves_latest_description_across_list_search_history_and_future_receipts",),
    "audit_detail": ("state.Description==row.Description", "INativeAuditDetailReader", "EventHash==row.EventHash",
                     "OverlayVersion==row.OverlayVersion", "IsTombstoned==row.IsTombstoned",
                     "CanReviewAuditOverlayHistory(role)", 'PriorEventHash=="GENESIS"', "ChainValid"),
    "audit_detail_tests": ("Presentation_evidence_must_match_exact_list_description_revision_and_visibility",
                           "Detail_matches_only_exact_immutable_evidence_and_overlay_revision",
                           "Detail_requires_reference_bound_row_and_preserves_list",
                           "Detail_discards_late_response_on_filter_edit_or_session_change",
                           "Detail_clear_during_read_scrubs_all_evidence"),
    "audit_list": ("History.Close()", "History.Attach(historyReader,liveActor)", "History.OpenAsync(row.AuditEventId,ct)",
                   "public bool CanOpenHide=>CanOpenEdit", "()=>Detail,hide:true", "Edit.ForceClear()", "if(Edit.IsOpen) return;", "Edit.Receipt is not null || Edit.NeedsReload",
                   "ReferenceEquals(current,row)", "generation!=_detailGeneration",
                   "result.Matches(row,actor.Role)", "_detailPending?.Cancel()", "ResetDetail();",
                   "_pending?.Cancel()", "generation!=_generation", "AuthorizedActor!=actor",
                   "result.Matches(filter)", "Array.AsReadOnly(result.Rows.ToArray())",
                   "CanReviewAuditOverlayHistory(actor.Role)", "_draft=next with { Page=1 }"),
    "audit_list_tests": ("Audit_list_reads_exact_filters_and_pages_only_on_explicit_request",
                         "Audit_list_denies_hidden_scope_to_supervisor_and_rejects_bad_echo",
                         "Audit_list_discards_pending_results_after_clear_or_identity_change",
                         "Audit_list_cannot_repaint_old_results_after_filter_edit"),
    "audit_shell": ("Settings.AttachBackupSchedule(scheduleBackend, () => _active)", "Settings.AttachBackupInspection(inspectionBackend, () => _active)", "Settings.Overview.Attach(overviewReader, () => _active, () => !Settings.IsReviewOpen && ReferenceEquals(CurrentPage,Settings))", "Settings.AttachManualBackup(backupBackend, () => _active)", "Settings.Overview.Clear();",
                    "Settings.Overview.RefreshAsync();", "!Accounts.Lifecycle.IsOpen", "!Accounts.Create.IsOpen", "Accounts.AttachReader(accountReader, () => _active)", "Accounts.Clear();",
                    "screen != NativeScreen.Accounts || Accounts.CanRead", "!Audit.Edit.IsOpen", "Audit.AttachReader(auditReader, () => _active)", "Audit.Clear();",
                    "screen == NativeScreen.AuditLog", "screen != NativeScreen.AuditLog || Audit.CanRead"),
    "audit_host": ("present:NativeScreen.AuditLog", "present:NativeScreen.Accounts", "Binding CanManageAccounts"),
    "audit_template": ("Binding Schedule.PreviewCommand", "Binding Schedule.ConfirmCommand", "Binding Schedule.Prepared.RetentionLabel", "views:NativeManualBackupView", "Binding Overview.Snapshot.BackupDirectory", "Binding Overview.Snapshot.BackupEnabledLabel",
                       "Binding Overview.RefreshCommand", "views:NativeAccountLifecycleView", "DataContext.ChangePasswordCommand",
                       "DataContext.DeactivateCommand", "DataContext.ReactivateCommand", "Binding CloseLifecycleCommand",
                       "views:NativeAccountCreateView", "Binding OpenCreateCommand", "Binding CloseCreateCommand", "vm:NativeAccountsPageViewModel", "Binding CreationRoleLabel", "Binding ModifyLabel",
                       "Binding OpenHistoryCommand", "Binding OpenEntryHistoryCommand", "Binding History.Rows",
                       "Binding Before.Description", "Binding After.Description", "Binding History.CloseCommand",
                       "Binding OpenHideCommand", "Binding Edit.ShowDescriptionEditor", "Binding Edit.AfterLabel", "Binding Edit.PreviewCommand", "Binding Edit.ConfirmCommand", "Binding CloseEditCommand",
                       "Binding DataContext.OpenDetailCommand", "Binding Detail.ChainStatus",
                       "Binding Detail.RawDescription", "Binding Detail.EventHash",
                       "Binding Detail.OldValueDisplay", "Binding Detail.NewValueDisplay",
                       "Binding CloseDetailCommand", "vm:NativeAuditPageViewModel", "Binding IncludeTombstoned",
                       "Binding CanIncludeTombstoned", "Binding SearchCommand",
                       "Binding NextCommand", 'IsReadOnly="True"'),
    "audit_nav_tests": ("Audit_navigation_requires_live_reader_and_clears_on_leave_and_logout",
                        "Accounts_navigation_respects_roles_and_scrubs_on_leave_and_logout"),
    "audit_contracts": ("INativeAuditReader", "CanReviewAuditOverlayHistory(role)",
                        "Rows.Count!=Math.Clamp", "row.Sequence!=offset+i+1",
                        "!expected.IncludeTombstoned && row.IsTombstoned", "!ids.Add(row.AuditEventId)"),
    "audit_tests": ("Hidden_audit_entries_require_administration",
                    "Audit_filter_preserves_bounds_and_rejects_invalid_dates",
                    "Audit_snapshot_rejects_duplicate_rows_wrong_sequence_and_hidden_leaks",
                    "Audit_snapshot_checks_actual_page_size_and_canonical_offset"),
    "adapter": ("new PersonnelReportService(database)", ".PreviewRestoreAsync(evidence.Path,evidence.Sha256,ct)", 'RequiredBoolean(data,"previewOnly")', 'RequiredBoolean(data,"restoreEnabled")', "ReadBackupCounts(RequireObject(data",
                "new AuditOverlayService(database).QueryAuditLogAsync",
                ".ConfigureBackupScheduleAsync(payload,principal,ct)", "intent.Before.BackupDirectory",
                "new SettingsReadBackupService(database).BackupAsync(principal,ct,directory)",
                "new BackupInspectionService(database).VerifyAsync(path,ct)", 'RequiredBoolean(verified,"registeredInCurrentCatalog")',
                "new SettingsReadBackupService(database).OverviewAsync", "!overview.Matches(actor)",
                "new UserAccountManagementService(database).ListAsync",
                "services.SearchPersonsAsync(term,50,ct,activeOnly:true)",
                "new UserAccountManagementService(database).CreateAsync",
                "service.ChangePasswordAsync(payload,principal,ct)", "service.DeactivateAsync(payload,principal,ct)",
                "service.ReactivateAsync(payload,principal,ct)", '["expectedRevision"]=intent.Row.Revision',
                'finally { payload.Remove("password"); }',
                '["operationId"]=intent.OperationId', 'payload.Remove("password"); payload.Remove("passwordConfirmation");',
                "!receipt.Matches(intent)",
                '["pageSize"]=NativeAccountRequest.PageSize', "!page.Matches(request,actor)",
                "new AuditOverlayService(database).QueryAuditPresentationChangesAsync",
                '["pageSize"]=NativeAuditHistoryRequest.PageSize',
                "!request.IsAuthorized(principal.Role)", "!page.Matches(request)",
                "new AuditOverlayService(database).GetAuditEntryDetailsAsync",
                "new AuditOverlayService(database).UpdateAuditPresentationAsync",
                "new AuditOverlayService(database).DeleteAuditPresentationAsync",
                "request.Hide!=hide", 'if (!hide) payload["correctedDescription"]=request.Description;',
                '["expectedOverlayVersion"]=request.Row.OverlayVersion',
                '["operationId"]=request.OperationId',
                "response.AuditEventId!=receipt.OperationAuditEventId", "!receipt.Matches(request)",
                'conflict["reason"]?.GetValue<string>()=="OverlayVersionStale"',
                'RequiredNumber(overlay,"overlayVersion")!=++version',
                "before!=state", "after.Description!=before.Description",
                "!NativeAuditDetail.MatchesPresentation(row,state)",
                "hidden && !RoleAuthorizationPolicy.CanReviewAuditOverlayHistory(actor.Role)",
                'RequiredBoolean(data,"chainValid")', "!detail.Matches(row,actor.Role)",
                "filter.IsAuthorized(principal.Role)", '["includeTombstoned"]=filter.IncludeTombstoned',
                'RequiredNumber(data,"pageSize")!=NativeAuditFilter.PageSize',
                'RequiredNumber(data,"count")!=items.Count',
                'RequiredText(row,"rawDescription")', "!snapshot.Matches(filter)",
                '["auditPage"] = pages.AuditPage',
                'RequiredNumber(data, "auditPage") != pages.AuditPage',
                'RequiredArray(data, "monthlyTotals")',
                'RequiredArray(data, "audit")',
                'RequiredNumber(data, "auditTotal")',
                'RequiredBoolean(data, "auditHasNext")',
                "await VerifyPersonnelManagerAsync(actor, ct)"),
    "view": ('FlowDirection="RightToLeft"', "Binding Report.MonthlyTotals",
             "Binding Report.Audit", "Binding NextAuditCommand",
             "Binding PreviousAuditCommand", 'IsReadOnly="True"',
             "Binding UsernameSnapshot", "Binding FullNameSnapshot"),
    "tests": ("Monthly_totals_preserve_source_periods_and_status_names",
              "Audit_has_own_100_row_pagination_without_mutating_other_pages",
              "Historical_executor_never_substitutes_current_actor_or_person",
              "Forged_monthly_or_audit_evidence_is_never_displayed",
              "Stale_row_or_unauthorized_actor_cannot_open_audit",
              "Logout_discards_late_audit_page_results"),
    "core": (COMMAND,),
    "release": (COMMAND,),
}
FORBIDDEN = ("new SqliteConnection(", "INSERT INTO", "DELETE FROM",
             "File.WriteAllBytes(", "SaveFileDialog(", "UPDATE Persons SET")


def validate(files):
    errors = []
    for key, tokens in REQUIRED.items():
        for token in tokens:
            if token not in files[key]:
                errors.append(f"{key}: missing original report invariant: {token}")
    # Audit confirmation must revalidate the original intent after UI observers.
    audit = files["audit_edit_review"].split("public async Task ConfirmAsync(", 1)[-1].split("public bool Close()", 1)[0]
    ordered = ("Notify();", "if(generation!=_generation) return;",
               "if(!ContextValid() || !ReferenceEquals(Prepared,request) || ct.IsCancellationRequested)",
               "_uncertain=true;", "dispatched=true;", "_backend.HideAuditEntryAsync(_actor!,request,ct)",
               "_backend.EditAuditDescriptionAsync(_actor!,request,ct)")
    positions = [audit.find(token) for token in ordered]
    if min(positions) < 0 or positions != sorted(positions):
        errors.append("audit_edit_review: unsafe confirmation admission order")
    # Account requests cannot dispatch after a synchronous UI observer invalidates the intent.
    for key, method, boundary, ordered in (
        ("lifecycle_review", "ConfirmAsync", "public bool Close()", (
            "Notify();", "if(generation!=_generation) return;",
            "if(!ContextValid()) { ForceClear(); return; }",
            "if(!ReferenceEquals(Prepared,intent) || ct.IsCancellationRequested)",
            "_uncertain=true;", "dispatched=true;", "ApplyAccountActionAsync(actor,intent,password,ct)")),
        ("create_review", "ConfirmAsync", "public bool Close()", (
            "Notify();", "if(generation!=_generation) return;",
            "if(!ContextValid()) { ForceClear(); return; }",
            "if(!ReferenceEquals(Prepared,intent) || ct.IsCancellationRequested)",
            "_uncertain=true;", "dispatched=true;", "CreateAccountAsync(actor,intent,password,confirmation,ct)")),
        ("create_review", "SearchAsync", "public void Preview()", (
            "_pending=pending; _searching=true;", "Notify();",
            "if(generation!=_generation) return;", "if(!ContextValid()) { ForceClear(); return; }",
            "if(pending.IsCancellationRequested) return;", "SearchAccountPeopleAsync(actor,term,pending.Token)")),
    ):
        body = files[key].split("public async Task " + method + "(", 1)[-1].split(boundary, 1)[0]
        # Early invalid-input notifications precede admission; inspect from the protected try.
        body = body.split("try\n", 1)[-1]
        if method == "SearchAsync":
            ordered = ordered[1:]
        positions = [body.find(token) for token in ordered]
        if min(positions) < 0 or positions != sorted(positions):
            errors.append(key + ": unsafe " + method + " admission order")
    # Modal dialogs pump messages. Require capture before ShowDialog and
    # guarded dispatch afterwards, rather than the obsolete direct call.
    for method, capture, selection in (
        ("OnChooseBackup", "CaptureInspectionSelection", "FileName"),
        ("OnChooseFolder", "CaptureBackupFolderSelection", "FolderName"),
    ):
        part = files["manual_backup_code"].split("private void " + method + "(", 1)
        if len(part) != 2:
            errors.append("manual_backup_code: missing picker handler " + method)
            continue
        body = part[1].split("\n    private ", 1)[0]
        ordered = ("settings." + capture + "() is not {} apply",
                   "picker.ShowDialog(", "if(selected==true && IsLoaded && ReferenceEquals(DataContext,settings))",
                   "apply(picker." + selection + ")")
        positions = [body.find(token) for token in ordered]
        if min(positions) < 0 or positions != sorted(positions):
            errors.append("manual_backup_code: unsafe modal dispatch " + method)
    for direct in ("settings.OpenBackupReview(", "settings.OpenInspection("):
        if direct in files["manual_backup_code"]:
            errors.append("manual_backup_code: bypass of captured selection: " + direct)
    if "new AuditOverlayService(database,services.Time)" in files["adapter"]:
        errors.append("adapter: internal BridgeSharedServices.Time is not accessible from NativeDesktop")
    for key in ("contracts", "viewmodel", "view", "audit_contracts", "audit_list", "audit_template", "audit_detail", "audit_edit_contract", "audit_edit_review", "audit_history_contract", "audit_history_vm", "account_contract", "account_vm", "create_contract", "create_review", "create_view", "create_code", "lifecycle_contract", "lifecycle_review", "lifecycle_view", "lifecycle_code"):
        for token in FORBIDDEN:
            if token in files[key]:
                errors.append(f"{key}: native report may not write: {token}")
    try:
        ElementTree.fromstring(files["view"])
        ElementTree.fromstring(files["audit_template"])
        ElementTree.fromstring(files["create_view"])
        ElementTree.fromstring(files["lifecycle_view"])
        ElementTree.fromstring(files["manual_backup_view"])
    except ElementTree.ParseError as exc:
        errors.append(f"view: malformed XML: {exc}")
    if "Password=\"{Binding" in files["create_view"] or "PasswordChanged=" in files["create_view"]:
        errors.append("create_view: password binding or mirroring is forbidden")
    if "Password=\"{Binding" in files["lifecycle_view"] or "PasswordChanged=" in files["lifecycle_view"]:
        errors.append("lifecycle_view: password binding or mirroring is forbidden")
    if files["tests"].count("[Fact]") < 5 or "[Theory]" not in files["tests"]:
        errors.append("tests: test-first monthly/audit cases absent")
    for key in ("core", "release"):
        lines = files[key].splitlines()
        indexes = [i for i, line in enumerate(lines) if line.strip() == COMMAND]
        if len(indexes) != 1 or indexes[0] + 1 >= len(lines) or (
            "if ($LASTEXITCODE -ne 0) { throw " not in lines[indexes[0] + 1]
        ):
            errors.append(f"{key}: guard must run exactly once with nonzero-exit failure")
    return errors


if __name__ == "__main__":
    errors = validate(SOURCE)
    if errors:
        raise SystemExit("NATIVE MONTHLY/AUDIT REPORT FAIL:\n" + "\n".join(errors))
    for key, needle in (
        ("original", "GROUP BY SUBSTR(AttendanceLocalDate,1,7),StatusId,StatusNameSnapshot"),
        ("original", "FROM AuditEvents"),
        ("audit_contracts", "CanReviewAuditOverlayHistory(role)"),
        ("audit_list", "generation!=_generation"),
        ("audit_list", "generation!=_detailGeneration"),
        ("backup_inspection", "Incoming==evidence.Counts"),
        ("backup_inspection_tests", "Supervisor_can_inspect_but_never_preview"),
        ("adapter", ".PreviewRestoreAsync(evidence.Path,evidence.Sha256,ct)"),
        ("manual_backup_view", "Binding Inspection.PreviewCommand"),
        ("audit_shell", "Settings.AttachBackupInspection(inspectionBackend, () => _active)"),
        ("backup_schedule", "bool retry=_uncertain"),
        ("backup_schedule_tests", "Schedule_uncertain_retry_preserves_intent_and_rejection_does_not_unlock"),
        ("audit_shell", "Settings.AttachBackupSchedule(scheduleBackend, () => _active)"),
        ("audit_shell", "Settings.Overview.Attach(overviewReader, () => _active, () => !Settings.IsReviewOpen && ReferenceEquals(CurrentPage,Settings))"),
        ("adapter", ".ConfigureBackupScheduleAsync(payload,principal,ct)"),
        ("audit_template", "Binding Schedule.ConfirmCommand"),
        ("manual_backup", "result.Matches(Directory)"),
        ("manual_backup_tests", "Ambiguous_backup_cannot_be_repeated_or_reported_as_success"),
        ("manual_backup_view", "Binding Backup.Receipt.Sha256"),
        ("manual_backup_code", "settings.CaptureInspectionSelection()"),
        ("manual_backup_code", "settings.CaptureBackupFolderSelection()"),
        ("manual_backup_code", "IsLoaded && ReferenceEquals(DataContext,settings)"),
        ("manual_backup_code", "apply(picker.FileName)"),
        ("manual_backup_code", "apply(picker.FolderName)"),
        ("settings_picker_vm", "++_selectionGeneration;"),
        ("settings_picker_vm", "if(used)return false;"),
        ("settings_picker_vm", "generation==_selectionGeneration && _inspectionActor?.Invoke()==actor"),
        ("settings_picker_vm", "generation==_selectionGeneration && _backupActor?.Invoke()==actor"),
        ("settings_picker_vm", "ReferenceEquals(Overview.Snapshot,snapshot) && OpenInspection(path)"),
        ("settings_picker_vm", "ReferenceEquals(Overview.Snapshot,snapshot) && OpenBackupReview(directory)"),
        ("settings_overview_tests", "Settings_picker_result_is_single_use_and_bound_to_original_session_and_snapshot"),
        ("adapter", "new BackupInspectionService(database).VerifyAsync(path,ct)"),
        ("settings_overview", "Authorized!=actor"),
        ("settings_overview_tests", "Overview_discards_late_result_after_navigation_or_session_change"),
        ("adapter", "new SettingsReadBackupService(database).OverviewAsync"),
        ("audit_shell", "Settings.Overview.Clear();"),
        ("audit_detail", "OverlayVersion==row.OverlayVersion"),
        ("audit_detail", "state.Description==row.Description"),
        ("canonical_audit", "AND p.CorrectedDescription IS NOT NULL"),
        ("audit_evidence", "AND corrected.CorrectedDescription IS NOT NULL"),
        ("audit_integration_tests", "Hidden_overlay_preserves_latest_description_across_list_search_history_and_future_receipts"),
        ("adapter", "!NativeAuditDetail.MatchesPresentation(row,state)"),
        ("account_contract", "actor.Role!=UserRole.OrdinaryAdministration || Role==UserRole.Supervisor"),
        ("account_vm", "AuthorizedActor!=actor"),
        ("lifecycle_contract", "Revision==intent.Row.Revision+1"),
        ("lifecycle_review", "bool retry=_uncertain"),
        ("lifecycle_review", "if(!ReferenceEquals(Prepared,intent) || ct.IsCancellationRequested)"),
        ("lifecycle_review", "dispatched=true;"),
        ("lifecycle_tests", "Lifecycle_confirmation_rechecks_context_after_notification"),
        ("lifecycle_tests", "Lifecycle_cancelled_retry_preserves_original_intent"),
        ("create_review", "if(pending.IsCancellationRequested) return;"),
        ("create_review", "if(!ReferenceEquals(Prepared,intent) || ct.IsCancellationRequested)"),
        ("create_review", "dispatched=true;"),
        ("create_tests", "Create_search_rechecks_context_after_notification"),
        ("create_tests", "Create_confirmation_rechecks_context_after_notification"),
        ("create_tests", "Create_cancelled_retry_preserves_original_intent"),
        ("lifecycle_tests", "Review_distinguishes_stale_rejection_and_ambiguous_reactivation"),
        ("adapter", "service.ReactivateAsync(payload,principal,ct)"),
        ("audit_shell", "!Accounts.Lifecycle.IsOpen"),
        ("lifecycle_code", "review.ConfirmAsync(password,confirmation)"),
        ("create_contract", "OrganizationalStatus==1"),
        ("create_review", "ReferenceEquals(person,value)"),
        ("create_tests", "Create_ambiguous_commit_freezes_nonsecret_intent_and_reuses_operation_id"),
        ("create_view", '<PasswordBox x:Name="ConfirmationInput"'),
        ("create_code", "review.ConfirmAsync(password,confirmation)"),
        ("adapter", "new UserAccountManagementService(database).CreateAsync"),
        ("audit_shell", "!Accounts.Create.IsOpen"),
        ("account_tests", "Account_list_cannot_repaint_after_clear_or_session_change"),
        ("adapter", "new UserAccountManagementService(database).ListAsync"),
        ("audit_shell", "Accounts.AttachReader(accountReader, () => _active)"),
        ("audit_template", "vm:NativeAccountsPageViewModel"),
        ("audit_history_contract", "!keys.Add((row.AuditEventId,row.After.Version))"),
        ("audit_history_vm", "AuthorizedActor!=actor"),
        ("audit_history_tests", "History_cannot_repaint_after_close_or_session_change"),
        ("adapter", "new AuditOverlayService(database).QueryAuditPresentationChangesAsync"),
        ("audit_template", "Binding History.Rows"),
        ("audit_edit_contract", "OperationAuditEventId!=AuditEventId"),
        ("audit_edit_review", "_uncertain=true"),
        ("audit_edit_review", "if(!ContextValid() || !ReferenceEquals(Prepared,request) || ct.IsCancellationRequested)"),
        ("audit_edit_review", "dispatched=true;"),
        ("audit_edit_tests", "Audit_confirmation_rechecks_context_after_notification"),
        ("audit_edit_tests", "Audit_cancelled_retry_retains_exact_unverified_intent"),
        ("audit_edit_review", "_backend.HideAuditEntryAsync(_actor!,request,ct)"),
        ("audit_edit_contract", "Hide ? Description==Row.Description"),
        ("adapter", "new AuditOverlayService(database).DeleteAuditPresentationAsync"),
        ("audit_template", "Binding OpenHideCommand"),
        ("audit_edit_tests", "Hide_review_uses_distinct_canonical_action_and_exact_retry"),
        ("audit_shell", "!Audit.Edit.IsOpen"),
        ("audit_edit_tests", "Edit_review_requires_explicit_preview_and_retries_identical_operation"),
        ("adapter", "new AuditOverlayService(database).UpdateAuditPresentationAsync"),
        ("audit_template", "Binding Edit.ConfirmCommand"),
        ("adapter", 'RequiredBoolean(data,"chainValid")'),
        ("audit_template", "Binding Detail.ChainStatus"),
        ("audit_detail_tests", "Detail_clear_during_read_scrubs_all_evidence"),
        ("audit_list", "AuthorizedActor!=actor"),
        ("audit_shell", "Audit.AttachReader(auditReader, () => _active)"),
        ("audit_template", "vm:NativeAuditPageViewModel"),
        ("audit_list_tests", "Audit_list_cannot_repaint_old_results_after_filter_edit"),
        ("audit_contracts", "!ids.Add(row.AuditEventId)"),
        ("audit_tests", "Hidden_audit_entries_require_administration"),
        ("adapter", "new AuditOverlayService(database).QueryAuditLogAsync"),
        ("contracts", "NativePersonnelReportAuditRecord("),
        ("viewmodel", "report.AuditPage != requested.AuditPage"),
        ("viewmodel", "report.MonthlyTotals.Sum(month => month.Count) != report.AttendanceTotal"),
        ("adapter", '["auditPage"] = pages.AuditPage'),
        ("adapter", "await VerifyPersonnelManagerAsync(actor, ct)"),
        ("view", "Binding Report.MonthlyTotals"),
        ("view", "Binding Report.Audit"),
        ("tests", "Logout_discards_late_audit_page_results"),
        ("core", COMMAND),
        ("release", COMMAND),
    ):
        replaced = dict(SOURCE)
        replaced[key] = replaced[key].replace(needle, "FORGED_BY_NEGATIVE_PATH_TEST")
        if not validate(replaced):
            raise SystemExit(f"Missing negative-path enforcement: {key} {needle}")
    for direct in ("settings.OpenBackupReview(picker.FolderName);",
                   "settings.OpenInspection(picker.FileName);"):
        replaced = dict(SOURCE)
        replaced["manual_backup_code"] += "\n" + direct
        if not any("bypass of captured selection" in error for error in validate(replaced)):
            raise SystemExit("Missing direct picker bypass rejection: " + direct)
    print("PASS: original immutable monthly aggregates and paged actor audit evidence")
