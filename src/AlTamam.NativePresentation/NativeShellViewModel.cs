using System.ComponentModel;
using System.Windows.Input;
using AlTamam.Domain.Enums;
using AlTamam.Domain.Policies;

namespace AlTamam.NativePresentation;

/// <summary>
/// Real native WPF shell authentication state. Credentials are supplied once
/// by a PasswordBox and are NEVER stored in this ViewModel. All authority
/// comes from the existing SQLCipher session resolver, not from navigation
/// flags, UI-supplied roles, or a local "logged-in" preference.
/// </summary>
public sealed class NativeShellViewModel : INotifyPropertyChanged
{
    private readonly IReadOnlyDictionary<NativeScreen, NativePageViewModel> _pages;
    private readonly NativeCommand _navigateCommand;
    private readonly NativeCommand _logoutCommand;
    private readonly NativeCommand _openAdministrativeHistoricalCommand;
    private readonly NativeCommand _openRosterExportCommand;
    private readonly NativeCommand _openGroupReportEntryCommand;
    private Task _administrationEntryRefresh = Task.CompletedTask;
    private long _navigationGeneration;
    private NativePageViewModel _currentPage;
    private Task _settingsEntryRefresh=Task.CompletedTask;
    private INativeAuthenticationBackend? _backend;
    private NativeIdentity? _active;
    private bool _isReady;
    private bool _isBusy;
    private bool _isFirstRun;
    private string _loginError = "";
    private static readonly TimeSpan NativeIdleLimit = TimeSpan.FromMinutes(5);
    private readonly TimeProvider _time;
    private DateTimeOffset _lastNativeInputRefresh = DateTimeOffset.MinValue;
    private DateTimeOffset? _lastNativeActivity;

    public NativeShellViewModel() : this(TimeProvider.System) { }

