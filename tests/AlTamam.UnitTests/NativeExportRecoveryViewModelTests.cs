using AlTamam.Domain.Enums;
using AlTamam.NativePresentation;
using Xunit;

namespace AlTamam.UnitTests;

public sealed class NativeExportRecoveryViewModelTests
{
    private static readonly NativeIdentity Actor=new("U1","owner",UserRole.GeneralAdministration,"N1");
    private static NativeExportObservationRow Row()=>new(Guid.NewGuid().ToString("N"),"report.xlsx",NativeExportObservation.MatchingPublication);
    [Fact]
    public async Task Explicit_general_admin_read_is_frozen_and_never_adopts_files()
    {
        NativeIdentity current=Actor with{Role=UserRole.Supervisor};
        var rows=new List<NativeExportObservationRow>{Row()};
        var backend=new Probe{Result=new(rows,false)};
        var vm=new NativeExportRecoveryViewModel();
        vm.Attach(backend,()=>current,()=>true);
        await vm.RefreshAsync();
        Assert.False(vm.IsAvailable);
        Assert.Equal(0,backend.Calls);
        current=Actor;
        Assert.True(vm.IsAvailable);
        await vm.RefreshAsync();
        Assert.True(vm.HasResult);
        Assert.Single(vm.Rows);
        rows.Clear();
        Assert.Single(vm.Rows);
        current=Actor with{SessionNonce="N2"};
        Assert.Empty(vm.Rows);
        Assert.False(vm.HasResult);
    }

    [Fact]
    public async Task Pending_read_blocks_reviews_and_logout_discards_late_result()
    {
        var settings=new SettingsPageViewModel();
        var pending=new TaskCompletionSource<NativeExportObservationPage>(TaskCreationOptions.RunContinuationsAsynchronously);
        var backend=new Probe{Pending=pending.Task};
        settings.ExportRecovery.Attach(backend,()=>Actor,()=>!settings.IsReviewOpen);
        var task=settings.ExportRecovery.RefreshAsync();
        Assert.True(settings.IsReviewOpen);
        Assert.False(settings.ExportRecovery.CanRun);
        await settings.ExportRecovery.RefreshAsync();
        Assert.Equal(1,backend.Calls);
        settings.Clear();
        pending.SetResult(new(new[]{Row()},false));
        await task;
        Assert.False(settings.IsReviewOpen);
        Assert.Empty(settings.ExportRecovery.Rows);
    }

    [Fact]
    public async Task Unsafe_response_and_inconsistent_page_are_rejected()
    {
        var backend=new Probe{Result=new(new[]{Row() with{FileName=@"C:\private.xlsx"}},false)};
        var vm=new NativeExportRecoveryViewModel();
        vm.Attach(backend,()=>Actor,()=>true);
        await vm.RefreshAsync();
        Assert.False(vm.HasResult);
        Assert.NotEmpty(vm.Error);
        backend.Result=new(new[]{Row()},true);
        await vm.RefreshAsync();
        Assert.False(vm.HasResult);
        backend.Result=new(Enumerable.Range(0,50).Select(_=>Row()).ToArray(),true,50);
        await vm.RefreshAsync();
        Assert.Equal(50,vm.Rows.Count);
        Assert.Contains("50",vm.Status);
    }

    [Fact]
    public async Task Revocation_during_notification_prevents_dispatch()
    {
        NativeIdentity? current=Actor;
        var vm=new NativeExportRecoveryViewModel();
        var backend=new Probe();
        vm.Attach(backend,()=>current,()=>true);
        vm.PropertyChanged+=(_,_)=>{if(vm.IsBusy)current=null;};
        await vm.RefreshAsync();
        Assert.Equal(0,backend.Calls);
        Assert.False(vm.IsBusy);
        Assert.Empty(vm.Rows);
    }

    [Fact]
    public async Task Paging_uses_numeric_cursor_even_after_invalid_evidence_and_refresh_resets()
    {
        var malformed=new NativeExportObservationRow("","",NativeExportObservation.InvalidEvidence);
        var backend=new Probe{Result=new(Enumerable.Repeat(malformed,50).ToArray(),true,100)};
        var vm=new NativeExportRecoveryViewModel();
        vm.Attach(backend,()=>Actor,()=>true);
        await vm.RefreshAsync();
        Assert.Null(backend.LastCursor);
        Assert.True(vm.NextCommand.CanExecute(null));
        backend.Result=new(new[]{Row()},false);
        await vm.NextAsync();
        Assert.Equal(100L,backend.LastCursor);
        Assert.Single(vm.Rows);
        Assert.Contains("2",vm.Status);
        Assert.False(vm.NextCommand.CanExecute(null));
        await vm.RefreshAsync();
        Assert.Null(backend.LastCursor);
        Assert.Contains("1",vm.Status);
    }

    [Fact]
    public async Task Paging_rejects_nonadvancing_cursor_and_clears_on_session_change()
    {
        NativeIdentity current=Actor;
        var page=Enumerable.Range(0,50).Select(_=>Row()).ToArray();
        var backend=new Probe{Result=new(page,true,50)};
        var vm=new NativeExportRecoveryViewModel();
        vm.Attach(backend,()=>current,()=>true);
        await vm.RefreshAsync();
        await vm.NextAsync();
        Assert.False(vm.HasResult);
        Assert.NotEmpty(vm.Error);
        await vm.RefreshAsync();
        current=Actor with{SessionNonce="N2"};
        Assert.False(vm.NextCommand.CanExecute(null));
        await vm.NextAsync();
        Assert.Equal(3,backend.Calls);
        Assert.Empty(vm.Rows);
    }

    [Fact]
    public async Task Active_observation_is_not_a_recovery_approval_and_is_session_bound()
    {
        NativeIdentity current=Actor;
        var active=new NativeExportObservationRow(Guid.NewGuid().ToString("N"),"",NativeExportObservation.ActiveInThisProcess);
        var backend=new Probe{Result=new(new[]{active},false)};
        var vm=new NativeExportRecoveryViewModel();
        vm.Attach(backend,()=>current,()=>true);
        await vm.RefreshAsync();
        var result=Assert.Single(vm.Rows);
        Assert.Equal(NativeExportObservation.ActiveInThisProcess,result.Observation);
        Assert.Contains("نشاط مؤكد",result.Label);
        Assert.Empty(result.FileName);
        current=Actor with{SessionNonce="N2"};
        Assert.Empty(vm.Rows);
        Assert.False(vm.HasResult);
    }

    private sealed class Probe:INativeExportRecoveryReader
    {
        public int Calls;
        public NativeExportObservationPage Result=new(Array.Empty<NativeExportObservationRow>(),false);
        public Task<NativeExportObservationPage>? Pending;
        public long? LastCursor;
        public Task<NativeExportObservationPage> ReadExportRecoveryAsync(NativeIdentity actor,CancellationToken ct=default,long? afterRowId=null)
        {Calls++;LastCursor=afterRowId;return Pending??Task.FromResult(Result);}
    }
}
