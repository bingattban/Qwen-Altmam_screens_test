using AlTamam.Domain.Enums;
using AlTamam.NativePresentation;
using Xunit;

namespace AlTamam.UnitTests;

public sealed class NativeAttendanceClockPhase12Tests
{
    private static readonly NativeIdentity Actor=new("USR-1","owner",UserRole.GeneralAdministration,"NONCE-A");
    private static NativeSettingsOverview Data(NativeIdentity actor)=>new(actor.Username,actor.Role,@"E:\AlTamam",true,"16:00",true,3,null,"","light")
        {AttendanceSettings=new("08:00","20:00",null,null,false)};
    [Theory]
    [InlineData(NativeAttendanceClockKind.Due)]
    [InlineData(NativeAttendanceClockKind.Lock)]
    public async Task Clock_requires_exact_review_and_never_repeats_write(NativeAttendanceClockKind kind)
    {
        var backend=new Probe();var vm=new NativeAttendanceClockReview();var data=Data(Actor);
        Assert.True(vm.Open(backend,Actor,data,()=>Actor,()=>data,kind));
        vm.Time="24:00";vm.Preview();Assert.False(vm.CanConfirm);
        vm.Time="07:30";vm.Preview();Assert.True(vm.CanConfirm);
        vm.Time="07:31";Assert.False(vm.CanConfirm);
        vm.Preview();await vm.ConfirmAsync();Assert.NotNull(vm.Receipt);
        Assert.Equal(kind,backend.Last!.Kind);
        Assert.Equal(kind==NativeAttendanceClockKind.Due?"dueTimeLocal":"dailyLockTimeLocal",backend.Last!.PayloadKey);
        await vm.ConfirmAsync();Assert.Equal(1,backend.Writes);Assert.True(vm.Close());
    }
    [Fact]
    public async Task Clock_denies_supervisor_and_locks_on_unverified_receipt()
    {
        var backend=new Probe{Forged=true};var vm=new NativeAttendanceClockReview();
        var sv=Actor with{Role=UserRole.Supervisor};var denied=Data(sv);
        Assert.False(vm.Open(backend,sv,denied,()=>sv,()=>denied,NativeAttendanceClockKind.Due));
        var data=Data(Actor);Assert.True(vm.Open(backend,Actor,data,()=>Actor,()=>data,NativeAttendanceClockKind.Lock));
        vm.Time="19:00";vm.Preview();await vm.ConfirmAsync();
        Assert.True(vm.HasUnverifiedCommit);Assert.False(vm.CanClose);Assert.Null(vm.Receipt);
        await vm.ConfirmAsync();Assert.Equal(1,backend.Writes);vm.ForceClear();
    }
    [Theory]
    [InlineData("clear")]
    [InlineData("session")]
    [InlineData("cancel")]
    [InlineData("snapshot")]
    public async Task AttendanceClock_never_dispatches_after_observer_invalidates_review(string change)
    {
        var backend=new Probe();var vm=new NativeAttendanceClockReview();
        var original=Data(Actor);var current=original;
        NativeIdentity? live=Actor;
        using var cancellation=new CancellationTokenSource();
        Assert.True(vm.Open(backend,Actor,original,()=>live,()=>current,NativeAttendanceClockKind.Due));
        vm.Time="07:30";vm.Preview();Assert.True(vm.CanConfirm);
        bool observed=false;
        vm.PropertyChanged+=(_,_)=>
        {
            if(!vm.IsBusy || observed)return;
            observed=true;
            if(change=="clear")vm.ForceClear();
            else if(change=="session")live=Actor with {SessionNonce="NONCE-B"};
            else if(change=="cancel")cancellation.Cancel();
            else current=original with {Theme="dark"};
        };
        await vm.ConfirmAsync(cancellation.Token);
        Assert.True(observed);
        Assert.Equal(0,backend.Writes);
        Assert.False(vm.IsBusy);
        Assert.False(vm.HasUnverifiedCommit);
        Assert.Null(vm.Receipt);
        Assert.False(vm.CanConfirm);
        if(change=="cancel" || change=="snapshot")
        {
            Assert.True(vm.NeedsReload);
            Assert.True(vm.Close());
        }
        else Assert.False(vm.IsOpen);
    }

    [Fact]
    public async Task AttendanceClock_observer_failure_before_dispatch_requires_reload_without_uncertainty()
    {
        var backend=new Probe();var vm=new NativeAttendanceClockReview();var original=Data(Actor);
        Assert.True(vm.Open(backend,Actor,original,()=>Actor,()=>original,NativeAttendanceClockKind.Due));
        vm.Time="07:30";vm.Preview();Assert.True(vm.CanConfirm);
        vm.PropertyChanged+=(_,_)=>
        {
            if(vm.IsBusy)throw new NativeAttendanceClockRejectedException();
        };
        await vm.ConfirmAsync();
        Assert.Equal(0,backend.Writes);Assert.False(vm.IsBusy);
        Assert.False(vm.HasUnverifiedCommit);Assert.True(vm.NeedsReload);
        Assert.Null(vm.Prepared);Assert.Null(vm.Receipt);Assert.NotEmpty(vm.Error);
        Assert.False(vm.CanConfirm);Assert.False(vm.CanEdit);
        Assert.True(vm.Close());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AttendanceClock_snapshot_change_after_dispatch_retains_visible_uncertainty(bool lostReply)
    {
        var backend=new Probe();var vm=new NativeAttendanceClockReview();
        var original=Data(Actor);var current=original;
        Assert.True(vm.Open(backend,Actor,original,()=>Actor,()=>current,NativeAttendanceClockKind.Due));
        vm.Time="07:30";vm.Preview();Assert.True(vm.CanConfirm);
        var pending=new TaskCompletionSource<NativeAttendanceSettingsState>(TaskCreationOptions.RunContinuationsAsynchronously);
        backend.Pending=pending.Task;
        var task=vm.ConfirmAsync();
        Assert.Equal(1,backend.Writes);
        current=original with {Theme="dark"};
        if(lostReply)pending.SetException(new System.IO.IOException("Lost response"));
        else pending.SetResult(new("07:30","20:00",null,null,false));
        await task;
        Assert.True(vm.HasUnverifiedCommit);Assert.NotEmpty(vm.Error);
        Assert.Null(vm.Receipt);Assert.False(vm.CanClose);Assert.False(vm.CanConfirm);
        Assert.False(vm.IsBusy);
        await vm.ConfirmAsync();Assert.Equal(1,backend.Writes);
    }

    private sealed class Probe:INativeAttendanceClockBackend
    {
        public int Writes; public bool Forged; public NativeAttendanceClockIntent? Last;
        public Task<NativeAttendanceSettingsState>? Pending;
        public Task<NativeAttendanceSettingsState> SaveAttendanceClockAsync(NativeIdentity actor,NativeAttendanceClockIntent intent,CancellationToken ct=default)
        {
            Writes++;Last=intent;
            return Pending??Task.FromResult(Forged?intent.Before:intent.Kind==NativeAttendanceClockKind.Due?
                intent.Before with{DueTime=intent.Time}:intent.Before with{LockTime=intent.Time});
        }
    }
}
