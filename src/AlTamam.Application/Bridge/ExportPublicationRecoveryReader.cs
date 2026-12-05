using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using AlTamam.Contracts.Bridge;
using AlTamam.Domain.Enums;
using AlTamam.Infrastructure.Persistence;

namespace AlTamam.Application.Bridge;

public enum ExportRecoveryObservation
{
    InvalidEvidence, OutsideApprovedDirectory, AuditConflict, Unavailable,
    NoFileObserved, WritingEvidence, MatchingTemporary, MatchingPublication,
    DifferentBytes, AmbiguousFiles, ActiveInThisProcess
}

public sealed record ExportRecoveryItem(string OperationId, string Mode,
    string FileName, ExportRecoveryObservation Observation);
public sealed record ExportRecoverySnapshot(IReadOnlyList<ExportRecoveryItem> Items, bool MoreAvailable, long? NextCursor = null);

/// <summary>
/// Trusted backend-only readback. A pending journal entry can belong to a live
/// export; observations are NOT interruption proofs or permission to recover.
/// No bridge route, file mutation, ledger mutation, or raw path is exposed.
/// </summary>
public sealed class ExportPublicationRecoveryReader(AlTamamDbContext database)
{
    private const int PageLimit = 50;
    private const long MaxFileBytes = 128L * 1024 * 1024;
    private static readonly Regex GroupName = new(
        @"\Aتقرير_جماعي_[0-9]{8}_[0-9]{6}_[0-9a-f]{10}\.xlsx\z",
        RegexOptions.CultureInvariant);
    private static readonly Regex IndividualName = new(
        @"\Aتقرير_فردي_[0-9]{8}_[0-9]{6}_[0-9a-f]{32}\.xlsx\z",
        RegexOptions.CultureInvariant);

