using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Terms;

public class GetAcademicTermsQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetAcademicTermsQuery, ServiceResult<List<AcademicTermDto>>>
{
    public async Task<ServiceResult<List<AcademicTermDto>>> Handle(
        GetAcademicTermsQuery request,
        CancellationToken cancellationToken)
    {
        var items = await db.AcademicTerms
            .OrderByDescending(t => t.StartDate).ThenByDescending(t => t.Id)
            .ToListAsync(cancellationToken);
        return ServiceResult<List<AcademicTermDto>>.Ok(items.Select(Map.ToDto).ToList());
    }
}

public class GetAcademicTermByIdQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetAcademicTermByIdQuery, ServiceResult<AcademicTermDto>>
{
    public async Task<ServiceResult<AcademicTermDto>> Handle(
        GetAcademicTermByIdQuery request,
        CancellationToken cancellationToken)
    {
        var term = await db.AcademicTerms.FirstOrDefaultAsync(t => t.Id == request.Id, cancellationToken);
        if (term is null)
            return ServiceResult<AcademicTermDto>.NotFound("Term not found.");
        return ServiceResult<AcademicTermDto>.Ok(Map.ToDto(term));
    }
}


