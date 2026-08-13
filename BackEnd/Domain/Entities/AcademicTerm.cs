using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Enums;

namespace LanguageInstitute.Domain.Entities;

public class AcademicTerm : BaseEntity
{
    private AcademicTerm() { }

    public string Name { get; private set; } = string.Empty;
    public string Code { get; private set; } = string.Empty;
    public DateOnly StartDate { get; private set; }
    public DateOnly EndDate { get; private set; }
    public AcademicTermStatus Status { get; private set; } = AcademicTermStatus.Open;

    public static AcademicTerm Create(
        string name,
        string code,
        DateOnly startDate,
        DateOnly endDate,
        int? currentUserId = null)
    {
        Validate(name, code, startDate, endDate);
        var term = new AcademicTerm
        {
            Name = name.Trim(),
            Code = NormalizeCode(code),
            StartDate = startDate,
            EndDate = endDate,
            Status = AcademicTermStatus.Open
        };
        term.MarkCreated(currentUserId);
        return term;
    }

    public void Update(string name, string code, DateOnly startDate, DateOnly endDate, int? currentUserId = null)
    {
        Validate(name, code, startDate, endDate);
        Name = name.Trim();
        Code = NormalizeCode(code);
        StartDate = startDate;
        EndDate = endDate;
        MarkUpdated(currentUserId);
    }

    public void Open(int? currentUserId = null)
    {
        Status = AcademicTermStatus.Open;
        MarkUpdated(currentUserId);
    }

    public void Close(int? currentUserId = null)
    {
        Status = AcademicTermStatus.Closed;
        MarkUpdated(currentUserId);
    }

    private static void Validate(string name, string code, DateOnly startDate, DateOnly endDate)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("Term name is required.");
        if (string.IsNullOrWhiteSpace(code))
            throw new DomainException("Term code is required.");
        if (endDate <= startDate)
            throw new DomainException("Term end date must be after start date.");
    }

    private static string NormalizeCode(string code) => code.Trim().ToUpperInvariant();
}
