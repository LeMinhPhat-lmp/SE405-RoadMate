using FluentValidation;
using Microsoft.Extensions.Options;
using RoadMate.Application.Abstractions.Messaging;
using RoadMate.Application.Accounts.Implements;
using RoadMate.Application.Accounts.Interfaces;
using RoadMate.Application.Admin.Implements;
using RoadMate.Application.Admin.Interfaces;
using RoadMate.Application.Alerts;
using RoadMate.Application.Alerts.Implements;
using RoadMate.Application.Alerts.Interfaces;
using RoadMate.Application.Chatbot.Implements;
using RoadMate.Application.Chatbot.Interfaces;
using RoadMate.Application.Contacts.Implements;
using RoadMate.Application.Contacts.Interfaces;
using RoadMate.Application.Groups.Implements;
using RoadMate.Application.Groups.Interfaces;
using RoadMate.Application.Handlers;
using RoadMate.Application.Inventory.Implements;
using RoadMate.Application.Inventory.Interfaces;
using RoadMate.Application.Journal.Implements;
using RoadMate.Application.Journal.Interfaces;
using RoadMate.Application.Maps.Implements;
using RoadMate.Application.Maps.Interfaces;
using RoadMate.Application.Monitoring.Implements;
using RoadMate.Application.Monitoring.Interfaces;
using RoadMate.Application.Notifications;
using RoadMate.Application.Social.Implements;
using RoadMate.Application.Social.Interfaces;
using RoadMate.Application.Tracking.Implements;
using RoadMate.Application.Tracking.Interfaces;
using RoadMate.Application.Trips.Implements;
using RoadMate.Application.Trips.Interfaces;
using RoadMate.Application.Weather.Implements;
using RoadMate.Application.Weather.Interfaces;
using RoadMate.Domain.Alerts;
using RoadMate.Domain.Events;

namespace RoadMate.Application;

/// <summary>Registers every Application service. Infrastructure supplies the ports; Api supplies options binding and the composition root.</summary>
public static class DependencyInjection
{
  public static IServiceCollection AddApplication(this IServiceCollection services)
  {
    // Domain policies (OCP: one class per alert type) and timing derived from options
    foreach (var alertTypePolicy in AlertPolicyResolver.DefaultPolicies()) services.AddSingleton(typeof(IAlertTypePolicy), alertTypePolicy);
    services.AddSingleton<IAlertPolicyResolver, AlertPolicyResolver>();
    services.AddSingleton(serviceProvider => serviceProvider.GetRequiredService<IOptions<AlertOptions>>().Value.Timing);

    // FluentValidation request validators (scoped so validators may depend on scoped abstractions)
    services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly, ServiceLifetime.Scoped);

