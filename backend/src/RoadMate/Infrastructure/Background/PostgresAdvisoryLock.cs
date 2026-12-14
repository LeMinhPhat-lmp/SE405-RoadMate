using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using Npgsql;
using RoadMate.Application.Abstractions.Messaging;

namespace RoadMate.Infrastructure.Background;

/// <summary>
/// Session-level PostgreSQL advisory lock (<c>pg_try_advisory_lock</c>) over a dedicated connection so the lock is
/// guaranteed to be acquired and released on the exact same session and never leaks across pooled EF connections.
/// </summary>
public sealed class PostgresAdvisoryLock(IConfiguration configuration, ILogger<PostgresAdvisoryLock> logger) : IDistributedLock
{
  public async Task<bool> TryRunWithLockAsync(string lockName, Func<CancellationToken, Task> action, CancellationToken cancellationToken = default)
  {
    var connectionString = configuration.GetConnectionString("Default");
    if (string.IsNullOrWhiteSpace(connectionString))
    {
      await action(cancellationToken);
      return true;
    }

    var lockKey = ComputeLockKey(lockName);
    await using var connection = new NpgsqlConnection(connectionString);
    await connection.OpenAsync(cancellationToken);

    await using var acquireCmd = new NpgsqlCommand("SELECT pg_try_advisory_lock(@key)", connection);
    acquireCmd.Parameters.AddWithValue("key", lockKey);
    var acquired = await acquireCmd.ExecuteScalarAsync(cancellationToken) is true;
    if (!acquired) return false;

    try
    {
      await action(cancellationToken);
      return true;
    }
    finally
    {
      try
      {
        await using var releaseCmd = new NpgsqlCommand("SELECT pg_advisory_unlock(@key)", connection);
        releaseCmd.Parameters.AddWithValue("key", lockKey);
        await releaseCmd.ExecuteScalarAsync(CancellationToken.None);
      }
      catch (Exception exception)
      {
        logger.LogWarning(exception, "Không mở khoá advisory lock {LockName} được; Postgres sẽ tự giải phóng khi đóng kết nối", lockName);
      }
    }
  }

  public static long ComputeLockKey(string lockName)
  {
    Span<byte> hash = stackalloc byte[32];
    SHA256.HashData(Encoding.UTF8.GetBytes(lockName), hash);
    return BinaryPrimitives.ReadInt64BigEndian(hash);
  }
}
