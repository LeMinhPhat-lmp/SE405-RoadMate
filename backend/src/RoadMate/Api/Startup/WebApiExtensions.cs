using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.SignalR;
using System.Text.Encodings.Web;
using RoadMate.Api.Auth;
using RoadMate.Api.ErrorHandling;
using RoadMate.Api.Http;
using RoadMate.Api.Hubs;
using RoadMate.Application.Abstractions.Messaging;

namespace RoadMate.Api.Startup;

public static class WebApiExtensions
{
  /// <summary>Số request/phút/người dùng cho nhóm routes/* và places/* (bảo vệ hạn mức Goong).</summary>
  public const int MapsPermitPerMinute = 120;
  public const int MapsHeavyPermitPerMinute = 30;
  public const int PublicPermitPerMinute = 60;
  public const int ChatbotPermitPerMinute = 20;
  public const int SmsTestPermitPerMinute = 3;
  public const int AlertCreatePermitPerMinute = 10;
  public const int UploadUrlPermitPerMinute = 20;

  public static IServiceCollection AddWebApi(this IServiceCollection services, IConfiguration configuration, IHostEnvironment hostEnvironment)
  {
    services.AddControllers(mvcOptions => { mvcOptions.Filters.Add<SyncedUserFilter>(); mvcOptions.Filters.Add<ValidationFilter>(); })
      .AddJsonOptions(jsonOptions => jsonOptions.JsonSerializerOptions.Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping);
    services.AddSignalR();
    services.AddSingleton<IUserIdProvider, InternalIdUserIdProvider>();
    services.AddSingleton<GroupChatConnectionRegistry>();
    services.AddScoped<IGroupChatBroadcaster, SignalRGroupChatBroadcaster>();
    services.AddExceptionHandler<GlobalExceptionHandler>();
    services.AddProblemDetails(problemDetailsOptions => problemDetailsOptions.CustomizeProblemDetails = problemDetailsContext =>
    {
      // Áp dụng cho ProblemDetails do framework tự sinh (404 không có route, 401/403, 415…).
      var httpContext = problemDetailsContext.HttpContext;
      problemDetailsContext.ProblemDetails.Extensions["traceId"] = System.Diagnostics.Activity.Current?.TraceId.ToString() ?? httpContext.TraceIdentifier;
      if (httpContext.Items.TryGetValue(CorrelationKeys.ItemKey, out var correlationId)) problemDetailsContext.ProblemDetails.Extensions["correlationId"] = correlationId;
    });
    services.AddAppCors(configuration, hostEnvironment);
    services.AddAppRateLimiter();
    services.AddForwardedHeadersIfEnabled(configuration);
    return services;
  }

  /// <summary>CORS: chỉ các origin trong Cors:AllowedOrigins (vd trang theo dõi của người thân). Dev mà chưa khai báo thì mở hết.</summary>
  private static void AddAppCors(this IServiceCollection services, IConfiguration configuration, IHostEnvironment hostEnvironment)
  {
    var allowedOrigins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
    services.AddCors(corsOptions => corsOptions.AddDefaultPolicy(policyBuilder =>
    {
      if (allowedOrigins.Length > 0) policyBuilder.WithOrigins(allowedOrigins).AllowCredentials();
      else if (hostEnvironment.IsDevelopment()) policyBuilder.SetIsOriginAllowed(_ => true).AllowCredentials();
      policyBuilder.AllowAnyHeader().AllowAnyMethod().WithExposedHeaders(CorrelationKeys.HeaderName);
    }));
  }

