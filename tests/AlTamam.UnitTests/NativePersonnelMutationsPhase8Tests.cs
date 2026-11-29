using AlTamam.Domain.Enums;
using AlTamam.NativePresentation;
using Xunit;

namespace AlTamam.UnitTests;

/// <summary>Test-first Phase 8 authorized create/edit: canonical identity preview,
/// explicit human commit, immutable PersonId, nonce and stale-list protections.</summary>
public sealed class NativePersonnelMutationsPhase8Tests
{
    private static readonly NativeIdentity Manager =
        new("USR-1", "admin", UserRole.GeneralAdministration, "PERSON-MUTATION-NONCE");

    [Fact]
    public async Task Missing_actor_and_supervisor_cannot_preview_or_write()
    {
        var backend = new Backend();
        NativeIdentity? current = null;
        var vm = New(backend, () => current);
        vm.OpenCreate([new NativeDashboardSite("SITE-A", "المركز")]);
        Assert.False(vm.IsOpen);
        await vm.PreviewAsync();
        await vm.ConfirmAsync();
        Assert.Equal(0, backend.Previews);
        Assert.Equal(0, backend.Writes);

        current = Manager with { Role = UserRole.Supervisor };
        vm.OpenCreate([new NativeDashboardSite("SITE-A", "المركز")]);
        await vm.PreviewAsync();
        Assert.Equal(0, backend.Previews);
        Assert.Equal(0, backend.Writes);
    }

    [Fact]
    public async Task Create_requires_real_archive_preview_and_explicit_one_time_confirmation()
    {
        var backend = new Backend();
        var vm = New(backend, () => Manager);
        vm.OpenCreate([new NativeDashboardSite("SITE-A", "المركز")]);
        vm.FormName = "أحمد صالح";
        vm.FormNumber = "001234";
        vm.FormSiteId = "SITE-A";
        Assert.False(vm.CanConfirm);
        await vm.PreviewAsync();
        Assert.Equal(1, backend.Previews);
        Assert.Equal(0, backend.Writes);
        Assert.True(vm.CanConfirm);
        Assert.Equal("SITE-A", backend.Drafts[0].SiteId);
        Assert.Equal("001234", backend.Drafts[0].Number);
        await vm.ConfirmAsync();
        Assert.Equal(1, backend.Writes);
        Assert.NotNull(vm.Receipt);
        Assert.Equal("PRN-NEW", vm.Receipt.PersonId);
        await vm.ConfirmAsync();
        Assert.Equal(1, backend.Writes);
    }

    [Fact]
    public async Task Archived_identity_collision_and_changed_preview_fields_never_commit()
    {
        var backend = new Backend { ArchivedConflict = true };
        var vm = New(backend, () => Manager);
        vm.OpenCreate([new NativeDashboardSite("SITE-A", "المركز")]);
        vm.FormName = "أحمد صالح";
        vm.FormNumber = "001234";
        vm.FormSiteId = "SITE-A";
        await vm.PreviewAsync();
        Assert.NotNull(vm.Preview);
        Assert.True(vm.Preview.RequiresIdentityResolution);
        Assert.False(vm.CanConfirm);
        await vm.ConfirmAsync();
        Assert.Equal(0, backend.Writes);

        backend.ArchivedConflict = false;
        vm.FormNumber = "009999"; // revokes old preview
        Assert.Null(vm.Preview);
        await vm.ConfirmAsync();
        Assert.Equal(0, backend.Writes);
        await vm.PreviewAsync();
        vm.FormName = "اسم جديد";
        Assert.False(vm.CanConfirm);
        Assert.Equal(0, backend.Writes);
    }

