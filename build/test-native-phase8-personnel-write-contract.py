#!/usr/bin/env python3
"""Phase 8 native personnel create/edit approvals security contract.

Both Windows pipelines run this first; xUnit tests and real package acceptance
are still mandatory. Refuses regression to direct SQLite, missing canonical
previews, missing manager RBAC, or automatic re-sends after uncertain commits.
"""
from pathlib import Path
from xml.etree import ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
FILES = {
    "contracts": "src/AlTamam.NativePresentation/NativePersonnelMutationContracts.cs",
    "vm": "src/AlTamam.NativePresentation/NativePersonnelMutationViewModel.cs",
    "tests": "tests/AlTamam.UnitTests/NativePersonnelMutationsPhase8Tests.cs",
    "backend": "src/AlTamam.NativeDesktop/Dashboard/NativeSqlCipherDashboardReader.cs",
    "canonical": "src/AlTamam.Application/Bridge/PersonRosterService.cs",
    "custom_policy": "src/AlTamam.Domain/Policies/CustomFieldValuePolicy.cs",
    "custom_writer": "src/AlTamam.Application/Bridge/RosterCustomFieldValueService.cs",
    "custom_sql_tests": "tests/AlTamam.Tests/Bridge/ReviewedCustomFieldValueTests.cs",
    "custom_vm": "src/AlTamam.NativePresentation/NativeCustomFieldValueViewModel.cs",
    "archived": "src/AlTamam.Application/Bridge/ArchivedReturnService.cs",
    "directory": "src/AlTamam.NativePresentation/AdministrationPageViewModel.cs",
    "shell": "src/AlTamam.NativePresentation/NativeShellViewModel.cs",
    "xaml": "src/AlTamam.NativeDesktop/Views/NativePersonnelMutationView.xaml",
    "roster": "src/AlTamam.NativeDesktop/Views/NativePersonnelDirectoryView.xaml",
    "view": "src/AlTamam.NativeDesktop/Views/NativePersonnelMutationView.xaml.cs",
    "core": ".github/workflows/windows-ci.yml",
    "release": ".github/workflows/windows-release.yml",
}
TEXT = {k: (ROOT / path).read_text(encoding="utf-8") for k, path in FILES.items()}


