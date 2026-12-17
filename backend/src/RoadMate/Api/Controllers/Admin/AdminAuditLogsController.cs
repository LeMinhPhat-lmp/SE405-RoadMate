using Microsoft.AspNetCore.Mvc;
using RoadMate.Application.Admin.DTOs.Responses;
using RoadMate.Application.Admin.Interfaces;

namespace RoadMate.Api.Controllers.Admin;

public sealed class AdminAuditLogsController(IAdminAuditLogService auditLogService) : AdminControllerBase
{
  [HttpGet("audit-logs")]
  public async Task<IActionResult> ListAuditLogs(
    [FromQuery] int page = 1,
    [FromQuery] int perPage = 25,
    [FromQuery] string? sortBy = null,
    [FromQuery] string? sortOrder = "DESC",
    [FromQuery] string? search = null,
    [FromQuery] string? action = null,
    [FromQuery] string? targetType = null,
    [FromQuery] Guid? actorUserId = null,
    CancellationToken cancellationToken = default) =>
    Handle(await auditLogService.ListAuditLogsAsync(
      new AdminAuditLogFilter(new AdminPageQuery(page, perPage, sortBy, sortOrder), search, action, targetType, actorUserId),
      cancellationToken));

  [HttpGet("audit-logs/{id:guid}")]
  public async Task<IActionResult> GetAuditLog([FromRoute] Guid id, CancellationToken cancellationToken) =>
    Handle(await auditLogService.GetAuditLogAsync(id, cancellationToken));
}
