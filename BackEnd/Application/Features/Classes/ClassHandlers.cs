using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Classes;

public record GetClassesQuery : IRequest<ServiceResult<List<CourseClassDto>>>;

public class GetClassesQueryHandler(IAppDbContext db) : IRequestHandler<GetClassesQuery, ServiceResult<List<CourseClassDto>>>
{
    public async Task<ServiceResult<List<CourseClassDto>>> Handle(GetClassesQuery request, CancellationToken cancellationToken)
    {
        var items = await db.CourseClasses
            .Include(c => c.Teacher)
            .Include(c => c.Enrollments)
            .OrderBy(c => c.Title)
            .Select(c => new CourseClassDto(
                c.Id,
                c.Title,
                c.Level,
                c.Capacity,
                c.TeacherUserId,
                c.Teacher != null ? c.Teacher.FullName : null,
                c.IsActive,
                c.Enrollments.Count(e => !e.IsDeleted)))
            .ToListAsync(cancellationToken);

        return ServiceResult<List<CourseClassDto>>.Ok(items);
    }
}

public record GetClassByIdQuery(int Id) : IRequest<ServiceResult<CourseClassDto>>;

public class GetClassByIdQueryHandler(IAppDbContext db) : IRequestHandler<GetClassByIdQuery, ServiceResult<CourseClassDto>>
{
    public async Task<ServiceResult<CourseClassDto>> Handle(GetClassByIdQuery request, CancellationToken cancellationToken)
    {
        var c = await db.CourseClasses
            .Include(x => x.Teacher)
            .Include(x => x.Enrollments)
            .FirstOrDefaultAsync(x => x.Id == request.Id, cancellationToken);

        if (c is null)
            return ServiceResult<CourseClassDto>.Failed("Class not found.");

        return ServiceResult<CourseClassDto>.Ok(new CourseClassDto(
            c.Id, c.Title, c.Level, c.Capacity, c.TeacherUserId,
            c.Teacher?.FullName, c.IsActive, c.Enrollments.Count(e => !e.IsDeleted)));
    }
}

public record CreateClassCommand(
    string Title,
    string Level,
    int? TeacherUserId,
    int Capacity,
    int? CurrentUserId) : IRequest<ServiceResult<CourseClassDto>>;

public class CreateClassCommandValidator : AbstractValidator<CreateClassCommand>
{
    public CreateClassCommandValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Level).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Capacity).InclusiveBetween(1, 10);
    }
}

public class CreateClassCommandHandler(IAppDbContext db) : IRequestHandler<CreateClassCommand, ServiceResult<CourseClassDto>>
{
    public async Task<ServiceResult<CourseClassDto>> Handle(CreateClassCommand request, CancellationToken cancellationToken)
    {
        if (request.TeacherUserId is int teacherId)
        {
            var teacher = await db.Users.Include(u => u.Role)
                .FirstOrDefaultAsync(u => u.Id == teacherId, cancellationToken);
            if (teacher is null || teacher.Role.Name != RoleNames.Teacher)
                return ServiceResult<CourseClassDto>.Failed("Teacher user is invalid.");
        }

        var entity = CourseClass.Create(
            request.Title, request.Level, request.TeacherUserId, request.Capacity, request.CurrentUserId);
        db.CourseClasses.Add(entity);
        await db.SaveChangesAsync(cancellationToken);

        return ServiceResult<CourseClassDto>.Ok(new CourseClassDto(
            entity.Id, entity.Title, entity.Level, entity.Capacity, entity.TeacherUserId,
            null, entity.IsActive, 0));
    }
}

public record UpdateClassCommand(
    int Id,
    string Title,
    string Level,
    int? TeacherUserId,
    int Capacity,
    bool IsActive,
    int? CurrentUserId) : IRequest<ServiceResult<CourseClassDto>>;

public class UpdateClassCommandHandler(IAppDbContext db) : IRequestHandler<UpdateClassCommand, ServiceResult<CourseClassDto>>
{
    public async Task<ServiceResult<CourseClassDto>> Handle(UpdateClassCommand request, CancellationToken cancellationToken)
    {
        var entity = await db.CourseClasses
            .Include(c => c.Teacher)
            .Include(c => c.Enrollments)
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);
        if (entity is null)
            return ServiceResult<CourseClassDto>.Failed("Class not found.");

        entity.Update(request.Title, request.Level, request.TeacherUserId, request.Capacity, request.IsActive, request.CurrentUserId);
        await db.SaveChangesAsync(cancellationToken);

        return ServiceResult<CourseClassDto>.Ok(new CourseClassDto(
            entity.Id, entity.Title, entity.Level, entity.Capacity, entity.TeacherUserId,
            entity.Teacher?.FullName, entity.IsActive, entity.Enrollments.Count(e => !e.IsDeleted)));
    }
}

public record DeleteClassCommand(int Id, int? CurrentUserId) : IRequest<ServiceResult<object>>;

