using AlTamam.Domain.Enums;
using AlTamam.NativePresentation;
using Xunit;

namespace AlTamam.UnitTests;

public sealed class NativeBackupSchedulePhase12Tests
{
    private static readonly NativeIdentity Admin=new("USR-1","owner",UserRole.GeneralAdministration,"NONCE-A");
    private static NativeSettingsOverview Snapshot(NativeIdentity actor,bool available=true)=>
        new(actor.Username,actor.Role,@"E:\AlTamam",available,"16:00",true,0,null,"","light");
    private static NativeBackupScheduleIntent Intent(NativeSettingsOverview snapshot,bool enabled=true,string time="17:00",int retention=3)=>
        new(snapshot,enabled,time,retention,Guid.NewGuid().ToString("N"));

    [Fact]
    public void Schedule_validates_role_time_retention_and_available_directory()
    {
        var intent=Intent(Snapshot(Admin));
        Assert.True(intent.IsValid(Admin));
        var ordinary=Admin with { Role=UserRole.OrdinaryAdministration };
        Assert.True(Intent(Snapshot(ordinary)).IsValid(ordinary));
        var supervisor=Admin with { Role=UserRole.Supervisor };
        Assert.False(Intent(Snapshot(supervisor)).IsValid(supervisor));
        Assert.False((intent with { Time="24:00" }).IsValid(Admin));
        Assert.False((intent with { RetentionCount=1 }).IsValid(Admin));
        Assert.False((intent with { RetentionCount=366 }).IsValid(Admin));
        Assert.True((intent with { RetentionCount=0 }).IsValid(Admin));
        Assert.False(Intent(Snapshot(Admin,false)).IsValid(Admin));
        Assert.True(Intent(Snapshot(Admin,false),false).IsValid(Admin));
        Assert.True(new NativeBackupScheduleReceipt(true,"17:00",3).Matches(intent));
        Assert.False(new NativeBackupScheduleReceipt(true,"16:00",3).Matches(intent));
    }

    [Fact]
    public async Task Schedule_requires_exact_snapshot_review_and_explicit_confirmation()
    {
        var reader=new Backend();
        var snapshot=Snapshot(Admin);
        var vm=new NativeBackupScheduleReview();
        Assert.False(vm.Open(reader,Admin,snapshot with { },()=>Admin,()=>snapshot));
        Assert.True(vm.Open(reader,Admin,snapshot,()=>Admin,()=>snapshot));
        await vm.ConfirmAsync();
        Assert.Empty(reader.Intents);
        vm.Time="17:00"; vm.RetentionText="3"; vm.Preview();
        Assert.NotNull(vm.Prepared);
        vm.RetentionText="4";
        Assert.Null(vm.Prepared);
        vm.Preview(); await vm.ConfirmAsync();
        Assert.Single(reader.Intents);
        Assert.NotNull(vm.Receipt);
        Assert.Equal(4,vm.Receipt!.RetentionCount);
        Assert.True(vm.Close());
    }

    [Fact]
    public async Task Schedule_uncertain_retry_preserves_intent_and_rejection_does_not_unlock()
    {
        var reader=new Backend { Fail=true };
        var snapshot=Snapshot(Admin);
        var vm=new NativeBackupScheduleReview();
        Assert.True(vm.Open(reader,Admin,snapshot,()=>Admin,()=>snapshot));
        vm.Time="17:00"; vm.Preview(); await vm.ConfirmAsync();
        Assert.True(vm.HasUnverifiedCommit);
        Assert.False(vm.Close());
        var first=Assert.Single(reader.Intents);
        vm.Time="18:00"; vm.Preview();
        reader.Fail=false; reader.Rejected=true; await vm.ConfirmAsync();
        Assert.True(vm.HasUnverifiedCommit);
        Assert.False(vm.Close());
        reader.Rejected=false; await vm.ConfirmAsync();
        Assert.Equal(first,reader.Intents[1]);
        Assert.Equal(first,reader.Intents[2]);
        Assert.NotNull(vm.Receipt);
        Assert.True(vm.Close());
    }

    [Fact]
    public async Task Schedule_first_rejection_requires_reload_and_forged_receipt_is_uncertain()
    {
        var reader=new Backend { Rejected=true };
        var snapshot=Snapshot(Admin);
        var vm=new NativeBackupScheduleReview();
        Assert.True(vm.Open(reader,Admin,snapshot,()=>Admin,()=>snapshot));
        vm.Time="17:00"; vm.Preview(); await vm.ConfirmAsync();
        Assert.True(vm.NeedsReload);
        Assert.True(vm.Close());
        reader.Rejected=false; reader.Forged=true;
        Assert.True(vm.Open(reader,Admin,snapshot,()=>Admin,()=>snapshot));
        vm.Time="17:00"; vm.Preview(); await vm.ConfirmAsync();
        Assert.True(vm.HasUnverifiedCommit);
        Assert.Null(vm.Receipt);
    }

    [Fact]
    public async Task Schedule_late_receipt_cannot_repaint_after_session_teardown()
    {
        var reader=new Backend();
        var snapshot=Snapshot(Admin);
        NativeIdentity? actor=Admin;
        var vm=new NativeBackupScheduleReview();
        Assert.True(vm.Open(reader,Admin,snapshot,()=>actor,()=>snapshot));
        vm.Time="17:00"; vm.Preview();
        var pending=new TaskCompletionSource<NativeBackupScheduleReceipt>(TaskCreationOptions.RunContinuationsAsynchronously);
        reader.Pending=pending.Task;
        var task=vm.ConfirmAsync();
        actor=null; vm.ForceClear();
        pending.SetResult(new(true,"17:00",0));
        await task;
        Assert.False(vm.IsOpen);
        Assert.Null(vm.Receipt);
        Assert.Null(vm.Prepared);
    }

