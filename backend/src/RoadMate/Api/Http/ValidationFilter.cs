using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace RoadMate.Api.Http;

/// <summary>
/// Runs every registered FluentValidation <c>IValidator&lt;T&gt;</c> asynchronously for non-null action arguments
/// before the controller executes and returns 400 ProblemDetails on failure. Controllers never validate by hand.
/// </summary>
public sealed class ValidationFilter : IAsyncActionFilter
{
  public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
  {
    var requestServices = context.HttpContext.RequestServices;
    var cancellationToken = context.HttpContext.RequestAborted;
    List<ValidationFailure>? validationFailures = null;

    foreach (var actionArgument in context.ActionArguments.Values)
    {
      if (actionArgument is null or CancellationToken) continue;

      var validatorType = typeof(IValidator<>).MakeGenericType(actionArgument.GetType());
      var resolvedValidators = requestServices.GetServices(validatorType);
      ValidationContext<object>? validationContext = null;

      foreach (var validatorInstance in resolvedValidators)
      {
        if (validatorInstance is not IValidator validator) continue;
        validationContext ??= new ValidationContext<object>(actionArgument);
        var validationResult = await validator.ValidateAsync(validationContext, cancellationToken);
        if (!validationResult.IsValid)
        {
          validationFailures ??= [];
          validationFailures.AddRange(validationResult.Errors);
        }
      }
    }

    if (validationFailures is { Count: > 0 })
    {
      var firstFailure = validationFailures[0];
      var errorCode = string.IsNullOrWhiteSpace(firstFailure.ErrorCode) ? "VALIDATION_ERROR" : firstFailure.ErrorCode;
      var problemDetails = ProblemFactory.Create(context.HttpContext, StatusCodes.Status400BadRequest, errorCode, firstFailure.ErrorMessage);
      problemDetails.Extensions["errors"] = validationFailures
        .GroupBy(failure => failure.PropertyName)
        .ToDictionary(failureGroup => failureGroup.Key, failureGroup => failureGroup.Select(failure => failure.ErrorMessage).Distinct().ToArray());
      context.Result = new ObjectResult(problemDetails) { StatusCode = problemDetails.Status };
      return;
    }

    await next();
  }
}
