#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using RoadMate.Application.Abstractions.Identity;
using RoadMate.Application.Abstractions.Messaging;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Abstractions.Storage;
using RoadMate.Application.Alerts;
using RoadMate.Application.Alerts.DTOs.Requests;
using RoadMate.Application.Alerts.Implements;
using RoadMate.Application.Alerts.Interfaces;
using RoadMate.Application.Common;
using RoadMate.Application.Groups;
using RoadMate.Application.Groups.DTOs.Requests;
using RoadMate.Application.Groups.Implements;
using RoadMate.Application.Groups.Interfaces;
using RoadMate.Application.Inventory.DTOs.Requests;
using RoadMate.Application.Inventory.Interfaces;
using RoadMate.Application.Tracking.DTOs.Requests;
using RoadMate.Application.Tracking.Interfaces;
using RoadMate.Domain.Abstractions;
using RoadMate.Domain.Alerts;
using RoadMate.Domain.Common;
using RoadMate.Domain.Events;
using RoadMate.Domain.Groups;
using RoadMate.Domain.ValueObjects;
using RoadMate.Infrastructure.Persistence;
using RoadMate.Infrastructure.Persistence.Repositories;
using RoadMate.Infrastructure.Storage;
using RoadMate.Tests.TestKit;

namespace RoadMate.Tests.Application;

public class CriticalFixesTests
{
  // ---- C1: Group.CoverMediaPath validation, upload endpoint & GCS defense-in-depth ----

  [Fact]
  public void C1_GroupMediaPaths_and_GcsMediaStorage_reject_idor_and_traversal_paths()
  {
    var groupId = Guid.NewGuid();
    var otherGroupId = Guid.NewGuid();
    var validJpg = GroupMediaPaths.BuildCoverPath(groupId, ".jpg");
    var validPng = GroupMediaPaths.BuildCoverPath(groupId, ".png");
    var validWebp = GroupMediaPaths.BuildCoverPath(groupId, ".webp");

    Assert.True(GroupMediaPaths.IsValidCoverPath(groupId, validJpg));
    Assert.True(GroupMediaPaths.IsValidCoverPath(groupId, validPng));
    Assert.True(GroupMediaPaths.IsValidCoverPath(groupId, validWebp));

    var maliciousPaths = new[]
    {
      $"users/victim-uid/trips/{Guid.NewGuid()}/{Guid.NewGuid():N}.jpg",
      $"groups/{otherGroupId}/cover/{Guid.NewGuid():N}.jpg",
      $"groups/{groupId}/chat/victim-uid/{Guid.NewGuid():N}.jpg",
      $"groups/{groupId}/cover/../../secret.jpg",
      $"groups/{groupId}/cover\\{Guid.NewGuid():N}.jpg",
      $"{validJpg}\n",
      $"groups/{groupId}/cover/{Guid.NewGuid():N}.html",
      "groups/cover.jpg",
      ""
    };

    foreach (var badPath in maliciousPaths)
    {
      Assert.False(GroupMediaPaths.IsValidCoverPath(groupId, badPath), $"Expected invalid cover path: {badPath}");
    }

    Assert.True(GcsMediaStorage.IsValidObjectPath(validJpg));
    Assert.True(GcsMediaStorage.IsValidObjectPath($"users/uid1/trips/{Guid.NewGuid()}/{Guid.NewGuid():N}.jpg"));
    Assert.False(GcsMediaStorage.IsValidObjectPath(""));
    Assert.False(GcsMediaStorage.IsValidObjectPath("/users/a/b.jpg"));
    Assert.False(GcsMediaStorage.IsValidObjectPath("users/a/../b.jpg"));
    Assert.False(GcsMediaStorage.IsValidObjectPath("users/a//b.jpg"));
    Assert.False(GcsMediaStorage.IsValidObjectPath("users/a\\b.jpg"));
    Assert.False(GcsMediaStorage.IsValidObjectPath("users/a/b.jpg\n"));
    Assert.False(GcsMediaStorage.IsValidObjectPath("secrets/firebase.json"));
  }

