using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using AlTamam.Application.Bridge;
using AlTamam.Contracts.Bridge;
using AlTamam.Domain.Enums;
using AlTamam.Infrastructure.Persistence;

namespace AlTamam.NativeWindowsProbe;

// Separate test executable mode only. The child performs a genuine export
// and pauses at a live-principal callback; parent kills ONLY its own child.
internal static class ExportCrashProbe
{
    private const string RootPrefix = "altamam-export-crash-probe-";
    private const string RootVariable = "ALTAMAM_TEST_CRASH_ROOT";
    private const string KeyVariable = "ALTAMAM_TEST_CRASH_KEY";
    private const string Ready = "EXPORT CRASH CHILD READY:";
    private static readonly BridgePrincipal Actor = new("CRASH-FIXTURE-ACTOR","crash-fixture",
        UserRole.GeneralAdministration, "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa");

    private static void Require(bool condition, string stage)
    {
        if (!condition) throw new InvalidOperationException("Export crash fixture: "+stage);
    }

    private static JsonObject Request() => new()
    {
        ["personId"]="PER-CRASH-FIXTURE",["dateFrom"]="2026-10-01",
        ["dateTo"]="2026-10-31",["siteId"]="",["statusId"]="",["movementType"]=0
    };

    private static AlTamamDbContext Open(string root,string key) =>
        new(Path.Combine(root,"data","fixture.db"),key,useConnectionPooling:false);

    private static async Task<string> PreviewAsync(PersonnelIndividualExcelExportService service, CancellationToken ct)
    {
        var preview=await service.PreviewAsync(Request(),_=>Task.CompletedTask,ct);
        Require(preview.Success,"canonical preview");
        return (preview.Data as JsonObject ??
            throw new InvalidOperationException("Export crash fixture: preview payload is not a JSON object"))
            ["fingerprint"]!.GetValue<string>();
    }

