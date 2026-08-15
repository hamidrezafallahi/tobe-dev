using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Common.Settings;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using LanguageInstitute.Application.Features.Waitlist;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LanguageInstitute.Application.Features.Classes;

public record GetClassesQuery : IRequest<ServiceResult<List<CourseClassDto>>>;

public class GetClassesQueryHandler(IAppDbContext db) : IRequestHandler<GetClassesQuery, ServiceResult<List<CourseClassDto>>>
{
    public async Task<ServiceResult<List<CourseClassDto>>> Handle(GetClassesQuery request, CancellationToken cancellationToken)
    {
        var items = await db.CourseClasses
            .Include(c => c.Teacher)
            .Include(c => c.Term)
            .Include(c => c.Course)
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
                c.Enrollments.Count(e => !e.IsDeleted && e.Status == EnrollmentStatus.Active),
                c.TermId,
                c.Term.Name,
                c.Term.Code,
                c.CourseId,
                c.Course != null ? c.Course.Name : null))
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
            .Include(x => x.Term)
            .Include(x => x.Course)
            .Include(x => x.Enrollments)
            .FirstOrDefaultAsync(x => x.Id == request.Id, cancellationToken);

        if (c is null)
            return ServiceResult<CourseClassDto>.NotFound("Class not found.");

        return ServiceResult<CourseClassDto>.Ok(ClassMap.MapClass(c));
    }
}

public record CreateClassCommand(
    string Title,
    string Level,
    int TermId,
    int? TeacherUserId,
    int Capacity,
    int? CurrentUserId) : IRequest<ServiceResult<CourseClassDto>>;

public class CreateClassCommandValidator : AbstractValidator<CreateClassCommand>
{
    public CreateClassCommandValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Level).NotEmpty().MaximumLength(50)
            .Must(CefrLevels.IsValid)
            .WithMessage($"Level must be one of: {string.Join(", ", CefrLevels.Codes)}.");
        RuleFor(x => x.TermId).GreaterThan(0);
        RuleFor(x => x.Capacity).InclusiveBetween(1, 10);
    }
}

