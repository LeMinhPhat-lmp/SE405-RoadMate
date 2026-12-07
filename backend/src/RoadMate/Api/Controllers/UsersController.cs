using Microsoft.AspNetCore.Mvc;
using RoadMate.Application.Accounts.Interfaces;

namespace RoadMate.Api.Controllers;

public sealed class UsersController(IUserProfileService userProfileService) : ApiControllerBase
{
  [HttpGet("users/{id:guid}")]
  public async Task<IActionResult> GetProfile(
    [FromRoute(Name = "id")] Guid userId,
    CancellationToken cancellationToken) =>
    Handle(await userProfileService.GetProfileAsync(UserId, userId, cancellationToken));

  [HttpGet("users/{id:guid}/trips")]
  public async Task<IActionResult> ListPublicTrips(
    [FromRoute(Name = "id")] Guid userId,
    [FromQuery] string? sort,
    [FromQuery] string? cursor,
    [FromQuery] int? limit,
    CancellationToken cancellationToken) =>
    Handle(await userProfileService.ListPublicTripsAsync(UserId, userId, sort, cursor, limit, cancellationToken));
}
