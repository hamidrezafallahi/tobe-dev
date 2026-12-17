using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.PublicSite;

// ---------------- Courses ----------------

public class GetPublicCoursesQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetPublicCoursesQuery, ServiceResult<List<PublicCourseCardDto>>>
{
    public async Task<ServiceResult<List<PublicCourseCardDto>>> Handle(
        GetPublicCoursesQuery request,
        CancellationToken cancellationToken)
    {
        if (!db.CourseClasses.HasLegacyCourseLink)
            return ServiceResult<List<PublicCourseCardDto>>.Ok([]);
        var query = db.CoursePublicProfiles
            .AsNoTracking()
            .Include(p => p.Course).ThenInclude(c => c.Program)
            .Where(p => p.IsPublished && p.Course.IsActive && !p.Course.IsDeleted);

        if (!string.IsNullOrWhiteSpace(request.Language))
        {
            var language = request.Language.Trim();
            query = query.Where(p => p.Language == language);
        }
        if (!string.IsNullOrWhiteSpace(request.Level))
        {
            var level = request.Level.Trim();
            query = query.Where(p => p.Course.LevelCode == level);
        }

        var profiles = await query.OrderByDescending(p => p.CreatedAt).ThenByDescending(p => p.Id).ToListAsync(cancellationToken);
        var courseIds = profiles.Select(p => p.CourseId).ToList();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        // A private class is arranged for one student, so it is not offered on the public site.
        var openClassCounts = await db.CourseClasses
            .Where(c => c.CourseId != null && courseIds.Contains(c.CourseId.Value)
                && c.IsActive
                && c.Format != ClassFormat.Private
                && c.Term.Status == AcademicTermStatus.Open
                && c.Term.EndDate >= today)
            .GroupBy(c => c.CourseId!.Value)
            .Select(g => new { CourseId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.CourseId, x => x.Count, cancellationToken);

        var teacherRows = await db.CourseClasses
            .Where(c => c.CourseId != null && courseIds.Contains(c.CourseId.Value)
                && c.IsActive
                && c.Format != ClassFormat.Private
                && c.TeacherUserId != null
                && c.Term.Status == AcademicTermStatus.Open
                && c.Term.EndDate >= today)
            .Select(c => new { CourseId = c.CourseId!.Value, Name = (c.Teacher.FirstName + " " + c.Teacher.LastName) })
            .ToListAsync(cancellationToken);
        var teacherNames = teacherRows
            .GroupBy(r => r.CourseId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<string>)g.Select(r => r.Name).Distinct().ToList());

        var fees = await db.FeePlans
            .Where(f => f.CourseId != null && courseIds.Contains(f.CourseId.Value) && f.ClassId == null && f.IsActive)
            .Select(f => new { CourseId = f.CourseId!.Value, f.Amount, f.Currency, f.CreatedAt })
            .ToListAsync(cancellationToken);
        var latestFee = fees
            .GroupBy(f => f.CourseId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(f => f.CreatedAt).First());

        var items = profiles
            .Select(p =>
            {
                latestFee.TryGetValue(p.CourseId, out var fee);
                return new PublicCourseCardDto(
                    p.CourseId,
                    p.Course.Name,
                    p.Course.Program?.Name ?? string.Empty,
                    p.Course.LevelCode,
                    p.Language,
                    p.ShortDescription,
                    p.ImageUrl,
                    TeachingModeNames.ToNames(p.TeachingModes),
                    p.Course.DefaultSessionCount,
                    p.Course.DefaultDurationMinutes,
                    p.Course.DefaultCapacity,
                    fee?.Amount,
                    fee?.Currency,
                    openClassCounts.GetValueOrDefault(p.CourseId),
                    teacherNames.GetValueOrDefault(p.CourseId) ?? [],
                    p.SortOrder, p.Course.ProgramId);
            })
            .ToList();

        return ServiceResult<List<PublicCourseCardDto>>.Ok(items);
    }
}

