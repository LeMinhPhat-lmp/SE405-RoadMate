namespace RoadMate.Domain.Common;

/// <summary>Railway helpers that remove <c>if (x.IsFailure) return x.Error;</c> boilerplate. Failure short-circuits, error is preserved.</summary>
public static class ResultExtensions
{
  public static Result<TOut> Map<TIn, TOut>(this Result<TIn> result, Func<TIn, TOut> mapper) =>
    result.IsFailure ? result.Error : mapper(result.Value);

  public static Result<TOut> Bind<TIn, TOut>(this Result<TIn> result, Func<TIn, Result<TOut>> binder) =>
    result.IsFailure ? result.Error : binder(result.Value);

  public static Result Bind<TIn>(this Result<TIn> result, Func<TIn, Result> binder) =>
    result.IsFailure ? result.Error : binder(result.Value);

  public static Result<T> Ensure<T>(this Result<T> result, Func<T, bool> predicate, Error error) =>
    result.IsFailure ? result : predicate(result.Value) ? result : error;

  public static Result<T> Tap<T>(this Result<T> result, Action<T> action)
  {
    if (result.IsSuccess) action(result.Value);
    return result;
  }

  public static TOut Match<TIn, TOut>(this Result<TIn> result, Func<TIn, TOut> onSuccess, Func<Error, TOut> onFailure) =>
    result.IsSuccess ? onSuccess(result.Value) : onFailure(result.Error);

  public static Result OnFailure(this Result result, Action<Error> action)
  {
    if (result.IsFailure) action(result.Error);
    return result;
  }

  public static Result<T> ToResult<T>(this T? value, Error nullError) where T : class => value is null ? nullError : value;
}
