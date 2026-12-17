using Microsoft.EntityFrameworkCore;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Admin.DTOs.Responses;
using RoadMate.Domain.Alerts;
using RoadMate.Domain.Common;
using RoadMate.Domain.Groups;
using RoadMate.Domain.Trips;
using RoadMate.Domain.Users;

namespace RoadMate.Infrastructure.Persistence.Repositories;

public sealed class AdminReadModel(AppDbContext dbContext) : IAdminReadModel
{
  public async Task<AdminDashboardResponse> GetDashboardAsync(DateTimeOffset now, CancellationToken cancellationToken = default)
  {
    var totalUsers = await dbContext.Users.AsNoTracking().CountAsync(cancellationToken);
    var bannedUsers = await dbContext.Users.AsNoTracking().CountAsync(u => u.IsBanned, cancellationToken);
    var adminUsers = await dbContext.Users.AsNoTracking().CountAsync(u => u.Role == UserRole.Admin, cancellationToken);
    var activeUsers = totalUsers - bannedUsers;

    var totalTrips = await dbContext.Trips.AsNoTracking().CountAsync(cancellationToken);
    var activeTrips = await dbContext.Trips.AsNoTracking().CountAsync(t => t.Status == TripStatus.Active, cancellationToken);
    var publicTrips = await dbContext.Trips.AsNoTracking().CountAsync(t => t.Visibility == TripVisibility.Public, cancellationToken);

    var totalGroups = await dbContext.Groups.AsNoTracking().CountAsync(cancellationToken);
    var openGroups = await dbContext.Groups.AsNoTracking().CountAsync(g => g.Status != GroupStatus.Closed, cancellationToken);
    var publicGroups = await dbContext.Groups.AsNoTracking().CountAsync(g => g.Visibility == GroupVisibility.Public, cancellationToken);

    var totalAlerts = await dbContext.Alerts.AsNoTracking().CountAsync(cancellationToken);
    var openAlertsCount = await dbContext.Alerts.AsNoTracking()
      .CountAsync(a => a.Status == AlertStatus.Pending || a.Status == AlertStatus.Sent, cancellationToken);
    var criticalOpenAlerts = await dbContext.Alerts.AsNoTracking()
      .CountAsync(a => (a.Status == AlertStatus.Pending || a.Status == AlertStatus.Sent) && (a.Type == AlertType.Sos || a.Type == AlertType.Crash), cancellationToken);
    var totalComments = await dbContext.TripComments.AsNoTracking().CountAsync(cancellationToken);

    var counts = new AdminOverviewCounts(
      totalUsers, activeUsers, bannedUsers, adminUsers,
      totalTrips, activeTrips, publicTrips,
      totalGroups, openGroups, publicGroups,
      totalAlerts, openAlertsCount, criticalOpenAlerts,
      totalComments);

    var startDay = new DateTimeOffset(now.UtcDateTime.Date.AddDays(-6), TimeSpan.Zero);
    var recentUserDates = await dbContext.Users.AsNoTracking()
      .Where(u => u.CreatedAt >= startDay)
      .Select(u => u.CreatedAt)
      .ToListAsync(cancellationToken);
    var recentTripDates = await dbContext.Trips.AsNoTracking()
      .Where(t => t.CreatedAt >= startDay)
      .Select(t => t.CreatedAt)
      .ToListAsync(cancellationToken);
    var recentAlertDates = await dbContext.Alerts.AsNoTracking()
      .Where(a => a.CreatedAt >= startDay)
      .Select(a => a.CreatedAt)
      .ToListAsync(cancellationToken);

    var last7Days = Enumerable.Range(0, 7)
      .Select(offset =>
      {
        var day = startDay.AddDays(offset).UtcDateTime.Date;
        return new AdminDailyActivityPoint(
          day.ToString("yyyy-MM-dd"),
          recentUserDates.Count(d => d.UtcDateTime.Date == day),
          recentTripDates.Count(d => d.UtcDateTime.Date == day),
          recentAlertDates.Count(d => d.UtcDateTime.Date == day));
      })
      .ToList();

    var openAlertsPage = await ListAlertsAsync(
      new AdminAlertFilter(new AdminPageQuery(1, 10, "createdAt", "DESC"), OpenOnly: true),
      cancellationToken);
    var recentLogsPage = await ListAuditLogsAsync(
      new AdminAuditLogFilter(new AdminPageQuery(1, 10, "createdAt", "DESC")),
      cancellationToken);

    return new AdminDashboardResponse(counts, last7Days, openAlertsPage.Items, recentLogsPage.Items);
  }

