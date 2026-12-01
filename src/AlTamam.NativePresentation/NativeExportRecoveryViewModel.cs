using System.ComponentModel;
using AlTamam.Domain.Enums;

namespace AlTamam.NativePresentation;

// Presentation DTOs deliberately contain no absolute paths or file content.
public enum NativeExportObservation
{
    InvalidEvidence, OutsideApprovedDirectory, AuditConflict, Unavailable,
    NoFileObserved, WritingEvidence, MatchingTemporary, MatchingPublication,
    DifferentBytes, AmbiguousFiles
}
public sealed record NativeExportObservationRow(string OperationId,string FileName,NativeExportObservation Observation)
{
    public bool IsValid=>OperationId is not null && FileName is not null &&
        (Guid.TryParseExact(OperationId,"N",out _) ||
         (OperationId.Length==0 && Observation==NativeExportObservation.InvalidEvidence)) &&
        FileName.Length<=128 && !FileName.Any(char.IsControl) &&
        !FileName.Contains('/') && !FileName.Contains('\\') && !FileName.Contains(':') &&
        Enum.IsDefined(Observation);
    public string Label=>Observation switch
    {
        NativeExportObservation.InvalidEvidence=>"دليل غير صالح",
        NativeExportObservation.OutsideApprovedDirectory=>"خارج مجلد الحفظ المعتمد",
        NativeExportObservation.AuditConflict=>"تعارض مع سجل العمليات",
        NativeExportObservation.Unavailable=>"تعذر الفحص",
        NativeExportObservation.NoFileObserved=>"لم يعثر على ملف",
        NativeExportObservation.WritingEvidence=>"كتابة غير مؤكدة",
        NativeExportObservation.MatchingTemporary=>"ملف مؤقت مطابق للبصمة",
        NativeExportObservation.MatchingPublication=>"ملف نهائي مطابق للبصمة",
        NativeExportObservation.DifferentBytes=>"بصمة مختلفة",
        NativeExportObservation.AmbiguousFiles=>"وجود ملفين متعارضين",
        _=>"غير معروف"
    };
}
public sealed record NativeExportObservationPage(IReadOnlyList<NativeExportObservationRow> Rows,bool MoreAvailable);
public interface INativeExportRecoveryReader
{
    Task<NativeExportObservationPage> ReadExportRecoveryAsync(NativeIdentity actor,CancellationToken ct=default);
}

public sealed class NativeExportRecoveryViewModel:INotifyPropertyChanged
{
    private INativeExportRecoveryReader? _reader;
    private Func<NativeIdentity?>? _actor;
    private Func<bool>? _canRun;
    private NativeIdentity? _bound;
    private NativeExportObservationPage? _page;
    private CancellationTokenSource? _pending;
    private long _generation;
    private bool _busy;
    private string _error="";
    public NativeExportRecoveryViewModel()
    {
        RefreshCommand=new NativeCommand(_=>_ = RefreshAsync(),_=>CanRun);
        ClearCommand=new NativeCommand(_=>Clear(),_=>IsBusy || HasResult);
    }
    private NativeIdentity? Authorized=>_actor?.Invoke() is {Role:UserRole.GeneralAdministration} actor?actor:null;
    public bool IsAvailable=>_reader is not null && Authorized is not null;
    public bool CanRun=>IsAvailable && !_busy && (_canRun?.Invoke()??false);
    public bool IsBusy=>_busy;
    private NativeExportObservationPage? Current=>_bound is not null && _bound==Authorized?_page:null;
    public bool HasResult=>Current is not null;
    public IReadOnlyList<NativeExportObservationRow> Rows=>Current?.Rows??Array.Empty<NativeExportObservationRow>();
    public string Status=>Current is not {} page?"":page.MoreAvailable?
        "تم عرض أول 50 سجلا فقط؛ توجد سجلات أخرى لم تفحص.":
        page.Rows.Count==0?"لا توجد أدلة معلقة في نتيجة الفحص.":$"عدد السجلات المعروضة: {page.Rows.Count}";
    public string Error=>IsAvailable?_error:"";
    public NativeCommand RefreshCommand {get;}
    public NativeCommand ClearCommand {get;}
    public event PropertyChangedEventHandler? PropertyChanged;
    public void Attach(INativeExportRecoveryReader reader,Func<NativeIdentity?> actor,Func<bool> canRun)
    {
        if(_reader is not null)throw new InvalidOperationException("Recovery reader already attached.");
        _reader=reader;_actor=actor;_canRun=canRun;Notify();
    }
    public async Task RefreshAsync(CancellationToken ct=default)
    {
        if(!CanRun || _reader is not {} reader || Authorized is not {} actor)return;
        long generation=++_generation;
        using var pending=CancellationTokenSource.CreateLinkedTokenSource(ct);
        _pending=pending;_busy=true;_bound=null;_page=null;_error="";
        try
        {
            Notify();
            if(generation!=_generation || pending.IsCancellationRequested || Authorized!=actor)return;
            var result=await reader.ReadExportRecoveryAsync(actor,pending.Token);
            if(generation!=_generation || pending.IsCancellationRequested || Authorized!=actor)return;
            if(result is null || result.Rows is null || result.Rows.Count>50 ||
               (result.MoreAvailable && result.Rows.Count!=50) ||
               result.Rows.Any(row=>row is null || !row.IsValid))
                throw new InvalidOperationException("Invalid recovery readback.");
            var frozen=result.Rows.ToArray();
            if(frozen.Where(row=>row.OperationId.Length!=0).Select(row=>row.OperationId)
                .Distinct(StringComparer.OrdinalIgnoreCase).Count()!=frozen.Count(row=>row.OperationId.Length!=0))
                throw new InvalidOperationException("Duplicate recovery operation.");
            _page=new NativeExportObservationPage(Array.AsReadOnly(frozen),result.MoreAvailable);
            _bound=actor;
        }
        catch(OperationCanceledException) when(pending.IsCancellationRequested){}
        catch
        {
            if(generation==_generation && Authorized==actor)
                _error="تعذر فحص أدلة التصدير. لم يتم اعتماد أي عملية.";
        }
        finally
        {
            if(generation==_generation){_pending=null;_busy=false;Notify();}
        }
    }
    public void Clear()
    {
        ++_generation;_pending?.Cancel();_pending=null;_bound=null;_page=null;
        _busy=false;_error="";Notify();
    }
    public void NotifyAvailability()
    {
        RefreshCommand.NotifyAvailabilityChanged();ClearCommand.NotifyAvailabilityChanged();
    }
    private void Notify()
    {
        PropertyChanged?.Invoke(this,new PropertyChangedEventArgs(string.Empty));
        RefreshCommand.NotifyAvailabilityChanged();ClearCommand.NotifyAvailabilityChanged();
    }
}
