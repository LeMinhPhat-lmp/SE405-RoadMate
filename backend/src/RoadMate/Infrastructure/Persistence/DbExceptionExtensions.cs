using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace RoadMate.Infrastructure.Persistence;

public static class DbExceptionExtensions
{
  private const string UniqueViolation = "23505";
  private const string ForeignKeyViolation = "23503";

  public static bool IsUniqueViolation(this DbUpdateException exception) => exception.InnerException is PostgresException { SqlState: UniqueViolation };
  public static bool IsForeignKeyViolation(this DbUpdateException exception) => exception.InnerException is PostgresException { SqlState: ForeignKeyViolation };
}