  public async Task<PagedAdminResponse<AdminUserSummary>> ListUsersAsync(AdminUserFilter filter, CancellationToken cancellationToken = default)
  {
    var query = (filter.IncludeDeleted ? dbContext.Users.IgnoreQueryFilters() : dbContext.Users).AsNoTracking();

    if (!string.IsNullOrWhiteSpace(filter.Search))
    {
      var pattern = $"%{filter.Search.Trim()}%";
      query = query.Where(u =>
        EF.Functions.ILike(u.Name, pattern) ||
        (u.Email != null && EF.Functions.ILike(u.Email, pattern)) ||
        (u.Phone != null && EF.Functions.ILike(u.Phone, pattern)) ||
        EF.Functions.ILike(u.FirebaseUid, pattern));
    }

    if (!string.IsNullOrWhiteSpace(filter.Role) && EnumWire.TryParse<UserRole>(filter.Role, out var parsedRole))
    {
      query = query.Where(u => u.Role == parsedRole);
    }

    if (filter.IsBanned.HasValue)
    {
      query = query.Where(u => u.IsBanned == filter.IsBanned.Value);
    }

    var total = await query.CountAsync(cancellationToken);
    var ordered = ApplyUserSort(query, filter.Page);
    var rows = await ordered
      .Skip((filter.Page.SafePage - 1) * filter.Page.SafePerPage)
      .Take(filter.Page.SafePerPage)
      .Select(u => new
      {
        u.Id,
        u.FirebaseUid,
        u.Name,
        u.Email,
        u.Phone,
        u.Role,
        u.IsBanned,
        u.BannedAt,
        u.BanReason,
        IsDeleted = u.DeletedAt != null,
        u.CreatedAt,
        u.UpdatedAt
      })
      .ToListAsync(cancellationToken);

    var items = rows.Select(u => new AdminUserSummary(
      u.Id, u.FirebaseUid, u.Name, u.Email, u.Phone,
      EnumWire.ToWire(u.Role), u.IsBanned, u.BannedAt, u.BanReason,
      u.IsDeleted, u.CreatedAt, u.UpdatedAt)).ToList();

    return new PagedAdminResponse<AdminUserSummary>(items, total, filter.Page.SafePage, filter.Page.SafePerPage);
  }

  public async Task<AdminUserDetail?> GetUserDetailAsync(Guid userId, CancellationToken cancellationToken = default)
  {
    var user = await dbContext.Users.IgnoreQueryFilters().AsNoTracking()
      .Where(u => u.Id == userId)
      .Select(u => new
      {
        u.Id,
        u.FirebaseUid,
        u.Name,
        u.Email,
        u.Phone,
        u.AvatarUrl,
        u.VehicleType,
        u.PlateNumber,
        u.Role,
        u.IsBanned,
        u.BannedAt,
        u.BanReason,
        u.BannedBy,
        IsDeleted = u.DeletedAt != null,
        u.CreatedAt,
        u.UpdatedAt
      })
      .FirstOrDefaultAsync(cancellationToken);

    if (user is null) return null;

    var tripCount = await dbContext.Trips.AsNoTracking().CountAsync(t => t.OwnerId == userId, cancellationToken);
    var groupCount = await dbContext.GroupMembers.AsNoTracking().CountAsync(m => m.UserId == userId, cancellationToken);
    var alertCount = await dbContext.Alerts.AsNoTracking().CountAsync(a => a.UserId == userId, cancellationToken);
    var commentCount = await dbContext.TripComments.AsNoTracking().CountAsync(c => c.AuthorId == userId, cancellationToken);

    return new AdminUserDetail(
      user.Id, user.FirebaseUid, user.Name, user.Email, user.Phone,
      user.AvatarUrl, user.VehicleType, user.PlateNumber,
      EnumWire.ToWire(user.Role), user.IsBanned, user.BannedAt, user.BanReason, user.BannedBy,
      user.IsDeleted, tripCount, groupCount, alertCount, commentCount,
      user.CreatedAt, user.UpdatedAt);
  }

