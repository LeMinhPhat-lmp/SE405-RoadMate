using RoadMate.Application.Common;
using RoadMate.Domain.Groups;

namespace RoadMate.Application.Abstractions.Persistence;

public sealed record PublicGroupQuery(
  string? SearchText,
  RidePace? Pace,
  int? MinBikeCc,
  int? MaxBikeCc,
  DateTimeOffset? DepartFrom,
  DateTimeOffset? DepartTo,
  double? NearLatitude,
  double? NearLongitude,
  double? RadiusKilometers,
  string? Tag,
  bool HasSlotsOnly,
  CursorPosition? Cursor,
  int Limit);
