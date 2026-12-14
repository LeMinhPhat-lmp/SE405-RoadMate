using System.Text.Json;
using System.Text.RegularExpressions;
using RoadMate.Domain.Common;
using RoadMate.Application.Common;
using RoadMate.Application.Shared;
using System.Text;
using Microsoft.Extensions.Options;
using RoadMate.Application.Maps.DTOs.Responses;
using RoadMate.Application.Maps.DTOs.Requests;
using RoadMate.Application.Abstractions.Maps;
using RoadMate.Application.Maps.Interfaces;

namespace RoadMate.Application.Maps.Implements;

public partial class RoutingService(IMapGateway mapGateway, IOptions<MapOptions> mapOptions) : IRoutingService
{
  public const int MaxWaypoints = 20;
  public const int MaxMatrixOrigins = 10;
  public const int MaxMatrixDestinations = 25;

  // Goong Directions V2 KHÔNG có tham số tránh cao tốc/thu phí → xin nhiều tuyến (alternatives) và chọn tuyến
  // không có từ khoá tương ứng trong hướng dẫn rẽ. Đây là heuristic dựa trên chữ, nên luôn kèm cảnh báo khi không tránh được.
  [GeneratedRegex(@"cao\s*tốc|cao\s*toc", RegexOptions.IgnoreCase)] private static partial Regex HighwayRegex();
  [GeneratedRegex(@"thu\s*phí|thu\s*phi|\bBOT\b", RegexOptions.IgnoreCase)] private static partial Regex TollRegex();

  public async Task<Result<DirectionsResponse>> DirectionsAsync(DirectionsRequest request, CancellationToken cancellationToken)
  {
    var waypoints = request.Waypoints ?? [];
    var routePoints = new List<LatLng> { request.Origin };
    routePoints.AddRange(waypoints);
    routePoints.Add(request.Destination);

    var settings = mapOptions.Value;
    var resolvedVehicleResult = VehicleMap.Resolve(request.Vehicle, settings);
    if (resolvedVehicleResult.IsFailure) return resolvedVehicleResult.Error;

    // Các chặng độc lập nhau → chạy song song (giới hạn số request đồng thời để không dính rate limit của Goong).
    // Nếu một chặng lỗi (đặc biệt 401/403/429 hoặc không có đường), huỷ ngay các chặng còn lại để tránh khuếch đại chi phí.
    using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
    using var concurrencySemaphore = new SemaphoreSlim(Math.Clamp(settings.MaxParallelRequests, 1, 8));
    var legTasks = Enumerable.Range(0, routePoints.Count - 1).Select(async legIndex =>
    {
      try
      {
        await concurrencySemaphore.WaitAsync(linkedCts.Token);
        try
        {
          var legResult = await RouteLegAsync(routePoints[legIndex], routePoints[legIndex + 1], resolvedVehicleResult.Value, request.AvoidHighway, request.AvoidToll, legIndex, routePoints.Count - 2, linkedCts.Token);
          if (legResult.IsFailure) linkedCts.Cancel();
          return legResult;
        }
        finally { concurrencySemaphore.Release(); }
      }
      catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
      {
        return (Result<LegResult>)Error.External("MAP_CANCELLED", "Yêu cầu bị huỷ do một chặng khác thất bại.");
      }
    }).ToArray();
    var legResults = await Task.WhenAll(legTasks);
    var failedLegResult = legResults.FirstOrDefault(legResult => legResult.IsFailure && legResult.Error.Code != "MAP_CANCELLED")
      ?? legResults.FirstOrDefault(legResult => legResult.IsFailure);
    if (failedLegResult is not null) return failedLegResult.Error;

    var combinedPoints = new List<(double Lat, double Lng)>();
    var combinedSteps = new List<StepResponse>();
    var legResponses = new List<LegResponse>();
    var routeWarnings = new List<RouteWarningResponse>();
    double totalDistanceMeters = 0; int totalDurationSeconds = 0;
    foreach (var legResult in legResults.Select(result => result.Value))
    {
      var routeCandidate = legResult.Route;
      var decodedPoints = routeCandidate.Points.ToList();
      if (combinedPoints.Count > 0 && decodedPoints.Count > 0) decodedPoints.RemoveAt(0);   // điểm đầu chặng sau trùng điểm cuối chặng trước
      combinedPoints.AddRange(decodedPoints);
      combinedSteps.AddRange(routeCandidate.Steps);
      legResponses.Add(new LegResponse(Math.Round(routeCandidate.DistanceM / 1000, 2), (int)Math.Ceiling(routeCandidate.DurationS / 60.0), routeCandidate.StartAddress, routeCandidate.EndAddress));
      routeWarnings.AddRange(legResult.Warnings);
      totalDistanceMeters += routeCandidate.DistanceM; totalDurationSeconds += routeCandidate.DurationS;
    }

    BoundsResponse? routeBounds = combinedPoints.Count == 0 ? null : new BoundsResponse(
      new LatLng(combinedPoints.Max(point => point.Lat), combinedPoints.Max(point => point.Lng)), new LatLng(combinedPoints.Min(point => point.Lat), combinedPoints.Min(point => point.Lng)));
    return new DirectionsResponse(PolylineCodec.Encode(combinedPoints), Math.Round(totalDistanceMeters / 1000, 2), (int)Math.Ceiling(totalDurationSeconds / 60.0), combinedSteps, legResponses, routeBounds, routeWarnings);
  }

