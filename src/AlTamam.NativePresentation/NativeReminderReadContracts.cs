using System.Globalization;
using System.IO;
using AlTamam.Domain.Policies;

namespace AlTamam.NativePresentation;

public interface INativeReminderReader
{
    Task<NativeReminderCatalogue> ReadRemindersAsync(NativeIdentity actor,CancellationToken ct=default);
}

public sealed record NativeReminderItem(string Id,string Name,string Subject,string DueLocal,
    string? SnoozedUntilLocal,bool Delivered,bool Completed);

public sealed class NativeReminderCatalogue
{
    private NativeReminderCatalogue(NativeIdentity actor,IReadOnlyList<NativeReminderItem> items)
    { Actor=actor;Items=items; }
    public NativeIdentity Actor {get;}
    public IReadOnlyList<NativeReminderItem> Items {get;}
    public bool Matches(NativeIdentity? actor)=>Actor==actor;
    private static bool ValidDate(string? value)=>value is not null &&
        DateTime.TryParseExact(value,["yyyy-MM-ddTHH:mm","yyyy-MM-ddTHH:mm:ss"],
            CultureInfo.InvariantCulture,DateTimeStyles.None,out _);
    public static NativeReminderCatalogue Freeze(NativeIdentity actor,IReadOnlyList<NativeReminderItem> items)
    {
        if(!RoleAuthorizationPolicy.CanPerformStandardOperations(actor.Role) || items is null || items.Count>200)
            throw new InvalidDataException("Invalid reminder scope.");
        var copy=items.ToArray();
        if(copy.Any(item=>item is null || !Guid.TryParseExact(item.Id,"N",out _) ||
            item.Name is not {Length:>=1 and <=120} || item.Subject is not {Length:>=1 and <=2000} ||
            !ValidDate(item.DueLocal) || (item.SnoozedUntilLocal is not null && !ValidDate(item.SnoozedUntilLocal))) ||
            copy.Select(item=>item.Id).Distinct(StringComparer.Ordinal).Count()!=copy.Length)
            throw new InvalidDataException("Invalid reminder catalogue.");
        return new(actor,Array.AsReadOnly(copy));
    }
}


public interface INativeReminderWriter
{
    Task<NativeReminderCatalogue> CommitReminderAsync(NativeIdentity actor,
        NativeReminderReview review,CancellationToken ct=default);
}

public sealed class NativeReminderReview
{
    private NativeReminderReview(NativeReminderCatalogue catalogue,NativeReminderItem? previous,
        bool delete,string name,string subject,string due)
    { Catalogue=catalogue;Previous=previous;Delete=delete;Name=name;Subject=subject;DueLocal=due; }
    public NativeReminderCatalogue Catalogue {get;}
    public NativeReminderItem? Previous {get;}
    public bool Delete {get;}
    public string Name {get;}
    public string Subject {get;}
    public string DueLocal {get;}
    public static NativeReminderReview? Prepare(NativeReminderCatalogue catalogue,NativeIdentity? live,
        NativeReminderItem? previous,bool delete,string? name,string? subject,string? due,DateTime now)
    {
        if(catalogue is null || !catalogue.Matches(live) ||
            (previous is not null && !catalogue.Items.Any(item=>ReferenceEquals(item,previous))) ||
            (delete && previous is null))return null;
        if(delete)return new(catalogue,previous,true,"","","");
        if(previous is null && catalogue.Items.Count>=200)return null;
        name=(name??"").Trim();subject=(subject??"").Trim();due=(due??"").Trim();
        if(name.Length is <1 or >120 || subject.Length is <1 or >2000 ||
            !DateTime.TryParseExact(due,"yyyy-MM-ddTHH:mm",CultureInfo.InvariantCulture,
                DateTimeStyles.None,out var date) || date<=now)return null;
        return new(catalogue,previous,false,name,subject,due);
    }
    public bool MatchesReceipt(NativeReminderCatalogue? saved,NativeIdentity actor)
    {
        if(saved is null || !Catalogue.Matches(actor) || !saved.Matches(actor))return false;
        var others=Catalogue.Items.Where(x=>x.Id!=Previous?.Id).ToArray();
        // Only the reviewed item may differ; an unexpected result is not a verified receipt.
        if(!others.All(x=>saved.Items.Contains(x)))return false;
        if(Delete)return saved.Items.Count==others.Length && saved.Items.All(x=>x.Id!=Previous!.Id);
        if(saved.Items.Count!=others.Length+1)return false;
        var changed=saved.Items.SingleOrDefault(x=>!others.Any(o=>o.Id==x.Id));
        return changed is not null && (Previous is null || changed.Id==Previous.Id) &&
            changed.Name==Name && changed.Subject==Subject && changed.DueLocal==DueLocal &&
            changed.SnoozedUntilLocal is null && !changed.Delivered && !changed.Completed;
    }
}


