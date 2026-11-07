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

public class CreateClassAssignmentCommandHandler(
    IUnitOfWork db,
    LanguageInstitute.Application.Features.Notifications.UserNotifier notifier)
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
        await notifier.AssignmentCreatedAsync(entity, courseClass.Title);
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

public class UpdateClassAssignmentCommandHandler(IUnitOfWork db)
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

public class DeleteClassAssignmentCommandHandler(IUnitOfWork db)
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


