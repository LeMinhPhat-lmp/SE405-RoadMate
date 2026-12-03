using RoadMate.Application.Contacts.DTOs.Requests;
using RoadMate.Application.Contacts.DTOs.Responses;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Contacts.Interfaces;

public interface IEmergencyContactService
{
  Task<Result<List<ContactResponse>>> ListAsync(Guid userId, CancellationToken cancellationToken);
  Task<Result<ContactResponse>> CreateAsync(Guid userId, ContactRequest request, CancellationToken cancellationToken);
  Task<Result<ContactResponse>> UpdateAsync(Guid userId, Guid contactId, ContactRequest request, CancellationToken cancellationToken);
  Task<Result> DeleteAsync(Guid userId, Guid contactId, CancellationToken cancellationToken);
}
