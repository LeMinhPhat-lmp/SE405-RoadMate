using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Configuration.CommandLine;
using Microsoft.Extensions.Configuration.EnvironmentVariables;
using RoadMate.Infrastructure.Firebase;
using RoadMate.Api.Diagnostics;
using RoadMate.Api.Hubs;
using RoadMate.Api.Logging;
using RoadMate.Api.Startup;
using RoadMate.Application;
using RoadMate.Infrastructure;
using Serilog;

// Logger tạm để bắt lỗi xảy ra trước khi host dựng xong (thiếu cấu hình, lỗi DI…).
Log.Logger = new LoggerConfiguration().WriteTo.Console().CreateBootstrapLogger();

try
{
  var preLoadedEnvironmentFiles = EnvLoader.LoadForProcess(args);
  var applicationBuilder = WebApplication.CreateBuilder(args);
  var postLoadedEnvironmentFiles = EnvLoader.Load(
    applicationBuilder.Environment.EnvironmentName,
    preLoadedEnvironmentFiles,
    applicationBuilder.Environment.ContentRootPath,
    Directory.GetCurrentDirectory(),
    AppContext.BaseDirectory);
  if (postLoadedEnvironmentFiles.Count > 0)
  {
    var commandLineSourceIndex = applicationBuilder.Configuration.Sources
      .Select((source, index) => (source, index))
      .Where(entry => entry.source is CommandLineConfigurationSource)
      .Select(entry => (int?)entry.index)
      .FirstOrDefault();
    var environmentSource = new EnvironmentVariablesConfigurationSource();
    if (commandLineSourceIndex is { } insertIndex)
      applicationBuilder.Configuration.Sources.Insert(insertIndex, environmentSource);
    else
      applicationBuilder.Configuration.Sources.Add(environmentSource);
  }

  var configuration = applicationBuilder.Configuration;
  var isDevAuthEnabled = applicationBuilder.Environment.IsDevelopment() && configuration.GetValue<bool>("Auth:UseDevAuth");

  applicationBuilder.AddAppLogging();
  applicationBuilder.Services
    .AddAppOptions(configuration)
    .AddSingleton(TimeProvider.System)
    .AddAppAuthentication(configuration, isDevAuthEnabled)
    .AddApplication()                 // Domain policies, validators, services, event handlers
    .AddInfrastructure(configuration, applicationBuilder.Environment)           // EF/Postgres, repositories, outbox channels, Goong, Open-Meteo, Firebase
    .AddAppWorkers(configuration)
    .AddWebApi(configuration, applicationBuilder.Environment)
    .AddAppSwagger(isDevAuthEnabled);

  var webApplication = applicationBuilder.Build();

  ConfigDiagnostics.Report(configuration, webApplication.Logger, webApplication.Services.GetRequiredService<FirebaseContext>().IsConfigured, isDevAuthEnabled);
  webApplication.EnsureDatabaseCreatedIfConfigured();

  // Thứ tự quan trọng: ForwardedHeaders (IP thật) -> CorrelationId (gán mã cho mọi log phía sau) -> request log
  // -> Cors (để response lỗi từ ExceptionHandler cũng có header CORS) -> ExceptionHandler -> phần còn lại.
  if (configuration.GetValue<bool>("ForwardedHeaders:Enabled")) webApplication.UseForwardedHeaders();
  webApplication.UseMiddleware<CorrelationIdMiddleware>();
  webApplication.UseAppRequestLogging();
  webApplication.UseCors();
  webApplication.UseExceptionHandler();
  webApplication.UseStatusCodePages();
  if (webApplication.Environment.IsDevelopment()) { webApplication.UseSwagger(); webApplication.UseSwaggerUI(); }
  webApplication.UseAuthentication();
  webApplication.UseAuthorization();
  webApplication.UseRateLimiter();
  webApplication.MapControllers();
  webApplication.MapHub<GroupChatHub>("/hubs/group-chat");
  // live = process is up (no dependencies); ready = database reachable. /health stays as a backward-compatible alias of live.
  webApplication.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
  webApplication.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = registration => registration.Tags.Contains("ready") }).AllowAnonymous();
  webApplication.MapGet("/health", (TimeProvider timeProvider) => Results.Ok(new { status = "ok", time = timeProvider.GetUtcNow() })).AllowAnonymous();

  webApplication.Run();
  return 0;
}
catch (Exception exception) when (exception is not HostAbortedException)   // HostAbortedException: công cụ EF (dotnet ef) dừng host có chủ đích
{
  Log.Fatal(exception, "RoadMate dừng bất thường");
  return 1;
}
finally
{
  Log.CloseAndFlush();
}

/// <summary>Marker so WebApplicationFactory&lt;Program&gt; can find the entry point (top-level statements).</summary>
public partial class Program;
