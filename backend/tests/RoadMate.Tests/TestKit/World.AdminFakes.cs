using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using RoadMate.Application.Abstractions.Caching;
using RoadMate.Application.Abstractions.Identity;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Admin.DTOs.Responses;
using RoadMate.Domain.Admin;
using RoadMate.Domain.Alerts;
using RoadMate.Domain.Common;
using RoadMate.Domain.Groups;
using RoadMate.Domain.Social;
using RoadMate.Domain.Trips;
using RoadMate.Domain.Users;

namespace RoadMate.Tests.TestKit;

public sealed partial class World
{
  public readonly List<AdminAuditLog> AuditLogs = [];

  public User AddAdmin(string name = "Admin RoadMate", string? email = "admin@roadmate.vn")
  {
    var user = User.Create("admin-" + Guid.NewGuid().ToString("N")[..6], email, name);
    user.SetRole(UserRole.Admin, Clock.Now);
    Users.Add(user);
    return user;
  }

  private void RegisterAdminFakes(IServiceCollection services)
  {
    services.AddScoped<IAdminAuditLogRepository>(_ => new FakeAdminAuditLogs(this));
    services.AddScoped<IAdminModerationRepository>(_ => new FakeAdminModerationRepo(this));
    services.AddScoped<IAdminReadModel>(_ => new FakeAdminReadModel(this));
  }

  public sealed class RecordingAdminClaimsSync : IAdminClaimsSync
  {
    public List<(string FirebaseUid, UserRole Role)> Calls { get; } = [];

    public Task SyncRoleAsync(string firebaseUid, UserRole role, CancellationToken cancellationToken = default)
    {
      Calls.Add((firebaseUid, role));
      return Task.CompletedTask;
    }
  }

  public sealed class InMemoryAppCache : IAppCache
  {
    private readonly Dictionary<string, object?> _store = new(StringComparer.Ordinal);
    public List<string> RemovedKeys { get; } = [];

    public ValueTask<CacheLookup<T>> TryGetAsync<T>(string key, CancellationToken cancellationToken = default)
    {
      if (_store.TryGetValue(key, out var raw) && raw is T typed)
      {
        return ValueTask.FromResult(CacheLookup<T>.Hit(typed));
      }
      return ValueTask.FromResult(CacheLookup<T>.Miss);
    }

    public ValueTask SetAsync<T>(string key, T value, TimeSpan timeToLive, CancellationToken cancellationToken = default)
    {
      _store[key] = value;
      return ValueTask.CompletedTask;
    }

    public ValueTask RemoveAsync(string key, CancellationToken cancellationToken = default)
    {
      _store.Remove(key);
      RemovedKeys.Add(key);
      return ValueTask.CompletedTask;
    }
  }

  private sealed class FakeAdminAuditLogs(World w) : IAdminAuditLogRepository
  {
    public Task<AdminAuditLog?> GetByIdAsync(Guid entityId, bool shouldTrackChanges = false, CancellationToken ct = default) =>
      Task.FromResult(w.AuditLogs.FirstOrDefault(x => x.Id == entityId));
    public Task<List<AdminAuditLog>> ListEntitiesAsync(int? skip, int? take, bool shouldTrackChanges = false, CancellationToken ct = default) =>
      Task.FromResult(Slice(w.AuditLogs, skip, take));
    public Task AddAsync(AdminAuditLog entity, CancellationToken ct = default)
    {
      typeof(RoadMate.Domain.Abstractions.AuditableEntity).GetProperty(nameof(RoadMate.Domain.Abstractions.AuditableEntity.CreatedAt))!.SetValue(entity, w.Clock.Now);
      w.AuditLogs.Add(entity);
      return Task.CompletedTask;
    }
    public Task AddRangeAsync(IEnumerable<AdminAuditLog> entities, CancellationToken ct = default)
    {
      foreach (var e in entities) AddAsync(e, ct);
      return Task.CompletedTask;
    }
    public void Update(AdminAuditLog entity) { }
    public void Remove(AdminAuditLog entity) => w.AuditLogs.Remove(entity);
    public void RemoveRange(IEnumerable<AdminAuditLog> entities) { foreach (var e in entities.ToList()) w.AuditLogs.Remove(e); }
  }

  private sealed class FakeAdminModerationRepo(World w) : IAdminModerationRepository
  {
    public Task<Trip?> GetTripIncludingDeletedAsync(Guid tripId, CancellationToken ct = default) =>
      Task.FromResult(w.Trips.FirstOrDefault(t => t.Id == tripId));
    public Task<Group?> GetGroupIncludingDeletedAsync(Guid groupId, CancellationToken ct = default) =>
      Task.FromResult(w.Groups.FirstOrDefault(g => g.Id == groupId));
    public Task<TripComment?> GetCommentAsync(Guid commentId, CancellationToken ct = default) =>
      Task.FromResult(w.TripComments.FirstOrDefault(c => c.Id == commentId));
    public Task<Alert?> GetAlertAsync(Guid alertId, CancellationToken ct = default) =>
      Task.FromResult(w.Alerts.FirstOrDefault(a => a.Id == alertId));
  }