public class CreateClassCommandHandler(IAppDbContext db) : IRequestHandler<CreateClassCommand, ServiceResult<CourseClassDto>>
{
    public async Task<ServiceResult<CourseClassDto>> Handle(CreateClassCommand request, CancellationToken cancellationToken)
    {
        var term = await db.AcademicTerms.FirstOrDefaultAsync(t => t.Id == request.TermId, cancellationToken);
        if (term is null)
            return ServiceResult<CourseClassDto>.Failed("Term not found.");

        if (request.TeacherUserId is int teacherId)
        {
            var teacher = await db.Users.Include(u => u.Role)
                .FirstOrDefaultAsync(u => u.Id == teacherId, cancellationToken);
            if (teacher is null || teacher.Role.Name != RoleNames.Teacher)
                return ServiceResult<CourseClassDto>.Failed("Teacher user is invalid.");
        }

        CourseClass entity;
        try
        {
            entity = CourseClass.Create(
                request.Title, request.Level, request.TermId, request.TeacherUserId, request.Capacity, request.CurrentUserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<CourseClassDto>.Failed(ex.Message);
        }
        db.CourseClasses.Add(entity);
        await db.SaveChangesAsync(cancellationToken);

        return ServiceResult<CourseClassDto>.Ok(new CourseClassDto(
            entity.Id, entity.Title, entity.Level, entity.Capacity, entity.TeacherUserId,
            null, entity.IsActive, 0, entity.TermId, term.Name, term.Code, entity.CourseId, null));
    }
}

public record CreateClassFromCourseCommand(
    int CourseId,
    int TermId,
    int? TeacherUserId,
    string? Title,
    int? Capacity,
    int? CurrentUserId) : IRequest<ServiceResult<CourseClassDto>>;

public class CreateClassFromCourseCommandValidator : AbstractValidator<CreateClassFromCourseCommand>
{
    public CreateClassFromCourseCommandValidator()
    {
        RuleFor(x => x.CourseId).GreaterThan(0);
        RuleFor(x => x.TermId).GreaterThan(0);
        RuleFor(x => x.Title).MaximumLength(200);
        RuleFor(x => x.Capacity).InclusiveBetween(1, 10).When(x => x.Capacity.HasValue);
    }
}

public class CreateClassFromCourseCommandHandler(IAppDbContext db)
    : IRequestHandler<CreateClassFromCourseCommand, ServiceResult<CourseClassDto>>
{
    public async Task<ServiceResult<CourseClassDto>> Handle(
        CreateClassFromCourseCommand request,
        CancellationToken cancellationToken)
    {
        var course = await db.Courses.Include(c => c.Program)
            .FirstOrDefaultAsync(c => c.Id == request.CourseId, cancellationToken);
        if (course is null)
            return ServiceResult<CourseClassDto>.Failed("Course not found.");
        if (!course.IsActive)
            return ServiceResult<CourseClassDto>.Failed("Cannot create a class from an inactive course.");
        if (course.Program is { IsActive: false })
            return ServiceResult<CourseClassDto>.Failed("Cannot create a class from an inactive program.");

        var term = await db.AcademicTerms.FirstOrDefaultAsync(t => t.Id == request.TermId, cancellationToken);
        if (term is null)
            return ServiceResult<CourseClassDto>.Failed("Term not found.");

        if (request.TeacherUserId is int teacherId)
        {
            var teacher = await db.Users.Include(u => u.Role)
                .FirstOrDefaultAsync(u => u.Id == teacherId, cancellationToken);
            if (teacher is null || teacher.Role.Name != RoleNames.Teacher)
                return ServiceResult<CourseClassDto>.Failed("Teacher user is invalid.");
        }

        CourseClass entity;
        try
        {
            entity = CourseClass.CreateFromCourse(
                course,
                request.TermId,
                request.TeacherUserId,
                request.CurrentUserId,
                request.Title,
                request.Capacity);
        }
        catch (LanguageInstitute.Domain.Common.DomainException ex)
        {
            return ServiceResult<CourseClassDto>.Failed(ex.Message);
        }

        db.CourseClasses.Add(entity);
        await db.SaveChangesAsync(cancellationToken);

        return ServiceResult<CourseClassDto>.Ok(new CourseClassDto(
            entity.Id, entity.Title, entity.Level, entity.Capacity, entity.TeacherUserId,
            null, entity.IsActive, 0, entity.TermId, term.Name, term.Code, entity.CourseId, course.Name));
    }
}

public record UpdateClassCommand(
    int Id,
    string Title,
    string Level,
    int TermId,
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
            .Include(c => c.Term)
            .Include(c => c.Course)
            .Include(c => c.Enrollments)
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);
        if (entity is null)
            return ServiceResult<CourseClassDto>.NotFound("Class not found.");

        var term = await db.AcademicTerms.FirstOrDefaultAsync(t => t.Id == request.TermId, cancellationToken);
        if (term is null)
            return ServiceResult<CourseClassDto>.Failed("Term not found.");