  public async Task<PagedAdminResponse<AdminTripSummary>> ListTripsAsync(AdminTripFilter filter, CancellationToken cancellationToken = default)
  {
    var trips = (filter.IncludeDeleted ? dbContext.Trips.IgnoreQueryFilters() : dbContext.Trips).AsNoTracking();
    var users = dbContext.Users.IgnoreQueryFilters().AsNoTracking();

    var query = from trip in trips
                join owner in users on trip.OwnerId equals owner.Id into ownerJoin
                from owner in ownerJoin.DefaultIfEmpty()
                select new { Trip = trip, OwnerName = owner != null ? owner.Name : "Unknown", OwnerEmail = owner != null ? owner.Email : null };

    if (!string.IsNullOrWhiteSpace(filter.Search))
    {
      var pattern = $"%{filter.Search.Trim()}%";
      query = query.Where(x =>
        EF.Functions.ILike(x.Trip.Title, pattern) ||
        EF.Functions.ILike(x.Trip.OriginName, pattern) ||
        EF.Functions.ILike(x.Trip.DestName, pattern) ||
        EF.Functions.ILike(x.OwnerName, pattern));
    }

    if (!string.IsNullOrWhiteSpace(filter.Status) && EnumWire.TryParse<TripStatus>(filter.Status, out var status))
    {
      query = query.Where(x => x.Trip.Status == status);
    }

    if (!string.IsNullOrWhiteSpace(filter.Visibility) && EnumWire.TryParse<TripVisibility>(filter.Visibility, out var visibility))
    {
      query = query.Where(x => x.Trip.Visibility == visibility);
    }

    if (filter.OwnerId.HasValue)
    {
      query = query.Where(x => x.Trip.OwnerId == filter.OwnerId.Value);
    }

    var total = await query.CountAsync(cancellationToken);
    var asc = filter.Page.IsAscending;
    var ordered = (filter.Page.SortBy?.ToLowerInvariant()) switch
    {
      "title" => asc ? query.OrderBy(x => x.Trip.Title).ThenBy(x => x.Trip.Id) : query.OrderByDescending(x => x.Trip.Title).ThenByDescending(x => x.Trip.Id),
      "distancekm" => asc ? query.OrderBy(x => x.Trip.DistanceKm).ThenBy(x => x.Trip.Id) : query.OrderByDescending(x => x.Trip.DistanceKm).ThenByDescending(x => x.Trip.Id),
      "status" => asc ? query.OrderBy(x => x.Trip.Status).ThenBy(x => x.Trip.Id) : query.OrderByDescending(x => x.Trip.Status).ThenByDescending(x => x.Trip.Id),
      _ => asc ? query.OrderBy(x => x.Trip.CreatedAt).ThenBy(x => x.Trip.Id) : query.OrderByDescending(x => x.Trip.CreatedAt).ThenByDescending(x => x.Trip.Id)
    };

    var rows = await ordered
      .Skip((filter.Page.SafePage - 1) * filter.Page.SafePerPage)
      .Take(filter.Page.SafePerPage)
      .Select(x => new
      {
        x.Trip.Id,
        x.Trip.OwnerId,
        x.OwnerName,
        x.OwnerEmail,
        x.Trip.Title,
        x.Trip.Status,
        x.Trip.Visibility,
        x.Trip.OriginName,
        x.Trip.DestName,
        x.Trip.DistanceKm,
        x.Trip.LikeCount,
        x.Trip.CommentCount,
        IsDeleted = x.Trip.DeletedAt != null,
        x.Trip.StartTime,
        x.Trip.EndTime,
        x.Trip.CreatedAt
      })
      .ToListAsync(cancellationToken);

    var items = rows.Select(r => new AdminTripSummary(
      r.Id, r.OwnerId, r.OwnerName, r.OwnerEmail, r.Title,
      EnumWire.ToWire(r.Status), EnumWire.ToWire(r.Visibility),
      r.OriginName, r.DestName, r.DistanceKm, r.LikeCount, r.CommentCount,
      r.IsDeleted, r.StartTime, r.EndTime, r.CreatedAt)).ToList();

    return new PagedAdminResponse<AdminTripSummary>(items, total, filter.Page.SafePage, filter.Page.SafePerPage);
  }

