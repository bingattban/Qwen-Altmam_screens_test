using AlTamam.Domain.Enums;
using AlTamam.NativePresentation;
using Xunit;

namespace AlTamam.UnitTests;

public sealed class NativeAdministrativeCatchUpPhase10Tests
{
    private static readonly DateOnly Today = new(2026,11,25);
    private static readonly NativeAdministrativeCatchUpRequest Request =
        new(Today.AddDays(-1), "استدراك موثق للتحضير الناقص");
    private static NativeAdministrativeCatchUpPreview Preview =>
        new(Request, new string('a',64), new string('B',64), 5, 12, true);

    [Fact]
    public void Request_accepts_only_seven_previous_days_and_explicit_reason()
    {
        Assert.True(Request.IsValid(Today));
        Assert.True((Request with { BusinessDate = Today.AddDays(-7) }).IsValid(Today));
        Assert.False((Request with { BusinessDate = Today.AddDays(-8) }).IsValid(Today));
        Assert.False((Request with { BusinessDate = Today }).IsValid(Today));
        Assert.False((Request with { BusinessDate = Today.AddDays(1) }).IsValid(Today));
        Assert.False((Request with { Reason = "قصير" }).IsValid(Today));
        Assert.False((Request with { Reason = "استدراك\nغير صالح" }).IsValid(Today));
        Assert.False((Request with { Reason = " " + Request.Reason }).IsValid(Today));
        Assert.False((Request with { Reason = new string('a',401) }).IsValid(Today));
    }

    [Fact]
    public void Preview_requires_exact_date_reason_counts_fingerprint_and_confirmation()
    {
        var preview = Preview;
        Assert.True(preview.Matches(Request, Today));
        Assert.False((preview with { Request = Request with { BusinessDate = Today.AddDays(-2) } }).Matches(Request, Today));
        Assert.False((preview with { Request = Request with { Reason = "سبب آخر للتحضير الناقص" } }).Matches(Request, Today));
        Assert.False((preview with { PendingCount = 0 }).Matches(Request, Today));
        Assert.False((preview with { EligibleCount = 4 }).Matches(Request, Today));
        Assert.False((preview with { Token = "bad" }).Matches(Request, Today));
        Assert.False((preview with { Fingerprint = new string('z',64) }).Matches(Request, Today));
        Assert.False((preview with { RequiresExplicitConfirmation = false }).Matches(Request, Today));
    }

    [Fact]
    public void Receipt_accepts_only_canonical_date_and_count_with_no_overstatement()
    {
        var preview = Preview;
        var receipt = new NativeAdministrativeCatchUpReceipt(Request.BusinessDate,5,3,"تم الاستدراك",true);
        Assert.True(preview.MatchesReceipt(receipt));
        Assert.True(preview.MatchesReceipt(receipt with { AppliedCount = 0 }));
        Assert.False(preview.MatchesReceipt(receipt with { AppliedCount = 6 }));
        Assert.False(preview.MatchesReceipt(receipt with { AppliedCount = -1 }));
        Assert.False(preview.MatchesReceipt(receipt with { PendingBefore = 4 }));
        Assert.False(preview.MatchesReceipt(receipt with { BusinessDate = Today }));
        Assert.False(preview.MatchesReceipt(receipt with { IsCatchUpRun = false }));
        Assert.False(preview.MatchesReceipt(receipt with { Summary = "" }));
    }

    [Fact]
    public void Approved_token_remains_structurally_valid_for_exact_replay_after_window_closes()
    {
        var preview = Preview;
        Assert.False(preview.Matches(Request,Today.AddDays(8)));
        Assert.True(preview.IsWellFormed);
        Assert.True(preview.MatchesReceipt(new(Request.BusinessDate,5,5,"تم الاستدراك",true)));
        Assert.False((preview with { RequiresExplicitConfirmation = false }).IsWellFormed);
    }

