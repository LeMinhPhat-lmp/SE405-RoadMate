using RoadMate.Domain.Abstractions;
using RoadMate.Domain.Admin;
using RoadMate.Domain.Common;
using RoadMate.Domain.ValueObjects;

namespace RoadMate.Domain.Users;

public sealed class User : FullAuditedEntity, IAggregateRoot
{
  private readonly List<EmergencyContact> _contacts = [];

  private User()
  {
    IdleMinutes = 15;
    CrashSensitivity = CrashSensitivity.Medium;
    Language = "vi";
    Theme = "system";
  }

  public string FirebaseUid { get; private set; } = default!;
  public string Name { get; private set; } = "";
  public string? Email { get; private set; }
  /// <summary>Only from the verified phone_number claim.</summary>
  public string? Phone { get; private set; }
  public string? AvatarUrl { get; private set; }
  public string? BloodType { get; private set; }
  public string? MedicalNotes { get; private set; }
  public string? VehicleType { get; private set; }
  public string? PlateNumber { get; private set; }
  public int IdleMinutes { get; private set; } = 15;
  public CrashSensitivity CrashSensitivity { get; private set; } = CrashSensitivity.Medium;
  public string Language { get; private set; } = "vi";
  public string Theme { get; private set; } = "system";
  public string? FcmToken { get; private set; }
  public UserRole Role { get; private set; } = UserRole.User;
  public bool IsBanned { get; private set; }
  public DateTimeOffset? BannedAt { get; private set; }
  public string? BanReason { get; private set; }
  public Guid? BannedBy { get; private set; }

  public bool IsAdmin => Role == UserRole.Admin;

  public IReadOnlyCollection<EmergencyContact> Contacts => _contacts.AsReadOnly();
  public int ActiveContactCount => _contacts.Count(contact => !contact.IsDeleted);

  public static User Create(string firebaseUid, string? email, string name)
  {
    return new User
    {
      Id = Guid.NewGuid(),
      FirebaseUid = firebaseUid,
      Email = string.IsNullOrWhiteSpace(email) ? null : email,
      Name = name
    };
  }

  public void ApplyAuthSync(string? name, string? fcmToken, string? verifiedPhone)
  {
    if (string.IsNullOrWhiteSpace(Name) && !string.IsNullOrWhiteSpace(name))
    {
      Name = name.Trim();
    }
    if (!string.IsNullOrWhiteSpace(fcmToken))
    {
      FcmToken = fcmToken;
    }
    if (!string.IsNullOrWhiteSpace(verifiedPhone))
    {
      Phone = verifiedPhone;
    }
  }

  public Result UpdateProfile(ProfileUpdate profileUpdate)
  {
    if (profileUpdate.IdleMinutes is { } idleMinutes && (idleMinutes < 1 || idleMinutes > 240))
    {
      return Errors.InvalidIdle;
    }
    if (!string.IsNullOrWhiteSpace(profileUpdate.Name))
    {
      Name = profileUpdate.Name.Trim();
    }
    if (profileUpdate.AvatarUrl != null)
    {
      var trimmedAvatarUrl = profileUpdate.AvatarUrl.Trim();
      if (trimmedAvatarUrl.Length > 0 && (!Uri.TryCreate(trimmedAvatarUrl, UriKind.Absolute, out var avatarUri) || avatarUri.Scheme != Uri.UriSchemeHttps))
      {
        return Error.Validation("INVALID_AVATAR_URL", "avatarUrl phải là đường dẫn https:// hợp lệ.");
      }
      AvatarUrl = trimmedAvatarUrl.Length == 0 ? null : trimmedAvatarUrl;
    }
    if (profileUpdate.BloodType != null) BloodType = profileUpdate.BloodType;
    if (profileUpdate.MedicalNotes != null) MedicalNotes = profileUpdate.MedicalNotes;
    if (profileUpdate.VehicleType != null) VehicleType = profileUpdate.VehicleType;
    if (profileUpdate.PlateNumber != null) PlateNumber = profileUpdate.PlateNumber;
    if (profileUpdate.IdleMinutes is { } updatedIdleMinutes) IdleMinutes = updatedIdleMinutes;
    if (profileUpdate.CrashSensitivity is { } updatedCrashSensitivity) CrashSensitivity = updatedCrashSensitivity;
    if (profileUpdate.Language != null) Language = profileUpdate.Language;
    if (profileUpdate.Theme != null) Theme = profileUpdate.Theme;
    if (!string.IsNullOrWhiteSpace(profileUpdate.FcmToken)) FcmToken = profileUpdate.FcmToken;
    return Result.Success();
  }

  public Result<EmergencyContact> AddContact(string name, PhoneNumber phoneNumber, string? relation, int? priority, Guid? linkedUserId, DateTimeOffset? now = null)
  {
    if (string.IsNullOrWhiteSpace(name))
    {
      return Errors.InvalidName;
    }
    if (ActiveContactCount >= 5)
    {
      return Errors.ContactLimit;
    }
    if (_contacts.Any(contact => !contact.IsDeleted && contact.Phone == phoneNumber.Value))
    {
      return Error.Conflict("DUPLICATE_CONTACT_PHONE", "Số điện thoại này đã có trong danh bạ khẩn cấp.");
    }
    int contactPriority = priority.HasValue ? priority.Value : ActiveContactCount + 1;
    var emergencyContact = EmergencyContact.Create(Id, name, phoneNumber, relation, contactPriority, linkedUserId);
    _contacts.Add(emergencyContact);
    Touch(now ?? (UpdatedAt ?? DateTimeOffset.UnixEpoch).AddMicroseconds(1));
    return emergencyContact;
  }

  public Result<EmergencyContact> RemoveContact(Guid contactId, Guid actorUserId, DateTimeOffset deletedAt)
  {
    var emergencyContact = _contacts.FirstOrDefault(contact => contact.Id == contactId);
    if (emergencyContact is null)
    {
      return Errors.ContactNotFound;
    }
    emergencyContact.SoftDelete(actorUserId, deletedAt);
    Touch(deletedAt);
    return emergencyContact;
  }

  public bool SetRole(UserRole targetRole, DateTimeOffset updatedAt)
  {
    if (Role == targetRole) return false;
    Role = targetRole;
    Touch(updatedAt);
    return true;
  }

  public Result Ban(Guid actorUserId, string? reason, DateTimeOffset bannedAt)
  {
    if (IsBanned) return AdminErrors.UserAlreadyBanned;
    var trimmedReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
    if (trimmedReason is { Length: > AdminErrors.MaxBanReasonLength })
    {
      return AdminErrors.BanReasonTooLong;
    }

    IsBanned = true;
    BannedAt = bannedAt;
    BanReason = trimmedReason;
    BannedBy = actorUserId;
    Touch(bannedAt);
    return Result.Success();
  }

  public Result Unban(DateTimeOffset unbannedAt)
  {
    if (!IsBanned) return AdminErrors.UserNotBanned;
    IsBanned = false;
    BannedAt = null;
    BanReason = null;
    BannedBy = null;
    Touch(unbannedAt);
    return Result.Success();
  }
}