  [Fact]
  public async Task C1_GroupCoverMedia_and_UpdateSettings_block_foreign_paths_and_verify_uploads()
  {
    var world = new World();
    var leader = world.AddUser("Leader");
    var member = world.AddUser("Member");
    var outsider = world.AddUser("Outsider");

    var group = Make.Group(leader.Id, "Nhóm Phượt");
    group.Join(member.Id, world.Clock.Now).ThrowIfFailed();
    world.Groups.Add(group);

    var coverService = world.Get<IGroupCoverMediaService>();
    var publicGroupService = world.Get<IPublicGroupService>();

    // Only leader can request cover upload URL
    (await coverService.CreateUploadUrlAsync(outsider.Id, group.Id, new GroupCoverUploadUrlRequest("image/jpeg", 1024), default))
      .ShouldFailWith("GROUP_NOT_FOUND");
    (await coverService.CreateUploadUrlAsync(member.Id, group.Id, new GroupCoverUploadUrlRequest("image/jpeg", 1024), default))
      .ShouldFailWith("NOT_GROUP_LEADER");
    (await coverService.CreateUploadUrlAsync(leader.Id, group.Id, new GroupCoverUploadUrlRequest("video/mp4", 1024), default))
      .ShouldFailWith("UNSUPPORTED_CONTENT_TYPE");

    var upload = (await coverService.CreateUploadUrlAsync(leader.Id, group.Id, new GroupCoverUploadUrlRequest("image/jpeg", 2048), default))
      .ThrowIfFailed().Value;
    Assert.True(GroupMediaPaths.IsValidCoverPath(group.Id, upload.MediaPath));

    // Victim path rejected by UpdateSettingsAsync
    var victimTripPath = $"users/{outsider.FirebaseUid}/trips/{Guid.NewGuid()}/{Guid.NewGuid():N}.jpg";
    (await publicGroupService.UpdateSettingsAsync(leader.Id, group.Id, new UpdateGroupSettingsRequest(CoverMediaPath: victimTripPath), default))
      .ShouldFailWith("INVALID_MEDIA_PATH");

    // VerifyOnCreate rejects missing object or wrong content-type
    world.Storage.Existing = null;
    (await publicGroupService.UpdateSettingsAsync(leader.Id, group.Id, new UpdateGroupSettingsRequest(CoverMediaPath: upload.MediaPath), default))
      .ShouldFailWith("MEDIA_NOT_UPLOADED");

    world.Storage.Existing = new StoredObject(1024, "video/mp4");
    (await publicGroupService.UpdateSettingsAsync(leader.Id, group.Id, new UpdateGroupSettingsRequest(CoverMediaPath: upload.MediaPath), default))
      .ShouldFailWith("UNSUPPORTED_CONTENT_TYPE");

    // Valid uploaded image succeeds and resolves a signed download URL
    world.Storage.Existing = new StoredObject(2048, "image/jpeg");
    var updated = (await publicGroupService.UpdateSettingsAsync(
      leader.Id,
      group.Id,
      new UpdateGroupSettingsRequest(Visibility: "public", CoverMediaPath: upload.MediaPath),
      default)).ThrowIfFailed().Value;
    Assert.Equal(upload.MediaPath, updated.CoverMediaPath);

    var detail = (await publicGroupService.GetPublicDetailAsync(outsider.Id, group.Id, default)).ThrowIfFailed().Value;
    Assert.Equal("https://storage.test/dl/" + upload.MediaPath, detail.CoverMediaUrl);
  }

  // ---- C3 & C4: Outbox isolation, poison-pill cap & GroupMonitor isolation ----

