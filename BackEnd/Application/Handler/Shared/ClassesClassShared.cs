using Common;
using FluentValidation;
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

internal static class EnrollmentMap
{
    public static ClassEnrollmentDto ToDto(ClassEnrollment e, string studentName, string studentEmail) => new(
        e.Id,
        e.ClassId,
        e.StudentUserId,
        studentName,
        studentEmail,
        e.Status.ToString(),
        e.EnrolledAt,
        e.ActivatedAt,
        e.DroppedAt,
        e.Notes);
}

internal static class ClassMap
{
    public static CourseClassDto MapClass(CourseClass c, string? termName = null, string? termCode = null) => new(
        c.Id,
        c.Title,
        c.Level,
        c.Capacity,
        c.TeacherUserId,
        c.Teacher?.FullName,
        c.IsActive,
        c.Enrollments.Count(e => e.CountsTowardCapacity),
        c.TermId,
        termName ?? c.Term?.Name,
        termCode ?? c.Term?.Code,
        c.CourseId,
        c.Course?.Name);
}

