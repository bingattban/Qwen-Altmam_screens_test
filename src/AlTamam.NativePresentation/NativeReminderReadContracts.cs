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
