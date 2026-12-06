using Common;
using LanguageInstitute.Application.Dtos;
using MediatR;

namespace LanguageInstitute.Application.Features.PublicSite;

public record GetPublicCoursesQuery(string? Language, string? Level)
    : IRequest<ServiceResult<List<PublicCourseCardDto>>>;

public record GetPublicCourseQuery(int CourseId) : IRequest<ServiceResult<PublicCourseDetailDto>>;

public record GetCoursePublicProfilesAdminQuery : IRequest<ServiceResult<List<CoursePublicProfileAdminDto>>>;

public record GetPublicTeachersQuery(string? Language) : IRequest<ServiceResult<List<PublicTeacherCardDto>>>;

public record GetPublicTeacherQuery(int TeacherProfileId) : IRequest<ServiceResult<PublicTeacherDetailDto>>;

public record GetTeacherProfilesAdminQuery : IRequest<ServiceResult<List<TeacherProfileAdminDto>>>;

public record GetInstituteReviewsQuery(int Take = 20) : IRequest<ServiceResult<InstituteReviewsDto>>;

public record GetReviewEligibilityQuery(int? TeacherProfileId, int CurrentUserId)
    : IRequest<ServiceResult<ReviewEligibilityDto>>;

public record GetReviewsAdminQuery(string? Status, int Take = 100) : IRequest<ServiceResult<List<ReviewAdminDto>>>;

public record GetReviewsAdminPageQuery(string? Status, string? Target, string? Search, int Page, int PageSize)
    : IRequest<ServiceResult<ReviewAdminPageDto>>;

public record GetPlacementRequestsQuery(string? Status, string? Search, int Take = 50, int? Page = null, int? Id = null)
    : IRequest<ServiceResult<PlacementRequestListDto>>;