public class GetPublicCourseQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetPublicCourseQuery, ServiceResult<PublicCourseDetailDto>>
{
    public async Task<ServiceResult<PublicCourseDetailDto>> Handle(
        GetPublicCourseQuery request,
        CancellationToken cancellationToken)
    {
        if (!db.CourseClasses.HasLegacyCourseLink)
            return ServiceResult<PublicCourseDetailDto>.NotFound("Course not found.");
        var profile = await db.CoursePublicProfiles
            .AsNoTracking()
            .Include(p => p.Course).ThenInclude(c => c.Program)
            .FirstOrDefaultAsync(p => p.CourseId == request.CourseId
                && p.IsPublished && p.Course.IsActive && !p.Course.IsDeleted, cancellationToken);
        if (profile is null)
            return ServiceResult<PublicCourseDetailDto>.NotFound("Course not found.");

        var course = profile.Course;
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var classes = await PublicProgramCatalog.LegacyVisibleClasses(db, today)
            .Where(c => c.CourseId == course.Id)
            .Select(c => new
            {
                c.Id,
                c.Title,
                c.Level,
                TermName = c.Term.Name,
                TermStart = c.Term.StartDate,
                TeacherName = c.Teacher != null ? (c.Teacher.FirstName + " " + c.Teacher.LastName) : null,
                c.Capacity,
                c.DeliveryMode,
                c.Format,
                Active = c.Enrollments.Count(e => e.Status == EnrollmentStatus.Active)
            })
            .ToListAsync(cancellationToken);

        var slots = await PublicSiteMap.SlotsAsync(db, classes.Select(c => c.Id).ToList(), cancellationToken);
        var openClasses = classes
            .OrderBy(c => c.TermStart).ThenBy(c => c.Title)
            .Select(c => new PublicCourseClassDto(
                c.Id, c.Title, c.Level, c.TermName, c.TeacherName, c.Capacity, Math.Max(0, c.Capacity - c.Active),
                slots.GetValueOrDefault(c.Id) ?? [], course.Id, course.Name, c.DeliveryMode.ToString(), c.Format.ToString()))
            .ToList();

        // Teachers of this course (any term) who have a published profile.
        var teacherUserIds = await db.CourseClasses
            .Where(c => c.CourseId == course.Id && c.TeacherUserId != null)
            .Select(c => c.TeacherUserId!.Value)
            .Distinct()
            .ToListAsync(cancellationToken);

        var teachers = await db.TeacherProfiles
            .AsNoTracking()
            .Where(p => p.IsPublished && teacherUserIds.Contains(p.UserId) && p.User.IsActive)
            .OrderBy(p => p.SortOrder)
            .Select(p => new PublicCourseTeacherDto(p.Id, (p.User.FirstName + " " + p.User.LastName), p.Headline, p.PhotoUrl))
            .ToListAsync(cancellationToken);

        var fee = await PublicSiteMap.LatestCourseFeeAsync(db, course.Id, cancellationToken);

        // Learners review teachers, not courses: show approved reviews of the teachers of this course.
        var courseReviews = await db.Reviews.AsNoTracking()
            .Where(r => r.TargetType == ReviewTargetType.Teacher
                && r.Status == ReviewStatus.Approved
                && r.TeacherUserId != null
                && teacherUserIds.Contains(r.TeacherUserId.Value))
            .OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id)
            .ToListAsync(cancellationToken);

        return ServiceResult<PublicCourseDetailDto>.Ok(new PublicCourseDetailDto(
            course.Id,
            course.Name,
            course.Program?.Name ?? string.Empty,
            course.Program?.Description,
            course.LevelCode,
            profile.Language,
            profile.ShortDescription,
            profile.Description,
            profile.HighlightList,
            profile.Audience,
            course.SyllabusSummary,
            profile.ImageUrl,
            TeachingModeNames.ToNames(profile.TeachingModes),
            course.DefaultSessionCount,
            course.DefaultDurationMinutes,
            course.DefaultCapacity,
            fee?.Amount,
            fee?.Currency,
            teachers,
            openClasses,
            PublicSiteMap.Rating(courseReviews.Select(r => r.Rating).ToList()),
            courseReviews.Take(6).Select(PublicSiteMap.ToPublic).ToList(), course.ProgramId));
    }
}

public class GetCoursePublicProfilesAdminQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetCoursePublicProfilesAdminQuery, ServiceResult<List<CoursePublicProfileAdminDto>>>
{
    public async Task<ServiceResult<List<CoursePublicProfileAdminDto>>> Handle(
        GetCoursePublicProfilesAdminQuery request,
        CancellationToken cancellationToken)
    {
        if (!db.CourseClasses.HasLegacyCourseLink)
            return ServiceResult<List<CoursePublicProfileAdminDto>>.Ok([]);
        var courses = await db.Courses.AsNoTracking()
            .Include(c => c.Program)
            .OrderByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id)
            .ToListAsync(cancellationToken);
        var profiles = await db.CoursePublicProfiles.AsNoTracking()
            .ToDictionaryAsync(p => p.CourseId, cancellationToken);

        var items = courses
            .Select(c => PublicSiteMap.ToAdminDto(c, profiles.GetValueOrDefault(c.Id)))
            .ToList();
        return ServiceResult<List<CoursePublicProfileAdminDto>>.Ok(items);
    }
}

// ---------------- Teachers ----------------

public class GetPublicTeachersQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetPublicTeachersQuery, ServiceResult<List<PublicTeacherCardDto>>>
{
    public async Task<ServiceResult<List<PublicTeacherCardDto>>> Handle(
        GetPublicTeachersQuery request,
        CancellationToken cancellationToken)
    {
        var query = db.TeacherProfiles
            .AsNoTracking()
            .Include(p => p.User)
            .Include(p => p.Languages)
            .Where(p => p.IsPublished && p.User.IsActive);

        if (!string.IsNullOrWhiteSpace(request.Language))
        {
            var language = request.Language.Trim();
            query = query.Where(p => p.Languages.Any(l => l.Language == language));
        }

        var profiles = await query.OrderByDescending(p => p.CreatedAt).ThenByDescending(p => p.Id).ToListAsync(cancellationToken);
        var userIds = profiles.Select(p => p.UserId).ToList();
        var ratings = await db.Reviews
            .Where(r => r.TargetType == ReviewTargetType.Teacher
                && r.Status == ReviewStatus.Approved
                && r.TeacherUserId != null
                && userIds.Contains(r.TeacherUserId.Value))
            .Select(r => new { TeacherUserId = r.TeacherUserId!.Value, r.Rating })
            .ToListAsync(cancellationToken);
        var byTeacher = ratings.GroupBy(r => r.TeacherUserId)
            .ToDictionary(g => g.Key, g => (IReadOnlyCollection<int>)g.Select(x => x.Rating).ToList());

        var items = profiles
            .Select(p => new PublicTeacherCardDto(
                p.Id,
                (p.User.FirstName + " " + p.User.LastName),
                p.Headline,
                p.PhotoUrl,
                p.YearsOfExperience,
                TeachingModeNames.ToNames(p.TeachingModes),
                PublicSiteMap.Languages(p),
                PublicSiteMap.Rating(byTeacher.GetValueOrDefault(p.UserId) ?? []),
                p.SortOrder))
            .ToList();

        return ServiceResult<List<PublicTeacherCardDto>>.Ok(items);
    }
}

