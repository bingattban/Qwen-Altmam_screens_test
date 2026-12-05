#!/usr/bin/env python3
"""Fail-closed native WPF dashboard Phase 2 migration contract.

Run before .NET compilation in BOTH Core/Release. Complements the actual C#
unit/integration suites and CI's 69-screen/103-action real production tests.
The canonical Dashboard counts/query semantics stay in existing SQLCipher
DailyMonthlyReadService, not in a new parallel implementation.
"""
import json
from pathlib import Path
from native_theme_contract import check_visual_resources
from xml.etree import ElementTree as ET

ROOT=Path(__file__).resolve().parents[1]
PATHS={
    "theme_light":"src/AlTamam.NativeDesktop/Themes/Light.xaml",
    "theme_dark":"src/AlTamam.NativeDesktop/Themes/Dark.xaml",
    "theme_app":"src/AlTamam.NativeDesktop/App.xaml",
 "view":"src/AlTamam.NativeDesktop/Views/NativeDashboardView.xaml",
 "view_code":"src/AlTamam.NativeDesktop/Views/NativeDashboardView.xaml.cs",
 "probe":"tests/AlTamam.NativeWindowsProbe/Program.cs",
 "templates":"src/AlTamam.NativeDesktop/Views/NativeSectionTemplates.xaml",
 "vm":"src/AlTamam.NativePresentation/DashboardPageViewModel.cs",
 "model":"src/AlTamam.NativePresentation/NativeDashboardContracts.cs",
 "reader":"src/AlTamam.NativeDesktop/Dashboard/NativeSqlCipherDashboardReader.cs",
 "backend":"src/AlTamam.NativeDesktop/Auth/NativeSqlCipherAuthenticationBackend.cs",
 "shell":"src/AlTamam.NativePresentation/NativeShellViewModel.cs",
 "window":"src/AlTamam.NativeDesktop/MainWindow.xaml.cs",
 "tests":"tests/AlTamam.UnitTests/NativeDashboardPhase2Tests.cs",
 "webui":"src/AlTamam.WebUI/assets/js/functional-screens.js",
 "release":".github/workflows/windows-release.yml",
 "matrix":"docs/native-wpf-migration/SCREEN_MIGRATION_MATRIX.json",
}
DATA={key:(ROOT/path).read_text(encoding="utf8") for key,path in PATHS.items()}

