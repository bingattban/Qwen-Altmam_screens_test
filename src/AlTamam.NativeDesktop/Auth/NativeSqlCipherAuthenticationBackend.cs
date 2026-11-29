using System.IO;
using System.Text.Json.Nodes;
using AlTamam.Contracts.Bridge;
using AlTamam.Application.Bridge;
using AlTamam.NativeDesktop.Dashboard;
using AlTamam.NativeDesktop.Scheduling;
using AlTamam.Infrastructure.Persistence;
using AlTamam.Infrastructure.Security;
using AlTamam.NativePresentation;

namespace AlTamam.NativeDesktop.Auth;

/// <summary>
/// Actual native authentication against the SAME audited SQLCipher, Argon2id,
/// account-lockout, RBAC and session services as the production WebView2 host.
///
/// The two applications share the original single-instance OS mutex and cannot
/// write the encrypted database simultaneously. This pilot never simulates
/// authentication, bypasses founding-account policy or stores a password.
/// </summary>
public sealed class NativeSqlCipherAuthenticationBackend : INativeAuthenticationBackend, INativeReminderReader, INativeReminderWriter, INativeReminderDelivery, IDisposable, IAsyncDisposable
{
    private readonly AlTamamDbContext _database;
    private readonly BridgeSharedServices _services;
    private bool _disposed;
    private readonly NativeOperationDrainGate _operations = new();
    private readonly AlTamam.DesktopHost.Reminders.LocalReminderService _reminders=new();
    private readonly NativeAutomaticSchedulerGate _autoAttendance;
    private readonly NativeAutomaticSchedulerGate _autoBackup;
    private readonly NativeAutomaticSchedulerGate _autoMonthlyExcel;
    private readonly object _lifecycleSync = new();
    private Task? _shutdownTask;

    private NativeSqlCipherAuthenticationBackend(AlTamamDbContext database)
    {
        _database = database;
        _services = new BridgeSharedServices(database);
        _autoAttendance = new NativeAutomaticSchedulerGate(
            new NativeDurableAttendanceScheduler(database));
        _autoBackup = new NativeAutomaticSchedulerGate(
            new NativeDurableBackupScheduler(database));
        _autoMonthlyExcel = new NativeAutomaticSchedulerGate(
            new NativeDurableMonthlyExcelScheduler(database));
    }

    public static async Task<NativeSqlCipherAuthenticationBackend> OpenAsync(
        CancellationToken ct = default)
    {
        string databasePath = AppDataLayout.ResolveDatabasePath();
        string key = new WindowsDatabaseKeyStore(
            Path.Combine(AppDataLayout.DataRoot, "db.key.protected")).LoadOrCreate(databasePath);
        // Identical recovery preflight as the audited production host. A
        // pending encrypted restore must be reconciled BEFORE database access.
        if (File.Exists(databasePath) ||
            File.Exists(Path.Combine(AppDataLayout.DataRoot,
                ".altamam-restore-activation.pending.json")))
        {
            await new OfflineRestoreSwitch()
                .ReconcileAtStartupAsync(databasePath, key, ct).ConfigureAwait(false);
        }

        var db = new AlTamamDbContext(databasePath, key);
        try
        {
            await db.InitializeAsync(ct).ConfigureAwait(false);
            var backend = new NativeSqlCipherAuthenticationBackend(db);
            // The OS mutex guarantees the original host is not still running.
            // Stale sessions from a previous process are never resurrected.
            await backend._services.RevokeOrphanedSessionsOnStartupAsync(ct).ConfigureAwait(false);
            return backend;
        }
        catch
        {
            db.Dispose();
            throw;
        }
    }

