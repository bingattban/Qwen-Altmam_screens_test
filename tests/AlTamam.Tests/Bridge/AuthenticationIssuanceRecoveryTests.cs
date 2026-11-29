using AlTamam.Application.Bridge;
using AlTamam.Infrastructure.Persistence;
using Xunit;

namespace AlTamam.Tests.Bridge;

public sealed class AuthenticationIssuanceRecoveryTests
{
    [Fact]
    public async Task Deferred_commit_failure_rolls_back_session_and_audit_and_allows_retry()
    {
        string directory = Path.Combine(Path.GetTempPath(), "altamam-auth-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            using var db = new AlTamamDbContext(Path.Combine(directory, "synthetic.db"),
                Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)),
                useConnectionPooling: false);
            await db.InitializeAsync();
            var service = new BridgeSharedServices(db);
            Assert.True((await service.ProvisionFirstAdministratorAsync("founder", "Abc123", CancellationToken.None)).Success);
            // A synthetic deferred FK violation is raised at COMMIT, after the
            // session insert and audit callback have both completed successfully.
            using (var c = db.CreateOpenConnection())
            using (var q = c.CreateCommand())
            {
                q.CommandText = """
                    CREATE TABLE TestIssuanceParent (Id INTEGER PRIMARY KEY);
                    CREATE TABLE TestIssuanceChild (ParentId INTEGER REFERENCES TestIssuanceParent(Id)
                        DEFERRABLE INITIALLY DEFERRED);
                    CREATE TRIGGER TestFailIssuanceCommit AFTER INSERT ON AuditEvents
                    WHEN NEW.OperationCode='AUTH_LOGIN_SUCCESS'
                    BEGIN INSERT INTO TestIssuanceChild VALUES (99); END;
                    """;
                await q.ExecuteNonQueryAsync();
            }
            var failure = await Assert.ThrowsAsync<Microsoft.Data.Sqlite.SqliteException>(() =>
                service.AuthenticateAsync("founder", "Abc123", CancellationToken.None));
            Assert.Equal(19, failure.SqliteErrorCode);
            using (var c = db.CreateOpenConnection())
            using (var q = c.CreateCommand())
            {
                q.CommandText = "SELECT COUNT(*) FROM UserSessions;";
                Assert.Equal(0L, Convert.ToInt64(await q.ExecuteScalarAsync()));
                q.CommandText = "SELECT COUNT(*) FROM AuditEvents WHERE OperationCode IN ('AUTH_LOGIN_SUCCESS','AUTH_LOGOUT');";
                Assert.Equal(0L, Convert.ToInt64(await q.ExecuteScalarAsync()));
                q.CommandText = "SELECT COUNT(*) FROM TestIssuanceChild;";
                Assert.Equal(0L, Convert.ToInt64(await q.ExecuteScalarAsync()));
                q.CommandText = "DROP TRIGGER TestFailIssuanceCommit; DROP TABLE TestIssuanceChild; DROP TABLE TestIssuanceParent;";
                await q.ExecuteNonQueryAsync();
            }
            var accepted = await service.AuthenticateAsync("founder", "Abc123", CancellationToken.None);
            Assert.NotNull(accepted.Principal);
            Assert.NotNull(await service.ResolveSessionAsync(accepted.Principal!.SessionNonce));
            // A rejected second login must not revoke the previously accepted nonce.
            var rejected = await service.AuthenticateAsync("founder", "Abc123", CancellationToken.None);
            Assert.Null(rejected.Principal);
            Assert.NotNull(await service.ResolveSessionAsync(accepted.Principal.SessionNonce));
        }
        finally { Directory.Delete(directory, recursive: true); }
    }

    [Fact]
    public async Task Faulting_revocation_callback_cannot_prevent_durable_logout_or_duplicate_audit()
    {
        string directory = Path.Combine(Path.GetTempPath(), "altamam-logout-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            using var db = new AlTamamDbContext(Path.Combine(directory, "synthetic.db"),
                Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)),
                useConnectionPooling: false);
            await db.InitializeAsync();
            var service = new BridgeSharedServices(db);
            Assert.True((await service.ProvisionFirstAdministratorAsync("founder", "Abc123", CancellationToken.None)).Success);
            var issued = await service.AuthenticateAsync("founder", "Abc123", CancellationToken.None);
            Assert.NotNull(issued.Principal);
            var principal = await service.ResolveSessionAsync(issued.Principal!.SessionNonce);
            Assert.NotNull(principal);
            int notified = 0;
            using var good = principal!.SessionRevocation.Register(() => Interlocked.Increment(ref notified));
            using var bad = principal.SessionRevocation.Register(() => throw new InvalidOperationException("Synthetic callback failure"));
            await service.RevokeSessionAsync(principal.SessionNonce);
            Assert.True(principal.SessionRevocation.IsCancellationRequested);
            Assert.Equal(1, notified);
            Assert.Null(await service.ResolveSessionAsync(principal.SessionNonce));
            var independent = new BridgeSharedServices(db);
            Assert.Null(await independent.ResolveSessionAsync(principal.SessionNonce));
            await service.RevokeSessionAsync(principal.SessionNonce);
            using (var c = db.CreateOpenConnection())
            using (var q = c.CreateCommand())
            {
                q.CommandText = "SELECT RevokedFlag FROM UserSessions WHERE SessionNonce=$nonce;";
                q.Parameters.AddWithValue("$nonce", principal.SessionNonce);
                Assert.Equal(1L, Convert.ToInt64(await q.ExecuteScalarAsync()));
                q.CommandText = "SELECT COUNT(*) FROM AuditEvents WHERE OperationCode='AUTH_LOGOUT';";
                Assert.Equal(1L, Convert.ToInt64(await q.ExecuteScalarAsync()));
            }
            var next = await service.AuthenticateAsync("founder", "Abc123", CancellationToken.None);
            Assert.NotNull(next.Principal);
            Assert.NotEqual(principal.SessionNonce, next.Principal!.SessionNonce);
            Assert.NotNull(await service.ResolveSessionAsync(next.Principal.SessionNonce));
        }
        finally { Directory.Delete(directory, recursive: true); }
    }
}