  private async Task<Result<LegResult>> RouteLegAsync(LatLng originPoint, LatLng destinationPoint, string vehicleType, bool shouldAvoidHighway, bool shouldAvoidToll, int legIndex, int lastLegIndex, CancellationToken cancellationToken)
  {
    var shouldRequestAlternatives = shouldAvoidHighway || shouldAvoidToll;
    var mapQuery = new MapQuery().AddLatLng("origin", originPoint.Lat, originPoint.Lng).AddLatLng("destination", destinationPoint.Lat, destinationPoint.Lng)
      .Add("vehicle", vehicleType).AddIf(shouldRequestAlternatives, "alternatives", "true");
    var responseResult = await mapGateway.GetAsync("v2/direction", mapQuery, cancellationToken);
    if (responseResult.IsFailure) return responseResult.Error;

    var routeCandidates = responseResult.Value.GetArray("routes").Select(routeElement => ParseRoute(routeElement, legIndex < lastLegIndex, legIndex + 1)).OfType<RouteCandidate>().ToList();
    if (routeCandidates.Count == 0) return Error.NotFound("NO_ROUTE", "Không tìm được đường đi giữa các điểm.");

    var selectedCandidate = routeCandidates[0];
    var routeWarnings = new List<RouteWarningResponse>();
    if (shouldRequestAlternatives)
    {
      var preferredCandidate = routeCandidates.FirstOrDefault(candidate => !(shouldAvoidHighway && candidate.HasHighway) && !(shouldAvoidToll && candidate.HasToll));
      if (preferredCandidate is not null) selectedCandidate = preferredCandidate;
      else
      {
        if (shouldAvoidHighway && selectedCandidate.HasHighway)
          routeWarnings.Add(new("ROUTE_HAS_HIGHWAY", $"Chặng {legIndex + 1} có thể đi qua cao tốc (nhiều đoạn cấm xe máy), không tìm được tuyến thay thế."));
        if (shouldAvoidToll && selectedCandidate.HasToll)
          routeWarnings.Add(new("ROUTE_HAS_TOLL", $"Chặng {legIndex + 1} có thể có trạm thu phí, không tìm được tuyến thay thế."));
      }
    }
    foreach (var providerWarning in selectedCandidate.ProviderWarnings) routeWarnings.Add(new("PROVIDER_WARNING", providerWarning));
    return new LegResult(selectedCandidate, routeWarnings);
  }

