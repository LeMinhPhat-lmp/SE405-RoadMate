using RoadMate.Domain.Abstractions;
using RoadMate.Domain.Common;
using RoadMate.Domain.Events;
using RoadMate.Domain.Groups;
using RoadMate.Domain.Trips;
using RoadMate.Domain.Users;

namespace RoadMate.Domain.Inventory;

public sealed class TripInventoryItem : FullAuditedEntity, IAggregateRoot
{
  public const int MaxActiveItemsPerContainer = 150;
  public const int MinNameLength = 1;
  public const int MaxNameLength = 120;
  public const int MinQuantity = 1;
  public const int MaxQuantity = 999;
  public const int MaxUnitLength = 30;
  public const int MaxNotesLength = 500;
  public const int MaxSuggestionRuleKeyLength = 64;

  private TripInventoryItem() { }

  public InventoryScope Scope { get; private set; }
  public Guid? TripId { get; private set; }
  public Guid? GroupId { get; private set; }
  public Guid OwnerUserId { get; private set; }
  public Guid? AssignedToUserId { get; private set; }
  public InventoryCategory Category { get; private set; }
  public string Name { get; private set; } = string.Empty;
  public int Quantity { get; private set; } = 1;
  public string? Unit { get; private set; }
  public InventoryItemStatus Status { get; private set; } = InventoryItemStatus.Needed;
  public bool IsEssential { get; private set; }
  public string? Notes { get; private set; }
  public int SortOrder { get; private set; }
  public string? SuggestionRuleKey { get; private set; }

  public Trip? Trip { get; private set; }
  public Group? Group { get; private set; }
  public User? OwnerUser { get; private set; }
  public User? AssignedToUser { get; private set; }

  public static Result<TripInventoryItem> CreatePersonal(
    Guid tripId,
    Guid ownerUserId,
    InventoryCategory category,
    string name,
    int quantity = 1,
    string? unit = null,
    bool isEssential = false,
    string? notes = null,
    int sortOrder = 0,
    string? suggestionRuleKey = null)
  {
    if (tripId == Guid.Empty) return Errors.TripNotFound;
    if (ownerUserId == Guid.Empty) return Errors.UserNotSynced;

    return CreateValidated(
      InventoryScope.Personal,
      tripId,
      groupId: null,
      ownerUserId,
      assignedToUserId: null,
      category,
      name,
      quantity,
      unit,
      isEssential,
      notes,
      sortOrder,
      suggestionRuleKey);
  }

  public static Result<TripInventoryItem> CreateShared(
    Guid groupId,
    Guid ownerUserId,
    InventoryCategory category,
    string name,
    int quantity = 1,
    string? unit = null,
    Guid? assignedToUserId = null,
    bool isEssential = false,
    string? notes = null,
    int sortOrder = 0,
    string? suggestionRuleKey = null)
  {
    if (groupId == Guid.Empty) return GroupErrors.NotFound;
    if (ownerUserId == Guid.Empty) return Errors.UserNotSynced;

    return CreateValidated(
      InventoryScope.Shared,
      tripId: null,
      groupId,
      ownerUserId,
      assignedToUserId,
      category,
      name,
      quantity,
      unit,
      isEssential,
      notes,
      sortOrder,
      suggestionRuleKey);
  }

