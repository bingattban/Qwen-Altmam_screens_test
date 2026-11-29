namespace AlTamam.NativePresentation;

/// <summary>
/// This is only a typed adapter for canonical PersonRosterService identity
/// mutation and ArchivedReturnService identity-collision preview. The WPF
/// presentation layer may never access SQLite or invent a PersonId.
/// </summary>
public interface INativePersonnelMutationBackend
{
    Task<NativePersonnelMutationPreview> PreviewAsync(
        NativeIdentity actor, NativePersonnelMutationDraft draft,
        CancellationToken ct = default);

    Task<NativePersonnelMutationReceipt> CommitAsync(
        NativeIdentity actor, NativePersonnelMutationPreview preview,
        string operationId, CancellationToken ct = default);
}

public sealed record NativePersonnelMutationDraft(
    bool IsCreate, string PersonId, long BaseRevision,
    string OriginalName, string OriginalNumber,
    string Name, string Number, string SiteId, string Reason);

public sealed record NativePersonnelMutationPreview(
    NativePersonnelMutationDraft Draft,
    string CanonicalNumber, string EffectiveLocalDate, string PreviewToken,
    bool RequiresIdentityResolution, int CandidateCount,
    string OldName, string OldNumber);

public sealed record NativePersonnelMutationReceipt(
    bool IsCreate, string PersonId, long Revision);


/// <summary>Read-only evidence for a future explicit per-person custom-value review.</summary>
public interface INativeCustomFieldValueReader
{
    Task<NativeCustomFieldValueSnapshot> ReadCustomFieldValuesAsync(
        NativeIdentity actor,string personId,long expectedRevision,CancellationToken ct=default);
}

public sealed record NativeCustomFieldValue(string ColumnId,string Caption,int FieldType,int DisplayOrder,string Value);

public sealed class NativeCustomFieldValueSnapshot
{
    private NativeCustomFieldValueSnapshot(NativeIdentity actor,string personId,long revision,
        string name,string number,IReadOnlyList<NativeCustomFieldValue> fields)
    {
        Actor=actor;PersonId=personId;Revision=revision;Name=name;Number=number;Fields=fields;
    }
    public NativeIdentity Actor {get;}
    public string PersonId {get;}
    public long Revision {get;}
    public string Name {get;}
    public string Number {get;}
    public IReadOnlyList<NativeCustomFieldValue> Fields {get;}
    public bool Matches(NativeIdentity? actor,string personId,long revision)=>
        Actor==actor && PersonId==personId && Revision==revision;
    private static bool ValidText(string? value,int min,int max)=>
        value is not null && value.Length>=min && value.Length<=max && !value.Any(char.IsControl);
    public static NativeCustomFieldValueSnapshot Freeze(NativeIdentity actor,string expectedPersonId,
        long expectedRevision,string personId,long revision,string name,string number,
        bool active,int organizationalStatus,IReadOnlyList<NativeCustomFieldValue> fields)
    {
        if(!AlTamam.Domain.Policies.RoleAuthorizationPolicy.CanAccessUsersManagement(actor.Role) ||
            !ValidText(expectedPersonId,2,128) || expectedPersonId!=expectedPersonId.Trim() ||
            personId!=expectedPersonId || expectedRevision<1 || revision!=expectedRevision ||
            !active || organizationalStatus!=1 ||
            !ValidText(name,1,250) || string.IsNullOrWhiteSpace(name) ||
            !ValidText(number,1,128) || string.IsNullOrWhiteSpace(number) ||
            fields is null || fields.Count>64)
            throw new System.IO.InvalidDataException("Invalid or stale custom value scope.");
        var copy=fields.ToArray();
        if(copy.Any(f=>f is null || !ValidText(f.ColumnId,4,128) ||
            f.ColumnId!=f.ColumnId.Trim() || f.ColumnId.StartsWith("FLD-SYS-",StringComparison.OrdinalIgnoreCase) ||
            !ValidText(f.Caption,1,80) || string.IsNullOrWhiteSpace(f.Caption) ||
            f.FieldType is <1 or >4 || f.DisplayOrder<5 || !ValidText(f.Value,0,250)) ||
            copy.Select(f=>f.ColumnId).Distinct(StringComparer.Ordinal).Count()!=copy.Length ||
            copy.Zip(copy.Skip(1),(left,right)=>left.DisplayOrder<right.DisplayOrder).Any(ok=>!ok))
            throw new System.IO.InvalidDataException("Invalid custom value catalogue.");
        return new(actor,personId,revision,name,number,Array.AsReadOnly(copy));
    }
}