    // Services (scoped: one DbContext per request)
    services.AddScoped<IAuthService, AuthService>();
    services.AddScoped<IUserProfileService, UserProfileService>();
    services.AddScoped<IAdminDashboardService, AdminDashboardService>();
    services.AddScoped<IAdminUserService, AdminUserService>();
    services.AddScoped<IAdminModerationService, AdminModerationService>();
    services.AddScoped<IAdminAlertService, AdminAlertService>();
    services.AddScoped<IAdminAuditLogService, AdminAuditLogService>();
    services.AddScoped<IChatbotSessionService, ChatbotSessionService>();
    services.AddScoped<IChatbotContextBuilder, ChatbotContextBuilder>();
    services.AddScoped<IChatbotService, ChatbotService>();
    services.AddScoped<IEmergencyContactService, EmergencyContactService>();
    services.AddScoped<IContactTestService, ContactTestService>();
    services.AddScoped<ITripService, TripService>();
    services.AddScoped<ITripLifecycleService, TripLifecycleService>();
    services.AddScoped<ITripRouteService, TripRouteService>();
    services.AddScoped<ITripAccessPolicy, TripAccessPolicy>();
    services.AddScoped<ITripVisibilityService, TripVisibilityService>();
    services.AddScoped<ITripFeedService, TripFeedService>();
    services.AddScoped<ITripInteractionService, TripInteractionService>();
    services.AddScoped<ITripCommentService, TripCommentService>();
    services.AddScoped<ITripCloneService, TripCloneService>();
    services.AddScoped<ITelemetryService, TelemetryService>();
    services.AddScoped<ITrackingLinkService, TrackingLinkService>();
    services.AddScoped<IPublicTrackingService, PublicTrackingService>();
    services.AddScoped<ISimulationGate, SimulationGate>();
    services.AddScoped<INotificationPlanner, NotificationPlanner>();
    services.AddScoped<IAlertRaiser, AlertRaiser>();
    services.AddScoped<IAlertService, AlertService>();
    services.AddScoped<IAlertLifecycleService, AlertLifecycleService>();
    services.AddScoped<IAlertSimulationService, AlertSimulationService>();
    services.AddScoped<IAlertAckService, AlertAckService>();
    services.AddScoped<IDeliveryMessageBuilder, DeliveryMessageBuilder>();
    services.AddScoped<IAlertDeliveryReconciler, AlertDeliveryReconciler>();
    services.AddScoped<IOutboxDeliveryService, OutboxDeliveryService>();
    services.AddScoped<IOutboxProcessor, OutboxProcessor>();
    services.AddScoped<IAlertRepeatProcessor, AlertRepeatProcessor>();
    services.AddScoped<IAlertRepeatService, AlertRepeatService>();
    services.AddScoped<ITripMonitorService, TripMonitorService>();
    services.AddScoped<ITripCheckService, TripCheckService>();
    services.AddScoped<IGroupService, GroupService>();
    services.AddScoped<IGroupAccessService, GroupAccessService>();
    services.AddScoped<IGroupChatMediaService, GroupChatMediaService>();
    services.AddScoped<IGroupCoverMediaService, GroupCoverMediaService>();
    services.AddScoped<IGroupSettingsService, GroupSettingsService>();
    services.AddScoped<IPublicGroupService, PublicGroupService>();
    services.AddScoped<IGroupJoinRequestService, GroupJoinRequestService>();
    services.AddScoped<IGroupMessageDispatcher, GroupMessageDispatcher>();
    services.AddScoped<IGroupMessageQueryService, GroupMessageQueryService>();
    services.AddScoped<IGroupMessageService, GroupMessageService>();
    services.AddScoped<IGroupStragglerCheckService, GroupStragglerCheckService>();
    services.AddScoped<IGroupMonitorService, GroupMonitorService>();
    services.AddScoped<IJournalService, JournalService>();
    services.AddScoped<IInventoryService, InventoryService>();
    services.AddScoped<IInventoryTemplateService, InventoryTemplateService>();
    services.AddScoped<IMemoryService, MemoryService>();
    services.AddScoped<IMediaService, MediaService>();
    services.AddScoped<IMediaReferenceChecker, MediaReferenceChecker>();
    services.AddScoped<IRoutingService, RoutingService>();
    services.AddScoped<IPlaceService, PlaceService>();
    services.AddScoped<IGeocodingService, GeocodingService>();
    services.AddScoped<IWeatherService, WeatherService>();
    services.AddScoped<IWeatherWatchService, WeatherWatchService>();
    services.AddScoped<IPushNotifier, PushNotifier>();

    // Domain-event handlers (in-transaction EF state mutations, pre-commit)
    services.AddScoped<IDomainEventHandler<AlertRaised>, AlertRaisedMarksTripLostSignal>();
    services.AddScoped<IDomainEventHandler<AlertClosed>, AlertClosedPlansSafeNotice>();
    services.AddScoped<IDomainEventHandler<AlertClosed>, AlertClosedClearsLostSignal>();
    services.AddScoped<IDomainEventHandler<TripFinished>, TripFinishedClosesAlerts>();
    services.AddScoped<IDomainEventHandler<ExpectedReturnExtended>, ExpectedReturnExtendedClosesLateReturn>();
    services.AddScoped<IDomainEventHandler<LocationReported>, LocationReportedClosesLostSignal>();
    services.AddScoped<IDomainEventHandler<MemberRemovedFromGroup>, MemberRemovedDetachesTrips>();
    services.AddScoped<IDomainEventHandler<MemberRemovedFromGroup>, MemberRemovedUnassignsInventory>();
    services.AddScoped<IDomainEventHandler<MemberJoinedGroup>, MemberJoinedResolvesPendingJoinRequests>();

    // Post-commit domain-event handlers (external side effects & raw SQL after commit succeeds)
    services.AddScoped<IPostCommitDomainEventHandler<LocationReported>, LocationReportedUpdatesGroupMember>();
    services.AddScoped<IPostCommitDomainEventHandler<MemberRemovedFromGroup>, MemberRemovedLeavesGroupChat>();
    services.AddScoped<IPostCommitDomainEventHandler<SharedInventoryUnassigned>, SharedInventoryUnassignedNotifiesLeader>();
    return services;
  }
}
