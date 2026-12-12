using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace LanguageInstitute.Infrastructure.Persistence;

/// <summary>What a database failure means for the person who caused it: a sentence and a status.</summary>
public sealed record DatabaseFailure(string Message, int StatusCode);

/// <summary>
/// The one place that reads database errors. Works from PostgreSQL's SQLSTATE and constraint names, plus SQLite's
/// result codes for the test suite. The sentences are keys of the frontend's error dictionary, like any other
/// failure, and the ones handlers already use for the same rule are reused word for word.
/// </summary>
public static class DatabaseErrorMapper
{
    private const string AlreadyExists = "This item already exists.";
    private const string InUse = "This item is used by other records and cannot be deleted.";
    private const string RelatedMissing = "A related item no longer exists. Reload the page and try again.";
    private const string Busy = "The database was busy. Please try again.";
    private const string Unavailable = "The database is not available right now.";

    /// <summary>Unique indexes the user can run into, by database name.</summary>
    private static readonly Dictionary<string, string> UniqueMessages = new(StringComparer.OrdinalIgnoreCase)
    {
        ["IX_AcademicTerms_Code"] = "Term code already exists.",
        ["IX_AssignmentSubmissions_AssignmentId_StudentUserId"] = "Already submitted.",
        ["IX_AttendanceRecords_OccurrenceId_StudentUserId"] = "Attendance already exists for this occurrence and student.",
        ["IX_Certificates_EnrollmentId_Type"] = "A certificate of this type was already issued for this enrollment.",
        ["IX_Certificates_SerialNumber"] = "Could not allocate a unique serial; retry.",
        ["IX_ClassEnrollments_ClassId_StudentUserId"] = "Student is already enrolled.",
        ["IX_ClassMaterials_ClassId_LibraryItemId"] = "Material already linked.",
        ["IX_ClassModuleItems_ModuleId_GrammarLessonId"] = "Grammar lesson already linked to this module.",
        ["IX_ClassModuleItems_ModuleId_LibraryItemId"] = "Library item already linked to this module.",
        ["IX_ClassModuleItems_ModuleId_SortOrder"] = "The order of the items changed meanwhile. Reload the page and try again.",
        ["IX_ClassModules_ClassId_SortOrder"] = "The order of the modules changed meanwhile. Reload the page and try again.",
        ["IX_ClassSessionOccurrences_ClassId_StartsAtUtc"] = "This class already has a session at this time.",
        ["IX_CoursePublicProfiles_CourseId"] = "This course already has a public page.",
        ["IX_Courses_ProgramId_Name"] = "Course name already exists in this program.",
        ["IX_FeePlans_ClassId"] = "A fee plan already exists for this class.",
        ["IX_FeePlans_CourseId"] = "A fee plan already exists for this course.",
        ["IX_ContentLanguages_NormalizedName"] = "This language already exists.",
        ["IX_GrammarLessons_Slug"] = "Slug already exists.",
        ["IX_Articles_Slug"] = "Slug already exists.",
        ["IX_Tags_Slug"] = "Tag already exists.",
        ["IX_ArticleTags_ArticleId_TagId"] = "Tag is already on this article.",
        ["IX_OnlinePaymentIntents_Authority"] = "This payment was already started. Reload the page and try again.",
        ["IX_Programs_Code"] = "Program code already exists.",
        ["IX_Programs_Name"] = "Program name already exists.",
        ["IX_QuizAttempts_QuizId_StudentUserId"] = "Already submitted.",
        ["IX_QuizQuestions_QuizId_BankItemId"] = "Question already in this quiz.",
        ["IX_StudentGrammarLessons_UserId_GrammarLessonId"] = "This lesson is already in the list.",
        ["IX_StudentWords_UserId_LanguageId_NormalizedWord"] = "This word is already in the list.",
        ["IX_TeacherProfiles_UserId"] = "This teacher already has a public profile.",
        ["IX_Users_Email"] = "Email is already registered.",
        ["IX_Users_Username"] = "Username is already registered.",
        ["IX_Users_Phone"] = "Phone is already registered.",
        ["IX_VocabularyWords_LanguageId_NormalizedWord"] = "This word is already in the list.",
        ["IX_WaitlistEntries_ClassId_StudentUserId"] = "Student is already on the waitlist.",
    };

