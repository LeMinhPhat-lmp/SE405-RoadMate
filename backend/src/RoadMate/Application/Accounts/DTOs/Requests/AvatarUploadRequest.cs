namespace RoadMate.Application.Accounts.DTOs.Requests;

public sealed record AvatarUploadRequest(byte[] Png)
{
  public const int MaxBytes = 2 * 1024 * 1024;
}
