using Serilog;
using Serilog.Events;
using Serilog.Sinks.Elasticsearch;
using RoadMate.Api.Auth;
using RoadMate.Api.Logging;
using System.Security.Claims;

namespace RoadMate.Api.Startup;

public static class LoggingExtensions
{
  /// <summary>
  /// Serilog thay logging mặc định. Mức log + override: section "Serilog:MinimumLevel". Nơi ghi: section "Observability"
  /// (console, file, Elasticsearch -> Kibana). Mỗi dòng log có Application, Environment, Host, CorrelationId.
  /// </summary>
  public static WebApplicationBuilder AddAppLogging(this WebApplicationBuilder applicationBuilder)
  {
    applicationBuilder.Host.UseSerilog((hostBuilderContext, serviceProvider, loggerConfiguration) =>
    {
      var observabilityOptions = hostBuilderContext.Configuration.GetSection(ObservabilityOptions.Section).Get<ObservabilityOptions>() ?? new ObservabilityOptions();
      loggerConfiguration.ReadFrom.Configuration(hostBuilderContext.Configuration)
        .ReadFrom.Services(serviceProvider)
        .Enrich.FromLogContext()
        .Enrich.WithProperty("Application", "RoadMate.Api")
        .Enrich.WithProperty("Environment", hostBuilderContext.HostingEnvironment.EnvironmentName)
        .Enrich.WithProperty("Host", Environment.MachineName);

      if (observabilityOptions.ConsoleEnabled)
        loggerConfiguration.WriteTo.Console(outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {CorrelationId} {SourceContext}: {Message:lj}{NewLine}{Exception}");
      if (observabilityOptions.File.Enabled)
        loggerConfiguration.WriteTo.File(observabilityOptions.File.Path, rollingInterval: RollingInterval.Day, retainedFileCountLimit: observabilityOptions.File.RetainedFiles,
          outputTemplate: "{Timestamp:o} [{Level:u3}] {CorrelationId} {SourceContext}: {Message:lj}{NewLine}{Exception}");
      if (observabilityOptions.Elasticsearch.Enabled) loggerConfiguration.WriteTo.Elasticsearch(BuildElasticSink(observabilityOptions.Elasticsearch));
    });
    return applicationBuilder;
  }

  private static ElasticsearchSinkOptions BuildElasticSink(ElasticLogOptions elasticLogOptions)
  {
    var sinkOptions = new ElasticsearchSinkOptions(new Uri(elasticLogOptions.Uri))
    {
      IndexFormat = elasticLogOptions.IndexFormat,
      AutoRegisterTemplate = true,
      AutoRegisterTemplateVersion = AutoRegisterTemplateVersion.ESv7,
      TypeName = null,                                         // Elasticsearch 8 không còn mapping type
      NumberOfShards = 1,
      NumberOfReplicas = 0,
      BufferBaseFilename = elasticLogOptions.BufferPath,                      // đệm đĩa: ES chết tạm thời thì không mất log
      EmitEventFailure = EmitEventFailureHandling.WriteToSelfLog
    };
    if (!string.IsNullOrWhiteSpace(elasticLogOptions.Username))
      sinkOptions.ModifyConnectionSettings = connectionConfiguration => connectionConfiguration.BasicAuthentication(elasticLogOptions.Username, elasticLogOptions.Password ?? "");
    return sinkOptions;
  }

  /// <summary>Một dòng log mỗi request (method, path, status, thời gian, UserId, ClientIp). /health chỉ ở mức Verbose để không làm nhiễu.</summary>
  public static WebApplication UseAppRequestLogging(this WebApplication webApplication)
  {
    webApplication.UseSerilogRequestLogging(requestLoggingOptions =>
    {
      requestLoggingOptions.MessageTemplate = "HTTP {RequestMethod} {RequestPath} -> {StatusCode} trong {Elapsed:0.0} ms";
      requestLoggingOptions.GetLevel = (httpContext, _, exception) =>
        httpContext.Request.Path.StartsWithSegments("/health") ? LogEventLevel.Verbose
        : exception is not null || httpContext.Response.StatusCode >= 500 ? LogEventLevel.Error
        : httpContext.Response.StatusCode >= 400 ? LogEventLevel.Warning
        : LogEventLevel.Information;
      requestLoggingOptions.EnrichDiagnosticContext = (diagnosticContext, httpContext) =>
      {
      diagnosticContext.Set("UserId", httpContext.User.FindFirstValue(UserClaims.InternalId));
      diagnosticContext.Set("ClientIp", httpContext.Connection.RemoteIpAddress?.ToString());
      diagnosticContext.Set("UserAgent", httpContext.Request.Headers.UserAgent.ToString());
    };
    });
    return webApplication;
  }
}
