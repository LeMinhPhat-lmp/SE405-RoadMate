using Google;
using Google.Apis.Auth.OAuth2;
using Google.Cloud.Storage.V1;
using RoadMate.Domain.Common;
using RoadMate.Application.Abstractions.Storage;
using Microsoft.Extensions.Options;

namespace RoadMate.Infrastructure.Storage;

/// <summary>
/// Pre-signed URL V4 cho bucket Firebase Storage. Lưu ý: URL ký đi qua GCS (storage.googleapis.com/{bucket}/{object}),
/// quyền kiểm soát bằng IAM của service account – Firebase Storage Security Rules KHÔNG áp dụng cho URL này.
/// </summary>
public class GcsMediaStorage(ServiceAccountCredential serviceAccountCredential, StorageClient storageClient, IOptions<StorageOptions> storageOptions,
  TimeProvider timeProvider, ILogger<GcsMediaStorage> logger) : IMediaStorage, IDisposable
{
  private readonly UrlSigner _urlSigner = UrlSigner.FromCredential(serviceAccountCredential);
  private const string SizeRangeHeader = "x-goog-content-length-range";
  private static readonly Error InvalidMediaPath = Error.Validation("INVALID_MEDIA_PATH", "Đường dẫn media không hợp lệ.");

  private string AvatarPrefix(Guid userId) =>
    $"https://firebasestorage.googleapis.com/v0/b/{storageOptions.Value.Bucket}/o/users%2F{userId:N}%2Favatars%2F";

  public async Task<Result<string>> UploadAvatarAsync(Guid userId, byte[] png, CancellationToken cancellationToken)
  {
    var name = $"{Guid.NewGuid():N}.png";
    // AvatarUrl is persisted on public profiles. A short-lived signed GET would expire.
    var token = Guid.NewGuid().ToString();
    var photo = new Google.Apis.Storage.v1.Data.Object
    {
      Bucket = storageOptions.Value.Bucket,
      Name = $"users/{userId:N}/avatars/{name}",
      ContentType = "image/png",
      Metadata = new Dictionary<string, string> { ["firebaseStorageDownloadTokens"] = token }
    };
    using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
    deadline.CancelAfter(TimeSpan.FromSeconds(15));
    try
    {
      using var image = new MemoryStream(png, writable: false);
      await storageClient.UploadObjectAsync(photo, image, cancellationToken: deadline.Token);
      return $"{AvatarPrefix(userId)}{name}?alt=media&token={token}";
    }
    catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
    {
      logger.LogWarning("Avatar upload timed out for {UserId}", userId);
      return Error.External("AVATAR_TIMEOUT", "Máy chủ lưu ảnh quá lâu. Vui lòng thử lại.");
    }
    catch (Exception e) when (e is GoogleApiException or HttpRequestException or IOException or Google.Apis.Auth.OAuth2.Responses.TokenResponseException)
    {
      var status = e is GoogleApiException api ? api.HttpStatusCode : (e as HttpRequestException)?.StatusCode;
      logger.LogWarning("Avatar upload failed for {UserId} ({Type}, HTTP {Status})", userId, e.GetType().Name, status);
      return status == System.Net.HttpStatusCode.Forbidden
        ? Error.External("AVATAR_STORAGE_DENIED", "Máy chủ chưa có quyền ghi ảnh vào kho lưu trữ.")
        : Error.External("STORAGE_UNAVAILABLE", "Máy chủ không lưu được ảnh. Vui lòng thử lại.");
    }
  }

  public Task DeleteAvatarAsync(Guid userId, string url, CancellationToken cancellationToken)
  {
    // Existing profiles can contain arbitrary HTTPS URLs. Never delete outside this user's avatar folder.
    var prefix = AvatarPrefix(userId);
    if (!url.StartsWith(prefix, StringComparison.Ordinal)) return Task.CompletedTask;
    var file = url[prefix.Length..].Split('?')[0];
    if (file.Length != 36 || !file.EndsWith(".png", StringComparison.Ordinal) ||
        !Guid.TryParseExact(file[..32], "N", out var id)) return Task.CompletedTask;
    return DeleteObjectAsync($"users/{userId:N}/avatars/{id:N}.png", cancellationToken);
  }

  public static bool IsValidObjectPath(string? objectPath)
  {
    if (string.IsNullOrWhiteSpace(objectPath)) return false;
    if (objectPath.StartsWith('/') || objectPath.EndsWith('/')) return false;
    if (objectPath.Contains("//", StringComparison.Ordinal) ||
        objectPath.Contains("..", StringComparison.Ordinal) ||
        objectPath.Contains('\\', StringComparison.Ordinal))
      return false;
    foreach (var ch in objectPath)
    {
      if (char.IsControl(ch) || char.IsWhiteSpace(ch)) return false;
    }
    return objectPath.StartsWith("users/", StringComparison.Ordinal) ||
           objectPath.StartsWith("groups/", StringComparison.Ordinal);
  }

  public Result<SignedUpload> CreateUploadUrl(string objectPath, string contentType, long maximumBytes)
  {
    if (!IsValidObjectPath(objectPath)) return InvalidMediaPath;
    var settings = storageOptions.Value;
    var validityDuration = TimeSpan.FromMinutes(Math.Clamp(settings.UploadUrlMinutes, 1, 60));
    var uploadHeaders = new Dictionary<string, string> { ["Content-Type"] = contentType };
    var requestHeaders = new Dictionary<string, IEnumerable<string>>();
    if (settings.EnforceSizeLimit)
    {
      var sizeRange = $"0,{maximumBytes}";
      uploadHeaders[SizeRangeHeader] = sizeRange;
      requestHeaders[SizeRangeHeader] = [sizeRange];
    }

    try
    {
      var requestTemplate = UrlSigner.RequestTemplate
        .FromBucket(settings.Bucket).WithObjectName(objectPath).WithHttpMethod(HttpMethod.Put)
        .WithContentHeaders(new Dictionary<string, IEnumerable<string>> { ["Content-Type"] = [contentType] });
      if (requestHeaders.Count > 0) requestTemplate = requestTemplate.WithRequestHeaders(requestHeaders);

      var signedUrl = _urlSigner.Sign(requestTemplate, UrlSigner.Options.FromDuration(validityDuration).WithSigningVersion(SigningVersion.V4));
      logger.LogInformation("Đã ký URL upload {ObjectPath} ({ContentType}, tối đa {MaxBytes}B, hạn {Minutes} phút)", objectPath, contentType, maximumBytes, validityDuration.TotalMinutes);
      return new SignedUpload(signedUrl, uploadHeaders, timeProvider.GetUtcNow().UtcDateTime.Add(validityDuration));
    }
    catch (Exception exception) when (exception is not OperationCanceledException)
    {
      logger.LogError(exception, "Ký URL upload thất bại cho {ObjectPath}", objectPath);   // KHÔNG log URL/chữ ký
      return Error.External("STORAGE_SIGN_FAILED", "Không tạo được URL upload.");
    }
  }

  public Result<SignedUrl> CreateDownloadUrl(string objectPath)
  {
    if (!IsValidObjectPath(objectPath)) return InvalidMediaPath;
    var settings = storageOptions.Value;
    var validityDuration = TimeSpan.FromMinutes(Math.Clamp(settings.DownloadUrlMinutes, 1, 24 * 60));
    try
    {
      var requestTemplate = UrlSigner.RequestTemplate.FromBucket(settings.Bucket).WithObjectName(objectPath).WithHttpMethod(HttpMethod.Get);
      var signedUrl = _urlSigner.Sign(requestTemplate, UrlSigner.Options.FromDuration(validityDuration).WithSigningVersion(SigningVersion.V4));
      return new SignedUrl(signedUrl, timeProvider.GetUtcNow().UtcDateTime.Add(validityDuration));
    }
    catch (Exception exception) when (exception is not OperationCanceledException)
    {
      logger.LogError(exception, "Ký URL đọc thất bại cho {ObjectPath}", objectPath);
      return Error.External("STORAGE_SIGN_FAILED", "Không tạo được URL đọc.");
    }
  }

  public async Task<Result<StoredObject>> GetObjectAsync(string objectPath, CancellationToken cancellationToken)
  {
    if (!IsValidObjectPath(objectPath)) return InvalidMediaPath;
    try
    {
      var storageObject = await storageClient.GetObjectAsync(storageOptions.Value.Bucket, objectPath, cancellationToken: cancellationToken);
      return new StoredObject((long)(storageObject.Size ?? 0), storageObject.ContentType);
    }
    catch (GoogleApiException exception) when (exception.HttpStatusCode == System.Net.HttpStatusCode.NotFound)
    {
      return Error.NotFound("MEDIA_NOT_UPLOADED", "File chưa được upload lên Storage.");
    }
    catch (GoogleApiException exception)
    {
      logger.LogError(exception, "Đọc metadata {ObjectPath} thất bại (HTTP {Status})", objectPath, (int)exception.HttpStatusCode);
      return Error.External("STORAGE_UNAVAILABLE", "Không kiểm tra được file trên Storage.");
    }
    catch (HttpRequestException exception)
    {
      logger.LogError(exception, "Lỗi kết nối khi đọc metadata {ObjectPath}", objectPath);
      return Error.External("STORAGE_UNAVAILABLE", "Không kiểm tra được file trên Storage.");
    }
    catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
    {
      logger.LogError(exception, "Quá thời gian chờ khi đọc metadata {ObjectPath}", objectPath);
      return Error.External("STORAGE_UNAVAILABLE", "Không kiểm tra được file trên Storage.");
    }
  }

  public async Task DeleteObjectAsync(string objectPath, CancellationToken cancellationToken = default)
  {
    if (!IsValidObjectPath(objectPath)) return;
    try
    {
      await storageClient.DeleteObjectAsync(storageOptions.Value.Bucket, objectPath, cancellationToken: cancellationToken);
    }
    catch (GoogleApiException exception) when (exception.HttpStatusCode == System.Net.HttpStatusCode.NotFound)
    {
      // Object already absent.
    }
    catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
    {
      logger.LogWarning(exception, "Không xoá được object bị từ chối {ObjectPath} trên Storage", objectPath);
    }
  }

  public void Dispose() => storageClient?.Dispose();
}