  public async Task<AdminTripSummary?> GetTripByIdAsync(Guid tripId, CancellationToken cancellationToken = default)
  {
    var row = await (from trip in dbContext.Trips.IgnoreQueryFilters().AsNoTracking()
                     where trip.Id == tripId
                     join owner in dbContext.Users.IgnoreQueryFilters().AsNoTracking() on trip.OwnerId equals owner.Id into ownerJoin
                     from owner in ownerJoin.DefaultIfEmpty()
                     select new
                     {
                       trip.Id,
                       trip.OwnerId,
                       OwnerName = owner != null ? owner.Name : "Unknown",
                       OwnerEmail = owner != null ? owner.Email : null,
                       trip.Title,
                       trip.Status,
                       trip.Visibility,
                       trip.OriginName,
                       trip.DestName,
                       trip.DistanceKm,
                       trip.LikeCount,
                       trip.CommentCount,
                       IsDeleted = trip.DeletedAt != null,
                       trip.StartTime,
                       trip.EndTime,
                       trip.CreatedAt
                     }).FirstOrDefaultAsync(cancellationToken);

    return row is null
      ? null
      : new AdminTripSummary(
          row.Id, row.OwnerId, row.OwnerName, row.OwnerEmail, row.Title,
          EnumWire.ToWire(row.Status), EnumWire.ToWire(row.Visibility),
          row.OriginName, row.DestName, row.DistanceKm, row.LikeCount, row.CommentCount,
          row.IsDeleted, row.StartTime, row.EndTime, row.CreatedAt);
  }