    [Fact]
    public async Task Edit_uses_frozen_real_person_id_revision_reason_and_authoritative_before_after()
    {
        var backend = new Backend();
        NativePersonnelDisplayRow row = Person();
        var vm = New(backend, () => Manager, item => ReferenceEquals(item, row));
        vm.OpenEdit(row);
        vm.FormName = "أحمد الجديد";
        vm.FormNumber = "000125";
        vm.FormReason = "تصحيح الرقم والاسم";
        await vm.PreviewAsync();
        Assert.True(vm.CanConfirm);
        Assert.False(vm.Preview!.Draft.IsCreate);
        Assert.Equal("PRN-1", vm.Preview.Draft.PersonId);
        Assert.Equal(5, vm.Preview.Draft.BaseRevision);
        Assert.Equal("أحمد", vm.Preview.OldName);
        Assert.Equal("1234", vm.Preview.OldNumber);
        Assert.Equal(0, backend.Writes);
        await vm.ConfirmAsync();
        Assert.Equal(1, backend.Writes);
        Assert.Equal("PRN-1", vm.Receipt!.PersonId);
        Assert.Equal(6, vm.Receipt.Revision);
        Assert.Equal("تصحيح الرقم والاسم", Assert.Single(backend.CommitPreviews).Draft.Reason);
    }

    [Fact]
    public async Task Replaced_row_and_nonce_logout_cancel_stale_preview_and_display()
    {
        var backend = new Backend();
        NativeIdentity? actor = Manager;
        NativePersonnelDisplayRow row = Person();
        bool onPage = true;
        var vm = New(backend, () => actor, item => onPage && ReferenceEquals(item, row));
        vm.OpenEdit(row);
        vm.FormName = "أحمد الجديد";
        vm.FormNumber = "001236";
        vm.FormReason = "تصحيح الاسم";
        var pending = new TaskCompletionSource<NativePersonnelMutationPreview>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        backend.PendingPreview = pending.Task;
        var reading = vm.PreviewAsync();
        actor = Manager with { SessionNonce = "CHANGED" };
        onPage = false;
        vm.ForceCancel();
        pending.SetResult(backend.MakePreview(backend.Drafts[^1]));
        await reading;
        Assert.False(vm.IsOpen);
        Assert.Null(vm.Preview);
        Assert.Equal(0, backend.Writes);
        vm.OpenEdit(row);
        Assert.False(vm.IsOpen); // row is no longer on the active canonical page
    }

    [Fact]
    public async Task Ambiguous_commit_error_locks_operation_instead_of_retrying_or_claiming_success()
    {
        var backend = new Backend { ThrowAfterWrite = true };
        var vm = New(backend, () => Manager);
        vm.OpenCreate([new NativeDashboardSite("SITE-A", "المركز")]);
        vm.FormName = "أحمد صالح";
        vm.FormNumber = "001234";
        vm.FormSiteId = "SITE-A";
        await vm.PreviewAsync();
        await vm.ConfirmAsync();
        Assert.True(vm.HasUnverifiedCommit);
        Assert.Null(vm.Receipt);
        Assert.False(vm.CanConfirm);
        await vm.ConfirmAsync();
        Assert.Equal(1, backend.Writes);
    }

