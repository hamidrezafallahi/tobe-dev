using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Terms;

public record GetAcademicTermsQuery : IRequest<ServiceResult<List<AcademicTermDto>>>;

public class GetAcademicTermsQueryHandler(IAppDbContext db)
    : IRequestHandler<GetAcademicTermsQuery, ServiceResult<List<AcademicTermDto>>>
{
    public async Task<ServiceResult<List<AcademicTermDto>>> Handle(
        GetAcademicTermsQuery request,
        CancellationToken cancellationToken)
    {
        var items = await db.AcademicTerms
            .OrderByDescending(t => t.StartDate)
            .ToListAsync(cancellationToken);
        return ServiceResult<List<AcademicTermDto>>.Ok(items.Select(Map.ToDto).ToList());
    }
}

public record GetAcademicTermByIdQuery(int Id) : IRequest<ServiceResult<AcademicTermDto>>;

public class GetAcademicTermByIdQueryHandler(IAppDbContext db)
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

public record CreateAcademicTermCommand(
    string Name,
    string Code,
    DateOnly StartDate,
    DateOnly EndDate,
    int? CurrentUserId) : IRequest<ServiceResult<AcademicTermDto>>;

public class CreateAcademicTermCommandValidator : AbstractValidator<CreateAcademicTermCommand>
{
    public CreateAcademicTermCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Code).NotEmpty().MaximumLength(40);
        RuleFor(x => x.EndDate).GreaterThan(x => x.StartDate)
            .WithMessage("Term end date must be after start date.");
    }
}

public class CreateAcademicTermCommandHandler(IAppDbContext db)
    : IRequestHandler<CreateAcademicTermCommand, ServiceResult<AcademicTermDto>>
{
    public async Task<ServiceResult<AcademicTermDto>> Handle(
        CreateAcademicTermCommand request,
        CancellationToken cancellationToken)
    {
        AcademicTerm term;
        try
        {
            term = AcademicTerm.Create(
                request.Name, request.Code, request.StartDate, request.EndDate, request.CurrentUserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<AcademicTermDto>.Failed(ex.Message);
        }

        if (await db.AcademicTerms.AnyAsync(t => t.Code == term.Code, cancellationToken))
            return ServiceResult<AcademicTermDto>.Conflict("Term code already exists.");

        db.AcademicTerms.Add(term);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<AcademicTermDto>.Ok(Map.ToDto(term));
    }
}

public record UpdateAcademicTermCommand(
    int Id,
    string Name,
    string Code,
    DateOnly StartDate,
    DateOnly EndDate,
    int? CurrentUserId) : IRequest<ServiceResult<AcademicTermDto>>;

public class UpdateAcademicTermCommandHandler(IAppDbContext db)
    : IRequestHandler<UpdateAcademicTermCommand, ServiceResult<AcademicTermDto>>
{
    public async Task<ServiceResult<AcademicTermDto>> Handle(
        UpdateAcademicTermCommand request,
        CancellationToken cancellationToken)
    {
        var term = await db.AcademicTerms.FirstOrDefaultAsync(t => t.Id == request.Id, cancellationToken);
        if (term is null)
            return ServiceResult<AcademicTermDto>.NotFound("Term not found.");

        try
        {
            term.Update(request.Name, request.Code, request.StartDate, request.EndDate, request.CurrentUserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<AcademicTermDto>.Failed(ex.Message);
        }

        if (await db.AcademicTerms.AnyAsync(t => t.Code == term.Code && t.Id != term.Id, cancellationToken))
            return ServiceResult<AcademicTermDto>.Conflict("Term code already exists.");

        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<AcademicTermDto>.Ok(Map.ToDto(term));
    }
}

public record SetAcademicTermStatusCommand(int Id, bool Open, int? CurrentUserId)
    : IRequest<ServiceResult<AcademicTermDto>>;

public class SetAcademicTermStatusCommandHandler(IAppDbContext db)
    : IRequestHandler<SetAcademicTermStatusCommand, ServiceResult<AcademicTermDto>>
{
    public async Task<ServiceResult<AcademicTermDto>> Handle(
        SetAcademicTermStatusCommand request,
        CancellationToken cancellationToken)
    {
        var term = await db.AcademicTerms.FirstOrDefaultAsync(t => t.Id == request.Id, cancellationToken);
        if (term is null)
            return ServiceResult<AcademicTermDto>.NotFound("Term not found.");

        if (request.Open)
            term.Open(request.CurrentUserId);
        else
            term.Close(request.CurrentUserId);

        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<AcademicTermDto>.Ok(Map.ToDto(term));
    }
}

internal static class Map
{
    public static AcademicTermDto ToDto(AcademicTerm t) => new(
        t.Id, t.Name, t.Code, t.StartDate, t.EndDate, t.Status.ToString());
}
