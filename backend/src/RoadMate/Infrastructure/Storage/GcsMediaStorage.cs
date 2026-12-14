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
