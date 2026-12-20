using LanguageInstitute.Application.Features.Billing;
using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.PublicSite;

// ---------------- Courses ----------------

internal static class PublicCourseCatalog
{
    internal static IQueryable<Class> OpenClasses(IUnitOfWork db, DateOnly today) =>
        db.Classes.AsNoTracking()
            .Include(c => c.Course)
            .Include(c => c.Term)
            .Include(c => c.Teacher)
            .Where(c => c.IsActive && !c.IsDeleted && c.Course.IsActive && !c.Course.IsDeleted
                && c.Format != ClassFormat.Private && c.Teacher != null
                && c.Teacher.IsActive && !c.Teacher.IsDeleted
                && c.Term.Status == AcademicTermStatus.Open && !c.Term.IsDeleted
                && c.Term.EndDate >= today);
}

public class GetPublicCoursesQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetPublicCoursesQuery, ServiceResult<List<PublicCourseCardDto>>>
{
    public async Task<ServiceResult<List<PublicCourseCardDto>>> Handle(
        GetPublicCoursesQuery request,
        CancellationToken cancellationToken)
    {
        var courses = await db.Courses.AsNoTracking()
            .Where(c => c.IsActive && !c.IsDeleted)
            .OrderBy(c => c.Name).ThenBy(c => c.Id)
            .ToListAsync(cancellationToken);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var ids = courses.Select(c => c.Id).ToArray();
        var classes = await PublicCourseCatalog.OpenClasses(db, today)
            .Where(c => ids.Contains(c.CourseId))
            .ToListAsync(cancellationToken);
        var teacherIds = classes.Where(c => c.TeacherUserId.HasValue)
            .Select(c => c.TeacherUserId!.Value).Distinct().ToArray();
        var teacherNames = await db.TeacherProfiles.AsNoTracking()
            .Where(p => p.IsPublished && teacherIds.Contains(p.UserId))
            .Select(p => new { p.UserId, Name = (p.User.FirstName + " " + p.User.LastName) })
            .ToDictionaryAsync(p => p.UserId, p => p.Name, cancellationToken);
        var classIds = classes.Select(c => c.Id).ToArray();
        var fees = await db.FeePlans.AsNoTracking()
            .Where(f => f.IsActive && ((f.ClassId.HasValue && classIds.Contains(f.ClassId.Value))
                || (f.CourseId.HasValue && ids.Contains(f.CourseId.Value))))
            .ToListAsync(cancellationToken);
        var items = new List<PublicCourseCardDto>();
        foreach (var course in courses)
        {
            var rowClasses = classes.Where(c => c.CourseId == course.Id).ToArray();
            var levels = rowClasses.Select(c => c.Level).Distinct().OrderBy(l => l).ToList();
            if (!string.IsNullOrWhiteSpace(request.Level)
                && !levels.Any(l => string.Equals(l, request.Level.Trim(), StringComparison.OrdinalIgnoreCase)))
                continue;
            var modes = rowClasses.Select(c => c.DeliveryMode.ToString()).Distinct().OrderBy(m => m).ToList();
            var effectiveFees = rowClasses.Select(c => FeePlanResolver.Resolve(c, fees)).ToArray();
            var currencies = effectiveFees.Where(f => f.Exists).Select(f => f.Currency).Distinct().ToArray();
            var fee = currencies.Length == 1 && effectiveFees.All(f => f.Exists)
                ? effectiveFees.OrderBy(f => f.Amount).FirstOrDefault() : null;
            items.Add(new PublicCourseCardDto(
                course.Id,
                course.Name,
                course.Code,
                course.Description,
                levels,
                modes,
                rowClasses.Length == 0 ? null : rowClasses.Max(c => (int?)c.PlannedSessionCount),
                rowClasses.Length == 0 ? 0 : rowClasses.Max(c => c.SessionDurationMinutes),
                rowClasses.Length == 0 ? 0 : rowClasses.Max(c => c.Capacity),
                fee?.Amount,
                fee?.Currency,
                rowClasses.Length,
                rowClasses.Select(c => c.TeacherUserId.HasValue
                    ? teacherNames.GetValueOrDefault(c.TeacherUserId.Value) : null)
                    .Where(n => n is not null).Cast<string>().Distinct().ToList(),
                new[] { course.UpdatedAt ?? course.CreatedAt }
                    .Concat(rowClasses.SelectMany(c => new[] { c.UpdatedAt ?? c.CreatedAt, c.Term.UpdatedAt ?? c.Term.CreatedAt, c.Teacher!.UpdatedAt ?? c.Teacher.CreatedAt }))
                    .Concat(fees.Where(f => f.CourseId == course.Id || rowClasses.Any(c => c.Id == f.ClassId)).Select(f => f.UpdatedAt ?? f.CreatedAt)).Max()));
        }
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
        var course = await db.Courses.AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == request.CourseId && c.IsActive && !c.IsDeleted, cancellationToken);
        if (course is null) return ServiceResult<PublicCourseDetailDto>.NotFound("Course not found.");

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var rows = await PublicCourseCatalog.OpenClasses(db, today)
            .Where(c => c.CourseId == course.Id)
            .OrderBy(c => c.Term.StartDate).ThenBy(c => c.Title).ThenBy(c => c.Id)
            .ToListAsync(cancellationToken);
        var slots = await PublicSiteMap.SlotsAsync(db, rows.Select(c => c.Id).ToArray(), cancellationToken);
        var teacherIds = rows.Where(c => c.TeacherUserId.HasValue)
            .Select(c => c.TeacherUserId!.Value).Distinct().ToArray();
        var teachers = await db.TeacherProfiles.AsNoTracking()
            .Where(p => p.IsPublished && teacherIds.Contains(p.UserId) && p.User.IsActive && !p.User.IsDeleted)
            .Select(p => new PublicCourseTeacherDto(p.Id, (p.User.FirstName + " " + p.User.LastName), p.Headline, p.PhotoUrl))
            .ToListAsync(cancellationToken);
        var teacherByUser = await db.TeacherProfiles.AsNoTracking()
            .Where(p => p.IsPublished && teacherIds.Contains(p.UserId) && p.User.IsActive && !p.User.IsDeleted)
            .ToDictionaryAsync(p => p.UserId, p => p.Id, cancellationToken);

