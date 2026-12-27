#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using RoadMate.Api.Controllers;
using RoadMate.Api.ErrorHandling;
using RoadMate.Api.Hubs;
using RoadMate.Api.Startup;
using RoadMate.Application.Abstractions.Chatbot;
using RoadMate.Application.Abstractions.Messaging;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Accounts.DTOs.Requests;
using RoadMate.Application.Accounts.Implements;
using RoadMate.Application.Accounts.Interfaces;
using RoadMate.Application.Accounts.Validators;
using RoadMate.Application.Alerts;
using RoadMate.Application.Alerts.DTOs.Requests;
using RoadMate.Application.Alerts.Implements;
using RoadMate.Application.Alerts.Interfaces;
using RoadMate.Application.Alerts.Validators;
using RoadMate.Application.Chatbot;
using RoadMate.Application.Chatbot.DTOs.Requests;
using RoadMate.Application.Chatbot.Interfaces;
using RoadMate.Application.Common;
using RoadMate.Application.Groups.DTOs.Requests;
using RoadMate.Application.Groups.Implements;
using RoadMate.Application.Groups.Interfaces;
using RoadMate.Application.Inventory.DTOs.Requests;
using RoadMate.Application.Inventory.Interfaces;
using RoadMate.Application.Journal;
using RoadMate.Application.Social.DTOs.Requests;
using RoadMate.Application.Social.Interfaces;
using RoadMate.Application.Social.Validators;
using RoadMate.Application.Tracking.DTOs.Requests;
using RoadMate.Application.Tracking.Validators;
using RoadMate.Application.Weather;
using RoadMate.Application.Weather.DTOs.Responses;
using RoadMate.Application.Weather.Implements;
using RoadMate.Application.Weather.Interfaces;
using RoadMate.Domain.Alerts;
using RoadMate.Domain.Chatbot;
using RoadMate.Domain.Common;
using RoadMate.Domain.Groups;
using RoadMate.Domain.Social;
using RoadMate.Domain.Trips;
using RoadMate.Domain.ValueObjects;
using RoadMate.Infrastructure.Background;
using RoadMate.Infrastructure.Chatbot;
using RoadMate.Infrastructure.Notifications;
using RoadMate.Tests.TestKit;

namespace RoadMate.Tests.Application;

public class MediumAndLowFixesTests
{
  [Fact]
  public void M1_GroupChatConnectionRegistry_handles_multitab_presence_disconnect_and_typing_throttles()
  {
    var registry = new GroupChatConnectionRegistry();
    var userId = Guid.NewGuid();
    var groupId = Guid.NewGuid();
    var now = Make.Now;

    // Multi-tab join: only first tab triggers becameOnline
    registry.RegisterConnected("conn-1", userId);
    registry.RegisterConnected("conn-2", userId);
    Assert.True(registry.TryRegisterJoin("conn-1", userId, groupId, out var online1));
    Assert.True(online1);
    Assert.True(registry.TryRegisterJoin("conn-2", userId, groupId, out var online2));
    Assert.False(online2);

    // Leaving tab 1 does not take user offline
    Assert.True(registry.TryUnregisterLeave("conn-1", groupId, out var offline1));
    Assert.False(offline1);

    // Disconnecting tab 2 takes user offline
    var (_, offlineGroups) = registry.RemoveConnection("conn-2");
    Assert.Single(offlineGroups, groupId);

    // Joining on a disconnected connection is rejected (prevents memory leak)
    Assert.False(registry.TryRegisterJoin("conn-2", userId, groupId, out _));

    // Both isTyping=true and isTyping=false are throttled
    Assert.True(registry.TryAcquireTypingSlot("conn-1", userId, groupId, isTyping: true, now, TimeSpan.FromSeconds(1)));
    Assert.False(registry.TryAcquireTypingSlot("conn-1", userId, groupId, isTyping: true, now.AddMilliseconds(200), TimeSpan.FromSeconds(1)));
    Assert.True(registry.TryAcquireTypingSlot("conn-1", userId, groupId, isTyping: false, now.AddMilliseconds(200), TimeSpan.FromSeconds(1)));
    Assert.False(registry.TryAcquireTypingSlot("conn-1", userId, groupId, isTyping: false, now.AddMilliseconds(400), TimeSpan.FromSeconds(1)));

    // Per-user chat message throttle (L7)
    Assert.True(registry.TryAcquireMessageSlot(userId, now, maxMessages: 2, TimeSpan.FromMinutes(1)));
    Assert.True(registry.TryAcquireMessageSlot(userId, now.AddSeconds(1), maxMessages: 2, TimeSpan.FromMinutes(1)));
    Assert.False(registry.TryAcquireMessageSlot(userId, now.AddSeconds(2), maxMessages: 2, TimeSpan.FromMinutes(1)));
    Assert.True(registry.TryAcquireMessageSlot(userId, now.AddMinutes(1).AddSeconds(1), maxMessages: 2, TimeSpan.FromMinutes(1)));
  }

