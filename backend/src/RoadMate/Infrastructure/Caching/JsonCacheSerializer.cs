using System.Text.Json;

namespace RoadMate.Infrastructure.Caching;

/// <summary>Serialization strategy for distributed cache payloads.</summary>
public interface ICacheSerializer
{
  byte[] Serialize<T>(T value);
  bool TryDeserialize<T>(ReadOnlySpan<byte> payload, out T? value);
}

/// <summary>System.Text.Json serializer for cache entries.</summary>
public sealed class JsonCacheSerializer : ICacheSerializer
{
  private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
  {
    PropertyNameCaseInsensitive = true
  };

  public byte[] Serialize<T>(T value) => JsonSerializer.SerializeToUtf8Bytes(value, SerializerOptions);

  public bool TryDeserialize<T>(ReadOnlySpan<byte> payload, out T? value)
  {
    if (payload.IsEmpty)
    {
      value = default;
      return false;
    }

    try
    {
      value = JsonSerializer.Deserialize<T>(payload, SerializerOptions);
      return value is not null;
    }
    catch (JsonException)
    {
      value = default;
      return false;
    }
  }
}