  [Fact]
  public async Task C3_Outbox_unhandled_exception_on_first_delivery_does_not_poison_remaining_batch()
  {
    var world = new World();
    var owner = world.AddUser("An");
    var c1 = world.AddContact(owner, "0912345611");
    var c2 = world.AddContact(owner, "0912345612");
    var trip = world.AddActiveTrip(owner, c1, c2);
    (await world.Get<IAlertService>().CreateAsync(owner.Id, trip.Id, new CreateAlertRequest("c3-batch", "crash", 10.7, 106.7, 80), default))
      .ThrowIfFailed();

    var throwingChannel = new ThrowingOnFirstCallChannel(DeliveryChannel.Sms);
    var services = new ServiceCollection();
    services.AddLogging();
    services.AddSingleton<TimeProvider>(world.Clock);
    services.AddSingleton(Options.Create(new AlertOptions { DeliveryMaxAttempts = 4 }));
    services.AddSingleton<INotificationChannel>(throwingChannel);
    services.AddScoped<INotificationDeliveryRepository>(_ => world.Get<INotificationDeliveryRepository>());
    services.AddScoped<IAlertDeliveryReconciler>(_ => world.Get<IAlertDeliveryReconciler>());
    services.AddScoped<IDeliveryMessageBuilder>(_ => world.Get<IDeliveryMessageBuilder>());
    services.AddScoped<IUnitOfWork>(_ => world.Get<IUnitOfWork>());
    services.AddScoped<IOutboxDeliveryService, OutboxDeliveryService>();
    services.AddScoped<IOutboxProcessor, OutboxProcessor>();
    services.AddSingleton<IIsolatedExecutor>(sp => new ScopeBasedExecutor(sp));

    await using var provider = services.BuildServiceProvider();
    using var scope = provider.CreateScope();
    var processor = scope.ServiceProvider.GetRequiredService<IOutboxProcessor>();

    var claimed = await processor.ProcessBatchAsync("w1", default);
    Assert.Equal(2, claimed);

    // Delivery #1 threw an unhandled exception -> marked Queued with backoff (not stuck Processing)
    var first = world.Deliveries[0];
    Assert.Equal(DeliveryStatus.Queued, first.Status);
    Assert.Equal(1, first.Attempts);
    Assert.Null(first.LockedBy);
    Assert.Contains("HTML 502", first.Error);

    // Delivery #2 in the same batch STILL succeeded and persisted Sent!
    var second = world.Deliveries[1];
    Assert.Equal(DeliveryStatus.Sent, second.Status);
    Assert.Single(throwingChannel.Sent);
  }

  [Fact]
  public async Task C4_Poison_pill_delivery_transitions_to_failed_at_max_attempts_and_stops_reclaiming()
  {
    var world = new World(o => o.DeliveryMaxAttempts = 3);
    var owner = world.AddUser("An");
    var contact = world.AddContact(owner, "0912345611");
    var trip = world.AddActiveTrip(owner, contact);
    (await world.Get<IAlertService>().CreateAsync(owner.Id, trip.Id, new CreateAlertRequest("c4-poison", "crash", 10.7, 106.7, 80), default))
      .ThrowIfFailed();

    var alwaysThrow = new AlwaysThrowingChannel(DeliveryChannel.Sms);
    var services = new ServiceCollection();
    services.AddLogging();
    services.AddSingleton<TimeProvider>(world.Clock);
    services.AddSingleton(Options.Create(new AlertOptions { DeliveryMaxAttempts = 3 }));
    services.AddSingleton<INotificationChannel>(alwaysThrow);
    services.AddScoped<INotificationDeliveryRepository>(_ => world.Get<INotificationDeliveryRepository>());
    services.AddScoped<IAlertDeliveryReconciler>(_ => world.Get<IAlertDeliveryReconciler>());
    services.AddScoped<IDeliveryMessageBuilder>(_ => world.Get<IDeliveryMessageBuilder>());
    services.AddScoped<IUnitOfWork>(_ => world.Get<IUnitOfWork>());
    services.AddScoped<IOutboxDeliveryService, OutboxDeliveryService>();
    services.AddScoped<IOutboxProcessor, OutboxProcessor>();
    services.AddSingleton<IIsolatedExecutor>(sp => new ScopeBasedExecutor(sp));

    await using var provider = services.BuildServiceProvider();
    using var scope = provider.CreateScope();
    var processor = scope.ServiceProvider.GetRequiredService<IOutboxProcessor>();

    // Attempts 1, 2, 3
    for (var attempt = 1; attempt <= 3; attempt++)
    {
      Assert.Equal(1, await processor.ProcessBatchAsync("w1", default));
      world.Clock.Advance(TimeSpan.FromMinutes(2));
    }

    var delivery = Assert.Single(world.Deliveries);
    Assert.Equal(DeliveryStatus.Failed, delivery.Status);
    Assert.Equal(3, delivery.Attempts);

    // Must NEVER be re-claimed again
    world.Clock.Advance(TimeSpan.FromHours(1));
    Assert.Equal(0, await processor.ProcessBatchAsync("w1", default));
  }

