using RoadMate.Application.Abstractions.Storage;

namespace RoadMate.Application.Journal;

/// <summary>Loại file và dung lượng được phép cho ảnh/video nhật ký (hàm thuần).</summary>
public static class MediaPolicy
{
  public const string PhotoKind = "photo", VideoKind = "video";
  private static readonly Dictionary<string, string> ImageTypes = new() { ["image/jpeg"] = ".jpg", ["image/png"] = ".png", ["image/webp"] = ".webp" };
  private static readonly Dictionary<string, string> VideoTypes = new() { ["video/mp4"] = ".mp4", ["video/quicktime"] = ".mov" };

  public static bool IsMediaKind(string mediaKind) => mediaKind is PhotoKind or VideoKind;

  /// <summary>Đuôi file tương ứng content type của loại <paramref name="mediaKind"/>; false nếu không được phép.</summary>
  public static bool TryGetExtension(string mediaKind, string contentType, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? extension)
  {
    var extensionMap = mediaKind == PhotoKind ? ImageTypes : mediaKind == VideoKind ? VideoTypes : null;
    if (extensionMap is not null && extensionMap.TryGetValue(contentType, out var matchedExtension))
    {
      extension = matchedExtension;
      return true;
    }
    extension = null;
    return false;
  }

  public static long MaxBytes(string mediaKind, StorageOptions storageOptions) => mediaKind == VideoKind ? storageOptions.MaxVideoBytes : storageOptions.MaxImageBytes;
}