    public NativeShellViewModel(TimeProvider time)
    {
        _time = time ?? throw new ArgumentNullException(nameof(time));
        Dashboard = new DashboardPageViewModel();
        DailyAttendance = new DailyAttendancePageViewModel();
        MonthlyAttendance = new MonthlyAttendancePageViewModel();
        Administration = new AdministrationPageViewModel();
        Settings = new SettingsPageViewModel();
        Audit = new NativeAuditPageViewModel();
        Accounts = new NativeAccountsPageViewModel();
        Reports = new ReportsPageViewModel(CanOpenReportDestination,OpenReportDestination);
        Pages = new NativePageViewModel[]
        {
            Dashboard,
            DailyAttendance,
            MonthlyAttendance,
            Administration,
            Reports,
            Audit,
            Accounts,
            Settings
        };
        _pages = Pages.ToDictionary(page => page.Screen);
        _currentPage = _pages[NativeScreen.Dashboard];
        _navigateCommand = new NativeCommand(
            parameter =>
            {
                if (parameter is NativeScreen screen && CanNavigate(screen))
                {
                    // Clicking the selected section is not a refresh or cancellation.
                    if (CurrentPage.Screen == screen) return;
                    if (screen != NativeScreen.Dashboard)
                    {
                        Dashboard.PersonLookup.Close();
                        Dashboard.AutoRegister.Close();
                    }
                    if (screen != NativeScreen.DailyAttendance)
                    {
                        DailyAttendance.Review.Cancel();
                        DailyAttendance.Drafts.Clear();
                    }
                    if (screen != NativeScreen.MonthlyAttendance)
                    {
                        MonthlyAttendance.SetRosterExportEntry(false);
                        MonthlyAttendance.CloseCellDetails();
                        MonthlyAttendance.Excel.Close();
                    }
                    if (screen != NativeScreen.Administration)
                    {
                        Administration.CloseProfile();
                        Administration.Mutation.ForceCancel();
                        Administration.CustomValues.ForceCancel();
                        Administration.Movement.ForceCancel();
                        Administration.Removal.ForceCancel();
                        Administration.BulkMovement.ForceCancel();
                        Administration.BulkExternalMovement.ForceCancel();
                        Administration.ExcelImport.ForceCancel();
                        Administration.ImportHistory.Close();
                        Administration.ReportHistory.Close();
                        Administration.GroupReport.Close();
                        Administration.Separation.ForceCancel();
                        Administration.SeparationArchive.Close();
                        Administration.Return.ForceCancel();
                        Administration.SiteCatalog.ForceCancel();
                        Administration.StatusCatalog.ForceCancel();
                         Administration.Archive.Close();
                    }
                    if (screen != NativeScreen.AuditLog)
                        Audit.Clear();
                    if (screen != NativeScreen.Accounts)
                        Accounts.Clear();
                    if (screen != NativeScreen.Settings)
                    {
                        Settings.Diagnostics.Clear();
                        Settings.ExportRecovery.Clear();
                        Settings.Overview.Clear();
                    }
                    CurrentPage = _pages[screen];
                    if (screen == NativeScreen.Dashboard)
                        _ = Dashboard.RefreshAsync();
                    if (screen == NativeScreen.DailyAttendance)
                        _ = DailyAttendance.RefreshAsync();
                    if (screen == NativeScreen.MonthlyAttendance)
                        _ = MonthlyAttendance.RefreshAsync();
                    if (screen == NativeScreen.Administration)
                        _administrationEntryRefresh = Administration.RefreshAsync();
                    if (screen == NativeScreen.AuditLog)
                        _ = Audit.RefreshAsync();
                    if (screen == NativeScreen.Accounts)
                        _ = Accounts.RefreshAsync();
                    if (screen == NativeScreen.Settings)
                        _settingsEntryRefresh = Settings.Overview.RefreshAsync();
                }
            },
            parameter => parameter is NativeScreen screen && CanNavigate(screen));
        _openAdministrativeHistoricalCommand = new NativeCommand(
            _ => _ = OpenAdministrativeHistoricalAsync(), _ => CanOpenAdministrativeHistorical());
        _openRosterExportCommand = new NativeCommand(_ => OpenRosterExport(), _ => CanOpenRosterExport());
        _openGroupReportEntryCommand = new NativeCommand(_ => _ = OpenGroupReportEntryAsync(), _ => CanOpenGroupReportEntry());
        _navigateCommand.CanExecuteChanged += (_, _) =>
        {
            _openAdministrativeHistoricalCommand.NotifyAvailabilityChanged();
            _openRosterExportCommand.NotifyAvailabilityChanged();
            Reports.NotifyAvailability();
            _openGroupReportEntryCommand.NotifyAvailabilityChanged();
        };
        Administration.PropertyChanged += (_, _) =>
        {
            _openAdministrativeHistoricalCommand.NotifyAvailabilityChanged();
            _navigateCommand.NotifyAvailabilityChanged();
        };
        DailyAttendance.Drafts.PropertyChanged += (_, _) => _navigateCommand.NotifyAvailabilityChanged();
        DailyAttendance.Review.PropertyChanged += (_, _) => _navigateCommand.NotifyAvailabilityChanged();
        MonthlyAttendance.Correction.PropertyChanged += (_, _) => _navigateCommand.NotifyAvailabilityChanged();
        MonthlyAttendance.RangeCorrection.PropertyChanged += (_, _) => _navigateCommand.NotifyAvailabilityChanged();
        MonthlyAttendance.Excel.PropertyChanged += (_, e) =>
        {
            if(e.PropertyName==nameof(MonthlyAttendance.Excel.IsExporting))_navigateCommand.NotifyAvailabilityChanged();
        };
        Settings.PropertyChanged += (_, _) => _navigateCommand.NotifyAvailabilityChanged();
        Reminders.PropertyChanged += (_, _) => { _navigateCommand.NotifyAvailabilityChanged(); ReminderDelivery.NotifyAvailability(); };
        ReminderDelivery.PropertyChanged += (_,_)=>Reminders.NotifyEntry();
        _navigateCommand.CanExecuteChanged += (_, _) => Reminders.NotifyEntry();
        Audit.Edit.PropertyChanged += (_, _) => _navigateCommand.NotifyAvailabilityChanged();
        Accounts.Create.PropertyChanged += (_, _) => _navigateCommand.NotifyAvailabilityChanged();
        Accounts.Lifecycle.PropertyChanged += (_, _) => _navigateCommand.NotifyAvailabilityChanged();
        _logoutCommand = new NativeCommand(
            _ => _ = LogoutAsync(),
            _ => IsAuthenticated && !IsBusy);
    }