    [Theory]
    [InlineData("create", "preview", "clear")]
    [InlineData("create", "preview", "session")]
    [InlineData("create", "preview", "cancel")]
    [InlineData("create", "confirm", "clear")]
    [InlineData("create", "confirm", "session")]
    [InlineData("create", "confirm", "cancel")]
    [InlineData("edit", "preview", "clear")]
    [InlineData("edit", "preview", "session")]
    [InlineData("edit", "preview", "cancel")]
    [InlineData("edit", "preview", "row")]
    [InlineData("edit", "confirm", "clear")]
    [InlineData("edit", "confirm", "session")]
    [InlineData("edit", "confirm", "cancel")]
    [InlineData("edit", "confirm", "row")]
    public async Task Personnel_identity_rechecks_admission_after_notification(string mode, string action, string change)
    {
        var backend = new Backend();
        NativeIdentity? actor = Manager;
        var row = Person();
        bool current = true;
        var vm = New(backend, () => actor, r => current && ReferenceEquals(r, row));
        if (mode == "create")
        {
            vm.OpenCreate([new NativeDashboardSite("SITE-A", "المركز")]);
            vm.FormSiteId = "SITE-A";
        }
        else
        {
            vm.OpenEdit(row);
            vm.FormReason = "تصحيح الهوية";
        }
        vm.FormName = "أحمد الجديد";
        vm.FormNumber = "001234";
        if (action == "confirm")
        {
            await vm.PreviewAsync();
            Assert.True(vm.CanConfirm);
        }
        else Assert.True(vm.CanPreview);
        int previews = backend.Previews;
        using var ct = new CancellationTokenSource();
        bool observed = false;
        vm.PropertyChanged += (_, _) =>
        {
            if (observed || !vm.IsBusy) return;
            observed = true;
            if (change == "clear") vm.ForceCancel();
            else if (change == "session") actor = Manager with { SessionNonce = "NEW" };
            else if (change == "row") current = false;
            else ct.Cancel();
        };
        if (action == "preview") await vm.PreviewAsync(ct.Token);
        else await vm.ConfirmAsync(ct.Token);
        Assert.True(observed);
        Assert.Equal(previews, backend.Previews);
        Assert.Equal(0, backend.Writes);
        Assert.False(vm.IsBusy);
        Assert.False(vm.HasUnverifiedCommit);
        Assert.Null(vm.Preview);
        Assert.Null(vm.Receipt);
        Assert.False(vm.CanConfirm);
        if (change == "cancel")
        {
            Assert.True(vm.IsOpen);
            vm.Close();
        }
        Assert.False(vm.IsOpen);
        actor = Manager;
        current = true;
        vm.OpenCreate([new NativeDashboardSite("SITE-A", "المركز")]);
        Assert.True(vm.IsOpen);
    }

    private static NativeCustomFieldValue[] CustomFields() =>
        [new("FLD-RANK","الرتبة",1,5,"رقيب"),new("FLD-NOTE","ملاحظة",1,8,"")];

    [Fact]
    public void Custom_value_evidence_freezes_values_by_stable_id_and_revision()
    {
        var fields=CustomFields();
        var snapshot=NativeCustomFieldValueSnapshot.Freeze(Manager,"PRN-1",5,"PRN-1",5,"أحمد","1234",true,1,fields);
        fields[0]=fields[0] with {Value="changed"};
        Assert.Equal("رقيب",snapshot.Fields[0].Value);
        Assert.Equal("FLD-RANK",snapshot.Fields[0].ColumnId);
        Assert.Equal("",snapshot.Fields[1].Value);
        Assert.True(snapshot.Matches(Manager,"PRN-1",5));
        Assert.False(snapshot.Matches(Manager with {SessionNonce="OTHER"},"PRN-1",5));
        Assert.False(snapshot.Matches(Manager,"PRN-2",5));
        Assert.False(snapshot.Matches(Manager,"PRN-1",6));
    }

    [Theory]
    [InlineData("person")]
    [InlineData("revision")]
    [InlineData("inactive")]
    [InlineData("archive")]
    [InlineData("supervisor")]
    [InlineData("system")]
    [InlineData("duplicate")]
    [InlineData("order")]
    [InlineData("type")]
    [InlineData("oversize")]
    [InlineData("control")]
    public void Custom_value_evidence_rejects_stale_or_invalid_scope(string change)
    {
        var fields=CustomFields();
        if(change=="system")fields[0]=fields[0] with {ColumnId="FLD-SYS-NAME"};
        if(change=="duplicate")fields[1]=fields[1] with {ColumnId=fields[0].ColumnId};
        if(change=="order")fields[1]=fields[1] with {DisplayOrder=5};
        if(change=="type")fields[0]=fields[0] with {FieldType=5};
        if(change=="oversize")fields[0]=fields[0] with {Value=new string('x',251)};
        if(change=="control")fields[0]=fields[0] with {Value="bad\nvalue"};
        Assert.Throws<System.IO.InvalidDataException>(()=>NativeCustomFieldValueSnapshot.Freeze(
            change=="supervisor"?Manager with {Role=UserRole.Supervisor}:Manager,
            "PRN-1",5,change=="person"?"PRN-2":"PRN-1",change=="revision"?6:5,
            "أحمد","1234",change!="inactive",change=="archive"?4:1,fields));
    }