    [Theory]
    [InlineData("clear")]
    [InlineData("session")]
    [InlineData("cancel")]
    [InlineData("snapshot")]
    public async Task Schedule_never_dispatches_after_observer_invalidates_review(string change)
    {
        var backend=new Backend();var vm=new NativeBackupScheduleReview();
        var snapshot=Snapshot(Admin);var current=snapshot;NativeIdentity? actor=Admin;
        using var cancellation=new CancellationTokenSource();
        Assert.True(vm.Open(backend,Admin,snapshot,()=>actor,()=>current));
        vm.Time="17:00";vm.Preview();
        bool observed=false;
        vm.PropertyChanged+=(_,_)=>
        {
            if(!vm.IsBusy || observed)return;
            observed=true;
            if(change=="clear")vm.ForceClear();
            else if(change=="session")actor=Admin with {SessionNonce="NONCE-B"};
            else if(change=="cancel")cancellation.Cancel();
            else current=snapshot with {Theme="dark"};
        };
        await vm.ConfirmAsync(cancellation.Token);
        Assert.True(observed);Assert.Empty(backend.Intents);
        Assert.False(vm.IsBusy);Assert.False(vm.HasUnverifiedCommit);
        Assert.Null(vm.Receipt);Assert.Null(vm.Prepared);Assert.False(vm.CanConfirm);
        if(change=="cancel" || change=="snapshot")
        {
            Assert.True(vm.NeedsReload);Assert.True(vm.Close());
        }
        else Assert.False(vm.IsOpen);
    }

    [Fact]
    public async Task Schedule_cancelled_retry_preserves_prior_uncertain_intent()
    {
        var backend=new Backend {Fail=true};var vm=new NativeBackupScheduleReview();
        var snapshot=Snapshot(Admin);
        Assert.True(vm.Open(backend,Admin,snapshot,()=>Admin,()=>snapshot));
        vm.Time="17:00";vm.Preview();await vm.ConfirmAsync();
        var first=Assert.Single(backend.Intents);
        using var cancellation=new CancellationTokenSource();
        vm.PropertyChanged+=(_,_)=>
        {
            if(vm.IsBusy)cancellation.Cancel();
        };
        await vm.ConfirmAsync(cancellation.Token);
        Assert.Single(backend.Intents);Assert.True(vm.HasUnverifiedCommit);
        Assert.Same(first,vm.Prepared);Assert.False(vm.CanClose);
        Assert.False(vm.IsBusy);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Schedule_observer_failure_before_dispatch_preserves_only_real_uncertainty(bool retry)
    {
        var backend=new Backend {Fail=retry}; var vm=new NativeBackupScheduleReview();
        var snapshot=Snapshot(Admin);
        Assert.True(vm.Open(backend,Admin,snapshot,()=>Admin,()=>snapshot));
        vm.Time="17:00"; vm.Preview();
        var prepared=vm.Prepared;
        if(retry) await vm.ConfirmAsync();
        string priorError=vm.Error;
        vm.PropertyChanged+=(_,_)=>
        {
            if(vm.IsBusy) throw new NativeBackupScheduleRejectedException();
        };
        await vm.ConfirmAsync();
        Assert.Equal(retry?1:0,backend.Intents.Count);
        Assert.False(vm.IsBusy); Assert.Null(vm.Receipt);
        Assert.Equal(retry,vm.HasUnverifiedCommit);
        Assert.Equal(!retry,vm.NeedsReload);
        if(retry)
        {
            Assert.Same(prepared,vm.Prepared); Assert.Equal(priorError,vm.Error);
            Assert.False(vm.CanClose);
        }
        else { Assert.Null(vm.Prepared); Assert.True(vm.Close()); }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Schedule_snapshot_change_after_dispatch_retains_visible_uncertainty(bool lostReply)
    {
        var backend=new Backend(); var vm=new NativeBackupScheduleReview();
        var snapshot=Snapshot(Admin); var current=snapshot;
        Assert.True(vm.Open(backend,Admin,snapshot,()=>Admin,()=>current));
        vm.Time="17:00"; vm.Preview();
        var intent=vm.Prepared;
        var pending=new TaskCompletionSource<NativeBackupScheduleReceipt>(TaskCreationOptions.RunContinuationsAsynchronously);
        backend.Pending=pending.Task;
        var task=vm.ConfirmAsync();
        Assert.Single(backend.Intents);
        current=snapshot with {Theme="dark"};
        if(lostReply) pending.SetException(new IOException("Lost response"));
        else pending.SetResult(new(true,"17:00",0));
        await task;
        Assert.True(vm.HasUnverifiedCommit); Assert.NotEmpty(vm.Error);
        Assert.Same(intent,vm.Prepared); Assert.Null(vm.Receipt);
        Assert.False(vm.CanClose); Assert.False(vm.CanConfirm); Assert.False(vm.IsBusy);
    }

    private sealed class Backend:INativeBackupScheduleBackend
    {
        public List<NativeBackupScheduleIntent> Intents=[];
        public bool Fail,Rejected,Forged;
        public Task<NativeBackupScheduleReceipt>? Pending;
        public Task<NativeBackupScheduleReceipt> SaveBackupScheduleAsync(NativeIdentity actor,
            NativeBackupScheduleIntent intent,CancellationToken ct=default)
        {
            Intents.Add(intent);
            if(Fail) throw new IOException("response lost");
            if(Rejected) throw new NativeBackupScheduleRejectedException();
            return Pending??Task.FromResult(new NativeBackupScheduleReceipt(intent.Enabled,
                Forged?"09:00":intent.Time,intent.RetentionCount));
        }
    }
}
