using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Dtos;
using LanguageInstitute.Domain.Common;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Application.Features.Gradebook;

public record UpsertGradebookWeightsCommand(
    int? ClassId,
    int? CourseId,
    int AttendancePercent,
    int HomeworkPercent,
    int QuizzesPercent,
    int CurrentUserId)
    : IRequest<ServiceResult<GradebookWeightsDto>>;

