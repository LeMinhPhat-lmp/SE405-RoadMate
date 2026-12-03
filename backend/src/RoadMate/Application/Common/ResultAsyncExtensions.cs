using RoadMate.Domain.Common;

namespace RoadMate.Application.Common;

/// <summary>Async railway helpers (only where they shorten the code without hiding flow; ≤ 3 operators per expression).</summary>
public static class ResultAsyncExtensions
{
  public static async Task<Result<TOut>> MapAsync<TIn, TOut>(this Task<Result<TIn>> resultTask, Func<TIn, TOut> mapper)
  {
    var result = await resultTask;
    return result.IsFailure ? result.Error : mapper(result.Value);
  }

  public static async Task<Result<TOut>> BindAsync<TIn, TOut>(this Task<Result<TIn>> resultTask, Func<TIn, Task<Result<TOut>>> binder)
  {
    var result = await resultTask;
    return result.IsFailure ? result.Error : await binder(result.Value);
  }

  public static async Task<Result<T>> TapAsync<T>(this Task<Result<T>> resultTask, Func<T, Task> action)
  {
    var result = await resultTask;
    if (result.IsSuccess) await action(result.Value);
    return result;
  }
}