        var classes = new List<PublicClassDto>();
        foreach (var cls in rows)
        {
            var fee = await FeePlanResolver.ResolveAsync(db, cls, cancellationToken);
            var active = await db.ClassEnrollments.AsNoTracking()
                .CountAsync(e => e.ClassId == cls.Id && !e.IsDeleted
                    && e.Status == EnrollmentStatus.Active, cancellationToken);
            var teacherName = cls.Teacher is null ? null : cls.Teacher.FullName;
            classes.Add(new PublicClassDto(
                cls.Id,
                cls.Title,
                cls.Level,
                cls.Term.Name,
                cls.Term.StartDate,
                cls.Term.EndDate,
                teacherName,
                cls.Capacity,
                Math.Max(0, cls.Capacity - active),
                cls.TeacherUserId is int userId && teacherByUser.TryGetValue(userId, out var profileId)
                    ? profileId : null,
                slots.GetValueOrDefault(cls.Id) ?? [],
                cls.CourseId,
                cls.DeliveryMode.ToString(),
                cls.Format.ToString(),
                cls.PlannedSessionCount,
                cls.SessionDurationMinutes,
                cls.SyllabusSummary,
                fee.Amount,
                fee.Currency));
        }

        var reviews = await db.Reviews.AsNoTracking()
            .Where(r => r.TargetType == ReviewTargetType.Teacher && r.Status == ReviewStatus.Approved
                && r.TeacherUserId != null && teacherIds.Contains(r.TeacherUserId.Value))
            .OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id)
            .ToListAsync(cancellationToken);
        var knownFees = classes.Where(c => c.FeeAmount.HasValue).ToArray();
        var feeCurrencies = knownFees.Select(c => c.FeeCurrency).Distinct().ToArray();
        var courseFee = knownFees.Length == classes.Count && feeCurrencies.Length == 1
            ? knownFees.OrderBy(c => c.FeeAmount).FirstOrDefault() : null;
        return ServiceResult<PublicCourseDetailDto>.Ok(new PublicCourseDetailDto(
            course.Id,
            course.Name,
            course.Code,
            course.Description,
            rows.Select(c => c.Level).Distinct().OrderBy(l => l).ToList(),
            rows.Select(c => c.DeliveryMode.ToString()).Distinct().OrderBy(m => m).ToList(),
            rows.Count == 0 ? null : rows.Max(c => (int?)c.PlannedSessionCount),
            rows.Count == 0 ? 0 : rows.Max(c => c.SessionDurationMinutes),
            rows.Count == 0 ? 0 : rows.Max(c => c.Capacity),
            courseFee?.FeeAmount,
            courseFee?.FeeCurrency,
            teachers,
            classes,
            PublicSiteMap.Rating(reviews.Select(r => r.Rating).ToList()),
            reviews.Take(6).Select(PublicSiteMap.ToPublic).ToList()));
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
            .Where(p => p.IsPublished && p.User.IsActive && !p.User.IsDeleted);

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
                p.User.FullName,
                p.Headline,
                p.PhotoUrl,
                p.YearsOfExperience,
                TeachingModeNames.ToNames(p.TeachingModes),
                PublicSiteMap.Languages(p),
                PublicSiteMap.Rating(byTeacher.GetValueOrDefault(p.UserId) ?? []),
                p.SortOrder,
                new[] { p.UpdatedAt ?? p.CreatedAt, p.User.UpdatedAt ?? p.User.CreatedAt }
                    .Concat(p.Languages.Select(l => l.UpdatedAt ?? l.CreatedAt)).Max()))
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
            .FirstOrDefaultAsync(p => p.Id == request.TeacherProfileId && p.IsPublished
                && p.User.IsActive && !p.User.IsDeleted, cancellationToken);
        if (profile is null)
            return ServiceResult<PublicTeacherDetailDto>.NotFound("Teacher not found.");

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var taught = await PublicCourseCatalog.OpenClasses(db, today)
            .Where(c => c.TeacherUserId == profile.UserId)
            .Select(c => new { c.CourseId, CourseName = c.Course.Name, c.Level })
            .ToListAsync(cancellationToken);
        var courses = taught
            .GroupBy(c => c.CourseId)
            .Select(g => new TeacherCourseDto(g.Key, g.First().CourseName, g.First().Level, true))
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

        var openIds = PublicCourseCatalog.OpenClasses(db, today)
            .Where(c => c.TeacherUserId == profile.UserId)
            .Select(c => c.Id);
        var open = await db.Classes.AsNoTracking()
            .Where(c => openIds.Contains(c.Id))
            .Select(c => new
            {
                c.Id,
                c.Title,
                c.Level,
                TermName = c.Term.Name,
                c.Term.StartDate,
                c.Term.EndDate,
                TeacherName = (c.Teacher == null ? "" : c.Teacher.FullName),
                c.Capacity,
                c.CourseId,
                c.DeliveryMode,
                c.Format,
                c.PlannedSessionCount,
                c.SessionDurationMinutes,
                c.SyllabusSummary,
                Active = c.Enrollments.Count(e => e.Status == EnrollmentStatus.Active)
            })
            .ToListAsync(cancellationToken);
        var openSlots = await PublicSiteMap.SlotsAsync(db, open.Select(c => c.Id).ToList(), cancellationToken);
        var teacherProfileId = profile.Id;
        var openClasses = open
            .OrderBy(c => CefrLevels.Codes.ToList().IndexOf(c.Level)).ThenBy(c => c.Title)
            .Select(c => new PublicClassDto(
                c.Id,
                c.Title,
                c.Level,
                c.TermName,
                c.StartDate,
                c.EndDate,
                c.TeacherName,
                c.Capacity,
                Math.Max(0, c.Capacity - c.Active),
                teacherProfileId,
                openSlots.GetValueOrDefault(c.Id) ?? [],
                c.CourseId,
                c.DeliveryMode.ToString(),
                c.Format.ToString(),
                c.PlannedSessionCount,
                c.SessionDurationMinutes,
                c.SyllabusSummary))
            .ToList();
        var ratingValues = reviews.Select(r => r.Rating).ToList();

        return ServiceResult<PublicTeacherDetailDto>.Ok(new PublicTeacherDetailDto(
            profile.Id,
            profile.UserId,
            profile.User.FullName,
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
                .ToLower().Replace("?", "?").Replace("?", "?").Replace("?", " ")
                .Replace("?", "0").Replace("?", "1").Replace("?", "2").Replace("?", "3").Replace("?", "4")
                .Replace("?", "5").Replace("?", "6").Replace("?", "7").Replace("?", "8").Replace("?", "9")
                .Replace("?", "0").Replace("?", "1").Replace("?", "2").Replace("?", "3").Replace("?", "4")
                .Replace("?", "5").Replace("?", "6").Replace("?", "7").Replace("?", "8").Replace("?", "9")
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
        var classTitles = await db.Classes.AsNoTracking()
            .Where(c => classIds.Contains(c.Id))
            .Select(c => new { c.Id, c.Title, c.CourseId, CourseName = c.Course.Name })
            .ToDictionaryAsync(c => c.Id, cancellationToken);

        return ServiceResult<PlacementRequestListDto>.Ok(new PlacementRequestListDto(
            total, newCount, items.Select(p =>
            {
                var cls = p.RequestedClassId is int cid ? classTitles.GetValueOrDefault(cid) : null;
                return PublicSiteMap.ToDto(p, cls?.Title, cls?.CourseId, cls?.CourseName);
            }).ToList(),
            page, page.HasValue ? size : null, counts));
    }
}
