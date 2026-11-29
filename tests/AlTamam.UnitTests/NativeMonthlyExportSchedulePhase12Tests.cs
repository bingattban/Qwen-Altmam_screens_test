using AlTamam.Domain.Enums;
using AlTamam.NativePresentation;
using Xunit;

namespace AlTamam.UnitTests;

public sealed class NativeMonthlyExportSchedulePhase12Tests
{
    private static readonly NativeIdentity Actor=new("USR-1","owner",UserRole.GeneralAdministration,"NONCE-A");
    private static readonly string Folder=System.IO.Path.GetFullPath(System.IO.Path.Combine(System.IO.Path.GetTempPath(),"altamam-export-test"));
    private static NativeSettingsOverview Data(NativeIdentity actor)=>new(actor.Username,actor.Role,Folder,true,"16:00",true,3,null,"","light")
        {MonthlyExport=new(false,"21:00","","","")};
    [Fact]
    public async Task Explicit_review_required_and_edit_invalidates_prepared_intent()
    {
        var backend=new Probe();var vm=new NativeMonthlyExportScheduleReview();var snapshot=Data(Actor);
        Assert.True(vm.Open(backend,Actor,snapshot,()=>Actor,()=>snapshot));
        vm.Enabled=true;vm.Directory=Folder;vm.Preview();Assert.True(vm.CanConfirm);
        vm.Time="24:00";Assert.False(vm.CanConfirm);vm.Preview();Assert.False(vm.CanConfirm);
        vm.Time="22:00";vm.Preview();Assert.True(vm.CanConfirm);
        await vm.ConfirmAsync();Assert.Equal(1,backend.Writes);Assert.NotNull(vm.Receipt);
        await vm.ConfirmAsync();Assert.Equal(1,backend.Writes);Assert.True(vm.Close());
    }
    [Fact]
    public async Task Supervisor_and_replaced_session_cannot_write_or_read_receipt()
    {
        var backend=new Probe();var vm=new NativeMonthlyExportScheduleReview();var supervisor=Actor with{Role=UserRole.Supervisor};
        var denied=Data(supervisor);
        Assert.False(vm.Open(backend,supervisor,denied,()=>supervisor,()=>denied));
        NativeIdentity? live=Actor;var snapshot=Data(Actor);
        Assert.True(vm.Open(backend,Actor,snapshot,()=>live,()=>snapshot));
        vm.Enabled=true;vm.Directory=Folder;vm.Preview();Assert.True(vm.CanConfirm);
        live=Actor with{SessionNonce="NONCE-B"};await vm.ConfirmAsync();
        Assert.Equal(0,backend.Writes);Assert.Null(vm.Prepared);Assert.Null(vm.Receipt);
        vm.ForceClear();
    }
    [Fact]
    public async Task Unverified_receipt_blocks_repeat_and_success_message()
    {
        var backend=new Probe{Forged=true};var vm=new NativeMonthlyExportScheduleReview();var snapshot=Data(Actor);
        Assert.True(vm.Open(backend,Actor,snapshot,()=>Actor,()=>snapshot));
        vm.Enabled=true;vm.Directory=Folder;vm.Preview();await vm.ConfirmAsync();
        Assert.True(vm.HasUnverifiedCommit);Assert.Empty(vm.CompletionMessage);Assert.False(vm.CanClose);
        await vm.ConfirmAsync();Assert.Equal(1,backend.Writes);vm.ForceClear();
    }
    [Theory]
    [InlineData("clear")]
    [InlineData("session")]
    [InlineData("cancel")]
    [InlineData("snapshot")]
    public async Task MonthlyExportSchedule_never_dispatches_after_observer_invalidates_review(string change)
    {
        var backend=new Probe();var vm=new NativeMonthlyExportScheduleReview();
        var original=Data(Actor);var current=original;
        NativeIdentity? live=Actor;
        using var cancellation=new CancellationTokenSource();
        Assert.True(vm.Open(backend,Actor,original,()=>live,()=>current));
        vm.Enabled=true;vm.Directory=Folder;vm.Preview();Assert.True(vm.CanConfirm);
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

    [Theory]
    [InlineData("reopen")]
    [InlineData("session")]
    [InlineData("edit")]
    [InlineData("time")]
    [InlineData("enabled")]
    [InlineData("roundtrip")]
    [InlineData("preview")]
    [InlineData("valid")]
    public void Monthly_folder_picker_rejects_stale_review_and_is_single_use(string change)
    {
        var vm=new NativeMonthlyExportScheduleReview();var backend=new Probe();
        var snapshot=Data(Actor);NativeIdentity? live=Actor;
        Assert.True(vm.Open(backend,Actor,snapshot,()=>live,()=>snapshot));
        vm.Enabled=true;vm.Directory=Folder;
        var apply=vm.CaptureDirectorySelection();Assert.NotNull(apply);
        if(change=="reopen"){Assert.True(vm.Close());Assert.True(vm.Open(backend,Actor,snapshot,()=>live,()=>snapshot));}
        else if(change=="session")live=Actor with{SessionNonce="NONCE-B"};
        else if(change=="edit")vm.Directory=System.IO.Path.Combine(Folder,"changed");
        else if(change=="time")vm.Time="22:00";
        else if(change=="enabled")vm.Enabled=false;
        else if(change=="roundtrip"){vm.Time="22:00";vm.Time="21:00";}
        else if(change=="preview")vm.Preview();
        string selected=System.IO.Path.Combine(Folder,"selected");
        Assert.Equal(change=="valid",apply!(selected));
        Assert.Equal(change=="valid",vm.Directory==selected);
        Assert.False(apply(selected));Assert.Equal(0,backend.Writes);
    }

    [Theory]
    [InlineData("legacy-relative")]
    [InlineData(@"Z:\Disconnected")]
    public async Task Monthly_schedule_can_disable_with_unchanged_unavailable_saved_directory(string directory)
    {
        var before=new NativeAutomaticMonthlyExcelState(true,"21:00",directory,"2026-11-25","");
        var snapshot=Data(Actor) with {MonthlyExport=before};
        var backend=new Probe();var vm=new NativeMonthlyExportScheduleReview();
        Assert.True(vm.Open(backend,Actor,snapshot,()=>Actor,()=>snapshot));
        vm.Enabled=false;vm.Directory="new-relative";vm.Preview();
        Assert.False(vm.CanConfirm);
        vm.Directory=directory;vm.Preview();
        Assert.True(vm.CanConfirm);
        Assert.Contains("دون حذف",vm.Prepared!.EffectLabel);
        await vm.ConfirmAsync();
        Assert.Equal(1,backend.Writes);Assert.NotNull(vm.Receipt);
        Assert.False(vm.Receipt!.Enabled);Assert.Equal(directory,vm.Receipt.Directory);
        Assert.True(vm.Close());
        var disabled=snapshot with {MonthlyExport=before with {Enabled=false}};
        Assert.True(vm.Open(backend,Actor,disabled,()=>Actor,()=>disabled));
        vm.Enabled=true;vm.Directory="new-relative";vm.Preview();
        Assert.False(vm.CanConfirm);
    }

    [Fact]
    public async Task MonthlyExportSchedule_observer_failure_before_dispatch_requires_reload_without_uncertainty()
    {
        var backend=new Probe();var vm=new NativeMonthlyExportScheduleReview();var original=Data(Actor);
        Assert.True(vm.Open(backend,Actor,original,()=>Actor,()=>original));
        vm.Enabled=true;vm.Directory=Folder;vm.Preview();Assert.True(vm.CanConfirm);
        vm.PropertyChanged+=(_,_)=>
        {
            if(vm.IsBusy)throw new NativeMonthlyExportScheduleRejectedException();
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
    public async Task MonthlyExportSchedule_snapshot_change_after_dispatch_retains_visible_uncertainty(bool lostReply)
    {
        var backend=new Probe();var vm=new NativeMonthlyExportScheduleReview();
        var original=Data(Actor);var current=original;
        Assert.True(vm.Open(backend,Actor,original,()=>Actor,()=>current));
        vm.Enabled=true;vm.Directory=Folder;vm.Preview();Assert.True(vm.CanConfirm);
        var pending=new TaskCompletionSource<NativeAutomaticMonthlyExcelState>(TaskCreationOptions.RunContinuationsAsynchronously);
        backend.Pending=pending.Task;
        var task=vm.ConfirmAsync();
        Assert.Equal(1,backend.Writes);
        current=original with {Theme="dark"};
        if(lostReply)pending.SetException(new System.IO.IOException("Lost response"));
        else pending.SetResult(new(true,"21:00",Folder,"",""));
        await task;
        Assert.True(vm.HasUnverifiedCommit);Assert.NotEmpty(vm.Error);
        Assert.Null(vm.Receipt);Assert.False(vm.CanClose);Assert.False(vm.CanConfirm);
        Assert.False(vm.IsBusy);
        await vm.ConfirmAsync();Assert.Equal(1,backend.Writes);
    }

    private sealed class Probe:INativeMonthlyExportScheduleBackend
    {
        public int Writes;public bool Forged;
        public Task<NativeAutomaticMonthlyExcelState>? Pending;
        public Task<NativeAutomaticMonthlyExcelState> SaveMonthlyExportScheduleAsync(NativeIdentity actor,
            NativeMonthlyExportScheduleIntent intent,CancellationToken ct=default)
        {
            Writes++;
            return Pending??Task.FromResult(new NativeAutomaticMonthlyExcelState(intent.Enabled,Forged?"00:00":intent.Time,intent.Directory,"",""));
        }
    }
}