  [Fact]
  public async Task M6_DebugController_rejects_non_development_environment()
  {
    var simService = Substitute.For<IAlertSimulationService>();
    var prodEnv = Substitute.For<IHostEnvironment>();
    prodEnv.EnvironmentName.Returns(Environments.Production);

    var controller = new DebugController(simService, prodEnv)
    {
      ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
    };

    var result = await controller.Simulate(new SimulateAlertRequest(Guid.NewGuid(), "crash", null, null, true), default);
    var objectResult = Assert.IsType<ObjectResult>(result);
    Assert.Equal(StatusCodes.Status404NotFound, objectResult.StatusCode);
    await simService.DidNotReceive().SimulateAsync(Arg.Any<Guid>(), Arg.Any<SimulateAlertRequest>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public void M7_Trip_Start_validates_preexisting_draft_expected_return_time()
  {
    var now = Make.Now;
    var details = new TripDetails("Old Draft", "A", Make.Point(10, 106), "B", Make.Point(11, 107), null, 100, 120, false, false, now.AddHours(-1), null, null, false);
    var trip = Trip.Create(Guid.NewGuid(), details, [], []).ThrowIfFailed().Value;
    trip.Start(now).ShouldFailWith("INVALID_RETURN_TIME");
  }

  [Fact]
  public async Task M8_Alert_PlanRepeat_clears_leases_and_zero_recipients_stops_repeats()
  {
    var world = new World();
    var owner = world.AddUser("Rider");
    var trip = world.AddActiveTrip(owner);
    var alert = Make.Alert(tripId: trip.Id, userId: owner.Id);
    world.Alerts.Add(alert);

    var planner = world.Get<INotificationPlanner>();
    Assert.True(await planner.AllRecipientsAckedAsync(alert, default));

    typeof(Alert).GetProperty(nameof(Alert.LockedBy))!.SetValue(alert, "worker-1");
    typeof(Alert).GetProperty(nameof(Alert.LockedUntil))!.SetValue(alert, world.Clock.Now.AddMinutes(5));
    var decision = alert.PlanRepeat(world.Clock.Now, TimeSpan.FromMinutes(2), 10, areAllContactsAcknowledged: true, tripFinished: false);
    Assert.Equal(RepeatDecision.Stop, decision);
    Assert.Equal(0, alert.RepeatCount);
    Assert.Null(alert.LockedBy);
    Assert.Null(alert.LockedUntil);
  }

  [Fact]
  public async Task M10_GroupStragglerCheckService_resets_straggling_when_member_or_leader_gps_is_stale()
  {
    var world = new World();
    var leader = world.AddUser("Leader", fcm: "fcm-leader");
    var member = world.AddUser("Member", fcm: "fcm-member");
    var group = Make.Group(leader.Id);
    group.Join(member.Id, world.Clock.Now).ThrowIfFailed();
    group.Start(leader.Id, world.Clock.Now).ThrowIfFailed();
    group.ReportMemberLocation(leader.Id, Make.Point(10.77, 106.70), 80, world.Clock.Now);
    group.ReportMemberLocation(member.Id, Make.Point(10.85, 106.70), 80, world.Clock.Now); // > 8km away
    world.Groups.Add(group);

    var checker = world.Get<IGroupStragglerCheckService>();
    await checker.CheckAsync(group.Id, world.Clock.Now, default);
    Assert.NotNull(group.MemberOf(member.Id)!.StragglingSince);

    // Member goes through a tunnel (stale GPS) while leader stays fresh -> StragglingSince must reset
    world.Clock.Advance(TimeSpan.FromSeconds(400));
    group.ReportMemberLocation(leader.Id, Make.Point(10.77, 106.70), 80, world.Clock.Now);
    await checker.CheckAsync(group.Id, world.Clock.Now, default);
    Assert.Null(group.MemberOf(member.Id)!.StragglingSince);
  }

  [Fact]
  public async Task M11_Chat_image_requires_sender_uid_and_join_auto_resolves_pending_request()
  {
    var world = new World();
    var leader = world.AddUser("Leader");
    var rider = world.AddUser("Rider");
    var group = Make.Group(leader.Id);
    world.Groups.Add(group);
    (await world.Get<IPublicGroupService>().UpdateSettingsAsync(leader.Id, group.Id, new UpdateGroupSettingsRequest(Visibility: "public", RequiresApproval: true), default)).ThrowIfFailed();

    var pendingReq = (await world.Get<IGroupJoinRequestService>().SubmitAsync(rider.Id, group.Id, new CreateJoinRequestRequest("Cho mình đi chung"), default)).ThrowIfFailed().Value;
    Assert.Equal("pending", pendingReq.Status);

    // Joining by invite code auto-resolves the pending join request
    (await world.Get<IGroupService>().JoinAsync(rider.Id, new JoinGroupRequest(group.Code), default)).ThrowIfFailed();
    var storedReq = world.JoinRequests.Single(r => r.Id == pendingReq.Id);
    Assert.Equal(JoinRequestStatus.Cancelled, storedReq.Status);

    // Chat image belonging to another UID is rejected
    var foreignPath = $"groups/{group.Id}/chat/{leader.FirebaseUid}/{Guid.NewGuid():N}.jpg";
    (await world.Get<IGroupMessageService>().SendMessageAsync(rider.Id, group.Id, new SendGroupMessageRequest(Type: "image", MediaPath: foreignPath), default))
      .ShouldFailWith("INVALID_MESSAGE_PAYLOAD");
  }

  [Fact]
  public async Task M13_LogSenders_redact_tokens_reject_production_and_dead_fcm_tokens_are_cleared()
  {
    var prodEnv = Substitute.For<IHostEnvironment>();
    prodEnv.EnvironmentName.Returns(Environments.Production);
    var smsProd = new LogSmsSender(NullLogger<LogSmsSender>.Instance, prodEnv);
    var pushProd = new LogPushSender(NullLogger<LogPushSender>.Instance, prodEnv);
    (await smsProd.SendAsync("+84901234567", "SOS https://app/ack/secret-token", default)).ShouldFailWith("SMS_NOT_CONFIGURED");
    (await pushProd.SendAsync("tok", "Title", "Body", null, default)).ShouldFailWith("PUSH_NOT_CONFIGURED");

    // Dead FCM token in outbox delivery marks permanently failed and clears user's token
    var world = new World();
    var owner = world.AddUser("Owner");
    var relative = world.AddUser("Relative", fcm: "dead-fcm-token", phone: "+84909998888");
    var contact = world.AddContact(owner, "0909998888", linkedUser: relative.Id);
    var trip = world.AddActiveTrip(owner);
    var alert = Make.Alert(tripId: trip.Id, userId: owner.Id);
    world.Alerts.Add(alert);
    var delivery = NotificationDelivery.Queue(alert.Id, contact.Id, DeliveryChannel.Push, NotificationKind.Initial, 0, world.Clock.Now);
    delivery.Claim("w1", world.Clock.Now, TimeSpan.FromMinutes(1), 5).ThrowIfFailed();
    world.Deliveries.Add(delivery);

    var invalidTokenChannel = Substitute.For<INotificationChannel>();
    invalidTokenChannel.Channel.Returns(DeliveryChannel.Push);
    invalidTokenChannel.SendAsync(Arg.Any<NotificationMessage>(), Arg.Any<CancellationToken>())
      .Returns(Result.Failure<string>(Error.Validation("PUSH_TOKEN_INVALID", "Unregistered")));

    var svc = new OutboxDeliveryService(
      world.Get<INotificationDeliveryRepository>(),
      world.Get<IAlertDeliveryReconciler>(),
      [invalidTokenChannel],
      world.Get<IDeliveryMessageBuilder>(),
      world.Get<IUnitOfWork>(),
      Options.Create(new AlertOptions()),
      world.Clock);

    await svc.ProcessOneAsync(delivery.Id, default);
    Assert.Equal(DeliveryStatus.Failed, delivery.Status);
    Assert.Null(relative.FcmToken);
  }

  [Fact]
  public async Task M14_and_L5_Gemini_drops_leading_assistant_and_AskAsync_rejects_trip_mismatch()
  {
    string? capturedBody = null;
    var handler = new CaptureHandler(body =>
    {
      capturedBody = body;
      return new HttpResponseMessage(HttpStatusCode.OK)
      {
        Content = new StringContent("""{"candidates":[{"content":{"parts":[{"text":"OK"}]}}]}""", Encoding.UTF8, "application/json")
      };
    });
    var client = new GeminiLlmClient(
      new HttpClient(handler),
      Options.Create(new LlmOptions { ApiKey = "test-key", Model = "gemini-2.5-flash" }),
      NullLogger<GeminiLlmClient>.Instance);

    var request = new LlmCompletionRequest(
      "System",
      [new LlmChatMessage(ChatbotMessageRole.Assistant, "orphan reply"), new LlmChatMessage(ChatbotMessageRole.User, "hello")],
      null, null, null);
    (await client.CompleteAsync(request, default)).ThrowIfFailed();
    Assert.NotNull(capturedBody);
    Assert.DoesNotContain("orphan reply", capturedBody);

    // AskAsync with SessionId and mismatched TripId returns SESSION_TRIP_MISMATCH
    var world = new World();
    var user = world.AddUser("Rider");
    var trip1 = world.AddActiveTrip(user);
    var trip2 = Make.DraftTrip(user.Id);
    world.Trips.Add(trip2);
    var chatbot = world.Get<IChatbotService>();
    var firstReply = (await chatbot.AskAsync(user.Id, new AskChatbotRequest("Hi", TripId: trip1.Id), default)).ThrowIfFailed().Value;
    (await chatbot.AskAsync(user.Id, new AskChatbotRequest("Follow-up", TripId: trip2.Id, SessionId: firstReply.Session.Id), default))
      .ShouldFailWith("SESSION_TRIP_MISMATCH");
  }

  [Fact]
  public async Task M15_Inventory_accepts_blank_scope_and_restricts_shared_create_assignment_to_leader()
  {
    var world = new World();
    var leader = world.AddUser("Leader");
    var member = world.AddUser("Member");
    var group = Make.Group(leader.Id);
    group.Join(member.Id, world.Clock.Now).ThrowIfFailed();
    world.Groups.Add(group);
    var trip = world.AddActiveTrip(leader);

    var inv = world.Get<IInventoryService>();
    // Blank whitespace top-level scope defaults to personal instead of failing
    var bulkResult = (await inv.BulkAddTripItemsAsync(leader.Id, trip.Id, new BulkAddInventoryItemsRequest(
      [new BulkAddInventoryItemEntryRequest("other", "Nước suối", 2)], Scope: "   "), default)).ThrowIfFailed().Value;
    Assert.Equal(1, bulkResult.AddedCount);

    // Non-leader cannot assign a shared item on create
    (await inv.AddSharedItemAsync(member.Id, group.Id, new CreateSharedInventoryItemRequest("bike_tools", "Bơm tay", AssignedToUserId: leader.Id), default))
      .ShouldFailWith("INVENTORY_FORBIDDEN");
  }

  [Fact]
  public async Task M16_Profile_blocks_javascript_avatar_and_AuthService_reports_email_conflict()
  {
    var validator = new UpdateProfileRequestValidator();
    var badAvatar = validator.Validate(new UpdateProfileRequest(null, "javascript:alert(1)", null, null, null, null, null, null, null, null, null));
    Assert.False(badAvatar.IsValid);
    Assert.Contains(badAvatar.Errors, e => e.ErrorCode == "INVALID_AVATAR_URL");

    var users = Substitute.For<IUserRepository>();
    users.GetByFirebaseUidAsync("uid-new", Arg.Any<CancellationToken>()).Returns((RoadMate.Domain.Users.User?)null);
    var contacts = Substitute.For<IEmergencyContactRepository>();
    var uow = Substitute.For<IUnitOfWork>();
    uow.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(Task.FromException<int>(new UniqueViolationException("email_unique", new Exception())));

    var authService = new AuthService(
      new FakeStorage(),
      users,
      contacts,
      uow,
      Substitute.For<RoadMate.Application.Abstractions.Identity.IAdminClaimsSync>(),
      Substitute.For<RoadMate.Application.Abstractions.Caching.IAppCache>(),
      new TestClock(),
      Microsoft.Extensions.Options.Options.Create(new RoadMate.Application.Accounts.AdminBootstrapOptions()));
    (await authService.SyncAsync(new TokenIdentity("uid-new", "dup@example.com", "Dup", null), new SyncRequest(null, null), default))
      .ShouldFailWith("EMAIL_ALREADY_IN_USE");
  }

  [Fact]
  public async Task M17_WeatherWatch_skips_passed_waypoints_and_acquires_cooldown_only_after_sent_push()
  {
    var world = new World();
    var owner = world.AddUser("Rider", fcm: "tok");
    // Origin (10.0, 106.0) -> WP1 (10.1, 106.0) -> Dest (10.5, 106.0); rider is at (10.2, 106.0) (past WP1!)
    var details = new TripDetails("Route", "Origin", Make.Point(10.0, 106.0), "Dest", Make.Point(10.5, 106.0), null, 55, 60, false, false, null, null, null, false);
    var trip = Trip.Create(owner.Id, details, [new WaypointSpec("PassedWP", Make.Point(10.1, 106.0), null)], []).ThrowIfFailed().Value;
    trip.Start(world.Clock.Now).ThrowIfFailed();
    trip.ApplyLivePosition(Make.Point(10.2, 106.0), 40, 80, true, world.Clock.Now, world.Clock.Now);
    world.Trips.Add(trip);

    var queriedCoords = new List<(double Lat, double Lng)>();
    var weatherSvc = Substitute.For<IWeatherService>();
    weatherSvc.GetForecastAsync(Arg.Any<double>(), Arg.Any<double>(), Arg.Any<CancellationToken>())
      .Returns(call =>
      {
        var lat = call.ArgAt<double>(0);
        var lng = call.ArgAt<double>(1);
        queriedCoords.Add((lat, lng));
        var nowUtc = world.Clock.Now.UtcDateTime;
        return Result.Success(new WeatherForecast(
          new WeatherNowResponse(nowUtc, 28, 25, 95, "Giông", 10, 60),
          [new WeatherHourResponse(nowUtc.AddHours(1), 28, 25, 95, "Giông", 60)]));
      });

    var pushFail = Substitute.For<IPushNotifier>();
    pushFail.NotifyUsersAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<PushContent>(), Arg.Any<CancellationToken>()).Returns(0);

    var cooldown = new MemoryCooldown(world.Clock);
    var watch = new WeatherWatchService(
      world.Get<ITripRepository>(),
      weatherSvc,
      pushFail,
      world.Get<IDistributedLock>(),
      cooldown,
      Options.Create(new WeatherOptions { WatchLookaheadKm = 60, WatchArrivedMeters = 1000 }),
      world.Clock,
      NullLogger<WeatherWatchService>.Instance);

    await watch.RunOnceAsync(default);
    // Only Dest (10.5) should be queried; PassedWP (10.1) is behind rider!
    Assert.Single(queriedCoords);
    Assert.Equal(10.5, queriedCoords[0].Lat, 3);
    // Because push returned 0, cooldown must NOT be acquired
    Assert.False(await cooldown.IsActiveAsync($"wx-warn:{trip.Id}:10.5:106.0"));

    // MediaPaths rejects trailing newline and non-media extension
    var uid = "user-1";
    var validPhoto = $"users/{uid}/trips/{trip.Id}/{Guid.NewGuid():N}.jpg";
    Assert.True(MediaPaths.IsOwnedBy(validPhoto, uid, trip.Id));
    Assert.True(MediaPaths.IsOwnedPhotoBy(validPhoto, uid, trip.Id));
    Assert.False(MediaPaths.IsOwnedBy(validPhoto + "\n", uid, trip.Id));
    Assert.False(MediaPaths.IsOwnedBy($"users/{uid}/trips/{trip.Id}/{Guid.NewGuid():N}.exe", uid, trip.Id));
    Assert.False(MediaPaths.IsOwnedPhotoBy($"users/{uid}/trips/{trip.Id}/{Guid.NewGuid():N}.mp4", uid, trip.Id));
  }

  [Fact]
  public async Task M18_ScopedExecutor_throws_on_cancelled_token()
  {
    var services = new ServiceCollection().BuildServiceProvider();
    var executor = new ScopedExecutor(services.GetRequiredService<IServiceScopeFactory>());
    using var cts = new CancellationTokenSource();
    cts.Cancel();
    await Assert.ThrowsAsync<OperationCanceledException>(() => executor.RunAsync<IServiceProvider>(_ => Task.CompletedTask, cts.Token));
  }

  [Fact]
  public void L2_and_L3_Geo_antipodal_TripStatistics_and_numeric_validators_handle_edge_cases()
  {
    // Antipodal points must not return NaN
    var antipodal = Geo.HaversineMeters(0, 0, 0, 180);
    Assert.True(double.IsFinite(antipodal) && antipodal > 20_000_000);

    // TripStatistics: segment speed included in MaxSpeed & gap resets stop accumulator
    var t0 = Make.Now;
    var stats = TripStatistics.Compute([
      new TripPointSample(10.0, 106.0, null, null, null, t0),
      new TripPointSample(10.0089932, 106.0, null, null, null, t0.AddSeconds(60)), // ~60 km/h
      new TripPointSample(10.0089932, 106.0, 0, null, null, t0.AddSeconds(140)),   // 80s rest (< 120s)
      new TripPointSample(10.0089932, 106.0, 0, null, null, t0.AddSeconds(900)),   // >600s gap resets stop
      new TripPointSample(10.0089932, 106.0, 0, null, null, t0.AddSeconds(980))    // 80s rest (< 120s)
    ], 0);
    Assert.True(stats.MaxSpeed >= 59);
    Assert.Equal(0, stats.StopCount);

    // L3: BatteryLevel, future RecordedAt, WeatherParser overflow
    Assert.False(new CreateAlertRequestValidator().Validate(new CreateAlertRequest("c1", "sos", 10, 106, 150)).IsValid);
    var clock = new TestClock();
    Assert.False(new AddPointsRequestValidator(clock).Validate(new AddPointsRequest([new PointRequest(10, 106, 20, 10, 50, clock.Now.UtcDateTime.AddHours(1))])).IsValid);

    using var doc = JsonDocument.Parse("""{"current":{"time":1e30,"temperature_2m":25},"hourly":{"time":[1e30],"temperature_2m":[25]}}""");
    var parsed = WeatherParser.Parse(doc.RootElement, clock.Now.UtcDateTime);
    Assert.True(parsed.IsSuccess);
  }

  [Fact]
  public async Task L5_and_L7_Unpublished_trip_blocks_social_interactions_and_GlobalExceptionHandler_preserves_413()
  {
    var world = new World();
    var owner = world.AddUser("Owner");
    var draftTrip = Make.DraftTrip(owner.Id);
    world.Trips.Add(draftTrip);

    (await world.Get<ITripInteractionService>().LikeAsync(owner.Id, draftTrip.Id, default)).ShouldFailWith("TRIP_NOT_VISIBLE");
    (await world.Get<ITripCommentService>().AddCommentAsync(owner.Id, draftTrip.Id, new CreateTripCommentRequest("Hi"), default)).ShouldFailWith("TRIP_NOT_VISIBLE");
    (await world.Get<ITripCloneService>().CloneAsync(owner.Id, draftTrip.Id, null, default)).ShouldFailWith("TRIP_NOT_VISIBLE");

    // UpdateTripVisibilityRequestValidator dynamically forwards TripTags.Normalize errors
    var visValidator = new UpdateTripVisibilityRequestValidator();
    var tooLongTags = visValidator.Validate(new UpdateTripVisibilityRequest("public", Tags: [new string('a', TripTags.MaxTagsCsvLength + 1)]));
    Assert.False(tooLongTags.IsValid);
    Assert.Contains(tooLongTags.Errors, e => e.ErrorCode == TripSocialErrors.TagsTooLong.Code);

    // GlobalExceptionHandler preserves 413 status code
    var env = Substitute.For<IHostEnvironment>();
    env.EnvironmentName.Returns(Environments.Production);
    var handler = new GlobalExceptionHandler(NullLogger<GlobalExceptionHandler>.Instance, env);
    var httpContext = new DefaultHttpContext();
    httpContext.Response.Body = new MemoryStream();
    var handled = await handler.TryHandleAsync(httpContext, new BadHttpRequestException("Too large", StatusCodes.Status413PayloadTooLarge), default);
    Assert.True(handled);
    Assert.Equal(StatusCodes.Status413PayloadTooLarge, httpContext.Response.StatusCode);

    // CORS wildcard guard (L7)
    var config = new ConfigurationBuilder()
      .AddInMemoryCollection(new Dictionary<string, string?> { ["Cors:AllowedOrigins:0"] = "*" })
      .Build();
    var services = new ServiceCollection();
    Assert.Throws<InvalidOperationException>(() => services.AddWebApi(config, env));
  }

  private sealed class CaptureHandler(Func<string, HttpResponseMessage> respond) : HttpMessageHandler
  {
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
      var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
      return respond(body);
    }
  }
}