public class GetPublicTeacherQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetPublicTeacherQuery, ServiceResult<PublicTeacherDetailDto>>
{
    public async Task<ServiceResult<PublicTeacherDetailDto>> Handle(
        GetPublicTeacherQuery request,
        CancellationToken cancellationToken)
    {
        var profile = await db.TeacherProfiles
            .AsNoTracking()
            .Include(p => p.User)
            .Include(p => p.Languages)
            .FirstOrDefaultAsync(p => p.Id == request.TeacherProfileId && p.IsPublished && p.User.IsActive,
                cancellationToken);
        if (profile is null)
            return ServiceResult<PublicTeacherDetailDto>.NotFound("Teacher not found.");

        var hasLegacy = db.CourseClasses.HasLegacyCourseLink;
        var classes = hasLegacy ? await db.CourseClasses
            .AsNoTracking()
            .Where(c => c.TeacherUserId == profile.UserId && c.IsActive && c.Format != ClassFormat.Private
                && ((c.CourseId != null && db.CoursePublicProfiles.Any(p => p.CourseId == c.CourseId && p.IsPublished && !p.IsDeleted && p.Course.IsActive && !p.Course.IsDeleted))
                || (c.CourseId == null && c.Program != null && c.Program.IsActive && !c.Program.IsDeleted && c.Program.PublicIsPublished)))
            .Select(c => new
            {
                c.CourseId,
                c.ProgramId,
                ProgramName = c.CourseId == null && c.Program != null ? c.Program.Name : null,
                CourseName = c.Course != null ? c.Course.Name : null,
                CourseLevel = c.Course != null ? c.Course.LevelCode : null,
                c.Title,
                c.Level
            })
            .ToListAsync(cancellationToken)
            : await db.CourseClasses.DirectProgramClasses().AsNoTracking()
                .Where(c => c.TeacherUserId == profile.UserId && c.IsActive && c.Format != ClassFormat.Private
                    && c.Program != null && c.Program.IsActive && !c.Program.IsDeleted && c.Program.PublicIsPublished)
                .Select(c => new
                {
                    CourseId = (int?)null, c.ProgramId,
                    ProgramName = c.Program != null ? c.Program.Name : null,
                    CourseName = (string?)null, CourseLevel = (string?)null, c.Title, c.Level
                }).ToListAsync(cancellationToken);

        var courseIds = classes.Where(c => c.CourseId != null).Select(c => c.CourseId!.Value).Distinct().ToList();
        var publicCourseIds = hasLegacy ? await db.CoursePublicProfiles
            .Where(p => p.IsPublished && courseIds.Contains(p.CourseId) && p.Course.IsActive)
            .Select(p => p.CourseId)
            .ToListAsync(cancellationToken) : new List<int>();

        // Published legacy courses or published programs, grouped by program and class level.
        var courses = classes
            .GroupBy(c => c.CourseId is null ? $"program:{c.ProgramId}:{c.Level}" : $"course:{c.CourseId}")
            .Select(g =>
            {
                var first = g.First();
                return first.CourseId is null
                    ? new TeacherCourseDto(null, first.ProgramName ?? first.Title, first.Level, false, first.ProgramId)
                    : new TeacherCourseDto(
                        first.CourseId,
                        first.CourseName ?? first.Title,
                        first.CourseLevel ?? first.Level,
                        publicCourseIds.Contains(first.CourseId.Value));
            })
            .OrderBy(c => CefrLevels.Codes.ToList().IndexOf(c.Level))
            .ThenBy(c => c.Name)
            .ToList();

        var reviews = await db.Reviews
            .AsNoTracking()
            .Where(r => r.TargetType == ReviewTargetType.Teacher
                && r.TeacherUserId == profile.UserId
                && r.Status == ReviewStatus.Approved)
            .OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id)
            .ToListAsync(cancellationToken);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var directIds = PublicProgramCatalog.OpenClasses(db, today).Select(c => c.Id);
        var legacyIds = hasLegacy ? PublicProgramCatalog.LegacyOpenClasses(db, today).Select(c => c.Id) : directIds;
        var open = hasLegacy ? await db.CourseClasses.AsNoTracking()
            .Where(c => c.TeacherUserId == profile.UserId && (directIds.Contains(c.Id) || legacyIds.Contains(c.Id)))
            .Select(c => new
            {
                c.Id,
                c.Title,
                c.Level,
                TermName = c.Term.Name,
                c.Capacity,
                c.DeliveryMode,
                c.Format,
                c.CourseId,
                c.ProgramId,
                ProgramName = c.CourseId == null && c.Program != null ? c.Program.Name : null,
                CourseName = c.Course != null ? c.Course.Name : null,
                Active = c.Enrollments.Count(e => e.Status == EnrollmentStatus.Active)
            })
            .ToListAsync(cancellationToken)
            : await db.CourseClasses.AsNoTracking()
                .Where(c => c.TeacherUserId == profile.UserId && directIds.Contains(c.Id))
                .Select(c => new
                {
                    c.Id, c.Title, c.Level, TermName = c.Term.Name, c.Capacity, c.DeliveryMode, c.Format,
                    CourseId = (int?)null, c.ProgramId, ProgramName = c.Program != null ? c.Program.Name : null,
                    CourseName = (string?)null, Active = c.Enrollments.Count(e => e.Status == EnrollmentStatus.Active)
                }).ToListAsync(cancellationToken);
        var openSlots = await PublicSiteMap.SlotsAsync(db, open.Select(c => c.Id).ToList(), cancellationToken);
        var openClasses = open
            .OrderBy(c => CefrLevels.Codes.ToList().IndexOf(c.Level)).ThenBy(c => c.Title)
            .Select(c => new PublicCourseClassDto(
                c.Id, c.Title, c.Level, c.TermName, (profile.User.FirstName + " " + profile.User.LastName), c.Capacity,
                Math.Max(0, c.Capacity - c.Active), openSlots.GetValueOrDefault(c.Id) ?? [], c.CourseId, c.CourseName,
                c.DeliveryMode.ToString(), c.Format.ToString(), c.CourseId == null ? c.ProgramId : null, c.ProgramName))
            .ToList();
        var ratingValues = reviews.Select(r => r.Rating).ToList();

