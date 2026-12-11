using System.Text.Json;
using Microsoft.AspNetCore.Diagnostics;
using RoadMate.Domain.Common;
using RoadMate.Application.Common;
using RoadMate.Api.Http;

namespace RoadMate.Api.ErrorHandling;

/// <summary>
/// Chốt chặn cuối cho exception KHÔNG lường trước (lỗi nghiệp vụ đã đi qua Result pattern, không vào đây).
/// Trả ProblemDetails thống nhất, KHÔNG lộ stack trace/chi tiết nội bộ ra client (trừ môi trường Development),
/// và ghi log đầy đủ (exception + traceId + correlationId nằm sẵn trong LogContext).
/// </summary>
public sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger, IHostEnvironment hostEnvironment) : IExceptionHandler
{
  /// <summary>Nginx dùng 499 cho "client đóng kết nối trước khi server trả lời".</summary>
  private const int ClientClosedRequest = 499;

  public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
  {
    if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
    {
      logger.LogInformation("Client huỷ request {Method} {Path}", httpContext.Request.Method, httpContext.Request.Path);
      if (!httpContext.Response.HasStarted)
      {
        httpContext.Response.StatusCode = ClientClosedRequest;
      }
      return true;
    }

    var (statusCode, mappedError) = Map(exception);
    if (statusCode >= 500) logger.LogError(exception, "Lỗi không xử lý được ở {Method} {Path} -> {Status} {Code}", httpContext.Request.Method, httpContext.Request.Path, statusCode, mappedError.Code);
    else logger.LogWarning(exception, "Request bị từ chối do exception ở {Method} {Path} -> {Status} {Code}", httpContext.Request.Method, httpContext.Request.Path, statusCode, mappedError.Code);

    if (httpContext.Response.HasStarted)
    {
      logger.LogWarning("Response đã bắt đầu gửi cho {Method} {Path}; không thể ghi ProblemDetails.", httpContext.Request.Method, httpContext.Request.Path);
      return false;
    }

    var problemDetails = ProblemFactory.Create(httpContext, statusCode, mappedError.Code, mappedError.Message);
    if (hostEnvironment.IsDevelopment()) problemDetails.Extensions["exception"] = $"{exception.GetType().Name}: {exception.Message}";

    httpContext.Response.StatusCode = statusCode;
    await httpContext.Response.WriteAsJsonAsync(problemDetails, options: null, contentType: "application/problem+json", cancellationToken: cancellationToken);
    return true;
  }

  private static (int StatusCode, Error Error) Map(Exception exception) => exception switch
  {
    UnauthorizedAccessException => (StatusCodes.Status401Unauthorized, Error.Unauthorized("UNAUTHORIZED", "Bạn chưa đăng nhập hoặc phiên đăng nhập không hợp lệ.")),
    BadHttpRequestException badHttp => MapBadHttpRequest(badHttp),
    JsonException => (StatusCodes.Status400BadRequest, Error.Validation("BAD_REQUEST", "Dữ liệu gửi lên không đúng định dạng.")),
    ConcurrencyConflictException => (StatusCodes.Status409Conflict, Error.Conflict("CONCURRENCY_CONFLICT", "Dữ liệu vừa được thay đổi ở nơi khác, hãy tải lại rồi thử lại.")),
    UniqueViolationException => (StatusCodes.Status409Conflict, Error.Conflict("DUPLICATE_RECORD", "Dữ liệu đã tồn tại.")),
    ForeignKeyViolationException => (StatusCodes.Status409Conflict, Error.Conflict("RELATED_RECORD_MISSING", "Dữ liệu liên quan không còn tồn tại.")),
    HttpRequestException => (StatusCodes.Status502BadGateway, Error.External("UPSTREAM_ERROR", "Dịch vụ bên ngoài đang gặp sự cố, hãy thử lại sau.")),
    _ => (StatusCodes.Status500InternalServerError, Error.Failure("INTERNAL_ERROR", "Đã xảy ra lỗi hệ thống. Vui lòng thử lại hoặc cung cấp mã traceId cho đội phát triển."))
  };

  private static (int StatusCode, Error Error) MapBadHttpRequest(BadHttpRequestException exception) => exception.StatusCode switch
  {
    StatusCodes.Status413PayloadTooLarge => (StatusCodes.Status413PayloadTooLarge, Error.Validation("PAYLOAD_TOO_LARGE", "Kích thước dữ liệu gửi lên vượt quá giới hạn cho phép.")),
    StatusCodes.Status408RequestTimeout => (StatusCodes.Status408RequestTimeout, Error.Validation("REQUEST_TIMEOUT", "Quá thời gian chờ nhận dữ liệu từ client.")),
    >= 400 and < 500 => (exception.StatusCode, Error.Validation("BAD_REQUEST", "Dữ liệu gửi lên không đúng định dạng.")),
    _ => (StatusCodes.Status400BadRequest, Error.Validation("BAD_REQUEST", "Dữ liệu gửi lên không đúng định dạng."))
  };
}