  public async Task<PagedAdminResponse<AdminGroupSummary>> ListGroupsAsync(AdminGroupFilter filter, CancellationToken cancellationToken = default)
  {
    var groups = (filter.IncludeDeleted ? dbContext.Groups.IgnoreQueryFilters() : dbContext.Groups).AsNoTracking();
    var users = dbContext.Users.IgnoreQueryFilters().AsNoTracking();

    var query = from grp in groups
                join leader in users on grp.LeaderId equals leader.Id into leaderJoin
                from leader in leaderJoin.DefaultIfEmpty()
                select new { Group = grp, LeaderName = leader != null ? leader.Name : "Unknown" };

    if (!string.IsNullOrWhiteSpace(filter.Search))
    {
      var pattern = $"%{filter.Search.Trim()}%";
      query = query.Where(x =>
        EF.Functions.ILike(x.Group.Name, pattern) ||
        EF.Functions.ILike(x.Group.Code, pattern) ||
        EF.Functions.ILike(x.LeaderName, pattern));
    }

    if (!string.IsNullOrWhiteSpace(filter.Status) && EnumWire.TryParse<GroupStatus>(filter.Status, out var status))
    {
      query = query.Where(x => x.Group.Status == status);
    }

    if (!string.IsNullOrWhiteSpace(filter.Visibility) && EnumWire.TryParse<GroupVisibility>(filter.Visibility, out var visibility))
    {
      query = query.Where(x => x.Group.Visibility == visibility);
    }

    var total = await query.CountAsync(cancellationToken);
    var asc = filter.Page.IsAscending;
    var ordered = (filter.Page.SortBy?.ToLowerInvariant()) switch
    {
      "name" => asc ? query.OrderBy(x => x.Group.Name).ThenBy(x => x.Group.Id) : query.OrderByDescending(x => x.Group.Name).ThenByDescending(x => x.Group.Id),
      "status" => asc ? query.OrderBy(x => x.Group.Status).ThenBy(x => x.Group.Id) : query.OrderByDescending(x => x.Group.Status).ThenByDescending(x => x.Group.Id),
      _ => asc ? query.OrderBy(x => x.Group.CreatedAt).ThenBy(x => x.Group.Id) : query.OrderByDescending(x => x.Group.CreatedAt).ThenByDescending(x => x.Group.Id)
    };

    var rows = await ordered
      .Skip((filter.Page.SafePage - 1) * filter.Page.SafePerPage)
      .Take(filter.Page.SafePerPage)
      .Select(x => new
      {
        x.Group.Id,
        x.Group.LeaderId,
        x.LeaderName,
        x.Group.Name,
        x.Group.Code,
        x.Group.Status,
        x.Group.Visibility,
        MemberCount = x.Group.Members.Count,
        x.Group.MaxMembers,
        x.Group.OriginName,
        x.Group.DestName,
        IsDeleted = x.Group.DeletedAt != null,
        x.Group.DepartAt,
        x.Group.CreatedAt
      })
      .ToListAsync(cancellationToken);

    var items = rows.Select(r => new AdminGroupSummary(
      r.Id, r.LeaderId, r.LeaderName, r.Name, r.Code,
      EnumWire.ToWire(r.Status), EnumWire.ToWire(r.Visibility),
      r.MemberCount, r.MaxMembers, r.OriginName, r.DestName,
      r.IsDeleted, r.DepartAt, r.CreatedAt)).ToList();

    return new PagedAdminResponse<AdminGroupSummary>(items, total, filter.Page.SafePage, filter.Page.SafePerPage);
  }

  public async Task<AdminGroupSummary?> GetGroupByIdAsync(Guid groupId, CancellationToken cancellationToken = default)
  {
    var row = await (from grp in dbContext.Groups.IgnoreQueryFilters().AsNoTracking()
                     where grp.Id == groupId
                     join leader in dbContext.Users.IgnoreQueryFilters().AsNoTracking() on grp.LeaderId equals leader.Id into leaderJoin
                     from leader in leaderJoin.DefaultIfEmpty()
                     select new
                     {
                       grp.Id,
                       grp.LeaderId,
                       LeaderName = leader != null ? leader.Name : "Unknown",
                       grp.Name,
                       grp.Code,
                       grp.Status,
                       grp.Visibility,
                       MemberCount = grp.Members.Count,
                       grp.MaxMembers,
                       grp.OriginName,
                       grp.DestName,
                       IsDeleted = grp.DeletedAt != null,
                       grp.DepartAt,
                       grp.CreatedAt
                     }).FirstOrDefaultAsync(cancellationToken);

    return row is null
      ? null
      : new AdminGroupSummary(
          row.Id, row.LeaderId, row.LeaderName, row.Name, row.Code,
          EnumWire.ToWire(row.Status), EnumWire.ToWire(row.Visibility),
          row.MemberCount, row.MaxMembers, row.OriginName, row.DestName,
          row.IsDeleted, row.DepartAt, row.CreatedAt);
  }

