using FluentValidation;
using RoadMate.Application.Common;
using RoadMate.Application.Inventory.DTOs.Requests;
using RoadMate.Domain.Common;
using RoadMate.Domain.Inventory;

namespace RoadMate.Application.Inventory.Validators;

public sealed class CreatePersonalInventoryItemRequestValidator : AbstractValidator<CreatePersonalInventoryItemRequest>
{
  public CreatePersonalInventoryItemRequestValidator()
  {
    RuleFor(request => request.Category)
      .Cascade(CascadeMode.Stop)
      .NotEmpty().WithError(InventoryErrors.InvalidCategory)
      .Must(category => EnumWire.TryParse<InventoryCategory>(category.Trim(), out _)).WithError(InventoryErrors.InvalidCategory);

    RuleFor(request => request.Name)
      .Cascade(CascadeMode.Stop)
      .NotEmpty().WithError(InventoryErrors.InvalidName)
      .Must(name => name.Trim().Length is >= TripInventoryItem.MinNameLength and <= TripInventoryItem.MaxNameLength)
      .WithError(InventoryErrors.InvalidName);

    RuleFor(request => request.Quantity)
      .InclusiveBetween(TripInventoryItem.MinQuantity, TripInventoryItem.MaxQuantity)
      .WithError(InventoryErrors.InvalidQuantity);

    RuleFor(request => request.Unit)
      .Must(unit => unit!.Trim().Length <= TripInventoryItem.MaxUnitLength)
      .When(request => request.Unit is not null)
      .WithError(InventoryErrors.UnitTooLong);

    RuleFor(request => request.Notes)
      .Must(notes => notes!.Trim().Length <= TripInventoryItem.MaxNotesLength)
      .When(request => request.Notes is not null)
      .WithError(InventoryErrors.NotesTooLong);

    RuleFor(request => request.SuggestionRuleKey)
      .Must(ruleKey => ruleKey!.Trim().Length <= TripInventoryItem.MaxSuggestionRuleKeyLength)
      .When(request => request.SuggestionRuleKey is not null)
      .WithError(InventoryErrors.SuggestionRuleKeyTooLong);
  }
}

public sealed class CreateSharedInventoryItemRequestValidator : AbstractValidator<CreateSharedInventoryItemRequest>
{
  public CreateSharedInventoryItemRequestValidator()
  {
    RuleFor(request => request.Category)
      .Cascade(CascadeMode.Stop)
      .NotEmpty().WithError(InventoryErrors.InvalidCategory)
      .Must(category => EnumWire.TryParse<InventoryCategory>(category.Trim(), out _)).WithError(InventoryErrors.InvalidCategory);

    RuleFor(request => request.Name)
      .Cascade(CascadeMode.Stop)
      .NotEmpty().WithError(InventoryErrors.InvalidName)
      .Must(name => name.Trim().Length is >= TripInventoryItem.MinNameLength and <= TripInventoryItem.MaxNameLength)
      .WithError(InventoryErrors.InvalidName);

    RuleFor(request => request.Quantity)
      .InclusiveBetween(TripInventoryItem.MinQuantity, TripInventoryItem.MaxQuantity)
      .WithError(InventoryErrors.InvalidQuantity);

    RuleFor(request => request.Unit)
      .Must(unit => unit!.Trim().Length <= TripInventoryItem.MaxUnitLength)
      .When(request => request.Unit is not null)
      .WithError(InventoryErrors.UnitTooLong);

    RuleFor(request => request.Notes)
      .Must(notes => notes!.Trim().Length <= TripInventoryItem.MaxNotesLength)
      .When(request => request.Notes is not null)
      .WithError(InventoryErrors.NotesTooLong);

    RuleFor(request => request.SuggestionRuleKey)
      .Must(ruleKey => ruleKey!.Trim().Length <= TripInventoryItem.MaxSuggestionRuleKeyLength)
      .When(request => request.SuggestionRuleKey is not null)
      .WithError(InventoryErrors.SuggestionRuleKeyTooLong);
  }
}

public sealed class BulkAddInventoryItemsRequestValidator : AbstractValidator<BulkAddInventoryItemsRequest>
{
  public BulkAddInventoryItemsRequestValidator()
  {
    RuleFor(request => request.Scope)
      .Must(scope => EnumWire.TryParse<InventoryScope>(scope!.Trim(), out _))
      .When(request => !string.IsNullOrWhiteSpace(request.Scope))
      .WithError(InventoryErrors.InvalidScope);

    RuleFor(request => request.Items)
      .Cascade(CascadeMode.Stop)
      .NotNull().WithError(InventoryErrors.InvalidBatch)
      .Must(items => items.Count > 0 && items.Count <= TripInventoryItem.MaxActiveItemsPerContainer)
      .WithError(InventoryErrors.InvalidBatch);

    RuleForEach(request => request.Items).SetValidator(new BulkAddInventoryItemEntryRequestValidator());
  }
}

