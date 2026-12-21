using Microsoft.AspNetCore.Mvc;
using RoadMate.Application.Admin.DTOs.Requests;
using RoadMate.Application.Admin.DTOs.Responses;
using RoadMate.Application.Admin.Interfaces;

namespace RoadMate.Api.Controllers.Admin;

public sealed class AdminTripsController(IAdminModerationService moderationService) : AdminControllerBase
{
  [HttpGet("trips")]
  public async Task<IActionResult> ListTrips(
    [FromQuery] int page = 1,
    [FromQuery] int perPage = 25,
    [FromQuery] string? sortBy = null,
    [FromQuery] string? sortOrder = "DESC",
    [FromQuery] string? search = null,
    [FromQuery] string? status = null,
    [FromQuery] string? visibility = null,
    [FromQuery] Guid? ownerId = null,
    [FromQuery] bool includeDeleted = false,
    CancellationToken cancellationToken = default) =>
    Handle(await moderationService.ListTripsAsync(
      new AdminTripFilter(new AdminPageQuery(page, perPage, sortBy, sortOrder), search, status, visibility, ownerId, includeDeleted),
      cancellationToken));

  [HttpGet("trips/{id:guid}")]
  public async Task<IActionResult> GetTrip([FromRoute] Guid id, CancellationToken cancellationToken) =>
    Handle(await moderationService.GetTripAsync(id, cancellationToken));

  [HttpPost("trips/{id:guid}/unpublish")]
  public async Task<IActionResult> UnpublishTrip([FromRoute] Guid id, [FromBody] AdminModerationReasonRequest? request, CancellationToken cancellationToken) =>
    Handle(await moderationService.UnpublishTripAsync(UserId, id, request?.Reason, cancellationToken));

  [HttpDelete("trips/{id:guid}")]
  public async Task<IActionResult> DeleteTrip([FromRoute] Guid id, [FromQuery] string? reason = null, CancellationToken cancellationToken = default) =>
    Handle(await moderationService.DeleteTripAsync(UserId, id, reason, cancellationToken));

  [HttpPost("trips/{id:guid}/restore")]
  public async Task<IActionResult> RestoreTrip([FromRoute] Guid id, CancellationToken cancellationToken) =>
    Handle(await moderationService.RestoreTripAsync(UserId, id, cancellationToken));
}
