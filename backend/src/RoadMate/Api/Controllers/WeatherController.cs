using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using RoadMate.Api.Http;
using RoadMate.Application.Weather.Interfaces;
using RoadMate.Domain.Common;

namespace RoadMate.Api.Controllers;

/// <remarks>Nguồn Open-Meteo (không cần key). Dự báo được cache theo ô lưới ~11 km trong Weather:CacheMinutes phút.</remarks>
[EnableRateLimiting("maps")]
public class WeatherController(IWeatherService weatherService) : ApiControllerBase
{
  /// <summary>Thời tiết hiện tại, dự báo vài giờ tới và cảnh báo (mưa to/gió mạnh/giông) tại một điểm.</summary>
  [HttpGet("weather")]
  public async Task<IActionResult> Get([FromQuery(Name = "lat")] double? latitude, [FromQuery(Name = "lng")] double? longitude, CancellationToken cancellationToken)
  {
    if (!latitude.HasValue || !longitude.HasValue)
    {
      return Errors.InvalidLocation.ToProblem(HttpContext);
    }
    return Handle(await weatherService.GetAsync(latitude.Value, longitude.Value, cancellationToken));
  }

  /// <summary>Thời tiết theo từng điểm trên tuyến (điểm đi, điểm dừng, điểm đến).</summary>
  [HttpGet("trips/{id:guid}/weather")]
  public async Task<IActionResult> ForTrip([FromRoute(Name = "id")] Guid tripId, CancellationToken cancellationToken) => Handle(await weatherService.GetForTripAsync(UserId, tripId, cancellationToken));
}
