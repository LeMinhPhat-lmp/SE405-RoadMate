using Microsoft.AspNetCore.Mvc;
using RoadMate.Application.Admin.DTOs.Requests;
using RoadMate.Application.Admin.DTOs.Responses;
using RoadMate.Application.Admin.Interfaces;

namespace RoadMate.Api.Controllers.Admin;

public sealed class AdminAlertsController(IAdminAlertService alertService) : AdminControllerBase
{
  [HttpGet("alerts")]
  public async Task<IActionResult> ListAlerts(
    [FromQuery] int page = 1,
    [FromQuery] int perPage = 25,
    [FromQuery] string? sortBy = null,
    [FromQuery] string? sortOrder = "DESC",
    [FromQuery] string? search = null,
    [FromQuery] string? status = null,
    [FromQuery] string? type = null,
    [FromQuery] bool? openOnly = null,
    CancellationToken cancellationToken = default) =>
    Handle(await alertService.ListAlertsAsync(
      new AdminAlertFilter(new AdminPageQuery(page, perPage, sortBy, sortOrder), search, status, type, openOnly),
      cancellationToken));

  [HttpGet("alerts/{id:guid}")]
  public async Task<IActionResult> GetAlert([FromRoute] Guid id, CancellationToken cancellationToken) =>
    Handle(await alertService.GetAlertAsync(id, cancellationToken));

  [HttpPost("alerts/{id:guid}/resolve")]
  public async Task<IActionResult> ResolveAlert([FromRoute] Guid id, [FromBody] AdminResolveAlertRequest request, CancellationToken cancellationToken) =>
    Handle(await alertService.ResolveAlertAsync(UserId, id, request, cancellationToken));
}
