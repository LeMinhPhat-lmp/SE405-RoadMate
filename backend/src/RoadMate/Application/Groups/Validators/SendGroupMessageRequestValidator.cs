using FluentValidation;
using RoadMate.Application.Common;
using RoadMate.Application.Groups.DTOs.Requests;
using RoadMate.Domain.Common;
using RoadMate.Domain.Groups;
using RoadMate.Domain.ValueObjects;

namespace RoadMate.Application.Groups.Validators;

public sealed class SendGroupMessageRequestValidator : AbstractValidator<SendGroupMessageRequest>
{
  public SendGroupMessageRequestValidator()
  {
    RuleFor(request => request.ClientId)
      .Must(clientId => clientId!.Trim().Length <= GroupMessage.MaxClientIdLength)
      .When(request => !string.IsNullOrWhiteSpace(request.ClientId))
      .WithError(GroupErrors.InvalidMessage($"clientId tối đa {GroupMessage.MaxClientIdLength} ký tự."));

    RuleFor(request => request)
      .Must(HasValidType)
      .WithError(GroupErrors.InvalidMessage("type phải là một trong: quick, text, image, location."));

    When(request => ResolveEffectiveType(request) == GroupMessageType.Quick, () =>
    {
      RuleFor(request => request.QuickType)
        .Must(quickType => !string.IsNullOrWhiteSpace(quickType) && QuickMessages.IsValid(quickType.Trim()))
        .WithError(GroupErrors.InvalidMessage($"quickType phải là một trong: {string.Join(", ", QuickMessages.All)}."));
    });

    When(request => ResolveEffectiveType(request) == GroupMessageType.Text, () =>
    {
      RuleFor(request => request.Text)
        .Must(text => !string.IsNullOrWhiteSpace(text) && text.Trim().Length <= GroupMessage.MaxTextLength)
        .WithError(GroupErrors.InvalidMessage($"Nội dung tin nhắn văn bản phải từ 1 đến {GroupMessage.MaxTextLength} ký tự."));
    });

    When(request => ResolveEffectiveType(request) == GroupMessageType.Image, () =>
    {
      RuleFor(request => request.MediaPath)
        .Must(mediaPath => !string.IsNullOrWhiteSpace(mediaPath) && mediaPath.Trim().Length <= GroupMessage.MaxMediaPathLength)
        .WithError(GroupErrors.InvalidMessage("mediaPath là bắt buộc cho tin nhắn hình ảnh."));

      RuleFor(request => request.Text)
        .Must(caption => caption!.Trim().Length <= GroupMessage.MaxImageCaptionLength)
        .When(request => !string.IsNullOrWhiteSpace(request.Text))
        .WithError(GroupErrors.InvalidMessage($"Chú thích ảnh tối đa {GroupMessage.MaxImageCaptionLength} ký tự."));
    });

    When(request => ResolveEffectiveType(request) == GroupMessageType.Location, () =>
    {
      RuleFor(request => request)
        .Must(request => request.Lat.HasValue && request.Lng.HasValue && GeoPoint.Create(request.Lat.Value, request.Lng.Value).IsSuccess)
        .WithError(GroupErrors.InvalidMessage("Tin nhắn vị trí cần có lat và lng hợp lệ."));

      RuleFor(request => request.PlaceName)
        .Must(placeName => placeName!.Trim().Length <= GroupMessage.MaxPlaceNameLength)
        .When(request => !string.IsNullOrWhiteSpace(request.PlaceName))
        .WithError(GroupErrors.InvalidMessage($"Tên địa điểm tối đa {GroupMessage.MaxPlaceNameLength} ký tự."));
    });
  }

  private static bool HasValidType(SendGroupMessageRequest request) => ResolveEffectiveType(request).HasValue;

  private static GroupMessageType? ResolveEffectiveType(SendGroupMessageRequest request)
  {
    if (string.IsNullOrWhiteSpace(request.Type))
    {
      return !string.IsNullOrWhiteSpace(request.QuickType) ? GroupMessageType.Quick : null;
    }

    return EnumWire.TryParse<GroupMessageType>(request.Type.Trim(), out var parsedType) ? parsedType : null;
  }
}
