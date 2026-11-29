using System.ComponentModel;

namespace AlTamam.NativePresentation;

/// <summary>Session-scoped due alerts; no SQL or filesystem writes in presentation.</summary>
public sealed class NativeReminderDeliveryViewModel:INotifyPropertyChanged
{
    private INativeReminderDelivery? _backend;
    private Func<NativeIdentity?>? _live;
    private Func<bool>? _allowed;
    private NativeIdentity? _actor;
    private CancellationTokenSource? _pending;
    private int _generation;
    private bool _busy;
    private IReadOnlyList<NativeReminderNotice> _notices=[];
    public IReadOnlyList<NativeReminderNotice> Notices=>_notices;
    public NativeReminderNotice? CurrentNotice=>_notices.FirstOrDefault();
    public bool HasNotice=>CurrentNotice is not null;
    public bool HasStatus=>HasNotice || (Current && !string.IsNullOrEmpty(Error));
    public bool IsBusy=>_busy;
    public string Error {get;private set;}="";
    public NativeCommand DismissCommand {get;}
    public NativeCommand SnoozeCommand {get;}
    public event PropertyChangedEventHandler? PropertyChanged;
    public NativeReminderDeliveryViewModel()
    {
        DismissCommand=new(_=>_ = AcknowledgeAsync(false),_=>CanAcknowledge);
        SnoozeCommand=new(_=>_ = AcknowledgeAsync(true),_=>CanAcknowledge);
    }
    private bool Current=>_actor is {} actor && _live?.Invoke()==actor;
    private bool Allowed=>_allowed?.Invoke()==true;
    private bool CanAcknowledge=>!_busy && Current && Allowed && CurrentNotice is not null;
    public void Attach(INativeReminderDelivery backend,Func<NativeIdentity?> live,Func<bool> allowed)
    { _backend=backend;_live=live;_allowed=allowed; }
    public void NotifyAvailability()=>Notify();
    public async Task PollAsync(CancellationToken ct=default)
    {
        if(ct.IsCancellationRequested || _busy || !Allowed || _backend is null || _live?.Invoke() is not {} actor)return;
        if(_actor!=actor)Clear();
        _actor=actor;
        int version=++_generation;
        using var linked=CancellationTokenSource.CreateLinkedTokenSource(ct);
        _pending=linked;_busy=true;
        try
        {
            Notify();
            if(version!=_generation)return;
            if(!Current){Clear();return;}
            if(!Allowed || linked.IsCancellationRequested)return;
            var inbox=await _backend.PollRemindersAsync(actor,linked.Token);
            if(version!=_generation)return;
            if(!Current){Clear();return;}
            if(!Allowed || linked.IsCancellationRequested)return;
            if(inbox.Actor!=actor)throw new InvalidOperationException("Wrong reminder session.");
            _notices=inbox.Notices;Error="";
        }
        catch
        {
            if(version==_generation)
            {
                if(!Current)Clear();
                else { _notices=[];Error="تعذر تحديث التنبيهات المحلية."; }
            }
        }
        finally{if(version==_generation){_pending=null;_busy=false;Notify();}}
    }
    public async Task AcknowledgeAsync(bool snooze,CancellationToken ct=default)
    {
        if(ct.IsCancellationRequested || !CanAcknowledge || _backend is null ||
            _actor is not {} actor || CurrentNotice is not {} notice)return;
        int version=++_generation;
        using var linked=CancellationTokenSource.CreateLinkedTokenSource(ct);
        _pending=linked;_busy=true;
        bool dispatched=false;
        try
        {
            Notify();
            if(version!=_generation)return;
            if(!Current){Clear();return;}
            if(!Allowed || linked.IsCancellationRequested || !ReferenceEquals(CurrentNotice,notice))return;
            dispatched=true;
            await _backend.AcknowledgeReminderAsync(actor,notice,snooze,linked.Token);
            if(version!=_generation)return;
            if(!Current){Clear();return;}
            _notices=Array.AsReadOnly(_notices.Where(n=>n.Item.Id!=notice.Item.Id).ToArray());Error="";
        }
        catch(NativeReminderRejectedException rejected) when(dispatched)
        {
            if(version==_generation)
            {
                if(!Current)Clear();
                else { _notices=[];Error=rejected.UserMessage; }
            }
        }
        catch
        {
            if(version==_generation)
            {
                if(!Current)Clear();
                else if(dispatched)
                {
                    // Do not replay a lost acknowledgement; the next fresh poll determines current state.
                    _notices=[];Error="تعذر التحقق من نتيجة التنبيه؛ ستحدث القائمة من الملف المحفوظ.";
                }
            }
        }
        finally{if(version==_generation){_pending=null;_busy=false;Notify();}}
    }
    public void Clear()
    {
        ++_generation;_pending?.Cancel();_pending=null;_busy=false;_actor=null;_notices=[];Error="";Notify();
    }
    private void Notify()
    {
        PropertyChanged?.Invoke(this,new PropertyChangedEventArgs(string.Empty));
        DismissCommand.NotifyAvailabilityChanged();SnoozeCommand.NotifyAvailabilityChanged();
    }
}
