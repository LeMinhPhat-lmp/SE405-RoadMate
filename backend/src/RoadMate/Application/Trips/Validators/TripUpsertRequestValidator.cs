using FluentValidation;
using RoadMate.Application.Accounts.Validators;
using RoadMate.Application.Common;
using RoadMate.Application.Trips.DTOs.Requests;
using RoadMate.Domain.Common;
using RoadMate.Domain.ValueObjects;

namespace RoadMate.Application.Trips.Validators;

/// <summary>Order matches the API contract; the waypoint cap also lives in the aggregate.</summary>
public sealed class TripUpsertRequestValidator : AbstractValidator<TripUpsertRequest>
{
  public const int MaxTitleLength = 200;

  public TripUpsertRequestValidator()
  {
    RuleFor(request => request.Title)
      .Cascade(CascadeMode.Stop)
      .NotEmpty()
        .WithErrorCode("INVALID_TITLE")
        .WithMessage("Tên chuyến bắt buộc (≤200 ký tự).")
      .MaximumLength(MaxTitleLength)
        .WithErrorCode("INVALID_TITLE")
        .WithMessage("Tên chuyến bắt buộc (≤200 ký tự).");

    RuleFor(request => request.Origin)
      .Must(origin => origin is not null && GeoPoint.Create(origin.Lat, origin.Lng).IsSuccess)
      .WithError(Errors.InvalidLocation);

    RuleFor(request => request.Destination)
      .Must(destination => destination is not null && GeoPoint.Create(destination.Lat, destination.Lng).IsSuccess)
      .WithError(Errors.InvalidLocation);

    RuleFor(request => request.Waypoints)
      .Must(waypoints => waypoints is null || waypoints.Count <= Errors.MaxWaypoints)
      .WithError(Errors.TooManyWaypoints);

    RuleForEach(request => request.Waypoints)
      .Must(waypoint => waypoint is not null && GeoPoint.Create(waypoint.Lat, waypoint.Lng).IsSuccess)
      .WithError(Errors.InvalidLocation)
      .When(request => request.Waypoints is not null);

    RuleFor(request => request.CrashSensitivity).ValidCrashSensitivity();
    RuleFor(request => request.IdleMinutes).ValidIdleMinutes();

    RuleFor(request => request.DistanceKm)
      .Must(distanceKm => !distanceKm.HasValue || (double.IsFinite(distanceKm.Value) && distanceKm.Value >= 0))
      .WithErrorCode("INVALID_DISTANCE")
      .WithMessage("Quãng đường không hợp lệ.");

    RuleFor(request => request.EtaMinutes)
      .Must(etaMinutes => !etaMinutes.HasValue || etaMinutes.Value >= 0)
      .WithErrorCode("INVALID_ETA")
      .WithMessage("Thời gian dự kiến không hợp lệ.");
  }
}
