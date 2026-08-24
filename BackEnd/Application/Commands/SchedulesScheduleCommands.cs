using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Schedules;

public record CreateScheduleCommand(
    int ClassId,
    DayOfWeek DayOfWeek,
    TimeOnly StartTime,
    TimeOnly EndTime,
    string? RoomOrOnlineNote,
    string? RecurringDescription,
    int? CurrentUserId) : IRequest<ServiceResult<ClassScheduleDto>>;

public record UpdateScheduleCommand(
    int Id,
    DayOfWeek DayOfWeek,
    TimeOnly StartTime,
    TimeOnly EndTime,
    string? RoomOrOnlineNote,
    string? RecurringDescription,
    int? CurrentUserId) : IRequest<ServiceResult<ClassScheduleDto>>;

public record DeleteScheduleCommand(int Id, int? CurrentUserId) : IRequest<ServiceResult<object>>;

