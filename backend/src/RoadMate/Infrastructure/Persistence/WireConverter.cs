using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using RoadMate.Domain.Common;

namespace RoadMate.Infrastructure.Persistence;

/// <summary>enum ⇄ legacy wire string (the values the previous version stored, e.g. "lowBattery").</summary>
public sealed class WireConverter<T>() : ValueConverter<T, string>(enumValue => EnumWire.ToWire(enumValue), wireValue => Parse(wireValue)) where T : struct, Enum
{
  private static T Parse(string wireValue) => EnumWire.TryParse<T>(wireValue, out var parsedValue) ? parsedValue : throw new InvalidOperationException($"Giá trị '{wireValue}' không hợp lệ cho {typeof(T).Name}.");
}
