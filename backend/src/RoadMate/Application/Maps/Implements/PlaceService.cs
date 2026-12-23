using System.Globalization;
using System.Text.Json;
using RoadMate.Application.Abstractions.Caching;
using RoadMate.Domain.Common;
using RoadMate.Application.Common;
using Microsoft.Extensions.Options;
using RoadMate.Application.Maps.DTOs.Responses;
using RoadMate.Application.Maps.Interfaces;
using RoadMate.Application.Abstractions.Maps;

namespace RoadMate.Application.Maps.Implements;

public class PlaceService(IMapGateway mapGateway, IAppCache cache, IOptions<MapOptions> mapOptions) : IPlaceService
{
  public const int MaxQueryLength = 200;
  public const int MaxLimit = 10;
  public const int MaxPlaceIdLength = 1000;
  public const int MaxNearbyRadiusM = 50_000;

  public async Task<Result<List<PlacePrediction>>> AutocompleteAsync(string searchQuery, double? latitude, double? longitude, int? limit, bool includeDistance, CancellationToken cancellationToken)
  {
    searchQuery = (searchQuery ?? "").Trim();
    if (searchQuery.Length == 0) return Error.Validation("EMPTY_QUERY", "Thiếu từ khoá tìm kiếm.");
    if (searchQuery.Length > MaxQueryLength) return Error.Validation("QUERY_TOO_LONG", $"Từ khoá tối đa {MaxQueryLength} ký tự.");
    if ((latitude is null) != (longitude is null)) return Error.Validation("INVALID_LOCATION", "lat và lng phải đi cùng nhau.");
    if (latitude is not null && !Geo.ValidLatLng(latitude.Value, longitude!.Value)) return Errors.InvalidLocation;
    var normalizedLimit = Math.Clamp(limit ?? 5, 1, MaxLimit);

    var settings = mapOptions.Value;
    var cacheKey = $"ac:{searchQuery.ToLowerInvariant()}:{latitude?.ToString("F3", CultureInfo.InvariantCulture)}:{longitude?.ToString("F3", CultureInfo.InvariantCulture)}:{normalizedLimit}:{includeDistance}";
    return await cache.GetOrAddAsync<List<PlacePrediction>>(cacheKey, TimeSpan.FromSeconds(settings.AutocompleteCacheSeconds), async () =>
    {
      var mapQuery = new MapQuery().Add("input", searchQuery).Add("limit", normalizedLimit)
        .AddIf(settings.IncludeDeprecatedAdministrativeUnit, "has_deprecated_administrative_unit", "true");
      if (latitude is not null) { mapQuery.AddLatLng("location", latitude.Value, longitude!.Value); if (includeDistance) mapQuery.AddLatLng("origin", latitude.Value, longitude.Value); }
      var responseResult = await mapGateway.GetAsync("v2/place/autocomplete", mapQuery, cancellationToken);
      return responseResult.IsFailure ? responseResult.Error : Result.Success(ParsePredictions(responseResult.Value));
    }, cancellationToken, predictions => predictions.Count > 0);
  }

  public async Task<Result<PlaceDetail>> DetailAsync(string placeId, CancellationToken cancellationToken)
  {
    var validationError = ValidatePlaceId(placeId);
    if (validationError is not null) return validationError;
    var settings = mapOptions.Value;
    return await cache.GetOrAddAsync<PlaceDetail>($"pd:{placeId}", TimeSpan.FromMinutes(settings.DetailCacheMinutes), async () =>
    {
      var mapQuery = new MapQuery().Add("place_id", placeId).AddIf(settings.IncludeDeprecatedAdministrativeUnit, "has_deprecated_administrative_unit", "true");
      var responseResult = await mapGateway.GetAsync("v2/place/detail", mapQuery, cancellationToken);
      if (responseResult.IsFailure) return responseResult.Error;
      if (responseResult.Value.GetOrNull("result") is not { ValueKind: JsonValueKind.Object } resultElement ||
          resultElement.GetPath("geometry", "location") is not { } locationElement ||
          locationElement.GetDoubleOrNull("lat") is not { } latitude || locationElement.GetDoubleOrNull("lng") is not { } longitude)
        return Error.NotFound("PLACE_NOT_FOUND", "Không tìm thấy địa điểm.");
      var formattedAddress = resultElement.GetStringOrNull("formatted_address");
      var compoundElement = resultElement.GetOrNull("compound");
      return Result.Success(new PlaceDetail(placeId, resultElement.GetStringOrNull("name") ?? formattedAddress ?? "", formattedAddress, latitude, longitude,
        compoundElement?.GetStringOrNull("commune"), compoundElement?.GetStringOrNull("province"), resultElement.GetStringArray("types"),
        resultElement.GetStringOrNull("url"), resultElement.GetStringOrNull("deprecated_description")));
    });
  }

