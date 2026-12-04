using FluentValidation;
using RoadMate.Application.Groups.DTOs.Requests;
using RoadMate.Application.Groups.Implements;
using RoadMate.Application.Journal;

namespace RoadMate.Application.Groups.Validators;

public sealed class ChatMediaUploadUrlRequestValidator : AbstractValidator<ChatMediaUploadUrlRequest>
{
  public ChatMediaUploadUrlRequestValidator()
  {
    RuleFor(request => request.ContentType)
      .Must(contentType => MediaPolicy.TryGetExtension(MediaPolicy.PhotoKind, Normalize(contentType), out _))
      .WithErrorCode("UNSUPPORTED_CONTENT_TYPE")
      .WithMessage(request => $"contentType '{Normalize(request.ContentType)}' không được hỗ trợ cho ảnh chat.");

    RuleFor(request => request.SizeBytes)
      .Must(sizeBytes => sizeBytes > 0 && sizeBytes <= GroupChatMediaService.MaxChatImageBytes)
      .WithErrorCode("FILE_TOO_LARGE")
      .WithMessage($"Dung lượng ảnh chat phải từ 1 đến {GroupChatMediaService.MaxChatImageBytes} byte.");
  }

  private static string Normalize(string? value) => (value ?? string.Empty).Trim().ToLowerInvariant();
}
