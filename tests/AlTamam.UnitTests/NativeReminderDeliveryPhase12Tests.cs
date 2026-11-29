using AlTamam.Domain.Enums;
using AlTamam.NativePresentation;
using Xunit;

namespace AlTamam.UnitTests;

public sealed class NativeReminderDeliveryPhase12Tests
{
    private static readonly NativeIdentity Actor=new("USR-1","admin",UserRole.GeneralAdministration,"REMINDER-NONCE");
    private static NativeReminderNotice Notice()=>new(new("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa","تنبيه","موضوع","2026-12-01T10:30",null,true,false),false);
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Due_reminder_acknowledgement_requires_current_notice(bool snooze)
    {
        var backend=new Backend();var vm=new NativeReminderDeliveryViewModel();
        vm.Attach(backend,()=>Actor,()=>true);
        await vm.PollAsync();Assert.True(vm.HasNotice);
        await vm.AcknowledgeAsync(snooze);Assert.False(vm.HasNotice);
        Assert.Equal(1,backend.Acks);Assert.Equal(snooze,backend.Snooze);
        await vm.AcknowledgeAsync(snooze);Assert.Equal(1,backend.Acks);
    }
    [Theory]
    [InlineData("clear")]
    [InlineData("session")]
    [InlineData("cancel")]
    [InlineData("blocked")]
    public async Task Due_reminder_revoked_acknowledgement_does_not_dispatch(string change)
    {
        var backend=new Backend();var vm=new NativeReminderDeliveryViewModel();
        NativeIdentity? actor=Actor;bool allowed=true;
        vm.Attach(backend,()=>actor,()=>allowed);
        await vm.PollAsync();using var ct=new CancellationTokenSource();bool observed=false;
        vm.PropertyChanged+=(_,_)=>{
            if(!vm.IsBusy || observed)return;observed=true;
            if(change=="clear")vm.Clear();
            else if(change=="session")actor=Actor with {SessionNonce="OTHER"};
            else if(change=="cancel")ct.Cancel();
            else allowed=false;
        };
        await vm.AcknowledgeAsync(false,ct.Token);Assert.Equal(0,backend.Acks);
    }
    [Fact]
    public async Task Lost_acknowledgement_requires_fresh_poll_not_automatic_replay()
    {
        var backend=new Backend{Lose=true};var vm=new NativeReminderDeliveryViewModel();
        vm.Attach(backend,()=>Actor,()=>true);
        await vm.PollAsync();await vm.AcknowledgeAsync(false);
        Assert.False(vm.HasNotice);Assert.True(vm.HasStatus);Assert.NotEmpty(vm.Error);
        await vm.AcknowledgeAsync(false);Assert.Equal(1,backend.Acks);
        await vm.PollAsync();Assert.True(vm.HasNotice);Assert.Equal(1,backend.Acks);
    }
    [Fact]
    public async Task Late_poll_cannot_repaint_after_logout()
    {
        var backend=new Backend{Pending=new(TaskCreationOptions.RunContinuationsAsynchronously)};
        var vm=new NativeReminderDeliveryViewModel();vm.Attach(backend,()=>Actor,()=>true);
        var task=vm.PollAsync();vm.Clear();
        backend.Pending.SetResult(NativeReminderInbox.Freeze(Actor,[Notice()]));
        await task;Assert.False(vm.HasNotice);Assert.False(vm.IsBusy);
    }
    [Theory]
    [InlineData("completed")]
    [InlineData("undelivered")]
    [InlineData("duplicate")]
    public void Due_inbox_rejects_invalid_evidence(string change)
    {
        var n=Notice();if(change=="completed")n=n with {Item=n.Item with {Completed=true}};
        if(change=="undelivered")n=n with {Item=n.Item with {Delivered=false}};
        Assert.Throws<System.IO.InvalidDataException>(()=>NativeReminderInbox.Freeze(Actor,change=="duplicate"?[n,n]:[n]));
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Rejected_due_action_clears_stale_notice_but_shows_conflict(bool snooze)
    {
        var backend=new Backend{Reject=true};var vm=new NativeReminderDeliveryViewModel();
        vm.Attach(backend,()=>Actor,()=>true);
        await vm.PollAsync();await vm.AcknowledgeAsync(snooze);
        Assert.False(vm.HasNotice);Assert.True(vm.HasStatus);Assert.Contains("تعارض",vm.Error);
        await vm.AcknowledgeAsync(snooze);Assert.Equal(1,backend.Acks);
        await vm.PollAsync();Assert.True(vm.HasNotice);Assert.Empty(vm.Error);
        vm.Clear();Assert.False(vm.HasStatus);
    }
    private sealed class Backend:INativeReminderDelivery
    {
        public int Acks;public bool Snooze,Lose,Reject;
        public TaskCompletionSource<NativeReminderInbox>? Pending;
        public Task<NativeReminderInbox> PollRemindersAsync(NativeIdentity actor,CancellationToken ct=default)=>
            Pending?.Task??Task.FromResult(NativeReminderInbox.Freeze(actor,[Notice()]));
        public Task AcknowledgeReminderAsync(NativeIdentity actor,NativeReminderNotice notice,bool snooze,CancellationToken ct=default)
        { Acks++;Snooze=snooze;if(Reject)throw new NativeReminderRejectedException("ConflictStale");
          if(Lose)throw new System.IO.IOException("Lost reply");return Task.CompletedTask; }
    }
}
