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
    public static ClassEnrollmentDto ToDto(ClassEnrollment e, string studentName, string? studentEmail) => new(
        e.Id,
        e.ClassId,
        e.StudentUserId,
        studentName,
        studentEmail ?? "",
        e.Status.ToString(),
        e.EnrolledAt,
        e.ActivatedAt,
        e.DroppedAt,
        e.Notes);
}

/// <summary>The API's names for a class's delivery mode and format; null means the field was not sent.</summary>
internal static class ClassOptions
{
    public static ClassDeliveryMode? ParseDelivery(string? raw) => Parse<ClassDeliveryMode>(raw, "delivery mode");

    public static ClassFormat? ParseFormat(string? raw) => Parse<ClassFormat>(raw, "class format");

    private static T? Parse<T>(string? raw, string what) where T : struct, Enum
    {
        if (string.IsNullOrWhiteSpace(raw))
            return null;
        // By name only: Enum.TryParse would also take any number.
        var name = Enum.GetNames<T>().FirstOrDefault(n => n.Equals(raw.Trim(), StringComparison.OrdinalIgnoreCase));
        return name is null
            ? throw new DomainException($"Unknown {what}.")
            : Enum.Parse<T>(name);
    }
}

internal static class ClassMap
{
    public static ClassDto MapClass(Class c, string? termName = null, string? termCode = null) => new(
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
        c.Course?.Name,
        WaitlistCount: 0,
        PendingPaymentCount: 0,
        NextSessionAtUtc: null,
        DeliveryMode: c.DeliveryMode.ToString(),
        Format: c.Format.ToString(),
        PlannedSessionCount: c.PlannedSessionCount,
        SessionDurationMinutes: c.SessionDurationMinutes,
        SyllabusSummary: c.SyllabusSummary);
}