def failures(data):
    problems=[]
    def require(key, token):
        if token not in data[key]:
            problems.append(f"Missing required {key} contract: {token}")
    for path in ("view","templates"):
        try: ET.fromstring(data[path])
        except ET.ParseError as ex: problems.append(f"Invalid {path} XAML: {ex}")
    problems.extend(check_visual_resources(data["view"],data["theme_light"],data["theme_dark"],data["theme_app"],(
        ("Foreground","NativeText","#0F2942"),
        ("Background","NativeAccentFill","#0F766E"),
        ("Background","NativeSurface","#FFFFFF"),
        ("Background","NativeSubtle","#F8FAFC"),
        ("BorderBrush","NativeBorder","#CBD5E1"),
    )))
    for phrase in ("التمام اليومي","جميع المواقع","كشف الأفراد","الرقم (ع)",
                   "الاسم","الموقع","الحالة","مسح البحث","تحديث البيانات","السابق","التالي"):
        # 'جميع المواقع' is in strongly typed model rather than XAML.
        require("vm" if phrase=="جميع المواقع" else "view",phrase)
    for token in ("SelectedSiteId","SelectStatusCommand","SearchCommand",
                  "ItemsSource=\"{Binding Rows}\"","OnSiteSelectionChanged"):
        require("view",token)
    for token in ("CustomColumns","RebuildCustomColumns()","PersonnelGrid.Columns.Add"):
        require("view_code",token)
    for token in ("DailyMonthlyReadService(database)","DashboardSummaryAsync(summaryQuery",
                  "DailyRosterAsync(rosterQuery","ListSitesAsync(includeInactive: false",
                  "VerifyLiveSessionAsync().ConfigureAwait(false)",
                  "RoleAuthorizationPolicy.CanPerformStandardOperations",
                  "RequiredArray(roster, \"customColumns\")","RequiredArray(roster, \"items\")"):
        require("reader",token)
    if data["reader"].count("await VerifyLiveSessionAsync().ConfigureAwait(false);") != 2:
        problems.append("Real backend must validate session both before AND after SQLCipher reads")
    for token in ("NativeSqlCipherDashboardReader","CreateDashboardReader()"):
        require("backend",token)
    require("window","_viewModel.AttachDashboardReader(_backend.CreateDashboardReader());")
    for token in ("Dashboard.AttachReader(reader, () => _active)","await Dashboard.RefreshAsync(ct)",
                  "Dashboard.Clear()"):
        require("shell",token)
    for token in ("_requestVersion","_activeRead?.Cancel()","_boundPrincipal",
                  "_currentPrincipal?.Invoke() != principal","ClearSensitivePresentation(",
                  'new("", "إجمالي القوة"', '"الموجود"', '"المحضّرون تلقائياً"',
                  '"نُقلوا اليوم"', 'StatusId == _selectedStatusId'):
        require("vm",token)
    if "new(\"__UNPREPARED__\", \"غير المحضرين\"" in data["vm"]:
        problems.append("Do not invent unprepared primary counter (regression from WebUI)")
    require("templates",'<views:NativeDashboardView />')
    require("view",'IsReadOnly="True"')
    for token in (
        "RequireGrid(dashboardGrid, dashboardHeaders, 5 + vm.Dashboard.CustomColumns.Count, 1);",
        "dashboard grid displays canonical corrected identity",
        "single dashboard page cannot advance",
        "EnterText(dashboardView, \"بحث بالاسم أو الرقم (ع)\", correctedNumber);",
        "ExecuteBoundButton(dashboardView, vm.Dashboard.SearchCommand);",
        "dashboard bound search returns canonical person",
        "vm.Dashboard.Rows.Count == 0 && vm.Dashboard.TotalRows == 0 && dashboardGrid.Items.Count == 0",
        "ExecuteBoundButton(dashboardView, vm.Dashboard.ClearSearchCommand);",
        "dashboard clear search restores canonical row",
        "dashboard search is read-only",
        "(\"SELECT COUNT(*) FROM AttendanceRecords;\", attendanceBeforeSearch)",
        "(\"SELECT COUNT(*) FROM PersonIdentityHistory;\", identityBeforeSearch)",
        "(\"SELECT COUNT(*) FROM Persons;\", personnelBeforeSearch)",
        "NATIVE DASHBOARD SEARCH ACCEPTANCE PASS",
        "dashboard reflects durable revised absence",
        "dashboard counters match durable absence and zero presence",
        "ReferenceEquals(b.Command, dashboardPage.SelectStatusCommand)",
        "dashboardPage.SelectedStatusId == statusId && dashboardPage.Rows.Count == expectedRows",
        "dashboard selected card and independent total force",
        "filtered dashboard shows canonical absence",
        "await FilterDashboardAsync(\"STS-ABSENT\", 1);",
        "await FilterDashboardAsync(\"STS-PRESENT\", 0);",
        "await FilterDashboardAsync(\"\", 1);",
        "dashboard status filtering preserves attendance and audit",
        "NATIVE DASHBOARD STATUS FILTER ACCEPTANCE PASS",
        "dashboard site catalogue includes durable assignment",
        "visible RTL dashboard site picker",
        "sitePicker.SetCurrentValue(ComboBox.IsDropDownOpenProperty, true);",
        "sitePicker.SetCurrentValue(System.Windows.Controls.Primitives.Selector.SelectedValueProperty, selectedSite);",
        "dashboard site filter matches canonical assignment",
        "await SelectDashboardSiteAsync(assignedSite);",
        "dashboard Arabic name search retains site filter",
        "ExecuteBoundButton(statusDashboard, dashboardPage.RefreshCommand);",
        "dashboard refresh preserves site search and absence",
        "clear name search retains selected site",
        "await SelectDashboardSiteAsync(\"\");",
        "dashboard site and name filtering preserves durable records",
        "NATIVE DASHBOARD SITE SEARCH REFRESH ACCEPTANCE PASS",
        "cross-site dashboard offers both durable sites",
        "crossSitePicker.SetCurrentValue(ComboBox.IsDropDownOpenProperty, true);",
        "crossSitePicker.SetCurrentValue(System.Windows.Controls.Primitives.Selector.SelectedValueProperty, selectedSite);",
        "cross-site dashboard force and counters scoped to selected site",
        "cross-site dashboard exact membership excludes other site",
        "await VerifyCrossDashboardSiteAsync(secondSite, new[] { \"923454\" }, 1);",
        "await VerifyCrossDashboardSiteAsync(\"SITE-UNSPECIFIED\", new[] { \"923451\", \"923452\", \"923453\" }, 2);",
        "await VerifyCrossDashboardSiteAsync(\"\", new[] { \"923451\", \"923452\", \"923453\", \"923454\" }, 3);",
        "cross-site dashboard reads preserve durable records",
        "NATIVE DASHBOARD MULTISITE ACCEPTANCE PASS",
        "dashboard pagination first page commands",
        "dashboard pagination first hundred ordered identities and serials",
        "ExecuteBoundButton(pagingView, pagingDashboard.NextPageCommand);",
        "dashboard pagination second page exact boundary without duplicate identities",
        "dashboard pagination last page commands",
        "ExecuteBoundButton(pagingView, pagingDashboard.PreviousPageCommand);",
        "dashboard pagination previous page restores exact identities",
        "EnterText(pagingView, \"بحث بالاسم أو الرقم (ع)\", \"924001\");",
        "dashboard pagination search resets page and preserves independent force",
        "dashboard pagination clear restores full first page",
        "dashboard pagination preserves durable records and audit",
        "NATIVE DASHBOARD PAGINATION ACCEPTANCE PASS",
    ):
        require("probe",token)
    if data["tests"].count("[Fact]") < 7:
        problems.append("Native dashboard security/filters/replay unit test baseline reduced")
    for token in ("GetDashboardSummary","QueryDailyRoster",
                  "const DAILY_PAGE_SIZE=100","المحضّرون تلقائياً"):
        require("webui",token)
    require("release","dotnet publish src/AlTamam.DesktopHost/AlTamam.DesktopHost.csproj")
    routes=json.loads(data["matrix"])["routes"]
    if len(routes)!=69 or any(x["migrationState"]!="not_migrated" or
                               x["functionalParityVerified"] for x in routes):
        problems.append("Do not claim operational route acceptance before real x86/x64 end-to-end parity")
    return problems