public sealed record NativeReminderNotice(NativeReminderItem Item,bool Silent)
{
    public string Name=>Item.Name;
    public string Subject=>Item.Subject;
    public string DueLocal=>Item.SnoozedUntilLocal??Item.DueLocal;
    public string Status=>Silent?"تنبيه سابق أو فائت — صامت":"حان موعد التنبيه";
}

public interface INativeReminderDelivery
{
    Task<NativeReminderInbox> PollRemindersAsync(NativeIdentity actor,CancellationToken ct=default);
    Task AcknowledgeReminderAsync(NativeIdentity actor,NativeReminderNotice notice,bool snooze,CancellationToken ct=default);
}

public sealed class NativeReminderInbox
{
    private NativeReminderInbox(NativeIdentity actor,IReadOnlyList<NativeReminderNotice> notices)
    { Actor=actor;Notices=notices; }
    public NativeIdentity Actor {get;}
    public IReadOnlyList<NativeReminderNotice> Notices {get;}
    public static NativeReminderInbox Freeze(NativeIdentity actor,IReadOnlyList<NativeReminderNotice> notices)
    {
        if(notices is null || notices.Count>200 || notices.Any(n=>n is null || n.Item is null ||
            n.Item.Completed || !n.Item.Delivered))throw new InvalidDataException("Invalid due reminder evidence.");
        var copy=notices.ToArray();
        _=NativeReminderCatalogue.Freeze(actor,copy.Select(n=>n.Item).ToArray());
        return new(actor,Array.AsReadOnly(copy));
    }
    public static bool MatchesAcknowledgement(NativeReminderNotice notice,NativeReminderItem? saved,bool snooze)
    {
        var item=notice.Item;
        if(saved is null || item.Id!=saved.Id || item.Name!=saved.Name || item.Subject!=saved.Subject ||
            item.DueLocal!=saved.DueLocal)return false;
        if(!snooze)return saved.Completed && saved.Delivered && saved.SnoozedUntilLocal==item.SnoozedUntilLocal;
        return !saved.Completed && !saved.Delivered && saved.SnoozedUntilLocal is not null &&
            DateTime.TryParseExact(saved.SnoozedUntilLocal,"yyyy-MM-ddTHH:mm:ss",CultureInfo.InvariantCulture,
                DateTimeStyles.None,out _);
    }
}


/// <summary>Only a proven pre-write rejection may be mapped to this type.
/// Never use it for cancellation, IO failures or invalid receipts.</summary>
public sealed class NativeReminderRejectedException:Exception
{
    public NativeReminderRejectedException(string code):base("Reviewed reminder rejected before write.")
    {
        Code=code switch {"ConflictStale"=>"ConflictStale","ValidationError"=>"ValidationError",
            "Capacity"=>"Capacity",_=>throw new ArgumentOutOfRangeException(nameof(code))};
    }
    public string Code {get;}
    public string UserMessage=>Code switch
    {
        "ConflictStale"=>"تعارض: تغير التنبيه؛ لم يحفظ التغيير. أعد قراءة القائمة قبل المتابعة.",
        "Capacity"=>"تم بلوغ الحد الأقصى للتنبيهات؛ لم يحفظ التغيير. أعد قراءة القائمة.",
        _=>"البيانات أو الموعد غير صالحين؛ لم يحفظ التغيير. أعد قراءة القائمة."
    };
}
