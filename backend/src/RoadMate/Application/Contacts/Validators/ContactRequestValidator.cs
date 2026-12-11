using FluentValidation;
using RoadMate.Application.Common;
using RoadMate.Application.Contacts.DTOs.Requests;
using RoadMate.Domain.Common;
using RoadMate.Domain.ValueObjects;

namespace RoadMate.Application.Contacts.Validators;

public sealed class ContactRequestValidator : AbstractValidator<ContactRequest>
{
  public ContactRequestValidator()
  {
    RuleFor(request => request.Name)
      .Cascade(CascadeMode.Stop)
      .NotEmpty().WithError(Errors.InvalidName)
      .MaximumLength(200).WithError(Errors.InvalidName);

    RuleFor(request => request.Phone)
      .Must(phoneNumber => PhoneNumber.ParseVietnam(phoneNumber).IsSuccess)
      .WithError(Errors.InvalidPhone);

    RuleFor(request => request.Relation)
      .MaximumLength(50)
      .When(request => request.Relation is not null)
      .WithErrorCode("INVALID_RELATION")
      .WithMessage("Mối quan hệ tối đa 50 ký tự.");

    RuleFor(request => request.Priority)
      .InclusiveBetween(1, 5)
      .When(request => request.Priority.HasValue)
      .WithErrorCode("INVALID_PRIORITY")
      .WithMessage("Độ ưu tiên phải từ 1 đến 5.");
  }
}
