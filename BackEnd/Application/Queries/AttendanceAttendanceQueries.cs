using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Attendance;

public record GetOccurrenceAttendanceQuery(int OccurrenceId, int CurrentUserId)
    : IRequest<ServiceResult<OccurrenceAttendanceRosterDto>>;

public record GetLiveAttendanceSuggestionsQuery(int OccurrenceId, int CurrentUserId)
    : IRequest<ServiceResult<AttendanceSuggestionsDto>>;

public record GetClassAttendanceReportQuery(
    int ClassId,
    DateTime? FromUtc,
    DateTime? ToUtc,
    int CurrentUserId) : IRequest<ServiceResult<ClassAttendanceReportDto>>;

