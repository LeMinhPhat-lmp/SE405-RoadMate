using RoadMate.Domain.Common;

namespace RoadMate.Application.Abstractions.Storage;

/// <summary>
/// Cổng duy nhất tới Firebase Storage (GCS) cho media: ký URL (pre-signed, V4) để client upload/đọc trực tiếp,
/// ngoại trừ ảnh đại diện nhỏ do máy chủ ghi trực tiếp. Chữ ký tạo cục bộ bằng private key của service account (không gọi mạng).
/// </summary>
public interface IMediaStorage
{
  Task<Result<string>> UploadAvatarAsync(Guid userId, byte[] png, CancellationToken cancellationToken);
  Task DeleteAvatarAsync(Guid userId, string url, CancellationToken cancellationToken);

  /// <summary>URL PUT để upload đúng <paramref name="contentType"/> (và tối đa <paramref name="maximumBytes"/> nếu bật EnforceSizeLimit).</summary>
  Result<SignedUpload> CreateUploadUrl(string objectPath, string contentType, long maximumBytes);

  /// <summary>URL GET có hạn để đọc object.</summary>
  Result<SignedUrl> CreateDownloadUrl(string objectPath);

  /// <summary>Metadata object (kích thước, content type); NotFound nếu chưa upload.</summary>
  Task<Result<StoredObject>> GetObjectAsync(string objectPath, CancellationToken cancellationToken);

  /// <summary>Xoá best-effort một object trên Storage (dùng dọn file bị từ chối khi xác minh).</summary>
  Task DeleteObjectAsync(string objectPath, CancellationToken cancellationToken = default);
}