    // Startup is called ONLY by the authenticated native host after it has
    // initialized the UI; the canonical engine handles bounded catch-up and
    // actual due-time writes, not the dashboard countdown or a login click.
    public void StartAutomaticAttendanceScheduler()
    {
        lock (_lifecycleSync)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(NativeSqlCipherAuthenticationBackend));
            _autoAttendance.StartOnce();
        }
    }

    public void StartAutomaticBackupScheduler()
    {
        lock (_lifecycleSync)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(NativeSqlCipherAuthenticationBackend));
            _autoBackup.StartOnce();
        }
    }

    public void StartAutomaticMonthlyExcelScheduler()
    {
        lock (_lifecycleSync)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(NativeSqlCipherAuthenticationBackend));
            _autoMonthlyExcel.StartOnce();
        }
    }

    // Reuse one audited DB instance and session resolver for native dashboard.
    // The reader never offers a mutating operation to XAML.
    public INativeDashboardReader CreateDashboardReader()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(NativeSqlCipherAuthenticationBackend));
        return new NativeSqlCipherDashboardReader(_services, _database, _operations);
    }

    internal Task<string> ReadSavedThemeAsync(CancellationToken ct=default)
        =>_operations.RunAsync(()=>new SettingsReadBackupService(_database).ReadThemeAsync(ct));

    public Task<bool> IsProvisionedAsync(CancellationToken ct = default) =>
        _operations.RunAsync(() => _services.IsProvisionedAsync(ct));

    public async Task<NativeLoginResult> SignInAsync(string username, string password,
        bool firstRun, string confirmation, string fullName, CancellationToken ct = default)
    {
        if (_disposed) throw new ObjectDisposedException(nameof(NativeSqlCipherAuthenticationBackend));
        using var nativeOperation = _operations.Enter();
        bool provisioned = await _services.IsProvisionedAsync(ct).ConfigureAwait(false);
        if (!provisioned)
        {
            if (!firstRun || !string.Equals(password, confirmation, StringComparison.Ordinal))
                return new NativeLoginResult(null,
                    "يجب إكمال التهيئة الأولى وتأكيد كلمة المرور المطابقة قبل إنشاء الإدارة العامة.");
            var founded = await _services.ProvisionFirstAdministratorAsync(
                username, password, ct, fullName).ConfigureAwait(false);
            if (!founded.Success)
                return new NativeLoginResult(null, founded.MessageAr);
        }
        else if (firstRun)
        {
            return new NativeLoginResult(null,
                "تمت تهيئة البرنامج مسبقا؛ لا يمكن إنشاء إدارة عامة ثانية.");
        }

        var (principal, failure) = await _services.AuthenticateAsync(username, password, ct)
            .ConfigureAwait(false);
        return principal is null
            ? new NativeLoginResult(null, failure?.MessageAr ?? "بيانات الدخول غير صحيحة.")
            : new NativeLoginResult(new NativeIdentity(
                principal.UserId, principal.Username, principal.Role, principal.SessionNonce), null);
    }

    public async Task<NativeIdentity?> ResolveSessionAsync(string nonce,
        CancellationToken ct = default)
    {
        using var nativeOperation = _operations.Enter();
        var found = await _services.ResolveSessionAsync(nonce, ct).ConfigureAwait(false);
        return found is null ? null : new NativeIdentity(
            found.UserId, found.Username, found.Role, found.SessionNonce);
    }

    public async Task<NativeReminderCatalogue> ReadRemindersAsync(NativeIdentity actor,CancellationToken ct=default)
    {
        using var nativeOperation=_operations.Enter();
        var principal=await _services.ResolveSessionAsync(actor.SessionNonce,ct).ConfigureAwait(false);
        if(principal is null || principal.UserId!=actor.UserId || principal.Username!=actor.Username ||
            principal.Role!=actor.Role || principal.SessionNonce!=actor.SessionNonce)
            throw new UnauthorizedAccessException("Reminder actor changed.");
        using var linked=CancellationTokenSource.CreateLinkedTokenSource(ct,principal.SessionRevocation);
        var rows=await _reminders.ReadNativeCatalogueAsync(principal,linked.Token).ConfigureAwait(false);
        var current=await _services.ResolveSessionAsync(actor.SessionNonce,linked.Token).ConfigureAwait(false);
        if(current is null || current.UserId!=actor.UserId || current.Username!=actor.Username ||
            current.Role!=actor.Role || current.SessionNonce!=actor.SessionNonce)
            throw new UnauthorizedAccessException("Reminder session ended.");
        linked.Token.ThrowIfCancellationRequested();
        return NativeReminderCatalogue.Freeze(actor,rows.Select(item=>new NativeReminderItem(
            item.Id,item.Name,item.Subject,item.DueLocal,item.SnoozedUntilLocal,item.Delivered,item.Completed)).ToArray());
    }

    public async Task<NativeReminderCatalogue> CommitReminderAsync(NativeIdentity actor,
        NativeReminderReview review,CancellationToken ct=default)
    {
        using var nativeOperation=_operations.Enter();
        if(review is null || !review.Catalogue.Matches(actor))throw new InvalidDataException("Invalid review actor.");
        var principal=await _services.ResolveSessionAsync(actor.SessionNonce,ct).ConfigureAwait(false);
        if(principal is null || principal.UserId!=actor.UserId || principal.Username!=actor.Username ||
            principal.Role!=actor.Role || principal.SessionNonce!=actor.SessionNonce)
            throw new UnauthorizedAccessException("Reminder actor changed.");
        using var linked=CancellationTokenSource.CreateLinkedTokenSource(ct,principal.SessionRevocation);
        var previous=review.Previous;
        var expected=previous is null?null:new AlTamam.DesktopHost.Reminders.LocalReminderService.Reminder
        {
            Id=previous.Id,Name=previous.Name,Subject=previous.Subject,DueLocal=previous.DueLocal,
            SnoozedUntilLocal=previous.SnoozedUntilLocal,Delivered=previous.Delivered,Completed=previous.Completed
        };
        var payload=System.Text.Json.JsonSerializer.SerializeToElement(new{
            id=previous?.Id??"",name=review.Name,subject=review.Subject,dueLocal=review.DueLocal});
        linked.Token.ThrowIfCancellationRequested();
        IReadOnlyList<AlTamam.DesktopHost.Reminders.LocalReminderService.Reminder> rows;
        try
        {
            rows=await _reminders.CommitNativeReviewAsync(principal,review.Delete?"delete":"upsert",payload,expected,linked.Token).ConfigureAwait(false);
        }
        catch(AlTamam.DesktopHost.Reminders.LocalReminderService.ReviewedRejection rejection)
        {
            await ResolveReminderActorAsync(actor,linked.Token).ConfigureAwait(false);
            throw new NativeReminderRejectedException(rejection.Code);
        }
        var current=await _services.ResolveSessionAsync(actor.SessionNonce,linked.Token).ConfigureAwait(false);
        if(current is null || current.UserId!=actor.UserId || current.Username!=actor.Username ||
            current.Role!=actor.Role || current.SessionNonce!=actor.SessionNonce)
            throw new UnauthorizedAccessException("Reminder session ended.");
        linked.Token.ThrowIfCancellationRequested();
        var saved=NativeReminderCatalogue.Freeze(actor,rows.Select(item=>new NativeReminderItem(
            item.Id,item.Name,item.Subject,item.DueLocal,item.SnoozedUntilLocal,item.Delivered,item.Completed)).ToArray());
        if(!review.MatchesReceipt(saved,actor))throw new InvalidDataException("Unverified reminder receipt.");
        return saved;
    }

    private async Task<BridgePrincipal> ResolveReminderActorAsync(NativeIdentity actor,CancellationToken ct)
    {
        var principal=await _services.ResolveSessionAsync(actor.SessionNonce,ct).ConfigureAwait(false);
        if(principal is null || principal.UserId!=actor.UserId || principal.Username!=actor.Username ||
            principal.Role!=actor.Role || principal.SessionNonce!=actor.SessionNonce)
            throw new UnauthorizedAccessException("Reminder actor changed.");
        ct.ThrowIfCancellationRequested();
        return principal;
    }
    private static NativeReminderItem MapReminder(AlTamam.DesktopHost.Reminders.LocalReminderService.Reminder item)=>
        new(item.Id,item.Name,item.Subject,item.DueLocal,item.SnoozedUntilLocal,item.Delivered,item.Completed);

    public async Task<NativeReminderInbox> PollRemindersAsync(NativeIdentity actor,CancellationToken ct=default)
    {
        using var nativeOperation=_operations.Enter();
        var principal=await ResolveReminderActorAsync(actor,ct).ConfigureAwait(false);
        using var linked=CancellationTokenSource.CreateLinkedTokenSource(ct,principal.SessionRevocation);
        var rows=await _reminders.PollNativeAsync(principal,linked.Token).ConfigureAwait(false);
        await ResolveReminderActorAsync(actor,linked.Token).ConfigureAwait(false);
        return NativeReminderInbox.Freeze(actor,rows.Select(row=>new NativeReminderNotice(MapReminder(row.Item),row.Silent)).ToArray());
    }

    public async Task AcknowledgeReminderAsync(NativeIdentity actor,NativeReminderNotice notice,bool snooze,CancellationToken ct=default)
    {
        using var nativeOperation=_operations.Enter();
        _=NativeReminderInbox.Freeze(actor,[notice]);
        var principal=await ResolveReminderActorAsync(actor,ct).ConfigureAwait(false);
        using var linked=CancellationTokenSource.CreateLinkedTokenSource(ct,principal.SessionRevocation);
        var item=notice.Item;
        var expected=new AlTamam.DesktopHost.Reminders.LocalReminderService.Reminder
        {
            Id=item.Id,Name=item.Name,Subject=item.Subject,DueLocal=item.DueLocal,
            SnoozedUntilLocal=item.SnoozedUntilLocal,Delivered=item.Delivered,Completed=item.Completed
        };
        IReadOnlyList<AlTamam.DesktopHost.Reminders.LocalReminderService.Reminder> rows;
        try
        {
            rows=await _reminders.AcknowledgeNativeAsync(principal,expected,snooze,linked.Token).ConfigureAwait(false);
        }
        catch(AlTamam.DesktopHost.Reminders.LocalReminderService.ReviewedRejection rejection)
        {
            await ResolveReminderActorAsync(actor,linked.Token).ConfigureAwait(false);
            throw new NativeReminderRejectedException(rejection.Code);
        }
        await ResolveReminderActorAsync(actor,linked.Token).ConfigureAwait(false);
        var saved=NativeReminderCatalogue.Freeze(actor,rows.Select(MapReminder).ToArray());
        if(!NativeReminderInbox.MatchesAcknowledgement(notice,saved.Items.SingleOrDefault(row=>row.Id==item.Id),snooze))
            throw new InvalidDataException("Unverified reminder acknowledgement.");
    }

    public Task RefreshIdleDeadlineAsync(string nonce, CancellationToken ct = default)
        => _operations.RunAsync(() => _services.RefreshSessionIdleDeadlineAsync(nonce, ct));

    public Task RevokeSessionAsync(string nonce, CancellationToken ct = default)
        => _operations.RunAsync(() => _services.RevokeSessionAsync(nonce, ct));

    internal async Task<ForwardUpgradedBackup?> PrepareBackupUpgradeAsync(NativeBackupUpgradeIntent intent,
        string password,CancellationToken ct=default)
    {
        if(_disposed || intent is null || !intent.IsValid ||
            intent.Evidence.CurrentSchemaVersion!=AlTamamDbContext.CurrentSchemaVersion) return null;
        using var nativeOperation=_operations.Enter();
        var actor=intent.Actor;
        var principal=await _services.ResolveSessionAsync(actor.SessionNonce,ct).ConfigureAwait(false);
        if(principal is null || principal.UserId!=actor.UserId || principal.Username!=actor.Username ||
            principal.Role!=actor.Role || principal.SessionNonce!=actor.SessionNonce) return null;
        return await new NativeBackupForwardUpgradeService(_database,_services)
            .PrepareAsync(principal,password,intent.Evidence.Path,intent.Evidence.Sha256,ct)
            .ConfigureAwait(false);
    }

    // Only the physical WPF host calls this entrypoint; it must keep the
    // window disabled and forbid ordinary close until this attempt finishes.
    // No lease spans the coordinator: its shutdown callback drains leases.
    internal async Task<NativeRestoreActivationCoordinator.Result?> TryRestoreAsync(
        NativeRestoreIntent intent,string password,
        Func<StagedRestorePreparation,CancellationToken,Task<bool>> finalApproval,
        Func<Task> enteringShutdown,Func<Task> drainCompleted)
    {
        if(_disposed || intent is null || !intent.IsValid) return null;
        var actor=intent.Actor;
        var principal=await _operations.RunAsync(() =>
            _services.ResolveSessionAsync(actor.SessionNonce,CancellationToken.None)).ConfigureAwait(false);
        if(principal is null || principal.UserId!=actor.UserId || principal.Username!=actor.Username ||
            principal.Role!=actor.Role || principal.SessionNonce!=actor.SessionNonce) return null;
        string key=new WindowsDatabaseKeyStore(Path.Combine(AppDataLayout.DataRoot,"db.key.protected"))
            .LoadOrCreate(_database.DatabasePath);
        var coordinator=new NativeRestoreActivationCoordinator(_database,_services);
        return await coordinator.TryActivateAsync(principal,password,intent.Evidence.Path,
            intent.Evidence.Sha256,key,finalApproval,async ct=>
            {
                await enteringShutdown().ConfigureAwait(false);
                // Close admission before revoking the durable session. No
                // foreground request can reopen the old database thereafter.
                await _operations.StopAndDrainAsync().ConfigureAwait(false);
                await _services.RevokeSessionAsync(actor.SessionNonce,ct).ConfigureAwait(false);
                await DisposeAsync().ConfigureAwait(false);
                await drainCompleted().ConfigureAwait(false);
            }).ConfigureAwait(false);
    }

    internal async Task<bool> ExportRecoveryKeyAsync(NativeRecoveryExportIntent intent,
        string currentAdminPassword,string recoveryPassphrase,CancellationToken ct=default)
    {
        if(_disposed || intent is null || !intent.IsValid) return false;
        using var nativeOperation = _operations.Enter();
        var actor=intent.Actor;
        var principal=await _services.ResolveSessionAsync(actor.SessionNonce,ct).ConfigureAwait(false);
        if(principal is null || principal.UserId!=actor.UserId || principal.Username!=actor.Username ||
            principal.Role!=actor.Role || principal.SessionNonce!=actor.SessionNonce) return false;
        var keyStore=new WindowsDatabaseKeyStore(Path.Combine(AppDataLayout.DataRoot,"db.key.protected"));
        return await new NativePortableRecoveryExportService(_database,_services,keyStore)
            .TryExportAsync(principal,currentAdminPassword,recoveryPassphrase,intent.Destination,ct)
            .ConfigureAwait(false);
    }

    internal Task<NativeFullResetPreview?> PreviewFullResetAsync(NativeIdentity actor,CancellationToken ct=default)
        =>_operations.RunAsync(async ()=>
        {
            var principal=await _services.ResolveSessionAsync(actor.SessionNonce,ct).ConfigureAwait(false);
            if(principal is null || principal.UserId!=actor.UserId || principal.Username!=actor.Username ||
                principal.Role!=actor.Role || principal.SessionNonce!=actor.SessionNonce) return null;
            var response=await new FullDataResetService(_database).PreviewNativeAsync(principal,ct).ConfigureAwait(false);
            return response.Success?NativeFullResetPreview.Read(actor,response.Data as JsonObject):null;
        });

    // Only the physical host enters this permanent reset boundary. Keep the
    // database open for the canonical reset transaction, but stop all other
    // work. Never hold a foreground lease while awaiting the drain.
    internal async Task<BridgeResponse?> CommitFullResetAsync(NativeFullResetPreview review,
        NativeFullResetConsent consent,string password,TimeSpan elapsed)
    {
        if(_disposed || !review.CanCommit(review.Actor,consent,elapsed) ||
            string.IsNullOrWhiteSpace(password) || password.Length>1024) return null;
        await DrainNativeWorkAsync().ConfigureAwait(false);
        var actor=review.Actor;
        var principal=await _services.ResolveSessionAsync(actor.SessionNonce,CancellationToken.None).ConfigureAwait(false);
        if(principal is null || principal.UserId!=actor.UserId || principal.Username!=actor.Username ||
            principal.Role!=actor.Role || principal.SessionNonce!=actor.SessionNonce) return null;
        var payload=new JsonObject
        {
            ["previewToken"]=review.Token,["expectedRevision"]=review.Revision,
            ["confirmation"]=consent.Phrase,["password"]=password,
            ["confirmDeleteLiveData"]=consent.DeleteLiveData,
            ["confirmDeleteOwnedBackups"]=consent.DeleteOwnedBackups
        };
        try
        {
            return await new FullDataResetService(_database)
                .CommitNativeAsync(payload,principal,_services,CancellationToken.None).ConfigureAwait(false);
        }
        finally { payload.Remove("password"); }
    }

    public ValueTask DisposeAsync()
    {
        lock (_lifecycleSync)
        {
            _disposed = true;
            return new ValueTask(_shutdownTask ??= ShutdownCoreAsync());
        }
    }

    private async Task ShutdownCoreAsync()
    {
        await DrainNativeWorkAsync().ConfigureAwait(false);
        _database.Dispose();
    }

    private async Task DrainNativeWorkAsync()
    {
        // Request all stops even if one later fails. Only release SQLCipher
        // after all three canonical schedulers have drained successfully.
        Task nativeDrain = _operations.StopAndDrainAsync();
        Task backupDrain = _autoBackup.DisposeAsync().AsTask();
        Task monthlyDrain = _autoMonthlyExcel.DisposeAsync().AsTask();
        try
        {
            await _autoAttendance.DisposeAsync().ConfigureAwait(false);
        }
        finally
        {
            try { await backupDrain.ConfigureAwait(false); }
            finally
            {
                try { await monthlyDrain.ConfigureAwait(false); }
                finally { await nativeDrain.ConfigureAwait(false); }
            }
        }
    }

    // Safety fallback for exceptional UI teardown: preserve stop-before-DB order.
    public void Dispose() => DisposeAsync().AsTask().GetAwaiter().GetResult();
}
