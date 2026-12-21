using RoadMate.Application.Accounts.DTOs.Responses;
using RoadMate.Application.Accounts.DTOs.Requests;
using RoadMate.Domain.Common;
using RoadMate.Domain.Users;

namespace RoadMate.Application.Accounts.Mappers;

public static class AccountMappers
{
  public static UserResponse ToResponse(this User user) => new(user.Id, user.Name, user.Email, user.Phone, user.AvatarUrl, user.BloodType, user.MedicalNotes,
    user.VehicleType, user.PlateNumber, user.IdleMinutes, EnumWire.ToWire(user.CrashSensitivity), user.Language, user.Theme,
    EnumWire.ToWire(user.Role), user.IsBanned);

  /// <summary>Request → domain update (null = keep). Sensitivity was already validated by the request validator.</summary>
  public static ProfileUpdate ToUpdate(this UpdateProfileRequest request) =>
    new(request.Name, request.AvatarUrl, request.BloodType, request.MedicalNotes, request.VehicleType, request.PlateNumber, request.IdleMinutes,
      EnumWire.TryParse<CrashSensitivity>(request.CrashSensitivity, out var crashSensitivity) ? crashSensitivity : null, request.Language, request.Theme, request.FcmToken);
}