    private static NativeCustomFieldValueSnapshot ValueReviewSnapshot(NativeCustomFieldValue[]? fields=null,
        NativeIdentity? actor=null,long revision=5)=>
        NativeCustomFieldValueSnapshot.Freeze(actor??Manager,"PRN-1",revision,"PRN-1",revision,"أحمد","1234",true,1,
            fields??[new("FLD-RANK","الرتبة",1,5,"رقيب"),new("FLD-NUM","رقم",2,6,"12"),
                new("FLD-DATE","تاريخ",3,7,"2026-11-25"),new("FLD-BOOL","تأكيد",4,8,"لا")]);

    [Fact]
    public void Custom_value_review_freezes_normalized_old_new_values_and_excludes_noops()
    {
        var snapshot=ValueReviewSnapshot();
        var input=new Dictionary<string,string>{
            ["FLD-BOOL"]="TRUE",["FLD-RANK"]="  ",["FLD-NUM"]="١٢.٠٠",["FLD-DATE"]="2026-11-26"};
        var review=Assert.IsType<NativeCustomFieldValueReview>(
            NativeCustomFieldValueReview.Prepare(snapshot,Manager,"PRN-1",5,input));
        input["FLD-BOOL"]="false";
        Assert.Same(snapshot,review.Snapshot);
        Assert.Equal(new[]{"FLD-RANK","FLD-DATE","FLD-BOOL"},review.Changes.Select(x=>x.ColumnId));
        Assert.Equal("رقيب",review.Changes[0].OldValue);Assert.Equal("",review.Changes[0].NewValue);
        Assert.Equal("2026-11-26",review.Changes[1].NewValue);
        Assert.Equal("لا",review.Changes[2].OldValue);Assert.Equal("نعم",review.Changes[2].NewValue);
        Assert.True(review.MatchesCurrent(ValueReviewSnapshot(),Manager));
    }

    [Theory]
    [InlineData("FLD-NUM","12.000")]
    [InlineData("FLD-NUM","=1+2")]
    [InlineData("FLD-NUM","1e3")]
    [InlineData("FLD-DATE","2026-02-30")]
    [InlineData("FLD-BOOL","maybe")]
    [InlineData("FLD-RANK","رقيب")]
    [InlineData("FLD-RANK","bad\nvalue")]
    [InlineData("FLD-SYS-NAME","اسم")]
    [InlineData("fld-rank","ملازم")]
    [InlineData("FLD-UNKNOWN","x")]
    public void Custom_value_review_rejects_invalid_unknown_or_unchanged_values(string field,string value)
    {
        Assert.Null(NativeCustomFieldValueReview.Prepare(ValueReviewSnapshot(),Manager,"PRN-1",5,
            new Dictionary<string,string>{[field]=value}));
    }