  private sealed class FakeAdminReadModel(World w) : IAdminReadModel
  {
    public async Task<AdminDashboardResponse> GetDashboardAsync(DateTimeOffset now, CancellationToken ct = default)
    {
      var users = w.Users.Where(u => !u.IsDeleted).ToList();
      var trips = w.Trips.Where(t => !t.IsDeleted).ToList();
      var groups = w.Groups.Where(g => !g.IsDeleted).ToList();
      var alerts = w.Alerts.ToList();
      var comments = w.TripComments.Where(c => !c.IsDeleted).ToList();

      var counts = new AdminOverviewCounts(
        users.Count,
        users.Count(u => !u.IsBanned),
        users.Count(u => u.IsBanned),
        users.Count(u => u.Role == UserRole.Admin),
        trips.Count,
        trips.Count(t => t.Status == TripStatus.Active),
        trips.Count(t => t.Visibility == TripVisibility.Public),
        groups.Count,
        groups.Count(g => g.Status != GroupStatus.Closed),
        groups.Count(g => g.Visibility == GroupVisibility.Public),
        alerts.Count,
        alerts.Count(a => a.IsOpen),
        alerts.Count(a => a.IsOpen && a.Type is AlertType.Sos or AlertType.Crash),
        comments.Count);

      var startDay = new DateTimeOffset(now.UtcDateTime.Date.AddDays(-6), TimeSpan.Zero);
      var series = Enumerable.Range(0, 7).Select(offset =>
      {
        var day = startDay.AddDays(offset).UtcDateTime.Date;
        return new AdminDailyActivityPoint(
          day.ToString("yyyy-MM-dd"),
          users.Count(u => u.CreatedAt.UtcDateTime.Date == day),
          trips.Count(t => t.CreatedAt.UtcDateTime.Date == day),
          alerts.Count(a => a.CreatedAt.UtcDateTime.Date == day));
      }).ToList();

      var openAlerts = (await ListAlertsAsync(new AdminAlertFilter(new AdminPageQuery(1, 10), OpenOnly: true), ct)).Items;
      var recentLogs = (await ListAuditLogsAsync(new AdminAuditLogFilter(new AdminPageQuery(1, 10)), ct)).Items;
      return new AdminDashboardResponse(counts, series, openAlerts, recentLogs);
    }

    public Task<PagedAdminResponse<AdminUserSummary>> ListUsersAsync(AdminUserFilter filter, CancellationToken ct = default)
    {
      var q = filter.IncludeDeleted ? w.Users.AsEnumerable() : w.Users.Where(u => !u.IsDeleted);
      if (!string.IsNullOrWhiteSpace(filter.Search))
        q = q.Where(u => u.Name.Contains(filter.Search, StringComparison.OrdinalIgnoreCase) || (u.Email?.Contains(filter.Search, StringComparison.OrdinalIgnoreCase) ?? false));
      if (!string.IsNullOrWhiteSpace(filter.Role) && EnumWire.TryParse<UserRole>(filter.Role, out var role))
        q = q.Where(u => u.Role == role);
      if (filter.IsBanned.HasValue) q = q.Where(u => u.IsBanned == filter.IsBanned.Value);
      var all = q.OrderByDescending(u => u.CreatedAt).ThenByDescending(u => u.Id).ToList();
      var items = all.Skip((filter.Page.SafePage - 1) * filter.Page.SafePerPage).Take(filter.Page.SafePerPage)
        .Select(u => new AdminUserSummary(u.Id, u.FirebaseUid, u.Name, u.Email, u.Phone, EnumWire.ToWire(u.Role), u.IsBanned, u.BannedAt, u.BanReason, u.IsDeleted, u.CreatedAt, u.UpdatedAt))
        .ToList();
      return Task.FromResult(new PagedAdminResponse<AdminUserSummary>(items, all.Count, filter.Page.SafePage, filter.Page.SafePerPage));
    }

    public Task<AdminUserDetail?> GetUserDetailAsync(Guid userId, CancellationToken ct = default)
    {
      var u = w.Users.FirstOrDefault(x => x.Id == userId);
      if (u is null) return Task.FromResult<AdminUserDetail?>(null);
      return Task.FromResult<AdminUserDetail?>(new AdminUserDetail(
        u.Id, u.FirebaseUid, u.Name, u.Email, u.Phone, u.AvatarUrl, u.VehicleType, u.PlateNumber,
        EnumWire.ToWire(u.Role), u.IsBanned, u.BannedAt, u.BanReason, u.BannedBy, u.IsDeleted,
        w.Trips.Count(t => !t.IsDeleted && t.OwnerId == userId),
        w.Groups.Count(g => !g.IsDeleted && g.Members.Any(m => m.UserId == userId)),
        w.Alerts.Count(a => a.UserId == userId),
        w.TripComments.Count(c => !c.IsDeleted && c.AuthorId == userId),
        u.CreatedAt, u.UpdatedAt));
    }