        return ServiceResult<PublicTeacherDetailDto>.Ok(new PublicTeacherDetailDto(
            profile.Id,
            profile.UserId,
            (profile.User.FirstName + " " + profile.User.LastName),
            profile.Headline,
            profile.Bio,
            profile.TeachingStyle,
            profile.PhotoUrl,
            profile.YearsOfExperience,
            TeachingModeNames.ToNames(profile.TeachingModes),
            PublicSiteMap.Languages(profile),
            courses,
            PublicSiteMap.Rating(ratingValues),
            reviews.Take(50).Select(PublicSiteMap.ToPublic).ToList(),
            profile.IntroVideoUrl,
            openClasses,
            PublicSiteMap.Breakdown(ratingValues)));
    }
}

public class GetTeacherProfilesAdminQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetTeacherProfilesAdminQuery, ServiceResult<List<TeacherProfileAdminDto>>>
{
    public async Task<ServiceResult<List<TeacherProfileAdminDto>>> Handle(
        GetTeacherProfilesAdminQuery request,
        CancellationToken cancellationToken)
    {
        var teachers = await db.Users.AsNoTracking()
            .Where(u => u.Role.Name == RoleNames.Teacher)
            .OrderByDescending(u => u.CreatedAt).ThenByDescending(u => u.Id)
            .ToListAsync(cancellationToken);
        var profiles = await db.TeacherProfiles.AsNoTracking()
            .Include(p => p.Languages)
            .ToDictionaryAsync(p => p.UserId, cancellationToken);

        var items = teachers
            .Select(u => PublicSiteMap.ToAdminDto(u, profiles.GetValueOrDefault(u.Id)))
            .ToList();
        return ServiceResult<List<TeacherProfileAdminDto>>.Ok(items);
    }
}

// ---------------- Reviews ----------------

public class GetInstituteReviewsQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetInstituteReviewsQuery, ServiceResult<InstituteReviewsDto>>
{
    public async Task<ServiceResult<InstituteReviewsDto>> Handle(
        GetInstituteReviewsQuery request,
        CancellationToken cancellationToken)
    {
        var approved = db.Reviews.AsNoTracking()
            .Where(r => r.TargetType == ReviewTargetType.Institute && r.Status == ReviewStatus.Approved);

        var ratings = await approved.Select(r => r.Rating).ToListAsync(cancellationToken);
        var take = Math.Clamp(request.Take, 1, 100);
        var latest = await approved
            .OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id)
            .Take(take)
            .ToListAsync(cancellationToken);

        return ServiceResult<InstituteReviewsDto>.Ok(new InstituteReviewsDto(
            PublicSiteMap.Rating(ratings),
            latest.Select(PublicSiteMap.ToPublic).ToList()));
    }
}

