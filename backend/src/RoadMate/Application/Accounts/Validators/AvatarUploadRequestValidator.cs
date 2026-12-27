using System.Buffers.Binary;
using FluentValidation;
using RoadMate.Application.Accounts.DTOs.Requests;

namespace RoadMate.Application.Accounts.Validators;

public sealed class AvatarUploadRequestValidator : AbstractValidator<AvatarUploadRequest>
{
  public AvatarUploadRequestValidator()
  {
    RuleFor(request => request.Png)
      .Must(IsSquarePng)
      .WithErrorCode("INVALID_AVATAR")
      .WithMessage("Ảnh đại diện phải là PNG 512 × 512 pixel, tối đa 2 MB.");
  }

  // Check the PNG envelope and dimensions without decoding an untrusted bitmap.
  private static bool IsSquarePng(byte[]? bytes)
  {
    if (bytes is not { Length: >= 58 and <= AvatarUploadRequest.MaxBytes }) return false;
    ReadOnlySpan<byte> data = bytes;
    if (data[0] != 0x89 || !data[1..].StartsWith("PNG\r\n\u001a\n"u8)) return false;
    data = data[8..];
    if (!data.StartsWith("\0\0\0\rIHDR"u8) ||
        BinaryPrimitives.ReadUInt32BigEndian(data[8..]) != 512 ||
        BinaryPrimitives.ReadUInt32BigEndian(data[12..]) != 512) return false;

    var hasPixels = false;
    data = data[25..];
    while (data.Length >= 12)
    {
      var size = BinaryPrimitives.ReadUInt32BigEndian(data);
      if (size > data.Length - 12) return false;
      var type = data.Slice(4, 4);
      if (type.SequenceEqual("IEND"u8)) return hasPixels && size == 0 && data.Length == 12;
      if (type.SequenceEqual("IHDR"u8)) return false;
      if (type.SequenceEqual("IDAT"u8) && size > 0) hasPixels = true;
      data = data[((int)size + 12)..];
    }
    return false;
  }
}