def problems(files):
    errors = []

    def require(key, phrase):
        if phrase not in files[key]:
            errors.append(f"{key}: required Phase8 identity invariant missing: {phrase}")

    for k in ("xaml", "roster"):
        try:
            ET.fromstring(files[k])
        except ET.ParseError as exc:
            errors.append(f"{k}: native WPF XAML invalid: {exc}")

    for token in (
        "INativePersonnelMutationBackend", "NativePersonnelMutationDraft(",
        "NativePersonnelMutationPreview(", "NativePersonnelMutationReceipt(",
        "PreviewAsync(", "CommitAsync(",
    ):
        require("contracts", token)

    for token in (
        "RoleAuthorizationPolicy.CanAccessUsersManagement(actor.Role)",
        "VerifyPersonnelManagerAsync(actor, ct)",
        "new ArchivedReturnService(database)", "PreviewAsync(new JsonObject",
        "new PersonRosterService(database)", "PreviewPersonIdentityUpdateAsync(",
        "CreatePersonAsync(", "UpdatePersonIdentityAsync(",
        '["operationId"] = operationId',
        '["expectedRevision"] = preview.Draft.BaseRevision',
        '["firstRecordedLocalDate"] = preview.EffectiveLocalDate',
        '["actorHint"] = actor.UserId', "ResolveSessionAsync(actor.SessionNonce, ct)",
        "await VerifyPersonnelManagerAsync(actor, ct).ConfigureAwait(false)",
        "RequiredNumber(result, \"revision\")", "new NativePersonnelMutationReceipt(",
        "preview.RequiresIdentityResolution",
    ):
        require("backend", token)

    for token in (
        "MutationIdempotency.StartAsync(", "MutationIdempotency.StoreAsync(",
        "PersonIdentityHistory", "DuplicateServiceNumber",
        "PERSON_IDENTITY_UPDATE", "PERSON_CREATE",
        "archivedNumber", "identityResolutionToken",
    ):
        require("canonical", token)
    for token in ("new JsonObject", '["requiresResolution"]=true',
                  "PreviewOperation"):
        require("archived", token)

    for token in (
        "OpenCreate(", "OpenEdit(", "PreviewAsync(", "ConfirmAsync(",
        "ForceCancel()", "HasUnverifiedCommit", "_writeAttempted",
        "_unverifiedActor = actor", "Guid.NewGuid().ToString(\"N\")",
        "_preview.RequiresIdentityResolution", "IsOriginalContextValid()",
        "ValidatePreview(authoritative, draft)", "receipt.IsCreate",
        "CommittedAndClosed", "CanConfirm",
    ):
        require("vm", token)
    for token in ("interface INativeCustomFieldValueReader", "personId!=expectedPersonId",
                  "revision!=expectedRevision", "!active || organizationalStatus!=1",
                  'StartsWith("FLD-SYS-",StringComparison.OrdinalIgnoreCase)',
                  "fields.Count>64", "Array.AsReadOnly(copy)", "Actor==actor && PersonId==personId && Revision==revision"):
        require("contracts",token)
    custom_read = files["backend"].split("public async Task<NativeCustomFieldValueSnapshot> ReadCustomFieldValuesAsync(",1)[-1].split("public async Task<NativeCustomFieldValueReceipt> CommitCustomFieldValuesAsync(",1)[0]
    ordered = ("using var nativeOperation = operations.Enter();",
               "await VerifyPersonnelManagerAsync(actor,ct)", "ResolveSitesPrincipalAsync(actor,ct)",
               "CreateLinkedTokenSource(ct,principal.SessionRevocation)",
               ".GetPersonSummaryAsync(", "await VerifyPersonnelManagerAsync(actor,lifetime.Token)",
               "lifetime.Token.ThrowIfCancellationRequested();",
               'RequiredArray(data,"customColumns")', 'RequireObject(data["customFields"])',
               "NativeCustomFieldValueSnapshot.Freeze(actor,personId,expectedRevision")
    # Search after the previous match, since cancellation is checked both before and after read.
    cursor=0
    for token in ordered:
        cursor=custom_read.find(token,cursor)
        if cursor<0:
            errors.append("Custom values read admission/evidence missing: "+token)
            break
        cursor+=len(token)
    if any(token in custom_read for token in ("UpdateCustomFieldValuesAsync(", "ExecuteInWriteTransactionAsync(", "new SqliteConnection(")):
        errors.append("Custom value evidence reader must not write.")
    require("backend","INativeCustomFieldValueReader,")
    require("backend","Unexpected custom value identifier.")
    require("tests","Custom_value_evidence_freezes_values_by_stable_id_and_revision")
    require("tests","Custom_value_evidence_rejects_stale_or_invalid_scope")
    for token in ("public static class CustomFieldValuePolicy", "public static bool TryCanonicalize(",
                  "NumberStyles.AllowLeadingSign", "DateOnly.TryParseExact", "result.Length>250"):
        require("custom_policy",token)
    require("custom_writer","CustomFieldValuePolicy.TryCanonicalize(input,kind,out result)")
    require("custom_writer","if(!TryCanonicalize(raw,type,out string normalized))")
    require("custom_writer",'payload?.ContainsKey("reviewedFields")==true')
    require("custom_writer","reviewedFields.Count!=values.Count")
    require("custom_writer",'row["oldValue"]?.GetValue<string>()==prior')
    require("custom_writer",'row["newValue"]?.GetValue<string>()==normalized')
    require("custom_writer",'row["displayOrder"]?.GetValue<int>()==order')
    writer=files["custom_writer"].split("internal static async Task<BridgeResponse> SaveInTransactionAsync(",1)[-1]
    order=("MatchesReviewedField(reviewedFields[fieldId]","UPDATE Persons SET RowVersion=RowVersion+1",
           "INSERT INTO CustomFieldValues", "BridgeAuditWriter.WriteAsync(")
    positions=[writer.find(token) for token in order]
    if min(positions)<0 or positions!=sorted(positions):
        errors.append("Reviewed metadata/value guard must precede all canonical writes.")
    commit=files["backend"].split("public async Task<NativeCustomFieldValueReceipt> CommitCustomFieldValuesAsync(",1)[-1].split("public async Task<NativePersonnelProfile> ReadProfileAsync(",1)[0]
    for token in ("review.Snapshot.Matches(actor", "ResolveSitesPrincipalAsync(actor,ct)",
                  "CreateLinkedTokenSource(ct,principal.SessionRevocation)", '["reviewedFields"]=reviewedFields',
                  ".UpdateCustomFieldValuesAsync(principal,payload,lifetime.Token)", "receipt.Matches(review)"):
        if token not in commit: errors.append("Custom value commit invariant missing: "+token)
    if "new AlTamam.Application.Roster.RosterAuthorizedCommands(database)" not in commit or "services.Time" in commit:
        errors.append("Native custom values must use the public authorized command constructor, not Application-internal Time.")
    require("contracts","interface INativeCustomFieldValueWriter")
    custom_confirm=files["custom_vm"].split("public async Task ConfirmAsync(",1)[-1].split("public void Close()",1)[0]
    order=("Notify();","if(version!=_generation)return;","if(!Current){ForceCancel();return;}",
           "await _reader.ReadCustomFieldValuesAsync(", "review.MatchesCurrent(current,actor)",
           "_attempted=true;", "await _writer.CommitCustomFieldValuesAsync(", "receipt.Matches(review)")
    positions=[custom_confirm.find(token) for token in order]
    if min(positions)<0 or positions!=sorted(positions):
        errors.append("Custom value UI must review fresh evidence before dispatch.")
    for token in ("actor!=_uncertainActor","_uncertainActor=actor;","Fields.Where(f=>f.NewValue!=f.OldValue)"):
        require("custom_vm",token)
    for token in ("CustomValues.Attach(", "CustomValues.ForceCancel();", "!CustomValues.IsOpen", "OpenCustomValuesCommand"):
        require("directory",token)
    require("shell","Administration.CustomValues.ForceCancel();")
    for token in ('Command="{Binding OpenCustomValuesCommand}"','DataContext="{Binding CustomValues}"',
                  'Binding="{Binding NewValue, UpdateSourceTrigger=PropertyChanged}"','ItemsSource="{Binding Changes}"'):
        require("roster",token)
    for token in ("Custom_values_ui_requires_review_and_single_verified_write",
                  "Custom_values_ui_rejects_revoked_confirmation_before_write",
                  "Custom_values_ui_lost_reply_blocks_same_session_replay"):
        require("tests",token)
    require("custom_sql_tests","Changed_review_rejects_entire_batch_before_revision_or_audit")
    require("custom_sql_tests","Reviewed_batch_commits_once_and_legacy_payload_remains_supported")
    for token in ("sealed class NativeCustomFieldValueReview", "snapshot.Matches(liveActor,personId,revision)",
                  "new Dictionary<string,string>(StringComparer.Ordinal)", "input.TryAdd(pair.Key,pair.Value)",
                  "CustomFieldValuePolicy.TryCanonicalize(raw,field.FieldType,out string normalized)",
                  "string.Equals(field.Value,normalized,StringComparison.Ordinal)",
                  "Array.AsReadOnly(changes.ToArray())", "current.Fields.SequenceEqual(Snapshot.Fields)"):
        require("contracts",token)
    for token in ("Custom_value_review_freezes_normalized_old_new_values_and_excludes_noops",
                  "Custom_value_review_rejects_invalid_unknown_or_unchanged_values",
                  "Custom_value_review_rejects_changed_identity_or_catalogue",
                  "Custom_value_review_does_not_accept_a_partially_invalid_batch"):
        require("tests",token)
    require("tests", "Personnel_identity_rechecks_admission_after_notification")
    for method, boundary, ordered in (
        ("PreviewAsync", "public async Task ConfirmAsync(", (
            "Notify();", "if (version != _generation) return;",
            "if (!IsOriginalContextValid()) { ForceCancel(); return; }",
            "if (linked.IsCancellationRequested || CurrentDraft() != draft) return;",
            "await _backend.PreviewAsync(")),
        ("ConfirmAsync", "public void Close()", (
            "Notify();", "if (version != _generation) return;",
            "if (!IsOriginalContextValid()) { ForceCancel(); return; }",
            "if (linked.IsCancellationRequested || !ReferenceEquals(_preview, preview)",
            "_writeAttempted = true;", "await _backend.CommitAsync(")),
    ):
        body = files["vm"].split("public async Task " + method + "(", 1)[-1].split(boundary, 1)[0]
        body = body.split("try\n", 1)[-1]
        positions = [body.find(token) for token in ordered]
        if min(positions) < 0 or positions != sorted(positions):
            errors.append("vm: unsafe " + method + " admission order")

    if "await _backend.CommitAsync(actor, preview, operationId" not in files["vm"]:
        errors.append("Canonical write must use the immutable one-time operationId.")
    if files["vm"].count("await _backend.CommitAsync") != 1:
        errors.append("Identity UI must have exactly one write invocation.")

    for token in (
        "OpenCreateCommand", "OpenEditCommand", "Mutation.AttachBackend(",
        "Mutation.OpenCreate(_sites)", "Mutation.OpenEdit(person)",
        "Mutation.ForceCancel()", "Mutation.CommittedAndClosed",
        "ReferenceEquals(current, row)",
    ):
        require("directory", token)
    for token in ("Administration.Mutation.ForceCancel()", "Administration.Clear();"):
        require("shell", token)
    for token in (
        "Text=\"{Binding FormName", "Text=\"{Binding FormNumber",
        "Text=\"{Binding FormReason", "SelectedValue=\"{Binding FormSiteId",
        "Command=\"{Binding PreviewCommand}",
        "Command=\"{Binding ConfirmCommand}",
        "Visibility=\"{Binding HasPreview",
        "Text=\"{Binding ConfirmationNote",
    ):
        require("xaml", token)
    for token in (
        'IsReadOnly="True"', "Command=\"{Binding OpenCreateCommand}",
        "Command=\"{Binding OpenEditCommand}",
        "NativePersonnelMutationView",
    ):
        require("roster", token)
    require("view", "InitializeComponent()")

    for token in (
        "Missing_actor_and_supervisor_cannot_preview_or_write",
        "Create_requires_real_archive_preview_and_explicit_one_time_confirmation",
        "Archived_identity_collision_and_changed_preview_fields_never_commit",
        "Edit_uses_frozen_real_person_id_revision_reason_and_authoritative_before_after",
        "Replaced_row_and_nonce_logout_cancel_stale_preview_and_display",
        "Ambiguous_commit_error_locks_operation_instead_of_retrying_or_claiming_success",
    ):
        require("tests", token)
    if files["tests"].count("[Fact]") < 6:
        errors.append("Missing test-first personnel create/edit xUnit cases.")

    for key in ("core", "release"):
        require(key, "python build/test-native-phase8-personnel-write-contract.py")
    for token in ("new SqliteConnection(", "ExecuteInWriteTransactionAsync(",
                  "new PersonRosterService(", "new ArchivedReturnService(",
                  "CreatePersonAsync(", "UpdatePersonIdentityAsync("):
        if token in files["vm"] or token in files["xaml"] or token in files["view"]:
            errors.append("WPF layer must not bypass canonical personnel backend: " + token)

    return errors