  public async Task<PagedAdminResponse<AdminAlertSummary>> ListAlertsAsync(AdminAlertFilter filter, CancellationToken cancellationToken = default)
  {
    var query = from alert in dbContext.Alerts.AsNoTracking()
                join user in dbContext.Users.IgnoreQueryFilters().AsNoTracking() on alert.UserId equals user.Id into userJoin
                from user in userJoin.DefaultIfEmpty()
                join trip in dbContext.Trips.IgnoreQueryFilters().AsNoTracking() on alert.TripId equals trip.Id into tripJoin
                from trip in tripJoin.DefaultIfEmpty()
                select new
                {
                  Alert = alert,
                  UserName = user != null ? user.Name : "Unknown",
                  UserPhone = user != null ? user.Phone : null,
                  TripTitle = trip != null ? trip.Title : "Unknown"
                };

    if (!string.IsNullOrWhiteSpace(filter.Search))
    {
      var pattern = $"%{filter.Search.Trim()}%";
      query = query.Where(x => EF.Functions.ILike(x.UserName, pattern) || EF.Functions.ILike(x.TripTitle, pattern));
    }

    if (filter.OpenOnly == true)
    {
      query = query.Where(x => x.Alert.Status == AlertStatus.Pending || x.Alert.Status == AlertStatus.Sent);
    }

    if (!string.IsNullOrWhiteSpace(filter.Status) && EnumWire.TryParse<AlertStatus>(filter.Status, out var status))
    {
      query = query.Where(x => x.Alert.Status == status);
    }

    if (!string.IsNullOrWhiteSpace(filter.Type) && EnumWire.TryParse<AlertType>(filter.Type, out var type))
    {
      query = query.Where(x => x.Alert.Type == type);
    }

    var total = await query.CountAsync(cancellationToken);
    var asc = filter.Page.IsAscending;
    var ordered = (filter.Page.SortBy?.ToLowerInvariant()) switch
    {
      "status" => asc ? query.OrderBy(x => x.Alert.Status).ThenBy(x => x.Alert.Id) : query.OrderByDescending(x => x.Alert.Status).ThenByDescending(x => x.Alert.Id),
      "type" => asc ? query.OrderBy(x => x.Alert.Type).ThenBy(x => x.Alert.Id) : query.OrderByDescending(x => x.Alert.Type).ThenByDescending(x => x.Alert.Id),
      _ => asc ? query.OrderBy(x => x.Alert.CreatedAt).ThenBy(x => x.Alert.Id) : query.OrderByDescending(x => x.Alert.CreatedAt).ThenByDescending(x => x.Alert.Id)
    };

    var rows = await ordered
      .Skip((filter.Page.SafePage - 1) * filter.Page.SafePerPage)
      .Take(filter.Page.SafePerPage)
      .Select(x => new
      {
        x.Alert.Id,
        x.Alert.TripId,
        x.TripTitle,
        x.Alert.UserId,
        x.UserName,
        x.UserPhone,
        x.Alert.Type,
        x.Alert.Status,
        x.Alert.Lat,
        x.Alert.Lng,
        x.Alert.Battery,
        x.Alert.RepeatCount,
        x.Alert.ResolvedBy,
        x.Alert.ResolvedAt,
        x.Alert.Simulation,
        x.Alert.CreatedAt
      })
      .ToListAsync(cancellationToken);

    var items = rows.Select(r => new AdminAlertSummary(
      r.Id, r.TripId, r.TripTitle, r.UserId, r.UserName, r.UserPhone,
      EnumWire.ToWire(r.Type), EnumWire.ToWire(r.Status),
      r.Lat, r.Lng, r.Battery, r.RepeatCount,
      r.ResolvedBy is { } resolvedBy ? EnumWire.ToWire(resolvedBy) : null,
      r.ResolvedAt,
      r.Simulation is { } simulation ? EnumWire.ToWire(simulation) : null,
      r.CreatedAt)).ToList();

    return new PagedAdminResponse<AdminAlertSummary>(items, total, filter.Page.SafePage, filter.Page.SafePerPage);
  }

