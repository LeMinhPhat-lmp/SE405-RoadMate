using FluentValidation;
using RoadMate.Application.Common;
using RoadMate.Application.Tracking.DTOs.Requests;
using RoadMate.Domain.Common;
using RoadMate.Domain.ValueObjects;

namespace RoadMate.Application.Tracking.Validators;

public sealed class AddPointsRequestValidator : AbstractValidator<AddPointsRequest>
{
  public const int MaxBatch = 500;

  public AddPointsRequestValidator()
  {
    RuleFor(request => request.Points)
      .Cascade(CascadeMode.Stop)
      .NotNull()
        .WithErrorCode("INVALID_POINTS")
        .WithMessage("Danh sách điểm không được để trống.")
      .Must(points => points.Count <= MaxBatch)
        .WithErrorCode("BATCH_TOO_LARGE")
        .WithMessage($"Tối đa {MaxBatch} điểm mỗi lần gửi.");

    RuleForEach(request => request.Points)
      .Must(point => point is not null && GeoPoint.Create(point.Lat, point.Lng).IsSuccess)
      .WithError(Errors.InvalidLocation)
      .When(request => request.Points is not null);
  }
}