  [Fact]
  public async Task C4_Expired_processing_row_at_max_attempts_is_swept_to_failed_without_reclaim()
  {
    var world = new World(o => o.DeliveryMaxAttempts = 2);
    var owner = world.AddUser("An");
    var contact = world.AddContact(owner, "0912345611");
    var trip = world.AddActiveTrip(owner, contact);
    (await world.Get<IAlertService>().CreateAsync(owner.Id, trip.Id, new CreateAlertRequest("c4-crash", "crash", 10.7, 106.7, 80), default))
      .ThrowIfFailed();

    // Simulate hard worker crashes leaving row in Processing at Attempts == MaxAttempts (2)
    var delivery = Assert.Single(world.Deliveries);
    delivery.Claim("dead-1", world.Clock.Now, TimeSpan.FromSeconds(60)).ThrowIfFailed();
    world.Clock.Advance(TimeSpan.FromSeconds(61));
    delivery.Claim("dead-2", world.Clock.Now, TimeSpan.FromSeconds(60)).ThrowIfFailed();
    world.Clock.Advance(TimeSpan.FromSeconds(61));

    Assert.Equal(0, await world.Get<IOutboxProcessor>().ProcessBatchAsync("w-live", default));
    Assert.Equal(DeliveryStatus.Failed, delivery.Status);
    Assert.Null(delivery.LockedBy);
    Assert.Null(delivery.LockedUntil);
    Assert.Equal(2, delivery.Attempts);
  }

  [Fact]
  public async Task C3_GroupMonitor_isolates_failing_group_so_subsequent_groups_still_persist()
  {
    var world = new World();
    var leader1 = world.AddUser("Leader 1");
    var member1 = world.AddUser("Member 1");
    var leader2 = world.AddUser("Leader 2");
    var member2 = world.AddUser("Member 2");

    var group1 = Make.Group(leader1.Id, "Group 1");
    group1.Join(member1.Id, world.Clock.Now).ThrowIfFailed();
    group1.Start(leader1.Id, world.Clock.Now).ThrowIfFailed();

    var group2 = Make.Group(leader2.Id, "Group 2");
    group2.Join(member2.Id, world.Clock.Now).ThrowIfFailed();
    group2.Start(leader2.Id, world.Clock.Now).ThrowIfFailed();
    // Place leader2 and member2 > 500m apart so member2 starts straggling
    group2.ReportMemberLocation(leader2.Id, Make.Point(10.77, 106.70), 90, world.Clock.Now).ThrowIfFailed();
    group2.ReportMemberLocation(member2.Id, Make.Point(10.79, 106.70), 85, world.Clock.Now).ThrowIfFailed();

    world.Groups.AddRange([group1, group2]);

    var innerCheck = new GroupStragglerCheckService(
      world.Get<IGroupRepository>(),
      world.Get<IUnitOfWork>(),
      world.Push,
      new AlwaysAllowCooldown(),
      Options.Create(new GroupOptions()),
      NullLogger<GroupStragglerCheckService>.Instance);

    var failingFirstCheck = new ThrowForGroupStragglerCheck(group1.Id, innerCheck);
    var services = new ServiceCollection();
    services.AddSingleton<IGroupStragglerCheckService>(failingFirstCheck);
    await using var provider = services.BuildServiceProvider();

    var monitor = new GroupMonitorService(
      world.Get<IGroupRepository>(),
      world.Get<IGroupMessageRepository>(),
      new ScopeBasedExecutor(provider),
      world.Get<IDistributedLock>(),
      new AlwaysAllowCooldown(),
      Options.Create(new GroupOptions()),
      world.Clock,
      NullLogger<GroupMonitorService>.Instance);

    await monitor.RunOnceAsync(default);

    // Group 1 threw, yet Group 2 was still checked and StragglingSince persisted!
    Assert.NotNull(group2.MemberOf(member2.Id)!.StragglingSince);
  }

