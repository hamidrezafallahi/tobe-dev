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

public class GetMyAnnouncementsQueryHandler(IUnitOfWork db)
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
            .OrderByDescending(a => a.PublishedAt).ThenByDescending(a => a.Id)
            .Take(50)
            .Select(a => new ClassAnnouncementDto(
                a.Id,
                a.ClassId,
                a.Class.Title,
                a.AuthorUserId,
                (a.Author.FirstName + " " + a.Author.LastName),
                a.Title,
                a.Body,
                a.PublishedAt))
            .ToListAsync(cancellationToken);

        // Staff notifications this user received. They may belong to no class, so ClassId stays 0.
        var broadcastIds = await db.InAppNotifications
            .Where(n => n.UserId == request.UserId
                && n.RelatedEntityType == InAppNotification.EntityNotificationBroadcast)
            .Select(n => n.RelatedEntityId)
            .ToListAsync(cancellationToken);
        if (broadcastIds.Count > 0)
        {
            var broadcasts = await db.NotificationBroadcasts
                .Where(b => broadcastIds.Contains(b.Id))
                .OrderByDescending(b => b.PublishedAt).ThenByDescending(b => b.Id)
                .Take(50)
                .Select(b => new ClassAnnouncementDto(
                    b.Id,
                    0,
                    b.TargetName ?? string.Empty,
                    b.AuthorUserId,
                    (b.Author.FirstName + " " + b.Author.LastName),
                    b.Title,
                    b.Body,
                    b.PublishedAt))
                .ToListAsync(cancellationToken);
            items = items.Concat(broadcasts)
                .OrderByDescending(a => a.PublishedAt).ThenByDescending(a => a.Id)
                .Take(50)
                .ToList();
        }

        return ServiceResult<List<ClassAnnouncementDto>>.Ok(items);
    }
}