public sealed class BulkAddInventoryItemEntryRequestValidator : AbstractValidator<BulkAddInventoryItemEntryRequest>
{
  public BulkAddInventoryItemEntryRequestValidator()
  {
    RuleFor(entry => entry.Scope)
      .Must(scope => EnumWire.TryParse<InventoryScope>(scope!.Trim(), out _))
      .When(entry => !string.IsNullOrWhiteSpace(entry.Scope))
      .WithError(InventoryErrors.InvalidScope);

    RuleFor(entry => entry.Category)
      .Cascade(CascadeMode.Stop)
      .NotEmpty().WithError(InventoryErrors.InvalidCategory)
      .Must(category => EnumWire.TryParse<InventoryCategory>(category.Trim(), out _)).WithError(InventoryErrors.InvalidCategory);

    RuleFor(entry => entry.Name)
      .Cascade(CascadeMode.Stop)
      .NotEmpty().WithError(InventoryErrors.InvalidName)
      .Must(name => name.Trim().Length is >= TripInventoryItem.MinNameLength and <= TripInventoryItem.MaxNameLength)
      .WithError(InventoryErrors.InvalidName);

    RuleFor(entry => entry.Quantity)
      .InclusiveBetween(TripInventoryItem.MinQuantity, TripInventoryItem.MaxQuantity)
      .WithError(InventoryErrors.InvalidQuantity);

    RuleFor(entry => entry.Unit)
      .Must(unit => unit!.Trim().Length <= TripInventoryItem.MaxUnitLength)
      .When(entry => entry.Unit is not null)
      .WithError(InventoryErrors.UnitTooLong);

    RuleFor(entry => entry.Notes)
      .Must(notes => notes!.Trim().Length <= TripInventoryItem.MaxNotesLength)
      .When(entry => entry.Notes is not null)
      .WithError(InventoryErrors.NotesTooLong);

    RuleFor(entry => entry.SuggestionRuleKey)
      .Must(ruleKey => ruleKey!.Trim().Length <= TripInventoryItem.MaxSuggestionRuleKeyLength)
      .When(entry => entry.SuggestionRuleKey is not null)
      .WithError(InventoryErrors.SuggestionRuleKeyTooLong);
  }
}

public sealed class UpdateInventoryItemRequestValidator : AbstractValidator<UpdateInventoryItemRequest>
{
  public UpdateInventoryItemRequestValidator()
  {
    RuleFor(request => request.Category)
      .Must(category => EnumWire.TryParse<InventoryCategory>(category!.Trim(), out _))
      .When(request => request.Category is not null)
      .WithError(InventoryErrors.InvalidCategory);

    RuleFor(request => request.Status)
      .Must(status => EnumWire.TryParse<InventoryItemStatus>(status!.Trim(), out _))
      .When(request => request.Status is not null)
      .WithError(InventoryErrors.InvalidStatus);

    RuleFor(request => request.Name)
      .Must(name => name!.Trim().Length is >= TripInventoryItem.MinNameLength and <= TripInventoryItem.MaxNameLength)
      .When(request => request.Name is not null)
      .WithError(InventoryErrors.InvalidName);

    RuleFor(request => request.Quantity)
      .InclusiveBetween(TripInventoryItem.MinQuantity, TripInventoryItem.MaxQuantity)
      .When(request => request.Quantity.HasValue)
      .WithError(InventoryErrors.InvalidQuantity);

    RuleFor(request => request.Unit)
      .Must(unit => unit!.Trim().Length <= TripInventoryItem.MaxUnitLength)
      .When(request => request.Unit is not null)
      .WithError(InventoryErrors.UnitTooLong);

    RuleFor(request => request.Notes)
      .Must(notes => notes!.Trim().Length <= TripInventoryItem.MaxNotesLength)
      .When(request => request.Notes is not null)
      .WithError(InventoryErrors.NotesTooLong);
  }
}

public sealed class ApplyInventoryTemplateRequestValidator : AbstractValidator<ApplyInventoryTemplateRequest>
{
  public ApplyInventoryTemplateRequestValidator()
  {
    RuleFor(request => request.Scope)
      .Must(scope => EnumWire.TryParse<InventoryScope>(scope!.Trim(), out _))
      .When(request => !string.IsNullOrWhiteSpace(request.Scope))
      .WithError(InventoryErrors.InvalidScope);
  }
}
