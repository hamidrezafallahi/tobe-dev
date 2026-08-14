using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Assignments;

public record GetClassAssignmentsQuery(int ClassId, int CurrentUserId)
    : IRequest<ServiceResult<List<ClassAssignmentDto>>>;

public class GetClassAssignmentsQueryHandler(IAppDbContext db)
    : IRequestHandler<GetClassAssignmentsQuery, ServiceResult<List<ClassAssignmentDto>>>
{
    public async Task<ServiceResult<List<ClassAssignmentDto>>> Handle(
        GetClassAssignmentsQuery request,
        CancellationToken cancellationToken)
    {
        var courseClass = await db.CourseClasses
            .FirstOrDefaultAsync(c => c.Id == request.ClassId, cancellationToken);
        if (courseClass is null)
            return ServiceResult<List<ClassAssignmentDto>>.NotFound("Class not found.");

        var user = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == request.CurrentUserId, cancellationToken);
        if (user is null)
            return ServiceResult<List<ClassAssignmentDto>>.NotFound("User not found.");

        var manageError = await AssignmentAuth.CanManageAsync(
            db, courseClass, request.CurrentUserId, cancellationToken);

        if (manageError is not null)
        {
            if (!user.Role.Name.Equals(RoleNames.Student, StringComparison.OrdinalIgnoreCase))
                return ServiceResult<List<ClassAssignmentDto>>.Forbidden(manageError ?? "Forbidden.");

            var enrolled = await db.ClassEnrollments.AnyAsync(e =>
                e.ClassId == request.ClassId
                && e.StudentUserId == request.CurrentUserId
                && (e.Status == EnrollmentStatus.Active
                    || e.Status == EnrollmentStatus.PendingPayment
                    || e.Status == EnrollmentStatus.Suspended),
                cancellationToken);
            if (!enrolled)
                return ServiceResult<List<ClassAssignmentDto>>.Forbidden("Not enrolled in this class.");
        }

        var items = await db.ClassAssignments
            .Include(a => a.CreatedByTeacher)
            .Where(a => a.ClassId == request.ClassId)
            .OrderBy(a => a.DueAtUtc)
            .Select(a => AssignmentMap.ToDto(a))
            .ToListAsync(cancellationToken);

        return ServiceResult<List<ClassAssignmentDto>>.Ok(items);
    }
}

public record CreateClassAssignmentCommand(
    int ClassId,
    string Title,
    string? Instructions,
    DateTime DueAtUtc,
    int MaxScore,
    SubmissionType SubmissionType,
    bool AllowLate,
    int? ModuleId,
    int CurrentUserId)
    : IRequest<ServiceResult<ClassAssignmentDto>>;

public class CreateClassAssignmentCommandValidator : AbstractValidator<CreateClassAssignmentCommand>
{
    public CreateClassAssignmentCommandValidator()
    {
        RuleFor(x => x.ClassId).GreaterThan(0);
        RuleFor(x => x.CurrentUserId).GreaterThan(0);
        RuleFor(x => x.Title).NotEmpty().MaximumLength(ClassAssignment.TitleMaxLength);
        RuleFor(x => x.Instructions).MaximumLength(ClassAssignment.InstructionsMaxLength);
        RuleFor(x => x.MaxScore).GreaterThan(0);
    }
}

