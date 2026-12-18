using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Common.Settings;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LanguageInstitute.Application.Features.PublicSite;

public class UpsertTeacherProfileCommandHandler(IUnitOfWork db)
    : IRequestHandler<UpsertTeacherProfileCommand, ServiceResult<TeacherProfileAdminDto>>
{
    public async Task<ServiceResult<TeacherProfileAdminDto>> Handle(
        UpsertTeacherProfileCommand request,
        CancellationToken cancellationToken)
    {
        var user = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == request.TeacherUserId, cancellationToken);
        if (user is null)
            return ServiceResult<TeacherProfileAdminDto>.NotFound("User not found.");
        if (!user.Role.Name.Equals(RoleNames.Teacher, StringComparison.OrdinalIgnoreCase))
            return ServiceResult<TeacherProfileAdminDto>.Failed("Public profiles are only for teachers.");

        var profile = await db.TeacherProfiles
            .Include(p => p.Languages)
            .FirstOrDefaultAsync(p => p.UserId == user.Id, cancellationToken);

        try
        {
            var modes = TeachingModeNames.Parse(request.TeachingModes);
            var languages = (request.Languages ?? [])
                .Where(l => !string.IsNullOrWhiteSpace(l.Language))
                .Select(l => (l.Language, (IEnumerable<string>)(l.Levels ?? [])))
                .ToList();

            if (profile is null)
            {
                profile = TeacherProfile.Create(
                    user.Id, request.Headline, request.Bio, request.TeachingStyle, request.PhotoUrl,
                    request.YearsOfExperience, modes, request.IsPublished, request.SortOrder, request.CurrentUserId);
                profile.ReplaceLanguages(languages, request.CurrentUserId);
                profile.SetIntroVideo(request.IntroVideoUrl, request.CurrentUserId);
                db.TeacherProfiles.Add(profile);
            }
            else
            {
                profile.Update(
                    request.Headline, request.Bio, request.TeachingStyle, request.PhotoUrl,
                    request.YearsOfExperience, modes, request.IsPublished, request.SortOrder, request.CurrentUserId);
                profile.ReplaceLanguages(languages, request.CurrentUserId);
                profile.SetIntroVideo(request.IntroVideoUrl, request.CurrentUserId);
            }
        }
        catch (DomainException ex)
        {
            return ServiceResult<TeacherProfileAdminDto>.Failed(ex.Message);
        }

        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<TeacherProfileAdminDto>.Ok(PublicSiteMap.ToAdminDto(user, profile));
    }
}

public class SubmitReviewCommandHandler(
    IUnitOfWork db,
    LanguageInstitute.Application.Features.Notifications.UserNotifier notifier)
    : IRequestHandler<SubmitReviewCommand, ServiceResult<MyReviewDto>>
{
    public async Task<ServiceResult<MyReviewDto>> Handle(
        SubmitReviewCommand request,
        CancellationToken cancellationToken)
    {
        var (target, author, error) = await ReviewRules.ResolveAsync(
            db, request.TeacherProfileId, request.CurrentUserId, cancellationToken);
        if (error is not null || target is null || author is null)
            return ServiceResult<MyReviewDto>.Failed(error?.Error ?? "Cannot review.", error?.StatusCode ?? 400);

        var review = await ReviewRules.FindExistingAsync(db, target, author.Id, cancellationToken);
        try
        {
            if (review is null)
            {
                review = Review.Create(target.Type, target.TeacherUserId, author.Id, author.FullName,
                    request.Rating, request.Comment);
                db.Reviews.Add(review);
            }
            else
            {
                review.Edit(request.Rating, request.Comment, author.FullName);
            }
        }
        catch (DomainException ex)
        {
            return ServiceResult<MyReviewDto>.Failed(ex.Message);
        }

        await db.SaveChangesAsync(cancellationToken);
        if (review.Status == ReviewStatus.Pending)
            await notifier.ReviewSubmittedAsync(review.Id, author.FullName, request.Rating);
        return ServiceResult<MyReviewDto>.Ok(PublicSiteMap.ToMine(review));
    }
}

public class ModerateReviewCommandHandler(IUnitOfWork db, IAuditLogWriter audit)
    : IRequestHandler<ModerateReviewCommand, ServiceResult<ReviewAdminDto>>
{
    public async Task<ServiceResult<ReviewAdminDto>> Handle(
        ModerateReviewCommand request,
        CancellationToken cancellationToken)
    {
        var review = await db.Reviews
            .Include(r => r.Author)
            .Include(r => r.Teacher)
            .FirstOrDefaultAsync(r => r.Id == request.ReviewId, cancellationToken);
        if (review is null)
            return ServiceResult<ReviewAdminDto>.NotFound("Review not found.");

        try
        {
            if (request.Approve)
                review.Approve(request.CurrentUserId, request.Note);
            else
                review.Reject(request.CurrentUserId, request.Note);
        }
        catch (DomainException ex)
        {
            return ServiceResult<ReviewAdminDto>.Failed(ex.Message);
        }

        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            request.Approve ? "ReviewApproved" : "ReviewRejected",
            nameof(Review),
            review.Id,
            request.CurrentUserId,
            before: null,
            after: new { TargetType = review.TargetType.ToString(), review.TeacherUserId, review.Rating },
            cancellationToken);
        return ServiceResult<ReviewAdminDto>.Ok(PublicSiteMap.ToAdmin(review));
    }
}

