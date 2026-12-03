using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Common;

/// <summary>Retries a unit of work when the xmin concurrency token says someone else won; the loser reloads fresh state.</summary>
public static class OptimisticRetry
{
  public static readonly Error Conflict = Error.Conflict("CONCURRENCY_CONFLICT", "Dữ liệu vừa được thay đổi, hãy thử lại.");

  public static async Task<Result<T>> RunAsync<T>(IUnitOfWork unitOfWork, Func<CancellationToken, Task<Result<T>>> operation, int maximumAttempts = 3, CancellationToken cancellationToken = default)
  {
    for (var attemptNumber = 1; ; attemptNumber++)
    {
      try { return await operation(cancellationToken); }
      catch (ConcurrencyConflictException)
      {
        unitOfWork.DiscardChanges();
        if (attemptNumber >= maximumAttempts) return Conflict;
      }
    }
  }

  public static async Task<Result> RunAsync(IUnitOfWork unitOfWork, Func<CancellationToken, Task<Result>> operation, int maximumAttempts = 3, CancellationToken cancellationToken = default)
  {
    for (var attemptNumber = 1; ; attemptNumber++)
    {
      try { return await operation(cancellationToken); }
      catch (ConcurrencyConflictException)
      {
        unitOfWork.DiscardChanges();
        if (attemptNumber >= maximumAttempts) return Conflict;
      }
    }
  }
}