public class GetReviewEligibilityQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetReviewEligibilityQuery, ServiceResult<ReviewEligibilityDto>>
{
    public async Task<ServiceResult<ReviewEligibilityDto>> Handle(
        GetReviewEligibilityQuery request,
        CancellationToken cancellationToken)
    {
        var (target, _, error) = await ReviewRules.ResolveAsync(
            db, request.TeacherProfileId, request.CurrentUserId, cancellationToken);
        if (error is not null || target is null)
        {
            if (error?.StatusCode == 404)
                return ServiceResult<ReviewEligibilityDto>.NotFound(error.Error!);
            return ServiceResult<ReviewEligibilityDto>.Ok(new ReviewEligibilityDto(false, error?.Error, null));
        }

        var existing = await ReviewRules.FindExistingAsync(db, target, request.CurrentUserId, cancellationToken);
        return ServiceResult<ReviewEligibilityDto>.Ok(new ReviewEligibilityDto(
            true, null, existing is null ? null : PublicSiteMap.ToMine(existing)));
    }
}

public class GetReviewsAdminQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetReviewsAdminQuery, ServiceResult<List<ReviewAdminDto>>>
{
    public async Task<ServiceResult<List<ReviewAdminDto>>> Handle(
        GetReviewsAdminQuery request,
        CancellationToken cancellationToken)
    {
        var query = db.Reviews.AsNoTracking()
            .Include(r => r.Author)
            .Include(r => r.Teacher)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(request.Status))
        {
            if (!Enum.TryParse<ReviewStatus>(request.Status, true, out var status) || !Enum.IsDefined(status))
                return ServiceResult<List<ReviewAdminDto>>.Failed("Unknown review status.");
            query = query.Where(r => r.Status == status);
        }

        var items = await query
            .OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id)
            .Take(Math.Clamp(request.Take, 1, 500))
            .ToListAsync(cancellationToken);
        return ServiceResult<List<ReviewAdminDto>>.Ok(items.Select(PublicSiteMap.ToAdmin).ToList());
    }
}

public class GetReviewsAdminPageQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetReviewsAdminPageQuery, ServiceResult<ReviewAdminPageDto>>
{
    public async Task<ServiceResult<ReviewAdminPageDto>> Handle(
        GetReviewsAdminPageQuery request, CancellationToken cancellationToken)
    {
        ReviewStatus? statusFilter = null;
        if (!string.IsNullOrWhiteSpace(request.Status))
        {
            if (!Enum.TryParse<ReviewStatus>(request.Status, true, out var status) || !Enum.IsDefined(status))
                return ServiceResult<ReviewAdminPageDto>.Failed("Unknown review status.");
            statusFilter = status;
        }

        ReviewTargetType? targetFilter = null;
        if (!string.IsNullOrWhiteSpace(request.Target))
        {
            if (!Enum.TryParse<ReviewTargetType>(request.Target, true, out var target) || !Enum.IsDefined(target))
                return ServiceResult<ReviewAdminPageDto>.Failed("Unknown review target.");
            targetFilter = target;
        }

        var reviews = db.Reviews.AsNoTracking().AsQueryable();
        var counts = await reviews.GroupBy(r => new { r.Status, r.TargetType })
            .Select(g => new { g.Key.Status, g.Key.TargetType, Count = g.Count() })
            .ToListAsync(cancellationToken);
        var statusCounts = counts.GroupBy(c => c.Status)
            .ToDictionary(g => g.Key.ToString(), g => g.Sum(c => c.Count));
        var targetCounts = counts.Where(c => statusFilter == null || c.Status == statusFilter)
            .GroupBy(c => c.TargetType)
            .ToDictionary(g => g.Key.ToString(), g => g.Sum(c => c.Count));

        if (statusFilter is { } statusValue)
            reviews = reviews.Where(r => r.Status == statusValue);
        if (targetFilter is { } targetValue)
            reviews = reviews.Where(r => r.TargetType == targetValue);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLowerInvariant();
            reviews = reviews.Where(r => ((r.Author.FirstName + " " + r.Author.LastName) + "\n" + r.AuthorDisplayName + "\n"
                    + (r.Teacher == null ? "" : (r.Teacher.FirstName + " " + r.Teacher.LastName)) + "\n" + r.Comment)
                .ToLower().Replace("ي", "ی").Replace("ك", "ک").Replace("‌", " ")
                .Replace("۰", "0").Replace("۱", "1").Replace("۲", "2").Replace("۳", "3").Replace("۴", "4")
                .Replace("۵", "5").Replace("۶", "6").Replace("۷", "7").Replace("۸", "8").Replace("۹", "9")
                .Replace("٠", "0").Replace("١", "1").Replace("٢", "2").Replace("٣", "3").Replace("٤", "4")
                .Replace("٥", "5").Replace("٦", "6").Replace("٧", "7").Replace("٨", "8").Replace("٩", "9")
                .Contains(term));
        }

