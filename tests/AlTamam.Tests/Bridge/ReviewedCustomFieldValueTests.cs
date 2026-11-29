using System.Text.Json.Nodes;
using AlTamam.Application.Bridge;
using AlTamam.Contracts.Bridge;
using AlTamam.Domain.Enums;
using AlTamam.Infrastructure.Persistence;
using AlTamam.Tests.Fixtures;
using Xunit;

namespace AlTamam.Tests.Bridge;

public sealed class ReviewedCustomFieldValueTests : IAsyncLifetime, IDisposable
{
    private readonly string _path=SyntheticFixtures.CreateTempDatabasePath();
    private AlTamamDbContext _db=null!;
    private static readonly BridgePrincipal Actor=new("TST-REVIEW-GA","ga",UserRole.GeneralAdministration,"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa");
    public async Task InitializeAsync()
    {
        _db=new AlTamamDbContext(_path,SyntheticFixtures.TestKeyHex);
        await _db.InitializeAsync();
        Execute("""
            INSERT INTO Persons(PersonId,CurrentVisibleName,NormalizedName,CurrentServiceNumberA,
                NormalizedServiceNumberA,FirstRecordedLocalDate,FirstRecordedAtUtc,OrganizationalStatus,ActiveFlag,RowVersion)
            VALUES('TST-REVIEW-PERSON','فرد اختبار','فرد اختبار','987654','987654','2026-01-01','2026-01-01T00:00:00Z',1,1,1);
            INSERT INTO CustomFieldDefinitions(FieldDefinitionId,TechnicalKey,ArabicCaption,FieldType,DisplayOrder,
                IsSystemProtected,VisibleFlag,ActiveFlag,CreatedAtUtc)
            VALUES('FLD-REVIEW-A','custom_review_a','ملاحظة اختبار',1,5,0,1,1,'2026-01-01T00:00:00Z'),
                  ('FLD-REVIEW-B','custom_review_b','رقم اختبار',2,6,0,1,1,'2026-01-01T00:00:00Z');
            INSERT INTO CustomFieldValues(PersonId,FieldDefinitionId,FieldValueText,UpdatedAtUtc)
            VALUES('TST-REVIEW-PERSON','FLD-REVIEW-A','old','2026-01-01T00:00:00Z'),
                  ('TST-REVIEW-PERSON','FLD-REVIEW-B','12','2026-01-01T00:00:00Z');
            """);
    }
    private void Execute(string sql)
    {
        using var connection=_db.CreateOpenConnection();using var cmd=connection.CreateCommand();
        cmd.CommandText=sql;cmd.ExecuteNonQuery();
    }
    private object? Scalar(string sql)
    {
        using var connection=_db.CreateOpenConnection();using var cmd=connection.CreateCommand();
        cmd.CommandText=sql;return cmd.ExecuteScalar();
    }
    private static JsonObject Input()=>new()
    {
        ["personId"]="TST-REVIEW-PERSON",["expectedRevision"]=1L,["operationId"]=Guid.NewGuid().ToString("N"),
        ["values"]=new JsonObject{["FLD-REVIEW-A"]="new",["FLD-REVIEW-B"]="13"},
        ["reviewedFields"]=new JsonObject{
            ["FLD-REVIEW-A"]=new JsonObject{["caption"]="ملاحظة اختبار",["fieldType"]=1,["displayOrder"]=5,["oldValue"]="old",["newValue"]="new"},
            ["FLD-REVIEW-B"]=new JsonObject{["caption"]="رقم اختبار",["fieldType"]=2,["displayOrder"]=6,["oldValue"]="12",["newValue"]="13"}}
    };
    [Theory]
    [InlineData("caption")]
    [InlineData("type")]
    [InlineData("order")]
    [InlineData("old")]
    [InlineData("new")]
    [InlineData("hidden")]
    [InlineData("missing")]
    [InlineData("unnormalized")]
    public async Task Changed_review_rejects_entire_batch_before_revision_or_audit(string change)
    {
        var input=Input();
        if(change=="caption")Execute("UPDATE CustomFieldDefinitions SET ArabicCaption='تغير' WHERE FieldDefinitionId='FLD-REVIEW-B'");
        if(change=="type")Execute("UPDATE CustomFieldDefinitions SET FieldType=1 WHERE FieldDefinitionId='FLD-REVIEW-B'");
        if(change=="order")Execute("UPDATE CustomFieldDefinitions SET DisplayOrder=7 WHERE FieldDefinitionId='FLD-REVIEW-B'");
        if(change=="old")Execute("UPDATE CustomFieldValues SET FieldValueText='11' WHERE FieldDefinitionId='FLD-REVIEW-B'");
        if(change=="new")input["reviewedFields"]!["FLD-REVIEW-B"]!["newValue"]="14";
        if(change=="hidden")Execute("UPDATE CustomFieldDefinitions SET VisibleFlag=0 WHERE FieldDefinitionId='FLD-REVIEW-B'");
        if(change=="missing")((JsonObject)input["reviewedFields"]!).Remove("FLD-REVIEW-B");
        if(change=="unnormalized")input["values"]!["FLD-REVIEW-B"]="13.0";
        long audit=Convert.ToInt64(Scalar("SELECT COUNT(*) FROM AuditEvents"));
        var result=await new RosterCustomFieldValueService(_db).UpdateAsync(input,Actor,default);
        Assert.False(result.Success);
        Assert.Equal(1L,Convert.ToInt64(Scalar("SELECT RowVersion FROM Persons WHERE PersonId='TST-REVIEW-PERSON'")));
        Assert.Equal("old",Scalar("SELECT FieldValueText FROM CustomFieldValues WHERE FieldDefinitionId='FLD-REVIEW-A'"));
        Assert.Equal(audit,Convert.ToInt64(Scalar("SELECT COUNT(*) FROM AuditEvents")));
    }
    [Fact]
    public async Task Reviewed_batch_commits_once_and_legacy_payload_remains_supported()
    {
        var service=new RosterCustomFieldValueService(_db);
        var input=Input();
        long audit=Convert.ToInt64(Scalar("SELECT COUNT(*) FROM AuditEvents"));
        var done=await service.UpdateAsync(input,Actor,default);
        Assert.True(done.Success,done.UserMessage);
        Assert.Equal(2,Assert.IsType<JsonObject>(done.Data)["changedCount"]!.GetValue<int>());
        Assert.Equal(2L,Convert.ToInt64(Scalar("SELECT RowVersion FROM Persons WHERE PersonId='TST-REVIEW-PERSON'")));
        Assert.Equal("new",Scalar("SELECT FieldValueText FROM CustomFieldValues WHERE FieldDefinitionId='FLD-REVIEW-A'"));
        Assert.Equal(audit+2,Convert.ToInt64(Scalar("SELECT COUNT(*) FROM AuditEvents")));
        var replay=await service.UpdateAsync((JsonObject)input.DeepClone(),Actor,default);
        Assert.True(replay.Success,replay.UserMessage);
        Assert.True(JsonNode.DeepEquals((JsonObject)done.Data!, (JsonObject)replay.Data!));
        Assert.Equal(audit+2,Convert.ToInt64(Scalar("SELECT COUNT(*) FROM AuditEvents")));
        var legacy=Input();legacy.Remove("reviewedFields");legacy["expectedRevision"]=2L;
        legacy["values"]!["FLD-REVIEW-A"]="legacy";
        Assert.True((await service.UpdateAsync(legacy,Actor,default)).Success);
        Assert.Equal(3L,Convert.ToInt64(Scalar("SELECT RowVersion FROM Persons WHERE PersonId='TST-REVIEW-PERSON'")));
    }
    public Task DisposeAsync()=>Task.CompletedTask;
    public void Dispose(){_db?.Dispose();SyntheticFixtures.DeleteTempDatabase(_path);}
}