    [Theory]
    [InlineData("session")]
    [InlineData("person")]
    [InlineData("revision")]
    [InlineData("caption")]
    [InlineData("type")]
    [InlineData("value")]
    [InlineData("missing")]
    public void Custom_value_review_rejects_changed_identity_or_catalogue(string change)
    {
        var snapshot=ValueReviewSnapshot();
        var input=new Dictionary<string,string>{["FLD-RANK"]="ملازم"};
        var review=Assert.IsType<NativeCustomFieldValueReview>(
            NativeCustomFieldValueReview.Prepare(snapshot,Manager,"PRN-1",5,input));
        var fields=snapshot.Fields.ToArray();
        if(change=="caption")fields[0]=fields[0] with {Caption="رتبة جديدة"};
        if(change=="type")fields[0]=fields[0] with {FieldType=2};
        if(change=="value")fields[0]=fields[0] with {Value="عريف"};
        if(change=="missing")fields=fields.Skip(1).ToArray();
        NativeIdentity actor=change=="session"?Manager with {SessionNonce="NEW"}:Manager;
        var person=change=="person"?"PRN-2":"PRN-1";
        var revision=change=="revision"?6:5;
        var current=NativeCustomFieldValueSnapshot.Freeze(actor,person,revision,person,revision,"أحمد","1234",true,1,fields);
        Assert.False(review.MatchesCurrent(current,actor));
        if(change is "session" or "person" or "revision")
            Assert.Null(NativeCustomFieldValueReview.Prepare(snapshot,actor,person,revision,input));
    }

    [Fact]
    public void Custom_value_review_does_not_accept_a_partially_invalid_batch()
    {
        Assert.Null(NativeCustomFieldValueReview.Prepare(ValueReviewSnapshot(),Manager,"PRN-1",5,
            new Dictionary<string,string>{["FLD-RANK"]="ملازم",["FLD-NUM"]="bad"}));
    }

    [Fact]
    public async Task Custom_values_ui_requires_review_and_single_verified_write()
    {
        var backend=new CustomBackend();var vm=new NativeCustomFieldValueViewModel();var row=Person();
        vm.Attach(backend,backend,()=>Manager,r=>ReferenceEquals(r,row));
        await vm.OpenAsync(row);Assert.True(vm.CanEdit);Assert.False(vm.CanConfirm);
        vm.Fields[0].NewValue="ملازم";vm.Prepare();Assert.True(vm.CanConfirm);
        vm.Fields[0].NewValue="عريف";Assert.False(vm.CanConfirm);
        await vm.ConfirmAsync();Assert.Equal(0,backend.Writes);
        vm.Prepare();await vm.ConfirmAsync();Assert.Equal(1,backend.Writes);
        Assert.NotNull(vm.Receipt);Assert.False(vm.HasUnverifiedCommit);
        await vm.ConfirmAsync();Assert.Equal(1,backend.Writes);
        bool refresh=false;vm.CommittedAndClosed+=()=>refresh=true;vm.Close();
        Assert.True(refresh);Assert.Empty(vm.Fields);
    }

    [Theory]
    [InlineData("clear")]
    [InlineData("session")]
    [InlineData("row")]
    [InlineData("cancel")]
    [InlineData("stale")]
    public async Task Custom_values_ui_rejects_revoked_confirmation_before_write(string change)
    {
        var backend=new CustomBackend();var vm=new NativeCustomFieldValueViewModel();var row=Person();
        NativeIdentity? actor=Manager;bool current=true;
        vm.Attach(backend,backend,()=>actor,r=>current && ReferenceEquals(r,row));
        await vm.OpenAsync(row);vm.Fields[0].NewValue="ملازم";vm.Prepare();
        using var ct=new CancellationTokenSource();bool observed=false;
        vm.PropertyChanged+=(_,_)=>
        {
            if(!vm.IsBusy || observed)return;observed=true;
            if(change=="clear")vm.ForceCancel();
            else if(change=="session")actor=Manager with {SessionNonce="NEW"};
            else if(change=="row")current=false;
            else if(change=="cancel")ct.Cancel();
            else backend.Stale=true;
        };
        await vm.ConfirmAsync(ct.Token);
        Assert.Equal(0,backend.Writes);Assert.False(vm.IsBusy);Assert.False(vm.HasUnverifiedCommit);
        Assert.False(vm.CanConfirm);
    }