  public async Task<Result<List<PlacePrediction>>> ChildrenAsync(string parentPlaceId, CancellationToken cancellationToken)
  {
    var validationError = ValidatePlaceId(parentPlaceId);
    if (validationError is not null) return validationError;
    var settings = mapOptions.Value;
    return await cache.GetOrAddAsync<List<PlacePrediction>>($"pc:{parentPlaceId}", TimeSpan.FromMinutes(settings.DetailCacheMinutes), async () =>
    {
      var mapQuery = new MapQuery().Add("parent_id", parentPlaceId).AddIf(settings.IncludeDeprecatedAdministrativeUnit, "has_deprecated_administrative_unit", "true");
      var responseResult = await mapGateway.GetAsync("v2/place/children", mapQuery, cancellationToken);
      return responseResult.IsFailure ? responseResult.Error : Result.Success(ParsePredictions(responseResult.Value));
    });
  }

  public async Task<Result<List<NearbyPlace>>> NearbyAsync(double latitude, double longitude, string placeType, int radiusMeters, int? limit, CancellationToken cancellationToken)
  {
    if (!Geo.ValidLatLng(latitude, longitude)) return Errors.InvalidLocation;
    if (!NearbyCatalog.TryGetKeywords(placeType, out var keywords))
      return Error.Validation("INVALID_TYPE", $"type phải là một trong: {string.Join(", ", NearbyCatalog.Types)}.");
    if (radiusMeters is < 100 or > MaxNearbyRadiusM) return Error.Validation("INVALID_RADIUS", $"radius (mét) phải từ 100 đến {MaxNearbyRadiusM}.");
    var normalizedLimit = Math.Clamp(limit ?? 5, 1, MaxLimit);

    var settings = mapOptions.Value;
    var complete = true;
    var cacheKey = $"nb2:{placeType.ToLowerInvariant()}:{latitude.ToString("F5", CultureInfo.InvariantCulture)}:{longitude.ToString("F5", CultureInfo.InvariantCulture)}:{radiusMeters}:{normalizedLimit}";
    return await cache.GetOrAddAsync<List<NearbyPlace>>(cacheKey, TimeSpan.FromMinutes(settings.NearbyCacheMinutes), async () =>
    {
      // Mỗi từ khóa có tối đa 10 gợi ý. Dùng tọa độ từ Place Detail để lọc theo bán kính.
      using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
      using var concurrencySemaphore = new SemaphoreSlim(Math.Clamp(settings.MaxParallelRequests, 1, 8));
      var searches = await Task.WhenAll(keywords.Select(async keyword =>
      {
        await concurrencySemaphore.WaitAsync(cancellationToken);
        try { return await AutocompleteAsync(keyword, latitude, longitude, MaxLimit, true, cancellationToken); }
        finally { concurrencySemaphore.Release(); }
      }));
      var searchError = searches.FirstOrDefault(r => r.IsFailure)?.Error;

      // Interleave suggestions so one keyword cannot consume the entire detail budget.
      var suggestions = searches.Where(r => r.IsSuccess)
        .SelectMany(r => r.Value.Select((prediction, rank) => (prediction, rank)))
        .OrderBy(x => x.rank)
        .Select(x => x.prediction)
        .DistinctBy(p => p.PlaceId).ToList();
      // Prefer nearer candidates only when the provider supplies distances for all of them.
      var candidates = (suggestions.All(p => p.DistanceMeters.HasValue)
        ? suggestions.OrderBy(p => p.DistanceMeters).AsEnumerable()
        : suggestions).Take(2 * MaxLimit);
      var detailResults = await Task.WhenAll(candidates.Select(async prediction =>
      {
        try
        {
          await concurrencySemaphore.WaitAsync(linkedCts.Token);
          try
          {
            var detailResult = await DetailAsync(prediction.PlaceId, linkedCts.Token);
            if (detailResult.IsFailure && IsFatalProviderError(detailResult.Error)) linkedCts.Cancel();
            return detailResult;
          }
          finally { concurrencySemaphore.Release(); }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
          return (Result<PlaceDetail>)Error.External("MAP_CANCELLED", "Huỷ do lỗi nhà cung cấp bản đồ.");
        }
      }));

      // Nếu MỌI lần lấy chi tiết đều lỗi (key sai, hết hạn mức…) thì báo lỗi thay vì trả danh sách rỗng gây hiểu nhầm.
      if (detailResults.Length > 0 && detailResults.All(detailResult => detailResult.IsFailure))
      {
        var primaryFailure = detailResults.FirstOrDefault(r => r.Error.Code != "MAP_CANCELLED") ?? detailResults[0];
        return primaryFailure.Error;
      }

      var nearbyPlaces = detailResults.Where(detailResult => detailResult.IsSuccess).Select(detailResult => detailResult.Value)
        .Select(placeDetail => (Detail: placeDetail, DistanceMeters: (int)Math.Round(Geo.HaversineMeters(latitude, longitude, placeDetail.Lat, placeDetail.Lng))))
        .Where(candidate => candidate.DistanceMeters <= radiusMeters)
        .OrderBy(candidate => candidate.DistanceMeters).Take(normalizedLimit)
        .Select(candidate => new NearbyPlace(candidate.Detail.PlaceId, candidate.Detail.Name, candidate.Detail.Address, candidate.Detail.Lat, candidate.Detail.Lng, candidate.DistanceMeters, candidate.Detail.Types))
        .ToList();
      var failure = searchError ?? detailResults.FirstOrDefault(r => r.IsFailure)?.Error;
      complete = failure is null;
      if (nearbyPlaces.Count == 0 && failure is not null) return failure;
      return Result.Success(nearbyPlaces);
    }, cancellationToken, places => complete && places.Count > 0);
  }

