using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using AlTamam.Contracts.Bridge;
using AlTamam.Domain.Policies;
using Microsoft.Data.Sqlite;
using AlTamam.Infrastructure.Persistence;
using AlTamam.Infrastructure.Excel.Reports;

namespace AlTamam.Application.Bridge;

/// <summary>
/// Original immutable PersonId history is the ONLY source of this group XLSX.
/// Reuses the existing offline output-directory policy and atomic OpenXML commit;
/// no new reporting SQL or browser-selected path; only confirmed publication
/// writes a canonical immutable audit event.
/// </summary>
public sealed class PersonnelGroupExcelExportService(AlTamamDbContext database)
{
    private const int MaxDailyRows = 20000;
    private readonly PersonnelReportService _canonical = new(database);

    private static JsonObject Page(JsonObject input, int page)
    {
        var payload = (JsonObject)input.DeepClone();
        payload["summaryPage"] = page;
        return payload;
    }

    private static string Text(JsonObject data, string key) =>
        data[key]?.GetValue<string>() ??
        throw new InvalidDataException("Missing canonical history field " + key);

    private static long Number(JsonObject data, string key)
    {
        if (data[key] is not JsonValue value)
            throw new InvalidDataException("Missing canonical numeric field " + key);
        if (value.TryGetValue<long>(out long wide)) return wide;
        if (value.TryGetValue<int>(out int integer)) return integer;
        throw new InvalidDataException("Malformed canonical numeric field " + key);
    }

    private static JsonArray Array(JsonObject data, string key) =>
        data[key] as JsonArray ??
        throw new InvalidDataException("Missing canonical history array " + key);

    // BridgeResponse.Data is declared object, whereas JsonArray enumeration
    // yields JsonNode. Require exactly the same JsonObject source shape.
    private static JsonObject Obj(object? node) =>
        node as JsonObject ??
        throw new InvalidDataException("Corrupted historical report item.");

    private static bool Bool(JsonObject data, string key) =>
        data[key]?.GetValue<bool>() ??
        throw new InvalidDataException("Missing canonical paging flag " + key);

