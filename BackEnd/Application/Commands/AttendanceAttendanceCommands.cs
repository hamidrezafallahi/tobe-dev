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

public record MarkAttendanceCommand(
    int OccurrenceId,
    int StudentUserId,
    string Status,
    string? Note,
    int CurrentUserId) : IRequest<ServiceResult<AttendanceRecordDto>>;

public record ConfirmLiveAttendanceSuggestionsCommand(
    int OccurrenceId,
    IReadOnlyList<int>? StudentUserIds,
    int CurrentUserId) : IRequest<ServiceResult<ConfirmAttendanceSuggestionsResultDto>>;

