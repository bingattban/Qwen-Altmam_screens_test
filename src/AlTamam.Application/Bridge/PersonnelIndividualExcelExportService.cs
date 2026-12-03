using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using AlTamam.Contracts.Bridge;
using AlTamam.Domain.Policies;
using AlTamam.Infrastructure.Excel.Reports;
using AlTamam.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;

namespace AlTamam.Application.Bridge;

/// <summary>
/// Backend-only individual history Excel publication. The trusted native caller
/// must enforce session identity, role, explicit single-use approval and audit
/// before exposing this service to operators. No new bridge action is registered.
/// </summary>
public sealed class PersonnelIndividualExcelExportService(AlTamamDbContext database)
{
    private readonly PersonnelIndividualExcelSource _source = new(database);
    private readonly OutputDirectorySettings _settings = new(database);

    private static readonly string[] Totals =
    [
        "attendanceTotal", "identityTotal", "movementTotal",
        "revisionTotal", "auditTotal", "siteTotal"
    ];

    public async Task<BridgeResponse> PreviewAsync(JsonObject request,
        Func<CancellationToken, Task> authorize, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(authorize);
        try
        {
            ct.ThrowIfCancellationRequested();
            await authorize(ct).ConfigureAwait(false);
            var complete = await _source.ReadCompleteAsync(request, authorize, ct)
                .ConfigureAwait(false);
            var folder = await ReadFolderAsync(ct).ConfigureAwait(false);
            await authorize(ct).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
            var result = Metadata(complete);
            result["directory"] = folder;
            result["fingerprint"] = ApprovalFingerprint(complete, folder);
            result["format"] = "xlsx";
            result["sheetCount"] = 9;
            return BridgeHelpers.Ok(result);
        }
        catch (Exception ex) when (ex is InvalidDataException or FormatException
            or OverflowException or InvalidOperationException)
        {
            return BridgeHelpers.Error(BridgeErrorCodes.ValidationError,
                "تعذر اعتماد معاينة التقرير الفردي أو مجلد الحفظ المحلي.");
        }
    }

    /// <summary>
    /// Canonical native publication with a resolved live manager principal.
    /// The presentation adapter never owns an audit transaction.
    /// </summary>
    public async Task<BridgeResponse> ExportAuditedAsync(JsonObject request,
        string expectedFingerprint, Func<CancellationToken, Task<BridgePrincipal>> resolvePrincipal,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(resolvePrincipal);
        ct.ThrowIfCancellationRequested();
        BridgePrincipal initial = await resolvePrincipal(ct).ConfigureAwait(false);
        if (!RoleAuthorizationPolicy.CanAccessUsersManagement(initial.Role))
            throw new UnauthorizedAccessException("Individual Excel requires personnel administration.");

        async Task Authorize(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            var live = await resolvePrincipal(token).ConfigureAwait(false);
            if (live.UserId != initial.UserId || live.Username != initial.Username ||
                live.Role != initial.Role || live.SessionNonce != initial.SessionNonce ||
                !RoleAuthorizationPolicy.CanAccessUsersManagement(live.Role))
                throw new UnauthorizedAccessException("Individual Excel principal changed.");
        }

        using var journal = new ExportPublicationJournal(database, "nativeIndividual");
        try { journal.AcquireLease(ct); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
            or NotSupportedException or System.Security.SecurityException)
        {
            return BridgeHelpers.Error(BridgeErrorCodes.ExcelExportFailed,
                "تعذر حجز قاعدة البيانات للتصدير الآمن؛ قد تكون هناك عملية أخرى أو وحدة تخزين غير مدعومة. أعد المعاينة بعد التحقق.");
        }
        return await ExportCoreAsync(request, expectedFingerprint, Authorize, ct,
            async (receipt, publicationHash, token) =>
            {
                await Authorize(token).ConfigureAwait(false);
                string path = receipt["filePath"]!.GetValue<string>();
                string fileName = Path.GetFileName(path);
                await RequireSameFolderAsync(Path.GetDirectoryName(path)!, token).ConfigureAwait(false);
                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                byte[] actualHash = await SHA256.HashDataAsync(stream, token).ConfigureAwait(false);
                if (!CryptographicOperations.FixedTimeEquals(publicationHash, actualHash))
                    throw new InvalidDataException("Individual workbook changed before audit.");
                string exportId = journal.Id;
                var meta = new JsonObject
                {
                    ["fileName"] = fileName, ["mode"] = "nativeIndividual",
                    ["personCount"] = 1, ["sheetCount"] = 9,
                    ["sha256"] = Convert.ToHexString(actualHash).ToLowerInvariant(),
                    ["fingerprint"] = receipt["fingerprint"]!.DeepClone()
                };
                foreach (string key in new[] { "dateFrom", "dateTo", "siteId", "statusId", "movementType" })
                    meta[key] = receipt[key]!.DeepClone();

                await Authorize(token).ConfigureAwait(false);
                await RequireSameFolderAsync(Path.GetDirectoryName(path)!, token).ConfigureAwait(false);
                await database.ExecuteInWriteTransactionAsync(async (connection, tx) =>
                {
                    await BridgeAuditWriter.WriteAsync(connection, tx, TimeProvider.System,
                        "PERSONNEL_EXCEL_EXPORT", "تصدير Excel",
                        initial.UserId, initial.Username, null, "ExcelExport", exportId,
                        "تقرير فردي", null, meta.ToJsonString(),
                        "تصدير تقرير فردي إلى Excel دون محتوى السجلات.", null,
                        DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                        exportId, token).ConfigureAwait(false);
                    await journal.CompleteAsync(connection, tx, path, actualHash, token).ConfigureAwait(false);
                    return 0;
                }, token).ConfigureAwait(false);
            }, journal).ConfigureAwait(false);
    }

