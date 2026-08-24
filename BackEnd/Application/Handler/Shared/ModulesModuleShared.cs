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

internal static class ModuleAuth
{
    public static async Task<string?> EnsureCanManageAsync(
        IUnitOfWork db,
        CourseClass courseClass,
        int currentUserId,
        CancellationToken cancellationToken)
        => await CanManageAsync(db, courseClass, currentUserId, cancellationToken);

    public static async Task<string?> CanManageAsync(
        IUnitOfWork db,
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

        return "Only the class teacher or staff can manage modules.";
    }
}

internal static class ModuleMap
{
    public static ClassModuleDto ToDto(ClassModule m) => new(
        m.Id,
        m.ClassId,
        m.Title,
        m.SortOrder,
        m.IsPublished);
}


