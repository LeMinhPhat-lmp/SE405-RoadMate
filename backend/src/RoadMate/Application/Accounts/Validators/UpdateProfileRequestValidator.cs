using FluentValidation;
using RoadMate.Application.Accounts.DTOs.Requests;
using RoadMate.Application.Common;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Accounts.Validators;

public sealed class UpdateProfileRequestValidator : AbstractValidator<UpdateProfileRequest>
{
  public UpdateProfileRequestValidator()
  {
    RuleFor(request => request.Name)
      .MaximumLength(200)
      .When(request => request.Name is not null)
      .WithError(Errors.InvalidName);

    RuleFor(request => request.AvatarUrl)
      .Cascade(CascadeMode.Stop)
      .MaximumLength(512)
        .WithErrorCode("INVALID_AVATAR_URL")
        .WithMessage("avatarUrl tối đa 512 ký tự.")
      .Must(url => string.IsNullOrWhiteSpace(url) || (Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps))
        .WithErrorCode("INVALID_AVATAR_URL")
        .WithMessage("avatarUrl phải là đường dẫn https:// hợp lệ.")
      .When(request => request.AvatarUrl is not null);

    RuleFor(request => request.BloodType)
      .MaximumLength(20)
      .When(request => request.BloodType is not null)
      .WithErrorCode("INVALID_BLOOD_TYPE")
      .WithMessage("Nhóm máu tối đa 20 ký tự.");

    RuleFor(request => request.MedicalNotes)
      .MaximumLength(500)
      .When(request => request.MedicalNotes is not null)
      .WithErrorCode("INVALID_MEDICAL_NOTES")
      .WithMessage("Ghi chú y tế tối đa 500 ký tự.");

    RuleFor(request => request.VehicleType)
      .MaximumLength(100)
      .When(request => request.VehicleType is not null)
      .WithErrorCode("INVALID_VEHICLE_TYPE")
      .WithMessage("Loại xe tối đa 100 ký tự.");

    RuleFor(request => request.PlateNumber)
      .MaximumLength(30)
      .When(request => request.PlateNumber is not null)
      .WithErrorCode("INVALID_PLATE_NUMBER")
      .WithMessage("Biển số xe tối đa 30 ký tự.");

    RuleFor(request => request.Language)
      .MaximumLength(16)
      .When(request => request.Language is not null)
      .WithErrorCode("INVALID_LANGUAGE")
      .WithMessage("Ngôn ngữ tối đa 16 ký tự.");

    RuleFor(request => request.Theme)
      .MaximumLength(32)
      .When(request => request.Theme is not null)
      .WithErrorCode("INVALID_THEME")
      .WithMessage("Giao diện tối đa 32 ký tự.");

    RuleFor(request => request.FcmToken)
      .MaximumLength(512)
      .When(request => request.FcmToken is not null)
      .WithErrorCode("INVALID_FCM_TOKEN")
      .WithMessage("FCM token tối đa 512 ký tự.");

    RuleFor(request => request.CrashSensitivity).ValidCrashSensitivity();
    RuleFor(request => request.IdleMinutes).ValidIdleMinutes();
  }
}