    public DashboardPageViewModel Dashboard { get; }
    public DailyAttendancePageViewModel DailyAttendance { get; }
    public MonthlyAttendancePageViewModel MonthlyAttendance { get; }
    public NativeReminderManagementViewModel Reminders {get;}=new();
    public NativeReminderDeliveryViewModel ReminderDelivery {get;}=new();
    public AdministrationPageViewModel Administration { get; }
    public SettingsPageViewModel Settings { get; }
    public NativeAuditPageViewModel Audit { get; }
    public NativeAccountsPageViewModel Accounts { get; }
    public ReportsPageViewModel Reports { get; }
    public IReadOnlyList<NativePageViewModel> Pages { get; }

    // Called once by the real desktop host after SQLCipher initialization.
    // The delegate only yields the current server-verified native principal.
    public void AttachDashboardReader(INativeDashboardReader reader)
    {
        Dashboard.AttachReader(reader, () => _active);
        Reports.AttachReader(reader);
        DailyAttendance.AttachReader(reader, () => _active);
        if (reader is INativeAccountReader accountReader)
            Accounts.AttachReader(accountReader, () => _active);
        if (reader is INativeAuditReader auditReader)
            Audit.AttachReader(auditReader, () => _active);
        if (reader is INativeMonthlyAttendanceReader archiveReader)
            MonthlyAttendance.AttachReader(archiveReader, () => _active);
        if (reader is INativePersonnelDirectoryReader personnelReader)
            Administration.AttachReader(personnelReader, () => _active);
        if (reader is INativeSettingsOverviewReader overviewReader)
            Settings.Overview.Attach(overviewReader, () => _active, () => !Settings.IsReviewOpen && ReferenceEquals(CurrentPage,Settings));
        if (reader is INativeThemeBackend themeBackend)
            Settings.Overview.AttachTheme(themeBackend, () => !Settings.IsReviewOpen &&
                ReferenceEquals(CurrentPage,Settings));
        if (reader is INativeProgramDiagnosticsBackend diagnosticsBackend)
            Settings.Diagnostics.Attach(diagnosticsBackend, () => _active,
                () => !Settings.IsReviewOpen && !Settings.Overview.IsLoading &&
                    ReferenceEquals(CurrentPage,Settings));
        if (reader is INativeExportRecoveryReader recoveryReader)
            Settings.ExportRecovery.Attach(recoveryReader, () => _active,
                () => !Settings.IsReviewOpen && !Settings.Overview.IsLoading && ReferenceEquals(CurrentPage,Settings));
        if (reader is INativeBackupInspectionBackend inspectionBackend)
            Settings.AttachBackupInspection(inspectionBackend, () => _active);
        if (reader is INativeBackupScheduleBackend scheduleBackend)
            Settings.AttachBackupSchedule(scheduleBackend, () => _active);
        if (reader is INativeDefaultStatusBackend defaultStatusBackend)
            Settings.AttachDefaultStatus(defaultStatusBackend, () => _active);
        if (reader is INativeAttendanceClockBackend clockBackend)
            Settings.AttachAttendanceClock(clockBackend, () => _active);
        if (reader is INativeMonthlyExportScheduleBackend monthlyExportBackend)
            Settings.AttachMonthlyExportSchedule(monthlyExportBackend, () => _active);
        if (reader is INativeManualBackupBackend backupBackend)
            Settings.AttachManualBackup(backupBackend, () => _active);
        if (reader is INativeAdministrativeCatchUpBackend catchUpBackend)
            Settings.AttachCatchUp(catchUpBackend, () => _active);
        if (reader is INativeClosedDayPolicyBackend policyBackend)
            Settings.AttachClosedDayPolicy(policyBackend, () => _active);
        if (reader is INativeHistoricalPeriodReader historicalReader && reader is INativeHistoricalRangeBackend historicalBackend &&
            reader is INativeClosedDayCorrectionBackend historicalCatalogue)
            Settings.AttachHistorical(historicalReader,historicalBackend,historicalCatalogue,() => _active);
        _openRosterExportCommand.NotifyAvailabilityChanged();
    }
    public ICommand NavigateCommand => _navigateCommand;
    public ICommand OpenAdministrativeHistoricalCommand => _openAdministrativeHistoricalCommand;
    public ICommand OpenRosterExportCommand => _openRosterExportCommand;
    public ICommand OpenGroupReportEntryCommand => _openGroupReportEntryCommand;
    public ICommand LogoutCommand => _logoutCommand;
    public NativePageViewModel CurrentPage
    {
        get => _currentPage;
        private set
        {
            if (ReferenceEquals(_currentPage, value)) return;
            _currentPage = value;
            ++_navigationGeneration;
            Changed(nameof(CurrentPage));
            _openGroupReportEntryCommand.NotifyAvailabilityChanged();
            Reports.NotifyAvailability();
            _openAdministrativeHistoricalCommand.NotifyAvailabilityChanged();
            _openRosterExportCommand.NotifyAvailabilityChanged();
        }
    }

