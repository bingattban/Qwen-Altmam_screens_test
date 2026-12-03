using System.ComponentModel;
using AlTamam.Domain.Enums;

namespace AlTamam.NativePresentation;

// Presentation DTOs deliberately contain no absolute paths or file content.
public enum NativeExportObservation
{
    InvalidEvidence, OutsideApprovedDirectory, AuditConflict, Unavailable,
    NoFileObserved, WritingEvidence, MatchingTemporary, MatchingPublication,
    DifferentBytes, AmbiguousFiles, ActiveInThisProcess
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
        NativeExportObservation.ActiveInThisProcess=>"نشاط مؤكد داخل عملية البرنامج أثناء الفحص",
        _=>"غير معروف"
    };
    // Guidance is advisory text only; no recovery action is exposed.
    public string ReviewGuidance=>Observation switch
    {
        NativeExportObservation.InvalidEvidence=>"أوقف المراجعة لهذا السجل واطلب تدقيق الدليل؛ لا تعدله.",
        NativeExportObservation.OutsideApprovedDirectory=>"تحقق من إعداد مجلد الحفظ مع الإدارة؛ لا تنقل الملف أو تغير المجلد لاعتماده.",
        NativeExportObservation.AuditConflict=>"أحل التعارض إلى مراجعة سجل التدقيق؛ لا تكرر اعتماد العملية.",
        NativeExportObservation.Unavailable=>"تحقق من إمكانية القراءة وأعد الفحص دون تغيير الملفات.",
        NativeExportObservation.NoFileObserved=>"احتفظ بالدليل وأعد الفحص بعد التأكد من توقف العمليات؛ لا تعتبر غياب الملف إثباتا.",
        NativeExportObservation.WritingEvidence=>"احتفظ بأثر الكتابة؛ لا تفتح الملف المؤقت بوصفه تقريرا معتمدا.",
        NativeExportObservation.MatchingTemporary=>"احتفظ بالملف المؤقت المطابق؛ لا تنشره أو تعيد تسميته.",
        NativeExportObservation.MatchingPublication=>"احتفظ بالملف النهائي المطابق؛ لا تعتبره تقريرا معتمدا دون مراجعة مستقلة للسجل.",
        NativeExportObservation.DifferentBytes=>"أوقف المراجعة وأحل اختلاف البصمة للتدقيق؛ لا تستبدل الملف.",
        NativeExportObservation.AmbiguousFiles=>"احتفظ بالملفين وأحل التعارض للتدقيق؛ لا تحذف أحدهما.",
        NativeExportObservation.ActiveInThisProcess=>"أعد الفحص بعد انتهاء النشاط؛ لا تتدخل في العملية الجارية.",
        _=>"أوقف المراجعة؛ الحالة غير معروفة ولا تمنح صلاحية الاستعادة."
    };
}
public sealed record NativeExportObservationPage(IReadOnlyList<NativeExportObservationRow> Rows,bool MoreAvailable,long? NextCursor=null);
public interface INativeExportRecoveryReader
{
    Task<NativeExportObservationPage> ReadExportRecoveryAsync(NativeIdentity actor,CancellationToken ct=default,long? afterRowId=null);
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
    private int _pageNumber;
    private bool _busy;
    private string _error="";
    public NativeExportRecoveryViewModel()
    {
        RefreshCommand=new NativeCommand(_=>_ = RefreshAsync(),_=>CanRun);
        NextCommand=new NativeCommand(_=>_ = NextAsync(),_=>CanRun && Current?.NextCursor is not null);
        ClearCommand=new NativeCommand(_=>Clear(),_=>IsBusy || HasResult);
    }
    private NativeIdentity? Authorized=>_actor?.Invoke() is {Role:UserRole.GeneralAdministration} actor?actor:null;
    public bool IsAvailable=>_reader is not null && Authorized is not null;
    public bool CanRun=>IsAvailable && !_busy && (_canRun?.Invoke()??false);
    public bool IsBusy=>_busy;
    private NativeExportObservationPage? Current=>_bound is not null && _bound==Authorized?_page:null;
    public bool HasResult=>Current is not null;
    public IReadOnlyList<NativeExportObservationRow> Rows=>Current?.Rows??Array.Empty<NativeExportObservationRow>();
    public string Status=>Current is not {} page?"":page.Rows.Count==0?
        (_pageNumber==1?"لا توجد أدلة معلقة في نتيجة الفحص.":"لا توجد سجلات إضافية حاليا؛ أعد الفحص من البداية للتحقق من التغييرات."):
        $"الدفعة {_pageNumber} — عدد السجلات المعروضة: {page.Rows.Count}"+
        (page.MoreAvailable?" — توجد سجلات أخرى.":" — نهاية النتائج الحالية.");
    public string Error=>IsAvailable?_error:"";
    public NativeCommand RefreshCommand {get;}
    public NativeCommand NextCommand {get;}
    public NativeCommand ClearCommand {get;}
    public event PropertyChangedEventHandler? PropertyChanged;
    public void Attach(INativeExportRecoveryReader reader,Func<NativeIdentity?> actor,Func<bool> canRun)
    {
        if(_reader is not null)throw new InvalidOperationException("Recovery reader already attached.");
        _reader=reader;_actor=actor;_canRun=canRun;Notify();
    }
    public Task RefreshAsync(CancellationToken ct=default)=>ReadPageAsync(null,1,ct);
    public Task NextAsync(CancellationToken ct=default)=>
        Current?.NextCursor is long cursor && _pageNumber<int.MaxValue?
            ReadPageAsync(cursor,_pageNumber+1,ct):Task.CompletedTask;

