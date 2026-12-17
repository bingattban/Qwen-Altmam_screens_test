using AlTamam.Domain.Enums;
using AlTamam.NativePresentation;
using Xunit;

namespace AlTamam.UnitTests;

/// <summary>
/// Phase 1: real native login MUST authorize the shell; navigation cannot
/// expose read-only placeholders or privileged commands before live SQLCipher auth.
/// Tests use a fake backend ONLY to exercise the ViewModel state machine.
/// Production uses BridgeSharedServices + the existing SQLCipher database.
/// </summary>
public sealed class NativeAuthenticationPhase1Tests
{
    [Fact]
    public void Unconfigured_host_denies_all_navigation_and_never_fakes_a_login()
    {
        var vm = new NativeShellViewModel();
        Assert.False(vm.IsAuthenticated);
        Assert.False(vm.NavigateCommand.CanExecute(NativeScreen.Dashboard));
        Assert.False(vm.NavigateCommand.CanExecute(NativeScreen.Administration));
        vm.NavigateCommand.Execute(NativeScreen.Settings);
        Assert.False(vm.IsAuthenticated);
        Assert.False(vm.IsReady);
    }

    [Fact]
    public async Task First_run_requires_explicit_matching_confirmation_before_backend_is_called()
    {
        var backend = new FakeBackend { IsProvisioned = false };
        var vm = new NativeShellViewModel();
        await vm.InitializeAuthenticationAsync(backend);
        Assert.True(vm.IsFirstRun);
        Assert.True(vm.IsReady);
        Assert.False(await vm.LoginAsync("founder", "Abc123", "Different", "Full name"));
        Assert.Equal(0, backend.Logins);
        Assert.False(vm.IsAuthenticated);
        Assert.False(vm.NavigateCommand.CanExecute(NativeScreen.Dashboard));

        Assert.True(await vm.LoginAsync("founder", "Abc123", "Abc123", "Full name"));
        Assert.True(backend.LastWasFirstRun);
        Assert.Equal("Full name", backend.LastFullName);
        Assert.True(vm.IsAuthenticated);
        Assert.Equal(UserRole.GeneralAdministration, vm.ActiveRole);
        Assert.Equal("الإدارة العامة", vm.RoleLabel);
    }

    [Fact]
    public async Task Existing_user_login_uses_server_identity_and_never_recreates_founder()
    {
        var backend = new FakeBackend { IsProvisioned = true,
            Principal = new NativeIdentity("USR-a", "supervisor", UserRole.Supervisor, "NATIVE_NONCE") };
        var vm = new NativeShellViewModel();
        await vm.InitializeAuthenticationAsync(backend);
        Assert.False(vm.IsFirstRun);
        Assert.True(await vm.LoginAsync("supervisor", "Password123"));
        Assert.False(backend.LastWasFirstRun);
        Assert.Equal(UserRole.Supervisor, vm.ActiveRole);
        Assert.False(vm.CanManageAccounts);
        Assert.True(vm.NavigateCommand.CanExecute(NativeScreen.Dashboard));
        Assert.True(vm.NavigateCommand.CanExecute(NativeScreen.MonthlyAttendance));
        Assert.False(await vm.LoginAsync("other", "secondPassword"));
        Assert.Equal(1, backend.Logins);
    }

    [Fact]
    public async Task Failed_credentials_cannot_open_any_screen()
    {
        var backend = new FakeBackend { Error = "بيانات الدخول غير صحيحة." };
        var vm = new NativeShellViewModel();
        await vm.InitializeAuthenticationAsync(backend);
        Assert.False(await vm.LoginAsync("wrong", "bad password"));
        Assert.False(vm.IsAuthenticated);
        Assert.Contains("غير صحيحة", vm.LoginError);
        Assert.False(vm.NavigateCommand.CanExecute(NativeScreen.Dashboard));
    }