  // ---- C5: Post-commit external side-effecting domain events ----

  [Fact]
  public async Task C5_Member_removal_skips_signalr_kick_and_inventory_push_when_commit_fails()
  {
    var world = new World();
    var leader = world.AddUser("Leader", fcm: "fcm-leader");
    var member = world.AddUser("Member", fcm: "fcm-member");

    var group = Make.Group(leader.Id, "Đoàn C5");
    group.Join(member.Id, world.Clock.Now).ThrowIfFailed();
    world.Groups.Add(group);

    var inventoryService = world.Get<IInventoryService>();
    (await inventoryService.AddSharedItemAsync(
      leader.Id,
      group.Id,
      new CreateSharedInventoryItemRequest("other", "Bơm lốp", AssignedToUserId: member.Id),
      default)).ThrowIfFailed();

    // Simulate SaveChanges concurrency failure during LeaveAsync
    world.OnBeforeSave = () => throw new ConcurrencyConflictException(new InvalidOperationException("simulated xmin conflict"));
    await Assert.ThrowsAsync<ConcurrencyConflictException>(() => world.Get<IGroupService>().LeaveAsync(member.Id, group.Id, default));

    // Zero external side effects leaked!
    Assert.Empty(world.ChatBroadcaster.RemovedUsers);
    Assert.Empty(world.Push.Calls);
  }

  [Fact]
  public async Task C5_Member_removal_executes_signalr_kick_and_inventory_push_after_commit_succeeds()
  {
    var world = new World();
    var leader = world.AddUser("Leader", fcm: "fcm-leader");
    var member = world.AddUser("Member", fcm: "fcm-member");

    var group = Make.Group(leader.Id, "Đoàn C5 OK");
    group.Join(member.Id, world.Clock.Now).ThrowIfFailed();
    world.Groups.Add(group);

    var inventoryService = world.Get<IInventoryService>();
    (await inventoryService.AddSharedItemAsync(
      leader.Id,
      group.Id,
      new CreateSharedInventoryItemRequest("other", "Bơm lốp", AssignedToUserId: member.Id),
      default)).ThrowIfFailed();

    (await world.Get<IGroupService>().LeaveAsync(member.Id, group.Id, default)).ThrowIfFailed();

    Assert.Contains(world.ChatBroadcaster.RemovedUsers, entry => entry.GroupId == group.Id && entry.UserId == member.Id);
    Assert.Contains(world.Push.Calls, call => call.Users.Contains(leader.Id) && call.Content.Data["type"] == "inventory_unassigned");
  }

  [Fact]
  public async Task C5_Telemetry_skips_raw_sql_group_location_update_when_commit_fails()
  {
    var world = new World();
    var leader = world.AddUser("Leader");
    var group = Make.Group(leader.Id, "Đoàn GPS");
    world.Groups.Add(group);

    var trip = world.AddActiveTrip(leader);
    trip.AttachGroup(group.Id).ThrowIfFailed();

    world.OnBeforeSave = () => throw new ConcurrencyConflictException(new InvalidOperationException("simulated save failure"));
    await Assert.ThrowsAsync<ConcurrencyConflictException>(() =>
      world.Get<ITelemetryService>().HeartbeatAsync(leader.Id, trip.Id, new HeartbeatRequest(10.77, 106.70, 30, 80, true), default));
    Assert.Empty(world.GroupLocations);

    // Succeeding commit runs the post-commit group location update
    (await world.Get<ITelemetryService>().HeartbeatAsync(leader.Id, trip.Id, new HeartbeatRequest(10.77, 106.70, 30, 80, true), default)).ThrowIfFailed();
    Assert.Single(world.GroupLocations);
  }

