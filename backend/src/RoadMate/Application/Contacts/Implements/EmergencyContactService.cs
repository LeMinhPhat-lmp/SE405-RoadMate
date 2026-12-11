using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Common;
using RoadMate.Application.Contacts.DTOs.Requests;
using RoadMate.Application.Contacts.DTOs.Responses;
using RoadMate.Application.Contacts.Interfaces;
using RoadMate.Application.Contacts.Mappers;
using RoadMate.Domain.Common;
using RoadMate.Domain.ValueObjects;

namespace RoadMate.Application.Contacts.Implements;

public class EmergencyContactService(IUserRepository userRepository, IEmergencyContactRepository emergencyContactRepository, IUnitOfWork unitOfWork, TimeProvider timeProvider) : IEmergencyContactService
{
  public static readonly Error DuplicateContactPhone = Error.Conflict("DUPLICATE_CONTACT_PHONE", "Số điện thoại này đã có trong danh bạ khẩn cấp.");

  public async Task<Result<List<ContactResponse>>> ListAsync(Guid userId, CancellationToken cancellationToken) =>
    (await emergencyContactRepository.ListForUserAsync(userId, cancellationToken)).Select(emergencyContact => emergencyContact.ToDto()).ToList();

  public Task<Result<ContactResponse>> CreateAsync(Guid userId, ContactRequest request, CancellationToken cancellationToken) =>
    // Two concurrent creates could both see 4 contacts: the User row's xmin token makes one of them retry and see 5.
    OptimisticRetry.RunAsync<ContactResponse>(unitOfWork, async retryCancellationToken =>
    {
      var user = await userRepository.GetWithContactsAsync(userId, retryCancellationToken);
      if (user is null) return Errors.UserNotSynced;
      var phoneNumberResult = PhoneNumber.ParseVietnam(request.Phone);
      if (phoneNumberResult.IsFailure) return phoneNumberResult.Error;
      var linkedUserId = await LinkedUserAsync(phoneNumberResult.Value, userId, retryCancellationToken);
      var addContactResult = user.AddContact(request.Name, phoneNumberResult.Value, request.Relation, request.Priority, linkedUserId, timeProvider.GetUtcNow());
      if (addContactResult.IsFailure) return addContactResult.Error;
      try { await unitOfWork.SaveChangesAsync(retryCancellationToken); }
      catch (UniqueViolationException) { unitOfWork.DiscardChanges(); return DuplicateContactPhone; }
      return addContactResult.Value.ToDto();
    }, cancellationToken: cancellationToken);

  public async Task<Result<ContactResponse>> UpdateAsync(Guid userId, Guid contactId, ContactRequest request, CancellationToken cancellationToken)
  {
    var emergencyContact = await emergencyContactRepository.GetOwnedAsync(userId, contactId, cancellationToken);
    if (emergencyContact is null) return Errors.ContactNotFound;
    var phoneNumberResult = PhoneNumber.ParseVietnam(request.Phone);
    if (phoneNumberResult.IsFailure) return phoneNumberResult.Error;
    var isPhoneChanged = phoneNumberResult.Value.Value != emergencyContact.Phone;
    if (isPhoneChanged)
    {
      var existingContacts = await emergencyContactRepository.ListForUserAsync(userId, cancellationToken);
      if (existingContacts.Any(contact => contact.Id != contactId && contact.Phone == phoneNumberResult.Value.Value))
      {
        return DuplicateContactPhone;
      }
    }
    var linkedUserId = isPhoneChanged ? await LinkedUserAsync(phoneNumberResult.Value, userId, cancellationToken) : emergencyContact.LinkedUserId;
    var updateResult = emergencyContact.Update(request.Name, phoneNumberResult.Value, request.Relation, request.Priority, linkedUserId, shouldRelink: isPhoneChanged);
    if (updateResult.IsFailure) return updateResult.Error;
    try { await unitOfWork.SaveChangesAsync(cancellationToken); }
    catch (UniqueViolationException) { unitOfWork.DiscardChanges(); return DuplicateContactPhone; }
    return emergencyContact.ToDto();
  }

  public async Task<Result> DeleteAsync(Guid userId, Guid contactId, CancellationToken cancellationToken)
  {
    var user = await userRepository.GetWithContactsAsync(userId, cancellationToken);
    if (user is null) return Errors.ContactNotFound;
    var removeResult = user.RemoveContact(contactId, userId, timeProvider.GetUtcNow());
    if (removeResult.IsFailure) return removeResult.Error;
    await unitOfWork.SaveChangesAsync(cancellationToken);
    return Result.Success();
  }

  /// <summary>RoadMate account that owns this verified phone (so the relative can receive push); null when none or it is the owner.</summary>
  private async Task<Guid?> LinkedUserAsync(PhoneNumber phoneNumber, Guid ownerId, CancellationToken cancellationToken)
  {
    var matchedUserId = await userRepository.FindIdByVerifiedPhoneAsync(phoneNumber.Value, cancellationToken);
    return matchedUserId is { } userId && userId != ownerId ? userId : null;
  }
}
