using AlTamam.Domain.Enums;
using AlTamam.NativePresentation;
using Xunit;

namespace AlTamam.UnitTests;

public sealed class NativeAuditEditPhase11Tests
{
    private static readonly NativeIdentity Admin=new("USR-1","admin",UserRole.GeneralAdministration,"NONCE-A");
    private static readonly NativeAuditRow Row=new("AUD-1",1,"SITE_CREATE","إضافة موقع","admin","المركز",
        "الوصف","الوصف","", "2026-01-01","2026-01-01T10:00:00Z","تم الاعتماد",new string('a',64),false,0);
    private static readonly NativeAuditDetail Detail=new(Row.AuditEventId,Row.OperationCode,Row.OperationName,
        "USR-1","admin","","Site","SITE-1",Row.TargetDisplay,Row.RawDescription,Row.Reason,
        Row.EffectiveLocalDate,Row.ExecutedAtUtc,"COR-1",Row.EventHash,"GENESIS",null,null,false,0,true);
    private static NativeAuditEditRequest Request()=>new(Row,Detail,"وصف جديد","توضيح الوصف",Guid.NewGuid().ToString("N"));
    private static NativeAuditEditReceipt Receipt(NativeAuditEditRequest request)=>new(
        request.Row.AuditEventId,"AUD-2",new(0,false,Row.Description),new(1,request.Hide,request.Description),true);

    [Fact]
    public void Edit_request_and_receipt_enforce_identity_role_revision_and_raw_evidence()
    {
        var request=Request();
        Assert.True(request.IsValid(Admin.Role));
        Assert.True(request.IsValid(UserRole.OrdinaryAdministration));
        Assert.False(request.IsValid(UserRole.Supervisor));
        Assert.False((request with { Detail=Detail with { ChainValid=false } }).IsValid(Admin.Role));
        Assert.False((request with { Description=Row.Description }).IsValid(Admin.Role));
        Assert.False((request with { Reason=" " }).IsValid(Admin.Role));
        Assert.False((request with { OperationId="short" }).IsValid(Admin.Role));
        var receipt=Receipt(request);
        Assert.True(receipt.Matches(request));
        Assert.False((receipt with { OperationAuditEventId=Row.AuditEventId }).Matches(request));
        Assert.False((receipt with { RawEvidenceUntouched=false }).Matches(request));
        Assert.False((receipt with { Before=receipt.Before with { Description="مزور" } }).Matches(request));
        Assert.False((receipt with { After=receipt.After with { Version=2 } }).Matches(request));
        Assert.False((receipt with { After=receipt.After with { IsTombstoned=true } }).Matches(request));
    }

    [Fact]
    public async Task Edit_review_requires_explicit_preview_and_retries_identical_operation()
    {
        var backend=new Backend();
        var review=new NativeAuditEditReview();
        Assert.True(review.Open(backend,Admin,Row,Detail,()=>Admin,()=>Row,()=>Detail));
        review.Description="وصف جديد";
        review.Reason="توضيح الوصف";
        await review.ConfirmAsync();
        Assert.Empty(backend.Requests);
        review.Preview();
        Assert.NotNull(review.Prepared);
        review.Reason="سبب آخر";
        Assert.Null(review.Prepared);
        review.Preview();
        backend.Fail=true;
        await review.ConfirmAsync();
        Assert.True(review.HasUnverifiedCommit);
        Assert.False(review.CanEdit);
        Assert.False(review.Close());
        var first=Assert.Single(backend.Requests);
        review.Description="محاولة تغيير";
        backend.Fail=false;
        await review.ConfirmAsync();
        Assert.Equal(first,backend.Requests[1]);
        Assert.NotNull(review.Receipt);
        Assert.False(review.HasUnverifiedCommit);
        Assert.True(review.Close());
    }

    [Fact]
    public async Task Edit_review_rejects_forged_receipt_and_definitive_stale_version()
    {
        var backend=new Backend { Forged=true };
        var review=new NativeAuditEditReview();
        Assert.True(review.Open(backend,Admin,Row,Detail,()=>Admin,()=>Row,()=>Detail));
        review.Description="وصف جديد"; review.Reason="توضيح الوصف"; review.Preview();
        await review.ConfirmAsync();
        Assert.Null(review.Receipt);
        Assert.True(review.HasUnverifiedCommit);
        backend.Forged=false; backend.Stale=true;
        await review.ConfirmAsync();
        Assert.True(review.NeedsReload);
        Assert.False(review.HasUnverifiedCommit);
        Assert.True(review.Close());
    }