        try
        {
            entity.Update(request.Title, request.Level, request.TermId, request.TeacherUserId, request.Capacity, request.IsActive, request.CurrentUserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<CourseClassDto>.Failed(ex.Message);
        }
        await db.SaveChangesAsync(cancellationToken);

        return ServiceResult<CourseClassDto>.Ok(ClassMap.MapClass(entity, term.Name, term.Code));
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

public record EnrollStudentCommand(
    int ClassId,
    int StudentUserId,
    int? CurrentUserId,
    bool AsPendingPayment = false)
    : IRequest<ServiceResult<ClassEnrollmentDto>>;

public class EnrollStudentCommandHandler(
    IAppDbContext db,
    IOptions<BillingOptions> billing,
    IAuditLogWriter auditLog)
    : IRequestHandler<EnrollStudentCommand, ServiceResult<ClassEnrollmentDto>>
{
    public async Task<ServiceResult<ClassEnrollmentDto>> Handle(EnrollStudentCommand request, CancellationToken cancellationToken)
    {
        var courseClass = await db.CourseClasses
            .Include(c => c.Enrollments)
            .Include(c => c.Term)
            .FirstOrDefaultAsync(c => c.Id == request.ClassId, cancellationToken);
        if (courseClass is null)
            return ServiceResult<ClassEnrollmentDto>.Failed("Class not found.");

        if (courseClass.Term.Status == AcademicTermStatus.Closed)
            return ServiceResult<ClassEnrollmentDto>.Conflict("Cannot enroll in a class whose term is closed.");

        var student = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == request.StudentUserId, cancellationToken);
        if (student is null || student.Role.Name != RoleNames.Student)
            return ServiceResult<ClassEnrollmentDto>.Failed("Student user is invalid.");

        if (courseClass.Enrollments.Any(e => !e.IsDeleted && e.StudentUserId == request.StudentUserId))
            return ServiceResult<ClassEnrollmentDto>.Conflict("Student is already enrolled.");

        var initial = billing.Value.ActivateOnPay || request.AsPendingPayment
            ? EnrollmentStatus.PendingPayment
            : EnrollmentStatus.Active;

        if (initial == EnrollmentStatus.Active)
        {
            var activeCount = courseClass.Enrollments.Count(e => e.CountsTowardCapacity);
            if (activeCount >= courseClass.Capacity)
                return ServiceResult<ClassEnrollmentDto>.Conflict("Class is at capacity.");
        }

        ClassEnrollment enrollment;
        try
        {
            enrollment = ClassEnrollment.Create(
                request.ClassId, request.StudentUserId, request.CurrentUserId, initial);
        }
        catch (DomainException ex)
        {
            return ServiceResult<ClassEnrollmentDto>.Failed(ex.Message);
        }

        db.ClassEnrollments.Add(enrollment);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return ServiceResult<ClassEnrollmentDto>.Conflict("Student is already enrolled.");
        }

        await auditLog.WriteAsync(
            AuditActions.EnrollmentCreated,
            AuditEntityTypes.ClassEnrollment,
            enrollment.Id,
            request.CurrentUserId,
            before: null,
            after: new
            {
                enrollment.ClassId,
                enrollment.StudentUserId,
                Status = enrollment.Status.ToString()
            },
            cancellationToken);

        return ServiceResult<ClassEnrollmentDto>.Ok(EnrollmentMap.ToDto(enrollment, student.FullName, student.Email));
    }
}

public record GetClassEnrollmentsQuery(int ClassId, string? Status)
    : IRequest<ServiceResult<List<ClassEnrollmentDto>>>;

public class GetClassEnrollmentsQueryHandler(IAppDbContext db)
    : IRequestHandler<GetClassEnrollmentsQuery, ServiceResult<List<ClassEnrollmentDto>>>
{
    public async Task<ServiceResult<List<ClassEnrollmentDto>>> Handle(
        GetClassEnrollmentsQuery request,
        CancellationToken cancellationToken)
    {
        if (!await db.CourseClasses.AnyAsync(c => c.Id == request.ClassId, cancellationToken))
            return ServiceResult<List<ClassEnrollmentDto>>.NotFound("Class not found.");

        var query = db.ClassEnrollments
            .Include(e => e.Student)
            .Where(e => e.ClassId == request.ClassId);

        if (!string.IsNullOrWhiteSpace(request.Status)
            && Enum.TryParse<EnrollmentStatus>(request.Status, true, out var status))
            query = query.Where(e => e.Status == status);

        var items = await query
            .OrderByDescending(e => e.EnrolledAt)
            .ToListAsync(cancellationToken);

        return ServiceResult<List<ClassEnrollmentDto>>.Ok(
            items.Select(e => EnrollmentMap.ToDto(e, e.Student.FullName, e.Student.Email)).ToList());
    }
}

