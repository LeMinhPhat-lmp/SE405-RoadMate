namespace RoadMate.Application.Common;

/// <summary>Persistence-neutral exceptions raised by the UnitOfWork (Infrastructure translates provider exceptions into these).</summary>
public class UniqueViolationException(string? constraintName = null, Exception? innerException = null) : Exception("Vi phạm ràng buộc duy nhất.", innerException)
{
  public string? Constraint { get; } = constraintName;
}