    public Task<PagedAdminResponse<AdminTripSummary>> ListTripsAsync(AdminTripFilter filter, CancellationToken ct = default)
    {
      var q = filter.IncludeDeleted ? w.Trips.AsEnumerable() : w.Trips.Where(t => !t.IsDeleted);
      if (!string.IsNullOrWhiteSpace(filter.Status) && EnumWire.TryParse<TripStatus>(filter.Status, out var st)) q = q.Where(t => t.Status == st);
      if (!string.IsNullOrWhiteSpace(filter.Visibility) && EnumWire.TryParse<TripVisibility>(filter.Visibility, out var vis)) q = q.Where(t => t.Visibility == vis);
      if (filter.OwnerId.HasValue) q = q.Where(t => t.OwnerId == filter.OwnerId.Value);
      var all = q.OrderByDescending(t => t.CreatedAt).ToList();
      var items = all.Skip((filter.Page.SafePage - 1) * filter.Page.SafePerPage).Take(filter.Page.SafePerPage).Select(MapTrip).ToList();
      return Task.FromResult(new PagedAdminResponse<AdminTripSummary>(items, all.Count, filter.Page.SafePage, filter.Page.SafePerPage));
    }

    public Task<AdminTripSummary?> GetTripByIdAsync(Guid tripId, CancellationToken ct = default)
    {
      var t = w.Trips.FirstOrDefault(x => x.Id == tripId);
      return Task.FromResult(t is null ? null : MapTrip(t));
    }

    public Task<PagedAdminResponse<AdminGroupSummary>> ListGroupsAsync(AdminGroupFilter filter, CancellationToken ct = default)
    {
      var q = filter.IncludeDeleted ? w.Groups.AsEnumerable() : w.Groups.Where(g => !g.IsDeleted);
      if (!string.IsNullOrWhiteSpace(filter.Status) && EnumWire.TryParse<GroupStatus>(filter.Status, out var st)) q = q.Where(g => g.Status == st);
      if (!string.IsNullOrWhiteSpace(filter.Visibility) && EnumWire.TryParse<GroupVisibility>(filter.Visibility, out var vis)) q = q.Where(g => g.Visibility == vis);
      var all = q.OrderByDescending(g => g.CreatedAt).ToList();
      var items = all.Skip((filter.Page.SafePage - 1) * filter.Page.SafePerPage).Take(filter.Page.SafePerPage).Select(MapGroup).ToList();
      return Task.FromResult(new PagedAdminResponse<AdminGroupSummary>(items, all.Count, filter.Page.SafePage, filter.Page.SafePerPage));
    }

    public Task<AdminGroupSummary?> GetGroupByIdAsync(Guid groupId, CancellationToken ct = default)
    {
      var g = w.Groups.FirstOrDefault(x => x.Id == groupId);
      return Task.FromResult(g is null ? null : MapGroup(g));
    }

    public Task<PagedAdminResponse<AdminAlertSummary>> ListAlertsAsync(AdminAlertFilter filter, CancellationToken ct = default)
    {
      var q = w.Alerts.AsEnumerable();
      if (filter.OpenOnly == true) q = q.Where(a => a.IsOpen);
      if (!string.IsNullOrWhiteSpace(filter.Status) && EnumWire.TryParse<AlertStatus>(filter.Status, out var st)) q = q.Where(a => a.Status == st);
      if (!string.IsNullOrWhiteSpace(filter.Type) && EnumWire.TryParse<AlertType>(filter.Type, out var tp)) q = q.Where(a => a.Type == tp);
      var all = q.OrderByDescending(a => a.CreatedAt).ToList();
      var items = all.Skip((filter.Page.SafePage - 1) * filter.Page.SafePerPage).Take(filter.Page.SafePerPage).Select(MapAlert).ToList();
      return Task.FromResult(new PagedAdminResponse<AdminAlertSummary>(items, all.Count, filter.Page.SafePage, filter.Page.SafePerPage));
    }

    public Task<AdminAlertSummary?> GetAlertByIdAsync(Guid alertId, CancellationToken ct = default)
    {
      var a = w.Alerts.FirstOrDefault(x => x.Id == alertId);
      return Task.FromResult(a is null ? null : MapAlert(a));
    }