public class CreatePlacementRequestCommandHandler(
    IUnitOfWork db,
    LanguageInstitute.Application.Features.Notifications.UserNotifier notifier,
    ISmsSender sms,
    IOptions<SmsOptions> smsOptions,
    ILogger<CreatePlacementRequestCommandHandler> logger)
    : IRequestHandler<CreatePlacementRequestCommand, ServiceResult<PlacementRequestCreatedDto>>
{
    public async Task<ServiceResult<PlacementRequestCreatedDto>> Handle(
        CreatePlacementRequestCommand request,
        CancellationToken cancellationToken)
    {
        PlacementRequest entity;
        try
        {
            var mode = TeachingModeNames.ParseOne(
                string.Equals(request.PreferredMode, "Any", StringComparison.OrdinalIgnoreCase) ? null : request.PreferredMode);
            Class? selected = null;
            if (request.RequestedClassId is int requestedClassId)
            {
                selected = await db.Classes
                    .Include(c => c.Course)
                    .Include(c => c.Term)
                    .Include(c => c.Enrollments)
                    .FirstOrDefaultAsync(c => c.Id == requestedClassId && c.IsActive && !c.IsDeleted
                        && c.Term.Status != AcademicTermStatus.Closed && c.Term.EndDate >= DateOnly.FromDateTime(DateTime.UtcNow), cancellationToken);
                if (selected is null)
                    return ServiceResult<PlacementRequestCreatedDto>.Conflict("Class is no longer available for public placement.");
                var seatsLeft = Math.Max(0, selected.Capacity - selected.Enrollments.Count(e => !e.IsDeleted && e.Status == EnrollmentStatus.Active));
                if (seatsLeft <= 0)
                    return ServiceResult<PlacementRequestCreatedDto>.Conflict("Class is no longer available for public placement.");
            }
            entity = PlacementRequest.Create(
                request.FirstName, request.LastName, LanguageInstitute.Application.Common.Identity.PublicContactPhone.Normalize(request.Phone), request.Age, request.Language,
                request.CurrentLevel, mode, request.PreferredTime, request.Notes, request.Email);
            if (selected is not null) entity.SetRequestedClass(selected.Id);
        }
        catch (DomainException ex)
        {
            return ServiceResult<PlacementRequestCreatedDto>.Failed(ex.Message);
        }

        // Save first: the request must never be lost because the SMS provider is down.
        db.PlacementRequests.Add(entity);
        await db.SaveChangesAsync(cancellationToken);

        await notifier.PlacementRequestedAsync(entity);

        var numbers = smsOptions.Value.PlacementNotifyNumbers
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .ToList();
        SmsSendResult result;
        if (numbers.Count == 0)
        {
            result = SmsSendResult.Off();
        }
        else
        {
            try
            {
                result = await sms.SendAsync(new SmsMessage(numbers, PlacementSmsText.Build(entity)), cancellationToken);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Placement request SMS failed");
                result = SmsSendResult.Fail("The SMS could not be sent.");
            }
        }

        entity.RecordSms(
            result.Success ? SmsNotifyStatus.Sent : result.Disabled ? SmsNotifyStatus.Disabled : SmsNotifyStatus.Failed,
            result.Error);
        await db.SaveChangesAsync(CancellationToken.None);

        return ServiceResult<PlacementRequestCreatedDto>.Ok(
            new PlacementRequestCreatedDto(entity.Id, entity.Status.ToString()));
    }
}

internal static class PlacementSmsText
{
    public static string Build(PlacementRequest r)
    {
        var mode = r.PreferredMode switch
        {
            TeachingModes.Online => "آنلاین",
            TeachingModes.Private => "خصوصی",
            TeachingModes.SemiPrivate => "نیمه‌خصوصی",
            TeachingModes.Group => "گروهی",
            TeachingModes.InPerson => "حضوری",
            _ => "فرقی ندارد"
        };
        var lines = new List<string>
        {
            "درخواست تعیین سطح جدید",
            $"نام: {r.FirstName} {r.LastName}",
            $"سن: {r.Age}",
            $"زبان: {r.Language}",
            $"موبایل: {r.Phone}",
            $"نوع کلاس: {mode}"
        };
        if (!string.IsNullOrWhiteSpace(r.CurrentLevel))
            lines.Add($"سطح فعلی: {r.CurrentLevel}");
        if (!string.IsNullOrWhiteSpace(r.PreferredTime))
            lines.Add($"زمان: {r.PreferredTime}");
        return string.Join('\n', lines);
    }
}

public class UpdatePlacementRequestStatusCommandHandler(IUnitOfWork db)
    : IRequestHandler<UpdatePlacementRequestStatusCommand, ServiceResult<PlacementRequestDto>>
{
    public async Task<ServiceResult<PlacementRequestDto>> Handle(
        UpdatePlacementRequestStatusCommand request,
        CancellationToken cancellationToken)
    {
        if (!Enum.TryParse<PlacementRequestStatus>(request.Status, true, out var status) || !Enum.IsDefined(status))
            return ServiceResult<PlacementRequestDto>.Failed("Unknown request status.");

        var entity = await db.PlacementRequests.FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken);
        if (entity is null)
            return ServiceResult<PlacementRequestDto>.NotFound("Request not found.");

        try
        {
            entity.ChangeStatus(status, request.StaffNote, request.CurrentUserId);
        }
        catch (DomainException ex)
        {
            return ServiceResult<PlacementRequestDto>.Failed(ex.Message);
        }

        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<PlacementRequestDto>.Ok(PublicSiteMap.ToDto(entity));
    }
}
