using System.IO;
using AlTamam.Domain.Enums;
using AlTamam.NativePresentation;
using Xunit;

namespace AlTamam.UnitTests;

public sealed class NativeHistoricalSettingsPhase10Tests
{
    private static readonly NativeIdentity Admin = new("USR-1","admin",UserRole.GeneralAdministration,"HISTORY-NONCE");
    private static DateOnly Day => DateOnly.FromDateTime(DateTime.Now).AddDays(-2);
    private static string Iso(DateOnly day) => day.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture);

    private static async Task Load(SettingsPageViewModel page)
    {
        page.OpenHistoricalCommand.Execute(null);
        Assert.True(page.Historical.IsOpen);
        page.Historical.SearchText="123";
        await page.Historical.SearchAsync();
        page.Historical.SelectedPerson=Assert.Single(page.Historical.Candidates);
        page.Historical.FromText=Iso(Day);
        page.Historical.ToText=Iso(Day.AddDays(2));
        await page.Historical.ReadAsync();
        Assert.NotNull(page.Historical.Evidence);
    }

    [Fact]
    public async Task Settings_historical_range_freezes_evidence_and_refreshes_after_verified_receipt()
    {
        var fake=new Fake();
        NativeIdentity? actor=Admin with { Role=UserRole.Supervisor };
        var page=new SettingsPageViewModel();
        page.AttachHistorical(fake,fake,fake,()=>actor);
        Assert.False(page.CanOpenHistorical);
        actor=Admin;
        page.NotifySessionChanged();
        await Load(page);
        Assert.True(page.IsReviewOpen);
        Assert.False(page.CanOpenCatchUp);
        Assert.False(page.CanOpenPolicy);
        await page.OpenHistoricalRangeAsync();
        Assert.True(page.HistoricalRange.IsOpen);
        Assert.False(page.Historical.CanEdit);
        Assert.False(page.Historical.Close());
        var evidence=page.Historical.Evidence;
        page.Historical.SearchText="other";
        page.Historical.FromText="1900-01-01";
        await page.Historical.ReadAsync();
        Assert.Same(evidence,page.Historical.Evidence);
        Assert.Equal(1,fake.Reads);
        page.HistoricalRange.SelectedStatusId="STS-ABSENT";
        page.HistoricalRange.Reason="تصحيح معتمد للسجل التاريخي";
        await page.HistoricalRange.ConfirmAsync();
        Assert.Empty(fake.Commits);
        await page.HistoricalRange.PreviewAsync();
        await page.HistoricalRange.ConfirmAsync();
        Assert.NotNull(page.HistoricalRange.Receipt);
        Assert.Single(fake.Commits);
        await page.CloseHistoricalRangeAsync();
        Assert.False(page.HistoricalRange.IsOpen);
        Assert.Equal(2,fake.Reads);
        Assert.NotSame(evidence,page.Historical.Evidence);
        Assert.True(page.Historical.Close());
        Assert.False(page.IsReviewOpen);
    }

    [Fact]
    public async Task Settings_historical_uncertain_commit_blocks_close_and_logout_clears_reviews()
    {
        var fake=new Fake { Lose=true };
        NativeIdentity? actor=Admin;
        var page=new SettingsPageViewModel();
        page.AttachHistorical(fake,fake,fake,()=>actor);
        await Load(page);
        await page.OpenHistoricalRangeAsync();
        page.HistoricalRange.SelectedStatusId="STS-ABSENT";
        page.HistoricalRange.Reason="تصحيح معتمد للسجل التاريخي";
        await page.HistoricalRange.PreviewAsync();
        await page.HistoricalRange.ConfirmAsync();
        Assert.True(page.HistoricalRange.HasUnverifiedCommit);
        await page.CloseHistoricalRangeAsync();
        Assert.True(page.HistoricalRange.IsOpen);
        Assert.False(page.Historical.Close());
        Assert.Equal(1,fake.Reads);
        actor=null;
        page.Clear();
        Assert.False(page.IsReviewOpen);
        Assert.Null(page.Historical.Evidence);
        Assert.Null(page.HistoricalRange.Preview);
        Assert.False(page.CanOpenHistorical);
    }

    [Fact]
    public async Task Settings_historical_stale_preview_requires_reread_without_commit()
    {
        var fake=new Fake { Stale=true };
        var page=new SettingsPageViewModel();
        page.AttachHistorical(fake,fake,fake,()=>Admin);
        await Load(page);
        await page.OpenHistoricalRangeAsync();
        page.HistoricalRange.SelectedStatusId="STS-ABSENT";
        page.HistoricalRange.Reason="تصحيح معتمد للسجل التاريخي";
        await page.HistoricalRange.PreviewAsync();
        Assert.True(page.HistoricalRange.NeedsPeriodReload);
        Assert.False(page.HistoricalRange.ConfirmCommand.CanExecute(null));
        await page.HistoricalRange.ConfirmAsync();
        Assert.Empty(fake.Commits);
        fake.Stale=false;
        await page.CloseHistoricalRangeAsync();
        Assert.False(page.HistoricalRange.IsOpen);
        Assert.Equal(2,fake.Reads);
        Assert.NotNull(page.Historical.Evidence);
        Assert.True(page.CanOpenHistoricalRange);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Settings_direct_single_closed_day_uses_single_service_and_reloads_on_stale_or_receipt(bool stale)
    {
        var fake=new Fake { Stale=stale };
        var page=new SettingsPageViewModel();
        page.AttachHistorical(fake,fake,fake,()=>Admin);
        await Load(page);
        Assert.False(page.CanOpenHistoricalSingle);
        page.Historical.ToText=Iso(Day);
        await page.Historical.ReadAsync();
        Assert.True(page.CanOpenHistoricalSingle);
        await page.OpenHistoricalSingleAsync();
        Assert.True(page.HistoricalSingle.IsOpen);
        Assert.False(page.Historical.CanEdit);
        Assert.False(page.CanOpenHistoricalRange);
        Assert.False(page.Historical.Close());
        page.HistoricalSingle.SelectedStatusId="STS-ABSENT";
        page.HistoricalSingle.Reason="تصحيح معتمد للسجل التاريخي";
        await page.HistoricalSingle.ConfirmAsync();
        Assert.Empty(fake.SingleCommits);
        await page.HistoricalSingle.PreviewSelectedAsync();
        if (stale)
        {
            Assert.True(page.HistoricalSingle.NeedsPeriodReload);
            Assert.Null(page.HistoricalSingle.Preview);
        }
        else
        {
            Assert.NotNull(page.HistoricalSingle.Preview);
            await page.HistoricalSingle.ConfirmAsync();
            Assert.NotNull(page.HistoricalSingle.Receipt);
        }
        Assert.Equal(stale?0:1,fake.SingleCommits.Count);
        Assert.Empty(fake.Commits);
        fake.Stale=false;
        await page.CloseHistoricalSingleAsync();
        Assert.Equal(3,fake.Reads);
        Assert.False(page.HistoricalSingle.IsOpen);
        Assert.True(page.CanOpenHistoricalSingle);
        page.Clear();
        Assert.False(page.IsReviewOpen);
        Assert.Null(page.Historical.Evidence);
    }

    [Fact]
    public void Direct_single_day_requires_one_saved_past_date()
    {
        var today=DateOnly.FromDateTime(DateTime.Now);
        var request=new NativeHistoricalPeriodRequest("P-1",Day,Day);
        var evidence=new NativeHistoricalPeriodEvidence(request,"أحمد","123",
            [new(Day,true,"موجود","المركز",7)]);
        Assert.True(NativeClosedDayCorrectionReview.CanUsePeriod(evidence));
        Assert.False(NativeClosedDayCorrectionReview.CanUsePeriod(evidence with
            { Days=[new(Day,false,"لا يوجد سجل تحضير","",0)] }));
        Assert.False(NativeClosedDayCorrectionReview.CanUsePeriod(evidence with
            { Request=new("P-1",today,today), Days=[new(today,true,"موجود","المركز",7)] }));
        Assert.False(NativeClosedDayCorrectionReview.CanUsePeriod(evidence with
            { Request=request with { To=Day.AddDays(1) } }));
    }

    [Theory]
    [InlineData(UserRole.GeneralAdministration,true)]
    [InlineData(UserRole.OrdinaryAdministration,true)]
    [InlineData(UserRole.Supervisor,false)]
    public async Task Administration_shortcut_reuses_settings_review_and_obeys_session_and_navigation(UserRole role,bool allowed)
    {
        var fake=new Fake { Principal=Admin with { Role=role } };
        var shell=new NativeShellViewModel();
        shell.Settings.AttachHistorical(fake,fake,fake,()=>shell.IsAuthenticated?fake.Principal:null);
        Assert.False(shell.OpenAdministrativeHistoricalCommand.CanExecute(null));
        await shell.InitializeAuthenticationAsync(fake);
        Assert.True(await shell.LoginAsync("admin","Abc123"));
        Assert.False(shell.OpenAdministrativeHistoricalCommand.CanExecute(null));
        shell.NavigateCommand.Execute(NativeScreen.Administration);
        Assert.Equal(allowed,shell.OpenAdministrativeHistoricalCommand.CanExecute(null));
        shell.OpenAdministrativeHistoricalCommand.Execute(null);
        if (!allowed)
        {
            Assert.False(shell.Settings.Historical.IsOpen);
            return;
        }
        Assert.Same(shell.Settings,shell.CurrentPage);
        Assert.True(shell.Settings.Historical.IsOpen);
        Assert.False(shell.NavigateCommand.CanExecute(NativeScreen.Administration));
        Assert.False(shell.OpenAdministrativeHistoricalCommand.CanExecute(null));
        Assert.True(shell.Settings.Historical.Close());
        shell.NavigateCommand.Execute(NativeScreen.Administration);
        Assert.True(shell.OpenAdministrativeHistoricalCommand.CanExecute(null));
        shell.OpenAdministrativeHistoricalCommand.Execute(null);
        await shell.LogoutAsync();
        Assert.False(shell.Settings.Historical.IsOpen);
        Assert.False(shell.OpenAdministrativeHistoricalCommand.CanExecute(null));
        Assert.Empty(fake.Commits);
        Assert.Empty(fake.SingleCommits);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Administration_shortcut_waits_for_overview_and_discards_logged_out_continuation(bool logout)
    {
        var fake=new Fake();
        var shell=new NativeShellViewModel();
        shell.Settings.AttachHistorical(fake,fake,fake,()=>shell.IsAuthenticated?fake.Principal:null);
        var pending=new TaskCompletionSource<NativeSettingsOverview>(TaskCreationOptions.RunContinuationsAsynchronously);
        shell.Settings.Overview.Attach(new OverviewProbe(pending.Task),()=>shell.IsAuthenticated?fake.Principal:null,
            ()=>!shell.Settings.IsReviewOpen && ReferenceEquals(shell.CurrentPage,shell.Settings));
        await shell.InitializeAuthenticationAsync(fake);
        Assert.True(await shell.LoginAsync("admin","Abc123"));
        shell.NavigateCommand.Execute(NativeScreen.Administration);
        var opening=shell.OpenAdministrativeHistoricalAsync();
        Assert.Same(shell.Settings,shell.CurrentPage);
        Assert.True(shell.Settings.Overview.IsLoading);
        Assert.False(shell.Settings.Historical.IsOpen);
        Assert.False(shell.Settings.CanOpenHistorical);
        if(logout)await shell.LogoutAsync();
        pending.SetResult(new NativeSettingsOverview(Admin.Username,Admin.Role,@"E:\AlTamam",true,"16:00",true,3,null,"","light"));
        await opening;
        Assert.Equal(!logout,shell.Settings.Historical.IsOpen);
        if(!logout)Assert.True(shell.Settings.Historical.Close());
    }

    [Theory]
    [InlineData(false,"clear")]
    [InlineData(false,"session")]
    [InlineData(false,"cancel")]
    [InlineData(false,"scope")]
    [InlineData(true,"clear")]
    [InlineData(true,"session")]
    [InlineData(true,"cancel")]
    [InlineData(true,"scope")]
    public async Task Historical_read_never_dispatches_after_observer_invalidation(bool read,string change)
    {
        var fake=new Fake();var vm=new NativeHistoricalPeriodReview();
        NativeIdentity? actor=Admin;bool locked=false;
        using var cancellation=new CancellationTokenSource();
        Assert.True(vm.Open(fake,()=>actor,()=>locked));vm.SearchText="123";
        if(read)
        {
            await vm.SearchAsync();vm.SelectedPerson=Assert.Single(vm.Candidates);
        }
        var searches=fake.Searches;
        bool observed=false;
        vm.PropertyChanged+=(_,_)=>
        {
            if(!vm.IsBusy || observed)return;
            observed=true;
            if(change=="clear")vm.ForceClear();
            else if(change=="session")actor=Admin with {SessionNonce="B"};
            else if(change=="scope")locked=true;
            else cancellation.Cancel();
        };
        if(read)await vm.ReadAsync(cancellation.Token);
        else await vm.SearchAsync(cancellation.Token);
        Assert.True(observed);Assert.Equal(searches,fake.Searches);
        Assert.Equal(0,fake.Reads);Assert.Null(vm.Evidence);Assert.False(vm.IsBusy);
    }

    [Theory]
    [InlineData(false,"choices","clear")]
    [InlineData(false,"choices","cancel")]
    [InlineData(false,"choices","session")]
    [InlineData(false,"preview","clear")]
    [InlineData(false,"preview","cancel")]
    [InlineData(false,"preview","session")]
    [InlineData(false,"commit","clear")]
    [InlineData(false,"commit","cancel")]
    [InlineData(false,"commit","session")]
    [InlineData(true,"choices","clear")]
    [InlineData(true,"choices","cancel")]
    [InlineData(true,"choices","session")]
    [InlineData(true,"preview","clear")]
    [InlineData(true,"preview","cancel")]
    [InlineData(true,"preview","session")]
    [InlineData(true,"commit","clear")]
    [InlineData(true,"commit","cancel")]
    [InlineData(true,"commit","session")]
    public async Task Historical_correction_never_dispatches_after_observer_invalidation(bool single,string stage,string change)
    {
        var fake=new Fake();
        NativeIdentity? actor=Admin;
        var request=new NativeHistoricalPeriodRequest("P-1",Day,single?Day:Day.AddDays(1));
        var evidence=new NativeHistoricalPeriodEvidence(request,"أحمد","123",single?
            [new(Day,true,"موجود","الموقع الثاني",7)]:
            [new(Day,false,"لا يوجد سجل تحضير","",0),new(Day.AddDays(1),true,"موجود","الموقع الثاني",7)]);
        var range=new NativeHistoricalRangeReview();
        var day=new NativeClosedDayCorrectionReview();
        if(single)Assert.True(day.OpenForPeriod(fake,()=>actor,()=>evidence,evidence));
        else Assert.True(range.OpenForPeriod(fake,fake,()=>actor,()=>evidence,evidence));
        if(stage!="choices")
        {
            if(single)
            {
                await day.LoadChoicesAsync();day.SelectedStatusId="STS-ABSENT";
                day.Reason="تصحيح معتمد للسجل التاريخي";
                if(stage=="commit"){await day.PreviewSelectedAsync();Assert.NotNull(day.Preview);}
            }
            else
            {
                await range.LoadChoicesAsync();range.SelectedStatusId="STS-ABSENT";
                range.Reason="تصحيح معتمد للسجل التاريخي";
                if(stage=="commit"){await range.PreviewAsync();Assert.NotNull(range.Preview);}
            }
        }
        var choices=fake.ChoiceReads;var previews=fake.PreviewCalls;
        using var cancellation=new CancellationTokenSource();
        bool observed=false;
        void Observe()
        {
            if(!(single?day.IsBusy:range.IsBusy) || observed)return;
            observed=true;
            if(change=="clear"){if(single)day.ForceClear();else range.ForceClear();}
            else if(change=="session")actor=Admin with {SessionNonce="B"};
            else cancellation.Cancel();
        }
        if(single)day.PropertyChanged+=(_,_)=>Observe();
        else range.PropertyChanged+=(_,_)=>Observe();
        if(single)
        {
            if(stage=="choices")await day.LoadChoicesAsync(cancellation.Token);
            else if(stage=="preview")await day.PreviewSelectedAsync(cancellation.Token);
            else await day.ConfirmAsync(cancellation.Token);
            Assert.False(day.IsBusy);Assert.False(day.HasUnverifiedCommit);
            Assert.Null(day.Preview);Assert.Null(day.Receipt);
        }
        else
        {
            if(stage=="choices")await range.LoadChoicesAsync(cancellation.Token);
            else if(stage=="preview")await range.PreviewAsync(cancellation.Token);
            else await range.ConfirmAsync(cancellation.Token);
            Assert.False(range.IsBusy);Assert.False(range.HasUnverifiedCommit);
            Assert.Null(range.Preview);Assert.Null(range.Receipt);
        }
        Assert.True(observed);Assert.Equal(choices,fake.ChoiceReads);
        Assert.Equal(previews,fake.PreviewCalls);Assert.Empty(fake.Commits);Assert.Empty(fake.SingleCommits);
    }

    [Theory]
    [InlineData(false,"read")]
    [InlineData(false,"cancel")]
    [InlineData(false,"clear")]
    [InlineData(true,"read")]
    [InlineData(true,"cancel")]
    [InlineData(true,"clear")]
    public async Task Historical_child_close_revokes_old_evidence_before_observers_and_readback(bool single,string change)
    {
        var fake=new Fake();
        var page=new SettingsPageViewModel();
        page.AttachHistorical(fake,fake,fake,()=>Admin);
        await Load(page);
        Func<bool> childOpen;
        Func<CancellationToken,Task> close;
        if(single)
        {
            page.Historical.ToText=Iso(Day);
            await page.Historical.ReadAsync();
            await page.OpenHistoricalSingleAsync();
            page.HistoricalSingle.SelectedStatusId="STS-ABSENT";
            page.HistoricalSingle.Reason="تصحيح معتمد للسجل التاريخي";
            await page.HistoricalSingle.PreviewSelectedAsync();
            await page.HistoricalSingle.ConfirmAsync();
            Assert.NotNull(page.HistoricalSingle.Receipt);
            childOpen=()=>page.HistoricalSingle.IsOpen;
            close=page.CloseHistoricalSingleAsync;
        }
        else
        {
            await page.OpenHistoricalRangeAsync();
            page.HistoricalRange.SelectedStatusId="STS-ABSENT";
            page.HistoricalRange.Reason="تصحيح معتمد للسجل التاريخي";
            await page.HistoricalRange.PreviewAsync();
            await page.HistoricalRange.ConfirmAsync();
            Assert.NotNull(page.HistoricalRange.Receipt);
            childOpen=()=>page.HistoricalRange.IsOpen;
            close=page.CloseHistoricalRangeAsync;
        }
        var old=page.Historical.Evidence;
        Assert.NotNull(old);Assert.True(childOpen());
        var reads=fake.Reads;
        bool observed=false,editable=true,canOpen=true,stale=true;
        page.Historical.PropertyChanged+=(_,_) =>
        {
            if(observed || childOpen() || page.Historical.IsBusy)return;
            observed=true;
            editable=page.Historical.CanEdit;
            canOpen=page.CanOpenHistoricalRange || page.CanOpenHistoricalSingle;
            stale=page.Historical.Evidence is not null;
            page.Historical.FromText="1900-01-01";
            if(change=="clear")page.Clear();
        };
        using var ct=new CancellationTokenSource();
        if(change=="cancel")ct.Cancel();
        await close(ct.Token);
        Assert.True(observed);Assert.False(editable);Assert.False(canOpen);Assert.False(stale);
        Assert.False(childOpen());Assert.False(page.Historical.IsBusy);
        Assert.Equal(reads+(change=="read"?1:0),fake.Reads);
        if(change=="clear")
        {
            Assert.False(page.Historical.IsOpen);Assert.Null(page.Historical.Evidence);
        }
        else
        {
            Assert.True(page.Historical.CanEdit);
            Assert.Equal(Iso(Day),page.Historical.FromText);
            if(change=="cancel"){Assert.Null(page.Historical.Evidence);Assert.False(page.CanOpenHistoricalRange);}
            else {Assert.NotNull(page.Historical.Evidence);Assert.NotSame(old,page.Historical.Evidence);Assert.True(page.CanOpenHistoricalRange);}
        }
        Assert.Equal(single?1:0,fake.SingleCommits.Count);
        Assert.Equal(single?0:1,fake.Commits.Count);
    }

    private sealed class OverviewProbe(Task<NativeSettingsOverview> pending):INativeSettingsOverviewReader
    {
        public Task<NativeSettingsOverview> ReadSettingsOverviewAsync(NativeIdentity actor,CancellationToken ct=default)=>pending;
    }

    private sealed class Fake : INativeHistoricalPeriodReader, INativeHistoricalRangeBackend, INativeClosedDayCorrectionBackend, INativeAuthenticationBackend
    {
        public NativeIdentity Principal=Admin;
        public Task<bool> IsProvisionedAsync(CancellationToken ct=default)=>Task.FromResult(true);
        public Task<NativeLoginResult> SignInAsync(string username,string password,bool firstRun,string confirmation,string fullName,CancellationToken ct=default)
            =>Task.FromResult(new NativeLoginResult(Principal,null));
        public Task<NativeIdentity?> ResolveSessionAsync(string nonce,CancellationToken ct=default)=>Task.FromResult<NativeIdentity?>(Principal);
        public Task RefreshIdleDeadlineAsync(string nonce,CancellationToken ct=default)=>Task.CompletedTask;
        public Task RevokeSessionAsync(string nonce,CancellationToken ct=default)=>Task.CompletedTask;
        public int Reads,Searches,ChoiceReads,PreviewCalls;
        public bool Lose,Stale;
        public List<string> Commits=[];
        public List<string> SingleCommits=[];
        public Task<IReadOnlyList<NativeHistoricalPersonCandidate>> SearchHistoricalPeopleAsync(NativeIdentity actor,string term,CancellationToken ct=default)
        {
            Searches++;
            return Task.FromResult<IReadOnlyList<NativeHistoricalPersonCandidate>>([new("P-1","أحمد","123","المركز",3)]);
        }
        public Task<NativeHistoricalPeriodEvidence> ReadHistoricalPeriodAsync(NativeIdentity actor,NativeHistoricalPeriodRequest request,CancellationToken ct=default)
        {
            Reads++;
            return Task.FromResult(new NativeHistoricalPeriodEvidence(request,"أحمد","123",
                Enumerable.Range(0,request.SpanDays).Select(i=>i==request.SpanDays-1
                    ? new NativeHistoricalPeriodDay(request.From.AddDays(i),true,"موجود","الموقع الثاني",Stale?6:7)
                    : new NativeHistoricalPeriodDay(request.From.AddDays(i),false,"لا يوجد سجل تحضير","",0)).ToArray()));
        }
        public Task<IReadOnlyList<NativeAttendanceStatusChoice>> ReadCorrectionChoicesAsync(NativeIdentity actor,CancellationToken ct=default)
        {
            ChoiceReads++;
            return Task.FromResult<IReadOnlyList<NativeAttendanceStatusChoice>>([new("STS-ABSENT","غياب")]);
        }
        public Task<NativeHistoricalRangePreview> PreviewRangeAsync(NativeIdentity actor,NativeHistoricalRangeRequest request,CancellationToken ct=default)
        {
            PreviewCalls++;
            return Task.FromResult(new NativeHistoricalRangePreview(request,new string('a',64),"أحمد","123",
                [new(request.From,false,0,"A-1","SITE-1","المركز","__UNPREPARED__","غير محضر","غياب","غ","#FF0000"),
                 new(request.To,true,7,"A-2","SITE-2","الموقع الثاني","STS-PRESENT","موجود","غياب","غ","#FF0000")],true));
        }
        public Task<NativeHistoricalRangeReceipt> CommitRangeAsync(NativeIdentity actor,NativeHistoricalRangePreview approved,string operationId,CancellationToken ct=default)
        {
            Commits.Add(operationId);
            if (Lose) throw new IOException("Lost reply");
            return Task.FromResult(new NativeHistoricalRangeReceipt(approved.Request.PersonId,approved.Request.From,8));
        }
        public Task<NativeClosedDayCorrectionPreview> PreviewAsync(NativeIdentity actor,NativeClosedDayCorrectionRequest request,CancellationToken ct=default)
        {
            PreviewCalls++;
            return Task.FromResult(new NativeClosedDayCorrectionPreview(request,new string('b',64),7,"أحمد","123","الموقع الثاني",
                "STS-PRESENT","موجود","غياب",true));
        }
        public Task<NativeClosedDayCorrectionReceipt> CommitAsync(NativeIdentity actor,string token,string operationId,CancellationToken ct=default)
        {
            SingleCommits.Add(operationId);
            return Task.FromResult(new NativeClosedDayCorrectionReceipt("P-1",Day,8));
        }
    }
}
