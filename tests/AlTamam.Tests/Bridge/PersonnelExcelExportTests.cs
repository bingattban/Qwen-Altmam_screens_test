using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using System.Xml.Linq;
using AlTamam.Application.Bridge;
using AlTamam.Contracts.Bridge;
using AlTamam.Domain.Enums;
using AlTamam.Infrastructure.Persistence;
using AlTamam.Tests.Fixtures;
using Xunit;

namespace AlTamam.Tests.Bridge;

/// <summary>
/// Genuine SQLCipher-to-OOXML round trip: never confuse two people's records
/// after reuse of الرقم (ع), and always audit only scope/filename metadata.
/// </summary>
public sealed class PersonnelExcelExportTests : IAsyncLifetime,IDisposable
{
    private readonly string _dbPath=SyntheticFixtures.CreateTempDatabasePath();
    private readonly string _folder=Path.Combine(Path.GetTempPath(),
        "altamam-personnel-export-"+Guid.NewGuid().ToString("N"));
    private AlTamamDbContext _db=null!;
    private static readonly BridgePrincipal Actor=new("TST-EXCEL-ACTOR","test-executor",
        UserRole.GeneralAdministration,"eeeeeeeeeeeeeeeeeeeeeeeeeeeeeeee");

    public async Task InitializeAsync()
    {
        Directory.CreateDirectory(_folder);
        _db=new AlTamamDbContext(_dbPath,SyntheticFixtures.TestKeyHex);
        await _db.InitializeAsync();
        using var conn=_db.CreateOpenConnection();
        using var cmd=conn.CreateCommand();
        cmd.CommandText="""
            INSERT INTO AppSettings(SettingKey,SettingValue,UpdatedAtUtc)
            VALUES('PreferredBackupDirectory',$folder,'2026-10-26T08:00:00Z')
            ON CONFLICT(SettingKey) DO UPDATE SET SettingValue=excluded.SettingValue;
            INSERT INTO Persons(PersonId,CurrentVisibleName,NormalizedName,
                CurrentServiceNumberA,NormalizedServiceNumberA,
                FirstRecordedLocalDate,FirstRecordedAtUtc,OrganizationalStatus,
                ActiveFlag,RowVersion)
            VALUES('TST-XLSX-OLD','الموظف السابق','=FORMULA','3333','3333',
                '2026-09-01','2026-09-01T00:00:00Z',3,0,2),
                  ('TST-XLSX-NEW','الموظف الجديد','الموظف الجديد','3333','3333',
                '2026-10-06','2026-10-06T00:00:00Z',1,1,1);
            INSERT INTO PersonIdentityHistory(PersonId,NameSnapshot,ServiceNumberASnapshot,
                ValidFromLocalDate,ValidToLocalDate,ChangedByUserId,RecordedAtUtc,Reason)
            VALUES('TST-XLSX-OLD','=HYPERLINK("http://evil.example")','3333',
                '2026-09-01',NULL,'TEST','2026-09-01T00:00:00Z','سجل سابق'),
                  ('TST-XLSX-NEW','الموظف الجديد','3333',
                '2026-10-06',NULL,'TEST','2026-10-06T00:00:00Z','سجل جديد مستقل');
            INSERT INTO PersonAssignments(AssignmentId,PersonId,SiteId,ValidFromLocalDate,
                ValidToLocalDate,SourceMovementId,CreatedAtUtc)
            VALUES('TST-XLSX-A-OLD','TST-XLSX-OLD','SITE-UNSPECIFIED',
                '2026-09-01','2026-10-05',NULL,'2026-09-01T00:00:00Z'),
                  ('TST-XLSX-A-NEW','TST-XLSX-NEW','SITE-UNSPECIFIED',
                '2026-10-06',NULL,NULL,'2026-10-06T00:00:00Z');
            INSERT INTO AttendanceRecords(PersonId,AttendanceLocalDate,StatusId,
                StatusNameSnapshot,StatusSymbolSnapshot,StatusColorSnapshot,
                AssignmentIdAtEffectiveDate,SiteIdAtEffectiveDate,SiteNameSnapshot,
                Source,CreatedByUserId,CommittedAtUtc,IdempotencyKey)
            VALUES('TST-XLSX-OLD','2026-10-04','STS-ABSENT','غياب','غ','#ef4444',
                'TST-XLSX-A-OLD','SITE-UNSPECIFIED','غير محدد','manual','TEST',
                '2026-10-04T08:00:00Z','TST-XLSX-OLD-DAY'),
                  ('TST-XLSX-NEW','2026-10-07','STS-PRESENT','موجود','م','#38bdf8',
                'TST-XLSX-A-NEW','SITE-UNSPECIFIED','غير محدد','manual','TEST',
                '2026-10-07T08:00:00Z','TST-XLSX-NEW-DAY');
            INSERT INTO PersonnelMovements(MovementId,PersonId,PersonNameSnapshot,
                ServiceNumberASnapshot,MovementType,SourceSiteId,SourceSiteNameSnapshot,
                DestinationSiteId,DestinationSiteNameSnapshot,
                DestinationExternalName,SeparationReason,EffectiveLocalDate,
                CommittedAtUtc,ActorUserId,IdempotencyKey)
            VALUES('TST-XLSX-INT','TST-XLSX-OLD','الموظف السابق','3333',1,
                'SITE-UNSPECIFIED','غير محدد','SITE-UNSPECIFIED','غير محدد',
                NULL,NULL,'2026-10-01','2026-10-01T08:00:00Z','TEST','TST-MOV-INT'),
                  ('TST-XLSX-EXT','TST-XLSX-OLD','الموظف السابق','3333',2,
                'SITE-UNSPECIFIED','غير محدد',NULL,NULL,
                'جهة خارجية',NULL,'2026-10-03','2026-10-03T08:00:00Z','TEST','TST-MOV-EXT'),
                  ('TST-XLSX-SEP','TST-XLSX-OLD','الموظف السابق','3333',3,
                'SITE-UNSPECIFIED','غير محدد',NULL,NULL,
                NULL,'فصل معتمد','2026-10-05','2026-10-05T08:00:00Z','TEST','TST-MOV-SEP');
            """;
        cmd.Parameters.AddWithValue("$folder",_folder);
        await cmd.ExecuteNonQueryAsync();
        cmd.CommandText="""
            INSERT INTO AttendanceRevisions(PersonId,TargetLocalDate,BeforeStatusId,
                BeforeStatusNameSnapshot,AfterStatusId,AfterStatusNameSnapshot,Reason,
                ActorUserId,ExecutedAtUtc,AuthorizationMethod)
            VALUES('TST-XLSX-OLD','2026-10-04','STS-PRESENT','موجود',
                'STS-ABSENT','غياب','تصحيح موثق','TEST',
                '2026-10-04T08:10:00Z','authenticated-session-preview');
            """;
        await cmd.ExecuteNonQueryAsync();
        await _db.ExecuteInWriteTransactionAsync(async(c,t)=>{
            await BridgeAuditWriter.WriteAsync(c,t,TimeProvider.System,
                "PERSON_IDENTITY_CHANGE","تغيير هوية","TEST","test-executor",null,
                "Person","TST-XLSX-OLD","الموظف السابق",
                """{"name":"الاسم السابق"}""","""{"name":"الاسم الجديد"}""",
                "تغيير موثق","سبب التغيير","2026-10-04",
                Guid.NewGuid().ToString("N"),CancellationToken.None);
            return 0;
        });
    }
    private static string File(JsonObject o)=>o["filePath"]!.GetValue<string>();
    private static IEnumerable<XElement> Rows(ZipArchive zip,int index)
    {
        using var stream=zip.GetEntry($"xl/worksheets/sheet{index}.xml")!.Open();
        var doc=XDocument.Load(stream);
        XNamespace ns="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        return doc.Descendants(ns+"row").ToArray();
    }
    private static string[] Text(XElement row)
    {
        XNamespace ns="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        return row.Elements(ns+"c").Select(c=>
            c.Element(ns+"is")?.Element(ns+"t")?.Value??
            c.Element(ns+"v")?.Value??"").ToArray();
    }

    [Fact]
    public async Task InterruptedPersonnelPartial_IsNotDeletedByAConflictingRetry()
    {
        var svc=new PersonnelExcelExportService(_db);
        var request=new JsonObject
        {
            ["mode"]="report",["exportId"]=Guid.NewGuid().ToString("N"),
            ["personId"]="TST-XLSX-NEW",
            ["dateFrom"]="2026-10-01",["dateTo"]="2026-10-26"
        };
        var preview=await svc.PreviewReportAsync(request,CancellationToken.None);
        Assert.True(preview.Success,preview.UserMessage);
        string destination=Path.Combine(_folder,
            Assert.IsType<JsonObject>(preview.Data)["fileName"]!.GetValue<string>());
        string partial=destination+".part";
        byte[] prior=[17,23,41,59];
        await System.IO.File.WriteAllBytesAsync(partial,prior);
        using var connection=_db.CreateOpenConnection();
        using var cmd=connection.CreateCommand();
        cmd.CommandText="SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='PERSONNEL_EXCEL_EXPORT';";
        long before=Convert.ToInt64(await cmd.ExecuteScalarAsync());
        var result=await svc.ExportAsync(request,Actor,CancellationToken.None);
        Assert.False(result.Success);
        Assert.Equal(prior,await System.IO.File.ReadAllBytesAsync(partial));
        Assert.False(System.IO.File.Exists(destination));
        Assert.Equal(before,Convert.ToInt64(await cmd.ExecuteScalarAsync()));
    }

    [Fact]
    public async Task SinglePersonExcel_UsesServerResolvedPersonNameInActualWorkbookFilename()
    {
        var svc=new PersonnelExcelExportService(_db);
        var input=new JsonObject
        {
            ["mode"]="report",["exportId"]=Guid.NewGuid().ToString("N"),
            ["personId"]="TST-XLSX-NEW",
            ["dateFrom"]="2026-10-01",["dateTo"]="2026-10-26"
        };
        var preview=await svc.PreviewReportAsync(input,CancellationToken.None);
        Assert.True(preview.Success,preview.UserMessage);
        var expected=Assert.IsType<JsonObject>(preview.Data)["fileName"]!.GetValue<string>();
        Assert.Contains("الموظف الجديد",expected);
        Assert.DoesNotContain("TST-XLSX-NEW",expected);
        var exported=await svc.ExportAsync(input,Actor,CancellationToken.None);
        Assert.True(exported.Success,exported.UserMessage);
        var output=Assert.IsType<JsonObject>(exported.Data);
        Assert.Equal(expected,output["fileName"]!.GetValue<string>());
        Assert.True(System.IO.File.Exists(File(output)));
        Assert.True(_db.HasValidIntegrity());
    }

    [Fact]
    public async Task AddedPersonColumn_AppearsInActualIndividualAndGroupExcel()
    {
        using(var conn=_db.CreateOpenConnection())
        using(var cmd=conn.CreateCommand())
        {
            cmd.CommandText="""
                INSERT INTO CustomFieldDefinitions(
                    FieldDefinitionId,TechnicalKey,ArabicCaption,FieldType,
                    DisplayOrder,IsSystemProtected,VisibleFlag,ActiveFlag,CreatedAtUtc)
                VALUES('FLD-PERSON-EXCEL','custom_person_excel','التخصص',1,
                    5,0,1,1,'2026-10-01T00:00:00Z');
                INSERT INTO CustomFieldValues(
                    PersonId,FieldDefinitionId,FieldValueText,UpdatedAtUtc)
                VALUES('TST-XLSX-NEW','FLD-PERSON-EXCEL','هندسة',
                    '2026-10-07T08:00:00Z');
                """;
            await cmd.ExecuteNonQueryAsync();
        }
        var svc=new PersonnelExcelExportService(_db);
        foreach(bool group in new[]{false,true})
        {
            var request=new JsonObject{
                ["mode"]="report",["exportId"]=Guid.NewGuid().ToString("N"),
                ["dateFrom"]="2026-10-01",["dateTo"]="2026-10-26"
            };
            if(group)
                request["personIds"]=new JsonArray("TST-XLSX-OLD","TST-XLSX-NEW");
            else
                request["personId"]="TST-XLSX-NEW";
            var exported=await svc.ExportAsync(request,Actor,CancellationToken.None);
            Assert.True(exported.Success,exported.UserMessage);
            using var archive=ZipFile.OpenRead(File(Assert.IsType<JsonObject>(exported.Data)));
            ExcelLayoutAssertions.Verify(archive,1);
            var rows=Rows(archive,1).ToArray();
            Assert.Contains("التخصص",Text(rows[0]));
            Assert.Contains(rows.Skip(1),row=>Text(row).Contains("هندسة"));
        }
    }

    [Fact]
    public async Task GroupWorkbook_UsesIndependentDisplayOrdinalsWithoutExposingPersonId_ExportAudited()
    {
        var svc=new PersonnelExcelExportService(_db);
        string id=Guid.NewGuid().ToString("N");
        var request=new JsonObject{
            ["mode"]="report",["exportId"]=id,
            ["personIds"]=new JsonArray("TST-XLSX-OLD","TST-XLSX-NEW"),
            ["dateFrom"]="2026-10-01",["dateTo"]="2026-10-26"
        };
        var report = await new PersonnelReportService(_db).ReportAsync(
            (JsonObject)request.DeepClone(), CancellationToken.None);
        Assert.True(report.Success, report.UserMessage);
        var canonical = Assert.IsType<JsonObject>(report.Data);
        Assert.Equal(2L, canonical["attendanceTotal"]!.GetValue<long>());
        var dispatcher = BridgeHandlerCatalog.Create(new BridgeSharedServices(_db));
        foreach (string action in new[] { "BuildPersonLifetimeReport",
            "QueryPersonAttendanceTimeline", "QueryPersonAttendanceTotals",
            "QueryPersonOperationsTimeline" })
        {
            var envelope = new JsonObject {
                ["requestId"]=Guid.NewGuid().ToString("N"), ["protocolVersion"]=BridgeProtocol.ProtocolVersion,
                ["action"]=action, ["sessionNonce"]=Actor.SessionNonce, ["payload"]=request.DeepClone()
            };
            var native = await dispatcher.DispatchAsync(envelope.ToJsonString(),
                LocalWebUiOrigin.BaseUrl, true,
                nonce => Task.FromResult<BridgePrincipal?>(nonce == Actor.SessionNonce ? Actor : null));
            Assert.True(native.Response.Success, native.Response.UserMessage);
            Assert.True(JsonNode.DeepEquals(canonical, Assert.IsType<JsonObject>(native.Response.Data)));
        }
        var preview=await svc.PreviewReportAsync(request,CancellationToken.None);
        Assert.True(preview.Success,preview.UserMessage);
        var p=Assert.IsType<JsonObject>(preview.Data);
        Assert.StartsWith("تقرير جماعي_",p["fileName"]!.GetValue<string>());
        Assert.Contains(DateTime.Now.ToString("yyyy-MM-dd"),p["fileName"]!.GetValue<string>());
        Assert.Equal(_folder,p["directory"]!.GetValue<string>());
        var exported=await svc.ExportAsync((JsonObject)request.DeepClone(),Actor,CancellationToken.None);
        Assert.True(exported.Success,exported.UserMessage);
        var result=Assert.IsType<JsonObject>(exported.Data);
        Assert.Equal(p["fileName"]!.GetValue<string>(),result["fileName"]!.GetValue<string>());
        var file=File(result);
        Assert.True(System.IO.File.Exists(file));
        using(var zip=ZipFile.OpenRead(file))
        {
            Assert.Equal(9,zip.Entries.Count(e=>e.FullName.StartsWith("xl/worksheets/sheet")&&
                e.FullName.EndsWith(".xml")));
            var people=Rows(zip,1).Select(Text).ToArray();
            Assert.Equal(4,people.Length);
            Assert.Equal("1",people[1][0]);
            Assert.Equal("2",people[2][0]);
            Assert.Equal("3333",people[1][1]);
            Assert.Equal("3333",people[2][1]);
            Assert.All(Enumerable.Range(1,9),index=>{
                foreach(var cell in Rows(zip,index).SelectMany(Text))
                {
                    Assert.DoesNotContain("TST-XLSX-OLD",cell);
                    Assert.DoesNotContain("TST-XLSX-NEW",cell);
                    Assert.DoesNotContain("PersonId",cell);
                    Assert.DoesNotContain("MovementId",cell);
                    Assert.DoesNotContain("SiteId",cell);
                }
            });
            Assert.Equal("إجمالي المجموعة",people[3][0]);
            Assert.Equal(canonical["attendanceTotal"]!.GetValue<long>().ToString(
                System.Globalization.CultureInfo.InvariantCulture), people[3][5]);
            Assert.Contains("غياب (1)",people[3][9]);
            Assert.Contains("موجود (1)",people[3][9]);
            var history=Rows(zip,2).Select(Text).ToArray();
            Assert.Equal(canonical["attendanceTotal"]!.GetValue<long>(), (long)history.Length - 1);
            XNamespace spreadsheet="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            var dateCell=Rows(zip,2).Skip(1).First()
                .Elements(spreadsheet+"c").ElementAt(3);
            Assert.Equal("n",(string?)dateCell.Attribute("t"));
            Assert.Equal("1",(string?)dateCell.Attribute("s"));
            var dateSerial=double.Parse(dateCell.Element(spreadsheet+"v")!.Value,
                System.Globalization.CultureInfo.InvariantCulture);
            Assert.Equal("2026-10-04",DateTime.FromOADate(dateSerial).ToString("yyyy-MM-dd"));
            Assert.NotNull(zip.GetEntry("xl/styles.xml"));
            Assert.Equal("1",history[1][0]);
            Assert.Equal("2",history[2][0]);
            Assert.Equal("غياب",history[1][4]);
            Assert.Equal("موجود",history[2][4]);
            var combined=Rows(zip,9).Select(Text).ToArray();
            Assert.Equal(3,combined.Length);
            Assert.Equal("تاريخ التحضير",combined[0][0]);
            Assert.Equal("عدد الوقائع",combined[0][2]);
            Assert.Equal(2,combined.Skip(1).Sum(row=>int.Parse(row[2])));
            Assert.Equal(2,combined.Skip(1).Sum(row=>int.Parse(row[3])));
            Assert.Contains(combined,row=>row.Contains("غياب"));
            Assert.Contains(combined,row=>row.Contains("موجود"));
            var movements=Rows(zip,3).Select(Text).ToArray();
            Assert.Equal(4,movements.Length);
            Assert.All(movements.Skip(1),x=>Assert.Equal("1",x[0]));
            var audits=Rows(zip,4).Select(Text).ToArray();
            Assert.Equal(2,audits.Length);
            Assert.Equal("""{"name":"الاسم السابق"}""",audits[1][7]);
            Assert.Equal("""{"name":"الاسم الجديد"}""",audits[1][8]);
            var revisionRows=Rows(zip,6).Select(Text).ToArray();
            Assert.Equal(2,revisionRows.Length);
            Assert.Equal("1",revisionRows[1][0]);
            Assert.Equal("تصحيح موثق",revisionRows[1][4]);
            Assert.Equal("موجود",revisionRows[1][2]);
            Assert.Equal("غياب",revisionRows[1][3]);
            var names=Rows(zip,5).Select(Text).ToArray();
            Assert.Contains(names,x=>x.Contains("=HYPERLINK(\"http://evil.example\")"));
            foreach(var entry in zip.Entries.Where(e=>e.FullName.StartsWith("xl/worksheets/")))
            {
                using var stream=entry.Open();
                var xml=XDocument.Load(stream);
                XNamespace ns="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
                Assert.Empty(xml.Descendants(ns+"f")); // no spreadsheet-formula injection
            }
        }
        using(var c=_db.CreateOpenConnection())
        using(var q=c.CreateCommand())
        {
            q.CommandText="SELECT NewValueJson FROM AuditEvents WHERE OperationCode='PERSONNEL_EXCEL_EXPORT';";
            var evidence=(string?)await q.ExecuteScalarAsync();
            Assert.NotNull(evidence);
            var meta=Assert.IsType<JsonObject>(JsonNode.Parse(evidence));
            Assert.StartsWith("تقرير جماعي_",meta["fileName"]!.GetValue<string>());
            Assert.Equal(2,meta["personCount"]!.GetValue<int>());
            Assert.DoesNotContain("الموظف السابق",meta.ToJsonString());
            Assert.DoesNotContain("الاسم الجديد",meta.ToJsonString());
        }
        Assert.False((await svc.ExportAsync(request,Actor,CancellationToken.None)).Success);
    }

    [Theory]
    [InlineData("internal","نقل داخلي")]
    [InlineData("external","نقل خارجي")]
    public async Task MovementArchives_ExportOnlyMatchingType_WithNamedFiles(
        string type,string title)
    {
        var svc=new PersonnelExcelExportService(_db);
        var payload=new JsonObject{["mode"]="movementArchive",["type"]=type,
            ["exportId"]=Guid.NewGuid().ToString("N")};
        var exported=await svc.ExportAsync(payload,Actor,CancellationToken.None);
        Assert.True(exported.Success,exported.UserMessage);
        var file=File(Assert.IsType<JsonObject>(exported.Data));
        Assert.StartsWith(title+"_",Path.GetFileName(file));
        Assert.Contains(DateTime.Now.ToString("yyyy-MM-dd"),Path.GetFileName(file));
        using var zip=ZipFile.OpenRead(file);
        var rows=Rows(zip,1).Select(Text).ToArray();
        Assert.Equal(2,rows.Length);
        Assert.Equal("1",rows[1][0]);
        Assert.Equal("3333",rows[1][1]);
    }

    [Fact]
    public async Task DismissalArchive_UsesOwnExcelFilename_AndRejectsInvalidPreview()
    {
        var svc=new PersonnelExcelExportService(_db);
        var r=await svc.ExportAsync(new JsonObject{
            ["mode"]="separationArchive",["exportId"]=Guid.NewGuid().ToString("N")
        },Actor,CancellationToken.None);
        Assert.True(r.Success,r.UserMessage);
        var file=File(Assert.IsType<JsonObject>(r.Data));
        Assert.StartsWith("أرشيف الفصل_",Path.GetFileName(file));
        using var zip=ZipFile.OpenRead(file);
        Assert.Equal("1",Text(Rows(zip,1).Last())[0]);
        Assert.False((await svc.PreviewReportAsync(new JsonObject{
            ["personId"]="TST-XLSX-NEW",["dateFrom"]="2026-12-01",["dateTo"]="2026-01-01"
        },CancellationToken.None)).Success);
        Assert.False((await svc.ExportAsync(new JsonObject{
            ["mode"]="movementArchive",["type"]="both"
        },Actor,CancellationToken.None)).Success);
    }


    [Fact]
    public async Task Phase09_ExportCancellationNeverLeavesPublishedOrPartialWorkbook()
    {
        var payload=new JsonObject{
            ["mode"]="report",["exportId"]=Guid.NewGuid().ToString("N"),
            ["personIds"]=new JsonArray("TST-XLSX-OLD","TST-XLSX-NEW")
        };
        using var canceled=new CancellationTokenSource();
        canceled.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>
            new PersonnelExcelExportService(_db).ExportAsync(payload,Actor,canceled.Token));
        Assert.Empty(Directory.GetFiles(_folder,"*.part"));
        Assert.Empty(Directory.GetFiles(_folder,"*.xlsx"));
    }

    private static JsonObject NativeIndividualRequest() => new()
    {
        ["personId"]="TST-XLSX-OLD",["dateFrom"]="2026-09-01",
        ["dateTo"]="2026-10-31",["siteId"]="",["statusId"]="",["movementType"]=0
    };

    [Fact]
    public async Task NativeIndividualPreviewIsReadOnly_ConfirmPublishesNineSheets()
    {
        var svc=new PersonnelIndividualExcelExportService(_db);
        var request=NativeIndividualRequest();
        var preview=await svc.PreviewAsync(request,_=>Task.CompletedTask,CancellationToken.None);
        Assert.True(preview.Success,preview.UserMessage);
        var approved=Assert.IsType<JsonObject>(preview.Data);
        Assert.Empty(Directory.GetFiles(_folder));
        Assert.Equal("TST-XLSX-OLD",approved["personId"]!.GetValue<string>());
        Assert.Equal(1L,approved["attendanceTotal"]!.GetValue<long>());
        Assert.Equal(3L,approved["movementTotal"]!.GetValue<long>());
        var result=await svc.ExportAsync(request,approved["fingerprint"]!.GetValue<string>(),
            _=>Task.CompletedTask,CancellationToken.None);
        Assert.True(result.Success,result.UserMessage);
        var receipt=Assert.IsType<JsonObject>(result.Data);
        var file=File(receipt);
        Assert.Equal(_folder,Path.GetDirectoryName(file));
        Assert.Equal(9,receipt["sheetCount"]!.GetValue<int>());
        using(var zip=ZipFile.OpenRead(file))
        {
            Assert.Equal(9,zip.Entries.Count(e=>e.FullName.StartsWith("xl/worksheets/sheet")
                && e.FullName.EndsWith(".xml")));
            Assert.Contains("TST-XLSX-OLD",Rows(zip,1).SelectMany(Text));
            Assert.DoesNotContain("TST-XLSX-NEW",Rows(zip,1).SelectMany(Text));
        }
        Assert.Empty(Directory.GetFiles(_folder,"*.part"));
        Assert.True(_db.HasValidIntegrity());
    }

    [Fact]
    public async Task NativeIndividualRejectsChangedEvidenceAndChangedFilters()
    {
        var svc=new PersonnelIndividualExcelExportService(_db);
        var request=NativeIndividualRequest();
        var preview=await svc.PreviewAsync(request,_=>Task.CompletedTask,CancellationToken.None);
        Assert.True(preview.Success,preview.UserMessage);
        var fingerprint=Assert.IsType<JsonObject>(preview.Data)["fingerprint"]!.GetValue<string>();
        var changed=(JsonObject)request.DeepClone();
        changed["dateFrom"]="2026-10-01";
        Assert.False((await svc.ExportAsync(changed,fingerprint,_=>Task.CompletedTask,
            CancellationToken.None)).Success);
        using(var c=_db.CreateOpenConnection())
        using(var cmd=c.CreateCommand())
        {
            cmd.CommandText="UPDATE Persons SET CurrentVisibleName='اسم مصحح' WHERE PersonId='TST-XLSX-OLD';";
            await cmd.ExecuteNonQueryAsync();
        }
        Assert.False((await svc.ExportAsync(request,fingerprint,_=>Task.CompletedTask,
            CancellationToken.None)).Success);
        Assert.Empty(Directory.GetFiles(_folder));
    }

    [Fact]
    public async Task NativeIndividualRevocationAfterPublicationRemovesOnlyNewWorkbook()
    {
        var svc=new PersonnelIndividualExcelExportService(_db);
        var request=NativeIndividualRequest();
        string existing=Path.Combine(_folder,"existing.xlsx");
        await System.IO.File.WriteAllTextAsync(existing,"previous export");
        var preview=await svc.PreviewAsync(request,_=>Task.CompletedTask,CancellationToken.None);
        Assert.True(preview.Success,preview.UserMessage);
        var fingerprint=Assert.IsType<JsonObject>(preview.Data)["fingerprint"]!.GetValue<string>();
        Task Authorize(CancellationToken ct)
        {
            if(Directory.GetFiles(_folder,"*.xlsx").Length>1)
                throw new UnauthorizedAccessException();
            return Task.CompletedTask;
        }
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>
            svc.ExportAsync(request,fingerprint,Authorize,CancellationToken.None));
        Assert.Equal(new[]{existing},Directory.GetFiles(_folder));
        Assert.Equal("previous export",await System.IO.File.ReadAllTextAsync(existing));
    }

    [Fact]
    public async Task NativeIndividualDenialAndCancellationDoNotPublish()
    {
        var svc=new PersonnelIndividualExcelExportService(_db);
        var request=NativeIndividualRequest();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>svc.PreviewAsync(request,
            _=>Task.FromException(new UnauthorizedAccessException()),CancellationToken.None));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>svc.PreviewAsync(request,
            _=>Task.CompletedTask,new CancellationToken(true)));
        Assert.False((await svc.ExportAsync(request,"not-approved",_=>Task.CompletedTask,
            CancellationToken.None)).Success);
        Assert.Empty(Directory.GetFiles(_folder));
    }

    [Fact]
    public async Task NativeIndividualAuditedExportRecordsMetadataWithoutHistoricalContent()
    {
        var svc = new PersonnelIndividualExcelExportService(_db);
        var request = NativeIndividualRequest();
        var preview = await svc.PreviewAsync(request, _=>Task.CompletedTask, CancellationToken.None);
        Assert.True(preview.Success, preview.UserMessage);
        var fingerprint = Assert.IsType<JsonObject>(preview.Data)["fingerprint"]!.GetValue<string>();
        var exported = await svc.ExportAuditedAsync(request, fingerprint,
            _=>Task.FromResult(Actor), CancellationToken.None);
        Assert.True(exported.Success, exported.UserMessage);
        var receipt = Assert.IsType<JsonObject>(exported.Data);
        Assert.True(System.IO.File.Exists(File(receipt)));
        using var c = _db.CreateOpenConnection();
        using var q = c.CreateCommand();
        q.CommandText = "SELECT NewValueJson FROM AuditEvents WHERE OperationCode='PERSONNEL_EXCEL_EXPORT';";
        var audit = Assert.IsType<string>(await q.ExecuteScalarAsync());
        var meta = JsonNode.Parse(audit)!.AsObject();
        Assert.Equal(Path.GetFileName(File(receipt)), meta["fileName"]!.GetValue<string>());
        Assert.Equal("nativeIndividual",meta["mode"]!.GetValue<string>());
        Assert.Equal(fingerprint,meta["fingerprint"]!.GetValue<string>());
        Assert.Equal(Convert.ToHexString(SHA256.HashData(await System.IO.File.ReadAllBytesAsync(File(receipt)))).ToLowerInvariant(),
            meta["sha256"]!.GetValue<string>());
        Assert.False(meta.ContainsKey("filePath"));
        q.CommandText = "SELECT COUNT(*) FROM AppSettings WHERE SettingKey LIKE 'NativeExportIntent:%';";
        Assert.Equal(0L,Convert.ToInt64(await q.ExecuteScalarAsync()));
        Assert.DoesNotContain("الموظف السابق",audit);
        Assert.DoesNotContain(Actor.SessionNonce,audit);
        Assert.True(_db.HasValidIntegrity());
    }

    [Fact]
    public async Task NativeIndividualChangedPublishedBytesArePreservedAndNeverAudited()
    {
        var svc = new PersonnelIndividualExcelExportService(_db);
        var request = NativeIndividualRequest();
        var preview = await svc.PreviewAsync(request, _=>Task.CompletedTask, CancellationToken.None);
        Assert.True(preview.Success, preview.UserMessage);
        var fingerprint = Assert.IsType<JsonObject>(preview.Data)["fingerprint"]!.GetValue<string>();
        byte[] replacement = [3, 14, 15, 92];
        string? replaced = null;
        string? originalHash = null;
        async Task<BridgePrincipal> Resolve(CancellationToken ct)
        {
            var files = Directory.GetFiles(_folder, "*.xlsx");
            if (files.Length == 1 && replaced is null)
            {
                replaced = files[0];
                originalHash = Convert.ToHexString(SHA256.HashData(System.IO.File.ReadAllBytes(replaced))).ToLowerInvariant();
                // Inspect through a separate encrypted connection before audit.
                using var conn = _db.CreateOpenConnection();
                using var check = conn.CreateCommand();
                check.CommandText = "SELECT SettingValue FROM AppSettings WHERE SettingKey LIKE 'NativeExportIntent:%';";
                var pending = JsonNode.Parse(Assert.IsType<string>(check.ExecuteScalar()))!.AsObject();
                Assert.Equal("prepared", pending["state"]!.GetValue<string>());
                Assert.Equal(replaced, pending["destination"]!.GetValue<string>());
                Assert.Equal(originalHash, pending["sha256"]!.GetValue<string>());
                var during = await new ExportPublicationRecoveryReader(_db)
                    .ReadAsync(_=>Task.FromResult(Actor),ct);
                var active = Assert.Single(during.Items);
                Assert.Equal(pending["id"]!.GetValue<string>(),active.OperationId);
                Assert.Equal(ExportRecoveryObservation.ActiveInThisProcess,active.Observation);
                Assert.Empty(active.FileName);
                Assert.Empty(active.Mode);
                System.IO.File.WriteAllBytes(replaced, replacement);
            }
            return Actor;
        }
        var result = await svc.ExportAuditedAsync(request, fingerprint, Resolve, CancellationToken.None);
        Assert.False(result.Success);
        Assert.NotNull(replaced);
        Assert.Equal(replacement, await System.IO.File.ReadAllBytesAsync(replaced!));
        Assert.Equal(new[]{replaced!}, Directory.GetFiles(_folder));
        using var c = _db.CreateOpenConnection();
        using var q = c.CreateCommand();
        q.CommandText = "SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='PERSONNEL_EXCEL_EXPORT';";
        Assert.Equal(0L,Convert.ToInt64(await q.ExecuteScalarAsync()));
        q.CommandText = "SELECT SettingValue FROM AppSettings WHERE SettingKey LIKE 'NativeExportIntent:%';";
        var retained = JsonNode.Parse(Assert.IsType<string>(await q.ExecuteScalarAsync()))!.AsObject();
        Assert.Equal("prepared", retained["state"]!.GetValue<string>());
        Assert.Equal(originalHash, retained["sha256"]!.GetValue<string>());
        Assert.Equal(replaced, retained["destination"]!.GetValue<string>());
        Assert.Equal(fingerprint, retained["fingerprint"]!.GetValue<string>());
        Assert.False(retained.ContainsKey("personId"));
        Assert.DoesNotContain(Actor.SessionNonce, retained.ToJsonString());
        var after = await new ExportPublicationRecoveryReader(_db)
            .ReadAsync(_=>Task.FromResult(Actor),CancellationToken.None);
        var observed = Assert.Single(after.Items);
        Assert.Equal(retained["id"]!.GetValue<string>(),observed.OperationId);
        Assert.Equal(ExportRecoveryObservation.DifferentBytes,observed.Observation);
    }

    [Fact]
    public async Task NativeIndividualAuditedExportRejectsChangedPrincipalAfterPublication()
    {
        var svc = new PersonnelIndividualExcelExportService(_db);
        var request = NativeIndividualRequest();
        var preview = await svc.PreviewAsync(request, _=>Task.CompletedTask, CancellationToken.None);
        Assert.True(preview.Success, preview.UserMessage);
        var fingerprint = Assert.IsType<JsonObject>(preview.Data)["fingerprint"]!.GetValue<string>();
        Task<BridgePrincipal> Resolve(CancellationToken ct) =>
            Task.FromResult(Directory.GetFiles(_folder,"*.xlsx").Length == 0
                ? Actor : new BridgePrincipal(Actor.UserId,Actor.Username,Actor.Role,"other-session"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>
            svc.ExportAuditedAsync(request,fingerprint,Resolve,CancellationToken.None));
        Assert.Empty(Directory.GetFiles(_folder));
        using var c = _db.CreateOpenConnection();
        using var q = c.CreateCommand();
        q.CommandText = "SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='PERSONNEL_EXCEL_EXPORT';";
        Assert.Equal(0L,Convert.ToInt64(await q.ExecuteScalarAsync()));
        var after = await new ExportPublicationRecoveryReader(_db)
            .ReadAsync(_=>Task.FromResult(Actor),CancellationToken.None);
        Assert.Equal(ExportRecoveryObservation.NoFileObserved,Assert.Single(after.Items).Observation);
    }

    [Fact]
    public async Task NativeRecoveryReadbackClassifiesPendingEvidenceWithoutMutatingFilesOrLedger()
    {
        var expected = new Dictionary<string,ExportRecoveryObservation>();
        var raw = new Dictionary<string,string>();
        byte[] bytes = [10,20,30,40];
        string hash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        using var connection = _db.CreateOpenConnection();
        using var insert = connection.CreateCommand();
        insert.CommandText = "INSERT INTO AppSettings(SettingKey,SettingValue,UpdatedAtUtc) VALUES($key,$value,'2026-11-01T00:00:00Z');";
        var key = insert.Parameters.AddWithValue("$key","");
        var value = insert.Parameters.AddWithValue("$value","");
        async Task Seed(ExportRecoveryObservation observation, string state="prepared",
            bool final=false, bool part=false, bool different=false, bool outside=false, bool malformed=false)
        {
            string id=Guid.NewGuid().ToString("N");
            string filename="تقرير_فردي_20261101_120000_"+id+".xlsx";
            string path=Path.Combine(outside?Path.GetDirectoryName(_dbPath)!:_folder,filename);
            if(final) await System.IO.File.WriteAllBytesAsync(path,different?new byte[]{9}:bytes);
            if(part) await System.IO.File.WriteAllBytesAsync(path+".part",bytes);
            string record = malformed ? "{}" : new JsonObject
            {
                ["version"]=1,["id"]=id,["mode"]="nativeIndividual",
                ["destination"]=path,["fingerprint"]=new string('a',64),
                ["state"]=state,["sha256"]=state=="prepared"?hash:null
            }.ToJsonString();
            key.Value="NativeExportIntent:"+id;
            value.Value=record;
            Assert.Equal(1,await insert.ExecuteNonQueryAsync());
            expected[id]=observation;
            raw[id]=record;
        }
        await Seed(ExportRecoveryObservation.MatchingPublication,final:true);
        await Seed(ExportRecoveryObservation.MatchingTemporary,part:true);
        await Seed(ExportRecoveryObservation.DifferentBytes,final:true,different:true);
        await Seed(ExportRecoveryObservation.AmbiguousFiles,final:true,part:true);
        await Seed(ExportRecoveryObservation.NoFileObserved);
        await Seed(ExportRecoveryObservation.WritingEvidence,state:"writing",part:true);
        await Seed(ExportRecoveryObservation.OutsideApprovedDirectory,outside:true);
        await Seed(ExportRecoveryObservation.InvalidEvidence,malformed:true);
        var before=Directory.GetFiles(_folder).ToDictionary(p=>p,
            p=>Convert.ToHexString(SHA256.HashData(System.IO.File.ReadAllBytes(p))));
        using var read=connection.CreateCommand();
        read.CommandText="SELECT COUNT(*) FROM AuditEvents;";
        long audits=Convert.ToInt64(await read.ExecuteScalarAsync());
        var service=new ExportPublicationRecoveryReader(_db);
        var snapshot=await service.ReadAsync(_=>Task.FromResult(Actor),CancellationToken.None);
        Assert.False(snapshot.MoreAvailable);
        Assert.Equal(expected.Count,snapshot.Items.Count);
        foreach(var item in snapshot.Items)
        {
            Assert.Equal(expected[item.OperationId],item.Observation);
            Assert.False(Path.IsPathFullyQualified(item.FileName));
        }
        Assert.Equal(before.Count,Directory.GetFiles(_folder).Length);
        foreach(var entry in before)
            Assert.Equal(entry.Value,Convert.ToHexString(SHA256.HashData(System.IO.File.ReadAllBytes(entry.Key))));
        Assert.Equal(audits,Convert.ToInt64(await read.ExecuteScalarAsync()));
        read.CommandText="SELECT SettingValue FROM AppSettings WHERE SettingKey=$key;";
        var parameter=read.Parameters.AddWithValue("$key","");
        foreach(var entry in raw)
        {
            parameter.Value="NativeExportIntent:"+entry.Key;
            Assert.Equal(entry.Value,await read.ExecuteScalarAsync());
        }
    }

    [Theory]
    [InlineData("record")]
    [InlineData("removed")]
    [InlineData("folder")]
    [InlineData("audit")]
    public async Task NativeRecoveryReadbackDiscardsChangedEvidenceBeforeReturning(string change)
    {
        string id=Guid.NewGuid().ToString("N");
        string path=Path.Combine(_folder,"تقرير_فردي_20261101_120000_"+id+".xlsx");
        byte[] bytes=[11,22,33,44];
        await System.IO.File.WriteAllBytesAsync(path,bytes);
        string record=new JsonObject
        {
            ["version"]=1,["id"]=id,["mode"]="nativeIndividual",
            ["destination"]=path,["fingerprint"]=new string('a',64),
            ["state"]="prepared",["sha256"]=Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()
        }.ToJsonString();
        using var connection=_db.CreateOpenConnection();
        using var command=connection.CreateCommand();
        command.CommandText="INSERT INTO AppSettings(SettingKey,SettingValue,UpdatedAtUtc) VALUES($key,$record,'2026-11-01T00:00:00Z');";
        command.Parameters.AddWithValue("$key","NativeExportIntent:"+id);
        command.Parameters.AddWithValue("$record",record);
        Assert.Equal(1,await command.ExecuteNonQueryAsync());
        var service=new ExportPublicationRecoveryReader(_db);
        var before=await service.ReadAsync(_=>Task.FromResult(Actor),CancellationToken.None);
        Assert.Equal(ExportRecoveryObservation.MatchingPublication,Assert.Single(before.Items).Observation);
        int calls=0;
        async Task<BridgePrincipal> Resolve(CancellationToken token)
        {
            // Third authorization is after the initial filesystem observation.
            if(++calls==3)
            {
                if(change=="audit")
                {
                    await _db.ExecuteInWriteTransactionAsync(async(c,tx)=>{
                        await BridgeAuditWriter.WriteAsync(c,tx,TimeProvider.System,
                            "PERSONNEL_EXCEL_EXPORT","test concurrent audit",Actor.UserId,Actor.Username,null,
                            "Export",id,"test","{}","{}","test",null,"2026-11-01",id,token);
                        return 0;
                    },token);
                }
                else
                {
                    command.CommandText=change switch
                    {
                        "record"=>"UPDATE AppSettings SET SettingValue='{}' WHERE SettingKey=$key;",
                        "removed"=>"DELETE FROM AppSettings WHERE SettingKey=$key;",
                        _=>"UPDATE AppSettings SET SettingValue='unavailable-folder' WHERE SettingKey='PreferredBackupDirectory';"
                    };
                    Assert.Equal(1,await command.ExecuteNonQueryAsync(token));
                }
            }
            return Actor;
        }
        var result=await service.ReadAsync(Resolve,CancellationToken.None);
        Assert.True(calls>=4);
        var stale=Assert.Single(result.Items);
        Assert.Equal(id,stale.OperationId);
        Assert.Equal(ExportRecoveryObservation.Unavailable,stale.Observation);
        Assert.Empty(stale.FileName);
        Assert.Empty(stale.Mode);
        Assert.Equal(bytes,await System.IO.File.ReadAllBytesAsync(path));
        Assert.Single(Directory.GetFiles(_folder));
        // A fresh read sees the new state; it must never re-adopt the old matching result.
        var fresh=await service.ReadAsync(_=>Task.FromResult(Actor),CancellationToken.None);
        if(change=="removed") Assert.Empty(fresh.Items);
        else Assert.Equal(change switch
        {
            "record"=>ExportRecoveryObservation.InvalidEvidence,
            "folder"=>ExportRecoveryObservation.OutsideApprovedDirectory,
            _=>ExportRecoveryObservation.AuditConflict
        },Assert.Single(fresh.Items).Observation);
    }

    [Fact]
    public async Task NativeRecoveryReadbackRejectsRevokedSessionAndNonGeneralAdministrator()
    {
        var service=new ExportPublicationRecoveryReader(_db);
        var denied=new BridgePrincipal(Actor.UserId,Actor.Username,(UserRole)999,Actor.SessionNonce);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>
            service.ReadAsync(_=>Task.FromResult(denied),CancellationToken.None));
        int calls=0;
        Task<BridgePrincipal> Resolve(CancellationToken _) => Task.FromResult(++calls==1
            ? Actor : new BridgePrincipal(Actor.UserId,Actor.Username,Actor.Role,"replaced-session"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>
            service.ReadAsync(Resolve,CancellationToken.None));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>
            service.ReadAsync(_=>Task.FromResult(Actor),new CancellationToken(true)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public async Task NativeRecoveryReadbackRejectsCancellationDuringAuthorization(int cancelAt)
    {
        string id=Guid.NewGuid().ToString("N");
        string filename="تقرير_فردي_20261001_000000_"+id+".xlsx";
        string raw=new JsonObject
        {
            ["version"]=1, ["id"]=id, ["mode"]="nativeIndividual",
            ["state"]="writing", ["destination"]=Path.Combine(_folder,filename),
            ["sha256"]=null, ["fingerprint"]=new string('a',64)
        }.ToJsonString();
        using (var connection=_db.CreateOpenConnection())
        using (var insert=connection.CreateCommand())
        {
            insert.CommandText="INSERT INTO AppSettings(SettingKey,SettingValue,UpdatedAtUtc) VALUES($key,$value,'2026-10-01T00:00:00Z');";
            insert.Parameters.AddWithValue("$key","NativeExportIntent:"+id);
            insert.Parameters.AddWithValue("$value",raw);
            Assert.Equal(1,await insert.ExecuteNonQueryAsync());
        }
        var service=new ExportPublicationRecoveryReader(_db);
        var baseline=await service.ReadAsync(_=>Task.FromResult(Actor),CancellationToken.None);
        var observed=Assert.Single(baseline.Items);
        Assert.Equal(id,observed.OperationId);
        Assert.Equal(filename,observed.FileName);
        Assert.Equal(ExportRecoveryObservation.NoFileObserved,observed.Observation);
        using var cancelled=new CancellationTokenSource();
        int calls=0;
        var error=await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>
            service.ReadAsync(_=>
            {
                if(++calls==cancelAt) cancelled.Cancel();
                // A resolver can complete successfully even as cancellation is requested.
                return Task.FromResult(Actor);
            },cancelled.Token));
        Assert.Equal(cancelAt,calls);
        Assert.Equal(cancelled.Token,error.CancellationToken);
        var fresh=await service.ReadAsync(_=>Task.FromResult(Actor),CancellationToken.None);
        Assert.Equal(observed,Assert.Single(fresh.Items));
        using var c=_db.CreateOpenConnection();
        using var q=c.CreateCommand();
        q.CommandText="SELECT SettingValue FROM AppSettings WHERE SettingKey=$key;";
        q.Parameters.AddWithValue("$key","NativeExportIntent:"+id);
        Assert.Equal(raw,(await q.ExecuteScalarAsync())?.ToString());
        Assert.Empty(Directory.GetFiles(_folder));
    }

    [Fact]
    public async Task NativeRecoveryPagesPastMalformedBoundaryWithoutExposingKeysOrSkippingRows()
    {
        using var connection=_db.CreateOpenConnection();
        using var insert=connection.CreateCommand();
        insert.CommandText="INSERT INTO AppSettings(SettingKey,SettingValue,UpdatedAtUtc) VALUES($key,'{}','2026-11-01T00:00:00Z');";
        var key=insert.Parameters.AddWithValue("$key","");
        for(int i=0;i<50;i++)
        {
            key.Value="NativeExportIntent:malformed-"+i.ToString("D3");
            Assert.Equal(1,await insert.ExecuteNonQueryAsync());
        }
        string id=Guid.NewGuid().ToString("N");
        key.Value="NativeExportIntent:"+id;
        Assert.Equal(1,await insert.ExecuteNonQueryAsync());
        var service=new ExportPublicationRecoveryReader(_db);
        var first=await service.ReadAsync(_=>Task.FromResult(Actor),CancellationToken.None);
        Assert.Equal(50,first.Items.Count);
        Assert.True(first.MoreAvailable);
        Assert.NotNull(first.NextCursor);
        Assert.All(first.Items,item=>{
            Assert.Empty(item.OperationId);
            Assert.Empty(item.FileName);
            Assert.Equal(ExportRecoveryObservation.InvalidEvidence,item.Observation);
        });
        var second=await service.ReadAsync(_=>Task.FromResult(Actor),CancellationToken.None,first.NextCursor);
        Assert.Equal(id,Assert.Single(second.Items).OperationId);
        Assert.False(second.MoreAvailable);
        Assert.Null(second.NextCursor);
        using var count=connection.CreateCommand();
        count.CommandText="SELECT COUNT(*) FROM AppSettings WHERE SettingKey LIKE 'NativeExportIntent:%';";
        Assert.Equal(51L,Convert.ToInt64(await count.ExecuteScalarAsync()));
        Assert.Empty(Directory.GetFiles(_folder));
    }

    // These are actual SQLCipher transaction faults on disposable test DBs,
    // not production failpoints or simulations of a killed process.
    [Theory]
    [InlineData("begin")]
    [InlineData("prepare")]
    [InlineData("closeIndividual")]
    [InlineData("closeGroup")]
    public async Task NativeExportIntentTransactionFaultsPreservePriorFilesAndNeverCommitPartialAudit(string fault)
    {
        var group = fault=="closeGroup";
        var individualService = new PersonnelIndividualExcelExportService(_db);
        var groupService = new PersonnelGroupExcelExportService(_db);
        var request = group ? new JsonObject
        {
            ["personIds"]=new JsonArray("TST-XLSX-OLD","TST-XLSX-NEW"),
            ["dateFrom"]="2026-09-01",["dateTo"]="2026-10-31",
            ["siteId"]="",["statusId"]="",["movementType"]=0
        } : NativeIndividualRequest();
        var ct = CancellationToken.None;

        async Task<string> Preview()
        {
            var response = group ? await groupService.PreviewAsync(request,ct) :
                await individualService.PreviewAsync(request,_=>Task.CompletedTask,ct);
            Assert.True(response.Success,response.UserMessage);
            return Assert.IsType<JsonObject>(response.Data)["fingerprint"]!.GetValue<string>();
        }

        async Task<BridgeResponse> Export(string fingerprint) =>
            group ? await groupService.ExportAuditedAsync(request,fingerprint,_=>Task.FromResult(Actor),ct) :
                await individualService.ExportAuditedAsync(request,fingerprint,_=>Task.FromResult(Actor),ct);

        // Commit a genuine earlier workbook and audit. Its bytes and exact
        // audit rows must remain unchanged even when a later export fails.
        var prior = await Export(await Preview());
        Assert.True(prior.Success,prior.UserMessage);
        string priorPath = File(Assert.IsType<JsonObject>(prior.Data));
        byte[] priorHash = SHA256.HashData(await System.IO.File.ReadAllBytesAsync(priorPath));
        using var connection = _db.CreateOpenConnection();
        using var query = connection.CreateCommand();
        query.CommandText = "SELECT EventHash FROM AuditEvents ORDER BY rowid;";
        async Task<string[]> AuditHashes()
        {
            var hashes = new List<string>();
            using var rows = await query.ExecuteReaderAsync();
            while(await rows.ReadAsync()) hashes.Add(rows.GetString(0));
            return hashes.ToArray();
        }
        var before = await AuditHashes();
        Assert.NotEmpty(before);
        string approved = await Preview();

        using var trigger = connection.CreateCommand();
        trigger.CommandText = fault switch
        {
            "begin" => """
                CREATE TRIGGER TestRejectNativeIntent BEFORE INSERT ON AppSettings
                WHEN substr(NEW.SettingKey,1,length('NativeExportIntent:'))='NativeExportIntent:'
                BEGIN SELECT RAISE(ABORT,'test intent begin failure'); END;
                """,
            "prepare" => """
                CREATE TRIGGER TestRejectNativeIntent BEFORE UPDATE ON AppSettings
                WHEN substr(OLD.SettingKey,1,length('NativeExportIntent:'))='NativeExportIntent:'
                BEGIN SELECT RAISE(ABORT,'test intent prepare failure'); END;
                """,
            // Only abort after the new audit row exists in this SAME transaction.
            // A mistaken split transaction or reversed order must fail the test.
            _ => """
                CREATE TRIGGER TestRejectNativeIntent BEFORE DELETE ON AppSettings
                WHEN substr(OLD.SettingKey,1,length('NativeExportIntent:'))='NativeExportIntent:'
                  AND EXISTS(SELECT 1 FROM AuditEvents
                      WHERE OperationCode='PERSONNEL_EXCEL_EXPORT'
                        AND TargetEntityId=substr(OLD.SettingKey,length('NativeExportIntent:')+1))
                BEGIN SELECT RAISE(ABORT,'test intent close after audit failure'); END;
                """
        };
        await trigger.ExecuteNonQueryAsync();
        try
        {
            var failed = await Export(approved);
            Assert.False(failed.Success);
            Assert.Equal(before,await AuditHashes());
            Assert.Equal(new[]{priorPath},Directory.GetFiles(_folder));
            Assert.Equal(priorHash,SHA256.HashData(await System.IO.File.ReadAllBytesAsync(priorPath)));
            var snapshot = await new ExportPublicationRecoveryReader(_db)
                .ReadAsync(_=>Task.FromResult(Actor),ct);
            using var evidence = connection.CreateCommand();
            evidence.CommandText = "SELECT SettingValue FROM AppSettings WHERE SettingKey LIKE 'NativeExportIntent:%';";
            if(fault=="begin")
            {
                Assert.Null(await evidence.ExecuteScalarAsync());
                Assert.Empty(snapshot.Items);
            }
            else
            {
                var pending = JsonNode.Parse(Assert.IsType<string>(await evidence.ExecuteScalarAsync()))!.AsObject();
                Assert.Equal(fault=="prepare"?"writing":"prepared",pending["state"]!.GetValue<string>());
                Assert.Equal(approved,pending["fingerprint"]!.GetValue<string>());
                if(fault=="prepare") Assert.Null(pending["sha256"]);
                else Assert.Matches("^[0-9a-f]{64}$",pending["sha256"]!.GetValue<string>());
                var observation = Assert.Single(snapshot.Items);
                Assert.Equal(pending["id"]!.GetValue<string>(),observation.OperationId);
                Assert.Equal(ExportRecoveryObservation.NoFileObserved,observation.Observation);
            }
        }
        finally
        {
            trigger.CommandText="DROP TRIGGER IF EXISTS TestRejectNativeIntent;";
            await trigger.ExecuteNonQueryAsync();
        }

        // A fresh explicit approval can succeed; it must not consume an old
        // failed intent or overwrite an earlier file.
        var retry = await Export(await Preview());
        Assert.True(retry.Success,retry.UserMessage);
        Assert.Equal(2,Directory.GetFiles(_folder).Length);
        Assert.Equal(priorHash,SHA256.HashData(await System.IO.File.ReadAllBytesAsync(priorPath)));
        var after = await AuditHashes();
        Assert.Equal(before.Length+1,after.Length);
        Assert.Equal(before,after.Take(before.Length).ToArray());
        using var count = connection.CreateCommand();
        count.CommandText="SELECT COUNT(*) FROM AppSettings WHERE SettingKey LIKE 'NativeExportIntent:%';";
        Assert.Equal(fault=="begin"?0L:1L,Convert.ToInt64(await count.ExecuteScalarAsync()));
        Assert.True(_db.HasValidIntegrity());
    }

    [Fact]
    public async Task NativeExportLeaseRejectsBothAuditedWritersWithoutChangingEvidence()
    {
        var individual=new PersonnelIndividualExcelExportService(_db);
        var group=new PersonnelGroupExcelExportService(_db);
        var individualRequest=NativeIndividualRequest();
        var groupRequest=new JsonObject
        {
            ["personIds"]=new JsonArray("TST-XLSX-OLD","TST-XLSX-NEW"),
            ["dateFrom"]="2026-09-01",["dateTo"]="2026-10-31",
            ["siteId"]="",["statusId"]="",["movementType"]=0
        };
        var ct=CancellationToken.None;
        var ip=await individual.PreviewAsync(individualRequest,_=>Task.CompletedTask,ct);
        var gp=await group.PreviewAsync(groupRequest,ct);
        Assert.True(ip.Success,ip.UserMessage);
        Assert.True(gp.Success,gp.UserMessage);
        string ih=Assert.IsType<JsonObject>(ip.Data)["fingerprint"]!.GetValue<string>();
        string gh=Assert.IsType<JsonObject>(gp.Data)["fingerprint"]!.GetValue<string>();
        var prior=await individual.ExportAuditedAsync(individualRequest,ih,_=>Task.FromResult(Actor),ct);
        Assert.True(prior.Success,prior.UserMessage);
        string priorPath=File(Assert.IsType<JsonObject>(prior.Data));
        byte[] priorBytes=await System.IO.File.ReadAllBytesAsync(priorPath);

        using var connection=_db.CreateOpenConnection();
        using var query=connection.CreateCommand();
        async Task<string[]> Hashes()
        {
            query.CommandText="SELECT EventHash FROM AuditEvents ORDER BY rowid;";
            var result=new List<string>();
            using var rows=await query.ExecuteReaderAsync();
            while(await rows.ReadAsync())result.Add(rows.GetString(0));
            return result.ToArray();
        }
        string[] before=await Hashes();
        using (var lease=ExportDatabaseLease.Acquire(_db.DatabasePath,ct))
        {
            Assert.Throws<IOException>(()=>ExportDatabaseLease.Acquire(_db.DatabasePath,ct));
            Assert.ThrowsAny<OperationCanceledException>(()=>
                ExportDatabaseLease.Acquire(_db.DatabasePath,new CancellationToken(true)));
            Assert.False((await individual.ExportAuditedAsync(individualRequest,ih,_=>Task.FromResult(Actor),ct)).Success);
            Assert.False((await group.ExportAuditedAsync(groupRequest,gh,_=>Task.FromResult(Actor),ct)).Success);
            Assert.Equal(before,await Hashes());
            Assert.Equal(new[]{priorPath},Directory.GetFiles(_folder));
            Assert.Equal(priorBytes,await System.IO.File.ReadAllBytesAsync(priorPath));
            query.CommandText="SELECT COUNT(*) FROM AppSettings WHERE SettingKey LIKE 'NativeExportIntent:%';";
            Assert.Equal(0L,Convert.ToInt64(await query.ExecuteScalarAsync()));
        }
        // Close and reacquire without thread affinity; a fresh preview/export still works.
        var again=await group.PreviewAsync(groupRequest,ct);
        Assert.True(again.Success,again.UserMessage);
        var next=await group.ExportAuditedAsync(groupRequest,
            Assert.IsType<JsonObject>(again.Data)["fingerprint"]!.GetValue<string>(),
            _=>Task.FromResult(Actor),ct);
        Assert.True(next.Success,next.UserMessage);
        var after=await Hashes();
        Assert.Equal(before.Length+1,after.Length);
        Assert.Equal(before,after.Take(before.Length).ToArray());
        Assert.Equal(priorBytes,await System.IO.File.ReadAllBytesAsync(priorPath));
        Assert.Equal(2,Directory.GetFiles(_folder).Length);
        Assert.True(_db.HasValidIntegrity());
    }

    [Fact]
    public void NativeExportLeaseDoesNotCreateMissingDatabaseAndAllowsDistinctFiles()
    {
        string separate=Path.Combine(_folder,"separate-lock-fixture.db");
        string missing=Path.Combine(_folder,"missing-lock-fixture.db");
        Assert.ThrowsAny<IOException>(()=>ExportDatabaseLease.Acquire(missing,CancellationToken.None));
        Assert.False(System.IO.File.Exists(missing));
        byte[] fixture=[1,2,3,4];
        System.IO.File.WriteAllBytes(separate,fixture);
        try
        {
            using(var primary=ExportDatabaseLease.Acquire(_db.DatabasePath,CancellationToken.None))
            using(var other=ExportDatabaseLease.Acquire(separate,CancellationToken.None))
                Assert.Throws<IOException>(()=>ExportDatabaseLease.Acquire(separate,CancellationToken.None));
            using(var reacquired=ExportDatabaseLease.Acquire(separate,CancellationToken.None)){}
            Assert.Equal(fixture,System.IO.File.ReadAllBytes(separate));
        }
        finally { System.IO.File.Delete(separate); }
    }

    public Task DisposeAsync()=>Task.CompletedTask;
    public void Dispose()
    {
        _db?.Dispose();
        try{Directory.Delete(_folder,true);}catch(IOException){}
        catch(UnauthorizedAccessException){}
        SyntheticFixtures.DeleteTempDatabase(_dbPath);
    }
}
