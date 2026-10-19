using Common;
using LanguageInstitute.Application.Dtos;
using MediatR;

namespace LanguageInstitute.Application.Features.PublicSite;

public record TeacherLanguageInput(string Language, IReadOnlyList<string>? Levels);

/// <summary>Staff creates or updates the public profile of a Teacher user.</summary>
public record UpsertTeacherProfileCommand(
    int TeacherUserId,
    string? Headline,
    string? Bio,
    string? TeachingStyle,
    string? PhotoUrl,
    int? YearsOfExperience,
    IReadOnlyList<string>? TeachingModes,
    IReadOnlyList<TeacherLanguageInput>? Languages,
    bool IsPublished,
    int SortOrder,
    int CurrentUserId,
    string? IntroVideoUrl = null) : IRequest<ServiceResult<TeacherProfileAdminDto>>;

/// <summary>Staff creates or updates the public marketing info of a catalog Course.</summary>
public record UpsertCoursePublicProfileCommand(
    int CourseId,
    string Language,
    string? ShortDescription,
    string? Description,
    string? Highlights,
    string? Audience,
    string? ImageUrl,
    IReadOnlyList<string>? TeachingModes,
    bool IsPublished,
    int SortOrder,
    int CurrentUserId) : IRequest<ServiceResult<CoursePublicProfileAdminDto>>;

/// <summary>Logged-in Student submits (or edits) a review. TeacherProfileId set ⇒ teacher review; null ⇒ institute.</summary>
public record SubmitReviewCommand(
    int? TeacherProfileId,
    int Rating,
    string Comment,
    int CurrentUserId) : IRequest<ServiceResult<MyReviewDto>>;

public record ModerateReviewCommand(int ReviewId, bool Approve, string? Note, int CurrentUserId)
    : IRequest<ServiceResult<ReviewAdminDto>>;

/// <summary>Anonymous visitor asks for a level assessment. Saved first, then Staff are texted.</summary>
public record CreatePlacementRequestCommand(
    string FirstName,
    string LastName,
    string Phone,
    int Age,
    string Language,
    string? CurrentLevel,
    string? PreferredMode,
    string? PreferredTime,
    string? Notes,
    string? Email,
    int? RequestedClassId = null) : IRequest<ServiceResult<PlacementRequestCreatedDto>>;

public record UpdatePlacementRequestStatusCommand(int Id, string Status, string? StaffNote, int CurrentUserId)
    : IRequest<ServiceResult<PlacementRequestDto>>;