  public Result UpdateDetails(
    InventoryCategory? category,
    string? name,
    int? quantity,
    string? unit,
    InventoryItemStatus? status,
    bool? isEssential,
    string? notes,
    int? sortOrder,
    Guid? assignedToUserId,
    bool shouldUpdateAssignee,
    DateTimeOffset updatedAt)
  {
    if (Scope == InventoryScope.Personal && shouldUpdateAssignee)
    {
      return InventoryErrors.CannotAssignPersonalItem;
    }

    string? normalizedName = null;
    if (name is not null)
    {
      normalizedName = name.Trim();
      if (normalizedName.Length < MinNameLength || normalizedName.Length > MaxNameLength)
      {
        return InventoryErrors.InvalidName;
      }
    }

    if (quantity is { } requestedQuantity && (requestedQuantity < MinQuantity || requestedQuantity > MaxQuantity))
    {
      return InventoryErrors.InvalidQuantity;
    }

    string? normalizedUnit = null;
    if (unit is not null)
    {
      normalizedUnit = NormalizeOptional(unit);
      if (normalizedUnit is { Length: > MaxUnitLength }) return InventoryErrors.UnitTooLong;
    }

    string? normalizedNotes = null;
    if (notes is not null)
    {
      normalizedNotes = NormalizeOptional(notes);
      if (normalizedNotes is { Length: > MaxNotesLength }) return InventoryErrors.NotesTooLong;
    }

    if (category is { } updatedCategory) Category = updatedCategory;
    if (normalizedName is not null) Name = normalizedName;
    if (quantity is { } updatedQuantity) Quantity = updatedQuantity;
    if (unit is not null) Unit = normalizedUnit;
    if (status is { } updatedStatus) Status = updatedStatus;
    if (isEssential is { } updatedIsEssential) IsEssential = updatedIsEssential;
    if (notes is not null) Notes = normalizedNotes;
    if (sortOrder is { } updatedSortOrder) SortOrder = updatedSortOrder;
    if (shouldUpdateAssignee) AssignedToUserId = assignedToUserId;

    Touch(updatedAt);
    return Result.Success();
  }

  public Result Claim(Guid userId)
  {
    if (Scope != InventoryScope.Shared) return InventoryErrors.CannotAssignPersonalItem;
    if (userId == Guid.Empty) return InventoryErrors.AssigneeNotInGroup;
    if (AssignedToUserId.HasValue) return InventoryErrors.AlreadyAssigned;

    AssignedToUserId = userId;
    return Result.Success();
  }

  public void UnassignOnMemberRemoved()
  {
    AssignedToUserId = null;
    Status = InventoryItemStatus.Needed;
  }

  public void RecordUnassignedBatch(Guid groupId, Guid removedUserId, int unassignedCount, DateTimeOffset occurredAt) =>
    AddEvent(new SharedInventoryUnassigned(groupId, removedUserId, unassignedCount, occurredAt));

  private static Result<TripInventoryItem> CreateValidated(
    InventoryScope scope,
    Guid? tripId,
    Guid? groupId,
    Guid ownerUserId,
    Guid? assignedToUserId,
    InventoryCategory category,
    string name,
    int quantity,
    string? unit,
    bool isEssential,
    string? notes,
    int sortOrder,
    string? suggestionRuleKey)
  {
    var hasValidScopeInvariant =
      (scope == InventoryScope.Personal && tripId.HasValue && !groupId.HasValue) ||
      (scope == InventoryScope.Shared && groupId.HasValue);
    if (!hasValidScopeInvariant) return InventoryErrors.InvalidScope;

    var normalizedName = (name ?? string.Empty).Trim();
    if (normalizedName.Length < MinNameLength || normalizedName.Length > MaxNameLength)
    {
      return InventoryErrors.InvalidName;
    }

    if (quantity < MinQuantity || quantity > MaxQuantity) return InventoryErrors.InvalidQuantity;

    var normalizedUnit = NormalizeOptional(unit);
    if (normalizedUnit is { Length: > MaxUnitLength }) return InventoryErrors.UnitTooLong;

    var normalizedNotes = NormalizeOptional(notes);
    if (normalizedNotes is { Length: > MaxNotesLength }) return InventoryErrors.NotesTooLong;

    var normalizedRuleKey = NormalizeOptional(suggestionRuleKey)?.ToLowerInvariant();
    if (normalizedRuleKey is { Length: > MaxSuggestionRuleKeyLength }) return InventoryErrors.SuggestionRuleKeyTooLong;

    return new TripInventoryItem
    {
      Id = Guid.NewGuid(),
      Scope = scope,
      TripId = tripId,
      GroupId = groupId,
      OwnerUserId = ownerUserId,
      AssignedToUserId = assignedToUserId,
      Category = category,
      Name = normalizedName,
      Quantity = quantity,
      Unit = normalizedUnit,
      Status = InventoryItemStatus.Needed,
      IsEssential = isEssential,
      Notes = normalizedNotes,
      SortOrder = sortOrder,
      SuggestionRuleKey = normalizedRuleKey
    };
  }

  private static string? NormalizeOptional(string? value) =>
    string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
