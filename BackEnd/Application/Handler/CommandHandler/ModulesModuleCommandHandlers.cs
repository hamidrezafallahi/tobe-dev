using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Modules;

public class CreateClassModuleCommandValidator : AbstractValidator<CreateClassModuleCommand>
{
    public CreateClassModuleCommandValidator()
    {
        RuleFor(x => x.ClassId).GreaterThan(0);
        RuleFor(x => x.CurrentUserId).GreaterThan(0);
        RuleFor(x => x.Title).NotEmpty().MaximumLength(ClassModule.TitleMaxLength);
    }
}

public class CreateClassModuleCommandHandler(IUnitOfWork db)
    : IRequestHandler<CreateClassModuleCommand, ServiceResult<ClassModuleDto>>
{
    public async Task<ServiceResult<ClassModuleDto>> Handle(
        CreateClassModuleCommand request,
        CancellationToken cancellationToken)
    {
        var courseClass = await db.CourseClasses
            .FirstOrDefaultAsync(c => c.Id == request.ClassId, cancellationToken);
        if (courseClass is null)
            return ServiceResult<ClassModuleDto>.NotFound("Class not found.");

        var auth = await ModuleAuth.EnsureCanManageAsync(
            db, courseClass, request.CurrentUserId, cancellationToken);
        if (auth is not null)
            return ServiceResult<ClassModuleDto>.Forbidden(auth);

        var nextOrder = await db.ClassModules
            .Where(m => m.ClassId == request.ClassId)
            .Select(m => (int?)m.SortOrder)
            .MaxAsync(cancellationToken) ?? 0;

        ClassModule entity;
        try
        {
            entity = ClassModule.Create(request.ClassId, request.Title, nextOrder + 1, request.CurrentUserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<ClassModuleDto>.Failed(ex.Message);
        }

        db.ClassModules.Add(entity);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<ClassModuleDto>.Ok(ModuleMap.ToDto(entity));
    }
}

public class UpdateClassModuleCommandValidator : AbstractValidator<UpdateClassModuleCommand>
{
    public UpdateClassModuleCommandValidator()
    {
        RuleFor(x => x.ModuleId).GreaterThan(0);
        RuleFor(x => x.CurrentUserId).GreaterThan(0);
        RuleFor(x => x.Title).NotEmpty().MaximumLength(ClassModule.TitleMaxLength);
    }
}

public class UpdateClassModuleCommandHandler(IUnitOfWork db)
    : IRequestHandler<UpdateClassModuleCommand, ServiceResult<ClassModuleDto>>
{
    public async Task<ServiceResult<ClassModuleDto>> Handle(
        UpdateClassModuleCommand request,
        CancellationToken cancellationToken)
    {
        var module = await db.ClassModules
            .Include(m => m.Class)
            .FirstOrDefaultAsync(m => m.Id == request.ModuleId, cancellationToken);
        if (module is null)
            return ServiceResult<ClassModuleDto>.NotFound("Module not found.");

        var auth = await ModuleAuth.EnsureCanManageAsync(
            db, module.Class, request.CurrentUserId, cancellationToken);
        if (auth is not null)
            return ServiceResult<ClassModuleDto>.Forbidden(auth);

        try
        {
            module.Update(request.Title, request.IsPublished, request.CurrentUserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<ClassModuleDto>.Failed(ex.Message);
        }

        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<ClassModuleDto>.Ok(ModuleMap.ToDto(module));
    }
}

public class DeleteClassModuleCommandHandler(IUnitOfWork db)
    : IRequestHandler<DeleteClassModuleCommand, ServiceResult<object>>
{
    public async Task<ServiceResult<object>> Handle(
        DeleteClassModuleCommand request,
        CancellationToken cancellationToken)
    {
        var module = await db.ClassModules
            .Include(m => m.Class)
            .FirstOrDefaultAsync(m => m.Id == request.ModuleId, cancellationToken);
        if (module is null)
            return ServiceResult<object>.NotFound("Module not found.");

        var auth = await ModuleAuth.EnsureCanManageAsync(
            db, module.Class, request.CurrentUserId, cancellationToken);
        if (auth is not null)
            return ServiceResult<object>.Forbidden(auth);

        module.Delete(request.CurrentUserId);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<object>.Ok(new { deleted = true });
    }
}

public class ReorderClassModulesCommandValidator : AbstractValidator<ReorderClassModulesCommand>
{
    public ReorderClassModulesCommandValidator()
    {
        RuleFor(x => x.ClassId).GreaterThan(0);
        RuleFor(x => x.CurrentUserId).GreaterThan(0);
        RuleFor(x => x.ModuleIds).NotEmpty();
    }
}

public class ReorderClassModulesCommandHandler(IUnitOfWork db)
    : IRequestHandler<ReorderClassModulesCommand, ServiceResult<List<ClassModuleDto>>>
{
    public async Task<ServiceResult<List<ClassModuleDto>>> Handle(
        ReorderClassModulesCommand request,
        CancellationToken cancellationToken)
    {
        var courseClass = await db.CourseClasses
            .FirstOrDefaultAsync(c => c.Id == request.ClassId, cancellationToken);
        if (courseClass is null)
            return ServiceResult<List<ClassModuleDto>>.NotFound("Class not found.");

        var auth = await ModuleAuth.EnsureCanManageAsync(
            db, courseClass, request.CurrentUserId, cancellationToken);
        if (auth is not null)
            return ServiceResult<List<ClassModuleDto>>.Forbidden(auth);

        var modules = await db.ClassModules
            .Where(m => m.ClassId == request.ClassId)
            .ToListAsync(cancellationToken);

        if (modules.Count != request.ModuleIds.Count)
            return ServiceResult<List<ClassModuleDto>>.Conflict("Module list does not match class modules.");

        var moduleSet = modules.Select(m => m.Id).ToHashSet();
        if (request.ModuleIds.Any(id => !moduleSet.Contains(id))
            || request.ModuleIds.Distinct().Count() != request.ModuleIds.Count)
            return ServiceResult<List<ClassModuleDto>>.Conflict("Invalid module id list.");

        foreach (var module in modules)
            module.SetSortOrder(10_000 + module.Id, request.CurrentUserId);
        await db.SaveChangesAsync(cancellationToken);

        for (var i = 0; i < request.ModuleIds.Count; i++)
        {
            var module = modules.First(m => m.Id == request.ModuleIds[i]);
            module.SetSortOrder(i + 1, request.CurrentUserId);
        }

        await db.SaveChangesAsync(cancellationToken);

        var ordered = modules.OrderBy(m => m.SortOrder).Select(ModuleMap.ToDto).ToList();
        return ServiceResult<List<ClassModuleDto>>.Ok(ordered);
    }
}