    private async Task ReadPageAsync(long? cursor,int pageNumber,CancellationToken ct)
    {
        if(!CanRun || _reader is not {} reader || Authorized is not {} actor)return;
        long generation=++_generation;
        using var pending=CancellationTokenSource.CreateLinkedTokenSource(ct);
        _pending=pending;_busy=true;_bound=null;_page=null;_error="";
        try
        {
            Notify();
            if(generation!=_generation || pending.IsCancellationRequested || Authorized!=actor)return;
            var result=await reader.ReadExportRecoveryAsync(actor,pending.Token,cursor);
            if(generation!=_generation || pending.IsCancellationRequested || Authorized!=actor)return;
            if(result is null || result.Rows is null || result.Rows.Count>50 ||
               (result.MoreAvailable && result.Rows.Count!=50) ||
               result.MoreAvailable!=(result.NextCursor is not null) ||
               (cursor is long previous && result.NextCursor is long next && next<=previous) ||
               result.Rows.Any(row=>row is null || !row.IsValid))
                throw new InvalidOperationException("Invalid recovery readback.");
            var frozen=result.Rows.ToArray();
            if(frozen.Where(row=>row.OperationId.Length!=0).Select(row=>row.OperationId)
                .Distinct(StringComparer.OrdinalIgnoreCase).Count()!=frozen.Count(row=>row.OperationId.Length!=0))
                throw new InvalidOperationException("Duplicate recovery operation.");
            _page=new NativeExportObservationPage(Array.AsReadOnly(frozen),result.MoreAvailable,result.NextCursor);
            _pageNumber=pageNumber;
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
        _busy=false;_pageNumber=0;_error="";Notify();
    }
    public void NotifyAvailability()
    {
        RefreshCommand.NotifyAvailabilityChanged();NextCommand.NotifyAvailabilityChanged();ClearCommand.NotifyAvailabilityChanged();
    }
    private void Notify()
    {
        PropertyChanged?.Invoke(this,new PropertyChangedEventArgs(string.Empty));
        RefreshCommand.NotifyAvailabilityChanged();NextCommand.NotifyAvailabilityChanged();ClearCommand.NotifyAvailabilityChanged();
    }
}