  private static List<PlacePrediction> ParsePredictions(JsonElement rootElement) =>
    rootElement.GetArray("predictions").Select(predictionElement =>
    {
      var structuredFormatting = predictionElement.GetOrNull("structured_formatting");
      var compoundElement = predictionElement.GetOrNull("compound");
      return new PlacePrediction(predictionElement.GetStringOrNull("place_id") ?? "", predictionElement.GetStringOrNull("description") ?? "",
        structuredFormatting?.GetStringOrNull("main_text"), structuredFormatting?.GetStringOrNull("secondary_text"), predictionElement.GetBoolOrDefault("has_children"),
        predictionElement.GetStringArray("types"), compoundElement?.GetStringOrNull("commune"), compoundElement?.GetStringOrNull("province"),
        predictionElement.GetDoubleOrNull("distance_meters"), predictionElement.GetStringOrNull("deprecated_description"));
    }).Where(prediction => prediction.PlaceId.Length > 0).ToList();

  private static Error? ValidatePlaceId(string? placeId) =>
    string.IsNullOrWhiteSpace(placeId) || placeId.Length > MaxPlaceIdLength
      ? Error.Validation("INVALID_PLACE_ID", "placeId không hợp lệ.") : null;

  private static bool IsFatalProviderError(Error error) =>
    error.Code is "MAP_KEY_REJECTED" or "MAP_QUOTA_EXCEEDED" or "MAP_NOT_CONFIGURED";
}
