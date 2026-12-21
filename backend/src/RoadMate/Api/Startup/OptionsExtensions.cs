using RoadMate.Application.Abstractions.Caching;
using RoadMate.Application.Abstractions.Storage;
using RoadMate.Application.Accounts;
using RoadMate.Application.Alerts;
using RoadMate.Application.Chatbot;
using RoadMate.Application.Groups;
using RoadMate.Application.Maps;
using RoadMate.Application.Monitoring;
using RoadMate.Application.Tracking;
using RoadMate.Application.Weather;
using RoadMate.Infrastructure.Maps;
using RoadMate.Infrastructure.Notifications;
using RoadMate.Infrastructure.Firebase;
using RoadMate.Api.Logging;

namespace RoadMate.Api.Startup;

public static class OptionsExtensions
{
  /// <summary>Đăng ký mọi *Options và section cấu hình tương ứng trong appsettings.</summary>
  public static IServiceCollection AddAppOptions(this IServiceCollection services, IConfiguration configuration) => services
    .Configure<AlertOptions>(configuration.GetSection("Alert"))
    .Configure<TrackingOptions>(configuration.GetSection("Tracking"))
    .Configure<GoongOptions>(configuration.GetSection("Goong"))
    .Configure<MapOptions>(configuration.GetSection("Goong"))
    .Configure<SmsOptions>(configuration.GetSection("Sms"))
    .Configure<DebugOptions>(configuration.GetSection("Debug"))
    .Configure<SafetyOptions>(configuration.GetSection("Safety"))
    .Configure<GroupOptions>(configuration.GetSection("Groups"))
    .Configure<WeatherOptions>(configuration.GetSection("Weather"))
    .Configure<StorageOptions>(configuration.GetSection("Storage"))
    .Configure<FirebaseOptions>(configuration.GetSection("Firebase"))
    .Configure<LlmOptions>(configuration.GetSection("Llm"))
    .Configure<CacheOptions>(configuration.GetSection(CacheOptions.Section))
    .Configure<ObservabilityOptions>(configuration.GetSection(ObservabilityOptions.Section))
    .Configure<AdminBootstrapOptions>(configuration.GetSection(AdminBootstrapOptions.Section));
}