    private static bool ValidRequest(JsonObject? input)
    {
        if (input?["personIds"] is not JsonArray ids ||
            ids.Count is < 1 or > 100)
            return false;
        var unique = new HashSet<string>(StringComparer.Ordinal);
        foreach (var node in ids)
        {
            string? id;
            try { id = node?.GetValue<string>(); } catch { return false; }
            if (id is not { Length: >= 3 and <= 128 } ||
                id.Any(char.IsControl) || !unique.Add(id)) return false;
        }
        try
        {
            string from = input["dateFrom"]?.GetValue<string>() ?? "";
            string to = input["dateTo"]?.GetValue<string>() ?? "";
            string site = input["siteId"]?.GetValue<string>() ?? "";
            string status = input["statusId"]?.GetValue<string>() ?? "";
            int movement = input["movementType"]?.GetValue<int>() ?? 0;
            static bool IsDate(string date) => date.Length == 0 ||
                DateOnly.TryParseExact(date, "yyyy-MM-dd",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
            return IsDate(from) && IsDate(to) &&
                   (from.Length == 0 || to.Length == 0 ||
                    string.CompareOrdinal(from, to) <= 0) &&
                   site.Length <= 128 && status.Length <= 128 &&
                   !site.Any(char.IsControl) && !status.Any(char.IsControl) &&
                   movement is >= 0 and <= 4;
        }
        catch { return false; }
    }

    private static string[] Ids(JsonObject request) =>
        Array(request, "personIds").Select(node =>
            node?.GetValue<string>() ??
            throw new InvalidDataException("Missing group person ID")).ToArray();

    private static void Verify(JsonObject source, JsonObject request, int page)
    {
        string[] ids = Ids(request);
        JsonArray people = Array(source, "persons");
        JsonArray status = Array(source, "statusTotals");
        JsonArray days = Array(source, "dailyStatusTotals");
        if (Text(source, "mode") != "group" ||
            Number(source, "personCount") != ids.Length ||
            Number(source, "dailyStatusPage") != page ||
            Text(source, "dateFrom") != (request["dateFrom"]?.GetValue<string>() ?? "") ||
            Text(source, "dateTo") != (request["dateTo"]?.GetValue<string>() ?? "") ||
            Text(source, "siteId") != (request["siteId"]?.GetValue<string>() ?? "") ||
            Text(source, "statusId") != (request["statusId"]?.GetValue<string>() ?? "") ||
            Number(source, "movementType") != (request["movementType"]?.GetValue<int>() ?? 0) ||
            people.Count != ids.Length || status.Count > 5000 ||
            days.Count > 100 || (Bool(source, "dailyStatusHasNext") && days.Count != 100) ||
            Number(source, "attendanceTotal") < 0 ||
            Number(source, "movementTotal") < 0)
            throw new InvalidDataException("Canonical group report pagination or source echo mismatch.");

        // Reject invalid or unsafe current custom fields before approving export.
        _ = PersonnelGroupExcelWorkbook.CurrentCustomProjection(source);

        long totalAttendance = 0, totalMovements = 0;
        for (int i = 0; i < ids.Length; i++)
        {
            var person = Obj(people[i]);
            if (Text(person, "personId") != ids[i])
                throw new InvalidDataException("Group report person identity/order mismatch.");
            long attended = Number(person, "attendanceTotal");
            long movements = Number(person, "movementTotal");
            var totals = Array(person, "statusTotals");
            if (attended < 0 || movements < 0 || totals.Count > 5000 ||
                totals.Sum(t => Number(Obj(t), "count")) != attended)
                throw new InvalidDataException("Per-person source totals disagree.");
            totalAttendance = checked(totalAttendance + attended);
            totalMovements = checked(totalMovements + movements);
        }
        if (Number(source, "attendanceTotal") != totalAttendance ||
            Number(source, "movementTotal") != totalMovements ||
            status.Sum(t => Number(Obj(t), "count")) != totalAttendance)
            throw new InvalidDataException("Whole group source totals disagree.");
        foreach (var node in days)
        {
            var row = Obj(node);
            long count = Number(row, "count"), distinct = Number(row, "personCount");
            if (count < 0 || distinct < 0 || distinct > ids.Length ||
                distinct > count || Text(row, "date").Length != 10)
                throw new InvalidDataException("Invalid canonical daily aggregation.");
        }
    }

    // Excludes page-limited daily rows. Includes all selected identities,
    // filters, per-person/status totals and both aggregate counters.
    public static string Fingerprint(JsonObject report)
    {
        var canonical = new JsonObject
        {
            ["mode"] = report["mode"]?.DeepClone(),
            ["personCount"] = report["personCount"]?.DeepClone(),
            ["dateFrom"] = report["dateFrom"]?.DeepClone(),
            ["dateTo"] = report["dateTo"]?.DeepClone(),
            ["siteId"] = report["siteId"]?.DeepClone(),
            ["statusId"] = report["statusId"]?.DeepClone(),
            ["movementType"] = report["movementType"]?.DeepClone(),
            ["customColumns"] = report["customColumns"]?.DeepClone(),
            ["persons"] = report["persons"]?.DeepClone(),
            ["statusTotals"] = report["statusTotals"]?.DeepClone(),
            ["attendanceTotal"] = report["attendanceTotal"]?.DeepClone(),
            ["movementTotal"] = report["movementTotal"]?.DeepClone()
        };
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
            canonical.ToJsonString()))).ToLowerInvariant();
    }

    // Match the existing individual export policy: an approval authorizes
    // both the canonical report snapshot and the configured local destination.
    public static string ApprovalFingerprint(JsonObject report, string folder)
    {
        var scope = new JsonObject
        {
            ["source"] = Fingerprint(report),
            ["directory"] = folder
        };
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
            scope.ToJsonString()))).ToLowerInvariant();
    }

    private async Task<string> ReadFolderAsync(CancellationToken ct)
    {
        string chosen = await new OutputDirectorySettings(database).GetAsync(ct).ConfigureAwait(false);
        if (!OutputDirectorySettings.IsSafeDirectory(chosen, database.DatabasePath, out string folder))
            throw new InvalidDataException("Unsafe or missing configured group export directory.");
        return folder;
    }

    private async Task RequireSameFolderAsync(string approvedFolder, CancellationToken ct)
    {
        string currentFolder = await ReadFolderAsync(ct).ConfigureAwait(false);
        if (!string.Equals(approvedFolder, currentFolder, StringComparison.Ordinal))
            throw new InvalidDataException("Group export destination changed after approval.");
    }

    private async Task<BridgeResponse> ReadAsync(
        JsonObject input, int page, CancellationToken ct) =>
        await _canonical.ReportAsync(Page(input, page), ct).ConfigureAwait(false);

    public async Task<BridgeResponse> PreviewAsync(JsonObject? input, CancellationToken ct)
    {
        if (!ValidRequest(input))
            return BridgeHelpers.Error(BridgeErrorCodes.ValidationError,
                "تحديد المجموعة أو مرشحات التاريخ غير صالح.");
        var response = await ReadAsync(input!, 1, ct).ConfigureAwait(false);
        if (!response.Success) return response;
        try
        {
            JsonObject data = Obj(response.Data);
            Verify(data, input!, 1);
            string folder = await ReadFolderAsync(ct).ConfigureAwait(false);
            return BridgeHelpers.Ok(new JsonObject
            {
                ["personIds"] = data["persons"] is JsonArray people ?
                    new JsonArray(people.Select(row =>
                        (JsonNode?)JsonValue.Create(Text(Obj(row), "personId"))).ToArray())
                    : throw new InvalidDataException("Missing group persons"),
                ["personCount"] = Number(data, "personCount"),
                ["attendanceTotal"] = Number(data, "attendanceTotal"),
                ["movementTotal"] = Number(data, "movementTotal"),
                ["dateFrom"] = Text(data, "dateFrom"),
                ["dateTo"] = Text(data, "dateTo"),
                ["siteId"] = Text(data, "siteId"),
                ["statusId"] = Text(data, "statusId"),
                ["movementType"] = Number(data, "movementType"),
                ["fingerprint"] = ApprovalFingerprint(data, folder),
                ["suggestedFileName"] = "تقرير_جماعي_" +
                    DateTimeOffset.UtcNow.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) +
                    ".xlsx",
                ["format"] = "xlsx"
            });
        }
        catch (Exception ex) when (ex is InvalidDataException or FormatException or OverflowException)
        {
            return BridgeHelpers.Error(BridgeErrorCodes.ValidationError,
                "بيانات التقرير الجماعي غير متطابقة؛ لا يمكن اعتماد التصدير.");
        }
    }

    /// <summary>
    /// Authorize on every canonical page and both sides of final file commit.
    /// A cancellation or changed original source prevents publishing a partial
    /// spreadsheet. All generated filenames are server-generated and unique.
    /// </summary>
    public async Task<BridgeResponse> ExportAuditedAsync(
        JsonObject? input, string expectedFingerprint,
        Func<CancellationToken, Task<BridgePrincipal>> resolvePrincipal, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(resolvePrincipal);
        ct.ThrowIfCancellationRequested();
        var initial = await resolvePrincipal(ct).ConfigureAwait(false);
        if (!RoleAuthorizationPolicy.CanAccessUsersManagement(initial.Role))
            throw new UnauthorizedAccessException("Group Excel requires personnel administration.");

        async Task Authorize(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            var live = await resolvePrincipal(token).ConfigureAwait(false);
            if (live.UserId != initial.UserId || live.Username != initial.Username ||
                live.Role != initial.Role || live.SessionNonce != initial.SessionNonce ||
                !RoleAuthorizationPolicy.CanAccessUsersManagement(live.Role))
                throw new UnauthorizedAccessException("Group Excel principal changed.");
        }

        using var journal = new ExportPublicationJournal(database, "nativeGroup");
        try { journal.AcquireLease(ct); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
            or NotSupportedException or System.Security.SecurityException)
        {
            return BridgeHelpers.Error(BridgeErrorCodes.ExcelExportFailed,
                "تعذر حجز قاعدة البيانات للتصدير الآمن؛ قد تكون هناك عملية أخرى أو وحدة تخزين غير مدعومة. أعد المعاينة بعد التحقق.");
        }
        return await ExportAsync(input, expectedFingerprint, Authorize, ct,
            async (receipt, publicationHash, token) =>
            {
                await Authorize(token).ConfigureAwait(false);
                string path = Text(receipt, "filePath");
                string exportId = journal.Id;
                using var stream = File.OpenRead(path);
                byte[] actualHash = await SHA256.HashDataAsync(stream, token).ConfigureAwait(false);
                if (!CryptographicOperations.FixedTimeEquals(publicationHash, actualHash))
                    throw new InvalidDataException("Group workbook changed before audit.");
                string hash = Convert.ToHexString(actualHash).ToLowerInvariant();
                var meta = new JsonObject
                {
                    ["mode"] = "nativeGroup", ["fileName"] = Path.GetFileName(path),
                    ["sha256"] = hash
                };
                foreach (string key in new[] { "personCount", "attendanceTotal", "movementTotal",
                    "sheetCount", "dailyRows", "fingerprint", "dateFrom", "dateTo", "siteId", "statusId", "movementType" })
                    meta[key] = receipt[key]!.DeepClone();
                await Authorize(token).ConfigureAwait(false);
                await RequireSameFolderAsync(Path.GetDirectoryName(path)!, token).ConfigureAwait(false);
                await database.ExecuteInWriteTransactionAsync(async (connection, tx) =>
                {
                    await BridgeAuditWriter.WriteAsync(connection, tx, TimeProvider.System,
                        "PERSONNEL_EXCEL_EXPORT", "تصدير Excel",
                        initial.UserId, initial.Username, null, "ExcelExport", exportId,
                        "تقرير جماعي", null, meta.ToJsonString(),
                        "تصدير تقرير جماعي إلى Excel دون محتوى السجلات.", null,
                        DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                        exportId, token).ConfigureAwait(false);
                    await journal.CompleteAsync(connection, tx, path, actualHash, token).ConfigureAwait(false);
                    return 0;
                }, token).ConfigureAwait(false);
            }, journal).ConfigureAwait(false);
    }

    private async Task<BridgeResponse> ExportAsync(
        JsonObject? input, string expectedFingerprint,
        Func<CancellationToken, Task> authorize, CancellationToken ct,
        Func<JsonObject, byte[], CancellationToken, Task> auditPublication, ExportPublicationJournal journal)
    {
        if (!ValidRequest(input) ||
            expectedFingerprint is not { Length: 64 } ||
            expectedFingerprint.Any(ch => !char.IsAsciiHexDigit(ch)))
            return BridgeHelpers.Error(BridgeErrorCodes.ValidationError,
                "معاينة تقرير Excel غير صالحة أو منتهية.");

        await authorize(ct).ConfigureAwait(false);
        var firstResponse = await ReadAsync(input!, 1, ct).ConfigureAwait(false);
        await authorize(ct).ConfigureAwait(false);
        if (!firstResponse.Success) return firstResponse;

        JsonObject first;
        string folder;
        var allDaily = new List<JsonObject>();
        try
        {
            first = Obj(firstResponse.Data);
            string normalizedExpected = expectedFingerprint.ToLowerInvariant();
            Verify(first, input!, 1);
            folder = await ReadFolderAsync(ct).ConfigureAwait(false);
            string approvedSource = Fingerprint(first);
            if (!string.Equals(ApprovalFingerprint(first, folder), normalizedExpected,
                StringComparison.Ordinal))
                throw new InvalidDataException("Historical report or destination changed after operator approval.");

            int page = 1;
            JsonObject current = first;
            while (true)
            {
                ct.ThrowIfCancellationRequested();
                Verify(current, input!, page);
                if (Fingerprint(current) != approvedSource)
                    throw new InvalidDataException("Historical data changed during Excel export.");
                foreach (var item in Array(current, "dailyStatusTotals"))
                {
                    if (allDaily.Count >= MaxDailyRows)
                        throw new InvalidDataException("Export exceeds bounded history; no silent truncation.");
                    allDaily.Add(Obj(item).DeepClone().AsObject());
                }
                if (!Bool(current, "dailyStatusHasNext")) break;
                if (page >= MaxDailyRows / 100)
                    throw new InvalidDataException("Unbounded daily group export.");
                await authorize(ct).ConfigureAwait(false);
                var answer = await ReadAsync(input!, ++page, ct).ConfigureAwait(false);
                await authorize(ct).ConfigureAwait(false);
                if (!answer.Success)
                    throw new InvalidDataException("A historical daily page was not available.");
                current = Obj(answer.Data);
            }
            if (allDaily.Sum(x => Number(x, "count")) !=
                Number(first, "attendanceTotal"))
                throw new InvalidDataException("Daily history does not reconcile to original group totals.");

            // Catch source drift after the entire paged read, not just before it.
            await authorize(ct).ConfigureAwait(false);
            var verifyResponse = await ReadAsync(input!, 1, ct).ConfigureAwait(false);
            await authorize(ct).ConfigureAwait(false);
            if (!verifyResponse.Success ||
                Fingerprint(Obj(verifyResponse.Data)) != approvedSource ||
                Array(Obj(verifyResponse.Data), "dailyStatusTotals").ToJsonString() !=
                    Array(first, "dailyStatusTotals").ToJsonString())
                throw new InvalidDataException("Historical source changed during export.");
        }
        catch (Exception ex) when (ex is InvalidDataException or FormatException or OverflowException)
        {
            return BridgeHelpers.Error(BridgeErrorCodes.ExcelExportFailed,
                "تغيرت بيانات التقرير أو تجاوزت حد Excel الآمن؛ لم يتم نشر ملف ناقص.");
        }

        try { await RequireSameFolderAsync(folder, ct).ConfigureAwait(false); }
        catch (InvalidDataException)
        {
            return BridgeHelpers.Error(BridgeErrorCodes.ExcelExportFailed,
                "تغير مجلد التقارير؛ يجب إعادة المعاينة.");
        }
        if (!OutputDirectorySettings.IsUsableDirectory(folder, database.DatabasePath))
            return BridgeHelpers.Error(BridgeErrorCodes.ExcelExportFailed,
                "مجلد التقارير المحلي غير متاح أو غير قابل للكتابة.");

        string name = "تقرير_جماعي_" +
            DateTimeOffset.UtcNow.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) +
            "_" + Guid.NewGuid().ToString("N")[..10] + ".xlsx";
        string file = Path.Combine(folder, name);
        string partial = file + ".part";
        bool ownsPartial = false;
        bool published = false;
        byte[]? publicationHash = null;
        bool completed = false;
        try
        {
            ct.ThrowIfCancellationRequested();
            await journal.BeginAsync(file, expectedFingerprint, ct).ConfigureAwait(false);
            using(var stream = new FileStream(partial, FileMode.CreateNew,
                FileAccess.Write, FileShare.None))
            {
                ownsPartial = true;
                PersonnelGroupExcelWorkbook.Write(stream, first, allDaily);
            }
            await authorize(ct).ConfigureAwait(false);
            await RequireSameFolderAsync(folder, ct).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
            await journal.PrepareAsync(partial, ct).ConfigureAwait(false);
            publicationHash = ReportWorkbookCommit.VerifyFlushAndMove(partial, file, ct);
            published = true;
            ownsPartial = false;
            journal.VerifyPreparedHash(file, publicationHash);
            await authorize(ct).ConfigureAwait(false);
            await RequireSameFolderAsync(folder, ct).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
            var receipt = new JsonObject
            {
                ["filePath"] = file,
                ["format"] = "xlsx",
                ["fingerprint"] = expectedFingerprint.ToLowerInvariant(),
                ["personCount"] = Number(first, "personCount"),
                ["attendanceTotal"] = Number(first, "attendanceTotal"),
                ["movementTotal"] = Number(first, "movementTotal"),
                ["sheetCount"] = 4,
                ["dailyRows"] = allDaily.Count,
                ["dateFrom"] = Text(first, "dateFrom"),
                ["dateTo"] = Text(first, "dateTo"),
                ["siteId"] = Text(first, "siteId"),
                ["statusId"] = Text(first, "statusId"),
                ["movementType"] = Number(first, "movementType")
            };
            // Success is committed only after durable audit. A failed audit
            // leaves completed false, so the newly published file is removed.
            await auditPublication(receipt, publicationHash, ct).ConfigureAwait(false);
            completed = true;
            return BridgeHelpers.Ok(receipt);
        }
        catch (OperationCanceledException) { throw; }
        catch (UnauthorizedAccessException) { throw; }
        catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException
            or System.Security.SecurityException or SqliteException or InvalidOperationException)
        {
            return BridgeHelpers.Error(BridgeErrorCodes.ExcelExportFailed,
                "لم يتم اعتماد تصدير Excel؛ تحقق من مجلد التقارير قبل إعادة المحاولة.");
        }
        finally
        {
            // Roll back only a verified publication at a still-safe path.
            // Never delete bytes that no longer match the published workbook.
            if (published && !completed)
            {
                if (publicationHash is null ||
                    !OutputDirectorySettings.IsSafeDirectory(folder, database.DatabasePath, out _) ||
                    !ReportWorkbookCommit.TryDeleteMatchingFile(file, publicationHash))
                    System.Diagnostics.Trace.TraceWarning("Group Excel rollback requires operator review; destination was not safely removable.");
            }
            try
            {
                if (ownsPartial && File.Exists(partial) &&
                    OutputDirectorySettings.IsSafeDirectory(folder, database.DatabasePath, out _) &&
                    (File.GetAttributes(partial) & (FileAttributes.Directory | FileAttributes.ReparsePoint)) == 0)
                    File.Delete(partial);
            }
            catch (IOException) { System.Diagnostics.Trace.TraceWarning("Group Excel partial cleanup failed."); }
            catch (UnauthorizedAccessException) { System.Diagnostics.Trace.TraceWarning("Group Excel partial cleanup denied."); }
        }
    }
}
