using System.Net;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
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
  public const int SocialPermitPerMinute = 60;
  public const int GroupJoinPermitPerMinute = 10;
  public const int ChatPermitPerMinute = 30;
  public const int ChatbotPermitPerMinute = 20;
  public const int SmsTestPermitPerMinute = 3;
  public const int AlertCreatePermitPerMinute = 10;
  public const int UploadUrlPermitPerMinute = 20;

  public static IServiceCollection AddWebApi(this IServiceCollection services, IConfiguration configuration, IHostEnvironment hostEnvironment)
  {
    services.AddControllers(mvcOptions => { mvcOptions.Filters.Add<SyncedUserFilter>(); mvcOptions.Filters.Add<ValidationFilter>(); })
      .AddJsonOptions(jsonOptions => jsonOptions.JsonSerializerOptions.Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping);
    services.Configure<ApiBehaviorOptions>(behaviorOptions =>
    {
      behaviorOptions.InvalidModelStateResponseFactory = actionContext =>
      {
        var errors = actionContext.ModelState
          .Where(entry => entry.Value?.Errors.Count > 0)
          .ToDictionary(
            entry => entry.Key,
            entry => entry.Value!.Errors
              .Select(error => string.IsNullOrWhiteSpace(error.ErrorMessage) ? "Dữ liệu không hợp lệ." : error.ErrorMessage)
              .Distinct()
              .ToArray());
        var firstDetail = errors.Values.SelectMany(messages => messages).FirstOrDefault() ?? "Dữ liệu gửi lên không hợp lệ.";
        var problemDetails = ProblemFactory.Create(actionContext.HttpContext, StatusCodes.Status400BadRequest, "VALIDATION_ERROR", firstDetail);
        problemDetails.Extensions["errors"] = errors;
        return new ObjectResult(problemDetails) { StatusCode = problemDetails.Status };
      };
    });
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
    var allowedOrigins = (configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [])
      .Select(origin => origin?.Trim())
      .Where(origin => !string.IsNullOrEmpty(origin))
      .Select(origin => origin!)
      .ToArray();
    if (allowedOrigins.Any(origin => origin == "*"))
    {
      throw new InvalidOperationException("Cors:AllowedOrigins không được chứa '*' khi bật AllowCredentials.");
    }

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
    rateLimiterOptions.AddPolicy("social", httpContext => RateLimitPartition.GetFixedWindowLimiter(
      UserPartitionKey(httpContext),
      _ => new FixedWindowRateLimiterOptions { PermitLimit = SocialPermitPerMinute, Window = TimeSpan.FromMinutes(1) }));
    rateLimiterOptions.AddPolicy("group-join", httpContext => RateLimitPartition.GetFixedWindowLimiter(
      UserPartitionKey(httpContext),
      _ => new FixedWindowRateLimiterOptions { PermitLimit = GroupJoinPermitPerMinute, Window = TimeSpan.FromMinutes(1) }));
    rateLimiterOptions.AddPolicy("chat", httpContext => RateLimitPartition.GetFixedWindowLimiter(
      UserPartitionKey(httpContext),
      _ => new FixedWindowRateLimiterOptions { PermitLimit = ChatPermitPerMinute, Window = TimeSpan.FromMinutes(1) }));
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
  /// ForwardedHeaders:Enabled=true khi chạy sau reverse proxy (Caddy/Nginx) để RemoteIpAddress là IP thật của client.
  /// Chỉ tin loopback mặc định + các IP/CIDR được cấu hình trong ForwardedHeaders:KnownProxies và ForwardedHeaders:KnownNetworks.
  /// </summary>
  private static void AddForwardedHeadersIfEnabled(this IServiceCollection services, IConfiguration configuration)
  {
    if (!configuration.GetValue<bool>("ForwardedHeaders:Enabled")) return;
    var knownProxies = configuration.GetSection("ForwardedHeaders:KnownProxies").Get<string[]>() ?? [];
    var knownNetworks = configuration.GetSection("ForwardedHeaders:KnownNetworks").Get<string[]>() ?? [];
    var forwardLimit = configuration.GetValue<int?>("ForwardedHeaders:ForwardLimit") ?? 1;

    services.Configure<ForwardedHeadersOptions>(forwardedHeadersOptions =>
    {
      forwardedHeadersOptions.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
      forwardedHeadersOptions.ForwardLimit = Math.Max(1, forwardLimit);
      foreach (var proxy in knownProxies)
      {
        if (IPAddress.TryParse(proxy?.Trim(), out var ipAddress))
        {
          forwardedHeadersOptions.KnownProxies.Add(ipAddress);
        }
      }
      foreach (var network in knownNetworks)
      {
        if (System.Net.IPNetwork.TryParse(network?.Trim(), out var ipNetwork))
        {
          forwardedHeadersOptions.KnownIPNetworks.Add(ipNetwork);
        }
      }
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
