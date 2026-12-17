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
        RuleFor(x => x.ProgramId).GreaterThan(0).When(x => x.ProgramId.HasValue);
        RuleFor(x => x.PlannedSessionCount).GreaterThan(0).When(x => x.PlannedSessionCount.HasValue);
        RuleFor(x => x.SessionDurationMinutes).InclusiveBetween(15, 240).When(x => x.SessionDurationMinutes.HasValue);
        RuleFor(x => x.PlannedSessionCount).NotNull().When(x => x.ProgramId.HasValue);
        RuleFor(x => x.SessionDurationMinutes).NotNull().When(x => x.ProgramId.HasValue);
        RuleFor(x => x.SyllabusSummary).MaximumLength(2000);
    }
}

public class CreateClassCommandHandler(
    IUnitOfWork db,
    LanguageInstitute.Application.Features.Notifications.UserNotifier notifier) : IRequestHandler<CreateClassCommand, ServiceResult<CourseClassDto>>
{
    public async Task<ServiceResult<CourseClassDto>> Handle(CreateClassCommand request, CancellationToken cancellationToken)
    {
        var term = await db.AcademicTerms.FirstOrDefaultAsync(t => t.Id == request.TermId, cancellationToken);
        if (term is null)
            return ServiceResult<CourseClassDto>.Failed("Term not found.");

        var program = request.ProgramId is int programId
            ? await db.AcademicPrograms.FirstOrDefaultAsync(p => p.Id == programId && p.IsActive && !p.IsDeleted, cancellationToken)
            : null;
        if ((!db.CourseClasses.HasLegacyCourseLink || request.ProgramId.HasValue) && program is null)
            return ServiceResult<CourseClassDto>.Failed("Active program not found.");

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
            var delivery = ClassOptions.ParseDelivery(request.DeliveryMode) ?? ClassDeliveryMode.Online;
            var format = ClassOptions.ParseFormat(request.Format) ?? ClassFormat.Group;
            if (program is not null)
            {
                if (request.PlannedSessionCount is not int count || request.SessionDurationMinutes is not int duration)
                    throw new DomainException("Direct program classes require a planned session count and duration.");
                entity = CourseClass.CreateForProgram(program, request.Title, request.Level, request.TermId,
                    count, duration, request.TeacherUserId, request.Capacity, request.CurrentUserId,
                    delivery, format, request.SyllabusSummary);
            }
            else
            {
                // Transitional compatibility only; the candidate write boundary rejects this branch.
                entity = CourseClass.Create(request.Title, request.Level, request.TermId, request.TeacherUserId,
                    request.Capacity, request.CurrentUserId, deliveryMode: delivery, format: format,
                    plannedSessionCount: request.PlannedSessionCount, sessionDurationMinutes: request.SessionDurationMinutes,
                    syllabusSummary: request.SyllabusSummary);
            }
        }
        catch (DomainException ex)
        {
            return ServiceResult<CourseClassDto>.Failed(ex.Message);
        }
        db.CourseClasses.Add(entity);
        await db.SaveChangesAsync(cancellationToken);
        await notifier.ClassAssignedToTeacherAsync(entity.Id, entity.Title, entity.TeacherUserId);

        return ServiceResult<CourseClassDto>.Ok(new CourseClassDto(
            entity.Id, entity.Title, entity.Level, entity.Capacity, entity.TeacherUserId,
            null, entity.IsActive, 0, entity.TermId, term.Name, term.Code, entity.CourseId, null,
            DeliveryMode: entity.DeliveryMode.ToString(), Format: entity.Format.ToString(),
            ProgramId: entity.ProgramId, PlannedSessionCount: entity.PlannedSessionCount,
            SessionDurationMinutes: entity.SessionDurationMinutes,
            SyllabusSummary: entity.SyllabusSummary, ProgramName: program?.Name));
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
    : IRequestHandler<CreateClassFromCourseCommand, ServiceResult<CourseClassDto>>
{
    public async Task<ServiceResult<CourseClassDto>> Handle(
        CreateClassFromCourseCommand request,
        CancellationToken cancellationToken)
    {
        if (!db.CourseClasses.HasLegacyCourseLink)
            return ServiceResult<CourseClassDto>.Conflict("Course class creation is retired. Use a Program.");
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
                request.Capacity,
                ClassOptions.ParseDelivery(request.DeliveryMode) ?? ClassDeliveryMode.Online,
                ClassOptions.ParseFormat(request.Format) ?? ClassFormat.Group);
        }
        catch (LanguageInstitute.Domain.Common.DomainException ex)
        {
            return ServiceResult<CourseClassDto>.Failed(ex.Message);
        }

        db.CourseClasses.Add(entity);
        await db.SaveChangesAsync(cancellationToken);
        await notifier.ClassAssignedToTeacherAsync(entity.Id, entity.Title, entity.TeacherUserId);

        return ServiceResult<CourseClassDto>.Ok(new CourseClassDto(
            entity.Id, entity.Title, entity.Level, entity.Capacity, entity.TeacherUserId,
            null, entity.IsActive, 0, entity.TermId, term.Name, term.Code, entity.CourseId, course.Name,
            DeliveryMode: entity.DeliveryMode.ToString(), Format: entity.Format.ToString(),
            ProgramId: entity.ProgramId, PlannedSessionCount: entity.PlannedSessionCount,
            SessionDurationMinutes: entity.SessionDurationMinutes,
            SyllabusSummary: entity.SyllabusSummary, ProgramName: course.Program?.Name));
    }
}

