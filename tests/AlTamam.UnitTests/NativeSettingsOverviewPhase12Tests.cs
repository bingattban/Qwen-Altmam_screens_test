using AlTamam.Domain.Enums;
using AlTamam.NativePresentation;
using Xunit;

namespace AlTamam.UnitTests;

public sealed class NativeSettingsOverviewPhase12Tests
{
    private static readonly NativeIdentity Actor=new("USR-1","owner",UserRole.GeneralAdministration,"NONCE-A");
    private static NativeSettingsOverview Data(NativeIdentity actor)=>new(actor.Username,actor.Role,
        @"E:\AlTamam",true,"16:00",true,3,"2026-11-25","","light")
        {MonthlyExport=new(false,"21:00","","",""),AttendanceSettings=actor.Role==UserRole.Supervisor?null:new("08:00","20:00",null,null,false)};
    [Fact]
    public void Overview_validates_identity_schedule_and_retention_without_claiming_scheduler_running()
    {
        var data=Data(Actor);
        Assert.True(data.Matches(Actor));
        Assert.False((data with { Username="other" }).Matches(Actor));
        Assert.False((data with { Role=UserRole.Supervisor }).Matches(Actor));
        Assert.False((data with { BackupTime="25:00" }).Matches(Actor));
        Assert.False((data with { RetentionCount=1 }).Matches(Actor));
        Assert.False((data with { LastBackupDate="2026-02-30" }).Matches(Actor));
        Assert.False((data with { Theme="unknown" }).Matches(Actor));
        Assert.True((data with { DirectoryAvailable=false,LastBackupDate=null }).Matches(Actor));
    }

    [Fact]
    public void Monthly_export_saved_state_validates_time_directory_and_last_success_without_claiming_execution()
    {
        var disabled=new NativeAutomaticMonthlyExcelState(false,"21:00","","","");
        Assert.True(disabled.IsValid);
        Assert.False(disabled.Enabled);
        Assert.NotEmpty(disabled.LastSuccessLabel);
        var configured=disabled with{Enabled=true,Directory=@"Z:\Disconnected",LastSuccessDate="2026-11-25",LastFailure="تعذر الوصول إلى المجلد"};
        Assert.True(configured.IsValid);
        Assert.Equal("2026-11-25",configured.LastSuccessLabel);
        Assert.True((Data(Actor) with{MonthlyExport=configured}).Matches(Actor));
        Assert.False((Data(Actor) with{MonthlyExport=configured with{Directory=""}}).Matches(Actor));
        Assert.False((configured with{ExportTime="24:00"}).IsValid);
        Assert.False((configured with{Directory="bad\npath"}).IsValid);
        Assert.False((configured with{LastSuccessDate="2026-02-30"}).IsValid);
    }

    [Fact]
    public async Task Monthly_export_overview_rejects_invalid_evidence_and_never_shows_replaced_session_state()
    {
        NativeIdentity? actor=Actor;
        var reader=new Reader{InvalidMonthly=true};
        var vm=new NativeSettingsOverviewViewModel();
        vm.Attach(reader,()=>actor);
        await vm.RefreshAsync();
        Assert.Null(vm.Snapshot);Assert.NotEmpty(vm.Error);
        reader.InvalidMonthly=false;
        await vm.RefreshAsync();
        Assert.True(vm.Snapshot?.HasMonthlyExport==true);
        Assert.Equal("21:00",vm.Snapshot?.MonthlyExport?.ExportTime);
        actor=Actor with{SessionNonce="NONCE-B"};
        Assert.Null(vm.Snapshot);
    }

