using RoadMate.Domain.Abstractions;
using RoadMate.Domain.Common;

namespace RoadMate.Domain.Trips;

public sealed class Memory : FullAuditedEntity, IAggregateRoot
{
  private Memory() { }

  public Guid TripId { get; private set; }
  public MemoryType Type { get; private set; }
  /// <summary>Object path in the bucket (users/{uid}/trips/{tripId}/{id}.ext); readable URLs are signed on demand.</summary>
  public string? MediaPath { get; private set; }
  public string? Text { get; private set; }
  public double? Lat { get; private set; }
  public double? Lng { get; private set; }
  public string? Mood { get; private set; }
  public string? PlaceName { get; private set; }
  public int? Rating { get; private set; }
  public DateTimeOffset TakenAt { get; private set; }
  public Trip? Trip { get; private set; }

  public static Result<Memory> Create(Guid tripId, MemoryDraft memoryDraft, DateTimeOffset currentTime)
  {
    var memory = new Memory { Id = Guid.NewGuid(), TripId = tripId };
    var applyResult = memory.ApplyChanges(memoryDraft, currentTime);
    return applyResult.IsFailure ? applyResult.Error : memory;
  }

  public Result ApplyChanges(MemoryDraft memoryDraft, DateTimeOffset currentTime)
  {
    if (memoryDraft.Type == MemoryType.Note && string.IsNullOrWhiteSpace(memoryDraft.Text)) return Error.Validation("TEXT_REQUIRED", "Ghi chú cần có nội dung.");
    if (memoryDraft.Type != MemoryType.Note && string.IsNullOrWhiteSpace(memoryDraft.MediaPath))
      return Error.Validation("MEDIA_REQUIRED", "Ảnh/video cần mediaPath (xin URL bằng POST trips/{id}/media/upload-url rồi upload trước).");
    if (memoryDraft.Rating is < 1 or > 5) return Error.Validation("INVALID_RATING", "rating từ 1 đến 5.");
    if ((memoryDraft.Lat is null) != (memoryDraft.Lng is null) || (memoryDraft.Lat is not null && !Geo.ValidLatLng(memoryDraft.Lat.Value, memoryDraft.Lng!.Value))) return Errors.InvalidLocation;

    Type = memoryDraft.Type; MediaPath = memoryDraft.Type == MemoryType.Note ? null : memoryDraft.MediaPath; Text = memoryDraft.Text; Lat = memoryDraft.Lat; Lng = memoryDraft.Lng;
    Mood = memoryDraft.Mood; PlaceName = memoryDraft.PlaceName; Rating = memoryDraft.Rating; TakenAt = memoryDraft.TakenAt ?? currentTime;
    return Result.Success();
  }
}