public class CreateClassAssignmentCommandHandler(IAppDbContext db)
    : IRequestHandler<CreateClassAssignmentCommand, ServiceResult<ClassAssignmentDto>>
{
    public async Task<ServiceResult<ClassAssignmentDto>> Handle(
        CreateClassAssignmentCommand request,
        CancellationToken cancellationToken)
    {
        var courseClass = await db.CourseClasses
            .FirstOrDefaultAsync(c => c.Id == request.ClassId, cancellationToken);
        if (courseClass is null)
            return ServiceResult<ClassAssignmentDto>.NotFound("Class not found.");

        var auth = await AssignmentAuth.EnsureCanManageAsync(
            db, courseClass, request.CurrentUserId, cancellationToken);
        if (auth is not null)
            return ServiceResult<ClassAssignmentDto>.Forbidden(auth);

        if (request.ModuleId is int moduleId)
        {
            var module = await db.ClassModules
                .FirstOrDefaultAsync(m => m.Id == moduleId && m.ClassId == request.ClassId, cancellationToken);
            if (module is null)
                return ServiceResult<ClassAssignmentDto>.Failed("Module not found in this class.");
        }

        var teacher = await db.Users
            .FirstOrDefaultAsync(u => u.Id == request.CurrentUserId, cancellationToken);
        if (teacher is null)
            return ServiceResult<ClassAssignmentDto>.NotFound("User not found.");

        ClassAssignment entity;
        try
        {
            entity = ClassAssignment.Create(
                request.ClassId,
                request.Title,
                request.DueAtUtc,
                request.MaxScore,
                request.SubmissionType,
                request.CurrentUserId,
                request.Instructions,
                request.AllowLate,
                request.ModuleId,
                request.CurrentUserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<ClassAssignmentDto>.Failed(ex.Message);
        }

        db.ClassAssignments.Add(entity);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<ClassAssignmentDto>.Ok(new ClassAssignmentDto(
            entity.Id,
            entity.ClassId,
            entity.ModuleId,
            entity.Title,
            entity.Instructions,
            entity.DueAtUtc,
            entity.MaxScore,
            entity.AllowLate,
            entity.SubmissionType,
            entity.CreatedByTeacherUserId,
            teacher.FullName));
    }
}

public record UpdateClassAssignmentCommand(
    int AssignmentId,
    string Title,
    string? Instructions,
    DateTime DueAtUtc,
    int MaxScore,
    SubmissionType SubmissionType,
    bool AllowLate,
    int? ModuleId,
    int CurrentUserId)
    : IRequest<ServiceResult<ClassAssignmentDto>>;

public class UpdateClassAssignmentCommandValidator : AbstractValidator<UpdateClassAssignmentCommand>
{
    public UpdateClassAssignmentCommandValidator()
    {
        RuleFor(x => x.AssignmentId).GreaterThan(0);
        RuleFor(x => x.CurrentUserId).GreaterThan(0);
        RuleFor(x => x.Title).NotEmpty().MaximumLength(ClassAssignment.TitleMaxLength);
        RuleFor(x => x.Instructions).MaximumLength(ClassAssignment.InstructionsMaxLength);
        RuleFor(x => x.MaxScore).GreaterThan(0);
    }
}

public class UpdateClassAssignmentCommandHandler(IAppDbContext db)
    : IRequestHandler<UpdateClassAssignmentCommand, ServiceResult<ClassAssignmentDto>>
{
    public async Task<ServiceResult<ClassAssignmentDto>> Handle(
        UpdateClassAssignmentCommand request,
        CancellationToken cancellationToken)
    {
        var assignment = await db.ClassAssignments
            .Include(a => a.Class)
            .Include(a => a.CreatedByTeacher)
            .FirstOrDefaultAsync(a => a.Id == request.AssignmentId, cancellationToken);
        if (assignment is null)
            return ServiceResult<ClassAssignmentDto>.NotFound("Assignment not found.");

        var auth = await AssignmentAuth.EnsureCanManageAsync(
            db, assignment.Class, request.CurrentUserId, cancellationToken);
        if (auth is not null)
            return ServiceResult<ClassAssignmentDto>.Forbidden(auth);

        if (request.ModuleId is int moduleId)
        {
            var module = await db.ClassModules
                .FirstOrDefaultAsync(m => m.Id == moduleId && m.ClassId == assignment.ClassId, cancellationToken);
            if (module is null)
                return ServiceResult<ClassAssignmentDto>.Failed("Module not found in this class.");
        }

        try
        {
            assignment.Update(
                request.Title,
                request.DueAtUtc,
                request.MaxScore,
                request.SubmissionType,
                request.Instructions,
                request.AllowLate,
                request.ModuleId,
                request.CurrentUserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<ClassAssignmentDto>.Failed(ex.Message);
        }

        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<ClassAssignmentDto>.Ok(AssignmentMap.ToDto(assignment));
    }
}

public record DeleteClassAssignmentCommand(int AssignmentId, int CurrentUserId)
    : IRequest<ServiceResult<object>>;

public class DeleteClassAssignmentCommandHandler(IAppDbContext db)
    : IRequestHandler<DeleteClassAssignmentCommand, ServiceResult<object>>
{
    public async Task<ServiceResult<object>> Handle(
        DeleteClassAssignmentCommand request,
        CancellationToken cancellationToken)
    {
        var assignment = await db.ClassAssignments
            .Include(a => a.Class)
            .FirstOrDefaultAsync(a => a.Id == request.AssignmentId, cancellationToken);
        if (assignment is null)
            return ServiceResult<object>.NotFound("Assignment not found.");

        var auth = await AssignmentAuth.EnsureCanManageAsync(
            db, assignment.Class, request.CurrentUserId, cancellationToken);
        if (auth is not null)
            return ServiceResult<object>.Forbidden(auth);

        assignment.Delete(request.CurrentUserId);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<object>.Ok(new { deleted = true });
    }
}

internal static class AssignmentAuth
{
    public static Task<string?> EnsureCanManageAsync(
        IAppDbContext db,
        CourseClass courseClass,
        int currentUserId,
        CancellationToken cancellationToken)
        => CanManageAsync(db, courseClass, currentUserId, cancellationToken);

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

        return "Only the class teacher or staff can manage assignments.";
    }
}

internal static class AssignmentMap
{
    public static ClassAssignmentDto ToDto(ClassAssignment a) => new(
        a.Id,
        a.ClassId,
        a.ModuleId,
        a.Title,
        a.Instructions,
        a.DueAtUtc,
        a.MaxScore,
        a.AllowLate,
        a.SubmissionType,
        a.CreatedByTeacherUserId,
        a.CreatedByTeacher?.FullName ?? string.Empty);
}