    /// <summary>The database name of every unique index that has a sentence of its own.</summary>
    public static IReadOnlyCollection<string> KnownUniqueIndexes => UniqueMessages.Keys;

    /// <summary>A database failure anywhere in this exception chain, or null when it is not one.</summary>
    public static DatabaseFailure? Map(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            switch (current)
            {
                case DbUpdateConcurrencyException:
                    return new DatabaseFailure("This item was changed or removed by someone else. Reload the page and try again.", 409);
                case PostgresException postgres:
                    return MapPostgres(postgres, exception as DbUpdateException);
                case NpgsqlException:
                    return new DatabaseFailure(Unavailable, 503);
                case DbException sqlite when sqlite.Message.Contains("constraint failed", StringComparison.Ordinal):
                    return MapSqlite(sqlite.Message, exception as DbUpdateException);
            }
        }

        // A write failed for a reason the provider did not explain.
        return exception is DbUpdateException ? new DatabaseFailure("The change could not be saved.", 500) : null;
    }

    private static DatabaseFailure MapPostgres(PostgresException ex, DbUpdateException? update)
    {
        var state = ex.SqlState;
        return state switch
        {
            PostgresErrorCodes.UniqueViolation => Unique(ex.ConstraintName),
            PostgresErrorCodes.ForeignKeyViolation => ForeignKey(update),
            PostgresErrorCodes.NotNullViolation => new DatabaseFailure("A required value is missing.", 400),
            PostgresErrorCodes.CheckViolation or PostgresErrorCodes.ExclusionViolation => new DatabaseFailure("One of the values is not allowed.", 400),
            PostgresErrorCodes.StringDataRightTruncation => new DatabaseFailure("One of the values is too long.", 400),
            PostgresErrorCodes.NumericValueOutOfRange => new DatabaseFailure("One of the numbers is out of range.", 400),
            PostgresErrorCodes.InvalidTextRepresentation or PostgresErrorCodes.InvalidDatetimeFormat or PostgresErrorCodes.DatetimeFieldOverflow
                => new DatabaseFailure("One of the values has an invalid format.", 400),
            PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected or PostgresErrorCodes.LockNotAvailable
                => new DatabaseFailure(Busy, 409),
            PostgresErrorCodes.QueryCanceled => new DatabaseFailure(Unavailable, 503),
            _ when state.StartsWith("08", StringComparison.Ordinal)
                || state.StartsWith("53", StringComparison.Ordinal)
                || state.StartsWith("57P", StringComparison.Ordinal)
                => new DatabaseFailure(Unavailable, 503),
            _ => new DatabaseFailure("The change could not be saved.", 500)
        };
    }

    /// <summary>The test database: read from the text, so the application does not depend on the SQLite package.</summary>
    private static DatabaseFailure MapSqlite(string message, DbUpdateException? update)
    {
        if (message.Contains("UNIQUE", StringComparison.Ordinal))
            return Unique(IndexNameOfSqlite(message));
        if (message.Contains("FOREIGN KEY", StringComparison.Ordinal))
            return ForeignKey(update);
        return message.Contains("NOT NULL", StringComparison.Ordinal)
            ? new DatabaseFailure("A required value is missing.", 400)
            : new DatabaseFailure("One of the values is not allowed.", 400);
    }

    private static DatabaseFailure Unique(string? index) =>
        new(index is not null && UniqueMessages.TryGetValue(index, out var message) ? message : AlreadyExists, 409);

    /// <summary>Deleting a row others point at, or saving one that points at a row that is gone.</summary>
    private static DatabaseFailure ForeignKey(DbUpdateException? update) =>
        new(update?.Entries.Any(e => e.State == EntityState.Deleted) == true ? InUse : RelatedMissing, 409);

    /// <summary>SQLite names columns, not the index: "UNIQUE constraint failed: Users.Email" is IX_Users_Email.</summary>
    private static string? IndexNameOfSqlite(string message)
    {
        const string marker = "constraint failed: ";
        var start = message.IndexOf(marker, StringComparison.Ordinal);
        if (start < 0)
            return null;
        var columns = message[(start + marker.Length)..].TrimEnd('\'', '.', ' ').Split(", ");
        var table = columns[0].Split('.')[0];
        return $"IX_{table}_{string.Join('_', columns.Select(c => c.Split('.')[^1]))}";
    }
}
