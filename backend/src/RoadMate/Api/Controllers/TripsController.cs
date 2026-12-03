using Microsoft.AspNetCore.Mvc;
using RoadMate.Application.Trips.Interfaces;
using RoadMate.Application.Trips.DTOs.Requests;

namespace RoadMate.Api.Controllers;

public class TripsController(ITripService tripService) : ApiControllerBase
{
  [HttpGet("trips")]
  public async Task<IActionResult> List([FromQuery] string? status, CancellationToken cancellationToken) => Handle(await tripService.ListAsync(UserId, status, cancellationToken));

  [HttpGet("trips/paged")]
  public async Task<IActionResult> ListPaged([FromQuery] string? status, [FromQuery] string? cursor, [FromQuery] int? limit, CancellationToken cancellationToken) =>
    Handle(await tripService.ListPageAsync(UserId, status, cursor, limit, cancellationToken));

  [HttpPost("trips")]
  public async Task<IActionResult> Create(TripUpsertRequest request, CancellationToken cancellationToken) => HandleCreated(await tripService.CreateAsync(UserId, request, cancellationToken));

  [HttpGet("trips/{id:guid}")]
  public async Task<IActionResult> Get([FromRoute(Name = "id")] Guid tripId, CancellationToken cancellationToken) => Handle(await tripService.GetAsync(UserId, tripId, cancellationToken));

  [HttpPut("trips/{id:guid}")]
  public async Task<IActionResult> Update([FromRoute(Name = "id")] Guid tripId, TripUpsertRequest request, CancellationToken cancellationToken) => Handle(await tripService.UpdateAsync(UserId, tripId, request, cancellationToken));

  [HttpDelete("trips/{id:guid}")]
  public async Task<IActionResult> Delete([FromRoute(Name = "id")] Guid tripId, CancellationToken cancellationToken) => Handle(await tripService.DeleteAsync(UserId, tripId, cancellationToken));
}
