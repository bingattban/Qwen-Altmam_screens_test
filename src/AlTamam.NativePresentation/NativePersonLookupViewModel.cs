using System.ComponentModel;
using System.IO;
using System.Windows.Input;
using AlTamam.Domain.Policies;

namespace AlTamam.NativePresentation;

// Screen_064: independent read-only lookup, never an approval or a write target.
public interface INativePersonLookupReader
{
    Task<IReadOnlyList<NativePersonLookupRow>> SearchPeopleAsync(
        NativeIdentity actor, string term, CancellationToken ct=default);
}

public sealed record NativePersonLookupRow(string PersonId,string ServiceNumberA,
    string Name,string SiteName,int OrganizationalStatus)
{
    public string StatusLabel=>OrganizationalStatus switch
    {
        1=>"على القوة",2=>"منقول خارجيا",3=>"مفصول",4=>"مؤرشف",_=>"غير معروف"
    };
    public bool IsValid=>PersonId is {Length:>=3 and <=128} && !PersonId.Any(char.IsControl) &&
        !string.IsNullOrWhiteSpace(ServiceNumberA) && !string.IsNullOrWhiteSpace(Name) &&
        !string.IsNullOrWhiteSpace(SiteName) && OrganizationalStatus is >=1 and <=4;
}

public sealed class NativePersonLookupViewModel : INotifyPropertyChanged
{
    private INativePersonLookupReader? _reader;
    private Func<NativeIdentity?>? _liveActor;
    private NativeIdentity? _actor;
    private CancellationTokenSource? _pending;
    private long _generation;
    private bool _busy;
    private string _term="",_notice="";
    private IReadOnlyList<NativePersonLookupRow> _rows=[];

    public NativePersonLookupViewModel()
    {
        OpenCommand=new NativeCommand(_=>Open(),_=>CanOpen);
        CloseCommand=new NativeCommand(_=>Close(),_=>_actor is not null);
        SearchCommand=new NativeCommand(_=>_=SearchAsync(),_=>IsOpen && !_busy && ValidTerm(_term.Trim()));
    }

    public ICommand OpenCommand {get;}
    public ICommand CloseCommand {get;}
    public ICommand SearchCommand {get;}
    public event PropertyChangedEventHandler? PropertyChanged;
    public bool CanOpen=>_reader is not null && _actor is null && _liveActor?.Invoke() is {} actor &&
        RoleAuthorizationPolicy.CanPerformStandardOperations(actor.Role);
    public bool IsOpen=>_actor is {} actor && _liveActor?.Invoke()==actor &&
        RoleAuthorizationPolicy.CanPerformStandardOperations(actor.Role);
    public bool IsBusy=>IsOpen && _busy;
    public IReadOnlyList<NativePersonLookupRow> Rows=>IsOpen?_rows:[];
    public string Notice=>IsOpen?_notice:"";
    public string Term
    {
        get=>IsOpen?_term:"";
        set
        {
            if(!IsOpen || _term==(value??""))return;
            Invalidate();
            _term=value??"";
            Notify();
        }
    }
    internal static bool ValidTerm(string term)=>term.Length is >=1 and <=100 && !term.Any(char.IsControl);
    public void Attach(INativePersonLookupReader reader,Func<NativeIdentity?> liveActor)
    {
        if(_reader is not null)throw new InvalidOperationException("Lookup already attached.");
        _reader=reader;_liveActor=liveActor;Notify();
    }
    public void Open()
    {
        if(!CanOpen)return;
        var actor=_liveActor?.Invoke();
        if(actor is null || !RoleAuthorizationPolicy.CanPerformStandardOperations(actor.Role))return;
        Invalidate();
        _actor=actor;_term="";
        _notice="أدخل اسما أو رقما (ع) للبحث. النتائج للقراءة فقط.";
        Notify();
    }
    private void Invalidate()
    {
        ++_generation;
        _rows=[];_notice="";_busy=false;
        var pending=_pending;_pending=null;
        pending?.Cancel();
    }
    public void Close()
    {
        _actor=null;_term="";
        Invalidate();Notify();
    }
    public void NotifySessionChanged()
    {
        if(_actor is not null && !IsOpen)Close();
        else Notify();
    }
    public async Task SearchAsync(CancellationToken ct=default)
    {
        if(!IsOpen || _busy || _reader is null || _actor is not {} actor)return;
        Invalidate();
        var term=_term.Trim();
        if(!ValidTerm(term))
        {
            _notice="أدخل اسما أو رقما (ع) من 1 إلى 100 حرف دون أحرف التحكم.";
            Notify();return;
        }
        long generation=_generation;
        using var linked=CancellationTokenSource.CreateLinkedTokenSource(ct);
        _pending=linked;_busy=true;
        try
        {
            Notify();
            if(generation!=_generation)return;
            if(!IsOpen || _actor!=actor){Close();return;}
            if(linked.IsCancellationRequested)return;
            var rows=await _reader.SearchPeopleAsync(actor,term,linked.Token);
            if(generation!=_generation)return;
            if(!IsOpen || _actor!=actor){Close();return;}
            if(linked.IsCancellationRequested)return;
            if(rows is null || rows.Count>50 || rows.Any(r=>r is null || !r.IsValid) ||
                rows.Select(r=>r.PersonId).Distinct(StringComparer.Ordinal).Count()!=rows.Count)
                throw new InvalidDataException("Invalid canonical person lookup.");
            _rows=Array.AsReadOnly(rows.ToArray());
            _notice=rows.Count==0?"لا توجد نتائج مطابقة.":$"تم عرض {rows.Count} نتيجة (الحد 50).";
        }
        catch
        {
            if(generation!=_generation)return;
            if(!IsOpen || _actor!=actor){Close();return;}
            if(!linked.IsCancellationRequested)
                _notice="تعذر البحث في السجل المعتمد؛ لم تعرض أي نتائج سابقة.";
        }
        finally
        {
            if(generation==_generation)
            {
                _pending=null;_busy=false;Notify();
            }
        }
    }
    private void Notify()
    {
        foreach(string name in new[]{nameof(CanOpen),nameof(IsOpen),nameof(IsBusy),
            nameof(Term),nameof(Notice),nameof(Rows)})
            PropertyChanged?.Invoke(this,new PropertyChangedEventArgs(name));
        foreach(var command in new[]{OpenCommand,CloseCommand,SearchCommand})
            ((NativeCommand)command).NotifyAvailabilityChanged();
    }
}
