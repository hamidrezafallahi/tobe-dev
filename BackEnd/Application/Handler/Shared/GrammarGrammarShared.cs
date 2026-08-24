using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Grammar;

internal sealed record GrammarAccess(
    bool CanAuthor,
    bool CanPublish,
    bool IsTeacher,
    ServiceResult<GrammarLessonDto>? Error);

internal static class GrammarAuth
{
    public static async Task<GrammarAccess> ResolveAsync(
        IUnitOfWork db,
        int? currentUserId,
        CancellationToken cancellationToken)
    {
        if (currentUserId is null or <= 0)
            return new GrammarAccess(false, false, false,
                ServiceResult<GrammarLessonDto>.Failed("User not found.", 401));

        var user = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == currentUserId, cancellationToken);
        if (user is null)
            return new GrammarAccess(false, false, false,
                ServiceResult<GrammarLessonDto>.NotFound("User not found."));

        var role = user.Role.Name;
        var isStaff = RoleNames.AdminRoles.Contains(role, StringComparer.OrdinalIgnoreCase);
        var isTeacher = role.Equals(RoleNames.Teacher, StringComparison.OrdinalIgnoreCase);
        return new GrammarAccess(isStaff || isTeacher, isStaff, isTeacher, null);
    }
}


