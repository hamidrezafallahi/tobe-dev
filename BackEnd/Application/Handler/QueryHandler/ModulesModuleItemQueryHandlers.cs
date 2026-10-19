using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Modules;

public class GetClassLearningPathQueryHandler(IUnitOfWork db)
    : IRequestHandler<GetClassLearningPathQuery, ServiceResult<List<ClassLearningPathModuleDto>>>
{
    public async Task<ServiceResult<List<ClassLearningPathModuleDto>>> Handle(
        GetClassLearningPathQuery request,
        CancellationToken cancellationToken)
    {
        var courseClass = await db.CourseClasses
            .FirstOrDefaultAsync(c => c.Id == request.ClassId, cancellationToken);
        if (courseClass is null)
            return ServiceResult<List<ClassLearningPathModuleDto>>.NotFound("Class not found.");

        var user = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == request.CurrentUserId, cancellationToken);
        if (user is null)
            return ServiceResult<List<ClassLearningPathModuleDto>>.NotFound("User not found.");

        var manageError = await ModuleAuth.CanManageAsync(
            db, courseClass, request.CurrentUserId, cancellationToken);
        var studentView = manageError is not null;

        if (studentView)
        {
            if (!user.Role.Name.Equals(RoleNames.Student, StringComparison.OrdinalIgnoreCase))
                return ServiceResult<List<ClassLearningPathModuleDto>>.Forbidden(manageError ?? "Forbidden.");

            var enrolled = await db.ClassEnrollments.AnyAsync(e =>
                e.ClassId == request.ClassId
                && e.StudentUserId == request.CurrentUserId
                && (e.Status == EnrollmentStatus.Active
                    || e.Status == EnrollmentStatus.PendingPayment
                    || e.Status == EnrollmentStatus.Suspended),
                cancellationToken);
            if (!enrolled)
                return ServiceResult<List<ClassLearningPathModuleDto>>.Forbidden("Not enrolled in this class.");
        }

        var moduleQuery = db.ClassModules.Where(m => m.ClassId == request.ClassId);
        if (studentView)
            moduleQuery = moduleQuery.Where(m => m.IsPublished);

        var modules = await moduleQuery
            .OrderBy(m => m.SortOrder)
            .Include(m => m.Items)
                .ThenInclude(i => i.LibraryItem)
            .Include(m => m.Items)
                .ThenInclude(i => i.GrammarLesson)
            .ToListAsync(cancellationToken);

        var completed = new HashSet<int>();
        if (studentView)
        {
            var itemIds = modules.SelectMany(m => m.Items).Select(i => i.Id).ToList();
            completed = (await db.ModuleItemCompletions.AsNoTracking()
                .Where(c => c.UserId == request.CurrentUserId && itemIds.Contains(c.ModuleItemId))
                .Select(c => c.ModuleItemId)
                .ToListAsync(cancellationToken)).ToHashSet();
        }

        var result = modules.Select(m =>
        {
            var items = m.Items.OrderBy(i => i.SortOrder).AsEnumerable();
            if (studentView)
            {
                items = items.Where(i =>
                    i.ContentType != ModuleContentType.Grammar
                    || (i.GrammarLesson?.IsPublished ?? false));
            }

            return new ClassLearningPathModuleDto(
                m.Id,
                m.ClassId,
                m.Title,
                m.SortOrder,
                m.IsPublished,
                items.Select(i => ModuleItemMap.ToDto(i) with { IsCompleted = completed.Contains(i.Id) }).ToList());
        }).ToList();

        return ServiceResult<List<ClassLearningPathModuleDto>>.Ok(result);
    }
}


