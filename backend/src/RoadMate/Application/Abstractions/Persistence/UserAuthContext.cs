using RoadMate.Domain.Users;

namespace RoadMate.Application.Abstractions.Persistence;

public sealed record UserAuthContext(Guid Id, UserRole Role, bool IsBanned, string? BanReason);