public record GetEnrollmentAuditQuery(int EnrollmentId)
    : IRequest<ServiceResult<List<EnrollmentStatusChangeDto>>>;

public class GetEnrollmentAuditQueryHandler(IAppDbContext db)
    : IRequestHandler<GetEnrollmentAuditQuery, ServiceResult<List<EnrollmentStatusChangeDto>>>
{
    public async Task<ServiceResult<List<EnrollmentStatusChangeDto>>> Handle(
        GetEnrollmentAuditQuery request,
        CancellationToken cancellationToken)
    {
        if (!await db.ClassEnrollments.AnyAsync(e => e.Id == request.EnrollmentId, cancellationToken))
            return ServiceResult<List<EnrollmentStatusChangeDto>>.NotFound("Enrollment not found.");

        var items = await db.EnrollmentStatusChanges
            .Where(c => c.EnrollmentId == request.EnrollmentId)
            .OrderBy(c => c.ChangedAt)
            .Select(c => new EnrollmentStatusChangeDto(
                c.Id,
                c.EnrollmentId,
                c.FromStatus.HasValue ? c.FromStatus.Value.ToString() : null,
                c.ToStatus.ToString(),
                c.Note,
                c.ChangedAt,
                c.CreatedBy))
            .ToListAsync(cancellationToken);

        return ServiceResult<List<EnrollmentStatusChangeDto>>.Ok(items);
    }
}

public enum EnrollmentTransitionAction
{
    Activate,
    Drop,
    Suspend,
    Resume,
    Complete
}

public record ChangeEnrollmentStatusCommand(
    int EnrollmentId,
    EnrollmentTransitionAction Action,
    int? CurrentUserId,
    string? Note)
    : IRequest<ServiceResult<ClassEnrollmentDto>>;

public class ChangeEnrollmentStatusCommandHandler(IAppDbContext db)
    : IRequestHandler<ChangeEnrollmentStatusCommand, ServiceResult<ClassEnrollmentDto>>
{
    public async Task<ServiceResult<ClassEnrollmentDto>> Handle(
        ChangeEnrollmentStatusCommand request,
        CancellationToken cancellationToken)
    {
        var enrollment = await db.ClassEnrollments
            .Include(e => e.Student)
            .Include(e => e.Class)
            .ThenInclude(c => c.Enrollments)
            .Include(e => e.StatusChanges)
            .FirstOrDefaultAsync(e => e.Id == request.EnrollmentId, cancellationToken);
        if (enrollment is null)
            return ServiceResult<ClassEnrollmentDto>.NotFound("Enrollment not found.");

        var willBecomeActive = request.Action is EnrollmentTransitionAction.Activate or EnrollmentTransitionAction.Resume;
        if (willBecomeActive && enrollment.Status != EnrollmentStatus.Active)
        {
            var activeCount = enrollment.Class.Enrollments.Count(e => e.Id != enrollment.Id && e.CountsTowardCapacity);
            if (activeCount >= enrollment.Class.Capacity)
                return ServiceResult<ClassEnrollmentDto>.Conflict("Class is at capacity.");
        }

        try
        {
            switch (request.Action)
            {
                case EnrollmentTransitionAction.Activate:
                    enrollment.Activate(request.CurrentUserId, request.Note);
                    break;
                case EnrollmentTransitionAction.Drop:
                    enrollment.Drop(request.CurrentUserId, request.Note);
                    break;
                case EnrollmentTransitionAction.Suspend:
                    enrollment.Suspend(request.CurrentUserId, request.Note);
                    break;
                case EnrollmentTransitionAction.Resume:
                    enrollment.Resume(request.CurrentUserId, request.Note);
                    break;
                case EnrollmentTransitionAction.Complete:
                    enrollment.Complete(request.CurrentUserId, request.Note);
                    break;
                default:
                    return ServiceResult<ClassEnrollmentDto>.Failed("Unknown enrollment action.");
            }
        }
        catch (DomainException ex)
        {
            return ServiceResult<ClassEnrollmentDto>.Conflict(ex.Message);
        }

        await db.SaveChangesAsync(cancellationToken);

        if (WaitlistService.FreesCapacity(request.Action))
            await WaitlistService.TryOfferNextAsync(db, enrollment.ClassId, cancellationToken);

        return ServiceResult<ClassEnrollmentDto>.Ok(
            EnrollmentMap.ToDto(enrollment, enrollment.Student.FullName, enrollment.Student.Email));
    }
}

