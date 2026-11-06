using System.Data.Common;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Common;

public static class DatabaseUpdateErrors
{
    private const string PostgresUniqueViolation = "23505";
    private const string SqliteUniqueViolation = "UNIQUE constraint failed";

    /// <summary>
    /// For handlers that turn a lost race on a unique index into their own message. Everything else, such as a
    /// foreign key or a lost connection, is not "already exists" and belongs to the central mapping.
    /// </summary>
    public static bool IsUniqueViolation(this DbUpdateException exception) =>
        exception.InnerException is DbException { SqlState: PostgresUniqueViolation }
        || exception.InnerException?.Message.Contains(SqliteUniqueViolation, StringComparison.Ordinal) == true;
}