    [Fact]
    public void Attendance_policy_evidence_validates_clocks_and_configured_status_without_inventing_a_default()
    {
        var empty=new NativeAttendanceSettingsState("08:00","20:00",null,null,false);
        Assert.True(empty.IsValid);
        Assert.Equal("لم تحدد حالة افتراضية",empty.DefaultLabel);
        var active=empty with{DefaultStatusId="STS-PRESENT",DefaultStatusName="موجود",Configured=true};
        Assert.True(active.IsValid);
        Assert.Equal("موجود",active.DefaultLabel);
        Assert.True((Data(Actor) with{AttendanceSettings=active}).Matches(Actor));
        var retired=active with{Configured=false};
        Assert.True(retired.IsValid);
        Assert.NotEqual(active.DefaultLabel,retired.DefaultLabel);
        Assert.False((active with{DueTime="24:00"}).IsValid);
        Assert.False((active with{LockTime="8:00"}).IsValid);
        Assert.False((active with{DefaultStatusId="STS-LEAVE"}).IsValid);
        Assert.False((active with{DefaultStatusId="STS-PERMISSION"}).IsValid);
        Assert.False((active with{DefaultStatusName=null}).IsValid);
        Assert.False((empty with{Configured=true}).IsValid);
        var supervisor=Actor with{Role=UserRole.Supervisor};
        Assert.False((Data(supervisor) with{AttendanceSettings=active}).Matches(supervisor));
    }

    [Fact]
    public async Task Attendance_policy_read_is_session_bound_and_rejects_malformed_evidence()
    {
        NativeIdentity? actor=Actor;
        var reader=new Reader{InvalidAttendance=true};
        var vm=new NativeSettingsOverviewViewModel();
        vm.Attach(reader,()=>actor);
        await vm.RefreshAsync();
        Assert.Null(vm.Snapshot);Assert.NotEmpty(vm.Error);
        reader.InvalidAttendance=false;
        await vm.RefreshAsync();
        Assert.True(vm.Snapshot?.HasAttendanceSettings==true);
        Assert.Equal("20:00",vm.Snapshot?.AttendanceSettings?.LockTime);
        actor=Actor with{SessionNonce="NONCE-B"};
        Assert.Null(vm.Snapshot);
    }

    [Theory]
    [InlineData(UserRole.GeneralAdministration)]
    [InlineData(UserRole.OrdinaryAdministration)]
    [InlineData(UserRole.Supervisor)]
    public async Task Overview_reads_all_authorized_roles_and_clears_on_exit(UserRole role)
    {
        var actor=Actor with { Role=role };
        var reader=new Reader();
        var vm=new NativeSettingsOverviewViewModel();
        vm.Attach(reader,()=>actor);
        await vm.RefreshAsync();
        Assert.Equal(1,reader.Reads);
        Assert.Equal(Data(actor),vm.Snapshot);
        vm.Clear();
        Assert.Null(vm.Snapshot);
        Assert.False(vm.IsLoading);
    }

