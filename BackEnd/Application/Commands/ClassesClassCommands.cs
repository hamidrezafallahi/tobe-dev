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

public record CreateClassCommand(
    string Title,
    string Level,
    int TermId,
    int? TeacherUserId,
    int Capacity,
    int? CurrentUserId,
    string? DeliveryMode = null,
    string? Format = null,
    int? ProgramId = null,
    int? PlannedSessionCount = null,
    int? SessionDurationMinutes = null,
    string? SyllabusSummary = null) : IRequest<ServiceResult<CourseClassDto>>;

public record CreateClassFromCourseCommand(
    int CourseId,
    int TermId,
    int? TeacherUserId,
    string? Title,
    int? Capacity,
    int? CurrentUserId,
    string? DeliveryMode = null,
    string? Format = null) : IRequest<ServiceResult<CourseClassDto>>;

public record UpdateClassCommand(
    int Id,
    string Title,
    string Level,
    int TermId,
    int? TeacherUserId,
    int Capacity,
    bool IsActive,
    int? CurrentUserId,
    string? DeliveryMode = null,
    string? Format = null,
    int? ProgramId = null,
    int? PlannedSessionCount = null,
    int? SessionDurationMinutes = null,
    string? SyllabusSummary = null) : IRequest<ServiceResult<CourseClassDto>>;

public record DeleteClassCommand(int Id, int? CurrentUserId) : IRequest<ServiceResult<object>>;

public record EnrollStudentCommand(
    int ClassId,
    int StudentUserId,
    int? CurrentUserId,
    bool AsPendingPayment = false)
    : IRequest<ServiceResult<ClassEnrollmentDto>>;

public record ChangeEnrollmentStatusCommand(
    int EnrollmentId,
    EnrollmentTransitionAction Action,
    int? CurrentUserId,
    string? Note)
    : IRequest<ServiceResult<ClassEnrollmentDto>>;

public record TransferEnrollmentCommand(
    int SourceEnrollmentId,
    int TargetClassId,
    int? CurrentUserId,
    string? Note)
    : IRequest<ServiceResult<EnrollmentTransferResultDto>>;

public record LinkClassMaterialCommand(int ClassId, int LibraryItemId, int? CurrentUserId)
    : IRequest<ServiceResult<ClassMaterialDto>>;

