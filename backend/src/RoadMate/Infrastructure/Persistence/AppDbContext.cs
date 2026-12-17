using Microsoft.EntityFrameworkCore;
using RoadMate.Application.Abstractions.Identity;
using RoadMate.Domain.Admin;
using RoadMate.Domain.Alerts;
using RoadMate.Domain.Chatbot;
using RoadMate.Domain.Common;
using RoadMate.Domain.Groups;
using RoadMate.Domain.Inventory;
using RoadMate.Domain.Social;
using RoadMate.Domain.Trips;
using RoadMate.Domain.Users;

namespace RoadMate.Infrastructure.Persistence;

public class AppDbContext(DbContextOptions<AppDbContext> dbContextOptions, ICurrentUser currentUser, TimeProvider timeProvider) : DbContext(dbContextOptions)
{
  public DbSet<User> Users => Set<User>();
  public DbSet<EmergencyContact> EmergencyContacts => Set<EmergencyContact>();
  public DbSet<Trip> Trips => Set<Trip>();
  public DbSet<TripWaypoint> TripWaypoints => Set<TripWaypoint>();
  public DbSet<TripAlertRecipient> TripAlertRecipients => Set<TripAlertRecipient>();
  public DbSet<TripPoint> TripPoints => Set<TripPoint>();
  public DbSet<TripLive> TripLives => Set<TripLive>();
  public DbSet<TripStats> Stats => Set<TripStats>();
  public DbSet<Memory> Memories => Set<Memory>();
  public DbSet<Alert> Alerts => Set<Alert>();
  public DbSet<NotificationDelivery> NotificationDeliveries => Set<NotificationDelivery>();
  public DbSet<AlertAck> AlertAcks => Set<AlertAck>();
  public DbSet<Group> Groups => Set<Group>();
  public DbSet<GroupMember> GroupMembers => Set<GroupMember>();
  public DbSet<GroupMessage> GroupMessages => Set<GroupMessage>();
  public DbSet<GroupJoinRequest> GroupJoinRequests => Set<GroupJoinRequest>();
  public DbSet<TripLike> TripLikes => Set<TripLike>();
  public DbSet<TripBookmark> TripBookmarks => Set<TripBookmark>();
  public DbSet<TripComment> TripComments => Set<TripComment>();
  public DbSet<TripInventoryItem> TripInventoryItems => Set<TripInventoryItem>();
  public DbSet<ChatbotSession> ChatbotSessions => Set<ChatbotSession>();
  public DbSet<ChatbotMessage> ChatbotMessages => Set<ChatbotMessage>();
  public DbSet<AdminAuditLog> AdminAuditLogs => Set<AdminAuditLog>();

  protected override void OnModelCreating(ModelBuilder modelBuilder) =>
    modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly)
      .ApplyClientGeneratedIds()
      .ApplySoftDeleteQueryFilters();

  /// <summary>Enums are stored as their legacy wire strings (text columns), never as ints.</summary>
  protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
  {
    configurationBuilder.Properties<AlertType>().HaveConversion<WireConverter<AlertType>>().HaveMaxLength(20);
    configurationBuilder.Properties<AlertStatus>().HaveConversion<WireConverter<AlertStatus>>().HaveMaxLength(20);
    configurationBuilder.Properties<AlertResolver>().HaveConversion<WireConverter<AlertResolver>>().HaveMaxLength(20);
    configurationBuilder.Properties<SimulationMode>().HaveConversion<WireConverter<SimulationMode>>().HaveMaxLength(20);
    configurationBuilder.Properties<NotificationKind>().HaveConversion<WireConverter<NotificationKind>>().HaveMaxLength(20);
    configurationBuilder.Properties<DeliveryChannel>().HaveConversion<WireConverter<DeliveryChannel>>().HaveMaxLength(20);
    configurationBuilder.Properties<DeliveryStatus>().HaveConversion<WireConverter<DeliveryStatus>>().HaveMaxLength(20);
    configurationBuilder.Properties<TripStatus>().HaveConversion<WireConverter<TripStatus>>().HaveMaxLength(20);
    configurationBuilder.Properties<MemoryType>().HaveConversion<WireConverter<MemoryType>>().HaveMaxLength(20);
    configurationBuilder.Properties<CrashSensitivity>().HaveConversion<WireConverter<CrashSensitivity>>().HaveMaxLength(20);
    configurationBuilder.Properties<GroupStatus>().HaveConversion<WireConverter<GroupStatus>>().HaveMaxLength(20);
    configurationBuilder.Properties<GroupRole>().HaveConversion<WireConverter<GroupRole>>().HaveMaxLength(20);
    configurationBuilder.Properties<GroupMessageType>().HaveConversion<WireConverter<GroupMessageType>>().HaveMaxLength(20);
    configurationBuilder.Properties<GroupVisibility>().HaveConversion<WireConverter<GroupVisibility>>().HaveMaxLength(20);
    configurationBuilder.Properties<RidePace>().HaveConversion<WireConverter<RidePace>>().HaveMaxLength(20);
    configurationBuilder.Properties<JoinRequestStatus>().HaveConversion<WireConverter<JoinRequestStatus>>().HaveMaxLength(20);
    configurationBuilder.Properties<TripVisibility>().HaveConversion<WireConverter<TripVisibility>>().HaveMaxLength(20);
    configurationBuilder.Properties<InventoryScope>().HaveConversion<WireConverter<InventoryScope>>().HaveMaxLength(20);
    configurationBuilder.Properties<InventoryCategory>().HaveConversion<WireConverter<InventoryCategory>>().HaveMaxLength(20);
    configurationBuilder.Properties<InventoryItemStatus>().HaveConversion<WireConverter<InventoryItemStatus>>().HaveMaxLength(20);
    configurationBuilder.Properties<ChatbotMessageRole>().HaveConversion<WireConverter<ChatbotMessageRole>>().HaveMaxLength(20);
    configurationBuilder.Properties<UserRole>().HaveConversion<WireConverter<UserRole>>().HaveMaxLength(20);
  }

  public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
  {
    ChangeTracker.ApplyAudit(currentUser.UserId ?? AuditConstants.SystemUserId, timeProvider.GetUtcNow());
    return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
  }

  public override int SaveChanges(bool acceptAllChangesOnSuccess)
  {
    ChangeTracker.ApplyAudit(currentUser.UserId ?? AuditConstants.SystemUserId, timeProvider.GetUtcNow());
    return base.SaveChanges(acceptAllChangesOnSuccess);
  }
}