    [Theory]
    [InlineData(false,"clear")]
    [InlineData(false,"session")]
    [InlineData(false,"cancel")]
    [InlineData(true,"clear")]
    [InlineData(true,"session")]
    [InlineData(true,"cancel")]
    public async Task CatchUp_never_dispatches_after_observer_invalidation(bool commit,string change)
    {
        var backend=new Probe();
        var vm=new NativeAdministrativeCatchUpReview();
        NativeIdentity? actor=Admin;
        using var cancellation=new CancellationTokenSource();
        Assert.True(vm.Open(backend,()=>actor));
        vm.Reason="استدراك موثق للتحضير الناقص";
        if(commit)await vm.PreviewAsync();
        var previews=backend.Previews;
        bool observed=false;
        vm.PropertyChanged+=(_,_)=>
        {
            if(!vm.IsBusy || observed)return;
            observed=true;
            if(change=="clear")vm.ForceClear();
            else if(change=="session")actor=Admin with {SessionNonce="B"};
            else cancellation.Cancel();
        };
        if(commit)await vm.ConfirmAsync(cancellation.Token);
        else await vm.PreviewAsync(cancellation.Token);
        Assert.True(observed);Assert.Equal(previews,backend.Previews);
        Assert.Empty(backend.Operations);Assert.False(vm.IsBusy);
        Assert.False(vm.HasUnverifiedCommit);Assert.Null(vm.Preview);Assert.Null(vm.Receipt);
    }

    [Theory]
    [InlineData("clear")]
    [InlineData("session")]
    [InlineData("cancel")]
    public async Task Policy_never_dispatches_after_observer_invalidation(string change)
    {
        var backend=new Probe();var vm=new NativeClosedDayPolicyReview();
        NativeIdentity? actor=Admin;
        using var cancellation=new CancellationTokenSource();
        Assert.True(vm.Open(backend,()=>actor,true));vm.Prepare();
        bool observed=false;
        vm.PropertyChanged+=(_,_)=>
        {
            if(!vm.IsBusy || observed)return;
            observed=true;
            if(change=="clear")vm.ForceClear();
            else if(change=="session")actor=Admin with {SessionNonce="B"};
            else cancellation.Cancel();
        };
        await vm.ConfirmAsync(cancellation.Token);
        Assert.True(observed);Assert.Empty(backend.Operations);
        Assert.False(vm.IsBusy);Assert.False(vm.HasUnverifiedCommit);
        Assert.Null(vm.Approved);Assert.Null(vm.Receipt);
    }

    [Fact]
    public async Task Cancelled_retry_retains_prior_uncertain_operation_for_both_reviews()
    {
        var backend=new Probe {Lose=true};
        var catchUp=new NativeAdministrativeCatchUpReview();
        Assert.True(catchUp.Open(backend,()=>Admin));
        catchUp.Reason="استدراك موثق للتحضير الناقص";await catchUp.PreviewAsync();
        await catchUp.ConfirmAsync();Assert.True(catchUp.HasUnverifiedCommit);
        var preview=catchUp.Preview;
        string catchError=catchUp.Error;
        using var catchCancellation=new CancellationTokenSource();
        catchUp.PropertyChanged+=(_,_)=>{if(catchUp.IsBusy)catchCancellation.Cancel();};
        await catchUp.ConfirmAsync(catchCancellation.Token);
        Assert.Single(backend.Operations);Assert.Same(preview,catchUp.Preview);
        Assert.True(catchUp.HasUnverifiedCommit);Assert.False(catchUp.CanClose);
        Assert.Equal(catchError,catchUp.Error);
        var policy=new NativeClosedDayPolicyReview();
        Assert.True(policy.Open(backend,()=>Admin,true));policy.Prepare();await policy.ConfirmAsync();
        Assert.True(policy.HasUnverifiedCommit);var approved=policy.Approved;
        string policyError=policy.Error;
        using var policyCancellation=new CancellationTokenSource();
        policy.PropertyChanged+=(_,_)=>{if(policy.IsBusy)policyCancellation.Cancel();};
        await policy.ConfirmAsync(policyCancellation.Token);
        Assert.Equal(2,backend.Operations.Count);Assert.Same(approved,policy.Approved);
        Assert.True(policy.HasUnverifiedCommit);Assert.False(policy.CanClose);
        Assert.Equal(policyError,policy.Error);
    }

