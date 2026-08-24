using Common;
using FluentValidation;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Assignments;

public record CreateClassAssignmentCommand(
    int ClassId,
    string Title,
    string? Instructions,
    DateTime DueAtUtc,
    int MaxScore,
    SubmissionType SubmissionType,
    bool AllowLate,
    int? ModuleId,
    int CurrentUserId)
    : IRequest<ServiceResult<ClassAssignmentDto>>;

public record UpdateClassAssignmentCommand(
    int AssignmentId,
    string Title,
    string? Instructions,
    DateTime DueAtUtc,
    int MaxScore,
    SubmissionType SubmissionType,
    bool AllowLate,
    int? ModuleId,
    int CurrentUserId)
    : IRequest<ServiceResult<ClassAssignmentDto>>;

public record DeleteClassAssignmentCommand(int AssignmentId, int CurrentUserId)
    : IRequest<ServiceResult<object>>;