    public bool IsAuthenticated => _active is not null;
    // Local presentation deadline only. Durable SQLCipher authority can
    // expire sooner (e.g. throttled input or a revoked account).
    public TimeSpan? IdleTimeRemaining
    {
        get
        {
            if (_active is null || _lastNativeActivity is not { } last) return null;
            var elapsed = _time.GetUtcNow() - last;
            return elapsed < TimeSpan.Zero || elapsed >= NativeIdleLimit
                ? TimeSpan.Zero : NativeIdleLimit - elapsed;
        }
    }
    public bool IsReady => _isReady;
    public bool IsBusy => _isBusy;
    public bool IsFirstRun => _isFirstRun;
    public string LoginError => _loginError;
    public string Username => _active?.Username ?? "";
    public UserRole? ActiveRole => _active?.Role;
    public string RoleLabel => _active?.Role.ToArabicLabel() ?? "لم يتم تسجيل الدخول";
    public bool CanManageAccounts => _active is { } person &&
        RoleAuthorizationPolicy.CanAccessUsersManagement(person.Role);

    private bool CanOpenReportDestination(NativeScreen destination) =>
        !IsBusy && ReferenceEquals(CurrentPage,Reports) && CanNavigate(destination);
    private void OpenReportDestination(NativeScreen destination)
    {
        if(CanOpenReportDestination(destination))
            _navigateCommand.Execute(destination);
    }

    private bool CanOpenGroupReportEntry() =>
        !IsBusy && Reports.OpenPersonnelReportsCommand.CanExecute(null);

    // Open the canonical picker, never select people or execute a report.
    // A delayed directory read cannot reopen a picker after a new navigation
    // or session, or replace another explicitly opened administration review.
    public async Task OpenGroupReportEntryAsync()
    {
        if (!CanOpenGroupReportEntry() || _active is not { } actor) return;
        _navigateCommand.Execute(NativeScreen.Administration);
        if (!ReferenceEquals(CurrentPage, Administration)) return;
        var generation = _navigationGeneration;
        var refresh = _administrationEntryRefresh;
        await refresh;
        if (_active == actor && !IsBusy && generation == _navigationGeneration &&
            ReferenceEquals(CurrentPage, Administration) &&
            ReferenceEquals(refresh, _administrationEntryRefresh) &&
            Administration.CanLeaveForHistoricalReview &&
            Administration.OpenGroupReportCommand.CanExecute(null))
            Administration.OpenGroupReportCommand.Execute(null);
    }

    private bool CanOpenRosterExport() =>
        !IsBusy && (ReferenceEquals(CurrentPage,Administration) || ReferenceEquals(CurrentPage,Reports)) &&
        MonthlyAttendance.CanEnterRosterExport && CanNavigate(NativeScreen.MonthlyAttendance);

