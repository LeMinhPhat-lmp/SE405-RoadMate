using Microsoft.AspNetCore.Mvc;
using RoadMate.Application.Admin.Interfaces;

namespace RoadMate.Api.Controllers.Admin;

public sealed class AdminDashboardController(IAdminDashboardService dashboardService) : AdminControllerBase
{
  [HttpGet("dashboard")]
  public async Task<IActionResult> GetDashboard(CancellationToken cancellationToken) =>
    Handle(await dashboardService.GetDashboardAsync(cancellationToken));
}