    internal static async Task RunAsync()
    {
        string root=Path.Combine(Path.GetTempPath(),RootPrefix+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        string key=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        try
        {
            Directory.CreateDirectory(Path.Combine(root,"data"));
            string reports=Directory.CreateDirectory(Path.Combine(root,"reports")).FullName;
            string priorPath;
            byte[] priorHash;
            using(var db=Open(root,key))
            {
                await db.InitializeAsync();
                using(var connection=db.CreateOpenConnection())
                using(var command=connection.CreateCommand())
                {
                    command.CommandText="""
                        INSERT INTO AppSettings(SettingKey,SettingValue,UpdatedAtUtc)
                        VALUES('PreferredBackupDirectory',$folder,'2026-10-01T00:00:00Z')
                        ON CONFLICT(SettingKey) DO UPDATE SET SettingValue=excluded.SettingValue;
                        INSERT INTO Persons(PersonId,CurrentVisibleName,NormalizedName,
                            CurrentServiceNumberA,NormalizedServiceNumberA,FirstRecordedLocalDate,
                            FirstRecordedAtUtc,OrganizationalStatus,ActiveFlag,RowVersion)
                        VALUES('PER-CRASH-FIXTURE','Crash Fixture','CRASH FIXTURE','932001','932001',
                            '2026-10-01','2026-10-01T00:00:00Z',1,1,1);
                        INSERT INTO PersonIdentityHistory(PersonId,NameSnapshot,ServiceNumberASnapshot,
                            ValidFromLocalDate,ValidToLocalDate,ChangedByUserId,RecordedAtUtc,Reason)
                        VALUES('PER-CRASH-FIXTURE','Crash Fixture','932001','2026-10-01',NULL,
                            'CRASH-FIXTURE-ACTOR','2026-10-01T00:00:00Z','Synthetic crash fixture');
                        INSERT INTO PersonAssignments(AssignmentId,PersonId,SiteId,ValidFromLocalDate,
                            ValidToLocalDate,SourceMovementId,CreatedAtUtc)
                        VALUES('ASG-CRASH-FIXTURE','PER-CRASH-FIXTURE','SITE-UNSPECIFIED',
                            '2026-10-01',NULL,NULL,'2026-10-01T00:00:00Z');
                        """;
                    command.Parameters.AddWithValue("$folder",reports);
                    await command.ExecuteNonQueryAsync();
                }
                var service=new PersonnelIndividualExcelExportService(db);
                var prior=await service.ExportAuditedAsync(Request(),await PreviewAsync(service,CancellationToken.None),
                    _=>Task.FromResult(Actor),CancellationToken.None);
                Require(prior.Success,"prior committed workbook");
                priorPath=(prior.Data as JsonObject ??
                    throw new InvalidOperationException("Export crash fixture: export receipt is not a JSON object"))
                    ["filePath"]!.GetValue<string>();
                priorHash=SHA256.HashData(await File.ReadAllBytesAsync(priorPath));
            }
            string[] before=await ReadAuditHashesAsync(root,key);
            Require(before.Length>0,"prior audit exists");

            // First kill before PrepareAsync, then after verified move and before
            // audit. Preserve the first interrupted file during the second case.
            await KillAtBoundaryAsync(root,key,"writing");
            string partial=Directory.GetFiles(reports,"*.part").Single();
            byte[] partialHash=SHA256.HashData(await File.ReadAllBytesAsync(partial));
            await VerifyAsync(root,key,priorPath,priorHash,before,1,partial,partialHash);

            await KillAtBoundaryAsync(root,key,"published");
            await VerifyAsync(root,key,priorPath,priorHash,before,2,partial,partialHash);
            Console.WriteLine("NATIVE EXPORT CRASH PROBE PASS: killed child writing and published evidence verified");
        }
        finally { Directory.Delete(root,recursive:true); }
    }

    private static async Task<string[]> ReadAuditHashesAsync(string root,string key)
    {
        using var db=Open(root,key);
        using var connection=db.CreateOpenConnection();
        using var command=connection.CreateCommand();
        command.CommandText="SELECT EventHash FROM AuditEvents ORDER BY rowid;";
        var hashes=new List<string>();
        using var reader=await command.ExecuteReaderAsync();
        while(await reader.ReadAsync()) hashes.Add(reader.GetString(0));
        return hashes.ToArray();
    }

    private static async Task KillAtBoundaryAsync(string root,string key,string stage)
    {
        var start=new ProcessStartInfo(Environment.ProcessPath ??
            throw new InvalidOperationException("Missing test executable path."))
        {
            UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true,
            CreateNoWindow=true
        };
        start.ArgumentList.Add("--export-crash-child-"+stage);
        start.Environment[RootVariable]=root;
        start.Environment[KeyVariable]=key;
        using var child=Process.Start(start)??throw new InvalidOperationException("Cannot start test child.");
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(90));
        Task<string> errors=child.StandardError.ReadToEndAsync();
        try
        {
            bool ready=false;
            while(await child.StandardOutput.ReadLineAsync(timeout.Token) is string line)
            {
                if(line==Ready+stage){ready=true;break;}
            }
            Require(ready && !child.HasExited,"child reached exact interruption boundary");
            child.Kill(entireProcessTree:true);
            await child.WaitForExitAsync(timeout.Token);
            Require(child.ExitCode!=0,"child terminated abnormally");
        }
        finally
        {
            if(!child.HasExited)
            {
                child.Kill(entireProcessTree:true);
                Require(child.WaitForExit(10000),"child cleanup bounded");
            }
            // Drain stderr without echoing synthetic credentials or paths.
            await errors.WaitAsync(TimeSpan.FromSeconds(10));
        }
    }

