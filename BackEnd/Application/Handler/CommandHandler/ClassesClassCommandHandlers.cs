using Common;
using FluentValidation;
using LanguageInstitute.Application.Common;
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
        RuleFor(x => x.CourseId).GreaterThan(0);
        RuleFor(x => x.PlannedSessionCount).GreaterThan(0);
        RuleFor(x => x.SessionDurationMinutes).InclusiveBetween(15, 240);
        RuleFor(x => x.SyllabusSummary).MaximumLength(2000);
    }
}

public class CreateClassCommandHandler(
    IUnitOfWork db,
    LanguageInstitute.Application.Features.Notifications.UserNotifier notifier) : IRequestHandler<CreateClassCommand, ServiceResult<ClassDto>>
{
    public async Task<ServiceResult<ClassDto>> Handle(CreateClassCommand request, CancellationToken cancellationToken)
    {
        var term = await db.AcademicTerms.FirstOrDefaultAsync(t => t.Id == request.TermId, cancellationToken);
        if (term is null)
            return ServiceResult<ClassDto>.Failed("Term not found.");

        if (request.CourseId is not int courseId)
            return ServiceResult<ClassDto>.Failed("Course is required.");
        var course = await db.Courses.FirstOrDefaultAsync(p => p.Id == courseId && p.IsActive && !p.IsDeleted, cancellationToken);
        if (course is null)
            return ServiceResult<ClassDto>.Failed("Active course not found.");

        if (request.TeacherUserId is int teacherId)
        {
            var teacher = await db.Users.Include(u => u.Role)
                .FirstOrDefaultAsync(u => u.Id == teacherId, cancellationToken);
            if (teacher is null || teacher.Role.Name != RoleNames.Teacher)
                return ServiceResult<ClassDto>.Failed("Teacher user is invalid.");
        }

        Class entity;
        try
        {
            var delivery = ClassOptions.ParseDelivery(request.DeliveryMode) ?? ClassDeliveryMode.Online;
            var format = ClassOptions.ParseFormat(request.Format) ?? ClassFormat.Group;
            var count = request.PlannedSessionCount ?? 0;
            var duration = request.SessionDurationMinutes ?? 0;
            entity = Class.Create(course.Id, request.Title, request.Level, request.TermId,
                count, duration, request.TeacherUserId, request.Capacity, request.CurrentUserId,
                delivery, format, request.SyllabusSummary);
        }
        catch (DomainException ex)
        {
            return ServiceResult<ClassDto>.Failed(ex.Message);
        }
        db.Classes.Add(entity);
        await db.SaveChangesAsync(cancellationToken);
        await notifier.ClassAssignedToTeacherAsync(entity.Id, entity.Title, entity.TeacherUserId);

        return ServiceResult<ClassDto>.Ok(ClassMap.MapClass(entity, term.Name, term.Code) with { CourseName = course.Name });
    }
}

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

public class CreateClassFromCourseCommandHandler(
    IUnitOfWork db,
    LanguageInstitute.Application.Features.Notifications.UserNotifier notifier)
    : IRequestHandler<CreateClassFromCourseCommand, ServiceResult<ClassDto>>
{
    public async Task<ServiceResult<ClassDto>> Handle(
        CreateClassFromCourseCommand request,
        CancellationToken cancellationToken)
    {
        var course = await db.Courses.FirstOrDefaultAsync(c => c.Id == request.CourseId, cancellationToken);
        if (course is null)
            return ServiceResult<ClassDto>.Failed("Course not found.");
        if (!course.IsActive || course.IsDeleted)
            return ServiceResult<ClassDto>.Failed("Cannot create a class from an inactive course.");

        var term = await db.AcademicTerms.FirstOrDefaultAsync(t => t.Id == request.TermId, cancellationToken);
        if (term is null)
            return ServiceResult<ClassDto>.Failed("Term not found.");

        if (request.TeacherUserId is int teacherId)
        {
            var teacher = await db.Users.Include(u => u.Role)
                .FirstOrDefaultAsync(u => u.Id == teacherId, cancellationToken);
            if (teacher is null || teacher.Role.Name != RoleNames.Teacher)
                return ServiceResult<ClassDto>.Failed("Teacher user is invalid.");
        }

        Class entity;
        try
        {
            var delivery = ClassOptions.ParseDelivery(request.DeliveryMode) ?? ClassDeliveryMode.Online;
            var format = ClassOptions.ParseFormat(request.Format) ?? ClassFormat.Group;
            entity = Class.Create(
                course.Id,
                string.IsNullOrWhiteSpace(request.Title) ? course.Name : request.Title,
                "A1",
                request.TermId,
                1,
                60,
                request.TeacherUserId,
                request.Capacity ?? Class.MaxCapacity,
                request.CurrentUserId,
                delivery,
                format,
                null);
        }
        catch (DomainException ex)
        {
            return ServiceResult<ClassDto>.Failed(ex.Message);
        }

        db.Classes.Add(entity);
        await db.SaveChangesAsync(cancellationToken);
        await notifier.ClassAssignedToTeacherAsync(entity.Id, entity.Title, entity.TeacherUserId);

        return ServiceResult<ClassDto>.Ok(ClassMap.MapClass(entity, term.Name, term.Code) with { CourseName = course.Name });
    }
}

