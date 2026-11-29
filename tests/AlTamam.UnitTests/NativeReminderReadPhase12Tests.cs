using AlTamam.Domain.Enums;
using AlTamam.NativePresentation;
using Xunit;

namespace AlTamam.UnitTests;

public sealed class NativeReminderReadPhase12Tests
{
    private static readonly NativeIdentity Actor=new("USR-1","admin",UserRole.GeneralAdministration,"REMINDER-NONCE");
    private static NativeReminderItem Item()=>new("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa","تنبيه","موضوع","2026-12-01T10:30",null,false,false);
    [Theory]
    [InlineData(UserRole.GeneralAdministration)]
    [InlineData(UserRole.OrdinaryAdministration)]
    [InlineData(UserRole.Supervisor)]
    public void Reminder_catalogue_is_immutable_and_bound_to_exact_session(UserRole role)
    {
        var actor=Actor with {Role=role};
        var input=new[]{Item()};
        var catalogue=NativeReminderCatalogue.Freeze(actor,input);
        input[0]=input[0] with {Name="changed"};
        Assert.Equal("تنبيه",catalogue.Items[0].Name);
        Assert.True(catalogue.Matches(actor));
        Assert.False(catalogue.Matches(actor with {SessionNonce="OTHER"}));
    }
    [Theory]
    [InlineData("id")]
    [InlineData("duplicate")]
    [InlineData("date")]
    [InlineData("snooze")]
    [InlineData("name")]
    [InlineData("subject")]
    [InlineData("limit")]
    public void Reminder_catalogue_rejects_malformed_or_unbounded_evidence(string change)
    {
        var item=Item();
        if(change=="id")item=item with {Id="bad"};
        if(change=="date")item=item with {DueLocal="2026-02-30T12:00"};
        if(change=="snooze")item=item with {SnoozedUntilLocal="bad"};
        if(change=="name")item=item with {Name=""};
        if(change=="subject")item=item with {Subject=new string('x',2001)};
        var items=change=="duplicate"?new[]{item,item}:change=="limit"?Enumerable.Repeat(item,201).ToArray():new[]{item};
        Assert.Throws<System.IO.InvalidDataException>(()=>NativeReminderCatalogue.Freeze(Actor,items));
    }
    private static readonly DateTime Now=new(2026,11,30,10,0,0);
    [Theory]
    [InlineData("session")]
    [InlineData("row")]
    [InlineData("past")]
    [InlineData("date")]
    [InlineData("name")]
    [InlineData("subject")]
    [InlineData("delete")]
    public void Reviewed_reminder_rejects_invalid_or_stale_intent(string change)
    {
        var item=Item();var catalogue=NativeReminderCatalogue.Freeze(Actor,[item]);
        var actor=change=="session"?Actor with {SessionNonce="OTHER"}:Actor;
        var selected=change=="row"?item with {Name="changed"}:change=="delete"?null:item;
        Assert.Null(NativeReminderReview.Prepare(catalogue,actor,selected,change=="delete",
            change=="name"?"": "عنوان",change=="subject"?new string('x',2001):"محتوى",
            change=="past"?"2026-11-30T09:00":change=="date"?"2026-02-30T12:00":"2026-12-01T10:30",Now));
    }

    [Theory]
    [InlineData("add")]
    [InlineData("edit")]
    [InlineData("delete")]
    public void Reviewed_reminder_checks_exact_saved_receipt(string action)
    {
        var item=Item();var catalogue=NativeReminderCatalogue.Freeze(Actor,[item]);
        var review=Assert.IsType<NativeReminderReview>(NativeReminderReview.Prepare(catalogue,Actor,
            action=="add"?null:item,action=="delete"," عنوان "," محتوى ","2026-12-02T11:00",Now));
        var changed=new NativeReminderItem(action=="add"?"bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb":item.Id,
            "عنوان","محتوى","2026-12-02T11:00",null,false,false);
        NativeReminderItem[] rows=action=="delete"?[]:action=="add"?[item,changed]:[changed];
        Assert.True(review.MatchesReceipt(NativeReminderCatalogue.Freeze(Actor,rows),Actor));
        Assert.False(review.MatchesReceipt(catalogue,Actor));
        Assert.False(review.MatchesReceipt(NativeReminderCatalogue.Freeze(Actor with {SessionNonce="OTHER"},rows),Actor));
        if(action!="delete")
            Assert.False(review.MatchesReceipt(NativeReminderCatalogue.Freeze(Actor,
                rows.Select(x=>x.Id==changed.Id?x with {Completed=true}:x).ToArray()),Actor));
    }
}