    [Theory]
    [InlineData(false,false)]
    [InlineData(false,true)]
    [InlineData(true,false)]
    [InlineData(true,true)]
    public async Task Emergency_observer_failure_preserves_only_dispatched_uncertainty(bool policy,bool retry)
    {
        var backend=new Probe {Lose=retry};
        if(policy)
        {
            var vm=new NativeClosedDayPolicyReview();
            Assert.True(vm.Open(backend,()=>Admin,true));vm.Prepare();
            var approved=vm.Approved;
            if(retry)await vm.ConfirmAsync();
            string prior=vm.Error;
            bool fail=true;
            vm.PropertyChanged+=(_,_)=>
            {
                if(fail && vm.IsBusy)throw new System.IO.IOException("Observer failure");
            };
            await vm.ConfirmAsync();
            Assert.Equal(retry?1:0,backend.Operations.Count);
            Assert.Equal(retry,vm.HasUnverifiedCommit);
            Assert.False(vm.IsBusy);Assert.Null(vm.Receipt);
            if(retry)
            {
                Assert.Same(approved,vm.Approved);Assert.Equal(prior,vm.Error);
                Assert.False(vm.CanClose);
                fail=false;backend.Lose=false;await vm.ConfirmAsync();
                Assert.Equal(2,backend.Operations.Count);
                Assert.Equal(backend.Operations[0],backend.Operations[1]);
                Assert.NotNull(vm.Receipt);
            }
            else {Assert.Null(vm.Approved);Assert.True(vm.CanEdit);Assert.True(vm.Close());}
        }
        else
        {
            var vm=new NativeAdministrativeCatchUpReview();
            Assert.True(vm.Open(backend,()=>Admin));
            vm.Reason="استدراك موثق للتحضير الناقص";await vm.PreviewAsync();
            var approved=vm.Preview;
            if(retry)await vm.ConfirmAsync();
            string prior=vm.Error;
            bool fail=true;
            vm.PropertyChanged+=(_,_)=>
            {
                if(fail && vm.IsBusy)throw new System.IO.IOException("Observer failure");
            };
            await vm.ConfirmAsync();
            Assert.Equal(retry?1:0,backend.Operations.Count);
            Assert.Equal(retry,vm.HasUnverifiedCommit);
            Assert.False(vm.IsBusy);Assert.Null(vm.Receipt);
            if(retry)
            {
                Assert.Same(approved,vm.Preview);Assert.Equal(prior,vm.Error);
                Assert.False(vm.CanClose);
                fail=false;backend.Lose=false;await vm.ConfirmAsync();
                Assert.Equal(2,backend.Operations.Count);
                Assert.Equal(backend.Operations[0],backend.Operations[1]);
                Assert.NotNull(vm.Receipt);
            }
            else {Assert.Null(vm.Preview);Assert.True(vm.CanEdit);Assert.True(vm.Close());}
        }
    }

    private static readonly NativeIdentity Admin=new("USR-1","owner",UserRole.GeneralAdministration,"A");
    private sealed class Probe:INativeAdministrativeCatchUpBackend,INativeClosedDayPolicyBackend
    {
        public int Previews;
        public bool Lose;
        public List<string> Operations=[];
        public Task<NativeAdministrativeCatchUpPreview> PreviewCatchUpAsync(NativeIdentity actor,NativeAdministrativeCatchUpRequest request,CancellationToken ct=default)
        {
            Previews++;return Task.FromResult(new NativeAdministrativeCatchUpPreview(request,new string('a',64),new string('b',64),5,12,true));
        }
        public Task<NativeAdministrativeCatchUpReceipt> CommitCatchUpAsync(NativeIdentity actor,NativeAdministrativeCatchUpPreview approved,string operationId,CancellationToken ct=default)
        {
            Operations.Add(operationId);if(Lose)throw new System.IO.IOException("Lost reply");
            return Task.FromResult(new NativeAdministrativeCatchUpReceipt(approved.Request.BusinessDate,5,5,"تم الاستدراك",true));
        }
        public Task<NativeClosedDayPolicyReceipt> SetClosedDayPolicyAsync(NativeIdentity actor,NativeClosedDayPolicyRequest approved,string operationId,CancellationToken ct=default)
        {
            Operations.Add(operationId);if(Lose)throw new System.IO.IOException("Lost reply");
            return Task.FromResult(new NativeClosedDayPolicyReceipt(approved.Enabled));
        }
    }
}