if __name__ == "__main__":
    errors = problems(TEXT)
    if errors:
        raise SystemExit("PHASE8 PERSONNEL MUTATION FAIL:\n" + "\n".join(errors))
    for key, needle in (
        ("backend", "new ArchivedReturnService(database)"),
        ("backend", "PreviewPersonIdentityUpdateAsync("),
        ("backend", '["operationId"] = operationId'),
        ("backend", "VerifyPersonnelManagerAsync(actor, ct)"),
        ("vm", "HasUnverifiedCommit"),
        ("vm", "if (linked.IsCancellationRequested || CurrentDraft() != draft) return;"),
        ("vm", "if (linked.IsCancellationRequested || !ReferenceEquals(_preview, preview)"),
        ("tests", "Personnel_identity_rechecks_admission_after_notification"),
        ("contracts", "revision!=expectedRevision"),
        ("custom_writer", "CustomFieldValuePolicy.TryCanonicalize(input,kind,out result)"),
        ("custom_writer", "MatchesReviewedField(reviewedFields[fieldId]"),
        ("custom_writer", 'row["oldValue"]?.GetValue<string>()==prior'),
        ("backend", '["reviewedFields"]=reviewedFields'),
        ("backend", "receipt.Matches(review)"),
        ("backend", "new AlTamam.Application.Roster.RosterAuthorizedCommands(database)\n            .UpdateCustomFieldValuesAsync("),
        ("custom_sql_tests", "Changed_review_rejects_entire_batch_before_revision_or_audit"),
        ("custom_vm", "review.MatchesCurrent(current,actor)"),
        ("custom_vm", "actor!=_uncertainActor"),
        ("directory", "CustomValues.Attach("),
        ("shell", "Administration.CustomValues.ForceCancel();"),
        ("roster", 'ItemsSource="{Binding Changes}"'),
        ("custom_policy", "DateOnly.TryParseExact"),
        ("contracts", "CustomFieldValuePolicy.TryCanonicalize(raw,field.FieldType,out string normalized)"),
        ("contracts", "current.Fields.SequenceEqual(Snapshot.Fields)"),
        ("contracts", "Array.AsReadOnly(changes.ToArray())"),
        ("tests", "Custom_value_review_rejects_changed_identity_or_catalogue"),
        ("contracts", "Array.AsReadOnly(copy)"),
        ("backend", "NativeCustomFieldValueSnapshot.Freeze(actor,personId,expectedRevision"),
        ("backend", "Unexpected custom value identifier."),
        ("tests", "Custom_value_evidence_rejects_stale_or_invalid_scope"),
        ("vm", "_unverifiedActor = actor"),
        ("vm", "ValidatePreview(authoritative, draft)"),
        ("directory", "Mutation.ForceCancel()"),
        ("xaml", 'Command="{Binding ConfirmCommand}"'),
        ("tests", "Ambiguous_commit_error_locks_operation_instead_of_retrying_or_claiming_success"),
        ("core", "python build/test-native-phase8-personnel-write-contract.py"),
        ("release", "python build/test-native-phase8-personnel-write-contract.py"),
    ):
        modified = TEXT.copy()
        modified[key] = modified[key].replace(needle, "REMOVED_BY_NEGATIVE_REGRESSION")
        if not problems(modified):
            raise SystemExit(f"Unsafe Phase8 identity mutation removal passed: {key}:{needle}")
    print("PHASE8 PERSONNEL WRITE PASS: actor+nonce, canonical preview, one-write idempotency, archive guard, Core+Release")
