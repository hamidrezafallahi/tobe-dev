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

public class CreateClassAnnouncementCommandValidator : AbstractValidator<CreateClassAnnouncementCommand>
{
    public CreateClassAnnouncementCommandValidator()
    {
        RuleFor(x => x.ClassId).GreaterThan(0);
        RuleFor(x => x.CurrentUserId).GreaterThan(0);
        RuleFor(x => x.Body).NotEmpty().MaximumLength(ClassAnnouncement.BodyMaxLength);
        RuleFor(x => x.Title).MaximumLength(ClassAnnouncement.TitleMaxLength);
    }
}

public class CreateClassAnnouncementCommandHandler(IUnitOfWork db, INotificationQueue notificationQueue)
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
            entity = ClassAnnouncement.Publish(request.ClassId, request.CurrentUserId, request.Body, request.Title);
        }
        catch (DomainException ex)
        {
            return ServiceResult<ClassAnnouncementDto>.Failed(ex.Message);
        }

        db.ClassAnnouncements.Add(entity);
        await db.SaveChangesAsync(cancellationToken);

        await NotificationFanOut.NotifyClassAnnouncementAsync(
            db, notificationQueue, entity, courseClass, cancellationToken);

        return ServiceResult<ClassAnnouncementDto>.Ok(new ClassAnnouncementDto(
            entity.Id,
            entity.ClassId,
            courseClass.Title,
            entity.AuthorUserId,
            author.FullName,
            entity.Title,
            entity.Body,
            entity.PublishedAt));
    }
}


