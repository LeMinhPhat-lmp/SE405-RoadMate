using System.Diagnostics;
using System.Text.RegularExpressions;
using Serilog.Context;
using RoadMate.Api.Http;

namespace RoadMate.Api.Logging;

/// <summary>
/// Gán mã tương quan cho mỗi request: dùng header X-Correlation-Id của client (nếu hợp lệ) hoặc TraceId của request.
/// Mã này có trong MỌI dòng log của request, trong response header và trong ProblemDetails -> tra log theo mã người dùng báo.
/// </summary>
public partial class CorrelationIdMiddleware(RequestDelegate next)
{
  [GeneratedRegex("^[A-Za-z0-9_.\\-]{1,64}$")]
  private static partial Regex SafeId();

  public async Task InvokeAsync(HttpContext httpContext)
  {
    var correlationId = httpContext.Request.Headers[CorrelationKeys.HeaderName].FirstOrDefault();
    if (string.IsNullOrWhiteSpace(correlationId) || !SafeId().IsMatch(correlationId))      // chặn log injection / id quá dài
      correlationId = Activity.Current?.TraceId.ToString() ?? Guid.NewGuid().ToString("N");

    httpContext.Items[CorrelationKeys.ItemKey] = correlationId;
    httpContext.Response.OnStarting(() => { httpContext.Response.Headers[CorrelationKeys.HeaderName] = correlationId; return Task.CompletedTask; });
    using (LogContext.PushProperty("CorrelationId", correlationId)) await next(httpContext);
  }
}
