using Microsoft.Extensions.Options;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Abstractions.Storage;
using RoadMate.Domain.Common;
using RoadMate.Domain.Trips;

namespace RoadMate.Application.Journal.Interfaces;

public interface IMediaReferenceChecker
{
  /// <summary>mediaPath must belong to this user + trip; with Storage:VerifyOnCreate the object must exist, have the right type and size. Skipped for notes or when both path and type are unchanged.</summary>
  Task<Result> CheckAsync(Guid userId, Guid tripId, MemoryType memoryType, string? mediaPath, string? currentMediaPath, CancellationToken cancellationToken, MemoryType? currentMemoryType = null);

  /// <summary>coverMediaPath must belong to this group's cover prefix; with Storage:VerifyOnCreate the object must exist and be a valid image within size limits.</summary>
  Task<Result> CheckGroupCoverAsync(Guid groupId, string? mediaPath, string? currentMediaPath, CancellationToken cancellationToken);
}