    public Task<PagedAdminResponse<AdminCommentSummary>> ListCommentsAsync(AdminCommentFilter filter, CancellationToken ct = default)
    {
      var q = filter.IncludeDeleted ? w.TripComments.AsEnumerable() : w.TripComments.Where(c => !c.IsDeleted);
      if (filter.TripId.HasValue) q = q.Where(c => c.TripId == filter.TripId.Value);
      if (filter.AuthorId.HasValue) q = q.Where(c => c.AuthorId == filter.AuthorId.Value);
      var all = q.OrderByDescending(c => c.CreatedAt).ToList();
      var items = all.Skip((filter.Page.SafePage - 1) * filter.Page.SafePerPage).Take(filter.Page.SafePerPage).Select(c =>
      {
        var author = w.Users.FirstOrDefault(u => u.Id == c.AuthorId);
        var trip = w.Trips.FirstOrDefault(t => t.Id == c.TripId);
        return new AdminCommentSummary(c.Id, c.TripId, trip?.Title ?? "Unknown", c.AuthorId, author?.Name ?? "Unknown", c.ParentCommentId, c.Content, c.IsDeleted, c.CreatedAt);
      }).ToList();
      return Task.FromResult(new PagedAdminResponse<AdminCommentSummary>(items, all.Count, filter.Page.SafePage, filter.Page.SafePerPage));
    }

    public Task<PagedAdminResponse<AdminAuditLogSummary>> ListAuditLogsAsync(AdminAuditLogFilter filter, CancellationToken ct = default)
    {
      var q = w.AuditLogs.AsEnumerable();
      if (!string.IsNullOrWhiteSpace(filter.Action)) q = q.Where(x => x.Action == filter.Action);
      if (!string.IsNullOrWhiteSpace(filter.TargetType)) q = q.Where(x => x.TargetType == filter.TargetType);
      if (filter.ActorUserId.HasValue) q = q.Where(x => x.ActorUserId == filter.ActorUserId.Value);
      var all = q.OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id).ToList();
      var items = all.Skip((filter.Page.SafePage - 1) * filter.Page.SafePerPage).Take(filter.Page.SafePerPage).Select(MapAudit).ToList();
      return Task.FromResult(new PagedAdminResponse<AdminAuditLogSummary>(items, all.Count, filter.Page.SafePage, filter.Page.SafePerPage));
    }

    public Task<AdminAuditLogSummary?> GetAuditLogByIdAsync(Guid auditLogId, CancellationToken ct = default)
    {
      var log = w.AuditLogs.FirstOrDefault(x => x.Id == auditLogId);
      return Task.FromResult(log is null ? null : MapAudit(log));
    }

    private AdminTripSummary MapTrip(Trip t)
    {
      var owner = w.Users.FirstOrDefault(u => u.Id == t.OwnerId);
      return new(t.Id, t.OwnerId, owner?.Name ?? "Unknown", owner?.Email, t.Title, EnumWire.ToWire(t.Status), EnumWire.ToWire(t.Visibility),
        t.OriginName, t.DestName, t.DistanceKm, t.LikeCount, t.CommentCount, t.IsDeleted, t.StartTime, t.EndTime, t.CreatedAt);
    }

    private AdminGroupSummary MapGroup(Group g)
    {
      var leader = w.Users.FirstOrDefault(u => u.Id == g.LeaderId);
      return new(g.Id, g.LeaderId, leader?.Name ?? "Unknown", g.Name, g.Code, EnumWire.ToWire(g.Status), EnumWire.ToWire(g.Visibility),
        g.Members.Count, g.MaxMembers, g.OriginName, g.DestName, g.IsDeleted, g.DepartAt, g.CreatedAt);
    }

    private AdminAlertSummary MapAlert(Alert a)
    {
      var user = w.Users.FirstOrDefault(u => u.Id == a.UserId);
      var trip = w.Trips.FirstOrDefault(t => t.Id == a.TripId);
      return new(a.Id, a.TripId, trip?.Title ?? "Unknown", a.UserId, user?.Name ?? "Unknown", user?.Phone,
        EnumWire.ToWire(a.Type), EnumWire.ToWire(a.Status), a.Lat, a.Lng, a.Battery, a.RepeatCount,
        a.ResolvedBy is { } rb ? EnumWire.ToWire(rb) : null, a.ResolvedAt,
        a.Simulation is { } sim ? EnumWire.ToWire(sim) : null, a.CreatedAt);
    }

    private AdminAuditLogSummary MapAudit(AdminAuditLog log)
    {
      var actor = w.Users.FirstOrDefault(u => u.Id == log.ActorUserId);
      return new(log.Id, log.ActorUserId, actor?.Name, actor?.Email, log.Action, log.TargetType, log.TargetId, log.Summary, log.MetadataJson, log.CreatedAt);
    }
  }
}
