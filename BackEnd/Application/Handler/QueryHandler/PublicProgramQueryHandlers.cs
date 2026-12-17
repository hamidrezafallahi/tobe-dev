using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Application.Features.Billing;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.PublicSite;

internal static class PublicProgramCatalog
{
    internal static IQueryable<AcademicProgram> Published(IUnitOfWork db) =>
        db.AcademicPrograms.AsNoTracking().Where(p => p.IsActive && !p.IsDeleted
            && p.PublicIsPublished && p.PublicLanguage != null);

    // Keep legacy classes on their existing course pages until reviewed cutover.
    // These are discoverable offerings, not guaranteed reservations.
    internal static IQueryable<CourseClass> VisibleClasses(IUnitOfWork db, DateOnly today) =>
        db.CourseClasses.DirectProgramClasses().AsNoTracking().Where(c => c.IsActive && !c.IsDeleted && c.Program != null && c.Program.IsActive
            && !c.Program.IsDeleted && c.Program.PublicIsPublished && c.Program.PublicLanguage != null
            && c.Format != ClassFormat.Private && c.Teacher != null && c.Teacher.IsActive && !c.Teacher.IsDeleted
            && c.Term.Status == AcademicTermStatus.Open && !c.Term.IsDeleted && c.Term.EndDate >= today);

    internal static IQueryable<CourseClass> OpenClasses(IUnitOfWork db, DateOnly today) => VisibleClasses(db, today)
        .Where(c => c.Enrollments.Count(e => !e.IsDeleted && e.Status == EnrollmentStatus.Active) < c.Capacity);

    // Legacy offerings remain eligible only through an explicitly published course.
    internal static IQueryable<CourseClass> LegacyVisibleClasses(IUnitOfWork db, DateOnly today) =>
        db.CourseClasses.AsNoTracking().Where(c => c.CourseId != null && c.IsActive && !c.IsDeleted
            && c.Format != ClassFormat.Private && c.Teacher != null && c.Teacher.IsActive && !c.Teacher.IsDeleted
            && c.Term.Status == AcademicTermStatus.Open && !c.Term.IsDeleted && c.Term.EndDate >= today
            && db.CoursePublicProfiles.Any(p => p.CourseId == c.CourseId && p.IsPublished && !p.IsDeleted
                && p.Course.IsActive && !p.Course.IsDeleted));

    internal static IQueryable<CourseClass> LegacyOpenClasses(IUnitOfWork db, DateOnly today) => LegacyVisibleClasses(db, today)
        .Where(c => c.Enrollments.Count(e => !e.IsDeleted && e.Status == EnrollmentStatus.Active) < c.Capacity);

    internal static async Task<PublicPlacementClassDto?> FindPlacementClassAsync(IUnitOfWork db, int classId, CancellationToken ct)
    {
        if (classId <= 0) return null;
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var direct = await OpenClasses(db, today).Where(c => c.Id == classId)
            .Select(c => new PublicPlacementClassDto(c.Id, c.Title, c.Level, c.Program!.PublicLanguage!, c.Term.Name,
                c.ProgramId, c.Program.Name, null, c.DeliveryMode.ToString(), c.Format.ToString(),
                c.Capacity - c.Enrollments.Count(e => !e.IsDeleted && e.Status == EnrollmentStatus.Active))).FirstOrDefaultAsync(ct);
        if (direct is not null || !db.CourseClasses.HasLegacyCourseLink) return direct;
        var legacy = await LegacyOpenClasses(db, today).Where(c => c.Id == classId)
            .Select(c => new { c.Id, c.Title, c.Level, TermName = c.Term.Name, c.ProgramId, c.CourseId,
                c.DeliveryMode, c.Format, Seats = c.Capacity - c.Enrollments.Count(e => !e.IsDeleted && e.Status == EnrollmentStatus.Active) })
            .FirstOrDefaultAsync(ct);
        if (legacy is null) return null;
        var language = await db.CoursePublicProfiles.Where(p => p.CourseId == legacy.CourseId && p.IsPublished && !p.IsDeleted)
            .Select(p => p.Language).FirstOrDefaultAsync(ct);
        return language is null ? null : new PublicPlacementClassDto(legacy.Id, legacy.Title, legacy.Level, language,
            legacy.TermName, legacy.ProgramId, null, legacy.CourseId, legacy.DeliveryMode.ToString(), legacy.Format.ToString(), legacy.Seats);
    }