    internal static async Task RunChildAsync(string stage)
    {
        string root=Environment.GetEnvironmentVariable(RootVariable)??"";
        string key=Environment.GetEnvironmentVariable(KeyVariable)??"";
        // Only the parent-owned synthetic fixture directory is accepted.
        string name=Path.GetFileName(root);
        Require(Path.IsPathFullyQualified(root) && name.StartsWith(RootPrefix,StringComparison.Ordinal) &&
            Guid.TryParseExact(name[RootPrefix.Length..],"N",out _) &&
            string.Equals(Path.GetDirectoryName(root),Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.GetTempPath())),
                StringComparison.OrdinalIgnoreCase) &&
            key.Length==64 && key.All(char.IsAsciiHexDigit) &&
            File.Exists(Path.Combine(root,"data","fixture.db")) &&
            Directory.Exists(Path.Combine(root,"reports")) &&
            stage is ("writing" or "published"),"child fixture scope");
        using var db=Open(root,key);
        string reports=Path.Combine(root,"reports");
        var service=new PersonnelIndividualExcelExportService(db);
        string fingerprint=await PreviewAsync(service,CancellationToken.None);
        var prior=Directory.GetFiles(reports).ToHashSet(StringComparer.OrdinalIgnoreCase);
        async Task<BridgePrincipal> Resolve(CancellationToken ct)
        {
            string pattern=stage=="writing"?"*.part":"*.xlsx";
            if(Directory.GetFiles(reports,pattern).Any(path=>!prior.Contains(path)))
            {
                // At this callback the writer has closed its temporary stream,
                // or the verified publication has moved but audit has not begun.
                Console.WriteLine(Ready+stage);
                Console.Out.Flush();
                await Task.Delay(Timeout.Infinite,ct);
            }
            return Actor;
        }
        await service.ExportAuditedAsync(Request(),fingerprint,Resolve,CancellationToken.None);
        throw new InvalidOperationException("Child unexpectedly returned from export.");
    }

    private static async Task VerifyAsync(string root,string key,string priorPath,byte[] priorHash,
        string[] before,int expected,string partial,byte[] partialHash)
    {
        using var db=Open(root,key);
        Require(db.HasValidIntegrity(),"reopened SQLCipher integrity");
        Require((await ReadAuditHashesAsync(root,key)).SequenceEqual(before),"exact prior audit chain unchanged");
        Require(SHA256.HashData(await File.ReadAllBytesAsync(priorPath)).SequenceEqual(priorHash),"prior workbook intact");
        Require(SHA256.HashData(await File.ReadAllBytesAsync(partial)).SequenceEqual(partialHash),"interrupted partial intact");
        var snapshot=await new ExportPublicationRecoveryReader(db).ReadAsync(_=>Task.FromResult(Actor),CancellationToken.None);
        Require(snapshot.Items.Count==expected && !snapshot.MoreAvailable,"exact pending intent count");
        Require(snapshot.Items.Count(x=>x.Observation==ExportRecoveryObservation.WritingEvidence)==1,
            "writing intent classified without active registration");
        Require(snapshot.Items.Count(x=>x.Observation==ExportRecoveryObservation.MatchingPublication)==expected-1,
            "prepared publication classified by verified SHA256");
        string reports=Path.Combine(root,"reports");
        Require(Directory.GetFiles(reports).Length==expected+1,"only prior and interrupted files remain");
        using var connection=db.CreateOpenConnection();
        using var command=connection.CreateCommand();
        command.CommandText="SELECT SettingValue FROM AppSettings WHERE SettingKey LIKE 'NativeExportIntent:%';";
        using var rows=await command.ExecuteReaderAsync();
        int count=0;
        while(await rows.ReadAsync())
        {
            var record=JsonNode.Parse(rows.GetString(0))!.AsObject();
            string path=record["destination"]!.GetValue<string>();
            Require(string.Equals(Path.GetDirectoryName(path),reports,StringComparison.OrdinalIgnoreCase),"intent scoped to fixture");
            if(record["state"]!.GetValue<string>()=="writing")
                Require(path+".part"==partial && record["sha256"] is null && !File.Exists(path),"writing evidence retained");
            else
            {
                Require(record["state"]!.GetValue<string>()=="prepared" && File.Exists(path) && !File.Exists(path+".part"),
                    "prepared evidence retained");
                Require(Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(path))).ToLowerInvariant()
                    ==record["sha256"]!.GetValue<string>(),"published bytes match durable digest");
                using var zip=ZipFile.OpenRead(path);
                Require(zip.Entries.Count(e=>e.FullName.StartsWith("xl/worksheets/sheet") &&
                    e.FullName.EndsWith(".xml"))==9,"genuine nine-sheet workbook retained");
            }
            count++;
        }
        Require(count==expected,"all retained intents read independently");
    }
}
