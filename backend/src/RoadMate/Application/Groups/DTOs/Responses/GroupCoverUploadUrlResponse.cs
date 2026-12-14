namespace RoadMate.Application.Groups.DTOs.Responses;

public sealed record GroupCoverUploadUrlResponse(
  string UploadUrl,
  string MediaPath,
  string Method,
  IReadOnlyDictionary<string, string> Headers,
  DateTime ExpiresAt,
  long MaxBytes);