    internal static ProgramPublicProfileAdminDto Admin(AcademicProgram p) =>
        new(p.Id, p.Name, p.IsActive, p.PublicLanguage, p.PublicShortDescription, p.PublicDescription,
            p.PublicHighlights, p.PublicAudience, p.PublicImageUrl, p.PublicIsPublished, p.PublicSortOrder);
}

public class GetPublicProgramsQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetPublicProgramsQuery, ServiceResult<List<PublicProgramCardDto>>>
{
    public async Task<ServiceResult<List<PublicProgramCardDto>>> Handle(GetPublicProgramsQuery request, CancellationToken ct)
    {
        var query = PublicProgramCatalog.Published(db);
        if (!string.IsNullOrWhiteSpace(request.Language))
            query = query.Where(p => p.PublicLanguage == request.Language.Trim());
        string? level = null;
        if (!string.IsNullOrWhiteSpace(request.Level))
        {
            if (!CefrLevels.TryNormalize(request.Level, out var canonical))
                return ServiceResult<List<PublicProgramCardDto>>.Failed("Unknown CEFR level.");
            level = canonical;
        }

        var programs = await query.OrderBy(p => p.PublicSortOrder).ThenBy(p => p.Id).ToListAsync(ct);
        var ids = programs.Select(p => p.Id).ToArray();
        var rows = await PublicProgramCatalog.OpenClasses(db, DateOnly.FromDateTime(DateTime.UtcNow))
            .Where(c => ids.Contains(c.ProgramId!.Value))
            .Select(c => new { ProgramId = c.ProgramId!.Value, c.Level }).ToListAsync(ct);
        var items = new List<PublicProgramCardDto>();
        foreach (var p in programs)
        {
            var classes = rows.Where(c => c.ProgramId == p.Id).ToArray();
            if (level != null && !classes.Any(c => c.Level == level)) continue;
            items.Add(new(p.Id, p.Name, p.PublicLanguage!, p.PublicShortDescription, p.PublicImageUrl,
                CefrLevels.Codes.Where(l => classes.Any(c => c.Level == l)).ToArray(), classes.Length, p.PublicSortOrder));
        }
        return ServiceResult<List<PublicProgramCardDto>>.Ok(items);
    }
}

public class GetPublicProgramQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetPublicProgramQuery, ServiceResult<PublicProgramDetailDto>>
{
    public async Task<ServiceResult<PublicProgramDetailDto>> Handle(GetPublicProgramQuery request, CancellationToken ct)
    {
        var p = await PublicProgramCatalog.Published(db).FirstOrDefaultAsync(p => p.Id == request.ProgramId, ct);
        if (p is null) return ServiceResult<PublicProgramDetailDto>.NotFound("Program not found.");
        var rows = await PublicProgramCatalog.OpenClasses(db, DateOnly.FromDateTime(DateTime.UtcNow))
            .Where(c => c.ProgramId == p.Id)
            .OrderBy(c => c.Term.StartDate).ThenBy(c => c.Title).ThenBy(c => c.Id)
            .Select(c => new { Class = c, TermName = c.Term.Name, Start = c.Term.StartDate, End = c.Term.EndDate,
                Active = c.Enrollments.Count(e => !e.IsDeleted && e.Status == EnrollmentStatus.Active) })
            .ToListAsync(ct);
        var slots = await PublicSiteMap.SlotsAsync(db, rows.Select(r => r.Class.Id).ToArray(), ct);
        var teacherIds = rows.Select(r => r.Class.TeacherUserId!.Value).Distinct().ToArray();
        // Only disclose names of teachers who explicitly have a published public profile.
        var teachers = await db.TeacherProfiles.AsNoTracking()
            .Where(t => teacherIds.Contains(t.UserId) && t.IsPublished && t.User.IsActive && !t.User.IsDeleted)
            .Select(t => new { t.UserId, t.Id, FullName = (t.User.FirstName + " " + t.User.LastName) }).ToDictionaryAsync(t => t.UserId, ct);
        var classes = new List<PublicProgramClassDto>();
        foreach (var row in rows)
        {
            var c = row.Class;
            // Do not advertise a guessed course-level fee: use the same resolver as invoice issuance.
            var fee = await FeePlanResolver.ResolveAsync(db, c, ct);
            classes.Add(new(c.Id, c.Title, c.Level, row.TermName, row.Start, row.End,
                teachers.GetValueOrDefault(c.TeacherUserId!.Value)?.FullName, c.Capacity, Math.Max(0, c.Capacity - row.Active),
                c.DeliveryMode.ToString(), c.Format.ToString(), c.PlannedSessionCount, c.SessionDurationMinutes,
                c.SyllabusSummary, fee.Amount, fee.Currency, slots.GetValueOrDefault(c.Id) ?? [],
                teachers.GetValueOrDefault(c.TeacherUserId!.Value)?.Id));
        }
        return ServiceResult<PublicProgramDetailDto>.Ok(new(p.Id, p.Name, p.PublicLanguage!, p.PublicShortDescription,
            p.PublicDescription, p.PublicHighlights?.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [],
            p.PublicAudience, p.PublicImageUrl, classes));
    }
}

public class GetProgramPublicProfilesAdminQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetProgramPublicProfilesAdminQuery, ServiceResult<List<ProgramPublicProfileAdminDto>>>
{
    public async Task<ServiceResult<List<ProgramPublicProfileAdminDto>>> Handle(GetProgramPublicProfilesAdminQuery request, CancellationToken ct)
    {
        var rows = await db.AcademicPrograms.AsNoTracking().OrderBy(p => p.Name).ThenBy(p => p.Id).ToListAsync(ct);
        return ServiceResult<List<ProgramPublicProfileAdminDto>>.Ok(rows.Select(PublicProgramCatalog.Admin).ToList());
    }
}

public class UpsertProgramPublicProfileCommandHandler(IUnitOfWork db, IClassPlanningWriteScope writes)
    : IRequestHandler<UpsertProgramPublicProfileCommand, ServiceResult<ProgramPublicProfileAdminDto>>
{
    public async Task<ServiceResult<ProgramPublicProfileAdminDto>> Handle(UpsertProgramPublicProfileCommand request, CancellationToken ct)
    {
        await using var tx = await writes.BeginAsync(ct);
        var actor = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == request.ActorUserId && u.IsActive && !u.IsDeleted, ct);
        if (actor is null || !RoleNames.HasStaffAccess(actor.Role.Name))
            return ServiceResult<ProgramPublicProfileAdminDto>.Forbidden("Only active staff can manage public program profiles.");
        var p = await db.AcademicPrograms.FirstOrDefaultAsync(p => p.Id == request.ProgramId, ct);
        if (p is null) return ServiceResult<ProgramPublicProfileAdminDto>.NotFound("Program not found.");
        try
        {
            p.UpdatePublicProfile(request.Language, request.ShortDescription, request.Description, request.Highlights,
                request.Audience, request.ImageUrl, request.IsPublished, request.SortOrder, request.ActorUserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<ProgramPublicProfileAdminDto>.Failed(ex.Message);
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceResult<ProgramPublicProfileAdminDto>.Ok(PublicProgramCatalog.Admin(p));
    }
}

public class GetPublicPlacementClassQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetPublicPlacementClassQuery, ServiceResult<PublicPlacementClassDto>>
{
    public async Task<ServiceResult<PublicPlacementClassDto>> Handle(GetPublicPlacementClassQuery request, CancellationToken ct)
    {
        var selected = await PublicProgramCatalog.FindPlacementClassAsync(db, request.ClassId, ct);
        return selected is null ? ServiceResult<PublicPlacementClassDto>.NotFound("Class is no longer available for public placement.")
            : ServiceResult<PublicPlacementClassDto>.Ok(selected);
    }
}
