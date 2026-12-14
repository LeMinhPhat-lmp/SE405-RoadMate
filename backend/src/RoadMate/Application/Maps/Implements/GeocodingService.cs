using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using RoadMate.Domain.Common;
using RoadMate.Application.Common;
using Microsoft.Extensions.Options;
using RoadMate.Application.Maps.DTOs.Responses;
using RoadMate.Application.Maps.Interfaces;
using RoadMate.Application.Abstractions.Maps;

namespace RoadMate.Application.Maps.Implements;

public class GeocodingService(IMapGateway mapGateway, IMemoryCache memoryCache, IOptions<MapOptions> mapOptions) : IGeocodingService
{
  public async Task<Result<ReverseResult>> ReverseAsync(double latitude, double longitude, CancellationToken cancellationToken)
  {
    if (!Geo.ValidLatLng(latitude, longitude)) return Errors.InvalidLocation;
    var settings = mapOptions.Value;
    var cacheKey = $"rev:{latitude.ToString("F4", CultureInfo.InvariantCulture)}:{longitude.ToString("F4", CultureInfo.InvariantCulture)}";
    return await memoryCache.GetOrAddAsync<ReverseResult>(cacheKey, TimeSpan.FromMinutes(settings.ReverseCacheMinutes), async () =>
    {
      var mapQuery = new MapQuery().AddLatLng("latlng", latitude, longitude).Add("limit", 1)
        .AddIf(settings.IncludeDeprecatedAdministrativeUnit, "has_deprecated_administrative_unit", "true");
      var responseResult = await mapGateway.GetAsync("v2/geocode", mapQuery, cancellationToken);
      if (responseResult.IsFailure) return responseResult.Error;
      var firstResultElement = responseResult.Value.GetArray("results").Cast<JsonElement?>().FirstOrDefault();
      if (firstResultElement is not { } resultElement) return Error.NotFound("ADDRESS_NOT_FOUND", "Không tìm thấy địa chỉ.");
      var geocodeResult = Parse(resultElement);
      return Result.Success(new ReverseResult(geocodeResult.PlaceId, geocodeResult.Address, geocodeResult.Name, geocodeResult.Lat, geocodeResult.Lng, geocodeResult.Commune, geocodeResult.Province, geocodeResult.Types, geocodeResult.DeprecatedAddress));
    });
  }

  public async Task<Result<List<GeocodeResult>>> ForwardAsync(string address, int? limit, CancellationToken cancellationToken)
  {
    address = (address ?? "").Trim();
    if (address.Length == 0) return Error.Validation("EMPTY_ADDRESS", "Thiếu địa chỉ cần tìm.");
    if (address.Length > PlaceService.MaxQueryLength) return Error.Validation("ADDRESS_TOO_LONG", $"Địa chỉ tối đa {PlaceService.MaxQueryLength} ký tự.");
    var normalizedLimit = Math.Clamp(limit ?? 5, 1, PlaceService.MaxLimit);
    var settings = mapOptions.Value;
    var cacheKey = $"fwd:{address.ToLowerInvariant()}:{normalizedLimit}";
    return await memoryCache.GetOrAddAsync<List<GeocodeResult>>(cacheKey, TimeSpan.FromMinutes(settings.ReverseCacheMinutes), async () =>
    {
      var mapQuery = new MapQuery().Add("address", address).Add("limit", normalizedLimit)
        .AddIf(settings.IncludeDeprecatedAdministrativeUnit, "has_deprecated_administrative_unit", "true");
      var responseResult = await mapGateway.GetAsync("v2/geocode", mapQuery, cancellationToken);
      if (responseResult.IsFailure) return responseResult.Error;
      // Doc V2 không nêu rõ `limit` có áp dụng cho forward geocode → tự cắt để đảm bảo hợp đồng của API mình.
      return Result.Success(responseResult.Value.GetArray("results").Select(Parse).Where(geocodeResult => geocodeResult.PlaceId.Length > 0).Take(normalizedLimit).ToList());
    });
  }

  public async Task<Result<StreetResult>> StreetAsync(double latitude, double longitude, CancellationToken cancellationToken)
  {
    if (!Geo.ValidLatLng(latitude, longitude)) return Errors.InvalidLocation;
    var settings = mapOptions.Value;
    var cacheKey = $"str:{latitude.ToString("F4", CultureInfo.InvariantCulture)}:{longitude.ToString("F4", CultureInfo.InvariantCulture)}";
    return await memoryCache.GetOrAddAsync<StreetResult>(cacheKey, TimeSpan.FromMinutes(settings.ReverseCacheMinutes), async () =>
    {
      var mapQuery = new MapQuery().AddLatLng("latlng", latitude, longitude).AddIf(settings.IncludeDeprecatedAdministrativeUnit, "has_deprecated_administrative_unit", "true");
      var responseResult = await mapGateway.GetAsync("v2/geocode/street", mapQuery, cancellationToken);
      if (responseResult.IsFailure) return responseResult.Error;
      var firstResultElement = responseResult.Value.GetArray("results").Cast<JsonElement?>().FirstOrDefault();
      if (firstResultElement is not { } resultElement) return Error.NotFound("STREET_NOT_FOUND", "Không xác định được tên đường tại vị trí này.");
      var compoundElement = resultElement.GetOrNull("compound");
      var locationElement = resultElement.GetPath("geometry", "location");
      var formattedAddress = resultElement.GetStringOrNull("formatted_address") ?? resultElement.GetStringOrNull("address") ?? "";
      return Result.Success(new StreetResult(resultElement.GetStringOrNull("name") ?? formattedAddress, formattedAddress,
        locationElement?.GetDoubleOrNull("lat") ?? latitude, locationElement?.GetDoubleOrNull("lng") ?? longitude,
        compoundElement?.GetStringOrNull("commune"), compoundElement?.GetStringOrNull("province"),
        resultElement.GetStringOrNull("place_id"), resultElement.GetPath("geometry")?.GetStringOrNull("boundary")));
    });
  }

  /// <summary>Một phần tử results[] của Geocode V2 (forward/reverse dùng chung cấu trúc).</summary>
  private static GeocodeResult Parse(JsonElement resultElement)
  {
    var locationElement = resultElement.GetPath("geometry", "location");
    var compoundElement = resultElement.GetOrNull("compound");
    var formattedAddress = resultElement.GetStringOrNull("formatted_address") ?? resultElement.GetStringOrNull("address") ?? "";
    return new GeocodeResult(resultElement.GetStringOrNull("place_id") ?? "", resultElement.GetStringOrNull("name") ?? formattedAddress, formattedAddress,
      locationElement?.GetDoubleOrNull("lat") ?? 0, locationElement?.GetDoubleOrNull("lng") ?? 0,
      compoundElement?.GetStringOrNull("commune"), compoundElement?.GetStringOrNull("province"), resultElement.GetStringArray("types"),
      resultElement.GetStringOrNull("deprecated_description"));
  }
}
