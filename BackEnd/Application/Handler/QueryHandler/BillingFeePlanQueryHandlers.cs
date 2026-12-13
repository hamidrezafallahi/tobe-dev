using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Billing;

public class GetFeePlansQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetFeePlansQuery, ServiceResult<List<FeePlanDto>>>
{
    public async Task<ServiceResult<List<FeePlanDto>>> Handle(
        GetFeePlansQuery request,
        CancellationToken cancellationToken)
    {
        var query = db.FeePlans
            .Include(p => p.Program)
            .Include(p => p.Class)
            .Include(p => p.Term)
            .AsQueryable();
        if (db.CourseClasses.HasLegacyCourseLink) query = query.Include(p => p.Course);
        if (request.ProgramId is > 0)
            query = query.Where(p => p.ProgramId == request.ProgramId);
        if (request.CourseId is > 0)
            query = db.CourseClasses.HasLegacyCourseLink
                ? query.Where(p => p.CourseId == request.CourseId)
                : query.Where(p => p.ArchivedCourseId == request.CourseId);
        if (request.ClassId is > 0)
            query = query.Where(p => p.ClassId == request.ClassId);
        if (request.TermId is > 0)
            query = query.Where(p => p.TermId == request.TermId);

        var rows = await query
            .OrderByDescending(p => p.CreatedAt).ThenByDescending(p => p.Id)
            .ThenBy(p => p.Id)
            .ToListAsync(cancellationToken);
        return ServiceResult<List<FeePlanDto>>.Ok(rows.Select(FeePlanMapper.ToDto).ToList());
    }
}

public class ResolveClassFeePlanQueryHandler(IUnitOfWork db)
    : IRequestHandler<ResolveClassFeePlanQuery, ServiceResult<ResolvedFeePlanDto>>
{
    public async Task<ServiceResult<ResolvedFeePlanDto>> Handle(
        ResolveClassFeePlanQuery request,
        CancellationToken cancellationToken)
    {
        var courseClass = await db.CourseClasses
            .FirstOrDefaultAsync(c => c.Id == request.ClassId, cancellationToken);
        if (courseClass is null)
            return ServiceResult<ResolvedFeePlanDto>.NotFound("Class not found.");

        var resolved = await FeePlanResolver.ResolveAsync(db, courseClass, cancellationToken);
        return ServiceResult<ResolvedFeePlanDto>.Ok(resolved);
    }
}


