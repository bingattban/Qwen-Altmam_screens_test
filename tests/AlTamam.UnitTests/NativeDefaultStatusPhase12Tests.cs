using AlTamam.Domain.Enums;
using AlTamam.NativePresentation;
using Xunit;

namespace AlTamam.UnitTests;

public sealed class NativeDefaultStatusPhase12Tests
{
    private static readonly NativeIdentity Actor=new("USR-1","owner",UserRole.GeneralAdministration,"NONCE-A");
    private static NativeSettingsOverview Data(NativeIdentity actor)=>new(actor.Username,actor.Role,@"E:\AlTamam",true,"16:00",true,3,null,"","light")
    {
        AttendanceSettings=new("08:00","20:00",null,null,false),
        DefaultStatusChoices=new NativeDefaultStatusChoice[]{new("STS-PRESENT","موجود"),new("STS-ABSENT","غياب")}
    };
    [Fact]
    public async Task Only_canonical_eligible_choice_can_be_reviewed_and_saved_once()
    {
        var data=Data(Actor);var backend=new Probe();var vm=new NativeDefaultStatusReview();
        Assert.True(vm.Open(backend,Actor,data,()=>Actor,()=>data));
        vm.Selected=new("STS-LEAVE","إجازة");vm.Preview();Assert.False(vm.CanConfirm);
        vm.Selected=new("STS-PRESENT","موجود");vm.Preview();Assert.False(vm.CanConfirm);
        vm.Selected=vm.Choices[0];vm.Preview();Assert.True(vm.CanConfirm);
        vm.Selected=vm.Choices[1];Assert.False(vm.CanConfirm);
        vm.Preview();await vm.ConfirmAsync();Assert.NotNull(vm.Receipt);
        Assert.Equal("STS-ABSENT",vm.Receipt!.DefaultStatusId);
        await vm.ConfirmAsync();Assert.Equal(1,backend.Writes);Assert.True(vm.Close());
    }
    [Fact]
    public async Task Replaced_session_and_unverified_receipt_cannot_repeat_write()
    {
        var data=Data(Actor);var backend=new Probe{Forged=true};var vm=new NativeDefaultStatusReview();
        NativeIdentity? live=Actor;
        Assert.True(vm.Open(backend,Actor,data,()=>live,()=>data));
        vm.Selected=vm.Choices[0];vm.Preview();live=Actor with{SessionNonce="NONCE-B"};
        await vm.ConfirmAsync();Assert.Equal(0,backend.Writes);Assert.Empty(vm.Choices);vm.ForceClear();
        live=Actor;Assert.True(vm.Open(backend,Actor,data,()=>live,()=>data));
        vm.Selected=vm.Choices[0];vm.Preview();await vm.ConfirmAsync();
        Assert.True(vm.HasUnverifiedCommit);Assert.False(vm.CanClose);Assert.Null(vm.Receipt);
        await vm.ConfirmAsync();Assert.Equal(1,backend.Writes);vm.ForceClear();
    }
    [Fact]
    public void Snapshot_rejects_supervisor_bounded_and_duplicate_choices()
    {
        var data=Data(Actor);Assert.True(data.Matches(Actor));
        Assert.False((data with{DefaultStatusChoices=new NativeDefaultStatusChoice[]{new("STS-PERMISSION","إذن")}}).Matches(Actor));
        Assert.False((data with{DefaultStatusChoices=new[]{data.DefaultStatusChoices[0],data.DefaultStatusChoices[0]}}).Matches(Actor));
        var sv=Actor with{Role=UserRole.Supervisor};
        Assert.False(Data(sv).Matches(sv));
    }
    [Theory]
    [InlineData("clear")]
    [InlineData("session")]
    [InlineData("cancel")]
    [InlineData("snapshot")]
    public async Task DefaultStatus_never_dispatches_after_observer_invalidates_review(string change)
    {
        var backend=new Probe();var vm=new NativeDefaultStatusReview();
        var original=Data(Actor);var current=original;
        NativeIdentity? live=Actor;
        using var cancellation=new CancellationTokenSource();
        Assert.True(vm.Open(backend,Actor,original,()=>live,()=>current));
        vm.Selected=vm.Choices[0];vm.Preview();Assert.True(vm.CanConfirm);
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
    public async Task DefaultStatus_observer_failure_before_dispatch_requires_reload_without_uncertainty()
    {
        var backend=new Probe();var vm=new NativeDefaultStatusReview();var original=Data(Actor);
        Assert.True(vm.Open(backend,Actor,original,()=>Actor,()=>original));
        vm.Selected=vm.Choices[0];vm.Preview();Assert.True(vm.CanConfirm);
        vm.PropertyChanged+=(_,_)=>
        {
            if(vm.IsBusy)throw new NativeDefaultStatusRejectedException();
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
    public async Task DefaultStatus_snapshot_change_after_dispatch_retains_visible_uncertainty(bool lostReply)
    {
        var backend=new Probe();var vm=new NativeDefaultStatusReview();
        var original=Data(Actor);var current=original;
        Assert.True(vm.Open(backend,Actor,original,()=>Actor,()=>current));
        vm.Selected=vm.Choices[0];vm.Preview();Assert.True(vm.CanConfirm);
        var pending=new TaskCompletionSource<NativeAttendanceSettingsState>(TaskCreationOptions.RunContinuationsAsynchronously);
        backend.Pending=pending.Task;
        var task=vm.ConfirmAsync();
        Assert.Equal(1,backend.Writes);
        current=original with {Theme="dark"};
        if(lostReply)pending.SetException(new System.IO.IOException("Lost response"));
        else pending.SetResult(new("08:00","20:00","STS-PRESENT","موجود",true));
        await task;
        Assert.True(vm.HasUnverifiedCommit);Assert.NotEmpty(vm.Error);
        Assert.Null(vm.Receipt);Assert.False(vm.CanClose);Assert.False(vm.CanConfirm);
        Assert.False(vm.IsBusy);
        await vm.ConfirmAsync();Assert.Equal(1,backend.Writes);
    }

    private sealed class Probe:INativeDefaultStatusBackend
    {
        public int Writes;public bool Forged;
        public Task<NativeAttendanceSettingsState>? Pending;
        public Task<NativeAttendanceSettingsState> SaveDefaultStatusAsync(NativeIdentity actor,NativeDefaultStatusIntent intent,CancellationToken ct=default)
        {
            Writes++;
            return Pending??Task.FromResult(Forged?intent.Before:intent.Before with
                {DefaultStatusId=intent.Choice.Id,DefaultStatusName=intent.Choice.Name,Configured=true});
        }
    }
}