    private void OpenRosterExport()
    {
        if(!CanOpenRosterExport())return;
        _navigateCommand.Execute(NativeScreen.MonthlyAttendance);
        if(ReferenceEquals(CurrentPage,MonthlyAttendance))
            MonthlyAttendance.SetRosterExportEntry(true);
    }

    private bool CanOpenAdministrativeHistorical() =>
        !IsBusy && ReferenceEquals(CurrentPage,Administration) &&
        _active is { } actor && RoleAuthorizationPolicy.CanExecuteClosedDayEmergencyOverride(actor.Role) &&
        Administration.CanLeaveForHistoricalReview && Settings.CanOpenHistorical &&
        CanNavigate(NativeScreen.Settings);

    public async Task OpenAdministrativeHistoricalAsync()
    {
        if (!CanOpenAdministrativeHistorical() || _active is not {} actor) return;
        _navigateCommand.Execute(NativeScreen.Settings);
        if (!ReferenceEquals(CurrentPage,Settings))return;
        var refresh=_settingsEntryRefresh;
        await refresh;
        if (_active==actor && ReferenceEquals(CurrentPage,Settings) &&
            ReferenceEquals(refresh,_settingsEntryRefresh) && Settings.CanOpenHistorical)
            Settings.OpenHistoricalCommand.Execute(null);
    }

    private bool CanNavigate(NativeScreen screen)
        => IsAuthenticated && _pages.ContainsKey(screen) && !Reminders.IsOpen &&
           _active is { } identity && RoleAuthorizationPolicy.CanPerformStandardOperations(identity.Role) &&
           (screen != NativeScreen.Accounts || Accounts.CanRead &&
            (!ReferenceEquals(CurrentPage,Administration) || Administration.CanLeaveForHistoricalReview)) &&
           (screen != NativeScreen.AuditLog || Audit.CanRead &&
            (!ReferenceEquals(CurrentPage,Administration) || Administration.CanLeaveForHistoricalReview)) &&
           (screen != NativeScreen.Administration ||
            RoleAuthorizationPolicy.CanAccessUsersManagement(identity.Role)) &&
           (screen == NativeScreen.Administration ||
            !ReferenceEquals(CurrentPage,Administration) || Administration.CanLeaveForHistoricalReview) &&
           // Never hide a live or ambiguous audited commit by leaving its page.
           (screen == NativeScreen.DailyAttendance ||
            (!DailyAttendance.Review.IsCommitting && !DailyAttendance.Review.HasUnverifiedCommit)) &&
           (screen == NativeScreen.DailyAttendance || !DailyAttendance.Drafts.IsOpen) &&
           (screen == NativeScreen.DailyAttendance || !DailyAttendance.Review.IsSavingDraft) &&
           (screen == NativeScreen.MonthlyAttendance || !MonthlyAttendance.Correction.IsOpen && !MonthlyAttendance.RangeCorrection.IsOpen && !MonthlyAttendance.Excel.IsExporting) &&
           (screen == NativeScreen.Settings || !Settings.IsReviewOpen) &&
           !Audit.Edit.IsOpen && !Accounts.Create.IsOpen && !Accounts.Lifecycle.IsOpen;

    public async Task InitializeAuthenticationAsync(
        INativeAuthenticationBackend backend, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(backend);
        if (_backend is not null) throw new InvalidOperationException("Native auth is already initialized.");
        _backend = backend;
        if(backend is INativeReminderReader reminderReader && backend is INativeReminderWriter reminderWriter)
            Reminders.Attach(reminderReader,reminderWriter,()=>_active,()=>!IsBusy && !ReminderDelivery.IsBusy &&
                CanNavigate(NativeScreen.Dashboard) && CanNavigate(NativeScreen.DailyAttendance));
        if(backend is INativeReminderDelivery delivery)
            ReminderDelivery.Attach(delivery,()=>_active,()=>!IsBusy && !Reminders.IsOpen);
        IsBusySet(true);
        try
        {
            _isFirstRun = !await backend.IsProvisionedAsync(ct);
            _isReady = true;
            _loginError = "";
            Changed(nameof(IsFirstRun), nameof(IsReady), nameof(LoginError));
        }
        catch
        {
            _backend = null;
            _loginError = "تعذر فتح قاعدة البيانات المشفرة. لم يتم تسجيل الدخول أو تعديل بيانات القوة.";
            Changed(nameof(LoginError));
            throw;
        }
        finally { IsBusySet(false); }
    }

