using RoadMate.Application.Contacts.DTOs.Responses;
using RoadMate.Domain.Users;

namespace RoadMate.Application.Contacts.Mappers;

public static class ContactMappers
{
  public static ContactResponse ToDto(this EmergencyContact emergencyContact) => new(emergencyContact.Id, emergencyContact.Name, emergencyContact.Phone, emergencyContact.Relation, emergencyContact.Priority, emergencyContact.LinkedUserId != null);
}