if __name__=="__main__":
    problems=failures(DATA)
    if problems: raise SystemExit("NATIVE WPF DASHBOARD PHASE 2 FAIL:\n"+"\n".join(problems))
    for key,token in (
        ("view","{DynamicResource NativeAccentFill}"),
        ("theme_light",'x:Key="NativeAccentFill" Color="#0F766E"'),
        ("theme_dark",'x:Key="NativeAccentFill"'),
        ("theme_app",'Source="Themes/Light.xaml"'),
        ("reader","DailyRosterAsync(rosterQuery"),
        ("reader","ListSitesAsync(includeInactive: false"),
        ("window","_viewModel.AttachDashboardReader(_backend.CreateDashboardReader());"),
        ("shell","Dashboard.Clear()"),
        ("view",'IsReadOnly="True"'),
        ("vm","_boundPrincipal"),
        ("probe","RequireGrid(dashboardGrid, dashboardHeaders, 5 + vm.Dashboard.CustomColumns.Count, 1);"),
        ("probe","dashboard grid displays canonical corrected identity"),
        ("probe","single dashboard page cannot advance"),
        ("probe","EnterText(dashboardView, \"بحث بالاسم أو الرقم (ع)\", correctedNumber);"),
        ("probe","ExecuteBoundButton(dashboardView, vm.Dashboard.SearchCommand);"),
        ("probe","dashboard bound search returns canonical person"),
        ("probe","vm.Dashboard.Rows.Count == 0 && vm.Dashboard.TotalRows == 0 && dashboardGrid.Items.Count == 0"),
        ("probe","ExecuteBoundButton(dashboardView, vm.Dashboard.ClearSearchCommand);"),
        ("probe","dashboard clear search restores canonical row"),
        ("probe","dashboard search is read-only"),
        ("probe","(\"SELECT COUNT(*) FROM AttendanceRecords;\", attendanceBeforeSearch)"),
        ("probe","(\"SELECT COUNT(*) FROM PersonIdentityHistory;\", identityBeforeSearch)"),
        ("probe","(\"SELECT COUNT(*) FROM Persons;\", personnelBeforeSearch)"),
        ("probe","NATIVE DASHBOARD SEARCH ACCEPTANCE PASS"),
        ("probe","dashboard reflects durable revised absence"),
        ("probe","dashboard counters match durable absence and zero presence"),
        ("probe","ReferenceEquals(b.Command, dashboardPage.SelectStatusCommand)"),
        ("probe","dashboardPage.SelectedStatusId == statusId && dashboardPage.Rows.Count == expectedRows"),
        ("probe","dashboard selected card and independent total force"),
        ("probe","filtered dashboard shows canonical absence"),
        ("probe","await FilterDashboardAsync(\"STS-ABSENT\", 1);"),
        ("probe","await FilterDashboardAsync(\"STS-PRESENT\", 0);"),
        ("probe","await FilterDashboardAsync(\"\", 1);"),
        ("probe","dashboard status filtering preserves attendance and audit"),
        ("probe","NATIVE DASHBOARD STATUS FILTER ACCEPTANCE PASS"),
        ("probe","dashboard site catalogue includes durable assignment"),
        ("probe","visible RTL dashboard site picker"),
        ("probe","sitePicker.SetCurrentValue(ComboBox.IsDropDownOpenProperty, true);"),
        ("probe","sitePicker.SetCurrentValue(System.Windows.Controls.Primitives.Selector.SelectedValueProperty, selectedSite);"),
        ("probe","dashboard site filter matches canonical assignment"),
        ("probe","await SelectDashboardSiteAsync(assignedSite);"),
        ("probe","dashboard Arabic name search retains site filter"),
        ("probe","ExecuteBoundButton(statusDashboard, dashboardPage.RefreshCommand);"),
        ("probe","dashboard refresh preserves site search and absence"),
        ("probe","clear name search retains selected site"),
        ("probe","await SelectDashboardSiteAsync(\"\");"),
        ("probe","dashboard site and name filtering preserves durable records"),
        ("probe","NATIVE DASHBOARD SITE SEARCH REFRESH ACCEPTANCE PASS"),
        ("probe","cross-site dashboard offers both durable sites"),
        ("probe","crossSitePicker.SetCurrentValue(ComboBox.IsDropDownOpenProperty, true);"),
        ("probe","crossSitePicker.SetCurrentValue(System.Windows.Controls.Primitives.Selector.SelectedValueProperty, selectedSite);"),
        ("probe","cross-site dashboard force and counters scoped to selected site"),
        ("probe","cross-site dashboard exact membership excludes other site"),
        ("probe","await VerifyCrossDashboardSiteAsync(secondSite, new[] { \"923454\" }, 1);"),
        ("probe","await VerifyCrossDashboardSiteAsync(\"SITE-UNSPECIFIED\", new[] { \"923451\", \"923452\", \"923453\" }, 2);"),
        ("probe","await VerifyCrossDashboardSiteAsync(\"\", new[] { \"923451\", \"923452\", \"923453\", \"923454\" }, 3);"),
        ("probe","cross-site dashboard reads preserve durable records"),
        ("probe","NATIVE DASHBOARD MULTISITE ACCEPTANCE PASS"),
        ("probe","dashboard pagination first page commands"),
        ("probe","dashboard pagination first hundred ordered identities and serials"),
        ("probe","ExecuteBoundButton(pagingView, pagingDashboard.NextPageCommand);"),
        ("probe","dashboard pagination second page exact boundary without duplicate identities"),
        ("probe","dashboard pagination last page commands"),
        ("probe","ExecuteBoundButton(pagingView, pagingDashboard.PreviousPageCommand);"),
        ("probe","dashboard pagination previous page restores exact identities"),
        ("probe","EnterText(pagingView, \"بحث بالاسم أو الرقم (ع)\", \"924001\");"),
        ("probe","dashboard pagination search resets page and preserves independent force"),
        ("probe","dashboard pagination clear restores full first page"),
        ("probe","dashboard pagination preserves durable records and audit"),
        ("probe","NATIVE DASHBOARD PAGINATION ACCEPTANCE PASS"),
        ("release","dotnet publish src/AlTamam.DesktopHost/AlTamam.DesktopHost.csproj"),
    ):
        mut=DATA.copy()
        mut[key]=mut[key].replace(token,"REMOVED_FOR_NEGATIVE_TEST")
        if not failures(mut):
            raise SystemExit("Unsafe dashboard contract mutation passed: "+key+" "+token)
    print("NATIVE DASHBOARD PHASE 2 PASS: real read-only SQLCipher, 100-row filters, RTL palette, live nonce and safe gate")