    [Fact]
    public async Task Edit_review_scrubs_pending_result_on_session_teardown()
    {
        var backend=new Backend();
        var review=new NativeAuditEditReview();
        NativeIdentity? actor=Admin;
        Assert.True(review.Open(backend,Admin,Row,Detail,()=>actor,()=>Row,()=>Detail));
        review.Description="وصف جديد"; review.Reason="توضيح الوصف"; review.Preview();
        var pending=new TaskCompletionSource<NativeAuditEditReceipt>(TaskCreationOptions.RunContinuationsAsynchronously);
        backend.Pending=pending.Task;
        var task=review.ConfirmAsync();
        Assert.True(review.IsBusy);
        actor=null;
        review.ForceClear();
        pending.SetResult(Receipt(Assert.Single(backend.Requests)));
        await task;
        Assert.False(review.IsOpen);
        Assert.False(review.IsBusy);
        Assert.Null(review.Receipt);
        Assert.Null(review.Prepared);
    }

    [Fact]
    public async Task Page_edit_freezes_filters_and_reloads_after_verified_receipt()
    {
        var backend=new Backend();
        var vm=new NativeAuditPageViewModel();
        vm.AttachReader(backend,()=>Admin);
        await vm.SearchAsync();
        await vm.OpenDetailAsync(Assert.Single(vm.Rows));
        Assert.True(vm.CanOpenEdit);
        vm.OpenEdit();
        Assert.True(vm.Edit.IsOpen);
        vm.Term="محاولة بحث";
        Assert.Equal("",vm.Term);
        await vm.RefreshAsync();
        vm.CloseDetail();
        Assert.NotNull(vm.Detail);
        Assert.Equal(1,backend.ListReads);
        vm.Edit.Description="وصف جديد";
        vm.Edit.Reason="توضيح الوصف";
        vm.Edit.Preview();
        await vm.Edit.ConfirmAsync();
        Assert.NotNull(vm.Edit.Receipt);
        await vm.CloseEditAsync();
        Assert.False(vm.Edit.IsOpen);
        Assert.Null(vm.Detail);
        Assert.Equal(2,backend.ListReads);
    }

    [Fact]
    public void Hide_intent_requires_reason_visible_verified_row_and_unchanged_description()
    {
        var request=Request() with { Hide=true,Description=Row.Description };
        Assert.True(request.IsValid(Admin.Role));
        Assert.True(request.IsValid(UserRole.OrdinaryAdministration));
        Assert.False(request.IsValid(UserRole.Supervisor));
        Assert.False((request with { Reason="" }).IsValid(Admin.Role));
        Assert.False((request with { Description="استبدال النص" }).IsValid(Admin.Role));
        Assert.False((request with { Detail=Detail with { ChainValid=false } }).IsValid(Admin.Role));
        var hidden=Row with { IsTombstoned=true,OverlayVersion=1 };
        Assert.False((request with { Row=hidden,Detail=Detail with { IsTombstoned=true,OverlayVersion=1 } }).IsValid(Admin.Role));
        var receipt=Receipt(request);
        Assert.True(receipt.Matches(request));
        Assert.False((receipt with { After=receipt.After with { IsTombstoned=false } }).Matches(request));
        Assert.False((receipt with { After=receipt.After with { Description="تغيير" } }).Matches(request));
        Assert.False((receipt with { OperationAuditEventId=Row.AuditEventId }).Matches(request));
    }

    [Fact]
    public async Task Hide_review_uses_distinct_canonical_action_and_exact_retry()
    {
        var backend=new Backend();
        var review=new NativeAuditEditReview();
        Assert.True(review.Open(backend,Admin,Row,Detail,()=>Admin,()=>Row,()=>Detail,hide:true));
        Assert.True(review.IsHide);
        review.Description="محاولة تغيير";
        Assert.Equal(Row.Description,review.Description);
        await review.ConfirmAsync();
        Assert.Empty(backend.Requests);
        review.Preview();
        Assert.Null(review.Prepared);
        review.Reason="سبب الإخفاء";
        review.Preview();
        Assert.True(review.Prepared!.Hide);
        backend.Fail=true;
        await review.ConfirmAsync();
        Assert.True(review.HasUnverifiedCommit);
        Assert.False(review.Close());
        var first=Assert.Single(backend.Requests);
        review.Reason="سبب مختلف";
        backend.Fail=false;
        await review.ConfirmAsync();
        Assert.Equal(first,backend.Requests[1]);
        Assert.Equal(2,backend.HideCalls);
        Assert.Equal(0,backend.EditCalls);
        Assert.True(review.Receipt!.After.IsTombstoned);
        Assert.True(review.Close());
        Assert.False(review.IsHide);
    }

    [Fact]
    public async Task Page_hide_cannot_overlap_edit_and_refreshes_only_after_verified_receipt()
    {
        var backend=new Backend();
        var vm=new NativeAuditPageViewModel();
        vm.AttachReader(backend,()=>Admin);
        await vm.SearchAsync();
        await vm.OpenDetailAsync(Assert.Single(vm.Rows));
        Assert.True(vm.CanOpenHide);
        vm.OpenHide();
        Assert.True(vm.Edit.IsHide);
        Assert.False(vm.CanOpenEdit);
        vm.OpenEdit();
        Assert.True(vm.Edit.IsHide);
        vm.Edit.Reason="سبب الإخفاء";
        vm.Edit.Preview();
        await vm.Edit.ConfirmAsync();
        Assert.True(vm.Edit.Receipt!.After.IsTombstoned);
        await vm.CloseEditAsync();
        Assert.False(vm.Edit.IsOpen);
        Assert.Null(vm.Detail);
        Assert.Equal(2,backend.ListReads);
    }

