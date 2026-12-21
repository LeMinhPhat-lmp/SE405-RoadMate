using Microsoft.AspNetCore.Mvc;
using RoadMate.Application.Admin.DTOs.Requests;
using RoadMate.Application.Admin.DTOs.Responses;
using RoadMate.Application.Admin.Interfaces;

namespace RoadMate.Api.Controllers.Admin;

public sealed class AdminUsersController(IAdminUserService userService) : AdminControllerBase
{
  [HttpGet("users")]
  public async Task<IActionResult> ListUsers(
    [FromQuery] int page = 1,
    [FromQuery] int perPage = 25,
    [FromQuery] string? sortBy = null,
    [FromQuery] string? sortOrder = "DESC",
    [FromQuery] string? search = null,
    [FromQuery] string? role = null,
    [FromQuery] bool? isBanned = null,
    [FromQuery] bool includeDeleted = false,
    CancellationToken cancellationToken = default) =>
    Handle(await userService.ListUsersAsync(
      new AdminUserFilter(new AdminPageQuery(page, perPage, sortBy, sortOrder), search, role, isBanned, includeDeleted),
      cancellationToken));

  [HttpGet("users/{id:guid}")]
  public async Task<IActionResult> GetUser([FromRoute] Guid id, CancellationToken cancellationToken) =>
    Handle(await userService.GetUserDetailAsync(id, cancellationToken));

  [HttpPatch("users/{id:guid}/role")]
  public async Task<IActionResult> UpdateRole([FromRoute] Guid id, [FromBody] UpdateUserRoleRequest request, CancellationToken cancellationToken) =>
    Handle(await userService.UpdateRoleAsync(UserId, id, request, cancellationToken));

  [HttpPost("users/{id:guid}/ban")]
  public async Task<IActionResult> BanUser([FromRoute] Guid id, [FromBody] BanUserRequest? request, CancellationToken cancellationToken) =>
    Handle(await userService.BanUserAsync(UserId, id, request ?? new BanUserRequest(null), cancellationToken));

  [HttpPost("users/{id:guid}/unban")]
  public async Task<IActionResult> UnbanUser([FromRoute] Guid id, CancellationToken cancellationToken) =>
    Handle(await userService.UnbanUserAsync(UserId, id, cancellationToken));
}