public sealed record NativeCustomFieldValueChange(NativeCustomFieldValue Before,string After)
{
    public string ColumnId=>Before.ColumnId;
    public string Caption=>Before.Caption;
    public string OldValue=>Before.Value;
    public string NewValue=>After;
}

/// <summary>Immutable normalized old/new values; preparing this review never writes.</summary>
public sealed class NativeCustomFieldValueReview
{
    private NativeCustomFieldValueReview(NativeCustomFieldValueSnapshot snapshot,IReadOnlyList<NativeCustomFieldValueChange> changes)
    {
        Snapshot=snapshot;Changes=changes;
    }
    public NativeCustomFieldValueSnapshot Snapshot {get;}
    public IReadOnlyList<NativeCustomFieldValueChange> Changes {get;}
    public static NativeCustomFieldValueReview? Prepare(NativeCustomFieldValueSnapshot snapshot,
        NativeIdentity? liveActor,string personId,long revision,IReadOnlyDictionary<string,string> proposed)
    {
        if(snapshot is null || !snapshot.Matches(liveActor,personId,revision) ||
            proposed is null || proposed.Count is <1 or >64)return null;
        // Copy caller-owned values first. Exact ordinal identifiers only.
        var input=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(var pair in proposed)
            if(pair.Key is null || pair.Value is null || !input.TryAdd(pair.Key,pair.Value))return null;
        if(input.Count!=proposed.Count || input.Keys.Any(id=>!snapshot.Fields.Any(f=>f.ColumnId==id)))return null;
        var changes=new List<NativeCustomFieldValueChange>();
        foreach(var field in snapshot.Fields)
        {
            if(!input.TryGetValue(field.ColumnId,out string? raw))continue;
            if(!AlTamam.Domain.Policies.CustomFieldValuePolicy.TryCanonicalize(raw,field.FieldType,out string normalized))
                return null;
            if(!string.Equals(field.Value,normalized,StringComparison.Ordinal))
                changes.Add(new(field,normalized));
        }
        return changes.Count==0?null:new(snapshot,Array.AsReadOnly(changes.ToArray()));
    }
    public bool MatchesCurrent(NativeCustomFieldValueSnapshot? current,NativeIdentity? liveActor)=>
        current is not null && Snapshot.Matches(liveActor,current.PersonId,current.Revision) &&
        current.Matches(liveActor,Snapshot.PersonId,Snapshot.Revision) &&
        current.Name==Snapshot.Name && current.Number==Snapshot.Number &&
        current.Fields.SequenceEqual(Snapshot.Fields);
}


public interface INativeCustomFieldValueWriter
{
    Task<NativeCustomFieldValueReceipt> CommitCustomFieldValuesAsync(NativeIdentity actor,
        NativeCustomFieldValueReview review,string operationId,CancellationToken ct=default);
}

public sealed record NativeCustomFieldValueReceipt(string PersonId,long Revision,int ChangedCount)
{
    public bool Matches(NativeCustomFieldValueReview review)=>
        PersonId==review.Snapshot.PersonId && review.Snapshot.Revision<long.MaxValue &&
        Revision==review.Snapshot.Revision+1 && ChangedCount==review.Changes.Count;
}