    public async Task<BridgeResponse> ExportAsync(JsonObject request,
        string expectedFingerprint, Func<CancellationToken, Task> authorize,
        CancellationToken ct, Func<JsonObject, CancellationToken, Task>? auditPublication = null)
        => await ExportCoreAsync(request, expectedFingerprint, authorize, ct,
            auditPublication is null ? null :
                (receipt, _, token) => auditPublication(receipt, token)).ConfigureAwait(false);

    private async Task<BridgeResponse> ExportCoreAsync(JsonObject request,
        string expectedFingerprint, Func<CancellationToken, Task> authorize,
        CancellationToken ct, Func<JsonObject, byte[], CancellationToken, Task>? auditPublication,
        ExportPublicationJournal? journal = null)
    {
        ArgumentNullException.ThrowIfNull(authorize);
        if (expectedFingerprint is not { Length: 64 } ||
            expectedFingerprint.Any(c => !char.IsAsciiHexDigit(c)))
            return BridgeHelpers.Error(BridgeErrorCodes.ValidationError,
                "يجب اعتماد معاينة التقرير قبل التصدير.");

        string? temporary = null, destination = null, approvedFolder = null;
        byte[]? publicationHash = null;
        bool ownsTemporary = false, published = false, completed = false;
        try
        {
            ct.ThrowIfCancellationRequested();
            await authorize(ct).ConfigureAwait(false);
            var complete = await _source.ReadCompleteAsync(request, authorize, ct)
                .ConfigureAwait(false);
            string folder = await ReadFolderAsync(ct).ConfigureAwait(false);
            approvedFolder = folder;
            string fingerprint = ApprovalFingerprint(complete, folder);
            if (!string.Equals(expectedFingerprint, fingerprint, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Individual history or destination changed since preview.");
            await authorize(ct).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();

            // Only the confirmed operation may probe write access or create files.
            if (!OutputDirectorySettings.IsUsableDirectory(folder, database.DatabasePath))
                throw new InvalidDataException("Configured local export directory is unavailable.");
            string filename = "تقرير_فردي_" +
                DateTimeOffset.UtcNow.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) +
                "_" + Guid.NewGuid().ToString("N") + ".xlsx";
            destination = Path.Combine(folder, filename);
            temporary = destination + ".part";
            if (journal is not null)
                await journal.BeginAsync(destination, fingerprint, ct).ConfigureAwait(false);
            using (var stream = new FileStream(temporary, FileMode.CreateNew,
                FileAccess.Write, FileShare.None))
            {
                ownsTemporary = true;
                PersonnelIndividualExcelWorkbook.Write(stream, complete);
            }

            // Recheck the configured destination and live authorization before
            // publishing. A setting change requires a new preview.
            await authorize(ct).ConfigureAwait(false);
            await RequireSameFolderAsync(folder, ct).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
            if (journal is not null)
                await journal.PrepareAsync(temporary, ct).ConfigureAwait(false);
            publicationHash = ReportWorkbookCommit.VerifyFlushAndMove(temporary, destination, ct);
            published = true;
            ownsTemporary = false;
            journal?.VerifyPreparedHash(destination, publicationHash);
            await authorize(ct).ConfigureAwait(false);
            await RequireSameFolderAsync(folder, ct).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();

            var receipt = Metadata(complete);
            receipt["filePath"] = destination;
            receipt["format"] = "xlsx";
            receipt["sheetCount"] = 9;
            receipt["fingerprint"] = fingerprint;
            // The native adapter supplies durable audit before a success receipt.
            // A failed audit leaves completed false, so the new file is cleaned up.
            if (auditPublication is not null)
                await auditPublication((JsonObject)receipt.DeepClone(), publicationHash, ct).ConfigureAwait(false);
            completed = true;
            return BridgeHelpers.Ok(receipt);
        }
        catch (OperationCanceledException) { throw; }
        catch (UnauthorizedAccessException) { throw; }
        catch (Exception ex) when (ex is IOException or InvalidDataException or FormatException
            or OverflowException or ArgumentException or InvalidOperationException
            or System.Security.SecurityException or SqliteException)
        {
            return BridgeHelpers.Error(BridgeErrorCodes.ExcelExportFailed,
                "تعذر تصدير التقرير الفردي؛ تحقق من البيانات والمجلد وأعد المعاينة.");
        }
        finally
        {
            if (ownsTemporary && temporary is not null && approvedFolder is not null)
                DeleteOwnedTemporary(temporary, approvedFolder);
            if (published && !completed && destination is not null)
            {
                if (publicationHash is null || approvedFolder is null ||
                    !OutputDirectorySettings.IsSafeDirectory(approvedFolder, database.DatabasePath, out _) ||
                    !ReportWorkbookCommit.TryDeleteMatchingFile(destination, publicationHash))
                    System.Diagnostics.Trace.TraceWarning("Individual Excel rollback requires operator review.");
            }
        }
    }

    private async Task<string> ReadFolderAsync(CancellationToken ct)
    {
        string configured = await _settings.GetAsync(ct).ConfigureAwait(false);
        if (!OutputDirectorySettings.IsSafeDirectory(configured, database.DatabasePath,
            out string folder))
            throw new InvalidDataException("Unsafe or missing configured export directory.");
        return folder;
    }

    private async Task RequireSameFolderAsync(string approvedFolder, CancellationToken ct)
    {
        string currentFolder = await ReadFolderAsync(ct).ConfigureAwait(false);
        if (!string.Equals(approvedFolder, currentFolder, StringComparison.Ordinal))
            throw new InvalidDataException("Individual export directory changed after approval.");
    }

    private static string ApprovalFingerprint(JsonObject complete, string folder)
    {
        var scope = new JsonObject
        {
            ["source"] = PersonnelIndividualExcelSource.Fingerprint(complete),
            ["directory"] = folder
        };
        return Convert.ToHexString(SHA256.HashData(
            Encoding.UTF8.GetBytes(scope.ToJsonString()))).ToLowerInvariant();
    }

    private static JsonObject Metadata(JsonObject complete)
    {
        var person = complete["person"] as JsonObject ??
            throw new InvalidDataException("Missing individual export identity.");
        var result = new JsonObject();
        foreach (string key in new[] { "personId", "name", "serviceNumberA" })
            result[key] = person[key]?.DeepClone() ??
                throw new InvalidDataException("Missing individual export identity field.");
        foreach (string key in new[] { "dateFrom", "dateTo", "siteId", "statusId", "movementType" }
            .Concat(Totals))
            result[key] = complete[key]?.DeepClone() ??
                throw new InvalidDataException("Missing individual export scope.");
        return result;
    }

    private void DeleteOwnedTemporary(string path, string folder)
    {
        try
        {
            if (OutputDirectorySettings.IsSafeDirectory(folder, database.DatabasePath, out _) &&
                File.Exists(path) &&
                (File.GetAttributes(path) & (FileAttributes.Directory | FileAttributes.ReparsePoint)) == 0)
                File.Delete(path);
        }
        catch (IOException) { System.Diagnostics.Trace.TraceWarning("Individual Excel partial cleanup failed."); }
        catch (UnauthorizedAccessException) { System.Diagnostics.Trace.TraceWarning("Individual Excel partial cleanup denied."); }
    }
}
