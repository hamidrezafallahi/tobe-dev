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

public record GradeAssignmentSubmissionCommand(
    int AssignmentId,
    int SubmissionId,
    int Score,
    string? Feedback,
    int? RubricContent,
    int? RubricOrganization,
    int? RubricLanguage,
    int CurrentUserId)
    : IRequest<ServiceResult<AssignmentSubmissionDto>>;

