using System.Text.Json.Nodes;
using AlTamam.Application.Bridge;
using AlTamam.Contracts.Bridge;
using AlTamam.Domain.Enums;
using AlTamam.Infrastructure.Persistence;
using Xunit;

namespace AlTamam.Tests.Bridge;

public sealed class ExportRecoveryTimestampTests
{
    [Fact]
    public async Task Timestamp_only_change_after_observation_suppresses_stale_details()
    {
        string root = Path.Combine(Path.GetTempPath(), "altamam-recovery-time-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            string data = Directory.CreateDirectory(Path.Combine(root, "data")).FullName;
            string reports = Directory.CreateDirectory(Path.Combine(root, "reports")).FullName;
            using var db = new AlTamamDbContext(Path.Combine(data, "fixture.db"),
                Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)),
                useConnectionPooling: false);
            await db.InitializeAsync();
            string id = Guid.NewGuid().ToString("N");
            string otherId = Guid.NewGuid().ToString("N");
            const string before = "2026-10-01T00:00:00Z";
            const string after = "2026-10-01T00:00:01Z";
            string Record(string operation) => new JsonObject
            {
                ["version"] = 1, ["id"] = operation, ["mode"] = "nativeIndividual",
                ["state"] = "writing", ["destination"] = Path.Combine(reports,
                    "تقرير_فردي_20261001_000000_" + operation + ".xlsx"),
                ["sha256"] = null, ["fingerprint"] = new string('a', 64)
            }.ToJsonString();
            string original = Record(id);
            async Task InsertAsync(string key, string value)
            {
                using var c = db.CreateOpenConnection();
                using var q = c.CreateCommand();
                q.CommandText = """
                    INSERT INTO AppSettings(SettingKey,SettingValue,UpdatedAtUtc)
                    VALUES($key,$value,$at)
                    ON CONFLICT(SettingKey) DO UPDATE SET SettingValue=excluded.SettingValue,UpdatedAtUtc=excluded.UpdatedAtUtc;
                    """;
                q.Parameters.AddWithValue("$key", key);
                q.Parameters.AddWithValue("$value", value);
                q.Parameters.AddWithValue("$at", before);
                Assert.Equal(1, await q.ExecuteNonQueryAsync());
            }
            await InsertAsync("PreferredBackupDirectory", reports);
            await InsertAsync("NativeExportIntent:" + id, original);
            await InsertAsync("NativeExportIntent:" + otherId, Record(otherId));
            var actor = new BridgePrincipal("fixture", "fixture", UserRole.GeneralAdministration,
                "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa");
            var reader = new ExportPublicationRecoveryReader(db);
            var baseline = await reader.ReadAsync(_ => Task.FromResult(actor), CancellationToken.None);
            Assert.Equal(2, baseline.Items.Count);
            Assert.All(baseline.Items, item => Assert.Equal(ExportRecoveryObservation.NoFileObserved, item.Observation));
            int callbacks = 0;
            var stale = await reader.ReadAsync(async ct =>
            {
                if (++callbacks == 3)
                {
                    using var c = db.CreateOpenConnection();
                    using var q = c.CreateCommand();
                    q.CommandText = """
                        UPDATE AppSettings SET UpdatedAtUtc=$after
                        WHERE SettingKey=$key AND SettingValue=$value AND UpdatedAtUtc=$before;
                        """;
                    q.Parameters.AddWithValue("$after", after);
                    q.Parameters.AddWithValue("$key", "NativeExportIntent:" + id);
                    q.Parameters.AddWithValue("$value", original);
                    q.Parameters.AddWithValue("$before", before);
                    Assert.Equal(1, await q.ExecuteNonQueryAsync(ct));
                }
                return actor;
            }, CancellationToken.None);
            Assert.Equal(2, stale.Items.Count);
            Assert.False(stale.MoreAvailable);
            Assert.Null(stale.NextCursor);
            var changed = Assert.Single(stale.Items.Where(item => item.OperationId == id));
            Assert.Equal(ExportRecoveryObservation.Unavailable, changed.Observation);
            Assert.Empty(changed.Mode);
            Assert.Empty(changed.FileName);
            Assert.Equal(baseline.Items.Single(item => item.OperationId == otherId),
                stale.Items.Single(item => item.OperationId == otherId));
            using (var c = db.CreateOpenConnection())
            using (var q = c.CreateCommand())
            {
                q.CommandText = "SELECT SettingValue, UpdatedAtUtc FROM AppSettings WHERE SettingKey=$key;";
                q.Parameters.AddWithValue("$key", "NativeExportIntent:" + id);
                using var rows = await q.ExecuteReaderAsync();
                Assert.True(await rows.ReadAsync());
                Assert.Equal(original, rows.GetString(0));
                Assert.Equal(after, rows.GetString(1));
            }
            var fresh = await reader.ReadAsync(_ => Task.FromResult(actor), CancellationToken.None);
            Assert.True(baseline.Items.SequenceEqual(fresh.Items));
            Assert.Empty(Directory.GetFiles(reports));
        }
        finally { Directory.Delete(root, recursive: true); }
    }
}
