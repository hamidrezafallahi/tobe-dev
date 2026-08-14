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

public record GetClassModulesQuery(int ClassId, int CurrentUserId)
    : IRequest<ServiceResult<List<ClassModuleDto>>>;

public class GetClassModulesQueryHandler(IAppDbContext db)
    : IRequestHandler<GetClassModulesQuery, ServiceResult<List<ClassModuleDto>>>
{
    public async Task<ServiceResult<List<ClassModuleDto>>> Handle(
        GetClassModulesQuery request,
        CancellationToken cancellationToken)
    {
        var courseClass = await db.CourseClasses
            .FirstOrDefaultAsync(c => c.Id == request.ClassId, cancellationToken);
        if (courseClass is null)
            return ServiceResult<List<ClassModuleDto>>.NotFound("Class not found.");

        var user = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == request.CurrentUserId, cancellationToken);
        if (user is null)
            return ServiceResult<List<ClassModuleDto>>.NotFound("User not found.");

        var role = user.Role.Name;
        var manageError = await ModuleAuth.CanManageAsync(
            db, courseClass, request.CurrentUserId, cancellationToken);

        var query = db.ClassModules.Where(m => m.ClassId == request.ClassId);
        if (manageError is not null)
        {
            if (!role.Equals(RoleNames.Student, StringComparison.OrdinalIgnoreCase))
                return ServiceResult<List<ClassModuleDto>>.Forbidden(manageError);

            var enrolled = await db.ClassEnrollments.AnyAsync(e =>
                e.ClassId == request.ClassId
                && e.StudentUserId == request.CurrentUserId
                && (e.Status == EnrollmentStatus.Active
                    || e.Status == EnrollmentStatus.PendingPayment
                    || e.Status == EnrollmentStatus.Suspended),
                cancellationToken);
            if (!enrolled)
                return ServiceResult<List<ClassModuleDto>>.Forbidden("Not enrolled in this class.");

            query = query.Where(m => m.IsPublished);
        }

        var items = await query
            .OrderBy(m => m.SortOrder)
            .Select(m => ModuleMap.ToDto(m))
            .ToListAsync(cancellationToken);

        return ServiceResult<List<ClassModuleDto>>.Ok(items);
    }
}

public record CreateClassModuleCommand(int ClassId, string Title, int CurrentUserId)
    : IRequest<ServiceResult<ClassModuleDto>>;

public class CreateClassModuleCommandValidator : AbstractValidator<CreateClassModuleCommand>
{
    public CreateClassModuleCommandValidator()
    {
        RuleFor(x => x.ClassId).GreaterThan(0);
        RuleFor(x => x.CurrentUserId).GreaterThan(0);
        RuleFor(x => x.Title).NotEmpty().MaximumLength(ClassModule.TitleMaxLength);
    }
}

public class CreateClassModuleCommandHandler(IAppDbContext db)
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

public record UpdateClassModuleCommand(
    int ModuleId,
    string Title,
    bool? IsPublished,
    int CurrentUserId)
    : IRequest<ServiceResult<ClassModuleDto>>;

public class UpdateClassModuleCommandValidator : AbstractValidator<UpdateClassModuleCommand>
{
    public UpdateClassModuleCommandValidator()
    {
        RuleFor(x => x.ModuleId).GreaterThan(0);
        RuleFor(x => x.CurrentUserId).GreaterThan(0);
        RuleFor(x => x.Title).NotEmpty().MaximumLength(ClassModule.TitleMaxLength);
    }
}

public class UpdateClassModuleCommandHandler(IAppDbContext db)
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

public record DeleteClassModuleCommand(int ModuleId, int CurrentUserId)
    : IRequest<ServiceResult<object>>;

public class DeleteClassModuleCommandHandler(IAppDbContext db)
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

public record ReorderClassModulesCommand(int ClassId, IReadOnlyList<int> ModuleIds, int CurrentUserId)
    : IRequest<ServiceResult<List<ClassModuleDto>>>;

public class ReorderClassModulesCommandValidator : AbstractValidator<ReorderClassModulesCommand>
{
    public ReorderClassModulesCommandValidator()
    {
        RuleFor(x => x.ClassId).GreaterThan(0);
        RuleFor(x => x.CurrentUserId).GreaterThan(0);
        RuleFor(x => x.ModuleIds).NotEmpty();
    }
}

public class ReorderClassModulesCommandHandler(IAppDbContext db)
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

internal static class ModuleAuth
{
    public static async Task<string?> EnsureCanManageAsync(
        IAppDbContext db,
        CourseClass courseClass,
        int currentUserId,
        CancellationToken cancellationToken)
        => await CanManageAsync(db, courseClass, currentUserId, cancellationToken);

    public static async Task<string?> CanManageAsync(
        IAppDbContext db,
        CourseClass courseClass,
        int currentUserId,
        CancellationToken cancellationToken)
    {
        var user = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == currentUserId, cancellationToken);
        if (user is null)
            return "User not found.";

        var role = user.Role.Name;
        if (RoleNames.AdminRoles.Contains(role, StringComparer.OrdinalIgnoreCase))
            return null;

        if (role.Equals(RoleNames.Teacher, StringComparison.OrdinalIgnoreCase)
            && courseClass.TeacherUserId == currentUserId)
            return null;

        return "Only the class teacher or staff can manage modules.";
    }
}

internal static class ModuleMap
{
    public static ClassModuleDto ToDto(ClassModule m) => new(
        m.Id,
        m.ClassId,
        m.Title,
        m.SortOrder,
        m.IsPublished);
}
