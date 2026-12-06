using System.Text.Json;
using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using LanguageInstitute.Application.Features.Classes;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Waitlist;

public class GetClassWaitlistQueryHandler(IUnitOfWork db, INotificationQueue queue)
    : IRequestHandler<GetClassWaitlistQuery, ServiceResult<List<WaitlistEntryDto>>>
{
    public async Task<ServiceResult<List<WaitlistEntryDto>>> Handle(
        GetClassWaitlistQuery request,
        CancellationToken cancellationToken)
    {
        var courseClass = await db.CourseClasses
            .FirstOrDefaultAsync(c => c.Id == request.ClassId, cancellationToken);
        if (courseClass is null)
            return ServiceResult<List<WaitlistEntryDto>>.NotFound("Class not found.");

        await WaitlistService.ExpireOffersAsync(db, request.ClassId, cancellationToken, queue);

        var items = await db.WaitlistEntries
            .Include(w => w.Student)
            .Where(w => w.ClassId == request.ClassId
                && w.Status != WaitlistStatus.Cancelled
                && w.Status != WaitlistStatus.Accepted)
            .OrderBy(w => w.Position)
            .ThenBy(w => w.QueuedAt)
            .ToListAsync(cancellationToken);

        return ServiceResult<List<WaitlistEntryDto>>.Ok(
            items.Select(w => WaitlistMap.ToDto(w, courseClass.Title)).ToList());
    }
}

public class GetMyWaitlistQueryHandler(IUnitOfWork db, INotificationQueue queue)
    : IRequestHandler<GetMyWaitlistQuery, ServiceResult<List<WaitlistEntryDto>>>
{
    public async Task<ServiceResult<List<WaitlistEntryDto>>> Handle(
        GetMyWaitlistQuery request,
        CancellationToken cancellationToken)
    {
        var user = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == request.UserId, cancellationToken);
        if (user is null)
            return ServiceResult<List<WaitlistEntryDto>>.NotFound("User not found.");
        if (!user.Role.Name.Equals(RoleNames.Student, StringComparison.OrdinalIgnoreCase))
            return ServiceResult<List<WaitlistEntryDto>>.Forbidden("Only students have a personal waitlist.");

        var classIds = await db.WaitlistEntries
            .Where(w => w.StudentUserId == request.UserId
                && (w.Status == WaitlistStatus.Waiting || w.Status == WaitlistStatus.Offered))
            .Select(w => w.ClassId)
            .Distinct()
            .ToListAsync(cancellationToken);
        foreach (var classId in classIds)
            await WaitlistService.ExpireOffersAsync(db, classId, cancellationToken, queue);

        var items = await db.WaitlistEntries
            .Include(w => w.Class)
            .Where(w => w.StudentUserId == request.UserId
                && (w.Status == WaitlistStatus.Waiting
                    || w.Status == WaitlistStatus.Offered
                    || w.Status == WaitlistStatus.Expired))
            .OrderByDescending(w => w.QueuedAt).ThenByDescending(w => w.Id)
            .ToListAsync(cancellationToken);

        return ServiceResult<List<WaitlistEntryDto>>.Ok(
            items.Select(w => WaitlistMap.ToDto(w, w.Class?.Title)).ToList());
    }
}