public class DeleteClassCommandHandler(IAppDbContext db) : IRequestHandler<DeleteClassCommand, ServiceResult<object>>
{
    public async Task<ServiceResult<object>> Handle(DeleteClassCommand request, CancellationToken cancellationToken)
    {
        var entity = await db.CourseClasses.FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);
        if (entity is null)
            return ServiceResult<object>.Failed("Class not found.");

        entity.Delete(request.CurrentUserId);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<object>.Ok(new { deleted = true });
    }
}

public record EnrollStudentCommand(int ClassId, int StudentUserId, int? CurrentUserId)
    : IRequest<ServiceResult<ClassEnrollmentDto>>;

public class EnrollStudentCommandHandler(IAppDbContext db) : IRequestHandler<EnrollStudentCommand, ServiceResult<ClassEnrollmentDto>>
{
    public async Task<ServiceResult<ClassEnrollmentDto>> Handle(EnrollStudentCommand request, CancellationToken cancellationToken)
    {
        var courseClass = await db.CourseClasses
            .Include(c => c.Enrollments)
            .FirstOrDefaultAsync(c => c.Id == request.ClassId, cancellationToken);
        if (courseClass is null)
            return ServiceResult<ClassEnrollmentDto>.Failed("Class not found.");

        var student = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == request.StudentUserId, cancellationToken);
        if (student is null || student.Role.Name != RoleNames.Student)
            return ServiceResult<ClassEnrollmentDto>.Failed("Student user is invalid.");

        var activeCount = courseClass.Enrollments.Count(e => !e.IsDeleted);
        if (activeCount >= courseClass.Capacity)
            return ServiceResult<ClassEnrollmentDto>.Failed("Class is at capacity.");

        if (courseClass.Enrollments.Any(e => !e.IsDeleted && e.StudentUserId == request.StudentUserId))
            return ServiceResult<ClassEnrollmentDto>.Failed("Student is already enrolled.");

        var enrollment = ClassEnrollment.Create(request.ClassId, request.StudentUserId, request.CurrentUserId);
        db.ClassEnrollments.Add(enrollment);
        await db.SaveChangesAsync(cancellationToken);

        return ServiceResult<ClassEnrollmentDto>.Ok(new ClassEnrollmentDto(
            enrollment.Id, enrollment.ClassId, enrollment.StudentUserId, student.FullName, student.Email));
    }
}

public record GetClassSchedulesQuery(int ClassId) : IRequest<ServiceResult<List<ClassScheduleDto>>>;

public class GetClassSchedulesQueryHandler(IAppDbContext db)
    : IRequestHandler<GetClassSchedulesQuery, ServiceResult<List<ClassScheduleDto>>>
{
    public async Task<ServiceResult<List<ClassScheduleDto>>> Handle(GetClassSchedulesQuery request, CancellationToken cancellationToken)
    {
        var items = await db.ClassSchedules
            .Where(s => s.ClassId == request.ClassId)
            .OrderBy(s => s.DayOfWeek).ThenBy(s => s.StartTime)
            .Select(s => new ClassScheduleDto(
                s.Id, s.ClassId, s.DayOfWeek, s.StartTime, s.EndTime, s.RoomOrOnlineNote, s.RecurringDescription))
            .ToListAsync(cancellationToken);

        return ServiceResult<List<ClassScheduleDto>>.Ok(items);
    }
}

public record LinkClassMaterialCommand(int ClassId, int LibraryItemId, int? CurrentUserId)
    : IRequest<ServiceResult<ClassMaterialDto>>;

public class LinkClassMaterialCommandHandler(IAppDbContext db)
    : IRequestHandler<LinkClassMaterialCommand, ServiceResult<ClassMaterialDto>>
{
    public async Task<ServiceResult<ClassMaterialDto>> Handle(LinkClassMaterialCommand request, CancellationToken cancellationToken)
    {
        if (!await db.CourseClasses.AnyAsync(c => c.Id == request.ClassId, cancellationToken))
            return ServiceResult<ClassMaterialDto>.Failed("Class not found.");

        var item = await db.LibraryItems.FirstOrDefaultAsync(i => i.Id == request.LibraryItemId, cancellationToken);
        if (item is null)
            return ServiceResult<ClassMaterialDto>.Failed("Library item not found.");

        if (await db.ClassMaterials.AnyAsync(m => m.ClassId == request.ClassId && m.LibraryItemId == request.LibraryItemId, cancellationToken))
            return ServiceResult<ClassMaterialDto>.Failed("Material already linked.");

        var material = ClassMaterial.Create(request.ClassId, request.LibraryItemId, request.CurrentUserId);
        db.ClassMaterials.Add(material);
        await db.SaveChangesAsync(cancellationToken);

        return ServiceResult<ClassMaterialDto>.Ok(new ClassMaterialDto(
            material.Id, material.ClassId, material.LibraryItemId, item.Title));
    }
}