public record TransferEnrollmentCommand(
    int SourceEnrollmentId,
    int TargetClassId,
    int? CurrentUserId,
    string? Note)
    : IRequest<ServiceResult<EnrollmentTransferResultDto>>;

public class TransferEnrollmentCommandHandler(IAppDbContext db)
    : IRequestHandler<TransferEnrollmentCommand, ServiceResult<EnrollmentTransferResultDto>>
{
    public async Task<ServiceResult<EnrollmentTransferResultDto>> Handle(
        TransferEnrollmentCommand request,
        CancellationToken cancellationToken)
    {
        if (request.TargetClassId <= 0)
            return ServiceResult<EnrollmentTransferResultDto>.Failed("Target class is required.");

        var source = await db.ClassEnrollments
            .Include(e => e.Student)
            .Include(e => e.Class)
            .ThenInclude(c => c.Term)
            .FirstOrDefaultAsync(e => e.Id == request.SourceEnrollmentId, cancellationToken);
        if (source is null)
            return ServiceResult<EnrollmentTransferResultDto>.NotFound("Enrollment not found.");

        if (source.Status != EnrollmentStatus.Active)
            return ServiceResult<EnrollmentTransferResultDto>.Conflict(
                "Only Active enrollments can be transferred.");

        if (source.ClassId == request.TargetClassId)
            return ServiceResult<EnrollmentTransferResultDto>.Conflict(
                "Target class must differ from the source class.");

        var targetClass = await db.CourseClasses
            .Include(c => c.Term)
            .Include(c => c.Enrollments)
            .FirstOrDefaultAsync(c => c.Id == request.TargetClassId, cancellationToken);
        if (targetClass is null)
            return ServiceResult<EnrollmentTransferResultDto>.NotFound("Target class not found.");

        if (targetClass.Term.Status == AcademicTermStatus.Closed)
            return ServiceResult<EnrollmentTransferResultDto>.Conflict(
                "Cannot transfer into a class whose term is closed.");

        if (targetClass.Enrollments.Any(e => !e.IsDeleted && e.StudentUserId == source.StudentUserId))
            return ServiceResult<EnrollmentTransferResultDto>.Conflict(
                "Student is already enrolled in the target class.");

        var activeCount = targetClass.Enrollments.Count(e => e.CountsTowardCapacity);
        if (activeCount >= targetClass.Capacity)
            return ServiceResult<EnrollmentTransferResultDto>.Conflict("Target class is at capacity.");

        var transferNote = string.IsNullOrWhiteSpace(request.Note)
            ? $"Transferred to class {targetClass.Title} (#{targetClass.Id})"
            : request.Note.Trim();
        var arrivalNote = $"Transferred from class {source.Class.Title} (#{source.ClassId})";

        try
        {
            source.MarkTransferredOut(request.CurrentUserId, transferNote);
        }
        catch (DomainException ex)
        {
            return ServiceResult<EnrollmentTransferResultDto>.Conflict(ex.Message);
        }

        ClassEnrollment targetEnrollment;
        try
        {
            targetEnrollment = ClassEnrollment.Create(
                targetClass.Id,
                source.StudentUserId,
                request.CurrentUserId,
                EnrollmentStatus.Active,
                arrivalNote);
        }
        catch (DomainException ex)
        {
            return ServiceResult<EnrollmentTransferResultDto>.Failed(ex.Message);
        }

        db.ClassEnrollments.Add(targetEnrollment);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return ServiceResult<EnrollmentTransferResultDto>.Conflict(
                "Student is already enrolled in the target class.");
        }

        await WaitlistService.TryOfferNextAsync(db, source.ClassId, cancellationToken);

        return ServiceResult<EnrollmentTransferResultDto>.Ok(new EnrollmentTransferResultDto(
            EnrollmentMap.ToDto(source, source.Student.FullName, source.Student.Email),
            EnrollmentMap.ToDto(targetEnrollment, source.Student.FullName, source.Student.Email)));
    }
}