    public async Task<ExportRecoverySnapshot> ReadAsync(
        Func<CancellationToken, Task<BridgePrincipal>> resolvePrincipal, CancellationToken ct,
        long? afterRowId = null)
    {
        ArgumentNullException.ThrowIfNull(resolvePrincipal);
        ct.ThrowIfCancellationRequested();
        var initial = await resolvePrincipal(ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        if (initial.Role != UserRole.GeneralAdministration)
            throw new UnauthorizedAccessException("Export reconciliation requires general administration.");
        async Task Authorize()
        {
            ct.ThrowIfCancellationRequested();
            var live = await resolvePrincipal(ct).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
            if (live.Role != UserRole.GeneralAdministration || live.Role != initial.Role ||
                live.UserId != initial.UserId || live.Username != initial.Username ||
                live.SessionNonce != initial.SessionNonce)
                throw new UnauthorizedAccessException("Export reconciliation principal changed.");
        }

        // A numeric rowid cursor works even when the stored key is malformed.
        // It is only a live traversal position, never a recovery authorization.
        var activeAtStart = ExportPublicationJournal.CaptureActiveIds(database);
        var records = new List<(long RowId, string Key, string? Record, bool Audit, string UpdatedAt)>();
        using (var connection = database.CreateOpenConnection())
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT s.rowid, s.SettingKey,
                       CASE WHEN length(s.SettingValue)<=4096 THEN s.SettingValue ELSE NULL END,
                       EXISTS(SELECT 1 FROM AuditEvents a
                         WHERE a.OperationCode='PERSONNEL_EXCEL_EXPORT'
                           AND (a.TargetEntityId=substr(s.SettingKey,length($prefix)+1)
                             OR a.CorrelationId=substr(s.SettingKey,length($prefix)+1))),
                       s.UpdatedAtUtc
                FROM AppSettings s
                WHERE substr(s.SettingKey,1,length($prefix))=$prefix
                  AND ($after IS NULL OR s.rowid>$after)
                ORDER BY s.rowid LIMIT $limit;
                """;
            command.Parameters.AddWithValue("$prefix", ExportPublicationJournal.Prefix);
            command.Parameters.AddWithValue("$after", (object?)afterRowId ?? DBNull.Value);
            command.Parameters.AddWithValue("$limit", PageLimit + 1);
            using var reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);
            while (await reader.ReadAsync(ct).ConfigureAwait(false))
                records.Add((reader.GetInt64(0), reader.GetString(1),
                    reader.IsDBNull(2) ? null : reader.GetString(2), reader.GetInt64(3) != 0, reader.GetString(4)));
        }

        var items = new List<ExportRecoveryItem>();
        foreach (var row in records.Take(PageLimit))
        {
            await Authorize().ConfigureAwait(false);
            string id = row.Key[ExportPublicationJournal.Prefix.Length..];
            // Conservatively report any locally active operation observed at
            // the start or now, without even inspecting its output path.
            if (Guid.TryParseExact(id, "N", out _) &&
                (activeAtStart.Contains(id) || ExportPublicationJournal.IsActive(database, id)))
            {
                items.Add(new(id, "", "", ExportRecoveryObservation.ActiveInThisProcess));
                continue;
            }
            string configured = await new OutputDirectorySettings(database).GetAsync(ct).ConfigureAwait(false);
            var observation = await ObserveAsync(row.Key, row.Record, row.Audit, configured, ct).ConfigureAwait(false);
            // Reauthorize and re-read the evidence before exposing the observation.
            // A changed row, audit conflict or folder makes this observation stale.
            // This is a point-in-time check, not a cross-process exclusion lock.
            await Authorize().ConfigureAwait(false);
            string currentFolder = await new OutputDirectorySettings(database).GetAsync(ct).ConfigureAwait(false);
            if (!string.Equals(configured, currentFolder, StringComparison.Ordinal) ||
                !await EvidenceStillMatchesAsync(row.RowId, row.Key, row.Record, row.Audit, row.UpdatedAt, ct).ConfigureAwait(false))
                observation = new(observation.OperationId, "", "", observation.OperationId.Length == 0
                    ? ExportRecoveryObservation.InvalidEvidence : ExportRecoveryObservation.Unavailable);
            if (Guid.TryParseExact(id, "N", out _) && ExportPublicationJournal.IsActive(database, id))
                observation = new(id, "", "", ExportRecoveryObservation.ActiveInThisProcess);
            items.Add(observation);
        }
        await Authorize().ConfigureAwait(false);
        bool more = records.Count > PageLimit;
        return new ExportRecoverySnapshot(Array.AsReadOnly(items.ToArray()), more,
            more ? records[PageLimit - 1].RowId : null);
    }

    private async Task<bool> EvidenceStillMatchesAsync(long rowId, string key, string? record, bool audit, string updatedAt, CancellationToken ct)
    {
        using var connection = database.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT CASE WHEN length(s.SettingValue)<=4096 THEN s.SettingValue ELSE NULL END,
                   EXISTS(SELECT 1 FROM AuditEvents a
                     WHERE a.OperationCode='PERSONNEL_EXCEL_EXPORT'
                       AND (a.TargetEntityId=substr(s.SettingKey,length($prefix)+1)
                         OR a.CorrelationId=substr(s.SettingKey,length($prefix)+1))),
                   s.UpdatedAtUtc
            FROM AppSettings s WHERE s.rowid=$rowId AND s.SettingKey=$key;
            """;
        command.Parameters.AddWithValue("$prefix", ExportPublicationJournal.Prefix);
        command.Parameters.AddWithValue("$rowId", rowId);
        command.Parameters.AddWithValue("$key", key);
        using var reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);
        if (!await reader.ReadAsync(ct).ConfigureAwait(false)) return false;
        string? current = reader.IsDBNull(0) ? null : reader.GetString(0);
        return string.Equals(record, current, StringComparison.Ordinal) &&
            audit == (reader.GetInt64(1) != 0) &&
            string.Equals(updatedAt, reader.GetString(2), StringComparison.Ordinal);
    }