    [Theory]
    [InlineData(false,"clear")]
    [InlineData(false,"session")]
    [InlineData(false,"row")]
    [InlineData(false,"detail")]
    [InlineData(false,"cancel")]
    [InlineData(true,"clear")]
    [InlineData(true,"session")]
    [InlineData(true,"row")]
    [InlineData(true,"detail")]
    [InlineData(true,"cancel")]
    public async Task Audit_confirmation_rechecks_context_after_notification(bool hide,string change)
    {
        var backend=new Backend();
        var review=new NativeAuditEditReview();
        NativeIdentity? actor=Admin;
        NativeAuditRow? row=Row;
        NativeAuditDetail? detail=Detail;
        Assert.True(review.Open(backend,Admin,Row,Detail,()=>actor,()=>row,()=>detail,hide));
        if(!hide) review.Description="وصف جديد";
        review.Reason="سبب المراجعة"; review.Preview();
        Assert.True(review.CanConfirm);
        using var ct=new CancellationTokenSource();
        bool observed=false;
        review.PropertyChanged+=(_,_) =>
        {
            if(observed || !review.IsBusy) return;
            observed=true;
            if(change=="clear") review.ForceClear();
            else if(change=="session") actor=Admin with { SessionNonce="NEW" };
            else if(change=="row") row=null;
            else if(change=="detail") detail=null;
            else ct.Cancel();
        };
        await review.ConfirmAsync(ct.Token);
        Assert.True(observed);
        Assert.Empty(backend.Requests);
        Assert.False(review.IsBusy);
        Assert.False(review.HasUnverifiedCommit);
        Assert.Null(review.Prepared); Assert.Null(review.Receipt);
        Assert.Equal(change is not ("clear" or "session"),review.NeedsReload);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Audit_cancelled_retry_retains_exact_unverified_intent(bool hide)
    {
        var backend=new Backend { Fail=true };
        var review=new NativeAuditEditReview();
        Assert.True(review.Open(backend,Admin,Row,Detail,()=>Admin,()=>Row,()=>Detail,hide));
        if(!hide) review.Description="وصف جديد";
        review.Reason="سبب المراجعة"; review.Preview();
        await review.ConfirmAsync();
        var original=Assert.Single(backend.Requests);
        var error=review.Error;
        using var ct=new CancellationTokenSource();
        review.PropertyChanged+=(_,_) => { if(review.IsBusy) ct.Cancel(); };
        await review.ConfirmAsync(ct.Token);
        Assert.Single(backend.Requests);
        Assert.Same(original,review.Prepared);
        Assert.Equal(error,review.Error);
        Assert.True(review.HasUnverifiedCommit);
        Assert.False(review.Close());
        backend.Fail=false;
        await review.ConfirmAsync();
        Assert.Equal(original,backend.Requests[1]);
        Assert.NotNull(review.Receipt);
    }

    private sealed class Backend : INativeAuditEditBackend, INativeAuditReader, INativeAuditDetailReader
    {
        public List<NativeAuditEditRequest> Requests=[];
        public bool Fail,Forged,Stale;
        public int ListReads,HideCalls,EditCalls;
        public Task<NativeAuditSnapshot> ReadAuditAsync(NativeIdentity actor,NativeAuditFilter filter,CancellationToken ct=default)
        {
            ListReads++;
            return Task.FromResult(new NativeAuditSnapshot(filter,1,false,[Row]));
        }
        public Task<NativeAuditDetail> ReadAuditDetailAsync(NativeIdentity actor,NativeAuditRow row,CancellationToken ct=default)
            =>Task.FromResult(Detail);
        public Task<NativeAuditEditReceipt>? Pending;
        public Task<NativeAuditEditReceipt> EditAuditDescriptionAsync(NativeIdentity actor,NativeAuditEditRequest request,CancellationToken ct=default)
        {
            EditCalls++;
            Assert.False(request.Hide);
            return Apply(request);
        }
        public Task<NativeAuditEditReceipt> HideAuditEntryAsync(NativeIdentity actor,NativeAuditEditRequest request,CancellationToken ct=default)
        {
            HideCalls++;
            Assert.True(request.Hide);
            return Apply(request);
        }
        private Task<NativeAuditEditReceipt> Apply(NativeAuditEditRequest request)
        {
            Requests.Add(request);
            if(Fail) throw new IOException("response lost");
            if(Stale) throw new NativeAuditEditStaleException();
            return Pending??Task.FromResult(Forged?Receipt(request) with { RawEvidenceUntouched=false }:Receipt(request));
        }
    }
}
