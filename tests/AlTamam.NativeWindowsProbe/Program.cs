using System.IO;
using System.IO.Compression;
using System.Xml.Linq;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Globalization;
using System.Windows.Threading;
using AlTamam.Application.Bridge;
using AlTamam.Application.Scheduling;
using AlTamam.Contracts.Bridge;
using AlTamam.Domain.Enums;
using AlTamam.Infrastructure.Persistence;
using AlTamam.NativeDesktop.Dashboard;
using AlTamam.NativeDesktop.Views;
using AlTamam.NativePresentation;

namespace AlTamam.NativeWindowsProbe;

// Test executable only; no production startup, key store, scheduler, data root
// or command-line authentication bypass. Every run owns a fresh encrypted DB.
internal static class Program
{
    [STAThread]
    public static int Main()
    {
        var app = new System.Windows.Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Startup += async (_, startup) =>
        {
            int exitCode = 1;
            try
            {
                if (startup.Args.SequenceEqual(new[] { "--bulk" }, StringComparer.Ordinal))
                {
                    await RunBulkAsync(app);
                    Console.WriteLine("NATIVE BULK PROBE PASS: group selection, atomic attendance and durable logout");
                }
                else if (startup.Args.SequenceEqual(new[] { "--movements" }, StringComparer.Ordinal))
                {
                    await RunBulkAsync(app, movementsOnly: true);
                    Console.WriteLine("NATIVE MOVEMENTS PROBE PASS: independent encrypted movement history and durable logout");
                }
                else if (startup.Args.SequenceEqual(new[] { "--site-commits" }, StringComparer.Ordinal))
                {
                    await RunBulkAsync(app, siteCommitsOnly: true);
                    Console.WriteLine("NATIVE SITE COMMITS PROBE PASS: independent encrypted site history and durable logout");
                }
                else if (startup.Args.SequenceEqual(new[] { "--account-lifecycle" }, StringComparer.Ordinal))
                {
                    await RunBulkAsync(app, accountLifecycleOnly: true);
                    Console.WriteLine("NATIVE ACCOUNT LIFECYCLE PROBE PASS: explicit deactivate reactivate and durable login");
                }
                else if (startup.Args.SequenceEqual(new[] { "--account-password" }, StringComparer.Ordinal))
                {
                    await RunBulkAsync(app, accountPasswordOnly: true);
                    Console.WriteLine("NATIVE ACCOUNT PASSWORD PROBE PASS: credential rotation and identity preservation");
                }
                else if (startup.Args.SequenceEqual(new[] { "--account-roles" }, StringComparer.Ordinal))
                {
                    await RunBulkAsync(app, accountRolesOnly: true);
                    Console.WriteLine("NATIVE ACCOUNT ROLES PROBE PASS: constrained creation and durable logout");
                }
                else if (startup.Args.SequenceEqual(new[] { "--account-commit" }, StringComparer.Ordinal))
                {
                    await RunBulkAsync(app, accountReviewOnly: true, accountCommit: true);
                    Console.WriteLine("NATIVE ACCOUNT COMMIT PROBE PASS: real credentials role denial and durable logout");
                }
                else if (startup.Args.SequenceEqual(new[] { "--account-review" }, StringComparer.Ordinal))
                {
                    await RunBulkAsync(app, accountReviewOnly: true);
                    Console.WriteLine("NATIVE ACCOUNT REVIEW PROBE PASS: founder protection and durable logout");
                }
                else if (startup.Args.SequenceEqual(new[] { "--roster-export-cancel" }, StringComparer.Ordinal))
                {
                    await RunBulkAsync(app, rosterExportRoute: true, rosterExportCancel: true);
                    Console.WriteLine("NATIVE ROSTER EXPORT CANCEL PROBE PASS: rollback no-clobber and durable logout");
                }
                else if (startup.Args.SequenceEqual(new[] { "--roster-export-route" }, StringComparer.Ordinal))
                {
                    await RunBulkAsync(app, rosterExportRoute: true);
                    Console.WriteLine("NATIVE ROSTER EXPORT ROUTE PROBE PASS: scoped workbook and durable logout");
                }
                else if (startup.Args.SequenceEqual(new[] { "--import-issues-export" }, StringComparer.Ordinal))
                {
                    await RunBulkAsync(app, importPreviewOnly: true, importCommit: true, importIssuesExport: true);
                    Console.WriteLine("NATIVE IMPORT ISSUES EXPORT PROBE PASS: saved evidence workbook and durable logout");
                }
                else if (startup.Args.SequenceEqual(new[] { "--import-commit" }, StringComparer.Ordinal))
                {
                    await RunBulkAsync(app, importPreviewOnly: true, importCommit: true);
                    Console.WriteLine("NATIVE IMPORT COMMIT PROBE PASS: encrypted additive commit history and durable logout");
                }
                else if (startup.Args.SequenceEqual(new[] { "--import-preview" }, StringComparer.Ordinal))
                {
                    await RunBulkAsync(app, importPreviewOnly: true);
                    Console.WriteLine("NATIVE IMPORT PREVIEW PROBE PASS: encrypted additive review and durable logout");
                }
                else if (startup.Args.SequenceEqual(new[] { "--populated-roster-commits" }, StringComparer.Ordinal))
                {
                    await RunBulkAsync(app, rosterCommitsOnly: true, populatedRoster: true);
                    Console.WriteLine("NATIVE POPULATED ROSTER PROBE PASS: preserved values and durable logout");
                }
                else if (startup.Args.SequenceEqual(new[] { "--roster-commits" }, StringComparer.Ordinal))
                {
                    await RunBulkAsync(app, rosterCommitsOnly: true);
                    Console.WriteLine("NATIVE ROSTER COMMITS PROBE PASS: independent encrypted roster layout and durable logout");
                }
                else if (startup.Args.SequenceEqual(new[] { "--archive-roles" }, StringComparer.Ordinal))
                {
                    await RunBulkAsync(app, archiveRolesOnly: true);
                    Console.WriteLine("NATIVE ARCHIVE ROLES PROBE PASS: independent encrypted archive and role boundaries");
                }
                else if (startup.Args.SequenceEqual(new[] { "--external-batch" }, StringComparer.Ordinal))
                {
                    await RunBulkAsync(app, externalBatchOnly: true);
                    Console.WriteLine("NATIVE EXTERNAL BATCH PROBE PASS: independent encrypted transfer and account lifecycle");
                }
                else if (startup.Args.SequenceEqual(new[] { "--bulk-all" }, StringComparer.Ordinal))
                {
                    // Optional connected end-to-end regression, never a substitute
                    // for either mandatory CI partition.
                    await RunBulkAsync(app, combined: true);
                    Console.WriteLine("NATIVE COMBINED BULK PROBE PASS: reports and movements in one fixture");
                }
                else if (startup.Args.SequenceEqual(new[] { "--return" }, StringComparer.Ordinal))
                {
                    await RunArchivedReturnAsync(app);
                    Console.WriteLine("NATIVE RETURN PROBE PASS: original identity and historical records");
                }
                else if (startup.Args.SequenceEqual(new[] { "--export-crash" }, StringComparer.Ordinal))
                {
                    await ExportCrashProbe.RunAsync();
                }
                else if (startup.Args.SequenceEqual(new[] { "--export-crash-individual" }, StringComparer.Ordinal))
                {
                    await ExportCrashProbe.RunFixtureAsync(groupHolder:false);
                }
                else if (startup.Args.SequenceEqual(new[] { "--export-crash-group" }, StringComparer.Ordinal))
                {
                    await ExportCrashProbe.RunFixtureAsync(groupHolder:true);
                }
                else if (startup.Args.SequenceEqual(new[] { "--export-crash-child-writing" }, StringComparer.Ordinal))
                {
                    await ExportCrashProbe.RunChildAsync("writing");
                }
                else if (startup.Args.SequenceEqual(new[] { "--export-crash-child-published" }, StringComparer.Ordinal))
                {
                    await ExportCrashProbe.RunChildAsync("published");
                }
                else if (startup.Args.SequenceEqual(new[] { "--export-crash-child-group-writing" }, StringComparer.Ordinal))
                {
                    await ExportCrashProbe.RunChildAsync("group-writing");
                }
                else if (startup.Args.SequenceEqual(new[] { "--export-crash-child-group-published" }, StringComparer.Ordinal))
                {
                    await ExportCrashProbe.RunChildAsync("group-published");
                }
                else if (startup.Args.SequenceEqual(new[] { "--export-mixed-lease" }, StringComparer.Ordinal))
                {
                    await ExportCrashProbe.RunMixedLeaseAsync();
                }
                else if (startup.Args.SequenceEqual(new[] { "--export-mixed-lease-child" }, StringComparer.Ordinal))
                {
                    await ExportCrashProbe.RunChildAsync("mixed-lease");
                }
                else if (startup.Args.SequenceEqual(new[] { "--export-mixed-audited" }, StringComparer.Ordinal))
                {
                    await ExportCrashProbe.RunMixedAuditedAsync();
                }
                else if (startup.Args.SequenceEqual(new[] { "--export-mixed-audited-reverse" }, StringComparer.Ordinal))
                {
                    await ExportCrashProbe.RunMixedAuditedReverseAsync();
                }
                else if (startup.Args.SequenceEqual(new[] { "--export-fat32-storage" }, StringComparer.Ordinal))
                {
                    await ExportCrashProbe.RunFat32StorageAsync();
                }
                else if (startup.Args.SequenceEqual(new[] { "--export-readonly-ntfs-storage" }, StringComparer.Ordinal))
                {
                    await ExportCrashProbe.RunReadOnlyNtfsStorageAsync();
                }
                else if (startup.Args.Length == 0)
                {
                    await RunAsync(app);
                    Console.WriteLine("NATIVE WINDOWS PROBE PASS: real WPF login, canonical SQLCipher dashboard and durable logout");
                }
                else throw new ArgumentException("Unknown native probe scenario.");
                exitCode = 0;
            }
            catch (Exception ex)
            {
                // Synthetic fixture only; still avoid logging credentials or nonce.
                string code = ex is BridgeProtocolException bridge ? " [" + bridge.ErrorCode + "]" : "";
                Console.Error.WriteLine("NATIVE WINDOWS PROBE FAIL: " + ex.GetType().Name + code + " " + ex.Message);
            }
            finally { app.Shutdown(exitCode); }
        };
        return app.Run();
    }

    private static void Require(bool condition, string stage)
    {
        if (!condition) throw new InvalidOperationException(stage);
    }

    private static async Task WaitForAsync(Func<bool> condition,
        [System.Runtime.CompilerServices.CallerLineNumber] int line = 0)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        try
        {
            while (!condition())
                await Task.Delay(25, timeout.Token);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        }
        catch (OperationCanceledException) when (timeout.IsCancellationRequested)
        {
            throw new TimeoutException($"Native probe condition timed out at Program.cs:{line}");
        }
    }

    private static void TraceStage(string stage)
    {
        Console.WriteLine($"NATIVE PROBE STAGE: {DateTimeOffset.UtcNow:O} {stage}");
        Console.Out.Flush();
    }

    // The probe invokes WPF commands directly, not MainWindow's physical
    // mouse/keyboard handlers. Model explicit operator actions here, never
    // renew on a timer, during a background wait, or after logout.
    private static async Task RecordProbeOperatorActionAsync(NativeShellViewModel vm, string stage)
    {
        Require(vm.IsAuthenticated, "no authenticated operator before " + stage);
        await vm.RecordGenuineUserActivityAsync();
        Require(vm.IsAuthenticated && vm.IsReady, "operator session expired or invalid before " + stage);
        TraceStage("operator activity verified: " + stage);
    }

    private static T? FindVisual<T>(DependencyObject root) where T : DependencyObject
    {
        if (root is T match) return match;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var found = FindVisual<T>(VisualTreeHelper.GetChild(root, i));
            if (found is not null) return found;
        }
        return null;
    }

    private static void RequireGrid(DataGrid grid, IReadOnlyList<string> fixedHeaders, int expectedColumns, int expectedRows = 0)
    {
        Require(grid.IsLoaded && grid.IsVisible && grid.IsReadOnly && !grid.CanUserAddRows &&
            !grid.CanUserDeleteRows && !grid.AutoGenerateColumns, "read-only native roster grid");
        Require(grid.Columns.Count == expectedColumns, "exact native roster column count");
        Require(grid.Columns.Take(fixedHeaders.Count).Select(column => column.Header?.ToString())
            .SequenceEqual(fixedHeaders), "fixed roster column labels and order");
        Require(grid.Items.Count == expectedRows, "native grid must display exactly the canonical fixture rows");
    }

    private static async Task ProbeAttendanceAsync(Window window, NativeShellViewModel vm)
    {
        // Exercise the same implicit DataTemplates and CurrentPage binding
        // as MainWindow, not manually chosen substitute attendance controls.
        var presenter = new ContentControl { DataContext = vm };
        presenter.SetBinding(ContentControl.ContentProperty, new Binding(nameof(NativeShellViewModel.CurrentPage))
        { Mode = BindingMode.OneWay });
        window.Content = presenter;
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

        Require(vm.NavigateCommand.CanExecute(NativeScreen.DailyAttendance), "daily navigation available");
        vm.NavigateCommand.Execute(NativeScreen.DailyAttendance);
        await WaitForAsync(() => vm.DailyAttendance.IsDataConnected && !vm.DailyAttendance.IsLoading &&
            FindVisual<NativeDailyAttendanceView>(presenter) is { IsLoaded: true, IsVisible: true });
        Require(ReferenceEquals(presenter.Content, vm.DailyAttendance), "daily template follows navigation");
        var daily = FindVisual<NativeDailyAttendanceView>(presenter)!;
        var dailyGrid = (DataGrid)daily.FindName("DailyGrid");
        RequireGrid(dailyGrid, new[] { "الرقم", "الرقم (ع)", "الرتبة", "الاسم", "الموقع", "الحالة" },
            6 + vm.DailyAttendance.CustomColumns.Count);
        Require(vm.DailyAttendance.TotalRows == 0 && vm.DailyAttendance.Rows.Count == 0, "daily SQLCipher empty roster");
        Require(!vm.DailyAttendance.Review.IsOpen && !vm.DailyAttendance.Drafts.IsOpen, "no implicit daily mutation review");
        Console.WriteLine("NATIVE PROBE CHECKPOINT: daily attendance navigation, template and SQLCipher roster verified");

        Require(vm.NavigateCommand.CanExecute(NativeScreen.MonthlyAttendance), "monthly navigation available");
        vm.NavigateCommand.Execute(NativeScreen.MonthlyAttendance);
        await WaitForAsync(() => vm.MonthlyAttendance.IsDataConnected && !vm.MonthlyAttendance.IsLoading &&
            FindVisual<NativeMonthlyAttendanceView>(presenter) is { IsLoaded: true, IsVisible: true });
        Require(ReferenceEquals(presenter.Content, vm.MonthlyAttendance), "monthly template follows navigation");
        var monthly = FindVisual<NativeMonthlyAttendanceView>(presenter)!;
        var monthlyGrid = (DataGrid)monthly.FindName("MonthlyGrid");
        Require(DateTime.TryParseExact(vm.MonthlyAttendance.SelectedPeriod + "-01", "yyyy-MM-dd",
            CultureInfo.InvariantCulture, DateTimeStyles.None, out var period), "canonical monthly period");
        int days = DateTime.DaysInMonth(period.Year, period.Month);
        Require(vm.MonthlyAttendance.Days.SequenceEqual(Enumerable.Range(1, days)), "exact calendar sequence");
        RequireGrid(monthlyGrid, new[] { "الرقم", "الرقم (ع)", "الرتبة", "الاسم", "الموقع" },
            5 + days + vm.MonthlyAttendance.CustomColumns.Count);
        Require(monthlyGrid.Columns.Skip(5).Take(days).Select(column => column.Header?.ToString())
            .SequenceEqual(Enumerable.Range(1, days).Select(day => day.ToString("00"))), "rendered calendar day headers");
        Require(vm.MonthlyAttendance.TotalRows == 0 && vm.MonthlyAttendance.Rows.Count == 0, "monthly SQLCipher empty roster");
        Require(!vm.MonthlyAttendance.Correction.IsOpen && !vm.MonthlyAttendance.RangeCorrection.IsOpen,
            "no implicit monthly correction review");
        Console.WriteLine("NATIVE PROBE CHECKPOINT: monthly attendance navigation, template and calendar verified");
    }

    private static DataGrid? FindNamedGrid(DependencyObject root, string automationName)
    {
        if (root is DataGrid grid &&
            System.Windows.Automation.AutomationProperties.GetName(grid) == automationName)
            return grid;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var found = FindNamedGrid(VisualTreeHelper.GetChild(root, i), automationName);
            if (found is not null) return found;
        }
        return null;
    }

    private static async Task ProbeAdministrationAsync(Window window, NativeShellViewModel vm)
    {
        var presenter = (ContentControl)window.Content;
        Require(vm.NavigateCommand.CanExecute(NativeScreen.Administration), "administration navigation available");
        vm.NavigateCommand.Execute(NativeScreen.Administration);
        await WaitForAsync(() => vm.Administration.IsDataConnected && !vm.Administration.IsLoading &&
            FindVisual<NativePersonnelDirectoryView>(presenter) is { IsLoaded: true, IsVisible: true });
        Require(ReferenceEquals(presenter.Content, vm.Administration), "administration template follows navigation");
        var directory = FindVisual<NativePersonnelDirectoryView>(presenter)!;
        var personnelGrid = (DataGrid)directory.FindName("PersonnelGrid");
        RequireGrid(personnelGrid, new[] { "الرقم", "الرقم (ع)", "الرتبة", "الاسم", "الموقع", "الحالة" },
            6 + vm.Administration.CustomColumns.Count);
        Require(vm.Administration.TotalRows == 0 && vm.Administration.Rows.Count == 0,
            "canonical empty personnel directory");
        Require(vm.Administration.CanLeaveForHistoricalReview, "no implicit personnel mutation review");
        Console.WriteLine("NATIVE PROBE CHECKPOINT: administration personnel directory verified");

        const string accountGridName = "كشف حسابات المستخدمين للقراءة فقط";
        Require(vm.NavigateCommand.CanExecute(NativeScreen.Accounts), "founder accounts navigation available");
        vm.NavigateCommand.Execute(NativeScreen.Accounts);
        await WaitForAsync(() => vm.Accounts.IsDataConnected && !vm.Accounts.IsLoading &&
            FindNamedGrid(presenter, accountGridName) is { IsLoaded: true, IsVisible: true });
        Require(ReferenceEquals(presenter.Content, vm.Accounts), "accounts template follows navigation");
        var accountGrid = FindNamedGrid(presenter, accountGridName)!;
        Require(vm.Accounts.Total == 1 && vm.Accounts.Rows.Count == 1 &&
            vm.Accounts.Rows[0].Username == vm.Username, "canonical founder account row");
        RequireGrid(accountGrid, new[] { "الرقم", "اسم المستخدم", "الاسم", "الرقم (ع)", "الصلاحية", "الحالة",
            "صلاحية الإدارة", "أنشئ بواسطة", "تاريخ الإنشاء UTC", "إدارة الحساب" }, 10, 1);
        Require(ReferenceEquals(accountGrid.Items[0], vm.Accounts.Rows[0]), "displayed account is canonical row");
        Require(!vm.Accounts.Create.IsOpen && !vm.Accounts.Lifecycle.IsOpen, "no implicit account mutation review");
        Console.WriteLine("NATIVE PROBE CHECKPOINT: founder accounts template and canonical row verified");

        const string auditGridName = "كشف سجل العمليات للقراءة فقط";
        Require(vm.NavigateCommand.CanExecute(NativeScreen.AuditLog), "audit navigation available");
        vm.NavigateCommand.Execute(NativeScreen.AuditLog);
        await WaitForAsync(() => vm.Audit.IsDataConnected && !vm.Audit.IsLoading &&
            FindNamedGrid(presenter, auditGridName) is { IsLoaded: true, IsVisible: true });
        Require(ReferenceEquals(presenter.Content, vm.Audit), "audit template follows navigation");
        vm.Audit.Operation = "AUTH_LOGIN_SUCCESS";
        await vm.Audit.SearchAsync();
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        var auditGrid = FindNamedGrid(presenter, auditGridName)!;
        Require(vm.Audit.IsDataConnected && vm.Audit.Total == 1 && vm.Audit.Rows.Count == 1,
            "canonical filtered login audit row");
        RequireGrid(auditGrid, new[] { "الرقم", "العملية", "المنفذ", "المستهدف", "الوصف",
            "تاريخ التنفيذ UTC", "النتيجة", "مخفي", "التفاصيل" }, 9, 1);
        Require(ReferenceEquals(auditGrid.Items[0], vm.Audit.Rows[0]), "displayed audit is canonical row");
        Require(!vm.Audit.Edit.IsOpen && !vm.Audit.History.IsOpen && !vm.Audit.IsDetailOpen,
            "no implicit audit mutation or detail review");
        Require(!vm.Accounts.IsDataConnected && vm.Accounts.Rows.Count == 0, "leaving accounts clears account rows");
        Console.WriteLine("NATIVE PROBE CHECKPOINT: audit template and canonical login event verified");
    }

    private static async Task ProbeAuditDetailAcceptanceAsync(Window window, NativeShellViewModel vm, AlTamamDbContext db)
    {
        var presenter = (ContentControl)window.Content;
        var audit = vm.Audit;
        var grid = FindNamedGrid(presenter, "كشف سجل العمليات للقراءة فقط")!;
        var row = audit.Rows.Single();
        long auditsBefore = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;");
        long receiptsBefore = await CountAsync(db, "SELECT COUNT(*) FROM MutationReceipts;");
        long overlaysBefore = await CountAsync(db, "SELECT COUNT(*) FROM AuditLogPresentationEdits;");
        async Task OpenCurrentDetailAsync()
        {
            var current = audit.Rows.Single();
            grid.ScrollIntoView(current, grid.Columns.Last());
            grid.UpdateLayout();
            await WaitForAsync(() => FindVisible<Button>(grid, b =>
                ReferenceEquals(b.Command, audit.OpenDetailCommand) &&
                ReferenceEquals(b.CommandParameter, current)) is { IsEnabled: true });
            ExecuteBoundButton(grid, audit.OpenDetailCommand);
            await WaitForAsync(() => audit.IsDetailOpen && !audit.IsDetailLoading && audit.Detail is not null);
            Require(ReferenceEquals(audit.DetailRow, current) &&
                audit.Detail!.AuditEventId == current.AuditEventId && audit.Detail.ChainValid == true &&
                string.IsNullOrWhiteSpace(audit.DetailError),
                "audit detail exact canonical row and verified chain");
            using var connection = db.CreateOpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT EventHash FROM AuditEvents WHERE AuditEventId=$id;";
            command.Parameters.AddWithValue("$id", current.AuditEventId);
            var durableHash = await command.ExecuteScalarAsync();
            Require(durableHash is string hash && hash.Length == 64 && audit.Detail!.EventHash == hash,
                "audit detail independently matches encrypted original event hash");
            var hashField = FindVisible<TextBox>(presenter, t =>
                t.GetBindingExpression(TextBox.TextProperty)?.ParentBinding.Path.Path == "Detail.EventHash");
            Require(hashField is { IsReadOnly: true } && hashField.Text == audit.Detail!.EventHash &&
                !audit.Edit.IsOpen && !audit.History.IsOpen,
                "audit detail hash is visible read-only without implicit mutation");
        }
        await OpenCurrentDetailAsync();
        ExecuteBoundButton(presenter, audit.CloseDetailCommand);
        Require(!audit.IsDetailOpen && audit.Detail is null && audit.DetailRow is null &&
            !audit.CloseDetailCommand.CanExecute(null), "audit detail explicit close scrubs evidence");
        await OpenCurrentDetailAsync();
        EnterText(presenter, "بحث عام في سجل العمليات", "probe-no-such-audit-12l1");
        Require(!audit.IsDataConnected && audit.Rows.Count == 0 && audit.Detail is null &&
            !audit.IsDetailOpen && !audit.OpenDetailCommand.CanExecute(row),
            "audit filter edit invalidates old detail and stale row command");
        ExecuteBoundButton(presenter, audit.SearchCommand);
        await WaitForAsync(() => audit.IsDataConnected && !audit.IsLoading);
        Require(audit.Total == 0 && audit.Rows.Count == 0 && grid.Items.Count == 0 &&
            !audit.OpenDetailCommand.CanExecute(row), "audit unmatched filter returns canonical empty grid");
        EnterText(presenter, "بحث عام في سجل العمليات", "");
        ExecuteBoundButton(presenter, audit.SearchCommand);
        await WaitForAsync(() => audit.IsDataConnected && !audit.IsLoading && audit.Rows.Count == 1);
        Require(audit.Rows.Single().AuditEventId == row.AuditEventId &&
            !audit.OpenDetailCommand.CanExecute(row), "audit refreshed identity denies stale row instance");
        await OpenCurrentDetailAsync();
        Require(await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;") == auditsBefore &&
            await CountAsync(db, "SELECT COUNT(*) FROM MutationReceipts;") == receiptsBefore &&
            await CountAsync(db, "SELECT COUNT(*) FROM AuditLogPresentationEdits;") == overlaysBefore,
            "audit detail and filter operations preserve original evidence and overlays");
        Console.WriteLine("NATIVE AUDIT DETAIL ACCEPTANCE PASS");
    }

    private static async Task ProbeAuditDescriptionAcceptanceAsync(Window window, NativeShellViewModel vm, AlTamamDbContext db)
    {
        var presenter = (ContentControl)window.Content;
        var audit = vm.Audit;
        Require(vm.NavigateCommand.CanExecute(NativeScreen.AuditLog), "audit edit founder navigation authorized");
        vm.NavigateCommand.Execute(NativeScreen.AuditLog);
        await WaitForAsync(() => audit.IsDataConnected && !audit.IsLoading &&
            FindNamedGrid(presenter, "كشف سجل العمليات للقراءة فقط") is { IsLoaded: true, IsVisible: true });
        EnterText(presenter, "رمز العملية", "AUTH_LOGIN_SUCCESS");
        ExecuteBoundButton(presenter, audit.SearchCommand);
        await WaitForAsync(() => audit.IsDataConnected && !audit.IsLoading && audit.Rows.Count == 1);
        var grid = FindNamedGrid(presenter, "كشف سجل العمليات للقراءة فقط")!;
        async Task OpenDetailAsync()
        {
            var current = audit.Rows.Single();
            grid.ScrollIntoView(current, grid.Columns.Last());
            grid.UpdateLayout();
            await WaitForAsync(() => FindVisible<Button>(grid, b =>
                ReferenceEquals(b.Command, audit.OpenDetailCommand) &&
                ReferenceEquals(b.CommandParameter, current)) is { IsEnabled: true });
            ExecuteBoundButton(grid, audit.OpenDetailCommand);
            await WaitForAsync(() => audit.IsDetailOpen && !audit.IsDetailLoading && audit.Detail is not null);
            Require(audit.Detail!.ChainValid && audit.Detail.AuditEventId == current.AuditEventId,
                "audit edit canonical detail verified");
        }
        await OpenDetailAsync();
        var original = audit.Rows.Single();
        var detail = audit.Detail!;
        string originalHash = detail.EventHash;
        string raw = detail.RawDescription;
        long audits = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;");
        long overlays = await CountAsync(db, "SELECT COUNT(*) FROM AuditLogPresentationEdits;");
        long receipts = await CountAsync(db, "SELECT COUNT(*) FROM MutationReceipts;");
        var edit = audit.Edit;
        const string description = "وصف عرض اختباري دون تغيير الدليل الأصلي";
        const string reason = "سبب تعديل موثق للاختبار";
        async Task OpenReviewAsync()
        {
            await WaitForAsync(() => audit.CanOpenEdit &&
                FindVisible<Button>(presenter, b => ReferenceEquals(b.Command, audit.OpenEditCommand)) is { IsEnabled: true });
            ExecuteBoundButton(presenter, audit.OpenEditCommand);
            await WaitForAsync(() => edit.IsOpen && FindVisible<TextBox>(presenter, t =>
                t.GetBindingExpression(TextBox.TextProperty)?.ParentBinding.Path.Path == "Edit.Description") is { IsEnabled: true });
            Require(!edit.IsHide && edit.Description == original.Description && !edit.CanConfirm &&
                !audit.CanQuery && !vm.NavigateCommand.CanExecute(NativeScreen.Settings),
                "audit edit explicit review locks navigation and search");
        }
        void SetField(string path, string value)
        {
            var field = FindVisible<TextBox>(presenter, t =>
                t.GetBindingExpression(TextBox.TextProperty)?.ParentBinding.Path.Path == path);
            Require(field is { IsEnabled: true, IsReadOnly: false }, "audit edit realized input " + path);
            field!.SetCurrentValue(TextBox.TextProperty, value);
            field.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
        }
        async Task RequireUnchangedAsync()
        {
            Require(await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;") == audits &&
                await CountAsync(db, "SELECT COUNT(*) FROM AuditLogPresentationEdits;") == overlays &&
                await CountAsync(db, "SELECT COUNT(*) FROM MutationReceipts;") == receipts,
                "audit edit preview and cancellation preserve durable evidence");
        }
        await OpenReviewAsync();
        SetField("Edit.Description", description);
        ExecuteBoundButton(presenter, edit.PreviewCommand);
        Require(!edit.HasPreview && !edit.CanConfirm && !string.IsNullOrWhiteSpace(edit.Error),
            "audit edit missing reason rejects preview");
        SetField("Edit.Reason", reason);
        ExecuteBoundButton(presenter, edit.PreviewCommand);
        Require(edit.Prepared is { } prepared && prepared.Description == description &&
            prepared.Reason == reason && prepared.Row.AuditEventId == original.AuditEventId &&
            edit.CanConfirm && edit.Receipt is null, "audit edit exact explicit preview");
        SetField("Edit.Reason", reason + " معدل");
        Require(!edit.HasPreview && !edit.CanConfirm, "audit edit changed reason revokes approval");
        ExecuteBoundButton(presenter, edit.PreviewCommand);
        Require(edit.CanConfirm, "audit edit renewed preview required");
        await RequireUnchangedAsync();
        ExecuteBoundButton(presenter, audit.CloseEditCommand);
        await WaitForAsync(() => !edit.IsOpen);
        Require(edit.Prepared is null && edit.Receipt is null && audit.IsDetailOpen,
            "audit edit canceled review clears intent");
        await RequireUnchangedAsync();

        await OpenReviewAsync();
        SetField("Edit.Description", description);
        SetField("Edit.Reason", reason);
        ExecuteBoundButton(presenter, edit.PreviewCommand);
        await WaitForAsync(() => edit.CanConfirm &&
            FindVisible<Button>(presenter, b => ReferenceEquals(b.Command, edit.ConfirmCommand)) is { IsEnabled: true });
        var submit = FindVisible<Button>(presenter, b => ReferenceEquals(b.Command, edit.ConfirmCommand))!;
        // This WPF button uses ICommand, not a Click event handler. Raising the
        // routed event alone does not invoke ButtonBase.OnClick's command dispatch.
        Require(ReferenceEquals(submit.Command, edit.ConfirmCommand) &&
            submit.Command.CanExecute(submit.CommandParameter), "audit edit actual bound confirmation enabled");
        ExecuteBoundButton(presenter, edit.ConfirmCommand);
        await WaitForAsync(() => !edit.IsBusy);
        Require(edit.Receipt is not null && !edit.HasUnverifiedCommit && !edit.NeedsReload,
            "audit edit confirmation must return verified receipt: " + edit.Error);
        var receipt = edit.Receipt!;
        Require(receipt.AuditEventId == original.AuditEventId && receipt.RawEvidenceUntouched &&
            receipt.Before.Description == original.Description &&
            receipt.Before.Version == original.OverlayVersion &&
            receipt.After.Description == description && receipt.After.Version == original.OverlayVersion + 1 &&
            !receipt.After.IsTombstoned && !edit.HasUnverifiedCommit && !edit.CanConfirm && edit.Prepared is null,
            "audit edit canonical receipt preserves raw evidence");
        Require(!edit.ConfirmCommand.CanExecute(submit.CommandParameter),
            "audit edit duplicate confirmation disabled after receipt");
        edit.ConfirmCommand.Execute(submit.CommandParameter);
        Require(await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;") == audits + 1 &&
            await CountAsync(db, "SELECT COUNT(*) FROM AuditLogPresentationEdits;") == overlays + 1 &&
            await CountAsync(db, "SELECT COUNT(*) FROM MutationReceipts;") == receipts + 1,
            "audit edit exactly one overlay audit and receipt");
        using (var connection = db.CreateOpenConnection())
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT EventHash FROM AuditEvents WHERE AuditEventId=$id;";
            command.Parameters.AddWithValue("$id", original.AuditEventId);
            Require((await command.ExecuteScalarAsync()) as string == originalHash,
                "audit edit independent SQLCipher hash unchanged");
            command.CommandText = "SELECT COUNT(*) FROM AuditEvents WHERE AuditEventId=$id;";
            command.Parameters["$id"].Value = receipt.OperationAuditEventId;
            Require(Convert.ToInt64(await command.ExecuteScalarAsync()) == 1,
                "audit edit independent operation evidence exists");
        }
        ExecuteBoundButton(presenter, audit.CloseEditCommand);
        await WaitForAsync(() => !edit.IsOpen && audit.IsDataConnected && !audit.IsLoading &&
            audit.Rows.Count == 1 && audit.Rows.Single().OverlayVersion == original.OverlayVersion + 1);
        var updated = audit.Rows.Single();
        Require(updated.AuditEventId == original.AuditEventId && updated.Description == description &&
            !updated.IsTombstoned && !audit.OpenDetailCommand.CanExecute(original) &&
            edit.Prepared is null && edit.Receipt is null,
            "audit edit refreshed display rejects stale row");
        await OpenDetailAsync();
        Require(audit.Detail!.EventHash == originalHash && audit.Detail.RawDescription == raw &&
            audit.Detail.ChainValid, "audit edit original description hash and chain preserved");
        Console.WriteLine("NATIVE AUDIT DESCRIPTION ACCEPTANCE PASS");

        // Continue with the same real event and edited overlay; never delete raw evidence.
        const string hideReason = "إخفاء اختباري مع حفظ السجل الأصلي";
        Require(audit.CanOpenHide && audit.Detail is not null,
            "audit hide available only for verified visible event");
        ExecuteBoundButton(presenter, audit.OpenHideCommand);
        await WaitForAsync(() => edit.IsOpen && edit.IsHide &&
            FindVisible<TextBox>(presenter, t =>
                t.GetBindingExpression(TextBox.TextProperty)?.ParentBinding.Path.Path == "Edit.Reason") is { IsEnabled: true });
        Require(!edit.ShowDescriptionEditor && !edit.CanConfirm &&
            FindVisible<TextBox>(presenter, t =>
                t.GetBindingExpression(TextBox.TextProperty)?.ParentBinding.Path.Path == "Edit.Description") is null,
            "audit hide cannot change description or bypass reason");
        ExecuteBoundButton(presenter, edit.PreviewCommand);
        Require(!edit.HasPreview && !edit.CanConfirm && !string.IsNullOrWhiteSpace(edit.Error),
            "audit hide missing reason rejects preview");
        SetField("Edit.Reason", hideReason);
        ExecuteBoundButton(presenter, edit.PreviewCommand);
        Require(edit.Prepared is { Hide: true } hideRequest &&
            hideRequest.Row.AuditEventId == updated.AuditEventId &&
            hideRequest.Description == description && hideRequest.Reason == hideReason && edit.CanConfirm,
            "audit hide exact reviewed overlay and mandatory reason");
        ExecuteBoundButton(presenter, audit.CloseEditCommand);
        await WaitForAsync(() => !edit.IsOpen);
        Require(edit.Prepared is null && edit.Receipt is null && audit.IsDetailOpen &&
            await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;") == audits + 1 &&
            await CountAsync(db, "SELECT COUNT(*) FROM AuditLogPresentationEdits;") == overlays + 1 &&
            await CountAsync(db, "SELECT COUNT(*) FROM MutationReceipts;") == receipts + 1,
            "audit hide cancellation preserves edited overlay and evidence");
        ExecuteBoundButton(presenter, audit.OpenHideCommand);
        await WaitForAsync(() => edit.IsOpen && edit.IsHide);
        SetField("Edit.Reason", hideReason);
        ExecuteBoundButton(presenter, edit.PreviewCommand);
        await WaitForAsync(() => edit.CanConfirm &&
            FindVisible<Button>(presenter, b => ReferenceEquals(b.Command, edit.ConfirmCommand)) is { IsEnabled: true });
        ExecuteBoundButton(presenter, edit.ConfirmCommand);
        await WaitForAsync(() => !edit.IsBusy);
        Require(edit.Receipt is not null && !edit.HasUnverifiedCommit && !edit.NeedsReload,
            "audit hide confirmation must return verified receipt: " + edit.Error);
        var hiddenReceipt = edit.Receipt!;
        Require(hiddenReceipt.AuditEventId == original.AuditEventId && hiddenReceipt.RawEvidenceUntouched &&
            hiddenReceipt.Before.Version == updated.OverlayVersion && !hiddenReceipt.Before.IsTombstoned &&
            hiddenReceipt.After.Version == updated.OverlayVersion + 1 && hiddenReceipt.After.IsTombstoned &&
            hiddenReceipt.Before.Description == description && hiddenReceipt.After.Description == description &&
            !edit.CanConfirm && edit.Prepared is null,
            "audit hide verified receipt changes visibility only");
        edit.ConfirmCommand.Execute(null);
        Require(await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;") == audits + 2 &&
            await CountAsync(db, "SELECT COUNT(*) FROM AuditLogPresentationEdits;") == overlays + 2 &&
            await CountAsync(db, "SELECT COUNT(*) FROM MutationReceipts;") == receipts + 2,
            "audit hide exactly one additional overlay audit and receipt");
        ExecuteBoundButton(presenter, audit.CloseEditCommand);
        await WaitForAsync(() => !edit.IsOpen && audit.IsDataConnected && !audit.IsLoading);
        Require(audit.Rows.Count == 0 && audit.Total == 0 && !audit.IsDetailOpen &&
            !audit.OpenDetailCommand.CanExecute(updated), "audit hide ordinary list excludes hidden event");
        var hiddenFilter = FindVisible<CheckBox>(presenter, b => Equals(b.Content, "إظهار القيود المخفية"));
        Require(hiddenFilter is { IsEnabled: true } && audit.CanIncludeTombstoned,
            "audit hide founder explicit hidden filter available");
        hiddenFilter!.SetCurrentValue(CheckBox.IsCheckedProperty, true);
        hiddenFilter.GetBindingExpression(CheckBox.IsCheckedProperty)!.UpdateSource();
        ExecuteBoundButton(presenter, audit.SearchCommand);
        await WaitForAsync(() => audit.IsDataConnected && !audit.IsLoading && audit.Rows.Count == 1);
        var hidden = audit.Rows.Single();
        Require(hidden.AuditEventId == original.AuditEventId && hidden.IsTombstoned &&
            hidden.OverlayVersion == updated.OverlayVersion + 1 && hidden.Description == description,
            "audit hide explicit filter reveals retained identity and description");
        await OpenDetailAsync();
        Require(audit.Detail!.EventHash == originalHash && audit.Detail.RawDescription == raw &&
            audit.Detail.ChainValid && !audit.CanOpenEdit && !audit.CanOpenHide,
            "audit hide original evidence verified and further mutations denied");
        ExecuteBoundButton(presenter, audit.OpenEntryHistoryCommand);
        var history = audit.History;
        await WaitForAsync(() => history.IsOpen && !history.IsLoading);
        Require(string.IsNullOrWhiteSpace(history.Error) && history.Rows.Count == 2 &&
            history.ScopeLabel.Contains(original.AuditEventId, StringComparison.Ordinal),
            "audit history exact scoped two-version archive");
        var editVersion = history.Rows.Single(x => x.After.Version == updated.OverlayVersion);
        var hideVersion = history.Rows.Single(x => x.After.Version == hidden.OverlayVersion);
        Require(editVersion.AuditEventId == original.AuditEventId && hideVersion.AuditEventId == original.AuditEventId &&
            editVersion.RawDescription == raw && hideVersion.RawDescription == raw &&
            editVersion.Before.Description == original.Description && editVersion.After.Description == description &&
            editVersion.Reason == reason && !editVersion.After.IsTombstoned &&
            hideVersion.Before == editVersion.After && hideVersion.After.IsTombstoned &&
            hideVersion.After.Description == description && hideVersion.Reason == hideReason &&
            hideVersion.CorrectedDescription is null && !history.NextCommand.CanExecute(null) &&
            !history.PreviousCommand.CanExecute(null),
            "audit history original edit and hide evidence preserved in sequence");
        var historyGrid = FindVisible<DataGrid>(presenter, g => ReferenceEquals(g.ItemsSource, history.Rows));
        Require(historyGrid is { IsReadOnly: true, CanUserAddRows: false, CanUserDeleteRows: false } &&
            historyGrid.Items.Count == 2 && historyGrid.Columns.Count == 13,
            "audit history real read-only archive grid");
        ExecuteBoundButton(presenter, history.CloseCommand);
        Require(!history.IsOpen && history.Rows.Count == 0 && !history.RefreshCommand.CanExecute(null) &&
            audit.IsDetailOpen, "audit history close clears archive without changing event");
        Require(await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;") == audits + 2 &&
            await CountAsync(db, "SELECT COUNT(*) FROM AuditLogPresentationEdits;") == overlays + 2 &&
            await CountAsync(db, "SELECT COUNT(*) FROM MutationReceipts;") == receipts + 2,
            "audit history read and close preserve all durable evidence");
        Console.WriteLine("NATIVE AUDIT HIDE HISTORY ACCEPTANCE PASS");
    }

    private static T? FindVisible<T>(DependencyObject root, Func<T, bool> predicate) where T : FrameworkElement
    {
        if (root is T element && element.IsLoaded && element.IsVisible && predicate(element))
            return element;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var found = FindVisible(VisualTreeHelper.GetChild(root, i), predicate);
            if (found is not null) return found;
        }
        return null;
    }

    private static async Task ProbeReportsAndSettingsAsync(Window window, NativeShellViewModel vm)
    {
        var presenter = (ContentControl)window.Content;
        // Match MainWindow's ancestor-window command bindings.
        window.DataContext = vm;
        Require(vm.NavigateCommand.CanExecute(NativeScreen.Reports), "reports navigation available");
        vm.NavigateCommand.Execute(NativeScreen.Reports);
        await WaitForAsync(() => ReferenceEquals(presenter.Content, vm.Reports) &&
            FindVisible<Button>(presenter, b => ReferenceEquals(b.Command, vm.Reports.OpenPersonnelReportsCommand)) is not null);
        var personnel = FindVisible<Button>(presenter, b => ReferenceEquals(b.Command, vm.Reports.OpenPersonnelReportsCommand))!;
        var monthly = FindVisible<Button>(presenter, b => ReferenceEquals(b.Command, vm.Reports.OpenMonthlyReportsCommand));
        var groupEntry = FindVisible<Button>(presenter, b => ReferenceEquals(b.Command, vm.OpenGroupReportEntryCommand));
        Require(personnel.IsEnabled && monthly is { IsEnabled: true }, "founder report destinations enabled");
        Require(groupEntry is { IsEnabled: true } &&
            !vm.Administration.GroupReport.IsOpen && !vm.MonthlyAttendance.Excel.IsOpen,
            "native reports direct group entry is bound without implicit report or export");
        Require(personnel.Command.CanExecute(personnel.CommandParameter), "personnel report command available");
        personnel.Command.Execute(personnel.CommandParameter);
        await WaitForAsync(() => ReferenceEquals(presenter.Content, vm.Administration) &&
            vm.Administration.IsDataConnected && !vm.Administration.IsLoading &&
            FindVisual<NativePersonnelDirectoryView>(presenter) is { IsLoaded: true, IsVisible: true });

        Require(!vm.OpenGroupReportEntryCommand.CanExecute(null), "group entry denied outside reports");
        vm.NavigateCommand.Execute(NativeScreen.Reports);
        await WaitForAsync(() => ReferenceEquals(presenter.Content, vm.Reports) &&
            FindVisible<Button>(presenter, b => ReferenceEquals(b.Command, vm.Reports.OpenMonthlyReportsCommand)) is not null);
        monthly = FindVisible<Button>(presenter, b => ReferenceEquals(b.Command, vm.Reports.OpenMonthlyReportsCommand))!;
        Require(monthly.IsEnabled && monthly.Command.CanExecute(monthly.CommandParameter), "monthly report command available");
        monthly.Command.Execute(monthly.CommandParameter);
        await WaitForAsync(() => ReferenceEquals(presenter.Content, vm.MonthlyAttendance) &&
            vm.MonthlyAttendance.IsDataConnected && !vm.MonthlyAttendance.IsLoading &&
            FindVisual<NativeMonthlyAttendanceView>(presenter) is { IsLoaded: true, IsVisible: true });
        Require(!vm.MonthlyAttendance.Excel.IsExporting, "report entry never starts export");
        Console.WriteLine("NATIVE PROBE CHECKPOINT: reports template and both authorized destinations verified");

        Require(vm.NavigateCommand.CanExecute(NativeScreen.Settings), "settings navigation available");
        vm.NavigateCommand.Execute(NativeScreen.Settings);
        await WaitForAsync(() => ReferenceEquals(presenter.Content, vm.Settings) &&
            vm.Settings.Overview.HasSnapshot && !vm.Settings.Overview.IsLoading &&
            FindVisible<Button>(presenter, b => ReferenceEquals(b.Command, vm.Settings.Overview.RefreshCommand)) is not null);
        var snapshot = vm.Settings.Overview.Snapshot!;
        Require(snapshot.Username == vm.Username && snapshot.Role == UserRole.GeneralAdministration &&
            snapshot.HasAttendanceSettings && snapshot.HasMonthlyExport, "canonical founder settings overview");
        Require(!vm.Settings.IsReviewOpen, "settings entry never opens mutation review");
        var refresh = FindVisible<Button>(presenter, b => ReferenceEquals(b.Command, vm.Settings.Diagnostics.RefreshCommand));
        Require(refresh is { IsEnabled: true } && refresh.Command.CanExecute(refresh.CommandParameter),
            "program information button available");
        refresh!.Command.Execute(refresh.CommandParameter);
        await WaitForAsync(() => vm.Settings.Diagnostics.HasInformation && !vm.Settings.Diagnostics.IsBusy);
        var info = vm.Settings.Diagnostics.Information!;
        Require(info.IsValid && info.Architecture == System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture.ToString() &&
            info.SchemaVersion == AlTamamDbContext.CurrentSchemaVersion, "actual process and schema metadata");
        var integrity = FindVisible<Button>(presenter, b => ReferenceEquals(b.Command, vm.Settings.Diagnostics.CheckCommand));
        Require(integrity is { IsEnabled: true } && integrity.Command.CanExecute(integrity.CommandParameter),
            "database integrity button available");
        integrity!.Command.Execute(integrity.CommandParameter);
        await WaitForAsync(() => vm.Settings.Diagnostics.Integrity is not null && !vm.Settings.Diagnostics.IsBusy);
        Require(vm.Settings.Diagnostics.Integrity == NativeIntegrityStatus.Passed, "canonical encrypted database integrity");
        Require(!vm.Settings.IsReviewOpen && ReferenceEquals(snapshot, vm.Settings.Overview.Snapshot),
            "diagnostic reads preserve settings snapshot without mutation");
        Console.WriteLine("NATIVE PROBE CHECKPOINT: settings template, canonical overview and encrypted integrity verified");
    }

    // Test-only independent readback. Open one fresh encrypted connection per
    // logical assertion instead of repeating SQLCipher key setup for each count.
    // No pooling, cached results, application changes, or skipped SQL checks.
    // Independently open one read-only connection for adjacent baseline counts.
    // No pooling/security change and no reuse across operator mutations.
    private static async Task<long[]> ReadProbeCountsAsync(AlTamamDbContext db, params string[] queries)
    {
        using var connection = db.CreateOpenConnection();
        using var command = connection.CreateCommand();
        var counts = new long[queries.Length];
        for (int i = 0; i < queries.Length; i++)
        {
            command.CommandText = queries[i];
            counts[i] = Convert.ToInt64(await command.ExecuteScalarAsync());
        }
        return counts;
    }

    private static async Task<bool> CountsMatchAsync(AlTamamDbContext db,
        params (string Sql, long Expected)[] checks)
    {
        using var connection = db.CreateOpenConnection();
        using var command = connection.CreateCommand();
        bool matched = true;
        foreach (var check in checks)
        {
            command.CommandText = check.Sql;
            long actual = Convert.ToInt64(await command.ExecuteScalarAsync());
            if (actual != check.Expected)
            {
                Console.Error.WriteLine($"NATIVE PROBE COUNT MISMATCH: expected {check.Expected}, actual {actual}; {check.Sql}");
                matched = false;
            }
        }
        return matched;
    }

    private static async Task<long> CountAsync(AlTamamDbContext db, string sql)
    {
        using var connection = db.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }

    private static void ExecuteBoundButton(DependencyObject root, System.Windows.Input.ICommand command)
    {
        var button = FindVisible<Button>(root, b => ReferenceEquals(b.Command, command));
        Require(button is { IsEnabled: true } && command.CanExecute(button.CommandParameter),
            $"expected enabled native mutation button; content={button?.Content ?? "(not visible)"}; " +
            $"visible={button is not null}; enabled={button?.IsEnabled}; " +
            $"canExecute={command.CanExecute(button?.CommandParameter)}");
        command.Execute(button!.CommandParameter);
    }

    private static void EnterText(DependencyObject root, string automationName, string value)
    {
        var field = FindVisible<TextBox>(root, t =>
            System.Windows.Automation.AutomationProperties.GetName(t) == automationName);
        Require(field is { IsEnabled: true, IsReadOnly: false }, "expected editable native field");
        field!.SetCurrentValue(TextBox.TextProperty, value);
        field.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
    }

    private static async Task ProbeStatusCatalogueAsync(ContentControl presenter, NativeShellViewModel vm, AlTamamDbContext db)
    {
        var admin = vm.Administration;
        var status = admin.StatusCatalog;
        long definitions = await CountAsync(db, "SELECT COUNT(*) FROM AttendanceStatusDefinitions;");
        long active = await CountAsync(db, "SELECT COUNT(*) FROM AttendanceStatusDefinitions WHERE ActiveFlag=1;");
        long audits = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;");
        long history = await CountAsync(db, "SELECT COUNT(*) FROM AttendanceStatusNameHistory;");
        Require(active > 0 && active <= 10000, "status fixture has canonical active definitions");
        ExecuteBoundButton(presenter, admin.OpenStatusCatalogCommand);
        await WaitForAsync(() => status.IsOpen && !status.IsBusy &&
            FindVisible<NativeStatusCatalogView>(presenter, _ => true) is not null);
        var view = FindVisible<NativeStatusCatalogView>(presenter, _ => true)!;
        var grid = FindNamedGrid(view, "سجل حالات التحضير المعتمدة");
        Require(view.FlowDirection == FlowDirection.RightToLeft && grid is not null &&
            status.Statuses.Count == active && status.Statuses.Any(x => x.StatusId == "STS-PRESENT") &&
            status.Statuses.All(x => x.TodayCount == 0 && x.Revision >= 1),
            "status actual RTL catalogue contains canonical active definitions");
        RequireGrid(grid!, new[] { "اسم الحالة", "الرمز", "اللون", "مرات اليوم", "الإصدار", "المعرف الثابت" }, 6, (int)active);
        Require(grid!.Items.Cast<object>().SequenceEqual(status.Statuses.Cast<object>()),
            "status grid displays the canonical rows");
        Require(!status.HasDraft && !status.CanConfirm &&
            !status.EditCommand.CanExecute(null) && !status.DeactivateCommand.CanExecute(null),
            "status catalogue never implicitly selects or approves a change");
        ExecuteBoundButton(view, status.CreateCommand);
        await WaitForAsync(() => FindVisible<TextBox>(view, t =>
            System.Windows.Automation.AutomationProperties.GetName(t) == "اسم حالة التحضير") is not null);
        EnterText(view, "اسم حالة التحضير", "ح");
        EnterText(view, "رمز حالة التحضير", "ط");
        EnterText(view, "لون حالة التحضير بصيغة HEX", "red");
        Require(!status.CanReview && !status.CanConfirm, "status invalid name and color denied");
        EnterText(view, "اسم حالة التحضير", "حالة اختبار غير محفوظة");
        EnterText(view, "لون حالة التحضير بصيغة HEX", "#12AB34");
        Require(status.CanReview && !status.CanConfirm, "status valid draft requires preview");
        ExecuteBoundButton(view, status.ReviewCommand);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Require(status.IsReviewing && status.CanConfirm &&
            FindVisible<Button>(view, b => ReferenceEquals(b.Command, status.ConfirmCommand)) is { IsEnabled: true },
            "status actual confirmation enabled only after preview");
        EnterText(view, "لون حالة التحضير بصيغة HEX", "#23BC45");
        Require(!status.IsReviewing && !status.CanConfirm, "status field drift revokes approval");
        ExecuteBoundButton(view, status.CancelDraftCommand);
        Require(!status.HasDraft && status.DraftName == "" && status.DraftSymbol == "" && status.DraftColor == "",
            "status cancelled create scrubs fields");
        var row = status.Statuses.Single(x => x.StatusId == "STS-PRESENT");
        grid.SetCurrentValue(System.Windows.Controls.Primitives.Selector.SelectedItemProperty, row);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        ExecuteBoundButton(view, status.EditCommand);
        Require(status.DraftName == row.Name && status.DraftSymbol == row.Symbol &&
            status.DraftColor == row.Color && !status.CanReview && !status.CanConfirm,
            "status actual edit binds exact selected identity without automatic approval");
        ExecuteBoundButton(view, status.CancelDraftCommand);
        grid.SetCurrentValue(System.Windows.Controls.Primitives.Selector.SelectedItemProperty, row);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        ExecuteBoundButton(view, status.DeactivateCommand);
        Require(status.IsDeactivating && !status.CanEditFields && !status.CanConfirm,
            "status deactivation starts read-only and unapproved");
        ExecuteBoundButton(view, status.ReviewCommand);
        await WaitForAsync(() => FindVisible<CheckBox>(view, x =>
            System.Windows.Automation.AutomationProperties.GetName(x) == "إقرار صريح بتعطيل الحالة مع الحفاظ على التاريخ") is { IsEnabled: true });
        var consent = FindVisible<CheckBox>(view, x =>
            System.Windows.Automation.AutomationProperties.GetName(x) == "إقرار صريح بتعطيل الحالة مع الحفاظ على التاريخ")!;
        Require(!status.CanConfirm && consent.IsChecked != true, "status deactivation requires explicit acknowledgement");
        consent.SetCurrentValue(CheckBox.IsCheckedProperty, true);
        consent.GetBindingExpression(CheckBox.IsCheckedProperty)!.UpdateSource();
        Require(status.CanConfirm, "status deactivation acknowledgement enables confirmation");
        consent.SetCurrentValue(CheckBox.IsCheckedProperty, false);
        consent.GetBindingExpression(CheckBox.IsCheckedProperty)!.UpdateSource();
        Require(!status.CanConfirm, "status withdrawing acknowledgement revokes confirmation");
        ExecuteBoundButton(view, status.CancelDraftCommand);
        ExecuteBoundButton(view, status.CloseCommand);
        Require(!status.IsOpen && status.Statuses.Count == 0 && !status.HasDraft &&
            !status.CanConfirm && !status.EditCommand.CanExecute(row) && status.Receipt is null,
            "status close scrubs catalogue and denies stale row");
        Require(await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM AttendanceStatusDefinitions;", definitions),
                ("SELECT COUNT(*) FROM AttendanceStatusDefinitions WHERE ActiveFlag=1;", active),
                ("SELECT COUNT(*) FROM AttendanceStatusNameHistory;", history),
                ("SELECT COUNT(*) FROM AuditEvents;", audits)),
            "status preview and cancel preserve definitions history and audit");
        Console.WriteLine("NATIVE STATUS CATALOGUE REVIEW ACCEPTANCE PASS");
    }

    private static async Task ProbeStatusCatalogueCommitsAsync(ContentControl presenter, NativeShellViewModel vm, AlTamamDbContext db)
    {
        // This primary probe owns a fresh, disposable SQLCipher database.
        // Run after attendance assertions so an actual historical status edit
        // cannot change the expected labels in earlier attendance scenarios.
        var admin = vm.Administration;
        var status = admin.StatusCatalog;
        async Task<long> CountForStatusAsync(string sql, string id)
        {
            using var connection = db.CreateOpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            command.Parameters.AddWithValue("$id", id);
            return Convert.ToInt64(await command.ExecuteScalarAsync());
        }
        async Task<string> SnapshotAsync(string sql)
        {
            using var connection = db.CreateOpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            using var reader = await command.ExecuteReaderAsync();
            var rows = new List<object[]>();
            while (await reader.ReadAsync())
            {
                var values = new object[reader.FieldCount];
                reader.GetValues(values);
                rows.Add(values);
            }
            return System.Text.Json.JsonSerializer.Serialize(rows);
        }
        async Task<NativeStatusCatalogView> OpenAsync()
        {
            await RecordProbeOperatorActionAsync(vm, "open status mutation fixture");
            await WaitForAsync(() => ReferenceEquals(presenter.Content, admin) &&
                admin.IsDataConnected && !admin.IsLoading && admin.OpenStatusCatalogCommand.CanExecute(null));
            ExecuteBoundButton(presenter, admin.OpenStatusCatalogCommand);
            await WaitForAsync(() => status.IsOpen && !status.IsBusy &&
                FindVisible<NativeStatusCatalogView>(presenter, _ => true) is not null);
            return FindVisible<NativeStatusCatalogView>(presenter, _ => true)!;
        }
        async Task SelectAsync(NativeStatusCatalogView view, NativeStatusRow row, System.Windows.Input.ICommand command)
        {
            var grid = FindNamedGrid(view, "سجل حالات التحضير المعتمدة")!;
            grid.SetCurrentValue(System.Windows.Controls.Primitives.Selector.SelectedItemProperty, row);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            ExecuteBoundButton(view, command);
        }
        async Task ConfirmAsync(NativeStatusCatalogView view)
        {
            await RecordProbeOperatorActionAsync(vm, "confirm reviewed status change");
            ExecuteBoundButton(view, status.ConfirmCommand);
            await WaitForAsync(() => !status.IsBusy);
        }
        async Task CloseAsync(NativeStatusCatalogView view)
        {
            ExecuteBoundButton(view, status.CloseCommand);
            await WaitForAsync(() => !status.IsOpen && !admin.IsLoading && admin.IsDataConnected);
            Require(status.Receipt is null && status.Statuses.Count == 0 && !status.CanConfirm,
                "status verified commit close clears receipt and approval");
        }
        async Task ApproveDeactivationAsync(NativeStatusCatalogView view)
        {
            ExecuteBoundButton(view, status.ReviewCommand);
            await WaitForAsync(() => FindVisible<CheckBox>(view, x =>
                System.Windows.Automation.AutomationProperties.GetName(x) == "إقرار صريح بتعطيل الحالة مع الحفاظ على التاريخ") is { IsEnabled: true });
            var consent = FindVisible<CheckBox>(view, x =>
                System.Windows.Automation.AutomationProperties.GetName(x) == "إقرار صريح بتعطيل الحالة مع الحفاظ على التاريخ")!;
            Require(!status.CanConfirm, "status commit deactivation requires explicit consent");
            consent.SetCurrentValue(CheckBox.IsCheckedProperty, true);
            consent.GetBindingExpression(CheckBox.IsCheckedProperty)!.UpdateSource();
            Require(status.CanConfirm, "status commit deactivation consent is bound");
        }

        string attendance = await SnapshotAsync("SELECT * FROM AttendanceRecords ORDER BY rowid;");
        string revisions = await SnapshotAsync("SELECT * FROM AttendanceRevisions ORDER BY rowid;");
        long definitionCount = await CountAsync(db, "SELECT COUNT(*) FROM AttendanceStatusDefinitions;");
        long historyCount = await CountAsync(db, "SELECT COUNT(*) FROM AttendanceStatusNameHistory;");
        long auditCount = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;");

        var view = await OpenAsync();
        ExecuteBoundButton(view, status.CreateCommand);
        await WaitForAsync(() => FindVisible<TextBox>(view, t =>
            System.Windows.Automation.AutomationProperties.GetName(t) == "اسم حالة التحضير") is not null);
        EnterText(view, "اسم حالة التحضير", "حالة اعتماد اختبارية");
        EnterText(view, "رمز حالة التحضير", "تج");
        EnterText(view, "لون حالة التحضير بصيغة HEX", "#123ABC");
        ExecuteBoundButton(view, status.ReviewCommand);
        Require(status.CanConfirm && await CountAsync(db, "SELECT COUNT(*) FROM AttendanceStatusDefinitions;") == definitionCount,
            "status create review has no durable write");
        await ConfirmAsync(view);
        Require(status.Receipt is { Active: true, Revision: 1, Name: "حالة اعتماد اختبارية", Symbol: "تج", Color: "#123ABC" } &&
            !status.HasUnverifiedCommit && !status.ConfirmCommand.CanExecute(null),
            "status actual create has verified receipt and prevents repeated confirmation: " + status.Error);
        string createdId = status.Receipt!.StatusId;
        Require(await CountForStatusAsync("SELECT COUNT(*) FROM AttendanceStatusDefinitions WHERE StatusId=$id AND ActiveFlag=1 AND RowVersion=1 AND VisibleName='حالة اعتماد اختبارية' AND ShortSymbol='تج' AND ChosenColorHex='#123ABC';", createdId) == 1 &&
            await CountForStatusAsync("SELECT COUNT(*) FROM AttendanceStatusNameHistory WHERE StatusId=$id AND ValidToLocalDate IS NULL;", createdId) == 1 &&
            await CountForStatusAsync("SELECT COUNT(*) FROM AuditEvents WHERE TargetEntityId=$id AND OperationCode='STATUS_CREATE';", createdId) == 1,
            "status create durable definition history and exact audit");
        await CloseAsync(view);

        // A newly created status cannot be edited on the same local date.
        // Use the old seeded absence status; do not modify history or clocks
        // by fixture SQL to bypass the canonical effective-date constraint.
        view = await OpenAsync();
        var original = status.Statuses.Single(x => x.StatusId == "STS-ABSENT");
        var created = status.Statuses.Single(x => x.StatusId == createdId);
        Require(created.Revision == 1 && created.Name == "حالة اعتماد اختبارية",
            "status create reopens from canonical catalogue");
        Require(await CountForStatusAsync("SELECT COUNT(*) FROM AttendanceStatusNameHistory WHERE StatusId=$id AND ValidFromLocalDate='2020-01-01' AND ValidToLocalDate IS NULL;", original.StatusId) == 1,
            "status edit fixture has original historical interval");
        await SelectAsync(view, original, status.EditCommand);
        await WaitForAsync(() => FindVisible<TextBox>(view, t =>
            System.Windows.Automation.AutomationProperties.GetName(t) == "اسم حالة التحضير") is not null);
        EnterText(view, "اسم حالة التحضير", "غياب اختباري معدل");
        EnterText(view, "رمز حالة التحضير", "غت");
        EnterText(view, "لون حالة التحضير بصيغة HEX", "#AB1234");
        ExecuteBoundButton(view, status.ReviewCommand);
        await ConfirmAsync(view);
        Require(status.Receipt is { Active: true, Name: "غياب اختباري معدل", Symbol: "غت", Color: "#AB1234" } edited &&
            edited.StatusId == original.StatusId && edited.Revision == original.Revision + 1 &&
            !status.ConfirmCommand.CanExecute(null),
            "status actual update preserves stable identity and advances revision: " + status.Error);
        Require(await CountForStatusAsync("SELECT COUNT(*) FROM AttendanceStatusDefinitions WHERE StatusId=$id AND ActiveFlag=1 AND RowVersion=2 AND VisibleName='غياب اختباري معدل' AND ShortSymbol='غت' AND ChosenColorHex='#AB1234';", original.StatusId) == 1 &&
            await CountForStatusAsync("SELECT COUNT(*) FROM AttendanceStatusNameHistory WHERE StatusId=$id AND VisibleNameSnapshot='غياب' AND ShortSymbolSnapshot='غ' AND ColorSnapshot='#EF4444' AND ValidFromLocalDate='2020-01-01' AND ValidToLocalDate IS NOT NULL;", original.StatusId) == 1 &&
            await CountForStatusAsync("SELECT COUNT(*) FROM AttendanceStatusNameHistory WHERE StatusId=$id AND VisibleNameSnapshot='غياب اختباري معدل' AND ValidToLocalDate IS NULL;", original.StatusId) == 1 &&
            await CountForStatusAsync("SELECT COUNT(*) FROM AuditEvents WHERE TargetEntityId=$id AND OperationCode='STATUS_UPDATE';", original.StatusId) == 1,
            "status update closes old interval without rewriting history and adds one audit");
        await CloseAsync(view);

        view = await OpenAsync();
        Require(status.Statuses.Single(x => x.StatusId == original.StatusId).Name == "غياب اختباري معدل" &&
            !status.EditCommand.CanExecute(original), "status refresh rejects stale selected row");
        await SelectAsync(view, status.Statuses.Single(x => x.StatusId == createdId), status.DeactivateCommand);
        await ApproveDeactivationAsync(view);
        await ConfirmAsync(view);
        Require(status.Receipt is { Active: false, Revision: 2 } disabled &&
            disabled.StatusId == createdId && !status.ConfirmCommand.CanExecute(null),
            "status actual logical deactivation receipt: " + status.Error);
        Require(await CountForStatusAsync("SELECT COUNT(*) FROM AttendanceStatusDefinitions WHERE StatusId=$id AND ActiveFlag=0 AND RowVersion=2;", createdId) == 1 &&
            await CountForStatusAsync("SELECT COUNT(*) FROM AttendanceStatusNameHistory WHERE StatusId=$id AND VisibleNameSnapshot='حالة اعتماد اختبارية';", createdId) == 1 &&
            await CountForStatusAsync("SELECT COUNT(*) FROM AuditEvents WHERE TargetEntityId=$id AND OperationCode='STATUS_DEACTIVATE';", createdId) == 1,
            "status logical deactivation retains identity and history with exactly one audit");
        await CloseAsync(view);

        // Temporarily configure the default only in this disposable fixture,
        // retaining the exact prior settings row for the scheduler probe.
        string key = AutoAttendancePolicyService.DefaultStatusKey;
        string? previousValue = null, previousUpdated = null;
        using (var connection = db.CreateOpenConnection())
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT SettingValue,UpdatedAtUtc FROM AppSettings WHERE SettingKey=$key;";
            command.Parameters.AddWithValue("$key", key);
            using var reader = await command.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                previousValue = reader.GetString(0);
                previousUpdated = reader.GetString(1);
            }
        }
        try
        {
            using (var connection = db.CreateOpenConnection())
            using (var command = connection.CreateCommand())
            {
                command.CommandText = "INSERT INTO AppSettings(SettingKey,SettingValue,UpdatedAtUtc) VALUES($key,'STS-PRESENT',$now) ON CONFLICT(SettingKey) DO UPDATE SET SettingValue=excluded.SettingValue,UpdatedAtUtc=excluded.UpdatedAtUtc;";
                command.Parameters.AddWithValue("$key", key);
                command.Parameters.AddWithValue("$now", DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture));
                await command.ExecuteNonQueryAsync();
            }
            view = await OpenAsync();
            Require(status.Statuses.All(x => x.StatusId != createdId), "status inactive row is absent after canonical reopen");
            var protectedRow = status.Statuses.Single(x => x.StatusId == "STS-PRESENT");
            await SelectAsync(view, protectedRow, status.DeactivateCommand);
            await ApproveDeactivationAsync(view);
            await ConfirmAsync(view);
            Require(status.Receipt is null && status.HasUnverifiedCommit && !status.CanConfirm &&
                !string.IsNullOrWhiteSpace(status.Error) &&
                await CountForStatusAsync("SELECT COUNT(*) FROM AttendanceStatusDefinitions WHERE StatusId=$id AND ActiveFlag=1 AND RowVersion=1;", protectedRow.StatusId) == 1 &&
                await CountForStatusAsync("SELECT COUNT(*) FROM AuditEvents WHERE TargetEntityId=$id AND OperationCode='STATUS_DEACTIVATE';", protectedRow.StatusId) == 0,
                "status canonical default protection rejects actual confirmed disable without durable mutation");
            await CloseAsync(view);
            Require(!status.IsOpen && !status.CanConfirm, "status blocked commit does not retry");
        }
        finally
        {
            using var connection = db.CreateOpenConnection();
            using var command = connection.CreateCommand();
            command.Parameters.AddWithValue("$key", key);
            if (previousValue is null)
                command.CommandText = "DELETE FROM AppSettings WHERE SettingKey=$key;";
            else
            {
                command.CommandText = "UPDATE AppSettings SET SettingValue=$value,UpdatedAtUtc=$updated WHERE SettingKey=$key;";
                command.Parameters.AddWithValue("$value", previousValue);
                command.Parameters.AddWithValue("$updated", previousUpdated!);
            }
            await command.ExecuteNonQueryAsync();
        }

        Require(await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM AttendanceStatusDefinitions;", definitionCount + 1),
                ("SELECT COUNT(*) FROM AttendanceStatusNameHistory;", historyCount + 2),
                ("SELECT COUNT(*) FROM AuditEvents;", auditCount + 3)) &&
            await SnapshotAsync("SELECT * FROM AttendanceRecords ORDER BY rowid;") == attendance &&
            await SnapshotAsync("SELECT * FROM AttendanceRevisions ORDER BY rowid;") == revisions,
            "status mutations preserve complete attendance and revision snapshots with three exact audits");
        Console.WriteLine("NATIVE STATUS CATALOGUE COMMIT ACCEPTANCE PASS");
    }

    private static async Task ProbePersonnelWritesAsync(Window window, NativeShellViewModel vm, AlTamamDbContext db)
    {
        var presenter = (ContentControl)window.Content;
        vm.NavigateCommand.Execute(NativeScreen.Administration);
        await WaitForAsync(() => ReferenceEquals(presenter.Content, vm.Administration) &&
            vm.Administration.IsDataConnected && !vm.Administration.IsLoading &&
            FindVisual<NativePersonnelDirectoryView>(presenter) is { IsLoaded: true, IsVisible: true });
        TraceStage("personnel directory ready");
        await ProbeStatusCatalogueAsync(presenter, vm, db);
        await RecordProbeOperatorActionAsync(vm, "personnel create after status catalogue review");
        var mutation = vm.Administration.Mutation;
        Require(await CountAsync(db, "SELECT COUNT(*) FROM Persons;") == 0, "fixture initially has no personnel");

        TraceStage("opening create form");
        ExecuteBoundButton(presenter, vm.Administration.OpenCreateCommand);
        await WaitForAsync(() => mutation.IsOpen && mutation.IsCreate &&
            FindVisible<TextBox>(presenter, t => System.Windows.Automation.AutomationProperties.GetName(t) ==
                "اسم الفرد الكامل") is not null);
        TraceStage("create form loaded");
        const string originalName = "فرد اختباري أصلي";
        const string originalNumber = "812345";
        EnterText(presenter, "اسم الفرد الكامل", originalName);
        EnterText(presenter, "الرقم العسكري الثابت", originalNumber);
        Require(mutation.FormName == originalName && mutation.FormNumber == originalNumber,
            "real create input bindings");
        Require(!mutation.ConfirmCommand.CanExecute(null), "no creation before preview");
        TraceStage("create inputs verified; requesting preview");
        ExecuteBoundButton(presenter, mutation.PreviewCommand);
        await WaitForAsync(() => !mutation.IsBusy);
        Require(mutation.HasPreview, "native identity preview did not complete successfully");
        Require(mutation.CanConfirm && mutation.Preview!.CanonicalNumber == originalNumber,
            "canonical creation preview");
        Require(await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM Persons;", 0),
                ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='PERSON_CREATE';", 0)),
            "create preview is non-mutating");
        TraceStage("create preview read-only verified; confirming");
        ExecuteBoundButton(presenter, mutation.ConfirmCommand);
        await WaitForAsync(() => !mutation.IsBusy);
        Require(mutation.HasReceipt && !mutation.HasUnverifiedCommit, "native identity confirmation did not return a verified receipt");
        TraceStage("create receipt received");
        var created = mutation.Receipt!;
        Require(created.IsCreate && created.Revision == 1 && !mutation.ConfirmCommand.CanExecute(null),
            "verified creation receipt and no duplicate confirmation");
        ExecuteBoundButton(presenter, mutation.CloseCommand);
        await WaitForAsync(() => !mutation.IsOpen && vm.Administration.IsDataConnected &&
            !vm.Administration.IsLoading && vm.Administration.Rows.Count == 1);
        var row = vm.Administration.Rows[0];
        Require(row.PersonId == created.PersonId && row.Name == originalName &&
            row.ServiceNumberA == originalNumber && row.Revision == 1,
            "new person read back through canonical directory");
        Require(await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM Persons;", 1),
                ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='PERSON_CREATE';", 1)),
            "exactly one durable person and creation audit");
        TraceStage("create durable readback verified; opening edit");
        await RecordProbeOperatorActionAsync(vm, "open identity correction");

        // The edit command is also bound by the real directory template.
        Require(vm.Administration.OpenEditCommand.CanExecute(row), "current row may be edited");
        vm.Administration.OpenEditCommand.Execute(row);
        await WaitForAsync(() => mutation.IsOpen && mutation.IsEdit &&
            FindVisible<TextBox>(presenter, t => System.Windows.Automation.AutomationProperties.GetName(t) ==
                "سبب تعديل الهوية لسجل العمليات") is not null);
        TraceStage("edit form loaded");
        const string correctedName = "فرد اختباري مصحح";
        const string correctedNumber = "812346";
        EnterText(presenter, "اسم الفرد الكامل", correctedName);
        EnterText(presenter, "الرقم العسكري الثابت", correctedNumber);
        EnterText(presenter, "سبب تعديل الهوية لسجل العمليات", "تصحيح اختباري موثق");
        Require(!mutation.ConfirmCommand.CanExecute(null), "no identity edit before preview");
        TraceStage("edit inputs verified; requesting preview");
        ExecuteBoundButton(presenter, mutation.PreviewCommand);
        await WaitForAsync(() => !mutation.IsBusy);
        Require(mutation.HasPreview, "native identity preview did not complete successfully");
        Require(mutation.CanConfirm && mutation.Preview!.OldName == originalName &&
            mutation.Preview.OldNumber == originalNumber && mutation.Preview.Draft.PersonId == created.PersonId,
            "canonical before and after identity preview");
        Require(await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM Persons WHERE RowVersion=1 AND CurrentServiceNumberA='812345';", 1),
                ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='PERSON_IDENTITY_UPDATE';", 0)),
            "edit preview is non-mutating");
        TraceStage("edit preview read-only verified; confirming");
        ExecuteBoundButton(presenter, mutation.ConfirmCommand);
        await WaitForAsync(() => !mutation.IsBusy);
        Require(mutation.HasReceipt && !mutation.HasUnverifiedCommit, "native identity confirmation did not return a verified receipt");
        Require(mutation.Receipt is { IsCreate: false, Revision: 2 } corrected &&
            corrected.PersonId == created.PersonId && !mutation.ConfirmCommand.CanExecute(null),
            "identity correction preserves stable person id and advances revision once");
        TraceStage("edit receipt received; reloading directory");
        ExecuteBoundButton(presenter, mutation.CloseCommand);
        await WaitForAsync(() => !mutation.IsOpen && vm.Administration.IsDataConnected &&
            !vm.Administration.IsLoading && vm.Administration.Rows.Count == 1 && vm.Administration.Rows[0].Revision == 2);
        row = vm.Administration.Rows[0];
        Require(row.PersonId == created.PersonId && row.Name == correctedName &&
            row.ServiceNumberA == correctedNumber, "corrected identity displayed from SQLCipher");
        Require(await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM Persons WHERE RowVersion=2 AND CurrentServiceNumberA='812346';", 1),
                ("SELECT COUNT(*) FROM Persons;", 1),
                ("SELECT COUNT(*) FROM PersonIdentityHistory;", 2),
                ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='PERSON_IDENTITY_UPDATE';", 1)),
            "durable identity history and exactly one correction audit");
        TraceStage("edit durable readback verified; reloading dashboard");
        vm.NavigateCommand.Execute(NativeScreen.Dashboard);
        await WaitForAsync(() => ReferenceEquals(presenter.Content, vm.Dashboard) &&
            vm.Dashboard.IsDataConnected && !vm.Dashboard.IsLoading && vm.Dashboard.TotalForce == 1);
        Require(vm.Dashboard.Rows.Any(person => person.PersonId == created.PersonId &&
            person.Name == correctedName && person.ServiceNumberA == correctedNumber),
            "populated dashboard reflects corrected identity");
        await WaitForAsync(() => FindVisual<NativeDashboardView>(presenter) is { IsLoaded: true, IsVisible: true });
        var dashboardView = FindVisual<NativeDashboardView>(presenter)!;
        var dashboardGrid = (DataGrid)dashboardView.FindName("PersonnelGrid");
        string[] dashboardHeaders = ["الرقم", "الرقم (ع)", "الاسم", "الموقع", "الحالة"];
        Require(dashboardView.FlowDirection == FlowDirection.RightToLeft &&
            dashboardGrid.FlowDirection == FlowDirection.RightToLeft, "populated dashboard RTL");
        RequireGrid(dashboardGrid, dashboardHeaders, 5 + vm.Dashboard.CustomColumns.Count, 1);
        Require(dashboardGrid.Items[0] is NativeDashboardRow displayed && displayed.PersonId == created.PersonId &&
            displayed.Name == correctedName && displayed.ServiceNumberA == correctedNumber,
            "dashboard grid displays canonical corrected identity");
        Require(!vm.Dashboard.PreviousPageCommand.CanExecute(null) &&
            !vm.Dashboard.NextPageCommand.CanExecute(null), "single dashboard page cannot advance");
        long attendanceBeforeSearch = await CountAsync(db, "SELECT COUNT(*) FROM AttendanceRecords;");
        long identityBeforeSearch = await CountAsync(db, "SELECT COUNT(*) FROM PersonIdentityHistory;");
        long personnelBeforeSearch = await CountAsync(db, "SELECT COUNT(*) FROM Persons;");
        await RecordProbeOperatorActionAsync(vm, "dashboard search by corrected number");
        EnterText(dashboardView, "بحث بالاسم أو الرقم (ع)", correctedNumber);
        ExecuteBoundButton(dashboardView, vm.Dashboard.SearchCommand);
        await WaitForAsync(() => vm.Dashboard.IsDataConnected && !vm.Dashboard.IsLoading &&
            vm.Dashboard.Rows.Count == 1 && vm.Dashboard.TotalRows == 1 && dashboardGrid.Items.Count == 1);
        Require(vm.Dashboard.Rows[0].PersonId == created.PersonId &&
            vm.Dashboard.SearchDraft == correctedNumber && vm.Dashboard.Page == 1,
            "dashboard bound search returns canonical person");
        await RecordProbeOperatorActionAsync(vm, "dashboard search with no matching identity");
        EnterText(dashboardView, "بحث بالاسم أو الرقم (ع)", Guid.NewGuid().ToString("N"));
        ExecuteBoundButton(dashboardView, vm.Dashboard.SearchCommand);
        await WaitForAsync(() => vm.Dashboard.IsDataConnected && !vm.Dashboard.IsLoading &&
            vm.Dashboard.Rows.Count == 0 && vm.Dashboard.TotalRows == 0 && dashboardGrid.Items.Count == 0);
        RequireGrid(dashboardGrid, dashboardHeaders, 5 + vm.Dashboard.CustomColumns.Count, 0);
        await RecordProbeOperatorActionAsync(vm, "clear dashboard search");
        ExecuteBoundButton(dashboardView, vm.Dashboard.ClearSearchCommand);
        await WaitForAsync(() => vm.Dashboard.IsDataConnected && !vm.Dashboard.IsLoading &&
            vm.Dashboard.Rows.Count == 1 && dashboardGrid.Items.Count == 1 && vm.Dashboard.SearchDraft.Length == 0);
        RequireGrid(dashboardGrid, dashboardHeaders, 5 + vm.Dashboard.CustomColumns.Count, 1);
        Require(vm.Dashboard.Rows[0].PersonId == created.PersonId && vm.Dashboard.Page == 1,
            "dashboard clear search restores canonical row");
        Require(await CountsMatchAsync(db,
            ("SELECT COUNT(*) FROM AttendanceRecords;", attendanceBeforeSearch),
            ("SELECT COUNT(*) FROM PersonIdentityHistory;", identityBeforeSearch),
            ("SELECT COUNT(*) FROM Persons;", personnelBeforeSearch)),
            "dashboard search is read-only");
        Console.WriteLine("NATIVE DASHBOARD SEARCH ACCEPTANCE PASS");
        Console.WriteLine("NATIVE PROBE CHECKPOINT: personnel create and identity correction durable readback verified");
    }

    // Only the isolated probe supplies a clock. Production uses TimeProvider.System.
    private sealed class FixtureAttendanceClock : TimeProvider
    {
        public int Hour { get; set; } = 10;
        public override DateTimeOffset GetUtcNow() =>
            new DateTimeOffset(DateTime.Today.AddHours(Hour)).ToUniversalTime();
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Local;
    }

    private static async Task OpenDailyReviewAsync(ContentControl presenter, NativeShellViewModel vm, bool initial)
    {
        var daily = FindVisual<NativeDailyAttendanceView>(presenter)!;
        var grid = (DataGrid)daily.FindName("DailyGrid");
        var row = vm.DailyAttendance.Rows.Single();
        Require(row.IsUnprepared == initial && !row.IsTransferDay, "expected daily attendance mode");
        RequireGrid(grid, new[] { "الرقم", "الرقم (ع)", "الرتبة", "الاسم", "الموقع", "الحالة" },
            6 + vm.DailyAttendance.CustomColumns.Count, 1);
        grid.SelectedItem = row;
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        ExecuteBoundButton(presenter, vm.DailyAttendance.ReviewPersonCommand);
        var review = vm.DailyAttendance.Review;
        await WaitForAsync(() => review.IsOpen && !review.IsBusy);
        Require(review.IsInitial == initial && review.SelectedCount == 1 && review.StatusChoices.Count > 0,
            "native attendance review loaded canonical choices");
    }

    private static void ChooseAttendanceStatus(ContentControl presenter, NativeAttendanceReviewViewModel review, string statusId)
    {
        var combo = FindVisible<ComboBox>(presenter, c =>
            System.Windows.Automation.AutomationProperties.GetName(c) == "اختر الحالة الجديدة");
        Require(combo is { IsEnabled: true } && review.StatusChoices.Any(c => c.StatusId == statusId),
            "canonical attendance choice available");
        combo!.SetCurrentValue(System.Windows.Controls.Primitives.Selector.SelectedValueProperty, statusId);
        combo.GetBindingExpression(System.Windows.Controls.Primitives.Selector.SelectedValueProperty)!.UpdateSource();
        Require(review.SelectedStatusId == statusId && !review.ConfirmCommand.CanExecute(null),
            "native status binding and explicit preview requirement");
    }

    private static async Task ProbeAttendanceWritesAsync(Window window, NativeShellViewModel vm,
        AlTamamDbContext db, FixtureAttendanceClock clock)
    {
        var presenter = (ContentControl)window.Content;
        TraceStage("starting populated attendance acceptance");
        Require(vm.NavigateCommand.CanExecute(NativeScreen.DailyAttendance), "daily write navigation available");
        vm.NavigateCommand.Execute(NativeScreen.DailyAttendance);
        await WaitForAsync(() => ReferenceEquals(presenter.Content, vm.DailyAttendance) &&
            vm.DailyAttendance.IsDataConnected && !vm.DailyAttendance.IsLoading &&
            FindVisual<NativeDailyAttendanceView>(presenter) is { IsLoaded: true, IsVisible: true });
        var daily = vm.DailyAttendance;
        var review = daily.Review;
        string personId = daily.Rows.Single().PersonId;
        Require(daily.Rows[0].ServiceNumberA == "812346" &&
            await CountAsync(db, "SELECT COUNT(*) FROM AttendanceRecords;") == 0,
            "created fixture person is unprepared");

        await OpenDailyReviewAsync(presenter, vm, initial: true);
        ChooseAttendanceStatus(presenter, review, "STS-PRESENT");
        TraceStage("initial attendance preview");
        ExecuteBoundButton(presenter, review.PreviewCommand);
        await WaitForAsync(() => !review.IsBusy);
        Require(review.HasPreview && review.PreviewPersons.Count == 1 &&
            review.PreviewPersons[0].PersonId == personId && review.PreviewPersons[0].PreviousStatusId == "",
            "initial preview matches unprepared person");
        Require(await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM AttendanceRecords;", 0),
                ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='ATTENDANCE_COMMIT';", 0)),
            "initial attendance preview writes no record or audit");
        ExecuteBoundButton(presenter, review.ConfirmCommand);
        await WaitForAsync(() => !review.IsBusy);
        Require(review.IsCompleted && !review.HasUnverifiedCommit && review.CommittedCount == 1 &&
            review.AuditEventId.StartsWith("AUD-", StringComparison.Ordinal) &&
            !review.ConfirmCommand.CanExecute(null), "initial attendance verified receipt");
        Require(await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM AttendanceRecords WHERE StatusId='STS-PRESENT' AND RevisionNumber=1;", 1),
                ("SELECT COUNT(*) FROM AttendanceRecords;", 1),
                ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='ATTENDANCE_COMMIT';", 1)),
            "exactly one initial attendance and audit");
        ExecuteBoundButton(presenter, review.CancelCommand);
        await WaitForAsync(() => !review.IsOpen && daily.IsDataConnected && !daily.IsLoading &&
            daily.Rows.Count == 1 && !daily.Rows[0].IsUnprepared);

        await OpenDailyReviewAsync(presenter, vm, initial: false);
        ChooseAttendanceStatus(presenter, review, "STS-ABSENT");
        TraceStage("same-day attendance revision preview");
        ExecuteBoundButton(presenter, review.PreviewCommand);
        await WaitForAsync(() => !review.IsBusy);
        Require(review.HasPreview && review.PreviewPersons.Count == 1 &&
            review.PreviewPersons[0].PersonId == personId && review.PreviewPersons[0].PreviousStatusId == "STS-PRESENT",
            "revision preview preserves prior attendance");
        Require(await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM AttendanceRecords WHERE StatusId='STS-PRESENT' AND RevisionNumber=1;", 1),
                ("SELECT COUNT(*) FROM AttendanceRevisions;", 0),
                ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='ATTENDANCE_REVISE';", 0)),
            "revision preview writes no attendance history or audit");
        string revisedLabel = review.TargetStatusName;
        ExecuteBoundButton(presenter, review.ConfirmCommand);
        await WaitForAsync(() => !review.IsBusy);
        Require(review.IsCompleted && !review.HasUnverifiedCommit && review.CommittedCount == 1 &&
            !review.ConfirmCommand.CanExecute(null), "attendance revision verified receipt");
        Require(await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM AttendanceRecords WHERE StatusId='STS-ABSENT' AND RevisionNumber=2;", 1),
                ("SELECT COUNT(*) FROM AttendanceRecords;", 1),
                ("SELECT COUNT(*) FROM AttendanceRevisions WHERE BeforeStatusId='STS-PRESENT' AND AfterStatusId='STS-ABSENT';", 1),
                ("SELECT COUNT(*) FROM AttendanceRevisions;", 1),
                ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='ATTENDANCE_REVISE';", 1)),
            "one durable attendance revision and immutable prior status");
        ExecuteBoundButton(presenter, review.CancelCommand);
        await WaitForAsync(() => !review.IsOpen && daily.IsDataConnected && !daily.IsLoading &&
            daily.Rows.Count == 1 && daily.Rows[0].StatusName == revisedLabel);

        await RecordProbeOperatorActionAsync(vm, "open after-cutoff review");
        // Keep the real configured 20:00 lock. Only the fixture clock moves.
        clock.Hour = 21;
        await OpenDailyReviewAsync(presenter, vm, initial: false);
        ChooseAttendanceStatus(presenter, review, "STS-PRESENT");
        TraceStage("after-cutoff attendance preview must be rejected");
        ExecuteBoundButton(presenter, review.PreviewCommand);
        await WaitForAsync(() => !review.IsBusy);
        Require(!review.HasPreview && !review.ConfirmCommand.CanExecute(null) &&
            !string.IsNullOrWhiteSpace(review.ErrorMessage), "canonical cutoff blocks new approval");
        Require(await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM AttendanceRecords WHERE StatusId='STS-ABSENT' AND RevisionNumber=2;", 1),
                ("SELECT COUNT(*) FROM AttendanceRevisions;", 1),
                ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='ATTENDANCE_REVISE';", 1)),
            "cutoff rejection leaves durable attendance unchanged");
        ExecuteBoundButton(presenter, review.CancelCommand);
        clock.Hour = 10;

        await RecordProbeOperatorActionAsync(vm, "open monthly readback after cutoff");
        Require(vm.NavigateCommand.CanExecute(NativeScreen.MonthlyAttendance), "monthly readback navigation available");
        vm.NavigateCommand.Execute(NativeScreen.MonthlyAttendance);
        await WaitForAsync(() => !vm.MonthlyAttendance.IsLoading);
        Require(vm.MonthlyAttendance.IsDataConnected, "monthly canonical read failed: " + vm.MonthlyAttendance.LoadError);
        await WaitForAsync(() => ReferenceEquals(presenter.Content, vm.MonthlyAttendance) &&
            vm.MonthlyAttendance.IsDataConnected && !vm.MonthlyAttendance.IsLoading &&
            FindVisual<NativeMonthlyAttendanceView>(presenter) is { IsLoaded: true, IsVisible: true });
        var monthly = vm.MonthlyAttendance.Rows.Single();
        using var connection = db.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT StatusSymbolSnapshot FROM AttendanceRecords;";
        string symbol = (string)(await command.ExecuteScalarAsync())!;
        Require(monthly.PersonId == personId && monthly.Days[DateTime.Today.Day - 1].Symbol == symbol &&
            !string.IsNullOrWhiteSpace(symbol), "monthly cell matches durable revised attendance");
        Console.WriteLine("NATIVE PROBE CHECKPOINT: attendance initial commit, revision, cutoff and monthly readback verified");
        await RecordProbeOperatorActionAsync(vm, "dashboard status filters after durable revision");
        vm.NavigateCommand.Execute(NativeScreen.Dashboard);
        await WaitForAsync(() => ReferenceEquals(presenter.Content, vm.Dashboard) &&
            vm.Dashboard.IsDataConnected && !vm.Dashboard.IsLoading &&
            FindVisual<NativeDashboardView>(presenter) is { IsLoaded: true, IsVisible: true });
        var statusDashboard = FindVisual<NativeDashboardView>(presenter)!;
        var statusGrid = (DataGrid)statusDashboard.FindName("PersonnelGrid");
        var dashboardPage = vm.Dashboard;
        Require(dashboardPage.TotalForce == 1 && dashboardPage.Rows.Count == 1 &&
            dashboardPage.Rows[0].PersonId == personId && dashboardPage.Rows[0].StatusName == revisedLabel,
            "dashboard reflects durable revised absence");
        Require(dashboardPage.Counters.Single(x => x.StatusId == "STS-ABSENT").Count == 1 &&
            dashboardPage.Counters.Single(x => x.StatusId == "STS-PRESENT").Count == 0,
            "dashboard counters match durable absence and zero presence");

        async Task FilterDashboardAsync(string statusId, int expectedRows)
        {
            await RecordProbeOperatorActionAsync(vm, "dashboard filter " + statusId);
            var button = FindVisible<Button>(statusDashboard, b =>
                ReferenceEquals(b.Command, dashboardPage.SelectStatusCommand) &&
                b.CommandParameter is string parameter && parameter == statusId);
            Require(button is { IsEnabled: true } && dashboardPage.SelectStatusCommand.CanExecute(statusId),
                "visible dashboard status card command");
            button!.Command.Execute(button.CommandParameter);
            await WaitForAsync(() => dashboardPage.IsDataConnected && !dashboardPage.IsLoading &&
                dashboardPage.SelectedStatusId == statusId && dashboardPage.Rows.Count == expectedRows &&
                dashboardPage.TotalRows == expectedRows && statusGrid.Items.Count == expectedRows);
            Require(dashboardPage.Page == 1 && dashboardPage.TotalForce == 1 &&
                dashboardPage.Counters.Single(x => x.StatusId == statusId).IsSelected &&
                dashboardPage.Counters.Count(x => x.IsSelected) == 1,
                "dashboard selected card and independent total force");
            RequireGrid(statusGrid, new[] { "الرقم", "الرقم (ع)", "الاسم", "الموقع", "الحالة" },
                5 + dashboardPage.CustomColumns.Count, expectedRows);
            if (expectedRows == 1)
                Require(statusGrid.Items[0] is NativeDashboardRow filtered && filtered.PersonId == personId &&
                    filtered.StatusName == revisedLabel, "filtered dashboard shows canonical absence");
        }

        await FilterDashboardAsync("STS-ABSENT", 1);
        await FilterDashboardAsync("STS-PRESENT", 0);
        await FilterDashboardAsync("", 1);
        Require(await CountsMatchAsync(db,
            ("SELECT COUNT(*) FROM AttendanceRecords WHERE StatusId='STS-ABSENT' AND RevisionNumber=2;", 1),
            ("SELECT COUNT(*) FROM AttendanceRecords;", 1),
            ("SELECT COUNT(*) FROM AttendanceRevisions;", 1),
            ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='ATTENDANCE_REVISE';", 1)),
            "dashboard status filtering preserves attendance and audit");
        Console.WriteLine("NATIVE DASHBOARD STATUS FILTER ACCEPTANCE PASS");

        command.CommandText = "SELECT SiteId FROM PersonAssignments WHERE PersonId=$person AND ValidToLocalDate IS NULL;";
        command.Parameters.AddWithValue("$person", personId);
        string assignedSite = (await command.ExecuteScalarAsync())?.ToString() ?? "";
        Require(assignedSite.Length > 0 && dashboardPage.SiteOptions.Any(x => x.SiteId == assignedSite),
            "dashboard site catalogue includes durable assignment");
        string assignedSiteName = dashboardPage.SiteOptions.Single(x => x.SiteId == assignedSite).Name;
        string canonicalName = dashboardPage.Rows.Single().Name;
        var sitePicker = (ComboBox)statusDashboard.FindName("SiteFilter");
        Require(sitePicker.IsLoaded && sitePicker.IsVisible && sitePicker.IsEnabled &&
            sitePicker.FlowDirection == FlowDirection.RightToLeft, "visible RTL dashboard site picker");

        async Task SelectDashboardSiteAsync(string selectedSite)
        {
            await RecordProbeOperatorActionAsync(vm, "dashboard site filter " + selectedSite);
            // Simulate an explicit dropdown selection on the existing one-way
            // binding, not a direct ViewModel call or an automatic reload.
            sitePicker.SetCurrentValue(ComboBox.IsDropDownOpenProperty, true);
            try
            {
                Require(sitePicker.IsDropDownOpen, "dashboard site dropdown opened");
                sitePicker.SetCurrentValue(System.Windows.Controls.Primitives.Selector.SelectedValueProperty, selectedSite);
            }
            finally { sitePicker.SetCurrentValue(ComboBox.IsDropDownOpenProperty, false); }
            await WaitForAsync(() => dashboardPage.IsDataConnected && !dashboardPage.IsLoading &&
                dashboardPage.SelectedSiteId == selectedSite && Equals(sitePicker.SelectedValue, selectedSite) &&
                dashboardPage.Rows.Count == 1 && statusGrid.Items.Count == 1);
            Require(dashboardPage.TotalForce == 1 && dashboardPage.TotalRows == 1 && dashboardPage.Page == 1 &&
                dashboardPage.Rows[0].PersonId == personId && dashboardPage.Rows[0].SiteName == assignedSiteName,
                "dashboard site filter matches canonical assignment");
        }

        await SelectDashboardSiteAsync(assignedSite);
        await RecordProbeOperatorActionAsync(vm, "dashboard Arabic name search within assigned site");
        EnterText(statusDashboard, "بحث بالاسم أو الرقم (ع)", canonicalName);
        ExecuteBoundButton(statusDashboard, dashboardPage.SearchCommand);
        await WaitForAsync(() => dashboardPage.IsDataConnected && !dashboardPage.IsLoading &&
            dashboardPage.Rows.Count == 1 && dashboardPage.TotalRows == 1 && statusGrid.Items.Count == 1);
        Require(dashboardPage.SelectedSiteId == assignedSite && dashboardPage.SearchDraft == canonicalName &&
            dashboardPage.Rows[0].PersonId == personId, "dashboard Arabic name search retains site filter");
        await RecordProbeOperatorActionAsync(vm, "dashboard refresh with site and name");
        ExecuteBoundButton(statusDashboard, dashboardPage.RefreshCommand);
        await WaitForAsync(() => dashboardPage.IsDataConnected && !dashboardPage.IsLoading &&
            dashboardPage.Rows.Count == 1 && statusGrid.Items.Count == 1);
        Require(dashboardPage.SelectedSiteId == assignedSite && dashboardPage.SearchDraft == canonicalName &&
            dashboardPage.Rows[0].PersonId == personId && dashboardPage.Rows[0].StatusName == revisedLabel,
            "dashboard refresh preserves site search and absence");
        await RecordProbeOperatorActionAsync(vm, "dashboard clear name search");
        ExecuteBoundButton(statusDashboard, dashboardPage.ClearSearchCommand);
        await WaitForAsync(() => dashboardPage.IsDataConnected && !dashboardPage.IsLoading &&
            dashboardPage.SearchDraft.Length == 0 && dashboardPage.Rows.Count == 1);
        Require(dashboardPage.SelectedSiteId == assignedSite, "clear name search retains selected site");
        await SelectDashboardSiteAsync("");
        RequireGrid(statusGrid, new[] { "الرقم", "الرقم (ع)", "الاسم", "الموقع", "الحالة" },
            5 + dashboardPage.CustomColumns.Count, 1);
        Require(await CountsMatchAsync(db,
            ("SELECT COUNT(*) FROM AttendanceRecords WHERE StatusId='STS-ABSENT' AND RevisionNumber=2;", 1),
            ("SELECT COUNT(*) FROM PersonAssignments WHERE ValidToLocalDate IS NULL;", 1),
            ("SELECT COUNT(*) FROM AttendanceRevisions;", 1),
            ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='ATTENDANCE_REVISE';", 1)),
            "dashboard site and name filtering preserves durable records");
        Console.WriteLine("NATIVE DASHBOARD SITE SEARCH REFRESH ACCEPTANCE PASS");

        // Reuse the existing real, revised personnel identity. This is a
        // separate read-only all-organizational-status lookup, not a filter
        // on the Dashboard roster or an implicit attendance approval.
        await RecordProbeOperatorActionAsync(vm, "open unified person lookup");
        long lookupAuditBaseline = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;");
        var lookup = dashboardPage.PersonLookup;
        Require(!lookup.IsOpen && lookup.OpenCommand.CanExecute(null),
            "unified lookup starts closed and authorized");
        ExecuteBoundButton(statusDashboard, lookup.OpenCommand);
        await WaitForAsync(() => lookup.IsOpen &&
            FindVisible<TextBox>(statusDashboard, t =>
                System.Windows.Automation.AutomationProperties.GetName(t) ==
                    "البحث الموحد بالاسم أو الرقم (ع)") is not null);
        Require(lookup.Rows.Count == 0 && !lookup.SearchCommand.CanExecute(null),
            "unified lookup empty term denies search");
        EnterText(statusDashboard, "البحث الموحد بالاسم أو الرقم (ع)", "812346");
        ExecuteBoundButton(statusDashboard, lookup.SearchCommand);
        await WaitForAsync(() => !lookup.IsBusy);
        Require(lookup.Rows.Count == 1 && lookup.Rows[0].PersonId == personId &&
            lookup.Rows[0].ServiceNumberA == "812346" && lookup.Rows[0].Name == canonicalName &&
            lookup.Rows[0].SiteName == assignedSiteName && lookup.Rows[0].OrganizationalStatus == 1,
            "unified lookup exact canonical identity and organizational status");
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        var lookupGrid = FindVisible<DataGrid>(statusDashboard, grid =>
            ReferenceEquals(grid.ItemsSource, lookup.Rows));
        Require(lookupGrid is not null, "unified lookup bound results grid exists");
        RequireGrid(lookupGrid!, new[] { "الرقم (ع)", "الاسم", "الموقع", "الوضع التنظيمي" }, 4, 1);
        Require(lookupGrid!.FlowDirection == FlowDirection.RightToLeft &&
            lookupGrid.Items[0] is NativePersonLookupRow lookupRow && lookupRow.PersonId == personId,
            "unified lookup actual RTL read-only grid matches identity");
        EnterText(statusDashboard, "البحث الموحد بالاسم أو الرقم (ع)", "99999999999999999999");
        Require(lookup.Rows.Count == 0 && lookup.SearchCommand.CanExecute(null),
            "unified lookup term edit immediately revokes old results");
        ExecuteBoundButton(statusDashboard, lookup.SearchCommand);
        await WaitForAsync(() => !lookup.IsBusy);
        Require(lookup.Rows.Count == 0 && lookup.Notice == "لا توجد نتائج مطابقة.",
            "unified lookup unmatched term returns canonical empty result");
        ExecuteBoundButton(statusDashboard, lookup.CloseCommand);
        await WaitForAsync(() => !lookup.IsOpen && !lookupGrid.IsVisible);
        Require(lookup.Rows.Count == 0 && lookup.Term.Length == 0 && lookup.Notice.Length == 0 &&
            !lookup.SearchCommand.CanExecute(null) && !lookup.CloseCommand.CanExecute(null) &&
            lookup.OpenCommand.CanExecute(null),
            "unified lookup close scrubs results and denies stale search");
        Require(dashboardPage.IsDataConnected && dashboardPage.TotalForce == 1 &&
            dashboardPage.Rows.Count == 1 && dashboardPage.Rows[0].PersonId == personId &&
            await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM AttendanceRecords WHERE StatusId='STS-ABSENT' AND RevisionNumber=2;", 1),
                ("SELECT COUNT(*) FROM AuditEvents;", lookupAuditBaseline)),
            "unified lookup remains independent of roster and durable attendance and audit");
        Console.WriteLine("NATIVE UNIFIED PERSON LOOKUP ACCEPTANCE PASS");

    }

    private static void EnterRangeDate(ContentControl presenter, string automationName, DateTime value)
    {
        var picker = FindVisible<DatePicker>(presenter, p =>
            System.Windows.Automation.AutomationProperties.GetName(p) == automationName);
        Require(picker is { IsEnabled: true }, "expected enabled range date field");
        picker!.SetCurrentValue(DatePicker.SelectedDateProperty, value);
        picker.GetBindingExpression(DatePicker.SelectedDateProperty)!.UpdateSource();
    }

    private static async Task ProbeBoundedAttendanceAsync(Window window, NativeShellViewModel vm,
        AlTamamDbContext db, FixtureAttendanceClock clock)
    {
        var presenter = (ContentControl)window.Content;
        var today = DateTime.Today;
        string start = today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        string leaveEnd = today.AddDays(4).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        string permissionEnd = today.AddDays(2).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        Require(clock.Hour == 10, "bounded attendance starts before cutoff");
        Require(vm.NavigateCommand.CanExecute(NativeScreen.DailyAttendance), "bounded attendance navigation available");
        vm.NavigateCommand.Execute(NativeScreen.DailyAttendance);
        await WaitForAsync(() => ReferenceEquals(presenter.Content, vm.DailyAttendance) &&
            vm.DailyAttendance.IsDataConnected && !vm.DailyAttendance.IsLoading &&
            FindVisual<NativeDailyAttendanceView>(presenter) is { IsLoaded: true, IsVisible: true });
        var daily = vm.DailyAttendance;
        var review = daily.Review;
        string personId = daily.Rows.Single().PersonId;
        Require(await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM AttendanceDateRanges;", 0),
                ("SELECT COUNT(*) FROM AttendanceRecords WHERE StatusId='STS-ABSENT' AND RevisionNumber=2;", 1)),
            "bounded range starts with prior durable absence");

        TraceStage("leave range validation");
        await OpenDailyReviewAsync(presenter, vm, initial: false);
        ChooseAttendanceStatus(presenter, review, "STS-LEAVE");
        Require(review.RequiresDateRange && review.RangeStartDate is null && review.RangeEndDate is null,
            "leave requires explicit dates");
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        ExecuteBoundButton(presenter, review.PreviewCommand);
        await WaitForAsync(() => !review.IsBusy);
        Require(!review.HasPreview && !review.ConfirmCommand.CanExecute(null) &&
            !string.IsNullOrWhiteSpace(review.ErrorMessage), "missing range dates rejected");
        EnterRangeDate(presenter, "تاريخ بداية الإجازة أو الإذن", today);
        EnterRangeDate(presenter, "تاريخ نهاية الإجازة أو الإذن", today.AddDays(-1));
        ExecuteBoundButton(presenter, review.PreviewCommand);
        await WaitForAsync(() => !review.IsBusy);
        Require(!review.HasPreview && !review.ConfirmCommand.CanExecute(null) &&
            !string.IsNullOrWhiteSpace(review.ErrorMessage), "reversed range dates rejected");
        EnterRangeDate(presenter, "تاريخ نهاية الإجازة أو الإذن", today.AddDays(3));
        Require(review.RangeStartDate == today && review.RangeEndDate == today.AddDays(3),
            "native date picker bindings verified");
        ExecuteBoundButton(presenter, review.PreviewCommand);
        await WaitForAsync(() => !review.IsBusy);
        Require(review.HasPreview && review.ConfirmCommand.CanExecute(null), "valid preliminary leave preview");
        EnterRangeDate(presenter, "تاريخ نهاية الإجازة أو الإذن", today.AddDays(4));
        Require(!review.HasPreview && !review.ConfirmCommand.CanExecute(null),
            "editing range invalidates previous approval");
        ExecuteBoundButton(presenter, review.PreviewCommand);
        await WaitForAsync(() => !review.IsBusy);
        Require(review.HasPreview && review.PreviewPersons.Count == 1 &&
            review.PreviewPersons[0].PersonId == personId && review.PreviewPersons[0].PreviousStatusId == "STS-ABSENT" &&
            review.PreviewMessage.Contains(start, StringComparison.Ordinal) &&
            review.PreviewMessage.Contains(leaveEnd, StringComparison.Ordinal),
            "leave preview matches exact inclusive dates and prior status");
        Require(await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM AttendanceDateRanges;", 0),
                ("SELECT COUNT(*) FROM AttendanceRevisions;", 1),
                ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='ATTENDANCE_REVISE';", 1),
                ("SELECT COUNT(*) FROM AttendanceRecords WHERE StatusId='STS-ABSENT' AND RevisionNumber=2;", 1)),
            "leave previews do not write attendance, ranges or audit");
        string leaveLabel = review.TargetStatusName;
        TraceStage("confirming bounded leave");
        ExecuteBoundButton(presenter, review.ConfirmCommand);
        await WaitForAsync(() => !review.IsBusy);
        Require(review.IsCompleted && !review.HasUnverifiedCommit && review.CommittedCount == 1 &&
            !review.ConfirmCommand.CanExecute(null), "leave verified receipt");
        Require(await CountAsync(db, $"SELECT COUNT(*) FROM AttendanceDateRanges WHERE StatusId='STS-LEAVE' AND StartLocalDate='{start}' AND EndLocalDate='{leaveEnd}' AND EndedAtUtc IS NULL;") == 1 &&
            await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM AttendanceDateRanges;", 1),
                ("SELECT COUNT(*) FROM AttendanceRecords WHERE StatusId='STS-LEAVE' AND RevisionNumber=3;", 1),
                ("SELECT COUNT(*) FROM AttendanceRecords;", 1),
                ("SELECT COUNT(*) FROM AttendanceRevisions WHERE BeforeStatusId='STS-ABSENT' AND AfterStatusId='STS-LEAVE';", 1)),
            "one durable leave range and today-only attendance");
        ExecuteBoundButton(presenter, review.CancelCommand);
        await WaitForAsync(() => !review.IsOpen && daily.IsDataConnected && !daily.IsLoading &&
            daily.Rows.Count == 1 && daily.Rows[0].StatusName == leaveLabel);

        await RecordProbeOperatorActionAsync(vm, "open permission review");
        TraceStage("permission range preview");
        await OpenDailyReviewAsync(presenter, vm, initial: false);
        ChooseAttendanceStatus(presenter, review, "STS-PERMISSION");
        Require(review.RequiresDateRange && review.RangeStartDate is null && review.RangeEndDate is null,
            "permission never inherits prior leave dates");
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        EnterRangeDate(presenter, "تاريخ بداية الإجازة أو الإذن", today);
        EnterRangeDate(presenter, "تاريخ نهاية الإجازة أو الإذن", today.AddDays(2));
        ExecuteBoundButton(presenter, review.PreviewCommand);
        await WaitForAsync(() => !review.IsBusy);
        Require(review.HasPreview && review.PreviewPersons.Count == 1 &&
            review.PreviewPersons[0].PersonId == personId && review.PreviewPersons[0].PreviousStatusId == "STS-LEAVE" &&
            review.PreviewMessage.Contains(permissionEnd, StringComparison.Ordinal), "permission preview preserves previous leave");
        Require(await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM AttendanceDateRanges WHERE StatusId='STS-LEAVE' AND EndedAtUtc IS NULL;", 1),
                ("SELECT COUNT(*) FROM AttendanceDateRanges;", 1),
                ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='ATTENDANCE_REVISE';", 2)),
            "permission preview does not terminate active leave");
        string permissionLabel = review.TargetStatusName;
        TraceStage("confirming bounded permission");
        ExecuteBoundButton(presenter, review.ConfirmCommand);
        await WaitForAsync(() => !review.IsBusy);
        Require(review.IsCompleted && !review.HasUnverifiedCommit && review.CommittedCount == 1 &&
            !review.ConfirmCommand.CanExecute(null), "permission verified receipt");
        Require(await CountsMatchAsync(db,
                ($"SELECT COUNT(*) FROM AttendanceDateRanges WHERE StatusId='STS-LEAVE' AND StartLocalDate='{start}' AND EndLocalDate='{leaveEnd}' AND EndedAtUtc IS NOT NULL;", 1),
                ($"SELECT COUNT(*) FROM AttendanceDateRanges WHERE StatusId='STS-PERMISSION' AND StartLocalDate='{start}' AND EndLocalDate='{permissionEnd}' AND EndedAtUtc IS NULL;", 1)) &&
            await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM AttendanceDateRanges;", 2),
                ("SELECT COUNT(*) FROM AttendanceDateRanges WHERE EndedAtUtc IS NULL;", 1),
                ("SELECT COUNT(*) FROM AttendanceRecords WHERE StatusId='STS-PERMISSION' AND RevisionNumber=4;", 1),
                ("SELECT COUNT(*) FROM AttendanceRecords;", 1),
                ("SELECT COUNT(*) FROM AttendanceRevisions WHERE BeforeStatusId='STS-LEAVE' AND AfterStatusId='STS-PERMISSION';", 1),
                ("SELECT COUNT(*) FROM AttendanceRevisions;", 3),
                ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='ATTENDANCE_REVISE';", 3),
                ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='ATTENDANCE_COMMIT';", 1)),
            "permission replaces active range while preserving leave history and audits");
        ExecuteBoundButton(presenter, review.CancelCommand);
        await WaitForAsync(() => !review.IsOpen && daily.IsDataConnected && !daily.IsLoading &&
            daily.Rows.Count == 1 && daily.Rows[0].StatusName == permissionLabel);
        await RecordProbeOperatorActionAsync(vm, "open monthly readback after permission");
        Require(vm.NavigateCommand.CanExecute(NativeScreen.MonthlyAttendance), "bounded range monthly readback available");
        vm.NavigateCommand.Execute(NativeScreen.MonthlyAttendance);
        await WaitForAsync(() => !vm.MonthlyAttendance.IsLoading);
        Require(vm.MonthlyAttendance.IsDataConnected, "monthly canonical read failed: " + vm.MonthlyAttendance.LoadError);
        await WaitForAsync(() => ReferenceEquals(presenter.Content, vm.MonthlyAttendance) &&
            vm.MonthlyAttendance.IsDataConnected && !vm.MonthlyAttendance.IsLoading &&
            FindVisual<NativeMonthlyAttendanceView>(presenter) is { IsLoaded: true, IsVisible: true });
        using var connection = db.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT StatusSymbolSnapshot FROM AttendanceRecords;";
        string symbol = (string)(await command.ExecuteScalarAsync())!;
        var monthly = vm.MonthlyAttendance.Rows.Single();
        Require(monthly.PersonId == personId && monthly.Days[today.Day - 1].Symbol == symbol &&
            !string.IsNullOrWhiteSpace(symbol), "monthly permission cell matches durable record");
        Console.WriteLine("NATIVE PROBE CHECKPOINT: bounded leave and permission, invalidation and durable range history verified");
    }

    private static async Task ProbeSameDayRosterRemovalAsync(ContentControl presenter,
        NativeShellViewModel vm, AlTamamDbContext db)
    {
        var admin = vm.Administration;
        Require(vm.NavigateCommand.CanExecute(NativeScreen.Administration), "archive administration navigation allowed");
        vm.NavigateCommand.Execute(NativeScreen.Administration);
        await WaitForAsync(() => ReferenceEquals(presenter.Content, admin) && admin.IsDataConnected &&
            !admin.IsLoading && FindVisual<NativePersonnelDirectoryView>(presenter) is { IsLoaded: true, IsVisible: true });
        await admin.SelectSiteAsync("");
        await admin.SelectStatusAsync(1);
        await WaitForAsync(() => admin.IsDataConnected && !admin.IsLoading && admin.Rows.Count == 1 &&
            admin.SelectedStatus == 1 && admin.OpenRemovalCommand.CanExecute(null));
        var person = admin.Rows.Single();
        string today = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        Require(person.Active && person.StatusName == "على القوة" &&
            await CountAsync(db, $"SELECT COUNT(*) FROM PersonAssignments WHERE ValidToLocalDate IS NULL AND ValidFromLocalDate='{today}';") == 1,
            "archive same-day fixture independently proves current assignment");
        long audits = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;");
        long receipts = await CountAsync(db, "SELECT COUNT(*) FROM MutationReceipts;");
        long movements = await CountAsync(db, "SELECT COUNT(*) FROM PersonnelMovements;");
        ExecuteBoundButton(presenter, admin.OpenRemovalCommand);
        var removal = admin.Removal;
        await WaitForAsync(() => removal.IsOpen && FindVisible<DataGrid>(presenter, g =>
            ReferenceEquals(g.ItemsSource, removal.Options)) is not null);
        var optionsGrid = FindVisible<DataGrid>(presenter, g => ReferenceEquals(g.ItemsSource, removal.Options))!;
        Require(optionsGrid.Items.Count == 1 && optionsGrid.FlowDirection == FlowDirection.RightToLeft &&
            removal.Options.Single().PersonId == person.PersonId &&
            removal.Options.Single().Number == person.ServiceNumberA &&
            removal.Options.Single().Revision == person.Revision && !removal.ConfirmCommand.CanExecute(null),
            "archive real RTL selection grid contains only current-page identity");
        // Set the actual row option, then exercise the bound reason and review controls.
        removal.Options.Single().IsSelected = true;
        var reason = FindVisible<TextBox>(presenter, t => ReferenceEquals(t.DataContext, removal) &&
            t.GetBindingExpression(TextBox.TextProperty) is not null);
        Require(reason is { IsEnabled: true, IsReadOnly: false }, "archive reason input realized");
        reason!.SetCurrentValue(TextBox.TextProperty, "سبب الأرشفة الاختباري");
        reason.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
        Require(removal.SelectedCount == 1 && removal.CanPreview && !removal.CanConfirm,
            "archive explicit selection and reason require server preview");
        ExecuteBoundButton(presenter, removal.PreviewCommand);
        await WaitForAsync(() => !removal.IsBusy);
        Require(removal.Preview is { } preview && preview.BusinessDate == today &&
            preview.Candidates.Count == 1 && preview.Candidates[0].Member.PersonId == person.PersonId &&
            preview.Candidates[0].Member.Revision == person.Revision &&
            preview.Candidates[0].AttendanceDays == 1 && preview.Candidates[0].OrganizationalStatus == 1 &&
            !string.IsNullOrWhiteSpace(preview.Candidates[0].Blocker) && !preview.CanApprove &&
            !removal.ConfirmCommand.CanExecute(null),
            "archive canonical preview blocks same-day assignment while retaining attendance evidence: " + removal.Error);
        await WaitForAsync(() => FindVisible<DataGrid>(presenter, g =>
            ReferenceEquals(g.ItemsSource, removal.Candidates)) is { IsReadOnly: true });
        var identity = FindVisible<CheckBox>(presenter, b => Equals(b.Content, "راجعت هويات الأفراد المحددين وأثر الأرشفة"));
        var account = FindVisible<CheckBox>(presenter, b => Equals(b.Content, "أقر بتعليق الحسابات المرتبطة بالأفراد"));
        Require(identity is { IsEnabled: true } && account is { IsEnabled: true },
            "archive review acknowledges identity and associated account suspension");
        identity!.SetCurrentValue(CheckBox.IsCheckedProperty, true);
        identity.GetBindingExpression(CheckBox.IsCheckedProperty)!.UpdateSource();
        account!.SetCurrentValue(CheckBox.IsCheckedProperty, true);
        account.GetBindingExpression(CheckBox.IsCheckedProperty)!.UpdateSource();
        Require(removal.IdentityReviewed && removal.AccountSuspensionAcknowledged && !removal.CanConfirm &&
            !removal.ConfirmCommand.CanExecute(null), "archive acknowledgements cannot override canonical blocker");
        removal.ConfirmCommand.Execute(null);
        ExecuteBoundButton(presenter, removal.CloseCommand);
        await WaitForAsync(() => !removal.IsOpen && admin.IsDataConnected && !admin.IsLoading);
        Require(!removal.HasPreview && removal.Options.Count == 0 && removal.Candidates.Count == 0 &&
            removal.Receipt is null && removal.SelectedCount == 0 && !removal.IdentityReviewed &&
            !removal.AccountSuspensionAcknowledged && !removal.ConfirmCommand.CanExecute(null) &&
            admin.Rows.Count == 1 && admin.Rows[0].PersonId == person.PersonId,
            "archive close scrubs blocked review without removing active identity");
        Require(await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM Persons WHERE ActiveFlag=1 AND OrganizationalStatus=1;", 1),
                ("SELECT COUNT(*) FROM Persons;", 1),
                ("SELECT COUNT(*) FROM PersonAssignments WHERE ValidToLocalDate IS NULL;", 1),
                ("SELECT COUNT(*) FROM AttendanceRecords WHERE StatusId='STS-PERMISSION' AND RevisionNumber=4;", 1),
                ("SELECT COUNT(*) FROM AttendanceRevisions;", 3),
                ("SELECT COUNT(*) FROM AttendanceDateRanges;", 2),
                ("SELECT COUNT(*) FROM PersonnelMovements;", movements),
                ("SELECT COUNT(*) FROM AuditEvents;", audits),
                ("SELECT COUNT(*) FROM MutationReceipts;", receipts)),
            "archive blocked preview leaves personnel attendance movements audits and receipts unchanged");
        Console.WriteLine("NATIVE ROSTER ARCHIVE SAME DAY GUARD ACCEPTANCE PASS");
    }

    // Separate from the interactive attendance clock. This calendar is used
    // only after durable logout, in the isolated fixture database.
    private sealed class FixtureSchedulerClock : TimeProvider
    {
        public DateOnly Day { get; set; }
        public int Hour { get; set; }
        public override DateTimeOffset GetUtcNow() =>
            new DateTimeOffset(Day.ToDateTime(new TimeOnly(Hour, 0)), TimeSpan.Zero);
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    private static async Task SeedFixtureSchedulerWatermarkAsync(AlTamamDbContext db, DateTimeOffset observed)
    {
        // Only this disposable synthetic database is seeded. No production
        // clock checkpoint is modified, removed or bypassed.
        using var connection = db.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO AppSettings(SettingKey,SettingValue,UpdatedAtUtc)
            VALUES('LastObservedUtcTimestamp',$observed,$observed)
            ON CONFLICT(SettingKey) DO UPDATE SET SettingValue=excluded.SettingValue,UpdatedAtUtc=excluded.UpdatedAtUtc;
            """;
        command.Parameters.AddWithValue("$observed", observed.ToString("O", CultureInfo.InvariantCulture));
        await command.ExecuteNonQueryAsync();
    }

    private static async Task ProbeScheduledRangesAsync(AlTamamDbContext db)
    {
        string date;
        using (var connection = db.CreateOpenConnection())
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT AttendanceLocalDate FROM AttendanceRecords WHERE RevisionNumber=4 AND StatusId='STS-PERMISSION';";
            date = (string)(await command.ExecuteScalarAsync())!;
        }
        DateOnly start = DateOnly.ParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        Require(await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM UserSessions WHERE RevokedFlag=0;", 0),
                ("SELECT COUNT(*) FROM AutoAttendanceRuns;", 0),
                ("SELECT COUNT(*) FROM AttendanceRecords;", 1),
                ("SELECT COUNT(*) FROM AppSettings WHERE SettingKey='AutoAttendanceDefaultStatusId' AND SettingValue<>'';", 0)),
            "scheduler fixture has no session, no prior ledger and no default");
        var clock = new FixtureSchedulerClock { Day = start, Hour = 7 };
        var scheduler = new AutoAttendanceService(db, clock);
        Require(await scheduler.GetDueTimeAsync() == TimeSpan.FromHours(8), "canonical default due time");
        // The interactive fixture used wall-clock timestamps. Establish a
        // deterministic scheduler-only epoch after logout. First prove the
        // canonical rollback guard rejects an earlier clock without writes.
        TraceStage("scheduler rollback guard");
        clock.Hour = 6;
        await SeedFixtureSchedulerWatermarkAsync(db, clock.GetUtcNow());
        long auditBefore = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;");
        long closuresBefore = await CountAsync(db, "SELECT COUNT(*) FROM PeriodClosures;");
        clock.Hour = 5;
        bool rollbackRejected = false;
        try
        {
            await scheduler.RunPendingAsync();
        }
        catch (BridgeProtocolException ex) when (ex.ErrorCode == BridgeErrorCodes.ClockRollbackSuspected)
        {
            rollbackRejected = true;
        }
        Require(rollbackRejected &&
            await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM AutoAttendanceRuns;", 0),
                ("SELECT COUNT(*) FROM AttendanceRecords;", 1),
                ("SELECT COUNT(*) FROM AuditEvents;", auditBefore),
                ("SELECT COUNT(*) FROM PeriodClosures;", closuresBefore)),
            "rollback guard rejects simulated earlier clock without durable mutations");
        clock.Hour = 7;
        TraceStage("scheduler before due time");
        Require((await scheduler.RunPendingAsync()).Count == 0 &&
            await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM AutoAttendanceRuns;", 0),
                ("SELECT COUNT(*) FROM AttendanceRecords;", 1)),
            "no automatic preparation before due time");
        clock.Hour = 8;
        var original = (await scheduler.RunPendingAsync()).Single();
        Require(original.BusinessDate == start && original.SkippedManualCount == 1 &&
            original.CopiedCount == 0 && !original.BlockedClosedDay &&
            await CountAsync(db, "SELECT COUNT(*) FROM AttendanceRecords WHERE StatusId='STS-PERMISSION' AND RevisionNumber=4;") == 1,
            "scheduled run preserves reviewed manual attendance");

        for (int day = 1; day <= 2; day++)
        {
            clock.Day = start.AddDays(day);
            string iso = clock.Day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            TraceStage("scheduler processes active permission day " + day.ToString(CultureInfo.InvariantCulture));
            // Reconstruct the service each day to prove the durable ledger is authoritative.
            scheduler = new AutoAttendanceService(db, clock);
            var run = (await scheduler.RunPendingAsync()).Single();
            Require(run.BusinessDate == clock.Day && !run.WasAlreadyCompleted &&
                !run.BlockedClosedDay && run.CopiedCount == 1 && run.DefaultedCount == 0 &&
                run.FailedCount == 0, "active permission propagated on inclusive range day");
            Require(await CountsMatchAsync(db,
                    ($"SELECT COUNT(*) FROM AttendanceRecords WHERE AttendanceLocalDate='{iso}' AND StatusId='STS-PERMISSION' AND Source='08h-auto' AND CreatedByUserId='USR-SYSTEM' AND RevisionNumber=1;", 1),
                    ($"SELECT COUNT(*) FROM AttendanceRecords WHERE AttendanceLocalDate='{iso}' AND StatusId='STS-LEAVE';", 0)),
                "automatic attendance uses active permission not ended leave");
            var restarted = new AutoAttendanceService(db, clock);
            var replay = await restarted.RunForDateAsync(clock.Day, isCatchUp: false);
            Require(replay.WasAlreadyCompleted && replay.JobKey == run.JobKey &&
                (await restarted.RunPendingAsync()).Count == 0 &&
                await CountsMatchAsync(db,
                    ($"SELECT COUNT(*) FROM AttendanceRecords WHERE AttendanceLocalDate='{iso}';", 1),
                    ($"SELECT COUNT(*) FROM AutoAttendanceRuns WHERE BusinessDate='{iso}';", 1)),
                "scheduler restart and replay never duplicate records or ledger");
        }

        clock.Day = start.AddDays(3);
        TraceStage("scheduler first day after permission expiry");
        scheduler = new AutoAttendanceService(db, clock);
        var expired = (await scheduler.RunPendingAsync()).Single();
        string expiredDay = clock.Day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        Require(expired.BusinessDate == clock.Day && expired.CopiedCount == 0 &&
            expired.SkippedNoYesterdayCount == 1 && expired.DefaultedCount == 0 &&
            !expired.BlockedClosedDay &&
            await CountAsync(db, $"SELECT COUNT(*) FROM AttendanceRecords WHERE AttendanceLocalDate='{expiredDay}';") == 0,
            "expired permission not carried forward without configured fallback");
        Require(await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM AttendanceRecords;", 3),
                ("SELECT COUNT(*) FROM AttendanceRecords WHERE StatusId='STS-PERMISSION';", 3),
                ("SELECT COUNT(*) FROM AutoAttendanceRuns;", 4),
                ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='AUTO_ATTENDANCE_08H';", 4),
                ("SELECT COUNT(*) FROM AttendanceRevisions;", 3),
                ("SELECT COUNT(*) FROM AttendanceDateRanges WHERE StatusId='STS-LEAVE' AND EndedAtUtc IS NOT NULL;", 1),
                ("SELECT COUNT(*) FROM AttendanceDateRanges WHERE StatusId='STS-PERMISSION';", 1)),
            "scheduler preserves original human history and exact automatic audit count");

        // Fixture-only configuration seed, not an authenticated settings write.
        // The actual scheduler must resolve it from SQLCipher, not test code.
        using (var connection = db.CreateOpenConnection())
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                INSERT INTO AppSettings(SettingKey,SettingValue,UpdatedAtUtc)
                VALUES($key,'STS-PRESENT',$now)
                ON CONFLICT(SettingKey) DO UPDATE SET SettingValue=excluded.SettingValue,UpdatedAtUtc=excluded.UpdatedAtUtc;
                """;
            command.Parameters.AddWithValue("$key", AutoAttendancePolicyService.DefaultStatusKey);
            command.Parameters.AddWithValue("$now", clock.GetUtcNow().ToString("O", CultureInfo.InvariantCulture));
            await command.ExecuteNonQueryAsync();
        }
        clock.Day = start.AddDays(4);
        TraceStage("scheduler configured fallback after expired range");
        scheduler = new AutoAttendanceService(db, clock);
        var fallback = (await scheduler.RunPendingAsync()).Single();
        string fallbackDay = clock.Day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        Require(fallback.BusinessDate == clock.Day && fallback.CopiedCount == 1 && fallback.DefaultedCount == 1 &&
            await CountAsync(db, $"SELECT COUNT(*) FROM AttendanceRecords WHERE AttendanceLocalDate='{fallbackDay}' AND StatusId='STS-PRESENT' AND Source='08h-auto' AND RevisionNumber=1;") == 1 &&
            await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM AttendanceRecords;", 4),
                ("SELECT COUNT(*) FROM AutoAttendanceRuns;", 5),
                ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='AUTO_ATTENDANCE_08H';", 5),
                ("SELECT COUNT(*) FROM UserSessions WHERE RevokedFlag=0;", 0)),
            "configured fallback applies without reviving expired permission or user session");
        if (start.Month != clock.Day.Month || start.Year != clock.Day.Year)
            Require(await CountAsync(db, $"SELECT COUNT(*) FROM PeriodClosures WHERE PeriodType='MONTH' AND PeriodKey='{start.ToString("yyyy-MM", CultureInfo.InvariantCulture)}' AND IsClosed=1;") == 1,
                "cross-month scheduler preserves prior month closure");
        Console.WriteLine("NATIVE PROBE CHECKPOINT: scheduled permission propagation, expiry, replay and fallback verified");
    }

    private static async Task RunAsync(System.Windows.Application app)
    {
        foreach (string dictionary in new[] { "Themes/Light.xaml", "Themes/Controls.xaml", "Views/NativeSectionTemplates.xaml" })
            app.Resources.MergedDictionaries.Add(new ResourceDictionary
            {
                Source = new Uri("/AlTamam.NativeDesktop.Pilot;component/" + dictionary, UriKind.Relative)
            });

        string folder = Path.Combine(Path.GetTempPath(), "altamam-native-probe-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            string path = Path.Combine(folder, "fixture.db");
            using var db = new AlTamamDbContext(path, Convert.ToHexString(RandomNumberGenerator.GetBytes(32)), useConnectionPooling: false);
            await db.InitializeAsync();
            var services = new BridgeSharedServices(db);
            var backend = new FixtureBackend(services);
            var operations = new NativeOperationDrainGate();
            var vm = new NativeShellViewModel();
            await vm.InitializeAuthenticationAsync(backend);
            var attendanceClock = new FixtureAttendanceClock();
            vm.AttachDashboardReader(new NativeSqlCipherDashboardReader(services, db, operations, attendanceClock));

            var login = new NativeLoginView { DataContext = vm };
            var window = new Window { Width = 1200, Height = 760, Content = login, FlowDirection = FlowDirection.RightToLeft };
            try
            {
                window.Show();
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                Require(window.IsLoaded && login.IsLoaded && login.IsVisible, "native login view did not load");
                Require(login.FlowDirection == FlowDirection.RightToLeft, "RTL login");
                Require(vm.IsReady && vm.IsFirstRun && !vm.IsAuthenticated, "fresh database login gate");
                Console.WriteLine("NATIVE PROBE CHECKPOINT: RTL login loaded");
                Require(!vm.NavigateCommand.CanExecute(NativeScreen.Dashboard), "pre-auth dashboard denied");
                var username = (TextBox)login.FindName("UsernameInput");
                var password = (PasswordBox)login.FindName("PasswordInput");
                var confirmation = (PasswordBox)login.FindName("ConfirmPasswordInput");
                var submit = (Button)login.FindName("SubmitButton");
                Require(submit.IsEnabled, "login button enabled");
                string secret = "AaZ123" + Convert.ToHexString(RandomNumberGenerator.GetBytes(12));
                username.Text = "probe-founder";
                password.Password = secret;
                confirmation.Password = "Mismatch123";
                var reveal = (TextBox)login.FindName("PasswordRevealInput");
                var revealButton = (Button)login.FindName("PasswordRevealButton");
                var confirmReveal = (TextBox)login.FindName("ConfirmRevealInput");
                var confirmRevealButton = (Button)login.FindName("ConfirmRevealButton");
                var match = (TextBlock)login.FindName("PasswordPolicyMatch");
                Require(reveal.Visibility == Visibility.Collapsed && reveal.Text.Length == 0 &&
                    match.Text.StartsWith("○", StringComparison.Ordinal), "masked credentials and mismatch policy");
                revealButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, revealButton));
                Require(reveal.Visibility == Visibility.Visible && reveal.Text == secret &&
                    password.Password.Length == 0, "explicit reveal transfers only active credential");
                revealButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, revealButton));
                Require(reveal.Visibility == Visibility.Collapsed && reveal.Text.Length == 0 &&
                    password.Password == secret, "mask clears revealed credential");
                confirmRevealButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, confirmRevealButton));
                Require(confirmReveal.Visibility == Visibility.Visible && confirmation.Password.Length == 0,
                    "explicit confirmation reveal");
                submit.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, submit));
                await WaitForAsync(() => !vm.IsBusy && password.Password.Length == 0 && confirmation.Password.Length == 0);
                Require(!vm.IsAuthenticated && !await services.IsProvisionedAsync(), "mismatched first-run confirmation must not create account");
                Require(reveal.Text.Length == 0 && confirmReveal.Text.Length == 0 &&
                    confirmReveal.Visibility == Visibility.Collapsed, "failed submit scrubs revealed credentials");
                password.Password = secret;
                confirmation.Password = secret;
                Require(match.Text.StartsWith("✓", StringComparison.Ordinal), "matching first-run policy");
                submit.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, submit));
                await WaitForAsync(() => !vm.IsBusy && password.Password.Length == 0 && confirmation.Password.Length == 0);
                Require(vm.IsAuthenticated && vm.ActiveRole == UserRole.GeneralAdministration && !vm.IsFirstRun, "real founder login");
                Require(vm.Dashboard.IsDataConnected && vm.Dashboard.TotalForce == 0, "canonical empty fixture dashboard");
                Require(vm.NavigateCommand.CanExecute(NativeScreen.Dashboard), "authenticated dashboard access");
                Console.WriteLine("NATIVE PROBE CHECKPOINT: SQLCipher founder and dashboard read verified");

                var dashboard = new NativeDashboardView { DataContext = vm.Dashboard };
                window.Content = dashboard;
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                Require(dashboard.IsLoaded && dashboard.IsVisible && dashboard.ActualWidth > 0, "native dashboard visual tree");
                Require(dashboard.FindName("PersonnelGrid") is DataGrid, "native dashboard grid");
                Console.WriteLine("NATIVE PROBE CHECKPOINT: dashboard visual tree loaded");
                // Start from the genuinely empty encrypted founder fixture.
                // No fabricated attendance or extra scheduler execution.
                await RecordProbeOperatorActionAsync(vm, "open empty automatic attendance register");
                long registerAudits = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;");
                var autoRegister = vm.Dashboard.AutoRegister;
                var registerCard = FindVisible<Button>(dashboard, b =>
                    ReferenceEquals(b.Command, vm.Dashboard.SelectStatusCommand) &&
                    b.CommandParameter is string parameter && parameter == "__AUTO_PREPARED__");
                Require(registerCard is { IsEnabled: true } &&
                    vm.Dashboard.Counters.Single(x => x.StatusId == "__AUTO_PREPARED__").Count == 0 &&
                    vm.Dashboard.SelectStatusCommand.CanExecute("__AUTO_PREPARED__"),
                    "automatic register empty canonical counter and bound button");
                registerCard!.Command.Execute(registerCard.CommandParameter);
                await WaitForAsync(() => autoRegister.IsOpen && !autoRegister.IsLoading &&
                    FindVisual<NativeAutoPreparedRegisterView>(dashboard) is { IsLoaded: true, IsVisible: true });
                var registerView = FindVisual<NativeAutoPreparedRegisterView>(dashboard)!;
                var registerGrid = (DataGrid)registerView.FindName("RegisterGrid");
                RequireGrid(registerGrid, new[] { "تحديد", "الرقم", "الرقم (ع)", "الاسم", "الموقع",
                    "تاريخ التحضير", "مصدر التحضير", "وقت الاعتماد UTC", "الحالة المحفوظة" },
                    9 + autoRegister.CustomColumns.Count);
                Require(registerView.FlowDirection == FlowDirection.RightToLeft &&
                    autoRegister.LoadError.Length == 0 && autoRegister.Total == 0 &&
                    autoRegister.Rows.Count == 0 && autoRegister.Page == 1 && !autoRegister.HasNext,
                    "automatic register real empty RTL grid without fabricated attendance");
                Require(!autoRegister.ReviewSelectedCommand.CanExecute(null) &&
                    !autoRegister.NextPageCommand.CanExecute(null) &&
                    !autoRegister.PreviousPageCommand.CanExecute(null) && !autoRegister.Review.IsOpen,
                    "automatic register empty selection denies review and pagination");
                ExecuteBoundButton(registerView, autoRegister.SelectVisiblePageCommand);
                Require(autoRegister.SelectedCount == 0 && !autoRegister.ReviewSelectedCommand.CanExecute(null),
                    "automatic register select empty page cannot enable review");
                EnterText(registerView, "بحث في سجل المحضّرين تلقائيا", new string('X', 101));
                ExecuteBoundButton(registerView, autoRegister.SearchCommand);
                await WaitForAsync(() => !autoRegister.IsLoading && autoRegister.LoadError.Length > 0);
                Require(autoRegister.Rows.Count == 0 && autoRegister.Total == 0 &&
                    !autoRegister.ReviewSelectedCommand.CanExecute(null),
                    "automatic register invalid search rejects without stale rows");
                ExecuteBoundButton(registerView, autoRegister.CloseCommand);
                await WaitForAsync(() => !autoRegister.IsOpen && !registerView.IsVisible);
                Require(autoRegister.SearchDraft.Length == 0 && autoRegister.LoadError.Length == 0 &&
                    autoRegister.SelectedCount == 0 && autoRegister.Rows.Count == 0 && !autoRegister.Review.IsOpen &&
                    !autoRegister.SearchCommand.CanExecute(null) && !autoRegister.CloseCommand.CanExecute(null),
                    "automatic register close scrubs state and disables commands");
                Require(vm.Dashboard.IsDataConnected && vm.Dashboard.TotalForce == 0 &&
                    await CountsMatchAsync(db,
                        ("SELECT COUNT(*) FROM AttendanceRecords;", 0),
                        ("SELECT COUNT(*) FROM AuditEvents;", registerAudits)),
                    "automatic register read and invalid search preserve durable records and audit");
                Console.WriteLine("NATIVE AUTO REGISTER EMPTY ACCEPTANCE PASS");
                await RecordProbeOperatorActionAsync(vm, "open daily and monthly rosters");
                await ProbeAttendanceAsync(window, vm);
                await RecordProbeOperatorActionAsync(vm, "open administration and accounts");
                await ProbeAdministrationAsync(window, vm);
                await ProbeAuditDetailAcceptanceAsync(window, vm, db);
                await RecordProbeOperatorActionAsync(vm, "open reports and settings");
                await ProbeReportsAndSettingsAsync(window, vm);
                Require(!vm.Audit.IsDataConnected && vm.Audit.Rows.Count == 0 && vm.Audit.Detail is null &&
                    !vm.Audit.IsDetailOpen, "audit navigation away scrubs loaded detail");
                TraceStage("starting personnel write acceptance");
                await RecordProbeOperatorActionAsync(vm, "open personnel create");
                await ProbePersonnelWritesAsync(window, vm, db);
                await RecordProbeOperatorActionAsync(vm, "open daily attendance write");
                await ProbeAttendanceWritesAsync(window, vm, db, attendanceClock);
                await RecordProbeOperatorActionAsync(vm, "open bounded attendance");
                await ProbeBoundedAttendanceAsync(window, vm, db, attendanceClock);
                await RecordProbeOperatorActionAsync(vm, "archive same-day assignment guard");
                await ProbeSameDayRosterRemovalAsync((ContentControl)window.Content, vm, db);
                await ProbeStatusCatalogueCommitsAsync((ContentControl)window.Content, vm, db);
                await RecordProbeOperatorActionAsync(vm, "audit description acceptance");
                await ProbeAuditDescriptionAcceptanceAsync(window, vm, db);
                TraceStage("personnel, attendance and bounded range acceptance complete; logging out");

                await vm.LogoutAsync();
                Require(vm.IsReady && !vm.IsAuthenticated && !vm.Dashboard.IsDataConnected, "logout scrubs shell");
                Require(!vm.NavigateCommand.CanExecute(NativeScreen.Dashboard) &&
                    !vm.NavigateCommand.CanExecute(NativeScreen.DailyAttendance) &&
                    !vm.NavigateCommand.CanExecute(NativeScreen.MonthlyAttendance), "post-logout navigation denied");
                Require(!vm.DailyAttendance.IsDataConnected && vm.DailyAttendance.Rows.Count == 0 &&
                    !vm.MonthlyAttendance.IsDataConnected && vm.MonthlyAttendance.Rows.Count == 0,
                    "logout scrubs both attendance rosters");
                Require(!vm.Administration.IsDataConnected && vm.Administration.Rows.Count == 0 &&
                    !vm.Accounts.IsDataConnected && vm.Accounts.Rows.Count == 0 &&
                    !vm.Audit.IsDataConnected && vm.Audit.Rows.Count == 0,
                    "logout scrubs administrative account and audit data");
                Require(!vm.NavigateCommand.CanExecute(NativeScreen.Administration) &&
                    !vm.NavigateCommand.CanExecute(NativeScreen.Accounts) &&
                    !vm.NavigateCommand.CanExecute(NativeScreen.AuditLog), "logout denies administrative navigation");
                Require(!vm.Settings.Overview.HasSnapshot && !vm.Settings.Diagnostics.HasInformation &&
                    vm.Settings.Diagnostics.Integrity is null && !vm.NavigateCommand.CanExecute(NativeScreen.Settings) &&
                    !vm.NavigateCommand.CanExecute(NativeScreen.Reports), "logout scrubs settings and denies reports");
                Require(backend.LastIssued is { } issued &&
                    await new BridgeSharedServices(db).ResolveSessionAsync(issued.SessionNonce) is null,
                    "independent durable revocation");
                using (var connection = db.CreateOpenConnection())
                using (var cmd = connection.CreateCommand())
                {
                    cmd.CommandText = "SELECT COUNT(*) FROM UserSessions WHERE RevokedFlag=0;";
                    Require(Convert.ToInt64(await cmd.ExecuteScalarAsync()) == 0, "no active durable sessions");
                    cmd.CommandText = "SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='AUTH_LOGIN_SUCCESS';";
                    Require(Convert.ToInt64(await cmd.ExecuteScalarAsync()) == 1, "one canonical login audit");
                    cmd.CommandText = "SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='AUTH_LOGOUT';";
                    Require(Convert.ToInt64(await cmd.ExecuteScalarAsync()) == 1, "one canonical logout audit");
                }
                await ProbeScheduledRangesAsync(db);
                using var file = File.OpenRead(path);
                byte[] header = new byte[16];
                file.ReadExactly(header);
                Require(!header.AsSpan().SequenceEqual("SQLite format 3\0"u8), "encrypted database header");
            }
            finally
            {
                TraceStage("closing window and draining operations");
                window.Close();
                await operations.StopAndDrainAsync();
                TraceStage("operation drain complete");
            }
        }
        finally { Directory.Delete(folder, recursive: true); }
    }

    private static async Task RunBulkAsync(System.Windows.Application app, bool movementsOnly = false, bool combined = false, bool archiveRolesOnly = false, bool externalBatchOnly = false, bool siteCommitsOnly = false, bool rosterCommitsOnly = false, bool populatedRoster = false, bool importPreviewOnly = false, bool importCommit = false, bool importIssuesExport = false, bool rosterExportRoute = false, bool rosterExportCancel = false, bool accountReviewOnly = false, bool accountCommit = false, bool accountRolesOnly = false, bool accountPasswordOnly = false, bool accountLifecycleOnly = false)
    {
        foreach (string dictionary in new[] { "Themes/Light.xaml", "Themes/Controls.xaml", "Views/NativeSectionTemplates.xaml" })
            app.Resources.MergedDictionaries.Add(new ResourceDictionary
            {
                Source = new Uri("/AlTamam.NativeDesktop.Pilot;component/" + dictionary, UriKind.Relative)
            });
        string folder = Path.Combine(Path.GetTempPath(), "altamam-native-bulk-probe-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            // The writer rejects the live database directory and its children.
            string dataFolder = Directory.CreateDirectory(Path.Combine(folder, "data")).FullName;
            string outputFolder = Directory.CreateDirectory(Path.Combine(folder, "reports")).FullName;
            using var db = new AlTamamDbContext(Path.Combine(dataFolder, "fixture.db"),
                Convert.ToHexString(RandomNumberGenerator.GetBytes(32)), useConnectionPooling: false);
            await db.InitializeAsync();
            var services = new BridgeSharedServices(db);
            var backend = new FixtureBackend(services);
            var operations = new NativeOperationDrainGate();
            var bulkVm = new NativeShellViewModel();
            await bulkVm.InitializeAuthenticationAsync(backend);
            var clock = new FixtureAttendanceClock();
            bulkVm.AttachDashboardReader(new NativeSqlCipherDashboardReader(services, db, operations, clock));
            var presenter = new ContentControl { DataContext = bulkVm };
            presenter.SetBinding(ContentControl.ContentProperty, new Binding(nameof(NativeShellViewModel.CurrentPage))
            { Mode = BindingMode.OneWay });
            var window = new Window { Width = 1200, Height = 760, Content = presenter,
                FlowDirection = FlowDirection.RightToLeft, DataContext = bulkVm };
            try
            {
                string secret = "AaZ123" + Convert.ToHexString(RandomNumberGenerator.GetBytes(12));
                Require(await bulkVm.LoginAsync("bulk-founder", secret, secret) &&
                    bulkVm.IsAuthenticated && bulkVm.ActiveRole == UserRole.GeneralAdministration,
                    "bulk fixture canonical founder login");
                window.Show();
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                await RecordProbeOperatorActionAsync(bulkVm, "bulk fixture open administration");
                Require(bulkVm.NavigateCommand.CanExecute(NativeScreen.Administration), "bulk fixture administration authorized");
                bulkVm.NavigateCommand.Execute(NativeScreen.Administration);
                await WaitForAsync(() => bulkVm.Administration.IsDataConnected && !bulkVm.Administration.IsLoading &&
                    FindVisual<NativePersonnelDirectoryView>(presenter) is { IsLoaded: true, IsVisible: true });
                var mutation = bulkVm.Administration.Mutation;
                for (int i = 1; i <= 3; i++)
                {
                    await RecordProbeOperatorActionAsync(bulkVm, "bulk fixture create person " + i);
                    ExecuteBoundButton(presenter, bulkVm.Administration.OpenCreateCommand);
                    await WaitForAsync(() => mutation.IsOpen && mutation.IsCreate &&
                        FindVisible<TextBox>(presenter, t => System.Windows.Automation.AutomationProperties.GetName(t) ==
                            "اسم الفرد الكامل") is not null);
                    EnterText(presenter, "اسم الفرد الكامل", "فرد جماعي اختباري " + i);
                    EnterText(presenter, "الرقم العسكري الثابت", (923450 + i).ToString(CultureInfo.InvariantCulture));
                    ExecuteBoundButton(presenter, mutation.PreviewCommand);
                    await WaitForAsync(() => !mutation.IsBusy);
                    Require(mutation.HasPreview && mutation.CanConfirm, "bulk fixture person preview");
                    ExecuteBoundButton(presenter, mutation.ConfirmCommand);
                    await WaitForAsync(() => !mutation.IsBusy);
                    Require(mutation.HasReceipt && !mutation.HasUnverifiedCommit, "bulk fixture verified person creation");
                    ExecuteBoundButton(presenter, mutation.CloseCommand);
                    await WaitForAsync(() => !mutation.IsOpen && bulkVm.Administration.IsDataConnected &&
                        !bulkVm.Administration.IsLoading && bulkVm.Administration.Rows.Count == i);
                }
                Require(await CountsMatchAsync(db,
                        ("SELECT COUNT(*) FROM Persons;", 3),
                        ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='PERSON_CREATE';", 3)),
                    "three real fixture persons");
                if (accountLifecycleOnly)
                {
                    await ProbeAccountLifecycleAsync(presenter, bulkVm, db, services, backend, secret);
                    return;
                }
                if (accountPasswordOnly)
                {
                    await ProbeAccountPasswordAsync(presenter, bulkVm, db, services, backend, secret);
                    return;
                }
                if (accountRolesOnly)
                {
                    await ProbeAccountRolesAsync(presenter, bulkVm, db, services, backend, outputFolder);
                    return;
                }
                if (accountReviewOnly)
                {
                    string? accountPassword = accountCommit
                        ? "AaZ123" + Convert.ToHexString(RandomNumberGenerator.GetBytes(12)) : null;
                    if (accountCommit)
                        await ProbeAccountCreateReviewAsync(presenter, bulkVm, db, accountPassword);
                    else
                        await ProbeAccountCreateReviewAsync(presenter, bulkVm, db);
                    await bulkVm.LogoutAsync();
                    Require(!bulkVm.IsAuthenticated && !bulkVm.Accounts.IsDataConnected &&
                        bulkVm.Accounts.Rows.Count == 0 && !bulkVm.Accounts.Create.IsOpen &&
                        bulkVm.Accounts.Create.People.Count == 0 && bulkVm.Accounts.Create.Prepared is null &&
                        !bulkVm.NavigateCommand.CanExecute(NativeScreen.Accounts) &&
                        await services.ResolveSessionAsync(backend.LastIssued!.SessionNonce) is null &&
                        await CountsMatchAsync(db,
                            ("SELECT COUNT(*) FROM UserSessions WHERE RevokedFlag=0;", 0),
                            ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='AUTH_LOGOUT';", 1)),
                        "account review durable logout scrubs identities");
                    if (accountCommit)
                    {
                        Require(await bulkVm.LoginAsync("probe-supervisor-edited", accountPassword!) &&
                            bulkVm.ActiveRole == UserRole.Supervisor && !bulkVm.CanManageAccounts &&
                            !bulkVm.NavigateCommand.CanExecute(NativeScreen.Accounts) &&
                            !bulkVm.Accounts.CanRead && bulkVm.Accounts.Rows.Count == 0,
                            "account commit real supervisor credentials and user-management denial");
                        await bulkVm.LogoutAsync();
                        Require(!bulkVm.IsAuthenticated &&
                            await services.ResolveSessionAsync(backend.LastIssued!.SessionNonce) is null &&
                            await CountsMatchAsync(db,
                                ("SELECT COUNT(*) FROM UserSessions WHERE RevokedFlag=0;", 0),
                                ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='AUTH_LOGOUT';", 2)),
                            "account commit supervisor durable logout");
                        Console.WriteLine("NATIVE ACCOUNT CREATE COMMIT ACCEPTANCE PASS");
                    }
                    return;
                }
                await RecordProbeOperatorActionAsync(bulkVm, "bulk initial selection");
                Require(bulkVm.NavigateCommand.CanExecute(NativeScreen.DailyAttendance), "bulk daily navigation authorized");
                bulkVm.NavigateCommand.Execute(NativeScreen.DailyAttendance);
                var daily = bulkVm.DailyAttendance;
                await WaitForAsync(() => daily.IsDataConnected && !daily.IsLoading &&
                    daily.Rows.Count == 3 && FindVisual<NativeDailyAttendanceView>(presenter) is { IsLoaded: true, IsVisible: true });
                var grid = (DataGrid)FindVisual<NativeDailyAttendanceView>(presenter)!.FindName("DailyGrid");
                RequireGrid(grid, new[] { "الرقم", "الرقم (ع)", "الرتبة", "الاسم", "الموقع", "الحالة" },
                    6 + daily.CustomColumns.Count, 3);
                Require(grid.SelectionMode == DataGridSelectionMode.Extended && daily.Rows.All(row => row.IsUnprepared),
                    "real extended grid and unprepared rows");
                var selectedIds = daily.Rows.OrderBy(row => row.ServiceNumberA, StringComparer.Ordinal)
                    .Take(2).Select(row => row.PersonId).ToHashSet(StringComparer.Ordinal);
                grid.UnselectAll();
                foreach (var row in daily.Rows.Where(row => selectedIds.Contains(row.PersonId)))
                    grid.SelectedItems.Add(row);
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                Require(daily.SelectedCount == 2 && grid.SelectedItems.Count == 2, "two real grid selections");
                ExecuteBoundButton(presenter, daily.ReviewSelectedCommand);
                var review = daily.Review;
                await WaitForAsync(() => review.IsOpen && !review.IsBusy);
                Require(review.IsInitial && review.SelectedCount == 2, "homogeneous initial group review");
                ChooseAttendanceStatus(presenter, review, "STS-PRESENT");
                ExecuteBoundButton(presenter, review.PreviewCommand);
                await WaitForAsync(() => !review.IsBusy);
                Require(review.HasPreview && review.PreviewPersons.Count == 2 &&
                    selectedIds.SetEquals(review.PreviewPersons.Select(row => row.PersonId)) &&
                    review.PreviewPersons.All(row => row.PreviousStatusId == ""),
                    "group preview contains exactly selected identities");
                Require(await CountsMatchAsync(db,
                        ("SELECT COUNT(*) FROM AttendanceRecords;", 0),
                        ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='ATTENDANCE_COMMIT';", 0)),
                    "group initial preview writes no attendance or audit");
                ExecuteBoundButton(presenter, review.ConfirmCommand);
                await WaitForAsync(() => !review.IsBusy);
                Require(review.IsCompleted && !review.HasUnverifiedCommit && review.CommittedCount == 2 &&
                    !review.ConfirmCommand.CanExecute(null), "group initial receipt verifies two commits");
                Require(await CountsMatchAsync(db,
                        ("SELECT COUNT(*) FROM AttendanceRecords WHERE StatusId='STS-PRESENT' AND RevisionNumber=1;", 2),
                        ("SELECT COUNT(*) FROM AttendanceRecords;", 2),
                        ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='ATTENDANCE_COMMIT';", 2)),
                    "group initial exactly two records and audits");
                ExecuteBoundButton(presenter, review.CancelCommand);
                await WaitForAsync(() => !review.IsOpen && daily.IsDataConnected && !daily.IsLoading &&
                    daily.Rows.Count == 3 && daily.Rows.Count(row => row.IsUnprepared) == 1);

                await RecordProbeOperatorActionAsync(bulkVm, "bulk mixed and revision selection");
                grid.UnselectAll();
                grid.SelectAll();
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                Require(daily.SelectedCount == 0 && grid.SelectedItems.Count == 0 &&
                    !daily.ReviewSelectedCommand.CanExecute(null) && !review.IsOpen,
                    "mixed prepared and unprepared selection rejected");
                foreach (var row in daily.Rows.Where(row => selectedIds.Contains(row.PersonId)))
                    grid.SelectedItems.Add(row);
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                Require(daily.SelectedCount == 2 && daily.ReviewSelectedCommand.CanExecute(null),
                    "homogeneous prepared selection available");
                ExecuteBoundButton(presenter, daily.ReviewSelectedCommand);
                await WaitForAsync(() => review.IsOpen && !review.IsBusy);
                Require(!review.IsInitial && review.SelectedCount == 2, "homogeneous group revision review");
                ChooseAttendanceStatus(presenter, review, "STS-ABSENT");
                ExecuteBoundButton(presenter, review.PreviewCommand);
                await WaitForAsync(() => !review.IsBusy);
                Require(review.HasPreview && review.PreviewPersons.Count == 2 &&
                    selectedIds.SetEquals(review.PreviewPersons.Select(row => row.PersonId)) &&
                    review.PreviewPersons.All(row => row.PreviousStatusId == "STS-PRESENT"),
                    "group revision preview retains selected previous statuses");
                Require(await CountsMatchAsync(db,
                        ("SELECT COUNT(*) FROM AttendanceRecords WHERE StatusId='STS-PRESENT' AND RevisionNumber=1;", 2),
                        ("SELECT COUNT(*) FROM AttendanceRevisions;", 0)),
                    "group revision preview preserves original records");
                ExecuteBoundButton(presenter, review.ConfirmCommand);
                await WaitForAsync(() => !review.IsBusy);
                Require(review.IsCompleted && !review.HasUnverifiedCommit && review.CommittedCount == 2 &&
                    !review.ConfirmCommand.CanExecute(null), "group revision verified receipt");
                Require(await CountsMatchAsync(db,
                        ("SELECT COUNT(*) FROM AttendanceRecords WHERE StatusId='STS-ABSENT' AND RevisionNumber=2;", 2),
                        ("SELECT COUNT(*) FROM AttendanceRecords;", 2),
                        ("SELECT COUNT(*) FROM AttendanceRevisions WHERE BeforeStatusId='STS-PRESENT' AND AfterStatusId='STS-ABSENT';", 2),
                        ("SELECT COUNT(*) FROM AttendanceRevisions;", 2),
                        ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='ATTENDANCE_REVISE';", 2),
                        ("SELECT COUNT(*) FROM Persons p WHERE NOT EXISTS (SELECT 1 FROM AttendanceRecords a WHERE a.PersonId=p.PersonId) AND p.CurrentServiceNumberA='923453';", 1)),
                    "group revision exactly two durable histories and excluded third person");
                ExecuteBoundButton(presenter, review.CancelCommand);
                await WaitForAsync(() => !review.IsOpen && daily.IsDataConnected && !daily.IsLoading &&
                    daily.Rows.Count == 3 && daily.Rows.Count(row => row.IsUnprepared) == 1);
                Require(daily.Rows.Where(row => !row.IsUnprepared).Select(row => row.PersonId).ToHashSet(StringComparer.Ordinal).SetEquals(selectedIds),
                    "group roster readback retains exact selected identities");
                if (rosterExportRoute)
                {
                    if (rosterExportCancel)
                        await ProbeRosterExportCancelAsync(presenter, bulkVm, db, outputFolder);
                    else
                        await ProbeRosterExportRouteAsync(presenter, bulkVm, db, outputFolder);
                    await bulkVm.LogoutAsync();
                    Require(!bulkVm.IsAuthenticated && !bulkVm.MonthlyAttendance.IsRosterExportEntry &&
                        !bulkVm.MonthlyAttendance.IsDataConnected && bulkVm.MonthlyAttendance.Rows.Count == 0 &&
                        !bulkVm.MonthlyAttendance.Excel.IsOpen && bulkVm.MonthlyAttendance.Excel.Receipt is null &&
                        !bulkVm.OpenRosterExportCommand.CanExecute(null) &&
                        await services.ResolveSessionAsync(backend.LastIssued!.SessionNonce) is null &&
                        await CountsMatchAsync(db,
                            ("SELECT COUNT(*) FROM UserSessions WHERE RevokedFlag=0;", 0),
                            ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='AUTH_LOGOUT';", 1)),
                        "roster export route durable logout scrubs scope");
                    return;
                }
                if (importPreviewOnly)
                {
                    await RecordProbeOperatorActionAsync(bulkVm, "import preview partition open administration");
                    Require(bulkVm.NavigateCommand.CanExecute(NativeScreen.Administration), "import preview administration authorized");
                    bulkVm.NavigateCommand.Execute(NativeScreen.Administration);
                    await WaitForAsync(() => ReferenceEquals(presenter.Content, bulkVm.Administration) &&
                        bulkVm.Administration.IsDataConnected && !bulkVm.Administration.IsLoading &&
                        FindVisual<NativePersonnelDirectoryView>(presenter) is { IsLoaded: true, IsVisible: true });
                    if (importIssuesExport)
                        await ProbeNativeImportCommitAsync(presenter, bulkVm, db, outputFolder);
                    else if (importCommit)
                        await ProbeNativeImportCommitAsync(presenter, bulkVm, db);
                    else
                        await ProbeNativeImportPreviewAsync(presenter, bulkVm, db);
                    await bulkVm.LogoutAsync();
                    Require(!bulkVm.IsAuthenticated && !bulkVm.Administration.IsDataConnected &&
                        bulkVm.Administration.Rows.Count == 0 && !bulkVm.Administration.ExcelImport.IsOpen &&
                        bulkVm.Administration.ExcelImport.Review is null &&
                        bulkVm.Administration.ExcelImport.Receipt is null && !bulkVm.Administration.ImportHistory.IsOpen &&
                        bulkVm.Administration.ImportHistory.Batches.Count == 0 && bulkVm.Administration.ImportHistory.SelectedDetail is null &&
                        bulkVm.Administration.ImportHistory.ExportReceipt is null && !bulkVm.Administration.ImportHistory.CanExport &&
                        await services.ResolveSessionAsync(backend.LastIssued!.SessionNonce) is null &&
                        await CountsMatchAsync(db,
                            ("SELECT COUNT(*) FROM UserSessions WHERE RevokedFlag=0;", 0),
                            ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='AUTH_LOGOUT';", 1)),
                        "import preview durable logout scrubs review");
                    return;
                }
                if (rosterCommitsOnly)
                {
                    await RecordProbeOperatorActionAsync(bulkVm, "roster commits partition open administration");
                    Require(bulkVm.NavigateCommand.CanExecute(NativeScreen.Administration), "roster commits administration authorized");
                    bulkVm.NavigateCommand.Execute(NativeScreen.Administration);
                    await WaitForAsync(() => ReferenceEquals(presenter.Content, bulkVm.Administration) &&
                        bulkVm.Administration.IsDataConnected && !bulkVm.Administration.IsLoading &&
                        FindVisual<NativePersonnelDirectoryView>(presenter) is { IsLoaded: true, IsVisible: true });
                    if (populatedRoster)
                        await ProbeRosterColumnCommitsAsync(presenter, bulkVm, db, populated: true);
                    else
                        await ProbeRosterColumnCommitsAsync(presenter, bulkVm, db);
                    await bulkVm.LogoutAsync();
                    Require(!bulkVm.IsAuthenticated && !bulkVm.Administration.IsDataConnected &&
                        bulkVm.Administration.Rows.Count == 0 && !bulkVm.Administration.ColumnLayout.IsOpen &&
                        bulkVm.Administration.ColumnLayout.Rows.Count == 0 &&
                        await services.ResolveSessionAsync(backend.LastIssued!.SessionNonce) is null &&
                        await CountsMatchAsync(db,
                            ("SELECT COUNT(*) FROM UserSessions WHERE RevokedFlag=0;", 0),
                            ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='AUTH_LOGOUT';", 1)),
                        "roster commits logout revokes session and scrubs layout");
                    return;
                }
                if (siteCommitsOnly)
                {
                    await RecordProbeOperatorActionAsync(bulkVm, "site commits partition open administration");
                    Require(bulkVm.NavigateCommand.CanExecute(NativeScreen.Administration), "site commits administration authorized");
                    bulkVm.NavigateCommand.Execute(NativeScreen.Administration);
                    await WaitForAsync(() => ReferenceEquals(presenter.Content, bulkVm.Administration) &&
                        bulkVm.Administration.IsDataConnected && !bulkVm.Administration.IsLoading &&
                        FindVisual<NativePersonnelDirectoryView>(presenter) is { IsLoaded: true, IsVisible: true });
                    // Reproduce a prior scenario's retained search before selecting the new identity.
                    await bulkVm.Administration.SearchAsync("923451");
                    Require(bulkVm.Administration.Rows.Count == 1 &&
                        bulkVm.Administration.SearchDraft == "923451", "site commits starts with unrelated retained search");
                    await RecordProbeOperatorActionAsync(bulkVm, "historical site rename and retirement commit");
                    await ProbeRosterLayoutReviewAsync(presenter, bulkVm, db);
                    await ProbeSiteCommitsAsync(presenter, bulkVm, db, backend.LastIssued!.UserId);
                    await bulkVm.LogoutAsync();
                    Require(!bulkVm.IsAuthenticated && !bulkVm.Administration.IsDataConnected &&
                        bulkVm.Administration.Rows.Count == 0 && bulkVm.Administration.SiteCatalog.Sites.Count == 0 &&
                        await services.ResolveSessionAsync(backend.LastIssued!.SessionNonce) is null &&
                        await CountsMatchAsync(db,
                            ("SELECT COUNT(*) FROM UserSessions WHERE RevokedFlag=0;", 0),
                            ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='AUTH_LOGOUT';", 1)),
                        "site commits logout revokes session and scrubs directory");
                    return;
                }
                if (externalBatchOnly)
                {
                    await RecordProbeOperatorActionAsync(bulkVm, "external batch partition open administration");
                    Require(bulkVm.NavigateCommand.CanExecute(NativeScreen.Administration), "external batch administration authorized");
                    bulkVm.NavigateCommand.Execute(NativeScreen.Administration);
                    await WaitForAsync(() => ReferenceEquals(presenter.Content, bulkVm.Administration) &&
                        bulkVm.Administration.IsDataConnected && !bulkVm.Administration.IsLoading &&
                        FindVisual<NativePersonnelDirectoryView>(presenter) is { IsLoaded: true, IsVisible: true });
                    await bulkVm.Administration.SelectSiteAsync("");
                    await ProbeBulkExternalTransferAcceptanceAsync(presenter, bulkVm, db, services, backend.LastIssued!);
                    var staleMovement = await ProbeMovementArchiveReadbackAsync(presenter, bulkVm, db, external: true);
                    await bulkVm.LogoutAsync();
                    await VerifyMovementArchiveLogoutAsync(bulkVm.Administration.Archive, staleMovement);
                    Require(!bulkVm.IsAuthenticated && !daily.IsDataConnected && daily.Rows.Count == 0 &&
                        daily.SelectedCount == 0 && !daily.ReviewSelectedCommand.CanExecute(null) &&
                        await services.ResolveSessionAsync(backend.LastIssued!.SessionNonce) is null &&
                        await CountsMatchAsync(db,
                            ("SELECT COUNT(*) FROM UserSessions WHERE RevokedFlag=0;", 0),
                            ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='AUTH_LOGOUT';", 1)),
                        "external batch partition durable founder logout and scrubbed attendance");
                    return;
                }
                if (archiveRolesOnly)
                {
                    // Keep the real UI-created identities and historical attendance, but isolate the
                    // cumulative archive role checks from the long movement/report process.
                    await RecordProbeOperatorActionAsync(bulkVm, "archive partition open administration");
                    Require(bulkVm.NavigateCommand.CanExecute(NativeScreen.Administration), "archive partition administration authorized");
                    bulkVm.NavigateCommand.Execute(NativeScreen.Administration);
                    await WaitForAsync(() => ReferenceEquals(presenter.Content, bulkVm.Administration) &&
                        bulkVm.Administration.IsDataConnected && !bulkVm.Administration.IsLoading &&
                        FindVisual<NativePersonnelDirectoryView>(presenter) is { IsLoaded: true, IsVisible: true });
                    await bulkVm.Administration.SelectSiteAsync("");
                    await ProbeBulkInternalTransferAcceptanceAsync(presenter, bulkVm, db);
                    await ProbeMovementArchiveReadbackAsync(presenter, bulkVm, db, external: false);
                    await RecordProbeOperatorActionAsync(bulkVm, "mixed roster archive batch");
                    await ProbeMixedRosterArchiveAsync(presenter, bulkVm, db, backend.LastIssued!.UserId);
                    await RecordProbeOperatorActionAsync(bulkVm, "archive role and session boundary");
                    await ProbeArchiveRoleSessionAsync(presenter, bulkVm, db, services, backend, operations);
                    Require(!bulkVm.IsAuthenticated && !daily.IsDataConnected && daily.Rows.Count == 0 &&
                        daily.SelectedCount == 0 && !daily.ReviewSelectedCommand.CanExecute(null) &&
                        await CountsMatchAsync(db,
                            ("SELECT COUNT(*) FROM UserSessions WHERE RevokedFlag=0;", 0),
                            ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='AUTH_LOGOUT';", 3)),
                        "archive partition three durable logouts and scrubbed attendance");
                    return;
                }
                if (!movementsOnly)
                {
                    await RecordProbeOperatorActionAsync(bulkVm, "monthly Excel export");
                    await ProbeMonthlyExcelAsync(presenter, bulkVm, db, outputFolder);
                }
                // Both mandatory partitions use real UI-created persons and
                // attendance revisions and publish a real individual workbook.
                await RecordProbeOperatorActionAsync(bulkVm, "individual historical report");
                await ProbeIndividualExcelAsync(presenter, bulkVm, db, outputFolder);
                await RecordProbeOperatorActionAsync(bulkVm, "group historical report");
                if (movementsOnly)
                    await ProbeGroupExcelAsync(presenter, bulkVm, db, outputFolder, movementFixtureOnly: true);
                else
                    await ProbeGroupExcelAsync(presenter, bulkVm, db, outputFolder);
                if (movementsOnly || combined)
                {
                    await ProbeCrossSiteGroupAsync(presenter, bulkVm, db, outputFolder);
                    await ProbeGroupMovementAsync(presenter, bulkVm, db, outputFolder);
                    await ProbeGroupExternalMovementAsync(presenter, bulkVm, db, outputFolder);
                    await ProbeGroupSeparationAsync(presenter, bulkVm, db, outputFolder);
                    if (movementsOnly && !combined)
                    {
                        await RecordProbeOperatorActionAsync(bulkVm, "eligible roster archive with linked account");
                        await ProbeEligibleRosterArchiveAsync(presenter, bulkVm, db, backend.LastIssued!.UserId);
 
                    }
                }
                // Run only in the isolated bulk partition after all prior
                // reports. The third active person has never been prepared.
                // Use the real scheduler algorithm on today's business date,
                // not future simulated dates or fabricated attendance rows.
                if (!movementsOnly && !combined)
                {
                    await RecordProbeOperatorActionAsync(bulkVm, "prepare populated automatic register fixture");
                    string autoDate = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                    Require(await CountsMatchAsync(db,
                            ("SELECT COUNT(*) FROM AttendanceRecords WHERE StatusId='STS-ABSENT' AND RevisionNumber=2;", 2),
                            ("SELECT COUNT(*) FROM AttendanceRecords;", 2),
                            ("SELECT COUNT(*) FROM AutoAttendanceRuns;", 0)),
                        "populated register fixture retains two reviewed manual records");
                    using (var autoConnection = db.CreateOpenConnection())
                    using (var autoCommand = autoConnection.CreateCommand())
                    {
                        autoCommand.CommandText = """
                            INSERT INTO AppSettings(SettingKey,SettingValue,UpdatedAtUtc)
                            VALUES($key,'STS-PRESENT',$now)
                            ON CONFLICT(SettingKey) DO UPDATE SET SettingValue=excluded.SettingValue,UpdatedAtUtc=excluded.UpdatedAtUtc;
                            """;
                        autoCommand.Parameters.AddWithValue("$key", AutoAttendancePolicyService.DefaultStatusKey);
                        autoCommand.Parameters.AddWithValue("$now", clock.GetUtcNow().ToString("O", CultureInfo.InvariantCulture));
                        await autoCommand.ExecuteNonQueryAsync();
                    }
                    var autoScheduler = new AutoAttendanceService(db, clock);
                    var autoRun = await autoScheduler.RunForDateAsync(DateOnly.ParseExact(autoDate, "yyyy-MM-dd", CultureInfo.InvariantCulture), isCatchUp: false);
                    Require(!autoRun.WasAlreadyCompleted && !autoRun.BlockedClosedDay &&
                        autoRun.DefaultedCount == 1 && autoRun.CopiedCount == 1 &&
                        autoRun.SkippedManualCount == 2 && autoRun.FailedCount == 0,
                        "populated register canonical scheduler prepares only omitted identity");
                    string autoId, autoCommitted, autoStatusName;
                    using (var autoConnection = db.CreateOpenConnection())
                    using (var autoCommand = autoConnection.CreateCommand())
                    {
                        autoCommand.CommandText = """
                            SELECT p.PersonId,a.CommittedAtUtc,a.StatusNameSnapshot
                            FROM AttendanceRecords a JOIN Persons p ON p.PersonId=a.PersonId
                            WHERE p.CurrentServiceNumberA='923453' AND a.AttendanceLocalDate=$date
                              AND a.StatusId='STS-PRESENT' AND a.Source='08h-auto'
                              AND a.IdempotencyKey LIKE 'AUTO08H-%' AND a.CreatedByUserId='USR-SYSTEM'
                              AND a.RevisionNumber=1;
                            """;
                        autoCommand.Parameters.AddWithValue("$date", autoDate);
                        using var autoReader = await autoCommand.ExecuteReaderAsync();
                        Require(await autoReader.ReadAsync(), "populated register durable scheduler evidence matches omitted identity");
                        autoId = autoReader.GetString(0);
                        autoCommitted = autoReader.GetString(1);
                        autoStatusName = autoReader.GetString(2);
                        Require(!await autoReader.ReadAsync(), "populated register fixture has exactly one automatic record");
                    }
                    await RecordProbeOperatorActionAsync(bulkVm, "open populated automatic attendance register");
                    bulkVm.NavigateCommand.Execute(NativeScreen.Dashboard);
                    var autoDashboard = bulkVm.Dashboard;
                    await WaitForAsync(() => ReferenceEquals(presenter.Content, autoDashboard) &&
                        autoDashboard.IsDataConnected && !autoDashboard.IsLoading &&
                        FindVisual<NativeDashboardView>(presenter) is { IsLoaded: true, IsVisible: true });
                    var autoDashboardView = FindVisual<NativeDashboardView>(presenter)!;
                    var autoCard = FindVisible<Button>(autoDashboardView, b =>
                        ReferenceEquals(b.Command, autoDashboard.SelectStatusCommand) &&
                        b.CommandParameter is string parameter && parameter == "__AUTO_PREPARED__");
                    Require(autoCard is { IsEnabled: true } && autoDashboard.TotalForce == 3 &&
                        autoDashboard.Counters.Single(x => x.StatusId == "__AUTO_PREPARED__").Count == 1,
                        "populated register actual dashboard automatic counter");
                    long autoAudits = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;");
                    autoCard!.Command.Execute(autoCard.CommandParameter);
                    var populatedRegister = autoDashboard.AutoRegister;
                    await WaitForAsync(() => populatedRegister.IsOpen && !populatedRegister.IsLoading &&
                        FindVisual<NativeAutoPreparedRegisterView>(autoDashboardView) is { IsLoaded: true, IsVisible: true });
                    var populatedView = FindVisual<NativeAutoPreparedRegisterView>(autoDashboardView)!;
                    var populatedGrid = (DataGrid)populatedView.FindName("RegisterGrid");
                    RequireGrid(populatedGrid, new[] { "تحديد", "الرقم", "الرقم (ع)", "الاسم", "الموقع",
                        "تاريخ التحضير", "مصدر التحضير", "وقت الاعتماد UTC", "الحالة المحفوظة" },
                        9 + populatedRegister.CustomColumns.Count, 1);
                    Require(populatedView.FlowDirection == FlowDirection.RightToLeft &&
                        populatedRegister.Total == 1 && populatedRegister.Page == 1 && !populatedRegister.HasNext &&
                        populatedRegister.LoadError.Length == 0 &&
                        populatedGrid.Items[0] is NativeAutoRegisterRow autoRow &&
                        autoRow.PersonId == autoId && autoRow.ServiceNumberA == "923453" &&
                        autoRow.Name == "فرد جماعي اختباري 3" && autoRow.SavedBusinessDate == autoDate &&
                        autoRow.AutoSource == "تحضير تلقائي 08:00" &&
                        autoRow.CommittedAtUtc == autoCommitted && autoRow.SavedStatusId == "STS-PRESENT" &&
                        autoRow.StatusName == autoStatusName,
                        "populated register real RTL grid matches persisted scheduler record");
                    ExecuteBoundButton(populatedView, populatedRegister.SelectVisiblePageCommand);
                    Require(populatedRegister.SelectedCount == 1 && populatedRegister.Rows.Single().IsSelected &&
                        populatedRegister.ReviewSelectedCommand.CanExecute(null), "populated register selects exactly automatic identity");
                    ExecuteBoundButton(populatedView, populatedRegister.CloseCommand);
                    Require(populatedRegister.IsOpen && populatedRegister.SelectedCount == 1 &&
                        populatedRegister.LoadError.Length > 0 && !populatedRegister.Review.IsOpen,
                        "populated register selection cannot close without clearing");
                    ExecuteBoundButton(populatedView, populatedRegister.ClearSelectionCommand);
                    Require(populatedRegister.SelectedCount == 0 && !populatedRegister.ReviewSelectedCommand.CanExecute(null),
                        "populated register clearing selection denies review");
                    EnterText(populatedView, "بحث في سجل المحضّرين تلقائيا", "923451");
                    ExecuteBoundButton(populatedView, populatedRegister.SearchCommand);
                    await WaitForAsync(() => !populatedRegister.IsLoading);
                    Require(populatedRegister.Total == 0 && populatedRegister.Rows.Count == 0 &&
                        populatedRegister.LoadError.Length == 0 && !populatedRegister.ReviewSelectedCommand.CanExecute(null),
                        "populated register exact search excludes manual identity");
                    ExecuteBoundButton(populatedView, populatedRegister.ClearSearchCommand);
                    await WaitForAsync(() => !populatedRegister.IsLoading);
                    Require(populatedRegister.Total == 1 && populatedRegister.Rows.Single().PersonId == autoId,
                        "populated register clear search restores exact automatic identity");
                    ExecuteBoundButton(populatedView, populatedRegister.CloseCommand);
                    await WaitForAsync(() => !populatedRegister.IsOpen && !populatedView.IsVisible);
                    Require(populatedRegister.Rows.Count == 0 && populatedRegister.SelectedCount == 0 &&
                        populatedRegister.SearchDraft.Length == 0 && !populatedRegister.ReviewSelectedCommand.CanExecute(null) &&
                        autoDashboard.TotalForce == 3 &&
                        await CountsMatchAsync(db,
                            ("SELECT COUNT(*) FROM AttendanceRecords;", 3),
                            ("SELECT COUNT(*) FROM AttendanceRecords WHERE StatusId='STS-ABSENT' AND RevisionNumber=2;", 2),
                            ("SELECT COUNT(*) FROM AttendanceRecords WHERE Source='08h-auto' AND StatusId='STS-PRESENT' AND RevisionNumber=1;", 1),
                            ("SELECT COUNT(*) FROM AttendanceRevisions;", 2),
                            ("SELECT COUNT(*) FROM AutoAttendanceRuns;", 1),
                            ("SELECT COUNT(*) FROM AuditEvents;", autoAudits)),
                        "populated register close clears selection and preserves durable records");
                    Console.WriteLine("NATIVE AUTO REGISTER POPULATED ACCEPTANCE PASS");
                    // Extend the already accepted populated register, only
                    // after the original read/close assertions have passed.
                    await RecordProbeOperatorActionAsync(bulkVm, "review automatic attendance correction");
                    long revisionAudits = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='ATTENDANCE_REVISE';");
                    long revisionAllAudits = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;");
                    autoCard.Command.Execute(autoCard.CommandParameter);
                    await WaitForAsync(() => populatedRegister.IsOpen && !populatedRegister.IsLoading &&
                        FindVisual<NativeAutoPreparedRegisterView>(autoDashboardView) is { IsLoaded: true, IsVisible: true });
                    populatedView = FindVisual<NativeAutoPreparedRegisterView>(autoDashboardView)!;
                    Require(populatedRegister.Rows.Count == 1 && populatedRegister.Rows[0].PersonId == autoId &&
                        populatedRegister.Rows[0].SavedStatusId == "STS-PRESENT", "automatic revision starts from canonical saved row");
                    ExecuteBoundButton(populatedView, populatedRegister.SelectVisiblePageCommand);
                    var autoReview = populatedRegister.Review;
                    ExecuteBoundButton(populatedView, populatedRegister.ReviewSelectedCommand);
                    await WaitForAsync(() => autoReview.IsOpen && !autoReview.IsBusy &&
                        FindVisual<NativeAttendanceReviewView>(populatedView) is { IsLoaded: true, IsVisible: true });
                    Require(!autoReview.IsInitial && autoReview.SelectedCount == 1 &&
                        !autoReview.HasPreview && !autoReview.ConfirmCommand.CanExecute(null),
                        "automatic revision opens exact selected identity without implicit commit");
                    ChooseAttendanceStatus(populatedView, autoReview, "STS-ABSENT");
                    ExecuteBoundButton(populatedView, autoReview.PreviewCommand);
                    await WaitForAsync(() => !autoReview.IsBusy);
                    Require(autoReview.HasPreview && autoReview.PreviewPersons.Count == 1 &&
                        autoReview.PreviewPersons[0].PersonId == autoId &&
                        autoReview.PreviewPersons[0].PreviousStatusId == "STS-PRESENT" &&
                        autoReview.ConfirmCommand.CanExecute(null),
                        "automatic revision preview shows original automatic status");
                    // Exercise the actual WPF routed Escape from the nested
                    // review, rather than bypassing its parent with a command.
                    var nestedReview = FindVisual<NativeAttendanceReviewView>(populatedView)!;
                    var source = PresentationSource.FromVisual(nestedReview)
                        ?? throw new InvalidOperationException("Attendance review must be attached to a window");
                    nestedReview.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, Key.Escape)
                    {
                        RoutedEvent = Keyboard.PreviewKeyDownEvent
                    });
                    await WaitForAsync(() => !autoReview.IsOpen && !autoReview.IsBusy);
                    Require(populatedRegister.IsOpen && !autoReview.HasPreview && !autoReview.ConfirmCommand.CanExecute(null) &&
                        await CountsMatchAsync(db,
                            ("SELECT COUNT(*) FROM AttendanceRecords WHERE Source='08h-auto' AND StatusId='STS-PRESENT' AND RevisionNumber=1;", 1),
                            ("SELECT COUNT(*) FROM AttendanceRevisions;", 2),
                            ("SELECT COUNT(*) FROM AuditEvents;", revisionAllAudits)),
                        "automatic revision cancelled preview leaves records and audit unchanged");
                    Require(populatedRegister.SelectedCount == 1 && populatedRegister.ReviewSelectedCommand.CanExecute(null),
                        "automatic revision cancellation retains explicitly selected row");
                    ExecuteBoundButton(populatedView, populatedRegister.ReviewSelectedCommand);
                    await WaitForAsync(() => autoReview.IsOpen && !autoReview.IsBusy &&
                        FindVisual<NativeAttendanceReviewView>(populatedView) is { IsLoaded: true, IsVisible: true });
                    ChooseAttendanceStatus(populatedView, autoReview, "STS-ABSENT");
                    ExecuteBoundButton(populatedView, autoReview.PreviewCommand);
                    await WaitForAsync(() => !autoReview.IsBusy);
                    Require(autoReview.HasPreview && autoReview.PreviewPersons.Count == 1 &&
                        autoReview.PreviewPersons[0].PersonId == autoId &&
                        autoReview.PreviewPersons[0].PreviousStatusId == "STS-PRESENT" &&
                        await CountsMatchAsync(db,
                            ("SELECT COUNT(*) FROM AttendanceRevisions;", 2),
                            ("SELECT COUNT(*) FROM AuditEvents;", revisionAllAudits)),
                        "automatic revision fresh preview is read only and bound to same identity");
                    string correctedStatusName = autoReview.TargetStatusName;
                    ExecuteBoundButton(populatedView, autoReview.ConfirmCommand);
                    await WaitForAsync(() => !autoReview.IsBusy);
                    Require(autoReview.IsCompleted && !autoReview.HasUnverifiedCommit &&
                        autoReview.CommittedCount == 1 && autoReview.AuditEventId.StartsWith("AUD-", StringComparison.Ordinal) &&
                        !autoReview.ConfirmCommand.CanExecute(null) && !autoReview.HasPreview,
                        "automatic revision confirmed receipt is single use");
                    Require(await CountsMatchAsync(db,
                            ("SELECT COUNT(*) FROM AttendanceRecords a JOIN Persons p ON p.PersonId=a.PersonId WHERE p.CurrentServiceNumberA='923453' AND a.Source='manual' AND a.StatusId='STS-ABSENT' AND a.RevisionNumber=2 AND a.IdempotencyKey LIKE 'AUTO08H-%';", 1),
                            ("SELECT COUNT(*) FROM AttendanceRecords a JOIN Persons p ON p.PersonId=a.PersonId WHERE p.CurrentServiceNumberA IN ('923451','923452') AND a.StatusId='STS-ABSENT' AND a.RevisionNumber=2;", 2),
                            ("SELECT COUNT(*) FROM AttendanceRecords;", 3),
                            ("SELECT COUNT(*) FROM AutoAttendanceRuns;", 1)),
                        "automatic revision durable row preserves automatic origin and manual correction");
                    Require(await CountsMatchAsync(db,
                            ("SELECT COUNT(*) FROM AttendanceRevisions r JOIN Persons p ON p.PersonId=r.PersonId WHERE p.CurrentServiceNumberA='923453' AND r.BeforeStatusId='STS-PRESENT' AND r.AfterStatusId='STS-ABSENT';", 1),
                            ("SELECT COUNT(*) FROM AttendanceRevisions;", 3),
                            ("SELECT COUNT(*) FROM AuditEvents a JOIN Persons p ON p.PersonId=a.TargetEntityId WHERE p.CurrentServiceNumberA='923453' AND a.OperationCode='ATTENDANCE_REVISE' AND a.ActorUsernameSnapshot='bulk-founder';", 1),
                            ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='ATTENDANCE_REVISE';", revisionAudits + 1),
                            ("SELECT COUNT(*) FROM AuditEvents;", revisionAllAudits + 1)),
                        "automatic revision durable history and audit identify only selected person");
                    ExecuteBoundButton(populatedView, autoReview.CancelCommand);
                    await WaitForAsync(() => !autoReview.IsOpen && !populatedRegister.IsLoading &&
                        populatedRegister.Rows.Count == 1 && populatedRegister.Rows[0].SavedStatusId == "STS-ABSENT");
                    Require(populatedRegister.Total == 1 && populatedRegister.SelectedCount == 0 &&
                        !populatedRegister.Rows[0].IsSelected && !populatedRegister.ReviewSelectedCommand.CanExecute(null) &&
                        populatedRegister.Rows[0].PersonId == autoId &&
                        populatedRegister.Rows[0].StatusName == correctedStatusName &&
                        populatedRegister.Rows[0].AutoSource == "تحضير تلقائي 08:00",
                        "automatic revision register refresh shows corrected status and clears selection");
                    ExecuteBoundButton(populatedView, populatedRegister.CloseCommand);
                    await WaitForAsync(() => !populatedRegister.IsOpen && !populatedView.IsVisible);
                    await autoDashboard.RefreshAsync();
                    Require(autoDashboard.IsDataConnected && !autoDashboard.IsLoading &&
                        autoDashboard.TotalForce == 3 && autoDashboard.Rows.Count == 3 &&
                        autoDashboard.Rows.Single(row => row.PersonId == autoId).StatusName == correctedStatusName &&
                        autoDashboard.Counters.Single(x => x.StatusId == "__AUTO_PREPARED__").Count == 1 &&
                        autoDashboard.Counters.Single(x => x.StatusId == "STS-ABSENT").Count == 3 &&
                        populatedRegister.Rows.Count == 0 && !populatedRegister.ReviewSelectedCommand.CanExecute(null) &&
                        await CountsMatchAsync(db,
                            ("SELECT COUNT(*) FROM AttendanceRevisions;", 3),
                            ("SELECT COUNT(*) FROM AuditEvents;", revisionAllAudits + 1)),
                        "automatic revision close and dashboard refresh reconcile revised totals");
                    Console.WriteLine("NATIVE AUTO REGISTER REVISION ACCEPTANCE PASS");
                    await RecordProbeOperatorActionAsync(bulkVm, "bounded leave from automatic attendance register");
                    long leaveAudits = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;");
                    long leaveRevisionAudits = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='ATTENDANCE_REVISE';");
                    var leaveToday = DateOnly.ParseExact(autoDate, "yyyy-MM-dd", CultureInfo.InvariantCulture).ToDateTime(TimeOnly.MinValue);
                    string autoLeaveEnd = leaveToday.AddDays(3).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                    Require(await CountsMatchAsync(db,
                            ("SELECT COUNT(*) FROM AttendanceDateRanges;", 0),
                            ("SELECT COUNT(*) FROM AttendanceRevisions;", 3)),
                        "automatic leave starts without any existing ranges");
                    // RefreshAsync replaces Counters and WPF recreates the item
                    // containers asynchronously. Wait for the current visual tree,
                    // not merely for the SQL read or the old card reference.
                    Button? FindRefreshedLeaveCard() =>
                        FindVisible<Button>(presenter, b =>
                            ReferenceEquals(b.Command, autoDashboard.SelectStatusCommand) &&
                            b.CommandParameter is string parameter && parameter == "__AUTO_PREPARED__" &&
                            b.IsEnabled && b.Command.CanExecute(b.CommandParameter));
                    await WaitForAsync(() => ReferenceEquals(presenter.Content, autoDashboard) &&
                        autoDashboard.IsDataConnected && !autoDashboard.IsLoading &&
                        !populatedRegister.IsOpen &&
                        autoDashboard.Counters.Any(x => x.StatusId == "__AUTO_PREPARED__" && x.Count == 1) &&
                        FindVisual<NativeDashboardView>(presenter) is { IsLoaded: true, IsVisible: true } &&
                        FindRefreshedLeaveCard() is not null);
                    autoDashboardView = FindVisual<NativeDashboardView>(presenter)!;
                    var leaveCard = FindRefreshedLeaveCard();
                    Require(leaveCard is { IsEnabled: true } &&
                        leaveCard.Command.CanExecute(leaveCard.CommandParameter),
                        "automatic leave opens refreshed dashboard card");
                    TraceStage("refreshed automatic register card realized and enabled");
                    leaveCard!.Command.Execute(leaveCard.CommandParameter);
                    await WaitForAsync(() => populatedRegister.IsOpen && !populatedRegister.IsLoading &&
                        FindVisual<NativeAutoPreparedRegisterView>(autoDashboardView) is { IsLoaded: true, IsVisible: true });
                    populatedView = FindVisual<NativeAutoPreparedRegisterView>(autoDashboardView)!;
                    Require(populatedRegister.Rows.Count == 1 && populatedRegister.Rows[0].PersonId == autoId &&
                        populatedRegister.Rows[0].SavedStatusId == "STS-ABSENT", "automatic leave starts with corrected original identity");
                    ExecuteBoundButton(populatedView, populatedRegister.SelectVisiblePageCommand);
                    ExecuteBoundButton(populatedView, populatedRegister.ReviewSelectedCommand);
                    await WaitForAsync(() => autoReview.IsOpen && !autoReview.IsBusy &&
                        FindVisual<NativeAttendanceReviewView>(populatedView) is { IsLoaded: true, IsVisible: true });
                    ChooseAttendanceStatus(populatedView, autoReview, "STS-LEAVE");
                    Require(!autoReview.IsInitial && autoReview.SelectedCount == 1 &&
                        autoReview.RequiresDateRange && autoReview.RangeStartDate is null && autoReview.RangeEndDate is null,
                        "automatic leave requires explicit dates");
                    await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                    ExecuteBoundButton(populatedView, autoReview.PreviewCommand);
                    await WaitForAsync(() => !autoReview.IsBusy);
                    Require(!autoReview.HasPreview && !autoReview.ConfirmCommand.CanExecute(null) &&
                        !string.IsNullOrWhiteSpace(autoReview.ErrorMessage), "automatic leave missing dates rejected");
                    EnterRangeDate(populatedView, "تاريخ بداية الإجازة أو الإذن", leaveToday);
                    EnterRangeDate(populatedView, "تاريخ نهاية الإجازة أو الإذن", leaveToday.AddDays(-1));
                    ExecuteBoundButton(populatedView, autoReview.PreviewCommand);
                    await WaitForAsync(() => !autoReview.IsBusy);
                    Require(!autoReview.HasPreview && !autoReview.ConfirmCommand.CanExecute(null) &&
                        !string.IsNullOrWhiteSpace(autoReview.ErrorMessage),
                        "automatic leave rejects missing and reversed dates");
                    EnterRangeDate(populatedView, "تاريخ نهاية الإجازة أو الإذن", leaveToday.AddDays(2));
                    ExecuteBoundButton(populatedView, autoReview.PreviewCommand);
                    await WaitForAsync(() => !autoReview.IsBusy);
                    Require(autoReview.HasPreview && autoReview.ConfirmCommand.CanExecute(null), "automatic leave preliminary valid preview");
                    EnterRangeDate(populatedView, "تاريخ نهاية الإجازة أو الإذن", leaveToday.AddDays(3));
                    Require(!autoReview.HasPreview && !autoReview.ConfirmCommand.CanExecute(null),
                        "automatic leave edit invalidates preliminary approval");
                    ExecuteBoundButton(populatedView, autoReview.PreviewCommand);
                    await WaitForAsync(() => !autoReview.IsBusy);
                    Require(autoReview.HasPreview && autoReview.PreviewPersons.Count == 1 &&
                        autoReview.PreviewPersons[0].PersonId == autoId &&
                        autoReview.PreviewPersons[0].PreviousStatusId == "STS-ABSENT" &&
                        autoReview.PreviewMessage.Contains(autoDate, StringComparison.Ordinal) &&
                        autoReview.PreviewMessage.Contains(autoLeaveEnd, StringComparison.Ordinal),
                        "automatic leave fresh preview matches inclusive dates and original identity");
                    Require(await CountsMatchAsync(db,
                            ("SELECT COUNT(*) FROM AttendanceDateRanges;", 0),
                            ("SELECT COUNT(*) FROM AttendanceRecords WHERE StatusId='STS-ABSENT' AND RevisionNumber=2;", 3),
                            ("SELECT COUNT(*) FROM AttendanceRevisions;", 3),
                            ("SELECT COUNT(*) FROM AuditEvents;", leaveAudits)),
                        "automatic leave preview leaves durable records unchanged");
                    string autoLeaveLabel = autoReview.TargetStatusName;
                    ExecuteBoundButton(populatedView, autoReview.ConfirmCommand);
                    await WaitForAsync(() => !autoReview.IsBusy);
                    Require(autoReview.IsCompleted && !autoReview.HasUnverifiedCommit &&
                        autoReview.CommittedCount == 1 && autoReview.AuditEventId.StartsWith("AUD-", StringComparison.Ordinal) &&
                        !autoReview.HasPreview && !autoReview.ConfirmCommand.CanExecute(null),
                        "automatic leave confirmed exactly once with verified receipt");
                    Require(await CountsMatchAsync(db,
                            ($"SELECT COUNT(*) FROM AttendanceDateRanges r JOIN Persons p ON p.PersonId=r.PersonId WHERE p.CurrentServiceNumberA='923453' AND r.StatusId='STS-LEAVE' AND r.StartLocalDate='{autoDate}' AND r.EndLocalDate='{autoLeaveEnd}' AND r.EndedAtUtc IS NULL;", 1),
                            ("SELECT COUNT(*) FROM AttendanceDateRanges;", 1),
                            ("SELECT COUNT(*) FROM AttendanceRecords a JOIN Persons p ON p.PersonId=a.PersonId WHERE p.CurrentServiceNumberA='923453' AND a.StatusId='STS-LEAVE' AND a.RevisionNumber=3 AND a.Source='manual' AND a.IdempotencyKey LIKE 'AUTO08H-%';", 1),
                            ("SELECT COUNT(*) FROM AttendanceRecords a JOIN Persons p ON p.PersonId=a.PersonId WHERE p.CurrentServiceNumberA IN ('923451','923452') AND a.StatusId='STS-ABSENT' AND a.RevisionNumber=2;", 2),
                            ("SELECT COUNT(*) FROM AttendanceRecords;", 3),
                            ("SELECT COUNT(*) FROM AttendanceRevisions r JOIN Persons p ON p.PersonId=r.PersonId WHERE p.CurrentServiceNumberA='923453' AND r.BeforeStatusId='STS-ABSENT' AND r.AfterStatusId='STS-LEAVE';", 1),
                            ("SELECT COUNT(*) FROM AttendanceRevisions;", 4),
                            ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='ATTENDANCE_REVISE';", leaveRevisionAudits + 1),
                            ("SELECT COUNT(*) FROM AuditEvents;", leaveAudits + 1),
                            ("SELECT COUNT(*) FROM AutoAttendanceRuns;", 1)),
                        "automatic leave durable range and history match approved person and dates");
                    ExecuteBoundButton(populatedView, autoReview.CancelCommand);
                    await WaitForAsync(() => !autoReview.IsOpen && !populatedRegister.IsLoading &&
                        populatedRegister.Rows.Count == 1 && populatedRegister.Rows[0].SavedStatusId == "STS-LEAVE");
                    Require(populatedRegister.SelectedCount == 0 && !populatedRegister.ReviewSelectedCommand.CanExecute(null) &&
                        populatedRegister.Rows[0].PersonId == autoId &&
                        populatedRegister.Rows[0].StatusName == autoLeaveLabel &&
                        populatedRegister.Rows[0].AutoSource == "تحضير تلقائي 08:00", "automatic leave register retains original provenance");
                    ExecuteBoundButton(populatedView, populatedRegister.CloseCommand);
                    await WaitForAsync(() => !populatedRegister.IsOpen && !populatedView.IsVisible);
                    await autoDashboard.RefreshAsync();
                    Require(autoDashboard.IsDataConnected && !autoDashboard.IsLoading &&
                        autoDashboard.TotalForce == 3 && autoDashboard.Rows.Count == 3 &&
                        autoDashboard.Rows.Single(row => row.PersonId == autoId).StatusName == autoLeaveLabel &&
                        autoDashboard.Counters.Single(x => x.StatusId == "__AUTO_PREPARED__").Count == 1 &&
                        autoDashboard.Counters.Single(x => x.StatusId == "STS-ABSENT").Count == 2 &&
                        autoDashboard.Counters.Single(x => x.StatusId == "STS-LEAVE").Count == 1 &&
                        populatedRegister.Rows.Count == 0 &&
                        await CountsMatchAsync(db,
                            ("SELECT COUNT(*) FROM AttendanceDateRanges;", 1),
                            ("SELECT COUNT(*) FROM AuditEvents;", leaveAudits + 1)),
                        "automatic leave refresh reconciles register and dashboard totals");
                    Console.WriteLine("NATIVE AUTO REGISTER BOUNDED LEAVE ACCEPTANCE PASS");

                    await RecordProbeOperatorActionAsync(bulkVm, "bounded permission replacement from automatic register");
                    long permissionAudits = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;");
                    long permissionRevisionAudits = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='ATTENDANCE_REVISE';");
                    string autoPermissionEnd = leaveToday.AddDays(2).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                    await WaitForAsync(() => ReferenceEquals(presenter.Content, autoDashboard) &&
                        autoDashboard.IsDataConnected && !autoDashboard.IsLoading &&
                        !populatedRegister.IsOpen &&
                        FindVisual<NativeDashboardView>(presenter) is { IsLoaded: true, IsVisible: true } &&
                        FindRefreshedLeaveCard() is not null);
                    autoDashboardView = FindVisual<NativeDashboardView>(presenter)!;
                    var permissionCard = FindRefreshedLeaveCard()!;
                    permissionCard.Command.Execute(permissionCard.CommandParameter);
                    await WaitForAsync(() => populatedRegister.IsOpen && !populatedRegister.IsLoading &&
                        FindVisual<NativeAutoPreparedRegisterView>(autoDashboardView) is { IsLoaded: true, IsVisible: true });
                    populatedView = FindVisual<NativeAutoPreparedRegisterView>(autoDashboardView)!;
                    Require(populatedRegister.Rows.Count == 1 && populatedRegister.Rows[0].PersonId == autoId &&
                        populatedRegister.Rows[0].SavedStatusId == "STS-LEAVE" &&
                        await CountAsync(db, "SELECT COUNT(*) FROM AttendanceDateRanges WHERE StatusId='STS-LEAVE' AND EndedAtUtc IS NULL;") == 1,
                        "automatic permission begins with original active leave");
                    ExecuteBoundButton(populatedView, populatedRegister.SelectVisiblePageCommand);
                    ExecuteBoundButton(populatedView, populatedRegister.ReviewSelectedCommand);
                    await WaitForAsync(() => autoReview.IsOpen && !autoReview.IsBusy &&
                        FindVisual<NativeAttendanceReviewView>(populatedView) is { IsLoaded: true, IsVisible: true });
                    ChooseAttendanceStatus(populatedView, autoReview, "STS-PERMISSION");
                    Require(!autoReview.IsInitial && autoReview.SelectedCount == 1 && autoReview.RequiresDateRange &&
                        autoReview.RangeStartDate is null && autoReview.RangeEndDate is null,
                        "automatic permission never inherits prior leave dates");
                    await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                    EnterRangeDate(populatedView, "تاريخ بداية الإجازة أو الإذن", leaveToday);
                    EnterRangeDate(populatedView, "تاريخ نهاية الإجازة أو الإذن", leaveToday.AddDays(2));
                    ExecuteBoundButton(populatedView, autoReview.PreviewCommand);
                    await WaitForAsync(() => !autoReview.IsBusy);
                    Require(autoReview.HasPreview && autoReview.ConfirmCommand.CanExecute(null) &&
                        autoReview.PreviewPersons.Count == 1 && autoReview.PreviewPersons[0].PersonId == autoId &&
                        autoReview.PreviewPersons[0].PreviousStatusId == "STS-LEAVE" &&
                        autoReview.PreviewMessage.Contains(autoDate, StringComparison.Ordinal) &&
                        autoReview.PreviewMessage.Contains(autoPermissionEnd, StringComparison.Ordinal),
                        "automatic permission preview matches original identity and inclusive replacement dates");
                    Require(await CountsMatchAsync(db,
                            ($"SELECT COUNT(*) FROM AttendanceDateRanges WHERE StatusId='STS-LEAVE' AND StartLocalDate='{autoDate}' AND EndLocalDate='{autoLeaveEnd}' AND EndedAtUtc IS NULL;", 1),
                            ("SELECT COUNT(*) FROM AttendanceDateRanges;", 1),
                            ("SELECT COUNT(*) FROM AttendanceRecords WHERE StatusId='STS-LEAVE' AND RevisionNumber=3;", 1),
                            ("SELECT COUNT(*) FROM AttendanceRevisions;", 4),
                            ("SELECT COUNT(*) FROM AuditEvents;", permissionAudits)),
                        "automatic permission preview preserves active leave without durable writes");
                    string autoPermissionLabel = autoReview.TargetStatusName;
                    ExecuteBoundButton(populatedView, autoReview.ConfirmCommand);
                    await WaitForAsync(() => !autoReview.IsBusy);
                    Require(autoReview.IsCompleted && !autoReview.HasUnverifiedCommit &&
                        autoReview.CommittedCount == 1 && autoReview.AuditEventId.StartsWith("AUD-", StringComparison.Ordinal) &&
                        !autoReview.HasPreview && !autoReview.ConfirmCommand.CanExecute(null),
                        "automatic permission confirmed exactly once with verified receipt");
                    Require(await CountsMatchAsync(db,
                            ($"SELECT COUNT(*) FROM AttendanceDateRanges r JOIN Persons p ON p.PersonId=r.PersonId WHERE p.CurrentServiceNumberA='923453' AND r.StatusId='STS-LEAVE' AND r.StartLocalDate='{autoDate}' AND r.EndLocalDate='{autoLeaveEnd}' AND r.EndedAtUtc IS NOT NULL;", 1),
                            ($"SELECT COUNT(*) FROM AttendanceDateRanges r JOIN Persons p ON p.PersonId=r.PersonId WHERE p.CurrentServiceNumberA='923453' AND r.StatusId='STS-PERMISSION' AND r.StartLocalDate='{autoDate}' AND r.EndLocalDate='{autoPermissionEnd}' AND r.EndedAtUtc IS NULL;", 1),
                            ("SELECT COUNT(*) FROM AttendanceDateRanges;", 2),
                            ("SELECT COUNT(*) FROM AttendanceDateRanges WHERE EndedAtUtc IS NULL;", 1),
                            ("SELECT COUNT(*) FROM AttendanceRecords a JOIN Persons p ON p.PersonId=a.PersonId WHERE p.CurrentServiceNumberA='923453' AND a.StatusId='STS-PERMISSION' AND a.RevisionNumber=4 AND a.Source='manual' AND a.IdempotencyKey LIKE 'AUTO08H-%';", 1),
                            ("SELECT COUNT(*) FROM AttendanceRecords a JOIN Persons p ON p.PersonId=a.PersonId WHERE p.CurrentServiceNumberA IN ('923451','923452') AND a.StatusId='STS-ABSENT' AND a.RevisionNumber=2;", 2),
                            ("SELECT COUNT(*) FROM AttendanceRecords;", 3),
                            ("SELECT COUNT(*) FROM AttendanceRevisions r JOIN Persons p ON p.PersonId=r.PersonId WHERE p.CurrentServiceNumberA='923453' AND r.BeforeStatusId='STS-LEAVE' AND r.AfterStatusId='STS-PERMISSION';", 1),
                            ("SELECT COUNT(*) FROM AttendanceRevisions;", 5),
                            ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='ATTENDANCE_REVISE';", permissionRevisionAudits + 1),
                            ("SELECT COUNT(*) FROM AuditEvents;", permissionAudits + 1),
                            ("SELECT COUNT(*) FROM AutoAttendanceRuns;", 1)),
                        "automatic permission replaces only active leave and preserves durable history");
                    ExecuteBoundButton(populatedView, autoReview.CancelCommand);
                    await WaitForAsync(() => !autoReview.IsOpen && !populatedRegister.IsLoading &&
                        populatedRegister.Rows.Count == 1 && populatedRegister.Rows[0].SavedStatusId == "STS-PERMISSION");
                    Require(populatedRegister.SelectedCount == 0 && !populatedRegister.ReviewSelectedCommand.CanExecute(null) &&
                        populatedRegister.Rows[0].PersonId == autoId &&
                        populatedRegister.Rows[0].StatusName == autoPermissionLabel &&
                        populatedRegister.Rows[0].AutoSource == "تحضير تلقائي 08:00",
                        "automatic permission register retains original provenance");
                    ExecuteBoundButton(populatedView, populatedRegister.CloseCommand);
                    await WaitForAsync(() => !populatedRegister.IsOpen && !populatedView.IsVisible);
                    await autoDashboard.RefreshAsync();
                    Require(autoDashboard.IsDataConnected && !autoDashboard.IsLoading &&
                        autoDashboard.TotalForce == 3 && autoDashboard.Rows.Count == 3 &&
                        autoDashboard.Rows.Single(row => row.PersonId == autoId).StatusName == autoPermissionLabel &&
                        autoDashboard.Counters.Single(x => x.StatusId == "__AUTO_PREPARED__").Count == 1 &&
                        autoDashboard.Counters.Single(x => x.StatusId == "STS-ABSENT").Count == 2 &&
                        autoDashboard.Counters.Single(x => x.StatusId == "STS-PERMISSION").Count == 1 &&
                        !autoDashboard.Counters.Any(x => x.StatusId == "STS-LEAVE" && x.Count != 0) &&
                        populatedRegister.Rows.Count == 0 &&
                        await CountsMatchAsync(db,
                            ("SELECT COUNT(*) FROM AttendanceDateRanges;", 2),
                            ("SELECT COUNT(*) FROM AuditEvents;", permissionAudits + 1)),
                        "automatic permission refresh reconciles register and dashboard totals");
                    Console.WriteLine("NATIVE AUTO REGISTER PERMISSION REPLACEMENT ACCEPTANCE PASS");

                    await RecordProbeOperatorActionAsync(bulkVm, "automatic register lost receipt recovery");
                    // Test-only adapter drops the first reply AFTER the canonical
                    // SQLCipher commit returns. Neither the production host nor
                    // the actual mutation pipeline is altered.
                    var recoveryBackend = new LostAttendanceReplyBackend(
                        new NativeSqlCipherDashboardReader(services, db, operations, clock));
                    var recoveryRegister = new NativeAutoPreparedRegisterViewModel();
                    recoveryRegister.AttachReader(recoveryBackend,
                        () => bulkVm.IsAuthenticated ? backend.LastIssued : null);
                    var recoveryView = new NativeAutoPreparedRegisterView { DataContext = recoveryRegister };
                    var recoveryPresenter = new ContentControl { Content = recoveryView };
                    var recoveryWindow = new Window { Owner = window, Width = 1200, Height = 760,
                        Content = recoveryPresenter, FlowDirection = FlowDirection.RightToLeft };
                    long recoveryAudits = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;");
                    long recoveryReceipts = await CountAsync(db, "SELECT COUNT(*) FROM MutationReceipts;");
                    try
                    {
                        await recoveryRegister.OpenAsync(DateOnly.ParseExact(autoDate, "yyyy-MM-dd", CultureInfo.InvariantCulture), "");
                        recoveryWindow.Show();
                        await WaitForAsync(() => recoveryView.IsLoaded && recoveryView.IsVisible &&
                            recoveryRegister.IsOpen && !recoveryRegister.IsLoading);
                        Require(recoveryRegister.Rows.Count == 1 && recoveryRegister.Rows[0].PersonId == autoId &&
                            recoveryRegister.Rows[0].SavedStatusId == "STS-PERMISSION",
                            "automatic recovery opens real register with existing permission");
                        var recoveryReview = recoveryRegister.Review;
                        ExecuteBoundButton(recoveryView, recoveryRegister.SelectVisiblePageCommand);
                        ExecuteBoundButton(recoveryView, recoveryRegister.ReviewSelectedCommand);
                        await WaitForAsync(() => recoveryReview.IsOpen && !recoveryReview.IsBusy &&
                            FindVisual<NativeAttendanceReviewView>(recoveryView) is { IsLoaded: true, IsVisible: true });
                        ChooseAttendanceStatus(recoveryPresenter, recoveryReview, "STS-PRESENT");
                        ExecuteBoundButton(recoveryView, recoveryReview.PreviewCommand);
                        await WaitForAsync(() => !recoveryReview.IsBusy);
                        Require(recoveryReview.HasPreview && recoveryReview.PreviewPersons.Count == 1 &&
                            recoveryReview.PreviewPersons[0].PersonId == autoId &&
                            recoveryReview.PreviewPersons[0].PreviousStatusId == "STS-PERMISSION" &&
                            recoveryBackend.PreviewCalls == 1 && recoveryBackend.CommitCalls.Count == 0 &&
                            await CountsMatchAsync(db,
                                ("SELECT COUNT(*) FROM AuditEvents;", recoveryAudits),
                                ("SELECT COUNT(*) FROM MutationReceipts;", recoveryReceipts)),
                            "automatic recovery preview is read only and identifies approved person");
                        ExecuteBoundButton(recoveryView, recoveryReview.ConfirmCommand);
                        await WaitForAsync(() => !recoveryReview.IsBusy);
                        Require(recoveryReview.HasUnverifiedCommit && recoveryReview.HasPreview &&
                            !recoveryReview.IsCompleted && recoveryReview.ConfirmCommand.CanExecute(null) &&
                            !recoveryReview.PreviewCommand.CanExecute(null) && !recoveryReview.CancelCommand.CanExecute(null) &&
                            !recoveryReview.CanEditSelection && !string.IsNullOrWhiteSpace(recoveryReview.ErrorMessage) &&
                            recoveryBackend.CommitCalls.Count == 1 && recoveryBackend.FirstReceipt is not null,
                            "automatic recovery lost reply locks approved intent and requires explicit retry");
                        Require(await CountsMatchAsync(db,
                                ("SELECT COUNT(*) FROM AttendanceRecords a JOIN Persons p ON p.PersonId=a.PersonId WHERE p.CurrentServiceNumberA='923453' AND a.StatusId='STS-PRESENT' AND a.RevisionNumber=5 AND a.Source='manual' AND a.IdempotencyKey LIKE 'AUTO08H-%';", 1),
                                ("SELECT COUNT(*) FROM AttendanceDateRanges WHERE EndedAtUtc IS NULL;", 0),
                                ("SELECT COUNT(*) FROM AttendanceDateRanges;", 2),
                                ("SELECT COUNT(*) FROM AttendanceRevisions;", 6),
                                ("SELECT COUNT(*) FROM AuditEvents;", recoveryAudits + 1),
                                ("SELECT COUNT(*) FROM MutationReceipts;", recoveryReceipts + 1)),
                            "automatic recovery first commit is durable despite missing UI receipt");
                        // A dispatcher turn is not an operator confirmation.
                        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                        Require(recoveryBackend.CommitCalls.Count == 1 && recoveryBackend.PreviewCalls == 1 &&
                            recoveryReview.HasUnverifiedCommit && recoveryReview.HasPreview,
                            "automatic recovery never automatically retries or remints preview");
                        ExecuteBoundButton(recoveryView, recoveryReview.ConfirmCommand);
                        await WaitForAsync(() => !recoveryReview.IsBusy);
                        Require(recoveryBackend.CommitCalls.Count == 2 &&
                            recoveryBackend.CommitCalls[0] == recoveryBackend.CommitCalls[1] &&
                            recoveryBackend.PreviewCalls == 1 && recoveryReview.IsCompleted &&
                            !recoveryReview.HasUnverifiedCommit && !recoveryReview.HasPreview &&
                            !recoveryReview.ConfirmCommand.CanExecute(null) && recoveryReview.CommittedCount == 1 &&
                            recoveryReview.AuditEventId == recoveryBackend.FirstReceipt!.AuditEventId,
                            "automatic recovery explicit retry reuses exact token and operation and original audit receipt");
                        Require(await CountsMatchAsync(db,
                                ("SELECT COUNT(*) FROM AttendanceRecords a JOIN Persons p ON p.PersonId=a.PersonId WHERE p.CurrentServiceNumberA IN ('923451','923452') AND a.StatusId='STS-ABSENT' AND a.RevisionNumber=2;", 2),
                                ("SELECT COUNT(*) FROM AttendanceRecords;", 3),
                                ("SELECT COUNT(*) FROM AttendanceRevisions r JOIN Persons p ON p.PersonId=r.PersonId WHERE p.CurrentServiceNumberA='923453' AND r.BeforeStatusId='STS-PERMISSION' AND r.AfterStatusId='STS-PRESENT';", 1),
                                ("SELECT COUNT(*) FROM AttendanceRevisions;", 6),
                                ("SELECT COUNT(*) FROM AttendanceDateRanges WHERE EndedAtUtc IS NOT NULL;", 2),
                                ("SELECT COUNT(*) FROM AttendanceDateRanges;", 2),
                                ("SELECT COUNT(*) FROM AutoAttendanceRuns;", 1),
                                ("SELECT COUNT(*) FROM AuditEvents;", recoveryAudits + 1),
                                ("SELECT COUNT(*) FROM MutationReceipts;", recoveryReceipts + 1)),
                            "automatic recovery replay does not duplicate durable history audit or receipt");
                        ExecuteBoundButton(recoveryView, recoveryReview.CancelCommand);
                        await WaitForAsync(() => !recoveryReview.IsOpen && !recoveryRegister.IsLoading &&
                            recoveryRegister.Rows.Count == 1 && recoveryRegister.Rows[0].SavedStatusId == "STS-PRESENT");
                        Require(recoveryRegister.SelectedCount == 0 && recoveryRegister.Rows[0].PersonId == autoId &&
                            recoveryRegister.Rows[0].AutoSource == "تحضير تلقائي 08:00",
                            "automatic recovery refresh retains original automatic provenance");
                        ExecuteBoundButton(recoveryView, recoveryRegister.CloseCommand);
                        await WaitForAsync(() => !recoveryRegister.IsOpen && !recoveryView.IsVisible);
                        Require(recoveryRegister.Rows.Count == 0, "automatic recovery close scrubs register");
                    }
                    finally
                    {
                        recoveryRegister.Close();
                        recoveryWindow.Close();
                    }
                    await autoDashboard.RefreshAsync();
                    Require(autoDashboard.IsDataConnected && !autoDashboard.IsLoading &&
                        autoDashboard.TotalForce == 3 && autoDashboard.Rows.Count == 3 &&
                        autoDashboard.Counters.Single(x => x.StatusId == "__AUTO_PREPARED__").Count == 1 &&
                        autoDashboard.Counters.Single(x => x.StatusId == "STS-ABSENT").Count == 2 &&
                        autoDashboard.Counters.Single(x => x.StatusId == "STS-PRESENT").Count == 1 &&
                        !autoDashboard.Counters.Any(x => x.StatusId == "STS-PERMISSION" && x.Count != 0),
                        "automatic recovery dashboard reconciles exactly one committed correction");
                    Console.WriteLine("NATIVE AUTO REGISTER LOST RECEIPT RECOVERY ACCEPTANCE PASS");

                    await RecordProbeOperatorActionAsync(bulkVm, "logout with populated automatic register and pending approval");
                    long logoutAudits = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;");
                    long logoutReceipts = await CountAsync(db, "SELECT COUNT(*) FROM MutationReceipts;");
                    await WaitForAsync(() => ReferenceEquals(presenter.Content, autoDashboard) &&
                        autoDashboard.IsDataConnected && !autoDashboard.IsLoading &&
                        !populatedRegister.IsOpen &&
                        FindVisual<NativeDashboardView>(presenter) is { IsLoaded: true, IsVisible: true } &&
                        FindRefreshedLeaveCard() is not null);
                    autoDashboardView = FindVisual<NativeDashboardView>(presenter)!;
                    var logoutCard = FindRefreshedLeaveCard()!;
                    logoutCard.Command.Execute(logoutCard.CommandParameter);
                    await WaitForAsync(() => populatedRegister.IsOpen && !populatedRegister.IsLoading &&
                        FindVisual<NativeAutoPreparedRegisterView>(autoDashboardView) is { IsLoaded: true, IsVisible: true });
                    populatedView = FindVisual<NativeAutoPreparedRegisterView>(autoDashboardView)!;
                    Require(populatedRegister.Rows.Count == 1 && populatedRegister.Rows[0].PersonId == autoId &&
                        populatedRegister.Rows[0].SavedStatusId == "STS-PRESENT",
                        "automatic logout opens populated actual dashboard register");
                    ExecuteBoundButton(populatedView, populatedRegister.SelectVisiblePageCommand);
                    ExecuteBoundButton(populatedView, populatedRegister.ReviewSelectedCommand);
                    await WaitForAsync(() => autoReview.IsOpen && !autoReview.IsBusy &&
                        FindVisual<NativeAttendanceReviewView>(populatedView) is { IsLoaded: true, IsVisible: true });
                    ChooseAttendanceStatus(populatedView, autoReview, "STS-LEAVE");
                    await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                    EnterRangeDate(populatedView, "تاريخ بداية الإجازة أو الإذن", leaveToday);
                    EnterRangeDate(populatedView, "تاريخ نهاية الإجازة أو الإذن", leaveToday.AddDays(1));
                    ExecuteBoundButton(populatedView, autoReview.PreviewCommand);
                    await WaitForAsync(() => !autoReview.IsBusy);
                    Require(autoReview.HasPreview && autoReview.ConfirmCommand.CanExecute(null) &&
                        autoReview.PreviewPersons.Count == 1 && autoReview.PreviewPersons[0].PersonId == autoId &&
                        autoReview.PreviewPersons[0].PreviousStatusId == "STS-PRESENT" &&
                        populatedRegister.SelectedCount == 1 && autoReview.RangeStartDate.HasValue &&
                        autoReview.RangeEndDate.HasValue && backend.LastIssued is not null &&
                        await CountsMatchAsync(db,
                            ("SELECT COUNT(*) FROM AuditEvents;", logoutAudits),
                            ("SELECT COUNT(*) FROM MutationReceipts;", logoutReceipts),
                            ("SELECT COUNT(*) FROM AttendanceDateRanges;", 2),
                            ("SELECT COUNT(*) FROM AttendanceRevisions;", 6)),
                        "automatic logout starts with real uncommitted bounded approval and no durable mutation");
                    var staleConfirm = autoReview.ConfirmCommand;
                    var stalePreview = autoReview.PreviewCommand;
                    string logoutNonce = backend.LastIssued!.SessionNonce;
                    await bulkVm.LogoutAsync();
                    await WaitForAsync(() => !populatedView.IsVisible && !populatedRegister.IsOpen && !autoReview.IsOpen);
                    Require(bulkVm.IsReady && !bulkVm.IsAuthenticated && !autoDashboard.IsDataConnected &&
                        autoDashboard.Rows.Count == 0 && autoDashboard.Counters.Count == 0 &&
                        autoDashboard.TotalForce == 0 && populatedRegister.Rows.Count == 0 &&
                        populatedRegister.CustomColumns.Count == 0 && populatedRegister.Total == 0 &&
                        populatedRegister.SelectedCount == 0 && populatedRegister.SearchDraft == "" &&
                        !populatedRegister.ReviewSelectedCommand.CanExecute(null),
                        "automatic logout clears dashboard register rows counters and selection");
                    Require(!autoReview.HasPreview && !autoReview.HasUnverifiedCommit &&
                        !autoReview.IsCompleted && !autoReview.IsBusy && autoReview.PreviewPersons.Count == 0 &&
                        autoReview.StatusChoices.Count == 0 && autoReview.SelectedCount == 0 &&
                        autoReview.RangeStartDate is null && autoReview.RangeEndDate is null &&
                        autoReview.SelectedStatusId == "" && autoReview.AuditEventId == "" &&
                        !staleConfirm.CanExecute(null) && !stalePreview.CanExecute(null),
                        "automatic logout clears approval identity dates and stale commands");
                    Require(await new BridgeSharedServices(db).ResolveSessionAsync(logoutNonce) is null &&
                        await CountsMatchAsync(db,
                            ("SELECT COUNT(*) FROM UserSessions WHERE RevokedFlag=0;", 0),
                            ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='AUTH_LOGOUT';", 1)),
                        "automatic logout independently verifies durable session revocation");
                    // Even cached commands and direct stale asynchronous calls
                    // must not reopen or execute the discarded approval.
                    staleConfirm.Execute(null);
                    stalePreview.Execute(null);
                    await autoReview.ConfirmAsync();
                    await autoReview.PreviewAsync();
                    await populatedRegister.OpenReviewAsync();
                    await populatedRegister.RefreshAsync();
                    await autoDashboard.RefreshAsync();
                    Require(!populatedRegister.IsOpen && populatedRegister.Rows.Count == 0 &&
                        !autoReview.IsOpen && !autoReview.HasPreview && autoReview.PreviewPersons.Count == 0 &&
                        autoDashboard.Rows.Count == 0 && autoDashboard.Counters.Count == 0,
                        "automatic logout stale calls cannot restore private data or approval");
                    Require(await CountsMatchAsync(db,
                            ("SELECT COUNT(*) FROM AttendanceRecords a JOIN Persons p ON p.PersonId=a.PersonId WHERE p.CurrentServiceNumberA='923453' AND a.StatusId='STS-PRESENT' AND a.RevisionNumber=5 AND a.Source='manual' AND a.IdempotencyKey LIKE 'AUTO08H-%';", 1),
                            ("SELECT COUNT(*) FROM AttendanceRecords a JOIN Persons p ON p.PersonId=a.PersonId WHERE p.CurrentServiceNumberA IN ('923451','923452') AND a.StatusId='STS-ABSENT' AND a.RevisionNumber=2;", 2),
                            ("SELECT COUNT(*) FROM AttendanceRecords;", 3),
                            ("SELECT COUNT(*) FROM AttendanceRevisions;", 6),
                            ("SELECT COUNT(*) FROM AttendanceDateRanges;", 2),
                            ("SELECT COUNT(*) FROM AttendanceDateRanges WHERE EndedAtUtc IS NULL;", 0),
                            ("SELECT COUNT(*) FROM MutationReceipts;", logoutReceipts),
                            ("SELECT COUNT(*) FROM AuditEvents;", logoutAudits + 1),
                            ("SELECT COUNT(*) FROM AutoAttendanceRuns;", 1)),
                        "automatic logout leaves all attendance history and receipts unchanged");
                    Console.WriteLine("NATIVE AUTO REGISTER LOGOUT PRIVACY ACCEPTANCE PASS");





                }
                if (bulkVm.IsAuthenticated) await bulkVm.LogoutAsync();
                Require(!bulkVm.IsAuthenticated && !daily.IsDataConnected && daily.Rows.Count == 0 &&
                    daily.SelectedCount == 0 && !daily.ReviewSelectedCommand.CanExecute(null) &&
                    await CountsMatchAsync(db,
                        ("SELECT COUNT(*) FROM UserSessions WHERE RevokedFlag=0;", 0),
                        ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='AUTH_LOGOUT';", 1)),
                    "bulk logout scrubs selection and revokes durable session");
                Console.WriteLine("NATIVE PROBE CHECKPOINT: bulk initial and revision, mixed selection rejection and excluded person verified");
            }
            finally
            {
                window.Close();
                await operations.StopAndDrainAsync();
            }
        }
        finally { Directory.Delete(folder, recursive: true); }
    }

    private static async Task ProbeAccountLifecycleAsync(ContentControl presenter, NativeShellViewModel vm,
        AlTamamDbContext db, BridgeSharedServices services, FixtureBackend backend, string founderPassword)
    {
        const string gridName = "كشف حسابات المستخدمين للقراءة فقط";
        const string username = "probe-supervisor-edited";
        string password = "AaZ123" + Convert.ToHexString(RandomNumberGenerator.GetBytes(12));
        string founderName = vm.Username;
        await ProbeAccountCreateReviewAsync(presenter, vm, db, password);
        var accounts = vm.Accounts;
        var review = accounts.Lifecycle;
        var original = accounts.Rows.Single();
        Require(original.Username == username && original.Active && original.Revision == 1,
            "account lifecycle original active supervisor");
        await vm.LogoutAsync();
        Require(await vm.LoginAsync(username, password) && vm.ActiveRole == UserRole.Supervisor,
            "account lifecycle original credentials authenticate");
        string priorNonce = backend.LastIssued!.SessionNonce;
        await vm.LogoutAsync();

        async Task OpenFounderCatalogueAsync()
        {
            Require(await vm.LoginAsync(founderName, founderPassword) &&
                vm.ActiveRole == UserRole.GeneralAdministration, "account lifecycle founder authenticated");
            await RecordProbeOperatorActionAsync(vm, "account lifecycle catalogue");
            vm.NavigateCommand.Execute(NativeScreen.Accounts);
            await WaitForAsync(() => accounts.IsDataConnected && !accounts.IsLoading &&
                FindNamedGrid(presenter, gridName) is { IsLoaded: true, IsVisible: true });
            var founder = accounts.Rows.Single(r => r.Username == founderName);
            Require(!accounts.DeactivateCommand.CanExecute(founder) && !accounts.ReactivateCommand.CanExecute(founder),
                "account lifecycle founder protected");
            EnterText(presenter, "بحث حسابات المستخدمين", username);
            ExecuteBoundButton(presenter, accounts.SearchCommand);
            await WaitForAsync(() => accounts.IsDataConnected && !accounts.IsLoading && accounts.Rows.Count == 1);
        }

        async Task<(string Identity, long Revision, bool Active)> ReadUserAsync()
        {
            using var connection = db.CreateOpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT UserId || '|' || LinkedPersonId || '|' || Username || '|' || NormalizedUsername ||
                    '|' || Role || '|' || CredentialHash || '|' || PasswordSalt ||
                    '|' || CreatedByUserId || '|' || CreatedByDisplaySnapshot || '|' || CreatedAtUtc,
                    RowVersion, ActiveFlag
                FROM Users WHERE UserId=$id;
                """;
            command.Parameters.AddWithValue("$id", original.UserId);
            using var reader = await command.ExecuteReaderAsync();
            Require(await reader.ReadAsync(), "account lifecycle durable original account retained");
            return (reader.GetString(0), reader.GetInt64(1), reader.GetInt32(2) == 1);
        }

        async Task OpenActionAsync(NativeAccountRow row, NativeAccountAction action,
            System.Windows.Input.ICommand command)
        {
            var grid = FindNamedGrid(presenter, gridName)!;
            grid.ScrollIntoView(row, grid.Columns.Last());
            grid.UpdateLayout();
            await WaitForAsync(() => FindVisible<Button>(grid, b =>
                ReferenceEquals(b.Command, command) && ReferenceEquals(b.CommandParameter, row)) is not null);
            ExecuteBoundButton(grid, command);
            await WaitForAsync(() => review.IsOpen &&
                FindVisible<NativeAccountLifecycleView>(presenter, _ => true) is not null);
            Require(review.Action == action && ReferenceEquals(review.Row, row) &&
                !review.NeedsPassword && !review.CanConfirm && review.Receipt is null,
                "account lifecycle actual row action requires explicit preview");
        }

        async Task ConfirmAsync(NativeAccountRow row, bool active)
        {
            Require(review.Prepared is { } intent && ReferenceEquals(intent.Row, row) &&
                review.CanConfirm, "account lifecycle exact reviewed row revision");
            await WaitForAsync(() => FindVisible<Button>(presenter, b => Equals(b.Content, review.ConfirmLabel)) is { IsEnabled: true });
            var submit = FindVisible<Button>(presenter, b => Equals(b.Content, review.ConfirmLabel))!;
            Require(FindVisible<PasswordBox>(presenter, b =>
                System.Windows.Automation.AutomationProperties.GetName(b) == "كلمة المرور الجديدة") is null,
                "account lifecycle non-password actions hide password controls");
            submit.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, submit));
            await WaitForAsync(() => !review.IsBusy && review.Receipt is not null);
            Require(review.Receipt is { } receipt && receipt.UserId == row.UserId &&
                receipt.Active == active && receipt.Revision == row.Revision + 1 &&
                !review.HasUnverifiedCommit && !review.CanConfirm && review.Prepared is null,
                "account lifecycle verified exact state transition receipt");
            submit.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, submit));
            ExecuteBoundButton(presenter, accounts.CloseLifecycleCommand);
            await WaitForAsync(() => !review.IsOpen && accounts.IsDataConnected && !accounts.IsLoading &&
                accounts.Rows.Count == 1 && accounts.Rows.Single().Revision == row.Revision + 1);
            Require(review.Receipt is null && review.Prepared is null && review.Reason == "" &&
                accounts.Rows.Single().UserId == row.UserId && accounts.Rows.Single().Active == active &&
                !accounts.DeactivateCommand.CanExecute(row) && !accounts.ReactivateCommand.CanExecute(row),
                "account lifecycle refreshed state rejects stale rows and clears review");
        }

        await OpenFounderCatalogueAsync();
        var row = accounts.Rows.Single();
        Require(row.UserId == original.UserId && row.Active && row.CanModify &&
            accounts.DeactivateCommand.CanExecute(row) && !accounts.ReactivateCommand.CanExecute(row),
            "account lifecycle active row offers only valid actions");
        var before = await ReadUserAsync();
        long users = await CountAsync(db, "SELECT COUNT(*) FROM Users;");
        long history = await CountAsync(db, "SELECT COUNT(*) FROM UserRoleHistory;");
        long receipts = await CountAsync(db, "SELECT COUNT(*) FROM MutationReceipts;");
        long audits = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;");
        await OpenActionAsync(row, NativeAccountAction.Deactivate, accounts.DeactivateCommand);
        Require(!review.NeedsReason, "account lifecycle deactivate requires no reason field");
        ExecuteBoundButton(presenter, review.PreviewCommand);
        Require(review.HasPreview && review.CanConfirm, "account lifecycle deactivate preview only");
        ExecuteBoundButton(presenter, accounts.CloseLifecycleCommand);
        await WaitForAsync(() => !review.IsOpen);
        Require(await ReadUserAsync() == before &&
            await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM MutationReceipts;", receipts),
                ("SELECT COUNT(*) FROM AuditEvents;", audits)),
            "account lifecycle canceled deactivate writes nothing");
        await OpenActionAsync(row, NativeAccountAction.Deactivate, accounts.DeactivateCommand);
        ExecuteBoundButton(presenter, review.PreviewCommand);
        await ConfirmAsync(row, false);
        var disabled = await ReadUserAsync();
        Require(disabled.Identity == before.Identity && disabled.Revision == 2 && !disabled.Active &&
            await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM AuditEvents;", audits + 1),
                ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='USER_DEACTIVATE';", 1),
                ("SELECT COUNT(*) FROM MutationReceipts;", receipts + 1),
                ("SELECT COUNT(*) FROM MutationReceipts WHERE ActionName='DeactivateUserAccount';", 1)) &&
            await services.ResolveSessionAsync(priorNonce) is null,
            "account lifecycle deactivation preserves account and prior session revocation");
        var disabledRow = accounts.Rows.Single();
        Require(!accounts.ChangePasswordCommand.CanExecute(disabledRow) &&
            !accounts.DeactivateCommand.CanExecute(disabledRow) && accounts.ReactivateCommand.CanExecute(disabledRow),
            "account lifecycle disabled row permits only reactivation");
        await vm.LogoutAsync();
        Require(!await vm.LoginAsync(username, password) && !vm.IsAuthenticated &&
            await CountAsync(db, "SELECT COUNT(*) FROM UserSessions WHERE RevokedFlag=0;") == 0 &&
            await ReadUserAsync() == disabled,
            "account lifecycle disabled account login denied");

        await OpenFounderCatalogueAsync();
        row = accounts.Rows.Single();
        Require(!row.Active && row.Revision == 2 && row.UserId == original.UserId,
            "account lifecycle disabled state persists across login");
        audits = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;");
        await OpenActionAsync(row, NativeAccountAction.Reactivate, accounts.ReactivateCommand);
        Require(review.NeedsReason, "account lifecycle reactivation requires reason");
        ExecuteBoundButton(presenter, review.PreviewCommand);
        Require(!review.CanConfirm && !review.HasPreview && !string.IsNullOrWhiteSpace(review.Error),
            "account lifecycle missing reason denied");
        var reason = FindVisible<TextBox>(presenter, b =>
            b.GetBindingExpression(TextBox.TextProperty)?.ParentBinding.Path.Path == "Reason")!;
        Require(reason is { IsEnabled: true }, "account lifecycle actual reason input");
        reason.SetCurrentValue(TextBox.TextProperty, "عودة الحساب بعد المراجعة");
        reason.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
        ExecuteBoundButton(presenter, review.PreviewCommand);
        Require(review.CanConfirm && review.Prepared?.Reason == "عودة الحساب بعد المراجعة",
            "account lifecycle reason bound to approval");
        reason.SetCurrentValue(TextBox.TextProperty, "اعتماد إعادة التفعيل بعد التحقق");
        reason.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
        Require(!review.CanConfirm && !review.HasPreview &&
            await ReadUserAsync() == disabled &&
            await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM AuditEvents;", audits),
                ("SELECT COUNT(*) FROM MutationReceipts;", receipts + 1)),
            "account lifecycle changed reason revokes approval without writes");
        ExecuteBoundButton(presenter, review.PreviewCommand);
        Require(review.Prepared?.Reason == "اعتماد إعادة التفعيل بعد التحقق",
            "account lifecycle changed reason explicitly reviewed");
        await ConfirmAsync(row, true);
        var restored = await ReadUserAsync();
        Require(restored.Identity == before.Identity && restored.Active && restored.Revision == 3 &&
            await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM Users;", users),
                ("SELECT COUNT(*) FROM UserRoleHistory;", history),
                ("SELECT COUNT(*) FROM AuditEvents;", audits + 1),
                ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='USER_REACTIVATE';", 1),
                ("SELECT COUNT(*) FROM MutationReceipts;", receipts + 2),
                ("SELECT COUNT(*) FROM MutationReceipts WHERE ActionName='ReactivateUserAccount';", 1),
                ("SELECT COUNT(*) FROM Persons;", 3),
                ("SELECT COUNT(*) FROM AttendanceRecords;", 0)) &&
            await services.ResolveSessionAsync(priorNonce) is null,
            "account lifecycle exact two state commits preserve identity credentials history and revoked session");
        await vm.LogoutAsync();
        Require(await vm.LoginAsync(username, password) && vm.ActiveRole == UserRole.Supervisor &&
            !vm.NavigateCommand.CanExecute(NativeScreen.Accounts),
            "account lifecycle reactivated account accepts original credentials and role");
        string freshNonce = backend.LastIssued!.SessionNonce;
        Require(freshNonce != priorNonce, "account lifecycle reactivation issues fresh session only");
        await vm.LogoutAsync();
        Require(!vm.IsAuthenticated && !accounts.IsDataConnected && accounts.Rows.Count == 0 &&
            !review.IsOpen && review.Receipt is null && review.Prepared is null &&
            await services.ResolveSessionAsync(freshNonce) is null &&
            await CountAsync(db, "SELECT COUNT(*) FROM UserSessions WHERE RevokedFlag=0;") == 0,
            "account lifecycle durable final logout and scrub");
        // Keep the successful lifecycle evidence above. Extend this same isolated
        // process with a real competing active account instead of another runner.
        await OpenFounderCatalogueAsync();
        row = accounts.Rows.Single();
        Require(row.Active && row.Revision == 3, "account eligibility reactivated source");
        await OpenActionAsync(row, NativeAccountAction.Deactivate, accounts.DeactivateCommand);
        ExecuteBoundButton(presenter, review.PreviewCommand);
        await ConfirmAsync(row, false);
        var blocked = await ReadUserAsync();
        var principal = await services.ResolveSessionAsync(backend.LastIssued!.SessionNonce);
        Require(principal is not null && original.PersonId is not null,
            "account eligibility canonical founder principal and person");
        string replacementPassword = "CcX789" + Convert.ToHexString(RandomNumberGenerator.GetBytes(12));
        var replacement = await new UserAccountManagementService(db).CreateAsync(new System.Text.Json.Nodes.JsonObject
        {
            ["personId"] = original.PersonId, ["username"] = "probe-replacement-supervisor",
            ["role"] = UserRole.Supervisor.ToString(), ["password"] = replacementPassword,
            ["passwordConfirmation"] = replacementPassword, ["operationId"] = Guid.NewGuid().ToString("N")
        }, principal!, CancellationToken.None);
        Require(replacement.Success, "account eligibility real competing active account");
        long blockedUsers = await CountAsync(db, "SELECT COUNT(*) FROM Users;");
        long blockedAudits = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;");
        long blockedReceipts = await CountAsync(db, "SELECT COUNT(*) FROM MutationReceipts;");
        row = accounts.Rows.Single();
        Require(!row.Active && row.Revision == 4 && blockedUsers == users + 1,
            "account eligibility original remains disabled with competing account");
        await OpenActionAsync(row, NativeAccountAction.Reactivate, accounts.ReactivateCommand);
        var blockedReason = FindVisible<TextBox>(presenter, b =>
            b.GetBindingExpression(TextBox.TextProperty)?.ParentBinding.Path.Path == "Reason")!;
        blockedReason.SetCurrentValue(TextBox.TextProperty, "مراجعة أهلية الحساب الأصلي");
        blockedReason.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
        ExecuteBoundButton(presenter, review.PreviewCommand);
        await WaitForAsync(() => review.CanConfirm &&
            FindVisible<Button>(presenter, b => Equals(b.Content, review.ConfirmLabel)) is { IsEnabled: true });
        var blockedSubmit = FindVisible<Button>(presenter, b => Equals(b.Content, review.ConfirmLabel))!;
        blockedSubmit.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, blockedSubmit));
        await WaitForAsync(() => !review.IsBusy && review.NeedsReload);
        Require(review.Receipt is null && review.Prepared is null && !review.CanConfirm &&
            !review.HasUnverifiedCommit && !string.IsNullOrWhiteSpace(review.Error) &&
            await ReadUserAsync() == blocked,
            "account eligibility competing account rejects native reactivation");
        Require(await CountAsync(db, "SELECT COUNT(*) FROM Users;") == blockedUsers &&
            await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;") == blockedAudits &&
            await CountAsync(db, "SELECT COUNT(*) FROM MutationReceipts;") == blockedReceipts &&
            await CountAsync(db, "SELECT COUNT(*) FROM Users WHERE Username='probe-replacement-supervisor' AND ActiveFlag=1;") == 1 &&
            await CountAsync(db, "SELECT COUNT(*) FROM Persons;") == 3,
            "account eligibility rejection preserves all durable counts");
        ExecuteBoundButton(presenter, accounts.CloseLifecycleCommand);
        await WaitForAsync(() => !review.IsOpen && accounts.IsDataConnected && !accounts.IsLoading &&
            accounts.Rows.Count == 1 && accounts.Rows.Single().Revision == 4);
        Require(!accounts.Rows.Single().Active && review.Receipt is null,
            "account eligibility refreshed original still disabled");
        await vm.LogoutAsync();
        Require(!await vm.LoginAsync(username, password) && !vm.IsAuthenticated,
            "account eligibility denied original login after rejection");
        Require(await vm.LoginAsync("probe-replacement-supervisor", replacementPassword) &&
            vm.ActiveRole == UserRole.Supervisor, "account eligibility competing account remains usable");
        await vm.LogoutAsync();
        Require(!vm.IsAuthenticated && await CountAsync(db, "SELECT COUNT(*) FROM UserSessions WHERE RevokedFlag=0;") == 0,
            "account eligibility final session revoked");
        // Exercise roster eligibility independently of duplicate-account denial.
        // A real canonical separation suspends the replacement; no active competing
        // account remains to mask a missing inactive-person check.
        await OpenFounderCatalogueAsync();
        var exitActor = await services.ResolveSessionAsync(backend.LastIssued!.SessionNonce);
        Require(exitActor is not null && original.PersonId is not null,
            "inactive roster eligibility authorized canonical actor");
        var exitService = new PersonnelSeparationService(db);
        var exitPreview = await exitService.PreviewAsync(new System.Text.Json.Nodes.JsonObject
        {
            ["personId"] = original.PersonId,
            ["reason"] = "فصل اختباري للتحقق من أهلية الحساب",
            ["businessDate"] = TimeProvider.System.GetLocalNow().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
        }, exitActor!, CancellationToken.None);
        Require(exitPreview.Success, "inactive roster eligibility canonical separation preview: " + exitPreview.MessageAr);
        await Task.Delay(TimeSpan.FromSeconds(6));
        var exitReceipt = await exitService.CommitAsync(new System.Text.Json.Nodes.JsonObject
        {
            ["previewToken"] = RequiredReturnFixtureText(exitPreview, "previewToken", "account eligibility separation"),
            ["operationId"] = Guid.NewGuid().ToString("N")
        }, exitActor!, CancellationToken.None);
        Require(exitReceipt.Success, "inactive roster eligibility canonical separation commit: " + exitReceipt.MessageAr);
        Require(await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM Persons WHERE CurrentServiceNumberA='923451' AND ActiveFlag=0 AND OrganizationalStatus=3;", 1),
                ("SELECT COUNT(*) FROM Users u JOIN Persons p ON p.PersonId=u.LinkedPersonId WHERE p.CurrentServiceNumberA='923451' AND u.ActiveFlag=1;", 0),
                ("SELECT COUNT(*) FROM PersonnelMovements WHERE MovementType=3;", 1),
                ("SELECT COUNT(*) FROM PersonAssignments a JOIN Persons p ON p.PersonId=a.PersonId WHERE p.CurrentServiceNumberA='923451' AND a.ValidToLocalDate IS NULL;", 0)),
            "inactive roster eligibility separation suspends all linked accounts");
        var separatedUser = await ReadUserAsync();
        Require(!separatedUser.Active, "inactive roster eligibility original remains disabled");
        long exitUsers = await CountAsync(db, "SELECT COUNT(*) FROM Users;");
        long exitAudits = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;");
        long exitReceipts = await CountAsync(db, "SELECT COUNT(*) FROM MutationReceipts;");
        long exitHistory = await CountAsync(db, "SELECT COUNT(*) FROM UserRoleHistory;");
        var accountService = new UserAccountManagementService(db);
        var deniedCreate = await accountService.CreateAsync(new System.Text.Json.Nodes.JsonObject
        {
            ["personId"] = original.PersonId, ["username"] = "probe-inactive-roster",
            ["role"] = UserRole.Supervisor.ToString(), ["password"] = replacementPassword,
            ["passwordConfirmation"] = replacementPassword, ["operationId"] = Guid.NewGuid().ToString("N")
        }, exitActor!, CancellationToken.None);
        Require(!deniedCreate.Success && deniedCreate.MessageAr.Contains("فرد نشط", StringComparison.Ordinal),
            "inactive roster eligibility canonical creation denied");
        var deniedReactivate = await accountService.ReactivateAsync(new System.Text.Json.Nodes.JsonObject
        {
            ["userId"] = original.UserId, ["expectedRevision"] = separatedUser.Revision,
            ["reason"] = "اختبار منع إعادة التفعيل بعد الفصل", ["operationId"] = Guid.NewGuid().ToString("N")
        }, exitActor!, CancellationToken.None);
        Require(!deniedReactivate.Success && deniedReactivate.MessageAr.Contains("القوة النشطة", StringComparison.Ordinal),
            "inactive roster eligibility canonical reactivation denied");
        // Refresh using actual native controls; use a new creation search with
        // an active positive control so a broken/empty search cannot pass.
        ExecuteBoundButton(presenter, accounts.OpenCreateCommand);
        var exitCreate = accounts.Create;
        await WaitForAsync(() => exitCreate.IsOpen &&
            FindVisible<NativeAccountCreateView>(presenter, _ => true) is not null);
        EnterText(presenter, "بحث فرد نشط لإنشاء الحساب", "923452");
        ExecuteBoundButton(presenter, exitCreate.SearchCommand);
        await WaitForAsync(() => !exitCreate.IsSearching);
        Require(exitCreate.People.Count == 1 && exitCreate.People.Single().ServiceNumberA == "923452",
            "inactive roster eligibility active search positive control");
        EnterText(presenter, "بحث فرد نشط لإنشاء الحساب", "923451");
        ExecuteBoundButton(presenter, exitCreate.SearchCommand);
        await WaitForAsync(() => !exitCreate.IsSearching);
        ExecuteBoundButton(presenter, exitCreate.PreviewCommand);
        Require(exitCreate.People.Count == 0 && !exitCreate.HasPreview && !exitCreate.CanConfirm && exitCreate.Receipt is null,
            "inactive roster eligibility native search excludes separated person");
        ExecuteBoundButton(presenter, accounts.CloseCreateCommand);
        await WaitForAsync(() => !exitCreate.IsOpen && accounts.IsDataConnected && !accounts.IsLoading);
        EnterText(presenter, "بحث حسابات المستخدمين", username);
        ExecuteBoundButton(presenter, accounts.SearchCommand);
        await WaitForAsync(() => accounts.IsDataConnected && !accounts.IsLoading && accounts.Rows.Count == 1);
        row = accounts.Rows.Single();
        Require(row.UserId == original.UserId && !row.Active && row.Revision == separatedUser.Revision,
            "inactive roster eligibility disabled account retained");
        await OpenActionAsync(row, NativeAccountAction.Reactivate, accounts.ReactivateCommand);
        var exitReason = FindVisible<TextBox>(presenter, b =>
            b.GetBindingExpression(TextBox.TextProperty)?.ParentBinding.Path.Path == "Reason")!;
        exitReason.SetCurrentValue(TextBox.TextProperty, "اختبار منع التفعيل بعد الفصل");
        exitReason.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
        ExecuteBoundButton(presenter, review.PreviewCommand);
        await WaitForAsync(() => review.CanConfirm &&
            FindVisible<Button>(presenter, b => Equals(b.Content, review.ConfirmLabel)) is { IsEnabled: true });
        var exitSubmit = FindVisible<Button>(presenter, b => Equals(b.Content, review.ConfirmLabel))!;
        exitSubmit.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, exitSubmit));
        await WaitForAsync(() => !review.IsBusy && review.NeedsReload);
        Require(review.Receipt is null && review.Prepared is null && !review.CanConfirm &&
            !review.HasUnverifiedCommit && !string.IsNullOrWhiteSpace(review.Error) &&
            await ReadUserAsync() == separatedUser,
            "inactive roster eligibility native reactivation denied");
        Require(await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM Users;", exitUsers),
                ("SELECT COUNT(*) FROM AuditEvents;", exitAudits),
                ("SELECT COUNT(*) FROM MutationReceipts;", exitReceipts),
                ("SELECT COUNT(*) FROM UserRoleHistory;", exitHistory),
                ("SELECT COUNT(*) FROM Persons;", 3),
                ("SELECT COUNT(*) FROM PersonnelMovements WHERE MovementType=3;", 1),
                ("SELECT COUNT(*) FROM Users u JOIN Persons p ON p.PersonId=u.LinkedPersonId WHERE p.CurrentServiceNumberA='923451' AND u.ActiveFlag=1;", 0)),
            "inactive roster eligibility rejected mutations preserve durable evidence");
        ExecuteBoundButton(presenter, accounts.CloseLifecycleCommand);
        await WaitForAsync(() => !review.IsOpen && accounts.IsDataConnected && !accounts.IsLoading);
        await vm.LogoutAsync();
        Require(!await vm.LoginAsync(username, password) && !vm.IsAuthenticated &&
            !await vm.LoginAsync("probe-replacement-supervisor", replacementPassword) && !vm.IsAuthenticated &&
            await CountAsync(db, "SELECT COUNT(*) FROM UserSessions WHERE RevokedFlag=0;") == 0,
            "inactive roster eligibility both suspended credentials denied");
        Console.WriteLine("NATIVE INACTIVE ROSTER ACCOUNT ELIGIBILITY PASS");
        Console.WriteLine("NATIVE ACCOUNT LIFECYCLE ACCEPTANCE PASS");
    }

    private static async Task ProbeAccountPasswordAsync(ContentControl presenter, NativeShellViewModel vm,
        AlTamamDbContext db, BridgeSharedServices services, FixtureBackend backend, string founderPassword)
    {
        const string gridName = "كشف حسابات المستخدمين للقراءة فقط";
        const string username = "probe-supervisor-edited";
        string originalPassword = "AaZ123" + Convert.ToHexString(RandomNumberGenerator.GetBytes(12));
        string newPassword = "BbY456" + Convert.ToHexString(RandomNumberGenerator.GetBytes(12));
        string founderName = vm.Username;
        await ProbeAccountCreateReviewAsync(presenter, vm, db, originalPassword);
        var accounts = vm.Accounts;
        var original = accounts.Rows.Single();
        Require(original.Username == username && original.Role == UserRole.Supervisor && original.Revision == 1,
            "account password canonical created target");
        await vm.LogoutAsync();
        Require(await vm.LoginAsync(username, originalPassword) && vm.ActiveRole == UserRole.Supervisor,
            "account password original credentials authenticate");
        string priorNonce = backend.LastIssued!.SessionNonce;
        await vm.LogoutAsync();
        Require(await services.ResolveSessionAsync(priorNonce) is null,
            "account password prior supervisor session logged out");
        Require(await vm.LoginAsync(founderName, founderPassword) &&
            vm.ActiveRole == UserRole.GeneralAdministration, "account password founder reauthenticated");
        await RecordProbeOperatorActionAsync(vm, "account password catalogue");
        vm.NavigateCommand.Execute(NativeScreen.Accounts);
        await WaitForAsync(() => accounts.IsDataConnected && !accounts.IsLoading &&
            FindNamedGrid(presenter, gridName) is { IsLoaded: true, IsVisible: true });
        var founder = accounts.Rows.Single(r => r.Username == founderName);
        Require(!accounts.ChangePasswordCommand.CanExecute(founder),
            "account password founder self modification denied");
        EnterText(presenter, "بحث حسابات المستخدمين", username);
        ExecuteBoundButton(presenter, accounts.SearchCommand);
        await WaitForAsync(() => accounts.IsDataConnected && !accounts.IsLoading && accounts.Rows.Count == 1);
        var row = accounts.Rows.Single();
        Require(row.UserId == original.UserId && row.Revision == 1 && row.CanModify &&
            !accounts.ChangePasswordCommand.CanExecute(original),
            "account password stale row rejected");

        async Task<(string Hash, string Salt, string Identity)> ReadCredentialAsync()
        {
            using var connection = db.CreateOpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT CredentialHash,PasswordSalt,
                    UserId || '|' || LinkedPersonId || '|' || Username || '|' || NormalizedUsername ||
                    '|' || Role || '|' || ActiveFlag || '|' || CreatedByUserId ||
                    '|' || CreatedByDisplaySnapshot || '|' || CreatedAtUtc
                FROM Users WHERE UserId=$id;
                """;
            command.Parameters.AddWithValue("$id", row.UserId);
            using var reader = await command.ExecuteReaderAsync();
            Require(await reader.ReadAsync(), "account password durable target exists");
            return (reader.GetString(0), reader.GetString(1), reader.GetString(2));
        }

        var before = await ReadCredentialAsync();
        long users = await CountAsync(db, "SELECT COUNT(*) FROM Users;");
        long receipts = await CountAsync(db, "SELECT COUNT(*) FROM MutationReceipts;");
        long audits = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;");
        long history = await CountAsync(db, "SELECT COUNT(*) FROM UserRoleHistory;");
        var grid = FindNamedGrid(presenter, gridName)!;
        grid.ScrollIntoView(row, grid.Columns.Last());
        grid.UpdateLayout();
        await WaitForAsync(() => FindVisible<Button>(grid, b =>
            ReferenceEquals(b.Command, accounts.ChangePasswordCommand) && ReferenceEquals(b.CommandParameter, row)) is not null);
        ExecuteBoundButton(grid, accounts.ChangePasswordCommand);
        var review = accounts.Lifecycle;
        await WaitForAsync(() => review.IsOpen &&
            FindVisible<NativeAccountLifecycleView>(presenter, _ => true) is not null);
        Require(review.Action == NativeAccountAction.ChangePassword && review.NeedsPassword &&
            !review.NeedsReason && !review.CanConfirm && ReferenceEquals(review.Row, row),
            "account password real row action and explicit preview required");
        ExecuteBoundButton(presenter, review.PreviewCommand);
        await WaitForAsync(() => review.CanConfirm &&
            FindVisible<PasswordBox>(presenter, b =>
                System.Windows.Automation.AutomationProperties.GetName(b) == "كلمة المرور الجديدة") is not null);
        Require(review.Prepared is { } intent && ReferenceEquals(intent.Row, row) &&
            intent.Action == NativeAccountAction.ChangePassword && intent.Reason == "",
            "account password exact reviewed identity and revision");
        var password = FindVisible<PasswordBox>(presenter, b =>
            System.Windows.Automation.AutomationProperties.GetName(b) == "كلمة المرور الجديدة")!;
        var confirmation = FindVisible<PasswordBox>(presenter, b =>
            System.Windows.Automation.AutomationProperties.GetName(b) == "تأكيد كلمة المرور الجديدة")!;
        var submit = FindVisible<Button>(presenter, b => Equals(b.Content, review.ConfirmLabel));
        Require(submit is { IsEnabled: true }, "account password actual WPF confirm");
        password.Password = newPassword;
        confirmation.Password = newPassword + "X";
        submit!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, submit));
        await WaitForAsync(() => !review.IsBusy && password.Password.Length == 0 && confirmation.Password.Length == 0);
        Require(review.Receipt is null && review.CanConfirm && !string.IsNullOrWhiteSpace(review.Error) &&
            await ReadCredentialAsync() == before &&
            await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM MutationReceipts;", receipts),
                ("SELECT COUNT(*) FROM AuditEvents;", audits)),
            "account password mismatch denies rotation without writes");
        password.Password = confirmation.Password = newPassword;
        submit.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, submit));
        await WaitForAsync(() => !review.IsBusy && review.Receipt is not null);
        Require(review.Receipt is { } receipt && receipt.UserId == row.UserId && receipt.Active &&
            receipt.Revision == row.Revision + 1 && !review.CanConfirm && !review.HasUnverifiedCommit &&
            review.Prepared is null && password.Password.Length == 0 && confirmation.Password.Length == 0,
            "account password verified receipt and cleared secrets");
        submit.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, submit));
        var after = await ReadCredentialAsync();
        Require(after.Hash != before.Hash && after.Salt != before.Salt && after.Identity == before.Identity,
            "account password credential hash and salt rotate without identity change");
        Require(await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM Users;", users),
                ("SELECT COUNT(*) FROM UserRoleHistory;", history),
                ("SELECT COUNT(*) FROM MutationReceipts;", receipts + 1),
                ("SELECT COUNT(*) FROM MutationReceipts WHERE ActionName='ChangeUserPassword';", 1),
                ("SELECT COUNT(*) FROM AuditEvents;", audits + 1),
                ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='USER_PASSWORD_CHANGE';", 1),
                ("SELECT COUNT(*) FROM Persons;", 3),
                ("SELECT COUNT(*) FROM AttendanceRecords;", 0)) &&
            await services.ResolveSessionAsync(priorNonce) is null,
            "account password exactly one rotation audit receipt and prior session remains revoked");
        ExecuteBoundButton(presenter, accounts.CloseLifecycleCommand);
        await WaitForAsync(() => !review.IsOpen && accounts.IsDataConnected && !accounts.IsLoading &&
            accounts.Rows.Count == 1 && accounts.Rows.Single().Revision == 2);
        var refreshed = accounts.Rows.Single();
        Require(refreshed.UserId == row.UserId && refreshed.PersonId == row.PersonId &&
            refreshed.Role == row.Role && refreshed.Active && refreshed.CanModify &&
            !accounts.ChangePasswordCommand.CanExecute(row) && review.Receipt is null,
            "account password refreshed grid rejects old revision and clears review");
        await vm.LogoutAsync();
        Require(!await vm.LoginAsync(username, originalPassword) && !vm.IsAuthenticated &&
            await CountAsync(db, "SELECT COUNT(*) FROM UserSessions WHERE RevokedFlag=0;") == 0,
            "account password old credentials denied after rotation");
        Require(await vm.LoginAsync(username, newPassword) && vm.ActiveRole == UserRole.Supervisor &&
            !vm.NavigateCommand.CanExecute(NativeScreen.Accounts),
            "account password new credentials authenticate with unchanged role");
        string newNonce = backend.LastIssued!.SessionNonce;
        await vm.LogoutAsync();
        Require(!vm.IsAuthenticated && !accounts.IsDataConnected && accounts.Rows.Count == 0 &&
            !review.IsOpen && review.Prepared is null && review.Receipt is null &&
            await services.ResolveSessionAsync(newNonce) is null &&
            await CountAsync(db, "SELECT COUNT(*) FROM UserSessions WHERE RevokedFlag=0;") == 0,
            "account password final logout durable and review scrubbed");
        Console.WriteLine("NATIVE ACCOUNT PASSWORD ACCEPTANCE PASS");
    }

    private static async Task ProbeAccountRolesAsync(ContentControl presenter, NativeShellViewModel vm,
        AlTamamDbContext db, BridgeSharedServices services, FixtureBackend backend, string outputFolder)
    {
        const string gridName = "كشف حسابات المستخدمين للقراءة فقط";
        var accounts = vm.Accounts;
        string adminPassword = "AaZ123" + Convert.ToHexString(RandomNumberGenerator.GetBytes(12));
        string supervisorPassword = "BbY456" + Convert.ToHexString(RandomNumberGenerator.GetBytes(12));
        var initialUsersSnapshot = await ReadProbeCountsAsync(db,
            "SELECT COUNT(*) FROM Users;",
            "SELECT COUNT(*) FROM MutationReceipts;");
        long initialUsers = initialUsersSnapshot[0];
        long initialReceipts = initialUsersSnapshot[1];
        Require(initialUsers == 1 && await CountAsync(db, "SELECT COUNT(*) FROM Persons;") == 3,
            "account roles isolated founder and three persons");

        async Task OpenAccountsAsync()
        {
            await RecordProbeOperatorActionAsync(vm, "account roles open catalogue");
            Require(vm.NavigateCommand.CanExecute(NativeScreen.Accounts), "account roles authorized catalogue");
            vm.NavigateCommand.Execute(NativeScreen.Accounts);
            await WaitForAsync(() => accounts.IsDataConnected && !accounts.IsLoading &&
                FindNamedGrid(presenter, gridName) is { IsLoaded: true, IsVisible: true });
        }

        async Task<NativeAccountCreateReceipt> CreateThroughViewAsync(string number, string name,
            UserRole targetRole, string password, bool restricted)
        {
            await RecordProbeOperatorActionAsync(vm, "account roles review creation");
            ExecuteBoundButton(presenter, accounts.OpenCreateCommand);
            var create = accounts.Create;
            await WaitForAsync(() => create.IsOpen &&
                FindVisible<NativeAccountCreateView>(presenter, _ => true) is not null);
            Require(create.RoleChoices.Select(r => r.Value).SequenceEqual(restricted
                ? new[] { UserRole.Supervisor }
                : new[] { UserRole.OrdinaryAdministration, UserRole.Supervisor }),
                "account roles exact permitted role choices");
            EnterText(presenter, "بحث فرد نشط لإنشاء الحساب", number);
            ExecuteBoundButton(presenter, create.SearchCommand);
            await WaitForAsync(() => !create.IsSearching && create.People.Count == 1);
            var person = create.People.Single();
            Require(person.ServiceNumberA == number, "account roles exact selected person");
            var picker = FindVisible<ComboBox>(presenter, b =>
                System.Windows.Automation.AutomationProperties.GetName(b) == "اختر فردا نشطا")!;
            picker.SetCurrentValue(System.Windows.Controls.Primitives.Selector.SelectedItemProperty, person);
            picker.GetBindingExpression(System.Windows.Controls.Primitives.Selector.SelectedItemProperty)!.UpdateSource();
            var role = FindVisible<ComboBox>(presenter, b =>
                b.GetBindingExpression(System.Windows.Controls.Primitives.Selector.SelectedValueProperty)?.ParentBinding.Path.Path == "Role")!;
            var username = FindVisible<TextBox>(presenter, b =>
                b.GetBindingExpression(TextBox.TextProperty)?.ParentBinding.Path.Path == "Username")!;
            username.SetCurrentValue(TextBox.TextProperty, name);
            username.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
            if (restricted)
            {
                create.Role = UserRole.OrdinaryAdministration;
                ExecuteBoundButton(presenter, create.PreviewCommand);
                Require(create.Role is null && !create.HasPreview && !create.CanConfirm,
                    "account roles rejects ordinary-admin elevation in native review");
                var actor = await services.ResolveSessionAsync(backend.LastIssued!.SessionNonce);
                Require(actor is not null && actor.Role == UserRole.OrdinaryAdministration,
                    "account roles real restricted principal");
                var usersSnapshot = await ReadProbeCountsAsync(db,
                    "SELECT COUNT(*) FROM Users;",
                    "SELECT COUNT(*) FROM MutationReceipts;",
                    "SELECT COUNT(*) FROM AuditEvents;");
                long users = usersSnapshot[0];
                long receipts = usersSnapshot[1];
                long audits = usersSnapshot[2];
                var rejected = await new UserAccountManagementService(db).CreateAsync(new System.Text.Json.Nodes.JsonObject
                {
                    ["personId"] = person.PersonId, ["username"] = name,
                    ["role"] = UserRole.OrdinaryAdministration.ToString(),
                    ["password"] = password, ["passwordConfirmation"] = password,
                    ["operationId"] = Guid.NewGuid().ToString("N")
                }, actor!, CancellationToken.None);
                Require(!rejected.Success && rejected.Code == BridgeErrorCodes.Unauthorized &&
                    await CountsMatchAsync(db,
                        ("SELECT COUNT(*) FROM Users;", users),
                        ("SELECT COUNT(*) FROM MutationReceipts;", receipts),
                        ("SELECT COUNT(*) FROM AuditEvents;", audits)),
                    "account roles canonical service denies escalation without writes");
            }
            role.SetCurrentValue(System.Windows.Controls.Primitives.Selector.SelectedValueProperty, targetRole);
            role.GetBindingExpression(System.Windows.Controls.Primitives.Selector.SelectedValueProperty)!.UpdateSource();
            ExecuteBoundButton(presenter, create.PreviewCommand);
            await WaitForAsync(() => create.CanConfirm &&
                FindVisible<PasswordBox>(presenter, b =>
                    System.Windows.Automation.AutomationProperties.GetName(b) == "كلمة مرور الحساب الجديد") is not null);
            Require(create.Prepared is { } intent && intent.Person.PersonId == person.PersonId &&
                intent.Role == targetRole && intent.Username == name, "account roles exact reviewed intent");
            var passwordBox = FindVisible<PasswordBox>(presenter, b =>
                System.Windows.Automation.AutomationProperties.GetName(b) == "كلمة مرور الحساب الجديد")!;
            var confirmBox = FindVisible<PasswordBox>(presenter, b =>
                System.Windows.Automation.AutomationProperties.GetName(b) == "تأكيد كلمة مرور الحساب الجديد")!;
            var submit = FindVisible<Button>(presenter, b => Equals(b.Content, create.ConfirmLabel));
            Require(submit is { IsEnabled: true }, "account roles actual WPF submit");
            passwordBox.Password = confirmBox.Password = password;
            submit!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, submit));
            await WaitForAsync(() => !create.IsBusy && create.Receipt is not null);
            var receipt = create.Receipt!;
            Require(receipt.PersonId == person.PersonId && receipt.Username == name && receipt.Role == targetRole &&
                !create.CanConfirm && !create.HasUnverifiedCommit &&
                passwordBox.Password.Length == 0 && confirmBox.Password.Length == 0,
                "account roles verified native creation receipt and cleared passwords");
            ExecuteBoundButton(presenter, accounts.CloseCreateCommand);
            await WaitForAsync(() => !create.IsOpen && accounts.IsDataConnected && !accounts.IsLoading);
            Require(create.People.Count == 0 && create.Prepared is null && create.Receipt is null,
                "account roles closed creation clears review");
            return receipt;
        }

        async Task LogoutAndVerifyAsync()
        {
            string nonce = backend.LastIssued!.SessionNonce;
            await vm.LogoutAsync();
            Require(!vm.IsAuthenticated && !accounts.IsDataConnected && accounts.Rows.Count == 0 &&
                !accounts.Create.IsOpen && !accounts.Lifecycle.IsOpen &&
                !vm.NavigateCommand.CanExecute(NativeScreen.Accounts) &&
                await services.ResolveSessionAsync(nonce) is null &&
                await CountAsync(db, "SELECT COUNT(*) FROM UserSessions WHERE RevokedFlag=0;") == 0,
                "account roles durable logout and account state scrub");
        }

        await OpenAccountsAsync();
        var founder = accounts.Rows.Single();
        var admin = await CreateThroughViewAsync("923451", "probe-ordinary-admin",
            UserRole.OrdinaryAdministration, adminPassword, restricted: false);
        await LogoutAndVerifyAsync();
        Require(await vm.LoginAsync(admin.Username, adminPassword) && vm.ActiveRole == UserRole.OrdinaryAdministration &&
            vm.CanManageAccounts, "account roles real ordinary-admin login");
        await OpenAccountsAsync();
        Require(accounts.Total == 0 && accounts.Rows.Count == 0 &&
            FindNamedGrid(presenter, gridName)!.Items.Count == 0 &&
            !accounts.ChangePasswordCommand.CanExecute(founder) && !accounts.DeactivateCommand.CanExecute(founder),
            "account roles ordinary admin cannot discover founder or own account");
        EnterText(presenter, "بحث حسابات المستخدمين", founder.Username);
        ExecuteBoundButton(presenter, accounts.SearchCommand);
        await WaitForAsync(() => accounts.IsDataConnected && !accounts.IsLoading);
        Require(accounts.Total == 0 && accounts.Rows.Count == 0, "account roles founder search remains hidden");
        EnterText(presenter, "بحث حسابات المستخدمين", "");
        ExecuteBoundButton(presenter, accounts.SearchCommand);
        await WaitForAsync(() => accounts.IsDataConnected && !accounts.IsLoading);
        var supervisor = await CreateThroughViewAsync("923452", "probe-limited-supervisor",
            UserRole.Supervisor, supervisorPassword, restricted: true);
        Require(accounts.Total == 1 && accounts.Rows.Count == 1 &&
            accounts.Rows.Single().UserId == supervisor.UserId && accounts.Rows.Single().CanModify &&
            accounts.Rows.Single().CreatedBy.Contains(admin.Username, StringComparison.Ordinal),
            "account roles ordinary catalogue exposes only created supervisor");
        using (var connection = db.CreateOpenConnection())
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT COUNT(*) FROM Users WHERE UserId=$id AND LinkedPersonId=$person AND Role=$role
                  AND CreatedByUserId=$creator AND ActiveFlag=1 AND RowVersion=1;
                """;
            command.Parameters.AddWithValue("$id", supervisor.UserId);
            command.Parameters.AddWithValue("$person", supervisor.PersonId);
            command.Parameters.AddWithValue("$role", (int)UserRole.Supervisor);
            command.Parameters.AddWithValue("$creator", admin.UserId);
            Require(Convert.ToInt64(await command.ExecuteScalarAsync()) == 1,
                "account roles durable supervisor attribution");
            command.Parameters["$id"].Value = admin.UserId;
            command.Parameters["$person"].Value = admin.PersonId;
            command.Parameters["$role"].Value = (int)UserRole.OrdinaryAdministration;
            command.Parameters["$creator"].Value = founder.UserId;
            Require(Convert.ToInt64(await command.ExecuteScalarAsync()) == 1,
                "account roles durable ordinary-admin attribution");
        }
        Require(await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM Users;", initialUsers + 2),
                ("SELECT COUNT(*) FROM MutationReceipts;", initialReceipts + 2),
                ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='USER_CREATE';", 2),
                ("SELECT COUNT(*) FROM Persons;", 3),
                ("SELECT COUNT(*) FROM AttendanceRecords;", 0)),
            "account roles exactly two account commits and no attendance mutation");
        // Phase 12L.5: verify actual role-scoped settings readback and reject
        // supervisor attempts even if a caller bypasses the visible controls.
        async Task ProbeSettingsRoleAsync(string actorName, UserRole role)
        {
            await RecordProbeOperatorActionAsync(vm, "settings role boundary read");
            var settings = vm.Settings;
            async Task<List<(string Key, string Value, string Updated)>> ReadSettingsRowsAsync()
            {
                using var connection = db.CreateOpenConnection();
                using var command = connection.CreateCommand();
                command.CommandText = "SELECT SettingKey,SettingValue,UpdatedAtUtc FROM AppSettings ORDER BY SettingKey;";
                using var reader = await command.ExecuteReaderAsync();
                var rows = new List<(string, string, string)>();
                while (await reader.ReadAsync())
                    rows.Add((reader.GetString(0), reader.GetString(1), reader.GetString(2)));
                return rows;
            }
            var before = await ReadSettingsRowsAsync();
            var beforeAuditsSnapshot = await ReadProbeCountsAsync(db,
                "SELECT COUNT(*) FROM AuditEvents;",
                "SELECT COUNT(*) FROM MutationReceipts;");
            long beforeAudits = beforeAuditsSnapshot[0];
            long beforeReceipts = beforeAuditsSnapshot[1];
            Require(vm.NavigateCommand.CanExecute(NativeScreen.Settings), "settings roles authorized navigation");
            vm.NavigateCommand.Execute(NativeScreen.Settings);
            await WaitForAsync(() => ReferenceEquals(presenter.Content, settings) &&
                settings.Overview.HasSnapshot && !settings.Overview.IsLoading &&
                FindVisible<Button>(presenter, b => ReferenceEquals(b.Command, settings.Overview.RefreshCommand)) is not null);
            var snapshot = settings.Overview.Snapshot!;
            bool ordinary = role == UserRole.OrdinaryAdministration;
            Require(snapshot.Username == actorName && snapshot.Role == role &&
                snapshot.HasAttendanceSettings == ordinary && !settings.IsReviewOpen &&
                !settings.CanExportRecovery,
                "settings roles canonical identity and restricted recovery");
            Require(settings.OpenDueClockCommand.CanExecute(null) == ordinary &&
                settings.OpenLockClockCommand.CanExecute(null) == ordinary &&
                settings.OpenScheduleCommand.CanExecute(null) == ordinary,
                "settings roles administrative clock and backup schedule gate");
            if (!ordinary)
            {
                Require(!snapshot.HasDefaultStatusChoices &&
                    !settings.OpenDefaultStatusCommand.CanExecute(null) &&
                    !settings.OpenMonthlyExportCommand.CanExecute(null) &&
                    !settings.OpenHistoricalCommand.CanExecute(null) &&
                    !settings.OpenCatchUpCommand.CanExecute(null) &&
                    !settings.EnablePolicyCommand.CanExecute(null) &&
                    !settings.DisablePolicyCommand.CanExecute(null),
                    "settings roles supervisor privileged commands denied");
                settings.OpenClock(NativeAttendanceClockKind.Due);
                settings.OpenSchedule();
                settings.OpenDefaultStatus();
                settings.OpenMonthlyExport();
                Require(!settings.IsReviewOpen,
                    "settings roles direct supervisor attempts open no review");
            }
            Require(before.SequenceEqual(await ReadSettingsRowsAsync()) &&
                await CountsMatchAsync(db,
                        ("SELECT COUNT(*) FROM AuditEvents;", beforeAudits),
                        ("SELECT COUNT(*) FROM MutationReceipts;", beforeReceipts)),
                "settings roles reads and denied attempts preserve durable state");
            if (ordinary)
            {
                // Disposable encrypted fixture: actual bound WPF reviews, not direct SQL writes.
                var clock = settings.AttendanceClock;
                async Task ProbeClockCommitAsync(NativeAttendanceClockKind kind,
                    System.Windows.Input.ICommand open, string key)
                {
                    await RecordProbeOperatorActionAsync(vm, "open attendance clock review " + key);
                    var previous = settings.Overview.Snapshot!.AttendanceSettings!;
                    string old = kind == NativeAttendanceClockKind.Due ? previous.DueTime : previous.LockTime;
                    string first = old == "06:10" ? "06:20" : "06:10";
                    string second = old == "07:15" ? "07:25" : "07:15";
                    var rows = await ReadSettingsRowsAsync();
                    var auditsSnapshot = await ReadProbeCountsAsync(db,
                        "SELECT COUNT(*) FROM AuditEvents;",
                        "SELECT COUNT(*) FROM MutationReceipts;",
                        "SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='ATTENDANCE_CLOCK_SET';",
                        "SELECT COUNT(*) FROM MutationReceipts WHERE ActionName='SetAttendanceSchedule';");
                    long audits = auditsSnapshot[0];
                    long receipts = auditsSnapshot[1];
                    long clockAudits = auditsSnapshot[2];
                    long clockReceipts = auditsSnapshot[3];
                    await WaitForAsync(() => FindVisible<Button>(presenter, b =>
                        ReferenceEquals(b.Command, open)) is { IsEnabled: true });
                    ExecuteBoundButton(presenter, open);
                    await WaitForAsync(() => clock.IsOpen && FindVisible<TextBox>(presenter, t =>
                        t.GetBindingExpression(TextBox.TextProperty)?.ParentBinding.Path.Path == "AttendanceClock.Time")
                        is { IsEnabled: true });
                    Require(clock.PreviousTime == old && !clock.CanConfirm,
                        "clock commit opens exact saved time without approval");
                    void SetTime(string value)
                    {
                        var field = FindVisible<TextBox>(presenter, t =>
                            t.GetBindingExpression(TextBox.TextProperty)?.ParentBinding.Path.Path == "AttendanceClock.Time");
                        Require(field is { IsEnabled: true, IsReadOnly: false }, "clock commit bound input");
                        field!.SetCurrentValue(TextBox.TextProperty, value);
                        field.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
                        Require(clock.Time == value, "clock commit binding updates draft");
                    }
                    SetTime("24:00");
                    ExecuteBoundButton(presenter, clock.PreviewCommand);
                    Require(!clock.HasPreview && !clock.CanConfirm, "clock commit rejects invalid time");
                    SetTime(first);
                    ExecuteBoundButton(presenter, clock.PreviewCommand);
                    Require(clock.CanConfirm && clock.Prepared?.Time == first,
                        "clock commit explicit preview");
                    SetTime(second);
                    Require(!clock.HasPreview && !clock.CanConfirm,
                        "clock commit editing revokes approval");
                    ExecuteBoundButton(presenter, clock.PreviewCommand);
                    Require(clock.CanConfirm && clock.Prepared?.Time == second &&
                        rows.SequenceEqual(await ReadSettingsRowsAsync()) &&
                        await CountsMatchAsync(db,
                        ("SELECT COUNT(*) FROM AuditEvents;", audits),
                        ("SELECT COUNT(*) FROM MutationReceipts;", receipts)),
                        "clock commit preview performs no durable write");
                    ExecuteBoundButton(presenter, settings.CloseClockCommand);
                    await WaitForAsync(() => !settings.IsReviewOpen && !settings.Overview.IsLoading);
                    Require(rows.SequenceEqual(await ReadSettingsRowsAsync()) &&
                        await CountsMatchAsync(db,
                        ("SELECT COUNT(*) FROM AuditEvents;", audits),
                        ("SELECT COUNT(*) FROM MutationReceipts;", receipts)),
                        "clock commit cancel preserves durable state");
                    ExecuteBoundButton(presenter, open);
                    await WaitForAsync(() => clock.IsOpen && FindVisible<TextBox>(presenter, t =>
                        t.GetBindingExpression(TextBox.TextProperty)?.ParentBinding.Path.Path == "AttendanceClock.Time")
                        is { IsEnabled: true });
                    SetTime(second);
                    ExecuteBoundButton(presenter, clock.PreviewCommand);
                    ExecuteBoundButton(presenter, clock.ConfirmCommand);
                    await WaitForAsync(() => !clock.IsBusy);
                    var expected = kind == NativeAttendanceClockKind.Due
                        ? previous with { DueTime = second } : previous with { LockTime = second };
                    Require(clock.Receipt == expected && !clock.CanConfirm && !clock.HasUnverifiedCommit,
                        "clock commit verified receipt and no repeat: " + clock.Error);
                    var saved = await ReadSettingsRowsAsync();
                    Require(saved.Single(x => x.Key == key).Value == second &&
                        rows.Where(x => x.Key != key).SequenceEqual(saved.Where(x => x.Key != key)) &&
                        await CountsMatchAsync(db,
                        ("SELECT COUNT(*) FROM AuditEvents;", audits + 1),
                        ("SELECT COUNT(*) FROM MutationReceipts;", receipts + 1),
                        ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='ATTENDANCE_CLOCK_SET';", clockAudits + 1),
                        ("SELECT COUNT(*) FROM MutationReceipts WHERE ActionName='SetAttendanceSchedule';", clockReceipts + 1)),
                        "clock commit exact independent SQLCipher row audit and receipt");
                    ExecuteBoundButton(presenter, settings.CloseClockCommand);
                    await WaitForAsync(() => !settings.IsReviewOpen && !settings.Overview.IsLoading &&
                        settings.Overview.Snapshot?.AttendanceSettings == expected);
                    Require(clock.Receipt is null && !clock.IsOpen,
                        "clock commit refreshed canonical settings and cleared review");
                }
                await ProbeClockCommitAsync(NativeAttendanceClockKind.Due, settings.OpenDueClockCommand,
                    "AutoAttendanceDueTimeLocal");
                await ProbeClockCommitAsync(NativeAttendanceClockKind.Lock, settings.OpenLockClockCommand,
                    "DailyAttendanceLockTimeLocal");
                // Phase 12L.7: verify the independent default-status setting through
                // the bound WPF picker and canonical SQLCipher mutation, not fixture writes.
                var status = settings.DefaultStatus;
                var policyBefore = settings.Overview.Snapshot!.AttendanceSettings!;
                var statusRows = await ReadSettingsRowsAsync();
                var statusAuditsSnapshot = await ReadProbeCountsAsync(db,
                    "SELECT COUNT(*) FROM AuditEvents;",
                    "SELECT COUNT(*) FROM MutationReceipts;",
                    "SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='AUTO_ATTENDANCE_DEFAULT_STATUS_SET';",
                    "SELECT COUNT(*) FROM MutationReceipts WHERE ActionName='SetAutoAttendanceDefaultStatus';",
                    "SELECT COUNT(*) FROM AttendanceRecords;");
                long statusAudits = statusAuditsSnapshot[0];
                long statusReceipts = statusAuditsSnapshot[1];
                long defaultAudits = statusAuditsSnapshot[2];
                long defaultReceipts = statusAuditsSnapshot[3];
                long attendanceRows = statusAuditsSnapshot[4];
                async Task OpenDefaultReviewAsync()
                {
                    await RecordProbeOperatorActionAsync(vm, "open default attendance status review");
                    await WaitForAsync(() => FindVisible<Button>(presenter, b =>
                        ReferenceEquals(b.Command, settings.OpenDefaultStatusCommand)) is { IsEnabled: true });
                    ExecuteBoundButton(presenter, settings.OpenDefaultStatusCommand);
                    await WaitForAsync(() => status.IsOpen && FindVisible<ComboBox>(presenter, b =>
                        b.GetBindingExpression(ComboBox.SelectedItemProperty)?.ParentBinding.Path.Path == "DefaultStatus.Selected")
                        is { IsEnabled: true });
                }
                ComboBox DefaultPicker() => FindVisible<ComboBox>(presenter, b =>
                    b.GetBindingExpression(ComboBox.SelectedItemProperty)?.ParentBinding.Path.Path == "DefaultStatus.Selected")!;
                void SelectDefault(NativeDefaultStatusChoice? choice)
                {
                    var picker = DefaultPicker();
                    picker.SetCurrentValue(ComboBox.SelectedItemProperty, choice);
                    picker.GetBindingExpression(ComboBox.SelectedItemProperty)!.UpdateSource();
                    Require(ReferenceEquals(status.Selected, choice), "default status actual picker updates draft");
                }
                async Task AssertDefaultUnchangedAsync()
                {
                    Require(statusRows.SequenceEqual(await ReadSettingsRowsAsync()) &&
                        await CountsMatchAsync(db,
                        ("SELECT COUNT(*) FROM AuditEvents;", statusAudits),
                        ("SELECT COUNT(*) FROM MutationReceipts;", statusReceipts),
                        ("SELECT COUNT(*) FROM AttendanceRecords;", attendanceRows)),
                        "default status preview and cancellation preserve durable state");
                }
                await OpenDefaultReviewAsync();
                Require(!status.CanConfirm && status.Before == policyBefore &&
                    DefaultPicker().Items.Count == status.Choices.Count &&
                    status.Choices.Count >= 2 && status.Choices.All(x => x.IsValid &&
                        x.Id is not ("STS-LEAVE" or "STS-PERMISSION")),
                    "default status bound catalogue excludes ranged choices");
                string desiredId = policyBefore.DefaultStatusId == "STS-PRESENT" ? "STS-ABSENT" : "STS-PRESENT";
                var choice = status.Choices.Single(x => x.Id == desiredId);
                SelectDefault(null);
                ExecuteBoundButton(presenter, status.PreviewCommand);
                Require(!status.HasPreview && !status.CanConfirm, "default status empty choice denied");
                status.Selected = new NativeDefaultStatusChoice(choice.Id, choice.Name);
                Require(status.Selected is null && !status.CanConfirm, "default status forged choice denied");
                SelectDefault(choice);
                ExecuteBoundButton(presenter, status.PreviewCommand);
                Require(status.CanConfirm && ReferenceEquals(status.Prepared?.Choice, choice),
                    "default status explicit canonical preview");
                SelectDefault(null);
                Require(!status.HasPreview && !status.CanConfirm, "default status selection revokes approval");
                SelectDefault(choice);
                ExecuteBoundButton(presenter, status.PreviewCommand);
                await AssertDefaultUnchangedAsync();
                ExecuteBoundButton(presenter, settings.CloseDefaultStatusCommand);
                await WaitForAsync(() => !settings.IsReviewOpen && !settings.Overview.IsLoading);
                await AssertDefaultUnchangedAsync();
                await OpenDefaultReviewAsync();
                choice = status.Choices.Single(x => x.Id == desiredId);
                SelectDefault(choice);
                ExecuteBoundButton(presenter, status.PreviewCommand);
                ExecuteBoundButton(presenter, status.ConfirmCommand);
                await WaitForAsync(() => !status.IsBusy);
                var expectedPolicy = policyBefore with
                { DefaultStatusId = choice.Id, DefaultStatusName = choice.Name, Configured = true };
                Require(status.Receipt == expectedPolicy && !status.CanConfirm && !status.HasUnverifiedCommit,
                    "default status verified receipt preserves clocks: " + status.Error);
                var statusSaved = await ReadSettingsRowsAsync();
                const string defaultKey = "AutoAttendanceDefaultStatusId";
                Require(statusSaved.Single(x => x.Key == defaultKey).Value == choice.Id &&
                    statusRows.Where(x => x.Key != defaultKey).SequenceEqual(statusSaved.Where(x => x.Key != defaultKey)) &&
                    await CountsMatchAsync(db,
                        ("SELECT COUNT(*) FROM AuditEvents;", statusAudits + 1),
                        ("SELECT COUNT(*) FROM MutationReceipts;", statusReceipts + 1),
                        ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='AUTO_ATTENDANCE_DEFAULT_STATUS_SET';", defaultAudits + 1),
                        ("SELECT COUNT(*) FROM MutationReceipts WHERE ActionName='SetAutoAttendanceDefaultStatus';", defaultReceipts + 1),
                        ("SELECT COUNT(*) FROM AttendanceRecords;", attendanceRows)),
                    "default status exact independent SQLCipher row audit and receipt");
                ExecuteBoundButton(presenter, settings.CloseDefaultStatusCommand);
                await WaitForAsync(() => !settings.IsReviewOpen && !settings.Overview.IsLoading &&
                    settings.Overview.Snapshot?.AttendanceSettings == expectedPolicy);
                Require(status.Receipt is null && status.Selected is null && status.Choices.Count == 0,
                    "default status canonical refresh clears review");
                // Phase 12L.8: review and persist a disabled schedule without
                // creating or pruning any backup files in the disposable fixture.
                var schedule = settings.Schedule;
                var backupBefore = settings.Overview.Snapshot!;
                var backupRows = await ReadSettingsRowsAsync();
                var backupAuditsSnapshot = await ReadProbeCountsAsync(db,
                    "SELECT COUNT(*) FROM AuditEvents;",
                    "SELECT COUNT(*) FROM MutationReceipts;",
                    "SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='AUTO_BACKUP_SCHEDULE_CHANGED';",
                    "SELECT COUNT(*) FROM MutationReceipts WHERE ActionName='UpdateBackupSchedule';",
                    "SELECT COUNT(*) FROM BackupHistory;");
                long backupAudits = backupAuditsSnapshot[0];
                long backupReceipts = backupAuditsSnapshot[1];
                long backupScheduleAudits = backupAuditsSnapshot[2];
                long backupScheduleReceipts = backupAuditsSnapshot[3];
                long backupHistory = backupAuditsSnapshot[4];
                string backupTime = backupBefore.BackupTime == "16:35" ? "17:35" : "16:35";
                async Task OpenBackupScheduleAsync()
                {
                    await RecordProbeOperatorActionAsync(vm, "open backup schedule review");
                    await WaitForAsync(() => FindVisible<Button>(presenter, b =>
                        ReferenceEquals(b.Command, settings.OpenScheduleCommand)) is { IsEnabled: true });
                    ExecuteBoundButton(presenter, settings.OpenScheduleCommand);
                    await WaitForAsync(() => schedule.IsOpen && FindVisible<TextBox>(presenter, b =>
                        b.GetBindingExpression(TextBox.TextProperty)?.ParentBinding.Path.Path == "Schedule.Time")
                        is { IsEnabled: true });
                }
                void SetBackupField(string path, string value)
                {
                    var field = FindVisible<TextBox>(presenter, b =>
                        b.GetBindingExpression(TextBox.TextProperty)?.ParentBinding.Path.Path == path);
                    Require(field is { IsEnabled: true, IsReadOnly: false }, "backup schedule bound field");
                    field!.SetCurrentValue(TextBox.TextProperty, value);
                    field.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
                }
                void SetBackupEnabled(bool value)
                {
                    var field = FindVisible<CheckBox>(presenter, b =>
                        b.GetBindingExpression(CheckBox.IsCheckedProperty)?.ParentBinding.Path.Path == "Schedule.Enabled");
                    Require(field is { IsEnabled: true }, "backup schedule bound checkbox");
                    field!.SetCurrentValue(CheckBox.IsCheckedProperty, value);
                    field.GetBindingExpression(CheckBox.IsCheckedProperty)!.UpdateSource();
                    Require(schedule.Enabled == value, "backup schedule actual checkbox updates draft");
                }
                async Task AssertBackupUnchangedAsync()
                {
                    Require(backupRows.SequenceEqual(await ReadSettingsRowsAsync()) &&
                        await CountsMatchAsync(db,
                        ("SELECT COUNT(*) FROM AuditEvents;", backupAudits),
                        ("SELECT COUNT(*) FROM MutationReceipts;", backupReceipts),
                        ("SELECT COUNT(*) FROM BackupHistory;", backupHistory)),
                        "backup schedule preview and cancel preserve durable state");
                }
                await OpenBackupScheduleAsync();
                Require(ReferenceEquals(schedule.Before, backupBefore) &&
                    schedule.Time == backupBefore.BackupTime &&
                    schedule.Enabled == backupBefore.BackupEnabled &&
                    schedule.RetentionText == backupBefore.RetentionCount.ToString(CultureInfo.InvariantCulture) &&
                    !schedule.CanConfirm, "backup schedule exact saved initial state");
                SetBackupEnabled(false);
                SetBackupField("Schedule.Time", "24:00");
                SetBackupField("Schedule.RetentionText", "0");
                ExecuteBoundButton(presenter, schedule.PreviewCommand);
                Require(!schedule.CanConfirm && !schedule.HasPreview, "backup schedule invalid clock denied");
                SetBackupField("Schedule.Time", backupTime);
                SetBackupField("Schedule.RetentionText", "1");
                ExecuteBoundButton(presenter, schedule.PreviewCommand);
                Require(!schedule.CanConfirm && !schedule.HasPreview, "backup schedule invalid retention denied");
                SetBackupField("Schedule.RetentionText", "366");
                ExecuteBoundButton(presenter, schedule.PreviewCommand);
                Require(!schedule.CanConfirm && !schedule.HasPreview, "backup schedule excessive retention denied");
                SetBackupField("Schedule.RetentionText", "0");
                SetBackupEnabled(true);
                ExecuteBoundButton(presenter, schedule.PreviewCommand);
                Require(schedule.CanConfirm == backupBefore.DirectoryAvailable,
                    "backup schedule enable requires available directory");
                SetBackupEnabled(false);
                Require(!schedule.HasPreview && !schedule.CanConfirm, "backup schedule toggle revokes approval");
                ExecuteBoundButton(presenter, schedule.PreviewCommand);
                Require(schedule.Prepared is { Enabled: false, RetentionCount: 0 } && schedule.CanConfirm,
                    "backup schedule explicit retain all preview");
                SetBackupField("Schedule.RetentionText", "7");
                Require(!schedule.HasPreview && !schedule.CanConfirm, "backup schedule retention edit revokes approval");
                ExecuteBoundButton(presenter, schedule.PreviewCommand);
                Require(schedule.Prepared is { Enabled: false, RetentionCount: 7 } &&
                    schedule.Prepared.Time == backupTime, "backup schedule reviewed exact settings");
                await AssertBackupUnchangedAsync();
                ExecuteBoundButton(presenter, settings.CloseScheduleCommand);
                await WaitForAsync(() => !settings.IsReviewOpen && !settings.Overview.IsLoading);
                await AssertBackupUnchangedAsync();
                await OpenBackupScheduleAsync();
                SetBackupEnabled(false);
                SetBackupField("Schedule.Time", backupTime);
                SetBackupField("Schedule.RetentionText", "7");
                ExecuteBoundButton(presenter, schedule.PreviewCommand);
                ExecuteBoundButton(presenter, schedule.ConfirmCommand);
                await WaitForAsync(() => !schedule.IsBusy);
                Require(schedule.Receipt == new NativeBackupScheduleReceipt(false, backupTime, 7) &&
                    !schedule.CanConfirm && !schedule.HasUnverifiedCommit,
                    "backup schedule verified receipt and no repeat: " + schedule.Error);
                var backupSaved = await ReadSettingsRowsAsync();
                bool IsScheduleKey(string key) => key is "AutoBackupEnabled" or "AutoBackupTimeLocal" or "AutoBackupRetentionCount";
                Require(backupSaved.Single(x => x.Key == "AutoBackupEnabled").Value == "false" &&
                    backupSaved.Single(x => x.Key == "AutoBackupTimeLocal").Value == backupTime &&
                    backupSaved.Single(x => x.Key == "AutoBackupRetentionCount").Value == "7" &&
                    backupRows.Where(x => !IsScheduleKey(x.Key)).SequenceEqual(backupSaved.Where(x => !IsScheduleKey(x.Key))) &&
                    await CountsMatchAsync(db,
                        ("SELECT COUNT(*) FROM AuditEvents;", backupAudits + 1),
                        ("SELECT COUNT(*) FROM MutationReceipts;", backupReceipts + 1),
                        ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='AUTO_BACKUP_SCHEDULE_CHANGED';", backupScheduleAudits + 1),
                        ("SELECT COUNT(*) FROM MutationReceipts WHERE ActionName='UpdateBackupSchedule';", backupScheduleReceipts + 1),
                        ("SELECT COUNT(*) FROM BackupHistory;", backupHistory)),
                    "backup schedule exact independent SQLCipher rows audit and receipt");
                ExecuteBoundButton(presenter, settings.CloseScheduleCommand);
                await WaitForAsync(() => !settings.IsReviewOpen && !settings.Overview.IsLoading &&
                    settings.Overview.Snapshot is { BackupEnabled: false, RetentionCount: 7 } savedSchedule &&
                    savedSchedule.BackupTime == backupTime);
                Require(schedule.Receipt is null && schedule.Prepared is null && !schedule.IsOpen &&
                    settings.Overview.Snapshot!.AttendanceSettings == backupBefore.AttendanceSettings &&
                    settings.Overview.Snapshot.BackupDirectory == backupBefore.BackupDirectory &&
                    settings.Overview.Snapshot.LastBackupDate == backupBefore.LastBackupDate,
                    "backup schedule canonical refresh preserves unrelated settings and last success");
                // Phase 12L.9: save a disabled independent monthly export schedule.
                // A synthetic sentinel stands for an existing manual output; no actual
                // scheduled generation or modal folder dialog is claimed here.
                var monthly = settings.MonthlyExportSchedule;
                var monthlyOverview = settings.Overview.Snapshot!;
                var monthlyBefore = monthlyOverview.MonthlyExport!;
                var monthlyRows = await ReadSettingsRowsAsync();
                var monthlyAuditsSnapshot = await ReadProbeCountsAsync(db,
                    "SELECT COUNT(*) FROM AuditEvents;",
                    "SELECT COUNT(*) FROM MutationReceipts;",
                    "SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='AUTO_MONTHLY_EXCEL_CONFIGURED';",
                    "SELECT COUNT(*) FROM MutationReceipts WHERE ActionName='ConfigureAutoMonthlyExcel';",
                    "SELECT COUNT(*) FROM AttendanceRecords;");
                long monthlyAudits = monthlyAuditsSnapshot[0];
                long monthlyReceipts = monthlyAuditsSnapshot[1];
                long monthlyConfigAudits = monthlyAuditsSnapshot[2];
                long monthlyConfigReceipts = monthlyAuditsSnapshot[3];
                long monthlyAttendance = monthlyAuditsSnapshot[4];
                string monthlyFolder = Directory.CreateDirectory(Path.Combine(outputFolder, "monthly-schedule")).FullName;
                string sentinel = Path.Combine(monthlyFolder, "manual-output.xlsx");
                byte[] sentinelBytes = [17, 41, 93, 12];
                File.WriteAllBytes(sentinel, sentinelBytes);
                bool FilesUnchanged() => Directory.EnumerateFileSystemEntries(monthlyFolder).SequenceEqual(new[] { sentinel }) &&
                    File.ReadAllBytes(sentinel).SequenceEqual(sentinelBytes);
                string monthlyTime = monthlyBefore.ExportTime == "20:45" ? "21:45" : "20:45";
                async Task OpenMonthlyScheduleAsync()
                {
                    await RecordProbeOperatorActionAsync(vm, "open monthly export schedule review");
                    await WaitForAsync(() => FindVisible<Button>(presenter, b =>
                        ReferenceEquals(b.Command, settings.OpenMonthlyExportCommand)) is { IsEnabled: true });
                    ExecuteBoundButton(presenter, settings.OpenMonthlyExportCommand);
                    await WaitForAsync(() => monthly.IsOpen && FindVisible<TextBox>(presenter, b =>
                        b.GetBindingExpression(TextBox.TextProperty)?.ParentBinding.Path.Path == "MonthlyExportSchedule.Time")
                        is { IsEnabled: true });
                }
                void SetMonthlyField(string path, string value)
                {
                    var field = FindVisible<TextBox>(presenter, b =>
                        b.GetBindingExpression(TextBox.TextProperty)?.ParentBinding.Path.Path == path);
                    Require(field is { IsEnabled: true, IsReadOnly: false }, "monthly schedule bound field");
                    field!.SetCurrentValue(TextBox.TextProperty, value);
                    field.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
                }
                void SetMonthlyEnabled(bool value)
                {
                    var field = FindVisible<CheckBox>(presenter, b =>
                        b.GetBindingExpression(CheckBox.IsCheckedProperty)?.ParentBinding.Path.Path == "MonthlyExportSchedule.Enabled");
                    Require(field is { IsEnabled: true }, "monthly schedule bound checkbox");
                    field!.SetCurrentValue(CheckBox.IsCheckedProperty, value);
                    field.GetBindingExpression(CheckBox.IsCheckedProperty)!.UpdateSource();
                    Require(monthly.Enabled == value, "monthly schedule actual checkbox updates draft");
                }
                async Task AssertMonthlyUnchangedAsync()
                {
                    Require(monthlyRows.SequenceEqual(await ReadSettingsRowsAsync()) && FilesUnchanged() &&
                        await CountsMatchAsync(db,
                        ("SELECT COUNT(*) FROM AuditEvents;", monthlyAudits),
                        ("SELECT COUNT(*) FROM MutationReceipts;", monthlyReceipts),
                        ("SELECT COUNT(*) FROM AttendanceRecords;", monthlyAttendance)),
                        "monthly schedule preview and cancel preserve durable state and files");
                }
                await OpenMonthlyScheduleAsync();
                Require(monthly.Before == monthlyBefore && monthly.Enabled == monthlyBefore.Enabled &&
                    monthly.Time == monthlyBefore.ExportTime && monthly.Directory == monthlyBefore.Directory &&
                    !monthly.CanConfirm, "monthly schedule exact saved initial state");
                ExecuteBoundButton(presenter, monthly.PreviewCommand);
                Require(!monthly.HasPreview && !monthly.CanConfirm, "monthly schedule unchanged review denied");
                SetMonthlyEnabled(false);
                SetMonthlyField("MonthlyExportSchedule.Time", "24:00");
                ExecuteBoundButton(presenter, monthly.PreviewCommand);
                Require(!monthly.HasPreview && !monthly.CanConfirm, "monthly schedule invalid clock denied");
                var staleSelection = monthly.CaptureDirectorySelection();
                Require(staleSelection is not null, "monthly schedule actor scoped picker capture");
                SetMonthlyField("MonthlyExportSchedule.Time", monthlyTime);
                Require(!staleSelection!(monthlyFolder), "monthly schedule stale folder selection denied");
                SetMonthlyEnabled(true);
                SetMonthlyField("MonthlyExportSchedule.Directory", "");
                ExecuteBoundButton(presenter, monthly.PreviewCommand);
                Require(!monthly.HasPreview && !monthly.CanConfirm, "monthly schedule enable without directory denied");
                var currentSelection = monthly.CaptureDirectorySelection();
                Require(currentSelection is not null && currentSelection(monthlyFolder) &&
                    monthly.Directory == monthlyFolder && !currentSelection(monthlyFolder),
                    "monthly schedule current folder selection single use");
                ExecuteBoundButton(presenter, monthly.PreviewCommand);
                Require(monthly.CanConfirm && monthly.Prepared is { Enabled: true },
                    "monthly schedule explicit enabled preview");
                SetMonthlyEnabled(false);
                Require(!monthly.HasPreview && !monthly.CanConfirm, "monthly schedule toggle revokes approval");
                ExecuteBoundButton(presenter, monthly.PreviewCommand);
                Require(monthly.Prepared is { Enabled: false } && monthly.Prepared.Time == monthlyTime &&
                    monthly.Prepared.Directory == monthlyFolder && monthly.CanConfirm,
                    "monthly schedule reviewed exact disabled settings");
                await AssertMonthlyUnchangedAsync();
                ExecuteBoundButton(presenter, settings.CloseMonthlyExportCommand);
                await WaitForAsync(() => !settings.IsReviewOpen && !settings.Overview.IsLoading);
                await AssertMonthlyUnchangedAsync();
                await OpenMonthlyScheduleAsync();
                SetMonthlyEnabled(false);
                SetMonthlyField("MonthlyExportSchedule.Time", monthlyTime);
                SetMonthlyField("MonthlyExportSchedule.Directory", monthlyFolder);
                ExecuteBoundButton(presenter, monthly.PreviewCommand);
                ExecuteBoundButton(presenter, monthly.ConfirmCommand);
                await WaitForAsync(() => !monthly.IsBusy);
                var expectedMonthly = monthlyBefore with { Enabled = false, ExportTime = monthlyTime, Directory = monthlyFolder };
                Require(monthly.Receipt == expectedMonthly && !monthly.CanConfirm && !monthly.HasUnverifiedCommit,
                    "monthly schedule verified receipt and no repeat: " + monthly.Error);
                var monthlySaved = await ReadSettingsRowsAsync();
                var expectedSettings = new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["AutoMonthlyExcelEnabled"] = "false",
                    ["AutoMonthlyExcelTime"] = monthlyTime,
                    ["AutoMonthlyExcelDirectory"] = monthlyFolder,
                    ["AutoMonthlyExcelLastSuccess"] = monthlyBefore.LastSuccessDate,
                    ["AutoMonthlyExcelLastFailure"] = monthlyBefore.LastFailure
                };
                Require(expectedSettings.All(kv => monthlySaved.Single(x => x.Key == kv.Key).Value == kv.Value) &&
                    monthlyRows.Where(x => !expectedSettings.ContainsKey(x.Key)).SequenceEqual(
                        monthlySaved.Where(x => !expectedSettings.ContainsKey(x.Key))) &&
                    await CountsMatchAsync(db,
                        ("SELECT COUNT(*) FROM AuditEvents;", monthlyAudits + 1),
                        ("SELECT COUNT(*) FROM MutationReceipts;", monthlyReceipts + 1),
                        ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='AUTO_MONTHLY_EXCEL_CONFIGURED';", monthlyConfigAudits + 1),
                        ("SELECT COUNT(*) FROM MutationReceipts WHERE ActionName='ConfigureAutoMonthlyExcel';", monthlyConfigReceipts + 1),
                        ("SELECT COUNT(*) FROM AttendanceRecords;", monthlyAttendance)) && FilesUnchanged(),
                    "monthly schedule exact independent SQLCipher settings audit receipt and files");
                // Bound-button probes do not generate host mouse/keyboard activity.
                // Model the operator's explicit close action, never a background heartbeat.
                await RecordProbeOperatorActionAsync(vm, "close committed monthly export schedule review");
                ExecuteBoundButton(presenter, settings.CloseMonthlyExportCommand);
                await WaitForAsync(() => !settings.IsReviewOpen && !settings.Overview.IsLoading);
                Require(vm.IsAuthenticated && settings.Overview.Snapshot?.MonthlyExport == expectedMonthly,
                    "monthly schedule refreshed exact receipt: " + settings.Overview.Error);
                Require(monthly.Receipt is null && monthly.Prepared is null && !monthly.IsOpen &&
                    settings.Overview.Snapshot!.AttendanceSettings == monthlyOverview.AttendanceSettings &&
                    settings.Overview.Snapshot.BackupDirectory == monthlyOverview.BackupDirectory &&
                    settings.Overview.Snapshot.BackupTime == monthlyOverview.BackupTime &&
                    settings.Overview.Snapshot.BackupEnabled == monthlyOverview.BackupEnabled &&
                    settings.Overview.Snapshot.RetentionCount == monthlyOverview.RetentionCount && FilesUnchanged(),
                    "monthly schedule canonical refresh preserves backup and attendance settings");

            }
        }
        await ProbeSettingsRoleAsync(admin.Username, UserRole.OrdinaryAdministration);
        // Phase 12L.4: reuse the real ordinary-admin and supervisor sessions.
        // The account-only count assertions above remain unchanged.
        var audit = vm.Audit;
        const string auditGridName = "كشف سجل العمليات للقراءة فقط";
        async Task OpenLoginAuditAsync(string actorName)
        {
            await RecordProbeOperatorActionAsync(vm, "audit role boundary read");
            Require(vm.NavigateCommand.CanExecute(NativeScreen.AuditLog), "audit roles authorized ordinary read");
            vm.NavigateCommand.Execute(NativeScreen.AuditLog);
            Require(!vm.Settings.Overview.HasSnapshot && !vm.Settings.IsReviewOpen,
                "settings roles leaving route scrubs role-bound snapshot");
            await WaitForAsync(() => audit.IsDataConnected && !audit.IsLoading &&
                FindNamedGrid(presenter, auditGridName) is { IsLoaded: true, IsVisible: true });
            EnterText(presenter, "رمز العملية", "AUTH_LOGIN_SUCCESS");
            EnterText(presenter, "منفذ العملية", actorName);
            ExecuteBoundButton(presenter, audit.SearchCommand);
            await WaitForAsync(() => audit.IsDataConnected && !audit.IsLoading);
        }

        async Task OpenSingleAuditDetailAsync()
        {
            var grid = FindNamedGrid(presenter, auditGridName)!;
            var current = audit.Rows.Single();
            grid.ScrollIntoView(current, grid.Columns.Last());
            grid.UpdateLayout();
            await WaitForAsync(() => FindVisible<Button>(grid, b =>
                ReferenceEquals(b.Command, audit.OpenDetailCommand) &&
                ReferenceEquals(b.CommandParameter, current)) is { IsEnabled: true });
            ExecuteBoundButton(grid, audit.OpenDetailCommand);
            await WaitForAsync(() => audit.IsDetailOpen && !audit.IsDetailLoading);
            Require(audit.Detail is { ChainValid: true } && audit.Detail.AuditEventId == current.AuditEventId,
                "audit roles real canonical detail");
        }

        await OpenLoginAuditAsync(admin.Username);
        Require(audit.Rows.Count == 1 && audit.CanIncludeTombstoned,
            "audit roles ordinary admin reads own login and hidden scope");
        await OpenSingleAuditDetailAsync();
        var target = audit.Rows.Single();
        string originalAuditHash = audit.Detail!.EventHash;
        Require(audit.CanOpenEdit && audit.CanOpenHide && audit.CanOpenEntryHistory,
            "audit roles ordinary admin edit hide and history authorized");
        var roleAuditsSnapshot = await ReadProbeCountsAsync(db,
            "SELECT COUNT(*) FROM AuditEvents;",
            "SELECT COUNT(*) FROM AuditLogPresentationEdits;",
            "SELECT COUNT(*) FROM MutationReceipts;");
        long roleAudits = roleAuditsSnapshot[0];
        long roleOverlays = roleAuditsSnapshot[1];
        long roleReceipts = roleAuditsSnapshot[2];
        ExecuteBoundButton(presenter, audit.OpenHideCommand);
        var auditEdit = audit.Edit;
        await WaitForAsync(() => auditEdit.IsOpen && auditEdit.IsHide &&
            FindVisible<TextBox>(presenter, t =>
                t.GetBindingExpression(TextBox.TextProperty)?.ParentBinding.Path.Path == "Edit.Reason") is { IsEnabled: true });
        var reasonField = FindVisible<TextBox>(presenter, t =>
            t.GetBindingExpression(TextBox.TextProperty)?.ParentBinding.Path.Path == "Edit.Reason")!;
        reasonField.SetCurrentValue(TextBox.TextProperty, "اختبار صلاحية الإدارة العادية");
        reasonField.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
        ExecuteBoundButton(presenter, auditEdit.PreviewCommand);
        await WaitForAsync(() => auditEdit.CanConfirm &&
            FindVisible<Button>(presenter, b => ReferenceEquals(b.Command, auditEdit.ConfirmCommand)) is { IsEnabled: true });
        ExecuteBoundButton(presenter, auditEdit.ConfirmCommand);
        await WaitForAsync(() => !auditEdit.IsBusy);
        Require(auditEdit.Receipt is { RawEvidenceUntouched: true } adminReceipt &&
            adminReceipt.AuditEventId == target.AuditEventId && adminReceipt.After.IsTombstoned &&
            adminReceipt.After.Version == target.OverlayVersion + 1 && !auditEdit.HasUnverifiedCommit,
            "audit roles ordinary admin real verified hide commit: " + auditEdit.Error);
        Require(await CountsMatchAsync(db,
                        ("SELECT COUNT(*) FROM AuditEvents;", roleAudits + 1),
                        ("SELECT COUNT(*) FROM AuditLogPresentationEdits;", roleOverlays + 1),
                        ("SELECT COUNT(*) FROM MutationReceipts;", roleReceipts + 1)),
            "audit roles ordinary admin exactly one durable overlay audit and receipt");
        ExecuteBoundButton(presenter, audit.CloseEditCommand);
        await WaitForAsync(() => !auditEdit.IsOpen && audit.IsDataConnected && !audit.IsLoading);
        Require(audit.Rows.Count == 0, "audit roles ordinary admin default hides target");
        var includeHidden = FindVisible<CheckBox>(presenter, b => Equals(b.Content, "إظهار القيود المخفية"));
        Require(includeHidden is { IsEnabled: true }, "audit roles ordinary admin hidden checkbox available");
        includeHidden!.SetCurrentValue(CheckBox.IsCheckedProperty, true);
        includeHidden.GetBindingExpression(CheckBox.IsCheckedProperty)!.UpdateSource();
        ExecuteBoundButton(presenter, audit.SearchCommand);
        await WaitForAsync(() => audit.IsDataConnected && !audit.IsLoading && audit.Rows.Count == 1);
        var hiddenTarget = audit.Rows.Single();
        await OpenSingleAuditDetailAsync();
        Require(hiddenTarget.IsTombstoned && hiddenTarget.AuditEventId == target.AuditEventId &&
            audit.Detail!.EventHash == originalAuditHash, "audit roles ordinary admin reads intact hidden evidence");
        ExecuteBoundButton(presenter, audit.OpenEntryHistoryCommand);
        await WaitForAsync(() => audit.History.IsOpen && !audit.History.IsLoading);
        Require(audit.History.Error.Length == 0 && audit.History.Rows.Count == 1 &&
            audit.History.Rows.Single().EditedByUserId == admin.UserId &&
            audit.History.Rows.Single().After.IsTombstoned, "audit roles ordinary admin reads attributed history");
        await LogoutAndVerifyAsync();
        Require(!audit.IsDataConnected && !audit.IsDetailOpen && !audit.History.IsOpen &&
            audit.Rows.Count == 0 && audit.History.Rows.Count == 0 && !audit.IncludeTombstoned,
            "audit roles logout scrubs privileged history and hidden scope");
        Require(await vm.LoginAsync(supervisor.Username, supervisorPassword) &&
            vm.ActiveRole == UserRole.Supervisor && !vm.CanManageAccounts &&
            !vm.NavigateCommand.CanExecute(NativeScreen.Accounts) && !accounts.CanRead,
            "account roles created supervisor cannot manage users");
        await ProbeSettingsRoleAsync(supervisor.Username, UserRole.Supervisor);
        await OpenLoginAuditAsync(admin.Username);
        Console.WriteLine("NATIVE SETTINGS ROLE BOUNDARIES ACCEPTANCE PASS");
        Require(audit.Rows.Count == 0 && !audit.CanIncludeTombstoned &&
            !audit.CanOpenHistory && !audit.OpenHistoryCommand.CanExecute(null) &&
            !audit.OpenDetailCommand.CanExecute(hiddenTarget),
            "audit roles supervisor cannot discover hidden event or reuse privileged row");
        audit.IncludeTombstoned = true;
        Require(!audit.IncludeTombstoned, "audit roles supervisor forced hidden scope denied");
        EnterText(presenter, "منفذ العملية", supervisor.Username);
        ExecuteBoundButton(presenter, audit.SearchCommand);
        await WaitForAsync(() => audit.IsDataConnected && !audit.IsLoading && audit.Rows.Count == 1);
        await OpenSingleAuditDetailAsync();
        Require(!audit.CanOpenEdit && !audit.CanOpenHide && !audit.CanOpenEntryHistory &&
            !audit.OpenEditCommand.CanExecute(null) && !audit.OpenHideCommand.CanExecute(null) &&
            !audit.OpenEntryHistoryCommand.CanExecute(null) &&
            FindVisible<Button>(presenter, b => ReferenceEquals(b.Command, audit.OpenEditCommand) ||
                ReferenceEquals(b.Command, audit.OpenHideCommand) ||
                ReferenceEquals(b.Command, audit.OpenEntryHistoryCommand)) is null,
            "audit roles supervisor visible detail read only without privileged buttons");
        var supervisorPrincipal = await services.ResolveSessionAsync(backend.LastIssued!.SessionNonce);
        Require(supervisorPrincipal is not null && supervisorPrincipal.Role == UserRole.Supervisor,
            "audit roles real supervisor principal");
        var deniedAuditsSnapshot = await ReadProbeCountsAsync(db,
            "SELECT COUNT(*) FROM AuditEvents;",
            "SELECT COUNT(*) FROM AuditLogPresentationEdits;",
            "SELECT COUNT(*) FROM MutationReceipts;");
        long deniedAudits = deniedAuditsSnapshot[0];
        long deniedOverlays = deniedAuditsSnapshot[1];
        long deniedReceipts = deniedAuditsSnapshot[2];
        var deniedClock = await new AutoAttendancePolicyService(db).SetScheduleAsync(new System.Text.Json.Nodes.JsonObject
        { ["dueTimeLocal"] = "09:42", ["operationId"] = Guid.NewGuid().ToString("N") }, supervisorPrincipal!, CancellationToken.None);
        Require(!deniedClock.Success && deniedClock.Code == BridgeErrorCodes.Unauthorized,
            "clock commit canonical supervisor write denied");
        var deniedDefault = await new AutoAttendancePolicyService(db).SetAsync(new System.Text.Json.Nodes.JsonObject
        { ["statusId"] = "STS-ABSENT", ["operationId"] = Guid.NewGuid().ToString("N") }, supervisorPrincipal!, CancellationToken.None);
        Require(!deniedDefault.Success && deniedDefault.Code == BridgeErrorCodes.Unauthorized,
            "default status canonical supervisor write denied");
        var deniedBackupSchedule = await new AutomaticBackupService(db).ConfigureAsync(new System.Text.Json.Nodes.JsonObject
        { ["enabled"] = false, ["backupTime"] = "10:25", ["retentionCount"] = 0, ["operationId"] = Guid.NewGuid().ToString("N") }, supervisorPrincipal!, CancellationToken.None);
        Require(!deniedBackupSchedule.Success && deniedBackupSchedule.Code == BridgeErrorCodes.Unauthorized,
            "backup schedule canonical supervisor write denied");
        var deniedMonthlySchedule = await new AutomaticMonthlyExcelService(db).ConfigureAsync(new System.Text.Json.Nodes.JsonObject
        { ["enabled"] = false, ["exportTime"] = "10:25", ["directory"] = "", ["operationId"] = Guid.NewGuid().ToString("N") }, supervisorPrincipal!, CancellationToken.None);
        Require(!deniedMonthlySchedule.Success && deniedMonthlySchedule.Code == BridgeErrorCodes.Unauthorized,
            "monthly schedule canonical supervisor write denied");
        var overlayService = new AuditOverlayService(db);
        System.Text.Json.Nodes.JsonObject DeniedPayload() => new()
        {
            ["auditEventId"] = audit.Rows.Single().AuditEventId,
            ["expectedOverlayVersion"] = audit.Rows.Single().OverlayVersion,
            ["correctedDescription"] = "تعديل غير مصرح به",
            ["reason"] = "اختبار رفض الصلاحية",
            ["operationId"] = Guid.NewGuid().ToString("N")
        };
        var deniedEdit = await overlayService.UpdateAuditPresentationAsync(DeniedPayload(), supervisorPrincipal!, CancellationToken.None);
        var deniedHide = await overlayService.DeleteAuditPresentationAsync(DeniedPayload(), supervisorPrincipal!, CancellationToken.None);
        var deniedHistory = await overlayService.QueryAuditPresentationChangesAsync(new System.Text.Json.Nodes.JsonObject
        { ["auditEventId"] = target.AuditEventId }, CancellationToken.None, supervisorPrincipal);
        var deniedHidden = await overlayService.QueryAuditLogAsync(new System.Text.Json.Nodes.JsonObject
        { ["includeTombstoned"] = true }, CancellationToken.None, supervisorPrincipal);
        Require(new[] { deniedEdit, deniedHide, deniedHistory, deniedHidden }.All(x =>
                !x.Success && x.Code == BridgeErrorCodes.Unauthorized),
            "audit roles supervisor canonical service denies edit hide history and hidden query");
        Require(await CountsMatchAsync(db,
                        ("SELECT COUNT(*) FROM AuditEvents;", deniedAudits),
                        ("SELECT COUNT(*) FROM AuditLogPresentationEdits;", deniedOverlays),
                        ("SELECT COUNT(*) FROM MutationReceipts;", deniedReceipts)),
            "audit roles supervisor denied operations preserve durable evidence");
        Console.WriteLine("NATIVE MONTHLY EXPORT SCHEDULE COMMIT ACCEPTANCE PASS");
        Console.WriteLine("NATIVE BACKUP SCHEDULE COMMIT ACCEPTANCE PASS");
        Console.WriteLine("NATIVE DEFAULT STATUS COMMIT ACCEPTANCE PASS");
        Console.WriteLine("NATIVE ATTENDANCE CLOCK COMMITS ACCEPTANCE PASS");
        Console.WriteLine("NATIVE AUDIT ROLE BOUNDARIES ACCEPTANCE PASS");
        await LogoutAndVerifyAsync();
        Require(await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='AUTH_LOGOUT';") == 3,
            "account roles three canonical logouts");
        Console.WriteLine("NATIVE ORDINARY ADMIN ACCOUNT ACCEPTANCE PASS");
    }

    private static async Task ProbeAccountCreateReviewAsync(ContentControl presenter, NativeShellViewModel vm,
        AlTamamDbContext db, string? creationPassword = null)
    {
        await RecordProbeOperatorActionAsync(vm, "account review");
        long users = await CountAsync(db, "SELECT COUNT(*) FROM Users;");
        long audits = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;");
        long receipts = await CountAsync(db, "SELECT COUNT(*) FROM MutationReceipts;");
        long persons = await CountAsync(db, "SELECT COUNT(*) FROM Persons;");
        Require(users == 1 && persons == 3, "account review canonical fixture");
        var accounts = vm.Accounts;
        const string gridName = "كشف حسابات المستخدمين للقراءة فقط";
        Require(vm.NavigateCommand.CanExecute(NativeScreen.Accounts), "account review founder navigation");
        vm.NavigateCommand.Execute(NativeScreen.Accounts);
        await WaitForAsync(() => accounts.IsDataConnected && !accounts.IsLoading &&
            FindNamedGrid(presenter, gridName) is { IsLoaded: true, IsVisible: true });
        var grid = FindNamedGrid(presenter, gridName)!;
        RequireGrid(grid, new[] { "الرقم", "اسم المستخدم", "الاسم", "الرقم (ع)", "الصلاحية", "الحالة",
            "صلاحية الإدارة", "أنشئ بواسطة", "تاريخ الإنشاء UTC", "إدارة الحساب" }, 10, 1);
        var founder = accounts.Rows.Single();
        Require(grid.FlowDirection == FlowDirection.RightToLeft && founder.Username == vm.Username &&
            founder.Role == UserRole.GeneralAdministration && founder.PersonId is null && !founder.CanModify &&
            !accounts.ChangePasswordCommand.CanExecute(founder) && !accounts.DeactivateCommand.CanExecute(founder) &&
            !accounts.ReactivateCommand.CanExecute(founder), "account review protects founder identity");
        EnterText(presenter, "بحث حسابات المستخدمين", "no-such-probe-user-923451");
        ExecuteBoundButton(presenter, accounts.SearchCommand);
        await WaitForAsync(() => accounts.IsDataConnected && !accounts.IsLoading);
        Require(accounts.Total == 0 && accounts.Rows.Count == 0 && grid.Items.Count == 0 &&
            !accounts.DeactivateCommand.CanExecute(founder), "account review empty search rejects stale row");
        EnterText(presenter, "بحث حسابات المستخدمين", vm.Username);
        ExecuteBoundButton(presenter, accounts.SearchCommand);
        await WaitForAsync(() => accounts.IsDataConnected && !accounts.IsLoading && accounts.Rows.Count == 1);
        Require(accounts.Rows.Single().UserId == founder.UserId && grid.Items.Count == 1,
            "account review exact founder search");
        ExecuteBoundButton(presenter, accounts.OpenCreateCommand);
        var create = accounts.Create;
        await WaitForAsync(() => create.IsOpen &&
            FindVisible<NativeAccountCreateView>(presenter, _ => true) is not null);
        Require(create.RoleChoices.Select(r => r.Value).SequenceEqual(new[] { UserRole.OrdinaryAdministration, UserRole.Supervisor }) &&
            !create.CanConfirm && create.Receipt is null, "account review excludes founding role");
        ExecuteBoundButton(presenter, create.PreviewCommand);
        Require(!create.HasPreview && !create.CanConfirm, "account review incomplete intent denied");
        EnterText(presenter, "بحث فرد نشط لإنشاء الحساب", "923451");
        ExecuteBoundButton(presenter, create.SearchCommand);
        await WaitForAsync(() => !create.IsSearching);
        Require(create.People.Count == 1 && create.People.Single().ServiceNumberA == "923451",
            "account review exact active person search");
        var person = create.People.Single();
        var picker = FindVisible<ComboBox>(presenter, box =>
            System.Windows.Automation.AutomationProperties.GetName(box) == "اختر فردا نشطا");
        Require(picker is { IsEnabled: true }, "account review bound person picker");
        picker!.SetCurrentValue(System.Windows.Controls.Primitives.Selector.SelectedItemProperty, person);
        picker.GetBindingExpression(System.Windows.Controls.Primitives.Selector.SelectedItemProperty)!.UpdateSource();
        var role = FindVisible<ComboBox>(presenter, box =>
            box.GetBindingExpression(System.Windows.Controls.Primitives.Selector.SelectedValueProperty)?.ParentBinding.Path.Path == "Role");
        Require(role is { IsEnabled: true }, "account review bound role picker");
        role!.SetCurrentValue(System.Windows.Controls.Primitives.Selector.SelectedValueProperty, UserRole.Supervisor);
        role.GetBindingExpression(System.Windows.Controls.Primitives.Selector.SelectedValueProperty)!.UpdateSource();
        var username = FindVisible<TextBox>(presenter, box =>
            box.GetBindingExpression(TextBox.TextProperty)?.ParentBinding.Path.Path == "Username");
        Require(username is { IsEnabled: true }, "account review bound username field");
        username!.SetCurrentValue(TextBox.TextProperty, "probe-supervisor");
        username.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
        ExecuteBoundButton(presenter, create.PreviewCommand);
        Require(create.HasPreview && create.CanConfirm && create.Prepared is { } intent &&
            intent.Person.PersonId == person.PersonId && intent.Role == UserRole.Supervisor &&
            intent.Username == "probe-supervisor" && create.Receipt is null,
            "account review exact native creation intent");
        username.SetCurrentValue(TextBox.TextProperty, "probe-supervisor-edited");
        username.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
        Require(!create.HasPreview && !create.CanConfirm, "account review changed metadata revokes approval");
        if (creationPassword is not null)
        {
            await RecordProbeOperatorActionAsync(vm, "account commit reviewed creation");
            ExecuteBoundButton(presenter, create.PreviewCommand);
            await WaitForAsync(() => create.CanConfirm &&
                FindVisible<PasswordBox>(presenter, b =>
                    System.Windows.Automation.AutomationProperties.GetName(b) == "كلمة مرور الحساب الجديد") is not null);
            Require(create.Prepared is { } && create.Prepared.Username == "probe-supervisor-edited",
                "account commit fresh explicit review");
            var password = FindVisible<PasswordBox>(presenter, b =>
                System.Windows.Automation.AutomationProperties.GetName(b) == "كلمة مرور الحساب الجديد")!;
            var confirmation = FindVisible<PasswordBox>(presenter, b =>
                System.Windows.Automation.AutomationProperties.GetName(b) == "تأكيد كلمة مرور الحساب الجديد")!;
            var submit = FindVisible<Button>(presenter, b => Equals(b.Content, create.ConfirmLabel));
            Require(submit is { IsEnabled: true }, "account commit actual confirm button");
            password.Password = creationPassword;
            confirmation.Password = creationPassword + "X";
            submit!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, submit));
            await WaitForAsync(() => !create.IsBusy && password.Password.Length == 0 && confirmation.Password.Length == 0);
            Require(create.Receipt is null && create.CanConfirm && !string.IsNullOrWhiteSpace(create.Error) &&
                await CountsMatchAsync(db,
                    ("SELECT COUNT(*) FROM Users;", users),
                    ("SELECT COUNT(*) FROM MutationReceipts;", receipts),
                    ("SELECT COUNT(*) FROM AuditEvents;", audits)),
                "account commit mismatched password rejected without writes");
            password.Password = creationPassword;
            confirmation.Password = creationPassword;
            submit.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, submit));
            await WaitForAsync(() => !create.IsBusy && create.Receipt is not null);
            var receipt = create.Receipt!;
            Require(receipt.Username == "probe-supervisor-edited" && receipt.PersonId == person.PersonId &&
                receipt.Role == UserRole.Supervisor && receipt.UserId != founder.UserId &&
                !create.CanConfirm && !create.HasUnverifiedCommit && create.Prepared is null &&
                password.Password.Length == 0 && confirmation.Password.Length == 0,
                "account commit verified receipt and password controls scrubbed");
            // A second routed click is not permission to create another account.
            submit.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, submit));
            using (var connection = db.CreateOpenConnection())
            using (var command = connection.CreateCommand())
            {
                command.CommandText = """
                    SELECT COUNT(*) FROM Users
                    WHERE UserId=$id AND LinkedPersonId=$person AND Username=$name AND Role=$role
                      AND CreatedByUserId=$creator AND ActiveFlag=1 AND RowVersion=1
                      AND length(CredentialHash)>0 AND length(PasswordSalt)>0;
                    """;
                command.Parameters.AddWithValue("$id", receipt.UserId);
                command.Parameters.AddWithValue("$person", person.PersonId);
                command.Parameters.AddWithValue("$name", receipt.Username);
                command.Parameters.AddWithValue("$role", (int)UserRole.Supervisor);
                command.Parameters.AddWithValue("$creator", founder.UserId);
                Require(Convert.ToInt64(await command.ExecuteScalarAsync()) == 1,
                    "account commit independent durable user identity");
                command.CommandText = "SELECT COUNT(*) FROM UserRoleHistory WHERE UserId=$id AND OldRole IS NULL AND NewRole=$role AND ChangedByUserId=$creator;";
                Require(Convert.ToInt64(await command.ExecuteScalarAsync()) == 1,
                    "account commit immutable role history");
            }
            Require(await CountsMatchAsync(db,
                    ("SELECT COUNT(*) FROM Users;", users + 1),
                    ("SELECT COUNT(*) FROM AuditEvents;", audits + 1),
                    ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='USER_CREATE';", 1),
                    ("SELECT COUNT(*) FROM MutationReceipts;", receipts + 1),
                    ("SELECT COUNT(*) FROM MutationReceipts WHERE ActionName='CreateUserAccount';", 1),
                    ("SELECT COUNT(*) FROM Persons;", persons),
                    ("SELECT COUNT(*) FROM AttendanceRecords;", 0)),
                "account commit exactly one audit receipt and no roster mutation");
            ExecuteBoundButton(presenter, accounts.CloseCreateCommand);
            await WaitForAsync(() => !create.IsOpen && accounts.IsDataConnected && !accounts.IsLoading);
            EnterText(presenter, "بحث حسابات المستخدمين", receipt.Username);
            ExecuteBoundButton(presenter, accounts.SearchCommand);
            await WaitForAsync(() => accounts.IsDataConnected && !accounts.IsLoading && accounts.Rows.Count == 1);
            var created = accounts.Rows.Single();
            Require(created.UserId == receipt.UserId && created.PersonId == person.PersonId &&
                created.ServiceNumberA == "923451" && created.Role == UserRole.Supervisor &&
                created.Active && created.CanModify && created.Revision == 1 &&
                ReferenceEquals(grid.Items[0], created) && create.Receipt is null && create.People.Count == 0,
                "account commit canonical refreshed grid and scrubbed review");
            Console.WriteLine("NATIVE ACCOUNT CREATE REVIEW ACCEPTANCE PASS");
            return;
        }
        ExecuteBoundButton(presenter, accounts.CloseCreateCommand);
        await WaitForAsync(() => !create.IsOpen);
        Require(create.Prepared is null && create.Receipt is null && create.People.Count == 0 &&
            await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM Users;", users),
                ("SELECT COUNT(*) FROM AuditEvents;", audits),
                ("SELECT COUNT(*) FROM MutationReceipts;", receipts),
                ("SELECT COUNT(*) FROM Persons;", persons)),
            "account review canceled without durable business writes");
        Console.WriteLine("NATIVE ACCOUNT CREATE REVIEW ACCEPTANCE PASS");
    }

    private static async Task ProbeRosterExportCancelAsync(ContentControl presenter, NativeShellViewModel vm,
        AlTamamDbContext db, string outputFolder)
    {
        var monthly = vm.MonthlyAttendance;
        var excel = monthly.Excel;
        string configured = await new OutputDirectorySettings(db).GetAsync();
        Require(OutputDirectorySettings.IsSafeDirectory(outputFolder, db.DatabasePath, out var safe) &&
            string.Equals(safe, outputFolder, StringComparison.OrdinalIgnoreCase), "roster cancel isolated destination");
        string prior = Path.Combine(outputFolder, "existing.xlsx");
        File.WriteAllText(prior, "pre-existing file must remain byte identical");
        byte[] priorHash = SHA256.HashData(File.ReadAllBytes(prior));
        void RequireOnlyPrior()
        {
            Require(Directory.GetFiles(outputFolder).Length == 1 && File.Exists(prior) &&
                SHA256.HashData(File.ReadAllBytes(prior)).SequenceEqual(priorHash),
                "roster cancel preserves prior bytes and leaves no new or partial files");
        }
        var tables = new[] { "Persons", "PersonAssignments", "AttendanceRecords", "AttendanceRevisions", "CustomFieldValues", "MutationReceipts" };
        async Task<string> SnapshotAsync(string table)
        {
            using var connection = db.CreateOpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT * FROM " + table + " ORDER BY rowid;";
            using var reader = await command.ExecuteReaderAsync();
            var rows = new List<object[]>();
            while (await reader.ReadAsync())
            {
                var values = new object[reader.FieldCount];
                reader.GetValues(values);
                rows.Add(values);
            }
            return System.Text.Json.JsonSerializer.Serialize(rows);
        }
        var baseline = new Dictionary<string, string>();
        foreach (string table in tables) baseline[table] = await SnapshotAsync(table);
        await RecordProbeOperatorActionAsync(vm, "roster export cancellation entry");
        vm.NavigateCommand.Execute(NativeScreen.Reports);
        await WaitForAsync(() => ReferenceEquals(presenter.Content, vm.Reports) &&
            FindVisible<Button>(presenter, b => ReferenceEquals(b.Command, vm.OpenRosterExportCommand)) is { IsEnabled: true });
        ExecuteBoundButton(presenter, vm.OpenRosterExportCommand);
        await WaitForAsync(() => monthly.IsDataConnected && !monthly.IsLoading && monthly.IsRosterExportEntry &&
            FindVisual<NativeMonthlyAttendanceView>(presenter) is { IsVisible: true, IsLoaded: true });
        Require(monthly.TotalRows == 3 && monthly.SelectedSiteId == "" && !excel.IsOpen,
            "roster cancel all-sites fixture");
        async Task ReviewAsync(string filename)
        {
            ExecuteBoundButton(presenter, excel.OpenPreviewCommand);
            await WaitForAsync(() => !excel.IsBusy);
            Require(excel.Preview is { PersonCount: 3 } && excel.HasDestinationReview &&
                excel.TrySelectOutputDirectory(outputFolder), "roster cancel fresh canonical preview");
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            EnterText(presenter, "اسم ملف Excel", filename);
            Require(excel.CanConfirm, "roster cancel reviewed filename");
        }
        await ReviewAsync("cancel-before-write.xlsx");
        bool stopIssued = false, stopObserved = false;
        // Monthly scope notifications can synchronously reenter Excel.Notify().
        // Unsubscribing does not remove an already captured invocation-list entry.
        // Latch the first observation before executing the stop command, so an
        // outer notification cannot overwrite the successful stop evidence.
        System.ComponentModel.PropertyChangedEventHandler? stop = null;
        stop = (_, e) =>
        {
            if (stopObserved || e.PropertyName != nameof(NativeMonthlyExcelExportViewModel.IsExporting) || !excel.IsExporting) return;
            stopObserved = true;
            excel.PropertyChanged -= stop;
            stopIssued = excel.CancelExportCommand.CanExecute(null);
            if (stopIssued) excel.CancelExportCommand.Execute(null);
        };
        excel.PropertyChanged += stop;
        try
        {
            ExecuteBoundButton(presenter, excel.ConfirmCommand);
            await WaitForAsync(() => !excel.IsBusy);
        }
        finally { excel.PropertyChanged -= stop; }
        Console.WriteLine($"NATIVE EXPORT STOP: observed={stopObserved}; issued={stopIssued}; requested={excel.IsCancelRequested}; exporting={excel.IsExporting}; receipt={excel.Receipt is not null}; result={excel.HasResultFiles}; preview={excel.Preview is not null}; confirm={excel.CanConfirm}; stopEnabled={excel.CancelExportCommand.CanExecute(null)}; error={excel.Error}");
        Require(stopObserved && stopIssued && excel.IsCancelRequested && !excel.IsExporting &&
            excel.Receipt is null && !excel.HasResultFiles && excel.Preview is null && !excel.CanConfirm &&
            !excel.CancelExportCommand.CanExecute(null) && !string.IsNullOrWhiteSpace(excel.Error),
            "roster cancel native stop command revokes preview and denies false success");
        RequireOnlyPrior();
        ExecuteBoundButton(presenter, excel.CloseCommand);

        // Deterministic mid-write cancellation in the real SQLCipher writer.
        // Stop only after the consolidated file was actually published and
        // the per-site writer reports completed rows, before its atomic rename.
        string combined = Path.Combine(outputFolder, "cancel-mid-batch.xlsx");
        var period = DateOnly.ParseExact(monthly.SelectedPeriod + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture);
        using (var cts = new CancellationTokenSource())
        {
            bool sawPublished = false, canceled = false;
            int maxProgress = 0;
            try
            {
                var result = await new MonthlyExcelExportService(db).ExportAsync(new System.Text.Json.Nodes.JsonObject
                {
                    ["year"] = period.Year, ["month"] = period.Month, ["siteId"] = "", ["term"] = "",
                    ["directory"] = outputFolder, ["fileName"] = Path.GetFileName(combined)
                }, cts.Token, (done, total) =>
                {
                    maxProgress = Math.Max(maxProgress, done);
                    if (done > 3 && total == 6 && File.Exists(combined))
                    {
                        sawPublished = true;
                        cts.Cancel();
                    }
                });
                Require(!result.Success, "roster cancel writer cannot report success after rollback");
            }
            catch (OperationCanceledException) when (cts.IsCancellationRequested) { canceled = true; }
            Require(sawPublished && cts.IsCancellationRequested && canceled && maxProgress > 3,
                "roster cancel real writer stops after first workbook publication");
        }
        RequireOnlyPrior();

        // Actual bound confirmation against an existing filename must fail
        // without overwriting it or publishing a misleading receipt.
        await RecordProbeOperatorActionAsync(vm, "roster export existing destination collision");
        await ReviewAsync(Path.GetFileName(prior));
        ExecuteBoundButton(presenter, excel.ConfirmCommand);
        await WaitForAsync(() => !excel.IsBusy);
        Require(excel.Receipt is null && !excel.HasResultFiles && !excel.CanConfirm &&
            excel.Preview is null && !string.IsNullOrWhiteSpace(excel.Error),
            "roster cancel collision denies result and requires fresh review");
        RequireOnlyPrior();
        ExecuteBoundButton(presenter, excel.CloseCommand);
        await ReviewAsync("fresh-after-failure.xlsx");
        ExecuteBoundButton(presenter, excel.ConfirmCommand);
        await WaitForAsync(() => !excel.IsBusy);
        Require(excel.Receipt is { FileCount: 2, PersonCount: 3 } && excel.ProgressPercent == 100 &&
            excel.ResultFiles.Count == 2 && excel.ResultFiles.All(file => File.Exists(file.FilePath)) &&
            Directory.GetFiles(outputFolder).Length == 3 && Directory.GetFiles(outputFolder, "*.part").Length == 0 &&
            SHA256.HashData(File.ReadAllBytes(prior)).SequenceEqual(priorHash),
            "roster cancel fresh explicit review recovers with complete workbook set");
        foreach (string table in tables)
            Require(await SnapshotAsync(table) == baseline[table], "roster cancel preserves durable table " + table);
        Require(await new OutputDirectorySettings(db).GetAsync() == configured, "roster cancel preserves global output preference");
        ExecuteBoundButton(presenter, excel.CloseCommand);
        Require(!excel.IsOpen && excel.Receipt is null && !excel.HasResultFiles && !excel.IsCancelRequested,
            "roster cancel close scrubs all result state");
        Console.WriteLine("NATIVE ROSTER EXPORT CANCEL ROLLBACK ACCEPTANCE PASS");
    }

    private static async Task ProbeRosterExportRouteAsync(ContentControl presenter, NativeShellViewModel vm,
        AlTamamDbContext db, string outputFolder)
    {
        var monthly = vm.MonthlyAttendance;
        var excel = monthly.Excel;
        string configured = await new OutputDirectorySettings(db).GetAsync();
        Require(OutputDirectorySettings.IsSafeDirectory(outputFolder, db.DatabasePath, out var safe) &&
            string.Equals(safe, outputFolder, StringComparison.OrdinalIgnoreCase), "roster export isolated local destination");
        string sentinel = Path.Combine(outputFolder, "prior.txt");
        File.WriteAllText(sentinel, "keep prior files");
        await RecordProbeOperatorActionAsync(vm, "roster export entry from administration");
        vm.NavigateCommand.Execute(NativeScreen.Administration);
        await WaitForAsync(() => vm.Administration.IsDataConnected && !vm.Administration.IsLoading &&
            FindVisual<NativePersonnelDirectoryView>(presenter) is { IsLoaded: true, IsVisible: true });
        ExecuteBoundButton(presenter, vm.OpenRosterExportCommand);
        await WaitForAsync(() => monthly.IsDataConnected && !monthly.IsLoading && monthly.IsRosterExportEntry &&
            FindVisual<NativeMonthlyAttendanceView>(presenter) is { IsLoaded: true, IsVisible: true });
        var view = FindVisual<NativeMonthlyAttendanceView>(presenter)!;
        Require(view.FlowDirection == FlowDirection.RightToLeft && monthly.PageHeading == "تصدير الكشوفات العامة" &&
            !excel.IsOpen && excel.Preview is null && !excel.CanConfirm && Directory.GetFiles(outputFolder).Length == 1 &&
            monthly.TotalRows == 3 && !vm.OpenRosterExportCommand.CanExecute(null),
            "roster export administration actual bound entry does not preview or write");
        string period = monthly.SelectedPeriod;
        await monthly.SelectSiteAsync("SITE-UNSPECIFIED");
        Require(monthly.SelectedSiteId == "SITE-UNSPECIFIED" && monthly.IsDataConnected, "roster export selected canonical site");
        EnterText(presenter, "بحث تاريخي في كشف الشهر", "923451");
        ExecuteBoundButton(presenter, monthly.SearchCommand);
        await WaitForAsync(() => !monthly.IsLoading && monthly.IsDataConnected && monthly.TotalRows == 1);
        Require(monthly.Rows.Single().ServiceNumberA == "923451", "roster export exact bound search");
        ExecuteBoundButton(presenter, excel.OpenPreviewCommand);
        await WaitForAsync(() => !excel.IsBusy);
        Require(excel.Preview is { PersonCount: 1 } preview && preview.Period == period &&
            preview.SiteId == "SITE-UNSPECIFIED" && preview.SearchTerm == "923451" &&
            Directory.GetFiles(outputFolder).Length == 1, "roster export reviewed scope matches canonical filter");
        ExecuteBoundButton(presenter, excel.CloseCommand);
        Require(!excel.IsOpen && excel.Preview is null && !excel.CanConfirm, "roster export close invalidates review");
        await RecordProbeOperatorActionAsync(vm, "roster export entry from reports");
        vm.NavigateCommand.Execute(NativeScreen.Reports);
        await WaitForAsync(() => ReferenceEquals(presenter.Content, vm.Reports) &&
            FindVisible<Button>(presenter, b => ReferenceEquals(b.Command, vm.OpenRosterExportCommand)) is { IsEnabled: true });
        Require(!monthly.IsRosterExportEntry && !excel.IsOpen, "roster export leaving route clears entry mode");
        ExecuteBoundButton(presenter, vm.OpenRosterExportCommand);
        await WaitForAsync(() => monthly.IsDataConnected && !monthly.IsLoading && monthly.IsRosterExportEntry &&
            FindVisual<NativeMonthlyAttendanceView>(presenter) is { IsLoaded: true, IsVisible: true });
        Require(monthly.SelectedPeriod == period && monthly.SelectedSiteId == "SITE-UNSPECIFIED" &&
            monthly.SearchDraft == "923451" && monthly.TotalRows == 1 && !excel.IsOpen && !excel.CanConfirm &&
            Directory.GetFiles(outputFolder).Length == 1, "roster export reports entry retains scope without automatic export");
        ExecuteBoundButton(presenter, excel.OpenPreviewCommand);
        await WaitForAsync(() => !excel.IsBusy);
        Require(excel.Preview is { PersonCount: 1 } scoped && scoped.SiteId == "SITE-UNSPECIFIED" &&
            scoped.SearchTerm == "923451" && scoped.Period == period && excel.HasDestinationReview,
            "roster export fresh filtered preview");
        Require(excel.TrySelectOutputDirectory(outputFolder), "roster export destination reviewed for this export");
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        const string filename = "scoped-roster.xlsx";
        EnterText(presenter, "اسم ملف Excel", filename);
        Require(excel.CanConfirm && Directory.GetFiles(outputFolder).Length == 1,
            "roster export destination and filename review is nonmutating");
        ExecuteBoundButton(presenter, excel.ConfirmCommand);
        await WaitForAsync(() => !excel.IsBusy);
        var receipt = excel.Receipt ?? throw new InvalidOperationException("Roster export missing receipt: " + excel.Error);
        Require(receipt.PersonCount == 1 && receipt.FileCount == 1 && receipt.SiteId == "SITE-UNSPECIFIED" &&
            receipt.SearchTerm == "923451" && receipt.Period == period && excel.ProgressPercent == 100 &&
            !excel.IsExporting && !excel.CanConfirm && excel.ResultFiles.Count == 1 &&
            string.Equals(receipt.PrimaryFilePath, Path.Combine(outputFolder, filename), StringComparison.OrdinalIgnoreCase),
            "roster export single scoped verified result and completed progress");
        await WaitForAsync(() => FindNamedGrid(presenter, "قائمة ملفات Excel المحفوظة") is { IsVisible: true, IsLoaded: true });
        var resultGrid = FindNamedGrid(presenter, "قائمة ملفات Excel المحفوظة")!;
        Require(resultGrid.IsReadOnly && resultGrid.Items.Count == 1 &&
            resultGrid.Items.Cast<object>().SequenceEqual(excel.ResultFiles.Cast<object>()),
            "roster export actual result grid matches verified files");
        using (var zip = ZipFile.OpenRead(receipt.PrimaryFilePath))
        {
            using var stream = zip.GetEntry("xl/worksheets/sheet1.xml")!.Open();
            var xml = XDocument.Load(stream);
            XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            var rows = xml.Descendants(ns + "row").ToArray();
            string[] Cells(XElement row) => row.Elements(ns + "c")
                .Select(cell => string.Concat(cell.Descendants(ns + "t").Select(t => t.Value))).ToArray();
            Require(rows.Length == 4 && Cells(rows[3])[1] == "923451" &&
                xml.Descendants(ns + "sheetView").Single().Attribute("rightToLeft")?.Value == "1" &&
                !xml.Descendants(ns + "f").Any(), "roster export scoped XLSX excludes all other identities");
        }
        Require(Directory.GetFiles(outputFolder).Length == 2 && Directory.GetFiles(outputFolder, "*.part").Length == 0 &&
            File.ReadAllText(sentinel) == "keep prior files" &&
            await new OutputDirectorySettings(db).GetAsync() == configured &&
            await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM Persons;", 3),
                ("SELECT COUNT(*) FROM AttendanceRecords WHERE StatusId='STS-ABSENT' AND RevisionNumber=2;", 2),
                ("SELECT COUNT(*) FROM AttendanceRevisions;", 2)),
            "roster export preserves attendance prior files and global output preference");
        ExecuteBoundButton(presenter, excel.CloseCommand);
        Require(!excel.IsOpen && excel.Receipt is null && !excel.HasResultFiles && !excel.CanConfirm,
            "roster export close scrubs verified file result");
        Console.WriteLine("NATIVE ROSTER EXPORT ROUTE ACCEPTANCE PASS");
    }

    private static async Task ProbeMonthlyExcelAsync(ContentControl presenter, NativeShellViewModel vm,
        AlTamamDbContext db, string outputFolder)
    {
        TraceStage("monthly Excel export navigation");
        Require(vm.NavigateCommand.CanExecute(NativeScreen.MonthlyAttendance), "monthly Excel navigation authorized");
        vm.NavigateCommand.Execute(NativeScreen.MonthlyAttendance);
        var monthly = vm.MonthlyAttendance;
        await WaitForAsync(() => !monthly.IsLoading);
        Require(monthly.IsDataConnected, "monthly export roster failed: " + monthly.LoadError);
        await WaitForAsync(() => ReferenceEquals(presenter.Content, monthly) &&
            FindVisual<NativeMonthlyAttendanceView>(presenter) is { IsLoaded: true, IsVisible: true });
        Require(monthly.Rows.Count == 3 && monthly.TotalRows == 3, "monthly export fixture includes all three persons");

        // Independent read of the saved day and status name, not the UI or writer's result.
        string date, absence;
        using (var connection = db.CreateOpenConnection())
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT DISTINCT AttendanceLocalDate,StatusNameSnapshot FROM AttendanceRecords WHERE StatusId='STS-ABSENT' AND RevisionNumber=2;";
            using var reader = await command.ExecuteReaderAsync();
            Require(await reader.ReadAsync(), "durable monthly export source");
            date = reader.GetString(0);
            absence = reader.GetString(1);
            Require(!await reader.ReadAsync(), "one canonical source date and absence name");
        }
        DateOnly day = DateOnly.ParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        string period = day.ToString("yyyy-MM", CultureInfo.InvariantCulture);
        Require(monthly.SelectedPeriod == period, "export scope is actual recorded month");
        Require(OutputDirectorySettings.IsSafeDirectory(outputFolder, db.DatabasePath, out var safe) &&
            string.Equals(safe, outputFolder, StringComparison.OrdinalIgnoreCase), "isolated export destination outside database folder");
        string sentinel = Path.Combine(outputFolder, "existing.txt");
        File.WriteAllText(sentinel, "retain prior files");
        var excel = monthly.Excel;
        Require(!excel.ConfirmCommand.CanExecute(null), "Excel cannot write without preview");
        ExecuteBoundButton(presenter, excel.OpenPreviewCommand);
        await WaitForAsync(() => !excel.IsBusy);
        Require(excel.IsOpen && excel.Preview is { PersonCount: 3 } preview &&
            preview.Period == period && preview.SiteId == "" && excel.HasDestinationReview &&
            preview.DaysInMonth == DateTime.DaysInMonth(day.Year, day.Month),
            "canonical all-sites Excel preview matches roster and calendar");
        Require(excel.TrySelectOutputDirectory(outputFolder), "reviewed local Excel destination");
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        EnterText(presenter, "اسم ملف Excel", @"..\unsafe.xlsx");
        Require(!excel.ConfirmCommand.CanExecute(null), "Excel rejects path traversal filename");
        const string filename = "monthly-acceptance.xlsx";
        EnterText(presenter, "اسم ملف Excel", filename);
        Require(excel.OutputFileName == filename && excel.ConfirmCommand.CanExecute(null),
            "valid bound filename enables explicit Excel confirmation");
        Require(Directory.GetFiles(outputFolder).Length == 1 &&
            await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM AttendanceRecords;", 2),
                ("SELECT COUNT(*) FROM AttendanceRevisions;", 2)),
            "Excel preview creates no workbooks or attendance mutations");

        TraceStage("confirming monthly Excel export");
        ExecuteBoundButton(presenter, excel.ConfirmCommand);
        await WaitForAsync(() => !excel.IsBusy);
        Require(excel.Receipt is { PersonCount: 3, FileCount: 2 } && excel.HasResultFiles &&
            excel.ProgressPercent == 100 && !excel.ConfirmCommand.CanExecute(null),
            "verified consolidated and per-site Excel receipt: " + excel.Error);
        var receipt = excel.Receipt!;
        Require(string.Equals(receipt.PrimaryFilePath, Path.Combine(outputFolder, filename), StringComparison.OrdinalIgnoreCase) &&
            excel.ResultFiles.Count == 2 && excel.ResultFiles.All(file => file.PersonCount == 3) &&
            excel.ResultFiles.Any(file => file.SiteId == "") &&
            excel.ResultFiles.Any(file => file.SiteId == "SITE-UNSPECIFIED"),
            "receipt identifies exactly combined and real site workbook");
        Require(Directory.GetFiles(outputFolder, "*.xlsx").Length == 2 &&
            Directory.GetFiles(outputFolder, "*.part").Length == 0 &&
            File.ReadAllText(sentinel) == "retain prior files", "Excel publishes only complete files and preserves prior files");

        foreach (var file in excel.ResultFiles)
        {
            Require(string.Equals(Path.GetDirectoryName(file.FilePath), outputFolder, StringComparison.OrdinalIgnoreCase),
                "Excel receipt remains within reviewed folder");
            using var archive = ZipFile.OpenRead(file.FilePath);
            Require(archive.GetEntry("[Content_Types].xml") is not null &&
                archive.GetEntry("xl/workbook.xml") is not null &&
                archive.GetEntry("xl/styles.xml") is not null, "genuine XLSX package parts");
            using var sheet = archive.GetEntry("xl/worksheets/sheet1.xml")!.Open();
            XDocument doc = XDocument.Load(sheet);
            XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            Require(doc.Descendants(ns + "sheetView").Single().Attribute("rightToLeft")?.Value == "1",
                "exported worksheet preserves RTL");
            string[] Cells(XElement row) => row.Elements(ns + "c")
                .Select(cell => string.Concat(cell.Descendants(ns + "t").Select(t => t.Value))).ToArray();
            var rows = doc.Descendants(ns + "row").ToArray();
            Require(rows.Length == 6, "workbook has three header and three personnel rows");
            var headers = Cells(rows[2]);
            Require(headers.Take(4).SequenceEqual(new[] { "م", "الرقم (ع)", "الاسم", "الموقع" }),
                "canonical Excel fixed column order");
            int dayColumn = Array.IndexOf(headers, day.Day.ToString("00", CultureInfo.InvariantCulture));
            Require(dayColumn >= 4 && headers.Skip(headers.Length - DateTime.DaysInMonth(day.Year, day.Month))
                .SequenceEqual(Enumerable.Range(1, DateTime.DaysInMonth(day.Year, day.Month))
                    .Select(d => d.ToString("00", CultureInfo.InvariantCulture))), "complete monthly Excel day headers");
            var data = rows.Skip(3).Select(Cells).ToDictionary(cells => cells[1], StringComparer.Ordinal);
            Require(data.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(new[] { "923451", "923452", "923453" }) &&
                data["923451"][dayColumn] == absence && data["923452"][dayColumn] == absence &&
                data["923453"][dayColumn] != absence,
                "independent XLSX readback matches selected attendance and excluded person");
        }
        Require(await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM AttendanceRecords WHERE StatusId='STS-ABSENT' AND RevisionNumber=2;", 2),
                ("SELECT COUNT(*) FROM AttendanceRecords;", 2),
                ("SELECT COUNT(*) FROM AttendanceRevisions;", 2)),
            "Excel export leaves attendance and revision history unchanged");
        ExecuteBoundButton(presenter, excel.CloseCommand);
        Require(!excel.IsOpen && excel.Preview is null && excel.Receipt is null && !excel.HasResultFiles,
            "closing Excel review clears result and approval state");
        Console.WriteLine("NATIVE PROBE CHECKPOINT: monthly Excel preview, safe destination and independent workbook readback verified");
    }

    private static async Task ProbeIndividualExcelAsync(ContentControl presenter, NativeShellViewModel vm,
        AlTamamDbContext db, string outputFolder)
    {
        TraceStage("individual historical report navigation");
        // Seed only the disposable fixture's existing output preference. This
        // is not a test of the authenticated settings UI or automatic backup.
        string folder = Directory.CreateDirectory(Path.Combine(outputFolder, "individual")).FullName;
        Require(OutputDirectorySettings.IsSafeDirectory(folder, db.DatabasePath, out var safe) &&
            string.Equals(safe, folder, StringComparison.OrdinalIgnoreCase), "isolated individual output destination");
        using (var connection = db.CreateOpenConnection())
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                INSERT INTO AppSettings(SettingKey,SettingValue,UpdatedAtUtc)
                VALUES('PreferredBackupDirectory',$folder,$now)
                ON CONFLICT(SettingKey) DO UPDATE SET SettingValue=excluded.SettingValue,UpdatedAtUtc=excluded.UpdatedAtUtc;
                """;
            command.Parameters.AddWithValue("$folder", folder);
            command.Parameters.AddWithValue("$now", DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture));
            await command.ExecuteNonQueryAsync();
        }
        string sentinel = Path.Combine(folder, "prior.txt");
        File.WriteAllText(sentinel, "keep existing report files");
        Require(vm.NavigateCommand.CanExecute(NativeScreen.Administration), "individual report administration authorized");
        vm.NavigateCommand.Execute(NativeScreen.Administration);
        var admin = vm.Administration;
        await WaitForAsync(() => !admin.IsLoading);
        Require(admin.IsDataConnected && admin.Rows.Count == 3, "individual report current roster");
        await WaitForAsync(() => ReferenceEquals(presenter.Content, admin) &&
            FindVisual<NativePersonnelDirectoryView>(presenter) is { IsLoaded: true, IsVisible: true });
        var grid = (DataGrid)FindVisual<NativePersonnelDirectoryView>(presenter)!.FindName("PersonnelGrid");
        var selected = admin.Rows.Single(row => row.ServiceNumberA == "923451");
        grid.SelectedItem = selected;
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        ExecuteBoundButton(presenter, admin.OpenPersonnelReportCommand);
        var history = admin.ReportHistory;
        await WaitForAsync(() => !history.IsLoading);
        Require(history.IsOpen && history.Report is { } &&
            history.Report.PersonId == selected.PersonId &&
            history.Report.ServiceNumberA == selected.ServiceNumberA &&
            history.Report.Name == selected.Name &&
            history.Report.AttendanceTotal == 1 && history.Report.RevisionTotal == 1 &&
            history.Report.Attendance.Count == 1,
            "individual report resolves exact stable identity and attendance history: " + history.ErrorMessage);
        await WaitForAsync(() => FindVisible<NativePersonnelReportView>(presenter, _ => true) is not null);
        var reportView = FindVisible<NativePersonnelReportView>(presenter, _ => true)!;
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        var attendanceGrid = FindNamedGrid(reportView, "سجل التحضير التاريخي للصفحة المختارة");
        Require(reportView.FlowDirection == FlowDirection.RightToLeft &&
            attendanceGrid is { IsLoaded: true, IsVisible: true } &&
            FindVisible<Button>(reportView, b => ReferenceEquals(b.Command, history.Excel.OpenPreviewCommand)) is { IsEnabled: true },
            "individual report actual RTL controls and export entry");
        RequireGrid(attendanceGrid!, new[] { "التاريخ", "الحالة", "الموقع", "الاسم وقتها", "الرقم (ع) وقتها", "المصدر" }, 6, 1);
        Require(ReferenceEquals(attendanceGrid!.Items[0], history.Report!.Attendance[0]),
            "individual report displays exact historical attendance row");
        string absence = history.Report!.Attendance.Single().StatusName;
        string recordedDay = history.Report.Attendance.Single().Date;
        long auditBefore = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='PERSONNEL_EXCEL_EXPORT';");
        var excel = history.Excel;
        Require(!excel.ConfirmCommand.CanExecute(null), "individual Excel requires approval");
        await RecordProbeOperatorActionAsync(vm, "individual Excel preview");
        ExecuteBoundButton(presenter, excel.OpenPreviewCommand);
        await WaitForAsync(() => !excel.IsBusy);
        Require(excel.IsOpen && excel.Preview is { } &&
            excel.Preview.Request.PersonId == selected.PersonId &&
            excel.Preview.ServiceNumberA == selected.ServiceNumberA &&
            excel.Preview.AttendanceTotal == 1 && excel.Preview.RevisionTotal == 1 &&
            string.Equals(excel.Preview.Directory, folder, StringComparison.OrdinalIgnoreCase) &&
            excel.CanConfirm, "individual Excel preview matches stable identity and directory: " + excel.Error);
        Require(Directory.GetFiles(folder).Length == 1 &&
            await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='PERSONNEL_EXCEL_EXPORT';") == auditBefore,
            "individual preview writes no workbook or export audit");
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Require(FindVisible<Button>(reportView, b => ReferenceEquals(b.Command, excel.ConfirmCommand)) is { IsEnabled: true },
            "individual report actual confirmation enabled after preview");
        await RecordProbeOperatorActionAsync(vm, "confirm individual Excel");
        TraceStage("confirming individual historical Excel");
        ExecuteBoundButton(presenter, excel.ConfirmCommand);
        await WaitForAsync(() => !excel.IsBusy);
        Require(excel.Receipt is { SheetCount: 9 } &&
            excel.Receipt.Request.PersonId == selected.PersonId &&
            !excel.ConfirmCommand.CanExecute(null) && excel.Preview is null,
            "individual Excel verified nine-sheet receipt and single-use approval: " + excel.Error);
        var receipt = excel.Receipt!;
        Require(string.Equals(Path.GetDirectoryName(receipt.FilePath), folder, StringComparison.OrdinalIgnoreCase) &&
            Directory.GetFiles(folder, "*.xlsx").Length == 1 && Directory.GetFiles(folder, "*.part").Length == 0 &&
            File.ReadAllText(sentinel) == "keep existing report files",
            "individual export publishes one complete file and preserves unrelated files");
        using (var archive = ZipFile.OpenRead(receipt.FilePath))
        {
            XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            using var workbook = archive.GetEntry("xl/workbook.xml")!.Open();
            Require(XDocument.Load(workbook).Descendants(ns + "sheet").Count() == 9,
                "independent individual workbook has nine declared sheets");
            var worksheets = archive.Entries.Where(entry => entry.FullName.StartsWith("xl/worksheets/sheet", StringComparison.Ordinal) &&
                entry.FullName.EndsWith(".xml", StringComparison.Ordinal)).ToArray();
            Require(worksheets.Length == 9, "independent individual workbook has nine worksheet parts");
            var values = new List<string>();
            foreach (var entry in worksheets)
            {
                using var stream = entry.Open();
                var doc = XDocument.Load(stream);
                values.AddRange(doc.Descendants(ns + "t").Select(t => t.Value));
                values.AddRange(doc.Descendants(ns + "v").Select(v => v.Value));
            }
            if (archive.GetEntry("xl/sharedStrings.xml") is { } shared)
            {
                using var stream = shared.Open();
                values.AddRange(XDocument.Load(stream).Descendants(ns + "t").Select(t => t.Value));
            }
            Require(values.Contains(selected.ServiceNumberA) && values.Contains(selected.Name) &&
                values.Contains(absence) && values.Any(value => value.Contains(recordedDay, StringComparison.Ordinal)) &&
                !values.Contains("923452") && !values.Contains("923453"),
                "individual XLSX content matches selected identity and excludes other personnel");
        }
        Require(await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='PERSONNEL_EXCEL_EXPORT';", auditBefore + 1),
                ("SELECT COUNT(*) FROM AttendanceRecords WHERE StatusId='STS-ABSENT' AND RevisionNumber=2;", 2),
                ("SELECT COUNT(*) FROM AttendanceRecords;", 2),
                ("SELECT COUNT(*) FROM AttendanceRevisions;", 2)),
            "individual export has exactly one audit and preserves attendance history");
        ExecuteBoundButton(presenter, excel.CloseCommand);
        Require(!excel.IsOpen && excel.Preview is null && excel.Receipt is null, "individual export review clears approval and receipt");
        ExecuteBoundButton(presenter, history.CloseCommand);
        Require(!history.IsOpen && history.Report is null, "individual report closes and scrubs history");
        Console.WriteLine("NATIVE INDIVIDUAL REPORT CONTROL ACCEPTANCE PASS");
        Console.WriteLine("NATIVE PROBE CHECKPOINT: individual historical Excel identity, nine sheets and durable audit verified");
    }

    private static async Task ProbeGroupExcelAsync(ContentControl presenter, NativeShellViewModel vm,
        AlTamamDbContext db, string outputFolder, bool movementFixtureOnly = false)
    {
        TraceStage("group historical report selection");
        string folder = Path.Combine(outputFolder, "individual");
        Require(OutputDirectorySettings.IsSafeDirectory(folder, db.DatabasePath, out var safe) &&
            string.Equals(folder, safe, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(await new OutputDirectorySettings(db).GetAsync(), folder, StringComparison.OrdinalIgnoreCase),
            "group export uses existing reviewed fixture directory");
        var prior = Directory.GetFiles(folder).ToDictionary(path => path,
            path => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))), StringComparer.OrdinalIgnoreCase);
        Require(prior.Count == 2, "group fixture retains prior individual report and sentinel");

        var admin = vm.Administration;
        Require(ReferenceEquals(presenter.Content, admin) && admin.IsDataConnected &&
            admin.Rows.Count == 3, "group report starts from authorized roster");
        if (movementFixtureOnly)
            ExecuteBoundButton(presenter, admin.OpenGroupReportCommand);
        else
        {
            vm.NavigateCommand.Execute(NativeScreen.Reports);
            await WaitForAsync(() => ReferenceEquals(presenter.Content, vm.Reports) &&
                FindVisible<Button>(presenter, b => ReferenceEquals(b.Command, vm.OpenGroupReportEntryCommand)) is { IsEnabled: true });
            ExecuteBoundButton(presenter, vm.OpenGroupReportEntryCommand);
        }
        var group = admin.GroupReport;
        var excel = group.Excel;
        await WaitForAsync(() => group.IsOpen && !group.IsLoading &&
            FindVisible<NativePersonnelGroupReportView>(presenter, _ => true) is not null);
        Require(group.IsPagedPicker && group.CandidateRows.Count == 3 &&
            group.SelectedCount == 0 && !group.RunCommand.CanExecute(null) &&
            !excel.OpenPreviewCommand.CanExecute(null), "group report never automatically approves roster");
        if (!movementFixtureOnly)
        {
            Require(ReferenceEquals(presenter.Content, admin) && group.Report is null &&
                !excel.IsOpen && !vm.OpenGroupReportEntryCommand.CanExecute(null) &&
                Directory.GetFiles(folder).Length == prior.Count,
                "direct group entry displays picker without report or publication");
            Console.WriteLine("NATIVE DIRECT GROUP REPORT ENTRY ACCEPTANCE PASS");
        }
        var view = FindVisible<NativePersonnelGroupReportView>(presenter, _ => true)!;
        var picker = (ListBox)view.FindName("GroupPeopleSelector");
        var chosen = group.CandidateRows.Where(row => row.ServiceNumberA == "923451" ||
            row.ServiceNumberA == "923453").ToArray();
        Require(chosen.Length == 2, "two group fixture identities");
        foreach (var row in chosen) picker.SelectedItems.Add(row);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Require(picker.SelectedItems.Count == 2 && group.SelectedCount == 0 &&
            !group.RunCommand.CanExecute(null), "visible group selection alone is not approval");
        ExecuteBoundButton(presenter, group.AddPageSelectionCommand);
        var ids = chosen.Select(row => row.PersonId).ToHashSet(StringComparer.Ordinal);
        Require(group.SelectedCount == 2 && ids.SetEquals(group.SelectedPeople.Select(row => row.PersonId)),
            "group approval contains exactly selected stable identities");
        ExecuteBoundButton(presenter, group.RunCommand);
        await WaitForAsync(() => !group.IsLoading);
        Require(group.Report is { PersonCount: 2, AttendanceTotal: 1, MovementTotal: 0 } &&
            ids.SetEquals(group.Report.PersonIds) &&
            group.Report.Persons.Single(row => row.ServiceNumberA == "923451").AttendanceTotal == 1 &&
            group.Report.Persons.Single(row => row.ServiceNumberA == "923453").AttendanceTotal == 0 &&
            group.Report.StatusTotals.Sum(row => row.Count) == 1 &&
            group.Report.DailyStatuses.Count == 1 &&
            group.Report.DailyStatuses[0].StatusId == "STS-ABSENT" &&
            group.Report.DailyStatuses[0].Count == 1 && group.Report.DailyStatuses[0].PersonCount == 1,
            "canonical group report includes prepared and unprepared identities without outside totals: " + group.ErrorMessage);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        var personsGrid = FindNamedGrid(view, "المجموعة المختارة بمعرفات الأفراد ومجاميع أصلية");
        Require(view.FlowDirection == FlowDirection.RightToLeft &&
            personsGrid is { IsLoaded: true, IsVisible: true } &&
            FindVisible<Button>(view, b => ReferenceEquals(b.Command, excel.OpenPreviewCommand)) is { IsEnabled: true },
            "group report actual RTL controls and export entry");
        RequireGrid(personsGrid!, new[] { "الرقم (ع)", "الرتبة", "الاسم الحالي", "أول تسجيل", "أيام التحضير", "الحركات" }, 6, 2);
        Require(ReferenceEquals(personsGrid!.Items[0], group.Report!.Persons[0]) &&
            ReferenceEquals(personsGrid.Items[1], group.Report.Persons[1]),
            "group report displays exact approved historical rows");
        string date = group.Report!.DailyStatuses[0].Date;
        string absence = group.Report.DailyStatuses[0].StatusName;
        await RecordProbeOperatorActionAsync(vm, "group export preview");
        ExecuteBoundButton(presenter, excel.OpenPreviewCommand);
        await WaitForAsync(() => !excel.IsBusy);
        Require(excel.Preview is { PersonCount: 2, AttendanceTotal: 1 } &&
            ids.SetEquals(excel.Preview.PersonIds) && excel.CanConfirm,
            "group preview verifies approved identities and totals: " + excel.Error);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Require(FindVisible<Button>(view, b => ReferenceEquals(b.Command, excel.ConfirmCommand)) is { IsEnabled: true },
            "group report actual confirmation enabled after preview");
        Console.WriteLine("NATIVE GROUP REPORT CONTROL ACCEPTANCE PASS");
        if (movementFixtureOnly)
        {
            // The movement partition needs genuine prior report files to protect
            // during later read-only filters. Publish the same selected identities
            // through the actual bound controls, not fabricated workbook bytes.
            // The full filter/invalidation/failure suite runs in the bulk leg.
            await RecordProbeOperatorActionAsync(vm, "movement fixture confirm prior group Excel");
            long fixtureAudits = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;");
            ExecuteBoundButton(presenter, excel.ConfirmCommand);
            await WaitForAsync(() => !excel.IsBusy);
            Require(excel.Receipt is { SheetCount: 4, PersonCount: 2, AttendanceTotal: 1, MovementTotal: 0, DailyRows: 1 } &&
                excel.Preview is null && !excel.ConfirmCommand.CanExecute(null),
                "movement fixture real group receipt and consumed approval: " + excel.Error);
            string fixtureFile = excel.Receipt!.FilePath;
            Require(string.Equals(Path.GetDirectoryName(fixtureFile), folder, StringComparison.OrdinalIgnoreCase) &&
                !prior.ContainsKey(fixtureFile) && File.Exists(fixtureFile) &&
                Directory.GetFiles(folder).Length == prior.Count + 1 &&
                Directory.GetFiles(folder, "*.xlsx").Length == 2 &&
                Directory.GetFiles(folder, "*.part").Length == 0 &&
                prior.All(pair => File.Exists(pair.Key) &&
                    Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(pair.Key))) == pair.Value) &&
                await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;") == fixtureAudits + 1,
                "movement fixture preserves real individual workbook and adds exactly one group audit");
            await VerifyGroupExportAuditAsync(db, vm.Username, fixtureFile, excel.Receipt!.Fingerprint, 2, 1, 0);
            ExecuteBoundButton(presenter, excel.CloseCommand);
            ExecuteBoundButton(presenter, group.CloseCommand);
            Require(!group.IsOpen && group.Report is null && group.SelectedCount == 0 &&
                !excel.IsOpen && excel.Preview is null && excel.Receipt is null,
                "movement fixture clears group selection and export review before movements");
            Console.WriteLine("NATIVE PROBE CHECKPOINT: movement fixture published real prior individual and group workbooks");
            return;
        }
        // Changing approved membership must revoke the already-open export review.
        var removed = chosen.Single(row => row.ServiceNumberA == "923453");
        await WaitForAsync(() => FindVisible<Button>(presenter, button =>
            ReferenceEquals(button.Command, group.RemoveSelectedPersonCommand) &&
            ReferenceEquals(button.CommandParameter, removed)) is { IsEnabled: true });
        var removeButton = FindVisible<Button>(presenter, button =>
            ReferenceEquals(button.Command, group.RemoveSelectedPersonCommand) &&
            ReferenceEquals(button.CommandParameter, removed))!;
        Require(group.RemoveSelectedPersonCommand.CanExecute(removeButton.CommandParameter),
            "group selected identity has an enabled bound removal button");
        group.RemoveSelectedPersonCommand.Execute(removeButton.CommandParameter);
        Require(group.SelectedCount == 1 && group.SelectedPeople.Single().ServiceNumberA == "923451" &&
            group.Report is null && !excel.IsOpen && excel.Preview is null &&
            !excel.ConfirmCommand.CanExecute(null) && !excel.OpenPreviewCommand.CanExecute(null) &&
            Directory.GetFiles(folder).Length == prior.Count,
            "group membership removal invalidates old report and Excel approval without publication");
        picker.SelectedItems.Clear();
        picker.SelectedItems.Add(removed);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Require(group.SelectedCount == 1 && group.Report is null,
            "group reselecting removed identity requires explicit approval");
        ExecuteBoundButton(presenter, group.AddPageSelectionCommand);
        Require(group.SelectedCount == 2 && ids.SetEquals(group.SelectedPeople.Select(row => row.PersonId)) &&
            group.Report is null && !excel.OpenPreviewCommand.CanExecute(null),
            "group reapproval restores exact identities but not stale report");
        if (group.AddPageSelectionCommand.CanExecute(null))
            ExecuteBoundButton(presenter, group.AddPageSelectionCommand);
        Require(group.SelectedCount == 2 && ids.SetEquals(group.SelectedPeople.Select(row => row.PersonId)),
            "group repeated approval cannot duplicate identity");
        await RecordProbeOperatorActionAsync(vm, "group report after membership reapproval");
        ExecuteBoundButton(presenter, group.RunCommand);
        await WaitForAsync(() => !group.IsLoading);
        Require(group.Report is { PersonCount: 2, AttendanceTotal: 1 } &&
            ids.SetEquals(group.Report.PersonIds), "group fresh report after membership change");
        ExecuteBoundButton(presenter, excel.OpenPreviewCommand);
        await WaitForAsync(() => !excel.IsBusy);
        Require(excel.Preview is { PersonCount: 2, AttendanceTotal: 1 } &&
            ids.SetEquals(excel.Preview.PersonIds) && excel.CanConfirm &&
            Directory.GetFiles(folder).Length == prior.Count,
            "group fresh export review after membership change creates no files");
        EnterText(presenter, "تاريخ بداية التقرير الجماعي YYYY-MM-DD", date);
        EnterText(presenter, "تاريخ نهاية التقرير الجماعي YYYY-MM-DD", date);
        Require(!excel.IsOpen && excel.Preview is null && !excel.ConfirmCommand.CanExecute(null) &&
            group.Report is null && !excel.OpenPreviewCommand.CanExecute(null),
            "changed group period invalidates report and Excel approval");
        Require(Directory.GetFiles(folder).Length == prior.Count, "invalidated group preview writes no files");
        await RecordProbeOperatorActionAsync(vm, "group filtered report");
        ExecuteBoundButton(presenter, group.RunCommand);
        await WaitForAsync(() => !group.IsLoading);
        Require(group.Report is { PersonCount: 2, AttendanceTotal: 1 } &&
            group.Report.DateFrom == date && group.Report.DateTo == date &&
            ids.SetEquals(group.Report.PersonIds), "group date-filtered report retains reviewed identities and exact period");
        ExecuteBoundButton(presenter, excel.OpenPreviewCommand);
        await WaitForAsync(() => !excel.IsBusy);
        Require(excel.Preview is { PersonCount: 2, AttendanceTotal: 1 } &&
            excel.Preview.DateFrom == date && excel.Preview.DateTo == date &&
            ids.SetEquals(excel.Preview.PersonIds) && excel.CanConfirm &&
            Directory.GetFiles(folder).Length == prior.Count,
            "fresh filtered group preview creates no files");
        // Test the actual historical filter bindings, not just date text.
        var statusFilter = FindVisible<ComboBox>(presenter, c =>
            System.Windows.Automation.AutomationProperties.GetName(c) == "مرشح الحالة التاريخية للمجموعة");
        var movementFilter = FindVisible<ComboBox>(presenter, c =>
            System.Windows.Automation.AutomationProperties.GetName(c) == "تصفية حركات التقرير الجماعي");
        Require(statusFilter is { IsEnabled: true } && movementFilter is { IsEnabled: true } &&
            group.StatusFilterOptions.Any(option => option.Id == "STS-ABSENT") &&
            group.MovementTypeOptions.Any(option => option.Value == 1),
            "group historical filter controls expose canonical choices");
        statusFilter!.SetCurrentValue(System.Windows.Controls.Primitives.Selector.SelectedValueProperty, "STS-ABSENT");
        statusFilter.GetBindingExpression(System.Windows.Controls.Primitives.Selector.SelectedValueProperty)!.UpdateSource();
        Require(group.StatusIdDraft == "STS-ABSENT" && group.Report is null &&
            !excel.IsOpen && excel.Preview is null && !excel.ConfirmCommand.CanExecute(null) &&
            !excel.OpenPreviewCommand.CanExecute(null) && Directory.GetFiles(folder).Length == prior.Count,
            "group historical status filter revokes old Excel approval");
        movementFilter!.SetCurrentValue(System.Windows.Controls.Primitives.Selector.SelectedValueProperty, 1);
        movementFilter.GetBindingExpression(System.Windows.Controls.Primitives.Selector.SelectedValueProperty)!.UpdateSource();
        Require(group.MovementTypeDraft == 1 && group.StatusIdDraft == "STS-ABSENT" &&
            group.SelectedCount == 2 && ids.SetEquals(group.SelectedPeople.Select(row => row.PersonId)) &&
            group.Report is null && !excel.OpenPreviewCommand.CanExecute(null),
            "group movement filter preserves approved identities without stale report");
        await RecordProbeOperatorActionAsync(vm, "group historical status and movement filters");
        ExecuteBoundButton(presenter, group.RunCommand);
        await WaitForAsync(() => !group.IsLoading);
        Require(group.Report is { PersonCount: 2, AttendanceTotal: 1, MovementTotal: 0,
                StatusId: "STS-ABSENT", MovementType: 1 } &&
            group.Report.DateFrom == date && group.Report.DateTo == date &&
            ids.SetEquals(group.Report.PersonIds) &&
            group.Report.StatusTotals.Count == 1 && group.Report.StatusTotals[0].StatusId == "STS-ABSENT" &&
            group.Report.StatusTotals[0].Count == 1 &&
            group.Report.DailyStatuses.Count == 1 && group.Report.DailyStatuses[0].StatusId == "STS-ABSENT",
            "group historical filters retain exact dates identities and canonical totals: " + group.ErrorMessage);
        ExecuteBoundButton(presenter, excel.OpenPreviewCommand);
        await WaitForAsync(() => !excel.IsBusy);
        Require(excel.Preview is { PersonCount: 2, AttendanceTotal: 1, MovementTotal: 0,
                StatusId: "STS-ABSENT", MovementType: 1 } &&
            excel.Preview.DateFrom == date && excel.Preview.DateTo == date &&
            ids.SetEquals(excel.Preview.PersonIds) && excel.CanConfirm &&
            Directory.GetFiles(folder).Length == prior.Count,
            "group filtered Excel review binds exact historical filters and writes nothing");
        // Historical site comes from saved attendance, not a mutable display name.
        var siteFilter = FindVisible<ComboBox>(presenter, c =>
            System.Windows.Automation.AutomationProperties.GetName(c) == "مرشح الموقع التاريخي للمجموعة");
        const string historicalSiteId = "SITE-UNSPECIFIED";
        Require(siteFilter is { IsEnabled: true } &&
            group.SiteFilterOptions.Any(option => option.Id == historicalSiteId),
            "group site filter exposes saved historical site identity");
        siteFilter!.SetCurrentValue(System.Windows.Controls.Primitives.Selector.SelectedValueProperty, historicalSiteId);
        siteFilter.GetBindingExpression(System.Windows.Controls.Primitives.Selector.SelectedValueProperty)!.UpdateSource();
        Require(group.SiteIdDraft == historicalSiteId && group.StatusIdDraft == "STS-ABSENT" &&
            group.MovementTypeDraft == 1 && group.Report is null && !excel.IsOpen &&
            excel.Preview is null && !excel.ConfirmCommand.CanExecute(null) &&
            !excel.OpenPreviewCommand.CanExecute(null) && Directory.GetFiles(folder).Length == prior.Count &&
            ids.SetEquals(group.SelectedPeople.Select(row => row.PersonId)),
            "group site change invalidates previous review without changing approved identities");
        await RecordProbeOperatorActionAsync(vm, "group historical site filter");
        ExecuteBoundButton(presenter, group.RunCommand);
        await WaitForAsync(() => !group.IsLoading);
        Require(group.Report is { PersonCount: 2, AttendanceTotal: 1, MovementTotal: 0,
                StatusId: "STS-ABSENT", MovementType: 1 } &&
            group.Report.SiteId == historicalSiteId &&
            group.Report.DateFrom == date && group.Report.DateTo == date &&
            ids.SetEquals(group.Report.PersonIds) &&
            group.Report.StatusTotals.Count == 1 && group.Report.StatusTotals[0].StatusId == "STS-ABSENT" &&
            group.Report.StatusTotals[0].Count == 1 && group.Report.DailyStatuses.Count == 1 &&
            group.Report.DailyStatuses[0].Count == 1 &&
            group.Report.DailyStatuses[0].PersonCount == 1 &&
            group.Report.Persons.Single(row => row.ServiceNumberA == "923451").AttendanceTotal == 1 &&
            group.Report.Persons.Single(row => row.ServiceNumberA == "923453").AttendanceTotal == 0,
            "group site scoped report reconciles saved attendance and selected persons: " + group.ErrorMessage);
        ExecuteBoundButton(presenter, excel.OpenPreviewCommand);
        await WaitForAsync(() => !excel.IsBusy);
        Require(excel.Preview is { PersonCount: 2, AttendanceTotal: 1, MovementTotal: 0,
                StatusId: "STS-ABSENT", MovementType: 1 } &&
            excel.Preview.SiteId == historicalSiteId &&
            excel.Preview.DateFrom == date && excel.Preview.DateTo == date &&
            ids.SetEquals(excel.Preview.PersonIds) && excel.CanConfirm &&
            Directory.GetFiles(folder).Length == prior.Count,
            "group site scoped Excel preview exactly matches reviewed filters without publication");
        await RecordProbeOperatorActionAsync(vm, "confirm group Excel");
        // Operator activity refreshes the existing session; take the baseline
        // after that action so only the report operation is measured.
        long audits = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;");
        ExecuteBoundButton(presenter, excel.ConfirmCommand);
        await WaitForAsync(() => !excel.IsBusy);
        Require(excel.Receipt is { SheetCount: 4, PersonCount: 2, AttendanceTotal: 1, MovementTotal: 0, DailyRows: 1 } &&
            excel.Preview is null && !excel.ConfirmCommand.CanExecute(null),
            "group Excel verified four-sheet receipt and single-use review: " + excel.Error);
        string file = excel.Receipt!.FilePath;
        Require(string.Equals(Path.GetDirectoryName(file), folder, StringComparison.OrdinalIgnoreCase) &&
            !prior.ContainsKey(file) && Directory.GetFiles(folder).Length == prior.Count + 1 &&
            Directory.GetFiles(folder, "*.part").Length == 0 &&
            prior.All(pair => File.Exists(pair.Key) &&
                Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(pair.Key))) == pair.Value),
            "group Excel preserves every prior file and publishes no partial");
        using (var archive = ZipFile.OpenRead(file))
        {
            XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            using var workbook = archive.GetEntry("xl/workbook.xml")!.Open();
            Require(XDocument.Load(workbook).Descendants(ns + "sheet").Count() == 4,
                "independent group workbook has four declared sheets");
            var sheets = archive.Entries.Where(entry => entry.FullName.StartsWith("xl/worksheets/sheet", StringComparison.Ordinal) &&
                entry.FullName.EndsWith(".xml", StringComparison.Ordinal)).ToArray();
            Require(sheets.Length == 4, "independent group workbook has four worksheet parts");
            var values = new List<string>();
            foreach (var entry in sheets)
            {
                using var stream = entry.Open();
                var doc = XDocument.Load(stream);
                values.AddRange(doc.Descendants(ns + "t").Select(t => t.Value));
                values.AddRange(doc.Descendants(ns + "v").Select(v => v.Value));
            }
            if (archive.GetEntry("xl/sharedStrings.xml") is { } shared)
            {
                using var stream = shared.Open();
                values.AddRange(XDocument.Load(stream).Descendants(ns + "t").Select(t => t.Value));
            }
            Require(values.Contains("923451") && values.Contains("923453") && !values.Contains("923452") &&
                values.Contains(absence) && values.Any(value => value.Contains(date, StringComparison.Ordinal)),
                "group XLSX includes selected identities and excludes unrelated person");
        }
        Require(await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM AttendanceRecords WHERE StatusId='STS-ABSENT' AND RevisionNumber=2;", 2),
                ("SELECT COUNT(*) FROM AttendanceRecords;", 2),
                ("SELECT COUNT(*) FROM AttendanceRevisions;", 2),
                ("SELECT COUNT(*) FROM AuditEvents;", audits + 1)),
            "group export preserves attendance and records exactly one new audit");
        await VerifyGroupExportAuditAsync(db, vm.Username, file, excel.Receipt!.Fingerprint, 2, 1, 0);
        ExecuteBoundButton(presenter, excel.CloseCommand);
        await ProbeGroupExportAuditFailureAsync(presenter, vm, db, group, folder);
        Console.WriteLine("NATIVE PROBE CHECKPOINT: group Excel durable audit and rollback on audit failure verified");
        await ProbeGroupExportDestinationDriftAsync(presenter, vm, db, group, folder);
        await ProbeGroupExportReparseAsync(presenter, vm, db, group, folder);
        ExecuteBoundButton(presenter, group.CloseCommand);
        Require(!group.IsOpen && group.Report is null && group.SelectedCount == 0 &&
            !excel.IsOpen && excel.Preview is null && excel.Receipt is null,
            "closing group report scrubs selected identities and export evidence");
        Console.WriteLine("NATIVE PROBE CHECKPOINT: group historical site filter verified");
        Console.WriteLine("NATIVE PROBE CHECKPOINT: group historical status and movement filters verified");
        Console.WriteLine("NATIVE PROBE CHECKPOINT: group historical Excel selection, filter invalidation and four sheets verified");
    }

    // Seed only a distinct prior-day site/person in the disposable movements DB.
    // Both catalogue mutations must go through the real native bound commands.
    private static byte[] BuildNativeImportWorkbook()
    {
        XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        XNamespace rel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        XNamespace pkg = "http://schemas.openxmlformats.org/package/2006/relationships";
        XNamespace ct = "http://schemas.openxmlformats.org/package/2006/content-types";
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            void Write(string name, XElement root)
            {
                using var entry = zip.CreateEntry(name).Open();
                new XDocument(root).Save(entry);
            }
            XElement Relationship(string id, string type, string target) => new(pkg + "Relationship",
                new XAttribute("Id", id), new XAttribute("Type", rel.NamespaceName + "/" + type), new XAttribute("Target", target));
            Write("[Content_Types].xml", new XElement(ct + "Types",
                new XElement(ct + "Default", new XAttribute("Extension", "rels"), new XAttribute("ContentType", "application/vnd.openxmlformats-package.relationships+xml")),
                new XElement(ct + "Default", new XAttribute("Extension", "xml"), new XAttribute("ContentType", "application/xml")),
                new XElement(ct + "Override", new XAttribute("PartName", "/xl/workbook.xml"), new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml")),
                new[] { 1, 2 }.Select(i => new XElement(ct + "Override", new XAttribute("PartName", $"/xl/worksheets/sheet{i}.xml"), new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml")))));
            Write("_rels/.rels", new XElement(pkg + "Relationships", Relationship("rId1", "officeDocument", "xl/workbook.xml")));
            Write("xl/workbook.xml", new XElement(ns + "workbook", new XElement(ns + "sheets",
                new[] { 1, 2 }.Select(i => new XElement(ns + "sheet", new XAttribute("name", $"كشف {i}"),
                    new XAttribute("sheetId", i), new XAttribute(rel + "id", $"rId{i}"))))));
            Write("xl/_rels/workbook.xml.rels", new XElement(pkg + "Relationships",
                new[] { 1, 2 }.Select(i => Relationship($"rId{i}", "worksheet", $"worksheets/sheet{i}.xml"))));
            XElement Row(int row, params string[] values) => new(ns + "row", new XAttribute("r", row),
                values.Select((value, index) => new XElement(ns + "c", new XAttribute("r", $"{(char)('A' + index)}{row}"),
                    new XAttribute("t", "inlineStr"), new XElement(ns + "is", new XElement(ns + "t", value)))));
            Write("xl/worksheets/sheet1.xml", new XElement(ns + "worksheet", new XElement(ns + "sheetData",
                Row(1, "الاسم", "الرقم (ع)", "الموقع"),
                Row(2, "مستورد تجريبي أول", "934561", "موقع استيراد تجريبي"),
                Row(3, "اسم بديل ممنوع", "923451", "موقع استيراد تجريبي"))));
            Write("xl/worksheets/sheet2.xml", new XElement(ns + "worksheet", new XElement(ns + "sheetData",
                Row(1, "الاسم", "الرقم (ع)", "الموقع"),
                Row(2, "مستورد تجريبي ثان", "934562", "موقع استيراد تجريبي"))));
        }
        return stream.ToArray();
    }

    private static async Task ProbeNativeImportPreviewAsync(ContentControl presenter, NativeShellViewModel vm,
        AlTamamDbContext db)
    {
        await RecordProbeOperatorActionAsync(vm, "native Excel import preview without commit");
        var admin = vm.Administration;
        var import = admin.ExcelImport;
        var tables = new[] { "Persons", "Sites", "AttendanceRecords", "AttendanceRevisions",
            "CustomFieldValues", "ImportBatches", "ImportIssues", "AuditEvents" };
        var counts = new Dictionary<string, long>();
        foreach (string table in tables) counts[table] = await CountAsync(db, "SELECT COUNT(*) FROM " + table + ";");
        ExecuteBoundButton(presenter, admin.OpenExcelImportCommand);
        await WaitForAsync(() => import.IsOpen && import.CanSelect &&
            FindVisual<NativeExcelPersonnelImportView>(presenter) is { IsVisible: true, IsLoaded: true });
        var view = FindVisual<NativeExcelPersonnelImportView>(presenter)!;
        Require(view.FlowDirection == FlowDirection.RightToLeft && !import.ImportAllSheets &&
            !import.HasReview && !import.CanCommit, "native import opens RTL with first-sheet default and no approval");
        var picker = import.CaptureWorkbookSelection();
        Require(picker is not null && picker(), "native import selection bound to original opening");
        var workbook = BuildNativeImportWorkbook();
        try
        {
            await import.LoadWorkbookAsync("native-preview.xlsx", workbook);
            await WaitForAsync(() => !import.IsBusy);
            Require(import.Review is not null, "native import first-sheet canonical preview missing: " + import.Error);
            Console.WriteLine("NATIVE IMPORT FIRST SHEET: " + import.ReviewSummary);
            Require(import.Review is { TotalRows: 2, NewCount: 1, RejectedCount: 1, CustomUpdateCount: 0 } &&
                import.Review.NewPeople.Single().ServiceNumberA == "934561" &&
                import.Review.Issues.Single().ServiceNumberA == "923451" &&
                !string.IsNullOrWhiteSpace(import.Review.Issues.Single().Reason) &&
                import.Review.NewSites.Count == 1 && !import.CanCommit,
                "native import first sheet rejects existing identity and shows accepted row");
            await WaitForAsync(() => FindVisible<DataGrid>(presenter, g =>
                g.GetBindingExpression(ItemsControl.ItemsSourceProperty)?.ParentBinding.Path.Path == "Review.NewPeople") is not null);
            var accepted = FindVisible<DataGrid>(presenter, g =>
                g.GetBindingExpression(ItemsControl.ItemsSourceProperty)?.ParentBinding.Path.Path == "Review.NewPeople")!;
            var rejected = FindVisible<DataGrid>(presenter, g =>
                g.GetBindingExpression(ItemsControl.ItemsSourceProperty)?.ParentBinding.Path.Path == "Review.Issues")!;
            Require(rejected is not null && accepted.IsReadOnly && rejected.IsReadOnly &&
                accepted.Items.Count == 1 && rejected.Items.Count == 1 &&
                accepted.Items.Cast<object>().SequenceEqual((import.Review ?? throw new InvalidOperationException("Missing import review after grid load")).NewPeople.Cast<object>()) &&
                rejected.Items.Cast<object>().SequenceEqual((import.Review ?? throw new InvalidOperationException("Missing import review after grid load")).Issues.Cast<object>()),
                "native import bound grids show complete accepted and rejected rows");
            void Check(string property, bool value)
            {
                var check = FindVisible<CheckBox>(presenter, field =>
                    field.GetBindingExpression(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty)?.ParentBinding.Path.Path == property);
                Require(check is not null && check.IsEnabled, "native import bound checkbox " + property);
                check!.SetCurrentValue(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty, value);
                check.GetBindingExpression(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty)!.UpdateSource();
            }
            Check(nameof(NativeExcelPersonnelImportViewModel.ReviewedPeopleAndIssues), true);
            Require(!import.CanCommit, "native import explicit new-site approval required");
            Check(nameof(NativeExcelPersonnelImportViewModel.ApproveCreatingSites), true);
            Check(nameof(NativeExcelPersonnelImportViewModel.AcknowledgeSimilarNames), true);
            Require(import.CanCommit, "native import reviewed first-sheet approval enables commit");
            Check(nameof(NativeExcelPersonnelImportViewModel.ImportAllSheets), true);
            Require(import.ImportAllSheets && !import.HasReview && !import.CanCommit &&
                !import.ReviewedPeopleAndIssues && !import.ApproveCreatingSites && !import.AcknowledgeSimilarNames &&
                !picker!(), "native import worksheet scope invalidates review approvals and stale picker");
            await import.LoadWorkbookAsync("native-preview.xlsx", workbook);
            await WaitForAsync(() => !import.IsBusy);
            Require(import.Review is not null, "native import all-sheet canonical preview missing: " + import.Error);
            Console.WriteLine("NATIVE IMPORT ALL SHEETS: " + import.ReviewSummary);
            Require(import.Review is { TotalRows: 3, NewCount: 2, RejectedCount: 1, CustomUpdateCount: 0 } &&
                import.Review.NewPeople.Select(p => p.ServiceNumberA).ToHashSet(StringComparer.Ordinal)
                    .SetEquals(new[] { "934561", "934562" }) &&
                import.Review.NewPeople.Select(p => p.Worksheet).Distinct().Count() == 2 &&
                import.Review.Issues.Single().ServiceNumberA == "923451" &&
                !import.CanCommit, "native import all sheets requires fresh complete review");
            ExecuteBoundButton(presenter, import.CloseCommand);
            Require(!import.IsOpen && !import.HasReview && import.Receipt is null && !import.CanCommit &&
                !import.ImportAllSheets, "native import cancellation scrubs workbook review");
            foreach (string table in tables)
                Require(await CountAsync(db, "SELECT COUNT(*) FROM " + table + ";") == counts[table],
                    "native import preview preserves durable table " + table);
            Console.WriteLine("NATIVE EXCEL IMPORT PREVIEW ACCEPTANCE PASS");
        }
        finally { CryptographicOperations.ZeroMemory(workbook); }
    }

    private static async Task ProbeNativeImportCommitAsync(ContentControl presenter, NativeShellViewModel vm,
        AlTamamDbContext db, string? issuesOutputFolder = null)
    {
        await RecordProbeOperatorActionAsync(vm, "native Excel actual reviewed import commit");
        var admin = vm.Administration;
        var import = admin.ExcelImport;
        var history = admin.ImportHistory;
        var immutableQueries = new[] {
            "SELECT * FROM Persons WHERE CurrentServiceNumberA NOT IN ('934561','934562') ORDER BY rowid;",
            "SELECT * FROM PersonAssignments WHERE PersonId IN (SELECT PersonId FROM Persons WHERE CurrentServiceNumberA NOT IN ('934561','934562')) ORDER BY rowid;",
            "SELECT * FROM PersonIdentityHistory WHERE PersonId IN (SELECT PersonId FROM Persons WHERE CurrentServiceNumberA NOT IN ('934561','934562')) ORDER BY rowid;",
            "SELECT * FROM AttendanceRecords ORDER BY rowid;",
            "SELECT * FROM AttendanceRevisions ORDER BY rowid;",
            "SELECT * FROM CustomFieldValues ORDER BY rowid;"
        };
        async Task<string> SnapshotAsync(string sql)
        {
            using var connection = db.CreateOpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            using var reader = await command.ExecuteReaderAsync();
            var rows = new List<object[]>();
            while (await reader.ReadAsync())
            {
                var values = new object[reader.FieldCount];
                reader.GetValues(values);
                rows.Add(values);
            }
            return System.Text.Json.JsonSerializer.Serialize(rows);
        }
        var baseline = new Dictionary<string, string>();
        foreach (string query in immutableQueries) baseline[query] = await SnapshotAsync(query);
        long persons = await CountAsync(db, "SELECT COUNT(*) FROM Persons;");
        long sites = await CountAsync(db, "SELECT COUNT(*) FROM Sites;");
        long batches = await CountAsync(db, "SELECT COUNT(*) FROM ImportBatches;");
        long issues = await CountAsync(db, "SELECT COUNT(*) FROM ImportIssues;");
        long receipts = await CountAsync(db, "SELECT COUNT(*) FROM MutationReceipts;");
        long auditImports = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='PERSONNEL_IMPORT';");
        long auditSites = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='SITE_CREATE';");
        Require(await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM Persons WHERE CurrentServiceNumberA IN ('934561','934562');", 0),
                ("SELECT COUNT(*) FROM Sites WHERE VisibleName='موقع استيراد تجريبي';", 0)) &&
            batches == 0 && issues == 0, "native import commit fresh isolated fixture");
        ExecuteBoundButton(presenter, admin.OpenExcelImportCommand);
        await WaitForAsync(() => import.IsOpen && import.CanSelect &&
            FindVisual<NativeExcelPersonnelImportView>(presenter) is { IsVisible: true, IsLoaded: true });
        void Check(string property, bool value)
        {
            var field = FindVisible<CheckBox>(presenter, check =>
                check.GetBindingExpression(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty)?.ParentBinding.Path.Path == property);
            Require(field is { IsEnabled: true }, "native import commit bound checkbox " + property);
            field!.SetCurrentValue(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty, value);
            field.GetBindingExpression(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty)!.UpdateSource();
        }
        Check(nameof(NativeExcelPersonnelImportViewModel.ImportAllSheets), true);
        var workbook = BuildNativeImportWorkbook();
        try
        {
            await import.LoadWorkbookAsync("native-commit.xlsx", workbook);
            await WaitForAsync(() => !import.IsBusy);
            var review = import.Review ?? throw new InvalidOperationException("native import commit missing review: " + import.Error);
            Require(review.TotalRows == 3 && review.NewCount == 2 && review.RejectedCount == 1 &&
                review.CustomUpdateCount == 0 && review.NewSites.Count == 1 &&
                review.NewSites.Single().PersonCount == 2 &&
                review.Issues.Single().ServiceNumberA == "923451" && !import.CanCommit,
                "native import commit exact additive all-sheet review");
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Require(!import.CommitCommand.CanExecute(null), "native import commit denied before approval");
            Check(nameof(NativeExcelPersonnelImportViewModel.ReviewedPeopleAndIssues), true);
            Require(!import.CanCommit, "native import commit new site approval mandatory");
            Check(nameof(NativeExcelPersonnelImportViewModel.ApproveCreatingSites), true);
            Check(nameof(NativeExcelPersonnelImportViewModel.AcknowledgeSimilarNames), true);
            Require(import.CanCommit && await CountAsync(db, "SELECT COUNT(*) FROM Persons;") == persons &&
                await CountsMatchAsync(db,
                    ("SELECT COUNT(*) FROM ImportBatches;", batches),
                    ("SELECT COUNT(*) FROM MutationReceipts;", receipts)),
                "native import commit approval is nonmutating");
            ExecuteBoundButton(presenter, import.CommitCommand);
            await WaitForAsync(() => !import.IsBusy);
            var receipt = import.Receipt ?? throw new InvalidOperationException("native import commit missing receipt: " + import.Error);
            Require(!import.HasUnverifiedCommit && !import.HasReview && !import.CanCommit &&
                receipt.CreatedCount == 2 && receipt.RejectedCount == 1 && receipt.CreatedSitesCount == 1 &&
                receipt.CustomUpdatedCount == 0 && import.ReceiptSummary.Contains(receipt.ImportBatchId, StringComparison.Ordinal),
                "native import commit verified receipt and duplicate confirmation denied");
            import.CommitCommand.Execute(null);
            Require(await CountsMatchAsync(db,
                    ("SELECT COUNT(*) FROM Persons;", persons + 2),
                    ("SELECT COUNT(*) FROM Sites;", sites + 1),
                    ("SELECT COUNT(*) FROM ImportBatches;", batches + 1),
                    ("SELECT COUNT(*) FROM ImportIssues;", issues + 1),
                    ("SELECT COUNT(*) FROM MutationReceipts;", receipts + 1),
                    ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='PERSONNEL_IMPORT';", auditImports + 1),
                    ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='SITE_CREATE';", auditSites + 1),
                    ("SELECT COUNT(*) FROM Persons p JOIN PersonAssignments a ON a.PersonId=p.PersonId JOIN Sites s ON s.SiteId=a.SiteId WHERE p.CurrentServiceNumberA IN ('934561','934562') AND p.ActiveFlag=1 AND p.RowVersion=1 AND a.ValidToLocalDate IS NULL AND s.VisibleName='موقع استيراد تجريبي';", 2),
                    ("SELECT COUNT(*) FROM ImportIssues WHERE RawServiceNumberA='923451' AND RowNumber=3 AND IssueReasonArabic<>'';", 1)),
                "native import commit exact people sites batch issues receipts and audit");
            foreach (string query in immutableQueries)
                Require(await SnapshotAsync(query) == baseline[query], "native import commit preserves existing identity assignment attendance and values: " + query);
            ExecuteBoundButton(presenter, import.CloseCommand);
            await WaitForAsync(() => !import.IsOpen && admin.IsDataConnected && !admin.IsLoading);
            Require(import.Receipt is null && !import.HasReview, "native import commit closes and scrubs receipt");
            await RecordProbeOperatorActionAsync(vm, "native Excel saved outcome readback");
            ExecuteBoundButton(presenter, admin.OpenImportHistoryCommand);
            await WaitForAsync(() => history.IsOpen && !history.IsLoading &&
                FindVisual<NativeImportOutcomeHistoryView>(presenter) is { IsLoaded: true, IsVisible: true });
            var view = FindVisual<NativeImportOutcomeHistoryView>(presenter)!;
            var grid = (DataGrid)view.FindName("ImportBatchesGrid");
            Require(view.FlowDirection == FlowDirection.RightToLeft && grid.IsReadOnly &&
                history.Batches.Count == 1 && grid.Items.Count == 1, "native import outcome exact readonly RTL batch list: " + history.LoadError);
            var batch = history.Batches.Single();
            Require(batch.ImportBatchId == receipt.ImportBatchId && batch.FileName == "native-commit.xlsx" &&
                batch.TotalRows == 3 && batch.AcceptedRows == 2 && batch.RejectedRows == 1 &&
                batch.Status == "COMMITTED", "native import outcome matches committed receipt");
            grid.SetCurrentValue(System.Windows.Controls.Primitives.Selector.SelectedItemProperty, batch);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            ExecuteBoundButton(presenter, history.DetailsCommand);
            await WaitForAsync(() => !history.IsDetailLoading);
            var detail = history.SelectedDetail ?? throw new InvalidOperationException("native import outcome detail missing: " + history.DetailError);
            var rejected = detail.Issues.Single();
            Require(detail.Batch == batch && rejected.ServiceNumberA == "923451" && rejected.Row == 3 &&
                rejected.Name == review.Issues.Single().Name && rejected.Reason == review.Issues.Single().Reason &&
                !history.CanExport, "native import outcome exact durable rejection and export requires separate approval");
            await WaitForAsync(() => FindVisible<DataGrid>(presenter, g =>
                g.GetBindingExpression(ItemsControl.ItemsSourceProperty)?.ParentBinding.Path.Path == "SelectedDetail.Issues") is not null);
            var rejectedGrid = FindVisible<DataGrid>(presenter, g =>
                g.GetBindingExpression(ItemsControl.ItemsSourceProperty)?.ParentBinding.Path.Path == "SelectedDetail.Issues")!;
            Require(rejectedGrid.IsReadOnly && rejectedGrid.Items.Count == 1 &&
                rejectedGrid.Items.Cast<object>().SequenceEqual(detail.Issues.Cast<object>()),
                "native import outcome renders exact saved rejected row");
            if (issuesOutputFolder is not null)
                await ProbeNativeImportIssuesExportAsync(presenter, vm, db, issuesOutputFolder);
            ExecuteBoundButton(presenter, history.RefreshCommand);
            await WaitForAsync(() => !history.IsLoading);
            Require(history.Batches.Count == 1 && history.Batches.Single() == batch &&
                !history.HasDetails && !history.DetailsCommand.CanExecute(batch) && !history.CanExport,
                "native import outcome refresh rejects stale selection and clears export approval");
            ExecuteBoundButton(presenter, history.CloseCommand);
            Require(!history.IsOpen && history.Batches.Count == 0 && history.SelectedDetail is null &&
                await CountsMatchAsync(db,
                    ("SELECT COUNT(*) FROM ImportBatches;", batches + 1),
                    ("SELECT COUNT(*) FROM ImportIssues;", issues + 1),
                    ("SELECT COUNT(*) FROM MutationReceipts;", receipts + 1)),
                "native import outcome read-only and close scrubs history");
            Console.WriteLine("NATIVE EXCEL IMPORT COMMIT OUTCOME ACCEPTANCE PASS");
        }
        finally { CryptographicOperations.ZeroMemory(workbook); }
    }

    private static async Task ProbeNativeImportIssuesExportAsync(ContentControl presenter, NativeShellViewModel vm,
        AlTamamDbContext db, string outputFolder)
    {
        var history = vm.Administration.ImportHistory;
        var detail = history.SelectedDetail ?? throw new InvalidOperationException("Missing committed import outcome");
        var issue = detail.Issues.Single();
        Require(OutputDirectorySettings.IsSafeDirectory(outputFolder, db.DatabasePath, out var safe) &&
            string.Equals(safe, outputFolder, StringComparison.OrdinalIgnoreCase), "import issues isolated export destination");
        // Configure only the disposable test fixture. Do not enable background backups.
        using (var connection = db.CreateOpenConnection())
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                INSERT INTO AppSettings(SettingKey,SettingValue,UpdatedAtUtc)
                VALUES('PreferredBackupDirectory',$folder,$now)
                ON CONFLICT(SettingKey) DO UPDATE SET SettingValue=excluded.SettingValue,UpdatedAtUtc=excluded.UpdatedAtUtc;
                """;
            command.Parameters.AddWithValue("$folder", outputFolder);
            command.Parameters.AddWithValue("$now", DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture));
            await command.ExecuteNonQueryAsync();
        }
        Require(string.Equals(await new OutputDirectorySettings(db).GetAsync(), outputFolder, StringComparison.OrdinalIgnoreCase),
            "import issues canonical configured destination");
        string sentinel = Path.Combine(outputFolder, "prior-report.txt");
        File.WriteAllText(sentinel, "preserve existing report");
        var tables = new[] { "Persons", "Sites", "PersonAssignments", "PersonIdentityHistory",
            "AttendanceRecords", "AttendanceRevisions", "CustomFieldValues", "ImportBatches", "ImportIssues", "MutationReceipts", "AuditEvents" };
        async Task<string> SnapshotAsync(string table)
        {
            using var connection = db.CreateOpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT * FROM " + table + " ORDER BY rowid;";
            using var reader = await command.ExecuteReaderAsync();
            var rows = new List<object[]>();
            while (await reader.ReadAsync())
            {
                var values = new object[reader.FieldCount];
                reader.GetValues(values);
                rows.Add(values);
            }
            return System.Text.Json.JsonSerializer.Serialize(rows);
        }
        var baseline = new Dictionary<string, string>();
        foreach (string table in tables) baseline[table] = await SnapshotAsync(table);
        await RecordProbeOperatorActionAsync(vm, "native import issues explicit export approval");
        var button = FindVisible<Button>(presenter, b => ReferenceEquals(b.Command, history.ExportIssuesCommand));
        Require(button is { IsEnabled: false } && !history.CanExport && !history.ExportIssuesCommand.CanExecute(null),
            "import issues bound export denied without explicit approval");
        history.ExportIssuesCommand.Execute(null);
        Require(Directory.GetFiles(outputFolder).Length == 1 && history.ExportReceipt is null,
            "import issues denied export creates no file");
        var checkbox = FindVisible<CheckBox>(presenter, field =>
            field.GetBindingExpression(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty)?.ParentBinding.Path.Path ==
                nameof(NativeImportOutcomeHistoryViewModel.AcknowledgeSavedIssues));
        Require(checkbox is { IsEnabled: true }, "import issues actual bound approval");
        checkbox!.SetCurrentValue(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty, true);
        checkbox.GetBindingExpression(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty)!.UpdateSource();
        Require(history.CanExport && Directory.GetFiles(outputFolder).Length == 1 &&
            history.ExportReceipt is null, "import issues approval alone does not write");
        ExecuteBoundButton(presenter, history.ExportIssuesCommand);
        await WaitForAsync(() => !history.IsExportBusy);
        var receipt = history.ExportReceipt ?? throw new InvalidOperationException("Import issues export receipt missing: " + history.ExportError);
        Require(!history.HasUnverifiedExport && !history.CanExport && !history.AcknowledgeSavedIssues &&
            receipt.ImportBatchId == detail.Batch.ImportBatchId && receipt.IssueCount == 1 &&
            receipt.Format == "xlsx" && string.Equals(Path.GetDirectoryName(receipt.FilePath), outputFolder, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(Path.GetFileName(receipt.FilePath), receipt.FileName, StringComparison.Ordinal) &&
            File.Exists(receipt.FilePath), "import issues verified exact batch workbook receipt");
        using (var zip = ZipFile.OpenRead(receipt.FilePath))
        {
            Require(zip.GetEntry("[Content_Types].xml") is not null && zip.GetEntry("xl/workbook.xml") is not null &&
                zip.GetEntry("xl/styles.xml") is not null, "import issues genuine XLSX parts");
            using var sheet = zip.GetEntry("xl/worksheets/sheet1.xml")!.Open();
            var xml = XDocument.Load(sheet);
            XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            var rows = xml.Descendants(ns + "row").ToArray();
            string[] Cells(XElement row) => row.Elements(ns + "c")
                .Select(cell => string.Concat(cell.Descendants(ns + "t").Select(t => t.Value))).ToArray();
            Require(xml.Descendants(ns + "sheetView").Single().Attribute("rightToLeft")?.Value == "1" &&
                !xml.Descendants(ns + "f").Any() && rows.Length == 4 &&
                rows[3].Elements(ns + "c").All(cell => cell.Attribute("t")?.Value == "inlineStr"),
                "import issues RTL workbook contains only literal rejected data");
            Require(Cells(rows[1]).SequenceEqual(new[] { "الدفعة", detail.Batch.ImportBatchId, "الملف", detail.Batch.FileName }) &&
                Cells(rows[2]).SequenceEqual(new[] { "رقم الصف", "الرقم (ع)", "الاسم", "الموقع", "سبب الاستبعاد" }) &&
                Cells(rows[3]).SequenceEqual(new[] { issue.Row.ToString(CultureInfo.InvariantCulture), issue.ServiceNumberA,
                    issue.Name, issue.SiteName, issue.Reason }), "import issues workbook exact durable rejection and headers");
        }
        var hash = SHA256.HashData(File.ReadAllBytes(receipt.FilePath));
        history.ExportIssuesCommand.Execute(null);
        Require(Directory.GetFiles(outputFolder).Length == 2 && Directory.GetFiles(outputFolder, "*.xlsx").Length == 1 &&
            Directory.GetFiles(outputFolder, "*.part").Length == 0 && File.ReadAllText(sentinel) == "preserve existing report" &&
            SHA256.HashData(File.ReadAllBytes(receipt.FilePath)).SequenceEqual(hash),
            "import issues repeat denied and prior files preserved without partial output");
        foreach (string table in tables)
            Require(await SnapshotAsync(table) == baseline[table], "import issues export preserves durable table " + table);
        Console.WriteLine("NATIVE IMPORT ISSUES XLSX ACCEPTANCE PASS");
    }

    private static async Task ProbeRosterColumnCommitsAsync(ContentControl presenter, NativeShellViewModel vm,
        AlTamamDbContext db, bool populated = false)
    {
        const string original = "عمود اعتماد تجريبي", renamed = "عمود اعتماد معدل";
        var admin = vm.Administration;
        var layout = admin.ColumnLayout;
        long definitions = await CountAsync(db, "SELECT COUNT(*) FROM CustomFieldDefinitions;");
        long audits = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;");
        long receipts = await CountAsync(db, "SELECT COUNT(*) FROM MutationReceipts;");
        async Task<string> SnapshotAsync(string sql)
        {
            using var connection = db.CreateOpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            using var reader = await command.ExecuteReaderAsync();
            var rows = new List<object[]>();
            while (await reader.ReadAsync())
            {
                var values = new object[reader.FieldCount];
                reader.GetValues(values);
                rows.Add(values);
            }
            return System.Text.Json.JsonSerializer.Serialize(rows);
        }
        string valuesBefore = await SnapshotAsync("SELECT * FROM CustomFieldValues ORDER BY rowid;");
        string attendanceBefore = await SnapshotAsync("SELECT * FROM AttendanceRecords ORDER BY rowid;");
        string protectedBefore = await SnapshotAsync("SELECT * FROM CustomFieldDefinitions WHERE IsSystemProtected=1 ORDER BY DisplayOrder;");
        async Task<DataGrid> OpenLayoutAsync()
        {
            await RecordProbeOperatorActionAsync(vm, "roster commit open canonical layout");
            await WaitForAsync(() => admin.IsDataConnected && !admin.IsLoading && admin.OpenColumnLayoutCommand.CanExecute(null));
            ExecuteBoundButton(presenter, admin.OpenColumnLayoutCommand);
            var view = FindVisual<NativePersonnelDirectoryView>(presenter)!;
            var grid = (DataGrid)view.FindName("ColumnLayoutGrid");
            await WaitForAsync(() => layout.IsOpen && !layout.IsBusy && grid.IsLoaded && grid.IsVisible);
            Require(NativeRosterColumn.ValidCatalogue(layout.Rows), "roster commit canonical refreshed catalogue");
            return grid;
        }
        async Task SetCaptionAsync(string text)
        {
            await WaitForAsync(() => FindVisible<TextBox>(presenter, field =>
                field.GetBindingExpression(TextBox.TextProperty)?.ParentBinding.Path.Path == nameof(NativeRosterLayoutViewModel.DraftCaption)) is not null);
            var caption = FindVisible<TextBox>(presenter, field =>
                field.GetBindingExpression(TextBox.TextProperty)?.ParentBinding.Path.Path == nameof(NativeRosterLayoutViewModel.DraftCaption))!;
            Require(caption.IsEnabled && !caption.IsReadOnly, "roster commit actual editable caption");
            caption.SetCurrentValue(TextBox.TextProperty, text);
            caption.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
        }
        async Task ConfirmAndCloseAsync(long expectedAudits, long expectedReceipts)
        {
            Require(layout.CanReview && !layout.CanConfirm, "roster commit requires explicit review");
            ExecuteBoundButton(presenter, layout.ReviewCommand);
            Require(layout.CanConfirm &&
                await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;") == expectedAudits - 1 &&
                await CountAsync(db, "SELECT COUNT(*) FROM MutationReceipts;") == expectedReceipts - 1,
                "roster commit preview is nonmutating");
            ExecuteBoundButton(presenter, layout.ConfirmCommand);
            await WaitForAsync(() => !layout.IsBusy);
            Require(!layout.HasUnverifiedCommit && !layout.CanConfirm && layout.Rows.Count == 0 &&
                layout.ReviewNote.StartsWith("تم اعتماد التغيير", StringComparison.Ordinal) &&
                await CountsMatchAsync(db,
                    ("SELECT COUNT(*) FROM AuditEvents;", expectedAudits),
                    ("SELECT COUNT(*) FROM MutationReceipts;", expectedReceipts)),
                "roster commit verified receipt and exactly one audit and receipt: " + layout.Error);
            ExecuteBoundButton(presenter, layout.CloseCommand);
            Require(!layout.IsOpen && layout.Rows.Count == 0 && !layout.HasDraft,
                "roster commit close scrubs reviewed state");
            await WaitForAsync(() => admin.IsDataConnected && !admin.IsLoading);
        }

        var grid = await OpenLayoutAsync();
        int activeBefore = layout.Rows.Count(row => row.Active);
        Require(!layout.Rows.Any(row => row.Caption == original || row.Caption == renamed),
            "roster commit fixture has no colliding caption");
        ExecuteBoundButton(presenter, layout.CreateCommand);
        await SetCaptionAsync(original);
        await ConfirmAndCloseAsync(audits + 1, receipts + 1);
        grid = await OpenLayoutAsync();
        var created = layout.Rows.Single(row => row.Caption == original);
        Require(created.Active && created.Visible && !created.IsSystemProtected && created.FieldType == 1 &&
            created.DisplayOrder == activeBefore + 1 && created.StoredValueCount == 0 &&
            await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM CustomFieldDefinitions;", definitions + 1),
                ("SELECT COUNT(*) FROM CustomFieldDefinitions WHERE ArabicCaption='عمود اعتماد تجريبي' AND ActiveFlag=1 AND VisibleFlag=1;", 1)),
            "roster commit create persists exactly one custom definition");
        long expectedValues = 0;
        if (populated)
        {
            ExecuteBoundButton(presenter, layout.CloseCommand);
            // Synthetic fixture only: attach two distinct nonempty values to
            // the newly created canonical column and existing test persons.
            using (var connection = db.CreateOpenConnection())
            using (var command = connection.CreateCommand())
            {
                command.CommandText = """
                    INSERT INTO CustomFieldValues(PersonId,FieldDefinitionId,FieldValueText,UpdatedAtUtc)
                    SELECT PersonId,$column,'قيمة اختبار ' || CurrentServiceNumberA,$at
                    FROM Persons WHERE ActiveFlag=1 AND OrganizationalStatus=1
                    ORDER BY CurrentServiceNumberA LIMIT 2;
                    """;
                command.Parameters.AddWithValue("$column", created.ColumnId);
                command.Parameters.AddWithValue("$at", DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture));
                Require(await command.ExecuteNonQueryAsync() == 2, "populated roster fixture inserts exactly two nonempty values");
            }
            expectedValues = 2;
            valuesBefore = await SnapshotAsync("SELECT * FROM CustomFieldValues ORDER BY rowid;");
            var emptyRow = created;
            grid = await OpenLayoutAsync();
            created = layout.Rows.Single(row => row.ColumnId == emptyRow.ColumnId);
            Require(created.StoredValueCount == expectedValues && created.Snapshot == emptyRow.Snapshot &&
                created.TechnicalKey == emptyRow.TechnicalKey && !layout.EditCommand.CanExecute(emptyRow),
                "populated roster refresh reads exact stored count and rejects stale empty row");
        }
        grid.SetCurrentValue(System.Windows.Controls.Primitives.Selector.SelectedItemProperty, created);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        ExecuteBoundButton(presenter, layout.EditCommand);
        if (populated)
        {
            await WaitForAsync(() => FindVisible<ComboBox>(presenter, field =>
                field.GetBindingExpression(System.Windows.Controls.Primitives.Selector.SelectedValueProperty)?.ParentBinding.Path.Path ==
                    nameof(NativeRosterLayoutViewModel.DraftType)) is not null);
            var type = FindVisible<ComboBox>(presenter, field =>
                field.GetBindingExpression(System.Windows.Controls.Primitives.Selector.SelectedValueProperty)?.ParentBinding.Path.Path ==
                    nameof(NativeRosterLayoutViewModel.DraftType))!;
            Require(!type.IsEnabled && !layout.CanEditType && layout.DraftType == 1,
                "populated roster actual bound type editor is disabled");
            layout.DraftType = 2;
            Require(layout.DraftType == 1 && !layout.CanReview && !layout.CanConfirm &&
                await SnapshotAsync("SELECT * FROM CustomFieldValues ORDER BY rowid;") == valuesBefore,
                "populated roster direct type change rejected without mutation");
        }
        await SetCaptionAsync(renamed);
        await ConfirmAndCloseAsync(audits + 2, receipts + 2);
        grid = await OpenLayoutAsync();
        var edited = layout.Rows.Single(row => row.ColumnId == created.ColumnId);
        Require(edited.Caption == renamed && edited.TechnicalKey == created.TechnicalKey &&
            edited.Snapshot != created.Snapshot && edited.DisplayOrder == created.DisplayOrder &&
            edited.Active && edited.Visible && edited.StoredValueCount == expectedValues &&
            !layout.EditCommand.CanExecute(created) &&
            await CountAsync(db, "SELECT COUNT(*) FROM CustomFieldDefinitions WHERE ArabicCaption='عمود اعتماد معدل' AND ActiveFlag=1;") == 1,
            "roster commit rename preserves identity and rejects stale row");
        grid.SetCurrentValue(System.Windows.Controls.Primitives.Selector.SelectedItemProperty, edited);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        ExecuteBoundButton(presenter, layout.DeactivateCommand);
        await ConfirmAndCloseAsync(audits + 3, receipts + 3);
        grid = await OpenLayoutAsync();
        var retired = layout.Rows.Single(row => row.ColumnId == created.ColumnId);
        Require(!retired.Active && !retired.Visible && retired.Caption == renamed &&
            retired.TechnicalKey == created.TechnicalKey && retired.Snapshot != edited.Snapshot &&
            retired.StoredValueCount == expectedValues && layout.Rows.Count(row => row.Active) == activeBefore &&
            !layout.EditCommand.CanExecute(retired) && !layout.DeactivateCommand.CanExecute(retired) &&
            await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM CustomFieldDefinitions;", definitions + 1),
                ("SELECT COUNT(*) FROM CustomFieldDefinitions WHERE ArabicCaption='عمود اعتماد معدل' AND ActiveFlag=0 AND VisibleFlag=0;", 1)),
            "roster commit retirement retains historical identity without deletion");
        Require(await SnapshotAsync("SELECT * FROM CustomFieldValues ORDER BY rowid;") == valuesBefore &&
            await SnapshotAsync("SELECT * FROM AttendanceRecords ORDER BY rowid;") == attendanceBefore &&
            await SnapshotAsync("SELECT * FROM CustomFieldDefinitions WHERE IsSystemProtected=1 ORDER BY DisplayOrder;") == protectedBefore &&
            await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='ROSTER_COLUMN_CREATE';", 1),
                ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='ROSTER_COLUMN_EDIT';", 1),
                ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='ROSTER_COLUMN_DEACTIVATE';", 1)),
            "roster commit preserves attendance values and protected definitions with exact operation audits");
        ExecuteBoundButton(presenter, layout.CloseCommand);
        Console.WriteLine("NATIVE ROSTER COLUMN COMMITS ACCEPTANCE PASS");
        if (populated)
        {
            Require(expectedValues == 2, "populated roster preserves both original values after rename and retirement");
            Console.WriteLine("NATIVE POPULATED ROSTER VALUES ACCEPTANCE PASS");
        }
    }

    private static async Task ProbeRosterLayoutReviewAsync(ContentControl presenter, NativeShellViewModel vm,
        AlTamamDbContext db)
    {
        await RecordProbeOperatorActionAsync(vm, "roster layout review without mutation");
        var admin = vm.Administration;
        var layout = admin.ColumnLayout;
        long definitions = await CountAsync(db, "SELECT COUNT(*) FROM CustomFieldDefinitions;");
        long values = await CountAsync(db, "SELECT COUNT(*) FROM CustomFieldValues;");
        long audits = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;");
        ExecuteBoundButton(presenter, admin.OpenColumnLayoutCommand);
        var view = FindVisual<NativePersonnelDirectoryView>(presenter)!;
        var grid = (DataGrid)view.FindName("ColumnLayoutGrid");
        await WaitForAsync(() => layout.IsOpen && !layout.IsBusy && grid.IsLoaded && grid.IsVisible);
        Require(grid.FlowDirection == FlowDirection.RightToLeft && layout.Rows.Count == definitions &&
            NativeRosterColumn.ValidCatalogue(layout.Rows), "roster layout exact RTL canonical catalogue");
        RequireGrid(grid, new[] { "الترتيب", "عنوان العمود", "النوع", "الحماية", "الحالة", "القيم المحفوظة" },
            6, checked((int)definitions));
        Require(grid.Items.Cast<object>().SequenceEqual(layout.Rows.Cast<object>()),
            "roster layout displays exact canonical rows");
        var system = layout.Rows.Single(row => row.ColumnId == "FLD-SYS-NAME");
        grid.SetCurrentValue(System.Windows.Controls.Primitives.Selector.SelectedItemProperty, system);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Require(!layout.EditCommand.CanExecute(system) && !layout.DeactivateCommand.CanExecute(system) &&
            !layout.HasDraft && !layout.CanConfirm, "roster layout protected identity denies mutation");
        layout.EditCommand.Execute(system);
        layout.DeactivateCommand.Execute(system);
        Require(!layout.HasDraft && !layout.CanConfirm, "roster layout direct protected mutation denied");
        ExecuteBoundButton(presenter, layout.CreateCommand);
        await WaitForAsync(() => layout.HasDraft &&
            FindVisible<TextBox>(presenter, field => field.GetBindingExpression(TextBox.TextProperty)?.ParentBinding.Path.Path == nameof(NativeRosterLayoutViewModel.DraftCaption)) is not null);
        var caption = FindVisible<TextBox>(presenter, field => field.GetBindingExpression(TextBox.TextProperty)?.ParentBinding.Path.Path == nameof(NativeRosterLayoutViewModel.DraftCaption))!;
        Require(caption.IsEnabled && !caption.IsReadOnly && !layout.CanConfirm,
            "roster layout bound draft requires review");
        caption.SetCurrentValue(TextBox.TextProperty, "عمود اختبار دون حفظ");
        caption.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
        Require(layout.CanReview && !layout.CanConfirm, "roster layout valid draft awaits explicit review");
        ExecuteBoundButton(presenter, layout.ReviewCommand);
        Require(layout.CanConfirm, "roster layout reviewed draft permits confirmation");
        caption.SetCurrentValue(TextBox.TextProperty, "عمود مراجعة معدل");
        caption.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
        Require(!layout.CanConfirm && layout.CanReview, "roster layout caption change invalidates review");
        ExecuteBoundButton(presenter, layout.CancelDraftCommand);
        Require(!layout.HasDraft && !layout.CanConfirm && layout.DraftCaption == "",
            "roster layout cancellation scrubs draft");
        ExecuteBoundButton(presenter, layout.CloseCommand);
        Require(!layout.IsOpen && layout.Rows.Count == 0 && !layout.EditCommand.CanExecute(system),
            "roster layout close rejects stale row");
        Require(await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM CustomFieldDefinitions;", definitions),
                ("SELECT COUNT(*) FROM CustomFieldValues;", values),
                ("SELECT COUNT(*) FROM AuditEvents;", audits)),
            "roster layout review preserves definitions values and audit");
        Console.WriteLine("NATIVE ROSTER LAYOUT REVIEW ACCEPTANCE PASS");
    }

    private static async Task ProbeSiteCommitsAsync(ContentControl presenter, NativeShellViewModel vm,
        AlTamamDbContext db, string actorId)
    {
        const string siteId = "SITE-COMMIT-PROBE", personId = "PER-SITE-COMMIT-PROBE";
        const string oldName = "Historical site fixture", newName = "موقع اعتماد تاريخي معدل";
        string today = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        string prior = DateTime.Today.AddDays(-2).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        string historical = DateTimeOffset.UtcNow.AddDays(-2).ToString("O", CultureInfo.InvariantCulture);
        using (var connection = db.CreateOpenConnection())
        using (var transaction = connection.BeginTransaction())
        using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = """
                INSERT INTO Sites(SiteId,VisibleName,NormalizedName,IsSystemSite,ActiveFlag,CreatedAtUtc,RowVersion)
                VALUES($site,$name,'historical site fixture',0,1,$historical,1);
                INSERT INTO SiteNameHistory(SiteId,VisibleNameSnapshot,ValidFromLocalDate,
                    ValidToLocalDate,ChangedByUserId,RecordedAtUtc)
                VALUES($site,$name,$prior,NULL,$actor,$historical);
                INSERT INTO Persons(PersonId,CurrentVisibleName,NormalizedName,CurrentServiceNumberA,
                    NormalizedServiceNumberA,FirstRecordedLocalDate,FirstRecordedAtUtc,OrganizationalStatus,ActiveFlag,RowVersion)
                VALUES($person,'SITE COMMIT PERSON','SITE COMMIT PERSON','925903','925903',$prior,$historical,1,1,1);
                INSERT INTO PersonIdentityHistory(PersonId,NameSnapshot,ServiceNumberASnapshot,ValidFromLocalDate,
                    ValidToLocalDate,ChangedByUserId,RecordedAtUtc,Reason)
                VALUES($person,'SITE COMMIT PERSON','925903',$prior,NULL,$actor,$historical,'Synthetic site acceptance fixture');
                INSERT INTO PersonAssignments(AssignmentId,PersonId,SiteId,ValidFromLocalDate,
                    ValidToLocalDate,SourceMovementId,CreatedAtUtc)
                VALUES('ASG-SITE-COMMIT-PROBE',$person,$site,$prior,NULL,NULL,$historical);
                INSERT INTO AttendanceRecords(PersonId,AttendanceLocalDate,StatusId,StatusNameSnapshot,
                    StatusSymbolSnapshot,StatusColorSnapshot,AssignmentIdAtEffectiveDate,SiteIdAtEffectiveDate,
                    SiteNameSnapshot,Source,CreatedByUserId,CommittedAtUtc,RevisionNumber,IdempotencyKey)
                SELECT $person,$prior,StatusId,StatusNameSnapshot,StatusSymbolSnapshot,StatusColorSnapshot,
                    'ASG-SITE-COMMIT-PROBE',$site,$name,'manual',$actor,$historical,1,'SITE-COMMIT-HISTORICAL-PROBE'
                FROM AttendanceRecords WHERE StatusId='STS-ABSENT' LIMIT 1;
                """;
            command.Parameters.AddWithValue("$site", siteId);
            command.Parameters.AddWithValue("$person", personId);
            command.Parameters.AddWithValue("$name", oldName);
            command.Parameters.AddWithValue("$prior", prior);
            command.Parameters.AddWithValue("$actor", actorId);
            command.Parameters.AddWithValue("$historical", historical);
            await command.ExecuteNonQueryAsync();
            transaction.Commit();
        }
        async Task<string> SnapshotAsync(string sql)
        {
            using var connection = db.CreateOpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            using var reader = await command.ExecuteReaderAsync();
            var rows = new List<object[]>();
            while (await reader.ReadAsync())
            {
                var values = new object[reader.FieldCount];
                reader.GetValues(values);
                rows.Add(values);
            }
            return System.Text.Json.JsonSerializer.Serialize(rows);
        }
        Require(await CountAsync(db, $"SELECT COUNT(*) FROM AttendanceRecords WHERE PersonId='{personId}' AND AttendanceLocalDate='{prior}' AND SiteIdAtEffectiveDate='{siteId}' AND SiteNameSnapshot='{oldName}';") == 1,
            "site commit fixture has prior dated historical attendance");
        string attendance = await SnapshotAsync("SELECT * FROM AttendanceRecords ORDER BY rowid;");
        string revisions = await SnapshotAsync("SELECT * FROM AttendanceRevisions ORDER BY rowid;");
        string identities = await SnapshotAsync("SELECT * FROM PersonIdentityHistory ORDER BY rowid;");
        long sites = await CountAsync(db, "SELECT COUNT(*) FROM Sites;");
        long history = await CountAsync(db, "SELECT COUNT(*) FROM SiteNameHistory;");
        long assignments = await CountAsync(db, "SELECT COUNT(*) FROM PersonAssignments;");
        long people = await CountAsync(db, "SELECT COUNT(*) FROM Persons;");
        long audits = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;");
        long receipts = await CountAsync(db, "SELECT COUNT(*) FROM MutationReceipts;");
        long movements = await CountAsync(db, "SELECT COUNT(*) FROM PersonnelMovements;");
        var admin = vm.Administration;
        var catalog = admin.SiteCatalog;
        await admin.SelectSiteAsync("");
        await admin.SelectStatusAsync(1);
        // The previous scenario can retain a different person's search.
        // Set the exact intended search and prove a positive baseline before
        // testing exclusion; an empty result alone is not evidence.
        await admin.SearchAsync("925903");
        await WaitForAsync(() => admin.IsDataConnected && !admin.IsLoading);
        Require(admin.SearchDraft == "925903" && admin.TotalRows == 1 &&
            admin.Rows.Count == 1 && admin.Rows[0].PersonId == personId &&
            admin.Rows[0].SiteName == oldName && admin.Rows[0].Active && admin.Rows[0].Revision == 1,
            "site commit exact search replaces retained filter and finds original identity");
        async Task<NativeSiteCatalogView> OpenAsync()
        {
            ExecuteBoundButton(presenter, admin.OpenSiteCatalogCommand);
            await WaitForAsync(() => catalog.IsOpen && !catalog.IsBusy && catalog.CanRead &&
                FindVisible<NativeSiteCatalogView>(presenter, _ => true) is not null);
            return FindVisible<NativeSiteCatalogView>(presenter, _ => true)!;
        }
        async Task SelectAsync(NativeSiteCatalogView view, NativeSiteRow row, System.Windows.Input.ICommand command)
        {
            var grid = (DataGrid)view.FindName("SiteGrid");
            grid.SetCurrentValue(System.Windows.Controls.Primitives.Selector.SelectedItemProperty, row);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            ExecuteBoundButton(view, command);
        }
        var view = await OpenAsync();
        var original = catalog.Sites.Single(x => x.SiteId == siteId);
        Require(original.Active && original.Revision == 1 && original.Name == oldName, "site commit exact historical row");
        await SelectAsync(view, original, catalog.RenameCommand);
        await WaitForAsync(() => FindVisible<TextBox>(view, t =>
            System.Windows.Automation.AutomationProperties.GetName(t) == "اسم الموقع الجديد") is not null);
        EnterText(view, "اسم الموقع الجديد", newName);
        ExecuteBoundButton(view, catalog.ReviewCommand);
        Require(catalog.CanConfirm && await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;") == audits,
            "site actual rename review has no audit before confirmation");
        ExecuteBoundButton(view, catalog.ConfirmCommand);
        await WaitForAsync(() => !catalog.IsBusy);
        Require(catalog.Receipt is { Revision: 2 } renamed && renamed.SiteId == siteId &&
            renamed.Name == newName && !catalog.HasUnverifiedCommit && !catalog.CanConfirm,
            "site actual rename receipt preserves stable identity: " + catalog.Error);
        Require(await CountsMatchAsync(db,
                ($"SELECT COUNT(*) FROM Sites WHERE SiteId='{siteId}' AND VisibleName='{newName}' AND ActiveFlag=1 AND RowVersion=2;", 1),
                ($"SELECT COUNT(*) FROM SiteNameHistory WHERE SiteId='{siteId}' AND VisibleNameSnapshot='{oldName}' AND ValidFromLocalDate='{prior}' AND ValidToLocalDate='{today}';", 1),
                ($"SELECT COUNT(*) FROM SiteNameHistory WHERE SiteId='{siteId}' AND VisibleNameSnapshot='{newName}' AND ValidFromLocalDate='{today}' AND ValidToLocalDate IS NULL;", 1),
                ($"SELECT COUNT(*) FROM AuditEvents WHERE TargetEntityId='{siteId}' AND OperationCode='SITE_RENAME';", 1),
                ("SELECT COUNT(*) FROM PersonAssignments;", assignments)),
            "site rename durable history intervals and assignment preservation");
        ExecuteBoundButton(view, catalog.CloseCommand);
        await WaitForAsync(() => !catalog.IsOpen && admin.IsDataConnected && !admin.IsLoading &&
            admin.SiteOptions.Any(x => x.SiteId == siteId && x.Name == newName));
        await RecordProbeOperatorActionAsync(vm, "review actual populated historical site retirement");
        view = await OpenAsync();
        var current = catalog.Sites.Single(x => x.SiteId == siteId);
        Require(current.Revision == 2 && current.Name == newName &&
            !catalog.RenameCommand.CanExecute(original) && !catalog.RetireCommand.CanExecute(original),
            "site actual rename refresh denies stale row");
        await SelectAsync(view, current, catalog.RetireCommand);
        var retirement = catalog.Retirement;
        await WaitForAsync(() => retirement.IsOpen && FindVisible<NativeSiteRetirementView>(view, _ => true) is not null);
        var retireView = FindVisible<NativeSiteRetirementView>(view, _ => true)!;
        ExecuteBoundButton(retireView, retirement.PreviewCommand);
        await WaitForAsync(() => !retirement.IsBusy);
        Require(retirement.Preview is { Eligible: true, ActiveCount: 1 } preview &&
            preview.SiteId == siteId && preview.Revision == 2 && preview.SiteName == newName &&
            preview.EffectiveDate == today && preview.DestinationSiteId == "SITE-UNSPECIFIED" && !retirement.CanConfirm &&
            await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM PersonAssignments;", assignments),
                ("SELECT COUNT(*) FROM AuditEvents;", audits + 1)),
            "site actual retirement preview exact prior assignment and no writes");
        await WaitForAsync(() => FindVisible<CheckBox>(retireView, x =>
            System.Windows.Automation.AutomationProperties.GetName(x) ==
                "إقرار صريح بإيقاف الموقع ونقل أفراده إلى غير محدد") is { IsEnabled: true });
        var consent = FindVisible<CheckBox>(retireView, x =>
            System.Windows.Automation.AutomationProperties.GetName(x) ==
                "إقرار صريح بإيقاف الموقع ونقل أفراده إلى غير محدد")!;
        consent.SetCurrentValue(CheckBox.IsCheckedProperty, true);
        consent.GetBindingExpression(CheckBox.IsCheckedProperty)!.UpdateSource();
        Require(retirement.CanConfirm && retirement.ImpactConfirmed, "site actual retirement requires bound consent");
        ExecuteBoundButton(retireView, retirement.ConfirmCommand);
        await WaitForAsync(() => !retirement.IsBusy);
        Require(retirement.Receipt is { Active: false, Revision: 3, ReassignedCount: 1 } retired &&
            retired.SiteId == siteId && retired.SiteName == newName && retired.EffectiveDate == today &&
            retired.DestinationSiteId == "SITE-UNSPECIFIED" && !retirement.HasUnverifiedCommit && !retirement.CanConfirm,
            "site actual retirement verified atomic receipt: " + retirement.Error);
        Require(await CountsMatchAsync(db,
                ($"SELECT COUNT(*) FROM Sites WHERE SiteId='{siteId}' AND VisibleName='{newName}' AND ActiveFlag=0 AND RowVersion=3;", 1),
                ($"SELECT COUNT(*) FROM PersonAssignments WHERE AssignmentId='ASG-SITE-COMMIT-PROBE' AND PersonId='{personId}' AND SiteId='{siteId}' AND ValidFromLocalDate='{prior}' AND ValidToLocalDate='{today}';", 1),
                ($"SELECT COUNT(*) FROM PersonAssignments WHERE PersonId='{personId}' AND SiteId='SITE-UNSPECIFIED' AND ValidFromLocalDate='{today}' AND ValidToLocalDate IS NULL;", 1),
                ($"SELECT COUNT(*) FROM Persons WHERE PersonId='{personId}' AND CurrentServiceNumberA='925903' AND ActiveFlag=1 AND OrganizationalStatus=1 AND RowVersion=2;", 1),
                ($"SELECT COUNT(*) FROM AuditEvents WHERE TargetEntityId='{siteId}' AND OperationCode='SITE_RETIRE';", 1),
                ($"SELECT COUNT(*) FROM AuditEvents WHERE TargetEntityId='{personId}' AND OperationCode='SITE_RETIRE_PERSON_REASSIGNED';", 1)),
            "site retirement durable dated reassignment and exact audits");
        ExecuteBoundButton(retireView, retirement.CloseCommand);
        // Retirement's committed-close event refreshes the parent directory.
        // HideRows force-cancels the catalogue (including its pending refresh).
        // Observe that boundary before explicitly reopening its canonical read.
        await WaitForAsync(() => !retirement.IsOpen && !catalog.IsOpen && !catalog.IsBusy &&
            admin.IsDataConnected && !admin.IsLoading);
        Require(catalog.Sites.Count == 0 && retirement.Receipt is null &&
            retirement.SourceSiteId == "" && !catalog.RenameCommand.CanExecute(current) &&
            !catalog.RetireCommand.CanExecute(current),
            "site retirement parent refresh closes and scrubs catalogue");
        TraceStage("site retirement parent refresh verified; reopen catalogue");
        view = await OpenAsync();
        // Both readers include inactive sites for historical filters.
        var inactiveRows = catalog.Sites.Where(x => x.SiteId == siteId).ToArray();
        Require(inactiveRows.Length == 1,
            "site retirement reopened catalogue has exactly one historical row: " + catalog.Error);
        var inactive = inactiveRows[0];
        Require(!inactive.Active && inactive.Revision == 3 && inactive.Name == newName &&
            admin.SiteOptions.Count(x => x.SiteId == siteId && x.Name == newName) == 1,
            "site retirement refreshed inactive historical identity remains visible");
        Require(retirement.Receipt is null && retirement.SourceSiteId == "" &&
            !catalog.RetireCommand.CanExecute(current) && !catalog.RenameCommand.CanExecute(current) &&
            !catalog.RetireCommand.CanExecute(inactive) && !catalog.RenameCommand.CanExecute(inactive),
            "site retirement refresh clears receipt and stale commands");
        ExecuteBoundButton(view, catalog.CloseCommand);
        Require(!catalog.IsOpen && catalog.Sites.Count == 0, "site retirement reopened catalogue closes cleanly");
        TraceStage("site retirement historical catalogue verified; read former site");
        await admin.SelectSiteAsync(siteId);
        await WaitForAsync(() => admin.IsDataConnected && !admin.IsLoading);
        Require(admin.SelectedSiteId == siteId && admin.SearchDraft == "925903" &&
            admin.TotalRows == 0 && admin.Rows.Count == 0,
            "site retirement former site excludes reassigned active person");
        TraceStage("site retirement former site verified; read reassigned identity");
        await admin.SelectSiteAsync("SITE-UNSPECIFIED");
        await WaitForAsync(() => admin.IsDataConnected && !admin.IsLoading);
        Require(admin.SelectedSiteId == "SITE-UNSPECIFIED" && admin.SearchDraft == "925903" &&
            admin.TotalRows == 1 && admin.Rows.Count == 1 &&
            admin.Rows[0].PersonId == personId && admin.Rows[0].SiteName == "غير محدد" &&
            admin.Rows[0].Active && admin.Rows[0].Revision == 2,
            "site retirement refreshed destination shows exactly one reassigned active identity");
        await admin.SelectSiteAsync("");
        Require(await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM Sites;", sites),
                ("SELECT COUNT(*) FROM SiteNameHistory;", history + 1),
                ("SELECT COUNT(*) FROM Persons;", people),
                ("SELECT COUNT(*) FROM PersonAssignments;", assignments + 1),
                ("SELECT COUNT(*) FROM AuditEvents;", audits + 3),
                ("SELECT COUNT(*) FROM MutationReceipts;", receipts + 2),
                ("SELECT COUNT(*) FROM PersonnelMovements;", movements)) &&
            await SnapshotAsync("SELECT * FROM AttendanceRecords ORDER BY rowid;") == attendance &&
            await SnapshotAsync("SELECT * FROM AttendanceRevisions ORDER BY rowid;") == revisions &&
            await SnapshotAsync("SELECT * FROM PersonIdentityHistory ORDER BY rowid;") == identities,
            "site actual commits preserve complete attendance identity and revision snapshots");
        Console.WriteLine("NATIVE SITE RENAME RETIREMENT COMMIT ACCEPTANCE PASS");
    }

    private static async Task ProbeSiteRenameRetirementReviewAsync(ContentControl presenter,
        AdministrationPageViewModel admin, AlTamamDbContext db, string siteId, string siteName, bool populated)
    {
        long definitions = await CountAsync(db, "SELECT COUNT(*) FROM Sites;");
        long history = await CountAsync(db, "SELECT COUNT(*) FROM SiteNameHistory;");
        long audits = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;");
        long assignments = await CountAsync(db, "SELECT COUNT(*) FROM PersonAssignments;");
        long records = await CountAsync(db, "SELECT COUNT(*) FROM AttendanceRecords;");
        ExecuteBoundButton(presenter, admin.OpenSiteCatalogCommand);
        var catalog = admin.SiteCatalog;
        await WaitForAsync(() => catalog.IsOpen && !catalog.IsBusy && catalog.CanRead &&
            FindVisible<NativeSiteCatalogView>(presenter, _ => true) is not null);
        var view = FindVisible<NativeSiteCatalogView>(presenter, _ => true)!;
        var grid = (DataGrid)view.FindName("SiteGrid");
        var row = catalog.Sites.Single(x => x.SiteId == siteId);
        Require(row.Active && row.Name == siteName && row.Revision == 1,
            "site review retains exact canonical identity");
        if (!populated)
        {
            grid.SetCurrentValue(System.Windows.Controls.Primitives.Selector.SelectedItemProperty, row);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            ExecuteBoundButton(view, catalog.RenameCommand);
            Require(catalog.HasDraft && !catalog.IsCreating && catalog.DraftName == row.Name &&
                !catalog.CanReview && !catalog.CanConfirm, "site rename binds selected identity without approval");
            await WaitForAsync(() => FindVisible<TextBox>(view, t =>
                System.Windows.Automation.AutomationProperties.GetName(t) == "اسم الموقع الجديد") is not null);
            EnterText(view, "اسم الموقع الجديد", "موقع مراجعة تعديل مؤقت");
            ExecuteBoundButton(view, catalog.ReviewCommand);
            Require(catalog.CanConfirm && catalog.ReviewNote.Contains(row.SiteId, StringComparison.Ordinal) &&
                catalog.ReviewNote.Contains(row.Name, StringComparison.Ordinal),
                "site rename review exposes stable identity and previous name");
            EnterText(view, "اسم الموقع الجديد", "موقع مراجعة آخر");
            Require(!catalog.CanConfirm && !catalog.IsReviewing, "site rename drift revokes approval");
            ExecuteBoundButton(view, catalog.CancelDraftCommand);
        }
        grid.SetCurrentValue(System.Windows.Controls.Primitives.Selector.SelectedItemProperty, row);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        ExecuteBoundButton(view, catalog.RetireCommand);
        var retirement = catalog.Retirement;
        await WaitForAsync(() => retirement.IsOpen &&
            FindVisible<NativeSiteRetirementView>(view, _ => true) is not null);
        var retireView = FindVisible<NativeSiteRetirementView>(view, _ => true)!;
        Require(retireView.FlowDirection == FlowDirection.RightToLeft && retirement.SourceSiteId == row.SiteId &&
            retirement.SourceSiteName == row.Name && retirement.SourceRevision == row.Revision &&
            !retirement.CanConfirm && !retirement.ImpactConfirmed,
            "site retirement exact RTL source and unapproved confirmation");
        ExecuteBoundButton(retireView, retirement.PreviewCommand);
        await WaitForAsync(() => !retirement.IsBusy);
        var preview = retirement.Preview;
        Require(preview is not null && preview.SiteId == row.SiteId && preview.Revision == row.Revision &&
            preview.SiteName == row.Name && preview.DestinationSiteId == "SITE-UNSPECIFIED" &&
            preview.DestinationSiteName == "غير محدد" && preview.ActiveCount == (populated ? 1 : 0) &&
            preview.Eligible == !populated && !retirement.CanConfirm,
            "site retirement canonical impact matches exact empty or same-day populated site");
        await WaitForAsync(() => FindVisible<CheckBox>(retireView, t =>
            System.Windows.Automation.AutomationProperties.GetName(t) ==
                "إقرار صريح بإيقاف الموقع ونقل أفراده إلى غير محدد") is not null);
        var consent = FindVisible<CheckBox>(retireView, t =>
            System.Windows.Automation.AutomationProperties.GetName(t) ==
                "إقرار صريح بإيقاف الموقع ونقل أفراده إلى غير محدد")!;
        Require(consent.IsChecked != true, "site retirement starts with unchecked consent");
        consent.SetCurrentValue(CheckBox.IsCheckedProperty, true);
        consent.GetBindingExpression(CheckBox.IsCheckedProperty)!.UpdateSource();
        if (populated)
        {
            Require(!retirement.ImpactConfirmed && !retirement.CanConfirm && !string.IsNullOrWhiteSpace(preview!.BlockReason),
                "site retirement same-day assignment blocks confirmation even with consent");
        }
        else
        {
            Require(retirement.ImpactConfirmed && retirement.CanConfirm,
                "site retirement eligible preview requires explicit bound consent");
            consent.SetCurrentValue(CheckBox.IsCheckedProperty, false);
            consent.GetBindingExpression(CheckBox.IsCheckedProperty)!.UpdateSource();
            Require(!retirement.CanConfirm && !retirement.ImpactConfirmed,
                "site retirement withdrawing consent revokes confirmation");
        }
        ExecuteBoundButton(retireView, retirement.CloseCommand);
        Require(!retirement.IsOpen && retirement.Preview is null && retirement.Receipt is null &&
            retirement.SourceSiteId == "" && !retirement.CanConfirm,
            "site retirement cancellation scrubs identity and approval");
        ExecuteBoundButton(view, catalog.CloseCommand);
        Require(!catalog.IsOpen && !catalog.RenameCommand.CanExecute(row) && !catalog.RetireCommand.CanExecute(row),
            "site cancelled catalogue rejects stale row");
        Require(await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM Sites;", definitions),
                ("SELECT COUNT(*) FROM SiteNameHistory;", history),
                ("SELECT COUNT(*) FROM AuditEvents;", audits),
                ("SELECT COUNT(*) FROM PersonAssignments;", assignments),
                ("SELECT COUNT(*) FROM AttendanceRecords;", records),
                ("SELECT COUNT(*) FROM Sites WHERE VisibleName='موقع الاختبار الثاني' AND ActiveFlag=1 AND RowVersion=1;", 1)),
            "site rename and retirement reviews preserve canonical definitions history assignments attendance and audits");
    }

    private static async Task ProbeCrossSiteGroupAsync(ContentControl presenter, NativeShellViewModel vm,
        AlTamamDbContext db, string outputFolder)
    {
        TraceStage("cross-site group fixture and acceptance");
        const string secondSiteName = "موقع الاختبار الثاني";
        await RecordProbeOperatorActionAsync(vm, "cross-site create site through canonical catalogue");
        var admin = vm.Administration;
        Require(ReferenceEquals(presenter.Content, admin) && admin.IsDataConnected &&
            !admin.IsLoading && admin.Rows.Count == 3 &&
            !admin.SiteOptions.Any(option => option.Name == secondSiteName),
            "cross-site begins with previously loaded original catalogue");
        ExecuteBoundButton(presenter, admin.OpenSiteCatalogCommand);
        var catalog = admin.SiteCatalog;
        await WaitForAsync(() => catalog.IsOpen && !catalog.IsBusy && catalog.CanRead &&
            FindVisible<NativeSiteCatalogView>(presenter, _ => true) is not null);
        var siteView = FindVisible<NativeSiteCatalogView>(presenter, _ => true)!;
        var siteGrid = (DataGrid)siteView.FindName("SiteGrid");
        long siteCount = await CountAsync(db, "SELECT COUNT(*) FROM Sites;");
        long siteHistory = await CountAsync(db, "SELECT COUNT(*) FROM SiteNameHistory;");
        long siteAudits = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;");
        Require(siteView.FlowDirection == FlowDirection.RightToLeft && siteGrid is not null &&
            catalog.Sites.Count == siteCount, "site actual RTL catalogue contains canonical definitions");
        RequireGrid(siteGrid!, new[] { "اسم الموقع", "المعرف الثابت", "نشط", "الإصدار" }, 4, (int)siteCount);
        Require(siteGrid!.Items.Cast<object>().SequenceEqual(catalog.Sites.Cast<object>()),
            "site catalogue displays exact canonical rows");
        Require(!catalog.HasDraft && !catalog.CanConfirm &&
            !catalog.RenameCommand.CanExecute(null) && !catalog.RetireCommand.CanExecute(null),
            "site catalogue never implicitly approves a mutation");
        var protectedSite = catalog.Sites.Single(x => x.SiteId == "SITE-UNSPECIFIED");
        siteGrid.SetCurrentValue(System.Windows.Controls.Primitives.Selector.SelectedItemProperty, protectedSite);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Require(!catalog.RenameCommand.CanExecute(protectedSite) && !catalog.RetireCommand.CanExecute(protectedSite),
            "site protected unspecified identity denies rename and retirement");
        catalog.BeginRename(protectedSite);
        Require(!catalog.HasDraft && !catalog.CanConfirm && !catalog.Retirement.IsOpen,
            "site protected direct rename leaves no review");
        ExecuteBoundButton(presenter, catalog.CreateCommand);
        await WaitForAsync(() => catalog.IsCreating &&
            FindVisible<TextBox>(presenter, field => System.Windows.Automation.AutomationProperties.GetName(field) ==
                "اسم الموقع الجديد") is not null);
        EnterText(presenter, "اسم الموقع الجديد", "م");
        Require(!catalog.CanReview && !catalog.CanConfirm, "site short name denied");
        EnterText(presenter, "اسم الموقع الجديد", "غير محدد");
        Require(!catalog.CanReview && !catalog.CanConfirm, "site reserved name denied");
        EnterText(presenter, "اسم الموقع الجديد", "موقع مراجعة دون حفظ");
        Require(catalog.CanReview && !catalog.CanConfirm, "site valid draft requires review");
        ExecuteBoundButton(presenter, catalog.ReviewCommand);
        Require(catalog.IsReviewing && catalog.CanConfirm, "site reviewed draft permits explicit confirmation");
        EnterText(presenter, "اسم الموقع الجديد", secondSiteName);
        Require(!catalog.IsReviewing && !catalog.CanConfirm, "site changed name revokes review");
        ExecuteBoundButton(presenter, catalog.CancelDraftCommand);
        Require(!catalog.HasDraft && catalog.DraftName == "" && !catalog.CanConfirm &&
            await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM Sites;", siteCount),
                ("SELECT COUNT(*) FROM SiteNameHistory;", siteHistory),
                ("SELECT COUNT(*) FROM AuditEvents;", siteAudits)),
            "site cancelled review preserves definitions history and audit");
        ExecuteBoundButton(presenter, catalog.CreateCommand);
        await WaitForAsync(() => catalog.IsCreating && FindVisible<TextBox>(presenter, field =>
            System.Windows.Automation.AutomationProperties.GetName(field) == "اسم الموقع الجديد") is not null);
        EnterText(presenter, "اسم الموقع الجديد", secondSiteName);
        ExecuteBoundButton(presenter, catalog.ReviewCommand);
        Require(catalog.IsReviewing && catalog.CanConfirm &&
            await CountAsync(db, "SELECT COUNT(*) FROM Sites WHERE VisibleName='موقع الاختبار الثاني';") == 0,
            "cross-site catalogue review creates no site before confirmation");
        ExecuteBoundButton(presenter, catalog.ConfirmCommand);
        await WaitForAsync(() => !catalog.IsBusy);
        Require(catalog.Receipt is { Revision: 1 } && catalog.Receipt.Name == secondSiteName &&
            !catalog.HasUnverifiedCommit,
            "cross-site canonical site creation receipt verified: " + catalog.Error);
        string secondSite = catalog.Receipt!.SiteId;
        Require(await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM Sites WHERE VisibleName='موقع الاختبار الثاني' AND ActiveFlag=1;", 1),
                ("SELECT COUNT(*) FROM SiteNameHistory h JOIN Sites s ON h.SiteId=s.SiteId WHERE s.VisibleName='موقع الاختبار الثاني' AND h.VisibleNameSnapshot=s.VisibleName AND h.ValidToLocalDate IS NULL;", 1)),
            "cross-site site and historical name independently verified");
        ExecuteBoundButton(presenter, catalog.CloseCommand);
        await WaitForAsync(() => !catalog.IsOpen && admin.IsDataConnected && !admin.IsLoading &&
            admin.Rows.Count == 3 && admin.SiteOptions.Any(option => option.SiteId == secondSite && option.Name == secondSiteName) &&
            FindVisible<Button>(presenter, b => ReferenceEquals(b.Command, admin.OpenCreateCommand)) is not null);
        Require(admin.SiteOptions.Count(option => option.SiteId == secondSite) == 1,
            "cross-site committed catalogue refresh exposes new exact site identity in same session");
        Require(!catalog.IsOpen && !catalog.HasDraft && !catalog.CanConfirm && catalog.Sites.Count == 0 &&
            !catalog.RenameCommand.CanExecute(protectedSite),
            "site closed catalogue scrubs review and rejects stale identity");
        Console.WriteLine("NATIVE SITE CATALOGUE REVIEW ACCEPTANCE PASS");
        await RecordProbeOperatorActionAsync(vm, "site rename and empty retirement review");
        await ProbeSiteRenameRetirementReviewAsync(presenter, admin, db, secondSite, secondSiteName, false);
        await RecordProbeOperatorActionAsync(vm, "cross-site create fourth person");
        ExecuteBoundButton(presenter, admin.OpenCreateCommand);
        var mutation = admin.Mutation;
        await WaitForAsync(() => mutation.IsOpen && mutation.IsCreate &&
            FindVisible<ComboBox>(presenter, c => System.Windows.Automation.AutomationProperties.GetName(c) ==
                "الموقع المصرح به لإضافة الفرد") is not null);
        var site = FindVisible<ComboBox>(presenter, c =>
            System.Windows.Automation.AutomationProperties.GetName(c) == "الموقع المصرح به لإضافة الفرد")!;
        Require(mutation.SiteOptions.Any(option => option.SiteId == secondSite) && site.IsEnabled,
            "cross-site fixture uses authorized second site: catalogue option=" +
            mutation.SiteOptions.Any(option => option.SiteId == secondSite) + ", control enabled=" + site.IsEnabled);
        EnterText(presenter, "اسم الفرد الكامل", "فرد جماعي اختباري رابع");
        EnterText(presenter, "الرقم العسكري الثابت", "923454");
        site.SetCurrentValue(System.Windows.Controls.Primitives.Selector.SelectedValueProperty, secondSite);
        site.GetBindingExpression(System.Windows.Controls.Primitives.Selector.SelectedValueProperty)!.UpdateSource();
        Require(mutation.FormSiteId == secondSite, "cross-site creation binds exact site identity");
        ExecuteBoundButton(presenter, mutation.PreviewCommand);
        await WaitForAsync(() => !mutation.IsBusy);
        Require(mutation.HasPreview && mutation.CanConfirm, "cross-site canonical person preview");
        ExecuteBoundButton(presenter, mutation.ConfirmCommand);
        await WaitForAsync(() => !mutation.IsBusy);
        Require(mutation.HasReceipt && !mutation.HasUnverifiedCommit, "cross-site canonical person receipt");
        ExecuteBoundButton(presenter, mutation.CloseCommand);
        await WaitForAsync(() => !mutation.IsOpen && admin.IsDataConnected && !admin.IsLoading && admin.Rows.Count == 4);
        Require(await CountAsync(db, "SELECT COUNT(*) FROM PersonAssignments a JOIN Persons p ON p.PersonId=a.PersonId WHERE p.CurrentServiceNumberA='923454' AND a.SiteId=(SELECT SiteId FROM Sites WHERE VisibleName='موقع الاختبار الثاني' AND ActiveFlag=1) AND a.ValidToLocalDate IS NULL;") == 1,
            "cross-site fixture verifies durable second-site assignment");
        await RecordProbeOperatorActionAsync(vm, "site retirement same-day assignment guard");
        await ProbeSiteRenameRetirementReviewAsync(presenter, admin, db, secondSite, secondSiteName, true);
        Console.WriteLine("NATIVE SITE RENAME RETIREMENT REVIEW ACCEPTANCE PASS");
        await RecordProbeOperatorActionAsync(vm, "cross-site prepare fourth person");
        vm.NavigateCommand.Execute(NativeScreen.DailyAttendance);
        var daily = vm.DailyAttendance;
        await WaitForAsync(() => daily.IsDataConnected && !daily.IsLoading && daily.Rows.Count == 4 &&
            FindVisual<NativeDailyAttendanceView>(presenter) is { IsLoaded: true, IsVisible: true });
        var grid = (DataGrid)FindVisual<NativeDailyAttendanceView>(presenter)!.FindName("DailyGrid");
        var fourth = daily.Rows.Single(row => row.ServiceNumberA == "923454");
        Require(fourth.IsUnprepared, "cross-site fourth person starts unprepared");
        grid.UnselectAll();
        grid.SelectedItems.Add(fourth);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        ExecuteBoundButton(presenter, daily.ReviewSelectedCommand);
        var review = daily.Review;
        await WaitForAsync(() => review.IsOpen && !review.IsBusy);
        Require(review.IsInitial && review.SelectedCount == 1, "cross-site single-person initial review");
        ChooseAttendanceStatus(presenter, review, "STS-ABSENT");
        ExecuteBoundButton(presenter, review.PreviewCommand);
        await WaitForAsync(() => !review.IsBusy);
        Require(review.HasPreview && review.PreviewPersons.Count == 1 &&
            review.PreviewPersons[0].PersonId == fourth.PersonId, "cross-site preview selects only fourth person");
        ExecuteBoundButton(presenter, review.ConfirmCommand);
        await WaitForAsync(() => !review.IsBusy);
        Require(review.IsCompleted && !review.HasUnverifiedCommit && review.CommittedCount == 1,
            "cross-site second-site attendance committed canonically");
        ExecuteBoundButton(presenter, review.CancelCommand);
        await WaitForAsync(() => !review.IsOpen && daily.IsDataConnected && !daily.IsLoading && daily.Rows.Count == 4);
        Require(await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM AttendanceRecords WHERE SiteIdAtEffectiveDate=(SELECT SiteId FROM Sites WHERE VisibleName='موقع الاختبار الثاني' AND ActiveFlag=1) AND StatusId='STS-ABSENT' AND RevisionNumber=1;", 1),
                ("SELECT COUNT(*) FROM AttendanceRecords WHERE SiteIdAtEffectiveDate='SITE-UNSPECIFIED' AND StatusId='STS-ABSENT' AND RevisionNumber=2;", 2),
                ("SELECT COUNT(*) FROM AttendanceRecords;", 3),
                ("SELECT COUNT(*) FROM AttendanceRevisions;", 2)),
            "cross-site saved records prove two populated historical sites");
        await RecordProbeOperatorActionAsync(vm, "cross-site dashboard isolation");
        vm.NavigateCommand.Execute(NativeScreen.Dashboard);
        var crossDashboard = vm.Dashboard;
        await WaitForAsync(() => ReferenceEquals(presenter.Content, crossDashboard) &&
            crossDashboard.IsDataConnected && !crossDashboard.IsLoading &&
            crossDashboard.TotalForce == 4 && crossDashboard.Rows.Count == 4 &&
            FindVisual<NativeDashboardView>(presenter) is { IsLoaded: true, IsVisible: true });
        var crossDashboardView = FindVisual<NativeDashboardView>(presenter)!;
        var crossDashboardGrid = (DataGrid)crossDashboardView.FindName("PersonnelGrid");
        var crossSitePicker = (ComboBox)crossDashboardView.FindName("SiteFilter");
        Require(crossSitePicker.IsLoaded && crossSitePicker.IsVisible && crossSitePicker.IsEnabled &&
            crossDashboard.SiteOptions.Any(x => x.SiteId == secondSite) &&
            crossDashboard.SiteOptions.Any(x => x.SiteId == "SITE-UNSPECIFIED"),
            "cross-site dashboard offers both durable sites");
        long dashboardAuditsBefore = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;");

        async Task VerifyCrossDashboardSiteAsync(string selectedSite, string[] expectedNumbers, long absentCount)
        {
            await RecordProbeOperatorActionAsync(vm, "cross-site dashboard select " + selectedSite);
            crossSitePicker.SetCurrentValue(ComboBox.IsDropDownOpenProperty, true);
            try
            {
                Require(crossSitePicker.IsDropDownOpen, "cross-site dashboard dropdown opened");
                crossSitePicker.SetCurrentValue(System.Windows.Controls.Primitives.Selector.SelectedValueProperty, selectedSite);
            }
            finally { crossSitePicker.SetCurrentValue(ComboBox.IsDropDownOpenProperty, false); }
            await WaitForAsync(() => crossDashboard.IsDataConnected && !crossDashboard.IsLoading &&
                crossDashboard.SelectedSiteId == selectedSite && Equals(crossSitePicker.SelectedValue, selectedSite) &&
                crossDashboard.Rows.Count == expectedNumbers.Length && crossDashboardGrid.Items.Count == expectedNumbers.Length);
            RequireGrid(crossDashboardGrid, new[] { "الرقم", "الرقم (ع)", "الاسم", "الموقع", "الحالة" },
                5 + crossDashboard.CustomColumns.Count, expectedNumbers.Length);
            Require(crossDashboard.TotalForce == expectedNumbers.Length && crossDashboard.TotalRows == expectedNumbers.Length &&
                crossDashboard.Page == 1 && crossDashboard.Counters.Single(x => x.StatusId == "STS-ABSENT").Count == absentCount &&
                crossDashboard.Counters.Single(x => x.StatusId == "STS-PRESENT").Count == 0,
                "cross-site dashboard force and counters scoped to selected site");
            Require(expectedNumbers.OrderBy(x => x, StringComparer.Ordinal).SequenceEqual(
                crossDashboardGrid.Items.Cast<NativeDashboardRow>().Select(x => x.ServiceNumberA).OrderBy(x => x, StringComparer.Ordinal)),
                "cross-site dashboard exact membership excludes other site");
        }

        await VerifyCrossDashboardSiteAsync(secondSite, new[] { "923454" }, 1);
        await VerifyCrossDashboardSiteAsync("SITE-UNSPECIFIED", new[] { "923451", "923452", "923453" }, 2);
        await VerifyCrossDashboardSiteAsync("", new[] { "923451", "923452", "923453", "923454" }, 3);
        Require(await CountsMatchAsync(db,
            ("SELECT COUNT(*) FROM Persons;", 4),
            ("SELECT COUNT(*) FROM AttendanceRecords;", 3),
            ("SELECT COUNT(*) FROM AttendanceRevisions;", 2),
            ("SELECT COUNT(*) FROM AuditEvents;", dashboardAuditsBefore)),
            "cross-site dashboard reads preserve durable records");
        Console.WriteLine("NATIVE DASHBOARD MULTISITE ACCEPTANCE PASS");
        await RecordProbeOperatorActionAsync(vm, "cross-site group report");
        vm.NavigateCommand.Execute(NativeScreen.Administration);
        await WaitForAsync(() => ReferenceEquals(presenter.Content, admin) && admin.IsDataConnected &&
            !admin.IsLoading && admin.Rows.Count == 4 &&
            FindVisible<Button>(presenter, b => ReferenceEquals(b.Command, admin.OpenGroupReportCommand)) is not null);
        ExecuteBoundButton(presenter, admin.OpenGroupReportCommand);
        var group = admin.GroupReport;
        var excel = group.Excel;
        await WaitForAsync(() => group.IsOpen && !group.IsLoading &&
            FindVisible<NativePersonnelGroupReportView>(presenter, _ => true) is not null);
        var picker = (ListBox)FindVisible<NativePersonnelGroupReportView>(presenter, _ => true)!.FindName("GroupPeopleSelector");
        var chosen = group.CandidateRows.Where(row => row.ServiceNumberA == "923451" || row.ServiceNumberA == "923454").ToArray();
        Require(chosen.Length == 2, "cross-site group contains one person per populated site");
        foreach (var row in chosen) picker.SelectedItems.Add(row);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        ExecuteBoundButton(presenter, group.AddPageSelectionCommand);
        var ids = chosen.Select(row => row.PersonId).ToHashSet(StringComparer.Ordinal);
        ExecuteBoundButton(presenter, group.RunCommand);
        await WaitForAsync(() => !group.IsLoading);
        Require(group.Report is { PersonCount: 2, AttendanceTotal: 2, MovementTotal: 0 } &&
            ids.SetEquals(group.Report.PersonIds) &&
            group.Report.Persons.All(row => row.AttendanceTotal == 1) &&
            group.SiteFilterOptions.Any(option => option.Id == secondSite) &&
            group.SiteFilterOptions.Any(option => option.Id == "SITE-UNSPECIFIED"),
            "cross-site unfiltered report reconciles both sites and excludes other persons: " + group.ErrorMessage);
        string folder = Path.Combine(outputFolder, "individual");
        var prior = Directory.GetFiles(folder).ToDictionary(path => path,
            path => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))), StringComparer.OrdinalIgnoreCase);
        long audits = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;");
        var filter = FindVisible<ComboBox>(presenter, c =>
            System.Windows.Automation.AutomationProperties.GetName(c) == "مرشح الموقع التاريخي للمجموعة")!;
        foreach (string siteId in new[] { "SITE-UNSPECIFIED", secondSite })
        {
            filter.SetCurrentValue(System.Windows.Controls.Primitives.Selector.SelectedValueProperty, siteId);
            filter.GetBindingExpression(System.Windows.Controls.Primitives.Selector.SelectedValueProperty)!.UpdateSource();
            Require(group.SiteIdDraft == siteId && group.Report is null && excel.Preview is null &&
                !excel.ConfirmCommand.CanExecute(null) && !excel.OpenPreviewCommand.CanExecute(null),
                "cross-site switching filter invalidates previous report and Excel approval");
            ExecuteBoundButton(presenter, group.RunCommand);
            await WaitForAsync(() => !group.IsLoading);
            string included = siteId == secondSite ? "923454" : "923451";
            string excluded = siteId == secondSite ? "923451" : "923454";
            Require(group.Report is { PersonCount: 2, AttendanceTotal: 1, MovementTotal: 0 } &&
                group.Report.SiteId == siteId && ids.SetEquals(group.Report.PersonIds) &&
                group.Report.Persons.Single(row => row.ServiceNumberA == included).AttendanceTotal == 1 &&
                group.Report.Persons.Single(row => row.ServiceNumberA == excluded).AttendanceTotal == 0 &&
                group.Report.StatusTotals.Sum(row => row.Count) == 1 &&
                group.Report.DailyStatuses.Sum(row => row.Count) == 1,
                "cross-site each filter excludes the other populated site without removing group members: " + group.ErrorMessage);
            ExecuteBoundButton(presenter, excel.OpenPreviewCommand);
            await WaitForAsync(() => !excel.IsBusy);
            Require(excel.Preview is { PersonCount: 2, AttendanceTotal: 1, MovementTotal: 0 } &&
                excel.Preview.SiteId == siteId && ids.SetEquals(excel.Preview.PersonIds) && excel.CanConfirm &&
                Directory.GetFiles(folder).Length == prior.Count,
                "cross-site Excel preview binds each selected site without writing");
        }
        ExecuteBoundButton(presenter, excel.CloseCommand);
        ExecuteBoundButton(presenter, group.CloseCommand);
        Require(!group.IsOpen && group.SelectedCount == 0 && group.Report is null &&
            !excel.IsOpen && excel.Preview is null && excel.Receipt is null &&
            Directory.GetFiles(folder).Length == prior.Count &&
            prior.All(pair => File.Exists(pair.Key) &&
                Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(pair.Key))) == pair.Value) &&
            await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM AttendanceRecords;", 3),
                ("SELECT COUNT(*) FROM AttendanceRevisions;", 2),
                ("SELECT COUNT(*) FROM AuditEvents;", audits)),
            "cross-site reads and previews preserve durable records audits and prior files");
        Console.WriteLine("NATIVE PROBE CHECKPOINT: populated cross-site group exclusion and Excel previews verified");
    }

    private static async Task ProbeGroupMovementAsync(ContentControl presenter, NativeShellViewModel vm,
        AlTamamDbContext db, string outputFolder)
    {
        TraceStage("populated group movement acceptance");
        var admin = vm.Administration;
        string secondSite = admin.SiteOptions.Single(option => option.Name == "موقع الاختبار الثاني").SiteId;
        const string originalSite = "SITE-UNSPECIFIED";
        await RecordProbeOperatorActionAsync(vm, "select explicit movement source site");
        // All-sites directory is the preceding cross-site fixture's current view.
        Require(admin.SelectedSiteId == "" && admin.IsDataConnected && !admin.IsLoading,
            "transfer entry starts with all sites and a loaded canonical directory");
        var allSitesRow = admin.Rows.Single(person => person.ServiceNumberA == "923453");
        var allSitesGrid = (DataGrid)FindVisual<NativePersonnelDirectoryView>(presenter)!.FindName("PersonnelGrid");
        allSitesGrid.SelectedItem = allSitesRow;
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Require(!admin.OpenInternalTransferCommand.CanExecute(allSitesRow) &&
            !admin.OpenExternalTransferCommand.CanExecute(allSitesRow) &&
            FindVisible<Button>(presenter, b => ReferenceEquals(b.Command, admin.OpenInternalTransferCommand)) is { IsEnabled: false } &&
            FindVisible<Button>(presenter, b => ReferenceEquals(b.Command, admin.OpenExternalTransferCommand)) is { IsEnabled: false },
            "transfer entry all-sites selection disables both actual transfer buttons");
        admin.OpenInternalTransferCommand.Execute(allSitesRow);
        admin.OpenExternalTransferCommand.Execute(allSitesRow);
        Require(!admin.Movement.IsOpen, "transfer entry direct all-sites commands cannot open a review");
        // The directory command only permits a transfer from an explicit site scope.
        await admin.SelectSiteAsync(originalSite);
        await WaitForAsync(() => admin.IsDataConnected && !admin.IsLoading &&
            admin.SelectedSiteId == originalSite && admin.Rows.Count == 3 &&
            FindVisual<NativePersonnelDirectoryView>(presenter) is { IsLoaded: true, IsVisible: true });
        var row = admin.Rows.Single(person => person.ServiceNumberA == "923453");
        var grid = (DataGrid)FindVisual<NativePersonnelDirectoryView>(presenter)!.FindName("PersonnelGrid");
        grid.SelectedItem = row;
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Require(admin.OpenInternalTransferCommand.CanExecute(row) &&
            await CountAsync(db, "SELECT COUNT(*) FROM PersonnelMovements;") == 0,
            "movement fixture starts from explicit authorized source and no prior movements");
        ExecuteBoundButton(presenter, admin.OpenInternalTransferCommand);
        var movement = admin.Movement;
        await WaitForAsync(() => movement.IsOpen && movement.IsInternal &&
            FindVisible<ComboBox>(presenter, c => System.Windows.Automation.AutomationProperties.GetName(c) ==
                "اختيار الموقع الداخلي المستهدف") is not null);
        var target = FindVisible<ComboBox>(presenter, c =>
            System.Windows.Automation.AutomationProperties.GetName(c) == "اختيار الموقع الداخلي المستهدف")!;
        Require(target.IsEnabled && movement.SiteOptions.Any(option => option.SiteId == secondSite),
            "movement destination is a distinct canonical site");
        Require(FindVisible<NativePersonnelTransferView>(presenter, _ => true) is { FlowDirection: FlowDirection.RightToLeft } &&
            movement.SelectedPersonName == row.Name && movement.SelectedPersonNumber == row.ServiceNumberA &&
            movement.SourceSiteName == row.SiteName && movement.SiteOptions.All(option => option.SiteId != originalSite) &&
            !movement.CanPreview && !movement.CanConfirm &&
            FindVisible<Button>(presenter, b => ReferenceEquals(b.Command, movement.ConfirmCommand)) is { IsEnabled: false },
            "internal transfer RTL review shows exact identity and excludes source destination");
        movement.FormDestinationSiteId = originalSite;
        Require(!movement.CanPreview && !movement.CanConfirm, "internal transfer rejects direct same-source destination");
        movement.FormDestinationSiteId = "SITE-NOT-IN-CATALOGUE";
        Require(!movement.CanPreview && !movement.CanConfirm, "internal transfer rejects unknown destination");
        movement.FormDestinationSiteId = "";
        target.SetCurrentValue(System.Windows.Controls.Primitives.Selector.SelectedValueProperty, secondSite);
        target.GetBindingExpression(System.Windows.Controls.Primitives.Selector.SelectedValueProperty)!.UpdateSource();
        Require(movement.FormDestinationSiteId == secondSite && !movement.ConfirmCommand.CanExecute(null),
            "movement bound destination requires explicit preview");
        ExecuteBoundButton(presenter, movement.PreviewCommand);
        await WaitForAsync(() => !movement.IsBusy);
        Require(movement.Preview is { } preview && movement.CanConfirm &&
            preview.Draft.PersonId == row.PersonId && preview.Draft.SourceSiteId == originalSite &&
            preview.Draft.DestinationSiteId == secondSite && !preview.Draft.IsExternal &&
            await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM PersonnelMovements;", 0),
                ("SELECT COUNT(*) FROM AttendanceRecords;", 3)),
            "movement canonical preview verifies exact person and sites without writing: " + movement.Error);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Require(FindVisible<Button>(presenter, b => ReferenceEquals(b.Command, movement.ConfirmCommand)) is { IsEnabled: true },
            "internal transfer real confirmation enabled only after canonical preview");
        ExecuteBoundButton(presenter, movement.ConfirmCommand);
        await WaitForAsync(() => !movement.IsBusy);
        Require(movement.Receipt is { Count: 1, IsExternal: false } &&
            !movement.HasUnverifiedCommit && !movement.ConfirmCommand.CanExecute(null),
            "movement canonical internal transfer receipt is single-use: " + movement.Error);
        string movementDate = movement.Receipt!.BusinessDate;
        ExecuteBoundButton(presenter, movement.CloseCommand);
        await WaitForAsync(() => !movement.IsOpen && admin.IsDataConnected && !admin.IsLoading &&
            admin.Rows.Count == 2 && admin.Rows.All(person => person.PersonId != row.PersonId));
        Require(await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM PersonnelMovements m JOIN Persons p ON p.PersonId=m.PersonId WHERE p.CurrentServiceNumberA='923453' AND m.MovementType=1 AND m.SourceSiteId='SITE-UNSPECIFIED' AND m.DestinationSiteId=(SELECT SiteId FROM Sites WHERE VisibleName='موقع الاختبار الثاني' AND ActiveFlag=1);", 1),
                ("SELECT COUNT(*) FROM PersonnelMovements;", 1),
                ("SELECT COUNT(*) FROM PersonAssignments a JOIN Persons p ON p.PersonId=a.PersonId WHERE p.CurrentServiceNumberA='923453' AND a.ValidToLocalDate IS NULL AND a.SiteId=(SELECT SiteId FROM Sites WHERE VisibleName='موقع الاختبار الثاني' AND ActiveFlag=1);", 1),
                ("SELECT COUNT(*) FROM AttendanceRecords WHERE SiteIdAtEffectiveDate='SITE-UNSPECIFIED' AND StatusId='STS-ABSENT' AND RevisionNumber=2;", 2),
                ("SELECT COUNT(*) FROM AttendanceRecords;", 3),
                ("SELECT COUNT(*) FROM AttendanceRevisions;", 2)),
            "movement independent SQLCipher readback preserves attendance and confirms new assignment");
        Require(!movement.IsOpen && movement.Preview is null && movement.Receipt is null &&
            movement.SelectedPersonName == "" && movement.SelectedPersonNumber == "" &&
            movement.SourceSiteName == "" && movement.FormDestinationSiteId == "" &&
            !movement.CanConfirm && !admin.OpenInternalTransferCommand.CanExecute(row) &&
            !admin.OpenExternalTransferCommand.CanExecute(row),
            "internal transfer close scrubs review and rejects obsolete row");
        Console.WriteLine("NATIVE SINGLE INTERNAL TRANSFER ENTRY ACCEPTANCE PASS");
        await RecordProbeOperatorActionAsync(vm, "group report after canonical internal transfer");
        await admin.SelectSiteAsync("");
        await WaitForAsync(() => admin.IsDataConnected && !admin.IsLoading && admin.Rows.Count == 4);
        ExecuteBoundButton(presenter, admin.OpenGroupReportCommand);
        var group = admin.GroupReport;
        var excel = group.Excel;
        await WaitForAsync(() => group.IsOpen && !group.IsLoading &&
            FindVisible<NativePersonnelGroupReportView>(presenter, _ => true) is not null);
        var picker = (ListBox)FindVisible<NativePersonnelGroupReportView>(presenter, _ => true)!.FindName("GroupPeopleSelector");
        var chosen = group.CandidateRows.Where(person => person.ServiceNumberA == "923451" || person.ServiceNumberA == "923453").ToArray();
        Require(chosen.Length == 2, "movement report selects moved person and unrelated prepared person");
        foreach (var person in chosen) picker.SelectedItems.Add(person);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        ExecuteBoundButton(presenter, group.AddPageSelectionCommand);
        var ids = chosen.Select(person => person.PersonId).ToHashSet(StringComparer.Ordinal);
        ExecuteBoundButton(presenter, group.RunCommand);
        await WaitForAsync(() => !group.IsLoading);
        Require(group.Report is { PersonCount: 2, AttendanceTotal: 1, MovementTotal: 1, MovementType: 0 } &&
            ids.SetEquals(group.Report.PersonIds) &&
            group.Report.Persons.Single(person => person.PersonId == row.PersonId).MovementTotal == 1 &&
            group.Report.Persons.Single(person => person.ServiceNumberA == "923451").MovementTotal == 0,
            "movement unfiltered report reconciles actual transfer and distinct attendance: " + group.ErrorMessage);
        string folder = Path.Combine(outputFolder, "individual");
        var prior = Directory.GetFiles(folder).ToDictionary(path => path,
            path => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))), StringComparer.OrdinalIgnoreCase);
        long audits = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;");
        var filter = FindVisible<ComboBox>(presenter, c =>
            System.Windows.Automation.AutomationProperties.GetName(c) == "تصفية حركات التقرير الجماعي")!;
        foreach (int movementType in new[] { 1, 2, 0 })
        {
            filter.SetCurrentValue(System.Windows.Controls.Primitives.Selector.SelectedValueProperty, movementType);
            filter.GetBindingExpression(System.Windows.Controls.Primitives.Selector.SelectedValueProperty)!.UpdateSource();
            Require(group.MovementTypeDraft == movementType && group.Report is null &&
                excel.Preview is null && !excel.ConfirmCommand.CanExecute(null) &&
                !excel.OpenPreviewCommand.CanExecute(null),
                "movement populated type change revokes stale report and Excel review");
            ExecuteBoundButton(presenter, group.RunCommand);
            await WaitForAsync(() => !group.IsLoading);
            long expected = movementType == 2 ? 0 : 1;
            Require(group.Report is { PersonCount: 2, AttendanceTotal: 1 } &&
                group.Report.MovementType == movementType && group.Report.MovementTotal == expected &&
                ids.SetEquals(group.Report.PersonIds) &&
                group.Report.Persons.Single(person => person.PersonId == row.PersonId).MovementTotal == expected &&
                group.Report.Persons.Single(person => person.ServiceNumberA == "923451").MovementTotal == 0,
                "movement populated internal and absent external filters reconcile exact selected identities: " + group.ErrorMessage);
            ExecuteBoundButton(presenter, excel.OpenPreviewCommand);
            await WaitForAsync(() => !excel.IsBusy);
            Require(excel.Preview is { PersonCount: 2, AttendanceTotal: 1 } &&
                excel.Preview.MovementType == movementType && excel.Preview.MovementTotal == expected &&
                ids.SetEquals(excel.Preview.PersonIds) && excel.CanConfirm &&
                Directory.GetFiles(folder).Length == prior.Count,
                "movement Excel preview matches positive and zero filtered movement totals without publication");
        }
        // Keep the actual movement date as an independent durable receipt check.
        Require(DateOnly.TryParseExact(movementDate, "yyyy-MM-dd", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out _), "movement receipt has canonical business date");
        ExecuteBoundButton(presenter, excel.CloseCommand);
        ExecuteBoundButton(presenter, group.CloseCommand);
        Require(!group.IsOpen && group.SelectedCount == 0 && group.Report is null &&
            !excel.IsOpen && excel.Preview is null && excel.Receipt is null &&
            Directory.GetFiles(folder).Length == prior.Count &&
            prior.All(pair => File.Exists(pair.Key) &&
                Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(pair.Key))) == pair.Value) &&
            await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM PersonnelMovements;", 1),
                ("SELECT COUNT(*) FROM AttendanceRecords;", 3),
                ("SELECT COUNT(*) FROM AttendanceRevisions;", 2),
                ("SELECT COUNT(*) FROM AuditEvents;", audits)),
            "movement report and previews preserve durable movement attendance audit and prior files");
        Console.WriteLine("NATIVE PROBE CHECKPOINT: populated internal movement report and Excel type filters verified");
    }

    private static async Task ProbeGroupExternalMovementAsync(ContentControl presenter, NativeShellViewModel vm,
        AlTamamDbContext db, string outputFolder)
    {
        TraceStage("populated external group movement acceptance");
        var admin = vm.Administration;
        const string originalSite = "SITE-UNSPECIFIED";
        const string destination = "جهة النقل الخارجية الاختبارية";
        await RecordProbeOperatorActionAsync(vm, "select explicit external movement source");
        await admin.SelectSiteAsync(originalSite);
        await WaitForAsync(() => admin.IsDataConnected && !admin.IsLoading &&
            admin.SelectedSiteId == originalSite && admin.Rows.Count == 2);
        var row = admin.Rows.Single(person => person.ServiceNumberA == "923452");
        var grid = (DataGrid)FindVisual<NativePersonnelDirectoryView>(presenter)!.FindName("PersonnelGrid");
        grid.SelectedItem = row;
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Require(admin.OpenExternalTransferCommand.CanExecute(row) &&
            await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM PersonnelMovements WHERE MovementType=1;", 1),
                ("SELECT COUNT(*) FROM PersonnelMovements WHERE MovementType=2;", 0)),
            "external movement fixture retains prior internal movement and explicit source");
        ExecuteBoundButton(presenter, admin.OpenExternalTransferCommand);
        var movement = admin.Movement;
        await WaitForAsync(() => movement.IsOpen && movement.IsExternal &&
            FindVisible<TextBox>(presenter, field => System.Windows.Automation.AutomationProperties.GetName(field) ==
                "جهة النقل الخارجية") is not null);
        Require(FindVisible<NativePersonnelTransferView>(presenter, _ => true) is { FlowDirection: FlowDirection.RightToLeft } &&
            movement.SelectedPersonName == row.Name && movement.SelectedPersonNumber == row.ServiceNumberA &&
            movement.SourceSiteName == row.SiteName &&
            FindVisible<ComboBox>(presenter, c => System.Windows.Automation.AutomationProperties.GetName(c) ==
                "اختيار الموقع الداخلي المستهدف") is null &&
            !movement.CanPreview && !movement.CanConfirm,
            "external transfer RTL review shows exact identity and hides internal selector");
        EnterText(presenter, "جهة النقل الخارجية", " ");
        Require(!movement.CanPreview && !movement.CanConfirm, "external transfer rejects blank destination");
        EnterText(presenter, "جهة النقل الخارجية", "أ");
        Require(!movement.CanPreview && !movement.CanConfirm, "external transfer rejects one-character destination");
        EnterText(presenter, "جهة النقل الخارجية", destination);
        Require(movement.FormExternalName == destination && !movement.ConfirmCommand.CanExecute(null),
            "external movement requires explicit review of destination");
        ExecuteBoundButton(presenter, movement.PreviewCommand);
        await WaitForAsync(() => !movement.IsBusy);
        Require(movement.Preview is { } preview && movement.CanConfirm &&
            preview.Draft.IsExternal && preview.Draft.PersonId == row.PersonId &&
            preview.Draft.SourceSiteId == originalSite && preview.DestinationName == destination &&
            await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM PersonnelMovements;", 1),
                ("SELECT COUNT(*) FROM AttendanceRecords;", 3)),
            "external movement preview verifies exact identity and destination without writing: " + movement.Error);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Require(FindVisible<Button>(presenter, b => ReferenceEquals(b.Command, movement.ConfirmCommand)) is { IsEnabled: true },
            "external transfer real confirmation enabled only after canonical preview");
        ExecuteBoundButton(presenter, movement.ConfirmCommand);
        await WaitForAsync(() => !movement.IsBusy);
        Require(movement.Receipt is { Count: 1, IsExternal: true } &&
            movement.Receipt.DestinationName == destination && !movement.HasUnverifiedCommit &&
            !movement.ConfirmCommand.CanExecute(null),
            "external movement receipt verifies one canonical transfer: " + movement.Error);
        string date = movement.Receipt!.BusinessDate;
        ExecuteBoundButton(presenter, movement.CloseCommand);
        await WaitForAsync(() => !movement.IsOpen && admin.IsDataConnected && !admin.IsLoading &&
            admin.Rows.Count == 1 && admin.Rows.All(person => person.PersonId != row.PersonId));
        Require(await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM PersonnelMovements m JOIN Persons p ON p.PersonId=m.PersonId WHERE p.CurrentServiceNumberA='923452' AND m.MovementType=2 AND m.SourceSiteId='SITE-UNSPECIFIED' AND m.DestinationSiteId IS NULL AND m.DestinationExternalName='جهة النقل الخارجية الاختبارية';", 1),
                ("SELECT COUNT(*) FROM Persons WHERE CurrentServiceNumberA='923452' AND ActiveFlag=0 AND OrganizationalStatus=2;", 1),
                ("SELECT COUNT(*) FROM PersonAssignments a JOIN Persons p ON p.PersonId=a.PersonId WHERE p.CurrentServiceNumberA='923452' AND a.ValidToLocalDate IS NULL;", 0),
                ("SELECT COUNT(*) FROM AttendanceRecords a JOIN Persons p ON p.PersonId=a.PersonId WHERE p.CurrentServiceNumberA='923452' AND a.SiteIdAtEffectiveDate='SITE-UNSPECIFIED' AND a.StatusId='STS-ABSENT' AND a.RevisionNumber=2;", 1),
                ("SELECT COUNT(*) FROM PersonnelMovements;", 2),
                ("SELECT COUNT(*) FROM AttendanceRecords;", 3),
                ("SELECT COUNT(*) FROM AttendanceRevisions;", 2)),
            "external movement durable readback proves inactive identity and preserved historical attendance");
        Require(!movement.IsOpen && movement.Preview is null && movement.Receipt is null &&
            movement.SelectedPersonName == "" && movement.SelectedPersonNumber == "" &&
            movement.SourceSiteName == "" && movement.FormExternalName == "" &&
            !movement.CanConfirm && !admin.OpenInternalTransferCommand.CanExecute(row) &&
            !admin.OpenExternalTransferCommand.CanExecute(row),
            "external transfer close scrubs review and rejects obsolete row");
        Console.WriteLine("NATIVE SINGLE EXTERNAL TRANSFER ENTRY ACCEPTANCE PASS");

        // Reuse the canonically transferred person; a same-day historical
        // attendance row may still appear in the temporal dashboard roster.
        // The standalone search must not change that roster or its totals.
        await RecordProbeOperatorActionAsync(vm, "unified lookup externally transferred person");
        Require(await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM Persons WHERE CurrentServiceNumberA='923452' AND ActiveFlag=0 AND OrganizationalStatus=2;", 1),
                ("SELECT COUNT(*) FROM PersonAssignments a JOIN Persons p ON p.PersonId=a.PersonId WHERE p.CurrentServiceNumberA='923452' AND a.ValidToLocalDate IS NULL;", 0)),
            "external lookup begins with durable inactive identity and closed assignment");
        vm.NavigateCommand.Execute(NativeScreen.Dashboard);
        var externalDashboard = vm.Dashboard;
        await WaitForAsync(() => ReferenceEquals(presenter.Content, externalDashboard) &&
            externalDashboard.IsDataConnected && !externalDashboard.IsLoading &&
            FindVisual<NativeDashboardView>(presenter) is { IsLoaded: true, IsVisible: true });
        var externalView = FindVisual<NativeDashboardView>(presenter)!;
        var externalRosterIds = externalDashboard.Rows.Select(x => x.PersonId).ToArray();
        long externalForce = externalDashboard.TotalForce;
        long externalTotal = externalDashboard.TotalRows;
        long externalAudits = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;");
        var externalLookup = externalDashboard.PersonLookup;
        ExecuteBoundButton(externalView, externalLookup.OpenCommand);
        await WaitForAsync(() => externalLookup.IsOpen &&
            FindVisible<TextBox>(externalView, t =>
                System.Windows.Automation.AutomationProperties.GetName(t) ==
                    "البحث الموحد بالاسم أو الرقم (ع)") is not null);
        EnterText(externalView, "البحث الموحد بالاسم أو الرقم (ع)", "923452");
        ExecuteBoundButton(externalView, externalLookup.SearchCommand);
        await WaitForAsync(() => !externalLookup.IsBusy);
        Require(externalLookup.Rows.Count == 1 &&
            externalLookup.Rows[0] is { OrganizationalStatus: 2, StatusLabel: "منقول خارجيا", SiteName: "غير محدد" } &&
            externalLookup.Rows[0].PersonId == row.PersonId &&
            externalLookup.Rows[0].ServiceNumberA == "923452" &&
            externalLookup.Rows[0].Name == "فرد جماعي اختباري 2",
            "external lookup exact number matches original transferred identity");
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        var externalLookupGrid = FindVisible<DataGrid>(externalView, g =>
            ReferenceEquals(g.ItemsSource, externalLookup.Rows));
        Require(externalLookupGrid is not null, "external lookup bound grid exists");
        RequireGrid(externalLookupGrid!, new[] { "الرقم (ع)", "الاسم", "الموقع", "الوضع التنظيمي" }, 4, 1);
        Require(externalLookupGrid!.FlowDirection == FlowDirection.RightToLeft &&
            externalLookupGrid.Items[0] is NativePersonLookupRow externalResult &&
            externalResult.PersonId == row.PersonId && externalResult.OrganizationalStatus == 2,
            "external lookup actual RTL read-only results grid");
        ExecuteBoundButton(externalView, externalLookup.CloseCommand);
        await WaitForAsync(() => !externalLookup.IsOpen && !externalLookupGrid.IsVisible);
        Require(externalLookup.Rows.Count == 0 && externalLookup.Term.Length == 0 &&
            !externalLookup.SearchCommand.CanExecute(null) &&
            externalDashboard.TotalForce == externalForce && externalDashboard.TotalRows == externalTotal &&
            externalDashboard.Rows.Select(x => x.PersonId).SequenceEqual(externalRosterIds),
            "external lookup close scrubs private results and preserves dashboard snapshot");
        Require(await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM Persons WHERE CurrentServiceNumberA='923452' AND ActiveFlag=0 AND OrganizationalStatus=2;", 1),
                ("SELECT COUNT(*) FROM PersonnelMovements WHERE MovementType=2;", 1),
                ("SELECT COUNT(*) FROM PersonnelMovements;", 2),
                ("SELECT COUNT(*) FROM AttendanceRecords;", 3),
                ("SELECT COUNT(*) FROM AttendanceRevisions;", 2),
                ("SELECT COUNT(*) FROM AuditEvents;", externalAudits)),
            "external lookup preserves durable movement attendance revisions and audit");
        Console.WriteLine("NATIVE EXTERNAL PERSON LOOKUP ACCEPTANCE PASS");
        vm.NavigateCommand.Execute(NativeScreen.Administration);
        await WaitForAsync(() => ReferenceEquals(presenter.Content, admin) &&
            admin.IsDataConnected && !admin.IsLoading &&
            FindVisual<NativePersonnelDirectoryView>(presenter) is { IsLoaded: true, IsVisible: true });

        await RecordProbeOperatorActionAsync(vm, "group report includes externally transferred identity");
        await admin.SelectSiteAsync("");
        await admin.SelectStatusAsync(0);
        await WaitForAsync(() => admin.IsDataConnected && !admin.IsLoading &&
            admin.SelectedStatus == 0 && admin.Rows.Count == 4 &&
            admin.Rows.Any(person => person.PersonId == row.PersonId));
        ExecuteBoundButton(presenter, admin.OpenGroupReportCommand);
        var group = admin.GroupReport;
        var excel = group.Excel;
        await WaitForAsync(() => group.IsOpen && !group.IsLoading &&
            FindVisible<NativePersonnelGroupReportView>(presenter, _ => true) is not null);
        var picker = (ListBox)FindVisible<NativePersonnelGroupReportView>(presenter, _ => true)!.FindName("GroupPeopleSelector");
        var chosen = group.CandidateRows.Where(person => person.ServiceNumberA == "923452" || person.ServiceNumberA == "923453").ToArray();
        Require(chosen.Length == 2 && chosen.Any(person => person.PersonId == row.PersonId && !person.Active),
            "external movement group explicitly selects inactive and internal transfer identities");
        foreach (var person in chosen) picker.SelectedItems.Add(person);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        ExecuteBoundButton(presenter, group.AddPageSelectionCommand);
        var ids = chosen.Select(person => person.PersonId).ToHashSet(StringComparer.Ordinal);
        ExecuteBoundButton(presenter, group.RunCommand);
        await WaitForAsync(() => !group.IsLoading);
        Require(group.Report is { PersonCount: 2, AttendanceTotal: 1, MovementTotal: 2, MovementType: 0 } &&
            ids.SetEquals(group.Report.PersonIds) &&
            group.Report.Persons.Single(person => person.PersonId == row.PersonId) is { Active: false, OrganizationalStatus: 2, AttendanceTotal: 1, MovementTotal: 1 } &&
            group.Report.Persons.Single(person => person.ServiceNumberA == "923453").MovementTotal == 1,
            "external movement unfiltered report reconciles both real movements and historical attendance: " + group.ErrorMessage);
        string folder = Path.Combine(outputFolder, "individual");
        var prior = Directory.GetFiles(folder).ToDictionary(path => path,
            path => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))), StringComparer.OrdinalIgnoreCase);
        long audits = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;");
        var filter = FindVisible<ComboBox>(presenter, c =>
            System.Windows.Automation.AutomationProperties.GetName(c) == "تصفية حركات التقرير الجماعي")!;
        foreach (int type in new[] { 1, 2, 0 })
        {
            filter.SetCurrentValue(System.Windows.Controls.Primitives.Selector.SelectedValueProperty, type);
            filter.GetBindingExpression(System.Windows.Controls.Primitives.Selector.SelectedValueProperty)!.UpdateSource();
            Require(group.MovementTypeDraft == type && group.Report is null && excel.Preview is null &&
                !excel.ConfirmCommand.CanExecute(null) && !excel.OpenPreviewCommand.CanExecute(null),
                "external movement filter switch invalidates stale review");
            ExecuteBoundButton(presenter, group.RunCommand);
            await WaitForAsync(() => !group.IsLoading);
            long expected = type == 0 ? 2 : 1;
            Require(group.Report is { PersonCount: 2, AttendanceTotal: 1 } &&
                group.Report.MovementType == type && group.Report.MovementTotal == expected &&
                ids.SetEquals(group.Report.PersonIds) &&
                group.Report.Persons.Single(person => person.PersonId == row.PersonId).MovementTotal == (type == 1 ? 0 : 1) &&
                group.Report.Persons.Single(person => person.ServiceNumberA == "923453").MovementTotal == (type == 2 ? 0 : 1),
                "external movement type filters distinguish two populated movement types: " + group.ErrorMessage);
            ExecuteBoundButton(presenter, excel.OpenPreviewCommand);
            await WaitForAsync(() => !excel.IsBusy);
            Require(excel.Preview is { PersonCount: 2, AttendanceTotal: 1 } &&
                excel.Preview.MovementType == type && excel.Preview.MovementTotal == expected &&
                ids.SetEquals(excel.Preview.PersonIds) && excel.CanConfirm &&
                Directory.GetFiles(folder).Length == prior.Count,
                "external movement Excel previews reconcile both populated types without publication");
        }
        Require(DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var movementDay), "external movement receipt has canonical date");
        // Read the actual persisted dates independently, rather than assuming the
        // fixture clock and the movement service always use the same day.
        string attendanceDay;
        using (var connection = db.CreateOpenConnection())
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT a.AttendanceLocalDate FROM AttendanceRecords a JOIN Persons p ON a.PersonId=p.PersonId WHERE p.CurrentServiceNumberA='923452';";
            attendanceDay = (string)(await command.ExecuteScalarAsync()
                ?? throw new InvalidOperationException("Missing external person's historical attendance date"));
            command.CommandText = "SELECT COUNT(*) FROM PersonnelMovements WHERE EffectiveLocalDate=$date;";
            command.Parameters.AddWithValue("$date", date);
            Require(Convert.ToInt64(await command.ExecuteScalarAsync()) == 2,
                "date boundary fixture verifies both persisted movements on receipt date");
        }
        string before = movementDay.AddDays(-1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        string after = movementDay.AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        Require(await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;") == audits,
            "external movement previews preserve audit history before boundary activity");
        await RecordProbeOperatorActionAsync(vm, "group historical date boundary review");
        audits = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;");
        // Inclusive exact day, exclusive ranges on either side, open endpoints.
        foreach (var range in new[] { (From: date, To: date, Expected: 2L),
            (From: "", To: before, Expected: 0L), (From: after, To: "", Expected: 0L),
            (From: date, To: "", Expected: 2L), (From: "", To: date, Expected: 2L) })
        {
            TraceStage($"historical date range from='{range.From}' to='{range.To}' expected movements={range.Expected}");
            EnterText(presenter, "تاريخ بداية التقرير الجماعي YYYY-MM-DD", range.From);
            EnterText(presenter, "تاريخ نهاية التقرير الجماعي YYYY-MM-DD", range.To);
            Require(group.Report is null && excel.Preview is null &&
                !excel.ConfirmCommand.CanExecute(null) && !excel.OpenPreviewCommand.CanExecute(null) &&
                ids.SetEquals(group.SelectedPeople.Select(person => person.PersonId)),
                "date boundary edit invalidates prior report and review without changing membership");
            ExecuteBoundButton(presenter, group.RunCommand);
            await WaitForAsync(() => !group.IsLoading);
            long expectedAttendance =
                (range.From.Length == 0 || string.CompareOrdinal(attendanceDay, range.From) >= 0) &&
                (range.To.Length == 0 || string.CompareOrdinal(attendanceDay, range.To) <= 0) ? 1L : 0L;
            Require(group.Report is { PersonCount: 2, MovementType: 0 } &&
                group.Report.DateFrom == range.From && group.Report.DateTo == range.To &&
                group.Report.MovementTotal == range.Expected && group.Report.AttendanceTotal == expectedAttendance &&
                group.Report.Persons.All(person => person.MovementTotal == range.Expected / 2) &&
                group.Report.DailyStatuses.Sum(person => person.Count) == expectedAttendance &&
                ids.SetEquals(group.Report.PersonIds),
                "date boundary report reconciles inclusive and excluded persisted facts: " + group.ErrorMessage);
            if (range.Expected > 0)
            {
                TraceStage("historical date range report verified; open Excel preview");
                ExecuteBoundButton(presenter, excel.OpenPreviewCommand);
                await WaitForAsync(() => !excel.IsBusy);
                Require(excel.Preview is { PersonCount: 2, MovementType: 0 } &&
                    excel.Preview.DateFrom == range.From && excel.Preview.DateTo == range.To &&
                    excel.Preview.MovementTotal == range.Expected && excel.Preview.AttendanceTotal == expectedAttendance &&
                    ids.SetEquals(excel.Preview.PersonIds) && excel.CanConfirm &&
                    Directory.GetFiles(folder).Length == prior.Count,
                    "date boundary Excel preview matches exact positive period without publication");
            }
        }
        foreach (var invalid in new[] { (From: after, To: before), (From: "2026-02-30", To: date) })
        {
            TraceStage($"reject invalid historical date range from='{invalid.From}' to='{invalid.To}'");
            EnterText(presenter, "تاريخ بداية التقرير الجماعي YYYY-MM-DD", invalid.From);
            EnterText(presenter, "تاريخ نهاية التقرير الجماعي YYYY-MM-DD", invalid.To);
            ExecuteBoundButton(presenter, group.RunCommand);
            await WaitForAsync(() => !group.IsLoading);
            Require(group.Report is null && !string.IsNullOrWhiteSpace(group.ErrorMessage) &&
                excel.Preview is null && !excel.ConfirmCommand.CanExecute(null) &&
                !excel.OpenPreviewCommand.CanExecute(null) &&
                ids.SetEquals(group.SelectedPeople.Select(person => person.PersonId)),
                "date boundary reversed and impossible dates reject report and export");
        }
        TraceStage("historical date boundaries verified; clear filters");
        ExecuteBoundButton(presenter, group.ClearFiltersCommand);
        await WaitForAsync(() => !group.IsLoading);
        Require(group.Report is { PersonCount: 2, AttendanceTotal: 1, MovementTotal: 2,
                MovementType: 0, DateFrom: "", DateTo: "" } &&
            ids.SetEquals(group.Report.PersonIds) && excel.Preview is null &&
            !excel.ConfirmCommand.CanExecute(null) && Directory.GetFiles(folder).Length == prior.Count,
            "date boundary clear restores full canonical totals without stale approval");
        // Invalidating dates and clearing filters already close the Excel modal.
        // A second close would target an invisible, disabled button.
        Require(!excel.IsOpen && excel.Preview is null && excel.Receipt is null &&
            !excel.CloseCommand.CanExecute(null) && !excel.ConfirmCommand.CanExecute(null) &&
            FindVisible<Button>(presenter, b => ReferenceEquals(b.Command, excel.CloseCommand)) is null,
            "date boundary clear leaves Excel modal already closed");
        TraceStage("historical date clear verified; close group only");
        ExecuteBoundButton(presenter, group.CloseCommand);
        Require(!group.IsOpen && group.SelectedCount == 0 && group.Report is null &&
            !excel.IsOpen && excel.Preview is null && excel.Receipt is null &&
            Directory.GetFiles(folder).Length == prior.Count &&
            prior.All(pair => File.Exists(pair.Key) &&
                Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(pair.Key))) == pair.Value) &&
            await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM PersonnelMovements;", 2),
                ("SELECT COUNT(*) FROM AttendanceRecords;", 3),
                ("SELECT COUNT(*) FROM AttendanceRevisions;", 2),
                ("SELECT COUNT(*) FROM AuditEvents;", audits)),
            "external movement reports preserve durable history audits and prior files");
        Console.WriteLine("NATIVE PROBE CHECKPOINT: historical group date boundaries and invalid period rejection verified");
        Console.WriteLine("NATIVE PROBE CHECKPOINT: populated external and internal group movement filters verified");
    }

    private static async Task ProbeGroupSeparationAsync(ContentControl presenter, NativeShellViewModel vm,
        AlTamamDbContext db, string outputFolder)
    {
        TraceStage("populated separation and same-day return guard");
        var admin = vm.Administration;
        const string originalSite = "SITE-UNSPECIFIED";
        const string reason = "سبب الفصل الاختباري المعتمد";
        await RecordProbeOperatorActionAsync(vm, "separation explicit source and active roster");
        await admin.SelectStatusAsync(1);
        await admin.SelectSiteAsync(originalSite);
        await WaitForAsync(() => admin.IsDataConnected && !admin.IsLoading &&
            admin.SelectedStatus == 1 && admin.SelectedSiteId == originalSite && admin.Rows.Count == 1);
        var row = admin.Rows.Single(person => person.ServiceNumberA == "923451");
        var grid = (DataGrid)FindVisual<NativePersonnelDirectoryView>(presenter)!.FindName("PersonnelGrid");
        grid.SelectedItem = row;
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Require(admin.OpenSeparationCommand.CanExecute(row) &&
            await CountAsync(db, "SELECT COUNT(*) FROM PersonnelMovements;") == 2,
            "separation fixture uses active identity with two unrelated movements");
        ExecuteBoundButton(presenter, admin.OpenSeparationCommand);
        var separation = admin.Separation;
        await WaitForAsync(() => separation.IsOpen &&
            FindVisible<TextBox>(presenter, field => System.Windows.Automation.AutomationProperties.GetName(field) ==
                "السبب الرسمي للفصل") is not null);
        var reasonField = FindVisible<TextBox>(presenter, field =>
            System.Windows.Automation.AutomationProperties.GetName(field) == "السبب الرسمي للفصل")!;
        Require(FindVisible<NativePersonnelSeparationView>(presenter, _ => true) is { FlowDirection: FlowDirection.RightToLeft } &&
            reasonField is { IsEnabled: true, IsReadOnly: false, MaxLength: 1000 } &&
            separation.SelectedPersonName == row.Name && separation.SelectedPersonNumber == row.ServiceNumberA &&
            separation.SourceSiteName == row.SiteName && !separation.CanPreview && !separation.CanConfirm,
            "separation actual RTL review binds exact identity and mandatory reason");
        EnterText(presenter, "السبب الرسمي للفصل", "   ");
        Require(!separation.CanPreview && !separation.CanConfirm, "separation blank reason denied");
        EnterText(presenter, "السبب الرسمي للفصل", "فصل");
        Require(!separation.CanPreview && !separation.CanConfirm, "separation short reason denied");
        separation.FormReason = new string('x', 1001);
        Require(!separation.CanPreview && !separation.CanConfirm, "separation oversized reason denied");
        EnterText(presenter, "السبب الرسمي للفصل", reason);
        Require(separation.FormReason == reason && separation.CanPreview && !separation.ConfirmCommand.CanExecute(null),
            "separation requires explicit review of official reason");
        ExecuteBoundButton(presenter, separation.PreviewCommand);
        await WaitForAsync(() => !separation.IsBusy);
        Require(separation.WaitingForConfirmation && !separation.CanConfirm &&
            !separation.ConfirmCommand.CanExecute(null),
            "separation fresh preview starts mandatory safety delay");
        await separation.ConfirmAsync();
        Require(!separation.HasUnverifiedCommit && separation.Receipt is null,
            "separation early direct confirmation cannot dispatch");
        Require(separation.Preview is { MinimumConfirmationSeconds: 5 } preview &&
            preview.Draft.PersonId == row.PersonId && preview.Draft.SourceSiteId == originalSite &&
            preview.Draft.Reason == reason &&
            await CountAsync(db, "SELECT COUNT(*) FROM PersonnelMovements;") == 2,
            "separation preview verifies exact identity reason and no movement before confirmation: " + separation.Error);
        // Wait for the actual UI safety delay, independently enforced by the service.
        await WaitForAsync(() => separation.CanConfirm &&
            FindVisible<Button>(presenter, b => ReferenceEquals(b.Command, separation.ConfirmCommand)) is { IsEnabled: true });
        Require(!separation.WaitingForConfirmation && separation.Preview?.Draft.Reason == reason,
            "separation actual confirmation enabled only after safety delay");
        ExecuteBoundButton(presenter, separation.ConfirmCommand);
        await WaitForAsync(() => !separation.IsBusy);
        Require(separation.Receipt is { Separated: true } &&
            separation.Receipt.PersonId == row.PersonId && !separation.HasUnverifiedCommit &&
            !separation.ConfirmCommand.CanExecute(null),
            "separation canonical receipt confirms one non-deleting transition: " + separation.Error);
        string separationDate = separation.Receipt!.BusinessDate;
        ExecuteBoundButton(presenter, separation.CloseCommand);
        await WaitForAsync(() => !separation.IsOpen && admin.IsDataConnected && !admin.IsLoading &&
            admin.Rows.Count == 0);
        Require(await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM Persons WHERE CurrentServiceNumberA='923451' AND ActiveFlag=0 AND OrganizationalStatus=3;", 1),
                ("SELECT COUNT(*) FROM PersonnelMovements m JOIN Persons p ON m.PersonId=p.PersonId WHERE p.CurrentServiceNumberA='923451' AND m.MovementType=3 AND m.SourceSiteId='SITE-UNSPECIFIED' AND m.SeparationReason='سبب الفصل الاختباري المعتمد';", 1),
                ("SELECT COUNT(*) FROM PersonAssignments a JOIN Persons p ON a.PersonId=p.PersonId WHERE p.CurrentServiceNumberA='923451' AND a.ValidToLocalDate IS NULL;", 0),
                ("SELECT COUNT(*) FROM AuditEvents a JOIN Persons p ON a.TargetEntityId=p.PersonId WHERE p.CurrentServiceNumberA='923451' AND a.OperationCode='PERSON_SEPARATE';", 1),
                ("SELECT COUNT(*) FROM AttendanceRecords;", 3),
                ("SELECT COUNT(*) FROM AttendanceRevisions;", 2)),
            "separation SQLCipher readback confirms movement inactive person closed assignment and audit");
        await RecordProbeOperatorActionAsync(vm, "separation same-day return identity review");
        await admin.SelectSiteAsync("");
        await admin.SelectStatusAsync(0);
        await WaitForAsync(() => admin.IsDataConnected && !admin.IsLoading && admin.Rows.Count == 4);
        var archived = admin.Rows.Single(person => person.PersonId == row.PersonId);
        Require(!archived.Active && archived.StatusName == "مفصول",
            "separation all-status roster retains original immutable identity");
        Require(!separation.IsOpen && separation.Preview is null && separation.Receipt is null &&
            separation.FormReason == "" && separation.SelectedPersonName == "" &&
            separation.SelectedPersonNumber == "" && !separation.CanConfirm &&
            !admin.OpenSeparationCommand.CanExecute(archived) && !admin.OpenSeparationCommand.CanExecute(row),
            "separation close scrubs review and rejects inactive or stale identity");
        Console.WriteLine("NATIVE SEPARATION REVIEW ACCEPTANCE PASS");
        grid = (DataGrid)FindVisual<NativePersonnelDirectoryView>(presenter)!.FindName("PersonnelGrid");
        grid.SelectedItem = archived;
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        ExecuteBoundButton(presenter, admin.OpenArchivedReturnCommand);
        var returned = admin.Return;
        await WaitForAsync(() => returned.IsOpen &&
            FindVisible<ComboBox>(presenter, field => System.Windows.Automation.AutomationProperties.GetName(field) ==
                "الموقع الذي سيعاد إليه الفرد") is not null);
        var target = FindVisible<ComboBox>(presenter, field =>
            System.Windows.Automation.AutomationProperties.GetName(field) == "الموقع الذي سيعاد إليه الفرد")!;
        target.SetCurrentValue(System.Windows.Controls.Primitives.Selector.SelectedValueProperty, originalSite);
        target.GetBindingExpression(System.Windows.Controls.Primitives.Selector.SelectedValueProperty)!.UpdateSource();
        ExecuteBoundButton(presenter, returned.PreviewCommand);
        await WaitForAsync(() => !returned.IsBusy);
        Require(returned.Preview is { } returnPreview && !returned.HasNumberConflict &&
            returnPreview.Draft.PersonId == archived.PersonId && returnPreview.BusinessDate == separationDate &&
            returnPreview.Candidates.Any(candidate => candidate.PersonId == archived.PersonId &&
                candidate.OrganizationalStatus == 3 && candidate.ExitDate == separationDate) &&
            !returned.ConfirmCommand.CanExecute(null),
            "return preview identifies separated same-day person and requires identity acknowledgement: " + returned.Error);
        var identity = FindVisible<CheckBox>(presenter, field =>
            System.Windows.Automation.AutomationProperties.GetName(field) == "إقرار صريح بمطابقة هوية الفرد المؤرشف")!;
        Require(identity is { IsEnabled: true }, "return identity checkbox is visible and enabled");
        identity.SetCurrentValue(CheckBox.IsCheckedProperty, true);
        identity.GetBindingExpression(CheckBox.IsCheckedProperty)!.UpdateSource();
        Require(returned.IdentityConfirmed && returned.CanConfirm,
            "return identity acknowledgement explicitly authorizes canonical request");
        ExecuteBoundButton(presenter, returned.ConfirmCommand);
        await WaitForAsync(() => !returned.IsBusy);
        Require(returned.Receipt is null && returned.HasUnverifiedCommit &&
            !returned.ConfirmCommand.CanExecute(null) &&
            await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM PersonnelMovements WHERE MovementType=4;", 0),
                ("SELECT COUNT(*) FROM Persons WHERE CurrentServiceNumberA='923451' AND ActiveFlag=0 AND OrganizationalStatus=3;", 1),
                ("SELECT COUNT(*) FROM PersonnelMovements;", 3)),
            "return same-day request cannot reactivate identity or create movement");
        ExecuteBoundButton(presenter, returned.CloseCommand);
        await RecordProbeOperatorActionAsync(vm, "group report includes separated person");
        ExecuteBoundButton(presenter, admin.OpenGroupReportCommand);
        var group = admin.GroupReport;
        var excel = group.Excel;
        await WaitForAsync(() => group.IsOpen && !group.IsLoading &&
            FindVisible<NativePersonnelGroupReportView>(presenter, _ => true) is not null);
        var picker = (ListBox)FindVisible<NativePersonnelGroupReportView>(presenter, _ => true)!.FindName("GroupPeopleSelector");
        var chosen = group.CandidateRows.Where(person => person.ServiceNumberA is "923451" or "923452" or "923453").ToArray();
        Require(chosen.Length == 3, "separation report explicitly selects three distinct movement identities");
        foreach (var person in chosen) picker.SelectedItems.Add(person);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        ExecuteBoundButton(presenter, group.AddPageSelectionCommand);
        var ids = chosen.Select(person => person.PersonId).ToHashSet(StringComparer.Ordinal);
        ExecuteBoundButton(presenter, group.RunCommand);
        await WaitForAsync(() => !group.IsLoading);
        Require(group.Report is { PersonCount: 3, AttendanceTotal: 2, MovementTotal: 3 } &&
            ids.SetEquals(group.Report.PersonIds) &&
            group.Report.Persons.Single(person => person.PersonId == row.PersonId) is
                { Active: false, OrganizationalStatus: 3, AttendanceTotal: 1, MovementTotal: 1 },
            "separation group unfiltered totals retain separated historical person: " + group.ErrorMessage);
        string folder = Path.Combine(outputFolder, "individual");
        var prior = Directory.GetFiles(folder).ToDictionary(path => path,
            path => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))), StringComparer.OrdinalIgnoreCase);
        long audits = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;");
        var filter = FindVisible<ComboBox>(presenter, field =>
            System.Windows.Automation.AutomationProperties.GetName(field) == "تصفية حركات التقرير الجماعي")!;
        foreach (int type in new[] { 3, 4 })
        {
            TraceStage($"separation historical movement filter {type}");
            filter.SetCurrentValue(System.Windows.Controls.Primitives.Selector.SelectedValueProperty, type);
            filter.GetBindingExpression(System.Windows.Controls.Primitives.Selector.SelectedValueProperty)!.UpdateSource();
            Require(group.MovementTypeDraft == type && group.Report is null && excel.Preview is null &&
                !excel.OpenPreviewCommand.CanExecute(null) && !excel.ConfirmCommand.CanExecute(null),
                "separation filter change invalidates report and export approval");
            ExecuteBoundButton(presenter, group.RunCommand);
            await WaitForAsync(() => !group.IsLoading);
            long expected = type == 3 ? 1 : 0;
            Require(group.Report is { PersonCount: 3, AttendanceTotal: 2 } &&
                group.Report.MovementType == type && group.Report.MovementTotal == expected &&
                ids.SetEquals(group.Report.PersonIds) &&
                group.Report.Persons.Single(person => person.PersonId == row.PersonId).MovementTotal == expected &&
                group.Report.Persons.Where(person => person.PersonId != row.PersonId).All(person => person.MovementTotal == 0),
                "separation and absent return type filters reconcile actual historical movement: " + group.ErrorMessage);
            ExecuteBoundButton(presenter, excel.OpenPreviewCommand);
            await WaitForAsync(() => !excel.IsBusy);
            Require(excel.Preview is { PersonCount: 3, AttendanceTotal: 2 } &&
                excel.Preview.MovementType == type && excel.Preview.MovementTotal == expected &&
                ids.SetEquals(excel.Preview.PersonIds) && excel.CanConfirm && Directory.GetFiles(folder).Length == prior.Count,
                "separation Excel preview reconciles actual separation and rejected return");
        }
        ExecuteBoundButton(presenter, excel.CloseCommand);
        ExecuteBoundButton(presenter, group.CloseCommand);
        Require(!group.IsOpen && group.SelectedCount == 0 && group.Report is null &&
            !excel.IsOpen && excel.Preview is null && excel.Receipt is null &&
            Directory.GetFiles(folder).Length == prior.Count &&
            prior.All(pair => File.Exists(pair.Key) &&
                Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(pair.Key))) == pair.Value) &&
            await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM PersonnelMovements;", 3),
                ("SELECT COUNT(*) FROM AttendanceRecords;", 3),
                ("SELECT COUNT(*) FROM AttendanceRevisions;", 2),
                ("SELECT COUNT(*) FROM AuditEvents;", audits)),
            "separation report preserves durable movements attendance audits and prior files");
        Console.WriteLine("NATIVE PROBE CHECKPOINT: populated separation and same-day return rejection verified");
    }

    // Historical identity, assignment and linked account are seeded only in
    // this disposable movement fixture; the actual archive is never simulated.
    private static async Task ProbeEligibleRosterArchiveAsync(ContentControl presenter,
        NativeShellViewModel vm, AlTamamDbContext db, string actorId)
    {
        const string id = "PER-ARCHIVE-ELIGIBLE-PROBE";
        const string number = "925902";
        const string name = "فرد اختبار الأرشفة";
        const string accountId = "USR-ARCHIVE-ELIGIBLE-PROBE";
        const string nonce = "a93fe7443e6d499ea2fc6995da3105a1";
        const string reasonText = "أرشفة اختبارية مع حفظ الانتساب السابق";
        string today = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        string prior = DateTime.Today.AddDays(-2).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var now = DateTimeOffset.UtcNow;
        string secret = "AaZ123" + Convert.ToHexString(RandomNumberGenerator.GetBytes(12));
        var (hash, salt) = AlTamam.Infrastructure.Security.PasswordSecurity.HashPassword(secret);
        long personnel = await CountAsync(db, "SELECT COUNT(*) FROM Persons;");
        long attendance = await CountAsync(db, "SELECT COUNT(*) FROM AttendanceRecords;");
        long revisions = await CountAsync(db, "SELECT COUNT(*) FROM AttendanceRevisions;");
        long movements = await CountAsync(db, "SELECT COUNT(*) FROM PersonnelMovements;");
        using (var connection = db.CreateOpenConnection())
        using (var transaction = connection.BeginTransaction())
        using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = """
                INSERT INTO Persons(PersonId,CurrentVisibleName,NormalizedName,CurrentServiceNumberA,
                    NormalizedServiceNumberA,FirstRecordedLocalDate,FirstRecordedAtUtc,OrganizationalStatus,ActiveFlag,RowVersion)
                VALUES($id,$name,$name,$number,$number,$prior,$historical,1,1,1);
                INSERT INTO PersonIdentityHistory(PersonId,NameSnapshot,ServiceNumberASnapshot,ValidFromLocalDate,
                    ValidToLocalDate,ChangedByUserId,RecordedAtUtc,Reason)
                VALUES($id,$name,$number,$prior,NULL,$actor,$historical,'Synthetic archive acceptance fixture');
                INSERT INTO PersonAssignments(AssignmentId,PersonId,SiteId,ValidFromLocalDate,
                    ValidToLocalDate,SourceMovementId,CreatedAtUtc)
                VALUES('ASG-ARCHIVE-ELIGIBLE-PROBE',$id,'SITE-UNSPECIFIED',$prior,NULL,NULL,$historical);
                -- Disposable historical snapshot; the actual archive is canonical.
                INSERT INTO AttendanceRecords(PersonId,AttendanceLocalDate,StatusId,
                    StatusNameSnapshot,StatusSymbolSnapshot,StatusColorSnapshot,
                    AssignmentIdAtEffectiveDate,SiteIdAtEffectiveDate,SiteNameSnapshot,
                    Source,CreatedByUserId,CommittedAtUtc,RevisionNumber,IdempotencyKey)
                SELECT $id,$prior,StatusId,StatusNameSnapshot,StatusSymbolSnapshot,StatusColorSnapshot,
                    'ASG-ARCHIVE-ELIGIBLE-PROBE','SITE-UNSPECIFIED',
                    (SELECT VisibleName FROM Sites WHERE SiteId='SITE-UNSPECIFIED'),
                    'manual',$actor,$historical,1,'ARCHIVE-ELIGIBLE-HISTORICAL-PROBE'
                FROM AttendanceRecords WHERE StatusId='STS-ABSENT' LIMIT 1;
                INSERT INTO Users(UserId,LinkedPersonId,Username,NormalizedUsername,Role,
                    CredentialHash,PasswordSalt,RequiresFirstRunSetup,ActiveFlag,FailedLoginCount,
                    CreatedByUserId,CreatedByDisplaySnapshot,CreatedAtUtc,RowVersion)
                VALUES($account,$id,'archive-eligible-probe','archive-eligible-probe',3,
                    $hash,$salt,0,1,0,$actor,$username,$historical,1);
                INSERT INTO UserSessions(SessionNonce,UserId,Role,IssuedAtUtc,ExpiresAtUtc,RevokedFlag)
                VALUES($nonce,$account,3,$issued,$expires,0);
                """;
            command.Parameters.AddWithValue("$id", id);
            command.Parameters.AddWithValue("$name", name);
            command.Parameters.AddWithValue("$number", number);
            command.Parameters.AddWithValue("$prior", prior);
            command.Parameters.AddWithValue("$historical", now.AddDays(-2).ToString("O", CultureInfo.InvariantCulture));
            command.Parameters.AddWithValue("$actor", actorId);
            command.Parameters.AddWithValue("$username", vm.Username);
            command.Parameters.AddWithValue("$account", accountId);
            command.Parameters.AddWithValue("$hash", hash);
            command.Parameters.AddWithValue("$salt", salt);
            command.Parameters.AddWithValue("$nonce", nonce);
            command.Parameters.AddWithValue("$issued", now.AddMinutes(-1).ToString("O", CultureInfo.InvariantCulture));
            command.Parameters.AddWithValue("$expires", now.AddMinutes(5).ToString("O", CultureInfo.InvariantCulture));
            await command.ExecuteNonQueryAsync();
            transaction.Commit();
        }
        long audits = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;");
        long receipts = await CountAsync(db, "SELECT COUNT(*) FROM MutationReceipts;");
        Require(await CountsMatchAsync(db,
                ($"SELECT COUNT(*) FROM PersonAssignments WHERE PersonId='{id}' AND ValidFromLocalDate='{prior}' AND ValidToLocalDate IS NULL;", 1),
                ($"SELECT COUNT(*) FROM Users WHERE UserId='{accountId}' AND LinkedPersonId='{id}' AND ActiveFlag=1 AND RowVersion=1;", 1),
                ($"SELECT COUNT(*) FROM UserSessions WHERE UserId='{accountId}' AND RevokedFlag=0;", 1)),
            "eligible archive fixture has prior assignment and active linked account session");
        async Task<string[]> ReadHistoricalAttendanceAsync()
        {
            using var connection = db.CreateOpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT PersonId,AttendanceLocalDate,StatusId,StatusNameSnapshot,
                    StatusSymbolSnapshot,StatusColorSnapshot,AssignmentIdAtEffectiveDate,
                    SiteIdAtEffectiveDate,SiteNameSnapshot,Source,CreatedByUserId,
                    CommittedAtUtc,RevisionNumber,IdempotencyKey
                FROM AttendanceRecords WHERE PersonId=$id;
                """;
            command.Parameters.AddWithValue("$id", id);
            using var reader = await command.ExecuteReaderAsync();
            Require(await reader.ReadAsync(), "eligible archive historical attendance record exists");
            string[] fields = Enumerable.Range(0, reader.FieldCount)
                .Select(i => Convert.ToString(reader.GetValue(i), CultureInfo.InvariantCulture) ?? "").ToArray();
            Require(!await reader.ReadAsync(), "eligible archive historical attendance is unique");
            return fields;
        }
        string[] historicalAttendance = await ReadHistoricalAttendanceAsync();
        Require(historicalAttendance[0] == id && historicalAttendance[1] == prior &&
            historicalAttendance[2] == "STS-ABSENT" && historicalAttendance[6] == "ASG-ARCHIVE-ELIGIBLE-PROBE" &&
            historicalAttendance[12] == "1" && historicalAttendance[13] == "ARCHIVE-ELIGIBLE-HISTORICAL-PROBE" &&
            await CountAsync(db, "SELECT COUNT(*) FROM AttendanceRecords;") == attendance + 1,
            "eligible archive fixture contains target historical attendance snapshot");
        var sessionVerifier = new BridgeSharedServices(db);
        var linkedBefore = await sessionVerifier.ResolveSessionAsync(nonce);
        Require(linkedBefore is not null && linkedBefore.UserId == accountId &&
            linkedBefore.SessionNonce == nonce,
            "eligible archive linked session resolves before suspension");
        var admin = vm.Administration;
        Require(vm.NavigateCommand.CanExecute(NativeScreen.Administration), "eligible archive navigation allowed");
        vm.NavigateCommand.Execute(NativeScreen.Administration);
        await WaitForAsync(() => ReferenceEquals(presenter.Content, admin) && admin.IsDataConnected && !admin.IsLoading &&
            FindVisual<NativePersonnelDirectoryView>(presenter) is { IsLoaded: true, IsVisible: true });
        await admin.SelectSiteAsync("");
        await admin.SelectStatusAsync(1);
        await admin.SearchAsync(number);
        await WaitForAsync(() => admin.IsDataConnected && !admin.IsLoading && admin.Rows.Count == 1 &&
            admin.Rows[0].PersonId == id && admin.OpenRemovalCommand.CanExecute(null));
        var person = admin.Rows.Single();
        Require(person.ServiceNumberA == number && person.Revision == 1 && person.Active,
            "eligible archive current-page filter selects exact active identity");
        ExecuteBoundButton(presenter, admin.OpenRemovalCommand);
        var removal = admin.Removal;
        await WaitForAsync(() => removal.IsOpen && FindVisible<DataGrid>(presenter, g =>
            ReferenceEquals(g.ItemsSource, removal.Options)) is { IsVisible: true });
        Require(removal.Options.Count == 1 && removal.Options[0].PersonId == id &&
            removal.Options[0].Number == number && removal.Options[0].Revision == 1,
            "eligible archive option exposes exact public identity evidence");
        removal.Options[0].IsSelected = true;
        var reason = FindVisible<TextBox>(presenter, t => ReferenceEquals(t.DataContext, removal) &&
            t.GetBindingExpression(TextBox.TextProperty) is not null);
        Require(reason is { IsEnabled: true, IsReadOnly: false }, "eligible archive reason field realized");
        reason!.SetCurrentValue(TextBox.TextProperty, reasonText);
        reason.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
        ExecuteBoundButton(presenter, removal.PreviewCommand);
        await WaitForAsync(() => !removal.IsBusy);
        Require(removal.Preview is { CanApprove: true } preview && preview.BusinessDate == today &&
            preview.Candidates.Count == 1 && preview.Candidates[0].Member.PersonId == id &&
            preview.Candidates[0].Member.Revision == 1 && preview.Candidates[0].Blocker is null &&
            preview.Candidates[0].AttendanceDays == 1 && !removal.CanConfirm &&
            await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM AuditEvents;", audits),
                ("SELECT COUNT(*) FROM MutationReceipts;", receipts)),
            "eligible archive canonical preview approves scope without writing business evidence: " + removal.Error);
        string token = removal.Preview!.PreviewToken;
        await WaitForAsync(() => FindVisible<DataGrid>(presenter, g => ReferenceEquals(g.ItemsSource, removal.Candidates)) is { IsReadOnly: true });
        var identity = FindVisible<CheckBox>(presenter, b => Equals(b.Content, "راجعت هويات الأفراد المحددين وأثر الأرشفة"));
        var account = FindVisible<CheckBox>(presenter, b => Equals(b.Content, "أقر بتعليق الحسابات المرتبطة بالأفراد"));
        Require(identity is { IsEnabled: true } && account is { IsEnabled: true }, "eligible archive acknowledgements realized");
        identity!.SetCurrentValue(CheckBox.IsCheckedProperty, true);
        identity.GetBindingExpression(CheckBox.IsCheckedProperty)!.UpdateSource();
        Require(removal.IdentityReviewed && !removal.CanConfirm, "eligible archive identity acknowledgement alone cannot authorize");
        account!.SetCurrentValue(CheckBox.IsCheckedProperty, true);
        account.GetBindingExpression(CheckBox.IsCheckedProperty)!.UpdateSource();
        Require(removal.AccountSuspensionAcknowledged && removal.CanConfirm, "eligible archive requires both acknowledgements");
        ExecuteBoundButton(presenter, removal.ConfirmCommand);
        await WaitForAsync(() => !removal.IsBusy);
        Require(removal.Receipt is { } receipt && receipt.BusinessDate == today &&
            receipt.PreviewToken == token && receipt.ArchivedPersonIds.SequenceEqual(new[] { id }) &&
            !removal.HasUnverifiedCommit && !removal.ConfirmCommand.CanExecute(null),
            "eligible archive canonical receipt confirms one identity exactly once: " + removal.Error);
        Require(await CountsMatchAsync(db,
                ($"SELECT COUNT(*) FROM Persons WHERE PersonId='{id}' AND OrganizationalStatus=4 AND ActiveFlag=0 AND RowVersion=2;", 1),
                ($"SELECT COUNT(*) FROM PersonAssignments WHERE PersonId='{id}' AND ValidFromLocalDate='{prior}' AND ValidToLocalDate='{today}';", 1),
                ($"SELECT COUNT(*) FROM PersonAssignments WHERE PersonId='{id}';", 1),
                ($"SELECT COUNT(*) FROM PersonIdentityHistory WHERE PersonId='{id}';", 1)),
            "eligible archive closes assignment prospectively and retains original identity history");
        Require(await CountsMatchAsync(db,
                ($"SELECT COUNT(*) FROM Users WHERE UserId='{accountId}' AND LinkedPersonId='{id}' AND ActiveFlag=0 AND RowVersion=2;", 1),
                ($"SELECT COUNT(*) FROM UserSessions WHERE UserId='{accountId}' AND RevokedFlag=1;", 1),
                ("SELECT COUNT(*) FROM UserSessions WHERE RevokedFlag=0;", 1),
                ($"SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='USER_LIFECYCLE_SUSPEND' AND TargetEntityId='{accountId}';", 1),
                ($"SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='PERSON_ARCHIVE' AND TargetEntityId='{id}';", 1)),
            "eligible archive atomically suspends linked account and revokes only its session");
        Require(await sessionVerifier.ResolveSessionAsync(nonce) is null,
            "eligible archive previously resolvable nonce is rejected after suspension");
        var (deniedPrincipal, deniedFailure) = await sessionVerifier.AuthenticateAsync(
            "archive-eligible-probe", secret, CancellationToken.None);
        Require(deniedPrincipal is null && deniedFailure is { Success: false } &&
            deniedFailure.ErrorCode == BridgeErrorCodes.Unauthorized &&
            deniedFailure.MessageAr == "الحساب معطّل." &&
            await CountsMatchAsync(db,
                ($"SELECT COUNT(*) FROM UserSessions WHERE UserId='{accountId}';", 1),
                ("SELECT COUNT(*) FROM UserSessions WHERE RevokedFlag=0;", 1)) &&
            vm.IsAuthenticated,
            "eligible archive correct password cannot sign in after linked account suspension");
        Require((await ReadHistoricalAttendanceAsync()).SequenceEqual(historicalAttendance, StringComparer.Ordinal),
            "eligible archive preserves all target historical attendance snapshot fields");
        ExecuteBoundButton(presenter, removal.CloseCommand);
        await WaitForAsync(() => !removal.IsOpen && admin.IsDataConnected && !admin.IsLoading && admin.Rows.Count == 0);
        Require(!removal.HasPreview && removal.Receipt is null && removal.Options.Count == 0 &&
            !admin.OpenRemovalCommand.CanExecute(null), "eligible archive refresh removes identity from active roster");
        await admin.SelectStatusAsync(4);
        await WaitForAsync(() => admin.IsDataConnected && !admin.IsLoading && admin.Rows.Count == 1);
        Require(admin.Rows[0].PersonId == id && !admin.Rows[0].Active && admin.Rows[0].StatusName == "مؤرشف" &&
            admin.Rows[0].Revision == 2 && !admin.OpenRemovalCommand.CanExecute(null),
            "eligible archive archived roster retains exact original identity");
        Require(await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM Persons;", personnel + 1),
                ("SELECT COUNT(*) FROM AttendanceRecords;", attendance + 1),
                ("SELECT COUNT(*) FROM AttendanceRevisions;", revisions),
                ("SELECT COUNT(*) FROM PersonnelMovements;", movements),
                ("SELECT COUNT(*) FROM AuditEvents;", audits + 2),
                ("SELECT COUNT(*) FROM MutationReceipts;", receipts + 1)),
            "eligible archive preserves prior attendance and movements and writes exact audits and receipt");
        Console.WriteLine("NATIVE ROSTER ARCHIVE ELIGIBLE ACCOUNT ACCEPTANCE PASS");
        Console.WriteLine("NATIVE ROSTER ARCHIVE HISTORICAL ATTENDANCE AUTH ACCEPTANCE PASS");
    }

    // New disposable identities only; no earlier fixture record is rewritten.
    private static async Task ProbeMixedRosterArchiveAsync(ContentControl presenter,
        NativeShellViewModel vm, AlTamamDbContext db, string actorId)
    {
        string today = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        string prior = DateTime.Today.AddDays(-2).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        string now = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture);
        const string prefix = "PER-ARCHIVE-BATCH-";
        const string search = "92593";
        const string reasonText = "أرشفة جماعية اختبارية بعد مراجعة الانتساب";
        string[] eligible = [prefix + "1", prefix + "2"];
        string blocked = prefix + "3";
        long originalPeople = await CountAsync(db, "SELECT COUNT(*) FROM Persons;");
        long attendance = await CountAsync(db, "SELECT COUNT(*) FROM AttendanceRecords;");
        long revisions = await CountAsync(db, "SELECT COUNT(*) FROM AttendanceRevisions;");
        long movements = await CountAsync(db, "SELECT COUNT(*) FROM PersonnelMovements;");
        long audits = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;");
        long receipts = await CountAsync(db, "SELECT COUNT(*) FROM MutationReceipts;");
        using (var connection = db.CreateOpenConnection())
        using (var transaction = connection.BeginTransaction())
        using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = """
                INSERT INTO Persons(PersonId,CurrentVisibleName,NormalizedName,CurrentServiceNumberA,
                    NormalizedServiceNumberA,FirstRecordedLocalDate,FirstRecordedAtUtc,OrganizationalStatus,ActiveFlag,RowVersion)
                VALUES($id,$name,$name,$number,$number,$date,$now,1,1,1);
                INSERT INTO PersonIdentityHistory(PersonId,NameSnapshot,ServiceNumberASnapshot,ValidFromLocalDate,
                    ValidToLocalDate,ChangedByUserId,RecordedAtUtc,Reason)
                VALUES($id,$name,$number,$date,NULL,$actor,$now,'Synthetic archive batch fixture');
                INSERT INTO PersonAssignments(AssignmentId,PersonId,SiteId,ValidFromLocalDate,
                    ValidToLocalDate,SourceMovementId,CreatedAtUtc)
                VALUES($assignment,$id,'SITE-UNSPECIFIED',$date,NULL,NULL,$now);
                """;
            command.Parameters.AddWithValue("$id", "");
            command.Parameters.AddWithValue("$name", "");
            command.Parameters.AddWithValue("$number", "");
            command.Parameters.AddWithValue("$date", "");
            command.Parameters.AddWithValue("$now", now);
            command.Parameters.AddWithValue("$actor", actorId);
            command.Parameters.AddWithValue("$assignment", "");
            for (int i = 1; i <= 3; i++)
            {
                string suffix = i.ToString(CultureInfo.InvariantCulture);
                command.Parameters["$id"].Value = prefix + suffix;
                command.Parameters["$name"].Value = "ARCHIVE BATCH " + suffix;
                command.Parameters["$number"].Value = search + suffix;
                command.Parameters["$date"].Value = i == 3 ? today : prior;
                command.Parameters["$assignment"].Value = "ASG-ARCHIVE-BATCH-" + suffix;
                await command.ExecuteNonQueryAsync();
            }
            transaction.Commit();
        }
        Require(await CountsMatchAsync(db,
                ($"SELECT COUNT(*) FROM PersonAssignments WHERE PersonId LIKE 'PER-ARCHIVE-BATCH-%' AND ValidFromLocalDate='{prior}' AND ValidToLocalDate IS NULL;", 2),
                ($"SELECT COUNT(*) FROM PersonAssignments WHERE PersonId='{blocked}' AND ValidFromLocalDate='{today}' AND ValidToLocalDate IS NULL;", 1)),
            "mixed archive fixture independently proves two eligible and one same-day assignment");
        var admin = vm.Administration;
        await admin.SelectStatusAsync(1);
        await admin.SearchAsync(search);
        await WaitForAsync(() => ReferenceEquals(presenter.Content, admin) && admin.IsDataConnected &&
            !admin.IsLoading && admin.Rows.Count == 3 && admin.OpenRemovalCommand.CanExecute(null));
        Require(admin.Rows.Select(x => x.PersonId).ToHashSet(StringComparer.Ordinal)
            .SetEquals(eligible.Append(blocked)), "mixed archive current page contains exactly three fixture identities");
        ExecuteBoundButton(presenter, admin.OpenRemovalCommand);
        var removal = admin.Removal;
        await WaitForAsync(() => removal.IsOpen && FindVisible<DataGrid>(presenter, g =>
            ReferenceEquals(g.ItemsSource, removal.Options)) is { IsVisible: true });
        foreach (var option in removal.Options) option.IsSelected = true;
        var reason = FindVisible<TextBox>(presenter, t => ReferenceEquals(t.DataContext, removal) &&
            t.GetBindingExpression(TextBox.TextProperty) is not null);
        Require(reason is { IsEnabled: true, IsReadOnly: false }, "mixed archive reason field realized");
        reason!.SetCurrentValue(TextBox.TextProperty, reasonText);
        reason.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
        ExecuteBoundButton(presenter, removal.PreviewCommand);
        await WaitForAsync(() => !removal.IsBusy);
        Require(removal.Preview is { CanApprove: false } mixed && mixed.Candidates.Count == 3 &&
            mixed.Candidates.Where(x => x.Blocker is null).Select(x => x.Member.PersonId)
                .ToHashSet(StringComparer.Ordinal).SetEquals(eligible) &&
            mixed.Candidates.Single(x => x.Member.PersonId == blocked).Blocker is { Length: > 0 } &&
            !removal.CanConfirm, "mixed archive canonical blocker rejects entire three-member approval");
        string blockedToken = removal.Preview!.PreviewToken;
        await WaitForAsync(() => FindVisible<DataGrid>(presenter, g => ReferenceEquals(g.ItemsSource, removal.Candidates)) is { IsReadOnly: true });
        void Acknowledge()
        {
            var identity = FindVisible<CheckBox>(presenter, b => Equals(b.Content, "راجعت هويات الأفراد المحددين وأثر الأرشفة"));
            var account = FindVisible<CheckBox>(presenter, b => Equals(b.Content, "أقر بتعليق الحسابات المرتبطة بالأفراد"));
            Require(identity is { IsEnabled: true } && account is { IsEnabled: true }, "mixed archive acknowledgements realized");
            identity!.SetCurrentValue(CheckBox.IsCheckedProperty, true);
            identity.GetBindingExpression(CheckBox.IsCheckedProperty)!.UpdateSource();
            account!.SetCurrentValue(CheckBox.IsCheckedProperty, true);
            account.GetBindingExpression(CheckBox.IsCheckedProperty)!.UpdateSource();
        }
        Acknowledge();
        Require(removal.IdentityReviewed && removal.AccountSuspensionAcknowledged &&
            !removal.ConfirmCommand.CanExecute(null), "mixed archive acknowledgements cannot authorize partial batch");
        await removal.ConfirmAsync();
        Require(await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM Persons WHERE PersonId LIKE 'PER-ARCHIVE-BATCH-%' AND ActiveFlag=1 AND RowVersion=1;", 3),
                ("SELECT COUNT(*) FROM PersonAssignments WHERE PersonId LIKE 'PER-ARCHIVE-BATCH-%' AND ValidToLocalDate IS NULL;", 3),
                ("SELECT COUNT(*) FROM AuditEvents;", audits),
                ("SELECT COUNT(*) FROM MutationReceipts;", receipts)),
            "mixed archive blocked batch leaves every member and durable write count unchanged");
        removal.Options.Single(x => x.PersonId == blocked).IsSelected = false;
        Require(removal.SelectedCount == 2 && !removal.HasPreview && !removal.IdentityReviewed &&
            !removal.AccountSuspensionAcknowledged && !removal.ConfirmCommand.CanExecute(null),
            "mixed archive selection change invalidates blocked preview and acknowledgements");
        ExecuteBoundButton(presenter, removal.PreviewCommand);
        await WaitForAsync(() => !removal.IsBusy);
        Require(removal.Preview is { CanApprove: true } approved && approved.Candidates.Count == 2 &&
            approved.PreviewToken != blockedToken && approved.BaseRevision == 2 &&
            approved.Candidates.Select(x => x.Member.PersonId).ToHashSet(StringComparer.Ordinal).SetEquals(eligible) &&
            !removal.CanConfirm, "mixed archive fresh canonical preview binds only two eligible identities");
        string token = removal.Preview!.PreviewToken;
        string[] ordered = removal.Preview.Candidates.Select(x => x.Member.PersonId).ToArray();
        await WaitForAsync(() => FindVisible<CheckBox>(presenter, b => Equals(b.Content, "راجعت هويات الأفراد المحددين وأثر الأرشفة")) is { IsEnabled: true });
        Acknowledge();
        Require(removal.CanConfirm, "mixed archive fresh dual acknowledgement authorizes exact eligible batch");
        ExecuteBoundButton(presenter, removal.ConfirmCommand);
        await WaitForAsync(() => !removal.IsBusy);
        Require(removal.Receipt is { } receipt && receipt.PreviewToken == token && receipt.BusinessDate == today &&
            receipt.ArchivedPersonIds.SequenceEqual(ordered) && !removal.HasUnverifiedCommit && !removal.CanConfirm,
            "mixed archive verified receipt contains both and only approved members");
        Require(await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM Persons WHERE PersonId IN ('PER-ARCHIVE-BATCH-1','PER-ARCHIVE-BATCH-2') AND OrganizationalStatus=4 AND ActiveFlag=0 AND RowVersion=2;", 2),
                ($"SELECT COUNT(*) FROM PersonAssignments WHERE PersonId IN ('PER-ARCHIVE-BATCH-1','PER-ARCHIVE-BATCH-2') AND ValidFromLocalDate='{prior}' AND ValidToLocalDate='{today}';", 2),
                ($"SELECT COUNT(*) FROM Persons WHERE PersonId='{blocked}' AND OrganizationalStatus=1 AND ActiveFlag=1 AND RowVersion=1;", 1),
                ($"SELECT COUNT(*) FROM PersonAssignments WHERE PersonId='{blocked}' AND ValidFromLocalDate='{today}' AND ValidToLocalDate IS NULL;", 1),
                ("SELECT COUNT(*) FROM PersonIdentityHistory WHERE PersonId LIKE 'PER-ARCHIVE-BATCH-%';", 3)),
            "mixed archive commits both eligible members and preserves excluded individual and history");
        ExecuteBoundButton(presenter, removal.CloseCommand);
        await WaitForAsync(() => !removal.IsOpen && admin.IsDataConnected && !admin.IsLoading &&
            admin.Rows.Count == 1 && admin.Rows[0].PersonId == blocked);
        Require(removal.Receipt is null && removal.Options.Count == 0, "mixed archive active roster reconciles excluded individual");
        await admin.SelectStatusAsync(4);
        await WaitForAsync(() => admin.IsDataConnected && !admin.IsLoading && admin.Rows.Count == 2);
        Require(admin.Rows.Select(x => x.PersonId).ToHashSet(StringComparer.Ordinal).SetEquals(eligible) &&
            admin.Rows.All(x => !x.Active && x.Revision == 2), "mixed archive archived roster reconciles both approved identities");
        Require(await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM Persons;", originalPeople + 3),
                ("SELECT COUNT(*) FROM AttendanceRecords;", attendance),
                ("SELECT COUNT(*) FROM AttendanceRevisions;", revisions),
                ("SELECT COUNT(*) FROM PersonnelMovements;", movements),
                ("SELECT COUNT(*) FROM AuditEvents;", audits + 2),
                ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='PERSON_ARCHIVE' AND TargetEntityId IN ('PER-ARCHIVE-BATCH-1','PER-ARCHIVE-BATCH-2');", 2),
                ("SELECT COUNT(*) FROM MutationReceipts;", receipts + 1)),
            "mixed archive writes exactly two audits and one atomic receipt without changing attendance or movement history");
        Console.WriteLine("NATIVE ROSTER ARCHIVE MIXED BATCH ACCEPTANCE PASS");
    }


    // Isolated fixture: real canonical logins, no fabricated privileged session.
    private static async Task ProbeArchiveRoleSessionAsync(ContentControl presenter, NativeShellViewModel vm,
        AlTamamDbContext db, BridgeSharedServices services, FixtureBackend backend, NativeOperationDrainGate operations)
    {
        const string target = "PER-ARCHIVE-ROLE-PROBE", number = "9259401";
        const string supervisorName = "archive-role-probe", supervisorId = "USR-ARCHIVE-ROLE-PROBE";
        const string reasonText = "مراجعة صلاحية الأرشفة الاختبارية";
        string prior = DateTime.Today.AddDays(-2).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        string now = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture);
        string secret = "AaZ123" + Convert.ToHexString(RandomNumberGenerator.GetBytes(12));
        var (hash, salt) = AlTamam.Infrastructure.Security.PasswordSecurity.HashPassword(secret);
        NativeIdentity founder = backend.LastIssued ?? throw new InvalidDataException("Missing founder identity.");
        using (var connection = db.CreateOpenConnection())
        using (var transaction = connection.BeginTransaction())
        using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = """
                INSERT INTO Persons(PersonId,CurrentVisibleName,NormalizedName,CurrentServiceNumberA,
                    NormalizedServiceNumberA,FirstRecordedLocalDate,FirstRecordedAtUtc,OrganizationalStatus,ActiveFlag,RowVersion)
                VALUES($id,'ARCHIVE ROLE TARGET','ARCHIVE ROLE TARGET',$number,$number,$prior,$now,1,1,1);
                INSERT INTO PersonIdentityHistory(PersonId,NameSnapshot,ServiceNumberASnapshot,ValidFromLocalDate,
                    ValidToLocalDate,ChangedByUserId,RecordedAtUtc,Reason)
                VALUES($id,'ARCHIVE ROLE TARGET',$number,$prior,NULL,$actor,$now,'Synthetic archive role fixture');
                INSERT INTO PersonAssignments(AssignmentId,PersonId,SiteId,ValidFromLocalDate,
                    ValidToLocalDate,SourceMovementId,CreatedAtUtc)
                VALUES('ASG-ARCHIVE-ROLE-PROBE',$id,'SITE-UNSPECIFIED',$prior,NULL,NULL,$now);
                INSERT INTO Users(UserId,LinkedPersonId,Username,NormalizedUsername,Role,
                    CredentialHash,PasswordSalt,RequiresFirstRunSetup,ActiveFlag,FailedLoginCount,
                    CreatedByUserId,CreatedByDisplaySnapshot,CreatedAtUtc,RowVersion)
                VALUES($user,'PER-ARCHIVE-BATCH-3',$username,$username,3,$hash,$salt,0,1,0,$actor,$display,$now,1);
                """;
            command.Parameters.AddWithValue("$id", target);
            command.Parameters.AddWithValue("$number", number);
            command.Parameters.AddWithValue("$prior", prior);
            command.Parameters.AddWithValue("$now", now);
            command.Parameters.AddWithValue("$actor", founder.UserId);
            command.Parameters.AddWithValue("$display", founder.Username);
            command.Parameters.AddWithValue("$user", supervisorId);
            command.Parameters.AddWithValue("$username", supervisorName);
            command.Parameters.AddWithValue("$hash", hash);
            command.Parameters.AddWithValue("$salt", salt);
            await command.ExecuteNonQueryAsync();
            transaction.Commit();
        }
        long receipts = await CountAsync(db, "SELECT COUNT(*) FROM MutationReceipts;");
        long archiveAudits = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='PERSON_ARCHIVE';");
        long suspensionAudits = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='USER_LIFECYCLE_SUSPEND';");
        long attendance = await CountAsync(db, "SELECT COUNT(*) FROM AttendanceRecords;");
        long revisions = await CountAsync(db, "SELECT COUNT(*) FROM AttendanceRevisions;");
        long movements = await CountAsync(db, "SELECT COUNT(*) FROM PersonnelMovements;");
        var admin = vm.Administration;
        await admin.SelectStatusAsync(1);
        await admin.SearchAsync(number);
        await WaitForAsync(() => ReferenceEquals(presenter.Content, admin) && admin.IsDataConnected &&
            !admin.IsLoading && admin.Rows.Count == 1 && admin.OpenRemovalCommand.CanExecute(null));
        Require(admin.Rows[0].PersonId == target && admin.Rows[0].Revision == 1,
            "archive role fixture exact eligible identity");
        var row = admin.Rows.Single();
        ExecuteBoundButton(presenter, admin.OpenRemovalCommand);
        var removal = admin.Removal;
        await WaitForAsync(() => removal.IsOpen && FindVisible<DataGrid>(presenter, g =>
            ReferenceEquals(g.ItemsSource, removal.Options)) is { IsVisible: true });
        removal.Options.Single().IsSelected = true;
        removal.Reason = reasonText;
        ExecuteBoundButton(presenter, removal.PreviewCommand);
        await WaitForAsync(() => !removal.IsBusy);
        Require(removal.Preview is { CanApprove: true } && removal.Preview.Candidates.Count == 1 &&
            removal.Preview.Candidates[0].Member.PersonId == target,
            "archive role founder obtains canonical eligible preview");
        var preview = removal.Preview!;
        removal.IdentityReviewed = true;
        removal.AccountSuspensionAcknowledged = true;
        Require(removal.CanConfirm, "archive role founder dual approval is ready before logout");
        await vm.LogoutAsync();
        Require(!vm.IsAuthenticated && !removal.IsOpen && removal.Options.Count == 0 &&
            !removal.HasPreview && removal.Receipt is null && !removal.IdentityReviewed &&
            !removal.AccountSuspensionAcknowledged && !removal.ConfirmCommand.CanExecute(null) &&
            await services.ResolveSessionAsync(founder.SessionNonce, CancellationToken.None) is null,
            "archive role logout revokes founder and scrubs approved review");
        await removal.ConfirmAsync();
        await removal.PreviewAsync();
        var adapter = new NativeSqlCipherDashboardReader(services, db, operations);
        async Task ExpectDeniedAsync(Func<Task> attempt, string evidence)
        {
            bool denied = false;
            try { await attempt(); }
            catch (UnauthorizedAccessException) { denied = true; }
            Require(denied, evidence);
        }
        var members = preview.Candidates.Select(x => x.Member).ToArray();
        await ExpectDeniedAsync(async () => { await adapter.CommitRosterRemovalAsync(founder, preview, reasonText, Guid.NewGuid().ToString("N")); },
            "archive role revoked founder preview cannot commit through real adapter");
        Require(await vm.LoginAsync(supervisorName, secret) && vm.IsAuthenticated &&
            vm.ActiveRole == UserRole.Supervisor && backend.LastIssued is { Role: UserRole.Supervisor },
            "archive role actual canonical supervisor login succeeds");
        var supervisor = backend.LastIssued!;
        Require(!vm.NavigateCommand.CanExecute(NativeScreen.Administration) &&
            !admin.OpenRemovalCommand.CanExecute(null) && !removal.CanOpen,
            "archive role supervisor cannot navigate or open removal");
        Require(!admin.OpenSeparationCommand.CanExecute(row) &&
            !admin.OpenArchivedReturnCommand.CanExecute(row) &&
            !admin.OpenSeparationArchiveCommand.CanExecute(null) &&
            !admin.Separation.PreviewCommand.CanExecute(null) &&
            !admin.Separation.ConfirmCommand.CanExecute(null) &&
            !admin.Return.PreviewCommand.CanExecute(null) &&
            !admin.Return.ConfirmCommand.CanExecute(null),
            "separation and return supervisor commands denied in actual session");
        admin.OpenSeparationCommand.Execute(row);
        admin.OpenArchivedReturnCommand.Execute(row);
        Require(!admin.Separation.IsOpen && !admin.Return.IsOpen &&
            !admin.SeparationArchive.IsOpen && !admin.Separation.HasPreview && !admin.Return.HasPreview,
            "separation and return denied commands leave review closed");
        Console.WriteLine("NATIVE SEPARATION RETURN SUPERVISOR ROLE ACCEPTANCE PASS");
        vm.NavigateCommand.Execute(NativeScreen.Administration);
        removal.Open(new[] { row });
        await removal.PreviewAsync();
        await removal.ConfirmAsync();
        Require(!ReferenceEquals(presenter.Content, admin) && !removal.IsOpen &&
            removal.Options.Count == 0 && removal.Preview is null && removal.Receipt is null,
            "archive role direct stale UI calls expose no administration or approval");
        await ExpectDeniedAsync(async () => { await adapter.PreviewRosterRemovalAsync(supervisor, members); },
            "archive role supervisor direct adapter preview denied");
        await ExpectDeniedAsync(async () => { await adapter.CommitRosterRemovalAsync(supervisor, preview, reasonText, Guid.NewGuid().ToString("N")); },
            "archive role supervisor direct adapter commit denied");
        await ExpectDeniedAsync(async () => { await adapter.PreviewRosterRemovalAsync(supervisor with { Role = UserRole.GeneralAdministration }, members); },
            "archive role forged privileged role cannot override stored supervisor role");
        Require(await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM Persons WHERE PersonId='PER-ARCHIVE-ROLE-PROBE' AND ActiveFlag=1 AND RowVersion=1 AND OrganizationalStatus=1;", 1),
                ("SELECT COUNT(*) FROM PersonAssignments WHERE PersonId='PER-ARCHIVE-ROLE-PROBE' AND ValidToLocalDate IS NULL;", 1),
                ("SELECT COUNT(*) FROM PersonIdentityHistory WHERE PersonId='PER-ARCHIVE-ROLE-PROBE';", 1),
                ("SELECT COUNT(*) FROM MutationReceipts;", receipts),
                ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='PERSON_ARCHIVE';", archiveAudits),
                ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='USER_LIFECYCLE_SUSPEND';", suspensionAudits),
                ("SELECT COUNT(*) FROM AttendanceRecords;", attendance),
                ("SELECT COUNT(*) FROM AttendanceRevisions;", revisions),
                ("SELECT COUNT(*) FROM PersonnelMovements;", movements)),
            "archive role rejected attempts preserve roster history and mutation evidence");
        await vm.LogoutAsync();
        Require(await services.ResolveSessionAsync(supervisor.SessionNonce, CancellationToken.None) is null &&
            !vm.IsAuthenticated, "archive role supervisor logout revokes actual session");
        Console.WriteLine("NATIVE ROSTER ARCHIVE ROLE SESSION ACCEPTANCE PASS");
        await ProbeOrdinaryAdministratorArchiveAsync(presenter, vm, db, services, backend, operations, founder, preview);
    }


    private static async Task ProbeOrdinaryAdministratorArchiveAsync(ContentControl presenter, NativeShellViewModel vm,
        AlTamamDbContext db, BridgeSharedServices services, FixtureBackend backend, NativeOperationDrainGate operations,
        NativeIdentity founder, NativeRosterRemovalPreview oldPreview)
    {
        const string accountId = "USR-ARCHIVE-ORDINARY-PROBE", username = "archive-ordinary-probe";
        const string target = "PER-ARCHIVE-ROLE-PROBE", number = "9259401";
        const string reasonText = "أرشفة موثقة بواسطة الإدارة العادية";
        string prior = DateTime.Today.AddDays(-2).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        string today = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        string now = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture);
        string secret = "AaZ123" + Convert.ToHexString(RandomNumberGenerator.GetBytes(12));
        var (hash, salt) = AlTamam.Infrastructure.Security.PasswordSecurity.HashPassword(secret);
        using (var connection = db.CreateOpenConnection())
        using (var transaction = connection.BeginTransaction())
        using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = """
                INSERT INTO Persons(PersonId,CurrentVisibleName,NormalizedName,CurrentServiceNumberA,
                    NormalizedServiceNumberA,FirstRecordedLocalDate,FirstRecordedAtUtc,OrganizationalStatus,ActiveFlag,RowVersion)
                VALUES('PER-ARCHIVE-ORDINARY-ACTOR','ARCHIVE ORDINARY ACTOR','ARCHIVE ORDINARY ACTOR','9259402','9259402',$prior,$now,1,1,1);
                INSERT INTO PersonIdentityHistory(PersonId,NameSnapshot,ServiceNumberASnapshot,ValidFromLocalDate,
                    ValidToLocalDate,ChangedByUserId,RecordedAtUtc,Reason)
                VALUES('PER-ARCHIVE-ORDINARY-ACTOR','ARCHIVE ORDINARY ACTOR','9259402',$prior,NULL,$actor,$now,'Synthetic ordinary archive role');
                INSERT INTO PersonAssignments(AssignmentId,PersonId,SiteId,ValidFromLocalDate,
                    ValidToLocalDate,SourceMovementId,CreatedAtUtc)
                VALUES('ASG-ARCHIVE-ORDINARY-ACTOR','PER-ARCHIVE-ORDINARY-ACTOR','SITE-UNSPECIFIED',$prior,NULL,NULL,$now);
                INSERT INTO Users(UserId,LinkedPersonId,Username,NormalizedUsername,Role,
                    CredentialHash,PasswordSalt,RequiresFirstRunSetup,ActiveFlag,FailedLoginCount,
                    CreatedByUserId,CreatedByDisplaySnapshot,CreatedAtUtc,RowVersion)
                VALUES($user,'PER-ARCHIVE-ORDINARY-ACTOR',$username,$username,$role,$hash,$salt,0,1,0,$actor,$display,$now,1);
                """;
            command.Parameters.AddWithValue("$prior", prior);
            command.Parameters.AddWithValue("$now", now);
            command.Parameters.AddWithValue("$actor", founder.UserId);
            command.Parameters.AddWithValue("$display", founder.Username);
            command.Parameters.AddWithValue("$user", accountId);
            command.Parameters.AddWithValue("$username", username);
            command.Parameters.AddWithValue("$role", (int)UserRole.OrdinaryAdministration);
            command.Parameters.AddWithValue("$hash", hash);
            command.Parameters.AddWithValue("$salt", salt);
            await command.ExecuteNonQueryAsync();
            transaction.Commit();
        }
        long receipts = await CountAsync(db, "SELECT COUNT(*) FROM MutationReceipts;");
        long archiveAudits = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='PERSON_ARCHIVE';");
        long suspensionAudits = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='USER_LIFECYCLE_SUSPEND';");
        long attendance = await CountAsync(db, "SELECT COUNT(*) FROM AttendanceRecords;");
        long revisions = await CountAsync(db, "SELECT COUNT(*) FROM AttendanceRevisions;");
        long movements = await CountAsync(db, "SELECT COUNT(*) FROM PersonnelMovements;");
        Require(await vm.LoginAsync(username, secret) && vm.IsAuthenticated &&
            vm.ActiveRole == UserRole.OrdinaryAdministration && backend.LastIssued is { Role: UserRole.OrdinaryAdministration },
            "ordinary archive actual canonical administrator login succeeds");
        var actor = backend.LastIssued!;
        Require(actor.UserId == accountId && actor.SessionNonce != founder.SessionNonce,
            "ordinary archive distinct durable identity and nonce");
        var adapter = new NativeSqlCipherDashboardReader(services, db, operations);
        bool staleRejected = false;
        try { await adapter.CommitRosterRemovalAsync(actor, oldPreview, reasonText, Guid.NewGuid().ToString("N")); }
        catch (InvalidDataException) { staleRejected = true; }
        Require(staleRejected && await CountAsync(db, "SELECT COUNT(*) FROM MutationReceipts;") == receipts &&
            await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='PERSON_ARCHIVE';", archiveAudits),
                ("SELECT COUNT(*) FROM Persons WHERE PersonId='PER-ARCHIVE-ROLE-PROBE' AND ActiveFlag=1 AND RowVersion=1;", 1)),
            "ordinary archive refuses previous founder approval without writes");
        await RecordProbeOperatorActionAsync(vm, "ordinary administrator native archive");
        Require(vm.NavigateCommand.CanExecute(NativeScreen.Administration), "ordinary archive authorized navigation");
        vm.NavigateCommand.Execute(NativeScreen.Administration);
        var admin = vm.Administration;
        await WaitForAsync(() => ReferenceEquals(presenter.Content, admin) && admin.IsDataConnected && !admin.IsLoading &&
            FindVisual<NativePersonnelDirectoryView>(presenter) is { IsLoaded: true, IsVisible: true });
        await admin.SelectSiteAsync("");
        await admin.SelectStatusAsync(1);
        await admin.SearchAsync(number);
        await WaitForAsync(() => admin.IsDataConnected && !admin.IsLoading && admin.Rows.Count == 1 && admin.OpenRemovalCommand.CanExecute(null));
        Require(admin.Rows[0].PersonId == target && admin.Rows[0].Revision == 1, "ordinary archive exact still-active target");
        ExecuteBoundButton(presenter, admin.OpenRemovalCommand);
        var removal = admin.Removal;
        await WaitForAsync(() => removal.IsOpen && FindVisible<DataGrid>(presenter, g => ReferenceEquals(g.ItemsSource, removal.Options)) is { IsVisible: true });
        Require(removal.SelectedCount == 0 && !removal.HasPreview && !removal.IdentityReviewed &&
            !removal.AccountSuspensionAcknowledged, "ordinary archive no inherited selection or approval");
        removal.Options.Single().IsSelected = true;
        removal.Reason = reasonText;
        ExecuteBoundButton(presenter, removal.PreviewCommand);
        await WaitForAsync(() => !removal.IsBusy);
        Require(removal.Preview is { CanApprove: true } fresh && fresh.SessionNonce == actor.SessionNonce &&
            fresh.Candidates.Count == 1 && fresh.Candidates[0].Member.PersonId == target &&
            !removal.CanConfirm, "ordinary archive fresh canonical session-bound preview");
        var token = removal.Preview!.PreviewToken;
        await ProbeArchiveReviewLayoutAsync(presenter, removal);
        var identity = FindVisible<CheckBox>(presenter, b => Equals(b.Content, "راجعت هويات الأفراد المحددين وأثر الأرشفة"));
        var account = FindVisible<CheckBox>(presenter, b => Equals(b.Content, "أقر بتعليق الحسابات المرتبطة بالأفراد"));
        Require(identity is { IsEnabled: true } && account is { IsEnabled: true }, "archive visual actual acknowledgement controls");
        identity!.SetCurrentValue(CheckBox.IsCheckedProperty, true);
        identity.GetBindingExpression(CheckBox.IsCheckedProperty)!.UpdateSource();
        Require(removal.IdentityReviewed && !removal.CanConfirm, "ordinary archive single acknowledgement insufficient");
        account!.SetCurrentValue(CheckBox.IsCheckedProperty, true);
        account.GetBindingExpression(CheckBox.IsCheckedProperty)!.UpdateSource();
        Require(removal.AccountSuspensionAcknowledged && removal.CanConfirm, "ordinary archive fresh dual approval authorizes commit");
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Require(FindVisible<Button>(presenter, b => ReferenceEquals(b.Command, removal.ConfirmCommand)) is { IsEnabled: true },
            "archive visual actual confirmation enabled only after both acknowledgements");
        Console.WriteLine("NATIVE ROSTER ARCHIVE REVIEW LAYOUT ACCEPTANCE PASS");
        ExecuteBoundButton(presenter, removal.ConfirmCommand);
        await WaitForAsync(() => !removal.IsBusy);
        Require(removal.Receipt is { } receipt && receipt.PreviewToken == token && receipt.BusinessDate == today &&
            receipt.ArchivedPersonIds.SequenceEqual(new[] { target }) && !removal.HasUnverifiedCommit &&
            !removal.CanConfirm, "ordinary archive verified exact canonical receipt");
        Require(await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM Persons WHERE PersonId='PER-ARCHIVE-ROLE-PROBE' AND OrganizationalStatus=4 AND ActiveFlag=0 AND RowVersion=2;", 1),
                ($"SELECT COUNT(*) FROM PersonAssignments WHERE PersonId='{target}' AND ValidFromLocalDate='{prior}' AND ValidToLocalDate='{today}';", 1),
                ("SELECT COUNT(*) FROM PersonIdentityHistory WHERE PersonId='PER-ARCHIVE-ROLE-PROBE';", 1),
                ("SELECT COUNT(*) FROM Users WHERE UserId='USR-ARCHIVE-ORDINARY-PROBE' AND ActiveFlag=1 AND RowVersion=1;", 1),
                ("SELECT COUNT(*) FROM MutationReceipts;", receipts + 1),
                ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='PERSON_ARCHIVE';", archiveAudits + 1),
                ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='USER_LIFECYCLE_SUSPEND';", suspensionAudits),
                ("SELECT COUNT(*) FROM AttendanceRecords;", attendance),
                ("SELECT COUNT(*) FROM AttendanceRevisions;", revisions),
                ("SELECT COUNT(*) FROM PersonnelMovements;", movements)) &&
            await services.ResolveSessionAsync(actor.SessionNonce, CancellationToken.None) is not null,
            "ordinary archive exact durable write preserves actor and historical records");
        ExecuteBoundButton(presenter, removal.CloseCommand);
        await WaitForAsync(() => !removal.IsOpen && admin.IsDataConnected && !admin.IsLoading && admin.Rows.Count == 0);
        await admin.SelectStatusAsync(4);
        await WaitForAsync(() => admin.IsDataConnected && !admin.IsLoading && admin.Rows.Count == 1);
        Require(admin.Rows[0].PersonId == target && !admin.Rows[0].Active && admin.Rows[0].Revision == 2 &&
            !admin.OpenRemovalCommand.CanExecute(null), "ordinary archive reconciles archived roster and denies repeat");
        await vm.LogoutAsync();
        Require(!vm.IsAuthenticated && await services.ResolveSessionAsync(actor.SessionNonce, CancellationToken.None) is null &&
            !removal.IsOpen && removal.Options.Count == 0 && removal.Receipt is null,
            "ordinary archive logout revokes session and clears evidence");
        Console.WriteLine("NATIVE ROSTER ARCHIVE ORDINARY ADMIN ACCEPTANCE PASS");
    }


    // Actual arranged WPF review controls, not a screenshot or physical-machine UAT.
    private static async Task ProbeArchiveReviewLayoutAsync(ContentControl presenter, NativeRosterRemovalViewModel removal)
    {
        var window = Window.GetWindow(presenter) ?? throw new InvalidDataException("Archive review window missing.");
        double originalWidth = window.Width, originalHeight = window.Height;
        bool WithinPresenter(FrameworkElement control)
        {
            if (!control.IsLoaded || !control.IsVisible || control.ActualWidth <= 0 || control.ActualHeight <= 0)
                return false;
            Rect bounds = control.TransformToAncestor(presenter).TransformBounds(
                new Rect(0, 0, control.ActualWidth, control.ActualHeight));
            return bounds.Left >= -1 && bounds.Top >= -1 &&
                bounds.Right <= presenter.ActualWidth + 1 && bounds.Bottom <= presenter.ActualHeight + 1;
        }
        try
        {
            foreach (var size in new[] { (Width: 1200d, Height: 760d), (Width: 1024d, Height: 720d) })
            {
                window.Width = size.Width;
                window.Height = size.Height;
                window.UpdateLayout();
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                var options = FindVisible<DataGrid>(presenter, g => ReferenceEquals(g.ItemsSource, removal.Options));
                var candidates = FindVisible<DataGrid>(presenter, g => ReferenceEquals(g.ItemsSource, removal.Candidates));
                var reason = FindVisible<TextBox>(presenter, t => ReferenceEquals(t.DataContext, removal) &&
                    t.GetBindingExpression(TextBox.TextProperty) is not null);
                var identity = FindVisible<CheckBox>(presenter, b => Equals(b.Content, "راجعت هويات الأفراد المحددين وأثر الأرشفة"));
                var account = FindVisible<CheckBox>(presenter, b => Equals(b.Content, "أقر بتعليق الحسابات المرتبطة بالأفراد"));
                var preview = FindVisible<Button>(presenter, b => ReferenceEquals(b.Command, removal.PreviewCommand));
                var confirm = FindVisible<Button>(presenter, b => ReferenceEquals(b.Command, removal.ConfirmCommand));
                var close = FindVisible<Button>(presenter, b => ReferenceEquals(b.Command, removal.CloseCommand));
                Require(options is not null && candidates is not null && reason is not null && identity is not null &&
                    account is not null && preview is not null && confirm is not null && close is not null,
                    "archive visual all review controls realized");
                FrameworkElement[] controls = [options!, candidates!, reason!, identity!, account!, preview!, confirm!, close!];
                Require(controls.All(c => c.FlowDirection == FlowDirection.RightToLeft && WithinPresenter(c)),
                    "archive visual RTL controls fit arranged presenter at " + size.Width + "x" + size.Height);
                Require(options!.Items.Count == 1 && candidates!.Items.Count == 1 && candidates.IsReadOnly &&
                    options.Columns.Select(c => c.Header?.ToString()).SequenceEqual(new[] { "اختيار", "الرقم (ع)", "الرتبة", "الاسم" }) &&
                    candidates.Columns.Select(c => c.Header?.ToString()).SequenceEqual(new[] { "الاسم", "الموقع", "أيام التحضير", "مانع الأرشفة" }),
                    "archive visual exact Arabic selection and review column headers");
                Require(reason!.IsEnabled && reason.MaxLength == 1000 && identity!.IsEnabled && account!.IsEnabled &&
                    identity.IsChecked == false && account.IsChecked == false && preview!.IsEnabled && close!.IsEnabled &&
                    !confirm!.IsEnabled && !removal.CanConfirm && removal.HasPreview,
                    "archive visual resize preserves fresh preview and disabled confirmation");
            }
        }
        finally
        {
            window.Width = originalWidth;
            window.Height = originalHeight;
            window.UpdateLayout();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        }
    }


    // Run before archive role fixtures, using the three real UI-created people and
    // their existing attendance. Keep the long movement/report partition unchanged.
    private static async Task ProbeBulkInternalTransferAcceptanceAsync(ContentControl presenter,
        NativeShellViewModel vm, AlTamamDbContext db)
    {
        const string source = "SITE-UNSPECIFIED", destinationName = "موقع النقل الجماعي الاختباري";
        var admin = vm.Administration;
        Require(admin.SelectedSiteId == "" && admin.Rows.Count == 3 &&
            !admin.OpenBulkInternalTransferCommand.CanExecute(null) &&
            FindVisible<Button>(presenter, b => ReferenceEquals(b.Command, admin.OpenBulkInternalTransferCommand)) is { IsEnabled: false },
            "bulk transfer all-sites entry denied");
        admin.OpenBulkInternalTransferCommand.Execute(null);
        Require(!admin.BulkMovement.IsOpen, "bulk transfer direct all-sites entry denied");
        await RecordProbeOperatorActionAsync(vm, "bulk internal transfer create destination");
        ExecuteBoundButton(presenter, admin.OpenSiteCatalogCommand);
        var catalog = admin.SiteCatalog;
        await WaitForAsync(() => catalog.IsOpen && !catalog.IsBusy && catalog.CanRead);
        ExecuteBoundButton(presenter, catalog.CreateCommand);
        await WaitForAsync(() => catalog.IsCreating && FindVisible<TextBox>(presenter,
            t => System.Windows.Automation.AutomationProperties.GetName(t) == "اسم الموقع الجديد") is not null);
        EnterText(presenter, "اسم الموقع الجديد", destinationName);
        ExecuteBoundButton(presenter, catalog.ReviewCommand);
        Require(catalog.IsReviewing && catalog.CanConfirm, "bulk transfer destination catalogue review");
        ExecuteBoundButton(presenter, catalog.ConfirmCommand);
        await WaitForAsync(() => !catalog.IsBusy);
        Require(catalog.Receipt is { Revision: 1 } && catalog.Receipt.Name == destinationName &&
            !catalog.HasUnverifiedCommit, "bulk transfer destination canonical receipt");
        string destination = catalog.Receipt!.SiteId;
        ExecuteBoundButton(presenter, catalog.CloseCommand);
        await WaitForAsync(() => !catalog.IsOpen && admin.IsDataConnected && !admin.IsLoading &&
            admin.Rows.Count == 3 && admin.SiteOptions.Any(x => x.SiteId == destination));
        await RecordProbeOperatorActionAsync(vm, "bulk internal transfer explicit source");
        await admin.SelectSiteAsync(source);
        await WaitForAsync(() => admin.SelectedSiteId == source && admin.IsDataConnected && !admin.IsLoading &&
            admin.Rows.Count == 3 && admin.OpenBulkInternalTransferCommand.CanExecute(null));
        var selected = admin.Rows.Where(x => x.ServiceNumberA is "923451" or "923452").Select(x => x.PersonId)
            .ToHashSet(StringComparer.Ordinal);
        Require(selected.Count == 2, "bulk transfer fixture exact two prepared people");
        long moves = await CountAsync(db, "SELECT COUNT(*) FROM PersonnelMovements;");
        long receipts = await CountAsync(db, "SELECT COUNT(*) FROM MutationReceipts;");
        long audits = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;");
        long attendance = await CountAsync(db, "SELECT COUNT(*) FROM AttendanceRecords;");
        long revisions = await CountAsync(db, "SELECT COUNT(*) FROM AttendanceRevisions;");
        ExecuteBoundButton(presenter, admin.OpenBulkInternalTransferCommand);
        var bulk = admin.BulkMovement;
        await WaitForAsync(() => bulk.IsOpen && FindVisible<DataGrid>(presenter, g =>
            ReferenceEquals(g.ItemsSource, bulk.Options)) is not null);
        var grid = FindVisible<DataGrid>(presenter, g => ReferenceEquals(g.ItemsSource, bulk.Options))!;
        Require(grid.FlowDirection == FlowDirection.RightToLeft && grid.Items.Count == 3 &&
            bulk.Options.Select(x => x.PersonId).ToHashSet(StringComparer.Ordinal).SetEquals(admin.Rows.Select(x => x.PersonId)) &&
            bulk.SourceSiteId == source && bulk.SelectedCount == 0 && !bulk.CanPreview && !bulk.CanConfirm,
            "bulk transfer actual RTL current-page options and no implicit selection");
        var target = FindVisible<ComboBox>(presenter, c =>
            System.Windows.Automation.AutomationProperties.GetName(c) == "موقع الوجهة للنقل الجماعي الداخلي")!;
        Require(target is { IsEnabled: true } && bulk.SiteOptions.All(x => x.SiteId != source),
            "bulk transfer excludes source from actual destination picker");
        grid.SelectedItem = bulk.Options.Single(x => !selected.Contains(x.PersonId));
        Require(bulk.SelectedCount == 0, "bulk transfer row highlight is not approval");
        foreach (var option in bulk.Options.Where(x => selected.Contains(x.PersonId))) option.IsSelected = true;
        bulk.DestinationSiteId = source;
        Require(!bulk.CanPreview && !bulk.CanConfirm, "bulk transfer same-source destination rejected");
        target.SetCurrentValue(System.Windows.Controls.Primitives.Selector.SelectedValueProperty, destination);
        target.GetBindingExpression(System.Windows.Controls.Primitives.Selector.SelectedValueProperty)!.UpdateSource();
        Require(bulk.SelectedCount == 2 && bulk.DestinationSiteId == destination && bulk.CanPreview && !bulk.CanConfirm,
            "bulk transfer exact selection and destination require preview");
        ExecuteBoundButton(presenter, bulk.PreviewCommand);
        await WaitForAsync(() => !bulk.IsBusy);
        Require(bulk.Preview is { } first && first.Persons.Count == 2 &&
            selected.SetEquals(first.Persons.Select(x => x.PersonId)) && first.Draft.SourceSiteId == source &&
            first.Draft.DestinationSiteId == destination && !bulk.ReviewAcknowledged && !bulk.CanConfirm,
            "bulk transfer canonical exact preview without consent: " + bulk.Error);
        await WaitForAsync(() => FindVisible<CheckBox>(presenter, b =>
            System.Windows.Automation.AutomationProperties.GetName(b) == "إقرار صريح بهوية جميع الأفراد المحددين والوجهة") is { IsEnabled: true });
        var consent = FindVisible<CheckBox>(presenter, b =>
            System.Windows.Automation.AutomationProperties.GetName(b) == "إقرار صريح بهوية جميع الأفراد المحددين والوجهة")!;
        consent.SetCurrentValue(CheckBox.IsCheckedProperty, true);
        consent.GetBindingExpression(CheckBox.IsCheckedProperty)!.UpdateSource();
        Require(bulk.ReviewAcknowledged && bulk.CanConfirm, "bulk transfer actual bound consent enables approval");
        var changed = bulk.Options.First(x => x.IsSelected);
        changed.IsSelected = false;
        Require(!bulk.HasPreview && !bulk.ReviewAcknowledged && !bulk.CanConfirm &&
            await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM PersonnelMovements;", moves),
                ("SELECT COUNT(*) FROM MutationReceipts;", receipts),
                ("SELECT COUNT(*) FROM AuditEvents;", audits)),
            "bulk transfer selection change invalidates preview and consent without writes");
        changed.IsSelected = true;
        ExecuteBoundButton(presenter, bulk.PreviewCommand);
        await WaitForAsync(() => !bulk.IsBusy);
        Require(bulk.Preview is { } fresh && fresh.Persons.Count == 2 &&
            selected.SetEquals(fresh.Persons.Select(x => x.PersonId)) &&
            fresh.Draft.DestinationSiteId == destination && !bulk.ReviewAcknowledged && !bulk.CanConfirm,
            "bulk transfer fresh exact batch requires fresh consent: " + bulk.Error);
        await WaitForAsync(() => FindVisible<CheckBox>(presenter, b =>
            System.Windows.Automation.AutomationProperties.GetName(b) == "إقرار صريح بهوية جميع الأفراد المحددين والوجهة") is { IsEnabled: true });
        consent = FindVisible<CheckBox>(presenter, b =>
            System.Windows.Automation.AutomationProperties.GetName(b) == "إقرار صريح بهوية جميع الأفراد المحددين والوجهة")!;
        consent.SetCurrentValue(CheckBox.IsCheckedProperty, true);
        consent.GetBindingExpression(CheckBox.IsCheckedProperty)!.UpdateSource();
        Require(bulk.CanConfirm, "bulk transfer fresh reviewed batch ready");
        ExecuteBoundButton(presenter, bulk.ConfirmCommand);
        await WaitForAsync(() => !bulk.IsBusy);
        Require(bulk.Receipt is { Count: 2 } receipt && receipt.DestinationName == destinationName &&
            !bulk.HasUnverifiedCommit && !bulk.CanConfirm,
            "bulk transfer one verified two-person receipt: " + bulk.Error);
        Require(await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM PersonnelMovements;", moves + 2),
                ("SELECT COUNT(*) FROM MutationReceipts;", receipts + 1),
                ("SELECT COUNT(*) FROM AuditEvents;", audits + 2),
                ("SELECT COUNT(*) FROM AttendanceRecords;", attendance),
                ("SELECT COUNT(*) FROM AttendanceRevisions;", revisions),
                ("SELECT COUNT(*) FROM AttendanceRecords WHERE SiteIdAtEffectiveDate='SITE-UNSPECIFIED' AND StatusId='STS-ABSENT' AND RevisionNumber=2;", 2),
                ("SELECT COUNT(*) FROM PersonnelMovements m JOIN Persons p ON p.PersonId=m.PersonId WHERE p.CurrentServiceNumberA IN ('923451','923452') AND m.MovementType=1 AND m.SourceSiteId='SITE-UNSPECIFIED' AND m.DestinationSiteId=(SELECT SiteId FROM Sites WHERE VisibleName='موقع النقل الجماعي الاختباري');", 2),
                ("SELECT COUNT(*) FROM PersonAssignments a JOIN Persons p ON p.PersonId=a.PersonId WHERE p.CurrentServiceNumberA IN ('923451','923452') AND a.ValidToLocalDate IS NULL AND a.SiteId=(SELECT SiteId FROM Sites WHERE VisibleName='موقع النقل الجماعي الاختباري');", 2),
                ("SELECT COUNT(*) FROM PersonAssignments a JOIN Persons p ON p.PersonId=a.PersonId WHERE p.CurrentServiceNumberA='923453' AND a.ValidToLocalDate IS NULL AND a.SiteId='SITE-UNSPECIFIED';", 1)),
            "bulk transfer durable exact two movements one receipt and preserved attendance and excluded assignment");
        ExecuteBoundButton(presenter, bulk.CloseCommand);
        await WaitForAsync(() => !bulk.IsOpen && admin.IsDataConnected && !admin.IsLoading &&
            admin.Rows.Count == 1 && admin.Rows[0].ServiceNumberA == "923453");
        Require(bulk.Options.Count == 0 && bulk.Preview is null && bulk.Receipt is null &&
            bulk.SelectedCount == 0 && !bulk.ReviewAcknowledged && !bulk.CanConfirm,
            "bulk transfer close scrubs approved identities");
        await admin.SelectSiteAsync(destination);
        await WaitForAsync(() => admin.IsDataConnected && !admin.IsLoading && admin.Rows.Count == 2 &&
            selected.SetEquals(admin.Rows.Select(x => x.PersonId)));
        await admin.SelectSiteAsync("");
        await WaitForAsync(() => admin.IsDataConnected && !admin.IsLoading && admin.Rows.Count == 3);
        Console.WriteLine("NATIVE BULK INTERNAL TRANSFER ATOMIC ACCEPTANCE PASS");
    }


    // Independent disposable SQLCipher fixture: canonical founder session and real
    // attendance; linked account/session rows are synthetic, not concurrent sign-ins.
    private static async Task ProbeBulkExternalTransferAcceptanceAsync(ContentControl presenter,
        NativeShellViewModel vm, AlTamamDbContext db, BridgeSharedServices services, NativeIdentity actor)
    {
        const string source = "SITE-UNSPECIFIED", destination = "جهة النقل الجماعي الخارجي الاختبارية";
        var admin = vm.Administration;
        Require(admin.SelectedSiteId == "" && admin.Rows.Count == 3 &&
            !admin.OpenBulkExternalTransferCommand.CanExecute(null) &&
            FindVisible<Button>(presenter, b => ReferenceEquals(b.Command, admin.OpenBulkExternalTransferCommand)) is { IsEnabled: false },
            "external batch all-sites actual entry denied");
        admin.OpenBulkExternalTransferCommand.Execute(null);
        Require(!admin.BulkExternalMovement.IsOpen, "external batch direct all-sites entry denied");
        await RecordProbeOperatorActionAsync(vm, "external batch explicit source");
        await admin.SelectSiteAsync(source);
        await WaitForAsync(() => admin.SelectedSiteId == source && admin.IsDataConnected && !admin.IsLoading &&
            admin.Rows.Count == 3 && admin.OpenBulkExternalTransferCommand.CanExecute(null));
        var selected = admin.Rows.Where(x => x.ServiceNumberA is "923451" or "923452").Select(x => x.PersonId)
            .ToHashSet(StringComparer.Ordinal);
        Require(selected.Count == 2, "external batch exact two prepared identities");
        var nonces = new List<string>();
        var now = DateTimeOffset.UtcNow;
        var (hash, salt) = AlTamam.Infrastructure.Security.PasswordSecurity.HashPassword(
            "AaZ123" + Convert.ToHexString(RandomNumberGenerator.GetBytes(12)));
        using (var connection = db.CreateOpenConnection())
        using (var transaction = connection.BeginTransaction())
        using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = """
                INSERT INTO Users(UserId,LinkedPersonId,Username,NormalizedUsername,Role,
                    CredentialHash,PasswordSalt,RequiresFirstRunSetup,ActiveFlag,FailedLoginCount,
                    CreatedByUserId,CreatedByDisplaySnapshot,CreatedAtUtc,RowVersion)
                VALUES($account,$person,$username,$username,3,$hash,$salt,0,1,0,$actor,$display,$now,1);
                INSERT INTO UserSessions(SessionNonce,UserId,Role,IssuedAtUtc,ExpiresAtUtc,RevokedFlag)
                SELECT $nonce,$account,3,$now,$expires,0 WHERE $selected=1;
                """;
            command.Parameters.AddWithValue("$account", "");
            command.Parameters.AddWithValue("$person", "");
            command.Parameters.AddWithValue("$username", "");
            command.Parameters.AddWithValue("$nonce", "");
            command.Parameters.AddWithValue("$selected", 0);
            command.Parameters.AddWithValue("$hash", hash);
            command.Parameters.AddWithValue("$salt", salt);
            command.Parameters.AddWithValue("$actor", actor.UserId);
            command.Parameters.AddWithValue("$display", actor.Username);
            command.Parameters.AddWithValue("$now", now.ToString("O", CultureInfo.InvariantCulture));
            command.Parameters.AddWithValue("$expires", now.AddMinutes(10).ToString("O", CultureInfo.InvariantCulture));
            foreach (var row in admin.Rows)
            {
                bool included = selected.Contains(row.PersonId);
                string nonce = Guid.NewGuid().ToString("N");
                command.Parameters["$account"].Value = "USR-EXTERNAL-BATCH-" + row.ServiceNumberA;
                command.Parameters["$person"].Value = row.PersonId;
                command.Parameters["$username"].Value = "external-batch-" + row.ServiceNumberA;
                command.Parameters["$nonce"].Value = nonce;
                command.Parameters["$selected"].Value = included ? 1 : 0;
                await command.ExecuteNonQueryAsync();
                if (included) nonces.Add(nonce);
            }
            transaction.Commit();
        }
        Require(nonces.Count == 2 &&
            await CountAsync(db, "SELECT COUNT(*) FROM Users WHERE UserId LIKE 'USR-EXTERNAL-BATCH-%' AND ActiveFlag=1 AND RowVersion=1;") == 3,
            "external batch seeded three active linked accounts and two sessions");
        foreach (string nonce in nonces)
            Require(await services.ResolveSessionAsync(nonce) is not null, "external batch linked session resolves before transfer");
        long moves = await CountAsync(db, "SELECT COUNT(*) FROM PersonnelMovements;");
        long receipts = await CountAsync(db, "SELECT COUNT(*) FROM MutationReceipts;");
        long audits = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;");
        long attendance = await CountAsync(db, "SELECT COUNT(*) FROM AttendanceRecords;");
        long revisions = await CountAsync(db, "SELECT COUNT(*) FROM AttendanceRevisions;");
        ExecuteBoundButton(presenter, admin.OpenBulkExternalTransferCommand);
        var bulk = admin.BulkExternalMovement;
        await WaitForAsync(() => bulk.IsOpen && FindVisible<DataGrid>(presenter, g =>
            ReferenceEquals(g.ItemsSource, bulk.Options)) is not null);
        var grid = FindVisible<DataGrid>(presenter, g => ReferenceEquals(g.ItemsSource, bulk.Options))!;
        Require(grid.FlowDirection == FlowDirection.RightToLeft && grid.Items.Count == 3 &&
            bulk.Options.Select(x => x.PersonId).ToHashSet(StringComparer.Ordinal).SetEquals(admin.Rows.Select(x => x.PersonId)) &&
            bulk.SourceSiteId == source && bulk.SelectedCount == 0 && !bulk.CanPreview && !bulk.CanConfirm,
            "external batch actual RTL current-page selection starts empty");
        grid.SelectedItem = bulk.Options.Single(x => !selected.Contains(x.PersonId));
        Require(bulk.SelectedCount == 0, "external batch highlighting is not consent");
        foreach (var option in bulk.Options.Where(x => selected.Contains(x.PersonId))) option.IsSelected = true;
        EnterText(presenter, "اسم الجهة الخارجية المعتمدة", "أ");
        Require(!bulk.CanPreview && !bulk.CanConfirm, "external batch rejects short destination");
        EnterText(presenter, "اسم الجهة الخارجية المعتمدة", destination);
        Require(bulk.SelectedCount == 2 && bulk.CanPreview && !bulk.CanConfirm, "external batch exact selection needs preview");
        ExecuteBoundButton(presenter, bulk.PreviewCommand);
        await WaitForAsync(() => !bulk.IsBusy);
        Require(bulk.Preview is { IsExternal: true } first && first.Persons.Count == 2 &&
            selected.SetEquals(first.Persons.Select(x => x.PersonId)) && first.Draft.SourceSiteId == source &&
            first.DestinationName == destination && !bulk.IdentityReviewed &&
            !bulk.AccountSuspensionAcknowledged && !bulk.CanConfirm, "external batch canonical exact preview without approval: " + bulk.Error);
        async Task AcknowledgeBothAsync()
        {
            await WaitForAsync(() => FindVisible<CheckBox>(presenter, b =>
                System.Windows.Automation.AutomationProperties.GetName(b) == "أؤكد هويات الأفراد والجهة الخارجية") is { IsEnabled: true });
            var identity = FindVisible<CheckBox>(presenter, b =>
                System.Windows.Automation.AutomationProperties.GetName(b) == "أؤكد هويات الأفراد والجهة الخارجية")!;
            var account = FindVisible<CheckBox>(presenter, b =>
                System.Windows.Automation.AutomationProperties.GetName(b) == "أفهم تعليق حسابات الأفراد وإلغاء جلساتهم")!;
            identity.SetCurrentValue(CheckBox.IsCheckedProperty, true);
            identity.GetBindingExpression(CheckBox.IsCheckedProperty)!.UpdateSource();
            Require(bulk.IdentityReviewed && !bulk.CanConfirm, "external batch identity consent alone insufficient");
            account.SetCurrentValue(CheckBox.IsCheckedProperty, true);
            account.GetBindingExpression(CheckBox.IsCheckedProperty)!.UpdateSource();
            Require(bulk.AccountSuspensionAcknowledged && bulk.CanConfirm, "external batch actual dual consent enables confirmation");
        }
        await AcknowledgeBothAsync();
        EnterText(presenter, "اسم الجهة الخارجية المعتمدة", destination + " أخرى");
        Require(!bulk.HasPreview && !bulk.IdentityReviewed && !bulk.AccountSuspensionAcknowledged && !bulk.CanConfirm &&
            await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM PersonnelMovements;", moves),
                ("SELECT COUNT(*) FROM MutationReceipts;", receipts),
                ("SELECT COUNT(*) FROM AuditEvents;", audits),
                ("SELECT COUNT(*) FROM Users WHERE UserId LIKE 'USR-EXTERNAL-BATCH-%' AND ActiveFlag=1;", 3)),
            "external batch destination change invalidates both consents without writes");
        EnterText(presenter, "اسم الجهة الخارجية المعتمدة", destination);
        ExecuteBoundButton(presenter, bulk.PreviewCommand);
        await WaitForAsync(() => !bulk.IsBusy);
        Require(bulk.Preview is { IsExternal: true } fresh && fresh.Persons.Count == 2 &&
            selected.SetEquals(fresh.Persons.Select(x => x.PersonId)) && fresh.DestinationName == destination &&
            !bulk.IdentityReviewed && !bulk.AccountSuspensionAcknowledged && !bulk.CanConfirm,
            "external batch fresh exact preview needs both consents: " + bulk.Error);
        await AcknowledgeBothAsync();
        await RecordProbeOperatorActionAsync(vm, "external batch canonical commit");
        ExecuteBoundButton(presenter, bulk.ConfirmCommand);
        await WaitForAsync(() => !bulk.IsBusy);
        Require(bulk.Receipt is { Count: 2, IsExternal: true } receipt && receipt.DestinationName == destination &&
            !bulk.HasUnverifiedCommit && !bulk.CanConfirm, "external batch verified single two-person receipt: " + bulk.Error);
        Require(await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM PersonnelMovements;", moves + 2),
                ("SELECT COUNT(*) FROM MutationReceipts;", receipts + 1),
                ("SELECT COUNT(*) FROM AuditEvents;", audits + 4),
                ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='TRANSFER_EXTERNAL';", 2),
                ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='USER_LIFECYCLE_SUSPEND';", 2),
                ("SELECT COUNT(*) FROM Persons WHERE CurrentServiceNumberA IN ('923451','923452') AND ActiveFlag=0 AND OrganizationalStatus=2;", 2),
                ("SELECT COUNT(*) FROM PersonnelMovements m JOIN Persons p ON p.PersonId=m.PersonId WHERE p.CurrentServiceNumberA IN ('923451','923452') AND m.MovementType=2 AND m.SourceSiteId='SITE-UNSPECIFIED' AND m.DestinationSiteId IS NULL AND m.DestinationExternalName='جهة النقل الجماعي الخارجي الاختبارية';", 2),
                ("SELECT COUNT(*) FROM PersonAssignments a JOIN Persons p ON p.PersonId=a.PersonId WHERE p.CurrentServiceNumberA IN ('923451','923452') AND a.ValidToLocalDate IS NULL;", 0),
                ("SELECT COUNT(*) FROM Users WHERE UserId IN ('USR-EXTERNAL-BATCH-923451','USR-EXTERNAL-BATCH-923452') AND ActiveFlag=0 AND RowVersion=2;", 2),
                ("SELECT COUNT(*) FROM UserSessions WHERE UserId IN ('USR-EXTERNAL-BATCH-923451','USR-EXTERNAL-BATCH-923452') AND RevokedFlag=1;", 2),
                ("SELECT COUNT(*) FROM Users WHERE UserId='USR-EXTERNAL-BATCH-923453' AND ActiveFlag=1 AND RowVersion=1;", 1),
                ("SELECT COUNT(*) FROM Persons p JOIN PersonAssignments a ON a.PersonId=p.PersonId WHERE p.CurrentServiceNumberA='923453' AND p.ActiveFlag=1 AND p.OrganizationalStatus=1 AND a.ValidToLocalDate IS NULL AND a.SiteId='SITE-UNSPECIFIED';", 1),
                ("SELECT COUNT(*) FROM AttendanceRecords;", attendance),
                ("SELECT COUNT(*) FROM AttendanceRevisions;", revisions),
                ("SELECT COUNT(*) FROM AttendanceRecords WHERE SiteIdAtEffectiveDate='SITE-UNSPECIFIED' AND StatusId='STS-ABSENT' AND RevisionNumber=2;", 2)),
            "external batch atomic durable transfers and account suspensions preserve attendance and excluded person");
        foreach (string nonce in nonces)
            Require(await services.ResolveSessionAsync(nonce) is null, "external batch linked session no longer resolves");
        Require(await services.ResolveSessionAsync(actor.SessionNonce) is not null && vm.IsAuthenticated,
            "external batch founder session unaffected");
        ExecuteBoundButton(presenter, bulk.CloseCommand);
        await WaitForAsync(() => !bulk.IsOpen && admin.IsDataConnected && !admin.IsLoading &&
            admin.Rows.Count == 1 && admin.Rows[0].ServiceNumberA == "923453");
        Require(bulk.Options.Count == 0 && bulk.Preview is null && bulk.Receipt is null &&
            bulk.SelectedCount == 0 && !bulk.IdentityReviewed && !bulk.AccountSuspensionAcknowledged && !bulk.CanConfirm,
            "external batch close scrubs approval and active roster reconciles exclusion");
        Console.WriteLine("NATIVE BULK EXTERNAL TRANSFER ATOMIC ACCEPTANCE PASS");
    }


    // Reuse real committed bulk movements, in their existing isolated fixtures.
    private static async Task<NativeMovementArchiveRow> ProbeMovementArchiveReadbackAsync(
        ContentControl presenter, NativeShellViewModel vm, AlTamamDbContext db, bool external)
    {
        var admin = vm.Administration;
        var archive = admin.Archive;
        string expectedType = external ? "خارجي" : "داخلي";
        string expectedFilter = external ? "external" : "internal";
        string destination = external ? "جهة النقل الجماعي الخارجي الاختبارية" : "موقع النقل الجماعي الاختباري";
        await RecordProbeOperatorActionAsync(vm, "movement archive read-only acceptance");
        long audits = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;");
        long receipts = await CountAsync(db, "SELECT COUNT(*) FROM MutationReceipts;");
        long attendance = await CountAsync(db, "SELECT COUNT(*) FROM AttendanceRecords;");
        long revisions = await CountAsync(db, "SELECT COUNT(*) FROM AttendanceRevisions;");
        long assignments = await CountAsync(db, "SELECT COUNT(*) FROM PersonAssignments;");
        long moves = await CountAsync(db, "SELECT COUNT(*) FROM PersonnelMovements;");
        Require(moves == 2 && admin.OpenMovementArchiveCommand.CanExecute(null),
            "movement archive starts with exactly two durable movements");
        ExecuteBoundButton(presenter, admin.OpenMovementArchiveCommand);
        await WaitForAsync(() => archive.IsOpen && !archive.IsLoading &&
            FindVisible<NativeMovementArchiveView>(presenter, _ => true) is not null);
        var view = FindVisible<NativeMovementArchiveView>(presenter, _ => true)!;
        var grid = (DataGrid)view.FindName("MovementArchiveGrid");
        Require(grid.IsLoaded && grid.IsVisible && grid.IsReadOnly && !grid.CanUserAddRows &&
            !grid.CanUserDeleteRows && grid.FlowDirection == FlowDirection.RightToLeft &&
            grid.Columns.Select(c => c.Header?.ToString()).SequenceEqual(new[]
                { "الرقم (ع)", "الاسم التاريخي", "النوع", "الموقع المصدر", "الجهة المستقبلة", "التاريخ" }) &&
            archive.SelectedType == "all" && archive.Page == 1 && archive.Total == 2 &&
            grid.Items.Count == 2 && !archive.HasNext && !archive.NextPageCommand.CanExecute(null) &&
            !archive.PreviousPageCommand.CanExecute(null),
            "movement archive actual RTL immutable grid and bounded pagination");
        Require(archive.Rows.Select(x => x.ServiceNumberA).ToHashSet(StringComparer.Ordinal)
            .SetEquals(new[] { "923451", "923452" }) &&
            archive.Rows.All(x => x.Type == expectedType && x.Destination == destination &&
                x.EffectiveDate == DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            "movement archive exact two historical identities type and destination");
        // Compare the immutable snapshot fields directly, without using the UI reader.
        using (var connection = db.CreateOpenConnection())
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT MovementId,PersonId,PersonNameSnapshot,ServiceNumberASnapshot,
                    SourceSiteNameSnapshot,COALESCE(DestinationSiteNameSnapshot,DestinationExternalName,''),
                    EffectiveLocalDate,CommittedAtUtc
                FROM PersonnelMovements ORDER BY MovementId;
                """;
            using var reader = await command.ExecuteReaderAsync();
            int seen = 0;
            while (await reader.ReadAsync())
            {
                var row = archive.Rows.Single(x => x.MovementId == reader.GetString(0));
                Require(row.PersonId == reader.GetString(1) && row.Name == reader.GetString(2) &&
                    row.ServiceNumberA == reader.GetString(3) && row.SourceSite == reader.GetString(4) &&
                    row.Destination == reader.GetString(5) && row.EffectiveDate == reader.GetString(6) &&
                    row.CommittedAtUtc == reader.GetString(7), "movement archive exact durable snapshot fields");
                seen++;
            }
            Require(seen == 2, "movement archive independent readback covers both movements");
        }
        var stale = archive.Rows.Single(x => x.ServiceNumberA == "923451");
        grid.SelectedItem = stale;
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        ExecuteBoundButton(view, archive.DetailsCommand);
        await WaitForAsync(() => !archive.IsDetailLoading);
        Require(archive.SelectedDetail is { } detail && detail.MovementId == stale.MovementId &&
            detail.PersonId == stale.PersonId && detail.ActorUsername == vm.Username &&
            detail.Name == stale.Name && detail.ServiceNumberA == stale.ServiceNumberA &&
            detail.Type == stale.Type && detail.SourceSite == stale.SourceSite &&
            detail.Destination == stale.Destination && detail.EffectiveDate == stale.EffectiveDate &&
            detail.CommittedAtUtc == stale.CommittedAtUtc, "movement archive actual bound historical detail and actor");
        ExecuteBoundButton(view, archive.CloseDetailsCommand);
        Require(!archive.HasDetail && archive.SelectedDetail is null, "movement archive detail close scrubs evidence");
        // The type picker uses a guarded code-behind handler; drive the same
        // viewmodel transition directly and verify the realized picker follows.
        await archive.SelectTypeAsync(expectedFilter);
        await WaitForAsync(() => !archive.IsLoading && archive.Total == 2 &&
            FindVisible<ComboBox>(view, c => System.Windows.Automation.AutomationProperties.GetName(c) ==
                "تصفية أرشيف التنقلات حسب النوع" && Equals(c.SelectedValue, expectedFilter)) is not null);
        Require(!archive.DetailsCommand.CanExecute(stale), "movement archive refreshed rows reject stale detail reference");
        await archive.OpenDetailsAsync(stale);
        Require(!archive.HasDetail, "movement archive direct stale detail rejected");
        if (external)
        {
            await archive.SelectTypeAsync("internal");
            Require(archive.Total == 0 && archive.Rows.Count == 0 && !archive.HasDetail,
                "movement archive opposite type filter empty");
            await archive.SelectTypeAsync("return");
            Require(archive.Total == 0 && archive.Rows.Count == 0, "movement archive return filter excludes external transfers");
            await archive.SelectTypeAsync(expectedFilter);
            EnterText(view, "بحث أرشيف التنقلات", "923453");
            ExecuteBoundButton(view, archive.SearchCommand);
            await WaitForAsync(() => !archive.IsLoading);
            Require(archive.Total == 0 && archive.Rows.Count == 0 && !archive.HasDetail,
                "movement archive excluded person search empty");
            EnterText(view, "بحث أرشيف التنقلات", "923451");
            ExecuteBoundButton(view, archive.SearchCommand);
            await WaitForAsync(() => !archive.IsLoading);
            Require(archive.Total == 1 && archive.Rows.Count == 1 &&
                archive.Rows[0].MovementId == stale.MovementId && archive.Page == 1,
                "movement archive exact number search returns original movement");
            stale = archive.Rows.Single();
            grid.SelectedItem = stale;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            ExecuteBoundButton(view, archive.DetailsCommand);
            await WaitForAsync(() => !archive.IsDetailLoading);
            Require(archive.SelectedDetail?.MovementId == stale.MovementId,
                "movement archive populated detail ready for logout privacy");
        }
        Require(await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM AuditEvents;", audits),
                ("SELECT COUNT(*) FROM MutationReceipts;", receipts),
                ("SELECT COUNT(*) FROM AttendanceRecords;", attendance),
                ("SELECT COUNT(*) FROM AttendanceRevisions;", revisions),
                ("SELECT COUNT(*) FROM PersonAssignments;", assignments),
                ("SELECT COUNT(*) FROM PersonnelMovements;", moves)),
            "movement archive filters and detail leave all durable counts unchanged");
        if (!external)
        {
            ExecuteBoundButton(view, archive.CloseCommand);
            Require(!archive.IsOpen && archive.Rows.Count == 0 && archive.Total == 0 &&
                !archive.HasDetail && !archive.RefreshCommand.CanExecute(null),
                "movement archive close clears internal history");
            Console.WriteLine("NATIVE INTERNAL MOVEMENT ARCHIVE ACCEPTANCE PASS");
        }
        return stale;
    }

    private static async Task VerifyMovementArchiveLogoutAsync(NativeMovementArchiveViewModel archive,
        NativeMovementArchiveRow stale)
    {
        Require(!archive.IsOpen && archive.Rows.Count == 0 && archive.Total == 0 && archive.Page == 1 &&
            archive.SelectedType == "all" && archive.SearchDraft == "" && !archive.HasDetail &&
            archive.SelectedDetail is null && !archive.RefreshCommand.CanExecute(null) &&
            !archive.SearchCommand.CanExecute(null) && !archive.DetailsCommand.CanExecute(stale),
            "movement archive logout scrubs rows filters detail and disables commands");
        await archive.OpenAsync();
        await archive.RefreshAsync();
        await archive.OpenDetailsAsync(stale);
        Require(!archive.IsOpen && archive.Rows.Count == 0 && !archive.HasDetail,
            "movement archive stale direct calls cannot restore logged-out history");
        Console.WriteLine("NATIVE EXTERNAL MOVEMENT ARCHIVE LOGOUT ACCEPTANCE PASS");
    }

    // A previous business day exists only in this isolated encrypted fixture.
    // The production adapter and the UI below still use the actual system date.
    private sealed class PriorReturnFixtureClock : TimeProvider
    {
        private readonly TimeSpan _offset =
            new DateTimeOffset(DateTime.Today.AddDays(-1).AddHours(10)).ToUniversalTime() - DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.UtcNow + _offset;
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Local;
    }

    private static string RequiredReturnFixtureText(BridgeResponse response, string key, string stage)
    {
        if (!response.Success || response.Data is not System.Text.Json.Nodes.JsonObject data ||
            data[key] is not System.Text.Json.Nodes.JsonValue value ||
            !value.TryGetValue<string>(out var text) || string.IsNullOrWhiteSpace(text))
            throw new InvalidDataException(stage + ": missing canonical response field " + key);
        return text;
    }

    private static async Task RunArchivedReturnAsync(System.Windows.Application app)
    {
        foreach (string dictionary in new[] { "Themes/Light.xaml", "Themes/Controls.xaml", "Views/NativeSectionTemplates.xaml" })
            app.Resources.MergedDictionaries.Add(new ResourceDictionary
            {
                Source = new Uri("/AlTamam.NativeDesktop.Pilot;component/" + dictionary, UriKind.Relative)
            });
        string folder = Path.Combine(Path.GetTempPath(), "altamam-native-return-probe-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            string dataFolder = Directory.CreateDirectory(Path.Combine(folder, "data")).FullName;
            string outputFolder = Directory.CreateDirectory(Path.Combine(folder, "reports")).FullName;
            using var db = new AlTamamDbContext(Path.Combine(dataFolder, "fixture.db"),
                Convert.ToHexString(RandomNumberGenerator.GetBytes(32)), useConnectionPooling: false);
            await db.InitializeAsync();
            var historicalClock = new PriorReturnFixtureClock();
            var historicalServices = new BridgeSharedServices(db, historicalClock);
            const string username = "return-founder", number = "923461", name = "فرد العودة الاختباري";
            const string site = "SITE-UNSPECIFIED";
            string secret = "AaZ123" + Convert.ToHexString(RandomNumberGenerator.GetBytes(12));
            string priorDate = historicalClock.GetLocalNow().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            string today = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            Require(string.CompareOrdinal(priorDate, today) < 0, "return fixture business day is strictly historical");
            TraceStage("return fixture canonical historical provisioning");
            Require((await historicalServices.ProvisionFirstAdministratorAsync(username, secret, CancellationToken.None)).Success,
                "return fixture historical founder provisioned");
            var (principal, failure) = await historicalServices.AuthenticateAsync(username, secret, CancellationToken.None);
            Require(principal is not null && failure is null && principal.Role == UserRole.GeneralAdministration,
                "return fixture real historical administrator authenticated");
            var actor = principal!;
            var roster = new PersonRosterService(db, historicalClock);
            var created = await roster.CreatePersonAsync(actor.UserId, actor.Username, new System.Text.Json.Nodes.JsonObject
            {
                ["visibleName"] = name, ["serviceNumberA"] = number, ["siteId"] = site,
                ["firstRecordedLocalDate"] = priorDate, ["operationId"] = Guid.NewGuid().ToString("N")
            }, CancellationToken.None);
            Require(created.Success && created.Data is System.Text.Json.Nodes.JsonObject,
                "return fixture canonical historical person creation: " + created.MessageAr);
            string originalId = RequiredReturnFixtureText(created, "personId", "historical person creation");
            var attendance = new AttendanceCommitService(db, historicalClock);
            var attendancePreview = await attendance.PreviewAsync(new System.Text.Json.Nodes.JsonObject
            {
                ["businessDate"] = priorDate, ["siteId"] = site, ["statusId"] = "STS-ABSENT",
                ["mode"] = "initial", ["personIds"] = new System.Text.Json.Nodes.JsonArray(System.Text.Json.Nodes.JsonValue.Create(originalId))
            }, actor, CancellationToken.None);
            Require(attendancePreview.Success && attendancePreview.Data is System.Text.Json.Nodes.JsonObject,
                "return fixture canonical prior attendance preview: " + attendancePreview.MessageAr);
            var attendanceReceipt = await attendance.CommitAsync(new System.Text.Json.Nodes.JsonObject
            {
                ["previewToken"] = RequiredReturnFixtureText(attendancePreview, "previewToken", "historical attendance preview"),
                ["operationId"] = Guid.NewGuid().ToString("N")
            }, actor, revise: false, CancellationToken.None);
            Require(attendanceReceipt.Success, "return fixture canonical prior attendance committed: " + attendanceReceipt.MessageAr);
            var separation = new PersonnelSeparationService(db, historicalClock);
            var separationPreview = await separation.PreviewAsync(new System.Text.Json.Nodes.JsonObject
            {
                ["personId"] = originalId, ["reason"] = "فصل تاريخي اختباري موثق", ["businessDate"] = priorDate
            }, actor, CancellationToken.None);
            Require(separationPreview.Success && separationPreview.Data is System.Text.Json.Nodes.JsonObject,
                "return fixture canonical prior separation preview: " + separationPreview.MessageAr);
            await Task.Delay(TimeSpan.FromSeconds(6));
            var separationReceipt = await separation.CommitAsync(new System.Text.Json.Nodes.JsonObject
            {
                ["previewToken"] = RequiredReturnFixtureText(separationPreview, "previewToken", "historical separation preview"),
                ["operationId"] = Guid.NewGuid().ToString("N")
            }, actor, CancellationToken.None);
            Require(separationReceipt.Success, "return fixture canonical prior separation committed: " + separationReceipt.MessageAr);
            await historicalServices.RevokeSessionAsync(actor.SessionNonce);
            Require(await CountsMatchAsync(db,
                    ("SELECT COUNT(*) FROM Persons WHERE ActiveFlag=0 AND OrganizationalStatus=3;", 1),
                    ("SELECT COUNT(*) FROM PersonnelMovements WHERE MovementType=3;", 1),
                    ("SELECT COUNT(*) FROM AttendanceRecords WHERE StatusId='STS-ABSENT';", 1),
                    ("SELECT COUNT(*) FROM PersonAssignments WHERE ValidToLocalDate IS NOT NULL;", 1),
                    ("SELECT COUNT(*) FROM UserSessions WHERE RevokedFlag=0;", 0)),
                "return fixture independent prior movement attendance and closed assignment readback");
            TraceStage("return fixture prior day verified; real current-day native login");
            var services = new BridgeSharedServices(db);
            var vm = new NativeShellViewModel();
            await vm.InitializeAuthenticationAsync(new FixtureBackend(services));
            var operations = new NativeOperationDrainGate();
            vm.AttachDashboardReader(new NativeSqlCipherDashboardReader(services, db, operations));
            var presenter = new ContentControl { DataContext = vm };
            presenter.SetBinding(ContentControl.ContentProperty, new Binding(nameof(NativeShellViewModel.CurrentPage))
            { Mode = BindingMode.OneWay });
            var window = new Window { Width = 1200, Height = 760, Content = presenter,
                FlowDirection = FlowDirection.RightToLeft, DataContext = vm };
            try
            {
                Require(await vm.LoginAsync(username, secret) && vm.IsAuthenticated &&
                    vm.ActiveRole == UserRole.GeneralAdministration, "return fixture actual native current-day login");
                window.Show();
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                // Before returning the person, the canonical separation has
                // closed every assignment. Prove the unified lookup finds the
                // inactive identity without adding it to today's active roster.
                await WaitForAsync(() => ReferenceEquals(presenter.Content, vm.Dashboard) &&
                    vm.Dashboard.IsDataConnected && !vm.Dashboard.IsLoading &&
                    FindVisual<NativeDashboardView>(presenter) is { IsLoaded: true, IsVisible: true });
                var separatedDashboardView = FindVisual<NativeDashboardView>(presenter)!;
                var separatedLookup = vm.Dashboard.PersonLookup;
                Require(vm.Dashboard.TotalForce == 0 && vm.Dashboard.Rows.Count == 0 &&
                    !separatedLookup.IsOpen && separatedLookup.OpenCommand.CanExecute(null),
                    "separated lookup starts outside active force");
                await RecordProbeOperatorActionAsync(vm, "unified lookup separated historical person");
                long separatedLookupAudits = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;");
                ExecuteBoundButton(separatedDashboardView, separatedLookup.OpenCommand);
                await WaitForAsync(() => separatedLookup.IsOpen &&
                    FindVisible<TextBox>(separatedDashboardView, t =>
                        System.Windows.Automation.AutomationProperties.GetName(t) ==
                            "البحث الموحد بالاسم أو الرقم (ع)") is not null);
                EnterText(separatedDashboardView, "البحث الموحد بالاسم أو الرقم (ع)", name);
                ExecuteBoundButton(separatedDashboardView, separatedLookup.SearchCommand);
                await WaitForAsync(() => !separatedLookup.IsBusy);
                Require(separatedLookup.Rows.Count == 1 &&
                    separatedLookup.Rows[0] is { OrganizationalStatus: 3, StatusLabel: "مفصول", SiteName: "غير محدد" } &&
                    separatedLookup.Rows[0].PersonId == originalId &&
                    separatedLookup.Rows[0].Name == name && separatedLookup.Rows[0].ServiceNumberA == number,
                    "separated Arabic lookup preserves exact original identity and inactive status");
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                var separatedLookupGrid = FindVisible<DataGrid>(separatedDashboardView, grid =>
                    ReferenceEquals(grid.ItemsSource, separatedLookup.Rows));
                Require(separatedLookupGrid is not null, "separated lookup actual bound grid");
                RequireGrid(separatedLookupGrid!, new[] { "الرقم (ع)", "الاسم", "الموقع", "الوضع التنظيمي" }, 4, 1);
                Require(separatedLookupGrid!.FlowDirection == FlowDirection.RightToLeft &&
                    separatedLookupGrid.Items[0] is NativePersonLookupRow separatedRow &&
                    separatedRow.PersonId == originalId && separatedRow.OrganizationalStatus == 3,
                    "separated lookup displays original inactive row in RTL grid");
                ExecuteBoundButton(separatedDashboardView, separatedLookup.CloseCommand);
                await WaitForAsync(() => !separatedLookup.IsOpen && !separatedLookupGrid.IsVisible);
                Require(separatedLookup.Rows.Count == 0 && separatedLookup.Term.Length == 0 &&
                    !separatedLookup.SearchCommand.CanExecute(null) &&
                    vm.Dashboard.TotalForce == 0 && vm.Dashboard.Rows.Count == 0,
                    "separated lookup close clears private data and leaves active force empty");
                Require(await CountAsync(db, "SELECT COUNT(*) FROM Persons WHERE ActiveFlag=0 AND OrganizationalStatus=3;") == 1 &&
                    await CountAsync(db, "SELECT COUNT(*) FROM PersonnelMovements WHERE MovementType=3;") == 1 &&
                    await CountAsync(db, "SELECT COUNT(*) FROM AttendanceRecords WHERE StatusId='STS-ABSENT';") == 1 &&
                    await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;") == separatedLookupAudits,
                    "separated lookup preserves durable separation attendance and audit");
                Console.WriteLine("NATIVE SEPARATED PERSON LOOKUP ACCEPTANCE PASS");
                await RecordProbeOperatorActionAsync(vm, "return archived identity directory");
                vm.NavigateCommand.Execute(NativeScreen.Administration);
                var admin = vm.Administration;
                await WaitForAsync(() => admin.IsDataConnected && !admin.IsLoading &&
                    FindVisual<NativePersonnelDirectoryView>(presenter) is { IsLoaded: true, IsVisible: true });
                await admin.SelectStatusAsync(0);
                await WaitForAsync(() => admin.IsDataConnected && !admin.IsLoading && admin.Rows.Count == 1);
                var archived = admin.Rows.Single();
                Require(archived.PersonId == originalId && archived.ServiceNumberA == number &&
                    !archived.Active && archived.StatusName == "مفصول", "return native roster displays original historical identity");
                var grid = (DataGrid)FindVisual<NativePersonnelDirectoryView>(presenter)!.FindName("PersonnelGrid");
                grid.SelectedItem = archived;
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                ExecuteBoundButton(presenter, admin.OpenArchivedReturnCommand);
                var returned = admin.Return;
                await WaitForAsync(() => returned.IsOpen &&
                    FindVisible<ComboBox>(presenter, field => System.Windows.Automation.AutomationProperties.GetName(field) ==
                        "الموقع الذي سيعاد إليه الفرد") is not null);
                var target = FindVisible<ComboBox>(presenter, field =>
                    System.Windows.Automation.AutomationProperties.GetName(field) == "الموقع الذي سيعاد إليه الفرد")!;
                Require(FindVisible<NativeArchivedReturnView>(presenter, _ => true) is { FlowDirection: FlowDirection.RightToLeft } &&
                    returned.OriginalPersonId == originalId && returned.PersonName == name &&
                    returned.ServiceNumberA == number && returned.PersonStatus == "مفصول" &&
                    returned.SelectedSiteId == "" && !returned.CanPreview && !returned.CanConfirm &&
                    target.IsEnabled && returned.SiteOptions.All(x => !string.IsNullOrWhiteSpace(x.SiteId)),
                    "return actual RTL review shows historical identity and requires explicit destination");
                returned.SelectedSiteId = "MISSING-RETURN-SITE";
                Require(!returned.CanPreview && !returned.CanConfirm, "return unknown destination denied");
                returned.SelectedSiteId = "";
                target.SetCurrentValue(System.Windows.Controls.Primitives.Selector.SelectedValueProperty, site);
                target.GetBindingExpression(System.Windows.Controls.Primitives.Selector.SelectedValueProperty)!.UpdateSource();
                Require(returned.SelectedSiteId == site && returned.CanPreview && !returned.CanConfirm,
                    "return actual destination selection enables preview only");
                ExecuteBoundButton(presenter, returned.PreviewCommand);
                await WaitForAsync(() => !returned.IsBusy);
                Require(returned.Preview is { } preview && !returned.HasNumberConflict &&
                    preview.Draft.PersonId == originalId && preview.BusinessDate == today &&
                    preview.Candidates.Count == 1 && preview.Candidates.Single().ExitDate == priorDate &&
                    preview.Candidates.Single().PersonId == originalId && !returned.ConfirmCommand.CanExecute(null) &&
                    await CountAsync(db, "SELECT COUNT(*) FROM PersonnelMovements;") == 1,
                    "return preview matches earlier exit and cannot write before identity acknowledgement: " + returned.Error);
                var identity = FindVisible<CheckBox>(presenter, field =>
                    System.Windows.Automation.AutomationProperties.GetName(field) == "إقرار صريح بمطابقة هوية الفرد المؤرشف")!;
                Require(identity is { IsEnabled: true }, "return explicit acknowledgement control enabled");
                identity.SetCurrentValue(CheckBox.IsCheckedProperty, true);
                identity.GetBindingExpression(CheckBox.IsCheckedProperty)!.UpdateSource();
                Require(returned.IdentityConfirmed && returned.CanConfirm, "return explicit same-human acknowledgement required");
                identity.SetCurrentValue(CheckBox.IsCheckedProperty, false);
                identity.GetBindingExpression(CheckBox.IsCheckedProperty)!.UpdateSource();
                Require(!returned.IdentityConfirmed && !returned.CanConfirm && returned.HasPreview,
                    "return withdrawing identity acknowledgement revokes approval");
                identity.SetCurrentValue(CheckBox.IsCheckedProperty, true);
                identity.GetBindingExpression(CheckBox.IsCheckedProperty)!.UpdateSource();
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                Require(returned.CanConfirm &&
                    FindVisible<Button>(presenter, b => ReferenceEquals(b.Command, returned.ConfirmCommand)) is { IsEnabled: true },
                    "return actual confirm enabled only with explicit identity acknowledgement");
                ExecuteBoundButton(presenter, returned.ConfirmCommand);
                await WaitForAsync(() => !returned.IsBusy);
                Require(returned.Receipt is { Returned: true } && returned.Receipt.PersonId == originalId &&
                    returned.Receipt.SiteId == site && returned.Receipt.BusinessDate == today &&
                    returned.Receipt.Revision == archived.Revision + 1 && !returned.HasUnverifiedCommit &&
                    !returned.ConfirmCommand.CanExecute(null),
                    "return canonical current-day receipt preserves original identity and is single-use: " + returned.Error);
                ExecuteBoundButton(presenter, returned.CloseCommand);
                await WaitForAsync(() => !returned.IsOpen && admin.IsDataConnected && !admin.IsLoading &&
                    admin.Rows.Count == 1 && admin.Rows.Single().Active);
                Require(admin.Rows.Single().PersonId == originalId &&
                    await CountsMatchAsync(db,
                        ("SELECT COUNT(*) FROM Persons;", 1),
                        ("SELECT COUNT(*) FROM Persons WHERE ActiveFlag=1 AND OrganizationalStatus=1;", 1),
                        ("SELECT COUNT(*) FROM PersonIdentityHistory;", 1),
                        ("SELECT COUNT(*) FROM PersonAssignments WHERE ValidToLocalDate IS NULL AND SiteId='SITE-UNSPECIFIED';", 1),
                        ("SELECT COUNT(*) FROM PersonAssignments WHERE ValidToLocalDate IS NOT NULL;", 1),
                        ("SELECT COUNT(*) FROM PersonnelMovements WHERE MovementType=3;", 1),
                        ("SELECT COUNT(*) FROM PersonnelMovements WHERE MovementType=4;", 1),
                        ("SELECT COUNT(*) FROM PersonnelMovements WHERE PersonId=(SELECT PersonId FROM Persons WHERE CurrentServiceNumberA='923461');", 2),
                        ("SELECT COUNT(*) FROM AttendanceRecords WHERE StatusId='STS-ABSENT';", 1),
                        ("SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='PERSON_RETURN';", 1)),
                    "return independent SQLCipher readback verifies same person assignments movements attendance and one audit");
                Require(!returned.IsOpen && returned.OriginalPersonId == "" && returned.PersonName == "" &&
                    returned.ServiceNumberA == "" && returned.PersonStatus == "" && returned.SiteOptions.Count == 0 &&
                    returned.SelectedSiteId == "" && returned.Preview is null && returned.Receipt is null &&
                    !returned.IdentityConfirmed && !returned.CanConfirm &&
                    !admin.OpenArchivedReturnCommand.CanExecute(archived) &&
                    !admin.OpenArchivedReturnCommand.CanExecute(admin.Rows.Single()),
                    "return completed review scrubs identity and rejects stale or active rows");
                Console.WriteLine("NATIVE ARCHIVED RETURN REVIEW ACCEPTANCE PASS");
                await ProbeHistoricalSeparationArchiveAsync(presenter, vm, db, originalId, actor.UserId, priorDate);
                // Keep any unexpected export strictly inside this disposable fixture.
                Require(OutputDirectorySettings.IsSafeDirectory(outputFolder, db.DatabasePath, out var safe) &&
                    string.Equals(safe, outputFolder, StringComparison.OrdinalIgnoreCase), "return isolated output destination");
                using (var connection = db.CreateOpenConnection())
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = """
                        INSERT INTO AppSettings(SettingKey,SettingValue,UpdatedAtUtc)
                        VALUES('PreferredBackupDirectory',$folder,$now)
                        ON CONFLICT(SettingKey) DO UPDATE SET SettingValue=excluded.SettingValue,UpdatedAtUtc=excluded.UpdatedAtUtc;
                        """;
                    command.Parameters.AddWithValue("$folder", outputFolder);
                    command.Parameters.AddWithValue("$now", DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture));
                    await command.ExecuteNonQueryAsync();
                }
                Require(string.Equals(await new OutputDirectorySettings(db).GetAsync(), outputFolder, StringComparison.OrdinalIgnoreCase),
                    "return report preview uses isolated destination");
                await RecordProbeOperatorActionAsync(vm, "return historical group report");
                ExecuteBoundButton(presenter, admin.OpenGroupReportCommand);
                var group = admin.GroupReport;
                var excel = group.Excel;
                await WaitForAsync(() => group.IsOpen && !group.IsLoading &&
                    FindVisible<NativePersonnelGroupReportView>(presenter, _ => true) is not null);
                var picker = (ListBox)FindVisible<NativePersonnelGroupReportView>(presenter, _ => true)!.FindName("GroupPeopleSelector");
                picker.SelectedItems.Add(group.CandidateRows.Single(person => person.PersonId == originalId));
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                ExecuteBoundButton(presenter, group.AddPageSelectionCommand);
                ExecuteBoundButton(presenter, group.RunCommand);
                await WaitForAsync(() => !group.IsLoading);
                Require(group.Report is { PersonCount: 1, AttendanceTotal: 1, MovementTotal: 2 } &&
                    group.Report.PersonIds.SequenceEqual(new[] { originalId }) &&
                    group.Report.Persons.Single() is { Active: true, OrganizationalStatus: 1, AttendanceTotal: 1, MovementTotal: 2 },
                    "return historical report reconciles prior separation and successful return on same identity: " + group.ErrorMessage);
                long audits = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;");
                var filter = FindVisible<ComboBox>(presenter, field =>
                    System.Windows.Automation.AutomationProperties.GetName(field) == "تصفية حركات التقرير الجماعي")!;
                foreach (int type in new[] { 3, 4 })
                {
                    TraceStage($"return historical filter {type}");
                    filter.SetCurrentValue(System.Windows.Controls.Primitives.Selector.SelectedValueProperty, type);
                    filter.GetBindingExpression(System.Windows.Controls.Primitives.Selector.SelectedValueProperty)!.UpdateSource();
                    Require(group.Report is null && excel.Preview is null && !excel.ConfirmCommand.CanExecute(null),
                        "return filter invalidates stale report and export");
                    ExecuteBoundButton(presenter, group.RunCommand);
                    await WaitForAsync(() => !group.IsLoading);
                    Require(group.Report is { PersonCount: 1, AttendanceTotal: 1, MovementTotal: 1 } &&
                        group.Report.MovementType == type && group.Report.PersonIds.SequenceEqual(new[] { originalId }),
                        "return and separation filters each include one real movement: " + group.ErrorMessage);
                    ExecuteBoundButton(presenter, excel.OpenPreviewCommand);
                    await WaitForAsync(() => !excel.IsBusy);
                    Require(excel.Preview is { PersonCount: 1, AttendanceTotal: 1, MovementTotal: 1 } &&
                        excel.Preview.MovementType == type && excel.Preview.PersonIds.SequenceEqual(new[] { originalId }) &&
                        excel.CanConfirm && !Directory.EnumerateFiles(outputFolder, "*", SearchOption.AllDirectories).Any(),
                        "return positive Excel previews reconcile both movement types without writing");
                }
                ExecuteBoundButton(presenter, excel.CloseCommand);
                ExecuteBoundButton(presenter, group.CloseCommand);
                Require(!group.IsOpen && group.SelectedCount == 0 && !excel.IsOpen &&
                    await CountsMatchAsync(db,
                        ("SELECT COUNT(*) FROM AuditEvents;", audits),
                        ("SELECT COUNT(*) FROM PersonnelMovements;", 2),
                        ("SELECT COUNT(*) FROM AttendanceRecords;", 1)) &&
                    !Directory.EnumerateFiles(outputFolder, "*", SearchOption.AllDirectories).Any(),
                    "return group reads and previews preserve durable records and audit");
                await ProbeEmptyGroupWorkbookAsync(presenter, vm, db, outputFolder, originalId, priorDate);
                await ProbeMultiPageGroupAsync(presenter, vm, db, outputFolder, actor.UserId);
                await ProbeReturnArchivePaginationAsync(presenter, vm, db, originalId, actor.UserId);
                // Only after the existing 102-person report/paging assertions
                // have completed, seed a separate archived read fixture. This
                // is not a production archive operation or a new archive API.
                const string archivedProbeId = "PER-ARCHIVE-LOOKUP-PROBE";
                const string archivedProbeNumber = "925901";
                const string archivedProbeName = "ARCHIVED PROBE";
                using (var archiveConnection = db.CreateOpenConnection())
                using (var archiveTransaction = archiveConnection.BeginTransaction())
                using (var archiveCommand = archiveConnection.CreateCommand())
                {
                    archiveCommand.Transaction = archiveTransaction;
                    archiveCommand.CommandText = """
                        INSERT INTO Persons(PersonId,CurrentVisibleName,NormalizedName,CurrentServiceNumberA,
                            NormalizedServiceNumberA,FirstRecordedLocalDate,FirstRecordedAtUtc,OrganizationalStatus,ActiveFlag,RowVersion)
                        VALUES($id,$name,$name,$number,$number,$date,$now,4,0,1);
                        INSERT INTO PersonIdentityHistory(PersonId,NameSnapshot,ServiceNumberASnapshot,ValidFromLocalDate,
                            ValidToLocalDate,ChangedByUserId,RecordedAtUtc,Reason)
                        VALUES($id,$name,$number,$date,NULL,$actor,$now,'Synthetic archived lookup fixture');
                        """;
                    archiveCommand.Parameters.AddWithValue("$id", archivedProbeId);
                    archiveCommand.Parameters.AddWithValue("$name", archivedProbeName);
                    archiveCommand.Parameters.AddWithValue("$number", archivedProbeNumber);
                    archiveCommand.Parameters.AddWithValue("$date", priorDate);
                    archiveCommand.Parameters.AddWithValue("$now", DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture));
                    archiveCommand.Parameters.AddWithValue("$actor", actor.UserId);
                    await archiveCommand.ExecuteNonQueryAsync();
                    archiveTransaction.Commit();
                }
                Require(await CountAsync(db, "SELECT COUNT(*) FROM Persons WHERE PersonId='PER-ARCHIVE-LOOKUP-PROBE' AND CurrentServiceNumberA='925901' AND NormalizedServiceNumberA='925901' AND ActiveFlag=0 AND OrganizationalStatus=4;") == 1 &&
                    await CountAsync(db, "SELECT COUNT(*) FROM PersonAssignments WHERE PersonId='PER-ARCHIVE-LOOKUP-PROBE';") == 0 &&
                    await CountAsync(db, "SELECT COUNT(*) FROM Persons;") == 103,
                    "archived lookup fixture has durable inactive identity without assignment");
                await RecordProbeOperatorActionAsync(vm, "unified archived lookup before logout");
                vm.NavigateCommand.Execute(NativeScreen.Dashboard);
                var archivedDashboard = vm.Dashboard;
                await WaitForAsync(() => ReferenceEquals(presenter.Content, archivedDashboard) &&
                    archivedDashboard.IsDataConnected && !archivedDashboard.IsLoading &&
                    FindVisual<NativeDashboardView>(presenter) is { IsLoaded: true, IsVisible: true });
                var archivedView = FindVisual<NativeDashboardView>(presenter)!;
                Require(archivedDashboard.TotalForce == 102 && archivedDashboard.TotalRows == 102 &&
                    archivedDashboard.Rows.Count == 100 &&
                    archivedDashboard.Rows.All(x => x.PersonId != archivedProbeId),
                    "archived lookup excludes synthetic archive from active dashboard");
                long archiveLookupAudits = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;");
                var archivedLookup = archivedDashboard.PersonLookup;
                ExecuteBoundButton(archivedView, archivedLookup.OpenCommand);
                await WaitForAsync(() => archivedLookup.IsOpen &&
                    FindVisible<TextBox>(archivedView, t =>
                        System.Windows.Automation.AutomationProperties.GetName(t) ==
                            "البحث الموحد بالاسم أو الرقم (ع)") is not null);
                EnterText(archivedView, "البحث الموحد بالاسم أو الرقم (ع)", archivedProbeNumber);
                ExecuteBoundButton(archivedView, archivedLookup.SearchCommand);
                await WaitForAsync(() => !archivedLookup.IsBusy);
                Require(archivedLookup.Rows.Count == 1 &&
                    archivedLookup.Rows[0] is { OrganizationalStatus: 4, StatusLabel: "مؤرشف", SiteName: "غير محدد" } &&
                    archivedLookup.Rows[0].PersonId == archivedProbeId &&
                    archivedLookup.Rows[0].ServiceNumberA == archivedProbeNumber &&
                    archivedLookup.Rows[0].Name == archivedProbeName,
                    "archived lookup exact number returns canonical archived identity");
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                var archivedLookupGrid = FindVisible<DataGrid>(archivedView, g =>
                    ReferenceEquals(g.ItemsSource, archivedLookup.Rows));
                Require(archivedLookupGrid is not null, "archived lookup bound grid exists");
                RequireGrid(archivedLookupGrid!, new[] { "الرقم (ع)", "الاسم", "الموقع", "الوضع التنظيمي" }, 4, 1);
                Require(archivedLookupGrid!.FlowDirection == FlowDirection.RightToLeft &&
                    archivedLookupGrid.Items[0] is NativePersonLookupRow archiveResult &&
                    archiveResult.PersonId == archivedProbeId && archiveResult.OrganizationalStatus == 4,
                    "archived lookup actual RTL read-only grid contains original identity");
                Require(await CountAsync(db, "SELECT COUNT(*) FROM Persons;") == 103 &&
                    await CountAsync(db, "SELECT COUNT(*) FROM Persons WHERE PersonId='PER-ARCHIVE-LOOKUP-PROBE' AND CurrentServiceNumberA='925901' AND NormalizedServiceNumberA='925901' AND ActiveFlag=0 AND OrganizationalStatus=4;") == 1 &&
                    await CountAsync(db, "SELECT COUNT(*) FROM AttendanceRecords;") == 1 &&
                    await CountAsync(db, "SELECT COUNT(*) FROM PersonnelMovements;") == 52 &&
                    await CountAsync(db, "SELECT COUNT(*) FROM PersonnelMovements WHERE MovementType=3 OR MovementType=4;") == 2 &&
                    await CountAsync(db, "SELECT COUNT(*) FROM PersonnelMovements WHERE MovementId LIKE 'MOV-ARCHIVE-PAGING-%';") == 50 &&
                    await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;") == archiveLookupAudits,
                    "archived lookup preserves durable personnel attendance movement and audit");
                // Leave the populated lookup open deliberately for logout.
                var logoutDashboard = vm.Dashboard;
                Require(logoutDashboard.IsDataConnected && logoutDashboard.TotalForce == 102 &&
                    logoutDashboard.TotalRows == 102 && logoutDashboard.Rows.Count == 100 &&
                    logoutDashboard.Counters.Count > 0 && logoutDashboard.HasNext,
                    "dashboard logout starts with a populated snapshot");
                logoutDashboard.SearchDraft = "924001";
                Require(logoutDashboard.SearchCommand.CanExecute(null) &&
                    logoutDashboard.NextPageCommand.CanExecute(null),
                    "dashboard logout starts with enabled read commands");
                await vm.LogoutAsync();
                Require(!logoutDashboard.IsDataConnected && !logoutDashboard.IsLoading &&
                    logoutDashboard.Rows.Count == 0 && logoutDashboard.Counters.Count == 0 &&
                    logoutDashboard.CustomColumns.Count == 0 && logoutDashboard.TotalForce == 0 &&
                    logoutDashboard.TotalRows == 0 && logoutDashboard.BusinessDateLabel.Length == 0,
                    "dashboard logout removes all personnel and aggregate data");
                Require(logoutDashboard.Page == 1 && !logoutDashboard.HasNext &&
                    logoutDashboard.SearchDraft.Length == 0 && logoutDashboard.SelectedSiteId.Length == 0 &&
                    logoutDashboard.SelectedStatusId.Length == 0 && logoutDashboard.SiteOptions.Count == 1,
                    "dashboard logout resets search filters and pagination");
                Require(!logoutDashboard.RefreshCommand.CanExecute(null) &&
                    !logoutDashboard.SearchCommand.CanExecute(null) &&
                    !logoutDashboard.ClearSearchCommand.CanExecute(null) &&
                    !logoutDashboard.SelectStatusCommand.CanExecute("STS-ABSENT") &&
                    !logoutDashboard.NextPageCommand.CanExecute(null) &&
                    !logoutDashboard.PreviousPageCommand.CanExecute(null) &&
                    !vm.NavigateCommand.CanExecute(NativeScreen.Dashboard),
                    "dashboard logout denies all read and navigation commands");
                Require(!archivedLookup.IsOpen && !archivedLookup.IsBusy &&
                    archivedLookup.Rows.Count == 0 && archivedLookup.Term.Length == 0 &&
                    archivedLookup.Notice.Length == 0 &&
                    !archivedLookup.OpenCommand.CanExecute(null) &&
                    !archivedLookup.SearchCommand.CanExecute(null) &&
                    !archivedLookup.CloseCommand.CanExecute(null),
                    "archived lookup logout scrubs populated results and denies stale commands");
                Console.WriteLine("NATIVE ARCHIVED PERSON LOOKUP LOGOUT ACCEPTANCE PASS");
                Console.WriteLine("NATIVE DASHBOARD LOGOUT PRIVACY ACCEPTANCE PASS");
                Require(!vm.IsAuthenticated && !admin.IsDataConnected && admin.Rows.Count == 0 &&
                    await CountAsync(db, "SELECT COUNT(*) FROM UserSessions WHERE RevokedFlag=0;") == 0,
                    "return isolated probe verifies durable logout");
                Console.WriteLine("NATIVE PROBE CHECKPOINT: successful historical archived return and group movement filters verified");
            }
            finally
            {
                window.Close();
                await operations.StopAndDrainAsync();
            }
        }
        finally { Directory.Delete(folder, recursive: true); }
    }


    // The prior separation and current return are genuine canonical operations.
    // Additional immutable rows exist ONLY to exercise read pagination in this
    // disposable encrypted fixture, after all original report assertions.

    private static async Task ProbeHistoricalSeparationArchiveAsync(ContentControl presenter,
        NativeShellViewModel vm, AlTamamDbContext db, string originalId, string actorId, string priorDate)
    {
        await RecordProbeOperatorActionAsync(vm, "historical separation archive after return");
        var admin = vm.Administration;
        var archive = admin.SeparationArchive;
        long audits = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;");
        long receipts = await CountAsync(db, "SELECT COUNT(*) FROM MutationReceipts;");
        Require(admin.OpenSeparationArchiveCommand.CanExecute(null),
            "separation archive authorized entry after genuine return");
        ExecuteBoundButton(presenter, admin.OpenSeparationArchiveCommand);
        await WaitForAsync(() => archive.IsOpen && !archive.IsLoading &&
            FindVisible<NativeSeparationArchiveView>(presenter, _ => true) is not null);
        var view = FindVisible<NativeSeparationArchiveView>(presenter, _ => true)!;
        var grid = (DataGrid)view.FindName("SeparationArchiveGrid");
        Require(grid.IsLoaded && grid.IsVisible && grid.IsReadOnly &&
            grid.FlowDirection == FlowDirection.RightToLeft && !grid.CanUserAddRows && !grid.CanUserDeleteRows &&
            grid.Columns.Select(c => c.Header?.ToString()).SequenceEqual(new[]
                { "الرقم (ع)", "اسم الفرد وقت الفصل", "الموقع", "السبب", "التاريخ", "نفذ العملية" }) &&
            archive.Total == 1 && grid.Items.Count == 1 && archive.Page == 1 &&
            !archive.HasNext && !archive.NextPageCommand.CanExecute(null) &&
            !archive.PreviousPageCommand.CanExecute(null),
            "separation archive actual RTL immutable grid excludes return movement");
        var row = archive.Rows.Single();
        Require(row.PersonId == originalId && row.ServiceNumberA == "923461" &&
            row.Name == "فرد العودة الاختباري" && row.Reason == "فصل تاريخي اختباري موثق" &&
            row.EffectiveDate == priorDate && row.ActorUserId == actorId,
            "separation archive retains historical identity reason date and actor after return");
        grid.SelectedItem = row;
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        ExecuteBoundButton(view, archive.DetailsCommand);
        await WaitForAsync(() => !archive.IsDetailLoading);
        Require(archive.SelectedDetail is { } detail && detail.MovementId == row.MovementId &&
            detail.PersonId == row.PersonId && detail.Name == row.Name &&
            detail.ServiceNumberA == row.ServiceNumberA && detail.Reason == row.Reason &&
            detail.SiteName == row.SiteName && detail.EffectiveDate == row.EffectiveDate &&
            detail.CommittedAtUtc == row.CommittedAtUtc && detail.ActorUserId == row.ActorUserId,
            "separation archive actual bound detail matches original historical row");
        ExecuteBoundButton(view, archive.CloseDetailsCommand);
        Require(!archive.HasDetail && archive.SelectedDetail is null,
            "separation archive detail close clears historical evidence");
        EnterText(view, "بحث أرشيف الفصل", "923461");
        ExecuteBoundButton(view, archive.SearchCommand);
        await WaitForAsync(() => !archive.IsLoading);
        Require(archive.Total == 1 && archive.Rows.Single().MovementId == row.MovementId &&
            !archive.DetailsCommand.CanExecute(row),
            "separation archive exact number search rejects stale row");
        ExecuteBoundButton(view, archive.CloseCommand);
        Require(!archive.IsOpen && archive.Rows.Count == 0 && archive.Total == 0 &&
            archive.SearchDraft == "" && !archive.HasDetail && !archive.RefreshCommand.CanExecute(null) &&
            await CountAsync(db, "SELECT COUNT(*) FROM Persons WHERE ActiveFlag=1 AND OrganizationalStatus=1;") == 1 &&
            await CountAsync(db, "SELECT COUNT(*) FROM PersonnelMovements WHERE MovementType=3;") == 1 &&
            await CountAsync(db, "SELECT COUNT(*) FROM PersonnelMovements WHERE MovementType=4;") == 1 &&
            await CountAsync(db, "SELECT COUNT(*) FROM AttendanceRecords WHERE StatusId='STS-ABSENT';") == 1 &&
            await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;") == audits &&
            await CountAsync(db, "SELECT COUNT(*) FROM MutationReceipts;") == receipts,
            "separation archive read-only history and close preserve active returned identity");
        Console.WriteLine("NATIVE HISTORICAL SEPARATION ARCHIVE ACCEPTANCE PASS");
    }

    private static async Task ProbeReturnArchivePaginationAsync(ContentControl presenter,
        NativeShellViewModel vm, AlTamamDbContext db, string originalId, string actorId)
    {
        await RecordProbeOperatorActionAsync(vm, "return movement archive pagination");
        var admin = vm.Administration;
        var archive = admin.Archive;
        Require(ReferenceEquals(presenter.Content, admin) && admin.IsDataConnected && !admin.IsLoading &&
            admin.OpenMovementArchiveCommand.CanExecute(null) &&
            await CountAsync(db, "SELECT COUNT(*) FROM PersonnelMovements;") == 2,
            "return archive begins with genuine separation and return");
        ExecuteBoundButton(presenter, admin.OpenMovementArchiveCommand);
        await WaitForAsync(() => archive.IsOpen && !archive.IsLoading &&
            FindVisible<NativeMovementArchiveView>(presenter, _ => true) is not null);
        var view = FindVisible<NativeMovementArchiveView>(presenter, _ => true)!;
        var grid = (DataGrid)view.FindName("MovementArchiveGrid");
        Require(archive.Total == 1 && archive.Rows.Count == 1 && grid.IsReadOnly &&
            grid.FlowDirection == FlowDirection.RightToLeft && grid.Items.Count == 1 &&
            archive.Rows[0].Type == "عودة" && archive.Rows[0].PersonId == originalId &&
            archive.Rows[0].ServiceNumberA == "923461",
            "return archive all filter includes genuine return but excludes separation");
        var returned = archive.Rows.Single();
        grid.SelectedItem = returned;
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        ExecuteBoundButton(view, archive.DetailsCommand);
        await WaitForAsync(() => !archive.IsDetailLoading);
        Require(archive.SelectedDetail is { } detail && detail.MovementId == returned.MovementId &&
            detail.PersonId == originalId && detail.Type == "عودة" && detail.ActorUsername == vm.Username &&
            detail.Name == returned.Name && detail.Destination == returned.Destination &&
            detail.EffectiveDate == returned.EffectiveDate && detail.CommittedAtUtc == returned.CommittedAtUtc,
            "return archive actual details preserve canonical return identity and actor");
        ExecuteBoundButton(view, archive.CloseDetailsCommand);
        ExecuteBoundButton(view, archive.CloseCommand);
        Require(!archive.IsOpen && archive.Rows.Count == 0 && !archive.HasDetail,
            "return archive closes before synthetic paging fixture");
        using (var connection = db.CreateOpenConnection())
        using (var transaction = connection.BeginTransaction())
        using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = """
                INSERT INTO PersonnelMovements(MovementId,PersonId,PersonNameSnapshot,
                    ServiceNumberASnapshot,MovementType,SourceSiteId,SourceSiteNameSnapshot,
                    DestinationSiteId,DestinationSiteNameSnapshot,DestinationExternalName,
                    SeparationReason,EffectiveLocalDate,CommittedAtUtc,ActorUserId,IdempotencyKey)
                SELECT 'MOV-ARCHIVE-PAGING-'||PersonId,PersonId,CurrentVisibleName,
                    CurrentServiceNumberA,2,'SITE-UNSPECIFIED',
                    (SELECT VisibleName FROM Sites WHERE SiteId='SITE-UNSPECIFIED'),
                    NULL,NULL,'جهة اختبار ترقيم الأرشيف',NULL,$date,$now,$actor,
                    'ARCHIVE-PAGING-'||PersonId
                FROM Persons WHERE PersonId LIKE 'PER-PAGING-%'
                ORDER BY PersonId LIMIT 50;
                """;
            command.Parameters.AddWithValue("$date", DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            command.Parameters.AddWithValue("$now", DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture));
            command.Parameters.AddWithValue("$actor", actorId);
            Require(await command.ExecuteNonQueryAsync() == 50, "movement archive synthetic fifty distinct read-only paging rows");
            transaction.Commit();
        }
        long audits = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;");
        long receipts = await CountAsync(db, "SELECT COUNT(*) FROM MutationReceipts;");
        long assignments = await CountAsync(db, "SELECT COUNT(*) FROM PersonAssignments;");
        var expected = new List<string>();
        using (var connection = db.CreateOpenConnection())
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT MovementId FROM PersonnelMovements WHERE MovementType IN (1,2,4)
                ORDER BY EffectiveLocalDate DESC,CommittedAtUtc DESC,MovementId;
                """;
            using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync()) expected.Add(reader.GetString(0));
        }
        Require(expected.Count == 51 && expected.Contains(returned.MovementId),
            "movement archive independent expected 51 rows without separation");
        ExecuteBoundButton(presenter, admin.OpenMovementArchiveCommand);
        await WaitForAsync(() => archive.IsOpen && !archive.IsLoading && archive.Total == 51);
        view = FindVisible<NativeMovementArchiveView>(presenter, _ => true)!;
        grid = (DataGrid)view.FindName("MovementArchiveGrid");
        await WaitForAsync(() => grid.Items.Count == 50);
        Require(archive.Page == 1 && archive.HasNext && archive.NextPageCommand.CanExecute(null) &&
            !archive.PreviousPageCommand.CanExecute(null) &&
            archive.Rows.Select(x => x.MovementId).SequenceEqual(expected.Take(50)),
            "movement archive pagination exact first fifty and next enabled");
        var first = archive.Rows[0];
        ExecuteBoundButton(view, archive.NextPageCommand);
        await WaitForAsync(() => !archive.IsLoading && archive.Page == 2 && grid.Items.Count == 1);
        Require(archive.Total == 51 && !archive.HasNext && !archive.NextPageCommand.CanExecute(null) &&
            archive.PreviousPageCommand.CanExecute(null) &&
            archive.Rows.Single().MovementId == expected[50] &&
            !archive.DetailsCommand.CanExecute(first),
            "movement archive pagination exact second page no duplicate or stale row");
        ExecuteBoundButton(view, archive.PreviousPageCommand);
        await WaitForAsync(() => !archive.IsLoading && archive.Page == 1 && grid.Items.Count == 50);
        Require(archive.Rows.Select(x => x.MovementId).SequenceEqual(expected.Take(50)),
            "movement archive pagination previous restores exact ordered first page");
        ExecuteBoundButton(view, archive.NextPageCommand);
        await WaitForAsync(() => !archive.IsLoading && archive.Page == 2);
        await archive.SelectTypeAsync("return");
        Require(archive.Page == 1 && archive.Total == 1 && archive.Rows.Single().MovementId == returned.MovementId &&
            !archive.NextPageCommand.CanExecute(null) && !archive.PreviousPageCommand.CanExecute(null),
            "movement archive return filter resets pagination to genuine return");
        await archive.SelectTypeAsync("external");
        Require(archive.Total == 50 && archive.Rows.Count == 50 && !archive.HasNext &&
            archive.Rows.All(x => x.Type == "خارجي"),
            "movement archive external filter exact fifty boundary");
        await archive.SelectTypeAsync("all");
        ExecuteBoundButton(view, archive.NextPageCommand);
        await WaitForAsync(() => !archive.IsLoading && archive.Page == 2);
        EnterText(view, "بحث أرشيف التنقلات", "923461");
        ExecuteBoundButton(view, archive.SearchCommand);
        await WaitForAsync(() => !archive.IsLoading);
        Require(archive.Page == 1 && archive.Total == 1 && archive.Rows.Single().MovementId == returned.MovementId &&
            !archive.HasDetail && !archive.HasNext, "movement archive number search resets page and returns original return");
        ExecuteBoundButton(view, archive.CloseCommand);
        Require(!archive.IsOpen && archive.Total == 0 && archive.Rows.Count == 0 && archive.SearchDraft == "" &&
            !archive.HasDetail && !archive.NextPageCommand.CanExecute(null) &&
            await CountAsync(db, "SELECT COUNT(*) FROM PersonnelMovements;") == 52 &&
            await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;") == audits &&
            await CountAsync(db, "SELECT COUNT(*) FROM MutationReceipts;") == receipts &&
            await CountAsync(db, "SELECT COUNT(*) FROM PersonAssignments;") == assignments &&
            await CountAsync(db, "SELECT COUNT(*) FROM AttendanceRecords;") == 1,
            "movement archive pagination close and read-only durable invariants");
        Console.WriteLine("NATIVE RETURN MOVEMENT ARCHIVE PAGINATION ACCEPTANCE PASS");
    }

    private static async Task ProbeEmptyGroupWorkbookAsync(ContentControl presenter, NativeShellViewModel vm,
        AlTamamDbContext db, string outputFolder, string originalId, string priorDate)
    {
        TraceStage("empty historical period group workbook");
        await RecordProbeOperatorActionAsync(vm, "empty historical period review");
        var admin = vm.Administration;
        ExecuteBoundButton(presenter, admin.OpenGroupReportCommand);
        var group = admin.GroupReport;
        var excel = group.Excel;
        await WaitForAsync(() => group.IsOpen && !group.IsLoading &&
            FindVisible<NativePersonnelGroupReportView>(presenter, _ => true) is not null);
        var picker = (ListBox)FindVisible<NativePersonnelGroupReportView>(presenter, _ => true)!.FindName("GroupPeopleSelector");
        picker.SelectedItems.Add(group.CandidateRows.Single(person => person.PersonId == originalId));
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        ExecuteBoundButton(presenter, group.AddPageSelectionCommand);
        ExecuteBoundButton(presenter, group.RunCommand);
        await WaitForAsync(() => !group.IsLoading);
        Require(group.Report is { PersonCount: 1, AttendanceTotal: 1, MovementTotal: 2 } &&
            group.Report.PersonIds.SequenceEqual(new[] { originalId }),
            "empty period begins from verified populated historical report");
        ExecuteBoundButton(presenter, excel.OpenPreviewCommand);
        await WaitForAsync(() => !excel.IsBusy);
        Require(excel.CanConfirm && excel.Preview is { AttendanceTotal: 1, MovementTotal: 2 },
            "empty period begins with real prior populated approval");
        string emptyDate = DateOnly.ParseExact(priorDate, "yyyy-MM-dd", CultureInfo.InvariantCulture)
            .AddDays(-1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        EnterText(presenter, "تاريخ بداية التقرير الجماعي YYYY-MM-DD", emptyDate);
        EnterText(presenter, "تاريخ نهاية التقرير الجماعي YYYY-MM-DD", emptyDate);
        Require(group.Report is null && !excel.IsOpen && excel.Preview is null &&
            !excel.ConfirmCommand.CanExecute(null) && !excel.OpenPreviewCommand.CanExecute(null) &&
            group.SelectedPeople.Select(person => person.PersonId).SequenceEqual(new[] { originalId }),
            "empty period edit revokes populated approval and preserves original identity");
        ExecuteBoundButton(presenter, group.RunCommand);
        await WaitForAsync(() => !group.IsLoading);
        Require(group.Report is { PersonCount: 1, AttendanceTotal: 0, MovementTotal: 0 } &&
            group.Report.DateFrom == emptyDate && group.Report.DateTo == emptyDate &&
            group.Report.PersonIds.SequenceEqual(new[] { originalId }) &&
            group.Report.Persons.Single() is { AttendanceTotal: 0, MovementTotal: 0 } &&
            group.Report.StatusTotals.Count == 0 && group.Report.DailyStatuses.Count == 0 &&
            group.Report.Persons.Single().StatusTotals.Count == 0,
            "empty period canonical report retains person but invents no historical records: " + group.ErrorMessage);
        string sentinel = Path.Combine(outputFolder, "empty-period-prior.txt");
        File.WriteAllText(sentinel, "retain existing report data");
        string originalHash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(sentinel)));
        Require(Directory.GetFiles(outputFolder).Length == 1 &&
            string.Equals(await new OutputDirectorySettings(db).GetAsync(), outputFolder, StringComparison.OrdinalIgnoreCase),
            "empty period export destination is isolated and reviewed");
        ExecuteBoundButton(presenter, excel.OpenPreviewCommand);
        await WaitForAsync(() => !excel.IsBusy);
        Require(excel.Preview is { PersonCount: 1, AttendanceTotal: 0, MovementTotal: 0 } &&
            excel.Preview.DateFrom == emptyDate && excel.Preview.DateTo == emptyDate &&
            excel.Preview.PersonIds.SequenceEqual(new[] { originalId }) && excel.CanConfirm &&
            Directory.GetFiles(outputFolder).Length == 1,
            "empty period fresh Excel approval matches zero facts and writes nothing");
        await RecordProbeOperatorActionAsync(vm, "confirm empty historical period workbook");
        long audits = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;");
        ExecuteBoundButton(presenter, excel.ConfirmCommand);
        await WaitForAsync(() => !excel.IsBusy);
        Require(excel.Receipt is { SheetCount: 4, PersonCount: 1, AttendanceTotal: 0, MovementTotal: 0, DailyRows: 0 } &&
            excel.Preview is null && !excel.ConfirmCommand.CanExecute(null),
            "empty period Excel receipt proves four sheets zero facts and single-use approval: " + excel.Error);
        string file = excel.Receipt!.FilePath;
        Require(string.Equals(Path.GetDirectoryName(file), outputFolder, StringComparison.OrdinalIgnoreCase) &&
            Directory.GetFiles(outputFolder).Length == 2 && Directory.GetFiles(outputFolder, "*.part").Length == 0 &&
            File.Exists(sentinel) && Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(sentinel))) == originalHash,
            "empty period workbook publication preserves existing file and leaves no partial");
        using (var archive = ZipFile.OpenRead(file))
        {
            XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            using (var workbook = archive.GetEntry("xl/workbook.xml")!.Open())
                Require(XDocument.Load(workbook).Descendants(ns + "sheet")
                    .Select(sheet => (string?)sheet.Attribute("name"))
                    .SequenceEqual(new[] { "الأفراد", "الحالات", "الملخص اليومي", "حالات الأفراد" }),
                    "empty period independent workbook declares exact four sheets");
            Require(archive.Entries.Count(entry => entry.FullName.StartsWith("xl/worksheets/sheet", StringComparison.Ordinal) &&
                entry.FullName.EndsWith(".xml", StringComparison.Ordinal)) == 4,
                "empty period independent workbook contains exactly four worksheet parts");
            for (int i = 1; i <= 4; i++)
            {
                using var stream = archive.GetEntry($"xl/worksheets/sheet{i}.xml")!.Open();
                var doc = XDocument.Load(stream);
                var rows = doc.Descendants(ns + "row").ToArray();
                Require(rows.Length == (i == 1 ? 4 : 3) &&
                    rows.Take(3).Select(row => (string?)row.Attribute("r")).SequenceEqual(new[] { "1", "2", "3" }) &&
                    rows[1].Descendants(ns + "t").Single().Value.Contains("من: " + emptyDate + " — إلى: " + emptyDate, StringComparison.Ordinal) &&
                    !doc.Descendants(ns + "f").Any() &&
                    doc.Descendants(ns + "sheetView").Single().Attribute("rightToLeft")?.Value == "1",
                    "empty period independent sheet readback proves date metadata RTL and no fabricated detail rows");
                if (i == 1)
                {
                    var cells = rows[3].Elements(ns + "c").ToDictionary(cell => (string)cell.Attribute("r")!,
                        cell => cell.Descendants(ns + "t").Single().Value, StringComparer.Ordinal);
                    Require(cells["A4"] == originalId && cells["C4"] == "923461" &&
                        cells["G4"] == "0" && cells["H4"] == "0",
                        "empty period independent person sheet preserves identity with explicit zero totals");
                }
            }
        }
        Require(await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM Persons;", 1),
                ("SELECT COUNT(*) FROM PersonnelMovements;", 2),
                ("SELECT COUNT(*) FROM AttendanceRecords;", 1),
                ("SELECT COUNT(*) FROM AuditEvents;", audits + 1)),
            "empty period export preserves SQLCipher person attendance movement and adds one audit");
        await VerifyGroupExportAuditAsync(db, vm.Username, file, excel.Receipt!.Fingerprint, 1, 0, 0);
        ExecuteBoundButton(presenter, excel.CloseCommand);
        ExecuteBoundButton(presenter, group.CloseCommand);
        Require(!group.IsOpen && !excel.IsOpen && group.SelectedCount == 0 &&
            group.Report is null && excel.Preview is null && excel.Receipt is null,
            "empty period close clears report approval and receipt");
        Console.WriteLine("NATIVE PROBE CHECKPOINT: empty historical period Excel publication and independent readback verified");
    }

    // Synthetic paging data only, in the disposable encrypted fixture. All
    // subsequent reads and group actions use the genuine WPF/canonical backend.
    private static async Task ProbeMultiPageGroupAsync(ContentControl presenter, NativeShellViewModel vm,
        AlTamamDbContext db, string outputFolder, string fixtureActorId)
    {
        TraceStage("multi-page group fixture preparation");
        string date = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        string now = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture);
        using (var connection = db.CreateOpenConnection())
        using (var transaction = connection.BeginTransaction())
        using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = """
                INSERT INTO Persons(PersonId,CurrentVisibleName,NormalizedName,CurrentServiceNumberA,
                    NormalizedServiceNumberA,FirstRecordedLocalDate,FirstRecordedAtUtc,OrganizationalStatus,ActiveFlag,RowVersion)
                VALUES($id,$name,$name,$number,$number,$date,$now,1,1,1);
                INSERT INTO PersonIdentityHistory(PersonId,NameSnapshot,ServiceNumberASnapshot,ValidFromLocalDate,
                    ValidToLocalDate,ChangedByUserId,RecordedAtUtc,Reason)
                VALUES($id,$name,$number,$date,NULL,$actor,$now,'Synthetic paging fixture');
                INSERT INTO PersonAssignments(AssignmentId,PersonId,SiteId,ValidFromLocalDate,
                    ValidToLocalDate,SourceMovementId,CreatedAtUtc)
                VALUES($assignment,$id,'SITE-UNSPECIFIED',$date,NULL,NULL,$now);
                """;
            command.Parameters.AddWithValue("$id", "");
            command.Parameters.AddWithValue("$name", "");
            command.Parameters.AddWithValue("$number", "");
            command.Parameters.AddWithValue("$assignment", "");
            command.Parameters.AddWithValue("$date", date);
            command.Parameters.AddWithValue("$now", now);
            command.Parameters.AddWithValue("$actor", fixtureActorId);
            for (int i = 1; i <= 101; i++)
            {
                string suffix = i.ToString("D3", CultureInfo.InvariantCulture);
                command.Parameters["$id"].Value = "PER-PAGING-" + suffix;
                command.Parameters["$name"].Value = "PAGING " + suffix;
                command.Parameters["$number"].Value = (924000 + i).ToString(CultureInfo.InvariantCulture);
                command.Parameters["$assignment"].Value = "ASG-PAGING-" + suffix;
                await command.ExecuteNonQueryAsync();
            }
            transaction.Commit();
        }
        Require(await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM Persons;", 102),
                ("SELECT COUNT(*) FROM PersonIdentityHistory WHERE PersonId LIKE 'PER-PAGING-%';", 101),
                ("SELECT COUNT(*) FROM PersonAssignments WHERE PersonId LIKE 'PER-PAGING-%' AND ValidToLocalDate IS NULL;", 101)),
            "paging fixture has 102 genuine encrypted roster records with 101 synthetic identities");
        // Reuse the existing encrypted fixture and return to its original
        // administration page before testing group-selection pagination.
        await RecordProbeOperatorActionAsync(vm, "multi-page native dashboard");
        long dashboardPagingAudits = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;");
        vm.NavigateCommand.Execute(NativeScreen.Dashboard);
        var pagingDashboard = vm.Dashboard;
        await WaitForAsync(() => ReferenceEquals(presenter.Content, pagingDashboard) &&
            pagingDashboard.IsDataConnected && !pagingDashboard.IsLoading &&
            pagingDashboard.TotalRows == 102 && pagingDashboard.Rows.Count == 100 &&
            FindVisual<NativeDashboardView>(presenter) is { IsLoaded: true, IsVisible: true });
        var pagingView = FindVisual<NativeDashboardView>(presenter)!;
        var pagingGrid = (DataGrid)pagingView.FindName("PersonnelGrid");
        string[] pagingHeaders = ["الرقم", "الرقم (ع)", "الاسم", "الموقع", "الحالة"];
        RequireGrid(pagingGrid, pagingHeaders, 5 + pagingDashboard.CustomColumns.Count, 100);
        var expectedFirstPage = Enumerable.Range(1, 100)
            .Select(i => "PER-PAGING-" + i.ToString("D3", CultureInfo.InvariantCulture)).ToArray();
        Require(pagingDashboard.TotalForce == 102 && pagingDashboard.Page == 1 &&
            pagingDashboard.HasNext && pagingDashboard.NextPageCommand.CanExecute(null) &&
            !pagingDashboard.PreviousPageCommand.CanExecute(null), "dashboard pagination first page commands");
        Require(pagingGrid.Items.Cast<NativeDashboardRow>().Select(x => x.PersonId).SequenceEqual(expectedFirstPage) &&
            pagingGrid.Items.Cast<NativeDashboardRow>().Select(x => x.RowNumber).SequenceEqual(Enumerable.Range(1, 100)),
            "dashboard pagination first hundred ordered identities and serials");

        await RecordProbeOperatorActionAsync(vm, "dashboard next page");
        ExecuteBoundButton(pagingView, pagingDashboard.NextPageCommand);
        await WaitForAsync(() => pagingDashboard.IsDataConnected && !pagingDashboard.IsLoading &&
            pagingDashboard.Page == 2 && pagingDashboard.Rows.Count == 2 && pagingGrid.Items.Count == 2);
        RequireGrid(pagingGrid, pagingHeaders, 5 + pagingDashboard.CustomColumns.Count, 2);
        var lastPage = pagingGrid.Items.Cast<NativeDashboardRow>().ToArray();
        Require(lastPage.Select(x => x.ServiceNumberA).SequenceEqual(new[] { "924101", "923461" }) &&
            lastPage[0].PersonId == "PER-PAGING-101" &&
            lastPage.Select(x => x.RowNumber).SequenceEqual(new[] { 101, 102 }) &&
            !lastPage.Any(x => expectedFirstPage.Contains(x.PersonId, StringComparer.Ordinal)),
            "dashboard pagination second page exact boundary without duplicate identities");
        Require(pagingDashboard.TotalForce == 102 && pagingDashboard.TotalRows == 102 &&
            !pagingDashboard.HasNext && !pagingDashboard.NextPageCommand.CanExecute(null) &&
            pagingDashboard.PreviousPageCommand.CanExecute(null), "dashboard pagination last page commands");

        await RecordProbeOperatorActionAsync(vm, "dashboard previous page");
        ExecuteBoundButton(pagingView, pagingDashboard.PreviousPageCommand);
        await WaitForAsync(() => pagingDashboard.IsDataConnected && !pagingDashboard.IsLoading &&
            pagingDashboard.Page == 1 && pagingGrid.Items.Count == 100);
        Require(pagingGrid.Items.Cast<NativeDashboardRow>().Select(x => x.PersonId).SequenceEqual(expectedFirstPage) &&
            !pagingDashboard.PreviousPageCommand.CanExecute(null) && pagingDashboard.NextPageCommand.CanExecute(null),
            "dashboard pagination previous page restores exact identities");

        await RecordProbeOperatorActionAsync(vm, "dashboard page boundary search");
        ExecuteBoundButton(pagingView, pagingDashboard.NextPageCommand);
        await WaitForAsync(() => pagingDashboard.IsDataConnected && !pagingDashboard.IsLoading &&
            pagingDashboard.Page == 2 && pagingGrid.Items.Count == 2);
        EnterText(pagingView, "بحث بالاسم أو الرقم (ع)", "924001");
        ExecuteBoundButton(pagingView, pagingDashboard.SearchCommand);
        await WaitForAsync(() => pagingDashboard.IsDataConnected && !pagingDashboard.IsLoading &&
            pagingDashboard.Page == 1 && pagingDashboard.TotalRows == 1 && pagingGrid.Items.Count == 1);
        Require(pagingDashboard.TotalForce == 102 && pagingDashboard.Rows.Single().PersonId == expectedFirstPage[0] &&
            !pagingDashboard.NextPageCommand.CanExecute(null) && !pagingDashboard.PreviousPageCommand.CanExecute(null),
            "dashboard pagination search resets page and preserves independent force");
        await RecordProbeOperatorActionAsync(vm, "dashboard pagination clear search");
        ExecuteBoundButton(pagingView, pagingDashboard.ClearSearchCommand);
        await WaitForAsync(() => pagingDashboard.IsDataConnected && !pagingDashboard.IsLoading &&
            pagingDashboard.Page == 1 && pagingDashboard.TotalRows == 102 && pagingGrid.Items.Count == 100);
        Require(pagingGrid.Items.Cast<NativeDashboardRow>().Select(x => x.PersonId).SequenceEqual(expectedFirstPage) &&
            pagingDashboard.SearchDraft.Length == 0 && pagingDashboard.NextPageCommand.CanExecute(null),
            "dashboard pagination clear restores full first page");
        Require(await CountAsync(db, "SELECT COUNT(*) FROM Persons;") == 102 &&
            await CountAsync(db, "SELECT COUNT(*) FROM AttendanceRecords;") == 1 &&
            await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;") == dashboardPagingAudits,
            "dashboard pagination preserves durable records and audit");
        Console.WriteLine("NATIVE DASHBOARD PAGINATION ACCEPTANCE PASS");

        // The existing disposable paging fixture already contains 101 matching
        // identities. Exercise the actual bounded all-status lookup separately
        // from the Dashboard's 100-row page; do not seed another fixture.
        await RecordProbeOperatorActionAsync(vm, "bounded unified person lookup");
        long boundedLookupAudits = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;");
        Require(await CountAsync(db, "SELECT COUNT(*) FROM Persons WHERE CurrentVisibleName LIKE 'PAGING %';") == 101,
            "bounded lookup fixture has 101 matching encrypted identities");
        var boundedLookup = pagingDashboard.PersonLookup;
        ExecuteBoundButton(pagingView, boundedLookup.OpenCommand);
        await WaitForAsync(() => boundedLookup.IsOpen &&
            FindVisible<TextBox>(pagingView, t =>
                System.Windows.Automation.AutomationProperties.GetName(t) ==
                    "البحث الموحد بالاسم أو الرقم (ع)") is not null);
        EnterText(pagingView, "البحث الموحد بالاسم أو الرقم (ع)", "PAGING");
        ExecuteBoundButton(pagingView, boundedLookup.SearchCommand);
        await WaitForAsync(() => !boundedLookup.IsBusy);
        var matchingIds = expectedFirstPage.Append("PER-PAGING-101").ToHashSet(StringComparer.Ordinal);
        Require(boundedLookup.Rows.Count == 50 &&
            boundedLookup.Rows.Select(x => x.PersonId).Distinct(StringComparer.Ordinal).Count() == 50 &&
            boundedLookup.Rows.All(x => matchingIds.Contains(x.PersonId) && x.OrganizationalStatus == 1 &&
                x.Name == "PAGING " + x.PersonId["PER-PAGING-".Length..]) &&
            boundedLookup.Notice == "تم عرض 50 نتيجة (الحد 50).",
            "bounded lookup returns exactly 50 distinct matching active identities");
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        var boundedLookupGrid = FindVisible<DataGrid>(pagingView, grid =>
            ReferenceEquals(grid.ItemsSource, boundedLookup.Rows));
        Require(boundedLookupGrid is not null, "bounded lookup bound results grid exists");
        RequireGrid(boundedLookupGrid!, new[] { "الرقم (ع)", "الاسم", "الموقع", "الوضع التنظيمي" }, 4, 50);
        Require(boundedLookupGrid!.FlowDirection == FlowDirection.RightToLeft &&
            boundedLookupGrid.Items.Cast<NativePersonLookupRow>().Select(x => x.PersonId)
                .SequenceEqual(boundedLookup.Rows.Select(x => x.PersonId)),
            "bounded lookup real RTL grid contains only returned identities");
        // Pick an actual omitted identity rather than assuming backend ordering.
        string omittedId = matchingIds.OrderBy(id => id, StringComparer.Ordinal)
            .First(id => !boundedLookup.Rows.Any(row => row.PersonId == id));
        string omittedNumber = (924000 + int.Parse(omittedId["PER-PAGING-".Length..],
            CultureInfo.InvariantCulture)).ToString(CultureInfo.InvariantCulture);
        EnterText(pagingView, "البحث الموحد بالاسم أو الرقم (ع)", omittedNumber);
        Require(boundedLookup.Rows.Count == 0 && boundedLookup.SearchCommand.CanExecute(null),
            "bounded lookup term edit removes stale capped results");
        ExecuteBoundButton(pagingView, boundedLookup.SearchCommand);
        await WaitForAsync(() => !boundedLookup.IsBusy);
        Require(boundedLookup.Rows.Count == 1 && boundedLookup.Rows[0].PersonId == omittedId &&
            boundedLookup.Rows[0].ServiceNumberA == omittedNumber,
            "bounded lookup exact search reaches identity beyond first page");
        ExecuteBoundButton(pagingView, boundedLookup.CloseCommand);
        await WaitForAsync(() => !boundedLookup.IsOpen && !boundedLookupGrid.IsVisible);
        Require(boundedLookup.Rows.Count == 0 && boundedLookup.Term.Length == 0 &&
            !boundedLookup.SearchCommand.CanExecute(null) && pagingDashboard.TotalForce == 102 &&
            pagingDashboard.TotalRows == 102 && pagingDashboard.Page == 1 &&
            pagingDashboard.Rows.Select(x => x.PersonId).SequenceEqual(expectedFirstPage) &&
            await CountAsync(db, "SELECT COUNT(*) FROM Persons;") == 102 &&
            await CountAsync(db, "SELECT COUNT(*) FROM AttendanceRecords;") == 1 &&
            await CountAsync(db, "SELECT COUNT(*) FROM PersonnelMovements;") == 2 &&
            await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;") == boundedLookupAudits,
            "bounded lookup close preserves roster paging and durable records");
        Console.WriteLine("NATIVE PERSON LOOKUP LIMIT ACCEPTANCE PASS");

        vm.NavigateCommand.Execute(NativeScreen.Administration);
        await WaitForAsync(() => ReferenceEquals(presenter.Content, vm.Administration) &&
            vm.Administration.IsDataConnected && !vm.Administration.IsLoading &&
            vm.Administration.TotalRows == 102 &&
            FindVisible<Button>(presenter, b => ReferenceEquals(b.Command, vm.Administration.OpenGroupReportCommand)) is not null);
        await RecordProbeOperatorActionAsync(vm, "multi-page native group selection");
        var admin = vm.Administration;
        await admin.RefreshAsync();
        await WaitForAsync(() => admin.IsDataConnected && !admin.IsLoading && admin.TotalRows == 102);
        Require(admin.Page == 1 && admin.HasNext && admin.Rows.Count == 100,
            "paging native origin has real next page");
        var priorFiles = Directory.GetFiles(outputFolder).ToDictionary(file => file,
            file => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file))), StringComparer.Ordinal);
        long audits = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;");
        ExecuteBoundButton(presenter, admin.OpenGroupReportCommand);
        var group = admin.GroupReport;
        var excel = group.Excel;
        await WaitForAsync(() => group.IsOpen && !group.IsLoading &&
            FindVisible<NativePersonnelGroupReportView>(presenter, _ => true) is not null);
        var picker = (ListBox)FindVisible<NativePersonnelGroupReportView>(presenter, _ => true)!.FindName("GroupPeopleSelector");
        Require(group.IsPagedPicker && group.RosterPage == 1 && group.SelectedCount == 0 &&
            group.NextRosterPageCommand.CanExecute(null) && !group.PreviousRosterPageCommand.CanExecute(null),
            "paging begins unapproved with genuine first-page navigation");
        var firstPageIds = group.CandidateRows.Select(row => row.PersonId).ToHashSet(StringComparer.Ordinal);
        Require(firstPageIds.Count == 100 &&
            firstPageIds.SetEquals(Enumerable.Range(1, 100).Select(i =>
                "PER-PAGING-" + i.ToString("D3", CultureInfo.InvariantCulture))),
            "paging first page matches all 100 independently expected sorted synthetic identities");
        TraceStage("paging first page verified; approve synthetic identity 001");
        var first = group.CandidateRows.Single(row => row.PersonId == "PER-PAGING-001");
        picker.SelectedItems.Add(first);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Require(group.SelectedCount == 0 && !group.RunCommand.CanExecute(null),
            "paging highlighting alone does not approve first-page identity");
        ExecuteBoundButton(presenter, group.AddPageSelectionCommand);
        Require(group.SelectedPeople.Single().PersonId == first.PersonId,
            "paging first identity explicitly approved");
        ExecuteBoundButton(presenter, group.RunCommand);
        await WaitForAsync(() => !group.IsLoading);
        Require(group.Report is { PersonCount: 1, AttendanceTotal: 0, MovementTotal: 0 } &&
            group.Report.PersonIds.SequenceEqual(new[] { first.PersonId }),
            "paging initial report includes exact first-page identity");
        ExecuteBoundButton(presenter, excel.OpenPreviewCommand);
        await WaitForAsync(() => !excel.IsBusy);
        Require(excel.CanConfirm && excel.Preview is { PersonCount: 1 },
            "paging initial export approval exists before page transition");
        ExecuteBoundButton(presenter, group.NextRosterPageCommand);
        await WaitForAsync(() => !group.IsLoading && group.RosterPage == 2);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Require(group.IsOpen && admin.Page == 1 && group.SelectedPeople.Single().PersonId == first.PersonId &&
            group.CandidateRows.All(row => !firstPageIds.Contains(row.PersonId)) &&
            picker.SelectedItems.Count == 0 && group.Report is null && excel.Preview is null &&
            !excel.IsOpen && !excel.ConfirmCommand.CanExecute(null),
            "paging next page preserves approved identity but revokes old report and Excel approval");
        // SQL orders CurrentVisibleName then PersonId; the Arabic return fixture
        // sorts after the 101 ASCII PAGING names. Page 2 must contain both.
        Require(group.CandidateRows.Count == 2 &&
            group.CandidateRows.Count(row => row.PersonId == "PER-PAGING-101") == 1 &&
            group.CandidateRows.Count(row => row.ServiceNumberA == "923461") == 1 &&
            !group.NextRosterPageCommand.CanExecute(null),
            "paging second page contains expected synthetic boundary identity and original return fixture");
        TraceStage("paging second page verified; approve synthetic identity 101");
        var second = group.CandidateRows.Single(row => row.PersonId == "PER-PAGING-101");
        picker.SelectedItems.Add(second);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Require(group.SelectedCount == 1, "paging second highlight needs explicit approval");
        ExecuteBoundButton(presenter, group.AddPageSelectionCommand);
        var ids = new[] { first.PersonId, second.PersonId };
        Require(group.SelectedPeople.Select(row => row.PersonId).SequenceEqual(ids),
            "paging two distinct page identities approved in exact order");
        ExecuteBoundButton(presenter, group.PreviousRosterPageCommand);
        await WaitForAsync(() => !group.IsLoading && group.RosterPage == 1);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Require(group.CandidateRows.Select(row => row.PersonId).ToHashSet(StringComparer.Ordinal).SetEquals(firstPageIds) &&
            group.SelectedPeople.Select(row => row.PersonId).SequenceEqual(ids),
            "paging return to first page preserves both approved identities");
        Require(group.CandidateRows.Count(row => row.PersonId == first.PersonId) == 1,
            "paging first identity exists exactly once on refreshed first page");
        picker.SelectedItems.Add(group.CandidateRows.Single(row => row.PersonId == first.PersonId));
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        if (group.AddPageSelectionCommand.CanExecute(null))
            ExecuteBoundButton(presenter, group.AddPageSelectionCommand);
        Require(group.SelectedCount == 2 && group.SelectedPeople.Select(row => row.PersonId).SequenceEqual(ids),
            "paging repeated approval across refreshed page cannot duplicate identity");
        TraceStage("paging duplicate rejection verified; canonical report and preview");
        await RecordProbeOperatorActionAsync(vm, "multi-page exact report and preview");
        ExecuteBoundButton(presenter, group.RunCommand);
        await WaitForAsync(() => !group.IsLoading);
        Require(group.Report is { PersonCount: 2, AttendanceTotal: 0, MovementTotal: 0 } &&
            group.Report.PersonIds.SequenceEqual(ids) &&
            group.Report.Persons.Select(row => row.PersonId).ToHashSet(StringComparer.Ordinal).SetEquals(ids),
            "paging canonical report excludes all 100 nonselected people");
        ExecuteBoundButton(presenter, excel.OpenPreviewCommand);
        await WaitForAsync(() => !excel.IsBusy);
        Require(excel.Preview is { PersonCount: 2, AttendanceTotal: 0, MovementTotal: 0 } &&
            excel.Preview.PersonIds.SequenceEqual(ids) && excel.CanConfirm,
            "paging fresh Excel preview uses exactly the two approved page identities");
        TraceStage("paging exact two-person preview verified; remove off-page identity");
        await WaitForAsync(() => FindVisible<Button>(presenter, button =>
            ReferenceEquals(button.Command, group.RemoveSelectedPersonCommand) &&
            ReferenceEquals(button.CommandParameter, second)) is { IsEnabled: true });
        var remove = FindVisible<Button>(presenter, button =>
            ReferenceEquals(button.Command, group.RemoveSelectedPersonCommand) &&
            ReferenceEquals(button.CommandParameter, second))!;
        group.RemoveSelectedPersonCommand.Execute(remove.CommandParameter);
        Require(group.SelectedPeople.Single().PersonId == first.PersonId &&
            group.Report is null && excel.Preview is null && !excel.ConfirmCommand.CanExecute(null),
            "paging removal of off-page identity invalidates prior export");
        ExecuteBoundButton(presenter, group.RunCommand);
        await WaitForAsync(() => !group.IsLoading);
        Require(group.Report is { PersonCount: 1, AttendanceTotal: 0, MovementTotal: 0 } &&
            group.Report.PersonIds.SequenceEqual(new[] { first.PersonId }),
            "paging fresh report after off-page removal excludes removed identity");
        ExecuteBoundButton(presenter, group.CloseCommand);
        Require(!group.IsOpen && group.SelectedCount == 0 && group.Report is null && !excel.IsOpen &&
            await CountsMatchAsync(db,
                ("SELECT COUNT(*) FROM Persons;", 102),
                ("SELECT COUNT(*) FROM PersonnelMovements;", 2),
                ("SELECT COUNT(*) FROM AttendanceRecords;", 1),
                ("SELECT COUNT(*) FROM AuditEvents;", audits)) &&
            Directory.GetFiles(outputFolder).Length == priorFiles.Count &&
            priorFiles.All(entry => File.Exists(entry.Key) &&
                Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(entry.Key))) == entry.Value),
            "paging report preview and close preserve all existing durable records and workbook hashes");
        Console.WriteLine("NATIVE PROBE CHECKPOINT: multi-page group selection and exact Excel approval verified");
    }

    private static async Task VerifyGroupExportAuditAsync(AlTamamDbContext db, string username,
        string file, string fingerprint, int people, long attendance, long movements)
    {
        using var connection = db.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT a.ActorUsernameSnapshot, a.NewValueJson, a.PriorEventHash,
                (SELECT b.EventHash FROM AuditEvents b WHERE b.rowid<a.rowid ORDER BY b.rowid DESC LIMIT 1),
                a.TargetEntityType, a.EventHash, a.ActorUserId,
                (SELECT UserId FROM Users WHERE Username=a.ActorUsernameSnapshot)
            FROM AuditEvents a WHERE a.OperationCode='PERSONNEL_EXCEL_EXPORT'
            ORDER BY a.rowid DESC LIMIT 1;
            """;
        using var reader = await command.ExecuteReaderAsync();
        Require(await reader.ReadAsync() && reader.GetString(0) == username &&
            reader.GetString(2) == reader.GetString(3) && reader.GetString(4) == "ExcelExport" &&
            reader.GetString(5).Length == 64 && reader.GetString(6) == reader.GetString(7),
            "group audit verifies real actor and immutable previous event hash");
        var meta = System.Text.Json.Nodes.JsonNode.Parse(reader.GetString(1))!.AsObject();
        Require(meta["mode"]!.GetValue<string>() == "nativeGroup" &&
            meta["fileName"]!.GetValue<string>() == Path.GetFileName(file) &&
            meta["sha256"]!.GetValue<string>() == Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file))).ToLowerInvariant() &&
            meta["fingerprint"]!.GetValue<string>() == fingerprint &&
            meta["personCount"]!.GetValue<int>() == people &&
            meta["attendanceTotal"]!.GetValue<long>() == attendance &&
            meta["movementTotal"]!.GetValue<long>() == movements &&
            meta["sheetCount"]!.GetValue<int>() == 4 &&
            !meta.ContainsKey("personIds") && !meta.ContainsKey("filePath"),
            "group audit reconciles actual workbook hash and approved counters without personal contents");
    }

    private static async Task ProbeGroupExportAuditFailureAsync(ContentControl presenter, NativeShellViewModel vm,
        AlTamamDbContext db, NativePersonnelGroupReportViewModel group, string folder)
    {
        var excel = group.Excel;
        await RecordProbeOperatorActionAsync(vm, "group Excel audit failure rollback");
        long audits = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;");
        var prior = Directory.GetFiles(folder).ToDictionary(path => path,
            path => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))), StringComparer.Ordinal);
        ExecuteBoundButton(presenter, excel.OpenPreviewCommand);
        await WaitForAsync(() => !excel.IsBusy);
        Require(excel.CanConfirm && await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;") == audits &&
            Directory.GetFiles(folder).Length == prior.Count,
            "group audit preview writes neither file nor audit");
        // Test-only fault on this disposable database. No production schema change.
        using (var connection = db.CreateOpenConnection())
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                CREATE TRIGGER ProbeRejectGroupExportAudit BEFORE INSERT ON AuditEvents
                WHEN NEW.OperationCode='PERSONNEL_EXCEL_EXPORT'
                BEGIN SELECT RAISE(ABORT,'synthetic audit failure'); END;
                """;
            await command.ExecuteNonQueryAsync();
        }
        try
        {
            ExecuteBoundButton(presenter, excel.ConfirmCommand);
            await WaitForAsync(() => !excel.IsBusy);
            Require(excel.Receipt is null && excel.Preview is null &&
                !excel.ConfirmCommand.CanExecute(null) && !string.IsNullOrWhiteSpace(excel.Error) &&
                await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;") == audits &&
                Directory.GetFiles(folder).Length == prior.Count &&
                Directory.GetFiles(folder, "*.part").Length == 0 &&
                prior.All(entry => File.Exists(entry.Key) &&
                    Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(entry.Key))) == entry.Value),
                "group failed audit removes new workbook preserves prior files and consumes approval");
        }
        finally
        {
            using var connection = db.CreateOpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = "DROP TRIGGER IF EXISTS ProbeRejectGroupExportAudit;";
            await command.ExecuteNonQueryAsync();
        }
        ExecuteBoundButton(presenter, excel.CloseCommand);
    }

    private static async Task ProbeGroupExportDestinationDriftAsync(ContentControl presenter, NativeShellViewModel vm,
        AlTamamDbContext db, NativePersonnelGroupReportViewModel group, string folder)
    {
        var excel = group.Excel;
        await RecordProbeOperatorActionAsync(vm, "group Excel destination drift");
        string alternate = Directory.CreateDirectory(Path.Combine(folder, "destination-drift-fixture")).FullName;
        var prior = Directory.GetFiles(folder).ToDictionary(path => path,
            path => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))), StringComparer.Ordinal);
        long audits = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;");
        async Task SetFixtureFolderAsync(string path)
        {
            // Simulate an independent settings change without inventing a user
            // operation or enabling the backup scheduler in this disposable DB.
            using var connection = db.CreateOpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = "UPDATE AppSettings SET SettingValue=$folder WHERE SettingKey='PreferredBackupDirectory';";
            command.Parameters.AddWithValue("$folder", path);
            Require(await command.ExecuteNonQueryAsync() == 1, "group destination fixture updated exactly one setting");
        }
        try
        {
            ExecuteBoundButton(presenter, excel.OpenPreviewCommand);
            await WaitForAsync(() => !excel.IsBusy);
            Require(excel.CanConfirm && excel.Preview is not null, "group destination initial preview approved");
            string oldFingerprint = excel.Preview!.Fingerprint;
            await SetFixtureFolderAsync(alternate);
            Require(string.Equals(await new OutputDirectorySettings(db).GetAsync(), alternate, StringComparison.Ordinal),
                "group destination fixture changed after approval");
            ExecuteBoundButton(presenter, excel.ConfirmCommand);
            await WaitForAsync(() => !excel.IsBusy);
            Require(excel.Receipt is null && excel.Preview is null &&
                !excel.ConfirmCommand.CanExecute(null) && !string.IsNullOrWhiteSpace(excel.Error) &&
                Directory.GetFiles(alternate).Length == 0 &&
                Directory.GetFiles(folder).Length == prior.Count &&
                await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;") == audits,
                "group destination drift rejects stale confirmation before any new file or audit");
            ExecuteBoundButton(presenter, excel.CloseCommand);
            ExecuteBoundButton(presenter, excel.OpenPreviewCommand);
            await WaitForAsync(() => !excel.IsBusy);
            Require(excel.CanConfirm && excel.Preview is not null &&
                excel.Preview.Fingerprint != oldFingerprint &&
                Directory.GetFiles(alternate).Length == 0,
                "group destination changed folder requires a distinct fresh approval fingerprint");
            ExecuteBoundButton(presenter, excel.CloseCommand);
        }
        finally
        {
            await SetFixtureFolderAsync(folder);
            Directory.Delete(alternate, recursive: false);
        }
        Require(string.Equals(await new OutputDirectorySettings(db).GetAsync(), folder, StringComparison.Ordinal) &&
            await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;") == audits &&
            Directory.GetFiles(folder).Length == prior.Count &&
            prior.All(entry => File.Exists(entry.Key) &&
                Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(entry.Key))) == entry.Value),
            "group destination regression preserves prior workbook hashes and audit ledger");
        Console.WriteLine("NATIVE PROBE CHECKPOINT: group Excel destination-bound approval and stale-path rejection verified");
    }

    private static async Task ProbeGroupExportReparseAsync(ContentControl presenter, NativeShellViewModel vm,
        AlTamamDbContext db, NativePersonnelGroupReportViewModel group, string folder)
    {
        TraceStage("group export junction safety");
        await RecordProbeOperatorActionAsync(vm, "group export junction safety");
        string databaseDirectory = Path.GetDirectoryName(db.DatabasePath)!;
        string target = Directory.CreateDirectory(Path.Combine(databaseDirectory, "probe-reparse-target")).FullName;
        string child = Directory.CreateDirectory(Path.Combine(target, "child")).FullName;
        string link = Path.Combine(folder, "probe-reparse-junction");
        string nested = Path.Combine(link, "child");
        string sentinel = Path.Combine(child, "sentinel.txt");
        File.WriteAllText(sentinel, "immutable fixture sentinel");
        string digest = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(sentinel)));
        var prior = Directory.GetFiles(folder).ToDictionary(path => path,
            path => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))), StringComparer.Ordinal);
        long audits = await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;");
        async Task SetFixtureFolderAsync(string path)
        {
            using var connection = db.CreateOpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = "UPDATE AppSettings SET SettingValue=$folder WHERE SettingKey='PreferredBackupDirectory';";
            command.Parameters.AddWithValue("$folder", path);
            Require(await command.ExecuteNonQueryAsync() == 1, "junction fixture updated exactly one setting");
        }
        try
        {
            // A directory junction needs no symbolic-link developer mode.
            // All paths are generated inside this isolated fixture.
            var start = new System.Diagnostics.ProcessStartInfo
            {
                FileName = Path.Combine(Environment.SystemDirectory, "cmd.exe"),
                Arguments = $"/d /c mklink /J \"{link}\" \"{target}\"",
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using (var process = System.Diagnostics.Process.Start(start) ??
                throw new InvalidOperationException("Cannot start junction fixture command"))
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
                try { await process.WaitForExitAsync(timeout.Token); }
                catch (OperationCanceledException)
                {
                    if (!process.HasExited) process.Kill(entireProcessTree: true);
                    throw new InvalidOperationException("Junction fixture creation timed out");
                }
                Require(process.ExitCode == 0, "junction fixture creation succeeds");
            }
            Require(Directory.Exists(nested) &&
                (File.GetAttributes(link) & FileAttributes.ReparsePoint) != 0 &&
                File.Exists(Path.Combine(nested, "sentinel.txt")),
                "junction fixture proves actual Windows reparse redirection");
            Require(OutputDirectorySettings.IsSafeDirectory(folder, db.DatabasePath, out _) &&
                !OutputDirectorySettings.IsSafeDirectory(target, db.DatabasePath, out _) &&
                !OutputDirectorySettings.IsSafeDirectory(link, db.DatabasePath, out _) &&
                !OutputDirectorySettings.IsSafeDirectory(nested, db.DatabasePath, out _) &&
                !OutputDirectorySettings.IsUsableDirectory(nested, db.DatabasePath),
                "output policy rejects direct junction and junction ancestor before probing writes");
            await SetFixtureFolderAsync(nested);
            var excel = group.Excel;
            ExecuteBoundButton(presenter, excel.OpenPreviewCommand);
            await WaitForAsync(() => !excel.IsBusy);
            Require(excel.Preview is null && excel.Receipt is null &&
                !excel.CanConfirm && !excel.ConfirmCommand.CanExecute(null) &&
                !string.IsNullOrWhiteSpace(excel.Error) &&
                Directory.GetFiles(child).SequenceEqual(new[] { sentinel }) &&
                Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(sentinel))) == digest &&
                await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;") == audits,
                "group junction preview refuses redirected destination without file or audit");
            ExecuteBoundButton(presenter, excel.CloseCommand);
        }
        finally
        {
            await SetFixtureFolderAsync(folder);
            if (Directory.Exists(link)) Directory.Delete(link, recursive: false);
            Require(File.Exists(sentinel) &&
                Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(sentinel))) == digest,
                "junction cleanup preserves target sentinel");
            File.Delete(sentinel);
            Directory.Delete(child, recursive: false);
            Directory.Delete(target, recursive: false);
        }
        Require(!Directory.Exists(link) &&
            Directory.GetFiles(folder).Length == prior.Count &&
            prior.All(entry => File.Exists(entry.Key) &&
                Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(entry.Key))) == entry.Value) &&
            await CountAsync(db, "SELECT COUNT(*) FROM AuditEvents;") == audits,
            "junction regression preserves prior exports and audit ledger");
        Console.WriteLine("NATIVE PROBE CHECKPOINT: output junction and ancestor redirection rejected");
    }

    // Probe-only fault injection: real reads/preview/commit are delegated.
    // The first completed canonical receipt is deliberately not returned to WPF.
    private sealed class LostAttendanceReplyBackend(NativeSqlCipherDashboardReader inner)
        : INativeDashboardContinuationReader, INativeAttendanceReviewBackend
    {
        public int PreviewCalls { get; private set; }
        public List<(string Token, string Operation)> CommitCalls { get; } = new();
        public NativeAttendanceCommitReceipt? FirstReceipt { get; private set; }

        public Task<NativeAutoAttendancePolicy> ReadPolicyAsync(NativeIdentity principal,
            CancellationToken ct = default) => inner.ReadPolicyAsync(principal, ct);
        public Task<NativeAutoRegisterPage> ReadAutoRegisterAsync(NativeIdentity principal,
            NativeAutoRegisterFilter filter, CancellationToken ct = default) =>
            inner.ReadAutoRegisterAsync(principal, filter, ct);
        public Task<IReadOnlyList<NativeAttendanceStatusChoice>> ReadChoicesAsync(NativeIdentity actor,
            CancellationToken ct = default) => inner.ReadChoicesAsync(actor, ct);
        public Task<NativeAttendanceRevisionPreview> PreviewAsync(NativeIdentity actor, DateOnly date,
            string site, IReadOnlyList<string> personIds, string statusId, CancellationToken ct = default,
            NativeAttendanceDateRange? range = null)
        {
            PreviewCalls++;
            return inner.PreviewAsync(actor, date, site, personIds, statusId, ct, range);
        }
        public async Task<NativeAttendanceCommitReceipt> CommitAsync(NativeIdentity actor,
            string previewToken, string operationId, CancellationToken ct = default)
        {
            CommitCalls.Add((previewToken, operationId));
            var receipt = await inner.CommitAsync(actor, previewToken, operationId, ct);
            if (CommitCalls.Count == 1)
            {
                FirstReceipt = receipt;
                throw new IOException("Synthetic lost response after durable canonical commit.");
            }
            return receipt;
        }
    }

    // Fixture plumbing only: every authentication, resolution and logout goes
    // to the real canonical services; this class never manufactures an identity.
    private sealed class FixtureBackend(BridgeSharedServices services) : INativeAuthenticationBackend
    {
        public NativeIdentity? LastIssued { get; private set; }
        public Task<bool> IsProvisionedAsync(CancellationToken ct = default) => services.IsProvisionedAsync(ct);
        public async Task<NativeLoginResult> SignInAsync(string username, string password, bool firstRun,
            string confirmation, string fullName, CancellationToken ct = default)
        {
            if (firstRun)
            {
                if (!string.Equals(password, confirmation, StringComparison.Ordinal))
                    return new NativeLoginResult(null, "Confirmation mismatch");
                var result = await services.ProvisionFirstAdministratorAsync(username, password, ct, fullName);
                if (!result.Success) return new NativeLoginResult(null, result.MessageAr);
            }
            var (principal, failure) = await services.AuthenticateAsync(username, password, ct);
            LastIssued = principal is null ? null : new NativeIdentity(principal.UserId, principal.Username, principal.Role, principal.SessionNonce);
            return new NativeLoginResult(LastIssued, failure?.MessageAr);
        }
        public async Task<NativeIdentity?> ResolveSessionAsync(string nonce, CancellationToken ct = default)
        {
            var principal = await services.ResolveSessionAsync(nonce, ct);
            return principal is null ? null : new NativeIdentity(principal.UserId, principal.Username, principal.Role, principal.SessionNonce);
        }
        public Task RefreshIdleDeadlineAsync(string nonce, CancellationToken ct = default) => services.RefreshSessionIdleDeadlineAsync(nonce, ct);
        public Task RevokeSessionAsync(string nonce, CancellationToken ct = default) => services.RevokeSessionAsync(nonce, ct);
    }
}
