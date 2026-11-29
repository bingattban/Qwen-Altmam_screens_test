using System.IO;
using AlTamam.Domain.Enums;
using AlTamam.NativePresentation;
using Xunit;

namespace AlTamam.UnitTests;

public sealed class NativeRosterRemovalCommitPhase12Tests
{
    private static readonly NativeIdentity Actor=new("USR-1","owner",UserRole.GeneralAdministration,"NONCE-A");
    private static string Today=>DateTime.Today.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture);
    private static NativePersonnelDisplayRow[] Rows()=>[
        new(1,"P-1","12345","","أحمد","المركز","على القوة",true,2,[]),
        new(2,"P-2","12346","","سالم","المركز","على القوة",true,3,[])];
    private static NativeRosterRemovalViewModel Open(Probe b,Func<NativeIdentity?> live,NativePersonnelDisplayRow[] rows)
    {
        var vm=new NativeRosterRemovalViewModel();
        vm.AttachBackend(b,live,row=>rows.Any(x=>ReferenceEquals(x,row)));
        vm.Open(rows);return vm;
    }

    [Fact]
    public async Task Nothing_selected_automatically_and_two_explicit_approvals_required()
    {
        var b=new Probe();NativeIdentity? live=Actor;var vm=Open(b,()=>live,Rows());
        Assert.True(vm.IsOpen);Assert.Equal(0,vm.SelectedCount);
        Assert.Empty(vm.CompletionMessage);
        Assert.False(vm.CanPreview);Assert.False(vm.CanConfirm);
        vm.Options[1].IsSelected=true;vm.Reason="قرار إداري موثق";
        await vm.PreviewAsync();Assert.Equal(0,b.Commits);
        Assert.False(vm.CanConfirm);vm.IdentityReviewed=true;
        Assert.False(vm.CanConfirm);vm.AccountSuspensionAcknowledged=true;
        Assert.True(vm.CanConfirm);await vm.ConfirmAsync();
        Assert.Equal(1,b.Commits);Assert.Equal(new[]{"P-2"},vm.Receipt!.ArchivedPersonIds);
        await vm.ConfirmAsync();Assert.Equal(1,b.Commits);
        Assert.Contains("تمت أرشفة 1 فرد",vm.CompletionMessage);
        live=Actor with{SessionNonce="NEW"};
        Assert.Null(vm.Receipt);Assert.Empty(vm.CompletionMessage);
    }

    [Fact]
    public async Task Changed_selection_or_reason_invalidates_review_and_blocker_denies_entire_batch()
    {
        var b=new Probe();var vm=Open(b,()=>Actor,Rows());
        vm.Options[0].IsSelected=true;vm.Reason="قرار إداري موثق";
        await vm.PreviewAsync();vm.IdentityReviewed=true;vm.AccountSuspensionAcknowledged=true;
        Assert.True(vm.CanConfirm);vm.Reason="قرار إداري آخر";
        Assert.Null(vm.Preview);Assert.False(vm.CanConfirm);
        b.Block=true;vm.Options[1].IsSelected=true;await vm.PreviewAsync();
        vm.IdentityReviewed=true;vm.AccountSuspensionAcknowledged=true;
        Assert.False(vm.CanConfirm);await vm.ConfirmAsync();Assert.Equal(0,b.Commits);
    }

    [Fact]
    public async Task Ambiguous_receipt_blocks_reopen_and_replay_in_same_session()
    {
        var rows=Rows();var b=new Probe{Forged=true};var vm=Open(b,()=>Actor,rows);
        vm.Options[0].IsSelected=true;vm.Reason="قرار إداري موثق";
        await vm.PreviewAsync();vm.IdentityReviewed=true;vm.AccountSuspensionAcknowledged=true;
        await vm.ConfirmAsync();Assert.Null(vm.Receipt);Assert.True(vm.HasUnverifiedCommit);
        Assert.Empty(vm.CompletionMessage);
        Assert.False(vm.CanConfirm);vm.Close();vm.Open(rows);
        Assert.False(vm.IsOpen);Assert.Equal(1,b.Commits);
    }

    [Fact]
    public async Task Supervisor_and_replaced_session_cannot_commit()
    {
        var rows=Rows();var b=new Probe();NativeIdentity? live=Actor with{Role=UserRole.Supervisor};
        var vm=Open(b,()=>live,rows);Assert.False(vm.IsOpen);
        live=Actor;vm.Open(rows);vm.Options[0].IsSelected=true;vm.Reason="قرار إداري موثق";
        await vm.PreviewAsync();vm.IdentityReviewed=true;vm.AccountSuspensionAcknowledged=true;
        live=Actor with{SessionNonce="NEW"};Assert.False(vm.CanConfirm);
        await vm.ConfirmAsync();Assert.Equal(0,b.Commits);
        vm.ForceCancel();Assert.Empty(vm.Options);Assert.Null(vm.Preview);
    }

    [Theory]
    [InlineData("preview","clear")]
    [InlineData("preview","session")]
    [InlineData("preview","scope")]
    [InlineData("preview","cancel")]
    [InlineData("confirm","clear")]
    [InlineData("confirm","session")]
    [InlineData("confirm","scope")]
    [InlineData("confirm","cancel")]
    public async Task Removal_admission_after_notification_never_dispatches_invalidated_request(string stage,string change)
    {
        var b=new Probe();var rows=Rows();NativeIdentity? live=Actor;
        bool current=true;
        var vm=new NativeRosterRemovalViewModel();
        vm.AttachBackend(b,()=>live,row=>current && rows.Any(x=>ReferenceEquals(x,row)));
        vm.Open(rows);vm.Options[0].IsSelected=true;vm.Reason="قرار إداري موثق";
        if(stage=="confirm")
        {
            await vm.PreviewAsync();
            vm.IdentityReviewed=true;vm.AccountSuspensionAcknowledged=true;
            Assert.True(vm.CanConfirm);
        }
        using var ct=new CancellationTokenSource();
        bool observed=false;
        vm.PropertyChanged+=(_,_) =>
        {
            if(observed || !vm.IsBusy)return;
            observed=true;
            if(change=="clear")vm.ForceCancel();
            else if(change=="session")live=Actor with {SessionNonce="NEW"};
            else if(change=="scope")current=false;
            else ct.Cancel();
        };
        if(stage=="preview")await vm.PreviewAsync(ct.Token);
        else await vm.ConfirmAsync(ct.Token);
        Assert.True(observed);
        Assert.Equal(stage=="confirm"?1:0,b.Previews);
        Assert.Equal(0,b.Commits);
        Assert.False(vm.IsBusy);Assert.False(vm.HasUnverifiedCommit);
        Assert.Null(vm.Preview);Assert.Null(vm.Receipt);
        vm.ForceCancel();live=Actor;current=true;
        vm.Open(rows);Assert.True(vm.IsOpen);
    }

    private sealed class Probe:INativeRosterRemovalBackend
    {
        public int Commits,Previews;public bool Block,Forged;
        public Task<NativeRosterRemovalPreview> PreviewRosterRemovalAsync(NativeIdentity actor,IReadOnlyList<NativeRosterRemovalMember> members,CancellationToken ct=default)
        {
            Previews++;
            return Task.FromResult(new NativeRosterRemovalPreview(Today,new string('a',64),members.Sum(x=>x.Revision),
                members.Select(x=>new NativeRosterRemovalCandidate(x,1,5,Block?"غير مؤهل":null)).ToArray()){SessionNonce=actor.SessionNonce});
        }
        public Task<NativeRosterRemovalReceipt> CommitRosterRemovalAsync(NativeIdentity actor,NativeRosterRemovalPreview preview,string reason,string operationId,CancellationToken ct=default)
        {
            Commits++;
            return Task.FromResult(new NativeRosterRemovalReceipt(preview.BusinessDate,preview.PreviewToken,
                Forged?new[]{"P-OTHER"}:preview.Candidates.Select(x=>x.Member.PersonId).ToArray()));
        }
    }
}
