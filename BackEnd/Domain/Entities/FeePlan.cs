using LanguageInstitute.Domain.Common;

namespace LanguageInstitute.Domain.Entities;

/// <summary>DOMAIN §4.8 — tuition amount for a Program (optional Term), legacy Course (optional Term), or Class.</summary>
public class FeePlan : BaseEntity
{
    public const string DefaultCurrency = "IRR";
    public const int TitleMaxLength = 200;

    private FeePlan() { }

    public int? ProgramId { get; private set; }
    public AcademicProgram? Program { get; private set; }
    public int? CourseId { get; private set; }
    /// <summary>Immutable historical scope in the final Program schema; never an operational Course reference.</summary>
    public int? ArchivedCourseId { get; private set; }
    public Course? Course { get; private set; }
    public int? ClassId { get; private set; }
    public CourseClass? Class { get; private set; }
    public int? TermId { get; private set; }
    public AcademicTerm? Term { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public decimal Amount { get; private set; }
    public string Currency { get; private set; } = DefaultCurrency;

    public static FeePlan ForProgram(
        int programId, string title, decimal amount, int? termId = null,
        string? currency = null, int? currentUserId = null)
    {
        if (programId <= 0)
            throw new DomainException("Program is required.");
        if (termId is <= 0)
            throw new DomainException("Term is invalid.");
        var plan = new FeePlan { ProgramId = programId, TermId = termId };
        plan.Apply(title, amount, currency, currentUserId, isCreate: true);
        return plan;
    }

    public static FeePlan ForCourse(
        int courseId,
        string title,
        decimal amount,
        int? termId = null,
        string? currency = null,
        int? currentUserId = null)
    {
        if (courseId <= 0)
            throw new DomainException("Course is required.");
        if (termId is <= 0)
            throw new DomainException("Term is invalid.");
        var plan = new FeePlan
        {
            CourseId = courseId,
            TermId = termId
        };
        plan.Apply(title, amount, currency, currentUserId, isCreate: true);
        return plan;
    }

    public static FeePlan ForClass(
        int classId,
        string title,
        decimal amount,
        int? termId = null,
        string? currency = null,
        int? currentUserId = null)
    {
        if (classId <= 0)
            throw new DomainException("Class is required.");
        if (termId is <= 0)
            throw new DomainException("Term is invalid.");
        var plan = new FeePlan
        {
            ClassId = classId,
            TermId = termId
        };
        plan.Apply(title, amount, currency, currentUserId, isCreate: true);
        return plan;
    }

    public void Update(
        string title,
        decimal amount,
        string? currency = null,
        int? currentUserId = null)
        => Apply(title, amount, currency, currentUserId, isCreate: false);

    private void Apply(string title, decimal amount, string? currency, int? currentUserId, bool isCreate)
    {
        if (ArchivedCourseId.HasValue) throw new DomainException("Historical fee plans are immutable.");
        EnsureXorScope();
        if (string.IsNullOrWhiteSpace(title))
            throw new DomainException("Title is required.");
        var trimmed = title.Trim();
        if (trimmed.Length > TitleMaxLength)
            throw new DomainException($"Title cannot exceed {TitleMaxLength} characters.");
        if (amount < 0)
            throw new DomainException("Amount cannot be negative.");
        Title = trimmed;
        Amount = decimal.Round(amount, 2, MidpointRounding.AwayFromZero);
        Currency = NormalizeCurrency(currency);
        if (isCreate)
            MarkCreated(currentUserId);
        else
            MarkUpdated(currentUserId);
    }

    private void EnsureXorScope()
    {
        var scopes = (ProgramId is > 0 ? 1 : 0) + (CourseId is > 0 ? 1 : 0) + (ClassId is > 0 ? 1 : 0);
        if (scopes != 1 || ProgramId is <= 0 || CourseId is <= 0 || ClassId is <= 0)
            throw new DomainException("Fee plan must target exactly one program, legacy course, or class.");
    }

    public static string NormalizeCurrency(string? currency)
    {
        var value = string.IsNullOrWhiteSpace(currency)
            ? DefaultCurrency
            : currency.Trim().ToUpperInvariant();
        if (value != DefaultCurrency)
            throw new DomainException($"Only {DefaultCurrency} is supported.");
        return value;
    }
}
