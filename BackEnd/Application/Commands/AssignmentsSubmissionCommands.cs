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

public record UpsertAssignmentSubmissionCommand(
    int AssignmentId,
    int CurrentUserId,
    string? BodyText,
    string? LinkUrl,
    string? NewFilePath,
    string? OriginalFileName,
    bool Submit)
    : IRequest<ServiceResult<AssignmentSubmissionDto>>;

