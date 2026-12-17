namespace RoadMate.Application.Admin.DTOs.Requests;

public sealed record UpdateUserRoleRequest(string Role);

public sealed record BanUserRequest(string? Reason);

public sealed record AdminModerationReasonRequest(string? Reason);

public sealed record AdminResolveAlertRequest(string Status, string? Note);
