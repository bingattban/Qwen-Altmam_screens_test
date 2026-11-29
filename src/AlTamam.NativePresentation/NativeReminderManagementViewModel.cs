using System.ComponentModel;
using System.Globalization;
using System.IO;

namespace AlTamam.NativePresentation;

/// <summary>Explicit local reminder review; no SQL or filesystem access.</summary>
public sealed class NativeReminderManagementViewModel:INotifyPropertyChanged
{
    private INativeReminderReader? _reader;
    private INativeReminderWriter? _writer;
    private Func<NativeIdentity?>? _live;
    private Func<bool>? _canEnter;
    private NativeIdentity? _actor,_uncertainActor;
    private NativeReminderCatalogue? _catalogue;
    private NativeReminderItem? _selected;
    private NativeReminderReview? _review;
    private CancellationTokenSource? _pending;
    private int _generation;
    private bool _open,_busy,_attempted;
    private string _name="",_subject="",_due="";
    public event PropertyChangedEventHandler? PropertyChanged;
    public bool IsOpen=>_open;
    public bool IsBusy=>_busy;
    public bool CanEdit=>_open && !_busy && !_attempted && Current && _catalogue is not null;
    public bool HasReview=>_review is not null;
    public bool CanConfirm=>CanEdit && _review is not null;
    public IReadOnlyList<NativeReminderItem> Items=>_catalogue?.Items??[];
    public string Error {get;private set;}="";
    public string Message {get;private set;}="";
    public string ReviewText=>_review is null?"":_review.Delete
        ? $"حذف التنبيه: {_review.Previous!.Name} — {_review.Previous.DueLocal} — {_review.Previous.Subject}"
        : (_review.Previous is null?"إضافة تنبيه جديد":"تعديل التنبيه: "+_review.Previous.Name+" — "+_review.Previous.DueLocal+" — "+_review.Previous.Subject)
          + $"\nالقيمة الجديدة: {_review.Name} — {_review.DueLocal}\n{_review.Subject}";
    public string Name {get=>_name;set{if(CanEdit && _name!=value){_name=value??"";Invalidate();}}}
    public string Subject {get=>_subject;set{if(CanEdit && _subject!=value){_subject=value??"";Invalidate();}}}
    public string DueLocal {get=>_due;set{if(CanEdit && _due!=value){_due=value??"";Invalidate();}}}
    public NativeReminderItem? Selected
    {
        get=>_selected;
        set
        {
            if(!CanEdit || ReferenceEquals(value,_selected) ||
                (value is not null && !Items.Any(x=>ReferenceEquals(x,value))))return;
            _selected=value;_name=value?.Name??"";_subject=value?.Subject??"";
            _due=value?.DueLocal??DefaultDue();Invalidate();
        }
    }
    private static string DefaultDue()=>DateTime.Now.AddMinutes(10).ToString("yyyy-MM-ddTHH:mm",CultureInfo.InvariantCulture);
    private bool Current=>_open && _actor is {} actor && _live?.Invoke()==actor;
    public NativeCommand OpenCommand {get;}
    public NativeCommand NewCommand {get;}
    public NativeCommand ReviewCommand {get;}
    public NativeCommand DeleteReviewCommand {get;}
    public NativeCommand ConfirmCommand {get;}
    public NativeCommand CloseCommand {get;}
    public NativeReminderManagementViewModel()
    {
        OpenCommand=new(_=>_ = OpenAsync(),_=>CanOpen);
        NewCommand=new(_=>NewDraft(),_=>CanEdit);
        ReviewCommand=new(_=>Prepare(false),_=>CanEdit);
        DeleteReviewCommand=new(_=>Prepare(true),_=>CanEdit && _selected is not null);
        ConfirmCommand=new(_=>_ = ConfirmAsync(),_=>CanConfirm);
        CloseCommand=new(_=>Clear(),_=>_open && !_busy);
    }
    private bool CanOpen=>!_open && _reader is not null && _writer is not null &&
        _canEnter?.Invoke()==true && _live?.Invoke() is {} actor && actor!=_uncertainActor;
    public void Attach(INativeReminderReader reader,INativeReminderWriter writer,Func<NativeIdentity?> live,Func<bool> canEnter)
    {
        if(_reader is not null)throw new InvalidOperationException("Reminder backend already attached.");
        _reader=reader;_writer=writer;_live=live;_canEnter=canEnter;OpenCommand.NotifyAvailabilityChanged();
    }
    public void NotifyEntry()=>OpenCommand.NotifyAvailabilityChanged();
    public async Task OpenAsync(CancellationToken ct=default)
    {
        if(ct.IsCancellationRequested || !CanOpen || _reader is null || _live?.Invoke() is not {} actor)return;
        int version=++_generation;_open=true;_busy=true;_actor=actor;
        using var linked=CancellationTokenSource.CreateLinkedTokenSource(ct);_pending=linked;
        try
        {
            Notify();
            if(version!=_generation)return;
            if(!Current || linked.IsCancellationRequested){Clear();return;}
            var catalogue=await _reader.ReadRemindersAsync(actor,linked.Token);
            if(version!=_generation)return;
            if(!Current || linked.IsCancellationRequested){Clear();return;}
            if(!catalogue.Matches(actor))throw new InvalidDataException("Invalid reminder actor.");
            _catalogue=catalogue;_due=DefaultDue();
        }
        catch
        {
            if(version==_generation)
            {
                if(!Current || linked.IsCancellationRequested)Clear();
                else Error="تعذرت قراءة التنبيهات؛ أغلق النافذة وأعد المحاولة.";
            }
        }
        finally{if(version==_generation){_pending=null;_busy=false;Notify();}}
    }
    public void NewDraft()
    {
        if(!CanEdit)return;
        _selected=null;_name="";_subject="";_due=DefaultDue();Invalidate();
    }
    private void Invalidate(){_review=null;Error="";Message="";Notify();}
    public void Prepare(bool delete)
    {
        if(!CanEdit || _catalogue is null)return;
        _review=NativeReminderReview.Prepare(_catalogue,_live?.Invoke(),_selected,delete,_name,_subject,_due,DateTime.Now);
        Error=_review is null?"راجع الاسم والمحتوى والموعد المستقبلي أو اختر التنبيه المطلوب حذفه.":"";
        Message="";Notify();
    }
    public async Task ConfirmAsync(CancellationToken ct=default)
    {
        if(ct.IsCancellationRequested || !CanConfirm || _review is not {} review ||
            _actor is not {} actor || _writer is null)return;
        int version=++_generation;
        using var linked=CancellationTokenSource.CreateLinkedTokenSource(ct);_pending=linked;_busy=true;Error="";
        try
        {
            Notify();
            if(version!=_generation)return;
            if(!Current){Clear();return;}
            if(linked.IsCancellationRequested || !ReferenceEquals(_review,review))
            { _review=null;Error="ألغيت المراجعة قبل الحفظ.";return; }
            _attempted=true;
            var saved=await _writer.CommitReminderAsync(actor,review,linked.Token);
            if(version!=_generation)return;
            if(!Current){Clear();return;}
            if(linked.IsCancellationRequested || !review.MatchesReceipt(saved,actor))
                throw new InvalidDataException("Unverified reminder receipt.");
            _catalogue=saved;_attempted=false;_review=null;_selected=null;
            _name="";_subject="";_due=DefaultDue();Message="تم حفظ التغيير والتحقق من القائمة.";
        }
        catch(NativeReminderRejectedException rejected) when(_attempted)
        {
            if(version==_generation)
            {
                if(!Current){Clear();return;}
                // The original service rejected before writing. Discard stale
                // evidence but do not lock a known-unsent operation.
                _attempted=false;_catalogue=null;_selected=null;_review=null;
                _name="";_subject="";_due="";Message="";
                Error=rejected.UserMessage+" أغلق النافذة وافتحها مجددا.";
            }
        }
        catch
        {
            if(version==_generation)
            {
                if(!Current){Clear();return;}
                if(_attempted)
                {
                    _uncertainActor=actor;
                    Error="لم يتم التحقق من نتيجة الحفظ؛ أغلق النافذة وسجّل الدخول مجددا لمراجعة القائمة. لا تكرر العملية.";
                }
                else Error="لم يرسل طلب الحفظ؛ أعد المراجعة.";
                _review=null;
            }
        }
        finally{if(version==_generation){_pending=null;_busy=false;Notify();}}
    }
    public void Clear()
    {
        if(_attempted && _actor is {} actor)_uncertainActor=actor;
        ++_generation;_pending?.Cancel();_pending=null;_open=false;_busy=false;_attempted=false;
        _actor=null;_catalogue=null;_selected=null;_review=null;_name="";_subject="";_due="";Error="";Message="";Notify();
    }
    private void Notify()
    {
        PropertyChanged?.Invoke(this,new PropertyChangedEventArgs(string.Empty));
        foreach(var command in new[]{OpenCommand,NewCommand,ReviewCommand,DeleteReviewCommand,ConfirmCommand,CloseCommand})
            command.NotifyAvailabilityChanged();
    }
}
