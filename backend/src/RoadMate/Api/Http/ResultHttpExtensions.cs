using RoadMate.Domain.Common;
using Microsoft.AspNetCore.Mvc;

namespace RoadMate.Api.Http;

public static class ResultHttpExtensions
{
  public static int ToStatusCode(this ErrorType errorType) => errorType switch
  {
    ErrorType.Validation => StatusCodes.Status400BadRequest,
    ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
    ErrorType.Forbidden => StatusCodes.Status403Forbidden,
    ErrorType.NotFound => StatusCodes.Status404NotFound,
    ErrorType.Conflict => StatusCodes.Status409Conflict,
    ErrorType.TooManyRequests => StatusCodes.Status429TooManyRequests,
    ErrorType.External => StatusCodes.Status502BadGateway,
    ErrorType.NotConfigured => StatusCodes.Status503ServiceUnavailable,
    _ => StatusCodes.Status500InternalServerError
  };

  /// <summary>Lỗi nghiệp vụ -> ProblemDetails (Title = mã lỗi, Detail = thông báo tiếng Việt, kèm traceId/correlationId).</summary>
  public static ObjectResult ToProblem(this Error error, HttpContext httpContext)
  {
    var problemDetails = ProblemFactory.Create(httpContext, error.Type.ToStatusCode(), error.Code, error.Message);
    return new ObjectResult(problemDetails) { StatusCode = problemDetails.Status };
  }
}
