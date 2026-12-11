using FluentValidation;
using FluentValidation.Results;
using RoadMate.Application.Common;
using RoadMate.Application.Social.DTOs.Requests;
using RoadMate.Domain.Common;
using RoadMate.Domain.Social;
using RoadMate.Domain.Trips;

namespace RoadMate.Application.Social.Validators;

public sealed class UpdateTripVisibilityRequestValidator : AbstractValidator<UpdateTripVisibilityRequest>
{
  public UpdateTripVisibilityRequestValidator()
  {
    RuleFor(request => request.Visibility)
      .Must(visibility => EnumWire.TryParse<TripVisibility>(visibility?.Trim(), out _))
      .WithError(TripSocialErrors.InvalidVisibility);

    RuleFor(request => request.ShareCaption)
      .Must(shareCaption => shareCaption!.Trim().Length <= Trip.MaxShareCaptionLength)
      .When(request => request.ShareCaption is not null)
      .WithError(TripSocialErrors.ShareCaptionTooLong);

    RuleFor(request => request.CoverMediaPath)
      .Must(coverMediaPath => coverMediaPath!.Trim().Length <= Trip.MaxCoverMediaPathLength)
      .When(request => request.CoverMediaPath is not null)
      .WithError(TripSocialErrors.CoverMediaPathTooLong);

    RuleFor(request => request.Tags)
      .Custom((tags, context) =>
      {
        var normalizeResult = TripTags.Normalize(tags);
        if (normalizeResult.IsFailure)
        {
          context.AddFailure(new ValidationFailure(nameof(UpdateTripVisibilityRequest.Tags), normalizeResult.Error.Message)
          {
            ErrorCode = normalizeResult.Error.Code
          });
        }
      })
      .When(request => request.Tags is not null);
  }
}

public sealed class CreateTripCommentRequestValidator : AbstractValidator<CreateTripCommentRequest>
{
  public CreateTripCommentRequestValidator()
  {
    RuleFor(request => request.Content)
      .Must(content => !string.IsNullOrWhiteSpace(content))
      .WithError(TripSocialErrors.CommentContentRequired)
      .Must(content => content.Trim().Length <= TripComment.MaxContentLength)
      .When(request => !string.IsNullOrWhiteSpace(request.Content))
      .WithError(TripSocialErrors.CommentContentTooLong);
  }
}

public sealed class CloneTripRequestValidator : AbstractValidator<CloneTripRequest>
{
  public CloneTripRequestValidator()
  {
    RuleFor(request => request.Title)
      .Must(title => title!.Trim().Length <= Trip.MaxTitleLength)
      .When(request => !string.IsNullOrWhiteSpace(request.Title))
      .WithError(TripSocialErrors.InvalidTitle);
  }
}
