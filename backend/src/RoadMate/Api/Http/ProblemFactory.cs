using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace RoadMate.Api.Http;

/// <summary>Nơi DUY NHẤT dựng ProblemDetails: mọi lỗi trả về client (nghiệp vụ, exception, rate limit) có chung hình dạng.</summary>
public static class ProblemFactory
{
  public static ProblemDetails Create(HttpContext httpContext, int statusCode, string errorCode, string detail)
  {
    var problemDetails = new ProblemDetails { Status = statusCode, Title = errorCode, Detail = detail };
    problemDetails.Extensions["code"] = errorCode;
    problemDetails.Extensions["traceId"] = Activity.Current?.TraceId.ToString() ?? httpContext.TraceIdentifier;
    if (httpContext.Items.TryGetValue(CorrelationKeys.ItemKey, out var correlationId)) problemDetails.Extensions["correlationId"] = correlationId;
    return problemDetails;
  }
}
