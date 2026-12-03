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
      .NotEmpty()
      .WithError(Errors.InvalidName);

    RuleFor(request => request.Phone)
      .Must(phoneNumber => PhoneNumber.ParseVietnam(phoneNumber).IsSuccess)
      .WithError(Errors.InvalidPhone);
  }
}
