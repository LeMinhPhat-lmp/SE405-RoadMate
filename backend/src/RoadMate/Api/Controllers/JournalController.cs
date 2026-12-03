using Microsoft.AspNetCore.Mvc;
using RoadMate.Application.Journal.Interfaces;

namespace RoadMate.Api.Controllers;

public class JournalController(IJournalService journalService) : ApiControllerBase
{
  [HttpGet("trips/{id:guid}/journal")]
  public async Task<IActionResult> Get([FromRoute(Name = "id")] Guid tripId, [FromQuery(Name = "tzOffset")] int timezoneOffsetHours = 7, CancellationToken cancellationToken = default) =>
    Handle(await journalService.GetJournalAsync(UserId, tripId, Math.Clamp(timezoneOffsetHours, -12, 14), cancellationToken));
}
