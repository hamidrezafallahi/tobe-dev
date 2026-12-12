using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Terms;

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

public class CreateAcademicTermCommandHandler(IUnitOfWork db)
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

public class UpdateAcademicTermCommandHandler(IUnitOfWork db, IClassPlanningWriteScope writes)
    : IRequestHandler<UpdateAcademicTermCommand, ServiceResult<AcademicTermDto>>
{
    public async Task<ServiceResult<AcademicTermDto>> Handle(
        UpdateAcademicTermCommand request,
        CancellationToken cancellationToken)
    {
        await using var tx = await writes.BeginAsync(cancellationToken);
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
        await tx.CommitAsync(cancellationToken);
        return ServiceResult<AcademicTermDto>.Ok(Map.ToDto(term));
    }
}

public class SetAcademicTermStatusCommandHandler(IUnitOfWork db, IClassPlanningWriteScope writes)
    : IRequestHandler<SetAcademicTermStatusCommand, ServiceResult<AcademicTermDto>>
{
    public async Task<ServiceResult<AcademicTermDto>> Handle(
        SetAcademicTermStatusCommand request,
        CancellationToken cancellationToken)
    {
        await using var tx = await writes.BeginAsync(cancellationToken);
        var term = await db.AcademicTerms.FirstOrDefaultAsync(t => t.Id == request.Id, cancellationToken);
        if (term is null)
            return ServiceResult<AcademicTermDto>.NotFound("Term not found.");

        if (request.Open)
            term.Open(request.CurrentUserId);
        else
            term.Close(request.CurrentUserId);

        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return ServiceResult<AcademicTermDto>.Ok(Map.ToDto(term));
    }
}