  private static void AddAppRateLimiter(this IServiceCollection services) => services.AddRateLimiter(rateLimiterOptions =>
  {
    rateLimiterOptions.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    rateLimiterOptions.OnRejected = async (rejectedContext, cancellationToken) =>
    {
      var httpContext = rejectedContext.HttpContext;
      if (rejectedContext.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter)) httpContext.Response.Headers.RetryAfter = ((int)retryAfter.TotalSeconds).ToString();
      var problemDetails = ProblemFactory.Create(httpContext, StatusCodes.Status429TooManyRequests, "TOO_MANY_REQUESTS", "Bạn gửi quá nhiều yêu cầu, hãy thử lại sau.");
      httpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
      await httpContext.Response.WriteAsJsonAsync(problemDetails, options: null, contentType: "application/problem+json", cancellationToken: cancellationToken);
    };
    rateLimiterOptions.AddPolicy("public", httpContext => RateLimitPartition.GetFixedWindowLimiter(
      httpContext.Connection.RemoteIpAddress?.ToString() ?? "anon",
      _ => new FixedWindowRateLimiterOptions { PermitLimit = PublicPermitPerMinute, Window = TimeSpan.FromMinutes(1) }));
    // UseRateLimiter chạy SAU UseAuthentication + UseAuthorization nên ctx.User đã được xác thực.
    rateLimiterOptions.AddPolicy("maps", httpContext => RateLimitPartition.GetFixedWindowLimiter(
      UserPartitionKey(httpContext),
      _ => new FixedWindowRateLimiterOptions { PermitLimit = MapsPermitPerMinute, Window = TimeSpan.FromMinutes(1) }));
    rateLimiterOptions.AddPolicy("maps-heavy", httpContext => RateLimitPartition.GetFixedWindowLimiter(
      UserPartitionKey(httpContext),
      _ => new FixedWindowRateLimiterOptions { PermitLimit = MapsHeavyPermitPerMinute, Window = TimeSpan.FromMinutes(1) }));
    rateLimiterOptions.AddPolicy("chatbot", httpContext => RateLimitPartition.GetFixedWindowLimiter(
      UserPartitionKey(httpContext),
      _ => new FixedWindowRateLimiterOptions { PermitLimit = ChatbotPermitPerMinute, Window = TimeSpan.FromMinutes(1) }));
    rateLimiterOptions.AddPolicy("sms-test", httpContext => RateLimitPartition.GetFixedWindowLimiter(
      UserPartitionKey(httpContext),
      _ => new FixedWindowRateLimiterOptions { PermitLimit = SmsTestPermitPerMinute, Window = TimeSpan.FromMinutes(1) }));
    rateLimiterOptions.AddPolicy("alerts", httpContext => RateLimitPartition.GetFixedWindowLimiter(
      UserPartitionKey(httpContext),
      _ => new FixedWindowRateLimiterOptions { PermitLimit = AlertCreatePermitPerMinute, Window = TimeSpan.FromMinutes(1) }));
    rateLimiterOptions.AddPolicy("upload", httpContext => RateLimitPartition.GetFixedWindowLimiter(
      UserPartitionKey(httpContext),
      _ => new FixedWindowRateLimiterOptions { PermitLimit = UploadUrlPermitPerMinute, Window = TimeSpan.FromMinutes(1) }));
  });

  /// <summary>
  /// ForwardedHeaders:Enabled=true khi chạy sau reverse proxy (Caddy/Nginx) để RemoteIpAddress là IP thật của client
  /// (rate limit theo IP và log đúng). Chỉ bật khi API KHÔNG mở thẳng ra Internet, vì sẽ tin header X-Forwarded-* từ mọi nguồn.
  /// </summary>
  private static void AddForwardedHeadersIfEnabled(this IServiceCollection services, IConfiguration configuration)
  {
    if (!configuration.GetValue<bool>("ForwardedHeaders:Enabled")) return;
    services.Configure<ForwardedHeadersOptions>(forwardedHeadersOptions =>
    {
      forwardedHeadersOptions.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
      forwardedHeadersOptions.KnownIPNetworks.Clear();
      forwardedHeadersOptions.KnownProxies.Clear();
    });
  }

  private static string UserPartitionKey(HttpContext httpContext)
  {
    var userId = httpContext.User.FindFirstValue(UserClaims.InternalId)
      ?? httpContext.User.FindFirstValue(UserClaims.FirebaseUid)
      ?? httpContext.User.FindFirstValue("sub");
    if (!string.IsNullOrEmpty(userId)) return "u:" + userId;
    return "ip:" + (httpContext.Connection.RemoteIpAddress?.ToString() ?? "anon");
  }
}
