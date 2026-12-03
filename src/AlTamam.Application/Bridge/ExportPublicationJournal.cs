using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using AlTamam.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;

namespace AlTamam.Application.Bridge;

/// <summary>
/// Durable, internal publication intent in the encrypted database. A pending
/// record is evidence for reconciliation, never authorization to publish or
/// delete a file. Existing AppSettings storage avoids a schema upgrade.
/// One instance belongs to one audited export; no session secret or report
/// contents are persisted here. No bridge action exposes this journal.
/// </summary>
internal sealed class ExportPublicationJournal(AlTamamDbContext database, string mode) : IDisposable
{
    internal const string Prefix = "NativeExportIntent:";
    // Process-local liveness only: absence is NOT proof of a crash.
    // Keep registration until the export's entire rollback/cleanup has exited.
    private static readonly ConcurrentDictionary<string, string> ActiveOperations = new(StringComparer.Ordinal);
    private static StringComparison DatabasePathComparison => OperatingSystem.IsWindows()
        ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
    private bool _registered, _disposed;
    private ExportDatabaseLease? _lease;

    internal void AcquireLease(CancellationToken ct)
    {
        if (_disposed || _lease is not null) throw new InvalidOperationException("Invalid export lease lifecycle.");
        _lease = ExportDatabaseLease.Acquire(database.DatabasePath, ct);
    }

    internal static HashSet<string> CaptureActiveIds(AlTamamDbContext db)
    {
        string path = Path.GetFullPath(db.DatabasePath);
        return ActiveOperations.Where(pair => string.Equals(pair.Value, path, DatabasePathComparison))
            .Select(pair => pair.Key).ToHashSet(StringComparer.Ordinal);
    }

    internal static bool IsActive(AlTamamDbContext db, string id) =>
        ActiveOperations.TryGetValue(id, out string? path) &&
        string.Equals(path, Path.GetFullPath(db.DatabasePath), DatabasePathComparison);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_registered)
        {
            ActiveOperations.TryRemove(Id, out _);
            _registered = false;
        }
        _lease?.Dispose();
        _lease = null;
    }
    internal string Id { get; } = Guid.NewGuid().ToString("N");
    private string Key => Prefix + Id;
    private string? _record, _path;
    private byte[]? _preparedHash;

    internal async Task BeginAsync(string destination, string fingerprint, CancellationToken ct)
    {
        if (_disposed || _lease is null || _registered || _record is not null || mode is not ("nativeGroup" or "nativeIndividual") ||
            fingerprint.Length != 64 || fingerprint.Any(c => !char.IsAsciiHexDigit(c)) ||
            !Path.IsPathFullyQualified(destination) ||
            !string.Equals(Path.GetExtension(destination), ".xlsx", StringComparison.OrdinalIgnoreCase) ||
            !OutputDirectorySettings.IsSafeDirectory(Path.GetDirectoryName(destination), database.DatabasePath, out _))
            throw new InvalidDataException("Invalid native export intent.");

        string record = new JsonObject
        {
            ["version"] = 1, ["id"] = Id, ["mode"] = mode,
            ["destination"] = destination, ["fingerprint"] = fingerprint.ToLowerInvariant(),
            ["state"] = "writing", ["sha256"] = null
        }.ToJsonString();
        if (!ActiveOperations.TryAdd(Id, Path.GetFullPath(database.DatabasePath)))
            throw new InvalidOperationException("Duplicate active export intent.");
        _registered = true;
        await database.ExecuteInWriteTransactionAsync(async (connection, tx) =>
        {
            using var command = connection.CreateCommand();
            command.Transaction = tx;
            command.CommandText = """
                INSERT INTO AppSettings(SettingKey,SettingValue,UpdatedAtUtc)
                VALUES($key,$record,$now);
                """;
            command.Parameters.AddWithValue("$key", Key);
            command.Parameters.AddWithValue("$record", record);
            command.Parameters.AddWithValue("$now", DateTimeOffset.UtcNow.ToString("O"));
            if (await command.ExecuteNonQueryAsync(ct).ConfigureAwait(false) != 1)
                throw new InvalidDataException("Export intent was not persisted.");
            return 0;
        }, ct).ConfigureAwait(false);
        _record = record;
        _path = destination;
    }

    internal async Task PrepareAsync(string temporary, CancellationToken ct)
    {
        if (_record is null || _path is null || _preparedHash is not null ||
            !string.Equals(temporary, _path + ".part", StringComparison.Ordinal) ||
            !OutputDirectorySettings.IsSafeDirectory(Path.GetDirectoryName(_path), database.DatabasePath, out _) ||
            (File.GetAttributes(temporary) & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != 0)
            throw new InvalidDataException("Invalid prepared export intent.");

        using var stream = new FileStream(temporary, FileMode.Open, FileAccess.Read, FileShare.Read);
        byte[] digest = await SHA256.HashDataAsync(stream, ct).ConfigureAwait(false);
        var next = JsonNode.Parse(_record)!.AsObject();
        next["state"] = "prepared";
        next["sha256"] = Convert.ToHexString(digest).ToLowerInvariant();
        string record = next.ToJsonString();
        await database.ExecuteInWriteTransactionAsync(async (connection, tx) =>
        {
            using var command = connection.CreateCommand();
            command.Transaction = tx;
            command.CommandText = """
                UPDATE AppSettings SET SettingValue=$record,UpdatedAtUtc=$now
                WHERE SettingKey=$key AND SettingValue=$previous;
                """;
            command.Parameters.AddWithValue("$key", Key);
            command.Parameters.AddWithValue("$previous", _record);
            command.Parameters.AddWithValue("$record", record);
            command.Parameters.AddWithValue("$now", DateTimeOffset.UtcNow.ToString("O"));
            if (await command.ExecuteNonQueryAsync(ct).ConfigureAwait(false) != 1)
                throw new InvalidDataException("Export intent changed before preparation.");
            return 0;
        }, ct).ConfigureAwait(false);
        _record = record;
        _preparedHash = digest;
    }

    internal void VerifyPreparedHash(string destination, byte[] digest)
    {
        if (_preparedHash is null || !string.Equals(destination, _path, StringComparison.Ordinal) ||
            !CryptographicOperations.FixedTimeEquals(_preparedHash, digest))
            throw new InvalidDataException("Export publication differs from durable intent.");
    }

    // The caller must append the corresponding immutable audit event in THIS
    // transaction. An interrupted/failed transaction leaves the intent intact.
    internal async Task CompleteAsync(SqliteConnection connection, SqliteTransaction tx,
        string destination, byte[] digest, CancellationToken ct)
    {
        VerifyPreparedHash(destination, digest);
        using var command = connection.CreateCommand();
        command.Transaction = tx;
        command.CommandText = """
            DELETE FROM AppSettings WHERE SettingKey=$key AND SettingValue=$record;
            """;
        command.Parameters.AddWithValue("$key", Key);
        command.Parameters.AddWithValue("$record", _record!);
        if (await command.ExecuteNonQueryAsync(ct).ConfigureAwait(false) != 1)
            throw new InvalidDataException("Export intent missing or changed at audit commit.");
    }
}