internal static class EnrollmentMap
{
    public static ClassEnrollmentDto ToDto(ClassEnrollment e, string studentName, string studentEmail) => new(
        e.Id,
        e.ClassId,
        e.StudentUserId,
        studentName,
        studentEmail,
        e.Status.ToString(),
        e.EnrolledAt,
        e.ActivatedAt,
        e.DroppedAt,
        e.Notes);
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

public record GetMyClassesQuery(int UserId) : IRequest<ServiceResult<List<MyClassDto>>>;

public class GetMyClassesQueryHandler(IAppDbContext db) : IRequestHandler<GetMyClassesQuery, ServiceResult<List<MyClassDto>>>
{
    public async Task<ServiceResult<List<MyClassDto>>> Handle(GetMyClassesQuery request, CancellationToken cancellationToken)
    {
        var user = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == request.UserId, cancellationToken);
        if (user is null)
            return ServiceResult<List<MyClassDto>>.NotFound("User not found.");

        var role = user.Role.Name;
        var query = db.CourseClasses
            .Include(c => c.Teacher)
            .Include(c => c.Term)
            .Include(c => c.Enrollments)
            .AsQueryable();

        if (role.Equals(RoleNames.Student, StringComparison.OrdinalIgnoreCase))
            query = query.Where(c => c.Enrollments.Any(e =>
                e.StudentUserId == request.UserId
                && (e.Status == EnrollmentStatus.Active
                    || e.Status == EnrollmentStatus.PendingPayment
                    || e.Status == EnrollmentStatus.Suspended)));
        else if (role.Equals(RoleNames.Teacher, StringComparison.OrdinalIgnoreCase))
            query = query.Where(c => c.TeacherUserId == request.UserId);

        var classes = await query.OrderBy(c => c.Title).ToListAsync(cancellationToken);
        var classIds = classes.Select(c => c.Id).ToList();
        var openSessions = await db.LiveSessions
            .Where(s => classIds.Contains(s.ClassId) && s.Status == LanguageInstitute.Domain.Enums.LiveSessionStatus.Open)
            .ToListAsync(cancellationToken);

        var items = classes.Select(c =>
        {
            var live = openSessions.FirstOrDefault(s => s.ClassId == c.Id);
            return new MyClassDto(
                c.Id,
                c.Title,
                c.Level,
                c.Capacity,
                c.TeacherUserId,
                c.Teacher?.FullName,
                c.IsActive,
                c.Enrollments.Count(e => e.CountsTowardCapacity),
                live is not null,
                live?.Id,
                c.TermId,
                c.Term?.Name);
        }).ToList();

        return ServiceResult<List<MyClassDto>>.Ok(items);
    }
}

internal static class ClassMap
{
    public static CourseClassDto MapClass(CourseClass c, string? termName = null, string? termCode = null) => new(
        c.Id,
        c.Title,
        c.Level,
        c.Capacity,
        c.TeacherUserId,
        c.Teacher?.FullName,
        c.IsActive,
        c.Enrollments.Count(e => e.CountsTowardCapacity),
        c.TermId,
        termName ?? c.Term?.Name,
        termCode ?? c.Term?.Code,
        c.CourseId,
        c.Course?.Name);
}