public class UpdateClassCommandHandler(
    IUnitOfWork db,
    LanguageInstitute.Application.Features.Notifications.UserNotifier notifier, IClassPlanningWriteScope writes) : IRequestHandler<UpdateClassCommand, ServiceResult<CourseClassDto>>
{
    public async Task<ServiceResult<CourseClassDto>> Handle(UpdateClassCommand request, CancellationToken cancellationToken)
    {
        await using var tx = await writes.BeginAsync(cancellationToken);
        var query = db.CourseClasses
            .Include(c => c.Teacher).Include(c => c.Term).Include(c => c.Program)
            .Include(c => c.Enrollments).AsQueryable();
        if (db.CourseClasses.HasLegacyCourseLink) query = query.Include(c => c.Course);
        var entity = await query.FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);
        if (entity is null)
            return ServiceResult<CourseClassDto>.NotFound("Class not found.");

        var term = await db.AcademicTerms.FirstOrDefaultAsync(t => t.Id == request.TermId, cancellationToken);
        if (term is null)
            return ServiceResult<CourseClassDto>.Failed("Term not found.");

        if (request.SyllabusSummary is { Length: > 2000 })
            return ServiceResult<CourseClassDto>.Failed("Class syllabus cannot exceed 2000 characters.");

        var changesPlan = request.ProgramId.HasValue || request.PlannedSessionCount.HasValue || request.SessionDurationMinutes.HasValue;
        if (changesPlan)
        {
            if (request.ProgramId is int programId && programId != entity.ProgramId
                && !await db.AcademicPrograms.AnyAsync(p => p.Id == programId && p.IsActive && !p.IsDeleted, cancellationToken))
                return ServiceResult<CourseClassDto>.Failed("Active program not found.");
            if (request.PlannedSessionCount is int count && count != entity.PlannedSessionCount && count > 0
                && await db.ClassSessionOccurrences.CountAsync(o => o.ClassId == entity.Id
                    && o.Status != OccurrenceStatus.Cancelled, cancellationToken) > count)
                return ServiceResult<CourseClassDto>.Conflict("Planned sessions cannot be fewer than existing non-cancelled sessions.");
        }

        var previousTeacherId = entity.TeacherUserId;
        try
        {
            var deliveryMode = ClassOptions.ParseDelivery(request.DeliveryMode);
            var becomesInPerson = deliveryMode == ClassDeliveryMode.InPerson && entity.DeliveryMode != ClassDeliveryMode.InPerson;
            if (becomesInPerson
                && await db.LiveSessions.AnyAsync(s => s.ClassId == entity.Id && s.Status == LiveSessionStatus.Open, cancellationToken))
                return ServiceResult<CourseClassDto>.Conflict("Close this class's open online room before making it in-person.");

            entity.Update(
                request.Title, request.Level, request.TermId, request.TeacherUserId, request.Capacity, request.IsActive, request.CurrentUserId,
                deliveryMode, ClassOptions.ParseFormat(request.Format));

            if (changesPlan)
                entity.UpdateSessionPlan(request.ProgramId, request.PlannedSessionCount,
                    request.SessionDurationMinutes, request.CurrentUserId);

            entity.UpdateSyllabus(request.SyllabusSummary, request.CurrentUserId);

            if (becomesInPerson)
            {
                // The schedule form used to save the word "online" as every slot's place.
                var onlineSlots = await db.ClassSchedules
                    .Where(s => s.ClassId == entity.Id && (s.RoomOrOnlineNote == "آنلاین" || s.RoomOrOnlineNote == "Online"))
                    .ToListAsync(cancellationToken);
                foreach (var slot in onlineSlots)
                    slot.ClearPlace(request.CurrentUserId);
            }
        }
        catch (DomainException ex)
        {
            return ServiceResult<CourseClassDto>.Failed(ex.Message);
        }
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        await tx.DisposeAsync();

        if (entity.TeacherUserId != previousTeacherId)
            await notifier.ClassAssignedToTeacherAsync(entity.Id, entity.Title, entity.TeacherUserId);

        // A newly assigned program need not have been loaded by the original include.
        var programName = entity.ProgramId is int assignedProgramId
            ? await db.AcademicPrograms.Where(p => p.Id == assignedProgramId).Select(p => p.Name).FirstOrDefaultAsync(cancellationToken)
            : null;
        return ServiceResult<CourseClassDto>.Ok(ClassMap.MapClass(entity, term.Name, term.Code) with { ProgramName = programName });
    }
}

public class DeleteClassCommandHandler(IUnitOfWork db, IClassPlanningWriteScope writes) : IRequestHandler<DeleteClassCommand, ServiceResult<object>>
{
    public async Task<ServiceResult<object>> Handle(DeleteClassCommand request, CancellationToken cancellationToken)
    {
        await using var tx = await writes.BeginAsync(cancellationToken);
        var entity = await db.CourseClasses.FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);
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


