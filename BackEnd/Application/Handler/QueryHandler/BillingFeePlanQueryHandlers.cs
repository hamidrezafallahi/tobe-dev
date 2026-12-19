using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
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
            .Include(p => p.Course)
            .Include(p => p.Class)
            .Include(p => p.Term)
            .AsQueryable();
        if (request.CourseId is > 0)
            query = query.Where(p => p.CourseId == request.CourseId);
        if (request.ClassId is > 0)
            query = query.Where(p => p.ClassId == request.ClassId);
        if (request.TermId is > 0)
            query = query.Where(p => p.TermId == request.TermId);

        var rows = await query
            .OrderByDescending(p => p.CreatedAt).ThenByDescending(p => p.Id)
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
        var cls = await db.Classes.FirstOrDefaultAsync(c => c.Id == request.ClassId, cancellationToken);
        if (cls is null) return ServiceResult<ResolvedFeePlanDto>.NotFound("Class not found.");
        return ServiceResult<ResolvedFeePlanDto>.Ok(await FeePlanResolver.ResolveAsync(db, cls, cancellationToken));
    }
}
