using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Application.Features.Notifications;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Announcements;

public record GetMyAnnouncementsQuery(int UserId) : IRequest<ServiceResult<List<ClassAnnouncementDto>>>;

public class GetMyAnnouncementsQueryHandler(IAppDbContext db)
    : IRequestHandler<GetMyAnnouncementsQuery, ServiceResult<List<ClassAnnouncementDto>>>
{
    public async Task<ServiceResult<List<ClassAnnouncementDto>>> Handle(
        GetMyAnnouncementsQuery request,
        CancellationToken cancellationToken)
    {
        var user = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == request.UserId, cancellationToken);
        if (user is null)
            return ServiceResult<List<ClassAnnouncementDto>>.NotFound("User not found.");

        var role = user.Role.Name;
        IQueryable<ClassAnnouncement> query = db.ClassAnnouncements
            .Include(a => a.Class)
            .Include(a => a.Author);

        if (role.Equals(RoleNames.Student, StringComparison.OrdinalIgnoreCase))
        {
            var classIds = await db.ClassEnrollments
                .Where(e => e.StudentUserId == request.UserId
                    && (e.Status == EnrollmentStatus.Active
                        || e.Status == EnrollmentStatus.PendingPayment
                        || e.Status == EnrollmentStatus.Suspended))
                .Select(e => e.ClassId)
                .ToListAsync(cancellationToken);
            query = query.Where(a => classIds.Contains(a.ClassId));
        }
        else if (role.Equals(RoleNames.Teacher, StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(a => a.Class.TeacherUserId == request.UserId);
        }

        var items = await query
            .OrderByDescending(a => a.PublishedAt)
            .Take(50)
            .Select(a => new ClassAnnouncementDto(
                a.Id,
                a.ClassId,
                a.Class.Title,
                a.AuthorUserId,
                a.Author.FullName,
                a.Body,
                a.PublishedAt))
            .ToListAsync(cancellationToken);

        return ServiceResult<List<ClassAnnouncementDto>>.Ok(items);
    }
}

public record CreateClassAnnouncementCommand(int ClassId, string Body, int CurrentUserId)
    : IRequest<ServiceResult<ClassAnnouncementDto>>;

public class CreateClassAnnouncementCommandValidator : AbstractValidator<CreateClassAnnouncementCommand>
{
    public CreateClassAnnouncementCommandValidator()
    {
        RuleFor(x => x.ClassId).GreaterThan(0);
        RuleFor(x => x.CurrentUserId).GreaterThan(0);
        RuleFor(x => x.Body).NotEmpty().MaximumLength(ClassAnnouncement.BodyMaxLength);
    }
}

public class CreateClassAnnouncementCommandHandler(IAppDbContext db)
    : IRequestHandler<CreateClassAnnouncementCommand, ServiceResult<ClassAnnouncementDto>>
{
    public async Task<ServiceResult<ClassAnnouncementDto>> Handle(
        CreateClassAnnouncementCommand request,
        CancellationToken cancellationToken)
    {
        var courseClass = await db.CourseClasses
            .FirstOrDefaultAsync(c => c.Id == request.ClassId, cancellationToken);
        if (courseClass is null)
            return ServiceResult<ClassAnnouncementDto>.NotFound("Class not found.");

        var auth = await AnnouncementAuth.EnsureCanPublishAsync(
            db, courseClass, request.CurrentUserId, cancellationToken);
        if (auth is not null)
            return ServiceResult<ClassAnnouncementDto>.Forbidden(auth);

        var author = await db.Users.FirstAsync(u => u.Id == request.CurrentUserId, cancellationToken);

        ClassAnnouncement entity;
        try
        {
            entity = ClassAnnouncement.Publish(request.ClassId, request.CurrentUserId, request.Body);
        }
        catch (DomainException ex)
        {
            return ServiceResult<ClassAnnouncementDto>.Failed(ex.Message);
        }

        db.ClassAnnouncements.Add(entity);
        await db.SaveChangesAsync(cancellationToken);

        await NotificationFanOut.NotifyClassAnnouncementAsync(
            db, entity, courseClass, cancellationToken);

        return ServiceResult<ClassAnnouncementDto>.Ok(new ClassAnnouncementDto(
            entity.Id,
            entity.ClassId,
            courseClass.Title,
            entity.AuthorUserId,
            author.FullName,
            entity.Body,
            entity.PublishedAt));
    }
}

internal static class AnnouncementAuth
{
    public static async Task<string?> EnsureCanPublishAsync(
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

        return "Only the class teacher or staff can publish announcements.";
    }
}
