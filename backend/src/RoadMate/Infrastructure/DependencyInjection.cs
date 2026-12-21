using Google.Cloud.Storage.V1;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RoadMate.Application.Abstractions.Chatbot;
using RoadMate.Application.Abstractions.Identity;
using RoadMate.Application.Abstractions.Maps;
using RoadMate.Application.Abstractions.Messaging;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Abstractions.Storage;
using RoadMate.Application.Abstractions.Weather;
using RoadMate.Application.Chatbot;
using RoadMate.Application.Weather;
using RoadMate.Infrastructure.Background;
using RoadMate.Infrastructure.Caching;
using RoadMate.Infrastructure.Chatbot;
using RoadMate.Infrastructure.Firebase;
using RoadMate.Infrastructure.Maps;
using RoadMate.Infrastructure.Notifications;
using RoadMate.Infrastructure.Persistence;
using RoadMate.Infrastructure.Persistence.Repositories;
using RoadMate.Infrastructure.Storage;
using RoadMate.Infrastructure.Weather;

namespace RoadMate.Infrastructure;

/// <summary>Registers every port implementation. Called once by the Api composition root.</summary>
public static class DependencyInjection
{
  public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration, IHostEnvironment? hostEnvironment = null)
  {
    services.AddDbContext<AppDbContext>(dbContextOptions => dbContextOptions.UseNpgsql(configuration.GetConnectionString("Default")));

    services.AddScoped<IUnitOfWork, UnitOfWork>();
    services.AddScoped<IDomainEventDispatcher, DomainEventDispatcher>();
    services.AddScoped<IUserRepository, UserRepository>();
    services.AddScoped<IUserProfileReadModel, UserProfileReadModel>();
    services.AddScoped<IChatbotSessionRepository, ChatbotSessionRepository>();
    services.AddScoped<IChatbotMessageRepository, ChatbotMessageRepository>();
    services.AddScoped<IEmergencyContactRepository, EmergencyContactRepository>();
    services.AddScoped<ITripRepository, TripRepository>();
    services.AddScoped<ITripInventoryRepository, TripInventoryRepository>();
    services.AddScoped<IMemoryRepository, MemoryRepository>();
    services.AddScoped<ITripLikeRepository, TripLikeRepository>();
    services.AddScoped<ITripBookmarkRepository, TripBookmarkRepository>();
    services.AddScoped<ITripCommentRepository, TripCommentRepository>();
    services.AddScoped<IAlertRepository, AlertRepository>();
    services.AddScoped<IAlertAckRepository, AlertAckRepository>();
    services.AddScoped<INotificationDeliveryRepository, NotificationDeliveryRepository>();
    services.AddScoped<IGroupRepository, GroupRepository>();
    services.AddScoped<IGroupJoinRequestRepository, GroupJoinRequestRepository>();
    services.AddScoped<IGroupMessageRepository, GroupMessageRepository>();
    services.AddScoped<TripTelemetryStore>();
    services.AddScoped<ITripTelemetryWriter>(serviceProvider => serviceProvider.GetRequiredService<TripTelemetryStore>());
    services.AddScoped<ITripPointReader>(serviceProvider => serviceProvider.GetRequiredService<TripTelemetryStore>());
    services.AddScoped<IGroupMemberLocationWriter, GroupMemberLocationWriter>();
    services.AddScoped<IAlertReadModel, AlertReadModel>();
    services.AddScoped<IGroupReadModel, GroupReadModel>();
    services.AddScoped<IPublicGroupReadModel, PublicGroupReadModel>();
    services.AddScoped<IPublicTrackingReadModel, PublicTrackingReadModel>();
    services.AddScoped<IFollowReadModel, NoOpFollowReadModel>();
    services.AddScoped<ITripFeedReadModel, TripFeedReadModel>();
    services.AddScoped<IAdminAuditLogRepository, AdminAuditLogRepository>();
    services.AddScoped<IAdminModerationRepository, AdminModerationRepository>();
    services.AddScoped<IAdminReadModel, AdminReadModel>();

    services.AddSingleton<IIsolatedExecutor, ScopedExecutor>();
    services.AddSingleton<IDistributedLock, PostgresAdvisoryLock>();
    services.AddAppCaching(configuration);
    services.AddHealthChecks().AddDbContextCheck<AppDbContext>("db", tags: ["ready"]);

    // Firebase: one context decides between the real FCM/GCS adapters and the safe log-only/503 ones.
    services.AddSingleton<FirebaseContext>();
    services.AddSingleton<IAdminClaimsSync, FirebaseAdminClaimsSync>();
    services.AddSingleton<IPushProvider>(serviceProvider => serviceProvider.GetRequiredService<FirebaseContext>().IsConfigured
      ? ActivatorUtilities.CreateInstance<FcmPushSender>(serviceProvider) : ActivatorUtilities.CreateInstance<LogPushSender>(serviceProvider));
    services.AddSingleton<IMediaStorage>(serviceProvider =>
    {
      var firebaseContext = serviceProvider.GetRequiredService<FirebaseContext>();
      var storageOptions = serviceProvider.GetRequiredService<IOptions<StorageOptions>>();
      return firebaseContext.IsConfigured && !string.IsNullOrWhiteSpace(storageOptions.Value.Bucket)
        ? new GcsMediaStorage(firebaseContext.ServiceAccount!, StorageClient.Create(firebaseContext.Credential), storageOptions, serviceProvider.GetRequiredService<TimeProvider>(), serviceProvider.GetRequiredService<ILogger<GcsMediaStorage>>())
        : new UnconfiguredMediaStorage();
    });
    services.AddSingleton<INotificationChannel, SmsChannel>();
    services.AddSingleton<INotificationChannel, PushChannel>();

    // SMS provider: Sms:Provider=esms|textbee → real gateway, log → dev log only, anything else → fail fast.
    var isProductionRuntime = hostEnvironment is not null && !hostEnvironment.IsDevelopment() && !EF.IsDesignTime;
    var smsProvider = (configuration["Sms:Provider"] ?? "log").Trim().ToLowerInvariant();
    if (smsProvider == "esms")
    {
      if (isProductionRuntime &&
          (string.IsNullOrWhiteSpace(configuration["Sms:ESms:ApiKey"]) || string.IsNullOrWhiteSpace(configuration["Sms:ESms:SecretKey"])))
      {
        throw new InvalidOperationException("Sms:Provider=esms yêu cầu cấu hình Sms:ESms:ApiKey và Sms:ESms:SecretKey ở môi trường production.");
      }
      services.AddHttpClient<ISmsProvider, ESmsSender>(ConfigureSmsHttpClient).RemoveAllLoggers();
    }
    else if (smsProvider == "textbee")
    {
      if (isProductionRuntime && string.IsNullOrWhiteSpace(configuration["Sms:TextBee:ApiKey"]))
      {
        throw new InvalidOperationException("Sms:Provider=textbee yêu cầu cấu hình Sms:TextBee:ApiKey ở môi trường production.");
      }
      var textBeeEndpoint = configuration["Sms:TextBee:Endpoint"] ?? "";
      if (isProductionRuntime &&
          textBeeEndpoint.Contains("{deviceId}", StringComparison.OrdinalIgnoreCase) &&
          string.IsNullOrWhiteSpace(configuration["Sms:TextBee:DeviceId"]))
      {
        throw new InvalidOperationException("Sms:TextBee:Endpoint chứa {deviceId} nhưng chưa cấu hình Sms:TextBee:DeviceId ở môi trường production.");
      }
      services.AddHttpClient<ISmsProvider, TextBeeSmsSender>(ConfigureTextBeeHttpClient).RemoveAllLoggers();
    }
    else if (smsProvider == "log")
    {
      services.AddSingleton<ISmsProvider, LogSmsSender>();
    }
    else
    {
      throw new InvalidOperationException($"Sms:Provider '{smsProvider}' không hợp lệ. Giá trị được hỗ trợ: 'esms', 'textbee', 'log'.");
    }

    // The URL carries api_key: no HTTP logging for these clients.
    services.AddHttpClient<IMapGateway, GoongClient>(ConfigureGoongHttpClient).RemoveAllLoggers();
    services.AddHttpClient<IWeatherClient, OpenMeteoClient>(ConfigureWeatherHttpClient);

    // LLM provider: Llm:Provider=openai|gemini|mock (default gemini). Headers carry API keys: HTTP logging removed.
    var llmProvider = (configuration["Llm:Provider"] ?? "gemini").Trim().ToLowerInvariant();
    if (llmProvider == "mock")
    {
      services.AddSingleton<ILlmClient, MockLlmClient>();
    }
    else if (llmProvider == "openai")
    {
      services.AddHttpClient<ILlmClient, OpenAiCompatibleLlmClient>(ConfigureLlmHttpClient).RemoveAllLoggers();
    }
    else if (llmProvider == "gemini")
    {
      services.AddHttpClient<ILlmClient, GeminiLlmClient>(ConfigureLlmHttpClient).RemoveAllLoggers();
    }
    else
    {
      throw new InvalidOperationException($"Llm:Provider '{llmProvider}' không hợp lệ. Giá trị được hỗ trợ: 'gemini', 'openai', 'mock'.");
    }

    return services;
  }

  private static void ConfigureGoongHttpClient(IServiceProvider serviceProvider, HttpClient httpClient)
  {
    var timeoutSeconds = Math.Clamp(serviceProvider.GetRequiredService<IOptions<GoongOptions>>().Value.TimeoutSeconds, 2, 60);
    httpClient.Timeout = TimeSpan.FromSeconds(timeoutSeconds);
  }

  private static void ConfigureWeatherHttpClient(IServiceProvider serviceProvider, HttpClient httpClient)
  {
    var timeoutSeconds = Math.Clamp(serviceProvider.GetRequiredService<IOptions<WeatherOptions>>().Value.TimeoutSeconds, 2, 60);
    httpClient.Timeout = TimeSpan.FromSeconds(timeoutSeconds);
  }

  private static void ConfigureSmsHttpClient(IServiceProvider serviceProvider, HttpClient httpClient)
  {
    var timeoutSeconds = Math.Clamp(serviceProvider.GetRequiredService<IOptions<SmsOptions>>().Value.ESms.TimeoutSeconds, 2, 60);
    httpClient.Timeout = TimeSpan.FromSeconds(timeoutSeconds);
  }

  private static void ConfigureTextBeeHttpClient(IServiceProvider serviceProvider, HttpClient httpClient)
  {
    var timeoutSeconds = Math.Clamp(serviceProvider.GetRequiredService<IOptions<SmsOptions>>().Value.TextBee.TimeoutSeconds, 2, 60);
    httpClient.Timeout = TimeSpan.FromSeconds(timeoutSeconds);
  }

  private static void ConfigureLlmHttpClient(IServiceProvider serviceProvider, HttpClient httpClient)
  {
    var timeoutSeconds = Math.Clamp(serviceProvider.GetRequiredService<IOptions<LlmOptions>>().Value.TimeoutSeconds, 5, 180);
    httpClient.Timeout = TimeSpan.FromSeconds(timeoutSeconds);
  }
}
