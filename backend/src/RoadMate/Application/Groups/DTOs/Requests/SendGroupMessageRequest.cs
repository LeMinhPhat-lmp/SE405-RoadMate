namespace RoadMate.Application.Groups.DTOs.Requests;

/// <param name="QuickType">rest | out_of_fuel | need_help | police (when Type is "quick" or omitted).</param>
public sealed record SendGroupMessageRequest(
  string? QuickType = null,
  string? Type = null,
  string? Text = null,
  string? MediaPath = null,
  double? Lat = null,
  double? Lng = null,
  string? PlaceName = null,
  Guid? ReplyToMessageId = null,
  string? ClientId = null);
