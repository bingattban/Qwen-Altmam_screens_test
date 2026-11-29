using System.ComponentModel;
using System.IO;
using AlTamam.Domain.Policies;

namespace AlTamam.NativePresentation;

public sealed class NativeCustomFieldValueViewModel:INotifyPropertyChanged
{
    public sealed class Field:INotifyPropertyChanged
    {
        private readonly NativeCustomFieldValueViewModel _owner;
        private string _value;
        internal Field(NativeCustomFieldValueViewModel owner,NativeCustomFieldValue original)
        { _owner=owner;Original=original;_value=original.Value; }
        internal NativeCustomFieldValue Original {get;}
        public string Caption=>Original.Caption;
        public string OldValue=>Original.Value;
        public string TypeLabel=>Original.FieldType switch {2=>"رقم",3=>"YYYY-MM-DD",4=>"نعم / لا",_=>"نص"};
        public string NewValue
        {
            get=>_value;
            set
            {
                if(!_owner.CanEdit || !_owner.Fields.Contains(this) || value==_value)return;
                _value=value??"";
                _owner.InvalidateReview();
                PropertyChanged?.Invoke(this,new(nameof(NewValue)));
            }
        }
        public event PropertyChangedEventHandler? PropertyChanged;
    }

    private INativeCustomFieldValueReader? _reader;
    private INativeCustomFieldValueWriter? _writer;
    private Func<NativeIdentity?>? _live;
    private Func<NativePersonnelDisplayRow,bool>? _onPage;
    private NativeIdentity? _actor,_uncertainActor;
    private NativePersonnelDisplayRow? _row;
    private NativeCustomFieldValueSnapshot? _snapshot;
    private NativeCustomFieldValueReview? _review;
    private CancellationTokenSource? _pending;
    private int _generation;
    private bool _open,_busy,_attempted;
    public bool IsOpen=>_open;
    public bool IsBusy=>_busy;
    public bool HasUnverifiedCommit=>_attempted && Receipt is null;
    public bool CanEdit=>_open && !_busy && !_attempted && _snapshot is not null && Current;
    public bool CanConfirm=>CanEdit && _review is not null;
    public bool HasReview=>_review is not null;
    public string PersonName=>_snapshot?.Name??"";
    public string PersonNumber=>_snapshot?.Number??"";
    public string Error {get;private set;}="";
    public string Completion=>Receipt is null?"":$"تم حفظ {Receipt.ChangedCount} قيمة والتحقق من إصدار السجل {Receipt.Revision}.";
    public NativeCustomFieldValueReceipt? Receipt {get;private set;}
    public IReadOnlyList<Field> Fields {get;private set;}=[];
    public IReadOnlyList<NativeCustomFieldValueChange> Changes=>_review?.Changes??[];
    private bool Current=>_open && _actor is {} actor && _live?.Invoke()==actor &&
        _row is {} row && _onPage?.Invoke(row)==true;
    public NativeCommand ReviewCommand {get;}
    public NativeCommand ConfirmCommand {get;}
    public NativeCommand CloseCommand {get;}
    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action? CommittedAndClosed;
    public NativeCustomFieldValueViewModel()
    {
        ReviewCommand=new(_=>Prepare(),_=>CanEdit);
        ConfirmCommand=new(_=>_ = ConfirmAsync(),_=>CanConfirm);
        CloseCommand=new(_=>Close(),_=>_open && !_busy);
    }
    public void Attach(INativeCustomFieldValueReader reader,INativeCustomFieldValueWriter writer,
        Func<NativeIdentity?> live,Func<NativePersonnelDisplayRow,bool> onPage)
    {
        if(_reader is not null)throw new InvalidOperationException("Already attached.");
        _reader=reader;_writer=writer;_live=live;_onPage=onPage;
    }
    public bool CanOpen(NativePersonnelDisplayRow? row)=>!_open && _reader is not null && _writer is not null &&
        row is {Active:true,StatusName:"على القوة",Revision:>=1} &&
        _live?.Invoke() is {} actor && actor!=_uncertainActor &&
        RoleAuthorizationPolicy.CanAccessUsersManagement(actor.Role) && _onPage?.Invoke(row)==true;
    public async Task OpenAsync(NativePersonnelDisplayRow row,CancellationToken ct=default)
    {
        if(ct.IsCancellationRequested || !CanOpen(row) || _live?.Invoke() is not {} actor || _reader is null)return;
        int version=++_generation;_row=row;_actor=actor;_open=true;_busy=true;
        using var linked=CancellationTokenSource.CreateLinkedTokenSource(ct);_pending=linked;
        try
        {
            Notify();
            if(version!=_generation)return;
            if(!Current || linked.IsCancellationRequested){ForceCancel();return;}
            var snapshot=await _reader.ReadCustomFieldValuesAsync(actor,row.PersonId,row.Revision,linked.Token);
            if(version!=_generation)return;
            if(!Current || linked.IsCancellationRequested){ForceCancel();return;}
            if(!snapshot.Matches(actor,row.PersonId,row.Revision) || snapshot.Name!=row.Name ||
                snapshot.Number!=row.ServiceNumberA)throw new InvalidDataException("Stale custom values.");
            _snapshot=snapshot;Fields=Array.AsReadOnly(snapshot.Fields.Select(f=>new Field(this,f)).ToArray());
            if(Fields.Count==0)Error="لا توجد أعمدة إضافية ظاهرة لهذا الفرد.";
        }
        catch
        {
            if(version==_generation)
            {
                if(!Current || linked.IsCancellationRequested)ForceCancel();
                else Error="تعذرت قراءة القيم المعتمدة؛ أغلق النافذة وحدّث الكشف.";
            }
        }
        finally{if(version==_generation){_pending=null;_busy=false;Notify();}}
    }
    private void InvalidateReview(){_review=null;Error="";Notify();}
    public void Prepare()
    {
        if(!CanEdit || _snapshot is null || _row is null)return;
        _review=NativeCustomFieldValueReview.Prepare(_snapshot,_live?.Invoke(),_row.PersonId,_row.Revision,
            Fields.Where(f=>f.NewValue!=f.OldValue).ToDictionary(f=>f.Original.ColumnId,f=>f.NewValue,StringComparer.Ordinal));
        Error=_review is null?"لا توجد قيم متغيرة صالحة؛ راجع نوع كل قيمة.":"";
        Notify();
    }
    public async Task ConfirmAsync(CancellationToken ct=default)
    {
        if(ct.IsCancellationRequested || !CanConfirm || _review is not {} review ||
            _actor is not {} actor || _writer is null || _reader is null)return;
        int version=++_generation;
        using var linked=CancellationTokenSource.CreateLinkedTokenSource(ct);_pending=linked;_busy=true;Error="";
        try
        {
            Notify();
            if(version!=_generation)return;
            if(!Current){ForceCancel();return;}
            if(linked.IsCancellationRequested || !ReferenceEquals(_review,review)){InvalidateReview();return;}
            var current=await _reader.ReadCustomFieldValuesAsync(actor,review.Snapshot.PersonId,review.Snapshot.Revision,linked.Token);
            if(version!=_generation)return;
            if(!Current){ForceCancel();return;}
            if(linked.IsCancellationRequested || !review.MatchesCurrent(current,actor) || !ReferenceEquals(_review,review))
            { _snapshot=null;Fields=[];_review=null;Error="تغيرت البيانات أو ألغيت المراجعة؛ أغلق النافذة وحدّث الكشف.";return; }
            _attempted=true;
            var receipt=await _writer.CommitCustomFieldValuesAsync(actor,review,Guid.NewGuid().ToString("N"),linked.Token);
            if(version!=_generation)return;
            if(!Current){ForceCancel();return;}
            if(linked.IsCancellationRequested || !receipt.Matches(review))throw new InvalidDataException("Unverified receipt.");
            Receipt=receipt;
        }
        catch
        {
            if(version==_generation)
            {
                if(!Current){ForceCancel();return;}
                if(_attempted)
                {
                    _uncertainActor=actor;
                    Error="لم يتم التحقق من نتيجة الحفظ؛ أغلق النافذة وراجع الكشف وسجل العمليات. لا تكرر العملية في هذه الجلسة.";
                }
                else
                {
                    _snapshot=null;Fields=[];_review=null;
                    Error="لم يرسل طلب الحفظ؛ أغلق النافذة وحدّث الكشف.";
                }
            }
        }
        finally{if(version==_generation){_pending=null;_busy=false;Notify();}}
    }
    public void Close()
    {
        if(!_open || _busy)return;
        bool refresh=_attempted;
        ForceCancel();
        if(refresh)CommittedAndClosed?.Invoke();
    }
    public void ForceCancel()
    {
        if(HasUnverifiedCommit && _actor is {} actor)_uncertainActor=actor;
        ++_generation;_pending?.Cancel();_pending=null;_open=false;_busy=false;_attempted=false;
        _actor=null;_row=null;_snapshot=null;_review=null;Fields=[];Receipt=null;Error="";
        Notify();
    }
    private void Notify()
    {
        PropertyChanged?.Invoke(this,new PropertyChangedEventArgs(string.Empty));
        ReviewCommand.NotifyAvailabilityChanged();ConfirmCommand.NotifyAvailabilityChanged();CloseCommand.NotifyAvailabilityChanged();
    }
}
