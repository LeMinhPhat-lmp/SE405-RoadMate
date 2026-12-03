using RoadMate.Application.Abstractions.Storage;
using RoadMate.Application.Common;
using RoadMate.Application.Journal.DTOs.Requests;
using RoadMate.Application.Journal.DTOs.Responses;
using RoadMate.Domain.Common;
using RoadMate.Domain.Trips;

namespace RoadMate.Application.Journal.Mappers;

public static class MemoryMappers
{
  /// <summary>Adds a signed read URL when the memory has media and Storage is configured (signing is local, no network call).</summary>
  public static MemoryResponse ToDto(this Memory memory, IMediaStorage mediaStorage)
  {
    SignedUrl? signedUrl = null;
    if (!string.IsNullOrEmpty(memory.MediaPath) && mediaStorage.CreateDownloadUrl(memory.MediaPath) is { IsSuccess: true } signedUrlResult) signedUrl = signedUrlResult.Value;
    return new(memory.Id, EnumWire.ToWire(memory.Type), memory.MediaPath, signedUrl?.Url, signedUrl?.ExpiresAt, memory.Text, memory.Lat, memory.Lng, memory.Mood, memory.PlaceName, memory.Rating, memory.TakenAt.ToWire());
  }

  /// <summary>The request type was validated (INVALID_TYPE) before this point.</summary>
  public static MemoryDraft ToDraft(this MemoryRequest request)
  {
    EnumWire.TryParse<MemoryType>(request.Type, out var memoryType);
    return new MemoryDraft(memoryType, request.MediaPath, request.Text, request.Lat, request.Lng, request.Mood, request.PlaceName, request.Rating, request.TakenAt.ToUtcOffset());
  }
}