    [Fact]
    public async Task Expired_or_revoked_session_closes_the_native_shell_without_refresh()
    {
        var backend = new FakeBackend();
        var vm = new NativeShellViewModel();
        await vm.InitializeAuthenticationAsync(backend);
        Assert.True(await vm.LoginAsync("founder", "Abc123"));
        Assert.True(vm.IsAuthenticated);
        backend.SessionValid = false;
        await vm.VerifyCurrentSessionAsync();
        Assert.False(vm.IsAuthenticated);
        Assert.False(vm.NavigateCommand.CanExecute(NativeScreen.Dashboard));
        Assert.Equal(0, backend.Refreshes);
    }

    [Fact]
    public async Task Only_explicit_native_input_may_refresh_session_idle_deadline()
    {
        var backend = new FakeBackend();
        var clock = new IdleTestClock();
        var vm = new NativeShellViewModel(clock);
        await vm.InitializeAuthenticationAsync(backend);
        Assert.True(await vm.LoginAsync("founder", "Abc123"));
        clock.Advance(TimeSpan.FromSeconds(299));
        await vm.VerifyCurrentSessionAsync();
        Assert.Equal(0, backend.Refreshes);
        Assert.Equal(TimeSpan.FromSeconds(1), vm.IdleTimeRemaining);
        await vm.RecordGenuineUserActivityAsync();
        Assert.Equal(1, backend.Refreshes);
        Assert.Equal(TimeSpan.FromMinutes(5), vm.IdleTimeRemaining);
        clock.Advance(TimeSpan.FromMilliseconds(299_999));
        await vm.ExpireIdleSessionAsync();
        Assert.True(vm.IsAuthenticated);
        clock.Advance(TimeSpan.FromMilliseconds(1));
        // Simulates the first input after the UI was suspended at the deadline.
        await vm.RecordGenuineUserActivityAsync();
        Assert.False(vm.IsAuthenticated);
        Assert.Equal(1, backend.Refreshes);
        Assert.Equal("NATIVE_NONCE", backend.LastRevokedNonce);
        Assert.False(vm.NavigateCommand.CanExecute(NativeScreen.Dashboard));
    }

