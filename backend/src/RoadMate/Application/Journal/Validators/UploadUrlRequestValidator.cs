using FluentValidation;
using Microsoft.Extensions.Options;
using RoadMate.Application.Abstractions.Storage;
using RoadMate.Application.Journal.DTOs.Requests;

namespace RoadMate.Application.Journal.Validators;

public sealed class UploadUrlRequestValidator : AbstractValidator<UploadUrlRequest>
{
  public UploadUrlRequestValidator(IOptions<StorageOptions> storageOptions)
  {
    RuleFor(request => request.Kind)
      .Must(mediaKind => MediaPolicy.IsMediaKind(Normalize(mediaKind)))
      .WithErrorCode("INVALID_KIND")
      .WithMessage("kind phải là photo|video.");

    When(request => MediaPolicy.IsMediaKind(Normalize(request.Kind)), () =>
    {
      RuleFor(request => request.ContentType)
        .Must((request, contentType) => MediaPolicy.TryGetExtension(Normalize(request.Kind), Normalize(contentType), out _))
        .WithErrorCode("UNSUPPORTED_CONTENT_TYPE")
        .WithMessage(request => $"contentType '{Normalize(request.ContentType)}' không được hỗ trợ cho {Normalize(request.Kind)}.");

      RuleFor(request => request.SizeBytes)
        .Must((request, sizeBytes) => sizeBytes > 0 && sizeBytes <= MediaPolicy.MaxBytes(Normalize(request.Kind), storageOptions.Value))
        .WithErrorCode("FILE_TOO_LARGE")
        .WithMessage(request => $"Dung lượng phải từ 1 đến {MediaPolicy.MaxBytes(Normalize(request.Kind), storageOptions.Value)} byte.");
    });
  }

  private static string Normalize(string? value) => (value ?? "").Trim().ToLowerInvariant();
}