    [Fact]
    public async Task Overview_denies_missing_session_and_rejects_wrong_identity()
    {
        NativeIdentity? actor=null;
        var reader=new Reader();
        var vm=new NativeSettingsOverviewViewModel();
        vm.Attach(reader,()=>actor);
        await vm.RefreshAsync();
        Assert.Equal(0,reader.Reads);
        actor=Actor; reader.Forged=true;
        await vm.RefreshAsync();
        Assert.Null(vm.Snapshot);
        Assert.NotEmpty(vm.Error);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Overview_discards_late_result_after_navigation_or_session_change(bool changeSession)
    {
        NativeIdentity? actor=Actor;
        var reader=new Reader();
        var vm=new NativeSettingsOverviewViewModel();
        vm.Attach(reader,()=>actor);
        var pending=new TaskCompletionSource<NativeSettingsOverview>(TaskCreationOptions.RunContinuationsAsynchronously);
        reader.Pending=pending.Task;
        var task=vm.RefreshAsync();
        Assert.True(vm.IsLoading);
        if(changeSession) actor=Actor with { SessionNonce="NONCE-B" }; else vm.Clear();
        pending.SetResult(Data(Actor));
        await task;
        Assert.Null(vm.Snapshot);
        Assert.False(vm.IsLoading);
    }

    [Fact]
    public async Task Overview_rejects_overlapping_refresh_and_preserves_snapshot_during_diagnostics()
    {
        var settings=new SettingsPageViewModel();
        var reader=new Reader();
        settings.Overview.Attach(reader,()=>Actor,()=>!settings.IsReviewOpen);
        settings.Diagnostics.Attach(new DiagnosticProbe(),()=>Actor,()=>!settings.IsReviewOpen && !settings.Overview.IsLoading);
        var pending=new TaskCompletionSource<NativeSettingsOverview>(TaskCreationOptions.RunContinuationsAsynchronously);
        reader.Pending=pending.Task;
        var first=settings.Overview.RefreshAsync();
        Assert.True(settings.Overview.IsLoading);
        Assert.False(settings.Diagnostics.CanRun);
        await settings.Overview.RefreshAsync();
        Assert.Equal(1,reader.Reads);
        pending.SetResult(Data(Actor));await first;
        var snapshot=settings.Overview.Snapshot;
        Assert.NotNull(snapshot);
        var diagnostics=new TaskCompletionSource<NativeProgramInformation>(TaskCreationOptions.RunContinuationsAsynchronously);
        // Use a separate settings instance to preserve the one-time backend attachment contract.
        var second=new SettingsPageViewModel();
        var secondReader=new Reader();
        second.Overview.Attach(secondReader,()=>Actor,()=>!second.IsReviewOpen);
        second.Diagnostics.Attach(new DiagnosticProbe{Pending=diagnostics.Task},()=>Actor,()=>!second.IsReviewOpen && !second.Overview.IsLoading);
        await second.Overview.RefreshAsync();
        var original=second.Overview.Snapshot;
        var read=second.Diagnostics.RefreshAsync();
        Assert.True(second.IsReviewOpen);
        Assert.False(second.Overview.RefreshCommand.CanExecute(null));
        await second.Overview.RefreshAsync();
        Assert.Same(original,second.Overview.Snapshot);
        Assert.Equal(1,secondReader.Reads);
        diagnostics.SetResult(new("0.0.403-ci","X86","10.0.0",true,12));await read;
        Assert.False(second.IsReviewOpen);
        await second.Overview.RefreshAsync();
        Assert.Equal(2,secondReader.Reads);
    }

    [Fact]
    public async Task Overview_publishes_loading_before_observers_can_reenter_or_open_review()
    {
        var settings=new SettingsPageViewModel();
        var reader=new Reader();
        settings.Overview.Attach(reader,()=>Actor,()=>!settings.IsReviewOpen);
        settings.Diagnostics.Attach(new DiagnosticProbe(),()=>Actor,
            ()=>!settings.IsReviewOpen && !settings.Overview.IsLoading);
        var pending=new TaskCompletionSource<NativeSettingsOverview>(TaskCreationOptions.RunContinuationsAsynchronously);
        reader.Pending=pending.Task;
        Task? duplicate=null;
        bool observed=false;
        bool loadingAtNotification=false;
        bool diagnosticsAtNotification=true;
        settings.Overview.PropertyChanged+=(_,_)=>{
            if(observed)return;
            observed=true;
            loadingAtNotification=settings.Overview.IsLoading;
            diagnosticsAtNotification=settings.Diagnostics.CanRun;
            duplicate=settings.Overview.RefreshAsync();
        };
        var first=settings.Overview.RefreshAsync();
        Assert.True(observed);
        Assert.True(loadingAtNotification);
        Assert.False(diagnosticsAtNotification);
        Assert.NotNull(duplicate);
        Assert.True(duplicate!.IsCompletedSuccessfully);
        Assert.Equal(1,reader.Reads);
        pending.SetResult(Data(Actor));
        await first;
        await duplicate;
        Assert.Equal(Data(Actor),settings.Overview.Snapshot);
        Assert.False(settings.Overview.IsLoading);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Overview_rechecks_session_and_generation_after_loading_notification(bool revokeSession)
    {
        NativeIdentity? actor=Actor;
        var reader=new Reader();
        var vm=new NativeSettingsOverviewViewModel();
        vm.Attach(reader,()=>actor);
        bool interrupted=false;
        vm.PropertyChanged+=(_,_)=>{
            if(interrupted || !vm.IsLoading)return;
            interrupted=true;
            if(revokeSession)actor=null;
            else vm.Clear();
        };
        await vm.RefreshAsync();
        Assert.True(interrupted);
        Assert.Equal(0,reader.Reads);
        Assert.Null(vm.Snapshot);
        Assert.False(vm.IsLoading);
        actor=Actor;
        await vm.RefreshAsync();
        Assert.Equal(1,reader.Reads);
        Assert.Equal(Data(Actor),vm.Snapshot);
    }

    [Theory]
    [InlineData(false,"clear")]
    [InlineData(false,"session")]
    [InlineData(false,"refresh")]
    [InlineData(false,"valid")]
    [InlineData(true,"clear")]
    [InlineData(true,"session")]
    [InlineData(true,"refresh")]
    [InlineData(true,"valid")]
    public async Task Settings_picker_result_is_single_use_and_bound_to_original_session_and_snapshot(bool inspection,string change)
    {
        var settings=new SettingsPageViewModel();
        NativeIdentity? actor=Actor;
        var reader=new Reader();
        var backend=new PickerProbe();
        settings.Overview.Attach(reader,()=>actor);
        settings.AttachManualBackup(backend,()=>actor);
        settings.AttachBackupInspection(backend,()=>actor);
        await settings.Overview.RefreshAsync();
        var apply=inspection?settings.CaptureInspectionSelection():settings.CaptureBackupFolderSelection();
        Assert.NotNull(apply);
        if(change=="clear"){settings.Clear();await settings.Overview.RefreshAsync();}
        else if(change=="session"){actor=Actor with{SessionNonce="NONCE-B"};await settings.Overview.RefreshAsync();}
        else if(change=="refresh")await settings.Overview.RefreshAsync();
        string directory=System.IO.Path.GetTempPath();
        string selection=inspection?System.IO.Path.Combine(directory,"test.dbbackup"):directory;
        bool valid=change=="valid";
        Assert.Equal(valid,apply!(selection));
        Assert.Equal(valid,inspection?settings.Inspection.IsOpen:settings.Backup.IsOpen);
        if(valid){if(inspection)settings.Inspection.Close();else settings.Backup.Close();}
        Assert.False(apply(selection));
    }

    [Fact]
    public async Task Unavailable_output_directory_blocks_manual_backup_but_allows_explicit_recovery()
    {
        var settings=new SettingsPageViewModel();
        var reader=new Reader{Pending=Task.FromResult(Data(Actor) with {DirectoryAvailable=false})};
        settings.Overview.Attach(reader,()=>Actor);
        settings.AttachManualBackup(new PickerProbe(),()=>Actor);
        await settings.Overview.RefreshAsync();
        Assert.NotEmpty(settings.Overview.Snapshot!.DirectoryRecoveryNotice);
        Assert.Empty(Data(Actor).DirectoryRecoveryNotice);
        Assert.False(settings.OpenManualBackupCommand.CanExecute(null));
        var apply=settings.CaptureBackupFolderSelection();Assert.NotNull(apply);
        Assert.True(apply!(System.IO.Path.GetTempPath()));
        Assert.True(settings.Backup.IsFolderChange);
        Assert.Null(settings.Backup.Receipt);
    }

    [Theory]
    [InlineData("backup",false)]
    [InlineData("schedule",false)]
    [InlineData("monthly",false)]
    [InlineData("clock",false)]
    [InlineData("default",false)]
    [InlineData("backup",true)]
    [InlineData("schedule",true)]
    [InlineData("monthly",true)]
    [InlineData("clock",true)]
    [InlineData("default",true)]
    public async Task Closing_saved_settings_review_revokes_old_snapshot_before_observers_and_refreshes(string kind,bool cancel)
    {
        var page=new SettingsPageViewModel();
        var initial=Data(Actor) with {DefaultStatusChoices=new NativeDefaultStatusChoice[]{new("STS-PRESENT","موجود")}};
        var reader=new Reader{Pending=Task.FromResult(initial)};
        var backend=new CloseProbe();
        page.Overview.Attach(reader,()=>Actor,()=>!page.IsReviewOpen);
        page.Diagnostics.Attach(new DiagnosticProbe(),()=>Actor,()=>!page.IsReviewOpen && !page.Overview.IsLoading);
        page.AttachManualBackup(backend,()=>Actor);
        page.AttachBackupSchedule(backend,()=>Actor);
        page.AttachMonthlyExportSchedule(backend,()=>Actor);
        page.AttachAttendanceClock(backend,()=>Actor);
        page.AttachDefaultStatus(backend,()=>Actor);
        await page.Overview.RefreshAsync();
        Func<bool> isOpen;Func<CancellationToken,Task> close;
        switch(kind)
        {
            case "backup":
                Assert.True(page.OpenBackupReview(System.IO.Path.GetTempPath()));
                await page.Backup.ConfirmAsync();Assert.NotNull(page.Backup.SavedDirectory);
                isOpen=()=>page.Backup.IsOpen;close=page.CloseBackupAsync;break;
            case "schedule":
                page.OpenSchedule();page.Schedule.Time="17:00";page.Schedule.Preview();
                await page.Schedule.ConfirmAsync();Assert.NotNull(page.Schedule.Receipt);
                isOpen=()=>page.Schedule.IsOpen;close=page.CloseScheduleAsync;break;
            case "monthly":
                page.OpenMonthlyExport();page.MonthlyExportSchedule.Enabled=true;
                page.MonthlyExportSchedule.Directory=System.IO.Path.GetTempPath();
                page.MonthlyExportSchedule.Preview();await page.MonthlyExportSchedule.ConfirmAsync();
                Assert.NotNull(page.MonthlyExportSchedule.Receipt);
                isOpen=()=>page.MonthlyExportSchedule.IsOpen;close=page.CloseMonthlyExportAsync;break;
            case "clock":
                page.OpenClock(NativeAttendanceClockKind.Due);page.AttendanceClock.Time="07:30";
                page.AttendanceClock.Preview();await page.AttendanceClock.ConfirmAsync();
                Assert.NotNull(page.AttendanceClock.Receipt);
                isOpen=()=>page.AttendanceClock.IsOpen;close=page.CloseClockAsync;break;
            default:
                page.OpenDefaultStatus();page.DefaultStatus.Selected=page.DefaultStatus.Choices[0];
                page.DefaultStatus.Preview();await page.DefaultStatus.ConfirmAsync();
                Assert.NotNull(page.DefaultStatus.Receipt);
                isOpen=()=>page.DefaultStatus.IsOpen;close=page.CloseDefaultStatusAsync;break;
        }
        Assert.True(isOpen());
        bool observed=false,gate=false,stale=false,competing=false;
        page.Overview.PropertyChanged+=(_,_)=>
        {
            if(observed || isOpen() || page.Overview.IsLoading)return;
            observed=true;gate=page.IsReviewOpen;stale=page.Overview.Snapshot is not null;
            competing=page.CanOpenBackup || page.CanOpenInspection || page.Diagnostics.CanRun;
            page.OpenBackupReview();
        };
        var pending=new TaskCompletionSource<NativeSettingsOverview>(TaskCreationOptions.RunContinuationsAsynchronously);
        reader.Pending=pending.Task;
        using var ct=new CancellationTokenSource();
        if(cancel)ct.Cancel();
        var closing=close(ct.Token);
        Assert.True(observed);Assert.True(gate);Assert.False(stale);Assert.False(competing);
        Assert.False(page.Backup.IsOpen);Assert.Null(page.Overview.Snapshot);
        if(!cancel)
        {
            Assert.True(page.Overview.IsLoading);Assert.Equal(2,reader.Reads);
            pending.SetResult(initial with {BackupTime="17:00"});
        }
        await closing;
        Assert.False(page.IsReviewOpen);Assert.False(page.Overview.IsLoading);
        if(cancel){Assert.Null(page.Overview.Snapshot);Assert.Equal(1,reader.Reads);Assert.False(page.CanOpenBackup);}
        else Assert.Equal("17:00",page.Overview.Snapshot!.BackupTime);
    }

    private sealed class CloseProbe:INativeManualBackupBackend,INativeBackupScheduleBackend,
        INativeMonthlyExportScheduleBackend,INativeAttendanceClockBackend,INativeDefaultStatusBackend
    {
        public Task<NativeManualBackupReceipt> CreateManualBackupAsync(NativeIdentity actor,string directory,CancellationToken ct=default)=>throw new InvalidOperationException("No backup expected");
        public Task<string> SaveBackupDirectoryAsync(NativeIdentity actor,string directory,CancellationToken ct=default)=>Task.FromResult(directory);
        public Task<NativeBackupScheduleReceipt> SaveBackupScheduleAsync(NativeIdentity actor,NativeBackupScheduleIntent intent,CancellationToken ct=default)=>Task.FromResult(new NativeBackupScheduleReceipt(intent.Enabled,intent.Time,intent.RetentionCount));
        public Task<NativeAutomaticMonthlyExcelState> SaveMonthlyExportScheduleAsync(NativeIdentity actor,NativeMonthlyExportScheduleIntent intent,CancellationToken ct=default)=>Task.FromResult(new NativeAutomaticMonthlyExcelState(intent.Enabled,intent.Time,intent.Directory,"",""));
        public Task<NativeAttendanceSettingsState> SaveAttendanceClockAsync(NativeIdentity actor,NativeAttendanceClockIntent intent,CancellationToken ct=default)=>Task.FromResult(intent.Before with{DueTime=intent.Time});
        public Task<NativeAttendanceSettingsState> SaveDefaultStatusAsync(NativeIdentity actor,NativeDefaultStatusIntent intent,CancellationToken ct=default)=>Task.FromResult(intent.Before with{DefaultStatusId=intent.Choice.Id,DefaultStatusName=intent.Choice.Name,Configured=true});
    }

    [Theory]
    [InlineData(UserRole.GeneralAdministration)]
    [InlineData(UserRole.OrdinaryAdministration)]
    [InlineData(UserRole.Supervisor)]
    public async Task Typed_shared_folder_uses_same_explicit_review_without_writing(UserRole role)
    {
        var page=new SettingsPageViewModel();
        var actor=Actor with {Role=role};
        var reader=new Reader{Pending=Task.FromResult(Data(actor) with {DirectoryAvailable=false})};
        page.Overview.Attach(reader,()=>actor);
        page.AttachManualBackup(new PickerProbe(),()=>actor);
        await page.Overview.RefreshAsync();
        Assert.False(page.OpenManualBackupCommand.CanExecute(null));
        Assert.False(page.OpenTypedBackupFolderCommand.CanExecute(null));
        foreach(var invalid in new[]{"","relative","C:relative","bad\npath",new string('x',601)})
        {
            page.BackupFolderDraft=invalid;
            Assert.False(page.OpenTypedBackupFolderCommand.CanExecute(null));
            Assert.False(page.Backup.IsOpen);
        }
        string path=System.IO.Path.GetTempPath();
        page.BackupFolderDraft=path;
        Assert.True(page.OpenTypedBackupFolderCommand.CanExecute(null));
        page.OpenTypedBackupFolderCommand.Execute(null);
        Assert.True(page.Backup.IsOpen);
        Assert.True(page.Backup.IsFolderChange);
        Assert.Equal(path,page.Backup.Directory);
        Assert.Null(page.Backup.SavedDirectory);
        Assert.Null(page.Backup.Receipt);
        Assert.False(page.OpenTypedBackupFolderCommand.CanExecute(null));
        page.BackupFolderDraft=System.IO.Path.Combine(path,"other");
        Assert.Equal(path,page.Backup.Directory);
    }

    [Theory]
    [InlineData("clear")]
    [InlineData("session")]
    [InlineData("refresh")]
    public async Task Typed_shared_folder_draft_is_revoked_with_original_snapshot(string change)
    {
        var page=new SettingsPageViewModel();
        NativeIdentity? actor=Actor;
        var reader=new Reader();
        page.Overview.Attach(reader,()=>actor);
        page.AttachManualBackup(new PickerProbe(),()=>actor);
        await page.Overview.RefreshAsync();
        page.BackupFolderDraft=System.IO.Path.GetTempPath();
        Assert.True(page.OpenTypedBackupFolderCommand.CanExecute(null));
        if(change=="clear")page.Clear();
        else if(change=="session")actor=Actor with {SessionNonce="NONCE-B"};
        await page.Overview.RefreshAsync();
        Assert.Empty(page.BackupFolderDraft);
        Assert.False(page.OpenTypedBackupFolderCommand.CanExecute(null));
        page.OpenTypedBackupFolderCommand.Execute(null);
        Assert.False(page.Backup.IsOpen);
    }

    [Theory]
    [InlineData(UserRole.GeneralAdministration)]
    [InlineData(UserRole.OrdinaryAdministration)]
    [InlineData(UserRole.Supervisor)]
    public async Task Settings_status_reflects_verified_snapshot_and_current_role(UserRole role)
    {
        NativeIdentity? actor=Actor with {Role=role};
        var page=new SettingsPageViewModel();
        var reader=new Reader();
        page.Overview.Attach(reader,()=>actor);
        Assert.Contains("لم تتوفر قراءة مؤكدة",page.StatusMessage);
        var pending=new TaskCompletionSource<NativeSettingsOverview>(TaskCreationOptions.RunContinuationsAsynchronously);
        reader.Pending=pending.Task;
        var refresh=page.Overview.RefreshAsync();
        Assert.Contains("جار قراءة",page.StatusMessage);
        pending.SetResult(Data(actor!));
        await refresh;
        Assert.Contains("الإعدادات المحفوظة متاحة حسب صلاحيات الحساب",page.StatusMessage);
        Assert.Equal(role==UserRole.Supervisor,page.StatusMessage.Contains("للإدارة فقط",StringComparison.Ordinal));
        Assert.DoesNotContain("قيد التحويل",page.StatusMessage);
        actor=actor! with {SessionNonce="NONCE-B"};
        Assert.Null(page.Overview.Snapshot);
        Assert.Contains("لم تتوفر قراءة مؤكدة",page.StatusMessage);
        actor=null;
        page.Clear();
        Assert.Contains("لم يتم تسجيل الدخول",page.StatusMessage);
    }

    private sealed class PickerProbe:INativeManualBackupBackend,INativeBackupInspectionBackend
    {
        public Task<NativeManualBackupReceipt> CreateManualBackupAsync(NativeIdentity actor,string directory,CancellationToken ct=default)=>throw new InvalidOperationException("No write expected");
        public Task<string> SaveBackupDirectoryAsync(NativeIdentity actor,string directory,CancellationToken ct=default)=>throw new InvalidOperationException("No write expected");
        public Task<NativeBackupInspection> InspectBackupAsync(NativeIdentity actor,string path,CancellationToken ct=default)=>throw new InvalidOperationException("No inspection expected");
        public Task<NativeRestoreComparison> PreviewBackupRestoreAsync(NativeIdentity actor,NativeBackupInspection evidence,CancellationToken ct=default)=>throw new InvalidOperationException("No preview expected");
    }

    private sealed class DiagnosticProbe:INativeProgramDiagnosticsBackend
    {
        public Task<NativeProgramInformation>? Pending;
        public Task<NativeProgramInformation> ReadProgramInformationAsync(NativeIdentity actor,CancellationToken ct=default)
            =>Pending??Task.FromResult(new NativeProgramInformation("0.0.403-ci","X86","10.0.0",true,12));
        public Task<NativeIntegrityStatus> CheckDatabaseIntegrityAsync(NativeIdentity actor,CancellationToken ct=default)
            =>Task.FromResult(NativeIntegrityStatus.Passed);
    }

    private sealed class Reader:INativeSettingsOverviewReader
    {
        public int Reads;
        public bool Forged,InvalidMonthly,InvalidAttendance;
        public Task<NativeSettingsOverview>? Pending;
        public Task<NativeSettingsOverview> ReadSettingsOverviewAsync(NativeIdentity actor,CancellationToken ct=default)
        {
            Reads++;
            var data=Data(actor);
            if(Forged)data=data with{Username="other"};
            if(InvalidMonthly)data=data with{MonthlyExport=new(true,"25:00","","","")};
            if(InvalidAttendance)data=data with{AttendanceSettings=new("08:00","25:00",null,null,false)};
            return Pending??Task.FromResult(data);
        }
    }
}