public class UpdateClassCommandHandler(
    IUnitOfWork db,
    LanguageInstitute.Application.Features.Notifications.UserNotifier notifier,
    IClassPlanningWriteScope writes) : IRequestHandler<UpdateClassCommand, ServiceResult<ClassDto>>
{
    public async Task<ServiceResult<ClassDto>> Handle(UpdateClassCommand request, CancellationToken cancellationToken)
    {
        await using var tx = await writes.BeginAsync(cancellationToken);
        var entity = await db.Classes
            .Include(c => c.Teacher)
            .Include(c => c.Term)
            .Include(c => c.Course)
            .Include(c => c.Enrollments)
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);
        if (entity is null)
            return ServiceResult<ClassDto>.NotFound("Class not found.");

        var term = await db.AcademicTerms.FirstOrDefaultAsync(t => t.Id == request.TermId, cancellationToken);
        if (term is null)
            return ServiceResult<ClassDto>.Failed("Term not found.");

        if (request.SyllabusSummary is { Length: > 2000 })
            return ServiceResult<ClassDto>.Failed("Class syllabus cannot exceed 2000 characters.");

        if (request.CourseId is int programId && programId != entity.CourseId
            && !await db.Courses.AnyAsync(p => p.Id == programId && p.IsActive && !p.IsDeleted, cancellationToken))
            return ServiceResult<ClassDto>.Failed("Active course not found.");

        if (request.PlannedSessionCount is int count && count != entity.PlannedSessionCount && count > 0
            && await db.ClassSessionOccurrences.CountAsync(o => o.ClassId == entity.Id
                && o.Status != OccurrenceStatus.Cancelled, cancellationToken) > count)
            return ServiceResult<ClassDto>.Conflict("Planned sessions cannot be fewer than existing non-cancelled sessions.");

        var previousTeacherId = entity.TeacherUserId;
        try
        {
            var deliveryMode = ClassOptions.ParseDelivery(request.DeliveryMode);
            var becomesInPerson = deliveryMode == ClassDeliveryMode.InPerson && entity.DeliveryMode != ClassDeliveryMode.InPerson;
            if (becomesInPerson
                && await db.LiveSessions.AnyAsync(s => s.ClassId == entity.Id && s.Status == LiveSessionStatus.Open, cancellationToken))
                return ServiceResult<ClassDto>.Conflict("Close this class's open online room before making it in-person.");

            entity.Update(
                request.Title, request.Level, request.TermId, request.TeacherUserId, request.Capacity, request.IsActive, request.CurrentUserId,
                deliveryMode, ClassOptions.ParseFormat(request.Format));

            if (request.PlannedSessionCount.HasValue || request.SessionDurationMinutes.HasValue)
                entity.UpdateSessionPlan(request.PlannedSessionCount,
                    request.SessionDurationMinutes, request.CurrentUserId);
            if (request.CourseId.HasValue && request.CourseId.Value != entity.CourseId)
                return ServiceResult<ClassDto>.Conflict("Class course cannot be changed. Create a new class instead.");

            entity.UpdateSyllabus(request.SyllabusSummary, request.CurrentUserId);

            if (becomesInPerson)
            {
                var onlineSlots = await db.ClassSchedules
                    .Where(s => s.ClassId == entity.Id && (s.RoomOrOnlineNote == "??????" || s.RoomOrOnlineNote == "Online"))
                    .ToListAsync(cancellationToken);
                foreach (var slot in onlineSlots)
                    slot.ClearPlace(request.CurrentUserId);
            }
        }
        catch (DomainException ex)
        {
            return ServiceResult<ClassDto>.Failed(ex.Message);
        }
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        if (entity.TeacherUserId != previousTeacherId)
            await notifier.ClassAssignedToTeacherAsync(entity.Id, entity.Title, entity.TeacherUserId);

        var courseName = entity.CourseId > 0
            ? await db.Courses.Where(p => p.Id == entity.CourseId).Select(p => p.Name).FirstOrDefaultAsync(cancellationToken)
            : null;
        return ServiceResult<ClassDto>.Ok(ClassMap.MapClass(entity, term.Name, term.Code) with { CourseName = courseName });
    }
}