  public async Task<AdminAlertSummary?> GetAlertByIdAsync(Guid alertId, CancellationToken cancellationToken = default)
  {
    var row = await (from alert in dbContext.Alerts.AsNoTracking()
                     where alert.Id == alertId
                     join user in dbContext.Users.IgnoreQueryFilters().AsNoTracking() on alert.UserId equals user.Id into userJoin
                     from user in userJoin.DefaultIfEmpty()
                     join trip in dbContext.Trips.IgnoreQueryFilters().AsNoTracking() on alert.TripId equals trip.Id into tripJoin
                     from trip in tripJoin.DefaultIfEmpty()
                     select new
                     {
                       alert.Id,
                       alert.TripId,
                       TripTitle = trip != null ? trip.Title : "Unknown",
                       alert.UserId,
                       UserName = user != null ? user.Name : "Unknown",
                       UserPhone = user != null ? user.Phone : null,
                       alert.Type,
                       alert.Status,
                       alert.Lat,
                       alert.Lng,
                       alert.Battery,
                       alert.RepeatCount,
                       alert.ResolvedBy,
                       alert.ResolvedAt,
                       alert.Simulation,
                       alert.CreatedAt
                     }).FirstOrDefaultAsync(cancellationToken);

    return row is null
      ? null
      : new AdminAlertSummary(
          row.Id, row.TripId, row.TripTitle, row.UserId, row.UserName, row.UserPhone,
          EnumWire.ToWire(row.Type), EnumWire.ToWire(row.Status),
          row.Lat, row.Lng, row.Battery, row.RepeatCount,
          row.ResolvedBy is { } resolvedBy ? EnumWire.ToWire(resolvedBy) : null,
          row.ResolvedAt,
          row.Simulation is { } simulation ? EnumWire.ToWire(simulation) : null,
          row.CreatedAt);
  }

  public async Task<PagedAdminResponse<AdminCommentSummary>> ListCommentsAsync(AdminCommentFilter filter, CancellationToken cancellationToken = default)
  {
    var comments = (filter.IncludeDeleted ? dbContext.TripComments.IgnoreQueryFilters() : dbContext.TripComments).AsNoTracking();
    var query = from comment in comments
                join author in dbContext.Users.IgnoreQueryFilters().AsNoTracking() on comment.AuthorId equals author.Id into authorJoin
                from author in authorJoin.DefaultIfEmpty()
                join trip in dbContext.Trips.IgnoreQueryFilters().AsNoTracking() on comment.TripId equals trip.Id into tripJoin
                from trip in tripJoin.DefaultIfEmpty()
                select new
                {
                  Comment = comment,
                  AuthorName = author != null ? author.Name : "Unknown",
                  TripTitle = trip != null ? trip.Title : "Unknown"
                };

    if (!string.IsNullOrWhiteSpace(filter.Search))
    {
      var pattern = $"%{filter.Search.Trim()}%";
      query = query.Where(x => EF.Functions.ILike(x.Comment.Content, pattern) || EF.Functions.ILike(x.AuthorName, pattern));
    }

    if (filter.TripId.HasValue) query = query.Where(x => x.Comment.TripId == filter.TripId.Value);
    if (filter.AuthorId.HasValue) query = query.Where(x => x.Comment.AuthorId == filter.AuthorId.Value);

    var total = await query.CountAsync(cancellationToken);
    var ordered = filter.Page.IsAscending
      ? query.OrderBy(x => x.Comment.CreatedAt).ThenBy(x => x.Comment.Id)
      : query.OrderByDescending(x => x.Comment.CreatedAt).ThenByDescending(x => x.Comment.Id);

    var items = await ordered
      .Skip((filter.Page.SafePage - 1) * filter.Page.SafePerPage)
      .Take(filter.Page.SafePerPage)
      .Select(x => new AdminCommentSummary(
        x.Comment.Id,
        x.Comment.TripId,
        x.TripTitle,
        x.Comment.AuthorId,
        x.AuthorName,
        x.Comment.ParentCommentId,
        x.Comment.Content,
        x.Comment.DeletedAt != null,
        x.Comment.CreatedAt))
      .ToListAsync(cancellationToken);

    return new PagedAdminResponse<AdminCommentSummary>(items, total, filter.Page.SafePage, filter.Page.SafePerPage);
  }

