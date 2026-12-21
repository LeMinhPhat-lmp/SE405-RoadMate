using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Domain.Admin;

namespace RoadMate.Infrastructure.Persistence.Repositories;

public sealed class AdminAuditLogRepository(AppDbContext dbContext)
  : RepositoryBase<AdminAuditLog>(dbContext), IAdminAuditLogRepository;
