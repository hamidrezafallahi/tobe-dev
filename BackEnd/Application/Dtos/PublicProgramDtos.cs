namespace LanguageInstitute.Application.Dtos;

public record PublicProgramCardDto(int Id, string Name, string Language, string? ShortDescription,
    string? ImageUrl, IReadOnlyList<string> Levels, int OpenClassCount, int SortOrder);

public record PublicProgramClassDto(int Id, string Title, string Level, string TermName, DateOnly TermStartDate,
    DateOnly TermEndDate, string? TeacherName, int Capacity, int SeatsLeft, string DeliveryMode, string Format,
    int? SessionCount, int? DurationMinutes, string? SyllabusSummary, decimal? FeeAmount, string? FeeCurrency,
    IReadOnlyList<ClassSlotDto> Slots, int? TeacherProfileId = null);

public record PublicProgramDetailDto(int Id, string Name, string Language, string? ShortDescription,
    string? Description, IReadOnlyList<string> Highlights, string? Audience, string? ImageUrl,
    IReadOnlyList<PublicProgramClassDto> OpenClasses);

public record ProgramPublicProfileAdminDto(int ProgramId, string ProgramName, bool ProgramIsActive,
    string? Language, string? ShortDescription, string? Description, string? Highlights, string? Audience,
    string? ImageUrl, bool IsPublished, int SortOrder);

public record PublicPlacementClassDto(int ClassId, string Title, string Level, string Language, string TermName,
    int? ProgramId, string? ProgramName, int? CourseId, string DeliveryMode, string Format, int SeatsLeft);