        var total = await reviews.CountAsync(cancellationToken);
        var size = Math.Clamp(request.PageSize, 1, 100);
        var page = Math.Clamp(request.Page, 1, total == 0 ? 1 : (total - 1) / size + 1);
        var rows = await reviews.Include(r => r.Author).Include(r => r.Teacher)
            .OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id)
            .Skip((page - 1) * size).Take(size)
            .ToListAsync(cancellationToken);

        return ServiceResult<ReviewAdminPageDto>.Ok(new(
            rows.Select(PublicSiteMap.ToAdmin).ToList(), total, page, size, statusCounts, targetCounts));
    }
}

// ---------------- Placement requests ----------------

public class GetPlacementRequestsQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetPlacementRequestsQuery, ServiceResult<PlacementRequestListDto>>
{
    public async Task<ServiceResult<PlacementRequestListDto>> Handle(
        GetPlacementRequestsQuery request,
        CancellationToken cancellationToken)
    {
        var query = db.PlacementRequests.AsNoTracking().AsQueryable();

        PlacementRequestStatus? statusFilter = null;
        if (!string.IsNullOrWhiteSpace(request.Status))
        {
            if (!Enum.TryParse<PlacementRequestStatus>(request.Status, true, out var status) || !Enum.IsDefined(status))
                return ServiceResult<PlacementRequestListDto>.Failed("Unknown request status.");
            statusFilter = status;
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(p =>
                p.FirstName.Contains(term)
                || p.LastName.Contains(term)
                || p.Phone.Contains(term)
                || p.Language.Contains(term));
        }

        if (request.Id is int id)
            query = query.Where(p => p.Id == id);

        Dictionary<string, int>? counts = null;
        if (request.Page.HasValue)
        {
            var groups = await query.GroupBy(p => p.Status)
                .Select(g => new { Status = g.Key, Count = g.Count() })
                .ToListAsync(cancellationToken);
            counts = groups.ToDictionary(g => g.Status.ToString(), g => g.Count);
        }

        if (statusFilter is { } filter)
            query = query.Where(p => p.Status == filter);
        var total = counts is null ? await query.CountAsync(cancellationToken)
            : statusFilter is { } selected ? counts.GetValueOrDefault(selected.ToString()) : counts.Values.Sum();
        var size = Math.Clamp(request.Take, 1, 500);
        int? page = request.Page is int requested
            ? Math.Clamp(requested, 1, total == 0 ? 1 : (total - 1) / size + 1)
            : null;
        var newCount = await db.PlacementRequests.CountAsync(p => p.Status == PlacementRequestStatus.New, cancellationToken);
        var items = await query
            .OrderByDescending(p => p.CreatedAt)
            .ThenByDescending(p => p.Id)
            .Skip(((page ?? 1) - 1) * size)
            .Take(size)
            .ToListAsync(cancellationToken);

        var classIds = items.Where(p => p.RequestedClassId != null).Select(p => p.RequestedClassId!.Value).Distinct().ToList();
        var classTitles = await db.CourseClasses.AsNoTracking()
            .Where(c => classIds.Contains(c.Id))
            .Select(c => new { c.Id, c.Title, c.ProgramId, ProgramName = c.Program != null ? c.Program.Name : null })
            .ToDictionaryAsync(c => c.Id, cancellationToken);

        return ServiceResult<PlacementRequestListDto>.Ok(new PlacementRequestListDto(
            total, newCount, items.Select(p =>
            {
                var cls = p.RequestedClassId is int cid ? classTitles.GetValueOrDefault(cid) : null;
                return PublicSiteMap.ToDto(p, cls?.Title, cls?.ProgramId, cls?.ProgramName);
            }).ToList(),
            page, page.HasValue ? size : null, counts));
    }
}
