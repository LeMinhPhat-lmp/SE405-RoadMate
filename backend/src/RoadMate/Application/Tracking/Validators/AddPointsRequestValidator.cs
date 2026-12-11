using FluentValidation;
using RoadMate.Application.Common;
using RoadMate.Application.Tracking.DTOs.Requests;
using RoadMate.Domain.Common;
using RoadMate.Domain.ValueObjects;

namespace RoadMate.Application.Tracking.Validators;

public sealed class AddPointsRequestValidator : AbstractValidator<AddPointsRequest>
{
  public const int MaxBatch = 500;
  private static readonly TimeSpan MaxFutureSkew = TimeSpan.FromMinutes(5);

  public AddPointsRequestValidator(TimeProvider? timeProvider = null)
  {
    var clock = timeProvider ?? TimeProvider.System;

    RuleFor(request => request.Points)
      .Cascade(CascadeMode.Stop)
      .NotNull()
        .WithErrorCode("INVALID_POINTS")
        .WithMessage("Danh sách điểm không được để trống.")
      .Must(points => points.Count <= MaxBatch)
        .WithErrorCode("BATCH_TOO_LARGE")
        .WithMessage($"Tối đa {MaxBatch} điểm mỗi lần gửi.");

    RuleForEach(request => request.Points)
      .Cascade(CascadeMode.Stop)
      .Must(point => point is not null && GeoPoint.Create(point.Lat, point.Lng).IsSuccess)
        .WithError(Errors.InvalidLocation)
      .Must(point => !point.Battery.HasValue || BatteryLevel.Create(point.Battery.Value).IsSuccess)
        .WithError(Errors.InvalidBattery)
      .Must(point => !point.Speed.HasValue || (double.IsFinite(point.Speed.Value) && point.Speed.Value is >= 0 and <= 500))
        .WithErrorCode("INVALID_SPEED")
        .WithMessage("Tốc độ không hợp lệ (0–500 km/h).")
      .Must(point => !point.Altitude.HasValue || (double.IsFinite(point.Altitude.Value) && point.Altitude.Value is >= -500 and <= 10000))
        .WithErrorCode("INVALID_ALTITUDE")
        .WithMessage("Độ cao không hợp lệ.")
      .Must(point => point.RecordedAt.ToUtcOffset() <= clock.GetUtcNow() + MaxFutureSkew)
        .WithErrorCode("INVALID_RECORDED_AT")
        .WithMessage("Thời gian ghi nhận điểm không được nằm trong tương lai.")
      .When(request => request.Points is not null);
  }
}
