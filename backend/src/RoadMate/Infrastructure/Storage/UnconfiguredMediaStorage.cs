using RoadMate.Domain.Common;
using RoadMate.Application.Abstractions.Storage;

namespace RoadMate.Infrastructure.Storage;

/// <summary>Dùng khi chưa nạp được service account: mọi thao tác media trả 503 STORAGE_NOT_CONFIGURED.</summary>
public class UnconfiguredMediaStorage : IMediaStorage
{
  public static readonly Error NotConfigured = Error.NotConfigured("STORAGE_NOT_CONFIGURED",
    "Chưa cấu hình Firebase Storage (Firebase:CredentialPath trỏ tới service account hợp lệ và Storage:Bucket).");

  public Task<Result<string>> UploadAvatarAsync(Guid userId, byte[] png, CancellationToken cancellationToken) =>
    Task.FromResult<Result<string>>(NotConfigured);
  public Task DeleteAvatarAsync(Guid userId, string url, CancellationToken cancellationToken) => Task.CompletedTask;

  public Result<SignedUpload> CreateUploadUrl(string objectPath, string contentType, long maximumBytes) => NotConfigured;
  public Result<SignedUrl> CreateDownloadUrl(string objectPath) => NotConfigured;
  public Task<Result<StoredObject>> GetObjectAsync(string objectPath, CancellationToken cancellationToken) => Task.FromResult<Result<StoredObject>>(NotConfigured);
  public Task DeleteObjectAsync(string objectPath, CancellationToken cancellationToken = default) => Task.CompletedTask;
}
