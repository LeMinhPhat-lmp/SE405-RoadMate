using FluentValidation;
using Microsoft.Extensions.Options;
using RoadMate.Application.Abstractions.Storage;
using RoadMate.Application.Groups.DTOs.Requests;
using RoadMate.Application.Journal;

namespace RoadMate.Application.Groups.Validators;

public sealed class GroupCoverUploadUrlRequestValidator : AbstractValidator<GroupCoverUploadUrlRequest>
{
  public GroupCoverUploadUrlRequestValidator(IOptions<StorageOptions> storageOptions)
  {
    RuleFor(request => request.ContentType)
      .Must(contentType => MediaPolicy.TryGetExtension(MediaPolicy.PhotoKind, Normalize(contentType), out _))
      .WithErrorCode("UNSUPPORTED_CONTENT_TYPE")
      .WithMessage(request => $"contentType '{Normalize(request.ContentType)}' không được hỗ trợ cho ảnh bìa nhóm.");

    RuleFor(request => request.SizeBytes)
      .Must(sizeBytes => sizeBytes > 0 && sizeBytes <= MediaPolicy.MaxBytes(MediaPolicy.PhotoKind, storageOptions.Value))
      .WithErrorCode("FILE_TOO_LARGE")
      .WithMessage($"Dung lượng ảnh bìa phải từ 1 đến {MediaPolicy.MaxBytes(MediaPolicy.PhotoKind, storageOptions.Value)} byte.");
  }

  private static string Normalize(string? value) => (value ?? string.Empty).Trim().ToLowerInvariant();
}