public class DeleteClassCommandHandler(IUnitOfWork db, IClassPlanningWriteScope writes) : IRequestHandler<DeleteClassCommand, ServiceResult<object>>
{
    public async Task<ServiceResult<object>> Handle(DeleteClassCommand request, CancellationToken cancellationToken)
    {
        await using var tx = await writes.BeginAsync(cancellationToken);
        var entity = await db.Classes.FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);
        if (entity is null)
            return ServiceResult<object>.Failed("Class not found.");

        entity.Delete(request.CurrentUserId);
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return ServiceResult<object>.Ok(new { deleted = true });
    }
}

public class EnrollStudentCommandHandler(
    IUnitOfWork db,
    LanguageInstitute.Application.Features.Notifications.UserNotifier notifier,
    IOptions<BillingOptions> billing,
    IAuditLogWriter auditLog)
    : IRequestHandler<EnrollStudentCommand, ServiceResult<ClassEnrollmentDto>>
{
    public async Task<ServiceResult<ClassEnrollmentDto>> Handle(EnrollStudentCommand request, CancellationToken cancellationToken)
    {
        var courseClass = await db.Classes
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
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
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

        await notifier.StudentEnrolledAsync(enrollment, courseClass, student.FullName);

        return ServiceResult<ClassEnrollmentDto>.Ok(EnrollmentMap.ToDto(enrollment, student.FullName, student.Email));
    }
}

public class ChangeEnrollmentStatusCommandHandler(
    IUnitOfWork db,
    INotificationQueue queue,
    LanguageInstitute.Application.Features.Notifications.UserNotifier notifier)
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

        await notifier.EnrollmentStatusChangedAsync(enrollment, request.Action, request.CurrentUserId);

        if (WaitlistService.FreesCapacity(request.Action))
            await WaitlistService.TryOfferNextAsync(db, enrollment.ClassId, cancellationToken, queue);

        return ServiceResult<ClassEnrollmentDto>.Ok(
            EnrollmentMap.ToDto(enrollment, (enrollment.Student.FirstName + " " + enrollment.Student.LastName), enrollment.Student.Email));
    }
}

public class TransferEnrollmentCommandHandler(
    IUnitOfWork db,
    INotificationQueue queue,
    LanguageInstitute.Application.Features.Notifications.UserNotifier notifier)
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

        var targetClass = await db.Classes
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
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            return ServiceResult<EnrollmentTransferResultDto>.Conflict(
                "Student is already enrolled in the target class.");
        }

        await notifier.EnrollmentTransferredAsync(targetEnrollment, targetClass, (source.Student.FirstName + " " + source.Student.LastName));
        await WaitlistService.TryOfferNextAsync(db, source.ClassId, cancellationToken, queue);

        return ServiceResult<EnrollmentTransferResultDto>.Ok(new EnrollmentTransferResultDto(
            EnrollmentMap.ToDto(source, (source.Student.FirstName + " " + source.Student.LastName), source.Student.Email),
            EnrollmentMap.ToDto(targetEnrollment, (source.Student.FirstName + " " + source.Student.LastName), source.Student.Email)));
    }
}

public class LinkClassMaterialCommandHandler(IUnitOfWork db)
    : IRequestHandler<LinkClassMaterialCommand, ServiceResult<ClassMaterialDto>>
{
    public async Task<ServiceResult<ClassMaterialDto>> Handle(LinkClassMaterialCommand request, CancellationToken cancellationToken)
    {
        if (!await db.Classes.AnyAsync(c => c.Id == request.ClassId, cancellationToken))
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