    [Fact]
    public async Task Logout_revokes_server_nonce_and_denies_navigation()
    {
        var backend = new FakeBackend();
        var vm = new NativeShellViewModel();
        await vm.InitializeAuthenticationAsync(backend);
        Assert.True(await vm.LoginAsync("founder", "Abc123"));
        Assert.True(vm.NavigateCommand.CanExecute(NativeScreen.Settings));
        await vm.LogoutAsync();
        Assert.Equal("NATIVE_NONCE", backend.LastRevokedNonce);
        Assert.False(vm.IsAuthenticated);
        Assert.False(vm.NavigateCommand.CanExecute(NativeScreen.Settings));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Late_session_check_cannot_revoke_a_new_login(bool failure)
    {
        var backend=new FakeBackend();var vm=new NativeShellViewModel();
        await vm.InitializeAuthenticationAsync(backend);
        Assert.True(await vm.LoginAsync("founder","Abc123"));
        var pending=new TaskCompletionSource<NativeIdentity?>(TaskCreationOptions.RunContinuationsAsynchronously);
        backend.PendingResolve=pending;
        var check=vm.VerifyCurrentSessionAsync();
        Assert.False(check.IsCompleted);
        await vm.LogoutAsync();
        backend.SessionValid=true;
        backend.Principal=new NativeIdentity("USR-2","second",UserRole.Supervisor,"SECOND_NONCE");
        Assert.True(await vm.LoginAsync("second","Abc123"));
        if(failure)pending.SetException(new System.IO.IOException("Old session failed"));
        else pending.SetResult(null);
        await check;
        Assert.True(vm.IsAuthenticated);Assert.Equal("second",vm.Username);
        Assert.Equal(UserRole.Supervisor,vm.ActiveRole);
        Assert.True(vm.NavigateCommand.CanExecute(NativeScreen.Dashboard));
        Assert.Equal(0,backend.Refreshes);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Late_input_refresh_cannot_affect_a_new_login(bool failure)
    {
        var backend=new FakeBackend();var vm=new NativeShellViewModel();
        await vm.InitializeAuthenticationAsync(backend);
        Assert.True(await vm.LoginAsync("founder","Abc123"));
        var pending=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        backend.PendingRefresh=pending;
        var refresh=vm.RecordGenuineUserActivityAsync();
        Assert.False(refresh.IsCompleted);
        await vm.LogoutAsync();
        backend.SessionValid=true;
        backend.Principal=new NativeIdentity("USR-2","second",UserRole.Supervisor,"SECOND_NONCE");
        Assert.True(await vm.LoginAsync("second","Abc123"));
        int reads=backend.Resolves;
        if(failure)pending.SetException(new System.IO.IOException("Old refresh failed"));
        else pending.SetResult(true);
        await refresh;
        Assert.True(vm.IsAuthenticated);Assert.Equal("second",vm.Username);
        Assert.Equal(reads,backend.Resolves);
    }

    [Fact]
    public async Task Cancelled_login_before_sign_in_does_not_issue_a_session()
    {
        var backend = new FakeBackend();
        var vm = new NativeShellViewModel();
        await vm.InitializeAuthenticationAsync(backend);
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            vm.LoginAsync("founder", "Abc123", ct: cts.Token));
        Assert.Equal(0, backend.Logins);
        Assert.False(vm.IsAuthenticated);
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public async Task Cancelled_sign_in_reply_revokes_nonce_before_resolving()
    {
        var backend = new FakeBackend();
        var vm = new NativeShellViewModel();
        await vm.InitializeAuthenticationAsync(backend);
        using var cts = new CancellationTokenSource();
        var pending = new TaskCompletionSource<NativeLoginResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        backend.PendingSignIn = pending;
        var login = vm.LoginAsync("founder", "Abc123", ct: cts.Token);
        Assert.False(login.IsCompleted);
        cts.Cancel();
        pending.SetResult(new NativeLoginResult(backend.Principal, null));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => login);
        Assert.Equal(0, backend.Resolves);
        Assert.Equal("NATIVE_NONCE", backend.LastRevokedNonce);
        Assert.Equal(1, backend.Revocations);
        Assert.False(backend.LastRevokeTokenCancelled);
        Assert.False(vm.IsAuthenticated);
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public async Task Cancelled_login_after_issuance_revokes_unadmitted_nonce()
    {
        var backend = new FakeBackend();
        var vm = new NativeShellViewModel();
        await vm.InitializeAuthenticationAsync(backend);
        using var cts = new CancellationTokenSource();
        var pending = new TaskCompletionSource<NativeIdentity?>(TaskCreationOptions.RunContinuationsAsynchronously);
        backend.PendingResolve = pending;
        var login = vm.LoginAsync("founder", "Abc123", ct: cts.Token);
        Assert.False(login.IsCompleted);
        cts.Cancel();
        pending.SetResult(backend.Principal);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => login);
        Assert.Equal("NATIVE_NONCE", backend.LastRevokedNonce);
        Assert.Equal(1, backend.Revocations);
        Assert.False(backend.LastRevokeTokenCancelled);
        Assert.False(vm.IsAuthenticated);
        Assert.False(vm.NavigateCommand.CanExecute(NativeScreen.Dashboard));
        Assert.False(vm.IsBusy);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("mismatch")]
    [InlineData("exception")]
    public async Task Unconfirmed_login_revokes_issued_nonce_exactly_once(string outcome)
    {
        var backend = new FakeBackend();
        var vm = new NativeShellViewModel();
        await vm.InitializeAuthenticationAsync(backend);
        var pending = new TaskCompletionSource<NativeIdentity?>(TaskCreationOptions.RunContinuationsAsynchronously);
        backend.PendingResolve = pending;
        var login = vm.LoginAsync("founder", "Abc123");
        if (outcome == "exception") pending.SetException(new System.IO.IOException("Resolver failed"));
        else if (outcome == "null") pending.SetResult(null);
        else pending.SetResult(new NativeIdentity(backend.Principal.UserId, backend.Principal.Username,
            backend.Principal.Role, "OTHER_NONCE"));
        Assert.False(await login);
        Assert.Equal("NATIVE_NONCE", backend.LastRevokedNonce);
        Assert.Equal(1, backend.Revocations);
        Assert.False(vm.IsAuthenticated);
        Assert.True(vm.IsReady);
    }

    [Fact]
    public async Task Unconfirmed_nonce_with_failed_revocation_blocks_further_login()
    {
        var backend = new FakeBackend { SessionValid = false, RevokeFailure = true };
        var vm = new NativeShellViewModel();
        await vm.InitializeAuthenticationAsync(backend);
        Assert.False(await vm.LoginAsync("founder", "Abc123"));
        Assert.False(vm.IsAuthenticated);
        Assert.False(vm.IsReady);
        Assert.False(await vm.LoginAsync("founder", "Abc123"));
        Assert.Equal(1, backend.Logins);
        Assert.Equal(1, backend.Revocations);
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public async Task Founder_created_but_sign_in_failed_reconciles_durable_setup()
    {
        var backend = new FakeBackend { IsProvisioned = false, Error = "Sign-in failed" };
        var vm = new NativeShellViewModel();
        await vm.InitializeAuthenticationAsync(backend);
        Assert.False(await vm.LoginAsync("founder", "Abc123", "Abc123", "Founder"));
        Assert.True(backend.IsProvisioned);
        Assert.False(vm.IsFirstRun);
        Assert.True(vm.IsReady);
        Assert.False(vm.IsAuthenticated);
        backend.Error = null;
        Assert.True(await vm.LoginAsync("founder", "Abc123"));
        Assert.False(backend.LastWasFirstRun);
        Assert.Equal(2, backend.Logins);
    }

    [Fact]
    public async Task Failed_founder_reconciliation_requires_restart_instead_of_guessing()
    {
        var backend = new FakeBackend { IsProvisioned = false, Error = "Sign-in failed" };
        var vm = new NativeShellViewModel();
        await vm.InitializeAuthenticationAsync(backend);
        backend.ProvisionReadFailure = true;
        Assert.False(await vm.LoginAsync("founder", "Abc123", "Abc123", "Founder"));
        Assert.False(vm.IsReady);
        Assert.False(vm.IsAuthenticated);
        Assert.False(vm.IsBusy);
        Assert.False(await vm.LoginAsync("founder", "Abc123"));
        Assert.Equal(1, backend.Logins);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Unanswered_sign_in_blocks_reentry_until_restart(bool cancelled)
    {
        var backend = new FakeBackend();
        var vm = new NativeShellViewModel();
        await vm.InitializeAuthenticationAsync(backend);
        using var cts = new CancellationTokenSource();
        var pending = new TaskCompletionSource<NativeLoginResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        backend.PendingSignIn = pending;
        var login = vm.LoginAsync("founder", "Abc123", ct: cts.Token);
        Assert.False(login.IsCompleted);
        if (cancelled)
        {
            cts.Cancel();
            pending.SetCanceled(cts.Token);
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => login);
        }
        else
        {
            pending.SetException(new System.IO.IOException("No issuance receipt"));
            Assert.False(await login);
        }
        Assert.False(vm.IsReady);
        Assert.False(vm.IsBusy);
        Assert.False(vm.IsAuthenticated);
        Assert.False(vm.NavigateCommand.CanExecute(NativeScreen.Dashboard));
        Assert.False(await vm.LoginAsync("founder", "Abc123"));
        Assert.Equal(1, backend.Logins);
        Assert.Equal(0, backend.Revocations);
    }

    [Fact]
    public async Task Explicit_credentials_rejection_allows_another_attempt()
    {
        var backend = new FakeBackend { Error = "Rejected credentials" };
        var vm = new NativeShellViewModel();
        await vm.InitializeAuthenticationAsync(backend);
        Assert.False(await vm.LoginAsync("founder", "wrong"));
        Assert.True(vm.IsReady);
        backend.Error = null;
        Assert.True(await vm.LoginAsync("founder", "Abc123"));
        Assert.Equal(2, backend.Logins);
    }

    [Theory]
    [InlineData("success")]
    [InlineData("failure")]
    [InlineData("cancelled")]
    public async Task Logout_scrubs_shell_before_durable_reply_and_blocks_uncertain_reentry(string outcome)
    {
        var backend = new FakeBackend();
        var vm = new NativeShellViewModel();
        await vm.InitializeAuthenticationAsync(backend);
        Assert.True(await vm.LoginAsync("founder", "Abc123"));
        using var cts = new CancellationTokenSource();
        var pending = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        backend.PendingRevoke = pending;
        var logout = vm.LogoutAsync(cts.Token);
        Assert.False(logout.IsCompleted);
        Assert.False(vm.IsAuthenticated);
        Assert.False(vm.IsReady);
        Assert.True(vm.IsBusy);
        Assert.Equal("", vm.Username);
        Assert.False(vm.NavigateCommand.CanExecute(NativeScreen.Dashboard));
        Assert.False(vm.NavigateCommand.CanExecute(NativeScreen.Settings));
        Assert.False(await vm.LoginAsync("founder", "Abc123"));
        int refreshes = backend.Refreshes;
        await vm.RecordGenuineUserActivityAsync();
        Assert.Equal(refreshes, backend.Refreshes);
        if (outcome == "cancelled")
        {
            cts.Cancel();
            pending.SetCanceled(cts.Token);
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => logout);
        }
        else
        {
            if (outcome == "failure") pending.SetException(new System.IO.IOException("Revocation failed"));
            else pending.SetResult(true);
            await logout;
        }
        Assert.False(vm.IsBusy);
        Assert.False(vm.IsAuthenticated);
        Assert.Equal("NATIVE_NONCE", backend.LastRevokedNonce);
        Assert.Equal(1, backend.Revocations);
        Assert.Equal(outcome == "success", vm.IsReady);
        if (outcome == "success")
        {
            backend.SessionValid = true;
            Assert.True(await vm.LoginAsync("founder", "Abc123"));
        }
        else
        {
            Assert.False(await vm.LoginAsync("founder", "Abc123"));
            Assert.Equal(1, backend.Logins);
            Assert.Contains("أعد تشغيل", vm.LoginError);
        }
    }

    [Theory]
    [InlineData("expired", false)]
    [InlineData("mismatch", false)]
    [InlineData("read-failed", false)]
    [InlineData("refresh-failed", false)]
    [InlineData("read-failed", true)]
    [InlineData("refresh-failed", true)]
    public async Task Invalidated_session_requires_exact_durable_cleanup_before_reentry(string reason, bool cleanupFails)
    {
        var backend = new FakeBackend();
        var vm = new NativeShellViewModel();
        await vm.InitializeAuthenticationAsync(backend);
        Assert.True(await vm.LoginAsync("founder", "Abc123"));
        var revoke = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        backend.PendingRevoke = revoke;
        using var cts = new CancellationTokenSource();
        Task invalidation;
        if (reason == "refresh-failed")
        {
            backend.PendingRefresh = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var refresh = backend.PendingRefresh;
            invalidation = vm.RecordGenuineUserActivityAsync(cts.Token);
            refresh.SetException(new System.IO.IOException("Refresh failed"));
        }
        else
        {
            var read = new TaskCompletionSource<NativeIdentity?>(TaskCreationOptions.RunContinuationsAsynchronously);
            backend.PendingResolve = read;
            invalidation = vm.VerifyCurrentSessionAsync(cts.Token);
            if (reason == "read-failed") read.SetException(new System.IO.IOException("Read failed"));
            else if (reason == "expired") read.SetResult(null);
            else read.SetResult(new NativeIdentity("OTHER", "other", UserRole.Supervisor, "OTHER_NONCE"));
        }

        // Wait for the exact revocation dispatch without sleeps or wall-clock timing.
        await backend.RevokeDispatched.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.False(invalidation.IsCompleted);
        Assert.False(vm.IsAuthenticated);
        Assert.False(vm.IsReady);
        Assert.False(vm.NavigateCommand.CanExecute(NativeScreen.Dashboard));
        Assert.False(await vm.LoginAsync("founder", "Abc123"));
        await vm.VerifyCurrentSessionAsync();
        await vm.RecordGenuineUserActivityAsync();
        Assert.Equal(1, backend.Revocations);
        Assert.Equal("NATIVE_NONCE", backend.LastRevokedNonce);
        cts.Cancel();
        Assert.False(backend.LastRevokeTokenCancelled);
        if (cleanupFails) revoke.SetException(new System.IO.IOException("Cleanup failed"));
        else revoke.SetResult(true);
        await invalidation;
        Assert.False(vm.IsAuthenticated);
        Assert.Equal(!cleanupFails, vm.IsReady);
        if (cleanupFails)
        {
            Assert.Contains("أعد تشغيل", vm.LoginError);
            Assert.False(await vm.LoginAsync("founder", "Abc123"));
            Assert.Equal(1, backend.Logins);
        }
        else
        {
            backend.Principal = new NativeIdentity("USR-2", "second", UserRole.Supervisor, "SECOND_NONCE");
            Assert.True(await vm.LoginAsync("second", "Abc123"));
            Assert.Equal("second", vm.Username);
        }
    }

    private sealed class IdleTestClock : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan elapsed) => _now += elapsed;
    }

    private sealed class FakeBackend : INativeAuthenticationBackend
    {
        public bool IsProvisioned { get; set; } = true;
        public bool SessionValid { get; set; } = true;
        public bool RevokeFailure { get; set; }
        public bool ProvisionReadFailure { get; set; }
        public bool LastRevokeTokenCancelled { get; private set; }
        public int Revocations { get; private set; }
        public int Logins { get; private set; }
        public int Refreshes { get; private set; }
        public int Resolves {get;private set;}
        public TaskCompletionSource<NativeLoginResult>? PendingSignIn {get;set;}
        public TaskCompletionSource<NativeIdentity?>? PendingResolve {get;set;}
        public TaskCompletionSource<bool>? PendingRefresh {get;set;}
        public TaskCompletionSource<bool>? PendingRevoke {get;set;}
        public TaskCompletionSource<bool> RevokeDispatched { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public bool LastWasFirstRun { get; private set; }
        public string LastFullName { get; private set; } = "";
        public string? LastRevokedNonce { get; private set; }
        public string? Error { get; set; }
        public NativeIdentity Principal { get; set; } = new("USR-1", "founder",
            UserRole.GeneralAdministration, "NATIVE_NONCE");

        public Task<bool> IsProvisionedAsync(CancellationToken ct = default) =>
            ProvisionReadFailure
                ? Task.FromException<bool>(new System.IO.IOException("Provision read failed"))
                : Task.FromResult(IsProvisioned);

        public Task<NativeLoginResult> SignInAsync(string username, string password,
            bool firstRun, string confirmation, string fullName, CancellationToken ct = default)
        {
            Logins++;
            LastWasFirstRun = firstRun;
            if (firstRun) IsProvisioned = true;
            LastFullName = fullName;
            var pending = PendingSignIn;
            PendingSignIn = null;
            if (pending is not null) return pending.Task;
            return Task.FromResult(Error is null
                ? new NativeLoginResult(Principal, null)
                : new NativeLoginResult(null, Error));
        }

        public Task<NativeIdentity?> ResolveSessionAsync(string nonce,
            CancellationToken ct = default)
        {
            Resolves++;
            var pending=PendingResolve;PendingResolve=null;
            return pending?.Task??Task.FromResult<NativeIdentity?>(SessionValid ? Principal : null);
        }

        public Task RefreshIdleDeadlineAsync(string nonce, CancellationToken ct = default)
        {
            Refreshes++;
            var pending=PendingRefresh;PendingRefresh=null;
            return pending?.Task??Task.CompletedTask;
        }

        public Task RevokeSessionAsync(string nonce, CancellationToken ct = default)
        {
            LastRevokedNonce = nonce;
            Revocations++;
            LastRevokeTokenCancelled = ct.IsCancellationRequested;
            RevokeDispatched.TrySetResult(true);
            var pending = PendingRevoke;
            PendingRevoke = null;
            if (pending is not null) return pending.Task;
            if (RevokeFailure) throw new System.IO.IOException("Revocation failed");
            SessionValid = false;
            return Task.CompletedTask;
        }
    }
}