  private static RouteCandidate? ParseRoute(JsonElement routeElement, bool isIntermediateLeg, int stopNumber)
  {
    var encodedPolyline = routeElement.GetPath("overview_polyline")?.GetStringOrNull("points");
    if (string.IsNullOrEmpty(encodedPolyline)) return null;
    List<(double Lat, double Lng)> decodedPoints;
    try { decodedPoints = PolylineCodec.Decode(encodedPolyline); }
    catch (IndexOutOfRangeException) { return null; }   // polyline hỏng
    if (decodedPoints.Count == 0) return null;

    double totalDistanceMeters = 0; int totalDurationSeconds = 0; string? startAddress = null, endAddress = null;
    var stepResponses = new List<StepResponse>();
    var instructionBuilder = new StringBuilder(routeElement.GetStringOrNull("summary"));
    foreach (var legElement in routeElement.GetArray("legs"))
    {
      totalDistanceMeters += legElement.GetPath("distance")?.GetDoubleOrNull("value") ?? 0;
      totalDurationSeconds += (int)(legElement.GetPath("duration")?.GetDoubleOrNull("value") ?? 0);
      startAddress ??= legElement.GetStringOrNull("start_address");
      endAddress = legElement.GetStringOrNull("end_address") ?? endAddress;
      foreach (var stepElement in legElement.GetArray("steps"))
      {
        var instruction = TextHelper.StripHtmlTags(stepElement.GetStringOrNull("html_instructions") ?? "").Normalize(NormalizationForm.FormC);
        instructionBuilder.Append(' ').Append(instruction);
        var startLocation = stepElement.GetOrNull("start_location");
        stepResponses.Add(new StepResponse(instruction, stepElement.GetStringOrNull("maneuver"),
          (int)(stepElement.GetPath("distance")?.GetDoubleOrNull("value") ?? 0), (int)(stepElement.GetPath("duration")?.GetDoubleOrNull("value") ?? 0),
          startLocation?.GetDoubleOrNull("lat"), startLocation?.GetDoubleOrNull("lng")));
      }
    }
    // Chặng giữa: "Bạn đã đến điểm đích" thực chất là đến điểm dừng trung gian.
    if (isIntermediateLeg && stepResponses.Count > 0 && stepResponses[^1].Instruction.Contains("điểm đích", StringComparison.OrdinalIgnoreCase))
      stepResponses[^1] = stepResponses[^1] with { Instruction = $"Bạn đã đến điểm dừng {stopNumber}" };

    var providerWarnings = routeElement.GetOrNull("warnings") is { ValueKind: JsonValueKind.Array } warningsElement
      ? warningsElement.EnumerateArray().Where(warningItem => warningItem.ValueKind == JsonValueKind.String).Select(warningItem => warningItem.GetString()!).ToList() : [];
    var normalizedInstructions = instructionBuilder.ToString().Normalize(NormalizationForm.FormC);
    return new RouteCandidate(decodedPoints, totalDistanceMeters, totalDurationSeconds, stepResponses, startAddress, endAddress, HighwayRegex().IsMatch(normalizedInstructions), TollRegex().IsMatch(normalizedInstructions), providerWarnings);
  }

  public async Task<Result<DistanceMatrixResponse>> MatrixAsync(DistanceMatrixRequest request, CancellationToken cancellationToken)
  {
    var origins = request.Origins ?? []; var destinations = request.Destinations ?? [];
    var resolvedVehicleResult = VehicleMap.Resolve(request.Vehicle, mapOptions.Value);
    if (resolvedVehicleResult.IsFailure) return resolvedVehicleResult.Error;

    var mapQuery = new MapQuery().AddLatLngList("origins", origins, '|').AddLatLngList("destinations", destinations, '|').Add("vehicle", resolvedVehicleResult.Value);
    var responseResult = await mapGateway.GetAsync("v2/distancematrix", mapQuery, cancellationToken);
    if (responseResult.IsFailure) return responseResult.Error;

    var matrixRows = responseResult.Value.GetArray("rows").Select(rowElement => rowElement.GetArray("elements").Select(element => new MatrixElementResponse(
      element.GetStringOrNull("status") ?? "UNKNOWN",
      element.GetPath("distance")?.GetDoubleOrNull("value") is { } distanceValue ? (int)Math.Round(distanceValue) : null,
      element.GetPath("duration")?.GetDoubleOrNull("value") is { } durationValue ? (int)Math.Round(durationValue) : null)).ToList()).ToList();
    if (matrixRows.Count != origins.Count || matrixRows.Any(row => row.Count != destinations.Count))
      return Error.External("MAP_PROVIDER_ERROR", "Goong trả về ma trận không đúng kích thước yêu cầu.");
    return new DistanceMatrixResponse(matrixRows);
  }
}