    private async Task<ExportRecoveryItem> ObserveAsync(string key, string? raw,
        bool audit, string configured, CancellationToken ct)
    {
        string id = key[ExportPublicationJournal.Prefix.Length..];
        if (!Guid.TryParseExact(id, "N", out _) || raw is null)
            return new("", "", "", ExportRecoveryObservation.InvalidEvidence);
        ExportRecoveryItem Invalid() => new(id, "", "", ExportRecoveryObservation.InvalidEvidence);
        try
        {
            if (JsonNode.Parse(raw) is not JsonObject record || record.Count != 7 || !record.ContainsKey("sha256") ||
                record["version"]?.GetValue<int>() != 1 ||
                record["id"]?.GetValue<string>() != id)
                return Invalid();
            string? mode = record["mode"]?.GetValue<string>();
            string? state = record["state"]?.GetValue<string>();
            string? path = record["destination"]?.GetValue<string>();
            string? hash = record["sha256"]?.GetValue<string>();
            string? fingerprint = record["fingerprint"]?.GetValue<string>();
            if (mode is not ("nativeGroup" or "nativeIndividual") ||
                state is not ("writing" or "prepared") ||
                fingerprint is not { Length: 64 } || fingerprint.Any(c => !char.IsAsciiHexDigit(c)) ||
                (state == "writing" && hash is not null) ||
                (state == "prepared" && (hash is not { Length: 64 } || hash.Any(c => !char.IsAsciiHexDigit(c)))) ||
                string.IsNullOrEmpty(path) || path.Length > 800 || path.Any(char.IsControl) ||
                !Path.IsPathFullyQualified(path))
                return Invalid();
            string name = Path.GetFileName(path);
            if (!(mode == "nativeGroup" ? GroupName : IndividualName).IsMatch(name) ||
                !string.Equals(path, Path.GetFullPath(path), StringComparison.Ordinal))
                return Invalid();
            ExportRecoveryItem Result(ExportRecoveryObservation observation) => new(id, mode, name, observation);

            // Never read a file on an arbitrary path from restored or corrupted
            // evidence. The historical destination must still be the approved folder.
            if (!OutputDirectorySettings.IsSafeDirectory(configured, database.DatabasePath, out string folder) ||
                !string.Equals(Path.GetDirectoryName(path), folder, StringComparison.Ordinal))
                return Result(ExportRecoveryObservation.OutsideApprovedDirectory);
            if (audit) return Result(ExportRecoveryObservation.AuditConflict);
            if (!OutputDirectorySettings.IsSafeDirectory(folder, database.DatabasePath, out _))
                return Result(ExportRecoveryObservation.Unavailable);

            string temporary = path + ".part";
            var final = Probe(path);
            var part = Probe(temporary);
            if (final == FileObservation.Unavailable || part == FileObservation.Unavailable)
                return Result(ExportRecoveryObservation.Unavailable);
            if (final == FileObservation.Present && part == FileObservation.Present)
                return Result(ExportRecoveryObservation.AmbiguousFiles);
            if (final == FileObservation.Missing && part == FileObservation.Missing)
                return Result(ExportRecoveryObservation.NoFileObserved);
            if (state == "writing") return Result(ExportRecoveryObservation.WritingEvidence);
            string candidate = final == FileObservation.Present ? path : temporary;
            if (!OutputDirectorySettings.IsSafeDirectory(folder, database.DatabasePath, out _) ||
                Probe(candidate) != FileObservation.Present)
                return Result(ExportRecoveryObservation.Unavailable);
            using var stream = new FileStream(candidate, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (stream.Length > MaxFileBytes) return Result(ExportRecoveryObservation.Unavailable);
            byte[] actual = await SHA256.HashDataAsync(stream, ct).ConfigureAwait(false);
            if (!CryptographicOperations.FixedTimeEquals(Convert.FromHexString(hash!), actual))
                return Result(ExportRecoveryObservation.DifferentBytes);
            return Result(final == FileObservation.Present ?
                ExportRecoveryObservation.MatchingPublication : ExportRecoveryObservation.MatchingTemporary);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException
            or ArgumentException or NotSupportedException)
        { return Invalid(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        { return new(id, "", "", ExportRecoveryObservation.Unavailable); }
    }

    private enum FileObservation { Missing, Present, Unavailable }

    private static FileObservation Probe(string path)
    {
        try
        {
            var attributes = File.GetAttributes(path);
            return (attributes & (FileAttributes.Directory | FileAttributes.ReparsePoint)) == 0
                ? FileObservation.Present : FileObservation.Unavailable;
        }
        catch (FileNotFoundException) { return FileObservation.Missing; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        { return FileObservation.Unavailable; }
    }
}