    public async Task<bool> LoginAsync(string username, string password,
        string confirmation = "", string fullName = "", CancellationToken ct = default)
    {
        if (_backend is null || !_isReady || IsBusy || IsAuthenticated) return false;
        _loginError = "";
        Changed(nameof(LoginError));
        username = username?.Trim() ?? "";
        if (username.Length == 0 || string.IsNullOrEmpty(password))
        {
            Fail("اسم المستخدم وكلمة المرور مطلوبان.");
            return false;
        }
        if (_isFirstRun && !string.Equals(password, confirmation, StringComparison.Ordinal))
        {
            Fail("تأكيد كلمة المرور غير مطابق لكلمة المرور.");
            return false;
        }
        var backend = _backend;
        bool foundingAttempt = _isFirstRun;
        NativeIdentity? issued = null;
        bool admitted = false;
        bool signInDispatched = false;
        bool signInReturned = false;
        IsBusySet(true);
        try
        {
            ct.ThrowIfCancellationRequested();
            // The backend enforces one-time founder intent, Argon2id, lockout,
            // and server-side role/roster checks using existing audited services.
            signInDispatched = true;
            NativeLoginResult answer = await backend.SignInAsync(
                username, password, _isFirstRun,
                _isFirstRun ? confirmation : "",
                _isFirstRun ? fullName.Trim() : "", ct);
            issued = answer.Identity;
            signInReturned = true;
            ct.ThrowIfCancellationRequested();
            if (answer.Identity is null)
            {
                Fail(answer.ErrorMessage ?? "تعذر تسجيل الدخول.");
                return false;
            }

            // NEVER treat a mere login acknowledgment as sufficient. Verify
            // the nonce against durable server authority before opening WPF.
            NativeIdentity? confirmed = await backend.ResolveSessionAsync(answer.Identity.SessionNonce, ct);
            ct.ThrowIfCancellationRequested();
            if (confirmed is null || !Matches(answer.Identity, confirmed))
            {
                Fail("تعذر التحقق من صلاحية الجلسة؛ أعد تسجيل الدخول.");
                return false;
            }

            _active = confirmed;
            _lastNativeActivity = _time.GetUtcNow();
            admitted = true;
            Accounts.Clear();
            Audit.Clear();
            Settings.NotifySessionChanged();
            _isFirstRun = false;
            CurrentPage = _pages[NativeScreen.Dashboard];
            Changed(nameof(IsAuthenticated), nameof(Username), nameof(ActiveRole),
                nameof(RoleLabel), nameof(CanManageAccounts), nameof(IsFirstRun), nameof(IdleTimeRemaining));
            _navigateCommand.NotifyAvailabilityChanged();
            _logoutCommand.NotifyAvailabilityChanged();
            // A dashboard failure displays a safe read-only error, but never
            // changes the server's successful authentication outcome.
            await Dashboard.RefreshAsync(ct);
            return _active is { } live && Matches(confirmed, live);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch
        {
            Fail("تعذر الاتصال بخدمات المصادقة المحلية. تحقق من حالة قاعدة البيانات.");
            return false;
        }
        finally
        {
            // A nonce returned by authentication but never admitted must be
            // revoked even if the original UI cancellation token was cancelled.
            // Failure is ambiguous; do not permit another login in this process.
            if (signInDispatched && !signInReturned)
            {
                // A thrown/cancelled backend call is not an explicit rejection.
                // Its durable outcome was not returned; startup must reconcile it.
                _isReady = false;
                Changed(nameof(IsReady));
                Fail("تعذر تأكيد نتيجة تسجيل الدخول؛ أعد تشغيل البرنامج قبل المحاولة.");
            }
            if (issued is not null && !admitted)
            {
                try
                {
                    await backend.RevokeSessionAsync(issued.SessionNonce, CancellationToken.None);
                }
                catch
                {
                    _isReady = false;
                    Changed(nameof(IsReady));
                    Fail("تعذر إلغاء جلسة دخول غير مؤكدة؛ أعد تشغيل البرنامج قبل المحاولة.");
                }
            }

            // Founding and authentication are separate durable operations.
            // If founding committed but login failed, use the actual setup
            // state; never repeat founding automatically or guess on I/O failure.
            if (foundingAttempt && !admitted && _isReady)
            {
                try
                {
                    _isFirstRun = !await backend.IsProvisionedAsync(CancellationToken.None);
                    Changed(nameof(IsFirstRun));
                }
                catch
                {
                    _isReady = false;
                    Changed(nameof(IsReady));
                    Fail("تعذر التحقق من حالة التهيئة؛ أعد تشغيل البرنامج قبل المحاولة.");
                }
            }
            IsBusySet(false);
        }
    }

    /// <summary>
    /// Read-only check. A timer or background query MUST NOT renew the
    /// five-minute idle deadline or create a new session.
    /// </summary>
    public async Task VerifyCurrentSessionAsync(CancellationToken ct = default)
    {
        if (_active is not { } prior || _backend is null) return;
        if (IdleTimeRemaining == TimeSpan.Zero)
        {
            await ExpireIdleSessionAsync();
            return;
        }
        try
        {
            var current = await _backend.ResolveSessionAsync(prior.SessionNonce, ct);
            // A delayed response for an old nonce must not revoke a new login.
            if (_active is not { } live || !Matches(prior, live)) return;
            ct.ThrowIfCancellationRequested();
            if (current is null || !Matches(prior, current))
                await InvalidateSessionAsync(prior, "انتهت صلاحية الجلسة أو ألغيت؛ يرجى تسجيل الدخول من جديد.");
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch
        {
            if (_active is { } live && Matches(prior, live))
                await InvalidateSessionAsync(prior, "تعذر التحقق من جلسة المستخدم؛ يرجى تسجيل الدخول من جديد.");
        }
    }

    /// <summary>
    /// The native presentation deadline never renews a session. Clear local
    /// authority before durable nonce cleanup, even if a read is in flight.
    /// </summary>
    public async Task ExpireIdleSessionAsync()
    {
        if (_active is { } prior && IdleTimeRemaining == TimeSpan.Zero)
            await InvalidateSessionAsync(prior, "انتهت صلاحية الجلسة بسبب عدم النشاط؛ يرجى تسجيل الدخول من جديد.");
    }

    /// <summary>
    /// Called ONLY by real WPF input, not navigation timers or background
    /// updates. Expired tokens cannot revive.
    /// </summary>
    public async Task RecordGenuineUserActivityAsync(CancellationToken ct = default)
    {
        if (_active is not { } session || _backend is null) return;
        if (IdleTimeRemaining == TimeSpan.Zero)
        {
            await ExpireIdleSessionAsync();
            return;
        }
        var now = _time.GetUtcNow();
        _lastNativeActivity = now;
        Changed(nameof(IdleTimeRemaining));
        if (now - _lastNativeInputRefresh < TimeSpan.FromSeconds(10)) return;
        _lastNativeInputRefresh = now;
        try
        {
            await _backend.RefreshIdleDeadlineAsync(session.SessionNonce, ct);
            if (_active is not { } live || !Matches(session, live)) return;
            await VerifyCurrentSessionAsync(ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch
        {
            if (_active is { } live && Matches(session, live))
                await InvalidateSessionAsync(session, "تعذر تأكيد جلسة المستخدم بعد النشاط؛ يرجى تسجيل الدخول.");
        }
    }

    // Losing proof of a live session is not proof of durable revocation.
    // Claim only the still-current identity, clear local authority before
    // awaiting, and keep the admission gate closed until exact cleanup.
    private async Task InvalidateSessionAsync(NativeIdentity prior, string message)
    {
        if (_active is not { } live || !Matches(prior, live) || _backend is null) return;
        var backend = _backend;
        _isReady = false;
        Changed(nameof(IsReady));
        ForgetSession(message);
        try
        {
            await backend.RevokeSessionAsync(prior.SessionNonce, CancellationToken.None);
            _isReady = true;
            Changed(nameof(IsReady));
        }
        catch
        {
            Fail("تعذر تأكيد إلغاء الجلسة؛ أعد تشغيل البرنامج قبل المحاولة.");
        }
    }

    public async Task LogoutAsync(CancellationToken ct = default)
    {
        if (_active is not { } session || _backend is null || IsBusy) return;
        var backend = _backend;
        IsBusySet(true);
        try
        {
            // Remove local authority immediately, but keep login disabled
            // until the exact durable nonce has been successfully revoked.
            _isReady = false;
            Changed(nameof(IsReady));
            ForgetSession("");
            await backend.RevokeSessionAsync(session.SessionNonce, ct);
            _isReady = true;
            Changed(nameof(IsReady));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            Fail("لم يتم تأكيد إلغاء الجلسة؛ أعد تشغيل البرنامج قبل المحاولة.");
            throw;
        }
        catch
        {
            Fail("تعذر تأكيد إلغاء الجلسة؛ أعد تشغيل البرنامج قبل المحاولة.");
        }
        finally { IsBusySet(false); }
    }

    private static bool Matches(NativeIdentity left, NativeIdentity right) =>
        string.Equals(left.UserId, right.UserId, StringComparison.Ordinal) &&
        string.Equals(left.Username, right.Username, StringComparison.Ordinal) &&
        left.Role == right.Role &&
        string.Equals(left.SessionNonce, right.SessionNonce, StringComparison.Ordinal);

    private void ForgetSession(string message)
    {
        // Scrub all native personnel/counters synchronously when the backend
        // revokes or expires the session, even if a SQL read is still running.
        _active = null;
        Dashboard.Clear();
        DailyAttendance.Clear();
        MonthlyAttendance.Clear();
        Administration.Clear();
        Reminders.Clear();
        ReminderDelivery.Clear();
        Accounts.Clear();
        Audit.Clear();
        Settings.Clear();
        Settings.NotifySessionChanged();
        _lastNativeInputRefresh = DateTimeOffset.MinValue;
        _lastNativeActivity = null;
        _loginError = message;
        CurrentPage = _pages[NativeScreen.Dashboard];
        Changed(nameof(IsAuthenticated), nameof(Username), nameof(ActiveRole),
            nameof(RoleLabel), nameof(CanManageAccounts), nameof(LoginError), nameof(IdleTimeRemaining));
        _navigateCommand.NotifyAvailabilityChanged();
        _logoutCommand.NotifyAvailabilityChanged();
    }

    private void Fail(string message)
    {
        _loginError = message;
        Changed(nameof(LoginError));
    }

    private void IsBusySet(bool value)
    {
        _isBusy = value;
        Changed(nameof(IsBusy));
        Reminders.NotifyEntry();
        ReminderDelivery.NotifyAvailability();
        Reports.NotifyAvailability();
        _openGroupReportEntryCommand.NotifyAvailabilityChanged();
        _logoutCommand.NotifyAvailabilityChanged();
        _openAdministrativeHistoricalCommand.NotifyAvailabilityChanged();
        _openRosterExportCommand.NotifyAvailabilityChanged();
    }

    private void Changed(params string[] properties)
    {
        Reminders.NotifyEntry();
        foreach (string property in properties)
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}

public sealed class NativeCommand(Action<object?> execute, Predicate<object?> canExecute) : ICommand
{
    public bool CanExecute(object? parameter) => canExecute(parameter);
    public void Execute(object? parameter)
    {
        if (CanExecute(parameter)) execute(parameter);
    }
    public event EventHandler? CanExecuteChanged;
    public void NotifyAvailabilityChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
