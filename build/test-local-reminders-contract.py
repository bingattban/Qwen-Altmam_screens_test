#!/usr/bin/env python3
"""Independent, offline contract for optional force reminders (no SQLCipher writes)."""
from pathlib import Path
import re
import json
import subprocess
import unittest

ROOT = Path(__file__).resolve().parents[1]
HOST = ROOT / "src/AlTamam.DesktopHost"
UI = ROOT / "src/AlTamam.WebUI"


class ReminderContract(unittest.TestCase):
    def test_file_is_independent_from_sqlcipher_and_audit(self):
        source = (HOST / "Reminders/LocalReminderService.cs").read_text(encoding="utf-8")
        self.assertIn('Path.Combine(AppDataLayout.DataRoot, "Reminders", "reminders.json")', source)
        self.assertIn("File.Move(temp, _path, true)", source)
        self.assertNotIn("AlTamamDbContext", source)
        self.assertNotIn("AuditEvents", source)
        self.assertNotIn("AppSettings", source)
        self.assertIn("ResolveSessionAsync", (HOST / "Bridge/DesktopBridgeGateway.cs").read_text(encoding="utf-8"))
        self.assertIn("IsAllowedOrigin", source)

    def test_missed_silent_and_live_bell_with_five_minute_snooze(self):
        source = (HOST / "Reminders/LocalReminderService.cs").read_text(encoding="utf-8")
        self.assertIn("due < _startedLocal", source)
        self.assertIn("AddMinutes(5)", source)
        self.assertIn("SystemSounds.Exclamation.Play()", source)
        self.assertIn("Delivered = true", source)
        self.assertIn("Completed = true", source)

    def test_auth_and_role_visibility_without_new_main_section_or_route(self):
        admin = (UI / "assets/js/admin-settings.js").read_text(encoding="utf-8")
        app = (UI / "assets/js/altamam-app.js").read_text(encoding="utf-8")
        self.assertIn('["reminders","التنبيهات"]', admin)
        self.assertIn('screen==="reminders"', admin)
        self.assertNotIn('reminders:"', app)
        self.assertIn("GeneralAdministration", (HOST / "Reminders/LocalReminderService.cs").read_text(encoding="utf-8"))
        self.assertIn("OrdinaryAdministration", (HOST / "Reminders/LocalReminderService.cs").read_text(encoding="utf-8"))
        self.assertIn("Supervisor", (HOST / "Reminders/LocalReminderService.cs").read_text(encoding="utf-8"))
        self.assertIn("window.AltamamReminders?.start()", (UI / "assets/js/functional-screens.js").read_text(encoding="utf-8"))
        self.assertIn("window.AltamamReminders?.stop()", (UI / "assets/js/functional-screens.js").read_text(encoding="utf-8"))

    def test_unacknowledged_due_alerts_survive_page_navigation(self):
        source = (HOST / "Reminders/LocalReminderService.cs").read_text(encoding="utf-8")
        module = (UI / "assets/js/screen-module.js").read_text(encoding="utf-8")
        self.assertIn("item.Delivered || due < _startedLocal", source)
        self.assertIn('new URL("reminders.js"', module)
        self.assertIn("window.AltamamReminders.start()", module)
        self.assertIn("GetCurrentSession", module)

    def test_redirecting_standalone_screen_must_not_load_reminders(self):
        # Redirect-only pages already hand off to the canonical main window.
        # Starting an extra script/stylesheet and authentication poll before
        # location.replace causes redundant I/O on the 69-route Windows E2E.
        # True standalone pages must continue to load and display reminders.
        module = (UI / "assets/js/screen-module.js").read_text(encoding="utf-8")
        self.assertIn("window.__altamamRedirectToMain = true;", module)
        self.assertIn("if (window.__altamamRedirectToMain) return;", module)
        self.assertIn('window.location.replace(relative.split("#")[0]', module)
        self.assertIn('new URL("reminders.js",source)', module)

    def test_native_catalogue_reuses_original_read_only_service_and_exact_session(self):
        native = ROOT / "src/AlTamam.NativeDesktop"
        project = (native / "AlTamam.NativeDesktop.csproj").read_text(encoding="utf-8")
        source = (HOST / "Reminders/LocalReminderService.cs").read_text(encoding="utf-8")
        backend = (native / "Auth/NativeSqlCipherAuthenticationBackend.cs").read_text(encoding="utf-8")
        contract = (ROOT / "src/AlTamam.NativePresentation/NativeReminderReadContracts.cs").read_text(encoding="utf-8")
        self.assertIn('../AlTamam.DesktopHost/Reminders/LocalReminderService.cs',project)
        read = source.split("ReadNativeCatalogueAsync(",1)[1].split("private async Task SaveAsync(",1)[0]
        for token in ("Authorized(principal)", "principal.SessionRevocation", "_gate.WaitAsync",
                      "ReadAsync(linked.Token)", "linked.Token.ThrowIfCancellationRequested()", "_gate.Release()"):
            self.assertIn(token,read)
        for token in ("SaveAsync(", "Delivered = true", "SystemSounds", "ExecuteAsync("):
            self.assertNotIn(token,read)
        method = backend.split("public async Task<NativeReminderCatalogue> ReadRemindersAsync(",1)[1].split("public async Task<NativeReminderCatalogue> CommitReminderAsync(",1)[0]
        def valid(text):
            tokens = ("_operations.Enter()", "_services.ResolveSessionAsync(actor.SessionNonce,ct)",
                      "principal.SessionNonce!=actor.SessionNonce", "principal.SessionRevocation",
                      "_reminders.ReadNativeCatalogueAsync(principal,linked.Token)",
                      "_services.ResolveSessionAsync(actor.SessionNonce,linked.Token)",
                      "current.SessionNonce!=actor.SessionNonce", "linked.Token.ThrowIfCancellationRequested()",
                      "NativeReminderCatalogue.Freeze(actor")
            positions = [text.find(token) for token in tokens]
            return min(positions)>=0 and positions==sorted(positions)
        self.assertTrue(valid(method))
        for token in ("_operations.Enter()", "principal.SessionRevocation", "current.SessionNonce!=actor.SessionNonce",
                      "NativeReminderCatalogue.Freeze(actor"):
            self.assertFalse(valid(method.replace(token,"REMOVED")))
        self.assertIn("Array.AsReadOnly(copy)",contract)
        self.assertIn("items.Count>200",contract)

    def test_reviewed_native_crud_reuses_single_gated_writer(self):
        source=(HOST / "Reminders/LocalReminderService.cs").read_text(encoding="utf-8")
        backend=(ROOT / "src/AlTamam.NativeDesktop/Auth/NativeSqlCipherAuthenticationBackend.cs").read_text(encoding="utf-8")
        contract=(ROOT / "src/AlTamam.NativePresentation/NativeReminderReadContracts.cs").read_text(encoding="utf-8")
        tests=(ROOT / "tests/AlTamam.UnitTests/NativeReminderReadPhase12Tests.cs").read_text(encoding="utf-8")
        body=source.split("private async Task<object> ExecuteAsync(",1)[1]
        def ordered(text):
            tokens=("_gate.WaitAsync(ct)", "ReadAsync(ct)", "if(reviewed &&",
                    "!MatchesReminder(existing,expected)", 'if (command == "upsert")',
                    "ct.ThrowIfCancellationRequested();", "await SaveAsync(data, ct)", "onSaved?.Invoke")
            # poll has its own save, so check the mutation tail after the reviewed guard
            cursor=0
            for token in tokens:
                cursor=text.find(token,cursor)
                if cursor<0:return False
                cursor+=len(token)
            return True
        self.assertTrue(ordered(body))
        for token in ("!MatchesReminder(existing,expected)", "onSaved?.Invoke"):
            self.assertFalse(ordered(body.replace(token,"REMOVED")))
        self.assertIn("current.Completed==expected.Completed",source)
        self.assertIn("principal.SessionRevocation",source)
        self.assertIn("cancellationToken.ThrowIfCancellationRequested();",source)
        self.assertIn("CommitNativeReviewAsync(principal",backend)
        self.assertIn("review.MatchesReceipt(saved,actor)",backend)
        self.assertIn("ReferenceEquals(item,previous)",contract)
        self.assertIn("Reviewed_reminder_checks_exact_saved_receipt",tests)

    def test_native_management_requires_explicit_review_and_scrubs_session(self):
        vm=(ROOT / "src/AlTamam.NativePresentation/NativeReminderManagementViewModel.cs").read_text(encoding="utf-8")
        shell=(ROOT / "src/AlTamam.NativePresentation/NativeShellViewModel.cs").read_text(encoding="utf-8")
        xaml=(ROOT / "src/AlTamam.NativeDesktop/MainWindow.xaml").read_text(encoding="utf-8")
        body=vm.split("public async Task ConfirmAsync(",1)[1].split("public void Clear()",1)[0]
        tokens=("Notify();","if(version!=_generation)return;","if(!Current){Clear();return;}",
                "linked.IsCancellationRequested || !ReferenceEquals(_review,review)",
                "_attempted=true;","await _writer.CommitReminderAsync(","review.MatchesReceipt(saved,actor)")
        positions=[body.find(t) for t in tokens]
        self.assertGreaterEqual(min(positions),0)
        self.assertEqual(positions,sorted(positions))
        self.assertIn("actor!=_uncertainActor",vm)
        self.assertIn("Reminders.Clear();",shell)
        navigation=shell.split("private bool CanNavigate(NativeScreen screen)",1)[1].split("public async Task InitializeAuthenticationAsync(",1)[0]
        def valid_navigation(text):
            return ("IsAuthenticated && _pages.ContainsKey(screen) && !Reminders.IsOpen &&" in text
                    and "_active is { } identity && RoleAuthorizationPolicy.CanPerformStandardOperations(identity.Role)" in text)
        self.assertTrue(valid_navigation(navigation))
        for token in ("IsAuthenticated &&", "_pages.ContainsKey(screen) &&", "!Reminders.IsOpen &&",
                      "RoleAuthorizationPolicy.CanPerformStandardOperations(identity.Role)"):
            self.assertFalse(valid_navigation(navigation.replace(token,"REMOVED")))
        self.assertIn('Command="{Binding Reminders.OpenCommand}"',xaml)
        self.assertIn('Command="{Binding ConfirmCommand}"',xaml)
        self.assertIn('Text="{Binding ReviewText}"',xaml)

    def test_native_due_delivery_uses_shared_poll_and_reviewed_acknowledgement(self):
        source=(HOST / "Reminders/LocalReminderService.cs").read_text(encoding="utf-8")
        backend=(ROOT / "src/AlTamam.NativeDesktop/Auth/NativeSqlCipherAuthenticationBackend.cs").read_text(encoding="utf-8")
        vm=(ROOT / "src/AlTamam.NativePresentation/NativeReminderDeliveryViewModel.cs").read_text(encoding="utf-8")
        host=(ROOT / "src/AlTamam.NativeDesktop/MainWindow.xaml.cs").read_text(encoding="utf-8")
        shell=(ROOT / "src/AlTamam.NativePresentation/NativeShellViewModel.cs").read_text(encoding="utf-8")
        xaml=(ROOT / "src/AlTamam.NativeDesktop/MainWindow.xaml").read_text(encoding="utf-8")
        for token in ('ExecuteAsync("poll"', 'onDue:items=>due=items', 'command is ("dismiss" or "snooze")',
                      "reviewedDue>DateTime.Now", "onDue?.Invoke(Array.AsReadOnly(dueEvidence))"):
            self.assertIn(token,source)
        for token in ("_reminders.PollNativeAsync(principal,linked.Token)",
                      "_reminders.AcknowledgeNativeAsync(principal,expected,snooze,linked.Token)",
                      "NativeReminderInbox.MatchesAcknowledgement"):
            self.assertIn(token,backend)
        body=vm.split("public async Task AcknowledgeAsync(",1)[1].split("public void Clear()",1)[0]
        def valid(text):
            tokens=("Notify();","if(version!=_generation)return;","if(!Current){Clear();return;}",
                    "!Allowed || linked.IsCancellationRequested || !ReferenceEquals(CurrentNotice,notice)",
                    "dispatched=true;","await _backend.AcknowledgeReminderAsync(")
            positions=[text.find(t) for t in tokens]
            return min(positions)>=0 and positions==sorted(positions)
        self.assertTrue(valid(body))
        for token in ("!Allowed || linked.IsCancellationRequested", "dispatched=true;", "if(!Current){Clear();return;}"):
            self.assertFalse(valid(body.replace(token,"REMOVED")))
        self.assertIn("ReminderDelivery.Clear();",shell)
        self.assertIn("_reminderTimer.Stop();",host)
        self.assertIn("ReminderDelivery.PollAsync()",host)
        self.assertIn('Command="{Binding SnoozeCommand}"',xaml)
        self.assertIn('Command="{Binding DismissCommand}"',xaml)

    def test_native_conflict_is_proven_prewrite_and_not_unknown_receipt(self):
        source=(HOST / "Reminders/LocalReminderService.cs").read_text(encoding="utf-8")
        backend=(ROOT / "src/AlTamam.NativeDesktop/Auth/NativeSqlCipherAuthenticationBackend.cs").read_text(encoding="utf-8")
        management=(ROOT / "src/AlTamam.NativePresentation/NativeReminderManagementViewModel.cs").read_text(encoding="utf-8")
        delivery=(ROOT / "src/AlTamam.NativePresentation/NativeReminderDeliveryViewModel.cs").read_text(encoding="utf-8")
        xaml=(ROOT / "src/AlTamam.NativeDesktop/MainWindow.xaml").read_text(encoding="utf-8")
        mutation=source.split('GetText(payload, "id", out var id);',1)[1]
        before,sep,after=mutation.partition("await SaveAsync(data, ct)")
        self.assertTrue(sep)
        self.assertIn('RejectReviewed(reviewed,"ConflictStale"',before)
        self.assertIn('RejectReviewed(reviewed,"ValidationError"',before)
        self.assertIn('RejectReviewed(reviewed,"Capacity"',before)
        self.assertNotIn("RejectReviewed(",after)
        self.assertIn("if(reviewed)throw new ReviewedRejection(code);",source)
        self.assertIn("return Error(message);",source)
        self.assertEqual(backend.count("catch(AlTamam.DesktopHost.Reminders.LocalReminderService.ReviewedRejection rejection)"),2)
        self.assertEqual(backend.count("throw new NativeReminderRejectedException(rejection.Code);"),2)
        def valid(text):
            return ("catch(NativeReminderRejectedException rejected) when(_attempted)" in text
                    and "_attempted=false;_catalogue=null;_selected=null;_review=null;" in text
                    and "_uncertainActor=actor;" in text)
        self.assertTrue(valid(management))
        for token in ("when(_attempted)", "_attempted=false;_catalogue=null;_selected=null;_review=null;", "_uncertainActor=actor;"):
            self.assertFalse(valid(management.replace(token,"REMOVED")))
        self.assertIn("catch(NativeReminderRejectedException rejected) when(dispatched)",delivery)
        self.assertIn("HasStatus=>HasNotice",delivery)
        self.assertIn('Visibility="{Binding HasStatus,Converter={StaticResource ReminderVisible}}"',xaml)

    def test_phase12_source_review_closes_all_routes_without_production_switch(self):
        docs=ROOT / "docs/native-wpf-migration"
        manifest=json.loads((UI / "screen-manifest.json").read_text(encoding="utf-8"))
        review=json.loads((docs / "PHASE12_ROUTE_REVIEW.json").read_text(encoding="utf-8"))
        matrix=json.loads((docs / "SCREEN_MIGRATION_MATRIX.json").read_text(encoding="utf-8"))
        def keys(rows):
            return {(r["screenId"],r["routeKey"]) for r in rows}
        def valid(candidate,physical):
            rows=candidate["routes"]
            legacy=physical["routes"]
            return (len(rows)==len(legacy)==len(manifest["screens"])==69
                    and len(keys(rows))==69 and keys(rows)==keys(legacy)==keys(manifest["screens"])
                    and candidate["productionSwitchAllowed"] is False
                    and all(r["reviewStatus"]=="candidate" and r["functionalParityVerified"] is False
                            and r["evidence"] for r in rows)
                    and all(r["migrationState"]=="not_migrated" and r["functionalParityVerified"] is False for r in legacy))
        self.assertTrue(valid(review,matrix))
        for field,value in (("productionSwitchAllowed",True),):
            altered=dict(review);altered[field]=value
            self.assertFalse(valid(altered,matrix))
        for field,value in (("reviewStatus","partial"),("functionalParityVerified",True),("evidence",[]),("routeKey","WrongRoute")):
            altered=json.loads(json.dumps(review));altered["routes"][-1][field]=value
            self.assertFalse(valid(altered,matrix))
        physical=json.loads(json.dumps(matrix));physical["routes"][0]["migrationState"]="migrated"
        self.assertFalse(valid(review,physical))
        # Evidence paths must exist in the checkout; this is not physical route acceptance.
        for row in review["routes"]:
            for evidence in row["evidence"]:
                with self.subTest(screen=row["screenId"],evidence=evidence):
                    self.assertTrue((ROOT / evidence).is_file(),evidence)

    def test_shared_conflict_contract_keeps_feature_owned_safety(self):
        legacy=(UI / "assets/js/bridge-client.js").read_text(encoding="utf-8")
        for code in ("SessionExpired","Unauthorized","ValidationError","MissingData","ConflictStale"):
            self.assertIn('err.errorCode === "'+code+'"',legacy)
        present=ROOT / "src/AlTamam.NativePresentation"
        contracts={
            "NativeShellViewModel.cs":("Matches(prior, live)","Reminders.Clear();","ReminderDelivery.Clear();",
                                       "RoleAuthorizationPolicy.CanPerformStandardOperations(identity.Role)"),
            "NativeAttendanceReviewViewModel.cs":("_unverifiedCommit = true;","!_unverifiedCommit","إعادة التأكيد ستستخدم نفس معرف العملية"),
            "NativePersonnelMutationViewModel.cs":("_unverifiedActor = actor;","!_writeAttempted","IsOriginalContextValid()"),
            "NativeAuditEditReview.cs":("catch(NativeAuditEditStaleException) when(dispatched)","NeedsReload=true; Prepared=null; _uncertain=false;"),
            "NativeBackupInspectionReview.cs":("Evidence=null; Comparison=null;","ReferenceEquals(Comparison,intent.Comparison)"),
            "NativeCustomFieldValueViewModel.cs":("review.MatchesCurrent(current,actor)","_uncertainActor=actor;"),
            "NativeReminderManagementViewModel.cs":("catch(NativeReminderRejectedException rejected) when(_attempted)","_uncertainActor=actor;"),
            "NativeReminderDeliveryViewModel.cs":("catch(NativeReminderRejectedException rejected) when(dispatched)","HasStatus=>HasNotice"),
        }
        for name,tokens in contracts.items():
            source=(present / name).read_text(encoding="utf-8")
            for token in tokens:
                with self.subTest(file=name,condition=token):
                    self.assertIn(token,source)

    def test_browser_module_is_syntax_checked_and_top_right(self):
        path = UI / "assets/js/reminders.js"
        js = path.read_text(encoding="utf-8")
        test = subprocess.run(["node", "--check", str(path)], capture_output=True,
                              timeout=20, check=False)
        self.assertEqual(test.returncode, 0, test.stderr.decode("utf-8", errors="replace"))
        self.assertIn("تأجيل 5 دقائق", js)
        self.assertIn("إيقاف", js)
        self.assertIn("reminder-toast", js)
        self.assertIn("reminderToasts", js)
        css = (UI / "assets/css/reminders.css").read_text(encoding="utf-8")
        self.assertIn("right: 18px", css)
        self.assertIn("position: fixed", css)
        index = (UI / "index.html").read_text(encoding="utf-8")
        self.assertIn("assets/js/reminders.js", index)
        self.assertIn("assets/css/reminders.css", index)


if __name__ == "__main__":
    unittest.main(verbosity=2)