    [Fact]
    public async Task Custom_values_ui_lost_reply_blocks_same_session_replay()
    {
        var backend=new CustomBackend{Lose=true};var vm=new NativeCustomFieldValueViewModel();var row=Person();
        vm.Attach(backend,backend,()=>Manager,r=>ReferenceEquals(r,row));
        await vm.OpenAsync(row);vm.Fields[0].NewValue="ملازم";vm.Prepare();
        await vm.ConfirmAsync();Assert.True(vm.HasUnverifiedCommit);Assert.Null(vm.Receipt);
        await vm.ConfirmAsync();vm.Close();await vm.OpenAsync(row);
        Assert.False(vm.IsOpen);Assert.Equal(1,backend.Writes);
    }
    private sealed class CustomBackend:INativeCustomFieldValueReader,INativeCustomFieldValueWriter
    {
        public int Writes;public bool Lose,Stale;
        public Task<NativeCustomFieldValueSnapshot> ReadCustomFieldValuesAsync(NativeIdentity actor,string id,long revision,CancellationToken ct=default)
        {
            var fields=CustomFields();if(Stale)fields[0]=fields[0] with {Value="changed"};
            return Task.FromResult(NativeCustomFieldValueSnapshot.Freeze(actor,id,revision,id,revision,"أحمد","1234",true,1,fields));
        }
        public Task<NativeCustomFieldValueReceipt> CommitCustomFieldValuesAsync(NativeIdentity actor,NativeCustomFieldValueReview review,string operationId,CancellationToken ct=default)
        {
            Writes++;if(Lose)throw new IOException("Lost receipt");
            return Task.FromResult(new NativeCustomFieldValueReceipt(review.Snapshot.PersonId,review.Snapshot.Revision+1,review.Changes.Count));
        }
    }

    private static NativePersonnelDisplayRow Person() =>
        new(1, "PRN-1", "1234", "رقيب", "أحمد", "المركز",
            "على القوة", true, 5, []);

    private static NativePersonnelMutationViewModel New(
        Backend backend, Func<NativeIdentity?> actor,
        Func<NativePersonnelDisplayRow, bool>? onPage = null)
    {
        var vm = new NativePersonnelMutationViewModel();
        vm.AttachBackend(backend, actor, onPage ?? (_ => true));
        return vm;
    }

    private sealed class Backend : INativePersonnelMutationBackend
    {
        public int Previews, Writes;
        public bool ArchivedConflict, ThrowAfterWrite;
        public Task<NativePersonnelMutationPreview>? PendingPreview;
        public readonly List<NativePersonnelMutationDraft> Drafts = [];
        public readonly List<NativePersonnelMutationPreview> CommitPreviews = [];

        public Task<NativePersonnelMutationPreview> PreviewAsync(
            NativeIdentity actor, NativePersonnelMutationDraft draft,
            CancellationToken ct = default)
        {
            Previews++;
            Drafts.Add(draft);
            return PendingPreview ?? Task.FromResult(MakePreview(draft));
        }

        public NativePersonnelMutationPreview MakePreview(
            NativePersonnelMutationDraft draft) =>
            new(draft, draft.Number, DateTime.Now.ToString("yyyy-MM-dd"),
                draft.IsCreate ? "" : new string('a', 64),
                draft.IsCreate && ArchivedConflict,
                draft.IsCreate && ArchivedConflict ? 1 : 0,
                draft.OriginalName, draft.OriginalNumber);

        public Task<NativePersonnelMutationReceipt> CommitAsync(
            NativeIdentity actor, NativePersonnelMutationPreview preview,
            string operationId, CancellationToken ct = default)
        {
            Writes++;
            CommitPreviews.Add(preview);
            if (ThrowAfterWrite) throw new IOException("Lost confirmation after commit");
            return Task.FromResult(new NativePersonnelMutationReceipt(
                preview.Draft.IsCreate, preview.Draft.IsCreate ? "PRN-NEW" :
                preview.Draft.PersonId, preview.Draft.IsCreate ? 1 : preview.Draft.BaseRevision + 1));
        }
    }
}