  [Fact]
  public async Task C5_Real_UnitOfWork_dispatches_post_commit_only_after_SaveChanges_succeeds()
  {
    var sequence = new List<string>();
    var options = new DbContextOptionsBuilder<AppDbContext>()
      .UseNpgsql("Host=localhost;Database=roadmate_uow_test")
      .Options;
    using var dbContext = new RecordingSaveAppDbContext(options, sequence);

    var group = Make.Group();
    dbContext.Groups.Attach(group);
    group.Leave(group.LeaderId, Make.Now).ThrowIfFailed();

    var dispatcher = Substitute.For<IDomainEventDispatcher>();
    dispatcher.DispatchAsync(Arg.Any<IReadOnlyCollection<IDomainEvent>>(), Arg.Any<CancellationToken>())
      .Returns(_ => { sequence.Add("pre-commit"); return Task.CompletedTask; });
    dispatcher.DispatchPostCommitAsync(Arg.Any<IReadOnlyCollection<IDomainEvent>>(), Arg.Any<CancellationToken>())
      .Returns(_ => { sequence.Add("post-commit"); return Task.CompletedTask; });

    var uow = new UnitOfWork(dbContext, dispatcher);
    await uow.SaveChangesAsync();

    Assert.Equal(["pre-commit", "db-save", "post-commit"], sequence);

    // When dbContext.SaveChangesAsync fails with DbUpdateConcurrencyException, post-commit MUST NOT run
    sequence.Clear();
    dbContext.ThrowConcurrencyOnSave = true;
    var group2 = Make.Group();
    dbContext.Groups.Attach(group2);
    group2.Leave(group2.LeaderId, Make.Now).ThrowIfFailed();

    await Assert.ThrowsAsync<ConcurrencyConflictException>(() => uow.SaveChangesAsync());
    Assert.Equal(["pre-commit", "db-save-failed"], sequence);
  }

  // ---- helpers ----

  private sealed class ScopeBasedExecutor(IServiceProvider root) : IIsolatedExecutor
  {
    public async Task RunAsync<T>(Func<T, Task> work, CancellationToken ct) where T : notnull
    {
      await using var scope = root.CreateAsyncScope();
      await work(scope.ServiceProvider.GetRequiredService<T>());
    }
  }

  private sealed class ThrowingOnFirstCallChannel(DeliveryChannel channel) : INotificationChannel
  {
    private int _calls;
    public DeliveryChannel Channel { get; } = channel;
    public List<NotificationMessage> Sent { get; } = [];
    public Task<Result<string>> SendAsync(NotificationMessage m, CancellationToken ct)
    {
      if (Interlocked.Increment(ref _calls) == 1)
        throw new NotSupportedException("HTML 502 Bad Gateway");
      Sent.Add(m);
      return Task.FromResult<Result<string>>($"ok-{Sent.Count}");
    }
  }

  private sealed class AlwaysThrowingChannel(DeliveryChannel channel) : INotificationChannel
  {
    public DeliveryChannel Channel { get; } = channel;
    public Task<Result<string>> SendAsync(NotificationMessage m, CancellationToken ct) =>
      throw new NotSupportedException("Permanent poison pill error");
  }

  private sealed class AlwaysAllowCooldown : ICooldown
  {
    public ValueTask<bool> IsActiveAsync(string key, CancellationToken cancellationToken = default) => ValueTask.FromResult(false);
    public ValueTask<bool> TryAcquireAsync(string key, TimeSpan duration, CancellationToken cancellationToken = default) => ValueTask.FromResult(true);
  }

  private sealed class ThrowForGroupStragglerCheck(Guid failingGroupId, IGroupStragglerCheckService inner) : IGroupStragglerCheckService
  {
    public Task CheckAsync(Guid groupId, DateTimeOffset currentTime, CancellationToken cancellationToken)
    {
      if (groupId == failingGroupId) throw new InvalidOperationException("Simulated group 1 crash");
      return inner.CheckAsync(groupId, currentTime, cancellationToken);
    }
  }

  private sealed class StubCurrentUser : ICurrentUser
  {
    public Guid? UserId => null;
    public string? FirebaseUid => null;
  }

  private sealed class RecordingSaveAppDbContext(DbContextOptions<AppDbContext> options, List<string> sequence)
    : AppDbContext(options, new StubCurrentUser(), new TestClock())
  {
    public bool ThrowConcurrencyOnSave { get; set; }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
      if (ThrowConcurrencyOnSave)
      {
        sequence.Add("db-save-failed");
        throw new DbUpdateConcurrencyException("simulated concurrency failure");
      }
      sequence.Add("db-save");
      return Task.FromResult(1);
    }
  }
}