  public async Task<PagedAdminResponse<AdminAuditLogSummary>> ListAuditLogsAsync(AdminAuditLogFilter filter, CancellationToken cancellationToken = default)
  {
    var query = from log in dbContext.AdminAuditLogs.AsNoTracking()
                join actor in dbContext.Users.IgnoreQueryFilters().AsNoTracking() on log.ActorUserId equals actor.Id into actorJoin
                from actor in actorJoin.DefaultIfEmpty()
                select new
                {
                  Log = log,
                  ActorName = actor != null ? actor.Name : null,
                  ActorEmail = actor != null ? actor.Email : null
                };

    if (!string.IsNullOrWhiteSpace(filter.Search))
    {
      var pattern = $"%{filter.Search.Trim()}%";
      query = query.Where(x =>
        EF.Functions.ILike(x.Log.Summary, pattern) ||
        EF.Functions.ILike(x.Log.Action, pattern) ||
        (x.Log.TargetId != null && EF.Functions.ILike(x.Log.TargetId, pattern)));
    }

    if (!string.IsNullOrWhiteSpace(filter.Action)) query = query.Where(x => x.Log.Action == filter.Action.Trim());
    if (!string.IsNullOrWhiteSpace(filter.TargetType)) query = query.Where(x => x.Log.TargetType == filter.TargetType.Trim());
    if (filter.ActorUserId.HasValue) query = query.Where(x => x.Log.ActorUserId == filter.ActorUserId.Value);

    var total = await query.CountAsync(cancellationToken);
    var ordered = filter.Page.IsAscending
      ? query.OrderBy(x => x.Log.CreatedAt).ThenBy(x => x.Log.Id)
      : query.OrderByDescending(x => x.Log.CreatedAt).ThenByDescending(x => x.Log.Id);

    var items = await ordered
      .Skip((filter.Page.SafePage - 1) * filter.Page.SafePerPage)
      .Take(filter.Page.SafePerPage)
      .Select(x => new AdminAuditLogSummary(
        x.Log.Id, x.Log.ActorUserId, x.ActorName, x.ActorEmail,
        x.Log.Action, x.Log.TargetType, x.Log.TargetId,
        x.Log.Summary, x.Log.MetadataJson, x.Log.CreatedAt))
      .ToListAsync(cancellationToken);

    return new PagedAdminResponse<AdminAuditLogSummary>(items, total, filter.Page.SafePage, filter.Page.SafePerPage);
  }

  public Task<AdminAuditLogSummary?> GetAuditLogByIdAsync(Guid auditLogId, CancellationToken cancellationToken = default) =>
    (from log in dbContext.AdminAuditLogs.AsNoTracking()
     where log.Id == auditLogId
     join actor in dbContext.Users.IgnoreQueryFilters().AsNoTracking() on log.ActorUserId equals actor.Id into actorJoin
     from actor in actorJoin.DefaultIfEmpty()
     select new AdminAuditLogSummary(
       log.Id, log.ActorUserId, actor != null ? actor.Name : null, actor != null ? actor.Email : null,
       log.Action, log.TargetType, log.TargetId,
       log.Summary, log.MetadataJson, log.CreatedAt))
    .FirstOrDefaultAsync(cancellationToken);

  private static IQueryable<User> ApplyUserSort(IQueryable<User> query, AdminPageQuery page)
  {
    var asc = page.IsAscending;
    return (page.SortBy?.ToLowerInvariant()) switch
    {
      "name" => asc ? query.OrderBy(u => u.Name).ThenBy(u => u.Id) : query.OrderByDescending(u => u.Name).ThenByDescending(u => u.Id),
      "email" => asc ? query.OrderBy(u => u.Email).ThenBy(u => u.Id) : query.OrderByDescending(u => u.Email).ThenByDescending(u => u.Id),
      "role" => asc ? query.OrderBy(u => u.Role).ThenBy(u => u.Id) : query.OrderByDescending(u => u.Role).ThenByDescending(u => u.Id),
      "isbanned" => asc ? query.OrderBy(u => u.IsBanned).ThenBy(u => u.Id) : query.OrderByDescending(u => u.IsBanned).ThenByDescending(u => u.Id),
      _ => asc ? query.OrderBy(u => u.CreatedAt).ThenBy(u => u.Id) : query.OrderByDescending(u => u.CreatedAt).ThenByDescending(u => u.Id)
    };
  }
}
